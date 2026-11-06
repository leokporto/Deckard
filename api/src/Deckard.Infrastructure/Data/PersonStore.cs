using Dapper;
using Deckard.Core.Assets;
using Deckard.Core.People;
using Deckard.Core.Sync;
using Microsoft.Data.SqlClient;

namespace Deckard.Infrastructure.Data;

public sealed class PersonRow
{
    public long Id { get; init; }
    public string SourceText { get; init; } = "";
    public PersonSource Source => EnumText.Parse<PersonSource>(SourceText);
    public Guid? EntraObjectId { get; init; }
    public string DisplayName { get; init; } = "";
    public string? Email { get; init; }
    public string? JobTitle { get; init; }
    public string? Department { get; init; }
    public string? Phone { get; init; }
    public bool? AccountEnabled { get; init; }
    public bool IsActive { get; init; }
    public string? Notes { get; init; }
    public DateTimeOffset CreatedAt { get; init; }
    public DateTimeOffset UpdatedAt { get; init; }
    public int OpenAssetCount { get; init; }
    public DateOnly? OffboardedOn { get; init; }
    public long? OpenOffboardingId { get; init; }

    public PersonFields Fields => new(DisplayName, Email, JobTitle, Department, Phone, Notes);
}

public sealed class PersonAssetRow
{
    public long AssignmentId { get; init; }
    public long AssetId { get; init; }
    public string AssetTag { get; init; } = "";
    public string AssetTypeText { get; init; } = "";
    public AssetType AssetType => EnumText.Parse<AssetType>(AssetTypeText);
    public string? Model { get; init; }
    public string StatusText { get; init; } = "";
    public AssetStatus Status => EnumText.Parse<AssetStatus>(StatusText);
    public DateOnly StartDate { get; init; }
    public DateOnly? EndDate { get; init; }
    public string? EndReasonText { get; init; }
    public AssignmentEndReason? EndReason => EnumText.ParseOrNull<AssignmentEndReason>(EndReasonText);
}

public sealed class PreviousHolderRow
{
    public long AssetId { get; init; }
    public long PersonId { get; init; }
    public string DisplayName { get; init; } = "";
    public DateOnly StartDate { get; init; }
    public DateOnly EndDate { get; init; }
}

public sealed record PersonAssets(
    IReadOnlyList<PersonAssetRow> Current,
    ILookup<long, PreviousHolderRow> PreviousHoldersByAsset,
    IReadOnlyList<PersonAssetRow> Past);

public sealed class PersonStore(Db db, TimeProvider time)
{
    private const string PersonExistsSql = "SELECT COUNT(*) FROM person WHERE id = @Id";

    private const string PersonAssignmentsSql = """
        SELECT aa.id AS assignment_id, a.id AS asset_id, a.asset_tag, a.type AS asset_type_text, a.model,
               a.status AS status_text, aa.start_date, aa.end_date, aa.end_reason AS end_reason_text
        FROM asset_assignment aa
        JOIN asset a ON a.id = aa.asset_id
        WHERE aa.person_id = @Id
          AND (aa.end_date IS NULL OR aa.end_reason <> 'correction')
        ORDER BY aa.start_date DESC
        """;

    // Closed assignments of the person's current assets, excluding corrections (FR-029).
    private const string PreviousHoldersSql = """
        SELECT aa.asset_id, aa.person_id, p.display_name, aa.start_date, aa.end_date
        FROM asset_assignment aa
        JOIN person p ON p.id = aa.person_id
        WHERE aa.asset_id IN @AssetIds
          AND aa.end_date IS NOT NULL
          AND aa.end_reason <> 'correction'
        ORDER BY aa.start_date DESC
        """;
    // Offboarded = a completed offboarding not reinstated; at most one of each by the filtered unique indexes (research R2).
    private const string SelectPerson = """
        SELECT p.id, p.source AS source_text, p.entra_object_id, p.display_name, p.email, p.job_title, p.department,
               p.phone, p.account_enabled, p.is_active, p.notes, p.created_at, p.updated_at,
               (SELECT COUNT(*) FROM asset_assignment a WHERE a.person_id = p.id AND a.end_date IS NULL) AS open_asset_count,
               done.effective_date AS offboarded_on, open_o.id AS open_offboarding_id
        FROM person p
        OUTER APPLY (SELECT o.effective_date FROM offboarding o
                     WHERE o.person_id = p.id AND o.status = 'completed' AND o.reinstated_at IS NULL) done
        OUTER APPLY (SELECT o.id FROM offboarding o WHERE o.person_id = p.id AND o.status = 'open') open_o
        """;

    private const string ListSql = SelectPerson + " ORDER BY p.display_name";
    private const string GetSql = SelectPerson + " WHERE p.id = @Id";

    private const string InsertManualSql = """
        INSERT INTO person (source, display_name, email, job_title, department, phone, notes, created_at, updated_at)
        OUTPUT INSERTED.id
        VALUES ('manual', @DisplayName, @Email, @JobTitle, @Department, @Phone, @Notes, @Now, @Now)
        """;

    private const string UpdateSql = """
        UPDATE person
        SET display_name = @DisplayName, email = @Email, job_title = @JobTitle, department = @Department,
            phone = @Phone, notes = @Notes, updated_at = @Now
        WHERE id = @Id
        """;

    private const string SetActiveSql = "UPDATE person SET is_active = @IsActive, updated_at = @Now WHERE id = @Id";

    private const string ListForSyncSql = """
        SELECT id, source AS source_text, entra_object_id, display_name, email, job_title, department, account_enabled
        FROM person
        """;

    private const string InsertFromEntraSql = """
        INSERT INTO person (source, entra_object_id, display_name, email, job_title, department, account_enabled, created_at, updated_at)
        VALUES ('entra', @ObjectId, @DisplayName, @Email, @JobTitle, @Department, @AccountEnabled, @Now, @Now)
        """;

    // Only the mirrored fields; source/entra_object_id change when a contractor gets an Entra account.
    // Never touches asset_assignment (FR-005).
    private const string ApplySyncUpdateSql = """
        UPDATE person
        SET source = 'entra', entra_object_id = @EntraObjectId, display_name = @DisplayName, email = @Email,
            job_title = @JobTitle, department = @Department, account_enabled = @AccountEnabled, updated_at = @Now
        WHERE id = @PersonId
        """;

    public Task<IReadOnlyList<PersonRow>> ListAsync(CancellationToken cancellationToken) =>
        db.ReadAsync<IReadOnlyList<PersonRow>>(async (connection, token) =>
            (await connection.QueryAsync<PersonRow>(new CommandDefinition(ListSql, cancellationToken: token))).AsList(),
            cancellationToken);

    public Task<PersonRow?> GetAsync(long id, CancellationToken cancellationToken) =>
        db.ReadAsync((connection, token) =>
            connection.QuerySingleOrDefaultAsync<PersonRow>(new CommandDefinition(GetSql, new { Id = id }, cancellationToken: token)),
            cancellationToken);

    /// <summary>Null when the person does not exist.</summary>
    public Task<PersonAssets?> GetAssetsAsync(long personId, CancellationToken cancellationToken) =>
        db.ReadAsync<PersonAssets?>(async (connection, token) =>
        {
            if (await connection.ExecuteScalarAsync<int>(new CommandDefinition(PersonExistsSql, new { Id = personId }, cancellationToken: token)) == 0)
            {
                return null;
            }

            var assignments = (await connection.QueryAsync<PersonAssetRow>(
                new CommandDefinition(PersonAssignmentsSql, new { Id = personId }, cancellationToken: token))).AsList();
            var current = assignments.Where(a => a.EndDate is null).ToList();
            var past = assignments.Where(a => a.EndDate is not null).ToList();

            var previous = current.Count == 0
                ? []
                : (await connection.QueryAsync<PreviousHolderRow>(new CommandDefinition(
                    PreviousHoldersSql,
                    new { AssetIds = current.Select(a => a.AssetId).ToArray() },
                    cancellationToken: token))).AsList();

            return new PersonAssets(current, previous.ToLookup(h => h.AssetId), past);
        }, cancellationToken);

    public static async Task<IReadOnlyList<SyncPerson>> ListForSyncAsync(SqlConnection connection, SqlTransaction transaction, CancellationToken token)
    {
        var rows = await connection.QueryAsync<PersonRow>(new CommandDefinition(ListForSyncSql, transaction: transaction, cancellationToken: token));
        return rows
            .Select(p => new SyncPerson(p.Id, p.Source, p.EntraObjectId, p.DisplayName, p.Email, p.JobTitle, p.Department, p.AccountEnabled))
            .ToList();
    }

    public static async Task ApplySyncPlanAsync(SyncPlan plan, DateTimeOffset now, SqlConnection connection, SqlTransaction transaction, CancellationToken token)
    {
        foreach (var user in plan.Creates)
        {
            await connection.ExecuteAsync(new CommandDefinition(InsertFromEntraSql, new
            {
                user.ObjectId,
                user.DisplayName,
                Email = user.Mail ?? user.UserPrincipalName,
                user.JobTitle,
                user.Department,
                user.AccountEnabled,
                Now = now,
            }, transaction, cancellationToken: token));
        }

        foreach (var update in plan.Updates)
        {
            await connection.ExecuteAsync(new CommandDefinition(ApplySyncUpdateSql, new
            {
                update.PersonId,
                update.EntraObjectId,
                update.DisplayName,
                update.Email,
                update.JobTitle,
                update.Department,
                update.AccountEnabled,
                Now = now,
            }, transaction, cancellationToken: token));
        }
    }

    public Task<long> InsertManualAsync(PersonFields fields, CancellationToken cancellationToken) =>
        db.InTransactionAsync((connection, transaction, token) =>
            connection.QuerySingleAsync<long>(new CommandDefinition(
                InsertManualSql,
                Parameters(fields, id: null),
                transaction,
                cancellationToken: token)),
            cancellationToken);

    public Task UpdateAsync(long id, PersonFields fields, CancellationToken cancellationToken) =>
        db.InTransactionAsync((connection, transaction, token) =>
            connection.ExecuteAsync(new CommandDefinition(UpdateSql, Parameters(fields, id), transaction, cancellationToken: token)),
            cancellationToken);

    public Task SetActiveAsync(long id, bool isActive, CancellationToken cancellationToken) =>
        db.InTransactionAsync((connection, transaction, token) =>
            connection.ExecuteAsync(new CommandDefinition(
                SetActiveSql,
                new { Id = id, IsActive = isActive, Now = time.GetUtcNow() },
                transaction,
                cancellationToken: token)),
            cancellationToken);

    private object Parameters(PersonFields fields, long? id) => new
    {
        Id = id,
        DisplayName = fields.DisplayName.Trim(),
        Email = Clean(fields.Email),
        JobTitle = Clean(fields.JobTitle),
        Department = Clean(fields.Department),
        Phone = Clean(fields.Phone),
        Notes = Clean(fields.Notes),
        Now = time.GetUtcNow(),
    };

    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
