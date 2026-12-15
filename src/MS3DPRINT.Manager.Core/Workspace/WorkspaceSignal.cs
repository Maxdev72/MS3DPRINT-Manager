namespace MS3DPRINT.Manager.Core.Workspace;

/// <summary>
/// A client, project or task sheet was written by this process. The other windows of the PC use it to reload what they
/// show; raised on the writer's thread, right after the file is in place.
/// </summary>
public static class WorkspaceSignal
{
    public static event Action? Changed;

    internal static void Raise() => Changed?.Invoke();
}
