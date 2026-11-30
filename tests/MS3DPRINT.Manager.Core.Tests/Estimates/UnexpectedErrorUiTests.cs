using System.Reflection;
using Avalonia.Threading;
using MS3DPRINT.Manager.Desktop;

namespace MS3DPRINT.Manager.Core.Tests.Estimates;

public sealed partial class EstimateUiTests
{
    [Fact]
    public Task A_program_error_offers_a_restart_but_a_disk_error_only_shows_a_message() => Run(async () =>
    {
        var owner = await Open(); owner.Show();
        try
        {
            owner.ReportUnexpectedError(new IOException("fichier verrouillé"));
            await Task.Delay(50); Dispatcher.UIThread.RunJobs();
            Assert.Null(typeof(MainWindow).GetField("_panel", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(owner));

            // A program error may have left an operation half done: restarting from what is saved is offered.
            owner.ReportUnexpectedError(new InvalidOperationException("état incohérent"));
            await WaitForDialog<ConfirmRestartWindow>(owner);
            DialogAction(owner, "Continuer quand même");
        }
        finally { CloseInvoiceTestPanel(owner); owner.Close(); }
    });
}
