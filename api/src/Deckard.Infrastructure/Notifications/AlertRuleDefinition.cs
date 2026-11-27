using Deckard.Core.Alerts;
using Deckard.Infrastructure.Data;

namespace Deckard.Infrastructure.Notifications;

/// <summary>
/// One risk rule: reads the slice of data it needs and applies its pure function from Deckard.Core
/// (research R5). <c>today</c> is the São Paulo date of the evaluation.
/// </summary>
public sealed record AlertRuleDefinition(
    AlertRule Rule,
    Func<Db, DateOnly, CancellationToken, Task<IReadOnlyList<DetectedAlert>>> DetectAsync);
