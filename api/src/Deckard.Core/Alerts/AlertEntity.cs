namespace Deckard.Core.Alerts;

/// <summary>The item an alert is about, as it appears in the deduplication key (research R4).</summary>
public sealed record AlertEntity(string Type, long? Id)
{
    public static readonly AlertEntity System = new("system", null);

    public static AlertEntity License(long id) => new("license", id);

    public static AlertEntity LicenseGrant(long id) => new("license_grant", id);

    public static AlertEntity Person(long id) => new("person", id);

    public override string ToString() => Id is { } id ? $"{Type}/{id}" : Type;
}
