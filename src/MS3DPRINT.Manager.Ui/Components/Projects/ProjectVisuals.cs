using MS3DPRINT.Manager.Core.Projects;

namespace MS3DPRINT.Manager.Ui.Components.Projects;

/// <summary>Words and colours of statuses and priorities, as ProjectPriorityVisual and CreateStatusBadge.</summary>
public static class ProjectVisuals
{
    public static readonly ProjectPriority[] Priorities = [ProjectPriority.High, ProjectPriority.Medium, ProjectPriority.Low, ProjectPriority.None];

    public static string PriorityText(ProjectPriority value) => value switch
    {
        ProjectPriority.High => "Haute priorité", ProjectPriority.Medium => "Priorité moyenne",
        ProjectPriority.Low => "Basse priorité", _ => "Aucune priorité"
    };

    public static string PriorityClass(ProjectPriority value) => value switch
    {
        ProjectPriority.High => "danger", ProjectPriority.Medium => "warn", ProjectPriority.Low => "accent", _ => "faint"
    };

    public static (string Text, string Class) Status(string statusLabel) => statusLabel switch
    {
        "EN_COURS" => ("En cours", "info"), "TERMINE" => ("Terminé", "ok"), _ => ("À faire", "")
    };

    public static string StatusName(ProjectStatus status) => status switch { ProjectStatus.InProgress => "En cours", ProjectStatus.Completed => "Terminé", _ => "À faire" };

    /// <summary>What each status means; Terminé also archives the folder, which would otherwise be a surprise.</summary>
    public static readonly (ProjectStatus Status, string Label, string Detail)[] Statuses =
        [(ProjectStatus.Quote, "À faire", "devis, préparation"), (ProjectStatus.InProgress, "En cours", "fabrication, livraison"), (ProjectStatus.Completed, "Terminé", "archive le dossier du projet")];

    /// <summary>The project sheet by its id (it survives a rename, a move, the archives); by its folder when it has no sheet yet.</summary>
    public static string SheetUrl(ProjectSummary project) =>
        "projets?fiche=" + (project.Profile is { } profile ? profile.Id.ToString() : Uri.EscapeDataString(project.ProjectPath));

    public static ProjectStatus StatusOf(ProjectSummary project) => project.StatusLabel switch
    {
        "TERMINE" => ProjectStatus.Completed, "EN_COURS" => ProjectStatus.InProgress, _ => ProjectStatus.Quote
    };
}
