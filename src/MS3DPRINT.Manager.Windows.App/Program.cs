using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using MS3DPRINT.Manager.Desktop;

namespace MS3DPRINT.Manager.Windows.App;

internal static class Program
{
    [STAThread]
    public static void Main(string[] args)
    {
        // Installer/updater hooks: must run first (handles --veloapp-* arguments, may exit).
        Velopack.VelopackApp.Build().Run();
        // One Manager per user session: a second one could not hold the remote cache and would run without its server connection.
        using var single = new Mutex(false, @"Local\MS3DPRINT-Manager-single-instance");
        bool owned;
        // After « Redémarrer le logiciel » the previous instance is still closing: wait for it rather than wake it.
        try { owned = single.WaitOne(args.Contains("--after-restart") ? 15000 : 1500); } catch (AbandonedMutexException) { owned = true; }
        var showSurveillance = args.Any(a => a.StartsWith(WindowsToast.SurveillanceLink, StringComparison.OrdinalIgnoreCase));
        // A notification click starts this executable with the "ms3dprint://surveillance" link: wake the running one.
        using var wake = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\MS3DPRINT-Manager-show-surveillance");
        if (!owned) { if (showSurveillance) wake.Set(); else FocusRunningInstance(); return; }
        if (showSurveillance) Environment.SetEnvironmentVariable("MS3DPRINT_START_PAGE", "Surveillance");
        new Thread(() => { while (wake.WaitOne()) DesktopApplication.ShowPage?.Invoke("Surveillance"); }) { IsBackground = true, Name = "Surveillance link" }.Start();
        // Before any settings store is created: bring the preferences once kept next to the executable into the profile.
        try { MS3DPRINT.Manager.Core.Storage.LegacySettingsMigration.Run(MS3DPRINT.Manager.Core.Storage.ApplicationPaths.LegacyDataDirectory, MS3DPRINT.Manager.Core.Storage.ApplicationPaths.DataDirectory); }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException) { ErrorLog.Write(exception); }
        DesktopPreviewLauncher.OpenDocument = path =>
        {
            var preview = new DocumentPreviewWindow(path);
            var owner = (Application.Current?.ApplicationLifetime as IClassicDesktopStyleApplicationLifetime)?.MainWindow;
            if (owner is not null) preview.Show(owner); else preview.Show();
        };
        DesktopPreviewLauncher.OpenWith = path =>
        {
            var owner = (Application.Current?.ApplicationLifetime as IClassicDesktopStyleApplicationLifetime)?.MainWindow?.TryGetPlatformHandle()?.Handle ?? IntPtr.Zero;
            OpenWithDialog.Show(path, owner);
        };
        var ocr = new MS3DPRINT.Manager.Windows.WindowsOcrEngine();
        if (ocr.IsAvailable) MS3DPRINT.Manager.Core.Recognition.DocumentReader.Ocr = ocr;
        MS3DPRINT.Manager.Core.Recognition.DocumentReader.Rasterizer = new MS3DPRINT.Manager.Windows.WindowsPdfRasterizer();
        DesktopApplication.RemoteSessionStoreFactory = () => new MS3DPRINT.Manager.Windows.Remote.WindowsRemoteSessionStore();
        MS3DPRINT.Manager.Core.Remote.RemoteWorkspaceCache.Protect = MS3DPRINT.Manager.Windows.Remote.WindowsDataProtection.Protect;
        MS3DPRINT.Manager.Core.Remote.RemoteWorkspaceCache.Unprotect = MS3DPRINT.Manager.Windows.Remote.WindowsDataProtection.Unprotect;
        DesktopApplication.ReduceMotion = !ClientAreaAnimationsEnabled();
        ConfigureUpdates();
        DesktopApplication.BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
    }

    private static void FocusRunningInstance()
    {
        using var current = System.Diagnostics.Process.GetCurrentProcess();
        foreach (var other in System.Diagnostics.Process.GetProcessesByName(current.ProcessName))
        {
            using (other)
            {
                if (other.Id == current.Id || other.MainWindowHandle == IntPtr.Zero) continue;
                ShowWindow(other.MainWindowHandle, 9); // SW_RESTORE
                SetForegroundWindow(other.MainWindowHandle);
                return;
            }
        }
    }

    [System.Runtime.InteropServices.DllImport("user32.dll")] private static extern bool ShowWindow(IntPtr window, int command);
    [System.Runtime.InteropServices.DllImport("user32.dll")] private static extern bool SetForegroundWindow(IntPtr window);

    /// <summary>Update through Velopack, only when installed by Setup.exe; the application decides when to check and always asks before installing.</summary>
    private static void ConfigureUpdates()
    {
        var manager = new Velopack.UpdateManager(new Velopack.Sources.GithubSource("https://github.com/Maxdev72/MS3DPRINT-Manager", null, false));
        if (!manager.IsInstalled) return;
        Velopack.UpdateInfo? pending = null;
        UpdateService.Check = async () =>
        {
            pending = await manager.CheckForUpdatesAsync();
            return pending?.TargetFullRelease.Version.ToString();
        };
        UpdateService.Download = async () => { if (pending is not null) await manager.DownloadUpdatesAsync(pending); };
        UpdateService.InstallAfterExit = () => { if (pending is not null) manager.WaitExitThenApplyUpdates(pending, silent: false, restart: true); };
    }

    /// <summary>Windows "Show animations" setting (Settings > Accessibility > Visual effects).</summary>
    private static bool ClientAreaAnimationsEnabled()
    {
        const uint SpiGetClientAreaAnimation = 0x1042;
        return !SystemParametersInfo(SpiGetClientAreaAnimation, 0, out var enabled, 0) || enabled;
    }

    [System.Runtime.InteropServices.DllImport("user32.dll", SetLastError = true)]
    [return: System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.Bool)]
    private static extern bool SystemParametersInfo(uint action, uint param, [System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.Bool)] out bool value, uint winIni);
}
