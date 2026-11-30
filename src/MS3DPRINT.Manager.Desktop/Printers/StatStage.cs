using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Transformation;

namespace MS3DPRINT.Manager.Desktop.Printers;

/// <summary>
/// Counter above the Surveillance cards, in the cards' style: state-coloured strip, tinted icon, title, big figure and caption.
/// </summary>
public sealed class StatStage : Border
{
    private readonly TextBlock _metric = new() { Text = "—", Classes = { "metric", "brand-heading" }, FontSize = Ui.Text.Display };
    private readonly TextBlock _title = new() { FontWeight = FontWeight.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center };
    private readonly TextBlock _caption = new() { Classes = { "caption" }, TextTrimming = TextTrimming.CharacterEllipsis };

    public StatStage(string title, string? accentBrush = null, string icon = "IconPrinters")
    {
        var accent = accentBrush ?? "AccentBrush";
        CornerRadius = new(Ui.Radius.Card);
        BorderThickness = new(1);
        ClipToBounds = true;
        Bind(BackgroundProperty, this.GetResourceObservable("RaisedSurfaceBrush"));
        Bind(BorderBrushProperty, this.GetResourceObservable("SubtleBorderBrush"));
        if (accentBrush is not null) _metric.Bind(TextBlock.ForegroundProperty, this.GetResourceObservable(accentBrush));
        _title.Text = title;

        var strip = new Border { Height = 3, VerticalAlignment = VerticalAlignment.Top };
        strip.Bind(BackgroundProperty, strip.GetResourceObservable(accent));
        // Tinted chip: the accent at low opacity behind the icon drawn in the accent, so it follows the theme.
        var tint = _tint = new Border { CornerRadius = new(Ui.Radius.Control), Opacity = 0.16 };
        tint.Bind(BackgroundProperty, tint.GetResourceObservable(accent));
        var glyph = Icons.Glyph(icon, 16);
        if (glyph is Viewbox { Child: Avalonia.Controls.Shapes.Path path }) path.Bind(Avalonia.Controls.Shapes.Shape.StrokeProperty, path.GetResourceObservable(accent));
        var chip = new Grid { Width = 30, Height = 30, Children = { tint, glyph } };
        glyph.HorizontalAlignment = HorizontalAlignment.Center;
        Grid.SetColumn(_title, 1);

        Child = new Panel
        {
            // Same soft light from the top as the cards.
            Background = new LinearGradientBrush
            {
                StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative), EndPoint = new RelativePoint(0, 1, RelativeUnit.Relative),
                GradientStops = { new GradientStop(Color.FromArgb(14, 255, 255, 255), 0), new GradientStop(Color.FromArgb(0, 255, 255, 255), 1) }
            },
            Children =
            {
                strip,
                new StackPanel
                {
                    Margin = new(24, 16), Spacing = 8,
                    Children = { new Grid { ColumnDefinitions = new("Auto,*"), ColumnSpacing = 8, Children = { chip, _title } }, _metric, _caption }
                }
            }
        };
        Set("—");
        // Rises a little under the pointer, like the cards.
        PointerEntered += (_, _) => Move(this, "translateY(-3px)");
        PointerExited += (_, _) => Move(this, "translateY(0px)");
    }

    private readonly Border _tint;
    private CancellationTokenSource? _pulse;

    /// <summary>The icon chip breathes while the counter needs a look (prints running, printers offline).</summary>
    public bool Active
    {
        set
        {
            if (value == _pulse is not null || DesktopApplication.ReduceMotion) return;
            _pulse?.Cancel();
            _pulse = null;
            _tint.Opacity = 0.16;
            if (!value) return;
            _pulse = new CancellationTokenSource();
            _ = new Avalonia.Animation.Animation
            {
                Duration = TimeSpan.FromSeconds(1.4), IterationCount = Avalonia.Animation.IterationCount.Infinite, PlaybackDirection = Avalonia.Animation.PlaybackDirection.Alternate,
                Easing = new Avalonia.Animation.Easings.SineEaseInOut(),
                Children =
                {
                    new Avalonia.Animation.KeyFrame { Cue = new Avalonia.Animation.Cue(0), Setters = { new Avalonia.Styling.Setter(OpacityProperty, 0.16) } },
                    new Avalonia.Animation.KeyFrame { Cue = new Avalonia.Animation.Cue(1), Setters = { new Avalonia.Styling.Setter(OpacityProperty, 0.42) } }
                }
            }.RunAsync(_tint, _pulse.Token);
        }
    }

    private static void Move(Control control, string transform)
    {
        if (DesktopApplication.ReduceMotion) return;
        control.Transitions ??= BrandMotion.Movement(160);
        control.RenderTransform = TransformOperations.Parse(transform);
    }

    public void Set(string metric, string? caption = null)
    {
        // A changed figure pops briefly so the eye catches it.
        if (_metric.Text is { } before && before != metric && before != "—" && !DesktopApplication.ReduceMotion)
        {
            _metric.RenderTransformOrigin = new RelativePoint(0, 0.5, RelativeUnit.Relative);
            _metric.Transitions = null;
            _metric.RenderTransform = TransformOperations.Parse("scale(1.18)");
            _metric.Transitions = BrandMotion.Movement(320);
            _metric.RenderTransform = TransformOperations.Parse("scale(1)");
        }
        _metric.Text = metric;
        _caption.Text = string.IsNullOrEmpty(caption) ? " " : caption;
        AutomationProperties.SetName(this, $"{_title.Text} : {metric} {caption}".Trim());
    }
}
