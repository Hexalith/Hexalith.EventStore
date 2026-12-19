using System.Diagnostics;
using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

using Dapr.Client;

using Hexalith.EventStore.Aspire;
using Hexalith.EventStore.Client.Secrets;
using Hexalith.EventStore.Contracts.Secrets;
using Hexalith.EventStore.HealthChecks;
using Hexalith.EventStore.Server.Commands;
using Hexalith.EventStore.Server.Configuration;
using Hexalith.EventStore.Server.LiveSidecar.Tests.Fixtures;

using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;

using Shouldly;

namespace Hexalith.EventStore.Server.LiveSidecar.Tests.Secrets;

/// <summary>
/// Real-provider live-sidecar proof for Story 7.6 (AD-24, R16, R17):
/// runs the pinned official OpenBao 2.7.3 container accessed exclusively via live <c>daprd</c> sidecars
/// configured with <c>secretstores.hashicorp.vault/v1</c>, <c>vaultTokenMountPath</c>, <c>vaultValueType: map</c>,
/// <c>vaultKVUsePrefix: true</c>, and <c>defaultAccess: deny</c> secret scopes.
/// </summary>
[Trait("Category", "Integration")]
public sealed class OpenBaoDaprSecretStoreLiveTests
{
    private const string PinnedOpenBaoImage =
        $"{HexalithEventStoreOpenBaoOptions.DefaultImageRegistry}/{HexalithEventStoreOpenBaoOptions.DefaultImageName}:{HexalithEventStoreOpenBaoOptions.DefaultImageTag}@sha256:{HexalithEventStoreOpenBaoOptions.DefaultImageSha256}";

    [Fact]
    public async Task LiveOpenBaoThroughDapr_AllowedRetrievalDependentComponentInitRotationAndDefaultDeny_SucceedValueFree()
    {
        string rootToken = "hexalith-live-root-" + Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(20));
        string oidcSecretGen1 = "oidc-live-secret-gen1-" + Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(16));
        string oidcSecretGen2 = "oidc-live-secret-gen2-" + Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(16));
        string digestKeyV1 = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
        string dependentTablePrefix = "dep-" + Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(6));

        int[] ports = ReserveAvailablePorts(11);
        int openBaoPort = ports[0];
        string containerName = $"hexalith-openbao-live-{Guid.NewGuid():N}";
        string tempRoot = Directory.CreateTempSubdirectory("hexalith-openbao-live-").FullName;

        Process? allowedSidecar = null;
        Process? deniedSidecar = null;
        var allowedStdout = new StringBuilder();
        var allowedStderr = new StringBuilder();
        var deniedStdout = new StringBuilder();
        var deniedStderr = new StringBuilder();

        try
        {
            // 1. Start pinned OpenBao 2.7.3 container (non-production test fixture).
            await RunDockerAsync(
                "run", "-d", "--rm",
                "--name", containerName,
                "-p", $"127.0.0.1:{openBaoPort}:8200",
                "-e", $"BAO_DEV_ROOT_TOKEN_ID={rootToken}",
                "-e", "BAO_DEV_LISTEN_ADDRESS=0.0.0.0:8200",
                PinnedOpenBaoImage,
                "server", "-dev").ConfigureAwait(true);

            string openBaoAddr = $"http://127.0.0.1:{openBaoPort}";
            using HttpClient adminHttp = new() { BaseAddress = new Uri(openBaoAddr) };
            adminHttp.DefaultRequestHeaders.Add("X-Vault-Token", rootToken);

            // Wait for OpenBao health and verify server version satisfies >= 2.7.2 floor.
            string observedVersion = await WaitForOpenBaoHealthAndVersionAsync(adminHttp).ConfigureAwait(true);
            OpenBaoSecretContractValidator.MeetsOpenBaoSecurityFloor(Version.Parse(observedVersion)).ShouldBeTrue(
                $"Observed OpenBao version '{observedVersion}' must meet >= 2.7.2 floor.");

            // 2. Seed KV v2 secrets under secret/data/dapr/* and create least-privilege tokens.
            await WriteKvV2SecretAsync(adminHttp, "dapr/eventstore/oidc-workload-client", new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["generation"] = "gen-1",
                ["clientId"] = "eventstore-live-client",
                ["clientSecret"] = oidcSecretGen1,
            }).ConfigureAwait(true);

            await WriteKvV2SecretAsync(adminHttp, "dapr/eventstore/idempotency-digest-keys", new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["generation"] = "gen-1",
                ["v1"] = digestKeyV1,
            }).ConfigureAwait(true);

            await WriteKvV2SecretAsync(adminHttp, "dapr/eventstore/dependent-component-secret", new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["generation"] = "gen-1",
                ["keyPrefixValue"] = dependentTablePrefix,
            }).ConfigureAwait(true);

            // Create least-privilege HCL policy and scoped token for allowed app (eventstore).
            const string allowedPolicyHcl = """
                path "secret/data/dapr/eventstore/oidc-workload-client" {
                  capabilities = ["read"]
                }
                path "secret/data/dapr/eventstore/idempotency-digest-keys" {
                  capabilities = ["read"]
                }
                path "secret/data/dapr/eventstore/dependent-component-secret" {
                  capabilities = ["read"]
                }
                """;
            await PutPolicyAsync(adminHttp, "eventstore-live-policy", allowedPolicyHcl).ConfigureAwait(true);
            string allowedAppToken = await CreateScopedTokenAsync(adminHttp, "eventstore-live-policy").ConfigureAwait(true);

            // Create explicit deny policy and scoped token for denied app.
            const string deniedPolicyHcl = """
                path "secret/data/dapr/*" {
                  capabilities = ["deny"]
                }
                """;
            await PutPolicyAsync(adminHttp, "denied-live-policy", deniedPolicyHcl).ConfigureAwait(true);
            string deniedAppToken = await CreateScopedTokenAsync(adminHttp, "denied-live-policy").ConfigureAwait(true);

            // 3. Stage protected 0600 token files, DAPR openbao component, dependent component (secretKeyRef), and default-deny configs.
            string allowedTokenFile = WriteProtectedFile(Path.Combine(tempRoot, "allowed-token"), allowedAppToken);
            string deniedTokenFile = WriteProtectedFile(Path.Combine(tempRoot, "denied-token"), deniedAppToken);

            string allowedDir = Directory.CreateDirectory(Path.Combine(tempRoot, "allowed-components")).FullName;
            string deniedDir = Directory.CreateDirectory(Path.Combine(tempRoot, "denied-components")).FullName;

            WriteOpenBaoComponent(Path.Combine(allowedDir, "secretstore-openbao.yaml"), openBaoAddr, allowedTokenFile, "eventstore");
            WriteDependentStateComponent(Path.Combine(allowedDir, "dependent-statestore.yaml"), "eventstore");
            string allowedConfig = WriteSecretScopeConfig(
                Path.Combine(tempRoot, "allowed-config.yaml"),
                "accesscontrol-allowed",
                [
                    "eventstore/oidc-workload-client",
                    "eventstore/idempotency-digest-keys",
                    "eventstore/dependent-component-secret",
                ]);

            WriteOpenBaoComponent(Path.Combine(deniedDir, "secretstore-openbao.yaml"), openBaoAddr, deniedTokenFile, "unauthorized-app");
            string deniedConfig = WriteSecretScopeConfig(
                Path.Combine(tempRoot, "denied-config.yaml"),
                "accesscontrol-denied",
                []);

            // 4. Launch both real daprd sidecars.
            int allowedHttpPort = ports[1];
            int allowedGrpcPort = ports[2];
            allowedSidecar = StartDaprd("eventstore", allowedDir, allowedConfig, allowedHttpPort, allowedGrpcPort, ports[3], ports[4], ports[5], allowedStdout, allowedStderr);

            int deniedHttpPort = ports[6];
            int deniedGrpcPort = ports[7];
            deniedSidecar = StartDaprd("unauthorized-app", deniedDir, deniedConfig, deniedHttpPort, deniedGrpcPort, ports[8], ports[9], ports[10], deniedStdout, deniedStderr);

            await WaitForDaprdHealthAsync(allowedHttpPort, allowedSidecar, allowedStdout, allowedStderr).ConfigureAwait(true);
            await WaitForDaprdHealthAsync(deniedHttpPort, deniedSidecar, deniedStdout, deniedStderr).ConfigureAwait(true);

            using DaprClient allowedClient = new DaprClientBuilder()
                .UseHttpEndpoint($"http://127.0.0.1:{allowedHttpPort}")
                .UseGrpcEndpoint($"http://127.0.0.1:{allowedGrpcPort}")
                .Build();
            using DaprClient deniedClient = new DaprClientBuilder()
                .UseHttpEndpoint($"http://127.0.0.1:{deniedHttpPort}")
                .UseGrpcEndpoint($"http://127.0.0.1:{deniedGrpcPort}")
                .Build();

            // 5. Prove dependent DAPR component initialized via auth.secretStore: openbao + secretKeyRef.
            await allowedClient.SaveStateAsync("dependent-statestore", "probe-key", "probe-value").ConfigureAwait(true);
            string? readBack = await allowedClient.GetStateAsync<string>("dependent-statestore", "probe-key").ConfigureAwait(true);
            readBack.ShouldBe("probe-value");

            // 6. Prove allowed application retrieval through DaprOpenBaoSecretProvider + DaprSecretIdempotencyDigestKeyProvider.
            var fakeTime = new FakeTimeProvider(new DateTimeOffset(2026, 12, 19, 12, 0, 0, TimeSpan.Zero));
            var oidcDescriptor = new SecretMapDescriptor(
                "openbao",
                "eventstore/oidc-workload-client",
                [
                    new(SecretMapDescriptor.GenerationKeyName, SecretValueShape.GenerationMarker, Required: true, Sensitive: false),
                    new("clientId", SecretValueShape.NonSecretText, Required: true, Sensitive: false),
                    new("clientSecret", SecretValueShape.OpaqueSecret, Required: true, Sensitive: true),
                ],
                CacheMaxAge: TimeSpan.FromMinutes(2),
                RotationOverlap: TimeSpan.FromMinutes(10));

            var providerOptions = new DaprOpenBaoSecretProviderOptions();
            providerOptions.RequiredSecrets.Add(oidcDescriptor);

            using var allowedProvider = new DaprOpenBaoSecretProvider(allowedClient, Options.Create(providerOptions), fakeTime);

            using (SecretRetrievalResult gen1Result = await allowedProvider.GetSecretAsync(oidcDescriptor).ConfigureAwait(true))
            {
                gen1Result.Generation.ShouldBe("gen-1");
                gen1Result.TryGetNonSecret("clientId", out string cid).ShouldBeTrue();
                cid.ShouldBe("eventstore-live-client");
                gen1Result.TryGetSensitiveUtf8("clientSecret", out string sec).ShouldBeTrue();
                sec.ShouldBe(oidcSecretGen1);
                AssertValueFree(gen1Result.ToString(), rootToken, allowedAppToken, deniedAppToken, oidcSecretGen1, oidcSecretGen2, digestKeyV1);
            }

            // Prove idempotency digest key provider through live DAPR + OpenBao.
            var idempotencyOptions = new IdempotencyAdmissionOptions
            {
                Enabled = true,
                ActiveDigestKeyVersion = "v1",
                ReaderDigestKeyVersions = [],
                DigestKeySource = IdempotencyDigestKeySource.DaprSecret,
                DigestKeySecretStoreName = "openbao",
                DigestKeySecretName = "eventstore/idempotency-digest-keys",
                DigestKeySecretGeneration = "gen-1",
            };
            using var digestProvider = new DaprSecretIdempotencyDigestKeyProvider(allowedProvider, Options.Create(idempotencyOptions));
            using (IdempotencyDigestKeyRing ring = await digestProvider.GetKeyRingAsync().ConfigureAwait(true))
            {
                ring.ActiveVersion.ShouldBe("v1");
            }

            // Prove readiness health check acknowledges gen-1 value-free.
            var healthCheck = new DaprSecretStoreHealthCheck(allowedProvider, Options.Create(providerOptions), Options.Create(idempotencyOptions));
            HealthCheckResult healthGen1 = await healthCheck.CheckHealthAsync(new HealthCheckContext()).ConfigureAwait(true);
            healthGen1.Status.ShouldBe(HealthStatus.Healthy);
            healthGen1.Data["secret:eventstore/oidc-workload-client:generation"].ShouldBe("gen-1");
            AssertValueFree(FormatHealthResult(healthGen1), rootToken, allowedAppToken, deniedAppToken, oidcSecretGen1, oidcSecretGen2, digestKeyV1);

            // 7. Prove planned rotation: publish gen-2 in OpenBao -> advance past maxAge -> consumer swaps atomically & acknowledges gen-2.
            await WriteKvV2SecretAsync(adminHttp, "dapr/eventstore/oidc-workload-client", new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["generation"] = "gen-2",
                ["clientId"] = "eventstore-live-client",
                ["clientSecret"] = oidcSecretGen2,
            }).ConfigureAwait(true);

            fakeTime.Advance(TimeSpan.FromMinutes(3));
            using (SecretRetrievalResult gen2Result = await allowedProvider.GetSecretAsync(oidcDescriptor).ConfigureAwait(true))
            {
                gen2Result.Generation.ShouldBe("gen-2");
                gen2Result.TryGetSensitiveUtf8("clientSecret", out string sec2).ShouldBeTrue();
                sec2.ShouldBe(oidcSecretGen2);
                AssertValueFree(gen2Result.ToString(), rootToken, allowedAppToken, deniedAppToken, oidcSecretGen1, oidcSecretGen2, digestKeyV1);
            }

            HealthCheckResult healthGen2 = await healthCheck.CheckHealthAsync(new HealthCheckContext()).ConfigureAwait(true);
            healthGen2.Status.ShouldBe(HealthStatus.Healthy);
            healthGen2.Data["secret:eventstore/oidc-workload-client:generation"].ShouldBe("gen-2");
            AssertValueFree(FormatHealthResult(healthGen2), rootToken, allowedAppToken, deniedAppToken, oidcSecretGen1, oidcSecretGen2, digestKeyV1);

            // 8. Prove default-deny cross-app rejection: unauthorized-app learns neither value nor key existence.
            using var deniedProvider = new DaprOpenBaoSecretProvider(deniedClient, timeProvider: fakeTime);
            SecretRetrievalException existingSecretDenied = await Should.ThrowAsync<SecretRetrievalException>(
                async () => await deniedProvider.GetSecretAsync(oidcDescriptor).ConfigureAwait(true)).ConfigureAwait(true);
            SecretRetrievalException missingSecretDenied = await Should.ThrowAsync<SecretRetrievalException>(
                async () => await deniedProvider.GetSecretAsync(oidcDescriptor with { LogicalName = "eventstore/does-not-exist" }).ConfigureAwait(true)).ConfigureAwait(true);

            existingSecretDenied.FailureCategory.ShouldBe("access-denied");
            missingSecretDenied.FailureCategory.ShouldBe("access-denied");
            AssertValueFree(existingSecretDenied.ToString(), rootToken, allowedAppToken, deniedAppToken, oidcSecretGen1, oidcSecretGen2, digestKeyV1);
            AssertValueFree(missingSecretDenied.ToString(), rootToken, allowedAppToken, deniedAppToken, oidcSecretGen1, oidcSecretGen2, digestKeyV1);

            // Also verify sidecar logs contain zero secret values or tokens.
            AssertValueFree(allowedStdout.ToString() + allowedStderr, rootToken, allowedAppToken, deniedAppToken, oidcSecretGen1, oidcSecretGen2, digestKeyV1);
            AssertValueFree(deniedStdout.ToString() + deniedStderr, rootToken, allowedAppToken, deniedAppToken, oidcSecretGen1, oidcSecretGen2, digestKeyV1);
        }
        finally
        {
            StopProcess(allowedSidecar);
            StopProcess(deniedSidecar);
            try
            {
                await RunDockerAsync("rm", "-f", containerName).ConfigureAwait(true);
            }
            catch
            {
                // Best-effort container cleanup.
            }

            try
            {
                if (Directory.Exists(tempRoot))
                {
                    Directory.Delete(tempRoot, recursive: true);
                }
            }
            catch
            {
                // Best-effort temp cleanup.
            }
        }
    }

    private static void AssertValueFree(string text, params string[] forbiddenSecrets)
    {
        foreach (string secret in forbiddenSecrets)
        {
            text.ShouldNotContain(secret, customMessage: "Live-sidecar output/diagnostics must remain strictly value-free.");
        }
    }

    private static string FormatHealthResult(HealthCheckResult result)
        => $"{result.Status} {result.Description} " + string.Join(" ", result.Data.Select(static kv => $"{kv.Key}={kv.Value}"));

    private static async Task<string> WaitForOpenBaoHealthAndVersionAsync(HttpClient client)
    {
        DateTimeOffset deadline = DateTimeOffset.UtcNow.AddSeconds(45);
        while (DateTimeOffset.UtcNow < deadline)
        {
            try
            {
                using HttpResponseMessage response = await client.GetAsync("/v1/sys/health").ConfigureAwait(false);
                if (response.IsSuccessStatusCode)
                {
                    string json = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
                    using JsonDocument doc = JsonDocument.Parse(json);
                    if (doc.RootElement.TryGetProperty("version", out JsonElement versionEl))
                    {
                        return versionEl.GetString() ?? throw new InvalidOperationException("OpenBao health response missing version.");
                    }
                }
            }
            catch (HttpRequestException)
            {
                // OpenBao still starting.
            }

            await Task.Delay(250).ConfigureAwait(false);
        }

        throw new TimeoutException("OpenBao container did not become healthy within 45 seconds.");
    }

    private static async Task WriteKvV2SecretAsync(HttpClient client, string path, Dictionary<string, string> data)
    {
        string payload = JsonSerializer.Serialize(new { data });
        using var content = new StringContent(payload, Encoding.UTF8, "application/json");
        using HttpResponseMessage response = await client.PostAsync($"/v1/secret/data/{path}", content).ConfigureAwait(false);
        _ = response.EnsureSuccessStatusCode();
    }

    private static async Task PutPolicyAsync(HttpClient client, string policyName, string hclPolicy)
    {
        string payload = JsonSerializer.Serialize(new { policy = hclPolicy });
        using var content = new StringContent(payload, Encoding.UTF8, "application/json");
        using HttpResponseMessage response = await client.PutAsync($"/v1/sys/policies/acl/{policyName}", content).ConfigureAwait(false);
        _ = response.EnsureSuccessStatusCode();
    }

    private static async Task<string> CreateScopedTokenAsync(HttpClient client, string policyName)
    {
        string payload = JsonSerializer.Serialize(new
        {
            policies = new[] { policyName },
            no_default_policy = true,
            ttl = "10m",
        });
        using var content = new StringContent(payload, Encoding.UTF8, "application/json");
        using HttpResponseMessage response = await client.PostAsync("/v1/auth/token/create", content).ConfigureAwait(false);
        _ = response.EnsureSuccessStatusCode();
        string json = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
        using JsonDocument doc = JsonDocument.Parse(json);
        return doc.RootElement.GetProperty("auth").GetProperty("client_token").GetString()!;
    }

    private static string WriteProtectedFile(string path, string content)
    {
        var options = new FileStreamOptions
        {
            Mode = FileMode.CreateNew,
            Access = FileAccess.Write,
            Share = FileShare.None,
        };
        if (!OperatingSystem.IsWindows())
        {
            options.UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite;
        }

        byte[] bytes = Encoding.UTF8.GetBytes(content);
        try
        {
            using FileStream fs = new(path, options);
            fs.Write(bytes, 0, bytes.Length);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(bytes);
        }

        return path;
    }

    private static void WriteOpenBaoComponent(string path, string vaultAddr, string tokenMountPath, string appId)
    {
        string normalizedMount = tokenMountPath.Replace('\\', '/');
        string yaml = $$"""
            apiVersion: dapr.io/v1alpha1
            kind: Component
            metadata:
              name: openbao
            spec:
              type: secretstores.hashicorp.vault
              version: v1
              metadata:
                - name: vaultAddr
                  value: "{{vaultAddr}}"
                - name: vaultTokenMountPath
                  value: "{{normalizedMount}}"
                - name: skipVerify
                  value: "true"
                - name: enginePath
                  value: "secret"
                - name: vaultKVPrefix
                  value: "dapr"
                - name: vaultKVUsePrefix
                  value: "true"
                - name: vaultValueType
                  value: "map"
            scopes:
              - {{appId}}
            """;
        File.WriteAllText(path, yaml, Encoding.UTF8);
    }

    private static void WriteDependentStateComponent(string path, string appId)
    {
        // Dependent DAPR component initialized via auth.secretStore: openbao + secretKeyRef.
        string yaml = $$"""
            apiVersion: dapr.io/v1alpha1
            kind: Component
            metadata:
              name: dependent-statestore
            auth:
              secretStore: openbao
            spec:
              type: state.in-memory
              version: v1
              metadata:
                - name: keyPrefix
                  secretKeyRef:
                    name: eventstore/dependent-component-secret
                    key: keyPrefixValue
            scopes:
              - {{appId}}
            """;
        File.WriteAllText(path, yaml, Encoding.UTF8);
    }

    private static string WriteSecretScopeConfig(string path, string configName, string[] allowedSecrets)
    {
        var yamlBuilder = new StringBuilder();
        _ = yamlBuilder.AppendLine("apiVersion: dapr.io/v1alpha1");
        _ = yamlBuilder.AppendLine("kind: Configuration");
        _ = yamlBuilder.AppendLine("metadata:");
        _ = yamlBuilder.Append("  name: ").AppendLine(configName);
        _ = yamlBuilder.AppendLine("spec:");
        _ = yamlBuilder.AppendLine("  secrets:");
        _ = yamlBuilder.AppendLine("    scopes:");
        _ = yamlBuilder.AppendLine("      - storeName: openbao");
        _ = yamlBuilder.AppendLine("        defaultAccess: deny");
        if (allowedSecrets.Length == 0)
        {
            _ = yamlBuilder.AppendLine("        allowedSecrets: []");
        }
        else
        {
            _ = yamlBuilder.AppendLine("        allowedSecrets:");
            foreach (string allowed in allowedSecrets)
            {
                _ = yamlBuilder.Append("          - ").AppendLine(allowed);
            }
        }

        _ = yamlBuilder.AppendLine("      - storeName: kubernetes");
        _ = yamlBuilder.AppendLine("        defaultAccess: deny");
        _ = yamlBuilder.AppendLine("        allowedSecrets: []");
        File.WriteAllText(path, yamlBuilder.ToString(), Encoding.UTF8);
        return path;
    }

    private static Process StartDaprd(
        string appId,
        string resourcesPath,
        string configPath,
        int httpPort,
        int grpcPort,
        int internalGrpcPort,
        int metricsPort,
        int profilePort,
        StringBuilder stdout,
        StringBuilder stderr)
    {
        string daprdPath = DaprTestContainerFixture.ResolveDaprdPath();
        var startInfo = new ProcessStartInfo
        {
            FileName = daprdPath,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true,
        };
        startInfo.ArgumentList.Add("--app-id");
        startInfo.ArgumentList.Add(appId);
        startInfo.ArgumentList.Add("--dapr-http-port");
        startInfo.ArgumentList.Add(httpPort.ToString(CultureInfo.InvariantCulture));
        startInfo.ArgumentList.Add("--dapr-grpc-port");
        startInfo.ArgumentList.Add(grpcPort.ToString(CultureInfo.InvariantCulture));
        startInfo.ArgumentList.Add("--dapr-internal-grpc-port");
        startInfo.ArgumentList.Add(internalGrpcPort.ToString(CultureInfo.InvariantCulture));
        startInfo.ArgumentList.Add("--metrics-port");
        startInfo.ArgumentList.Add(metricsPort.ToString(CultureInfo.InvariantCulture));
        startInfo.ArgumentList.Add("--profile-port");
        startInfo.ArgumentList.Add(profilePort.ToString(CultureInfo.InvariantCulture));
        startInfo.ArgumentList.Add("--resources-path");
        startInfo.ArgumentList.Add(resourcesPath);
        startInfo.ArgumentList.Add("--config");
        startInfo.ArgumentList.Add(configPath);
        startInfo.ArgumentList.Add("--log-level");
        startInfo.ArgumentList.Add("warn");

        var process = new Process { StartInfo = startInfo };
        process.OutputDataReceived += (_, e) =>
        {
            if (e.Data is not null)
            {
                lock (stdout)
                {
                    _ = stdout.AppendLine(e.Data);
                }
            }
        };
        process.ErrorDataReceived += (_, e) =>
        {
            if (e.Data is not null)
            {
                lock (stderr)
                {
                    _ = stderr.AppendLine(e.Data);
                }
            }
        };

        _ = process.Start();
        process.BeginOutputReadLine();
        process.BeginErrorReadLine();
        return process;
    }

    private static async Task WaitForDaprdHealthAsync(
        int httpPort,
        Process process,
        StringBuilder stdout,
        StringBuilder stderr)
    {
        using HttpClient http = new();
        DateTimeOffset deadline = DateTimeOffset.UtcNow.AddSeconds(45);
        while (DateTimeOffset.UtcNow < deadline)
        {
            if (process.HasExited)
            {
                throw new InvalidOperationException($"daprd exited prematurely (code {process.ExitCode}).\nstdout:\n{stdout}\nstderr:\n{stderr}");
            }

            try
            {
                using HttpResponseMessage response = await http.GetAsync($"http://127.0.0.1:{httpPort}/v1.0/healthz").ConfigureAwait(false);
                if (response.StatusCode == HttpStatusCode.NoContent || response.IsSuccessStatusCode)
                {
                    return;
                }
            }
            catch (HttpRequestException)
            {
                // Still starting.
            }

            await Task.Delay(250).ConfigureAwait(false);
        }

        throw new TimeoutException($"daprd on port {httpPort} did not become healthy.\nstdout:\n{stdout}\nstderr:\n{stderr}");
    }

    private static async Task RunDockerAsync(params string[] args)
    {
        var startInfo = new ProcessStartInfo
        {
            FileName = "docker",
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true,
        };
        foreach (string arg in args)
        {
            startInfo.ArgumentList.Add(arg);
        }

        using Process process = Process.Start(startInfo)
            ?? throw new InvalidOperationException("Failed to start docker CLI.");
        string stdout = await process.StandardOutput.ReadToEndAsync().ConfigureAwait(false);
        string stderr = await process.StandardError.ReadToEndAsync().ConfigureAwait(false);
        await process.WaitForExitAsync().ConfigureAwait(false);
        if (process.ExitCode != 0)
        {
            throw new InvalidOperationException($"docker {string.Join(' ', args.Take(2))} failed ({process.ExitCode}): {stderr} {stdout}");
        }
    }

    private static int[] ReserveAvailablePorts(int count)
    {
        var listeners = new List<TcpListener>(count);
        int[] ports = new int[count];
        try
        {
            for (int i = 0; i < count; i++)
            {
                var listener = new TcpListener(IPAddress.Loopback, 0);
                listener.Start();
                listeners.Add(listener);
                ports[i] = ((IPEndPoint)listener.LocalEndpoint).Port;
            }
        }
        finally
        {
            foreach (TcpListener listener in listeners)
            {
                listener.Stop();
            }
        }

        return ports;
    }

    private static void StopProcess(Process? process)
    {
        if (process is null)
        {
            return;
        }

        try
        {
            if (!process.HasExited)
            {
                process.Kill(entireProcessTree: true);
                _ = process.WaitForExit(5000);
            }
        }
        catch
        {
            // Best-effort process stop.
        }
        finally
        {
            process.Dispose();
        }
    }
}
