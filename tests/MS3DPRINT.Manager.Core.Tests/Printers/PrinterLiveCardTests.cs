using System.Reflection;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Threading;
using MS3DPRINT.Manager.Core.Printers;
using MS3DPRINT.Manager.Core.Tests.Estimates;
using MS3DPRINT.Manager.Desktop.Printers;

namespace MS3DPRINT.Manager.Core.Tests.Printers;

[Collection("WorkspaceEnvironment")]
public sealed class PrinterLiveCardTests
{
    [Fact]
    public void Finish_time_names_today_tomorrow_or_the_date()
    {
        var now = new DateTime(2026, 11, 25, 10, 0, 0);
        Assert.Equal("aujourd’hui à 14:32", PrinterLiveCard.FinishTime(now.Date.AddHours(14).AddMinutes(32), now));
        Assert.Equal("demain à 07:46", PrinterLiveCard.FinishTime(now.Date.AddDays(1).AddHours(7).AddMinutes(46), now));
        Assert.Equal("vendredi 27 novembre à 09:10", PrinterLiveCard.FinishTime(now.Date.AddDays(2).AddHours(9).AddMinutes(10), now));
        Assert.Equal("demain", PrinterLiveCard.FinishDay(now.Date.AddDays(1).AddHours(7), now));
        Assert.Equal("ven. 27 nov.", PrinterLiveCard.FinishDay(now.Date.AddDays(2).AddHours(9), now));
    }

    [Fact]
    public async Task One_failed_attempt_is_not_reported_offline()
    {
        // Nothing listens on the loopback MQTT port: every attempt is refused at once, so only the retry delay separates them.
        var retry = TimeSpan.FromMilliseconds(600);
        var reported = new TaskCompletionSource<TimeSpan>();
        var clock = System.Diagnostics.Stopwatch.StartNew();
        using var cancel = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        var watch = BambuLink.WatchStatusAsync(new("127.0.0.1", "X", "x"), _ => { }, _ => reported.TrySetResult(clock.Elapsed), cancel.Token, retry);
        var elapsed = await reported.Task.WaitAsync(cancel.Token);
        cancel.Cancel();
        await watch;
        Assert.True(elapsed >= retry, $"offline reported after {elapsed.TotalMilliseconds} ms, before a second attempt");
    }

    [Fact]
    public async Task Cards_render_printing_idle_and_offline_states()
    {
        await using var session = HeadlessUnitTestSession.StartNew(typeof(EstimateTestApplication));
        await session.Dispatch(() =>
        {
            PrinterLiveCard Card(string model, Action<PrinterLiveCard> state)
            {
                var now = DateTimeOffset.UtcNow;
                var card = new PrinterLiveCard(new PrinterProfile(Guid.NewGuid(), "Bambu Lab", model, "Bambu Lab " + model, 0, "", true, now, now), new("192.0.2.1", "X", "x"), connect: false);
                state(card);
                return card;
            }
            Control Summary()
            {
                var row = new Grid { ColumnDefinitions = new("*,*,*,*"), ColumnSpacing = 24 };
                var stages = new[] { new StatStage("Imprimantes"), new StatStage("En impression", "CyanBrush", "IconPlay"), new StatStage("Hors ligne", "WarningBrush", "IconAlert"), new StatStage("Prochaine fin", "SuccessBrush", "IconClock") };
                stages[0].Set("3", "Suivies en direct"); stages[1].Set("1", "Avancement sur chaque carte"); stages[2].Set("1", "Injoignables ou en connexion"); stages[3].Set("14:09", "aujourd’hui · Bambu Lab H2D");
                for (var i = 0; i < 4; i++) { Grid.SetColumn(stages[i], i); row.Children.Add(stages[i]); }
                return row;
            }
            void Show(PrinterLiveCard card, BambuStatus status) => typeof(PrinterLiveCard).GetMethod("Show", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(card, [status]);
            var printing = Card("H2D", c => Show(c, new BambuStatus("RUNNING", 57, 89, 77, 465, "Système de récupération d'eau - 90mm.stl_1 + Système de récupération d'eau - 90mm.stl_2",
                244, 245, 70, 70, 34, [new(0x05000100, 0x00030004, new DateTime(2026, 11, 25, 15, 36, 0)), new(0x05030000, 0x00030029)], [new("PLA", "F28C38"), new("PETG", "FFFFFF"), new("PP-GF", "FFFFFF"), new("PLA-S", "1E1E1E")], SecondNozzle: 47)));
            var idle = Card("A1", c => Show(c, new BambuStatus("FINISH", 100, 0, 200, 200, "Support", 26, 0, 24, 0, null, [], [new("PLA", "3D7BD9")])));
            var offline = Card("H2S", c => typeof(PrinterLiveCard).GetMethod("ShowOffline", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(c, ["Imprimante injoignable : vérifiez l’adresse et qu’elle est allumée."]));
            var grid = new UniformGrid { Columns = 3, Children = { printing, idle, offline } };
            var window = new Window { Width = 1440, Height = 1040, Content = new StackPanel { Margin = new(24), Spacing = 24, Children = { Summary(), grid } } };
            window.Show();
            Dispatcher.UIThread.RunJobs(); window.UpdateLayout(); AvaloniaHeadlessPlatform.ForceRenderTimerTick();
            using var frame = window.CaptureRenderedFrame();
            Assert.NotNull(frame);
            frame.Save(Path.Combine(Path.GetTempPath(), "ms3dprint-surveillance.png"), new Avalonia.Media.Imaging.PngBitmapEncoderOptions());
            Assert.Equal("Hors ligne", offline.GetVisualDescendantsText().First(t => t is "Hors ligne"));
            // Every state keeps the same card size; done and offline show one panel in place of the facts.
            double Content(PrinterLiveCard card) => ((Panel)card.Child!).Children.OfType<LayoutTransformControl>().Single().Child!.DesiredSize.Height;
            Assert.Equal(Content(printing), Content(idle), 1);
            Assert.Equal(Content(printing), Content(offline), 1);
            Assert.Contains(Avalonia.VisualTree.VisualExtensions.GetVisualDescendants(idle).OfType<TextBlock>(), t => t.Text == "Impression terminée" && t.IsEffectivelyVisible);
            Assert.Contains(Avalonia.VisualTree.VisualExtensions.GetVisualDescendants(offline).OfType<TextBlock>(), t => t.Text == "Nouvel essai automatique" && t.IsEffectivelyVisible);
            Assert.DoesNotContain(Avalonia.VisualTree.VisualExtensions.GetVisualDescendants(printing).OfType<TextBlock>(), t => t.Text is "Impression terminée" or "Nouvel essai automatique" && t.IsEffectivelyVisible);
            // Compact: temperatures and AMS hidden, the camera and the progress stay.
            foreach (var card in new[] { printing, idle, offline }) card.SetCompact(true);
            window.Width = 1100;
            Dispatcher.UIThread.RunJobs(); window.UpdateLayout(); AvaloniaHeadlessPlatform.ForceRenderTimerTick();
            using (var compact = window.CaptureRenderedFrame()) compact!.Save(Path.Combine(Path.GetTempPath(), "ms3dprint-surveillance-compact.png"), new Avalonia.Media.Imaging.PngBitmapEncoderOptions());
            Assert.DoesNotContain(Avalonia.VisualTree.VisualExtensions.GetVisualDescendants(printing).OfType<TextBlock>(), t => t.Text == "TEMPÉRATURES" && t.IsEffectivelyVisible);
            Assert.Contains(Avalonia.VisualTree.VisualExtensions.GetVisualDescendants(printing).OfType<TextBlock>(), t => t.Text == "Fin prévue" && t.IsEffectivelyVisible);
            // Larger cards scale their text with them.
            var before = printing.Bounds.Width;
            grid.Columns = 2;
            Dispatcher.UIThread.RunJobs(); window.UpdateLayout(); AvaloniaHeadlessPlatform.ForceRenderTimerTick();
            using (var large = window.CaptureRenderedFrame()) large!.Save(Path.Combine(Path.GetTempPath(), "ms3dprint-surveillance-large.png"), new Avalonia.Media.Imaging.PngBitmapEncoderOptions());
            var scale = ((Avalonia.Media.ScaleTransform)((Panel)printing.Child!).Children.OfType<LayoutTransformControl>().Single().LayoutTransform!).ScaleX;
            Assert.True(printing.Bounds.Width > before && scale > 1.1, $"card {printing.Bounds.Width} px, scale {scale}");
            foreach (var card in new[] { printing, idle, offline }) card.Dispose();
            window.Close();
            return true;
        }, CancellationToken.None);
    }
}

file static class TextExtensions
{
    public static IEnumerable<string> GetVisualDescendantsText(this Control control) =>
        Avalonia.VisualTree.VisualExtensions.GetVisualDescendants(control).OfType<TextBlock>().Select(t => t.Text ?? "");
}
