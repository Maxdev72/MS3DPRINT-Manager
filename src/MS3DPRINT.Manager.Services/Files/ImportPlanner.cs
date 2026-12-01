using MS3DPRINT.Manager.Core.Collections;
using MS3DPRINT.Manager.Core.Files;
using MS3DPRINT.Manager.Core.Naming;
using MS3DPRINT.Manager.Core.Projects;
using MS3DPRINT.Manager.Core.Templates;
using MS3DPRINT.Manager.Core.Workspace;

namespace MS3DPRINT.Manager.Desktop.Files;

/// <summary>One file to import: where it comes from, its name once imported and the folder that receives it.</summary>
public sealed record ImportItem(string Source, string FileName, string Directory);

/// <summary>A folder offered as destination (« 04_IMPRESSION_3D / 02_3MF »).</summary>
public sealed record ImportFolder(string Label, string Path);

/// <summary>What the import form proposes; <see cref="Reference"/> is the one used in the proposed names, if any.</summary>
public sealed record ImportPlan(IReadOnlyList<ImportItem> Items, IReadOnlyList<ImportFolder>? Folders, string? Reference);

/// <summary>
/// Proposals of an import, as MainWindow.ImportBatch/ProjectFiles/Imports: at the root of a project each file gets a folder by its
/// type and a name « file__REFERENCE »; in a collection the name uses the collection; elsewhere the original name is kept.
/// </summary>
public static class ImportPlanner
{
    public static ImportPlan Prepare(string root, string directory, IReadOnlyList<string> sources, ProjectSummary? project)
    {
        var category = Path.GetRelativePath(root, directory).Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)[0];
        var reference = project?.Reference ?? (category is "02_MODELES_3D" or "03_PRODUITS_MS3DPRINT" or "06_FOURNISSEURS"
            ? CollectionReference(root, directory, category) : null);
        var atRoot = project is not null && string.Equals(Path.TrimEndingDirectorySeparator(Path.GetFullPath(directory)),
            Path.TrimEndingDirectorySeparator(Path.GetFullPath(project.ProjectPath)), StringComparison.OrdinalIgnoreCase);
        var folders = atRoot ? Folders(project!.ProjectPath) : null;
        var template = atRoot ? new ProjectTemplateStore(new WorkspaceMetadataPaths(root)).Load() : null;
        var items = sources.Select(source =>
        {
            var name = Path.GetFileName(source);
            var target = directory;
            if (atRoot)
            {
                try { target = Path.Combine(project!.ProjectPath, ProjectFileClassifier.Suggest(name, project.FolderName, template!).RelativeDirectory); }
                catch (ArgumentException) { }
            }
            return new ImportItem(source, reference is null ? name : ProjectFileClassifier.SuggestImportName(name, reference), target);
        }).ToArray();
        return new ImportPlan(items, folders, reference);
    }

    /// <summary>Project sub-folders (two levels) that can receive an imported file.</summary>
    public static IReadOnlyList<ImportFolder> Folders(string projectPath)
    {
        var folders = new List<ImportFolder>();
        foreach (var first in Directory.EnumerateDirectories(projectPath).OrderBy(path => path, StringComparer.OrdinalIgnoreCase))
        {
            if (Path.GetFileName(first).StartsWith('.')) continue;
            folders.Add(new ImportFolder(Path.GetFileName(first), first));
            foreach (var second in Directory.EnumerateDirectories(first).OrderBy(path => path, StringComparer.OrdinalIgnoreCase))
                folders.Add(new ImportFolder(Path.GetFileName(first) + " / " + Path.GetFileName(second), second));
        }
        return folders;
    }

    private static string? CollectionReference(string root, string directory, string category)
    {
        var collection = new CollectionCatalog().Load(root, category)
            .Where(item => WorkspaceEntityPaths.IsInside(item.Path, directory))
            .OrderByDescending(item => item.Path.Length).FirstOrDefault();
        if (collection is null) return null;
        var reference = NameNormalizer.Normalize(collection.Name);
        return reference.Length == 0 ? null : reference;
    }

    /// <summary>The message for a file name that cannot be used, or null (ImportBatchWindow).</summary>
    public static string? NameProblem(string name) =>
        name.Length == 0 || name is "." or ".." || name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 || name.EndsWith('.') || name.EndsWith(' ')
            ? "Choisissez un nom de fichier valide, sans caractère interdit ni point final." : null;
}
