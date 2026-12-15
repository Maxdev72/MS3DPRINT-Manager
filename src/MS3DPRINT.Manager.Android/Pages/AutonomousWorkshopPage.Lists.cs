using System.Text.RegularExpressions;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Automation;
using Avalonia.Layout;
using Avalonia.Media;
using MS3DPRINT.Manager.Companion.Ui;
using MS3DPRINT.Manager.Core.Clients;
using MS3DPRINT.Manager.Core.Naming;
using MS3DPRINT.Manager.Core.Projects;
using MS3DPRINT.Manager.Core.Tasks;
using MS3DPRINT.Manager.Core.Workshop;
using UiKit = MS3DPRINT.Manager.Companion.Ui.Ui;

namespace MS3DPRINT.Manager.Companion.Pages;

/// <summary>The Projets and Clients lists, and the readable names of the workshop's folders.</summary>
public sealed partial class AutonomousWorkshopPage
{
    private static readonly ProjectStatus[] Filters = [ProjectStatus.InProgress, ProjectStatus.Quote, ProjectStatus.Completed];
    private ProjectStatus _projectFilter = ProjectStatus.InProgress;

    private int ProjectRows(WorkshopState state, string query)
    {
        SetAdd("Nouveau projet", state.Clients.Count > 0);
        if (state.Clients.Count == 0) _results.Children.Add(UiKit.Muted("Créez un client pour lui rattacher un projet."));
        var clients = state.Clients.ToDictionary(client => client.Id, WorkshopControls.ClientName);
        var today = Today();
        var matching = state.Projects.Where(project => Matches(query, project.ProjectName, project.Reference, clients.GetValueOrDefault(project.ClientId))).ToArray();
        if (matching.Length == 0) return 0;

        var chips = new WrapPanel { Orientation = Orientation.Horizontal, ItemSpacing = 8, LineSpacing = 8 };
        foreach (var status in Filters)
        {
            var count = matching.Count(project => project.Status == status);
            chips.Children.Add(Chip($"{StatusGroup(status)} · {count}", status == _projectFilter, "WorkshopProjectFilter-" + status, () =>
            {
                _projectFilter = status;
                RenderResults();
            }));
        }
        _results.Children.Add(chips);

        var shown = matching.Where(project => project.Status == _projectFilter);
        shown = _projectFilter == ProjectStatus.InProgress
            ? shown.OrderBy(project => project.DueDate is null).ThenBy(project => project.DueDate).ThenByDescending(project => project.UpdatedAt)
            : shown.OrderByDescending(project => project.UpdatedAt);
        var cards = shown.Select(project => ProjectListCard(project, clients.GetValueOrDefault(project.ClientId), state, today)).ToArray();
        if (cards.Length == 0) _results.Children.Add(UiKit.Muted($"Aucun projet « {StatusGroup(_projectFilter).ToLower(French)} »."));
        foreach (var card in cards) _results.Children.Add(card);
        return matching.Length;
    }

    private static Button Chip(string text, bool on, string id, Action click)
    {
        var chip = WorkshopControls.Identify(new Button
        {
            Background = on ? Pal.Text : Pal.Neutral, CornerRadius = new CornerRadius(14), Padding = new Thickness(14, 8), MinHeight = 40,
            BorderThickness = new Thickness(0), VerticalContentAlignment = VerticalAlignment.Center,
            Content = new TextBlock { Text = text, FontSize = 14, FontWeight = FontWeight.SemiBold, Foreground = on ? Pal.Canvas : Pal.Muted }
        }, id, text);
        chip.Click += (_, _) => click();
        return chip;
    }

    /// <summary>A project in the list: name, client and reference, due date in colour, progress, and its next task ticked in place.</summary>
    private Control ProjectListCard(ProjectProfile project, string? client, WorkshopState state, DateOnly today)
    {
        var tasks = state.Tasks.Where(task => !task.IsDeleted && task.ProjectId == project.Id).ToArray();
        var done = tasks.Count(task => task.IsCompleted);
        var open = project.Status != ProjectStatus.Completed;
        var text = new StackPanel { Spacing = 2, VerticalAlignment = VerticalAlignment.Center };
        text.Children.Add(UiKit.Text(project.ProjectName, 16, bold: true));
        text.Children.Add(UiKit.Text(Joined(client, project.Reference), 13, Pal.Muted));
        if (DueLabel(project.DueDate, today) is { } due)
        {
            var late = open && project.DueDate < today;
            var soon = open && project.DueDate <= today.AddDays(7);
            text.Children.Add(UiKit.Text((late ? "En retard · " : "Échéance · ") + due, 13, late ? Pal.Danger : soon ? Pal.Warning : Pal.Faint, bold: late));
        }
        var chevron = Glyph.Icon(Glyph.Forward, 18, Pal.Faint);
        chevron.VerticalAlignment = VerticalAlignment.Center;
        Grid.SetColumn(chevron, 1);
        var header = WorkshopControls.Identify(new Button
        {
            Background = Brushes.Transparent, BorderThickness = new Thickness(0), CornerRadius = new CornerRadius(0), Padding = new Thickness(16, 14, 12, 12),
            HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Stretch,
            Content = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), ColumnSpacing = 10, Children = { text, chevron } }
        }, "WorkshopProjectRow-" + project.Id, Joined(project.ProjectName, client, DueLabel(project.DueDate, today)));
        header.Click += (_, _) => ShowProject(project);

        var body = new StackPanel { Children = { header } };
        if (tasks.Length > 0)
        {
            var progress = UiKit.Progress(done / (double)tasks.Length);
            var count = UiKit.Text($"{done}/{tasks.Length} tâches", 12, Pal.Faint);
            count.Margin = new Thickness(0, 6, 0, 0);
            body.Children.Add(new StackPanel { Margin = new Thickness(16, 0, 16, 12), Children = { progress, count } });
        }
        var next = tasks.Where(task => !task.IsCompleted)
            .OrderBy(task => task.DueDate is null).ThenBy(task => task.DueDate).ThenBy(task => task.Order).FirstOrDefault();
        if (open && next is not null)
        {
            body.Children.Add(new Border { Height = 1, Background = Pal.Subtle });
            body.Children.Add(TaskRow(next, null, today, Refresh, () => ShowTask(next), undo: true));
        }
        return new Border
        {
            Background = Pal.Surface, BorderBrush = Pal.Subtle, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(18), ClipToBounds = true, Child = body
        };
    }

    private int ClientRows(WorkshopState state, string query)
    {
        SetAdd("Nouveau client", true);
        if (query.Length == 0)
        {
            var now = DateTimeOffset.Now;
            AddGroup("Avis Google à demander", ReviewsDue(state).Select(client => (Control)Row(WorkshopControls.ClientName(client),
                ReviewFollowUp.ToRemind(client, now) ? "À relancer une fois" : "Livré récemment", "WorkshopReviewRow-" + client.Id, () => ShowClient(client))));
        }
        var clients = state.Clients.Where(client => Matches(query, WorkshopControls.ClientName(client), client.ClientCode,
            client.PrimaryContact?.Email, City(client.Address))).OrderBy(WorkshopControls.ClientName, StringComparer.CurrentCultureIgnoreCase).ToArray();
        AddGroup(clients.Length > 0 ? $"{clients.Length} client{(clients.Length > 1 ? "s" : "")}" : null, clients.Select(client =>
        {
            var projects = state.Projects.Count(project => project.ClientId == client.Id);
            // One short line under the name; the number of projects sits on the right.
            var count = projects == 0 ? null : UiKit.Pill(projects.ToString(French), Pal.Neutral, Pal.Muted);
            if (count is not null) AutomationProperties.SetName(count, projects == 1 ? "1 projet" : $"{projects} projets");
            var row = Row(WorkshopControls.ClientName(client),
                Joined(client.Kind == ClientKind.Professional ? "Professionnel" : "Particulier", Readable(City(client.Address))),
                "WorkshopClientRow-" + client.Id, () => ShowClient(client), trailing: count, leading: Initials(client));
            return (Control)row;
        }));
        return clients.Length;
    }

    /// <summary>« LE BREIL-SUR-MERIZE » typed in capitals reads « Le Breil-Sur-Merize ».</summary>
    private static string? Readable(string? text) =>
        text is null || text.Any(char.IsLower) ? text : French.TextInfo.ToTitleCase(text.ToLower(French));

    private static Control Initials(ClientProfile client)
    {
        var name = WorkshopControls.ClientName(client).Split(" (")[0]; // « SOCIÉTÉ (RAISON SOCIALE) » → its own initials
        var letters = string.Concat(name.Split(' ', StringSplitOptions.RemoveEmptyEntries).Where(word => char.IsLetter(word[0])).Take(2)
            .Select(word => char.ToUpper(word[0], French)));
        return new Border
        {
            Width = 40, Height = 40, CornerRadius = new CornerRadius(20), Background = Pal.AccentSoft, VerticalAlignment = VerticalAlignment.Center,
            Child = new TextBlock
            {
                Text = letters.Length > 0 ? letters : "?", FontSize = 15, FontWeight = FontWeight.SemiBold, Foreground = Pal.Accent,
                HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center
            }
        };
    }

    /// <summary>The town of a French address: its last line, without the postcode.</summary>
    internal static string? City(string? address)
    {
        var last = address?.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).LastOrDefault();
        if (last is null) return null;
        var match = Regex.Match(last, @"\b\d{5}\s+(.+)$");
        return match.Success ? match.Groups[1].Value.Trim() : null;
    }

    private static readonly Dictionary<string, string> FolderNames = new(StringComparer.Ordinal)
    {
        ["PHOTOS_RENDUS"] = "Photos et rendus", ["DEVIS_FACTURES"] = "Devis et factures", ["PRIX_COUTS"] = "Prix et coûts",
        ["MACHINES_MATERIAUX"] = "Machines et matériaux", ["CONCEPT_REFERENCES"] = "Concept et références",
        ["TESTS_PROTOTYPES"] = "Tests et prototypes", ["COMPTABILITE"] = "Comptabilité", ["CAO_MASTER"] = "CAO maître",
        ["CAO"] = "CAO", ["STL"] = "STL", ["STEP"] = "STEP"
    };

    private static readonly HashSet<string> Acronyms = ["3d", "cao", "stl", "step", "3mf", "pdf", "dao"];

    /// <summary>« 06_PHOTOS_RENDUS » reads « Photos et rendus »; a folder without the numbered prefix keeps its name.</summary>
    internal static string ReadableFolder(string name)
    {
        var match = Regex.Match(name, @"^\d{2}_([A-Z0-9_]+)$");
        if (!match.Success) return name;
        var words = match.Groups[1].Value;
        if (FolderNames.TryGetValue(words, out var known)) return known;
        var text = string.Join(' ', FrenchAccents.Restore(words.Replace('_', ' ').ToLowerInvariant()).Split(' ')
            .Select(word => Acronyms.Contains(word) ? word.ToUpperInvariant() : word));
        return char.ToUpper(text[0], French) + text[1..];
    }

    private static string FileGlyph(string name) => IsImage(name) ? Glyph.Image : Glyph.File;

    private static Control EntryIcon(string glyph)
    {
        var icon = Glyph.Icon(glyph, 20, Pal.Muted);
        icon.HorizontalAlignment = HorizontalAlignment.Center;
        icon.VerticalAlignment = VerticalAlignment.Center;
        return new Border { Width = 40, Height = 40, CornerRadius = new CornerRadius(12), Background = Pal.Neutral, VerticalAlignment = VerticalAlignment.Center, Child = icon };
    }
}
