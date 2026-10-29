using System.ComponentModel.DataAnnotations;

namespace Deckard.Infrastructure.Options;

public sealed class EntraOptions
{
    public const string SectionName = "Deckard:Entra";

    [Required]
    public string TenantId { get; set; } = "";

    [Required]
    public string ClientId { get; set; } = "";

    [Required]
    public string ClientSecret { get; set; } = "";

    [Required]
    public string Audience { get; set; } = "";
}
