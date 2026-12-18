using System.Text.Json;
using MS3DPRINT.Manager.Core.Storage;

namespace MS3DPRINT.Manager.Ui.Platform;

/// <summary>Détaillées or Compactes, and the width of a card (the number of columns follows the window).</summary>
public sealed record SurveillanceView(bool Compact = false, int CardWidth = 420);

/// <summary>A box of the home page on its 3 × 6 grid: column and band of its top-left slot (from 1), width and height in slots.</summary>
public sealed record DashTile(string Id, int C, int R, int W, int H);

/// <summary>Interface choices kept between sessions and shared by every window (theme…), in the user's data folder.</summary>
public sealed class UiPreferences
{
    private sealed record Saved(bool Dark = true, int ProjectSort = -1, bool ProjectSortAscending = true, SurveillanceView? Surveillance = null, DashTile[]? Board = null, bool ComposeLarge = true, bool ComposeDocked = true, bool RequestColumns = false);

    private readonly string _path;
    private Saved _saved;

    public UiPreferences() : this(Path.Combine(ApplicationPaths.DataDirectory, "interface.json")) { }

    public UiPreferences(string path)
    {
        _path = path;
        try { _saved = JsonSerializer.Deserialize<Saved>(File.ReadAllText(path)) ?? new(); }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException) { _saved = new(); }
    }

    /// <summary>Raised after a change, so every open window follows.</summary>
    public event Action? Changed;

    public bool Dark
    {
        get => _saved.Dark;
        set { if (value == _saved.Dark) return; _saved = _saved with { Dark = value }; Save(); Changed?.Invoke(); }
    }

    /// <summary>The sort of the project list (column, -1 none, 5 priority), kept like the current version's window preferences.</summary>
    public (int Column, bool Ascending) ProjectSort
    {
        get => (_saved.ProjectSort, _saved.ProjectSortAscending);
        set { _saved = _saved with { ProjectSort = value.Column, ProjectSortAscending = value.Ascending }; Save(); }
    }

    /// <summary>How the Surveillance cards are shown, followed by every window.</summary>
    public SurveillanceView Surveillance
    {
        get => _saved.Surveillance ?? new();
        set { _saved = _saved with { Surveillance = value }; Save(); Changed?.Invoke(); }
    }

    /// <summary>The layout of the home page's boxes, null for the one it ships with. Not raised to other windows: only the home page reads it.</summary>
    public IReadOnlyList<DashTile>? Dashboard
    {
        get => _saved.Board;
        set { _saved = _saved with { Board = value?.ToArray() }; Save(); }
    }

    /// <summary>The windows for writing (new message, reply) open over the whole page, unless « Taille normale » was the last choice.</summary>
    public bool ComposeLarge
    {
        get => _saved.ComposeLarge;
        set { if (value == _saved.ComposeLarge) return; _saved = _saved with { ComposeLarge = value }; Save(); }
    }

    /// <summary>The new message is written in the Email page's reading column, unless « Fenêtre flottante » was the last choice.</summary>
    public bool ComposeDocked
    {
        get => _saved.ComposeDocked;
        set { if (value == _saved.ComposeDocked) return; _saved = _saved with { ComposeDocked = value }; Save(); }
    }

    /// <summary>Demandes in columns rather than the list (18 December 2026: the list by default; « RequestLanes » of 1.17 is no longer read).</summary>
    public bool RequestColumns
    {
        get => _saved.RequestColumns;
        set { if (value == _saved.RequestColumns) return; _saved = _saved with { RequestColumns = value }; Save(); }
    }

    private void Save()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
            // Written beside, then swapped: a crash never leaves half a file.
            File.WriteAllText(_path + ".tmp", JsonSerializer.Serialize(_saved));
            File.Move(_path + ".tmp", _path, overwrite: true);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException) { } // the choice still applies to this session
    }
}
