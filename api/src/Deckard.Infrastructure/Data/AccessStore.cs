using Dapper;
using Deckard.Core.Access;

namespace Deckard.Infrastructure.Data;

public sealed class AccessSystemRow
{
    public long Id { get; init; }
    public string Name { get; init; } = "";
    public string? Description { get; init; }
    public string? Notes { get; init; }
    public bool IsActive { get; init; }
    public int OpenGrantCount { get; init; }
    public DateTimeOffset CreatedAt { get; init; }
    public DateTimeOffset UpdatedAt { get; init; }
}

public sealed class AccessGrantRow
{
    public long Id { get; init; }
    public long SystemId { get; init; }
    public string SystemName { get; init; } = "";
    public long PersonId { get; init; }
    public string PersonName { get; init; } = "";
    public string Account { get; init; } = "";
    public DateOnly StartDate { get; init; }
    public DateOnly? EndDate { get; init; }
    public string? EndReasonText { get; init; }
    public AccessEndReason? EndReason => EnumText.ParseOrNull<AccessEndReason>(EndReasonText);
    public string? Note { get; init; }
    public string CreatedBy { get; init; } = "";
    public DateTimeOffset CreatedAt { get; init; }
    public string? ClosedBy { get; init; }
    public DateTimeOffset? ClosedAt { get; init; }
}

public sealed record AccessSystemDetailRow(AccessSystemRow System, IReadOnlyList<AccessGrantRow> OpenGrants);

/// <summary>Reads of the access catalog and of the accesses of a person (FR-008).</summary>
public sealed class AccessStore(Db db)
{
    private const string SystemColumns = """
        s.id, s.name, s.description, s.notes, s.is_active, s.created_at, s.updated_at,
        (SELECT COUNT(*) FROM access_grant g WHERE g.system_id = s.id AND g.end_date IS NULL) AS open_grant_count
        """;

    private const string ListSystemsSql = $"SELECT {SystemColumns} FROM access_system s ORDER BY s.name";

    private const string GetSystemSql = $"SELECT {SystemColumns} FROM access_system s WHERE s.id = @Id";

    private const string GrantColumns = """
        g.id, g.system_id, s.name AS system_name, g.person_id, p.display_name AS person_name, g.account, g.start_date,
        g.end_date, g.end_reason AS end_reason_text, g.note, g.created_by, g.created_at, g.closed_by, g.closed_at
        FROM access_grant g
        JOIN access_system s ON s.id = g.system_id
        JOIN person p ON p.id = g.person_id
        """;

    private const string OpenGrantsOfSystemSql = $"SELECT {GrantColumns} WHERE g.system_id = @Id AND g.end_date IS NULL ORDER BY p.display_name";

    private const string GrantsOfPersonSql = $"SELECT {GrantColumns} WHERE g.person_id = @Id ORDER BY g.start_date DESC, g.id DESC";

    private const string GrantSql = $"SELECT {GrantColumns} WHERE g.id = @Id";

    private const string PersonExistsSql = "SELECT COUNT(*) FROM person WHERE id = @Id";

    public Task<IReadOnlyList<AccessSystemRow>> ListSystemsAsync(CancellationToken cancellationToken) =>
        db.ReadAsync<IReadOnlyList<AccessSystemRow>>(async (connection, token) =>
            (await connection.QueryAsync<AccessSystemRow>(new CommandDefinition(ListSystemsSql, cancellationToken: token))).AsList(),
            cancellationToken);

    public Task<AccessSystemDetailRow?> GetSystemAsync(long id, CancellationToken cancellationToken) =>
        db.ReadAsync(async (connection, token) =>
        {
            var system = await connection.QuerySingleOrDefaultAsync<AccessSystemRow>(new CommandDefinition(GetSystemSql, new { Id = id }, cancellationToken: token));
            if (system is null) return null;

            var grants = await connection.QueryAsync<AccessGrantRow>(new CommandDefinition(OpenGrantsOfSystemSql, new { Id = id }, cancellationToken: token));
            return new AccessSystemDetailRow(system, grants.AsList());
        }, cancellationToken);

    /// <summary>Open and closed accesses of the person; null when the person does not exist.</summary>
    public Task<IReadOnlyList<AccessGrantRow>?> ListForPersonAsync(long personId, CancellationToken cancellationToken) =>
        db.ReadAsync<IReadOnlyList<AccessGrantRow>?>(async (connection, token) =>
        {
            var exists = await connection.ExecuteScalarAsync<int>(new CommandDefinition(PersonExistsSql, new { Id = personId }, cancellationToken: token));
            if (exists == 0) return null;

            return (await connection.QueryAsync<AccessGrantRow>(new CommandDefinition(GrantsOfPersonSql, new { Id = personId }, cancellationToken: token))).AsList();
        }, cancellationToken);

    public Task<AccessGrantRow?> GetGrantAsync(long id, CancellationToken cancellationToken) =>
        db.ReadAsync(async (connection, token) =>
            await connection.QuerySingleOrDefaultAsync<AccessGrantRow>(new CommandDefinition(GrantSql, new { Id = id }, cancellationToken: token)),
            cancellationToken);
}
