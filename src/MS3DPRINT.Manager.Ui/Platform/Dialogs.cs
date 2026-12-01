namespace MS3DPRINT.Manager.Ui.Platform;

/// <summary>A question to the user. A destructive one gives the focus to Annuler and never confirms on Entrée.</summary>
public sealed record DialogRequest(string Heading, string? Description, string Confirm, bool Destructive = false)
{
    public string Cancel { get; init; } = "Annuler";
    /// <summary>Lines shown under the description (the files concerned…).</summary>
    public IReadOnlyList<string> Lines { get; init; } = [];
    public string? LinesHeading { get; init; }
}

/// <summary>
/// The dialogs of one window (scoped: each window has its own). Same wording as ConfirmTrashWindow,
/// ConfirmRemovalWindow and ConfirmUpdateWindow of the current version.
/// </summary>
public sealed class Dialogs
{
    private TaskCompletionSource<bool>? _answer;

    public DialogRequest? Current { get; private set; }
    /// <summary>True while a dialog waits: periodic questions (updates) then wait for the user to be free.</summary>
    public bool IsOpen => Current is not null;
    public event Action? Changed;

    public Task<bool> Ask(DialogRequest request)
    {
        // One question at a time: a new one answers the previous one with « Annuler ».
        _answer?.TrySetResult(false);
        _answer = new TaskCompletionSource<bool>();
        Current = request;
        Changed?.Invoke();
        return _answer.Task;
    }

    public void Answer(bool confirmed)
    {
        var answer = _answer;
        _answer = null;
        Current = null;
        Changed?.Invoke();
        answer?.TrySetResult(confirmed);
    }

    public Task<bool> ConfirmTrash(IReadOnlyList<string> paths) => Ask(new DialogRequest(
        $"Envoyer {paths.Count} fichier(s) à la corbeille ?",
        "Seuls les fichiers listés ci-dessous seront traités. Ils pourront être restaurés depuis la corbeille.",
        "Envoyer à la corbeille", Destructive: true)
    { LinesHeading = Path.GetDirectoryName(paths.FirstOrDefault()), Lines = [.. paths.Select(Path.GetFileName).OfType<string>()] });

    public Task<bool> ConfirmTrash(string label, string detail) => Ask(new DialogRequest(
        "Envoyer « " + label + " » à la corbeille ?", detail, "Envoyer à la corbeille", Destructive: true));

    public Task<bool> ConfirmRemoval(string label, string detail) => Ask(new DialogRequest(
        "Retirer « " + label + " » ?", detail, "Confirmer le retrait", Destructive: true));

    public Task<bool> ConfirmUpdate(string version) => Ask(new DialogRequest(
        $"Installer la version {version} ?",
        "La mise à jour est déjà téléchargée : le logiciel se ferme puis se relance en quelques secondes. Vos données et vos documents sont conservés. Avec « Plus tard », elle reste disponible dans la barre de gauche.",
        "Mettre à jour et redémarrer") { Cancel = "Plus tard" });
}
