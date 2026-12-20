using System.Reflection;
using System.Text.RegularExpressions;
using System.Xml.Linq;

using Hexalith.EventStore.Admin.Abstractions.Deferred;
using Hexalith.EventStore.Admin.UI.Components;
using Hexalith.EventStore.Admin.UI.Pages;
using Hexalith.EventStore.Contracts.Identity;

using Microsoft.AspNetCore.Components;

namespace Hexalith.EventStore.Admin.UI.Tests.Governance;

/// <summary>
/// Closed-matrix and reflection/source-scan guard enforcing atomic promotion (R3/R15):
/// binds every catalog server verb, route template, UI destination, CLI stub, and doc reference
/// to the real controller attributes and compiled Blazor page routes.
/// </summary>
public class DeferredCapabilityInventoryTests {
    private static readonly string[] ForbiddenDeferredPatterns = [
        "Submit Deferred Request",
        "Deferred by backend",
        "deferred-backup-trigger",
        "deferred-backup-validate",
        "deferred-backup-restore",
        "deferred-backup-import-stream",
        "deferred-compaction",
        "Run Compaction",
    ];

    private static readonly Dictionary<string, Type> ExpectedDestinationPages = new(StringComparer.OrdinalIgnoreCase) {
        ["/backups"] = typeof(Backups),
        ["/compaction"] = typeof(Compaction),
        ["/dapr/health-history"] = typeof(DaprHealthHistory),
        ["/deferred"] = typeof(Deferred),
        ["/settings"] = typeof(Settings),
        ["/snapshots"] = typeof(Snapshots),
    };

    [Fact]
    [Trait("Category", "Governance")]
    public void AdminSourceTree_ContainsNoForbiddenDeferredCopyOrSyntheticOperationIds() {
        string repoRoot = Dw5TestPaths.RepoRoot();
        string[] adminProjectDirs = [
            Path.Combine(repoRoot, "src", "Hexalith.EventStore.Admin.Abstractions"),
            Path.Combine(repoRoot, "src", "Hexalith.EventStore.Admin.Server"),
            Path.Combine(repoRoot, "src", "Hexalith.EventStore.Admin.UI"),
            Path.Combine(repoRoot, "src", "Hexalith.EventStore.Admin.Cli"),
            Path.Combine(repoRoot, "src", "Hexalith.EventStore.Admin.Mcp"),
        ];

        List<string> findings = [];
        foreach (string dir in adminProjectDirs) {
            foreach (string file in EnumerateSourceFiles(dir)) {
                string text = File.ReadAllText(file);
                foreach (string pattern in ForbiddenDeferredPatterns) {
                    if (text.Contains(pattern, StringComparison.Ordinal)) {
                        findings.Add($"{Path.GetRelativePath(repoRoot, file)} contains '{pattern}'");
                    }
                }
            }
        }

        findings.ShouldBeEmpty(
            $"Forbidden deferred UI copy or synthetic operation IDs found: {string.Join("; ", findings)}");
    }

    [Fact]
    [Trait("Category", "Governance")]
    public void HiddenDeferredControls_AreAbsentFromBackupsCompactionAndCommandPalette() {
        string repoRoot = Dw5TestPaths.RepoRoot();
        string backupsSource = File.ReadAllText(Path.Combine(repoRoot, "src", "Hexalith.EventStore.Admin.UI", "Pages", "Backups.razor"));
        string compactionSource = File.ReadAllText(Path.Combine(repoRoot, "src", "Hexalith.EventStore.Admin.UI", "Pages", "Compaction.razor"));
        string storageSource = File.ReadAllText(Path.Combine(repoRoot, "src", "Hexalith.EventStore.Admin.UI", "Pages", "Storage.razor"));

        backupsSource.ShouldNotContain("Create Backup");
        backupsSource.ShouldNotContain("Import Stream");
        backupsSource.ShouldNotContain("Start Restore");
        backupsSource.ShouldNotContain("InputFile");
        backupsSource.ShouldNotContain("I understand this will create restored state");
        backupsSource.ShouldNotContain("ValidateBackupAsync");
        backupsSource.ShouldNotContain("TriggerRestoreAsync");
        backupsSource.ShouldNotContain("TriggerBackupAsync");
        backupsSource.ShouldNotContain("ImportStreamAsync");
        backupsSource.ShouldNotContain("OpenValidateDialog");
        backupsSource.ShouldNotContain("OpenRestoreDialog");
        backupsSource.ShouldNotContain("OpenCreateBackupDialog");
        backupsSource.ShouldNotContain("OpenImportDialog");
        backupsSource.ShouldNotContain("OnValidateConfirm");
        backupsSource.ShouldNotContain("OnRestoreConfirm");
        backupsSource.ShouldNotContain("OnCreateBackupConfirm");
        backupsSource.ShouldNotContain("OnImportConfirm");
        backupsSource.ShouldContain("Export Stream");
        backupsSource.ShouldContain("DeferredOperationBanner");

        compactionSource.ShouldNotContain("Trigger Compaction");
        compactionSource.ShouldContain("DeferredOperationBanner");

        storageSource.ShouldNotContain("Run Compaction");

        string backupCliSource = File.ReadAllText(Path.Combine(repoRoot, "src", "Hexalith.EventStore.Admin.Cli", "Commands", "Backup", "BackupCommand.cs"));
        string[] subcommandAdds = backupCliSource
            .Split('\n')
            .Where(line => line.Contains("Subcommands.Add(", StringComparison.Ordinal))
            .ToArray();
        subcommandAdds.ShouldNotBeEmpty();
        subcommandAdds.ShouldAllBe(line => line.Contains("StubCommands.Create(", StringComparison.Ordinal));
        backupCliSource.ShouldContain("DeferredCapabilityCatalog.CliBackupList");
        backupCliSource.ShouldNotContain("BackupTriggerCommand");
        backupCliSource.ShouldNotContain("BackupValidateCommand");
        backupCliSource.ShouldNotContain("BackupRestoreCommand");
        backupCliSource.ShouldNotContain("BackupImportStreamCommand");

        CommandPaletteCatalog.AllItems.ShouldNotContain(item => DeferredCapabilityCatalog.IsLegacyDeferredRoute(item.Href));
        string[] paletteLabels = CommandPaletteCatalog.AllItems.Select(i => i.Label).ToArray();
        paletteLabels.ShouldNotContain("Backup & Restore");
        paletteLabels.ShouldNotContain("Import Stream");
        paletteLabels.ShouldNotContain("Compaction Manager");
        paletteLabels.ShouldNotContain("Create Backup");
        paletteLabels.ShouldNotContain("Validate Backup");
        paletteLabels.ShouldNotContain("Trigger Compaction");
        paletteLabels.ShouldContain("Export Stream");
        paletteLabels.ShouldContain("Deferred & Backlog");
    }

    [Fact]
    [Trait("Category", "Governance")]
    public void DeferredPage_DeclaresCanonicalRouteAndEveryLegacyDeepLink() {
        string[] compiledRoutes = typeof(Deferred)
            .GetCustomAttributes<RouteAttribute>(inherit: false)
            .Select(r => r.Template)
            .ToArray();

        compiledRoutes.ShouldContain("/deferred");
        foreach (string legacyRoute in DeferredCapabilityCatalog.LegacyDeferredRoutes) {
            compiledRoutes.ShouldContain(legacyRoute);
        }

        string repoRoot = Dw5TestPaths.RepoRoot();
        string deferredSource = File.ReadAllText(Path.Combine(repoRoot, "src", "Hexalith.EventStore.Admin.UI", "Pages", "Deferred.razor"));
        deferredSource.ShouldContain("FluentAccordion");
        deferredSource.ShouldNotContain("<InputFile");
        deferredSource.ShouldNotContain("<FluentButton");
    }

    [Fact]
    [Trait("Category", "Governance")]
    public void AdminResources_PreservesExactCanonicalUnavailableCopy() {
        string repoRoot = Dw5TestPaths.RepoRoot();
        string resxPath = Path.Combine(repoRoot, "src", "Hexalith.EventStore.Admin.UI", "Resources", "AdminResources.resx");
        XDocument document = XDocument.Load(resxPath);

        string? unavailableValue = document.Root?
            .Elements("data")
            .FirstOrDefault(e => string.Equals((string?)e.Attribute("name"), "DeferredUnavailableMessage", StringComparison.Ordinal))?
            .Element("value")?
            .Value;

        unavailableValue.ShouldBe(AdminDeferredOperationProblem.UnavailableDetail);
    }

    [Fact]
    [Trait("Category", "Governance")]
    public void ServerControllersUiRoutesAndDocs_AlignExactlyWithClosedDeferredMatrix() {
        string repoRoot = Dw5TestPaths.RepoRoot();
        string controllersDir = Path.Combine(repoRoot, "src", "Hexalith.EventStore.Admin.Server", "Controllers");
        Dictionary<string, string> controllerCache = new(StringComparer.Ordinal);
        Dictionary<string, string> capabilityConstantNames = new(StringComparer.Ordinal) {
            [DeferredCapabilityCatalog.BackupCreate] = nameof(DeferredCapabilityCatalog.BackupCreate),
            [DeferredCapabilityCatalog.BackupValidate] = nameof(DeferredCapabilityCatalog.BackupValidate),
            [DeferredCapabilityCatalog.BackupRestore] = nameof(DeferredCapabilityCatalog.BackupRestore),
            [DeferredCapabilityCatalog.StreamImport] = nameof(DeferredCapabilityCatalog.StreamImport),
            [DeferredCapabilityCatalog.CompactionTrigger] = nameof(DeferredCapabilityCatalog.CompactionTrigger),
            [DeferredCapabilityCatalog.HealthHistory] = nameof(DeferredCapabilityCatalog.HealthHistory),
        };

        // Collect all actual compiled @page routes in Hexalith.EventStore.Admin.UI
        Dictionary<string, Type> actualBlazorRoutes = typeof(Deferred).Assembly
            .GetTypes()
            .Where(t => typeof(IComponent).IsAssignableFrom(t))
            .SelectMany(t => t.GetCustomAttributes<RouteAttribute>(inherit: false).Select(r => (r.Template, Type: t)))
            .ToDictionary(pair => pair.Template, pair => pair.Type, StringComparer.OrdinalIgnoreCase);

        string apiContracts = File.ReadAllText(Path.Combine(repoRoot, "docs", "brownfield", "api-contracts.md"));
        string componentInventory = File.ReadAllText(Path.Combine(repoRoot, "docs", "brownfield", "component-inventory.md"));
        string notImplementedDoc = File.ReadAllText(Path.Combine(repoRoot, "docs", "reference", "problems", "not-implemented.md"));
        string roadmapDoc = File.ReadAllText(Path.Combine(repoRoot, "docs", "community", "roadmap.md"));
        string nugetPackagesDoc = File.ReadAllText(Path.Combine(repoRoot, "docs", "reference", "nuget-packages.md"));

        // Independent expectations prevent a valid route or page being swapped between capabilities.
        (string Id, string Destination, string Ui, string Server, string Route, string Story, string? Policy, string Artifact)[] expected = [
            ("backup-create", "/backups", "Hidden", "NotImplemented501", "POST /api/v1/admin/backups/{tenantId}", "7.22", "AdminFull", "NFR15"),
            ("backup-validate", "/backups", "Hidden", "NotImplemented501", "POST /api/v1/admin/backups/{backupId}/validate", "7.22", "AdminFull", "NFR15"),
            ("backup-restore", "/backups", "Hidden", "NotImplemented501", "POST /api/v1/admin/backups/{backupId}/restore", "7.22", "AdminFull", "NFR15"),
            ("stream-import", "/backups", "Hidden", "NotImplemented501", "POST /api/v1/admin/backups/import-stream", "7.22", "AdminFull", "NFR15"),
            ("cli-backup-list", "/deferred", "ReadOnly", "NoServerRoute", "None", "7.22", "AdminReadOnly", "AD-35 / NFR15"),
            ("stream-export-streaming", "/deferred", "ReadOnly", "NoServerRoute", "None", "BACKLOG-STREAMING-EXPORT", "AdminFull", "FR34 / BACKLOG-STREAMING-EXPORT"),
            ("compaction-trigger", "/compaction", "Hidden", "NotImplemented501", "POST /api/v1/admin/storage/{tenantId}/compact", "BACKLOG-COMPACTION", "AdminOperator", "NFR15 / BACKLOG-COMPACTION"),
            ("health-history", "/dapr/health-history", "ReadOnly", "ConditionalNotImplemented501", "GET /api/v1/admin/health/dapr/history", "7.19", "AdminReadOnly", "FR34 / NFR15"),
            ("backup-admission", "/deferred", "ReadOnly", "DeferredValidation503", "POST /api/v1/admin/backups/admissions", "22.7c", "AdminFull", "Story 22.7c"),
            ("dashboard-settings", "/settings", "ReadOnly", "NoServerRoute", "None", "7.20", "AdminFull", "UX-DR22"),
            ("stream-export-bounded", "/backups", "Implemented", "Implemented", "POST /api/v1/admin/backups/export-stream", "Implemented", "AdminFull", "FR34"),
            ("manual-snapshot", "/snapshots", "Implemented", "Implemented", "POST /api/v1/admin/storage/{tenantId}/{domain}/{aggregateId}/snapshot", "Implemented", "AdminOperator", "FR34"),
            ("gdpr-1", "/deferred", "PlanningOnly", "NoServerRoute", "None", "7.15", null, "GDPR-1"),
            ("iam-1", "/deferred", "PlanningOnly", "NoServerRoute", "None", "7.16", null, "IAM-1"),
            ("kit-1", "/deferred", "PlanningOnly", "NoServerRoute", "None", "7.17", null, "KIT-1"),
            ("rest-gen-hardening", "/deferred", "PlanningOnly", "NoServerRoute", "None", "7.18", null, "REST-GEN-HARDENING"),
        ];
        DeferredCapabilityCatalog.Entries.Select(e => e.CapabilityId).Order().ShouldBe(expected.Select(e => e.Id).Order());
        foreach (var row in expected) {
            DeferredCapabilityEntry entry = DeferredCapabilityCatalog.GetRequired(row.Id);
            entry.CanonicalDestination.ShouldBe(row.Destination);
            entry.UiDisposition.ToString().ShouldBe(row.Ui);
            entry.ServerDisposition.ToString().ShouldBe(row.Server);
            (entry.ServerRoute is null ? "None" : $"{entry.HttpMethod} {entry.ServerRoute}").ShouldBe(row.Route);
            entry.TrackingStory.ShouldBe(row.Story);
            entry.RequiredPolicy.ShouldBe(row.Policy);
            entry.TrackingArtifact.ShouldBe(row.Artifact);
            apiContracts.ShouldContain($"| `{row.Id}` | `{row.Destination}` | `{row.Ui}` | `{row.Server}` | `{row.Route}` | `{row.Story}` | `{row.Policy ?? "None"}` | `{row.Artifact}` |");
            if (row.Story.StartsWith("BACKLOG-", StringComparison.Ordinal)) {
                roadmapDoc.ShouldContain($"#### {row.Story}");
            }

            // No deferred operational entry may list Story 7.4 as its future owner.
            entry.TrackingStory.ShouldNotBe("7.4", $"Catalog entry '{entry.CapabilityId}' must identify a future owner, not Story 7.4.");

            // Bind every CanonicalDestination to an actual compiled Blazor page route and expected page type.
            actualBlazorRoutes.ShouldContainKey(
                entry.CanonicalDestination,
                $"Catalog destination '{entry.CanonicalDestination}' for '{entry.CapabilityId}' is not a compiled @page route.");
            ExpectedDestinationPages.ShouldContainKey(entry.CanonicalDestination);
            actualBlazorRoutes[entry.CanonicalDestination].ShouldBe(ExpectedDestinationPages[entry.CanonicalDestination]);

            if (entry.ControllerAction is null) {
                entry.ServerRoute.ShouldBeNull();
                entry.HttpMethod.ShouldBeNull();
                continue;
            }

            string[] parts = entry.ControllerAction.Split('.');
            parts.Length.ShouldBe(2, $"Invalid ControllerAction format '{entry.ControllerAction}' for '{entry.CapabilityId}'.");
            string controllerName = parts[0];
            string actionName = parts[1];

            if (!controllerCache.TryGetValue(controllerName, out string? controllerSource)) {
                string controllerPath = Path.Combine(controllersDir, $"{controllerName}.cs");
                File.Exists(controllerPath).ShouldBeTrue($"Controller file '{controllerPath}' not found for '{entry.CapabilityId}'.");
                controllerSource = File.ReadAllText(controllerPath);
                controllerCache[controllerName] = controllerSource;
            }

            (string classAttributes, string actionAttributes, string actionBody) = ExtractControllerActionSections(controllerSource, controllerName, actionName);

            // Bind actual controller [Route] + action [HttpVerb(template)] to catalog HttpMethod and ServerRoute
            string controllerPrefix = ExtractControllerRoutePrefix(classAttributes, controllerName);
            (string actualVerb, string actualTemplate) = ExtractActionHttpBinding(actionAttributes, entry.ControllerAction);
            string actualFullRoute = NormalizeRouteTemplate(controllerPrefix, actualTemplate);

            actualVerb.ShouldBe(entry.HttpMethod, $"HTTP verb mismatch for '{entry.CapabilityId}' ({entry.ControllerAction}).");
            actualFullRoute.ShouldBe(entry.ServerRoute, $"Route template mismatch for '{entry.CapabilityId}' ({entry.ControllerAction}).");

            // Bind server-backed catalog route to docs/brownfield/api-contracts.md
            apiContracts.ShouldContain(
                $"`{entry.HttpMethod} {entry.ServerRoute}`",
                customMessage: $"api-contracts.md must document `{entry.HttpMethod} {entry.ServerRoute}` for '{entry.CapabilityId}'.");

            if (entry.RequiredPolicy is not null) {
                string expectedPolicySymbol = entry.RequiredPolicy switch {
                    "AdminFull" => "AdminAuthorizationPolicies.Admin",
                    "AdminOperator" => "AdminAuthorizationPolicies.Operator",
                    "AdminReadOnly" => "AdminAuthorizationPolicies.ReadOnly",
                    _ => throw new InvalidOperationException($"Unknown RequiredPolicy '{entry.RequiredPolicy}'."),
                };
                string expectedAuthorize = $"[Authorize(Policy = {expectedPolicySymbol})]";
                bool hasPolicy = actionAttributes.Contains(expectedAuthorize, StringComparison.Ordinal)
                    || classAttributes.Contains(expectedAuthorize, StringComparison.Ordinal);
                hasPolicy.ShouldBeTrue($"{entry.ControllerAction} must declare {expectedAuthorize}.");
            }

            if (entry.ServerDisposition is DeferredServerDisposition.NotImplemented501 or DeferredServerDisposition.ConditionalNotImplemented501) {
                actionAttributes.ShouldContain(
                    "StatusCodes.Status501NotImplemented",
                    customMessage: $"{entry.ControllerAction} must advertise HTTP 501.");
                actionAttributes.ShouldContain(
                    "StatusCodes.Status400BadRequest",
                    customMessage: $"{entry.ControllerAction} must advertise HTTP 400.");
                actionBody.ShouldContain(
                    "AdminDeferredOperationResult.Create",
                    customMessage: $"{entry.ControllerAction} must return AdminDeferredOperationResult.Create.");
                actionBody.ShouldContain(
                    $"DeferredCapabilityCatalog.{capabilityConstantNames[entry.CapabilityId]}",
                    customMessage: $"{entry.ControllerAction} must reference DeferredCapabilityCatalog.{capabilityConstantNames[entry.CapabilityId]}.");

                if (entry.ServerDisposition == DeferredServerDisposition.NotImplemented501) {
                    actionAttributes.ShouldContain(
                        "[EventStoreDeferredHttpAction]",
                        customMessage: $"{entry.ControllerAction} must carry [EventStoreDeferredHttpAction].");
                    actionAttributes.ShouldNotContain(
                        "StatusCodes.Status200OK",
                        customMessage: $"{entry.ControllerAction} must not advertise HTTP 200.");
                    actionAttributes.ShouldNotContain(
                        "StatusCodes.Status202Accepted",
                        customMessage: $"{entry.ControllerAction} must not advertise HTTP 202.");
                }
            }
        }

        controllerCache["AdminBackupsController"].ShouldNotContain("errorCode is \"Deferred\"");
        controllerCache["AdminStorageController"].ShouldNotContain("errorCode is \"Deferred\"");

        apiContracts.ShouldContain("DeferredCapabilityCatalog");
        apiContracts.ShouldContain("Unavailable in this release.");
        componentInventory.ShouldContain("DeferredOperationBanner");
        componentInventory.ShouldContain("`/deferred`");
        notImplementedDoc.ShouldContain("Unavailable in this release.");
        notImplementedDoc.ShouldContain("health-history-disabled");
        notImplementedDoc.ShouldNotContain("01J8Z9Y0X1W2V3U4T5S6R7Q8P9");
        Match ulidMatch = Regex.Match(notImplementedDoc, @"X-Correlation-ID:\s*([A-Z0-9]{26})");
        ulidMatch.Success.ShouldBeTrue("not-implemented.md must include a canonical ULID X-Correlation-ID example.");
        MessageIdGrammar.IsValid(ulidMatch.Groups[1].Value, 2).ShouldBeTrue("not-implemented.md correlationId example must be a v2-valid ULID.");
        roadmapDoc.ShouldContain("GDPR-1");
        roadmapDoc.ShouldContain("REST-GEN-HARDENING");
        nugetPackagesDoc.ShouldContain("DeferredCapabilityCatalog");
        nugetPackagesDoc.ShouldContain("AdminDeferredOperationProblem");
        nugetPackagesDoc.ShouldContain("Unavailable in this release.");
    }

    private static string ExtractControllerRoutePrefix(string classAttributes, string controllerName) {
        Match match = Regex.Match(classAttributes, @"\[Route\(""([^""]+)""\)\]");
        match.Success.ShouldBeTrue($"Controller '{controllerName}' must declare [Route(\"...\")].");
        return match.Groups[1].Value;
    }

    private static (string Verb, string Template) ExtractActionHttpBinding(string actionAttributes, string controllerAction) {
        Match match = Regex.Match(actionAttributes, @"\[Http(Get|Post|Put|Delete|Patch)(?:\(""([^""]*)""\))?\]");
        match.Success.ShouldBeTrue($"Action '{controllerAction}' must declare an [Http*] verb attribute.");
        return (match.Groups[1].Value.ToUpperInvariant(), match.Groups[2].Success ? match.Groups[2].Value : string.Empty);
    }

    private static string NormalizeRouteTemplate(string prefix, string template) {
        string combined = "/" + prefix.Trim('/');
        if (!string.IsNullOrEmpty(template)) {
            string stripped = StripRouteConstraints(template).Trim('/');
            combined += "/" + stripped;
        }

        return combined;
    }

    private static string StripRouteConstraints(string template) {
        System.Text.StringBuilder result = new();
        int i = 0;
        while (i < template.Length) {
            if (template[i] != '{') {
                _ = result.Append(template[i++]);
                continue;
            }

            int end = i + 1;
            while (end < template.Length && template[end] is not (':' or '}')) {
                end++;
            }

            string name = template[(i + 1)..end];
            if (end < template.Length && template[end] == ':') {
                int depth = 0;
                end++;
                while (end < template.Length && !(template[end] == '}' && depth == 0)) {
                    if (template[end] == '(') {
                        depth++;
                    }
                    else if (template[end] == ')') {
                        depth--;
                    }

                    end++;
                }
            }

            _ = result.Append('{').Append(name).Append('}');
            i = end + 1;
        }

        return result.ToString();
    }

    private static (string ClassAttributes, string ActionAttributes, string ActionBody) ExtractControllerActionSections(
        string controllerSource,
        string controllerName,
        string actionName) {
        string classSignature = $"public class {controllerName}";
        int classIndex = controllerSource.IndexOf(classSignature, StringComparison.Ordinal);
        classIndex.ShouldBeGreaterThanOrEqualTo(0, $"Class declaration '{classSignature}' not found.");
        string classAttributes = controllerSource[..classIndex];

        string methodSignature = $"public async Task<IActionResult> {actionName}(";
        int methodIndex = controllerSource.IndexOf(methodSignature, classIndex, StringComparison.Ordinal);
        methodIndex.ShouldBeGreaterThan(classIndex, $"Action '{controllerName}.{actionName}' not found.");

        int attrStart = controllerSource.LastIndexOf("/// <summary>", methodIndex, StringComparison.Ordinal);
        attrStart.ShouldBeGreaterThan(classIndex, $"Attribute section for '{controllerName}.{actionName}' not found.");
        string actionAttributes = controllerSource[attrStart..methodIndex];

        int bodyOpen = controllerSource.IndexOf('{', methodIndex);
        bodyOpen.ShouldBeGreaterThan(methodIndex, $"Method body for '{controllerName}.{actionName}' not found.");

        int depth = 0;
        int bodyClose = -1;
        for (int i = bodyOpen; i < controllerSource.Length; i++) {
            if (controllerSource[i] == '{') {
                depth++;
            }
            else if (controllerSource[i] == '}') {
                depth--;
                if (depth == 0) {
                    bodyClose = i;
                    break;
                }
            }
        }

        bodyClose.ShouldBeGreaterThan(bodyOpen, $"Closing brace for '{controllerName}.{actionName}' not found.");
        string actionBody = controllerSource[bodyOpen..(bodyClose + 1)];
        return (classAttributes, actionAttributes, actionBody);
    }

    private static IEnumerable<string> EnumerateSourceFiles(string root) {
        EnumerationOptions options = new() {
            RecurseSubdirectories = true,
            AttributesToSkip = FileAttributes.ReparsePoint | FileAttributes.Hidden,
            IgnoreInaccessible = true,
        };

        foreach (string file in Directory.EnumerateFiles(root, "*.*", options)) {
            string normalized = file.Replace('\\', '/');
            if (normalized.Contains("/bin/", StringComparison.Ordinal)
                || normalized.Contains("/obj/", StringComparison.Ordinal)
                || normalized.Contains("/.artifacts/", StringComparison.Ordinal)) {
                continue;
            }

            if (file.EndsWith(".cs", StringComparison.OrdinalIgnoreCase)
                || file.EndsWith(".razor", StringComparison.OrdinalIgnoreCase)
                || file.EndsWith(".resx", StringComparison.OrdinalIgnoreCase)) {
                yield return file;
            }
        }
    }
}
