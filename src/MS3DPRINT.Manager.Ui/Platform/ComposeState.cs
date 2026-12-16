using MS3DPRINT.Manager.Services;

namespace MS3DPRINT.Manager.Ui.Platform;

/// <summary>
/// The new message being written (ComposeWindow): kept by the window, not by a page, so going to Projets or Devis
/// and back loses nothing. One per window (scoped).
/// </summary>
public sealed class ComposeState
{
    public bool Open { get; private set; }
    /// <summary>"" normal, "min" folded down to its title bar, "max" over the whole page.</summary>
    public string Size { get; set; } = "";
    public string From { get; set; } = "";
    public string To { get; set; } = "";
    public string Cc { get; set; } = "";
    public string Subject { get; set; } = "";
    public string Body { get; set; } = "";
    public List<string> Files { get; } = [];
    /// <summary>The draft on the server this message replaces when saved or sent.</summary>
    public string? Draft { get; set; }
    /// <summary>The message answered (a reply draft taken up).</summary>
    public (string Id, string[] References)? Parent { get; set; }
    /// <summary>When the message was last kept in Brouillons, for « Brouillon enregistré à… ».</summary>
    public DateTimeOffset? SavedAt { get; set; }
    /// <summary>Asks the window to put the caret in the message after its next render.</summary>
    public bool Focus { get; set; }
    public event Action? Changed;

    public bool HasText => MailCenter.PlainText(Body).Trim().Length > 0;

    /// <summary>True when no message is begun, or when the user agrees to replace it (Annuler has the focus).</summary>
    /// <param name="by">What replaces it, e.g. « le transfert ».</param>
    public async Task<bool> MayReplace(Dialogs dialogs, string by) => !HasText
        || await dialogs.Ask(new("Remplacer le message en cours ?", $"Le nouveau message commencé sera remplacé par {by}.", "Remplacer", Destructive: true));

    /// <summary>A new message, emptied unless one is already begun.</summary>
    public void Start(string from, string to = "")
    {
        if (!HasText) Fill(from, to, "", "", "", null, null);
        else if (From.Length == 0) From = from;
        Show();
    }

    /// <summary>Everything replaced (a forward, a draft taken up, a message prepared by another page).</summary>
    public void Fill(string from, string to, string cc, string subject, string body, string? draft, (string Id, string[] References)? parent)
    {
        (From, To, Cc, Subject, Body, Draft, Parent, SavedAt) = (from, to, cc, subject, body, draft, parent, null);
        Files.Clear();
    }

    /// <summary>The size it opens at: "max" or "", the last one chosen (UiPreferences.ComposeLarge, set by ComposeWindow).</summary>
    public string Opening { get; set; } = "max";

    /// <summary>Written in the Email page's reading column rather than floating (UiPreferences.ComposeDocked).</summary>
    public bool Docked { get; set; } = true;
    /// <summary>True while the Email page is shown in this window, offering its reading column.</summary>
    public bool DockHost { get; set; }
    /// <summary>Written in a window of its own (fenetre/ecrire, a second screen); this window shows nothing meanwhile.</summary>
    public bool Detached { get; set; }
    /// <summary>The message being detached, taken up by the fenetre/ecrire page of the new window (one at a time).</summary>
    public static ComposeState? Detaching { get; set; }
    /// <summary>The automatic save waiting, shared by every view of this message so only one draft is written.</summary>
    public CancellationTokenSource? Pending { get; set; }

    public void Show() { (Open, Size, Focus) = (true, Opening, true); Notify(); }
    public void Minimize() { if (Open) { Size = "min"; Notify(); } }
    /// <summary>Closing keeps what is written (Écrire brings it back); an empty message is simply forgotten.</summary>
    public void Close() { Open = false; Notify(); }
    /// <summary>After sending: nothing left.</summary>
    public void Clear() { Fill(From, "", "", "", "", null, null); Open = false; Notify(); }

    public void Notify() => Changed?.Invoke();
}
