using System.Text.RegularExpressions;
using Microsoft.Data.SqlClient;

namespace Deckard.Infrastructure.Data;

/// <summary>
/// SQL Server error numbers the application reacts to (research R7, R9).
/// </summary>
public static partial class SqlErrors
{
    public const int UniqueIndex = 2601;
    public const int UniqueConstraint = 2627;
    public const int ConstraintConflict = 547;

    // Deadlock (1205) and transport failures are transient.
    // Command timeout (-2) and login (18456) are deliberately not.
    public static readonly IReadOnlySet<int> Transient = new HashSet<int> { 1205, 233, 64, 10053, 10054, 10060 };

    public static bool IsTransient(SqlException exception)
    {
        foreach (SqlError error in exception.Errors)
        {
            if (IsTransientNumber(error.Number))
            {
                return true;
            }
        }

        return false;
    }

    internal static bool IsTransientNumber(int number) => Transient.Contains(number);

    /// <summary>
    /// SqlClient does not expose the violated index/constraint name, so it is read from the message.
    /// </summary>
    public static string? TryGetConstraintName(string message)
    {
        var match = ConstraintNameRegex().Match(message);
        return match.Success ? match.Groups[1].Value : null;
    }

    [GeneratedRegex("""["']((?:ux|ck|fk|pk)_[a-z0-9_]+)["']""")]
    private static partial Regex ConstraintNameRegex();
}
