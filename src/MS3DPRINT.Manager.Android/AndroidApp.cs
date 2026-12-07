using Android.App;
using Android.Runtime;
using Avalonia;
using Avalonia.Android;

namespace MS3DPRINT.Manager.Companion;

[Application(Icon = "@mipmap/ic_launcher", RoundIcon = "@mipmap/ic_launcher_round", Label = "MS3DPRINT Compagnon")]
public class AndroidApp : AvaloniaAndroidApplication<App>
{
    public AndroidApp(IntPtr handle, JniHandleOwnership transfer) : base(handle, transfer)
    {
        // A crash closes the app without a word: keep its cause for Réglages.
        AndroidEnvironment.UnhandledExceptionRaiser += (_, args) => Services.LastError.Record(args.Exception);
        AppDomain.CurrentDomain.UnhandledException += (_, args) => { if (args.ExceptionObject is Exception exception) Services.LastError.Record(exception); };
        TaskScheduler.UnobservedTaskException += (_, args) => Services.LastError.Record(args.Exception);
    }

    protected override AppBuilder CustomizeAppBuilder(AppBuilder builder) => base.CustomizeAppBuilder(builder);
}
