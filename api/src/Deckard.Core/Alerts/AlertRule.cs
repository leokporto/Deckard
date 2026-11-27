namespace Deckard.Core.Alerts;

public enum AlertRule
{
    LicenseEnd,
    LicenseBilling,
    SeatsUnassigned,
    OverAllocated,
    HolderInactive,
    DevTestInProduction,
    DisabledAccountWithItems,
    OffboardedWithItems,
    SyncFailed,
}
