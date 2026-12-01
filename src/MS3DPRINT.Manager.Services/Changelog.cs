namespace MS3DPRINT.Manager.Desktop;

/// <summary>The CHANGELOG.md of the repository, built into the application.</summary>
public static class Changelog
{
    public static string Text()
    {
        using var stream = typeof(Changelog).Assembly.GetManifestResourceStream("CHANGELOG.md");
        if (stream is null) return "Journal des modifications indisponible.";
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }
}
