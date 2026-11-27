using Dapper;

namespace Deckard.Infrastructure.Data;

/// <summary>
/// The user's interface preference (feature 006, research R1). Configuration, not a link table: one row per
/// Entra account, updated in place and never deleted. No row means "follow the system theme".
/// </summary>
public sealed class UserPreferenceStore(Db db)
{
    private const string SelectThemeSql = """
        SELECT theme FROM user_preference WHERE user_oid = @UserOid
        """;

    // UPDLOCK + HOLDLOCK keeps the key-range lock even before the row exists, so two first choices of the same
    // user run one after the other instead of colliding on the primary key.
    private const string UpsertThemeSql = """
        UPDATE user_preference WITH (UPDLOCK, HOLDLOCK)
        SET theme = @Theme, updated_at = @Now, updated_by = @UpdatedBy
        WHERE user_oid = @UserOid;

        IF @@ROWCOUNT = 0
            INSERT INTO user_preference (user_oid, theme, updated_at, updated_by)
            VALUES (@UserOid, @Theme, @Now, @UpdatedBy);
        """;

    public Task<string?> GetThemeAsync(Guid userOid, CancellationToken cancellationToken) =>
        db.ReadAsync((connection, token) =>
            connection.QuerySingleOrDefaultAsync<string?>(
                new CommandDefinition(SelectThemeSql, new { UserOid = userOid }, cancellationToken: token)),
            cancellationToken);

    public Task SetThemeAsync(Guid userOid, string theme, string updatedBy, DateTimeOffset now, CancellationToken cancellationToken) =>
        db.InTransactionAsync((connection, transaction, token) =>
            connection.ExecuteAsync(new CommandDefinition(
                UpsertThemeSql,
                // updated_at is datetime2(3), stored in UTC (research R12).
                new { UserOid = userOid, Theme = theme, UpdatedBy = updatedBy, Now = now.UtcDateTime },
                transaction,
                cancellationToken: token)),
            cancellationToken);
}
