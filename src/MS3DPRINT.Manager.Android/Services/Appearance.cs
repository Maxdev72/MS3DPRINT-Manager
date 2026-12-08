using MS3DPRINT.Manager.Core.Storage;

namespace MS3DPRINT.Manager.Companion.Services;

/// <summary>Réglages → Apparence: theme and accent, kept in the app's private storage (one line, separate from the PC's choice).</summary>
public static class Appearance
{
    private static string FilePath => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "apparence");

    public static ThemeAppearance Read()
    {
        try
        {
            var parts = File.Exists(FilePath) ? File.ReadAllText(FilePath).Split(' ', StringSplitOptions.RemoveEmptyEntries) : [];
            var theme = parts.Length > 0 && Enum.TryParse<ThemePreference>(parts[0], out var t) && t is ThemePreference.Automatic or ThemePreference.Light or ThemePreference.Dark ? t : ThemePreference.Automatic;
            var accent = parts.Length > 1 && Enum.TryParse<AccentPreference>(parts[1], out var a) && Enum.IsDefined(a) ? a : AccentPreference.Blue;
            return new ThemeAppearance(theme, accent);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException) { return new ThemeAppearance(); }
    }

    public static void Write(ThemeAppearance appearance) => File.WriteAllText(FilePath, $"{appearance.Theme} {appearance.Accent}");
}
