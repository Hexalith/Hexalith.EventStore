using System.Xml.Linq;

using Hexalith.EventStore.Admin.Abstractions.Deferred;
using Hexalith.EventStore.Admin.UI.Components;

namespace Hexalith.EventStore.Admin.UI.Tests.Governance;

/// <summary>
/// Closed-matrix and source-scan guard enforcing atomic promotion (R3/R15):
/// fails if a 501 is removed, a hidden control is re-enabled, a synthetic deferred ID returns,
/// or copy/docs drift without updating catalog, server, UI, and docs together.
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
        backupCliSource.ShouldNotContain("BackupTriggerCommand");
        backupCliSource.ShouldNotContain("BackupValidateCommand");
        backupCliSource.ShouldNotContain("BackupRestoreCommand");
        backupCliSource.ShouldNotContain("BackupImportStreamCommand");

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
        string repoRoot = Dw5TestPaths.RepoRoot();
        string deferredSource = File.ReadAllText(Path.Combine(repoRoot, "src", "Hexalith.EventStore.Admin.UI", "Pages", "Deferred.razor"));

        deferredSource.ShouldContain("@page \"/deferred\"");
        foreach (string legacyRoute in DeferredCapabilityCatalog.LegacyDeferredRoutes) {
            deferredSource.ShouldContain($"@page \"{legacyRoute}\"");
        }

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
    public void ServerControllersAndDocs_AlignWithClosedDeferredMatrix() {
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

        foreach (DeferredCapabilityEntry entry in DeferredCapabilityCatalog.Entries) {
            if (entry.ControllerAction is null) {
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

        string apiContracts = File.ReadAllText(Path.Combine(repoRoot, "docs", "brownfield", "api-contracts.md"));
        string componentInventory = File.ReadAllText(Path.Combine(repoRoot, "docs", "brownfield", "component-inventory.md"));
        string notImplementedDoc = File.ReadAllText(Path.Combine(repoRoot, "docs", "reference", "problems", "not-implemented.md"));
        string roadmapDoc = File.ReadAllText(Path.Combine(repoRoot, "docs", "community", "roadmap.md"));
        string nugetPackagesDoc = File.ReadAllText(Path.Combine(repoRoot, "docs", "reference", "nuget-packages.md"));

        apiContracts.ShouldContain("DeferredCapabilityCatalog");
        apiContracts.ShouldContain("Unavailable in this release.");
        componentInventory.ShouldContain("DeferredOperationBanner");
        componentInventory.ShouldContain("`/deferred`");
        notImplementedDoc.ShouldContain("Unavailable in this release.");
        notImplementedDoc.ShouldContain("health-history-disabled");
        roadmapDoc.ShouldContain("GDPR-1");
        roadmapDoc.ShouldContain("REST-GEN-HARDENING");
        nugetPackagesDoc.ShouldContain("DeferredCapabilityCatalog");
        nugetPackagesDoc.ShouldContain("AdminDeferredOperationProblem");
        nugetPackagesDoc.ShouldContain("Unavailable in this release.");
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
