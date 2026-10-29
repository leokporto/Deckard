using Deckard.Api.Contracts;
using Deckard.Core.Assets;
using Deckard.Core.Time;
using FluentValidation;

namespace Deckard.Api.Validation;

public sealed class CreateAssetRequestValidator : AbstractValidator<CreateAssetRequest>
{
    public CreateAssetRequestValidator()
    {
        RuleFor(r => r.Type).NotNull().WithMessage("O tipo é obrigatório.");
        RuleFor(r => r.AssetTag).AssetTag();
        RuleFor(r => r.SerialNumber).MaximumLength(100);
        RuleFor(r => r.Manufacturer).MaximumLength(100);
        RuleFor(r => r.Model).MaximumLength(100);
        RuleFor(r => r.Notes).MaximumLength(2000);
        RuleFor(r => r.CpuCores).GreaterThan(0).When(r => r.CpuCores is not null);
        RuleFor(r => r.WarrantyEnd)
            .GreaterThanOrEqualTo(r => r.PurchaseDate).When(r => r.WarrantyEnd is not null && r.PurchaseDate is not null)
            .WithMessage("O fim da garantia não pode ser anterior à data de compra.");
        RuleFor(r => r.Environment).Null().When(r => !AssetValidation.IsServer(r.Type))
            .WithMessage(AssetValidation.ServerFieldsOnly);
        RuleFor(r => r.CpuCores).Null().When(r => !AssetValidation.IsServer(r.Type))
            .WithMessage(AssetValidation.ServerFieldsOnly);
        RuleFor(r => r.HostAssetId).Null().When(r => r.Type != AssetType.VirtualServer)
            .WithMessage(AssetValidation.HostOnlyForVm);
    }
}

/// <summary>
/// The type is not part of an update, so the endpoint checks the server-only fields against the stored type.
/// </summary>
public sealed class UpdateAssetRequestValidator : AbstractValidator<UpdateAssetRequest>
{
    public UpdateAssetRequestValidator()
    {
        RuleFor(r => r.AssetTag).AssetTag();
        RuleFor(r => r.SerialNumber).MaximumLength(100);
        RuleFor(r => r.Manufacturer).MaximumLength(100);
        RuleFor(r => r.Model).MaximumLength(100);
        RuleFor(r => r.Notes).MaximumLength(2000);
        RuleFor(r => r.CpuCores).GreaterThan(0).When(r => r.CpuCores is not null);
        RuleFor(r => r.WarrantyEnd)
            .GreaterThanOrEqualTo(r => r.PurchaseDate).When(r => r.WarrantyEnd is not null && r.PurchaseDate is not null)
            .WithMessage("O fim da garantia não pode ser anterior à data de compra.");
    }
}

public sealed class AssignRequestValidator : AbstractValidator<AssignRequest>
{
    public AssignRequestValidator(BusinessCalendar calendar)
    {
        RuleFor(r => r.PersonId).GreaterThan(0).WithMessage("Informe a pessoa.");
        RuleFor(r => r.EffectiveDate).NotFuture(calendar);
        RuleFor(r => r.Note).MaximumLength(2000);
    }
}

public sealed class TransferRequestValidator : AbstractValidator<TransferRequest>
{
    public TransferRequestValidator(BusinessCalendar calendar)
    {
        RuleFor(r => r.PersonId).GreaterThan(0).WithMessage("Informe a pessoa.");
        RuleFor(r => r.EffectiveDate).NotFuture(calendar);
        RuleFor(r => r.Note).MaximumLength(2000);
    }
}

public sealed class ReturnRequestValidator : AbstractValidator<ReturnRequest>
{
    public ReturnRequestValidator(BusinessCalendar calendar)
    {
        RuleFor(r => r.TargetStatus).NotEqual(AssetStatus.InUse).WithMessage(AssetRules.InvalidReturnStatus);
        RuleFor(r => r.EffectiveDate).NotFuture(calendar);
        RuleFor(r => r.Note).MaximumLength(2000);
    }
}

public sealed class ChangeStatusRequestValidator : AbstractValidator<ChangeStatusRequest>
{
    public ChangeStatusRequestValidator(BusinessCalendar calendar)
    {
        RuleFor(r => r.Status).NotNull().WithMessage("Informe o novo estado.");
        RuleFor(r => r.EffectiveDate).NotFuture(calendar);
        RuleFor(r => r.Note).MaximumLength(2000);
    }
}

public sealed class CorrectionRequestValidator : AbstractValidator<CorrectionRequest>
{
    public CorrectionRequestValidator()
    {
        RuleFor(r => r.Note).Must(n => !string.IsNullOrWhiteSpace(n)).WithMessage("Explique a correção.").MaximumLength(2000);
    }
}

public sealed class PastAssignmentRequestValidator : AbstractValidator<PastAssignmentRequest>
{
    public PastAssignmentRequestValidator()
    {
        RuleFor(r => r.PersonId).GreaterThan(0).WithMessage("Informe a pessoa.");
        RuleFor(r => r.StartDate).NotNull().WithMessage("Informe o início.");
        RuleFor(r => r.EndDate).NotNull().WithMessage("Informe o fim.");
        RuleFor(r => r.EndDate)
            .GreaterThanOrEqualTo(r => r.StartDate).When(r => r.StartDate is not null && r.EndDate is not null)
            .WithMessage(PeriodRules.PastEndBeforeStart);
        RuleFor(r => r.Note).MaximumLength(2000);
    }
}

internal static class AssetValidation
{
    public const string ServerFieldsOnly = "Ambiente e quantidade de cores só se aplicam a servidores.";
    public const string HostOnlyForVm = "Só servidores virtuais podem ter hospedeiro.";

    public static bool IsServer(AssetType? type) => type is AssetType.PhysicalServer or AssetType.VirtualServer;

    public static IRuleBuilderOptions<T, string> AssetTag<T>(this IRuleBuilder<T, string> rule) =>
        rule.Must(tag => !string.IsNullOrWhiteSpace(tag) && tag.Trim().Length <= 50)
            .WithMessage("A etiqueta patrimonial é obrigatória e deve ter até 50 caracteres.");

    public static IRuleBuilderOptions<T, DateOnly?> NotFuture<T>(this IRuleBuilder<T, DateOnly?> rule, BusinessCalendar calendar) =>
        rule.Must(date => date is null || !PeriodRules.IsFuture(date.Value, calendar.Today)).WithMessage(PeriodRules.FutureDate);
}
