namespace MS3DPRINT.Manager.Core.Mobile;

/// <summary>
/// The folder shared with the phone: task changes and the PC state. Former purchase/revenue files (achat-*, recette-*)
/// left there by the old companion are no longer read nor moved: accounting lives in Indy.
/// </summary>
public static class MobileExchange
{
    public const string FolderName = "Echanges mobile";
    public const string ProcessedFolderName = "Traites";
}

public static class MobileInbox
{
    public static string FolderFor(string workspaceRoot) => Path.Combine(Path.GetFullPath(workspaceRoot), MobileExchange.FolderName);
}
