namespace MS3DPRINT.Manager.Core.Tests.Windows;

public sealed class WebViewRecoveryTests
{
    [Theory]
    [InlineData(0, MS3DPRINT.Manager.Windows.WebViewRecovery.RecoveryAction.Recreate)]
    [InlineData(1, MS3DPRINT.Manager.Windows.WebViewRecovery.RecoveryAction.Reload)]
    [InlineData(2, MS3DPRINT.Manager.Windows.WebViewRecovery.RecoveryAction.Reload)]
    [InlineData(3, MS3DPRINT.Manager.Windows.WebViewRecovery.RecoveryAction.Reload)]
    [InlineData(6, MS3DPRINT.Manager.Windows.WebViewRecovery.RecoveryAction.None)]
    public void Process_failures_reload_the_page_or_rebuild_the_view(int kind, MS3DPRINT.Manager.Windows.WebViewRecovery.RecoveryAction expected) =>
        Assert.Equal(expected, MS3DPRINT.Manager.Windows.WebViewRecovery.Decide(kind));
}
