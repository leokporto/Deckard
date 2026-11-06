using Deckard.Api.Contracts;
using Deckard.Core.Offboarding;
using Deckard.Core.Time;
using FluentValidation;

namespace Deckard.Api.Validation;

public sealed class ResolveTaskRequestValidator : AbstractValidator<ResolveTaskRequest>
{
    public ResolveTaskRequestValidator()
    {
        RuleFor(r => r.Status)
            .Must(s => s is OffboardingTaskStatus.Done or OffboardingTaskStatus.NotApplicable)
            .WithMessage(OffboardingRules.InvalidResolution);
        RuleFor(r => r.Justification)
            .Must(j => !string.IsNullOrWhiteSpace(j))
            .When(r => r.Status == OffboardingTaskStatus.NotApplicable)
            .WithMessage(OffboardingRules.JustificationRequired);
        RuleFor(r => r.Justification).MaximumLength(1000);
    }
}

public sealed class CompleteRequestValidator : AbstractValidator<CompleteRequest>
{
    public CompleteRequestValidator(BusinessCalendar calendar)
    {
        RuleFor(r => r.EffectiveDate).NotFuture(calendar);
    }
}
