using System.Globalization;
using Avalonia;
using Avalonia.Animation;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using LibVLCSharp.Shared;
using MS3DPRINT.Manager.Core.Printers;

namespace MS3DPRINT.Manager.Desktop.Printers;

/// <summary>
/// Live card of a Bambu Lab printer on the Surveillance page: camera, state, progress, temperatures, AMS and alerts.
/// Read only. The status link runs for as long as the card exists (end-of-print notifications); the camera only while
/// the page is shown.
/// </summary>
public sealed class PrinterLiveCard : Border, IDisposable
{
    private readonly CancellationTokenSource _cancel = new();
    private readonly Image _camera = new() { Stretch = Stretch.Uniform };
    private readonly TextBlock _cameraNote = new() { Text = "Connexion à la caméra…", Foreground = new SolidColorBrush(Color.FromArgb(170, 255, 255, 255)), FontSize = Ui.Text.Caption, TextWrapping = TextWrapping.Wrap, HorizontalAlignment = HorizontalAlignment.Center, TextAlignment = TextAlignment.Center, Margin = new(24, 0) };
    private readonly Border _badge = new() { Classes = { "badge" }, VerticalAlignment = VerticalAlignment.Center };
    private readonly TextBlock _badgeText = new() { Text = "Connexion…", FontSize = Ui.Text.Micro, FontWeight = FontWeight.SemiBold, VerticalAlignment = VerticalAlignment.Center };
    private readonly Control _badgeIcon = Icons.Glyph("IconPlay", 12);
    private readonly Button _alerts = new() { Padding = new(0), MinHeight = 0, MinWidth = 0, Background = Brushes.Transparent, BorderThickness = new(0), VerticalAlignment = VerticalAlignment.Center, IsVisible = false };
    private readonly TextBlock _alertsText = new();
    private readonly StackPanel _alertsList = new() { Spacing = 12, Width = 380 };
    // Two lines reserved: the file name, or the reason the printer is unreachable.
    private readonly TextBlock _job = new() { FontWeight = FontWeight.SemiBold, TextWrapping = TextWrapping.Wrap, MaxLines = 2, TextTrimming = TextTrimming.CharacterEllipsis, Height = 40 };
    private readonly List<Image> _mirrors = [];
    private readonly Run _percent = new(), _percentUnit = new("%") { FontSize = Ui.Text.Micro };
    private readonly Border _track = new() { Height = 6, CornerRadius = new(Ui.Radius.Pill), VerticalAlignment = VerticalAlignment.Center };
    // A small dot riding the end of the progress, ringed with the card colour.
    private readonly Avalonia.Controls.Shapes.Ellipse _dot = new() { Width = 14, Height = 14, StrokeThickness = 3, IsVisible = false };
    // Print done: the dot becomes a green check that pops in once.
    private readonly Border _done = new() { Width = 22, Height = 22, CornerRadius = new(Ui.Radius.Pill), BorderThickness = new(3), IsVisible = false, RenderTransformOrigin = RelativePoint.Center };
    private bool _finished;
    private readonly Border _fill = new() { HorizontalAlignment = HorizontalAlignment.Left, CornerRadius = new(Ui.Radius.Pill) };
    private int? _shownPercent;
    private DispatcherTimer? _count;
    private readonly InfoTile _finish = new("Fin prévue", "IconClock"), _remaining = new("Restant", "IconHourglass"), _layer = new("Couche", "IconLayers");
    // Print done: one tile replaces the end time, time left and layer.
    // Done or offline: one large panel takes the place of the facts, temperatures and AMS, so the card keeps its size.
    private readonly Border _statePanel = new() { CornerRadius = new(Ui.Radius.Control), IsVisible = false };
    private readonly TextBlock _stateTitle = new() { FontSize = Ui.Text.Title, FontWeight = FontWeight.SemiBold, HorizontalAlignment = HorizontalAlignment.Center };
    private readonly TextBlock _stateNote = new() { Classes = { "caption" }, HorizontalAlignment = HorizontalAlignment.Center, TextAlignment = TextAlignment.Center, TextWrapping = TextWrapping.Wrap };
    private readonly Control _stateDone = Icons.Glyph("IconCheck", 28), _stateOffline = Icons.Glyph("IconAlert", 28);
    private Grid _info = null!;
    private Grid _progress = null!;
    private bool _offline;
    private DateTime? _finishedAt;
    private string? _lastState;
    private readonly InfoTile _nozzle = new("Buse", "IconNozzle"), _bed = new("Plateau", "IconHeat"), _chamber = new("Enceinte", "IconCube");
    // At least one row of spools, so a card with none keeps the height of the others.
    private readonly WrapPanel _trays = new() { MinHeight = 52 };
    // State colour along the top edge, and a « En direct » mark while frames arrive.
    private readonly Border _strip = new() { Height = 3 };
    private static Avalonia.Controls.Shapes.Ellipse LiveDot => new() { Width = 7, Height = 7, Fill = new SolidColorBrush(Color.FromRgb(0xFF, 0x4D, 0x4D)), VerticalAlignment = VerticalAlignment.Center };
    private readonly Border _halo = new() { Height = 120, VerticalAlignment = VerticalAlignment.Top, IsHitTestVisible = false };
    private readonly Border _live = new()
    {
        Background = new SolidColorBrush(Color.FromArgb(150, 0, 0, 0)), CornerRadius = new(Ui.Radius.Pill), Padding = new(8, 4), Margin = new(8),
        HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top, IsVisible = false,
        Child = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4, Children =
        {
            LiveDot,
            new TextBlock { Text = "En direct", Foreground = Brushes.White, FontSize = Ui.Text.Micro, FontWeight = FontWeight.SemiBold }
        } }
    };
    private double _fraction;
    /// <summary>Card width at which the content shows at its normal size.</summary>
    public const double DesignWidth = 400;
    // Temperatures and AMS: hidden in compact mode.
    private Control[] _details = [];
    private CancellationTokenSource? _cameraCancel;
    private VlcCamera? _video;
    private BambuLink.RtspRelay? _relay;

    public PrinterProfile Printer { get; }
    public PrinterConnection Connection { get; }
    /// <summary>Last state received, or null while offline; <see cref="Changed"/> follows it.</summary>
    public BambuStatus? Status { get; private set; }
    public event Action? Changed;

    /// <param name="connect">False only to preview the card without a printer.</param>
    public PrinterLiveCard(PrinterProfile printer, PrinterConnection connection, bool connect = true)
    {
        Printer = printer;
        Connection = connection;
        // Raised surface with a fine outline that lights up in the accent colour under the pointer.
        Bind(BackgroundProperty, this.GetResourceObservable("RaisedSurfaceBrush"));
        Bind(BorderBrushProperty, this.GetResourceObservable("SubtleBorderBrush"));
        BorderThickness = new(1);
        CornerRadius = new(Ui.Radius.Card);
        Padding = new(0, 0, 0, 4);
        ClipToBounds = true;
        Margin = new(0, 0, 24, 24);
        PointerEntered += (_, _) => { Lift(-3); Bind(BorderBrushProperty, this.GetResourceObservable("AccentBrush")); BoxShadow = new BoxShadows(new BoxShadow { Blur = 18, Color = Glow(0.35) }); };
        PointerExited += (_, _) => { Lift(0); Bind(BorderBrushProperty, this.GetResourceObservable("SubtleBorderBrush")); BoxShadow = default; };
        AutomationProperties.SetName(_camera, "Caméra de " + printer.Name);
        _badge.Child = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4, Children = { _badgeIcon, _badgeText } };
        var alertIcon = Icons.Glyph("IconAlert", 12);
        alertIcon.Classes.Add("icon-danger");
        if (alertIcon is Viewbox { Child: Avalonia.Controls.Shapes.Path alertPath }) alertPath.Classes.Add("icon-danger");
        _alertsText.FontSize = Ui.Text.Micro;
        _alertsText.FontWeight = FontWeight.SemiBold;
        _alertsText.Bind(TextBlock.ForegroundProperty, _alertsText.GetResourceObservable("DangerBrush"));
        _alerts.Content = new Border { Classes = { "badge", "danger" }, Child = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4, Children = { alertIcon, _alertsText } } };
        _alerts.Flyout = new Flyout { Content = new ScrollViewer { MaxHeight = 420, Content = _alertsList } };
        ToolTip.SetTip(_alerts, "Lire les alertes de l’imprimante");
        _track.Bind(BackgroundProperty, _track.GetResourceObservable("NeutralSoftBrush"));
        _track.SizeChanged += (_, _) => SizeFill();

        var mark = new Border { Classes = { "icon-chip" }, Width = 32, Height = 32, Child = Icons.Glyph("IconPrinters", 18) };
        var name = new TextBlock { Text = printer.Name, Classes = { "card-title" }, TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center };
        Grid.SetColumn(name, 1);
        Grid.SetColumn(_alerts, 2);
        Grid.SetColumn(_badge, 3);
        var fullScreen = new Button { Content = Icons.Glyph("IconExpand"), Classes = { "icon-action" }, Background = new SolidColorBrush(Color.FromArgb(150, 0, 0, 0)), Foreground = Brushes.White, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top, Margin = new(8) };
        ToolTip.SetTip(fullScreen, "Plein écran (double-clic sur l’image)");
        AutomationProperties.SetName(fullScreen, "Caméra de " + printer.Name + " en plein écran");
        fullScreen.Click += (_, _) => OpenFullScreen();
        // 16:9 like the printers' cameras, whatever the column width; inset with rounded corners.
        // While waiting: a camera mark above the note, on a deep blue-black instead of flat black.
        var waitingIcon = Icons.Glyph("IconCamera", 28);
        waitingIcon.Opacity = 0.45;
        waitingIcon.Bind(IsVisibleProperty, _cameraNote.GetObservable(IsVisibleProperty));
        if (waitingIcon is Viewbox { Child: Avalonia.Controls.Shapes.Path cameraPath }) cameraPath.Stroke = Brushes.White;
        var waiting = new StackPanel { Spacing = 12, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Children = { waitingIcon, _cameraNote } };
        var cameraFrame = new Border
        {
            Background = new LinearGradientBrush
            {
                StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative), EndPoint = new RelativePoint(0, 1, RelativeUnit.Relative),
                GradientStops = { new GradientStop(Color.FromRgb(0x0E, 0x16, 0x26), 0), new GradientStop(Color.FromRgb(0x04, 0x07, 0x0D), 1) }
            },
            // Edge to edge: the live video is the heart of the card.
            ClipToBounds = true, Child = new Grid { Children = { _camera, waiting, _live, fullScreen } } };
        _cameraNote.PropertyChanged += (_, e) => { if (e.Property == IsVisibleProperty) _live.IsVisible = !_cameraNote.IsVisible; };
        cameraFrame.SizeChanged += (_, e) => { if (Math.Abs(e.NewSize.Width * 9 / 16 - cameraFrame.Height) > 0.5) cameraFrame.Height = e.NewSize.Width * 9 / 16; };
        cameraFrame.Height = 230;
        cameraFrame.DoubleTapped += (_, _) => OpenFullScreen();

        _percentUnit.FontSize = Ui.Text.Caption;
        // Minimal: a thin line and the figure in plain text at its end.
        var percent = new TextBlock { FontSize = Ui.Text.Title, FontWeight = FontWeight.SemiBold, VerticalAlignment = VerticalAlignment.Center, MinWidth = 56, TextAlignment = TextAlignment.Right, Inlines = new InlineCollection { _percent, _percentUnit } };
        _percentUnit.Bind(TextElement.ForegroundProperty, _percentUnit.GetResourceObservable("MutedTextBrush"));
        Grid.SetColumn(percent, 1);
        _track.Child = _fill;
        _dot.Bind(Avalonia.Controls.Shapes.Shape.FillProperty, _dot.GetResourceObservable("AccentBrush"));
        _dot.Bind(Avalonia.Controls.Shapes.Shape.StrokeProperty, _dot.GetResourceObservable("RaisedSurfaceBrush"));
        Canvas.SetTop(_dot, -7);
        Canvas.SetTop(_done, -11);
        _done.Bind(BackgroundProperty, _done.GetResourceObservable("SuccessBrush"));
        _done.Bind(BorderBrushProperty, _done.GetResourceObservable("RaisedSurfaceBrush"));
        var check = Icons.Glyph("IconCheck", 12);
        check.HorizontalAlignment = HorizontalAlignment.Center;
        if (check is Viewbox { Child: Avalonia.Controls.Shapes.Path checkPath }) { checkPath.Stroke = Brushes.White; checkPath.StrokeThickness = 3; }
        _done.Child = check;
        var progress = _progress = new Grid { ColumnDefinitions = new("*,Auto"), ColumnSpacing = 16, Height = 20, Children = { _track, new Canvas { Height = 0, VerticalAlignment = VerticalAlignment.Center, ClipToBounds = false, Children = { _dot, _done } }, percent } };
        var job = new Grid { ColumnDefinitions = new("Auto,*"), ColumnSpacing = 8, Children = { Icons.Glyph("IconCube", 16), _job } };
        job.Children[0].VerticalAlignment = VerticalAlignment.Top;
        job.Children[0].Margin = new(0, 2, 0, 0);
        Grid.SetColumn(_job, 1);
        Control[] details = [Section("Températures", "IconThermometer", Row(_nozzle, _bed, _chamber)), Section("AMS", "IconSpool", _trays)];
        _details = details;
        _info = Row(_finish, _remaining, _layer);
        _statePanel.Bind(BackgroundProperty, _statePanel.GetResourceObservable("NeutralSoftBrush"));
        foreach (var icon in new[] { _stateDone, _stateOffline })
            if (icon is Viewbox { Child: Avalonia.Controls.Shapes.Path statePath }) statePath.Bind(Avalonia.Controls.Shapes.Shape.StrokeProperty, statePath.GetResourceObservable("AccentBrush"));
        // Icon beside the title and note: the panel fits the height of the facts row it replaces.
        _stateTitle.HorizontalAlignment = HorizontalAlignment.Left;
        _stateNote.HorizontalAlignment = HorizontalAlignment.Left;
        _stateNote.TextAlignment = TextAlignment.Left;
        var stateText = new StackPanel { Spacing = 4, VerticalAlignment = VerticalAlignment.Center, Children = { _stateTitle, _stateNote } };
        _statePanel.Child = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 16, Margin = new(16), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Children = { _stateDone, _stateOffline, stateText } };
        var body = new StackPanel
        {
            Children =
            {
                _strip,
                new Grid { Margin = new(16), ColumnDefinitions = new("Auto,*,Auto,Auto"), ColumnSpacing = 8, Children = { mark, name, _alerts, _badge } },
                cameraFrame,
                Section(null, null, job, progress),
                new Grid { Margin = new(16, 0, 16, 16), Children = { _info, _statePanel } }
            }
        };
        body.Children.AddRange(details);
        // Proportional: the content is laid out for DesignWidth and scaled to the card, so text grows with the card.
        var scaled = new LayoutTransformControl { Child = body };
        // A soft light from the top gives the surface depth, in both themes.
        Child = new Panel
        {
            Background = new LinearGradientBrush
            {
                StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative), EndPoint = new RelativePoint(0, 1, RelativeUnit.Relative),
                GradientStops = { new GradientStop(Color.FromArgb(14, 255, 255, 255), 0), new GradientStop(Color.FromArgb(0, 255, 255, 255), 0.5) }
            },
            Children = { _halo, scaled }
        };
        SizeChanged += (_, e) =>
        {
            var scale = Math.Max(0.5, (e.NewSize.Width - BorderThickness.Left - BorderThickness.Right) / DesignWidth);
            if (scaled.LayoutTransform is not ScaleTransform current || Math.Abs(current.ScaleX - scale) > 0.005) scaled.LayoutTransform = new ScaleTransform(scale, scale);
        };
        Render(null, "Connexion…", null);
        if (!DesktopApplication.ReduceMotion)
        {
            // Movement: progress glides to its new value, the « En direct » dot and the state halo breathe.
            _fill.Transitions = [new DoubleTransition { Property = WidthProperty, Duration = TimeSpan.FromMilliseconds(700), Easing = new Avalonia.Animation.Easings.CubicEaseOut() }];
            _dot.Transitions = [new DoubleTransition { Property = Canvas.LeftProperty, Duration = TimeSpan.FromMilliseconds(700), Easing = new Avalonia.Animation.Easings.CubicEaseOut() }];
            _ = Breathe(((StackPanel)_live.Child!).Children[0], 0.25, 1.2);
            _ = Breathe(_halo, 0.45, 3);
        }
        if (!connect) return;
        var token = _cancel.Token;
        _ = Task.Run(() => BambuLink.WatchStatusAsync(connection, s => Dispatcher.UIThread.Post(() => Show(s)), m => Dispatcher.UIThread.Post(() => ShowOffline(m)), token));
    }

    /// <summary>Compact: name, state, camera, progress and end time only.</summary>
    public void SetCompact(bool compact)
    {
        _compact = compact;
        ShowDetails();
    }

    private bool _compact;

    /// <summary>
    /// Printing: bar, three facts, then temperatures and AMS (not in compact mode). Done or offline: one panel over the
    /// facts row (which keeps its room) and the details faded, so every card has the same size whatever its state.
    /// </summary>
    private void ShowDetails()
    {
        var state = _finished || _offline;
        _progress.Opacity = _offline ? 0 : 1;
        _info.Opacity = state ? 0 : 1;
        _info.IsHitTestVisible = !state;
        _statePanel.IsVisible = state;
        _stateDone.IsVisible = !_offline;
        _stateOffline.IsVisible = _offline;
        // Detailed mode: temperatures and AMS stay, faded, under a done or offline card.
        foreach (var control in _details) { control.IsVisible = !_compact; control.Opacity = state ? 0.35 : 1; }
    }

    /// <summary>Opens or closes the camera stream; the status link is not affected.</summary>
    public void SetCameraActive(bool active)
    {
        if (active == _cameraCancel is not null || (active && _cancel.IsCancellationRequested)) return;
        if (!active)
        {
            _cameraCancel!.Cancel();
            _cameraCancel = null;
            StopVideo();
            var last = _camera.Source;
            _camera.Source = null;
            if (last is Bitmap bitmap and not WriteableBitmap) bitmap.Dispose();
            _cameraNote.Text = "Connexion à la caméra…";
            _cameraNote.IsVisible = true;
            return;
        }
        _cameraCancel = CancellationTokenSource.CreateLinkedTokenSource(_cancel.Token);
        StartCamera(Printer.Model, _cameraCancel.Token);
    }

    private void StartCamera(string model, CancellationToken token)
    {
        if (BambuLink.HasJpegCamera(model))
        {
            _ = Task.Run(() => BambuLink.WatchJpegCameraAsync(Connection, jpeg =>
            {
                Bitmap frame;
                try { using var stream = new MemoryStream(jpeg); frame = new Bitmap(stream); }
                catch (Exception) { return; } // a damaged frame is skipped, the next one follows
                Dispatcher.UIThread.Post(() => ShowFrame(frame));
            }, m => Dispatcher.UIThread.Post(() => ShowCameraNote(m)), token));
            return;
        }
        if (VlcCamera.Unavailable is { } reason) { ShowCameraNote(reason); return; }
        StartVideo();
    }

    private void StartVideo()
    {
        if (_cameraCancel is null) return;
        StopVideo();
        try
        {
            _relay = new BambuLink.RtspRelay(Connection);
            _video = new VlcCamera(_relay.Url, ShowFrame, () =>
            {
                ShowCameraNote("Caméra injoignable, nouvelle tentative…");
                StopVideo();
                DispatcherTimer.RunOnce(StartVideo, TimeSpan.FromSeconds(10));
            });
        }
        catch (Exception exception) when (exception is InvalidOperationException or VLCException or UriFormatException or System.Net.Sockets.SocketException)
        { ShowCameraNote("Caméra indisponible : " + exception.Message); }
    }

    private void StopVideo()
    {
        _video?.Dispose(); _video = null;
        _relay?.Dispose(); _relay = null;
    }

    private void ShowFrame(Bitmap frame)
    {
        if (_cameraCancel is null) { if (frame is not WriteableBitmap) frame.Dispose(); return; }
        _cameraNote.IsVisible = false;
        if (ReferenceEquals(_camera.Source, frame)) { _camera.InvalidateVisual(); foreach (var mirror in _mirrors) mirror.InvalidateVisual(); return; }
        var previous = _camera.Source as Bitmap;
        _camera.Source = frame;
        foreach (var mirror in _mirrors) mirror.Source = frame;
        if (previous is not null and not WriteableBitmap && !ReferenceEquals(previous, frame)) previous.Dispose();
    }

    /// <summary>The camera alone on the whole screen; Échap, a click or a double-click closes it.</summary>
    private void OpenFullScreen()
    {
        var image = new Image { Stretch = Stretch.Uniform, Source = _camera.Source };
        AutomationProperties.SetName(image, "Caméra de " + Printer.Name);
        var caption = new Border
        {
            Background = new SolidColorBrush(Color.FromArgb(160, 0, 0, 0)), CornerRadius = new(Ui.Radius.Control), Padding = new(12, 8), Margin = new(24),
            HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top,
            Child = new TextBlock { Foreground = Brushes.White, Text = Printer.Name + " · Échap pour fermer" }
        };
        var window = new Window
        {
            Title = "Caméra · " + Printer.Name, Background = Brushes.Black, WindowState = WindowState.FullScreen,
            Content = new Grid { Children = { image, caption } }
        };
        _mirrors.Add(image);
        window.Closed += (_, _) => _mirrors.Remove(image);
        window.KeyDown += (_, e) => { if (e.Key == Avalonia.Input.Key.Escape) window.Close(); };
        window.PointerPressed += (_, _) => window.Close();
        window.Show();
    }

    private void ShowCameraNote(string message)
    {
        _cameraNote.Text = BambuLink.HasJpegCamera(Printer.Model) ? message : message + Environment.NewLine + "Vérifiez que « LAN Mode Liveview » est activé sur l’imprimante.";
        _cameraNote.IsVisible = true;
    }

    internal void ShowOffline(string message)
    {
        Render(null, "Hors ligne", message);
        Changed?.Invoke();
    }

    internal void Show(BambuStatus s)
    {
        Render(s, s.StateLabel, null);
        Changed?.Invoke();
    }

    /// <summary>Every state keeps the same layout; values that are not known show a dash.</summary>
    private void Render(BambuStatus? s, string badge, string? message)
    {
        Status = s;
        SetBadge(badge, s?.State switch { "RUNNING" or "PREPARE" or "SLICING" => "info", "PAUSE" => "warning", "FAILED" => "danger", "FINISH" => "success", _ => null });
        var alerts = s?.Alerts ?? [];
        _alertsText.Text = $"{alerts.Count} alerte{(alerts.Count > 1 ? "s" : "")}";
        _alerts.IsVisible = alerts.Count > 0;
        AutomationProperties.SetName(_alerts, _alertsText.Text + " : lire le détail");
        _alertsList.Children.Clear();
        foreach (var alert in alerts.OrderByDescending(a => a.Since))
            _alertsList.Children.Add(new StackPanel { Spacing = 4, Children =
            {
                new TextBlock { Text = alert.Severity.ToUpperInvariant() + (alert.Since is { } since ? " · depuis le " + since.ToString("d MMMM à HH:mm", French) : ""), Classes = { "overline" } },
                new TextBlock { Text = BambuHmsCatalog.Describe(alert, BambuHmsTexts.Current), TextWrapping = TextWrapping.Wrap },
                new TextBlock { Text = alert.DisplayCode, Classes = { "caption" } }
            } });

        var printing = s?.IsPrinting == true;
        var finished = s?.State == "FINISH";
        var showJob = (printing || finished) && s?.JobName is not null;
        _job.Text = message ?? (showJob ? s!.JobName : "Aucune impression en cours");
        _job.Classes.Set("muted", !printing);

        var percent = printing ? s!.Percent ?? 0 : finished ? 100 : (int?)null;
        CountTo(percent);
        _percentUnit.Text = percent is null ? "" : " %";
        _fraction = (percent ?? 0) / 100.0;
        _offline = message is not null;
        SetFillColors(s?.State);
        SizeFill();
        var minutes = printing ? s!.RemainingMinutes ?? 0 : 0;
        var end = DateTime.Now.AddMinutes(minutes);
        if (minutes > 0) _finish.Set(end.ToString("HH:mm", French), FinishDay(end));
        else _finish.Set(finished ? "Terminée" : "—");
        _remaining.Set(minutes > 0 ? Duration(minutes) : "—");
        if ((printing || finished) && s!.Layer is { } layer && s.TotalLayers is > 0) _layer.Set(layer.ToString(CultureInfo.CurrentCulture), null, $" / {s.TotalLayers}");
        else _layer.Set("—");

        _nozzle.SetLabel(s?.HasTwoNozzles == true ? "Buses D · G" : "Buse");
        // Two nozzles: both figures and one unit, so the value fits the tile.
        if (s?.HasTwoNozzles == true) _nozzle.Set($"{Whole(s.Nozzle)} · {Whole(s.SecondNozzle)}", Target(s.NozzleTarget), " °C");
        else _nozzle.Set(Degrees(s?.Nozzle), Target(s?.NozzleTarget));
        _nozzle.SetGauge(s?.Nozzle, s?.NozzleTarget);
        _bed.SetGauge(s?.Bed, s?.BedTarget);
        _bed.Set(Degrees(s?.Bed), Target(s?.BedTarget));
        // A1 and P1 report a fixed chamber value without having a sensor.
        if (BambuLink.HasJpegCamera(Printer.Model)) _chamber.Set("—", "non mesurée");
        else _chamber.Set(Degrees(s?.Chamber));

        // Offline keeps the last spools known (hidden under the panel), so the card does not change size.
        if (s is null && _trays.Children.Count > 0) return;
        _trays.Children.Clear();
        foreach (var tray in s?.Trays ?? [])
        {
            var color = Color.TryParse("#" + tray.ColorHex, out var parsed) ? parsed : Colors.Gray;
            var chip = new StackPanel { Spacing = 4, Width = 52, Margin = new(0, 0, 8, 0), Children =
            {
                new Border { Width = 28, Height = 28, CornerRadius = new(Ui.Radius.Pill), Background = new SolidColorBrush(color), BorderBrush = new SolidColorBrush(Color.FromArgb(90, 255, 255, 255)), BorderThickness = new(1), HorizontalAlignment = HorizontalAlignment.Center },
                new TextBlock { Text = tray.Type, Classes = { "caption" }, HorizontalAlignment = HorizontalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis }
            } };
            AutomationProperties.SetName(chip, $"{tray.Type} #{tray.ColorHex}");
            _trays.Children.Add(chip);
        }
        // Same height as a row of spools, so empty cards keep the layout of the others.
        if (_trays.Children.Count == 0)
            _trays.Children.Add(new TextBlock { Text = s is null ? "—" : "Aucune bobine détectée", Classes = { "caption" }, VerticalAlignment = VerticalAlignment.Center });
    }

    private void SetBadge(string text, string? tone)
    {
        _badgeText.Text = text;
        foreach (var t in new[] { "info", "warning", "danger", "success" }) _badge.Classes.Set(t, t == tone);
        // The badge style only colours a direct TextBlock: text and icon here follow the tone themselves.
        var brush = tone switch { "info" => "AccentBrush", "warning" => "WarningBrush", "danger" => "DangerBrush", "success" => "SuccessBrush", _ => "MutedTextBrush" };
        _badgeText.Bind(TextBlock.ForegroundProperty, _badgeText.GetResourceObservable(brush));
        _badgeIcon.IsVisible = tone == "info";
        _strip.Bind(BackgroundProperty, _strip.GetResourceObservable(tone is null ? "SubtleBorderBrush" : brush));
        // A faint halo of the state colour under the strip; none while offline or idle.
        var halo = tone is null ? Colors.Transparent : Application.Current?.FindResource(brush) is ISolidColorBrush b ? b.Color : Colors.Transparent;
        _halo.Background = new LinearGradientBrush
        {
            StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative), EndPoint = new RelativePoint(0, 1, RelativeUnit.Relative),
            GradientStops = { new GradientStop(Color.FromArgb((byte)(halo.A * 0.16), halo.R, halo.G, halo.B), 0), new GradientStop(Color.FromArgb(0, halo.R, halo.G, halo.B), 1) }
        };
        if (_badgeIcon is Viewbox { Child: Avalonia.Controls.Shapes.Path path }) path.Classes.Set("icon-accent", true);
    }

    private static readonly CultureInfo French = CultureInfo.GetCultureInfo("fr-FR");

    /// <summary>"aujourd’hui à 14:32", "demain à 07:46" or "vendredi 28 novembre à 09:10".</summary>
    public static string FinishTime(DateTime end, DateTime? now = null)
    {
        var today = (now ?? DateTime.Now).Date;
        var time = end.ToString("HH:mm", French);
        return end.Date == today ? "aujourd’hui à " + time : end.Date == today.AddDays(1) ? "demain à " + time : end.ToString("dddd d MMMM", French) + " à " + time;
    }

    private void SizeFill()
    {
        var width = _track.Bounds.Width * _fraction;
        _fill.Width = _fraction <= 0 ? 0 : Math.Max(width, _track.Height);
        var end = Math.Clamp(width, 0, _track.Bounds.Width);
        _dot.IsVisible = _fraction > 0 && !_finished;
        _done.IsVisible = _finished;
        Canvas.SetLeft(_dot, end - _dot.Width / 2);
        Canvas.SetLeft(_done, end - _done.Width / 2);
    }

    /// <summary>One colour while printing, whatever the state; green only once the print is done.</summary>
    private void SetFillColors(string? state)
    {
        var done = state == "FINISH";
        if (done && !_finished && !DesktopApplication.ReduceMotion)
        {
            // The check pops in the moment the print ends.
            _done.Transitions = null;
            _done.RenderTransform = Avalonia.Media.Transformation.TransformOperations.Parse("scale(0.4)");
            _done.Transitions = BrandMotion.Movement(420);
            _done.RenderTransform = Avalonia.Media.Transformation.TransformOperations.Parse("scale(1)");
        }
        // The end time is known only when the end is seen live; a print already done at start-up has none.
        if (done && _lastState is "RUNNING" or "PAUSE" or "PREPARE" or "SLICING") _finishedAt = DateTime.Now;
        if (!done) _finishedAt = null;
        _lastState = state;
        _finished = done;
        ShowDetails();
        _stateTitle.Text = _offline ? "Hors ligne" : "Impression terminée";
        _stateNote.Text = _offline ? "Nouvel essai automatique" : _finishedAt is { } at ? "à " + at.ToString("HH:mm", French) + " · " + FinishDay(at) : "";
        _stateNote.IsVisible = _stateNote.Text.Length > 0;
        _fill.Background = Application.Current?.FindResource(done ? "SuccessBrush" : "AccentBrush") as IBrush;
        // A soft glow under the line, nothing more.
        var accent = (_fill.Background as ISolidColorBrush)?.Color ?? Colors.DodgerBlue;
        _fill.BoxShadow = new BoxShadows(new BoxShadow { Blur = 10, Color = Color.FromArgb(90, accent.R, accent.G, accent.B) });
    }

    private static Color Glow(double opacity)
    {
        var accent = Application.Current?.FindResource("AccentBrush") is ISolidColorBrush brush ? brush.Color : Colors.DodgerBlue;
        return Color.FromArgb((byte)(255 * opacity), accent.R, accent.G, accent.B);
    }

    private static string Whole(double? value) => value is { } v ? v.ToString("0", CultureInfo.CurrentCulture) : "—";
    private static string Degrees(double? value) => value is { } v ? v.ToString("0", CultureInfo.CurrentCulture) + " °C" : "—";
    private static string? Target(double? value) => value is > 0 ? "cible " + Degrees(value) : null;
    private static string Duration(int minutes) => minutes >= 60 ? $"{minutes / 60} h {minutes % 60:00}" : $"{minutes} min";

    /// <summary>"aujourd’hui", "demain" or "ven. 28 nov.".</summary>
    public static string FinishDay(DateTime end, DateTime? now = null)
    {
        var today = (now ?? DateTime.Now).Date;
        return end.Date == today ? "aujourd’hui" : end.Date == today.AddDays(1) ? "demain" : end.ToString("ddd d MMM", French);
    }

    /// <summary>A section with its icon and title (none for the print section, right under the camera).</summary>
    private static StackPanel Section(string? title, string? icon, params Control[] content)
    {
        var section = new StackPanel { Margin = new(16, 24, 16, 16), Spacing = 16 };
        if (title is not null)
            // Quiet overline title: the figures below carry the weight.
            section.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Opacity = 0.85, Children = { Icons.Glyph(icon!, 14), new TextBlock { Text = title.ToUpper(French), Classes = { "overline" }, VerticalAlignment = VerticalAlignment.Center } } });
        foreach (var control in content) section.Children.Add(control);
        return section;
    }

    private static Grid Row(params InfoTile[] tiles)
    {
        var row = new Grid { ColumnDefinitions = new(string.Join(",", tiles.Select(_ => "*"))), ColumnSpacing = 12 };
        for (var i = 0; i < tiles.Length; i++)
        {
            // A fine light edge lifts the tiles off the card.
            tiles[i].BorderBrush = new SolidColorBrush(Color.FromArgb(18, 255, 255, 255));
            tiles[i].BorderThickness = new(1);
            Grid.SetColumn(tiles[i], i);
            row.Children.Add(tiles[i]);
        }
        return row;
    }

    private Task Breathe(Visual target, double low, double seconds) => new Avalonia.Animation.Animation
    {
        Duration = TimeSpan.FromSeconds(seconds), IterationCount = Avalonia.Animation.IterationCount.Infinite, PlaybackDirection = Avalonia.Animation.PlaybackDirection.Alternate,
        Easing = new Avalonia.Animation.Easings.SineEaseInOut(),
        Children =
        {
            new Avalonia.Animation.KeyFrame { Cue = new Avalonia.Animation.Cue(0), Setters = { new Avalonia.Styling.Setter(OpacityProperty, 1d) } },
            new Avalonia.Animation.KeyFrame { Cue = new Avalonia.Animation.Cue(1), Setters = { new Avalonia.Styling.Setter(OpacityProperty, low) } }
        }
    }.RunAsync(target, _cancel.Token);

    /// <summary>The figure runs up (or down) to its new value in step with the bar's glide.</summary>
    private void CountTo(int? target)
    {
        _count?.Stop();
        var from = _shownPercent;
        _shownPercent = target;
        if (target is null || from is null || from == target || DesktopApplication.ReduceMotion)
        {
            _percent.Text = target?.ToString(CultureInfo.CurrentCulture) ?? "—";
            return;
        }
        var started = DateTime.UtcNow;
        _count = new DispatcherTimer(TimeSpan.FromMilliseconds(30), DispatcherPriority.Render, (_, _) =>
        {
            var t = Math.Min(1, (DateTime.UtcNow - started).TotalMilliseconds / 700);
            var eased = 1 - Math.Pow(1 - t, 3);
            _percent.Text = ((int)Math.Round(from.Value + (target.Value - from.Value) * eased)).ToString(CultureInfo.CurrentCulture);
            if (t >= 1) _count?.Stop();
        });
        _count.Start();
    }

    /// <summary>The card rises a little under the pointer.</summary>
    private void Lift(double y)
    {
        if (DesktopApplication.ReduceMotion) return;
        Transitions ??= BrandMotion.Movement(160);
        RenderTransform = Avalonia.Media.Transformation.TransformOperations.Parse(FormattableString.Invariant($"translateY({y}px)"));
    }

    public void Dispose()
    {
        _count?.Stop();
        SetCameraActive(false);
        _cancel.Cancel();
    }
}
