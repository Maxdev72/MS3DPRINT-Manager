using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using MS3DPRINT.Manager.Core.Storage;

namespace MS3DPRINT.Manager.Companion.Ui;

/// <summary>
/// The palette of the Windows software (design B, app.css), light or dark, with the accent the user picked.
/// The brushes are immutable (usable from any thread); <see cref="Apply"/> swaps them and the app rebuilds its screens.
/// </summary>
public static class Pal
{
    public static IImmutableSolidColorBrush Canvas { get; private set; } = null!;
    public static IImmutableSolidColorBrush Sidebar { get; private set; } = null!;
    public static IImmutableSolidColorBrush Surface { get; private set; } = null!;
    public static IImmutableSolidColorBrush Raised { get; private set; } = null!;
    public static IImmutableSolidColorBrush Hover { get; private set; } = null!;
    public static IImmutableSolidColorBrush Border { get; private set; } = null!;
    public static IImmutableSolidColorBrush Subtle { get; private set; } = null!;
    public static IImmutableSolidColorBrush Text { get; private set; } = null!;
    public static IImmutableSolidColorBrush Muted { get; private set; } = null!;
    public static IImmutableSolidColorBrush Faint { get; private set; } = null!;
    public static IImmutableSolidColorBrush Accent { get; private set; } = null!;
    public static IImmutableSolidColorBrush AccentSoft { get; private set; } = null!;
    public static IImmutableSolidColorBrush OnAccent { get; private set; } = null!;
    public static IImmutableSolidColorBrush Brand { get; private set; } = null!;
    public static IImmutableSolidColorBrush Success { get; private set; } = null!;
    public static IImmutableSolidColorBrush SuccessSoft { get; private set; } = null!;
    public static IImmutableSolidColorBrush Warning { get; private set; } = null!;
    public static IImmutableSolidColorBrush WarningSoft { get; private set; } = null!;
    public static IImmutableSolidColorBrush Danger { get; private set; } = null!;
    public static IImmutableSolidColorBrush DangerSoft { get; private set; } = null!;
    public static IImmutableSolidColorBrush Neutral { get; private set; } = null!;
    public static IImmutableSolidColorBrush Scrim { get; private set; } = null!;

    public static bool Dark { get; private set; }
    public static AccentPreference AccentChoice { get; private set; }

    /// <summary>Accent per choice: the lighter tone reads on the dark ground, the deeper one on the light ground.</summary>
    public static (Color Dark, Color Light) AccentColors(AccentPreference accent) => accent switch
    {
        AccentPreference.Green => (Color.Parse("#5EDB9C"), Color.Parse("#13804F")),
        AccentPreference.Violet => (Color.Parse("#B79CFF"), Color.Parse("#6D3FD9")),
        AccentPreference.Red => (Color.Parse("#FF8A8A"), Color.Parse("#C42B2B")),
        AccentPreference.Orange => (Color.Parse("#FFAE6B"), Color.Parse("#B5560B")),
        AccentPreference.Yellow => (Color.Parse("#F5D06B"), Color.Parse("#8A6A00")),
        _ => (Color.Parse("#8CA0FF"), Color.Parse("#3454E6"))
    };

    static Pal() => Apply(dark: true, AccentPreference.Blue);

    public static void Apply(bool dark, AccentPreference accent)
    {
        Dark = dark; AccentChoice = accent;
        static IImmutableSolidColorBrush B(Color color) => new ImmutableSolidColorBrush(color);
        static IImmutableSolidColorBrush H(string hex) => B(Color.Parse(hex));
        static Color A(Color color, double alpha) => Color.FromArgb((byte)Math.Round(alpha * 255), color.R, color.G, color.B);
        var tone = dark ? AccentColors(accent).Dark : AccentColors(accent).Light;
        var ink = dark ? Colors.White : Colors.Black;
        Canvas = Sidebar = dark ? H("#0B0B0D") : H("#EFEFED");
        Surface = dark ? H("#131316") : H("#FFFFFF");
        Raised = dark ? H("#1B1B20") : H("#F7F7F6");
        Hover = B(A(ink, dark ? .05 : .04));
        Border = B(A(ink, .14));
        Subtle = B(A(ink, dark ? .07 : .08));
        Text = dark ? H("#F4F4F5") : H("#18181B");
        Muted = dark ? H("#A1A1AA") : H("#52525B");
        Faint = dark ? H("#8B8B94") : H("#67676F");
        Accent = Brand = B(tone);
        AccentSoft = B(A(tone, dark ? .14 : .10));
        // Dark text on the light accent tones, white on the deep ones: both pass 4.5:1.
        OnAccent = dark ? H("#0B0B0D") : H("#FFFFFF");
        Success = dark ? H("#5EDB9C") : H("#13804F");
        Warning = dark ? H("#F2B94B") : H("#9A5B00");
        Danger = dark ? H("#F87171") : H("#B42318");
        SuccessSoft = B(A(Success.Color, .12)); WarningSoft = B(A(Warning.Color, .12)); DangerSoft = B(A(Danger.Color, .12));
        Neutral = B(A(ink, dark ? .08 : .06));
        Scrim = dark ? H("#CC000000") : H("#66000000");
    }
}

/// <summary>Icon outlines shared with the Windows software (24 x 24 grid).</summary>
public static class Glyph
{
    public const string Plus = "M12 5v14 M5 12h14";
    public const string Projects = "M3 7.5A1.5 1.5 0 0 1 4.5 6h4.2l2 2.2h8.8A1.5 1.5 0 0 1 21 9.7v7.8a1.5 1.5 0 0 1-1.5 1.5h-15A1.5 1.5 0 0 1 3 17.5Z";
    public const string Activity = "M3 12h4l3-7 4 14 3-7h4";
    public const string Upload = "M12 16V4 M7 9l5-5 5 5 M5 20h14";
    public const string Settings = "M4 7h9 M17 7h3 M15 5v4 M4 17h3 M11 17h9 M9 15v4 M4 12h16";
    public const string Refresh = "M20 12a8 8 0 1 1-2.3-5.7 M20 4v4.5h-4.5";
    public const string Camera = "M3.5 8h3.2l1.6-2.2h7.4L17.3 8h3.2v11h-17Z M8.5 13.5a3.5 3.5 0 1 0 7 0a3.5 3.5 0 1 0-7 0";
    public const string Image = "M4 5h16v14H4Z M4 16l5-5 4 4 3-3 4 4 M9 9.5h.01";
    public const string Check = "M5 12.5l4.5 4.5L19 7.5";
    public const string Alert = "M12 4 21.5 20h-19Z M12 10v4.5 M12 17.4h.01";
    public const string Info = "M12 3.5a8.5 8.5 0 1 0 0 17 8.5 8.5 0 0 0 0-17Z M12 11v5.5 M12 7.6h.01";
    public const string Close = "M6 6l12 12 M18 6 6 18";
    public const string Search = "M10.5 3a7.5 7.5 0 1 0 0 15 7.5 7.5 0 0 0 0-15Z M16 16l5 5";
    public const string Back = "M15 5l-7 7 7 7";
    public const string Edit = "M4 20l4-1 11-11a2.1 2.1 0 0 0-3-3L5 16Z M14 7l3 3";
    public const string Folder = "M3 7.5A1.5 1.5 0 0 1 4.5 6h4.2l2 2.2h8.8A1.5 1.5 0 0 1 21 9.7v7.8a1.5 1.5 0 0 1-1.5 1.5h-15A1.5 1.5 0 0 1 3 17.5Z";
    public const string Send = "M4 12l16-8-6 16-3-7Z";
    public const string Trash = "M4 7h16 M9.5 7V4.5h5V7 M6 7l1 13h10l1-13 M10 11v6 M14 11v6";
    public const string Users = "M9 11a3.5 3.5 0 1 0 0-7 3.5 3.5 0 0 0 0 7Z M2.5 20a6.5 6.5 0 0 1 13 0 M16 4.3a3.5 3.5 0 0 1 0 6.4 M18 14.2a6.5 6.5 0 0 1 3.5 5.8";
    public const string File = "M6 3h8l4 4v14H6Z M14 3v4h4 M9 12h6 M9 16h6";
    public const string Clock ="M12 3.5a8.5 8.5 0 1 0 0 17 8.5 8.5 0 0 0 0-17Z M12 7.5V12l3 2";
    public const string Forward = "M9 5l7 7-7 7";
    public const string Gear = "M15 12a3 3 0 1 1-6 0 3 3 0 0 1 6 0Z M12 2.8v2.4 M12 18.8v2.4 M2.8 12h2.4 M18.8 12h2.4 M5.5 5.5l1.7 1.7 M16.8 16.8l1.7 1.7 M5.5 18.5l1.7-1.7 M16.8 7.2l1.7-1.7";
    public const string Calendar = "M4 6h16v14H4Z M4 10.5h16 M8.5 3.5v4 M15.5 3.5v4";
    public const string Down = "M5 9l7 7 7-7";
    public const string Phone = "M5 4h3.5l2 5-2.5 1.6a11 11 0 0 0 5.4 5.4L15 13.5l5 2V19a2 2 0 0 1-2 2A15 15 0 0 1 3 6a2 2 0 0 1 2-2Z";
    public const string Message = "M4 5h16v11H9.5L4 20Z";
    public const string Inbox = "M3 13.5 6 5h12l3 8.5V19H3Z M3 13.5h5l1.5 2.5h5l1.5-2.5h5";
    public const string Mail = "M3 6h18v12H3Z M3.5 7l8.5 6 8.5-6";
    public const string Pin = "M12 21s-7-6.2-7-11.5a7 7 0 0 1 14 0C19 14.8 12 21 12 21Z M12 7.5a2 2 0 1 0 0 4 2 2 0 0 0 0-4Z";

    /// <summary>Outlines are drawn as strokes on a 24 x 24 grid, like in the Windows software (a fill would hide open lines).</summary>
    public static Control Icon(string data, double size = 22, IBrush? brush = null)
    {
        var path = new Avalonia.Controls.Shapes.Path
        {
            Data = Geometry.Parse(data), Stroke = brush ?? Pal.Muted, StrokeThickness = 1.8, StrokeLineCap = PenLineCap.Round, StrokeJoin = PenLineJoin.Round, Width = 24, Height = 24, Stretch = Stretch.None
        };
        return new Viewbox { Width = size, Height = size, Child = path };
    }

    public static void Paint(Control icon, IBrush brush)
    {
        if (icon is Viewbox { Child: Avalonia.Controls.Shapes.Path path }) path.Stroke = brush;
    }
}

/// <summary>Small builders for the controls repeated across the screens.</summary>
public static class Ui
{
    public const double Touch = 52;

    public static TextBlock Text(string text, double size = 16, IBrush? brush = null, bool bold = false, bool wrap = true) =>
        new() { Text = text, FontSize = size, Foreground = brush ?? Pal.Text, FontWeight = bold ? FontWeight.SemiBold : FontWeight.Normal, TextWrapping = wrap ? TextWrapping.Wrap : TextWrapping.NoWrap };

    public static TextBlock Muted(string text, double size = 14) => Text(text, size, Pal.Muted);
    /// <summary>The titles' face, Bricolage Grotesque like on the PC; the app sets it once the font resource is available.</summary>
    public static FontFamily DisplayFont { get; set; } = FontFamily.Default;

    public static TextBlock Title(string text) => Display(text, 28);
    public static TextBlock Display(string text, double size, IBrush? brush = null) =>
        new() { Text = text, FontSize = size, FontFamily = DisplayFont, FontWeight = FontWeight.SemiBold, LetterSpacing = -0.4, Foreground = brush ?? Pal.Text, TextWrapping = TextWrapping.Wrap };
    public static TextBlock Section(string text) => new() { Text = text, FontSize = 19, FontFamily = DisplayFont, FontWeight = FontWeight.SemiBold, Foreground = Pal.Text, Margin = new Thickness(0, 10, 0, 0), TextWrapping = TextWrapping.Wrap };

    /// <summary>The small capital heading above a group of rows.</summary>
    public static TextBlock Overline(string text, IBrush? brush = null) => new() { Text = text.ToUpperInvariant(), FontSize = 12, FontWeight = FontWeight.SemiBold, LetterSpacing = 0.8, Foreground = brush ?? Pal.Faint, Margin = new Thickness(4, 14, 4, 2) };

    public static StackPanel Field(string label, Control input, string? hint = null)
    {
        var stack = new StackPanel { Spacing = 6 };
        stack.Children.Add(new TextBlock { Text = label, FontSize = 13, FontWeight = FontWeight.SemiBold, Foreground = Pal.Muted, Margin = new Thickness(2, 0, 0, 0) });
        stack.Children.Add(input);
        if (hint is not null) stack.Children.Add(new TextBlock { Text = hint, FontSize = 12, Foreground = Pal.Faint, TextWrapping = TextWrapping.Wrap });
        return stack;
    }

    /// <summary>Raised dark input with a comfortable touch height.</summary>
    public static T Input<T>(T control) where T : Control
    {
        control.MinHeight = Touch;
        control.HorizontalAlignment = HorizontalAlignment.Stretch;
        if (control is TemplatedControl templated)
        {
            templated.Background = Pal.Raised; templated.BorderBrush = Pal.Border; templated.BorderThickness = new Thickness(1);
            templated.CornerRadius = new CornerRadius(12); templated.FontSize = 16; templated.Foreground = Pal.Text; control.MinHeight = 48;
            templated.Padding = new Thickness(14, 12);
        }
        // Notes and addresses: a real writing area, lines wrap and the box grows.
        if (control is TextBox { AcceptsReturn: true } area)
        {
            area.TextWrapping = TextWrapping.Wrap; area.MinHeight = 104; area.MaxHeight = 260;
            area.VerticalContentAlignment = VerticalAlignment.Top;
        }
        return control;
    }

    /// <summary>A group of form fields in a card, under a small heading.</summary>
    public static StackPanel FormCard(string? heading, params Control[] fields)
    {
        var stack = new StackPanel { Spacing = 8 };
        if (heading is not null) stack.Children.Add(Overline(heading));
        var inner = new StackPanel { Spacing = 16 };
        foreach (var field in fields) inner.Children.Add(field);
        stack.Children.Add(Card(inner));
        return stack;
    }

    private static readonly System.Globalization.CultureInfo French = System.Globalization.CultureInfo.GetCultureInfo("fr-FR");

    /// <summary>
    /// A date as a phone shows it: one tap opens Android's calendar, chips set the usual days at once.
    /// The <paramref name="picker"/> keeps the value; it shows itself only where no native calendar exists (tests).
    /// </summary>
    public static Control DateField(string label, DatePicker picker, bool optional, bool shortcuts = true)
    {
        var stack = new StackPanel { Spacing = 8 };
        var field = Field(label, picker);
        stack.Children.Add(field);
        if (NativePickers.Date is { } pick)
        {
            var text = new TextBlock { FontSize = 16, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis };
            var icon = Glyph.Icon(Glyph.Calendar, 20, Pal.Muted); icon.VerticalAlignment = VerticalAlignment.Center;
            var row = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), Children = { text, icon } };
            Grid.SetColumn(icon, 1);
            var open = Input(new Button { Content = row, HorizontalContentAlignment = HorizontalAlignment.Stretch, VerticalContentAlignment = VerticalAlignment.Center });
            Avalonia.Automation.AutomationProperties.SetName(open, label);
            // An optional date is cleared by the cross at the end of the field.
            var clear = new Button { Content = Glyph.Icon(Glyph.Close, 18, Pal.Muted), Background = Brushes.Transparent, MinWidth = 48, MinHeight = 48, Padding = new Thickness(0), HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 0, 40, 0), IsVisible = false };
            Avalonia.Automation.AutomationProperties.SetName(clear, "Retirer : " + label);
            clear.Click += (_, _) => picker.SelectedDate = null;
            void Show()
            {
                text.Text = picker.SelectedDate is { } date ? Capital(date.ToString("dddd d MMMM yyyy", French)) : optional ? "Aucune date" : "Choisir une date";
                text.Foreground = picker.SelectedDate is null ? Pal.Faint : Pal.Text;
                clear.IsVisible = optional && picker.SelectedDate is not null;
            }
            open.Click += async (_, _) =>
            {
                if (await pick(picker.SelectedDate?.Date ?? DateTime.Today) is { } chosen) picker.SelectedDate = new DateTimeOffset(chosen.Date);
            };
            picker.SelectedDateChanged += (_, _) => Show();
            Show();
            picker.IsVisible = false;
            field.Children.Insert(2, new Panel { Children = { open, clear } });
        }
        if (!shortcuts) return stack;
        var chips = new WrapPanel { Orientation = Orientation.Horizontal };
        void Chip(string text, DateTime? day)
        {
            var chip = new Button
            {
                Content = new TextBlock { Text = text, FontSize = 14, FontWeight = FontWeight.SemiBold, Foreground = Pal.Muted },
                Background = Pal.Neutral, CornerRadius = new CornerRadius(10), Padding = new Thickness(12, 7), MinHeight = 40, Margin = new Thickness(0, 0, 8, 8)
            };
            Avalonia.Automation.AutomationProperties.SetName(chip, label + " : " + text);
            chip.Click += (_, _) => picker.SelectedDate = day is { } value ? new DateTimeOffset(value) : null;
            chips.Children.Add(chip);
        }
        Chip("Aujourd’hui", DateTime.Today);
        Chip("Demain", DateTime.Today.AddDays(1));
        Chip("Dans une semaine", DateTime.Today.AddDays(7));
        if (optional && NativePickers.Date is null) Chip("Aucune", null);
        stack.Children.Add(chips);
        return stack;
    }

    /// <summary>An hour as a phone shows it: one tap opens Android's clock.</summary>
    public static Control TimeField(TimePicker picker)
    {
        if (NativePickers.Time is not { } pick) return picker;
        var text = new TextBlock { FontSize = 16, VerticalAlignment = VerticalAlignment.Center };
        var icon = Glyph.Icon(Glyph.Clock, 20, Pal.Muted); icon.VerticalAlignment = VerticalAlignment.Center;
        var row = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), Children = { text, icon } };
        Grid.SetColumn(icon, 1);
        var open = Input(new Button { Content = row, HorizontalContentAlignment = HorizontalAlignment.Stretch, VerticalContentAlignment = VerticalAlignment.Center });
        Avalonia.Automation.AutomationProperties.SetName(open, Avalonia.Automation.AutomationProperties.GetName(picker));
        void Show() => text.Text = picker.SelectedTime is { } time ? time.ToString(@"hh\:mm") : "Choisir l’heure";
        open.Click += async (_, _) =>
        {
            if (await pick(picker.SelectedTime ?? TimeSpan.FromHours(9)) is { } chosen) picker.SelectedTime = chosen;
        };
        picker.SelectedTimeChanged += (_, _) => Show();
        Show();
        picker.IsVisible = false;
        return new Panel { Children = { picker, open } };
    }

    private static string Capital(string text) => text.Length == 0 ? text : char.ToUpper(text[0], French) + text[1..];

    public static Button Primary(string text, string? icon = null) => Make(text, icon, Pal.Accent, Pal.OnAccent, null);
    public static Button Secondary(string text, string? icon = null) => Make(text, icon, Pal.Neutral, Pal.Text, null);
    public static Button Quiet(string text, string? icon = null) => Make(text, icon, Brushes.Transparent, Pal.Accent, null);
    public static Button Danger(string text, string? icon = null) => Make(text, icon, Pal.DangerSoft, Pal.Danger, null);

    private static Button Make(string text, string? icon, IBrush background, IBrush foreground, IBrush? border)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        if (icon is not null) row.Children.Add(Glyph.Icon(icon, 20, foreground));
        row.Children.Add(new TextBlock { Text = text, FontSize = 16, FontWeight = FontWeight.SemiBold, Foreground = foreground, TextWrapping = TextWrapping.Wrap, TextAlignment = TextAlignment.Center });
        return new Button
        {
            Content = row, MinHeight = Touch, HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Center, VerticalContentAlignment = VerticalAlignment.Center,
            Background = background, Foreground = foreground, BorderBrush = border, BorderThickness = new Thickness(border is null ? 0 : 1), CornerRadius = new CornerRadius(14), Padding = new Thickness(16, 10)
        };
    }

    public static Border Card(Control content, IBrush? background = null, IBrush? border = null, double padding = 16) => new()
    {
        Background = background ?? Pal.Surface, BorderBrush = border ?? Pal.Subtle, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(18), Padding = new Thickness(padding), Child = content
    };

    public static Border Pill(string text, IBrush background, IBrush foreground) => new()
    {
        Background = background, CornerRadius = new CornerRadius(8), Padding = new Thickness(9, 3), VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Left,
        Child = new TextBlock { Text = text, FontSize = 12, FontWeight = FontWeight.SemiBold, Foreground = foreground }
    };

    /// <summary>A banner for a result: green for success, amber for a warning, red for an error.</summary>
    public static Border Banner(string message, BannerKind kind)
    {
        var (background, foreground, icon) = kind switch
        {
            BannerKind.Success => (Pal.SuccessSoft, Pal.Success, Glyph.Check),
            BannerKind.Warning => (Pal.WarningSoft, Pal.Warning, Glyph.Alert),
            BannerKind.Error => (Pal.DangerSoft, Pal.Danger, Glyph.Alert),
            _ => (Pal.AccentSoft, Pal.Accent, Glyph.Info)
        };
        var row = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*"), ColumnSpacing = 12 };
        var glyph = Glyph.Icon(icon, 22, foreground); glyph.VerticalAlignment = VerticalAlignment.Top; glyph.Margin = new Thickness(0, 2, 0, 0);
        var text = new TextBlock { Text = message, FontSize = 15, Foreground = Pal.Text, TextWrapping = TextWrapping.Wrap };
        Grid.SetColumn(text, 1);
        row.Children.Add(glyph); row.Children.Add(text);
        return new Border { Background = background, CornerRadius = new CornerRadius(14), Padding = new Thickness(14, 12), Child = row };
    }

    /// <summary>Two or three exclusive choices side by side.</summary>
    public static (Control View, Func<int> Selected, Action<int> Select) Segmented(IReadOnlyList<string> labels, Action<int> changed, int initial = 0)
    {
        var buttons = new List<Button>();
        var grid = new Grid { ColumnSpacing = 6 };
        var selected = initial;
        void Paint()
        {
            for (var i = 0; i < buttons.Count; i++)
            {
                var on = i == selected;
                buttons[i].Background = on ? Pal.Text : Pal.Neutral;
                buttons[i].BorderBrush = on ? Pal.Text : Pal.Neutral;
                ((TextBlock)buttons[i].Content!).Foreground = on ? Pal.Canvas : Pal.Muted;
            }
        }
        for (var i = 0; i < labels.Count; i++)
        {
            grid.ColumnDefinitions.Add(new ColumnDefinition(1, GridUnitType.Star));
            var index = i;
            var button = new Button
            {
                Content = new TextBlock { Text = labels[i], FontSize = 15, FontWeight = FontWeight.SemiBold, TextAlignment = TextAlignment.Center, TextWrapping = TextWrapping.Wrap },
                MinHeight = 48, HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Center, VerticalContentAlignment = VerticalAlignment.Center, CornerRadius = new CornerRadius(12), BorderThickness = new Thickness(1), Padding = new Thickness(6, 8)
            };
            button.Click += (_, _) => { selected = index; Paint(); changed(index); };
            Grid.SetColumn(button, i); buttons.Add(button); grid.Children.Add(button);
        }
        Paint();
        return (grid, () => selected, i => { selected = i; Paint(); });
    }

    public static Control Divider() => new Border { Height = 1, Background = Pal.Subtle, Margin = new Thickness(0, 4) };

    /// <summary>A thin progress line, accent on a faint track.</summary>
    public static Control Progress(double ratio)
    {
        var done = Math.Clamp(ratio, 0, 1);
        var grid = new Grid { Height = 3, Background = Pal.Subtle };
        grid.ColumnDefinitions.Add(new ColumnDefinition(done, GridUnitType.Star));
        grid.ColumnDefinitions.Add(new ColumnDefinition(1 - done, GridUnitType.Star));
        grid.Children.Add(new Border { Background = Pal.Accent, CornerRadius = new CornerRadius(2) });
        return grid;
    }

    public static Control EmptyState(string title, string message, Control? action = null)
    {
        var stack = new StackPanel { Spacing = 10, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(12, 36) };
        stack.Children.Add(new Border { Width = 56, Height = 56, CornerRadius = new CornerRadius(28), Background = Pal.AccentSoft, HorizontalAlignment = HorizontalAlignment.Center, Child = Glyph.Icon(Glyph.Info, 26, Pal.Accent) });
        ((Control)((Border)stack.Children[0]).Child!).HorizontalAlignment = HorizontalAlignment.Center;
        ((Control)((Border)stack.Children[0]).Child!).VerticalAlignment = VerticalAlignment.Center;
        stack.Children.Add(new TextBlock { Text = title, FontSize = 18, FontWeight = FontWeight.SemiBold, Foreground = Pal.Text, TextAlignment = TextAlignment.Center, TextWrapping = TextWrapping.Wrap });
        stack.Children.Add(new TextBlock { Text = message, FontSize = 15, Foreground = Pal.Muted, TextAlignment = TextAlignment.Center, TextWrapping = TextWrapping.Wrap });
        if (action is not null) stack.Children.Add(action);
        return stack;
    }
}

public enum BannerKind { Info, Success, Warning, Error }

/// <summary>Android's own calendar and clock dialogs, wired by the app; null keeps Avalonia's pickers (tests).</summary>
public static class NativePickers
{
    public static Func<DateTime, Task<DateTime?>>? Date { get; set; }
    public static Func<TimeSpan, Task<TimeSpan?>>? Time { get; set; }
}

/// <summary>
/// Short, quiet motion: a page settles in, a tick pops, a sheet rises. Off unless the app turns it on
/// (never in tests, never when Android's « Supprimer les animations » is set).
/// </summary>
public static class Motion
{
    public static bool Enabled { get; set; }
    /// <summary>A light confirmation buzz, wired by the Android app.</summary>
    public static Action? Haptic { get; set; }

    private static readonly Avalonia.Animation.Easings.Easing Out = new Avalonia.Animation.Easings.CubicEaseOut();

    /// <summary>Fades and lifts a control into place, after an optional delay (staggered lists).</summary>
    public static void Enter(Control control, double rise = 14, int delay = 0, int duration = 220)
    {
        if (!Enabled) return;
        control.Transitions = null;
        control.Opacity = 0;
        control.RenderTransform = Avalonia.Media.Transformation.TransformOperations.Parse($"translateY({rise}px)");
        void Play()
        {
            control.Transitions =
            [
                new Avalonia.Animation.DoubleTransition { Property = Visual.OpacityProperty, Duration = TimeSpan.FromMilliseconds(duration), Easing = Out },
                new Avalonia.Animation.TransformOperationsTransition { Property = Visual.RenderTransformProperty, Duration = TimeSpan.FromMilliseconds(duration + 40), Easing = Out }
            ];
            control.Opacity = 1;
            control.RenderTransform = Avalonia.Media.Transformation.TransformOperations.Identity;
        }
        if (delay > 0) Avalonia.Threading.DispatcherTimer.RunOnce(Play, TimeSpan.FromMilliseconds(delay));
        else Avalonia.Threading.Dispatcher.UIThread.Post(Play, Avalonia.Threading.DispatcherPriority.Background);
    }

    /// <summary>Each child enters a little after the previous one.</summary>
    public static void Stagger(IEnumerable<Control> controls, int step = 45)
    {
        var index = 0;
        foreach (var control in controls) Enter(control, 12, index++ * step);
    }

    /// <summary>A small bounce: the tick of a finished task.</summary>
    public static void Pop(Control control)
    {
        if (!Enabled) return;
        control.Transitions = null;
        control.RenderTransform = Avalonia.Media.Transformation.TransformOperations.Parse("scale(0.6)");
        Avalonia.Threading.Dispatcher.UIThread.Post(() =>
        {
            control.Transitions = [new Avalonia.Animation.TransformOperationsTransition { Property = Visual.RenderTransformProperty, Duration = TimeSpan.FromMilliseconds(260), Easing = new Avalonia.Animation.Easings.BackEaseOut() }];
            control.RenderTransform = Avalonia.Media.Transformation.TransformOperations.Identity;
        }, Avalonia.Threading.DispatcherPriority.Background);
    }

    /// <summary>Background colour changes glide instead of jumping (tab pills, segmented choices).</summary>
    public static void Glide(Border border)
    {
        if (Enabled) border.Transitions = [new Avalonia.Animation.BrushTransition { Property = Border.BackgroundProperty, Duration = TimeSpan.FromMilliseconds(180) }];
    }
}
