namespace MS3DPRINT.Manager.Core.Files;

/// <summary>Spots files that Windows would run rather than open; project folders hold files received from clients.</summary>
public static class ExecutableFileGuard
{
    private static readonly HashSet<string> Extensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".exe", ".com", ".scr", ".pif", ".msi", ".msp", ".bat", ".cmd", ".ps1", ".psm1", ".vbs", ".vbe", ".js", ".jse",
        ".wsf", ".wsh", ".hta", ".lnk", ".url", ".reg", ".cpl", ".jar", ".dll", ".msc", ".gadget", ".appx", ".msix", ".application",
        // Help files run scripts, disk images mount with programs inside, Excel add-ins and shell shortcuts run code.
        ".chm", ".iso", ".img", ".vhd", ".vhdx", ".xll", ".scf", ".inf", ".sct", ".wsc", ".appref-ms", ".settingcontent-ms",
        ".library-ms", ".ps1xml", ".psd1"
    };

    public static bool IsExecutable(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        // Windows ignores trailing dots and spaces, so "setup.exe. " is still setup.exe.
        var trimmed = path.TrimEnd('.', ' ');
        return Extensions.Contains(Path.GetExtension(trimmed));
    }
}
