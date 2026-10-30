using Deckard.Core.Licenses;

namespace Deckard.Api.Contracts;

/// <summary>Always computed by v_license_usage, never stored (research R3).</summary>
public sealed record LicenseUsage(
    int? Consumed,
    int? Available,
    DateOnly? EffectiveEndDate,
    bool EndDateInherited,
    bool OverAllocated,
    int UnassignedPaidSeats);

public sealed record LicenseListItem(
    long Id,
    LicenseKind Kind,
    long? ParentId,
    string Name,
    string? Vendor,
    LicenseMetric? Metric,
    int? Quantity,
    LicenseOrigin? Origin,
    LicenseBilling? Billing,
    DateOnly? NextBillingDate,
    bool DevTestOnly,
    bool IsActive,
    LicenseSource Source,
    LicenseUsage Usage);

public sealed record LicenseRef(long Id, string Name);

/// <summary>Exactly one of PersonId and AssetId; Name is the person's name or the asset tag.</summary>
public sealed record GrantTarget(long? PersonId, long? AssetId, string Name);

/// <summary>The <c>LicenseGrant</c> of the HTTP contract.</summary>
public sealed record LicenseGrantResponse(
    long Id,
    long LicenseId,
    string LicenseName,
    GrantTarget Target,
    int? Units,
    LicenseSource Source,
    DateOnly StartDate,
    DateOnly? EndDate,
    GrantEndReason? EndReason,
    string? Note,
    string CreatedBy,
    DateTimeOffset CreatedAt,
    string? ClosedBy,
    DateTimeOffset? ClosedAt);

public sealed record LicenseHolder(long PersonId, string DisplayName);

public sealed record LicenseChild(LicenseListItem License, IReadOnlyList<LicenseGrantResponse> OpenGrants);

public sealed record LicenseDetail(
    long Id,
    LicenseKind Kind,
    long? ParentId,
    string Name,
    string? Vendor,
    LicenseMetric? Metric,
    int? Quantity,
    LicenseOrigin? Origin,
    LicenseBilling? Billing,
    DateOnly? NextBillingDate,
    bool DevTestOnly,
    bool IsActive,
    LicenseSource Source,
    LicenseUsage Usage,
    DateOnly? StartDate,
    DateOnly? EndDate,
    decimal? Cost,
    CostPeriod? CostPeriod,
    string? Contract,
    string? PortalUrl,
    LicenseHolder? Holder,
    string? Notes,
    string? SkuPartNumber,
    LicenseRef? Package,
    IReadOnlyList<LicenseChild> Children,
    IReadOnlyList<LicenseGrantResponse> OpenGrants,
    IReadOnlyList<LicenseGrantResponse> ClosedGrants,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt);

// Enum fields are nullable so a missing value is reported instead of defaulting to the first member.
public sealed record CreateLicenseRequest(
    LicenseKind? Kind,
    long? ParentId,
    string Name,
    string? Vendor,
    LicenseMetric? Metric,
    int? Quantity,
    LicenseOrigin? Origin,
    LicenseBilling? Billing,
    DateOnly? StartDate,
    DateOnly? EndDate,
    DateOnly? NextBillingDate,
    decimal? Cost,
    CostPeriod? CostPeriod,
    string? Contract,
    string? PortalUrl,
    long? HolderPersonId,
    bool DevTestOnly,
    string? Notes);

/// <summary>Same fields as the creation, without the kind: it never changes.</summary>
public sealed record UpdateLicenseRequest(
    long? ParentId,
    string Name,
    string? Vendor,
    LicenseMetric? Metric,
    int? Quantity,
    LicenseOrigin? Origin,
    LicenseBilling? Billing,
    DateOnly? StartDate,
    DateOnly? EndDate,
    DateOnly? NextBillingDate,
    decimal? Cost,
    CostPeriod? CostPeriod,
    string? Contract,
    string? PortalUrl,
    long? HolderPersonId,
    bool DevTestOnly,
    string? Notes);

public sealed record GrantRequest(long? PersonId, long? AssetId, int? Units, DateOnly? StartDate, string? Note);

/// <summary>Ends the grant with the reason "removal".</summary>
public sealed record EndGrantRequest(DateOnly? EndDate, string? Note);

public sealed record GrantCorrectionRequest(string Note);

public sealed record HeldLicense(LicenseListItem License, IReadOnlyList<LicenseGrantResponse> OpenGrants);

/// <summary>Past grants leave corrections out: they never were real use (FR-018).</summary>
public sealed record PersonLicenses(
    IReadOnlyList<LicenseGrantResponse> Open,
    IReadOnlyList<LicenseGrantResponse> Past,
    IReadOnlyList<HeldLicense> Held);

/// <summary>The <c>LicenseGrant</c> of the HTTP contract plus the license metric and dev/test restriction.</summary>
public sealed record AssetLicenseGrant(
    long Id,
    long LicenseId,
    string LicenseName,
    GrantTarget Target,
    int? Units,
    LicenseSource Source,
    DateOnly StartDate,
    DateOnly? EndDate,
    GrantEndReason? EndReason,
    string? Note,
    string CreatedBy,
    DateTimeOffset CreatedAt,
    string? ClosedBy,
    DateTimeOffset? ClosedAt,
    bool DevTestOnly,
    LicenseMetric? Metric);

public sealed record HostRef(long Id, string AssetTag);

/// <summary>Per-core licenses granted to the host; shown only, never consumed by the VM (FR-037).</summary>
public sealed record CoveredByHost(HostRef Host, IReadOnlyList<LicenseGrantResponse> Grants);

public sealed record AssetLicenses(
    IReadOnlyList<AssetLicenseGrant> Open,
    IReadOnlyList<LicenseGrantResponse> Past,
    CoveredByHost? CoveredByHost);
