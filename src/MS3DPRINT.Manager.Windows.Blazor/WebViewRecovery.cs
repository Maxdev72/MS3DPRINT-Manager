namespace MS3DPRINT.Manager.Windows;

/// <summary>What to do when a WebView2 process stops, typically after the PC wakes up: the window stays, the page comes back.</summary>
public static class WebViewRecovery
{
    public enum RecoveryAction { None, Reload, Recreate }

    // GPU and helper processes restart by themselves; a lost page renderer needs a reload; a lost browser needs a new view.
    public static RecoveryAction Decide(int kind) => kind switch
    {
        0 => RecoveryAction.Recreate,
        1 or 2 or 3 => RecoveryAction.Reload,
        _ => RecoveryAction.None
    };
}
