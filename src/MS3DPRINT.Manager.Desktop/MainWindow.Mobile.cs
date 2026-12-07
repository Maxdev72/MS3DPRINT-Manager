using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Threading;
using MS3DPRINT.Manager.Core.Mobile;

namespace MS3DPRINT.Manager.Desktop;

/// <summary>Link with the Android companion: publication of the workshop picture.</summary>
public partial class MainWindow
{
    private static readonly TimeSpan MobilePublishInterval = TimeSpan.FromMinutes(3);
    private static readonly TimeSpan MobilePublishMinimumGap = TimeSpan.FromSeconds(20);
    private DispatcherTimer? _mobilePublishTimer;
    private DateTimeOffset _mobilePublishedAt = DateTimeOffset.MinValue;
    private int _mobilePublishing;
    private string? _mobilePublishError;

    private void StartMobilePublication()
    {
        _mobilePublishTimer = new DispatcherTimer { Interval = MobilePublishInterval };
        _mobilePublishTimer.Tick += (_, _) => RequestMobileSnapshot(force: true);
        _mobilePublishTimer.Start();
        DispatcherTimer.RunOnce(() => RequestMobileSnapshot(force: true), TimeSpan.FromSeconds(6));
    }

    /// <summary>Publishes the picture in the background. Quick successive requests (every list reload asks) are merged.</summary>
    private void RequestMobileSnapshot(bool force = false)
    {
        if (IsServerWorkspace || _migrationOpen) return;
        var root = WorkspaceRoot;
        if (string.IsNullOrWhiteSpace(root) || !Directory.Exists(root)) return;
        if (!force && DateTimeOffset.Now - _mobilePublishedAt < MobilePublishMinimumGap) return;
        if (Interlocked.Exchange(ref _mobilePublishing, 1) == 1) return;
        _ = Task.Run(() =>
        {
            try
            {
                if (!new MobileSettingsStore(root).Load().PublishEnabled) return;
                MobileSnapshotPublisher.Publish(root);
                _mobilePublishedAt = DateTimeOffset.Now; _mobilePublishError = null;
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException or System.Text.Json.JsonException)
            { _mobilePublishError = exception.Message; }
            finally { Interlocked.Exchange(ref _mobilePublishing, 0); }
        });
    }

    private Border BuildMobileSettingsCard(string root)
    {
        MobileSettings settings;
        try { settings = new MobileSettingsStore(root).Load(); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException) { settings = new(); }
        var publish = new CheckBox { Content = "Publier l’état de l’atelier pour le téléphone (projets, clients, tâches)", IsChecked = settings.PublishEnabled };
        publish.IsCheckedChanged += (_, _) =>
        {
            try { new MobileSettingsStore(root).Save(new MobileSettings(publish.IsChecked == true)); if (publish.IsChecked == true) RequestMobileSnapshot(force: true); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException) { Notify(e.Message, error: true); }
        };
        var folder = MobileInbox.FolderFor(root);
        var last = _mobilePublishedAt == DateTimeOffset.MinValue ? "pas encore publié depuis l’ouverture du logiciel" : $"publié à {_mobilePublishedAt:HH:mm}";
        var open = new Button { Content = Icons.Label("IconOpen", "Ouvrir le dossier d’échange", 16) };
        open.Click += (_, _) =>
        {
            try { Directory.CreateDirectory(folder); System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(folder) { UseShellExecute = true }); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or System.ComponentModel.Win32Exception) { Notify(e.Message, error: true); }
        };
        var now = new Button { Content = Icons.Label("IconRefresh", "Publier maintenant", 16) };
        now.Click += (_, _) => { RequestMobileSnapshot(force: true); Notify("État de l’atelier envoyé dans le dossier d’échange."); };
        var details = new StackPanel { Spacing = 0, Children =
        {
            SettingsValueRow("Dossier d’échange", MobileExchange.FolderName),
            SettingsValueRow("État de l’atelier", last + (_mobilePublishError is null ? "" : " · erreur : " + _mobilePublishError))
        } };
        var header = SettingsCardHeader("IconUpload", "Application mobile", "Le téléphone lit l’état de l’atelier dans le dossier « " + MobileExchange.FolderName + " ».");
        return new Border { Classes = { "card-raised" }, Child = new StackPanel { Spacing = 16, Children = { header, publish, details, new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12, Children = { open, now } } } } };
    }
}
