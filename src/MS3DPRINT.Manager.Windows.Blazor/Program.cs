using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using Microsoft.Extensions.DependencyInjection;
using MS3DPRINT.Manager.Core.Storage;
using MS3DPRINT.Manager.Desktop;
using MS3DPRINT.Manager.Ui.Platform;

namespace MS3DPRINT.Manager.Windows.Blazor;

/// <summary>Start-up of the Windows app (Blazor Hybrid).</summary>
internal static class Program
{
    /// <summary>The link once used by Windows notifications; a notification left in the Windows centre still opens Surveillance.</summary>
    private const string SurveillanceLink = "ms3dprint://surveillance";

    [STAThread]
    public static void Main(string[] args)
    {
        // Installer/updater hooks: must run first (handles --veloapp-* arguments, may exit).
        Velopack.VelopackApp.Build().Run();
        // One Manager per user session, shared with the Avalonia version: both use the same workspace and remote cache.
#if DEBUG
        // Development build only: may run beside the installed Manager to compare both interfaces.
        const string Suffix = "-blazor-dev";
#else
        const string Suffix = "";
#endif
        using var single = new Mutex(false, @"Local\MS3DPRINT-Manager-single-instance" + Suffix);
        bool owned;
        // After « Redémarrer le logiciel » the previous instance is still closing: wait for it rather than wake it.
        try { owned = single.WaitOne(args.Contains("--after-restart") ? 15000 : 1500); } catch (AbandonedMutexException) { owned = true; }
        var showSurveillance = args.Any(a => a.StartsWith(SurveillanceLink, StringComparison.OrdinalIgnoreCase));
        // A notification click starts this executable with the link: wake the running one.
        using var wake = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\MS3DPRINT-Manager-show-surveillance" + Suffix);
        if (!owned) { if (showSurveillance) wake.Set(); else FocusRunningInstance(); return; }

        // Before any settings store is created: bring the preferences once kept next to the executable into the profile.
        try { LegacySettingsMigration.Run(ApplicationPaths.LegacyDataDirectory, ApplicationPaths.DataDirectory); }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException) { ErrorLog.Write(exception); }
        LocalProtection.Protect = Remote.WindowsDataProtection.Protect;
        LocalProtection.Unprotect = Remote.WindowsDataProtection.Unprotect;
        // Share of the processor the heavy work may take (Paramètres → Application → Performances).
        MS3DPRINT.Estimator.Parallelism.Apply(new PerformanceSettings().Load());
        // « Afficher les animations » of Windows reaches the pages as prefers-reduced-motion, honoured by app.css.
        ConfigureUpdates();

        var app = new Application { ShutdownMode = ShutdownMode.OnMainWindowClose };
        app.DispatcherUnhandledException += (_, e) =>
        {
            ErrorLog.Write(e.Exception);
            // WebView2 rebuilds its Direct3D surface after a display change (sleep, screen off, resolution) and sometimes
            // fails once; it draws again at the next change. Closing the application for it would lose the user's work.
            if (e.Exception.StackTrace?.Contains("Microsoft.Web.WebView2.Wpf", StringComparison.Ordinal) == true) e.Handled = true;
            // When it does not, the window concerned stays blank (seen after sleep with the window in the notification area).
            if (e.Exception.StackTrace?.Contains("RecoverAfterDisplayChange", StringComparison.Ordinal) == true) MainWindow.OnDisplayLost();
        };
        // A background task that failed unobserved (fire and forget) still leaves its trace.
        TaskScheduler.UnobservedTaskException += (_, e) => { ErrorLog.Write(e.Exception); e.SetObserved(); };
        var services = MainWindow.BuildServices();
        var desktop = (WpfDesktop)services.GetRequiredService<IDesktop>();
        // The status links start with the application: the end of a print or an alert is announced from any page.
        var monitor = services.GetRequiredService<Desktop.Printers.PrinterMonitor>();
        var notifications = services.GetRequiredService<Notifications>();
        // A failed print is an error; a pause or a printer alert needs a look (amber); a finished print is information.
        monitor.Announced += (title, body, error) => notifications.Add(new NotificationEntry(title, body, false, null)
        {
            Level = !error ? NotificationLevel.Info : title.StartsWith("Impression en échec", StringComparison.Ordinal) ? NotificationLevel.Error : NotificationLevel.Warning,
            Link = ("Voir sur Surveillance", "surveillance"),
        });
        _ = monitor.RefreshAsync(new WorkspaceLocation().Resolve());
        app.Exit += (_, _) => monitor.Dispose();
        // Takes in the work done on the phone (Compagnon) on the local workshop.
        var mobile = services.GetRequiredService<MobilePublisher>();
        mobile.Start();
        new Thread(() => { while (wake.WaitOne()) desktop.ShowPage("surveillance"); }) { IsBackground = true, Name = "Surveillance link" }.Start();
        // Once the main window is up: the other full windows left open last time come back on their screen.
        app.Dispatcher.BeginInvoke(desktop.RestoreWindows, System.Windows.Threading.DispatcherPriority.ApplicationIdle);
        app.Run(new MainWindow(services, showSurveillance ? "/surveillance" : "/"));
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

    [DllImport("user32.dll")] private static extern bool ShowWindow(IntPtr window, int command);
    [DllImport("user32.dll")] private static extern bool SetForegroundWindow(IntPtr window);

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
}
