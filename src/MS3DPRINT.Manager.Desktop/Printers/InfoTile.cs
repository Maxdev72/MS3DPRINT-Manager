using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Layout;
using Avalonia.Media;

namespace MS3DPRINT.Manager.Desktop.Printers;

/// <summary>
/// Tinted icon and label, value (with an optional muted part such as "/ 247") and a short note under it, always three lines
/// high, on a soft rounded surface: the one tile used for the print facts and the temperatures, so every row lines up.
/// A temperature tile also shows a thin gauge toward its target.
/// </summary>
public sealed class InfoTile : Border
{
    private readonly TextBlock _label = new() { Classes = { "caption" }, TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center };
    private readonly Run _main = new(), _suffix = new() { FontWeight = FontWeight.Normal, FontSize = Ui.Text.Caption };
    private readonly TextBlock _value = new() { FontSize = Ui.Text.Title, FontWeight = FontWeight.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis };
    private readonly TextBlock _note = new() { Classes = { "caption" }, TextTrimming = TextTrimming.CharacterEllipsis };
    private readonly Border _gauge = new() { Height = 3, CornerRadius = new(Ui.Radius.Pill), VerticalAlignment = VerticalAlignment.Bottom, HorizontalAlignment = HorizontalAlignment.Left, IsVisible = false };
    private double _gaugeFraction;

    public InfoTile(string label, string icon)
    {
        CornerRadius = new(Ui.Radius.Control);
        ClipToBounds = true;
        Bind(BackgroundProperty, this.GetResourceObservable("NeutralSoftBrush"));
        _suffix.Bind(TextElement.ForegroundProperty, this.GetResourceObservable("MutedTextBrush"));
        _value.Inlines = new InlineCollection { _main, _suffix };
        // Tinted chip: the accent at low opacity behind the icon drawn in the accent, so it follows the theme.
        var tint = new Border { CornerRadius = new(Ui.Radius.Control), Opacity = 0.16 };
        tint.Bind(BackgroundProperty, tint.GetResourceObservable("AccentBrush"));
        var glyph = Icons.Glyph(icon, 14);
        glyph.HorizontalAlignment = HorizontalAlignment.Center;
        if (glyph is Viewbox { Child: Avalonia.Controls.Shapes.Path path }) path.Bind(Avalonia.Controls.Shapes.Shape.StrokeProperty, path.GetResourceObservable("AccentBrush"));
        _gauge.Transitions = DesktopApplication.ReduceMotion ? null : [new Avalonia.Animation.DoubleTransition { Property = WidthProperty, Duration = TimeSpan.FromMilliseconds(700), Easing = new Avalonia.Animation.Easings.CubicEaseOut() }];
        SizeChanged += (_, _) => SizeGauge();
        Child = new Panel
        {
            // Same soft light from the top as the cards.
            Background = new LinearGradientBrush
            {
                StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative), EndPoint = new RelativePoint(0, 1, RelativeUnit.Relative),
                GradientStops = { new GradientStop(Color.FromArgb(12, 255, 255, 255), 0), new GradientStop(Color.FromArgb(0, 255, 255, 255), 1) }
            },
            Children =
            {
                new StackPanel
                {
                    Margin = new(12), Spacing = 8,
                    Children = { new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { new Grid { Width = 24, Height = 24, Children = { tint, glyph } }, _label } }, _value, _note }
                },
                _gauge
            }
        };
        _label.Text = label;
        Set("—");
    }

    public string Value => _main.Text + _suffix.Text;
    public string Note => _note.Text ?? "";

    public void SetLabel(string label) => _label.Text = label;

    public void Set(string value, string? note = null, string? suffix = null)
    {
        _main.Text = value;
        _suffix.Text = suffix ?? "";
        // A non-breaking space keeps the third line, and so the tile's height, when there is nothing to add.
        _note.Text = string.IsNullOrEmpty(note) ? " " : note;
        AutomationProperties.SetName(this, $"{_label.Text} : {value}{suffix} {note}".Trim());
    }

    /// <summary>Heating toward a target: amber while it climbs, green once reached; hidden without a target.</summary>
    public void SetGauge(double? current, double? target)
    {
        _gauge.IsVisible = current is not null && target is > 0;
        if (!_gauge.IsVisible) return;
        _gaugeFraction = Math.Clamp(current!.Value / target!.Value, 0, 1);
        _gauge.Bind(BackgroundProperty, _gauge.GetResourceObservable(_gaugeFraction >= 0.97 ? "SuccessBrush" : "WarningBrush"));
        SizeGauge();
    }

    private void SizeGauge() => _gauge.Width = Bounds.Width * _gaugeFraction;
}
