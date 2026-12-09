using Avalonia;
using Avalonia.Headless;

namespace MS3DPRINT.Manager.Core.Tests.Estimates;

// Headless Avalonia host for the Compagnon page tests (same Fluent theme as the phone app).
public sealed class EstimateTestApplication : Application
{
    public override void Initialize()
    {
        RequestedThemeVariant = Avalonia.Styling.ThemeVariant.Dark;
        Styles.Add(new Avalonia.Themes.Fluent.FluentTheme());
    }
    public static AppBuilder BuildAvaloniaApp() => AppBuilder.Configure<EstimateTestApplication>().UseSkia().UseHeadless(new() { UseHeadlessDrawing = false });
}
