namespace Deckard.Core.Assets;

/// <summary>
/// Effective dates and assignment periods. Periods are half-open [start, end); an open period has no end.
/// An empty period (end == start, a correction) never overlaps anything.
/// </summary>
public static class PeriodRules
{
    public const string FutureDate = "A data efetiva não pode ser futura.";
    public const string CloseBeforeStart = "A data de encerramento não pode ser anterior ao início do vínculo.";
    public const string PastEndNotBeforeToday = "O fim do período anterior deve ser anterior a hoje.";
    public const string PastEndBeforeStart = "O fim do período não pode ser anterior ao início.";
    public const string Overlap = "O período se sobrepõe a outro vínculo deste ativo.";

    public static DateOnly Resolve(DateOnly? requested, DateOnly today) => requested ?? today;

    public static bool IsFuture(DateOnly date, DateOnly today) => date > today;

    public static string? CheckClose(DateOnly closeDate, DateOnly assignmentStart) =>
        closeDate < assignmentStart ? CloseBeforeStart : null;

    public static string? CheckPastPeriod(DateOnly start, DateOnly end, DateOnly today)
    {
        if (end < start) return PastEndBeforeStart;
        if (end >= today) return PastEndNotBeforeToday;
        return null;
    }

    public static bool Overlaps(DateOnly start1, DateOnly? end1, DateOnly start2, DateOnly? end2)
    {
        if (end1 == start1 || end2 == start2) return false;
        var e1 = end1 ?? DateOnly.MaxValue;
        var e2 = end2 ?? DateOnly.MaxValue;
        return start1 < e2 && start2 < e1;
    }
}
