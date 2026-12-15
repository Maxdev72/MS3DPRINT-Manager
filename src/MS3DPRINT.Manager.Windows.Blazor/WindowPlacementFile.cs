using System.IO;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Windows;
using MS3DPRINT.Manager.Core.Storage;

namespace MS3DPRINT.Manager.Windows.Blazor;

/// <summary>
/// Size, state and position of a window between launches, in the same file as the current version (window.json,
/// surveillance-window.json); fields this version does not use (project sort) are kept as they are.
/// </summary>
internal sealed class WindowPlacementFile(string name)
{
    private readonly string _path = Environment.GetEnvironmentVariable("MS3DPRINT_WINDOW_FILE") is { } test
        ? Path.Combine(Path.GetDirectoryName(test)!, name)
        : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData, Environment.SpecialFolderOption.DoNotVerify), "MS3DPRINT Manager", name);

    private JsonObject Read()
    {
        try { return File.Exists(_path) && JsonNode.Parse(File.ReadAllText(_path)) is JsonObject saved ? saved : new JsonObject(); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException) { return new JsonObject(); }
    }

    private void Write(JsonObject value)
    {
        try { Directory.CreateDirectory(Path.GetDirectoryName(_path)!); AtomicFile.WriteAllText(_path, value.ToJsonString()); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { } // never in the way of closing the window
    }

    /// <summary>"quit" or "tray" once the user chose what the close button does; null asks.</summary>
    public string? CloseAction
    {
        get
        {
            try { return Read()["CloseAction"]?.GetValue<string>() is { } action && action is "quit" or "tray" ? action : null; }
            catch (InvalidOperationException) { return null; }
        }
        set { var saved = Read(); saved["CloseAction"] = value; Write(saved); }
    }

    /// <summary>The page shown by another full window (second screen), reopened at the next start while <see cref="Open"/>.</summary>
    public string? Page
    {
        get { try { return Read()["Page"]?.GetValue<string>(); } catch (InvalidOperationException) { return null; } }
        set { var saved = Read(); saved["Page"] = value; Write(saved); }
    }

    public bool Open
    {
        get { try { return Read()["Open"]?.GetValue<bool>() == true; } catch (InvalidOperationException) { return false; } }
        set { var saved = Read(); saved["Open"] = value; Write(saved); }
    }

    /// <summary>Puts the window where it was, when that place is still on a screen; centred otherwise.</summary>
    public void Restore(Window window)
    {
        var saved = Read();
        double width, height;
        try { width = saved["Width"]?.GetValue<double>() ?? 0; height = saved["Height"]?.GetValue<double>() ?? 0; }
        catch (Exception e) when (e is InvalidOperationException or FormatException) { return; }
        if (width is <= 100 or >= 20000 || height is <= 100 or >= 20000) return;
        window.Width = width; window.Height = height;
        if (Int(saved["X"]) is { } x && Int(saved["Y"]) is { } y && Reachable(x, y, width))
        {
            window.WindowStartupLocation = WindowStartupLocation.Manual;
            window.Left = x; window.Top = y;
        }
        if (saved["Maximized"]?.GetValue<bool>() == true) window.WindowState = WindowState.Maximized;
    }

    private static int? Int(JsonNode? node)
    {
        try { return node is JsonValue value && value.TryGetValue<int>(out var number) ? number : null; }
        catch (InvalidOperationException) { return null; }
    }

    /// <summary>The title bar must stay reachable: a monitor unplugged or a resolution change must not leave the window out of sight.</summary>
    private static bool Reachable(double x, double y, double width)
    {
        var screen = new Rect(SystemParameters.VirtualScreenLeft, SystemParameters.VirtualScreenTop, SystemParameters.VirtualScreenWidth, SystemParameters.VirtualScreenHeight);
        var bar = new Rect(x, y, Math.Max(1, width), 40);
        bar.Intersect(screen);
        return !bar.IsEmpty && bar.Width >= 120 && bar.Height >= 30;
    }

    public void Save(Window window)
    {
        var bounds = window.WindowState == WindowState.Normal ? new Rect(window.Left, window.Top, window.Width, window.Height) : window.RestoreBounds;
        if (bounds.IsEmpty) return;
        var saved = Read();
        saved["Width"] = bounds.Width; saved["Height"] = bounds.Height;
        saved["Maximized"] = window.WindowState == WindowState.Maximized;
        saved["X"] = (int)bounds.Left; saved["Y"] = (int)bounds.Top;
        Write(saved);
    }
}
