using Dapper;
using Deckard.Core.Access;
using Deckard.Core.Assets;
using Deckard.Core.People;
using Microsoft.Data.SqlClient;

namespace Deckard.Infrastructure.Data;

/// <summary>
/// Writes of the access catalog and of access grants. Grants are append-only: the only UPDATE fills the end of
/// an open grant (constitution III). A grant locks the system before the person, and the person is always the
/// last row locked (research R6).
/// </summary>
public sealed class AccessGrants(Db db, TimeProvider time)
{
    public const string SystemNotFound = "Sistema não encontrado.";
    public const string PersonNotFound = "Pessoa não encontrada.";
    public const string AlreadyEnded = "Este acesso já está encerrado.";
    public const string Overlap = "O período se sobrepõe a outro acesso desta pessoa a este sistema.";

    /// <summary>Offboarded = a completed offboarding not reinstated (research R2).</summary>
    internal const string IsOffboardedSql = """
        CASE WHEN EXISTS (
            SELECT 1 FROM offboarding o WHERE o.person_id = p.id AND o.status = 'completed' AND o.reinstated_at IS NULL)
        THEN CAST(1 AS bit) ELSE CAST(0 AS bit) END
        """;

    private const string InsertSystemSql = """
        INSERT INTO access_system (name, description, notes, created_at, updated_at)
        OUTPUT INSERTED.id
        VALUES (@Name, @Description, @Notes, @Now, @Now)
        """;

    private const string UpdateSystemSql = """
        UPDATE access_system SET name = @Name, description = @Description, notes = @Notes, updated_at = @Now WHERE id = @Id
        """;

    private const string LockSystemSql = "SELECT is_active FROM access_system WITH (UPDLOCK, ROWLOCK) WHERE id = @Id";

    private const string OpenGrantCountSql = "SELECT COUNT(*) FROM access_grant WHERE system_id = @Id AND end_date IS NULL";

    private const string SetSystemActiveSql = """
        UPDATE access_system SET is_active = @IsActive, updated_at = @Now WHERE id = @Id AND is_active <> @IsActive
        """;

    private const string LockPersonSql = $"""
        SELECT p.source AS source_text, p.is_active, {IsOffboardedSql} AS is_offboarded
        FROM person p WITH (UPDLOCK, ROWLOCK) WHERE p.id = @Id
        """;

    // Half-open periods; an open grant is left to ux_access_grant_open; empty periods (corrections) never overlap.
    private const string OverlapSql = """
        SELECT COUNT(*) FROM access_grant
        WHERE system_id = @SystemId AND person_id = @PersonId
          AND end_date IS NOT NULL AND end_date > start_date
          AND @Start < end_date
        """;

    private const string InsertGrantSql = """
        INSERT INTO access_grant (system_id, person_id, account, start_date, note, created_by, created_at)
        OUTPUT INSERTED.id
        VALUES (@SystemId, @PersonId, @Account, @Start, @Note, @User, @Now)
        """;

    private const string LockGrantSql = "SELECT id, start_date, end_date FROM access_grant WITH (UPDLOCK, ROWLOCK) WHERE id = @Id";

    private const string EndGrantSql = """
        UPDATE access_grant
        SET end_date = @EndDate, end_reason = @EndReason, closed_by = @User, closed_at = @Now, note = COALESCE(@Note, note)
        WHERE id = @Id AND end_date IS NULL
        """;

    public Task<WriteResult> InsertSystemAsync(string name, string? description, string? notes, CancellationToken cancellationToken) =>
        db.InTransactionAsync(async (connection, transaction, token) =>
        {
            var id = await connection.QuerySingleAsync<long>(new CommandDefinition(
                InsertSystemSql, new { Name = name.Trim(), Description = description, Notes = notes, Now = time.GetUtcNow() }, transaction, cancellationToken: token));
            return WriteResult.Ok(id);
        }, cancellationToken);

    public Task<WriteResult> UpdateSystemAsync(long id, string name, string? description, string? notes, CancellationToken cancellationToken) =>
        db.InTransactionAsync(async (connection, transaction, token) =>
        {
            var rows = await connection.ExecuteAsync(new CommandDefinition(
                UpdateSystemSql, new { Id = id, Name = name.Trim(), Description = description, Notes = notes, Now = time.GetUtcNow() },
                transaction, cancellationToken: token));
            return rows == 0 ? WriteResult.NotFound : WriteResult.Ok(id);
        }, cancellationToken);

    /// <summary>
    /// Refused while the system has open accesses: deactivation never closes accesses in bulk (FR-002,
    /// constitution V). The caller lists the open accesses for the refusal. Idempotent.
    /// </summary>
    public Task<WriteResult> DeactivateSystemAsync(long id, CancellationToken cancellationToken) =>
        db.InTransactionAsync(async (connection, transaction, token) =>
        {
            var isActive = await connection.QuerySingleOrDefaultAsync<bool?>(new CommandDefinition(LockSystemSql, new { Id = id }, transaction, cancellationToken: token));
            if (isActive is null) return WriteResult.NotFound;

            var open = await connection.ExecuteScalarAsync<int>(new CommandDefinition(OpenGrantCountSql, new { Id = id }, transaction, cancellationToken: token));
            if (AccessRules.CheckDeactivate(open) is { } refusal) return WriteResult.Conflict(refusal);

            await SetActiveAsync(connection, transaction, id, false, token);
            return WriteResult.Ok(id);
        }, cancellationToken, commitWhen: result => result.Outcome == WriteOutcome.Ok);

    /// <summary>Reactivation reopens nothing. Idempotent.</summary>
    public Task<WriteResult> ReactivateSystemAsync(long id, CancellationToken cancellationToken) =>
        db.InTransactionAsync(async (connection, transaction, token) =>
        {
            var isActive = await connection.QuerySingleOrDefaultAsync<bool?>(new CommandDefinition(LockSystemSql, new { Id = id }, transaction, cancellationToken: token));
            if (isActive is null) return WriteResult.NotFound;

            await SetActiveAsync(connection, transaction, id, true, token);
            return WriteResult.Ok(id);
        }, cancellationToken);

    public Task<WriteResult> GrantAsync(
        long systemId, long personId, string account, DateOnly start, string? note, string user, CancellationToken cancellationToken) =>
        db.InTransactionAsync(async (connection, transaction, token) =>
        {
            var systemIsActive = await connection.QuerySingleOrDefaultAsync<bool?>(
                new CommandDefinition(LockSystemSql, new { Id = systemId }, transaction, cancellationToken: token));
            if (systemIsActive is null) return WriteResult.NotFound;

            var person = await connection.QuerySingleOrDefaultAsync<LockedPerson>(
                new CommandDefinition(LockPersonSql, new { Id = personId }, transaction, cancellationToken: token));
            if (person is null) return WriteResult.NotFound;

            if (AccessRules.CheckGrant(systemIsActive.Value, EnumText.Parse<PersonSource>(person.SourceText), person.IsActive, person.IsOffboarded) is { } refusal)
            {
                return WriteResult.Conflict(refusal);
            }

            var overlaps = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
                OverlapSql, new { SystemId = systemId, PersonId = personId, Start = start }, transaction, cancellationToken: token));
            if (overlaps > 0) return WriteResult.Conflict(Overlap);

            var id = await connection.QuerySingleAsync<long>(new CommandDefinition(
                InsertGrantSql,
                new { SystemId = systemId, PersonId = personId, Account = account.Trim(), Start = start, Note = note, User = user, Now = time.GetUtcNow() },
                transaction,
                cancellationToken: token));
            return WriteResult.Ok(id);
        }, cancellationToken, commitWhen: result => result.Outcome == WriteOutcome.Ok);

    public Task<WriteResult> RevokeAsync(long grantId, DateOnly endDate, string? note, string user, CancellationToken cancellationToken) =>
        CloseAsync(grantId, user, cancellationToken, grant =>
            PeriodRules.CheckClose(endDate, grant.StartDate) is { } refusal
                ? (null, refusal)
                : ((endDate, AccessEndReason.Revocation, note), null));

    /// <summary>A correction leaves an empty period [start, start): the access never happened.</summary>
    public Task<WriteResult> CorrectAsync(long grantId, string note, string user, CancellationToken cancellationToken) =>
        CloseAsync(grantId, user, cancellationToken, grant => ((grant.StartDate, AccessEndReason.Correction, note), null));

    private Task SetActiveAsync(SqlConnection connection, SqlTransaction transaction, long id, bool isActive, CancellationToken token) =>
        connection.ExecuteAsync(new CommandDefinition(
            SetSystemActiveSql, new { Id = id, IsActive = isActive, Now = time.GetUtcNow() }, transaction, cancellationToken: token));

    private Task<WriteResult> CloseAsync(
        long grantId,
        string user,
        CancellationToken cancellationToken,
        Func<LockedGrant, ((DateOnly EndDate, AccessEndReason Reason, string? Note)? Close, string? Refusal)> decide) =>
        db.InTransactionAsync(async (connection, transaction, token) =>
        {
            var grant = await connection.QuerySingleOrDefaultAsync<LockedGrant>(
                new CommandDefinition(LockGrantSql, new { Id = grantId }, transaction, cancellationToken: token));
            if (grant is null) return WriteResult.NotFound;
            if (grant.EndDate is not null) return WriteResult.Conflict(AlreadyEnded);

            var (close, refusal) = decide(grant);
            if (refusal is not null) return WriteResult.Conflict(refusal);

            await connection.ExecuteAsync(new CommandDefinition(
                EndGrantSql,
                new { Id = grantId, close!.Value.EndDate, EndReason = EnumText.Of(close.Value.Reason), close.Value.Note, User = user, Now = time.GetUtcNow() },
                transaction,
                cancellationToken: token));
            return WriteResult.Ok(grantId);
        }, cancellationToken, commitWhen: result => result.Outcome == WriteOutcome.Ok);

    private sealed class LockedPerson
    {
        public string SourceText { get; init; } = "";
        public bool IsActive { get; init; }
        public bool IsOffboarded { get; init; }
    }

    private sealed class LockedGrant
    {
        public long Id { get; init; }
        public DateOnly StartDate { get; init; }
        public DateOnly? EndDate { get; init; }
    }
}
