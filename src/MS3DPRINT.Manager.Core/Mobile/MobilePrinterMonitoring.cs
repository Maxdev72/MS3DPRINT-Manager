using MS3DPRINT.Manager.Core.Printers;

namespace MS3DPRINT.Manager.Core.Mobile;

/// <summary>Public workshop data only: never includes a printer connection or network error text.</summary>
public sealed record SnapshotPrinterAlert(string Code, string Severity, string Message);

public sealed record SnapshotPrinter(Guid Id, string Name, string Model, string ConnectionState,
    DateTimeOffset? ObservedAt, BambuStatus? Status, IReadOnlyList<SnapshotPrinterAlert> Alerts);

public static class MobilePrinterFreshness
{
    public static string Evaluate(DateTimeOffset? observedAt, DateTimeOffset now)
        => observedAt is null ? "Unknown"
        : observedAt > now.AddMinutes(2) ? "ClockSkew"
        : now - observedAt.Value > TimeSpan.FromMinutes(10) ? "Stale" : "Recent";
}
