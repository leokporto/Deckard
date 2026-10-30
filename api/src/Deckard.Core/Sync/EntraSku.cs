namespace Deckard.Core.Sync;

/// <summary>
/// A Microsoft 365 plan subscribed in the tenant (GET /subscribedSkus). <see cref="EnabledUnits"/> is
/// prepaidUnits.enabled. Never written back (constitution IV).
/// </summary>
public sealed record EntraSku(Guid SkuId, string SkuPartNumber, int EnabledUnits);
