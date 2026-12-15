using Android.App;
using Android.Content;
using Android.Content.PM;
using Android.Views;
using AndroidX.Activity;
using Avalonia;
using Avalonia.Android;

namespace MS3DPRINT.Manager.Companion;


[Activity(Label = "MS3DPRINT Compagnon", Icon = "@mipmap/ic_launcher", RoundIcon = "@mipmap/ic_launcher_round", Theme = "@style/MyTheme.NoActionBar", MainLauncher = true, LaunchMode = LaunchMode.SingleTask, WindowSoftInputMode = SoftInput.AdjustResize,
    ConfigurationChanges = ConfigChanges.Orientation | ConfigChanges.ScreenSize | ConfigChanges.UiMode | ConfigChanges.ScreenLayout | ConfigChanges.SmallestScreenSize | ConfigChanges.Keyboard | ConfigChanges.KeyboardHidden)]
[IntentFilter([Intent.ActionSend], Categories = [Intent.CategoryDefault], DataMimeType = "text/plain", Label = "Nouvelle demande")]
public class MainActivity : AvaloniaMainActivity
{
    public static MainActivity? Instance { get; private set; }

    protected override void OnCreate(Android.OS.Bundle? savedInstanceState)
    {
        Instance = this;
        // Android's « Supprimer les animations » sets the animator scale to 0: the app then stays still too.
        Ui.Motion.Enabled = Android.Provider.Settings.Global.GetFloat(ContentResolver, Android.Provider.Settings.Global.AnimatorDurationScale, 1f) > 0;
        Ui.Motion.Haptic = () => Window?.DecorView.PerformHapticFeedback(OperatingSystem.IsAndroidVersionAtLeast(30) ? FeedbackConstants.Confirm : FeedbackConstants.VirtualKey);
        Services.NativeDialogs.Install();
        base.OnCreate(savedInstanceState);
        OnBackPressedDispatcher.AddCallback(this, new BackCallback(this));
        Receive(Intent);
    }

    protected override void OnNewIntent(Intent? intent)
    {
        base.OnNewIntent(intent);
        Receive(intent);
    }

    /// <summary>Text shared from WhatsApp, Messages or a mail app opens a new request; the app it came from picks the source.</summary>
    private void Receive(Intent? intent)
    {
        if (intent?.Action != Intent.ActionSend || intent.GetStringExtra(Intent.ExtraText) is not { Length: > 0 } text) return;
        intent.SetAction(null); // handled once, not again after a rotation or a return to the app
        if (intent.GetStringExtra(Intent.ExtraSubject) is { Length: > 0 } subject && !text.StartsWith(subject, StringComparison.Ordinal)) text = subject + Environment.NewLine + Environment.NewLine + text;
        var from = Referrer?.Host ?? "";
        var source = from.Contains("whatsapp") ? "whatsapp"
            : from.Contains("messaging") || from.Contains("mms") || from.Contains("sms") ? "sms"
            : from.Contains("mail") || from.Contains("gm") || from.Contains("outlook") ? "mail" : "autre";
        // The frame may still be starting: hand the text over once it is on screen.
        Avalonia.Threading.Dispatcher.UIThread.Post(() => App.Main?.Shared(text.Length > 10000 ? text[..10000] : text, source), Avalonia.Threading.DispatcherPriority.Background);
    }

    protected override void OnResume()
    {
        base.OnResume();
        App.Main?.Resumed();
    }

    protected override void OnPause()
    {
        App.Main?.Suspended();
        base.OnPause();
    }

    /// <summary>Android 13+ no longer calls OnBackPressed: the app registers its own callback and goes to the background when it has nothing left to close.</summary>
    private sealed class BackCallback(MainActivity activity) : OnBackPressedCallback(true)
    {
        public override void HandleOnBackPressed()
        {
            if (App.Main?.HandleBack() == true) return;
            activity.MoveTaskToBack(true);
        }
    }

    public override void OnRequestPermissionsResult(int requestCode, string[] permissions, Permission[] grantResults)
    {
        base.OnRequestPermissionsResult(requestCode, permissions, grantResults);
        Services.PhoneAgenda.OnPermission(requestCode);
    }

    protected override void OnActivityResult(int requestCode, Result resultCode, Intent? data)
    {
        base.OnActivityResult(requestCode, resultCode, data);
        CameraCapture.OnResult(this, requestCode, resultCode);
    }
}
