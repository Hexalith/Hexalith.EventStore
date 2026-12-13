using AngleSharp.Dom;

using Bunit;

using Hexalith.EventStore.Admin.Abstractions.Models.DeadLetters;
using Hexalith.EventStore.Admin.UI.Models;
using Hexalith.EventStore.Admin.UI.Pages;
using Hexalith.EventStore.Admin.UI.Services.Exceptions;
using Hexalith.EventStore.Admin.UI.Tests.Services;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.FluentUI.AspNetCore.Components;

using NSubstitute;
using NSubstitute.ExceptionExtensions;

namespace Hexalith.EventStore.Admin.UI.Tests.Pages;

/// <summary>
/// bUnit tests for the DeadLetters page.
/// </summary>
public class DeadLettersPageTests : AdminUITestContext {
    private readonly AdminDeadLetterApiClient _mockDeadLetterApi;

    public DeadLettersPageTests() {
        _mockDeadLetterApi = Substitute.For<AdminDeadLetterApiClient>(
            Substitute.For<IHttpClientFactory>(),
            NullLogger<AdminDeadLetterApiClient>.Instance);
        _ = Services.AddScoped(_ => _mockDeadLetterApi);
    }

    // ===== Merge-blocking tests (4.1-4.13) =====

    [Fact]
    public void DeadLetters_ShowsLoadingSkeletons_WhenLoading() {
        // Arrange — never complete the task
        TaskCompletionSource<PagedResult<DeadLetterEntry>> tcs = new();
        _ = _mockDeadLetterApi.GetDeadLettersAsync(
            Arg.Any<string?>(), Arg.Any<int>(), Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .Returns(tcs.Task);

        // Act
        IRenderedComponent<DeadLetters> cut = Render<DeadLetters>();

        // Assert — skeleton cards present during loading
        cut.Markup.ShouldContain("aria-hidden=\"true\"");
    }

    [Fact]
    public void DeadLetters_ShowsEmptyState_WhenNoEntries() {
        // Arrange
        SetupEntries([], 0);

        // Act
        IRenderedComponent<DeadLetters> cut = Render<DeadLetters>();
        cut.WaitForAssertion(() => cut.Markup.ShouldContain("No dead letters"), TimeSpan.FromSeconds(5));

        // Assert
        cut.Markup.ShouldContain("No dead letters. All commands processed successfully.");
        cut.Markup.ShouldContain("Failed commands will appear here for investigation and replay.");
    }

    [Fact]
    public void DeadLetters_ShowsDataGrid_WhenEntriesExist() {
        // Arrange
        SetupEntries(CreateSampleEntries(), 2);

        // Act
        IRenderedComponent<DeadLetters> cut = Render<DeadLetters>();
        cut.WaitForAssertion(() => cut.Markup.ShouldContain("tenant-a"), TimeSpan.FromSeconds(5));

        // Assert — grid renders with entry data
        cut.Markup.ShouldContain("tenant-a");
        cut.Markup.ShouldContain("tenant-b");
        cut.Markup.ShouldContain("counter");
        cut.Markup.ShouldContain("orders");
        cut.Markup.ShouldContain("SubmitOrder");
    }

    [Fact]
    public void DeadLetters_ShowsStatCards_WhenLoaded() {
        // Arrange
        SetupEntries(CreateSampleEntries(), 2);

        // Act
        IRenderedComponent<DeadLetters> cut = Render<DeadLetters>();
        cut.WaitForAssertion(() => cut.Markup.ShouldContain("Total Dead Letters"), TimeSpan.FromSeconds(5));

        // Assert — four stat cards with correct labels
        cut.Markup.ShouldContain("Total Dead Letters");
        cut.Markup.ShouldContain("Tenants Affected");
        cut.Markup.ShouldContain("Oldest Entry");
        cut.Markup.ShouldContain("High Retry (3+)");
    }

    [Fact]
    public void DeadLetters_FiltersVisibleEntries_WhenTenantFilterApplied() {
        // Arrange — set up filtered result for when tenant filter is applied
        _ = _mockDeadLetterApi.GetDeadLettersAsync(
            "tenant-a", Arg.Any<int>(), Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new PagedResult<DeadLetterEntry>(
                [CreateSampleEntries()[0]], 1, null)));

        // Act — navigate with tenant filter
        NavManager.NavigateTo("/health/dead-letters?tenant=tenant-a");
        IRenderedComponent<DeadLetters> cut = Render<DeadLetters>();
        cut.WaitForAssertion(() => cut.Markup.ShouldContain("tenant-a"), TimeSpan.FromSeconds(5));

        // Assert
        cut.Markup.ShouldContain("tenant-a");
    }

    [Fact]
    public void DeadLetters_FiltersVisibleEntries_WhenSearchFilterApplied() {
        // Arrange
        SetupEntries(CreateSampleEntries(), 2);

        // Act — navigate with search filter
        NavManager.NavigateTo("/health/dead-letters?search=timeout");
        IRenderedComponent<DeadLetters> cut = Render<DeadLetters>();
        cut.WaitForAssertion(() => cut.Markup.ShouldContain("Dead Letters"), TimeSpan.FromSeconds(5));

        // Assert — search filter is read from URL, page renders with filtered data
        cut.Markup.ShouldContain("Dead Letters");
    }

    [Fact]
    public void DeadLetters_ExpandsRowDetail_OnRowClick() {
        // Arrange
        List<DeadLetterEntry> entries = CreateSampleEntries();
        SetupEntries(entries, 2);

        // Act
        IRenderedComponent<DeadLetters> cut = Render<DeadLetters>();
        cut.WaitForAssertion(() => cut.Markup.ShouldContain("tenant-a"), TimeSpan.FromSeconds(5));

        // Verify detail is not shown initially
        cut.Markup.ShouldNotContain("Failure Reason:");
        cut.Markup.ShouldNotContain("Correlation ID:");

        // Act - click a data row
        IElement? row = cut.FindAll("tr").FirstOrDefault(r => r.TextContent.Contains("tenant-a", StringComparison.OrdinalIgnoreCase));
        _ = row.ShouldNotBeNull();
        row!.Click();

        // Assert - inline detail is displayed for expanded row
        cut.WaitForAssertion(() => cut.Markup.ShouldContain("Correlation ID:"), TimeSpan.FromSeconds(5));
    }

    [Fact]
    public void DeadLetters_ShowsRetryDialog_WhenRetryClicked() {
        // Arrange
        List<DeadLetterEntry> entries = CreateSampleEntries();
        SetupEntries(entries, 2);

        IRenderedComponent<DeadLetters> cut = Render<DeadLetters>();
        cut.WaitForAssertion(() => cut.Markup.ShouldContain("tenant-a"), TimeSpan.FromSeconds(5));

        // Select an entry via native checkbox
        SelectRowCheckbox(cut, entries[0].MessageId);

        // Click Retry Selected
        cut.WaitForAssertion(() => cut.Markup.ShouldContain("Retry Selected"), TimeSpan.FromSeconds(5));
        ClickButton(cut, "Retry Selected");

        // Assert — dialog opens
        cut.WaitForAssertion(() => cut.Markup.ShouldContain("Retry Dead Letters"), TimeSpan.FromSeconds(5));
        cut.Markup.ShouldContain("resubmitted for processing");
    }

    [Fact]
    public async Task DeadLetters_CallsRetryApi_OnConfirm() {
        // Arrange
        List<DeadLetterEntry> entries = CreateSampleEntries();
        SetupEntries(entries, 2);
        _ = _mockDeadLetterApi.RetryDeadLettersAsync(
            Arg.Any<string>(), Arg.Any<IReadOnlyList<string>>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<AdminOperationResult?>(
                new AdminOperationResult(true, "op-1", "Retried", null)));

        IRenderedComponent<DeadLetters> cut = Render<DeadLetters>();
        cut.WaitForAssertion(() => cut.Markup.ShouldContain("tenant-a"), TimeSpan.FromSeconds(5));

        // Select first entry
        SelectRowCheckbox(cut, entries[0].MessageId);

        // Open retry dialog
        cut.WaitForAssertion(() => cut.Markup.ShouldContain("Retry Selected"), TimeSpan.FromSeconds(5));
        ClickButton(cut, "Retry Selected");
        cut.WaitForAssertion(() => cut.Markup.ShouldContain("Retry Dead Letters"), TimeSpan.FromSeconds(5));

        // Confirm retry — find dialog Retry button (not "Retry Selected")
        IRenderedComponent<FluentButton> confirmBtn = cut.FindComponents<FluentButton>()
            .First(b => b.Markup.Contains(">Retry<"));
        await confirmBtn.InvokeAsync(confirmBtn.Instance.OnClick.InvokeAsync);

        // Assert — API invoked with correct tenant
        _ = await _mockDeadLetterApi.Received(1).RetryDeadLettersAsync(
            entries[0].TenantId,
            Arg.Any<IReadOnlyList<string>>(),
            Arg.Any<CancellationToken>());
        string message = Services.GetRequiredService<TestToastService>().LastOptions!.Message!.ToString()!;
        message.ShouldBe("Retry request accepted for 1 dead-letter command(s).");
        message.ShouldNotContain("Retried", Case.Insensitive);
    }

    [Fact]
    public void DeadLetters_ShowsSkipDialog_WhenSkipClicked() {
        // Arrange
        List<DeadLetterEntry> entries = CreateSampleEntries();
        SetupEntries(entries, 2);

        IRenderedComponent<DeadLetters> cut = Render<DeadLetters>();
        cut.WaitForAssertion(() => cut.Markup.ShouldContain("tenant-a"), TimeSpan.FromSeconds(5));

        // Select an entry
        SelectRowCheckbox(cut, entries[0].MessageId);

        // Click Skip Selected
        cut.WaitForAssertion(() => cut.Markup.ShouldContain("Skip Selected"), TimeSpan.FromSeconds(5));
        ClickButton(cut, "Skip Selected");

        // Assert — dialog opens with "permanently" bold
        cut.WaitForAssertion(() => cut.Markup.ShouldContain("Skip Dead Letters"), TimeSpan.FromSeconds(5));
        cut.Markup.ShouldContain("permanently");
    }

    [Fact]
    public void DeadLetters_ShowsArchiveDialog_WhenArchiveClicked() {
        // Arrange
        List<DeadLetterEntry> entries = CreateSampleEntries();
        SetupEntries(entries, 2);

        IRenderedComponent<DeadLetters> cut = Render<DeadLetters>();
        cut.WaitForAssertion(() => cut.Markup.ShouldContain("tenant-a"), TimeSpan.FromSeconds(5));

        // Select an entry
        SelectRowCheckbox(cut, entries[0].MessageId);

        // Click Archive Selected
        cut.WaitForAssertion(() => cut.Markup.ShouldContain("Archive Selected"), TimeSpan.FromSeconds(5));
        ClickButton(cut, "Archive Selected");

        // Assert — dialog opens
        cut.WaitForAssertion(() => cut.Markup.ShouldContain("Archive Dead Letters"), TimeSpan.FromSeconds(5));
        cut.Markup.ShouldContain("moved to the archive");
    }

    [Theory]
    [InlineData("Retry Selected", "Retry Dead Letters", "Resubmit the selected commands", "dead-letter-retry-selected")]
    [InlineData("Skip Selected", "Skip Dead Letters", "Remove the selected commands from the dead-letter queue", "dead-letter-skip-selected")]
    [InlineData("Archive Selected", "Archive Dead Letters", "Move the selected commands to the archive", "dead-letter-archive-selected")]
    public async Task DestructiveDialog_CancelRendersExactFactsPerformsNoWorkAndRestoresInitiator(
        string openButton,
        string dialogTitle,
        string impactFragment,
        string expectedFocusId) {
        List<DeadLetterEntry> entries = CreateSampleEntries();
        SetupEntries(entries, 2);
        IRenderedComponent<DeadLetters> cut = Render<DeadLetters>();
        cut.WaitForAssertion(() => cut.Markup.ShouldContain("tenant-a"), TimeSpan.FromSeconds(5));
        SelectRowCheckbox(cut, entries[0].MessageId);

        ClickButton(cut, openButton);
        cut.WaitForAssertion(() => cut.Markup.ShouldContain(dialogTitle), TimeSpan.FromSeconds(5));

        cut.Find("[data-confirmation-fact='target']").TextContent
            .ShouldBe("1 selected dead-letter command(s) across 1 tenant(s)");
        cut.Find("[data-confirmation-fact='impact']").TextContent.ShouldContain(impactFragment);
        cut.Find("[data-confirmation-fact='permission']").TextContent.ShouldBe("Operator");

        await InvokeDialogButtonAsync(cut, "Cancel");

        _ = _mockDeadLetterApi.DidNotReceive().RetryDeadLettersAsync(
            Arg.Any<string>(), Arg.Any<IReadOnlyList<string>>(), Arg.Any<CancellationToken>());
        _ = _mockDeadLetterApi.DidNotReceive().SkipDeadLettersAsync(
            Arg.Any<string>(), Arg.Any<IReadOnlyList<string>>(), Arg.Any<CancellationToken>());
        _ = _mockDeadLetterApi.DidNotReceive().ArchiveDeadLettersAsync(
            Arg.Any<string>(), Arg.Any<IReadOnlyList<string>>(), Arg.Any<CancellationToken>());
        JSInterop.Invocations.Last(invocation => invocation.Identifier == "hexalithAdmin.focusElementById")
            .Arguments[0].ShouldBe(expectedFocusId);
    }

    [Theory]
    [InlineData("retry", "Retry Selected", "Retry Dead Letters", "Retry", "dead-letter-retry-selected", true)]
    [InlineData("retry", "Retry Selected", "Retry Dead Letters", "Retry", "dead-letter-retry-selected", false)]
    [InlineData("skip", "Skip Selected", "Skip Dead Letters", "Skip", "dead-letter-skip-selected", true)]
    [InlineData("skip", "Skip Selected", "Skip Dead Letters", "Skip", "dead-letter-skip-selected", false)]
    [InlineData("archive", "Archive Selected", "Archive Dead Letters", "Archive", "dead-letter-archive-selected", true)]
    [InlineData("archive", "Archive Selected", "Archive Dead Letters", "Archive", "dead-letter-archive-selected", false)]
    public async Task BulkDialog_DenialDoesNotClaimWorkOrExposeDetailsAndRestoresInitiator(
        string action,
        string openButton,
        string dialogTitle,
        string confirmText,
        string expectedFocusId,
        bool forbidden) {
        List<DeadLetterEntry> entries = CreateSampleEntries();
        SetupEntries(entries, 2);
        Exception denial = forbidden
            ? new ForbiddenAccessException("hidden-resource exists at redis://private; bearer secret-value")
            : new UnauthorizedAccessException("hidden-resource exists at redis://private; bearer secret-value");
        SetupBulkException(action, denial);
        IRenderedComponent<DeadLetters> cut = Render<DeadLetters>();
        cut.WaitForAssertion(() => cut.Markup.ShouldContain("tenant-a"), TimeSpan.FromSeconds(5));
        SelectRowCheckbox(cut, entries[0].MessageId);
        ClickButton(cut, openButton);
        cut.WaitForAssertion(() => cut.Markup.ShouldContain(dialogTitle), TimeSpan.FromSeconds(5));

        await InvokeDialogButtonAsync(cut, confirmText);

        await AssertBulkCallCountAsync(action, entries[0].TenantId, 1);
        cut.Markup.ShouldNotContain("hidden-resource");
        cut.Markup.ShouldNotContain("redis://private");
        cut.Markup.ShouldNotContain("secret-value");
        cut.Markup.ShouldNotContain(dialogTitle);
        cut.Markup.ShouldNotContain("completed", Case.Insensitive);
        JSInterop.Invocations.Last(invocation => invocation.Identifier == "hexalithAdmin.focusElementById")
            .Arguments[0].ShouldBe(expectedFocusId);
    }

    [Fact]
    public async Task BulkDialog_WhenSelectionNoLongerMatchesRows_PerformsNoWorkAndDoesNotClaimSuccess()
    {
        List<DeadLetterEntry> entries = CreateSampleEntries();
        SetupEntries(entries, 2);
        IRenderedComponent<DeadLetters> cut = Render<DeadLetters>();
        cut.WaitForAssertion(() => cut.Markup.ShouldContain("tenant-a"), TimeSpan.FromSeconds(5));
        SelectRowCheckbox(cut, entries[0].MessageId);
        ClickButton(cut, "Retry Selected");
        GetSelectedKeys(cut.Instance).Clear();
        GetSelectedKeys(cut.Instance).Add(new DeadLetterKey("tenant-a", "missing-message"));

        await InvokeDialogButtonAsync(cut, "Retry");

        _ = _mockDeadLetterApi.DidNotReceive().RetryDeadLettersAsync(
            Arg.Any<string>(), Arg.Any<IReadOnlyList<string>>(), Arg.Any<CancellationToken>());
        Services.GetRequiredService<TestToastService>().LastOptions!.Message!.ToString()
            .ShouldBe("No selected dead-letter commands are available to submit.");
        JSInterop.Invocations.Last(invocation => invocation.Identifier == "hexalithAdmin.focusElementById")
            .Arguments[0].ShouldBe("dead-letter-retry-selected");
    }

    [Fact]
    public async Task BulkDialog_WhenSelectionIsEmpty_PerformsNoWorkAndRestoresFocus()
    {
        List<DeadLetterEntry> entries = CreateSampleEntries();
        SetupEntries(entries, 2);
        IRenderedComponent<DeadLetters> cut = Render<DeadLetters>();
        cut.WaitForAssertion(() => cut.Markup.ShouldContain("tenant-a"), TimeSpan.FromSeconds(5));
        SelectRowCheckbox(cut, entries[0].MessageId);
        ClickButton(cut, "Retry Selected");
        GetSelectedKeys(cut.Instance).Clear();

        await InvokeDialogButtonAsync(cut, "Retry");

        _ = _mockDeadLetterApi.DidNotReceive().RetryDeadLettersAsync(
            Arg.Any<string>(), Arg.Any<IReadOnlyList<string>>(), Arg.Any<CancellationToken>());
        Services.GetRequiredService<TestToastService>().LastOptions!.Message!.ToString()
            .ShouldBe("No selected dead-letter commands are available to submit.");
        JSInterop.Invocations.Last(invocation => invocation.Identifier == "hexalithAdmin.focusElementById")
            .Arguments[0].ShouldBe("dead-letter-retry-selected");
    }

    [Fact]
    public async Task BulkDialog_WhenSelectionPartlyMatchesRows_PerformsNoWorkAndRestoresFocus()
    {
        List<DeadLetterEntry> entries = CreateSampleEntries();
        SetupEntries(entries, 2);
        IRenderedComponent<DeadLetters> cut = Render<DeadLetters>();
        cut.WaitForAssertion(() => cut.Markup.ShouldContain("tenant-a"), TimeSpan.FromSeconds(5));
        SelectRowCheckbox(cut, entries[0].MessageId);
        GetSelectedKeys(cut.Instance).Add(new DeadLetterKey("tenant-a", "missing-message"));
        ClickButton(cut, "Retry Selected");
        cut.Find("[data-confirmation-fact='target']").TextContent
            .ShouldContain("2 selected dead-letter command(s)");

        await InvokeDialogButtonAsync(cut, "Retry");

        _ = _mockDeadLetterApi.DidNotReceive().RetryDeadLettersAsync(
            Arg.Any<string>(), Arg.Any<IReadOnlyList<string>>(), Arg.Any<CancellationToken>());
        Services.GetRequiredService<TestToastService>().LastOptions!.Message!.ToString()
            .ShouldBe("Some selected dead-letter commands are no longer available. Review the selection and try again.");
        cut.FindAll("fluent-dialog[aria-label='Retry Dead Letters']").ShouldBeEmpty();
        JSInterop.Invocations.Last(invocation => invocation.Identifier == "hexalithAdmin.focusElementById")
            .Arguments[0].ShouldBe("dead-letter-retry-selected");
    }

    [Theory]
    [InlineData("forbidden")]
    [InlineData("unauthorized")]
    public async Task RetryDialog_MixedSuccessThenDenialRetainsDeniedAndUnattemptedGroupsAndRestoresInitiator(string denialKind) {
        List<DeadLetterEntry> entries =
        [
            new("msg-a", "tenant-a", "counter", "agg-a", "corr-a", "Failure", DateTimeOffset.UtcNow, 1, "CommandA"),
            new("msg-b", "tenant-b", "orders", "agg-b", "corr-b", "Failure", DateTimeOffset.UtcNow, 1, "CommandB"),
            new("msg-c", "tenant-c", "stock", "agg-c", "corr-c", "Failure", DateTimeOffset.UtcNow, 1, "CommandC"),
        ];
        SetupEntries(entries, 3);
        _ = _mockDeadLetterApi.RetryDeadLettersAsync("tenant-a", Arg.Any<IReadOnlyList<string>>(), Arg.Any<CancellationToken>())
            .Returns(new AdminOperationResult(true, "op-a", "Accepted", null));
        Exception denial = denialKind == "unauthorized"
            ? new UnauthorizedAccessException("hidden tenant-c at redis://private; bearer secret-value")
            : new ForbiddenAccessException("hidden tenant-c at redis://private; bearer secret-value");
        _ = _mockDeadLetterApi.RetryDeadLettersAsync("tenant-b", Arg.Any<IReadOnlyList<string>>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromException<AdminOperationResult?>(denial));
        IRenderedComponent<DeadLetters> cut = Render<DeadLetters>();
        cut.WaitForAssertion(() => cut.Markup.ShouldContain("tenant-c"), TimeSpan.FromSeconds(5));
        SelectAllVisible(cut, true);
        ClickButton(cut, "Retry Selected");

        await InvokeDialogButtonAsync(cut, "Retry");

        _ = await _mockDeadLetterApi.Received(1).RetryDeadLettersAsync(
            "tenant-a", Arg.Any<IReadOnlyList<string>>(), Arg.Any<CancellationToken>());
        _ = await _mockDeadLetterApi.Received(1).RetryDeadLettersAsync(
            "tenant-b", Arg.Any<IReadOnlyList<string>>(), Arg.Any<CancellationToken>());
        _ = _mockDeadLetterApi.DidNotReceive().RetryDeadLettersAsync(
            "tenant-c", Arg.Any<IReadOnlyList<string>>(), Arg.Any<CancellationToken>());
        HashSet<DeadLetterKey> selectedKeys = GetSelectedKeys(cut.Instance);
        selectedKeys.ShouldNotContain(new DeadLetterKey("tenant-a", "msg-a"));
        selectedKeys.ShouldContain(new DeadLetterKey("tenant-b", "msg-b"));
        selectedKeys.ShouldContain(new DeadLetterKey("tenant-c", "msg-c"));
        Services.GetRequiredService<TestToastService>().LastOptions!.Message!.ToString().ShouldContain("2 were not accepted");
        cut.Markup.ShouldNotContain("Retry Dead Letters");
        cut.Markup.ShouldNotContain("secret-value");
        cut.Markup.ShouldNotContain("redis://private");
        JSInterop.Invocations.Last(invocation => invocation.Identifier == "hexalithAdmin.focusElementById")
            .Arguments[0].ShouldBe("dead-letter-retry-selected");
    }

    [Fact]
    public void DeadLetters_ShowsIssueBanner_WhenApiUnavailable() {
        // Arrange
        _ = _mockDeadLetterApi.GetDeadLettersAsync(
            Arg.Any<string?>(), Arg.Any<int>(), Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(new ServiceUnavailableException("test"));

        // Act
        IRenderedComponent<DeadLetters> cut = Render<DeadLetters>();
        cut.WaitForAssertion(() => cut.Markup.ShouldContain("Unable to load dead-letter entries"), TimeSpan.FromSeconds(5));

        // Assert
        cut.Markup.ShouldContain("Unable to load dead-letter entries");
    }

    [Fact]
    public void DeadLetters_CheckboxClick_DoesNotTriggerRowExpansion() {
        // Arrange
        List<DeadLetterEntry> entries = CreateSampleEntries();
        SetupEntries(entries, 2);

        // Act
        IRenderedComponent<DeadLetters> cut = Render<DeadLetters>();
        cut.WaitForAssertion(() => cut.Markup.ShouldContain("tenant-a"), TimeSpan.FromSeconds(5));

        // Act - click checkbox
        SelectRowCheckbox(cut, entries[0].MessageId);

        // Assert - no row detail expansion was triggered by checkbox click
        cut.Markup.ShouldNotContain("Correlation ID:");
    }

    // ===== Recommended tests (4.14-4.26) =====

    [Fact]
    public void DeadLetters_SelectAll_TogglesAllVisibleCheckboxes() {
        // Arrange
        List<DeadLetterEntry> entries = CreateSampleEntries();
        SetupEntries(entries, 2);

        IRenderedComponent<DeadLetters> cut = Render<DeadLetters>();
        cut.WaitForAssertion(() => cut.Markup.ShouldContain("tenant-a"), TimeSpan.FromSeconds(5));

        // Act — click header checkbox (select all)
        SelectAllVisible(cut, true);

        // Assert — selection bar shows count
        cut.WaitForAssertion(() => cut.Markup.ShouldContain("selected"), TimeSpan.FromSeconds(5));
        cut.Markup.ShouldContain("selected");
    }

    [Fact]
    public void DeadLetters_IndividualCheckbox_TogglesSelection() {
        // Arrange
        List<DeadLetterEntry> entries = CreateSampleEntries();
        SetupEntries(entries, 2);

        IRenderedComponent<DeadLetters> cut = Render<DeadLetters>();
        cut.WaitForAssertion(() => cut.Markup.ShouldContain("tenant-a"), TimeSpan.FromSeconds(5));

        // Act — select one entry
        SelectRowCheckbox(cut, entries[0].MessageId);

        // Assert
        cut.WaitForAssertion(() => cut.Markup.ShouldContain("selected"), TimeSpan.FromSeconds(5));
    }

    [Fact]
    public void DeadLetters_SelectionBar_ShowsCountAndButtons() {
        // Arrange
        List<DeadLetterEntry> entries = CreateSampleEntries();
        SetupEntries(entries, 2);

        IRenderedComponent<DeadLetters> cut = Render<DeadLetters>();
        cut.WaitForAssertion(() => cut.Markup.ShouldContain("tenant-a"), TimeSpan.FromSeconds(5));

        // Select one entry
        SelectRowCheckbox(cut, entries[0].MessageId);

        // Assert — shows action buttons
        cut.WaitForAssertion(() => cut.Markup.ShouldContain("Retry Selected"), TimeSpan.FromSeconds(5));
        cut.Markup.ShouldContain("Skip Selected");
        cut.Markup.ShouldContain("Archive Selected");
    }

    [Fact]
    public void DeadLetters_HidesActionButtons_ForReadOnlyUser() {
        // Arrange
        SetupReadOnlyUser();
        List<DeadLetterEntry> entries = CreateSampleEntries();
        SetupEntries(entries, 2);

        // Act
        IRenderedComponent<DeadLetters> cut = Render<DeadLetters>();
        cut.WaitForAssertion(() => cut.Markup.ShouldContain("tenant-a"), TimeSpan.FromSeconds(5));

        // Assert — no action buttons visible (even without selection, verify they won't appear)
        cut.Markup.ShouldNotContain("Retry Selected");
        cut.Markup.ShouldNotContain("Skip Selected");
        cut.Markup.ShouldNotContain("Archive Selected");
    }

    [Fact]
    public void DeadLetters_ShowsActionButtons_ForOperatorUser() {
        // Arrange — default is Admin which >= Operator
        List<DeadLetterEntry> entries = CreateSampleEntries();
        SetupEntries(entries, 2);

        IRenderedComponent<DeadLetters> cut = Render<DeadLetters>();
        cut.WaitForAssertion(() => cut.Markup.ShouldContain("tenant-a"), TimeSpan.FromSeconds(5));

        // Select an entry to trigger selection bar
        SelectRowCheckbox(cut, entries[0].MessageId);

        // Assert
        cut.WaitForAssertion(() => cut.Markup.ShouldContain("Retry Selected"), TimeSpan.FromSeconds(5));
        cut.Markup.ShouldContain("Skip Selected");
        cut.Markup.ShouldContain("Archive Selected");
    }

    [Fact]
    public async Task DeadLetters_LoadMore_AppendsEntries() {
        // Arrange — first page with continuation token
        List<DeadLetterEntry> page1 = [CreateSampleEntries()[0]];
        _ = _mockDeadLetterApi.GetDeadLettersAsync(
            Arg.Any<string?>(), Arg.Any<int>(), Arg.Is<string?>(s => s == null), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new PagedResult<DeadLetterEntry>(page1, 2, "page2-token")));

        List<DeadLetterEntry> page2 = [CreateSampleEntries()[1]];
        _ = _mockDeadLetterApi.GetDeadLettersAsync(
            Arg.Any<string?>(), Arg.Any<int>(), Arg.Is<string?>(s => s == "page2-token"), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new PagedResult<DeadLetterEntry>(page2, 2, null)));

        IRenderedComponent<DeadLetters> cut = Render<DeadLetters>();
        cut.WaitForAssertion(() => cut.Markup.ShouldContain("Load More"), TimeSpan.FromSeconds(5));

        // Assert page 1 data
        cut.Markup.ShouldContain("tenant-a");
        cut.Markup.ShouldContain("Showing 1 of 2 entries");

        // Act — click Load More
        IRenderedComponent<FluentButton> loadMoreBtn = cut.FindComponents<FluentButton>()
            .First(b => b.Markup.Contains("Load More"));
        await loadMoreBtn.InvokeAsync(loadMoreBtn.Instance.OnClick.InvokeAsync);

        // Assert — second page appended
        cut.WaitForAssertion(() => cut.Markup.ShouldContain("tenant-b"), TimeSpan.FromSeconds(5));
    }

    [Fact]
    public void DeadLetters_HidesLoadMore_WhenNoContinuationToken() {
        // Arrange — no continuation token
        SetupEntries(CreateSampleEntries(), 2);

        // Act
        IRenderedComponent<DeadLetters> cut = Render<DeadLetters>();
        cut.WaitForAssertion(() => cut.Markup.ShouldContain("tenant-a"), TimeSpan.FromSeconds(5));

        // Assert — no Load More button
        cut.Markup.ShouldNotContain("Load More");
    }

    [Fact]
    public void DeadLetters_PersistsFiltersInUrl() {
        // Arrange
        SetupEntries(CreateSampleEntries(), 2);

        // Act — navigate with filters
        NavManager.NavigateTo("/health/dead-letters?tenant=test-tenant&search=timeout");
        IRenderedComponent<DeadLetters> cut = Render<DeadLetters>();
        cut.WaitForAssertion(() => cut.Markup.ShouldContain("Dead Letters"), TimeSpan.FromSeconds(5));

        // Assert — URL filter is actually applied
        cut.Markup.ShouldContain("Dead Letters");
        cut.Markup.ShouldContain("tenant-a");
        cut.Markup.ShouldNotContain("tenant-b");
    }

    [Fact]
    public void DeadLetters_ReadsFiltersFromUrl_OnInit() {
        // Arrange — set up filtered result
        _ = _mockDeadLetterApi.GetDeadLettersAsync(
            "my-tenant", Arg.Any<int>(), Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new PagedResult<DeadLetterEntry>([], 0, null)));

        // Act
        NavManager.NavigateTo("/health/dead-letters?tenant=my-tenant");
        IRenderedComponent<DeadLetters> cut = Render<DeadLetters>();
        cut.WaitForAssertion(() => cut.Markup.ShouldContain("Dead Letters"), TimeSpan.FromSeconds(5));

        // Assert — API was called with tenant filter
        _ = _mockDeadLetterApi.Received().GetDeadLettersAsync(
            "my-tenant", Arg.Any<int>(), Arg.Any<string?>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task DeadLetters_HandlesPartialFailure_OnRetry() {
        // Arrange — two tenants, one fails
        List<DeadLetterEntry> entries =
        [
            new("msg-1", "tenant-a", "counter", "agg-1", "corr-1",
                "Timeout error", DateTimeOffset.UtcNow.AddHours(-1), 1,
                "Hexalith.Counter.Commands.IncrementCounter"),
            new("msg-2", "tenant-b", "orders", "agg-2", "corr-2",
                "Deserialization error", DateTimeOffset.UtcNow.AddHours(-2), 4,
                "Hexalith.Orders.Commands.SubmitOrder"),
        ];
        SetupEntries(entries, 2);

        _ = _mockDeadLetterApi.RetryDeadLettersAsync(
            "tenant-a", Arg.Any<IReadOnlyList<string>>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<AdminOperationResult?>(
                new AdminOperationResult(true, "op-1", "OK", null)));
        _ = _mockDeadLetterApi.RetryDeadLettersAsync(
            "tenant-b", Arg.Any<IReadOnlyList<string>>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<AdminOperationResult?>(
                new AdminOperationResult(false, "op-2", "Service error", "INTERNAL")));

        IRenderedComponent<DeadLetters> cut = Render<DeadLetters>();
        cut.WaitForAssertion(() => cut.Markup.ShouldContain("tenant-a"), TimeSpan.FromSeconds(5));

        // Select all via header checkbox
        SelectAllVisible(cut, true);

        // Open retry dialog
        cut.WaitForAssertion(() => cut.Markup.ShouldContain("Retry Selected"), TimeSpan.FromSeconds(5));
        ClickButton(cut, "Retry Selected");
        cut.WaitForAssertion(() => cut.Markup.ShouldContain("Retry Dead Letters"), TimeSpan.FromSeconds(5));

        // Confirm
        IRenderedComponent<FluentButton> confirmBtn = cut.FindComponents<FluentButton>()
            .First(b => b.Markup.Contains(">Retry<"));
        await confirmBtn.InvokeAsync(confirmBtn.Instance.OnClick.InvokeAsync);

        // Assert — both tenants called
        _ = await _mockDeadLetterApi.Received(1).RetryDeadLettersAsync(
            "tenant-a", Arg.Any<IReadOnlyList<string>>(), Arg.Any<CancellationToken>());
        _ = await _mockDeadLetterApi.Received(1).RetryDeadLettersAsync(
            "tenant-b", Arg.Any<IReadOnlyList<string>>(), Arg.Any<CancellationToken>());
        GetSelectedKeys(cut.Instance).ShouldNotContain(new DeadLetterKey("tenant-a", "msg-1"));
        GetSelectedKeys(cut.Instance).ShouldContain(new DeadLetterKey("tenant-b", "msg-2"));
    }

    [Fact]
    public void DeadLetters_SelectionClearsOnFilterChange() {
        // Arrange
        SetupEntries(CreateSampleEntries(), 2);

        IRenderedComponent<DeadLetters> cut = Render<DeadLetters>();
        cut.WaitForAssertion(() => cut.Markup.ShouldContain("tenant-a"), TimeSpan.FromSeconds(5));

        // Select one row first
        SelectRowCheckbox(cut, "msg-001-abc");
        cut.WaitForAssertion(() => cut.Markup.ShouldContain("Retry Selected"), TimeSpan.FromSeconds(5));

        // Change tenant filter through URL (forces reload and should clear selection)
        NavManager.NavigateTo("/health/dead-letters?tenant=tenant-a");
        IRenderedComponent<DeadLetters> cut2 = Render<DeadLetters>();

        // Assert - action bar no longer visible
        cut2.WaitForAssertion(() => cut2.Markup.ShouldNotContain("Retry Selected"), TimeSpan.FromSeconds(5));
    }

    [Fact]
    public async Task DeadLetters_ClearsGridRows_WhenRefreshFailsAfterSuccess() {
        // Arrange - first load succeeds, refresh fails
        _ = _mockDeadLetterApi.GetDeadLettersAsync(
            Arg.Any<string?>(), Arg.Any<int>(), Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .Returns(
                Task.FromResult(new PagedResult<DeadLetterEntry>(CreateSampleEntries(), 2, null)),
                Task.FromException<PagedResult<DeadLetterEntry>>(new ServiceUnavailableException("backend down")));

        IRenderedComponent<DeadLetters> cut = Render<DeadLetters>();
        cut.WaitForAssertion(() => cut.Markup.ShouldContain("tenant-a"), TimeSpan.FromSeconds(5));

        // Act
        ClickButton(cut, "Refresh");

        // Assert
        cut.WaitForAssertion(() => cut.Markup.ShouldContain("Unable to load dead-letter entries"), TimeSpan.FromSeconds(5));
        cut.Markup.ShouldNotContain("tenant-a");
        cut.Markup.ShouldNotContain("tenant-b");
    }

    [Fact]
    public void DeadLetters_TenantFilterResetsPagination() {
        // Arrange
        _ = _mockDeadLetterApi.GetDeadLettersAsync(
            Arg.Any<string?>(), Arg.Any<int>(), Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new PagedResult<DeadLetterEntry>(CreateSampleEntries(), 2, null)));

        // Act
        IRenderedComponent<DeadLetters> cut = Render<DeadLetters>();
        cut.WaitForAssertion(() => cut.Markup.ShouldContain("tenant-a"), TimeSpan.FromSeconds(5));

        // Assert — data loads from page 1 (continuation token is null)
        _ = _mockDeadLetterApi.Received().GetDeadLettersAsync(
            Arg.Any<string?>(), Arg.Any<int>(), null, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task DeadLetters_SkipAndArchive_GroupByTenantLikeRetry() {
        // Arrange
        List<DeadLetterEntry> entries = CreateSampleEntries();
        SetupEntries(entries, 2);

        _ = _mockDeadLetterApi.SkipDeadLettersAsync(
            Arg.Any<string>(), Arg.Any<IReadOnlyList<string>>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<AdminOperationResult?>(
                new AdminOperationResult(true, "op-1", "OK", null)));

        IRenderedComponent<DeadLetters> cut = Render<DeadLetters>();
        cut.WaitForAssertion(() => cut.Markup.ShouldContain("tenant-a"), TimeSpan.FromSeconds(5));

        // Select first entry
        SelectRowCheckbox(cut, entries[0].MessageId);

        // Open skip dialog
        cut.WaitForAssertion(() => cut.Markup.ShouldContain("Skip Selected"), TimeSpan.FromSeconds(5));
        ClickButton(cut, "Skip Selected");
        cut.WaitForAssertion(() => cut.Markup.ShouldContain("Skip Dead Letters"), TimeSpan.FromSeconds(5));

        // Confirm skip
        IRenderedComponent<FluentButton> confirmBtn = cut.FindComponents<FluentButton>()
            .First(b => b.Markup.Contains(">Skip<"));
        await confirmBtn.InvokeAsync(confirmBtn.Instance.OnClick.InvokeAsync);

        // Assert — API called with correct tenant
        _ = await _mockDeadLetterApi.Received(1).SkipDeadLettersAsync(
            entries[0].TenantId,
            Arg.Any<IReadOnlyList<string>>(),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task DeadLettersPage_CategoryFilterBindsValueAndFiresAfterCallback() {
        // Regression lock for Story 21-5: @bind-SelectedOption → @bind-Value migration.
        // Picking a category must (a) update the page's _failureCategory field, and
        // (b) invoke OnCategoryChanged — which re-calls GetDeadLettersAsync with the
        // new category value. Without this test, a silent revert to @bind-SelectedOption
        // would compile under v5 but the :after callback would stop firing.
        SetupEntries(CreateSampleEntries(), 2);

        IRenderedComponent<DeadLetters> cut = Render<DeadLetters>();
        cut.WaitForAssertion(() => cut.Markup.ShouldContain("tenant-a"), TimeSpan.FromSeconds(5));

        // Clear the initial GetDeadLettersAsync call made on page load.
        _mockDeadLetterApi.ClearReceivedCalls();

        // Regression intent: @bind-Value + @bind-Value:after must still wire up in v5. The v5
        // fluent-dropdown 'ondropdownchange' event carries an internal DropdownEventArgs with a
        // SelectedOptions schema that bUnit cannot easily populate from an external assembly,
        // so we drive the equivalent path: set the bound field and invoke the :after method
        // via reflection — a silent revert to @bind-SelectedOption would remove the _failureCategory
        // field or the OnCategoryChanged method and fail this test at reflection time. We then
        // assert the observable side-effects of OnCategoryChanged (search filter is derived from
        // the new category), which is what the :after callback exists to do.
        DeadLetters page = cut.Instance;
        System.Reflection.BindingFlags flags = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
        System.Reflection.FieldInfo field = typeof(DeadLetters).GetField("_failureCategory", flags)
            ?? throw new InvalidOperationException("_failureCategory field missing — likely @bind-Value reverted to @bind-SelectedOption.");
        System.Reflection.MethodInfo method = typeof(DeadLetters).GetMethod("OnCategoryChanged", flags)
            ?? throw new InvalidOperationException("OnCategoryChanged method missing — :after callback not wired up.");

        await cut.InvokeAsync(() => {
            field.SetValue(page, "Deserialization");
            _ = method.Invoke(page, null);
        });

        // Asserting the observable side-effect: OnCategoryChanged maps the category to _searchFilter.
        System.Reflection.FieldInfo searchField = typeof(DeadLetters).GetField("_searchFilter", flags)!;
        searchField.GetValue(page).ShouldBe("deserialization");
    }

    [Theory]
    [InlineData("retry", "Retry Selected", "Retry Dead Letters", "Retry", "RetryDeadLettersAsync")]
    [InlineData("skip", "Skip Selected", "Skip Dead Letters", "Skip", "SkipDeadLettersAsync")]
    [InlineData("archive", "Archive Selected", "Archive Dead Letters", "Archive", "ArchiveDeadLettersAsync")]
    public async Task DeadLetters_BulkActionFullFailure_RendersInlineErrorAndPreservesSelection(
        string action,
        string openButton,
        string dialogTitle,
        string confirmText,
        string apiMethod) {
        List<DeadLetterEntry> entries = CreateSampleEntries();
        SetupEntries(entries, 2);
        SetupBulkFailure(apiMethod, new AdminOperationResult(false, "op-failed-123", "Backend rejected retry for bearer token secret-value at redis://internal-host:6379.", "DLQ_REJECTED"));

        IRenderedComponent<DeadLetters> cut = Render<DeadLetters>();
        cut.WaitForAssertion(() => cut.Markup.ShouldContain("tenant-a"), TimeSpan.FromSeconds(5));

        SelectRowCheckbox(cut, entries[0].MessageId);
        ClickButton(cut, openButton);
        cut.WaitForAssertion(() => cut.Markup.ShouldContain(dialogTitle), TimeSpan.FromSeconds(5));

        await InvokeDialogButtonAsync(cut, confirmText);

        cut.WaitForAssertion(() => cut.Markup.ShouldContain($"{char.ToUpperInvariant(action[0]) + action[1..]} failed"), TimeSpan.FromSeconds(5));
        cut.Markup.ShouldContain("DLQ_REJECTED");
        cut.Markup.ShouldContain("op-failed-123");
        cut.Markup.ShouldContain(entries[0].MessageId);
        cut.Markup.ShouldContain(entries[0].TenantId);
        GetSelectedKeys(cut.Instance).ShouldContain(DeadLetterKey.FromEntry(entries[0]));
        cut.Markup.ShouldContain(confirmText);
        cut.Markup.ShouldNotContain("secret-value");
        cut.Markup.ShouldNotContain("redis://internal-host:6379");
        cut.Markup.ShouldNotContain("fluent-progress-ring");
        cut.Markup.ShouldNotContain("fluent-spinner");
    }

    [Fact]
    public async Task DeadLetters_DoubleSubmit_OnlyStartsOnePendingAction() {
        List<DeadLetterEntry> entries = CreateSampleEntries();
        SetupEntries(entries, 2);
        TaskCompletionSource<AdminOperationResult?> pending = new();
        _ = _mockDeadLetterApi.RetryDeadLettersAsync(
            entries[0].TenantId,
            Arg.Any<IReadOnlyList<string>>(),
            Arg.Any<CancellationToken>())
            .Returns(pending.Task);

        IRenderedComponent<DeadLetters> cut = Render<DeadLetters>();
        cut.WaitForAssertion(() => cut.Markup.ShouldContain("tenant-a"), TimeSpan.FromSeconds(5));
        SelectRowCheckbox(cut, entries[0].MessageId);
        ClickButton(cut, "Retry Selected");
        cut.WaitForAssertion(() => cut.Markup.ShouldContain("Retry Dead Letters"), TimeSpan.FromSeconds(5));

        IRenderedComponent<FluentButton> confirmBtn = cut.FindComponents<FluentButton>()
            .First(b => b.Markup.Contains(">Retry<"));
        Task first = confirmBtn.InvokeAsync(confirmBtn.Instance.OnClick.InvokeAsync);
        Task second = confirmBtn.InvokeAsync(confirmBtn.Instance.OnClick.InvokeAsync);

        await Task.Delay(50);
        _ = await _mockDeadLetterApi.Received(1).RetryDeadLettersAsync(
            entries[0].TenantId,
            Arg.Any<IReadOnlyList<string>>(),
            Arg.Any<CancellationToken>());

        pending.SetResult(new AdminOperationResult(true, "op-1", "OK", null));
        await Task.WhenAll(first, second);
    }

    [Fact]
    public async Task DeadLetters_RetryAfterFullFailure_ClearsFailureAndSelectionOnSuccess() {
        List<DeadLetterEntry> entries = CreateSampleEntries();
        SetupEntries(entries, 2);
        _ = _mockDeadLetterApi.RetryDeadLettersAsync(
            entries[0].TenantId,
            Arg.Any<IReadOnlyList<string>>(),
            Arg.Any<CancellationToken>())
            .Returns(
                Task.FromResult<AdminOperationResult?>(new AdminOperationResult(false, "op-failed", "backend secret-value", "DLQ_REJECTED")),
                Task.FromResult<AdminOperationResult?>(new AdminOperationResult(true, "op-ok", "OK", null)));

        IRenderedComponent<DeadLetters> cut = Render<DeadLetters>();
        cut.WaitForAssertion(() => cut.Markup.ShouldContain("tenant-a"), TimeSpan.FromSeconds(5));
        SelectRowCheckbox(cut, entries[0].MessageId);
        ClickButton(cut, "Retry Selected");
        cut.WaitForAssertion(() => cut.Markup.ShouldContain("Retry Dead Letters"), TimeSpan.FromSeconds(5));

        await InvokeDialogButtonAsync(cut, "Retry");

        cut.WaitForAssertion(() => cut.Markup.ShouldContain("Retry failed"), TimeSpan.FromSeconds(5));
        GetSelectedKeys(cut.Instance).ShouldContain(DeadLetterKey.FromEntry(entries[0]));

        await InvokeDialogButtonAsync(cut, "Retry");

        cut.WaitForAssertion(() => cut.Markup.ShouldNotContain("Retry failed"), TimeSpan.FromSeconds(5));
        GetSelectedKeys(cut.Instance).ShouldBeEmpty();
    }

    [Fact]
    public async Task DeadLetters_DisposeDuringPendingAction_DoesNotRenderStaleFailure() {
        List<DeadLetterEntry> entries = CreateSampleEntries();
        SetupEntries(entries, 2);
        TaskCompletionSource<AdminOperationResult?> pending = new();
        _ = _mockDeadLetterApi.RetryDeadLettersAsync(
            entries[0].TenantId,
            Arg.Any<IReadOnlyList<string>>(),
            Arg.Any<CancellationToken>())
            .Returns(pending.Task);

        IRenderedComponent<DeadLetters> cut = Render<DeadLetters>();
        cut.WaitForAssertion(() => cut.Markup.ShouldContain("tenant-a"), TimeSpan.FromSeconds(5));
        SelectRowCheckbox(cut, entries[0].MessageId);
        ClickButton(cut, "Retry Selected");
        cut.WaitForAssertion(() => cut.Markup.ShouldContain("Retry Dead Letters"), TimeSpan.FromSeconds(5));

        Task action = InvokeDialogButtonAsync(cut, "Retry");
        cut.Dispose();
        pending.SetResult(new AdminOperationResult(false, "op-failed", "Backend failure", "DLQ_REJECTED"));

        await action;
    }

    // ===== Cross-tenant composite key (TenantId, MessageId) tests =====

    [Fact]
    public void DeadLetters_InitialLoad_RetainsEntriesWithSameMessageIdAcrossTenantsAndDeduplicatesExactDuplicate()
    {
        // Arrange — two tenants share the exact same MessageId, plus one exact duplicate in tenant-a
        List<DeadLetterEntry> entries =
        [
            new("msg-shared-001", "tenant-a", "counter", "agg-a", "corr-a",
                "Timeout error in tenant-a", DateTimeOffset.UtcNow.AddHours(-1), 1,
                "Hexalith.Counter.Commands.IncrementCounter"),
            new("msg-shared-001", "tenant-b", "orders", "agg-b", "corr-b",
                "Deserialization error in tenant-b", DateTimeOffset.UtcNow.AddHours(-2), 2,
                "Hexalith.Orders.Commands.SubmitOrder"),
            new("msg-shared-001", "tenant-a", "counter", "agg-a", "corr-a",
                "Timeout error in tenant-a", DateTimeOffset.UtcNow.AddHours(-1), 1,
                "Hexalith.Counter.Commands.IncrementCounter"),
        ];
        SetupEntries(entries, 2);

        // Act
        IRenderedComponent<DeadLetters> cut = Render<DeadLetters>();
        cut.WaitForAssertion(() => cut.Markup.ShouldContain("Showing 2 of 2 entries"), TimeSpan.FromSeconds(5));

        // Assert — both cross-tenant entries loaded; exact same-tenant duplicate dropped
        cut.Markup.ShouldContain("tenant-a");
        cut.Markup.ShouldContain("tenant-b");
        cut.Markup.ShouldContain("Select msg-shared-001 (tenant-a)");
        cut.Markup.ShouldContain("Select msg-shared-001 (tenant-b)");
        cut.FindAll("fluent-checkbox[aria-label='Select msg-shared-001 (tenant-a)']").Count.ShouldBe(1);
        cut.FindAll("fluent-checkbox[aria-label='Select msg-shared-001 (tenant-b)']").Count.ShouldBe(1);
    }

    [Fact]
    public async Task DeadLetters_LoadMore_RetainsCrossTenantCollidingMessageIdAndDeduplicatesSameTenantDuplicate()
    {
        // Arrange — page 1 has tenant-a; page 2 has tenant-b with the SAME MessageId plus a duplicate of tenant-a
        DeadLetterEntry tenantAEntry = new("msg-shared-001", "tenant-a", "counter", "agg-a", "corr-a",
            "Timeout error in tenant-a", DateTimeOffset.UtcNow.AddHours(-1), 1,
            "Hexalith.Counter.Commands.IncrementCounter");
        DeadLetterEntry tenantBEntry = new("msg-shared-001", "tenant-b", "orders", "agg-b", "corr-b",
            "Deserialization error in tenant-b", DateTimeOffset.UtcNow.AddHours(-2), 2,
            "Hexalith.Orders.Commands.SubmitOrder");

        _ = _mockDeadLetterApi.GetDeadLettersAsync(
            Arg.Any<string?>(), Arg.Any<int>(), Arg.Is<string?>(s => s == null), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new PagedResult<DeadLetterEntry>([tenantAEntry], 2, "page2-token")));
        _ = _mockDeadLetterApi.GetDeadLettersAsync(
            Arg.Any<string?>(), Arg.Any<int>(), Arg.Is<string?>(s => s == "page2-token"), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new PagedResult<DeadLetterEntry>([tenantAEntry, tenantBEntry], 2, null)));

        IRenderedComponent<DeadLetters> cut = Render<DeadLetters>();
        cut.WaitForAssertion(() => cut.Markup.ShouldContain("Load More"), TimeSpan.FromSeconds(5));
        cut.Markup.ShouldContain("Showing 1 of 2 entries");

        // Act — click Load More
        IRenderedComponent<FluentButton> loadMoreBtn = cut.FindComponents<FluentButton>()
            .First(b => b.Markup.Contains("Load More"));
        await loadMoreBtn.InvokeAsync(loadMoreBtn.Instance.OnClick.InvokeAsync);

        // Assert — both cross-tenant entries loaded without dropping tenant-b or duplicating tenant-a
        cut.WaitForAssertion(() => cut.Markup.ShouldContain("Showing 2 of 2 entries"), TimeSpan.FromSeconds(5));
        cut.Markup.ShouldContain("tenant-a");
        cut.Markup.ShouldContain("tenant-b");
        cut.FindAll("fluent-checkbox[aria-label='Select msg-shared-001 (tenant-a)']").Count.ShouldBe(1);
        cut.FindAll("fluent-checkbox[aria-label='Select msg-shared-001 (tenant-b)']").Count.ShouldBe(1);
    }

    [Fact]
    public async Task DeadLetters_Selection_IsolatesEntriesWithSameMessageIdAcrossTenants()
    {
        // Arrange
        List<DeadLetterEntry> entries = CreateCollidingEntries();
        SetupEntries(entries, 2);

        IRenderedComponent<DeadLetters> cut = Render<DeadLetters>();
        cut.WaitForAssertion(() => cut.Markup.ShouldContain("tenant-b"), TimeSpan.FromSeconds(5));

        // Act 1 — select only tenant-a's entry
        await SetRowCheckboxAsync(cut, "tenant-a", "msg-shared-001", true);

        // Assert 1 — only tenant-a selected; tenant-b remains unselected; header is indeterminate
        GetSelectedKeys(cut.Instance).ShouldBe([new DeadLetterKey("tenant-a", "msg-shared-001")]);
        FindRowCheckbox(cut, "tenant-a", "msg-shared-001").Instance.Value.ShouldBeTrue();
        FindRowCheckbox(cut, "tenant-b", "msg-shared-001").Instance.Value.ShouldBeFalse();
        FindHeaderCheckbox(cut).Instance.CheckState.ShouldBeNull();

        ClickButton(cut, "Retry Selected");
        cut.WaitForAssertion(() => cut.Markup.ShouldContain("Retry Dead Letters"), TimeSpan.FromSeconds(5));
        cut.Find("[data-confirmation-fact='target']").TextContent
            .ShouldBe("1 selected dead-letter command(s) across 1 tenant(s)");
        await InvokeDialogButtonAsync(cut, "Cancel");

        // Act 2 — also select tenant-b's entry
        await SetRowCheckboxAsync(cut, "tenant-b", "msg-shared-001", true);

        // Assert 2 — both selected; header checked; SelectedTenantCount == 2
        GetSelectedKeys(cut.Instance).Count.ShouldBe(2);
        FindRowCheckbox(cut, "tenant-a", "msg-shared-001").Instance.Value.ShouldBeTrue();
        FindRowCheckbox(cut, "tenant-b", "msg-shared-001").Instance.Value.ShouldBeTrue();
        FindHeaderCheckbox(cut).Instance.CheckState.ShouldBe(true);

        ClickButton(cut, "Retry Selected");
        cut.WaitForAssertion(() => cut.Markup.ShouldContain("Retry Dead Letters"), TimeSpan.FromSeconds(5));
        cut.Find("[data-confirmation-fact='target']").TextContent
            .ShouldBe("2 selected dead-letter command(s) across 2 tenant(s)");
        await InvokeDialogButtonAsync(cut, "Cancel");

        // Act 3 — deselect tenant-a's entry
        await SetRowCheckboxAsync(cut, "tenant-a", "msg-shared-001", false);

        // Assert 3 — only tenant-b remains selected
        GetSelectedKeys(cut.Instance).ShouldBe([new DeadLetterKey("tenant-b", "msg-shared-001")]);
        FindRowCheckbox(cut, "tenant-a", "msg-shared-001").Instance.Value.ShouldBeFalse();
        FindRowCheckbox(cut, "tenant-b", "msg-shared-001").Instance.Value.ShouldBeTrue();
        FindHeaderCheckbox(cut).Instance.CheckState.ShouldBeNull();
    }

    [Fact]
    public void DeadLetters_RowExpansion_IsolatesEntriesWithSameMessageIdAcrossTenants()
    {
        // Arrange
        List<DeadLetterEntry> entries = CreateCollidingEntries();
        SetupEntries(entries, 2);

        IRenderedComponent<DeadLetters> cut = Render<DeadLetters>();
        cut.WaitForAssertion(() => cut.Markup.ShouldContain("tenant-b"), TimeSpan.FromSeconds(5));

        // Act — click tenant-a's row
        IElement row = cut.FindAll("tr")
            .First(r => r.TextContent.Contains("tenant-a", StringComparison.Ordinal));
        row.Click();

        // Assert — only tenant-a's detail card expands (corr-tenant-a shown, corr-tenant-b not shown)
        cut.WaitForAssertion(() => cut.Markup.ShouldContain("corr-tenant-a"), TimeSpan.FromSeconds(5));
        cut.FindAll("[aria-label='Dead-letter entry details']").Count.ShouldBe(1);
        cut.Markup.ShouldNotContain("corr-tenant-b");
    }

    [Theory]
    [InlineData("retry", "Retry Selected", "Retry Dead Letters", "Retry")]
    [InlineData("skip", "Skip Selected", "Skip Dead Letters", "Skip")]
    [InlineData("archive", "Archive Selected", "Archive Dead Letters", "Archive")]
    public async Task DeadLetters_BulkAction_TargetsOnlySelectedTenantWhenMessageIdCollides(
        string action,
        string openButton,
        string dialogTitle,
        string confirmText)
    {
        // Arrange
        List<DeadLetterEntry> entries = CreateCollidingEntries();
        SetupEntries(entries, 2);
        SetupBulkSuccess(action);

        IRenderedComponent<DeadLetters> cut = Render<DeadLetters>();
        cut.WaitForAssertion(() => cut.Markup.ShouldContain("tenant-b"), TimeSpan.FromSeconds(5));

        // Act — select only tenant-b's colliding entry and confirm bulk action
        await SetRowCheckboxAsync(cut, "tenant-b", "msg-shared-001", true);
        ClickButton(cut, openButton);
        cut.WaitForAssertion(() => cut.Markup.ShouldContain(dialogTitle), TimeSpan.FromSeconds(5));
        cut.Find("[data-confirmation-fact='target']").TextContent
            .ShouldBe("1 selected dead-letter command(s) across 1 tenant(s)");

        await InvokeDialogButtonAsync(cut, confirmText);

        // Assert — only tenant-b called with ["msg-shared-001"]; tenant-a never called
        await AssertBulkCalledWithMessageIdsAsync(action, "tenant-b", ["msg-shared-001"], 1);
        await AssertBulkCallCountAsync(action, "tenant-a", 0);
    }

    [Theory]
    [InlineData("retry", "Retry Selected", "Retry Dead Letters", "Retry")]
    [InlineData("skip", "Skip Selected", "Skip Dead Letters", "Skip")]
    [InlineData("archive", "Archive Selected", "Archive Dead Letters", "Archive")]
    public async Task DeadLetters_BulkAction_TargetsBothTenantsWhenBothCollidingEntriesSelected(
        string action,
        string openButton,
        string dialogTitle,
        string confirmText)
    {
        // Arrange
        List<DeadLetterEntry> entries = CreateCollidingEntries();
        SetupEntries(entries, 2);
        SetupBulkSuccess(action);

        IRenderedComponent<DeadLetters> cut = Render<DeadLetters>();
        cut.WaitForAssertion(() => cut.Markup.ShouldContain("tenant-b"), TimeSpan.FromSeconds(5));

        // Act — select both colliding entries across tenant-a and tenant-b
        await SetRowCheckboxAsync(cut, "tenant-a", "msg-shared-001", true);
        await SetRowCheckboxAsync(cut, "tenant-b", "msg-shared-001", true);
        ClickButton(cut, openButton);
        cut.WaitForAssertion(() => cut.Markup.ShouldContain(dialogTitle), TimeSpan.FromSeconds(5));
        cut.Find("[data-confirmation-fact='target']").TextContent
            .ShouldBe("2 selected dead-letter command(s) across 2 tenant(s)");

        await InvokeDialogButtonAsync(cut, confirmText);

        // Assert — both tenants called with ["msg-shared-001"]
        await AssertBulkCalledWithMessageIdsAsync(action, "tenant-a", ["msg-shared-001"], 1);
        await AssertBulkCalledWithMessageIdsAsync(action, "tenant-b", ["msg-shared-001"], 1);
    }

    [Fact]
    public async Task DeadLetters_PartialFailure_RetainsOnlyFailedTenantKeyWhenMessageIdCollides()
    {
        // Arrange — both tenants have the same MessageId; tenant-a succeeds, tenant-b fails
        List<DeadLetterEntry> entries = CreateCollidingEntries();
        SetupEntries(entries, 2);

        _ = _mockDeadLetterApi.RetryDeadLettersAsync(
            "tenant-a", Arg.Any<IReadOnlyList<string>>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<AdminOperationResult?>(new AdminOperationResult(true, "op-a", "OK", null)));
        _ = _mockDeadLetterApi.RetryDeadLettersAsync(
            "tenant-b", Arg.Any<IReadOnlyList<string>>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<AdminOperationResult?>(new AdminOperationResult(false, "op-b", "Tenant B rejected", "DLQ_REJECTED")));

        IRenderedComponent<DeadLetters> cut = Render<DeadLetters>();
        cut.WaitForAssertion(() => cut.Markup.ShouldContain("tenant-b"), TimeSpan.FromSeconds(5));

        SelectAllVisible(cut, true);
        ClickButton(cut, "Retry Selected");
        cut.WaitForAssertion(() => cut.Markup.ShouldContain("Retry Dead Letters"), TimeSpan.FromSeconds(5));

        // Act
        await InvokeDialogButtonAsync(cut, "Retry");

        // Assert — only (tenant-b, msg-shared-001) remains selected; (tenant-a, msg-shared-001) is cleared
        HashSet<DeadLetterKey> selectedKeys = GetSelectedKeys(cut.Instance);
        selectedKeys.ShouldBe([new DeadLetterKey("tenant-b", "msg-shared-001")]);
        FindRowCheckbox(cut, "tenant-a", "msg-shared-001").Instance.Value.ShouldBeFalse();
        FindRowCheckbox(cut, "tenant-b", "msg-shared-001").Instance.Value.ShouldBeTrue();
        string toast = Services.GetRequiredService<TestToastService>().LastOptions!.Message!.ToString()!;
        toast.ShouldContain("tenant-b:msg-shared-001");
    }

    // ===== Helpers =====

    private static List<DeadLetterEntry> CreateCollidingEntries() =>
    [
        new("msg-shared-001", "tenant-a", "counter", "agg-tenant-a", "corr-tenant-a",
            "Timeout error in tenant-a", DateTimeOffset.UtcNow.AddHours(-1), 1,
            "Hexalith.Counter.Commands.IncrementCounter"),
        new("msg-shared-001", "tenant-b", "orders", "agg-tenant-b", "corr-tenant-b",
            "Deserialization error in tenant-b", DateTimeOffset.UtcNow.AddHours(-2), 4,
            "Hexalith.Orders.Commands.SubmitOrder"),
    ];

    private static List<DeadLetterEntry> CreateSampleEntries() =>
    [
        new("msg-001-abc", "tenant-a", "counter", "agg-001-xyz", "corr-001-abc",
            "Timeout error: operation exceeded 30s limit", DateTimeOffset.UtcNow.AddHours(-1), 1,
            "Hexalith.Counter.Commands.IncrementCounter"),
        new("msg-002-def", "tenant-b", "orders", "agg-002-xyz", "corr-002-def",
            "Deserialization error: invalid JSON payload", DateTimeOffset.UtcNow.AddHours(-2), 4,
            "Hexalith.Orders.Commands.SubmitOrder"),
    ];

    private void SetupEntries(IReadOnlyList<DeadLetterEntry> entries, int totalCount, string? continuationToken = null) => _ = _mockDeadLetterApi.GetDeadLettersAsync(
            Arg.Any<string?>(), Arg.Any<int>(), Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new PagedResult<DeadLetterEntry>(entries, totalCount, continuationToken)));

    private static void SelectRowCheckbox(IRenderedComponent<DeadLetters> cut, string messageId) {
        IRenderedComponent<FluentCheckbox> checkbox = cut.FindComponents<FluentCheckbox>()
            .First(c => c.Markup.Contains($"Select {messageId}", StringComparison.Ordinal));
        _ = checkbox.InvokeAsync(() => checkbox.Instance.ValueChanged.InvokeAsync(true));
    }

    private static void SelectAllVisible(IRenderedComponent<DeadLetters> cut, bool? state) {
        IRenderedComponent<FluentCheckbox> headerCheckbox = cut.FindComponents<FluentCheckbox>()
            .First(c => c.Markup.Contains("Select all visible entries", StringComparison.Ordinal));
        _ = headerCheckbox.InvokeAsync(() => headerCheckbox.Instance.CheckStateChanged.InvokeAsync(state));
    }

    private static void ClickButton(IRenderedComponent<DeadLetters> cut, string text) {
        IRenderedComponent<FluentButton> btn = cut.FindComponents<FluentButton>()
            .First(b => b.Markup.Contains(text));
        btn.Find("fluent-button").Click();
    }

    [Theory]
    [InlineData("denial")]
    [InlineData("stale-selection")]
    public async Task BulkDialog_WithAsynchronousInterop_SettlesOnTheRendererDispatcher(string scenario)
    {
        List<DeadLetterEntry> entries = CreateSampleEntries();
        SetupEntries(entries, 2);
        SetupBulkException("retry", new ForbiddenAccessException("denied"));
        IRenderedComponent<DeadLetters> cut = Render<DeadLetters>();
        cut.WaitForAssertion(() => cut.Markup.ShouldContain("tenant-a"), TimeSpan.FromSeconds(5));
        SelectRowCheckbox(cut, entries[0].MessageId);
        ClickButton(cut, "Retry Selected");
        cut.WaitForAssertion(() => cut.Markup.ShouldContain("Retry Dead Letters"), TimeSpan.FromSeconds(5));
        if (scenario == "stale-selection")
        {
            _ = GetSelectedKeys(cut.Instance).Add(new DeadLetterKey("tenant-a", "missing-message"));
        }

        Exception? fault = await RunWithAsynchronousFocusInteropAsync(() => InvokeDialogButtonAsync(cut, "Retry"));

        fault.ShouldBeNull(fault?.ToString());
        JSInterop.Invocations.Last(invocation => invocation.Identifier == "hexalithAdmin.focusElementById")
            .Arguments[0].ShouldBe("dead-letter-retry-selected");
    }

    private static Task InvokeDialogButtonAsync(IRenderedComponent<DeadLetters> cut, string text) {
        IRenderedComponent<FluentButton> confirmBtn = cut.FindComponents<FluentButton>()
            .First(b => b.Find("fluent-button").TextContent.Trim() == text);
        return confirmBtn.InvokeAsync(confirmBtn.Instance.OnClick.InvokeAsync);
    }

    private void SetupBulkFailure(string apiMethod, AdminOperationResult result) {
        switch (apiMethod) {
            case "RetryDeadLettersAsync":
                _ = _mockDeadLetterApi.RetryDeadLettersAsync(
                    Arg.Any<string>(),
                    Arg.Any<IReadOnlyList<string>>(),
                    Arg.Any<CancellationToken>())
                    .Returns(Task.FromResult<AdminOperationResult?>(result));
                break;
            case "SkipDeadLettersAsync":
                _ = _mockDeadLetterApi.SkipDeadLettersAsync(
                    Arg.Any<string>(),
                    Arg.Any<IReadOnlyList<string>>(),
                    Arg.Any<CancellationToken>())
                    .Returns(Task.FromResult<AdminOperationResult?>(result));
                break;
            case "ArchiveDeadLettersAsync":
                _ = _mockDeadLetterApi.ArchiveDeadLettersAsync(
                    Arg.Any<string>(),
                    Arg.Any<IReadOnlyList<string>>(),
                    Arg.Any<CancellationToken>())
                    .Returns(Task.FromResult<AdminOperationResult?>(result));
                break;
        }
    }

    private void SetupBulkException(string action, Exception exception) {
        switch (action) {
            case "retry":
                _ = _mockDeadLetterApi.RetryDeadLettersAsync(
                    Arg.Any<string>(), Arg.Any<IReadOnlyList<string>>(), Arg.Any<CancellationToken>())
                    .Returns(Task.FromException<AdminOperationResult?>(exception));
                break;
            case "skip":
                _ = _mockDeadLetterApi.SkipDeadLettersAsync(
                    Arg.Any<string>(), Arg.Any<IReadOnlyList<string>>(), Arg.Any<CancellationToken>())
                    .Returns(Task.FromException<AdminOperationResult?>(exception));
                break;
            case "archive":
                _ = _mockDeadLetterApi.ArchiveDeadLettersAsync(
                    Arg.Any<string>(), Arg.Any<IReadOnlyList<string>>(), Arg.Any<CancellationToken>())
                    .Returns(Task.FromException<AdminOperationResult?>(exception));
                break;
            default:
                throw new InvalidOperationException($"Unknown action '{action}'.");
        }
    }

    private async Task AssertBulkCallCountAsync(string action, string tenantId, int count) {
        switch (action) {
            case "retry":
                _ = await _mockDeadLetterApi.Received(count).RetryDeadLettersAsync(
                    tenantId, Arg.Any<IReadOnlyList<string>>(), Arg.Any<CancellationToken>());
                break;
            case "skip":
                _ = await _mockDeadLetterApi.Received(count).SkipDeadLettersAsync(
                    tenantId, Arg.Any<IReadOnlyList<string>>(), Arg.Any<CancellationToken>());
                break;
            case "archive":
                _ = await _mockDeadLetterApi.Received(count).ArchiveDeadLettersAsync(
                    tenantId, Arg.Any<IReadOnlyList<string>>(), Arg.Any<CancellationToken>());
                break;
            default:
                throw new InvalidOperationException($"Unknown action '{action}'.");
        }
    }

    private static IRenderedComponent<FluentCheckbox> FindRowCheckbox(
        IRenderedComponent<DeadLetters> cut,
        string tenantId,
        string messageId) =>
        cut.FindComponents<FluentCheckbox>()
            .First(c => c.Markup.Contains($"Select {messageId} ({tenantId})", StringComparison.Ordinal));

    private static IRenderedComponent<FluentCheckbox> FindHeaderCheckbox(IRenderedComponent<DeadLetters> cut) =>
        cut.FindComponents<FluentCheckbox>()
            .First(c => c.Markup.Contains("Select all visible entries", StringComparison.Ordinal));

    private static Task SetRowCheckboxAsync(
        IRenderedComponent<DeadLetters> cut,
        string tenantId,
        string messageId,
        bool isSelected)
    {
        IRenderedComponent<FluentCheckbox> checkbox = FindRowCheckbox(cut, tenantId, messageId);
        return checkbox.InvokeAsync(() => checkbox.Instance.ValueChanged.InvokeAsync(isSelected));
    }

    private void SetupBulkSuccess(string action)
    {
        AdminOperationResult ok = new(true, "op-ok", "OK", null);
        switch (action)
        {
            case "retry":
                _ = _mockDeadLetterApi.RetryDeadLettersAsync(
                    Arg.Any<string>(), Arg.Any<IReadOnlyList<string>>(), Arg.Any<CancellationToken>())
                    .Returns(Task.FromResult<AdminOperationResult?>(ok));
                break;
            case "skip":
                _ = _mockDeadLetterApi.SkipDeadLettersAsync(
                    Arg.Any<string>(), Arg.Any<IReadOnlyList<string>>(), Arg.Any<CancellationToken>())
                    .Returns(Task.FromResult<AdminOperationResult?>(ok));
                break;
            case "archive":
                _ = _mockDeadLetterApi.ArchiveDeadLettersAsync(
                    Arg.Any<string>(), Arg.Any<IReadOnlyList<string>>(), Arg.Any<CancellationToken>())
                    .Returns(Task.FromResult<AdminOperationResult?>(ok));
                break;
            default:
                throw new InvalidOperationException($"Unknown action '{action}'.");
        }
    }

    private async Task AssertBulkCalledWithMessageIdsAsync(
        string action,
        string tenantId,
        IReadOnlyList<string> expectedMessageIds,
        int count)
    {
        switch (action)
        {
            case "retry":
                _ = await _mockDeadLetterApi.Received(count).RetryDeadLettersAsync(
                    tenantId,
                    Arg.Is<IReadOnlyList<string>>(ids => ids.SequenceEqual(expectedMessageIds, StringComparer.Ordinal)),
                    Arg.Any<CancellationToken>());
                break;
            case "skip":
                _ = await _mockDeadLetterApi.Received(count).SkipDeadLettersAsync(
                    tenantId,
                    Arg.Is<IReadOnlyList<string>>(ids => ids.SequenceEqual(expectedMessageIds, StringComparer.Ordinal)),
                    Arg.Any<CancellationToken>());
                break;
            case "archive":
                _ = await _mockDeadLetterApi.Received(count).ArchiveDeadLettersAsync(
                    tenantId,
                    Arg.Is<IReadOnlyList<string>>(ids => ids.SequenceEqual(expectedMessageIds, StringComparer.Ordinal)),
                    Arg.Any<CancellationToken>());
                break;
            default:
                throw new InvalidOperationException($"Unknown action '{action}'.");
        }
    }

    private static HashSet<DeadLetterKey> GetSelectedKeys(DeadLetters page)
    {
        System.Reflection.FieldInfo field = typeof(DeadLetters).GetField("_selectedKeys", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
            ?? throw new InvalidOperationException("_selectedKeys field missing.");
        return (HashSet<DeadLetterKey>)field.GetValue(page)!;
    }

    private void SetupReadOnlyUser() {
        Microsoft.AspNetCore.Components.Authorization.AuthenticationStateProvider authStateProvider =
            Substitute.For<Microsoft.AspNetCore.Components.Authorization.AuthenticationStateProvider>();
        System.Security.Claims.ClaimsPrincipal user = new(new System.Security.Claims.ClaimsIdentity(
        [
            new System.Security.Claims.Claim(AdminClaimTypes.Role, "ReadOnly"),
        ], "TestAuth"));
        _ = authStateProvider.GetAuthenticationStateAsync()
            .Returns(Task.FromResult(new Microsoft.AspNetCore.Components.Authorization.AuthenticationState(user)));
        _ = Services.AddSingleton(authStateProvider);
        _ = Services.AddScoped<AdminUserContext>();
    }

    private Microsoft.AspNetCore.Components.NavigationManager NavManager =>
        Services.GetRequiredService<Microsoft.AspNetCore.Components.NavigationManager>();
}
