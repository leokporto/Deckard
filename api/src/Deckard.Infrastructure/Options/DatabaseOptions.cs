using System.ComponentModel.DataAnnotations;

namespace Deckard.Infrastructure.Options;

public sealed class DatabaseOptions
{
    public const string SectionName = "Deckard:Database";

    [Required]
    public string ConnectionString { get; set; } = "";
}
