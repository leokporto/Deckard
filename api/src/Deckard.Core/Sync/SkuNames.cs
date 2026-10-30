namespace Deckard.Core.Sync;

/// <summary>
/// Friendly names for Microsoft 365 plan part numbers (research R8). A plan without an entry keeps its
/// part number as the name.
/// </summary>
public static class SkuNames
{
    private static readonly Dictionary<string, string> Names = new(StringComparer.OrdinalIgnoreCase)
    {
        ["O365_BUSINESS_PREMIUM"] = "Microsoft 365 Business Standard",
        ["SPB"] = "Microsoft 365 Business Premium",
        ["O365_BUSINESS_ESSENTIALS"] = "Microsoft 365 Business Basic",
        ["EXCHANGESTANDARD"] = "Exchange Online (Plan 1)",
        ["ENTERPRISEPACK"] = "Office 365 E3",
        ["POWER_BI_STANDARD"] = "Power BI (gratuito)",
        ["FLOW_FREE"] = "Power Automate Free",
        ["AAD_PREMIUM_P2"] = "Microsoft Entra ID P2",
        ["VISIOCLIENT"] = "Visio Plan 2",
    };

    public static string NameFor(string skuPartNumber) => Names.GetValueOrDefault(skuPartNumber, skuPartNumber);
}
