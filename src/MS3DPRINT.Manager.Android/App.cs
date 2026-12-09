using Avalonia;
using Avalonia.Controls;
using Avalonia.Styling;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Themes.Fluent;
using MS3DPRINT.Manager.Core.Storage;

namespace MS3DPRINT.Manager.Companion;

public sealed class App : Application
{
    public static MainView? Main { get; private set; }

    public override void Initialize()
    {
        var french = System.Globalization.CultureInfo.GetCultureInfo("fr-FR");
        System.Globalization.CultureInfo.DefaultThreadCurrentCulture = french; System.Globalization.CultureInfo.DefaultThreadCurrentUICulture = french;
        System.Globalization.CultureInfo.CurrentCulture = french; System.Globalization.CultureInfo.CurrentUICulture = french;
        Styles.Add(new FluentTheme());
        // Fluent's built-in English words (empty date and time fields, text menu).
        foreach (var (key, text) in French)
            Resources[key] = text;
        Ui.Ui.DisplayFont = new Avalonia.Media.FontFamily("avares://MS3DPRINT.Manager.Android/Assets/Fonts#Bricolage Grotesque");
        ApplyAppearance(Services.Appearance.Read());
        ActualThemeVariantChanged += (_, _) => { if (_appearance.Theme == ThemePreference.Automatic) { Paint(); Rebuild(inSettings: false); } };
    }

    private static readonly (string Key, string Text)[] French =
    [
        ("StringDatePickerDayText", "jour"), ("StringDatePickerMonthText", "mois"), ("StringDatePickerYearText", "année"),
        ("StringTimePickerHourText", "heure"), ("StringTimePickerMinuteText", "minute"), ("StringTimePickerSecondText", "seconde"),
        ("StringTextFlyoutCopyText", "Copier"), ("StringTextFlyoutCutText", "Couper"), ("StringTextFlyoutPasteText", "Coller"),
    ];

    private ThemeAppearance _appearance = new();
    private readonly List<Style> _fieldStyles = [];
    private ContentControl _host = new();

    /// <summary>Réglages → Apparence: Automatique follows the phone's light or dark mode, the two others force it.</summary>
    public void ApplyAppearance(ThemeAppearance appearance)
    {
        _appearance = appearance;
        RequestedThemeVariant = appearance.Theme switch { ThemePreference.Light => ThemeVariant.Light, ThemePreference.Dark => ThemeVariant.Dark, _ => ThemeVariant.Default };
        Paint();
        Rebuild(inSettings: true);
    }

    /// <summary>The screens took the old brushes when they were built: a fresh frame, reopened on Réglages where the choice was made.</summary>
    private void Rebuild(bool inSettings)
    {
        if (Main is null) return;
        Main.Retire();
        _host.Content = Main = new MainView(restart: true, inSettings);
    }

    private void Paint()
    {
        Ui.Pal.Apply(ActualThemeVariant == ThemeVariant.Dark, _appearance.Accent);
        // Fluent's own controls (check boxes, sliders, selection) take the same accent.
        foreach (var key in new[] { "SystemAccentColor", "SystemAccentColorDark1", "SystemAccentColorDark2", "SystemAccentColorDark3", "SystemAccentColorLight1", "SystemAccentColorLight2", "SystemAccentColorLight3" })
            Resources[key] = Ui.Pal.Accent.Color;
        // Fluent paints a focused field black; keep the app's raised surface with an accent outline instead.
        foreach (var old in _fieldStyles) Styles.Remove(old);
        _fieldStyles.Clear();
        foreach (var state in new[] { ":focus", ":pointerover", ":focus:pointerover" })
        {
            var style = new Style(x => x.OfType<TextBox>().Class(state).Template().OfType<Border>().Name("PART_BorderElement"));
            style.Setters.Add(new Setter(Border.BackgroundProperty, Ui.Pal.Raised));
            style.Setters.Add(new Setter(Border.BorderBrushProperty, state.StartsWith(":focus") ? Ui.Pal.Accent : Ui.Pal.Border));
            Styles.Add(style); _fieldStyles.Add(style);
        }
    }

    public override void OnFrameworkInitializationCompleted()
    {
        // Android keeps the first view it is given: a fixed host whose content is swapped when the appearance changes.
        if (ApplicationLifetime is ISingleViewApplicationLifetime single)
        {
            _host = new ContentControl { Content = Main = new MainView() };
            // Android's « Taille de la police » enlarges the whole app in step (capped so a phone screen still holds a form).
            var scale = Math.Clamp(Android.App.Application.Context.Resources?.Configuration?.FontScale ?? 1f, 1f, 1.35f);
            single.MainView = scale > 1.01f
                ? new ContentControl { Content = new LayoutTransformControl { LayoutTransform = new Avalonia.Media.ScaleTransform(scale, scale), Child = _host } } // the outer box keeps the system bars' margins
                : _host;
        }
        base.OnFrameworkInitializationCompleted();
    }
}
