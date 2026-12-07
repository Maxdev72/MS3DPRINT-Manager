using Android.App;
using Android.Content;
using Android.Content.PM;
using Android.Widget;

namespace MS3DPRINT.Manager.Companion.Services;

/// <summary>Android's answer to an update: asks the user when Android requires it, says so when it failed.</summary>
[BroadcastReceiver(Exported = false)]
public sealed class InstallResultReceiver : BroadcastReceiver
{
    public override void OnReceive(Context? context, Intent? intent)
    {
        if (context is null || intent is null) return;
        var status = intent.GetIntExtra(PackageInstaller.ExtraStatus, -999);
        if (status == (int)PackageInstallStatus.PendingUserAction)
        {
#pragma warning disable CA1422, CS0618 // the typed overload only exists from Android 13
            if (intent.GetParcelableExtra(Intent.ExtraIntent) is Intent confirm)
#pragma warning restore CA1422, CS0618
            {
                confirm.AddFlags(ActivityFlags.NewTask);
                context.StartActivity(confirm);
            }
        }
        else if (status != (int)PackageInstallStatus.Success)
            Toast.MakeText(context, "Mise à jour non installée. " + intent.GetStringExtra(PackageInstaller.ExtraStatusMessage), ToastLength.Long)!.Show();
    }
}
