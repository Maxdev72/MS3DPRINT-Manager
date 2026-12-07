using System.Text.Json;
using MS3DPRINT.Manager.Core.Mobile;
using MS3DPRINT.Manager.Core.Tasks;
using MS3DPRINT.Manager.Core.Workspace;
using MS3DPRINT.Manager.Desktop;

if (args.Length != 2 || args[0] is not ("init" or "process" or "pc-edit"))
    throw new ArgumentException("Usage: MobileTaskBridgeSmoke init|process|pc-edit DOSSIER_FICTIF");
var root = Path.GetFullPath(args[1]);
var marker = Path.Combine(root, ".mobile-task-smoke");
var taskId = Guid.Parse("11111111-2222-3333-4444-555555555555");
var store = new TaskStore(new WorkspaceMetadataPaths(root));
if (args[0] == "init")
{
    if (Directory.Exists(root) && Directory.EnumerateFileSystemEntries(root).Any())
        throw new IOException("L’initialisation du test exige un dossier vide.");
    Directory.CreateDirectory(root);
    File.WriteAllText(marker, "atelier fictif pour test mobile");
    MobileTaskWorkspace.GetOrCreate(root);
    store.Create(WorkTask.New("Tache PC test", 0) with { Id = taskId, Notes = "Note initiale" });
}
else if (!File.Exists(marker) || File.ReadAllText(marker) != "atelier fictif pour test mobile")
    throw new IOException("Cet outil ne traite que les ateliers fictifs qu’il a créés.");

IReadOnlyList<MobileTaskReceipt> receipts = [];
if (args[0] == "pc-edit")
{
    var task = store.Find(taskId) ?? throw new IOException("Tâche fictive introuvable.");
    store.Update(task with { Notes = "Note PC concurrente" });
}
else if (args[0] == "process")
{
    var processor = new MobileTaskProcessor(root);
    receipts = processor.Process();
    if (processor.Errors.Count > 0) throw new IOException(string.Join("\n", processor.Errors));
}
var snapshot = MobileSnapshotPublisher.Build(root, DateTimeOffset.Now) with
{ WorkspaceId = MobileTaskWorkspace.GetOrCreate(root), TaskChangesVersion = 1 };
PcSnapshotFile.Write(root, snapshot);
Console.WriteLine(JsonSerializer.Serialize(new { Receipts = receipts, Tasks = store.LoadActive(), Snapshot = Path.Combine(MobileInbox.FolderFor(root), PcSnapshot.FileName) }));
