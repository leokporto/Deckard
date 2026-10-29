using Deckard.Api.Contracts;
using FluentValidation;

namespace Deckard.Api.Validation;

public sealed class CreatePersonRequestValidator : AbstractValidator<CreatePersonRequest>
{
    public CreatePersonRequestValidator()
    {
        RuleFor(r => r.DisplayName).PersonName();
        RuleFor(r => r.Email).PersonEmail();
        RuleFor(r => r.JobTitle).MaximumLength(200);
        RuleFor(r => r.Department).MaximumLength(200);
        RuleFor(r => r.Phone).MaximumLength(50);
        RuleFor(r => r.Notes).MaximumLength(2000);
    }
}

public sealed class UpdatePersonRequestValidator : AbstractValidator<UpdatePersonRequest>
{
    public UpdatePersonRequestValidator()
    {
        RuleFor(r => r.DisplayName).PersonName();
        RuleFor(r => r.Email).PersonEmail();
        RuleFor(r => r.JobTitle).MaximumLength(200);
        RuleFor(r => r.Department).MaximumLength(200);
        RuleFor(r => r.Phone).MaximumLength(50);
        RuleFor(r => r.Notes).MaximumLength(2000);
    }
}

internal static class PersonRules
{
    public static IRuleBuilderOptions<T, string> PersonName<T>(this IRuleBuilder<T, string> rule) =>
        rule.Must(name => !string.IsNullOrWhiteSpace(name) && name.Trim().Length <= 200)
            .WithMessage("O nome é obrigatório e deve ter até 200 caracteres.");

    public static IRuleBuilderOptions<T, string?> PersonEmail<T>(this IRuleBuilder<T, string?> rule) =>
        rule.Must(email => string.IsNullOrWhiteSpace(email) || (email.Trim().Length <= 254 && IsEmail(email.Trim())))
            .WithMessage("Informe um e-mail válido com até 254 caracteres.");

    private static bool IsEmail(string value) =>
        System.Net.Mail.MailAddress.TryCreate(value, out var address) && address.Address == value;
}
