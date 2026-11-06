using Deckard.Api.Contracts;
using Deckard.Core.Time;
using FluentValidation;

namespace Deckard.Api.Validation;

public sealed class SystemRequestValidator : AbstractValidator<SystemRequest>
{
    public SystemRequestValidator()
    {
        RuleFor(r => r.Name)
            .Must(name => !string.IsNullOrWhiteSpace(name) && name.Trim().Length <= 200)
            .WithMessage("O nome é obrigatório e deve ter até 200 caracteres.");
        RuleFor(r => r.Description).MaximumLength(500);
        RuleFor(r => r.Notes).MaximumLength(2000);
    }
}

public sealed class AccessGrantRequestValidator : AbstractValidator<AccessGrantRequest>
{
    public AccessGrantRequestValidator(BusinessCalendar calendar)
    {
        RuleFor(r => r.SystemId).GreaterThan(0).WithMessage("Informe o sistema.");
        RuleFor(r => r.PersonId).GreaterThan(0).WithMessage("Informe a pessoa.");
        RuleFor(r => r.Account)
            .Must(account => !string.IsNullOrWhiteSpace(account) && account.Trim().Length <= 200)
            .WithMessage("A conta é obrigatória e deve ter até 200 caracteres.");
        RuleFor(r => r.StartDate).NotFuture(calendar);
        RuleFor(r => r.Note).MaximumLength(2000);
    }
}

public sealed class RevokeAccessRequestValidator : AbstractValidator<RevokeAccessRequest>
{
    public RevokeAccessRequestValidator(BusinessCalendar calendar)
    {
        RuleFor(r => r.EndDate).NotFuture(calendar);
        RuleFor(r => r.Note).MaximumLength(2000);
    }
}

public sealed class AccessCorrectionRequestValidator : AbstractValidator<AccessCorrectionRequest>
{
    public AccessCorrectionRequestValidator()
    {
        RuleFor(r => r.Note).Must(n => !string.IsNullOrWhiteSpace(n)).WithMessage("Explique a correção.").MaximumLength(2000);
    }
}
