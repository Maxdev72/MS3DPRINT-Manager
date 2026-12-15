using System.Security.Cryptography;
using MS3DPRINT.Manager.Services;

namespace MS3DPRINT.Manager.Desktop.Dashboard;

public sealed class QuoteProjectConversion
{
    public string CreateProject(string root, QuoteInbox.Quote quote, string projectName, string? clientPath)
    {
        if (!QuoteInbox.HasProjectStage(quote.Status)) throw new InvalidOperationException("La demande doit être à chiffrer, en attente du devis ou gagnée.");
        var catalog = new WorkspaceClientReader();
        var clients = catalog.Load(root);
        var projects = new WorkspaceProjectReader();
        var suffix = $" [{quote.Ref}]";
        string name = projectName.Trim();
        if (name.Length == 0) throw new ArgumentException("Indiquez le nom du projet.", nameof(projectName));
        var existing = projects.Load(root).SingleOrDefault(x => x.ProjectName.EndsWith(suffix, StringComparison.Ordinal));
        if (existing is not null) return existing.ProjectPath;

        var client = clients.FirstOrDefault(x => x.ClientPath == clientPath);
        if (!string.IsNullOrEmpty(clientPath) && client is null)
            throw new InvalidOperationException("Le client sélectionné est introuvable.");
        if (client is null)
        {
            var names = quote.FullName.Split(' ', 2, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            if (names.Length == 0) throw new InvalidOperationException("Le nom du client est manquant.");
            var profile = new WorkspaceClientCreator().CreateIndividual(root, names[0], names.Length > 1 ? names[1] : "",
                email: quote.Email, mobile: quote.Phone);
            client = catalog.Load(root).Single(x => x.Profile?.Id == profile.Id);
        }

        var reference = new WorkspaceProjectCreator().CreateTracked(root, client, DateTime.Today.Year, name + suffix);
        return projects.Load(root).Single(x => x.FolderName == reference.FolderName && x.ClientPath == client.ClientPath).ProjectPath;
    }

    public static void MoveFiles(string folder, string projectFolder, string reference)
    {
        if (!Directory.Exists(folder)) return;
        var files = Path.Combine(projectFolder, "Demande " + reference);
        Directory.CreateDirectory(files);
        foreach (var file in Directory.EnumerateFiles(folder).Where(path => !path.EndsWith(".part", StringComparison.OrdinalIgnoreCase)))
        {
            var target = Path.Combine(files, Path.GetFileName(file));
            if (!File.Exists(target))
            {
                File.Move(file, target);
                continue;
            }

            // A retry can see a file already moved by the first attempt.
            using (var source = File.OpenRead(file))
            using (var destination = File.OpenRead(target))
                if (!SHA256.HashData(source).SequenceEqual(SHA256.HashData(destination)))
                    throw new IOException($"Un autre fichier porte le nom {Path.GetFileName(file)} dans le projet.");
            File.Delete(file);
        }
    }
}
