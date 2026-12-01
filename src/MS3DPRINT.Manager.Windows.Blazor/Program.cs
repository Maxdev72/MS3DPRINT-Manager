using System.IO;
using System.Windows;
using MS3DPRINT.Manager.Core.Storage;

namespace MS3DPRINT.Manager.Windows.Blazor;

/// <summary>Start-up of the Blazor version; mirrors MS3DPRINT.Manager.Windows.App/Program.cs step by step.</summary>
internal static class Program
{
    [STAThread]
    public static void Main(string[] args)
    {
        // Installer/updater hooks: must run first (handles --veloapp-* arguments, may exit).
        Velopack.VelopackApp.Build().Run();
        // One Manager per user session, shared with the Avalonia version: both use the same workspace and remote cache.
#if DEBUG
        // Development build only: may run beside the installed Manager to compare both interfaces.
        using var single = new Mutex(false, @"Local\MS3DPRINT-Manager-blazor-dev");
#else
        using var single = new Mutex(false, @"Local\MS3DPRINT-Manager-single-instance");
#endif
        bool owned;
        try { owned = single.WaitOne(args.Contains("--after-restart") ? 15000 : 1500); } catch (AbandonedMutexException) { owned = true; }
        if (!owned) return; // shortcut: the running instance is not brought to the front yet; port FocusRunningInstance and the surveillance link with the shell.
        // Before any settings store is created: bring the preferences once kept next to the executable into the profile.
        try { LegacySettingsMigration.Run(ApplicationPaths.LegacyDataDirectory, ApplicationPaths.DataDirectory); }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException) { }
        var ocr = new WindowsOcrEngine();
        if (ocr.IsAvailable) Core.Recognition.DocumentReader.Ocr = ocr;
        Core.Recognition.DocumentReader.Rasterizer = new WindowsPdfRasterizer();
        LocalProtection.Protect = Remote.WindowsDataProtection.Protect;
        LocalProtection.Unprotect = Remote.WindowsDataProtection.Unprotect;

        var app = new Application { ShutdownMode = ShutdownMode.OnMainWindowClose };
        app.Run(new MainWindow(MainWindow.BuildServices()));
    }
}
