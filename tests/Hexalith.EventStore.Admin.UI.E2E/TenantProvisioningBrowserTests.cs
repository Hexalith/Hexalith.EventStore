namespace Hexalith.EventStore.Admin.UI.E2E;

/// <summary>Exercises the real Fluent input and keyboard focus in the Admin dialog.</summary>
[Collection("Playwright")]
[Trait("Category", "E2E")]
public sealed class TenantProvisioningBrowserTests(PlaywrightFixture fixture)
{
    /// <summary>Confirms field association, focus recovery and correction without any mutation transport.</summary>
    [Fact]
    public async Task ReservedTenantIdReturnsFocusAndAllowsCorrection()
    {
        var (context, page) = await fixture.CreatePageAsync();
        await using (context)
        {
            var errors = new System.Collections.Concurrent.ConcurrentQueue<string>();
            page.PageError += (_, error) => errors.Enqueue(error);
            page.Console += (_, message) => { if (message.Type == "error") errors.Enqueue(message.Text); };
            await page.GotoAsync("/tenants");
            await page.WaitForFunctionAsync("() => window.hexalithAdmin?._shortcutHandlers?.size > 0");
            await page.GetByText("No tenants configured").First.WaitForAsync();
            await page.Locator("#tenant-create-button").ClickAsync();
            var dialog = page.Locator("fluent-dialog[aria-label='Create Tenant']");
            var field = dialog.Locator("#tenant-create-id");
            var input = field.Locator("input");
            var confirm = dialog.Locator("fluent-button").Filter(new() { HasText = "Create Tenant" });
            await dialog.Locator("fluent-text-input[aria-label=Name] input").FillAsync("Example");
            foreach (string value in new[] { "system", "SyStEm" })
            {
                await input.FillAsync(value);
                await input.PressAsync("Tab");
                await Assertions.Expect(dialog.Locator("#tenant-create-id-error")).ToHaveTextAsync("This tenant ID cannot be used.");
                await Assertions.Expect(field).ToHaveAttributeAsync("aria-invalid", "true");
                await Assertions.Expect(field).ToHaveAttributeAsync("aria-describedby", "tenant-create-id-error");
                await Assertions.Expect(input).ToBeFocusedAsync();
                await Assertions.Expect(input).ToHaveAccessibleDescriptionAsync("This tenant ID cannot be used.");
                await Assertions.Expect(input).ToHaveAttributeAsync("aria-invalid", "true");
                await Assertions.Expect(confirm).ToHaveAttributeAsync("disabled", new System.Text.RegularExpressions.Regex(".*"));
            }

            await input.FillAsync("system-1");
            await Assertions.Expect(dialog.Locator("#tenant-create-id-error")).ToHaveCountAsync(0);
            await Assertions.Expect(input).ToHaveAccessibleDescriptionAsync("");
            await Assertions.Expect(input).Not.ToHaveAttributeAsync("aria-invalid", "true");
            await Assertions.Expect(confirm).Not.ToHaveAttributeAsync("disabled", new System.Text.RegularExpressions.Regex(".*"));
            await input.PressAsync("Tab");
            await Assertions.Expect(input).Not.ToBeFocusedAsync();
            Assert.Empty(errors);
        }
    }
}
