using System.Reflection;
using System.Xml.Linq;

using Hexalith.EventStore.Admin.UI.Routing;
using Hexalith.FrontComposer.Contracts.Registration;

using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Mvc;

namespace Hexalith.EventStore.Admin.UI.Tests.Governance;

/// <summary>
/// Enforces Story 7.14 R1 / R14 / AD-4 / AD-9 / AD-11 / AD-21 architectural governance on
/// <c>Hexalith.EventStore.Admin.UI</c>: single UI host identity, catalog-authoritative FrontComposer
/// family wiring, zero MVC controllers, zero direct actor/state calls, zero duplicate providers,
/// and zero legacy parallel navigation.
/// </summary>
public class AdminUiCompositionGovernanceTests {
    [Fact]
    [Trait("Category", "Governance")]
    public void AdminUiAssembly_HasZeroMvcControllers_AndZeroLegacyNavMenu() {
        Assembly uiAssembly = typeof(Hexalith.EventStore.Admin.UI.Pages.Index).Assembly;

        Type[] controllers = uiAssembly.GetTypes()
            .Where(static t => typeof(ControllerBase).IsAssignableFrom(t)
                || t.GetCustomAttribute<ApiControllerAttribute>() is not null)
            .ToArray();
        controllers.ShouldBeEmpty("Interactive Admin.UI must not host MVC command/query controllers (AD-4, R1, R14).");

        Type[] legacyNavMenus = uiAssembly.GetTypes()
            .Where(static t => typeof(IComponent).IsAssignableFrom(t)
                && string.Equals(t.Name, "NavMenu", StringComparison.OrdinalIgnoreCase))
            .ToArray();
        legacyNavMenus.ShouldBeEmpty("Legacy flat NavMenu must be retired after migrating to FrontComposerShell + FcPageTabs.");
    }

    [Fact]
    [Trait("Category", "Governance")]
    public void AdminUiPagesAndComponents_ContainNoDirectActorOrDaprStateCalls() {
        string repoRoot = Dw5TestPaths.RepoRoot();
        string uiRoot = Path.Combine(repoRoot, "src", "Hexalith.EventStore.Admin.UI");
        string[] forbiddenPatterns =
        [
            "ActorProxy.Create",
            "IActorStateManager",
            "SaveStateAsync",
            "GetStateAsync",
            "DeleteStateAsync",
            "InvokeMethodAsync<",
        ];

        List<string> findings = [];
        foreach (string subDir in new[] { "Pages", "Components", "Layout", "Routing" }) {
            string dir = Path.Combine(uiRoot, subDir);
            if (!Directory.Exists(dir)) {
                continue;
            }

            foreach (string file in Directory.EnumerateFiles(dir, "*.*", SearchOption.AllDirectories)) {
                if (!file.EndsWith(".razor", StringComparison.OrdinalIgnoreCase)
                    && !file.EndsWith(".cs", StringComparison.OrdinalIgnoreCase)) {
                    continue;
                }

                string content = File.ReadAllText(file);
                foreach (string pattern in forbiddenPatterns) {
                    if (content.Contains(pattern, StringComparison.Ordinal)) {
                        findings.Add($"{Path.GetRelativePath(repoRoot, file)} contains '{pattern}'");
                    }
                }
            }
        }

        findings.ShouldBeEmpty($"Forbidden direct actor/state/DAPR calls in Admin UI presentation code: {string.Join("; ", findings)}");
    }

    [Fact]
    [Trait("Category", "Governance")]
    public void FrontComposerReferences_AreCatalogAuthoritativeFamily_WithNoLocalVersionOverride() {
        string repoRoot = Dw5TestPaths.RepoRoot();
        string buildPropsPath = Path.Combine(repoRoot, "Directory.Build.props");
        string buildProps = File.ReadAllText(buildPropsPath);
        string csprojPath = Path.Combine(repoRoot, "src", "Hexalith.EventStore.Admin.UI", "Hexalith.EventStore.Admin.UI.csproj");
        string csprojText = File.ReadAllText(csprojPath);

        buildProps.ShouldContain("HexalithFrontComposerRoot");
        buildProps.ShouldContain("HexalithFrontComposerFromSource");
        XDocument.Load(buildPropsPath).Descendants("HexalithFrontComposerVersion").ShouldBeEmpty(
            "Directory.Build.props must not define a local HexalithFrontComposerVersion override (AD-11).");

        string rootPackagesPath = Path.Combine(repoRoot, "Directory.Packages.props");
        if (File.Exists(rootPackagesPath)) {
            File.ReadAllText(rootPackagesPath).ShouldNotContain("HexalithFrontComposer");
        }

        XDocument csproj = XDocument.Load(csprojPath);
        csproj.Descendants("ContainerRepository").Single().Value.ShouldBe("eventstore-admin-ui");

        string[] expectedFamily =
        [
            "Hexalith.FrontComposer.Contracts",
            "Hexalith.FrontComposer.Contracts.UI",
            "Hexalith.FrontComposer.Shell",
        ];

        foreach (string packageId in expectedFamily) {
            XElement pkgRef = csproj.Descendants("PackageReference")
                .Single(e => string.Equals((string?)e.Attribute("Include"), packageId, StringComparison.Ordinal));
            pkgRef.Attribute("Version").ShouldBeNull($"Local version override forbidden for '{packageId}' (AD-11).");
            ((string?)pkgRef.Attribute("Condition")).ShouldBe("'$(HexalithFrontComposerFromSource)' != 'true'");

            XElement projRef = csproj.Descendants("ProjectReference")
                .Single(e => ((string?)e.Attribute("Include"))?.EndsWith($"{packageId}.csproj", StringComparison.Ordinal) == true);
            ((string?)projRef.Attribute("Condition")).ShouldBe("'$(HexalithFrontComposerFromSource)' == 'true'");
        }

        csprojText.ShouldNotContain(".dll");
    }

    [Fact]
    [Trait("Category", "Governance")]
    public void AppAndMainLayout_DoNotDuplicateFluentProviders() {
        string repoRoot = Dw5TestPaths.RepoRoot();
        string appRazor = File.ReadAllText(Path.Combine(repoRoot, "src", "Hexalith.EventStore.Admin.UI", "Components", "App.razor"));
        string mainLayout = File.ReadAllText(Path.Combine(repoRoot, "src", "Hexalith.EventStore.Admin.UI", "Layout", "MainLayout.razor"));

        appRazor.ShouldNotContain("<FluentProviders");
        mainLayout.ShouldNotContain("<FluentProviders");
        appRazor.ShouldContain("_content/Hexalith.FrontComposer.Shell/Hexalith.FrontComposer.Shell.bundle.scp.css");
    }

    [Fact]
    [Trait("Category", "Governance")]
    public void DomainRegistration_RegistersExactlyOneEventStoreAdminModule() {
        CapturingFrontComposerRegistry registry = new();

        EventStoreAdminDomainRegistration.RegisterDomain(registry);

        DomainManifest manifest = registry.Manifests.ShouldHaveSingleItem();
        manifest.BoundedContext.ShouldBe("event-store-admin");
        manifest.Name.ShouldBe("Event Store Admin");
        manifest.Projections.ShouldBeEmpty();
        manifest.Commands.ShouldBeEmpty();

        FrontComposerNavEntry entry = registry.NavEntries.ShouldHaveSingleItem();
        entry.BoundedContext.ShouldBe("event-store-admin");
        entry.Title.ShouldBe("Event Store Admin");
        entry.Href.ShouldBe("/");
    }
}
