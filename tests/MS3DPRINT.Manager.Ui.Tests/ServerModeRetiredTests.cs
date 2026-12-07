using MS3DPRINT.Manager.Ui.Platform;

namespace MS3DPRINT.Manager.Ui.Tests;

public sealed class ServerModeRetiredTests
{
    [Fact]
    public void A_saved_server_mode_goes_back_to_local_and_touches_nothing_else()
    {
        var dir = Directory.CreateTempSubdirectory("ms3d-mode").FullName;
        try
        {
            var mode = Path.Combine(dir, "workspace-mode.txt");
            var other = Path.Combine(dir, "offline-intent.json");
            File.WriteAllText(mode, "server");
            File.WriteAllText(other, "{}");

            using var workspace = new ServerWorkspace(new Notifications(), mode);

            Assert.False(workspace.IsServer);
            Assert.Equal("local", File.ReadAllText(mode));
            Assert.Equal("{}", File.ReadAllText(other));
            Assert.Contains("Mode serveur abandonné", File.ReadAllText(Environment.GetEnvironmentVariable("MS3DPRINT_ERROR_LOG")!));
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public void No_page_or_component_mentions_the_ms3dforge_server()
    {
        var ui = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "src", "MS3DPRINT.Manager.Ui"));
        var hits = Directory.EnumerateFiles(ui, "*.razor", SearchOption.AllDirectories)
            .Where(f => File.ReadAllText(f).Contains("ms3dforge", StringComparison.OrdinalIgnoreCase)).ToArray();
        Assert.Empty(hits);
    }
}
