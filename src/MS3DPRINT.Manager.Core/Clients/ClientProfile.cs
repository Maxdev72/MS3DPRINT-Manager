namespace MS3DPRINT.Manager.Core.Clients;

public sealed record ClientProfile(
    Guid Id,
    ClientKind Kind,
    string FolderName,
    string ClientCode,
    string? CompanyName,
    string? FirstName,
    string? LastName,
    string? Address,
    string? Notes,
    PrimaryContact PrimaryContact,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    string? Siret = null,
    string? RelativePath = null,
    // Left out when empty: a sheet never asked is written as before, so the phone journal's hashes do not move.
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] ClientReview? Review = null);
