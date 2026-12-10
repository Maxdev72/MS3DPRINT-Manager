using MS3DPRINT.Manager.Core.Projects;
using MS3DPRINT.Manager.Core.Templates;

namespace MS3DPRINT.Manager.Core.Files;

public static partial class ProjectFileClassifier
{
    public static ProjectFileDestination Suggest(string sourceFileName, string projectFolderName, ProjectTemplate? template = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sourceFileName);
        ArgumentException.ThrowIfNullOrWhiteSpace(projectFolderName);

        var fileName = Path.GetFileName(sourceFileName);
        var stem = Path.GetFileNameWithoutExtension(fileName);
        if (stem.Length == 0) throw new ArgumentException("Le fichier source doit avoir un nom valide.", nameof(sourceFileName));

        if (!ProjectReferenceFormat.TryParseFolderName(projectFolderName, out var reference))
        {
            throw new ArgumentException("La référence projet est invalide.", nameof(projectFolderName));
        }

        var extension = Path.GetExtension(fileName);
        var category = CategoryFor(extension);
        return new ProjectFileDestination(category, (template ?? ProjectTemplate.Default).DirectoryFor(category), stem + "__" + reference + extension);
    }

    /// <summary>
    /// Name proposed when importing a file into a project: "&lt;name&gt;__&lt;project reference&gt;.&lt;ext&gt;".
    /// A name that already carries the reference is returned unchanged.
    /// </summary>
    public static string SuggestImportName(string sourceFileName, string projectReference)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sourceFileName);
        ArgumentException.ThrowIfNullOrWhiteSpace(projectReference);
        var fileName = Path.GetFileName(sourceFileName);
        var stem = Path.GetFileNameWithoutExtension(fileName);
        if (stem.Length == 0) throw new ArgumentException("Le fichier source doit avoir un nom valide.", nameof(sourceFileName));
        var suffix = "__" + projectReference.Trim();
        return stem.EndsWith(suffix, StringComparison.OrdinalIgnoreCase) ? fileName : stem + suffix + Path.GetExtension(fileName);
    }

    /// <summary>The family of a file by its extension; what is not recognised goes with the client's files.</summary>
    public static ProjectFileCategory CategoryOf(string path) => CategoryFor(Path.GetExtension(path));

    private static ProjectFileCategory CategoryFor(string extension) => extension.ToUpperInvariant() switch
    {
        ".PDF" or ".DOC" or ".DOCX" or ".XLS" or ".XLSX" or ".ODT" or ".ODS" => ProjectFileCategory.Documents,
        ".STEP" or ".STP" or ".IGES" or ".IGS" or ".X_T" or ".X_B" => ProjectFileCategory.Step,
        ".STL" or ".OBJ" or ".PLY" or ".AMF" => ProjectFileCategory.Stl,
        ".3MF" => ProjectFileCategory.ThreeMf,
        ".F3D" or ".F3Z" or ".SLDPRT" or ".SLDASM" or ".FCSTD" or ".BLEND" or ".SCAD" or ".3DM" or ".SKP" or ".ZTL"
            or ".IPT" or ".IAM" or ".CATPART" or ".CATPRODUCT" => ProjectFileCategory.Master,
        _ => ProjectFileCategory.ClientFiles
    };
}
