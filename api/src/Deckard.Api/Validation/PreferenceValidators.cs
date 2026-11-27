using Deckard.Api.Contracts;
using FluentValidation;

namespace Deckard.Api.Validation;

public sealed class UpdatePreferenceRequestValidator : AbstractValidator<UpdatePreferenceRequest>
{
    public UpdatePreferenceRequestValidator()
    {
        RuleFor(r => r.Theme)
            .Must(t => t is "light" or "dark")
            .WithMessage("Tema inválido.");
    }
}
