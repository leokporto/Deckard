namespace Deckard.Core.Offboarding;

/// <summary>
/// Pure offboarding rules. Each check returns null when allowed, otherwise the pt-BR reason it is refused.
/// </summary>
public static class OffboardingRules
{
    public const string AlreadyOffboarded = "Pessoa já desligada; reative-a antes de abrir um novo desligamento.";
    public const string NotOpen = "O desligamento não está aberto.";
    public const string JustificationRequired = "Informe a justificativa para \"não se aplica\".";
    public const string InvalidResolution = "A tarefa deve ser marcada como executada ou \"não se aplica\".";
    public const string NotOffboarded = "Esta pessoa não está desligada.";
    public const string FutureEffectiveDate = "A data efetiva do desligamento não pode estar no futuro.";
    public const string PendingOrMissing = "Há tarefas pendentes ou itens sem tarefa. Resolva-os ou atualize o checklist antes de desligar.";

    /// <summary>A person already offboarded must be reinstated first (FR-009, research R7).</summary>
    public static string? CheckOpen(bool personIsOffboarded) => personIsOffboarded ? AlreadyOffboarded : null;

    /// <summary>Completed and cancelled offboardings accept no more changes (FR-026).</summary>
    public static string? CheckChange(OffboardingStatus status) => status == OffboardingStatus.Open ? null : NotOpen;

    public static string? CheckResolve(OffboardingTaskStatus target, string? justification) => target switch
    {
        OffboardingTaskStatus.Done => null,
        OffboardingTaskStatus.NotApplicable => string.IsNullOrWhiteSpace(justification) ? JustificationRequired : null,
        _ => InvalidResolution,
    };

    /// <summary>An offboarded person never has an open offboarding (FR-009), so being offboarded is enough.</summary>
    public static string? CheckReinstate(bool isOffboarded) => isOffboarded ? null : NotOffboarded;

    /// <summary>
    /// The effective date ends every open item, so it cannot be in the future nor before the start of any
    /// of them (FR-020). The refusal names the first offending item.
    /// </summary>
    public static string? CheckEffectiveDate(DateOnly date, DateOnly today, IEnumerable<(DateOnly Start, string Label)> itemsToClose)
    {
        if (date > today) return FutureEffectiveDate;

        var first = itemsToClose.Where(i => i.Start > date).OrderBy(i => i.Start).FirstOrDefault();
        return first.Label is null
            ? null
            : $"A data efetiva não pode ser anterior ao início de \"{first.Label}\" ({first.Start:dd/MM/yyyy}).";
    }
}
