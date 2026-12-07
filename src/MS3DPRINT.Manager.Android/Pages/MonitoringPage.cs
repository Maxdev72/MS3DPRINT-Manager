using System.Globalization;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Threading;
using MS3DPRINT.Manager.Companion.Ui;
using MS3DPRINT.Manager.Core.Mobile;

namespace MS3DPRINT.Manager.Companion.Pages;

/// <summary>Read-only, dated observations published by the PC through the selected Nextcloud folder.</summary>
public sealed class MonitoringPage : UserControl
{
    private readonly Func<PcSnapshot?> _readSnapshot;
    private readonly Func<string?> _readProblem;
    private readonly Func<Task<string>> _refresh;
    private readonly TimeProvider _clock;
    private readonly StackPanel _list = new() { Spacing = 12 };
    private readonly TextBlock _published = Ui.Ui.Muted("");
    private readonly StackPanel _notices = new() { Spacing = 8 };
    private readonly Button _refreshButton;
    private readonly SemaphoreSlim _reading = new(1, 1);
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromSeconds(60) };
    private bool _active;
    private string? _refreshProblem;
    internal bool IsRefreshScheduled => _timer.IsEnabled;

    public MonitoringPage(Func<PcSnapshot?> readSnapshot, Func<string?> readProblem,
        Func<Task<string>> refresh, TimeProvider? clock = null)
    {
        _readSnapshot = readSnapshot; _readProblem = readProblem; _refresh = refresh; _clock = clock ?? TimeProvider.System;
        Name = "MobileMonitoringPage";
        _refreshButton = Ui.Ui.Secondary("Actualiser les états", Glyph.Refresh);
        _refreshButton.Name = "MobileMonitoringRefresh";
        AutomationProperties.SetName(_refreshButton, "Actualiser les états");
        _refreshButton.Click += async (_, _) => await RefreshNowAsync();
        _timer.Tick += async (_, _) => { if (_active) await RefreshNowAsync(); };
        var body = new StackPanel
        {
            Spacing = 12, Margin = new Thickness(16, 12, 16, 28),
            Children =
            {
                Ui.Ui.Title("Mes imprimantes"),
                Ui.Ui.Muted("États transmis par le PC via Nextcloud."),
                _published, _refreshButton, _notices, _list,
                Ui.Ui.Muted("Gardez Manager ouvert sur le PC. Publication toutes les 3 minutes, puis délai de synchronisation Nextcloud. Actualiser relit les fichiers disponibles sur ce téléphone.", 12)
            }
        };
        Content = new ScrollViewer { Content = body, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled };
        DetachedFromVisualTree += (_, _) => SetActive(false);
        Refresh();
    }

    public void SetActive(bool active)
    {
        if (_active == active) return;
        _active = active;
        if (active) { Refresh(); _timer.Start(); _ = RefreshNowAsync(); }
        else _timer.Stop();
    }

    public async Task RefreshNowAsync()
    {
        if (!await _reading.WaitAsync(0)) return;
        _refreshButton.IsEnabled = false;
        try { await _refresh(); _refreshProblem = null; }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidOperationException or System.Text.Json.JsonException)
        { _refreshProblem = "Actualisation impossible. Le dernier état reçu est conservé."; }
        finally
        {
            _reading.Release();
            _refreshButton.IsEnabled = true;
            Refresh();
        }
    }

    public void Refresh()
    {
        _notices.Children.Clear(); _list.Children.Clear();
        var snapshot = _readSnapshot();
        var now = _clock.GetUtcNow();
        _published.Text = snapshot is null ? "Aucune publication reçue."
            : $"Dernière publication du PC : {Date(snapshot.GeneratedAt)}";
        var problem = _readProblem() ?? _refreshProblem;
        if (!string.IsNullOrWhiteSpace(problem)) _notices.Children.Add(Ui.Ui.Banner(problem, BannerKind.Warning));
        if (snapshot is null)
        {
            _list.Children.Add(Ui.Ui.EmptyState("Connecter l’atelier", "Choisissez le dossier Nextcloud dans Réglages, puis actualisez après avoir ouvert Manager sur le PC."));
            return;
        }
        if (snapshot.MonitoringVersion < 1)
        {
            _list.Children.Add(Ui.Ui.Banner("Mettez Manager à jour sur le PC, puis activez le partage dans Paramètres → Application mobile.", BannerKind.Info));
            return;
        }
        if (snapshot.MonitoringVersion > 1)
        {
            _list.Children.Add(Ui.Ui.Banner("Mettez l’application Android à jour pour lire cette surveillance.", BannerKind.Info));
            return;
        }
        if (snapshot.MonitoringProblem is not null || snapshot.Printers is null)
        {
            _list.Children.Add(Ui.Ui.Banner("La surveillance du PC est indisponible. Vérifiez les imprimantes sur le PC, puis attendez une nouvelle publication.", BannerKind.Warning));
            return;
        }
        var publicationFreshness = MobilePrinterFreshness.Evaluate(snapshot.GeneratedAt, now);
        if (publicationFreshness is "Stale" or "ClockSkew")
            _notices.Children.Add(Ui.Ui.Banner(publicationFreshness == "Stale"
                ? "Publication ancienne : les états affichés peuvent avoir changé."
                : "Horloge à vérifier : la date de publication du PC est dans le futur.", BannerKind.Warning));
        if (snapshot.Printers.Count == 0)
            _list.Children.Add(Ui.Ui.EmptyState("Aucune imprimante active", "Ajoutez ou activez vos imprimantes dans Manager sur le PC."));
        foreach (var printer in snapshot.Printers) _list.Children.Add(PrinterCard(printer, now));
    }

    private static Control PrinterCard(SnapshotPrinter printer, DateTimeOffset now)
    {
        var content = new StackPanel { Spacing = 10 };
        content.Children.Add(Ui.Ui.Text(printer.Name, 20, bold: true));
        if (!string.IsNullOrWhiteSpace(printer.Model)) content.Children.Add(Ui.Ui.Muted(printer.Model, 13));
        var label = printer.ConnectionState switch
        {
            "Online" => "État reçu du PC", "Offline" => "Hors ligne",
            "NotConfigured" => "À configurer sur le PC", "Connecting" => "Connexion en cours sur le PC", _ => "État indisponible"
        };
        content.Children.Add(Ui.Ui.Pill(label, printer.ConnectionState == "Online" ? Pal.AccentSoft : Pal.WarningSoft,
            printer.ConnectionState == "Online" ? Pal.Accent : Pal.Warning));
        var freshness = MobilePrinterFreshness.Evaluate(printer.ObservedAt, now);
        if (freshness is "Stale" or "ClockSkew")
            content.Children.Add(Ui.Ui.Text(freshness == "Stale" ? "Données anciennes" : "Horloge à vérifier", 15, Pal.Warning, bold: true));
        content.Children.Add(Ui.Ui.Muted(printer.ObservedAt is { } observed
            ? $"Dernier état reçu le {Date(observed)}" : "Aucun état reçu", 12));
        if (printer.Status is { } status)
        {
            content.Children.Add(Ui.Ui.Text("Dernier état : " + status.StateLabel, 18, bold: true));
            if (!string.IsNullOrWhiteSpace(status.JobName)) content.Children.Add(Ui.Ui.Text(status.JobName, 15));
            var percent = status.Percent is >= 0 and <= 100 ? status.Percent : null;
            content.Children.Add(Ui.Ui.Text(percent is { } p ? $"Progression : {p} %" : "Progression : —", 18, Pal.Accent, bold: true));
            if (percent is { } progress) content.Children.Add(new ProgressBar { Value = progress, Maximum = 100, Height = 6, Foreground = Pal.Accent, Background = Pal.Raised });
            var remaining = status.RemainingMinutes is >= 0 ? $"{status.RemainingMinutes} min" : "—";
            content.Children.Add(Ui.Ui.Muted($"Temps restant estimé : {remaining}"));
            content.Children.Add(Ui.Ui.Muted($"Couches : {Number(status.Layer)} / {Number(status.TotalLayers)}"));
            content.Children.Add(Ui.Ui.Divider());
            content.Children.Add(Ui.Ui.Muted($"Buse : {Temperature(status.Nozzle)} · cible {Temperature(status.NozzleTarget)}"));
            if (status.SecondNozzle is not null) content.Children.Add(Ui.Ui.Muted($"Seconde buse : {Temperature(status.SecondNozzle)}"));
            content.Children.Add(Ui.Ui.Muted($"Plateau : {Temperature(status.Bed)} · cible {Temperature(status.BedTarget)}"));
            if (status.Chamber is not null) content.Children.Add(Ui.Ui.Muted($"Chambre : {Temperature(status.Chamber)}"));
        }
        foreach (var alert in printer.Alerts)
            content.Children.Add(Ui.Ui.Banner($"{alert.Severity} · {alert.Code}\n{alert.Message}", BannerKind.Warning));
        var card = Ui.Ui.Card(content);
        AutomationProperties.SetAutomationId(card, "MobilePrinter_" + printer.Id.ToString("N"));
        return card;
    }

    private static string Date(DateTimeOffset date) => date.ToLocalTime().ToString("dd/MM/yyyy à HH:mm:ss", CultureInfo.GetCultureInfo("fr-FR"));
    private static string Number(int? value) => value is >= 0 ? value.Value.ToString(CultureInfo.InvariantCulture) : "—";
    private static string Temperature(double? value) => value is { } number && double.IsFinite(number)
        ? number.ToString("0.#", CultureInfo.GetCultureInfo("fr-FR")) + " °C" : "—";
}
