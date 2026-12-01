using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;

namespace MS3DPRINT.Manager.Desktop;


/// <summary>Shared by input hints and the in-app field guide; contains no user-specific business settings.</summary>
public static class EstimateFieldHelp
{
    public static IReadOnlyList<EstimateHelpEntry> Entries => EstimateHelpTexts.Entries;
    public static void Attach(Control input, string key)
    {
        var help = Entries.FirstOrDefault(e => e.Key == key || e.Label == key)?.Explanation;
        if (help is null) return;
        ToolTip.SetTip(input, new TextBlock { Text = help, TextWrapping = TextWrapping.Wrap, MaxWidth = 380 });
        Avalonia.Automation.AutomationProperties.SetHelpText(input, help);
    }
}

public sealed class EstimateHelpWindow : DialogWindow
{
    public EstimateHelpWindow()
    {
        Title = "Comprendre l’estimateur"; Width = 650; Height = 850; MinWidth = 440;
        var body = new List<Control>();
        foreach (var group in EstimateFieldHelp.Entries.GroupBy(e => e.Group))
        {
            body.Add(new TextBlock { Text = group.Key, FontWeight = FontWeight.SemiBold, FontSize = Ui.Text.Section, Margin = new Avalonia.Thickness(0, 12, 0, 0), TextWrapping = TextWrapping.Wrap });
            foreach (var item in group)
                body.Add(new StackPanel { Spacing = 8, Children = { new TextBlock { Text = item.Label, FontSize = Ui.Text.Body, FontWeight = FontWeight.SemiBold, TextWrapping = TextWrapping.Wrap }, new TextBlock { Text = item.Explanation, LineHeight = 22, TextWrapping = TextWrapping.Wrap, Classes = { "muted" } } } });
        }
        var close = new Button { Content = "Fermer" }; close.Click += (_, _) => Close(true);
        Layout("Comprendre chaque champ", "Au quotidien : choisir matière et machine, saisir quantité, poids, durée et les prestations. Les réglages réutilisables sont dans Paramètres → Atelier.", body, close, cancel: new Button { IsVisible = false });
    }
}
