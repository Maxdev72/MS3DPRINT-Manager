using MS3DPRINT.Manager.Core.Files;
using MS3DPRINT.Manager.Core.Templates;

namespace MS3DPRINT.Manager.Core.Tests.Files;

/// <summary>Families of files and the files of a project that are not in their family's folder.</summary>
public sealed class MisplacedFileTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "ms3d-misplaced-" + Guid.NewGuid().ToString("N"));
    private const string ProjectName = "DUP-2026-001_Support";
    private string Project => Path.Combine(_root, ProjectName);
    private static readonly DateTimeOffset Later = DateTimeOffset.UtcNow.AddMinutes(5);

    public MisplacedFileTests()
    {
        foreach (var folder in FolderTemplates.Project) Directory.CreateDirectory(Path.Combine(Project, folder));
    }
    public void Dispose() { if (Directory.Exists(_root)) Directory.Delete(_root, true); }

    private string Put(string folder, string name) { var path = Path.Combine(Project, folder, name); File.WriteAllText(path, "x"); return path; }

    [Theory]
    [InlineData("piece.obj", ProjectFileCategory.Stl)]
    [InlineData("piece.PLY", ProjectFileCategory.Stl)]
    [InlineData("piece.igs", ProjectFileCategory.Step)]
    [InlineData("piece.f3d", ProjectFileCategory.Master)]
    [InlineData("piece.blend", ProjectFileCategory.Master)]
    [InlineData("devis.xlsx", ProjectFileCategory.Documents)]
    [InlineData("photo.jpg", ProjectFileCategory.ClientFiles)]
    [InlineData("piece.gcode", ProjectFileCategory.ClientFiles)]
    public void EachFormatBelongsToItsFamily(string name, ProjectFileCategory family) => Assert.Equal(family, ProjectFileClassifier.CategoryOf(name));

    [Fact]
    public void TheMasterFolderReceivesTheSourceCad() =>
        Assert.Equal(Path.Combine("03_CAO_3D", "01_MASTER"), ProjectTemplate.Default.DirectoryFor(ProjectFileCategory.Master));

    [Fact]
    public void LooseOrMisfiledFilesAreProposedButNotThoseInTheirPlaceOrPutByHand()
    {
        var stl = Path.Combine("03_CAO_3D", "03_STL");
        Put("", "tete.obj");                                    // at the root: to the meshes
        Put("", "photo.jpg");                                   // at the root, unknown family: to the client's files
        Put(stl, "jambes__DUP-2026-001.obj");                   // a mesh among the meshes: in its place
        Put(stl, "carter.step");                                // a STEP among the meshes: to the STEP folder
        Put(stl, "notes.txt");                                  // an unknown file in a family folder: left where it was put
        Put("02_FICHIERS_CLIENT", "original.step");             // the client's originals are never touched
        Put("05_PRODUCTION", "essai.stl");                      // a folder without family: left as is

        var proposals = ExternalFileClassifier.ScanMisplaced(Project, ProjectName, ProjectTemplate.Default, Later);

        Assert.Equal(["carter.step", "photo.jpg", "tete.obj"], proposals.Select(p => Path.GetFileName(p.FilePath)).Order());
        var head = proposals.Single(p => p.FilePath.EndsWith("tete.obj"));
        Assert.Equal(stl, head.Destination.RelativeDirectory);
        Assert.Equal("tete__DUP-2026-001.obj", head.Destination.FileName);
        Assert.Equal("Fichier OBJ posé à la racine du projet.", head.Reason);
        var step = proposals.Single(p => p.FilePath.EndsWith("carter.step"));
        Assert.Equal(Path.Combine("03_CAO_3D", "02_STEP"), step.Destination.RelativeDirectory);
        Assert.Equal("Fichier STEP rangé dans 03_CAO_3D/03_STL.", step.Reason);
        Assert.Equal("02_FICHIERS_CLIENT", proposals.Single(p => p.FilePath.EndsWith("photo.jpg")).Destination.RelativeDirectory);
    }
}
