using Dapper;
using Deckard.Core.Assets;
using Deckard.Core.Licenses;
using Deckard.Core.People;
using Microsoft.Data.SqlClient;

namespace Deckard.Infrastructure.Data;

/// <summary>
/// License grants. Append-only: the only UPDATE fills the end of an open grant (constitution III). Writes
/// lock the asset before the license (research R6), the same order the asset status change uses.
/// </summary>
public sealed class LicenseGrants(Db db, TimeProvider time)
{
    public const string AssetNotFound = "Ativo não encontrado.";
    public const string PersonNotFound = "Pessoa não encontrada.";
    public const string AlreadyEnded = "Esta concessão já está encerrada.";
    public const string Overlap = "O período se sobrepõe a outra concessão desta licença ao mesmo alvo.";

    private const string LockAssetSql = "SELECT status FROM asset WITH (UPDLOCK, ROWLOCK) WHERE id = @Id";

    private const string LockLicenseSql = """
        SELECT kind AS kind_text, metric AS metric_text, origin AS origin_text, source AS source_text, is_active
        FROM license WITH (UPDLOCK, ROWLOCK) WHERE id = @Id
        """;

    private const string PersonSql = $"""
        SELECT p.source AS source_text, p.is_active, {AccessGrants.IsOffboardedSql} AS is_offboarded
        FROM person p WITH (UPDLOCK, ROWLOCK) WHERE p.id = @Id
        """;

    private const string AssetGrantHistorySql = """
        SELECT asset_id, end_reason AS end_reason_text FROM license_grant WHERE license_id = @Id AND asset_id IS NOT NULL
        """;

    // Half-open periods; empty periods (corrections) never overlap. An open grant to the same target is
    // left to the unique indexes ux_license_grant_open_*.
    private const string OverlapSql = """
        SELECT COUNT(*) FROM license_grant
        WHERE license_id = @LicenseId
          AND ((@PersonId IS NOT NULL AND person_id = @PersonId) OR (@AssetId IS NOT NULL AND asset_id = @AssetId))
          AND end_date IS NOT NULL AND end_date > start_date
          AND @Start < end_date
        """;

    private const string InsertSql = """
        INSERT INTO license_grant (license_id, person_id, asset_id, units, source, start_date, note, created_by, created_at)
        OUTPUT INSERTED.id
        VALUES (@LicenseId, @PersonId, @AssetId, @Units, 'manual', @Start, @Note, @User, @Now)
        """;

    private const string LockGrantSql = """
        SELECT id, start_date, end_date, source AS source_text FROM license_grant WITH (UPDLOCK, ROWLOCK) WHERE id = @Id
        """;

    private const string EndSql = """
        UPDATE license_grant
        SET end_date = @EndDate, end_reason = @EndReason, closed_by = @User, closed_at = @Now, note = COALESCE(@Note, note)
        WHERE id = @Id AND end_date IS NULL
        """;

    private const string DeactivateOemSql = """
        UPDATE license SET is_active = 0, updated_at = @Now
        WHERE origin = 'oem' AND is_active = 1
          AND id IN (SELECT license_id FROM license_grant WHERE asset_id = @AssetId AND end_date IS NULL)
        """;

    private const string CloseForAssetSql = """
        UPDATE license_grant
        SET end_date = CASE WHEN start_date > @EffectiveDate THEN start_date ELSE @EffectiveDate END,
            end_reason = @EndReason, closed_by = @User, closed_at = @Now
        WHERE asset_id = @AssetId AND end_date IS NULL
        """;

    public Task<WriteResult> GrantAsync(
        long licenseId, long? personId, long? assetId, int? units, DateOnly start, string? note, string user, CancellationToken cancellationToken) =>
        db.InTransactionAsync(async (connection, transaction, token) =>
        {
            Task<T?> Single<T>(string sql, object parameters) =>
                connection.QuerySingleOrDefaultAsync<T>(new CommandDefinition(sql, parameters, transaction, cancellationToken: token));

            // Lock order asset → license → person (research R6 of 003 and 004): the person is always the last
            // row locked, the same order the offboarding completion uses.
            GrantTargetState? target = null;
            if (assetId is { } targetAssetId)
            {
                var status = await Single<string>(LockAssetSql, new { Id = targetAssetId });
                if (status is null) return WriteResult.Conflict(AssetNotFound);
                target = GrantTargetState.Asset(EnumText.Parse<AssetStatus>(status));
            }

            var license = await Single<LockedLicense>(LockLicenseSql, new { Id = licenseId });
            if (license is null) return WriteResult.NotFound;

            if (target is null)
            {
                var person = await Single<PersonState>(PersonSql, new { Id = personId });
                if (person is null) return WriteResult.Conflict(PersonNotFound);
                target = GrantTargetState.Person(EnumText.Parse<PersonSource>(person.SourceText), person.IsActive, person.IsOffboarded);
            }

            var state = new LicenseState(EnumText.Parse<LicenseKind>(license.KindText), EnumText.ParseOrNull<LicenseMetric>(license.MetricText),
                EnumText.Parse<LicenseSource>(license.SourceText), license.IsActive);
            if (LicenseRules.CheckGrant(state, target) is { } refusal) return WriteResult.Conflict(refusal);

            if (assetId is { } boundAssetId)
            {
                var history = (await connection.QueryAsync<AssetGrant>(
                        new CommandDefinition(AssetGrantHistorySql, new { Id = licenseId }, transaction, cancellationToken: token)))
                    .Select(g => (g.AssetId, EnumText.ParseOrNull<GrantEndReason>(g.EndReasonText)))
                    .ToList();
                if (LicenseRules.CheckOemBinding(EnumText.ParseOrNull<LicenseOrigin>(license.OriginText), boundAssetId, history) is { } oemRefusal)
                {
                    return WriteResult.Conflict(oemRefusal);
                }
            }

            var overlaps = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
                OverlapSql, new { LicenseId = licenseId, PersonId = personId, AssetId = assetId, Start = start }, transaction, cancellationToken: token));
            if (overlaps > 0) return WriteResult.Conflict(Overlap);

            var id = await connection.QuerySingleAsync<long>(new CommandDefinition(
                InsertSql,
                new { LicenseId = licenseId, PersonId = personId, AssetId = assetId, Units = units, Start = start, Note = note, User = user, Now = time.GetUtcNow() },
                transaction,
                cancellationToken: token));
            return WriteResult.Ok(id);
        }, cancellationToken, commitWhen: result => result.Outcome == WriteOutcome.Ok);

    /// <summary>Ends a manual grant with the reason "removal".</summary>
    public Task<WriteResult> EndAsync(long grantId, DateOnly endDate, string? note, string user, CancellationToken cancellationToken) =>
        CloseAsync(grantId, user, cancellationToken, grant =>
            PeriodRules.CheckClose(endDate, grant.StartDate) is { } refusal
                ? (null, refusal)
                : ((endDate, GrantEndReason.Removal, note), null));

    /// <summary>A correction leaves an empty period [start, start): the grant never happened.</summary>
    public Task<WriteResult> CorrectAsync(long grantId, string note, string user, CancellationToken cancellationToken) =>
        CloseAsync(grantId, user, cancellationToken, grant => ((grant.StartDate, GrantEndReason.Correction, note), null));

    /// <summary>
    /// Runs inside the asset status change transaction (research R7), after the asset row is locked: ends
    /// every open grant of the asset and deactivates the OEM licenses it held. A grant that started after the
    /// effective date ends on its own start, so the end is never before the start.
    /// </summary>
    public static async Task CloseForAssetAsync(
        SqlConnection connection, SqlTransaction transaction, long assetId, AssetStatus target, DateOnly effectiveDate, string user,
        DateTimeOffset now, CancellationToken cancellationToken)
    {
        var reason = target switch
        {
            AssetStatus.Retired => GrantEndReason.AssetRetired,
            AssetStatus.Lost => GrantEndReason.AssetLost,
            _ => throw new ArgumentOutOfRangeException(nameof(target), target, "Only retired and lost assets end their grants."),
        };

        await connection.ExecuteAsync(new CommandDefinition(
            DeactivateOemSql, new { AssetId = assetId, Now = now }, transaction, cancellationToken: cancellationToken));
        await connection.ExecuteAsync(new CommandDefinition(
            CloseForAssetSql,
            new { AssetId = assetId, EffectiveDate = effectiveDate, EndReason = EnumText.Of(reason), User = user, Now = now },
            transaction,
            cancellationToken: cancellationToken));
    }

    private Task<WriteResult> CloseAsync(
        long grantId,
        string user,
        CancellationToken cancellationToken,
        Func<LockedGrant, ((DateOnly EndDate, GrantEndReason Reason, string? Note)? Close, string? Refusal)> decide) =>
        db.InTransactionAsync(async (connection, transaction, token) =>
        {
            var grant = await connection.QuerySingleOrDefaultAsync<LockedGrant>(
                new CommandDefinition(LockGrantSql, new { Id = grantId }, transaction, cancellationToken: token));
            if (grant is null) return WriteResult.NotFound;
            if (EnumText.Parse<LicenseSource>(grant.SourceText) == LicenseSource.Entra) return WriteResult.Conflict(LicenseRules.EntraManagedBySync);
            if (grant.EndDate is not null) return WriteResult.Conflict(AlreadyEnded);

            var (close, refusal) = decide(grant);
            if (refusal is not null) return WriteResult.Conflict(refusal);

            await connection.ExecuteAsync(new CommandDefinition(
                EndSql,
                new { Id = grantId, close!.Value.EndDate, EndReason = EnumText.Of(close.Value.Reason), close.Value.Note, User = user, Now = time.GetUtcNow() },
                transaction,
                cancellationToken: token));
            return WriteResult.Ok(grantId);
        }, cancellationToken, commitWhen: result => result.Outcome == WriteOutcome.Ok);

    private sealed class PersonState
    {
        public string SourceText { get; init; } = "";
        public bool IsActive { get; init; }
        public bool IsOffboarded { get; init; }
    }

    private sealed class LockedLicense
    {
        public string KindText { get; init; } = "";
        public string? MetricText { get; init; }
        public string? OriginText { get; init; }
        public string SourceText { get; init; } = "";
        public bool IsActive { get; init; }
    }

    private sealed class AssetGrant
    {
        public long AssetId { get; init; }
        public string? EndReasonText { get; init; }
    }

    private sealed class LockedGrant
    {
        public long Id { get; init; }
        public DateOnly StartDate { get; init; }
        public DateOnly? EndDate { get; init; }
        public string SourceText { get; init; } = "";
    }
}
