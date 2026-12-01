namespace MS3DPRINT.Manager.Desktop.Rendering;

/// <summary>A filament colour offered on the render page: its name, its #RRGGBB code and the surface it gives.</summary>
public sealed record RenderColor(string Label, string Hex, string Finish)
{
    /// <summary>Identifies the colour with its finish, for the list of removed colours.</summary>
    public string Key => Hex.ToUpperInvariant() + "|" + Finish;
}
