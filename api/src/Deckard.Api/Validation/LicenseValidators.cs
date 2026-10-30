using Deckard.Api.Contracts;
using Deckard.Core.Licenses;
using Deckard.Core.Time;
using FluentValidation;

namespace Deckard.Api.Validation;

/// <summary>
/// A creation is always manual, so "per seat needs the next billing date" applies here; on an update it
/// depends on the stored source and is checked by the endpoint.
/// </summary>
public sealed class CreateLicenseRequestValidator : AbstractValidator<CreateLicenseRequest>
{
    public CreateLicenseRequestValidator()
    {
        RuleFor(r => r.Kind).NotNull().WithMessage("O tipo é obrigatório.");
        RuleFor(r => r.Name).LicenseName();
        RuleFor(r => r.Vendor).MaximumLength(200);
        RuleFor(r => r.Contract).MaximumLength(200);
        RuleFor(r => r.PortalUrl).PortalUrl();
        RuleFor(r => r.Notes).MaximumLength(2000);

        When(r => r.Kind == LicenseKind.Package, () =>
        {
            RuleFor(r => r.ParentId).Null().WithMessage(LicenseValidation.PackageFields);
            RuleFor(r => r.Metric).Null().WithMessage(LicenseValidation.PackageFields);
            RuleFor(r => r.Quantity).Null().WithMessage(LicenseValidation.PackageFields);
        });
        When(r => r.Kind == LicenseKind.License, () =>
        {
            RuleFor(r => r.Metric).NotNull().WithMessage("A métrica é obrigatória.");
            RuleFor(r => r.Quantity).NotNull().When(r => r.Metric is not null && r.Metric != LicenseMetric.Shared)
                .WithMessage(LicenseValidation.QuantityRequired);
        });

        RuleFor(r => r.Quantity).GreaterThanOrEqualTo(0).When(r => r.Quantity is not null);
        RuleFor(r => r.Metric)
            .Must(m => m is LicenseMetric.PerDevice or LicenseMetric.PerCore).When(r => r.Origin == LicenseOrigin.Oem)
            .WithMessage(LicenseEditRules.OemMetric);
        RuleFor(r => r.ParentId).NotNull().When(r => r.Billing == LicenseBilling.IncludedInPackage)
            .WithMessage(LicenseValidation.IncludedNeedsParent);
        RuleFor(r => r.NextBillingDate).NotNull().When(r => r.Billing == LicenseBilling.PerSeat)
            .WithMessage(LicenseValidation.PerSeatNeedsNextBilling);
        RuleFor(r => r.EndDate)
            .GreaterThanOrEqualTo(r => r.StartDate).When(r => r.EndDate is not null && r.StartDate is not null)
            .WithMessage(LicenseValidation.EndBeforeStart);
        RuleFor(r => r.Cost).Cost();
        RuleFor(r => r.CostPeriod).NotNull().When(r => r.Cost is not null).WithMessage(LicenseValidation.CostNeedsPeriod);
    }
}

/// <summary>
/// The kind is not part of an update, so the package/license shape and "per seat needs the next billing
/// date" (manual licenses only) are checked by the endpoint against the stored license.
/// </summary>
public sealed class UpdateLicenseRequestValidator : AbstractValidator<UpdateLicenseRequest>
{
    public UpdateLicenseRequestValidator()
    {
        RuleFor(r => r.Name).LicenseName();
        RuleFor(r => r.Vendor).MaximumLength(200);
        RuleFor(r => r.Contract).MaximumLength(200);
        RuleFor(r => r.PortalUrl).PortalUrl();
        RuleFor(r => r.Notes).MaximumLength(2000);
        RuleFor(r => r.Quantity).GreaterThanOrEqualTo(0).When(r => r.Quantity is not null);
        RuleFor(r => r.Metric)
            .Must(m => m is LicenseMetric.PerDevice or LicenseMetric.PerCore).When(r => r.Origin == LicenseOrigin.Oem)
            .WithMessage(LicenseEditRules.OemMetric);
        RuleFor(r => r.ParentId).NotNull().When(r => r.Billing == LicenseBilling.IncludedInPackage)
            .WithMessage(LicenseValidation.IncludedNeedsParent);
        RuleFor(r => r.EndDate)
            .GreaterThanOrEqualTo(r => r.StartDate).When(r => r.EndDate is not null && r.StartDate is not null)
            .WithMessage(LicenseValidation.EndBeforeStart);
        RuleFor(r => r.Cost).Cost();
        RuleFor(r => r.CostPeriod).NotNull().When(r => r.Cost is not null).WithMessage(LicenseValidation.CostNeedsPeriod);
    }
}

/// <summary>"Units only in per core" depends on the license metric and is checked by the endpoint.</summary>
public sealed class GrantRequestValidator : AbstractValidator<GrantRequest>
{
    public GrantRequestValidator(BusinessCalendar calendar)
    {
        RuleFor(r => r)
            .Must(r => (r.PersonId is null) != (r.AssetId is null))
            .WithName("Target")
            .WithMessage("Informe exatamente um alvo: uma pessoa ou um ativo.");
        RuleFor(r => r.Units).GreaterThan(0).When(r => r.Units is not null).WithMessage(LicenseRules.UnitsRequired);
        RuleFor(r => r.StartDate).NotFuture(calendar);
        RuleFor(r => r.Note).MaximumLength(2000);
    }
}

public sealed class EndGrantRequestValidator : AbstractValidator<EndGrantRequest>
{
    public EndGrantRequestValidator(BusinessCalendar calendar)
    {
        RuleFor(r => r.EndDate).NotFuture(calendar);
        RuleFor(r => r.Note).MaximumLength(2000);
    }
}

public sealed class GrantCorrectionRequestValidator : AbstractValidator<GrantCorrectionRequest>
{
    public GrantCorrectionRequestValidator()
    {
        RuleFor(r => r.Note).Must(n => !string.IsNullOrWhiteSpace(n)).WithMessage("Explique a correção.").MaximumLength(2000);
    }
}

internal static class LicenseValidation
{
    public const string PackageFields = "Pacote não tem pacote, métrica nem quantidade.";
    public const string QuantityRequired = "A quantidade é obrigatória, exceto em licença compartilhada.";
    public const string IncludedNeedsParent = "Licença incluída em pacote precisa do pacote informado.";
    public const string PerSeatNeedsNextBilling = "Licença por seat precisa da próxima data de cobrança.";
    public const string EndBeforeStart = "O fim da vigência não pode ser anterior ao início.";
    public const string CostNeedsPeriod = "Informe a periodicidade do custo.";

    public static IRuleBuilderOptions<T, string> LicenseName<T>(this IRuleBuilder<T, string> rule) =>
        rule.Must(name => !string.IsNullOrWhiteSpace(name) && name.Trim().Length <= 200)
            .WithMessage("O nome é obrigatório e deve ter até 200 caracteres.");

    public static IRuleBuilderOptions<T, string?> PortalUrl<T>(this IRuleBuilder<T, string?> rule) =>
        rule.MaximumLength(500)
            .Must(url => url is null
                || (Uri.TryCreate(url, UriKind.Absolute, out var uri) && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps)))
            .WithMessage("Informe um endereço completo começando com http:// ou https://.");

    public static IRuleBuilderOptions<T, decimal?> Cost<T>(this IRuleBuilder<T, decimal?> rule) =>
        rule.Must(cost => cost is null || (cost >= 0 && decimal.Round(cost.Value, 2) == cost.Value))
            .WithMessage("O custo não pode ser negativo e tem no máximo 2 casas decimais.");
}
