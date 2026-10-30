namespace Deckard.Core.Licenses;

/// <summary>
/// Editable fields of a license. The kind never changes after registration.
/// </summary>
public sealed record LicenseFields(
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

public static class LicenseEditRules
{
    public const string EntraFieldsReadOnly =
        "Nome, fornecedor, quantidade, métrica e origem de licenças do Entra ID não podem ser editados no Deckard.";

    public const string MetricOriginLocked =
        "Métrica e origem só podem ser alteradas sem concessões abertas. Encerre as concessões antes.";

    public const string OemMetric = "Licença OEM deve ser por dispositivo ou por core.";

    /// <summary>
    /// Returns null when the update is allowed, otherwise the pt-BR reason it is refused (FR-005a, FR-030).
    /// </summary>
    public static string? CheckUpdate(LicenseSource source, bool hasOpenGrants, LicenseFields current, LicenseFields requested)
    {
        var metricOrOriginChanged = current.Metric != requested.Metric || current.Origin != requested.Origin;

        if (source == LicenseSource.Entra)
        {
            var mirroredChanged =
                !Same(current.Name, requested.Name)
                || !Same(current.Vendor, requested.Vendor)
                || current.Quantity != requested.Quantity
                || metricOrOriginChanged;
            if (mirroredChanged) return EntraFieldsReadOnly;
        }

        if (hasOpenGrants && metricOrOriginChanged) return MetricOriginLocked;

        if (requested.Origin == LicenseOrigin.Oem && requested.Metric is not (LicenseMetric.PerDevice or LicenseMetric.PerCore))
        {
            return OemMetric;
        }

        return null;
    }

    private static bool Same(string? a, string? b) =>
        string.Equals(Normalize(a), Normalize(b), StringComparison.Ordinal);

    private static string? Normalize(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
