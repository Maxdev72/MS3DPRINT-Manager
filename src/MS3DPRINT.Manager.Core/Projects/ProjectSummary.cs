namespace MS3DPRINT.Manager.Core.Projects;

public sealed record ProjectSummary(string ClientFolderName, string ClientPath, string ProjectPath, string Reference, string FolderName, ProjectProfile? Profile)
{
    public const string ArchiveFolderName = "99_ARCHIVES";

    /// <summary>True when the project folder sits in the 99_ARCHIVES folder of its client.</summary>
    public bool IsArchived => string.Equals(Path.GetFileName(Path.GetDirectoryName(ProjectPath)), ArchiveFolderName, StringComparison.OrdinalIgnoreCase);
    public bool IsProfileMissing => Profile is null;
    public ProjectStatus? Status => Profile?.Status;
    public ProjectPriority Priority => Profile is { } profile && Enum.IsDefined(profile.Priority) ? profile.Priority : ProjectPriority.None;

    /// <summary>Three states only: A_FAIRE (also a project whose sheet is still missing), EN_COURS and TERMINE.</summary>
    public string StatusLabel => Status switch
    {
        ProjectStatus.InProgress => "EN_COURS",
        ProjectStatus.Completed => "TERMINE",
        _ => "A_FAIRE"
    };

    /// <summary>
    /// Whether the project shows under a filter of the Projets list, which the home page counts with too: "" (active, not
    /// finished), "DONE" (finished or archived: « Terminé » moves the folder to the archives), "ARCHIVES", "TODO" (no sheet
    /// yet) or a status label. An archived project only shows under « Terminés » and « Archivés ».
    /// </summary>
    public bool Matches(string filter) => filter switch
    {
        "DONE" => IsArchived || StatusLabel == "TERMINE",
        "ARCHIVES" => IsArchived,
        _ when IsArchived => false,
        "" => StatusLabel != "TERMINE",
        "TODO" => Profile is null,
        var label => StatusLabel == label
    };

    /// <summary>Where the project stands, from its status: nothing done, half way, finished.</summary>
    public int ProgressPercent => Status switch
    {
        ProjectStatus.InProgress => 50,
        ProjectStatus.Completed => 100,
        _ => 0
    };

    public string ProjectName => Profile?.ProjectName ?? (FolderName.StartsWith(Reference + "_", StringComparison.Ordinal) ? FolderName[(Reference.Length + 1)..] : FolderName);
}
