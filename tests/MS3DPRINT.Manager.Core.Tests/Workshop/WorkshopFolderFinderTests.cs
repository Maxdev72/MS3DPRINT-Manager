namespace MS3DPRINT.Manager.Core.Tests.Workshop;

using MS3DPRINT.Manager.Core.Workshop;

public sealed class WorkshopFolderFinderTests
{
    private static Func<string, CancellationToken, Task<IReadOnlyList<WorkshopRemoteEntry>>> Tree(Dictionary<string, string[]> folders, bool listSelf = false) =>
        (path, _) => Task.FromResult<IReadOnlyList<WorkshopRemoteEntry>>(
            (listSelf && path.Length != 0 ? new[] { new WorkshopRemoteEntry(path + "/", true, -1, null) } : [])
            .Concat((folders.TryGetValue(path, out var children) ? children : [])
                .Select(child => new WorkshopRemoteEntry((path.Length == 0 ? "" : path + "/") + child, true, -1, null))).ToArray());

    [Fact]
    public async Task Finds_the_workshop_at_the_root_or_one_level_down_and_skips_hidden_folders()
    {
        var found = await WorkshopFolderFinder.FindAsync(Tree(new()
        {
            [""] = ["Photos", "Pro", ".cache"],
            ["Pro"] = ["MS3DPRINT", "Archives"],
            ["Pro/MS3DPRINT"] = ["01_CLIENTS", ".ms3dprint-manager"],
            [".cache"] = ["01_CLIENTS"],
        }));
        Assert.Equal(["Pro/MS3DPRINT"], found);
    }

    [Fact]
    public async Task Root_itself_counts_when_it_holds_the_workshop()
    {
        var found = await WorkshopFolderFinder.FindAsync(Tree(new() { [""] = ["01_CLIENTS", "02_MODELES"] }));
        Assert.Equal([""], found);
    }

    [Fact]
    public async Task A_folder_listed_in_its_own_results_is_ignored()
    {
        var found = await WorkshopFolderFinder.FindAsync(Tree(new()
        {
            [""] = ["Pro"],
            ["Pro"] = ["Archives"],
        }, listSelf: true));
        Assert.Empty(found);
    }
}
