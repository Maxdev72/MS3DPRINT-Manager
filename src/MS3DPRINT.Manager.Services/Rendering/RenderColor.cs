namespace MS3DPRINT.Manager.Desktop.Rendering;

/// <summary>A filament colour offered on the render page: its name, its #RRGGBB code and the surface it gives.</summary>
public sealed record RenderColor(string Label, string Hex, string Finish)
{
    /// <summary>Identifies the colour with its finish, for the list of removed colours.</summary>
    public string Key => Hex.ToUpperInvariant() + "|" + Finish;
}

/// <summary>The surface a filament gives, guessed from its material and name (moved from MainWindow.Render.cs).</summary>
public static class RenderFinishes
{
    /// <summary>Carbon or glass filled (CF, GF) renders grainy, silk shines like metal, PETG is glossy, everything else matte.</summary>
    public static string Guess(string materialAndName)
        => System.Text.RegularExpressions.Regex.IsMatch(materialAndName, @"\bCF\b|carbon", System.Text.RegularExpressions.RegexOptions.IgnoreCase) ? "carbon"
            : System.Text.RegularExpressions.Regex.IsMatch(materialAndName, @"\bGF\b|glass|verre", System.Text.RegularExpressions.RegexOptions.IgnoreCase) ? "glassfiber"
            : materialAndName.Contains("phospho", StringComparison.OrdinalIgnoreCase) || materialAndName.Contains("glow", StringComparison.OrdinalIgnoreCase) ? "glow"
            : materialAndName.Contains("silk", StringComparison.OrdinalIgnoreCase) || materialAndName.Contains("soie", StringComparison.OrdinalIgnoreCase) ? "silk"
            : materialAndName.Contains("PETG", StringComparison.OrdinalIgnoreCase) ? "glossy" : "matte";
}
