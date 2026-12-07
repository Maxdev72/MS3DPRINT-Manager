using System.Text.Json;
using MS3DPRINT.Manager.Core.Clients;
using MS3DPRINT.Manager.Core.Projects;
using MS3DPRINT.Manager.Core.Tasks;

namespace MS3DPRINT.Manager.Core.Workshop;

public static class WorkshopProjection
{
    public static WorkshopState Build(Guid workspaceId, IEnumerable<ClientProfile> clients, IEnumerable<ProjectProfile> projects,
        IEnumerable<WorkTask> tasks, IEnumerable<WorkshopChange> changes, IEnumerable<WorkshopReceipt> receipts, DateTimeOffset refreshedAt)
        => Build(workspaceId, clients, projects, tasks, changes, receipts, refreshedAt, out _);

    internal static WorkshopState Build(Guid workspaceId, IEnumerable<ClientProfile> clients, IEnumerable<ProjectProfile> projects,
        IEnumerable<WorkTask> tasks, IEnumerable<WorkshopChange> changes, IEnumerable<WorkshopReceipt> receipts, DateTimeOffset refreshedAt,
        out Dictionary<(WorkshopEntityKind, Guid), Guid> tips)
    {
        var clientMap = clients.ToDictionary(c => c.Id);
        var projectMap = projects.ToDictionary(p => p.Id);
        var taskMap = tasks.ToDictionary(t => t.Id);
        var all = changes.Where(c => c.WorkspaceId == workspaceId).ToDictionary(c => c.Id);
        var bound = receipts.Where(r => r.WorkspaceId == workspaceId && r.Version == 1 && all.TryGetValue(r.ChangeId, out var c)
            && StringComparer.OrdinalIgnoreCase.Equals(r.ChangeHash, WorkshopCodec.Hash(c))).ToDictionary(r => r.ChangeId);
        var issues = new Dictionary<Guid, WorkshopIssue>();
        tips = [];
        var creations = all.Values.Where(c => c.BaseHash is null && !bound.ContainsKey(c.Id)).ToList();
        var claims = new Dictionary<string, List<WorkshopChange>>(StringComparer.OrdinalIgnoreCase);
        foreach (var c in creations)
        {
            foreach (var key in CreationKeys(c))
            {
                if (!claims.TryGetValue(key, out var list)) claims[key] = list = [];
                list.Add(c);
            }
        }
        foreach (var list in claims.Values.Where(list => list.Select(c => c.EntityId).Distinct().Skip(1).Any()))
            foreach (var change in list) issues[change.Id] = new(change, "Deux créations utilisent le même code, la même référence ou le même dossier.");

        foreach (var group in all.Values.GroupBy(c => (c.Kind, c.EntityId)).OrderBy(g => g.Key.Kind).ThenBy(g => g.Key.EntityId))
        {
            var (kind, id) = group.Key;
            object? record = kind switch
            {
                WorkshopEntityKind.Client => clientMap.GetValueOrDefault(id),
                WorkshopEntityKind.Project => projectMap.GetValueOrDefault(id),
                _ => taskMap.GetValueOrDefault(id)
            };
            JsonElement? canonical = record is null ? null : WorkshopCodec.Value(record);
            var (value, tip) = Resolve(kind, canonical, group, all, bound, issues, next =>
                CheckRelations(kind, next, clientMap.Values, projectMap.Values));
            if (value is not { } v || tip is null) continue;
            tips[group.Key] = tip.Value;
            switch (kind)
            {
                case WorkshopEntityKind.Client: clientMap[id] = WorkshopCodec.ReadValue<ClientProfile>(v); break;
                case WorkshopEntityKind.Project: projectMap[id] = WorkshopCodec.ReadValue<ProjectProfile>(v); break;
                case WorkshopEntityKind.Task: taskMap[id] = WorkshopCodec.ReadValue<WorkTask>(v); break;
            }
        }
        return new(workspaceId, clientMap.Values.OrderBy(x => x.Id).ToArray(), projectMap.Values.OrderBy(x => x.Id).ToArray(),
            taskMap.Values.OrderBy(x => x.Id).ToArray(), issues.Values.OrderBy(i => i.Change.Id).ToArray(), refreshedAt);
    }

    private static (JsonElement?, Guid?) Resolve(WorkshopEntityKind kind, JsonElement? canonical, IEnumerable<WorkshopChange> group,
        Dictionary<Guid, WorkshopChange> all, Dictionary<Guid, WorkshopReceipt> bound, Dictionary<Guid, WorkshopIssue> issues,
        Action<JsonElement> checkRelations)
    {
        var nodes = group.OrderBy(c => c.Id).ToArray();
        var hashes = nodes.ToDictionary(c => c.Id, c => WorkshopCodec.ValueHash(kind, c.Value));
        var canonicalHash = canonical is { } v ? WorkshopCodec.ValueHash(kind, v) : null;
        var children = nodes.Where(c => c.ParentId.HasValue).ToLookup(c => c.ParentId!.Value);
        var acknowledged = new HashSet<Guid>();
        var missing = new HashSet<Guid>();
        var accessible = new HashSet<Guid>();
        var queue = new Queue<WorkshopChange>();
        foreach (var c in nodes)
        {
            if (bound.TryGetValue(c.Id, out var receipt))
            {
                if (receipt.Status == "Applied") acknowledged.Add(c.Id);
                else issues[c.Id] = new(c, receipt.Message.Length == 0 ? "Le PC a refusé la proposition." : receipt.Message);
            }
            if (c.ParentId is null) queue.Enqueue(c);
            else if (!all.TryGetValue(c.ParentId.Value, out var parent)) { missing.Add(c.Id); queue.Enqueue(c); }
            else if (parent.EntityId != c.EntityId || parent.Kind != kind)
            {
                issues[c.Id] = new(c, "Le parent appartient à une autre fiche.");
                queue.Enqueue(c);
            }
            else if (!StringComparer.OrdinalIgnoreCase.Equals(c.BaseHash, hashes[parent.Id]))
                issues[c.Id] = new(c, "Le contenu de départ ne correspond pas au parent.");
            else
            {
                try { WorkshopCodec.CheckImmutable(kind, parent.Value, c.Value); }
                catch (InvalidDataException ex) { issues[c.Id] = new(c, ex.Message); }
            }
        }
        while (queue.TryDequeue(out var c))
        {
            if (!accessible.Add(c.Id)) continue;
            foreach (var child in children[c.Id])
            {
                if (missing.Contains(c.Id)) missing.Add(child.Id);
                queue.Enqueue(child);
            }
        }
        foreach (var c in nodes.Where(c => !accessible.Contains(c.Id))) issues[c.Id] = new(c, "La chaîne de modifications est cyclique.");

        // A receipt on a descendant also proves all preceding changes have already been incorporated.
        void MarkAncestors(WorkshopChange node)
        {
            while (node.ParentId is { } id && hashes.ContainsKey(id) && !issues.ContainsKey(id) && acknowledged.Add(id)) node = all[id];
        }
        foreach (var id in acknowledged.ToArray()) MarkAncestors(all[id]);
        var open = nodes.Where(c => !acknowledged.Contains(c.Id) && !issues.ContainsKey(c.Id) && !missing.Contains(c.Id));
        foreach (var siblings in open.GroupBy(c => (c.ParentId, c.BaseHash?.ToUpperInvariant())).ToArray())
        {
            if (siblings.Select(c => hashes[c.Id]).Distinct().Skip(1).Any())
                foreach (var c in siblings) issues[c.Id] = new(c, "Modifications concurrentes de la même fiche.");
        }
        var blocked = new Queue<Guid>(nodes.Where(c => issues.ContainsKey(c.Id)).Select(c => c.Id));
        var visited = new HashSet<Guid>();
        while (blocked.TryDequeue(out var id))
        {
            if (!visited.Add(id)) continue;
            foreach (var child in children[id])
            {
                issues.TryAdd(child.Id, new(child, "Le changement parent est en conflit."));
                blocked.Enqueue(child.Id);
            }
        }
        var materialized = open.Where(c => hashes[c.Id] == canonicalHash).ToArray();
        foreach (var c in materialized)
        {
            acknowledged.Add(c.Id);
            MarkAncestors(c);
        }

        // Make a child eligible only after its parent. A pre-existing PC change can start at any current hash.
        var ready = new Dictionary<string, List<WorkshopChange>>(StringComparer.OrdinalIgnoreCase);
        void Offer(WorkshopChange c)
        {
            if (issues.ContainsKey(c.Id) || missing.Contains(c.Id) || acknowledged.Contains(c.Id)) return;
            var key = c.BaseHash ?? "";
            if (!ready.TryGetValue(key, out var list)) ready[key] = list = [];
            list.Add(c);
        }
        foreach (var c in nodes.Where(c => c.ParentId is null || acknowledged.Contains(c.ParentId.Value))) Offer(c);
        var current = canonical;
        var currentHash = canonicalHash ?? "";
        // A local edit may deliberately restore the PC's current content. Its successor must
        // remain attached to that edit, even though the same value also occurs in the base.
        Guid? tip = materialized.FirstOrDefault(c => !children[c.Id].Any(child => acknowledged.Contains(child.Id)))?.Id;
        while (ready.Remove(currentHash, out var candidates))
        {
            if (candidates.Select(c => hashes[c.Id]).Distinct().Skip(1).Any())
            {
                foreach (var c in candidates) issues[c.Id] = new(c, "Modifications concurrentes de la même fiche.");
                break;
            }
            var next = candidates[0];
            try
            {
                if (current is { } previous) WorkshopCodec.CheckImmutable(kind, previous, next.Value);
                checkRelations(next.Value);
            }
            catch (Exception ex) when (ex is InvalidDataException or InvalidOperationException)
            {
                foreach (var c in candidates) issues[c.Id] = new(c, ex.Message);
                break;
            }
            current = next.Value;
            currentHash = hashes[next.Id];
            tip = next.Id;
            foreach (var c in candidates)
            {
                acknowledged.Add(c.Id);
                foreach (var child in children[c.Id]) Offer(child);
            }
        }
        foreach (var c in nodes.Where(c => !acknowledged.Contains(c.Id) && !missing.Contains(c.Id)))
            issues.TryAdd(c.Id, new(c, "La fiche actuelle diffère du contenu de départ. La proposition est conservée."));
        return (current, tip);
    }

    internal static IEnumerable<string> CreationKeys(WorkshopChange c)
    {
        if (c.Kind == WorkshopEntityKind.Client)
        {
            var p = WorkshopCodec.ReadValue<ClientProfile>(c.Value);
            yield return "client:" + p.ClientCode;
            yield return "folder:" + p.FolderName;
            yield return "path:" + (p.RelativePath ?? p.FolderName).Replace('\\', '/');
        }
        if (c.Kind == WorkshopEntityKind.Project)
        {
            var p = WorkshopCodec.ReadValue<ProjectProfile>(c.Value);
            yield return "reference:" + p.Reference;
            yield return "project:" + p.ClientId + "/" + p.FolderName;
            if (p.RelativePath is { } path) yield return "path:" + path.Replace('\\', '/');
        }
    }

    internal static void CheckRelations(WorkshopEntityKind kind, JsonElement value, IEnumerable<ClientProfile> clients, IEnumerable<ProjectProfile> projects)
    {
        static bool Same(string? a, string? b) => a != null && b != null && string.Equals(a.Replace('\\', '/'), b.Replace('\\', '/'), StringComparison.OrdinalIgnoreCase);
        if (kind == WorkshopEntityKind.Client)
        {
            var p = WorkshopCodec.ReadValue<ClientProfile>(value);
            if (clients.Any(c => c.Id != p.Id && (Same(c.ClientCode, p.ClientCode) || Same(c.FolderName, p.FolderName) || Same(c.RelativePath, p.RelativePath))))
                throw new InvalidOperationException("Ce code ou dossier client est déjà utilisé.");
        }
        else if (kind == WorkshopEntityKind.Project)
        {
            var p = WorkshopCodec.ReadValue<ProjectProfile>(value);
            if (!clients.Any(c => c.Id == p.ClientId && Same(c.ClientCode, p.ClientCode)))
                throw new InvalidOperationException("Le client de ce projet est introuvable ou son code diffère.");
            if (projects.Any(x => x.Id != p.Id && (Same(x.Reference, p.Reference) || Same(x.RelativePath, p.RelativePath) || x.ClientId == p.ClientId && Same(x.FolderName, p.FolderName))))
                throw new InvalidOperationException("Cette référence ou ce dossier projet est déjà utilisé.");
        }
        else
        {
            var t = WorkshopCodec.ReadValue<WorkTask>(value);
            if (t.DeletedAt.HasValue) throw new InvalidOperationException("Une tâche supprimée ne peut pas être modifiée.");
            if (t.ClientId is { } client && !clients.Any(c => c.Id == client)) throw new InvalidOperationException("Le client de la tâche est introuvable.");
            if (t.ProjectId is { } project && !projects.Any(p => p.Id == project && (t.ClientId == null || p.ClientId == t.ClientId)))
                throw new InvalidOperationException("Le projet de la tâche est introuvable ou appartient à un autre client.");
        }
    }
}
