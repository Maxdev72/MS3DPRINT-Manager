using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using MS3DPRINT.Manager.Companion.Pages;
using MS3DPRINT.Manager.Core.Tests.Estimates;

namespace MS3DPRINT.Manager.Core.Tests.Workshop;

[Collection("WorkspaceEnvironment")]
public sealed class NextcloudConnectionPageTests
{
    [Fact]
    public async Task Remembered_connection_loaded_after_construction_populates_the_form_without_discarding_a_draft()
    {
        await using var session = HeadlessUnitTestSession.StartNew(typeof(EstimateTestApplication));
        await session.Dispatch(() =>
        {
            MS3DPRINT.Manager.Companion.Services.NextcloudConnection? current = null;
            var page = new NextcloudConnectionPage(() => current, () => null, _ => Task.CompletedTask,
                () => Task.CompletedTask, () => { }, (_, _, confirm) => confirm());
            var window = new Window { Content = page }; window.Show();
            try
            {
                current = new("https://example.invalid/Atelier/", "owner", "secret");
                page.Refresh();
                var boxes = page.GetVisualDescendants().OfType<TextBox>().ToDictionary(b => b.Name!);
                Assert.Equal(current.WorkshopUrl, boxes["WorkshopDavUrl"].Text);
                Assert.Equal("owner", boxes["WorkshopDavUser"].Text);
                Assert.False(page.HasChanges);
                boxes["WorkshopDavUser"].Text = "draft";
                current = current with { Username = "other" };
                page.Refresh();
                Assert.Equal("draft", boxes["WorkshopDavUser"].Text);
                Assert.True(page.HasChanges);
            }
            finally { window.Close(); }
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task Changing_the_account_with_unsent_work_requires_explicit_confirmation()
    {
        await using var session = HeadlessUnitTestSession.StartNew(typeof(EstimateTestApplication));
        await session.Dispatch(async () =>
        {
            var current = new MS3DPRINT.Manager.Companion.Services.NextcloudConnection("https://example.invalid/Atelier/", "owner", "secret");
            var calls = 0; Action? confirm = null;
            var page = new NextcloudConnectionPage(() => current, () => null, _ => { calls++; return Task.CompletedTask; },
                () => Task.CompletedTask, () => { }, (_, _, action) => confirm = action, () => 2);
            var window = new Window { Content = page }; window.Show();
            try
            {
                var boxes = page.GetVisualDescendants().OfType<TextBox>().ToDictionary(b => b.Name!);
                boxes["WorkshopDavUser"].Text = "other"; boxes["WorkshopDavPassword"].Text = "new-password";
                page.GetVisualDescendants().OfType<Button>().Single(b => b.Name == "WorkshopDavConnect").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                await Task.Delay(20);
                Assert.Equal(0, calls); Assert.NotNull(confirm);
                Assert.Equal("other", boxes["WorkshopDavUser"].Text);
                confirm!(); await Task.Delay(20);
                Assert.Equal(1, calls);
            }
            finally { window.Close(); }
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task Invalid_address_never_calls_the_connection_and_network_failure_keeps_the_form()
    {
        await using var session = HeadlessUnitTestSession.StartNew(typeof(EstimateTestApplication));
        await session.Dispatch(async () =>
        {
            var calls = 0;
            var page = new NextcloudConnectionPage(() => null, () => null,
                _ => { calls++; throw new IOException("failed"); }, () => Task.CompletedTask, () => { }, (_, _, confirm) => confirm());
            var window = new Window { Content = page }; window.Show();
            try
            {
                var boxes = page.GetVisualDescendants().OfType<TextBox>().ToDictionary(b => b.Name!);
                boxes["WorkshopDavUrl"].Text = "http://example.invalid/Atelier/";
                boxes["WorkshopDavUser"].Text = "user"; boxes["WorkshopDavPassword"].Text = "secret";
                var save = page.GetVisualDescendants().OfType<Button>().Single(b => b.Name == "WorkshopDavConnect");
                save.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                await Task.Delay(20);
                Assert.Equal(0, calls);
                boxes["WorkshopDavUrl"].Text = "https://example.invalid/Atelier/";
                save.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                await Task.Delay(20);
                Assert.Equal(1, calls);
                Assert.Equal("secret", boxes["WorkshopDavPassword"].Text);
                Assert.True(page.HasChanges);
                Assert.Contains(page.GetVisualDescendants().OfType<TextBlock>(), t => t.Text?.Contains("Connexion impossible") == true);
            }
            finally { window.Close(); }
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task Leaving_typed_credentials_requires_confirmation()
    {
        await using var session = HeadlessUnitTestSession.StartNew(typeof(EstimateTestApplication));
        await session.Dispatch(() =>
        {
            Action? confirm = null; var left = false;
            var page = new NextcloudConnectionPage(() => null, () => null, _ => Task.CompletedTask,
                () => Task.CompletedTask, () => { }, (_, _, action) => confirm = action);
            var window = new Window { Content = page }; window.Show();
            try
            {
                page.GetVisualDescendants().OfType<TextBox>().Single(b => b.Name == "WorkshopDavUser").Text = "draft";
                page.RequestLeave(() => left = true);
                Assert.NotNull(confirm); Assert.False(left); Assert.True(page.HasChanges);
                confirm!();
                Assert.True(left); Assert.False(page.HasChanges);
            }
            finally { window.Close(); }
            return true;
        }, CancellationToken.None);
    }
}
