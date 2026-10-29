using System.Text.Json;

namespace Deckard.Infrastructure.Data;

/// <summary>
/// Converts enums to and from the snake_case text the schema CHECK constraints expect (research R3).
/// Dapper ignores type handlers for enum parameters (it sends the underlying int), so SQL parameters
/// pass <see cref="Of{T}"/> and row records read enum columns as string and call <see cref="Parse{T}"/>.
/// </summary>
public static class EnumText
{
    public static string Of<T>(T value)
        where T : struct, Enum => Cache<T>.ToText[value];

    public static string? Of<T>(T? value)
        where T : struct, Enum => value is { } v ? Cache<T>.ToText[v] : null;

    public static T Parse<T>(string text)
        where T : struct, Enum =>
        Cache<T>.FromText.TryGetValue(text, out var value)
            ? value
            : throw new InvalidOperationException($"Unknown {typeof(T).Name} value \"{text}\".");

    public static T? ParseOrNull<T>(string? text)
        where T : struct, Enum => text is null ? null : Parse<T>(text);

    private static class Cache<T>
        where T : struct, Enum
    {
        public static readonly Dictionary<T, string> ToText =
            Enum.GetValues<T>().ToDictionary(v => v, v => JsonNamingPolicy.SnakeCaseLower.ConvertName(v.ToString()));

        public static readonly Dictionary<string, T> FromText = ToText.ToDictionary(p => p.Value, p => p.Key);
    }
}
