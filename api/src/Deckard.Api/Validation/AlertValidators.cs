using Deckard.Api.Contracts;
using Deckard.Core.Alerts;
using Deckard.Infrastructure.Data;
using FluentValidation;

namespace Deckard.Api.Validation;

public sealed class AlertQueryValidator : AbstractValidator<AlertQuery>
{
    private static readonly HashSet<string> Statuses = ["open", "closed"];
    private static readonly HashSet<string> Severities = Enum.GetValues<AlertSeverity>().Select(EnumText.Of).ToHashSet();
    private static readonly HashSet<string> Rules = Enum.GetValues<AlertRule>().Select(EnumText.Of).ToHashSet();

    public AlertQueryValidator()
    {
        RuleFor(q => q.Status)
            .Must(s => s is null || Statuses.Contains(s))
            .WithMessage("Situação inválida: use \"open\" ou \"closed\".");
        RuleFor(q => q.Severity)
            .Must(s => s is null || Severities.Contains(s))
            .WithMessage("Gravidade inválida.");
        RuleFor(q => q.Rule)
            .Must(r => r is null || Rules.Contains(r))
            .WithMessage("Regra inválida.");
        RuleFor(q => q.Read)
            .Null()
            .When(q => q.Status == "closed")
            .WithMessage("O filtro de lidos só vale para avisos abertos.");
    }
}
