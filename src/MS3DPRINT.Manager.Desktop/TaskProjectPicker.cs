using System.Globalization;
using System.Text;
using MS3DPRINT.Manager.Core.Projects;
using MS3DPRINT.Manager.Core.Tasks;

namespace MS3DPRINT.Manager.Desktop;

/// <summary>
/// Which projects the task project picker offers: every active project (plus the current one even if finished), the ones with
/// recent task activity first, then by name. Typed text keeps the matches on reference, name or client, accents ignored,
/// references then names that start with it first.
/// </summary>
public static class TaskProjectPicker
{
    public static IReadOnlyList<ProjectSummary> Rank(IEnumerable<ProjectSummary> projects, IEnumerable<WorkTask> tasks, string? query, Guid? keep = null)
    {
        var activity = tasks.Where(t => !t.IsDeleted && t.ProjectId is not null).GroupBy(t => t.ProjectId!.Value).ToDictionary(g => g.Key, g => g.Max(t => t.UpdatedAt));
        var needle = Fold(query?.Trim() ?? "");
        return projects.Where(p => p.Profile is { } profile && (profile.Id == keep || !p.IsArchived && profile.Status != ProjectStatus.Completed)
                && (needle.Length == 0 || Fold($"{p.Reference} {p.Title()} {p.ClientTitle()}").Contains(needle)))
            .OrderByDescending(p => needle.Length > 0 && Fold(p.Reference).StartsWith(needle, StringComparison.Ordinal))
            .ThenByDescending(p => needle.Length > 0 && Fold(p.Title()).StartsWith(needle, StringComparison.Ordinal))
            .ThenByDescending(p => activity.TryGetValue(p.Profile!.Id, out var at) ? at : DateTimeOffset.MinValue)
            .ThenBy(p => p.Title(), StringComparer.CurrentCultureIgnoreCase).ToArray();
    }

    /// <summary>Lower case without accents: « Pièce » and « piece » match.</summary>
    public static string Fold(string value) => new string(value.Normalize(NormalizationForm.FormD)
        .Where(c => CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark).ToArray()).ToLowerInvariant();
}
