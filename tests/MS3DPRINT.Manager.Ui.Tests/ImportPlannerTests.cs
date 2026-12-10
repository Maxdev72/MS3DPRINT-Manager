using MS3DPRINT.Manager.Core.Projects;
using MS3DPRINT.Manager.Core.Templates;
using MS3DPRINT.Manager.Desktop.Files;

namespace MS3DPRINT.Manager.Ui.Tests;

/// <summary>Where an import proposes each file: by family at the root or in a family folder, as dropped elsewhere.</summary>
public sealed class ImportPlannerTests : IDisposable
{
    private readonly string root = Path.Combine(Path.GetTempPath(), "manager-import-" + Guid.NewGuid());
    private string Project => Path.Combine(root, "01_CLIENTS", "DUPONT", "DUP-2026-001_SUPPORT");
    private ProjectSummary Summary => new("DUPONT", Path.GetDirectoryName(Project)!, Project, "DUP-2026-001", "DUP-2026-001_SUPPORT", null);

    public ImportPlannerTests() { foreach (var folder in FolderTemplates.Project) Directory.CreateDirectory(Path.Combine(Project, folder)); }
    public void Dispose() { if (Directory.Exists(root)) Directory.Delete(root, true); }

    private string Folder(string path) => Path.Combine(Project, path.Replace('/', Path.DirectorySeparatorChar));
    private static readonly string[] Sources = [@"C:\in\tete.obj", @"C:\in\carter.step", @"C:\in\socle.f3d", @"C:\in\photo.jpg"];

    [Fact]
    public void AtTheRootEachFileGoesToItsFamilyWithTheReference()
    {
        var plan = ImportPlanner.Prepare(root, Project, Sources, Summary);
        Assert.Equal([Folder("03_CAO_3D/03_STL"), Folder("03_CAO_3D/02_STEP"), Folder("03_CAO_3D/01_MASTER"), Folder("02_FICHIERS_CLIENT")],
            plan.Items.Select(i => i.Directory));
        Assert.Equal("tete__DUP-2026-001.obj", plan.Items[0].FileName);
        Assert.Null(plan.Here);
        Assert.NotNull(plan.Folders);
    }

    [Fact]
    public void InAFamilyFolderTheOthersAreSortedAndCanAllStayThere()
    {
        var stl = Folder("03_CAO_3D/03_STL");
        var plan = ImportPlanner.Prepare(root, stl, Sources, Summary);
        Assert.Equal(Folder("03_CAO_3D/02_STEP"), plan.Items[1].Directory);
        Assert.Equal(stl, plan.Here);
    }

    [Fact]
    public void TheClientsFolderKeepsWhatIsDroppedThere()
    {
        var client = Folder("02_FICHIERS_CLIENT");
        var plan = ImportPlanner.Prepare(root, client, Sources, Summary);
        Assert.All(plan.Items, item => Assert.Equal(client, item.Directory));
        Assert.Null(plan.Here);
    }
}

/// <summary>The import form: files grouped by family, a group or a selection sent elsewhere at once.</summary>
public sealed class ImportFormTests : BunitContext
{
    private static readonly IReadOnlyList<ImportFolder> Folders = [new("03_CAO_3D / 03_STL", @"C:\p\stl"), new("03_CAO_3D / 02_STEP", @"C:\p\step"), new("05_PRODUCTION", @"C:\p\prod")];

    [Fact]
    public void GroupsAndSelectionMoveAndRenameSeveralFilesAtOnce()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        IReadOnlyList<ImportItem>? chosen = null;
        var plan = new ImportPlan([
            new(@"C:\in\tete.obj", "tete__R.obj", @"C:\p\stl"), new(@"C:\in\torse.stl", "torse__R.stl", @"C:\p\stl"),
            new(@"C:\in\carter.step", "carter__R.step", @"C:\p\step")], Folders, "R");
        var form = Render<Components.Files.ImportForms>(p => p.Add(x => x.Plan, plan)
            .Add(x => x.OnNames, (IReadOnlyList<ImportItem>? items) => chosen = items));

        Assert.Equal(2, form.FindAll(".import-group").Count);
        Assert.Contains("Maillages", form.FindAll(".import-group")[0].TextContent);
        // The whole group of meshes to production.
        form.FindAll(".import-group select")[0].Change(@"C:\p\prod");
        // The STEP selected alone and given back its original name.
        form.FindAll(".import-row input[type=checkbox]")[2].Change(true);
        form.FindAll("button").Single(b => b.TextContent == "Nom d’origine").Click();
        form.FindAll("button").Single(b => b.TextContent.StartsWith("Importer les")).Click();

        Assert.NotNull(chosen);
        Assert.Equal([@"C:\p\prod", @"C:\p\prod", @"C:\p\step"], chosen!.Select(i => i.Directory));
        Assert.Equal(["tete__R.obj", "torse__R.stl", "carter.step"], chosen.Select(i => i.FileName));
    }
}
