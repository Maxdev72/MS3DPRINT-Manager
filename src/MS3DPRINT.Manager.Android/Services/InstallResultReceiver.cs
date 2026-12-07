using Android.App;
using Android.Content;
using Android.Content.PM;
using Android.Widget;

namespace MS3DPRINT.Manager.Companion.Services;

/// <summary>Android's answer to an update: asks the user when Android requires it, says so when it failed (not when the user cancelled).</summary>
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
        else if (status != (int)PackageInstallStatus.Success && status != (int)PackageInstallStatus.FailureAborted)
        {
            // Android's status text is English and technical: it goes to the log only.
            Android.Util.Log.Warn("MS3DPRINT", $"Mise à jour refusée ({status}) : {intent.GetStringExtra(PackageInstaller.ExtraStatusMessage)}");
            // A new signing key cannot replace the installed app: retrying would fail again, so say what to do instead.
            var conflict = status == (int)PackageInstallStatus.FailureConflict || status == (int)PackageInstallStatus.FailureIncompatible;
            Toast.MakeText(context, conflict
                ? "Cette version demande une réinstallation manuelle (nouvelle signature). Voir INSTALLATION.txt."
                : "La mise à jour n’a pas été installée. Réessayez depuis le Compagnon.", ToastLength.Long)!.Show();
        }
    }
}
