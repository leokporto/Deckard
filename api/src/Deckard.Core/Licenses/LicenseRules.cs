using Deckard.Core.Assets;
using Deckard.Core.People;

namespace Deckard.Core.Licenses;

/// <summary>What a grant needs to know about the license.</summary>
public sealed record LicenseState(LicenseKind Kind, LicenseMetric? Metric, LicenseSource Source, bool IsActive);

/// <summary>What a grant needs to know about its target: a person or an asset, never both.</summary>
public sealed record GrantTargetState(PersonSource? PersonSource, bool PersonIsActive, AssetStatus? AssetStatus, bool PersonIsOffboarded = false)
{
    public bool IsPerson => PersonSource is not null;

    /// <summary>
    /// An Entra person disabled in the tenant still receives grants (flag, not block; the warning
    /// belongs to feature 005), so only the Deckard activation of a manual person matters, plus being
    /// offboarded in Deckard (feature 004, FR-030).
    /// </summary>
    public static GrantTargetState Person(PersonSource source, bool isActive, bool isOffboarded = false) =>
        new(source, isActive, null, isOffboarded);

    public static GrantTargetState Asset(AssetStatus status) => new(null, false, status);
}

public sealed record ParentState(LicenseKind Kind, bool IsActive);

/// <summary>
/// Pure license and grant rules (research R5). Each check returns null when allowed, otherwise the pt-BR
/// reason it is refused.
/// </summary>
public static class LicenseRules
{
    public const string PersonOnly = "Licença por pessoa só pode ser concedida a pessoas.";
    public const string AssetOnly = "Licença por dispositivo ou por core só pode ser concedida a ativos.";
    public const string PackageNotGrantable = "Pacotes não recebem concessões; conceda cada licença do pacote.";
    public const string InactiveLicense = "Licença desativada não pode ser concedida.";
    public const string EntraManagedBySync = "Licenças do Entra ID são atualizadas só pela sincronização.";
    public const string AssetRetiredOrLost = "Ativo desativado ou perdido não pode receber licenças.";
    public const string InactivePerson = "Pessoa desativada não pode receber licenças.";
    public const string OffboardedPerson = "Pessoa desligada não pode receber licenças. Reative-a antes.";
    public const string UnitsRequired = "Informe a quantidade de cores (maior que zero) para licença por core.";
    public const string UnitsNotAllowed = "Quantidade de cores só se aplica a licença por core.";
    public const string OemBound = "Esta licença OEM pertence a outro ativo.";
    public const string PackageHasActiveChildren = "Pacote com licenças ativas não pode ser desativado.";
    public const string ParentMustBePackage = "O pacote informado não existe, não é um pacote ou está desativado.";
    public const string PackageCannotHaveParent = "Um pacote não pode pertencer a outro pacote.";

    public static string? CheckGrant(LicenseState license, GrantTargetState target)
    {
        if (license.Kind == LicenseKind.Package) return PackageNotGrantable;
        if (!license.IsActive) return InactiveLicense;
        if (license.Source == LicenseSource.Entra) return EntraManagedBySync;

        switch (license.Metric)
        {
            case LicenseMetric.PerPerson when !target.IsPerson:
                return PersonOnly;
            case LicenseMetric.PerDevice or LicenseMetric.PerCore when target.IsPerson:
                return AssetOnly;
        }

        if (target.IsPerson)
        {
            if (target.PersonSource == PersonSource.Manual && !target.PersonIsActive) return InactivePerson;
            return target.PersonIsOffboarded ? OffboardedPerson : null;
        }

        return target.AssetStatus is AssetStatus.Retired or AssetStatus.Lost ? AssetRetiredOrLost : null;
    }

    public static string? CheckUnits(LicenseMetric metric, int? units)
    {
        if (metric == LicenseMetric.PerCore) return units is > 0 ? null : UnitsRequired;
        return units is null ? null : UnitsNotAllowed;
    }

    /// <summary>
    /// An OEM license belongs to the first asset that received it (FR-026); only grants ended as a
    /// correction (the wrong asset) do not bind it. Open grants have a null end reason.
    /// </summary>
    public static string? CheckOemBinding(
        LicenseOrigin? origin, long targetAssetId, IReadOnlyCollection<(long AssetId, GrantEndReason? EndReason)> previousGrants)
    {
        if (origin != LicenseOrigin.Oem) return null;

        var boundElsewhere = previousGrants.Any(g => g.EndReason != GrantEndReason.Correction && g.AssetId != targetAssetId);
        return boundElsewhere ? OemBound : null;
    }

    public static string? CheckDeactivate(LicenseSource source, LicenseKind kind, int activeChildren)
    {
        if (source == LicenseSource.Entra) return EntraManagedBySync;
        return kind == LicenseKind.Package && activeChildren > 0 ? PackageHasActiveChildren : null;
    }

    public static string? CheckReactivate(LicenseSource source) =>
        source == LicenseSource.Entra ? EntraManagedBySync : null;

    /// <summary>One level only: a package has no parent and a parent is an active package (FR-008).</summary>
    public static string? CheckParent(LicenseKind kind, long? parentId, ParentState? parent)
    {
        if (parentId is null) return null;
        if (kind == LicenseKind.Package) return PackageCannotHaveParent;
        return parent is { Kind: LicenseKind.Package, IsActive: true } ? null : ParentMustBePackage;
    }
}
