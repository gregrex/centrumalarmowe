using Alarm112.Application.Interfaces;
using Alarm112.Application.Models;
using Npgsql;

namespace Alarm112.Infrastructure.Persistence;

public sealed class PostgresAdminContentWorkflowStore : IAdminContentWorkflowStore, IDisposable
{
    private readonly NpgsqlDataSource _dataSource;

    public PostgresAdminContentWorkflowStore(string connectionString)
    {
        _dataSource = NpgsqlDataSource.Create(connectionString);
    }

    public async Task<IReadOnlyList<AdminContentVersionRecord>> GetVersionsAsync(string bundleKey, CancellationToken cancellationToken = default)
    {
        var result = new List<AdminContentVersionRecord>();
        await using var command = _dataSource.CreateCommand("""
            select id, bundle_key, revision, payload::text, lifecycle_state, notes, created_by,
                   created_at_utc, reviewed_by, reviewed_at_utc, released_by, released_at_utc, archived_at_utc
            from content_bundle_versions where bundle_key = @bundle order by created_at_utc desc
            """);
        command.Parameters.AddWithValue("bundle", bundleKey);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken)) result.Add(Read(reader));
        return result;
    }

    public async Task<AdminContentVersionRecord?> GetReleasedVersionAsync(string bundleKey, CancellationToken cancellationToken = default)
    {
        await using var command = _dataSource.CreateCommand("""
            select id, bundle_key, revision, payload::text, lifecycle_state, notes, created_by,
                   created_at_utc, reviewed_by, reviewed_at_utc, released_by, released_at_utc, archived_at_utc
            from content_bundle_versions
            where bundle_key = @bundle and lifecycle_state = 'Released'
            order by released_at_utc desc nulls last, created_at_utc desc
            limit 1
            """);
        command.Parameters.AddWithValue("bundle", bundleKey);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        return await reader.ReadAsync(cancellationToken) ? Read(reader) : null;
    }

    public async Task<long> CreateDraftAsync(string bundleKey, string revision, string payloadJson, string? notes,
        string actor, CancellationToken cancellationToken = default)
    {
        await using var command = _dataSource.CreateCommand("""
            insert into content_bundle_versions(bundle_key, revision, payload, lifecycle_state, notes, created_by)
            values (@bundle, @revision, @payload::jsonb, 'Draft', @notes, @actor) returning id
            """);
        command.Parameters.AddWithValue("bundle", bundleKey);
        command.Parameters.AddWithValue("revision", revision);
        command.Parameters.AddWithValue("payload", payloadJson);
        command.Parameters.AddWithValue("notes", (object?)notes ?? DBNull.Value);
        command.Parameters.AddWithValue("actor", actor);
        var id = (long)(await command.ExecuteScalarAsync(cancellationToken) ?? 0L);
        await AuditAsync(id, "draft_created", actor, notes, cancellationToken);
        return id;
    }

    public async Task<bool> TransitionAsync(long versionId, string targetState, string actor, string? notes,
        CancellationToken cancellationToken = default)
    {
        await using var command = _dataSource.CreateCommand("""
            update content_bundle_versions
               set lifecycle_state = @state,
                   notes = coalesce(@notes, notes),
                   reviewed_by = case when @state in ('Playtest','Approved') then @actor else reviewed_by end,
                   reviewed_at_utc = case when @state in ('Playtest','Approved') then now() else reviewed_at_utc end
             where id = @id and lifecycle_state = @expected
            """);
        command.Parameters.AddWithValue("state", targetState);
        command.Parameters.AddWithValue("notes", (object?)notes ?? DBNull.Value);
        command.Parameters.AddWithValue("actor", actor);
        command.Parameters.AddWithValue("id", versionId);
        command.Parameters.AddWithValue("expected", targetState == "Validation" ? "Draft" : targetState == "Playtest" ? "Validation" : "Playtest");
        var changed = await command.ExecuteNonQueryAsync(cancellationToken) == 1;
        if (changed) await AuditAsync(versionId, targetState.ToLowerInvariant(), actor, notes, cancellationToken);
        return changed;
    }

    public async Task<bool> PublishAsync(long versionId, string actor, string? notes, CancellationToken cancellationToken = default)
    {
        await using var connection = await _dataSource.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        await using var archive = new NpgsqlCommand("""
            update content_bundle_versions set lifecycle_state='Archived', archived_at_utc=now()
             where bundle_key = (select bundle_key from content_bundle_versions where id=@id)
               and lifecycle_state='Released'
            """, connection, transaction);
        archive.Parameters.AddWithValue("id", versionId);
        await archive.ExecuteNonQueryAsync(cancellationToken);
        await using var publish = new NpgsqlCommand("""
            update content_bundle_versions set lifecycle_state='Released', notes=coalesce(@notes, notes),
                   released_by=@actor, released_at_utc=now(), archived_at_utc=null
             where id=@id and lifecycle_state='Approved'
            """, connection, transaction);
        publish.Parameters.AddWithValue("notes", (object?)notes ?? DBNull.Value);
        publish.Parameters.AddWithValue("actor", actor);
        publish.Parameters.AddWithValue("id", versionId);
        var changed = await publish.ExecuteNonQueryAsync(cancellationToken) == 1;
        if (changed)
        {
            await using var audit = new NpgsqlCommand("insert into content_bundle_audit(bundle_version_id, action, actor, notes) values (@id, 'published', @actor, @notes)", connection, transaction);
            audit.Parameters.AddWithValue("id", versionId);
            audit.Parameters.AddWithValue("actor", actor);
            audit.Parameters.AddWithValue("notes", (object?)notes ?? DBNull.Value);
            await audit.ExecuteNonQueryAsync(cancellationToken);
        }
        if (changed) await transaction.CommitAsync(cancellationToken);
        else await transaction.RollbackAsync(cancellationToken);
        return changed;
    }

    public async Task<bool> RollbackAsync(long versionId, string actor, string? notes, CancellationToken cancellationToken = default)
    {
        await using var connection = await _dataSource.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        await using var archive = new NpgsqlCommand("""
            update content_bundle_versions set lifecycle_state='Archived', archived_at_utc=now()
             where bundle_key = (select bundle_key from content_bundle_versions where id=@id)
               and lifecycle_state='Released'
            """, connection, transaction);
        archive.Parameters.AddWithValue("id", versionId);
        await archive.ExecuteNonQueryAsync(cancellationToken);
        await using var rollback = new NpgsqlCommand("""
            update content_bundle_versions set lifecycle_state='Released', notes=coalesce(@notes, notes),
                   released_by=@actor, released_at_utc=now(), archived_at_utc=null
             where id=@id and lifecycle_state='Archived'
            """, connection, transaction);
        rollback.Parameters.AddWithValue("notes", (object?)notes ?? DBNull.Value);
        rollback.Parameters.AddWithValue("actor", actor);
        rollback.Parameters.AddWithValue("id", versionId);
        var changed = await rollback.ExecuteNonQueryAsync(cancellationToken) == 1;
        if (changed)
        {
            await using var audit = new NpgsqlCommand("insert into content_bundle_audit(bundle_version_id, action, actor, notes) values (@id, 'rollback', @actor, @notes)", connection, transaction);
            audit.Parameters.AddWithValue("id", versionId);
            audit.Parameters.AddWithValue("actor", actor);
            audit.Parameters.AddWithValue("notes", (object?)notes ?? DBNull.Value);
            await audit.ExecuteNonQueryAsync(cancellationToken);
        }
        if (changed) await transaction.CommitAsync(cancellationToken);
        else await transaction.RollbackAsync(cancellationToken);
        return changed;
    }

    private async Task AuditAsync(long versionId, string action, string actor, string? notes, CancellationToken cancellationToken)
    {
        await using var command = _dataSource.CreateCommand("insert into content_bundle_audit(bundle_version_id, action, actor, notes) values (@id, @action, @actor, @notes)");
        command.Parameters.AddWithValue("id", versionId);
        command.Parameters.AddWithValue("action", action);
        command.Parameters.AddWithValue("actor", actor);
        command.Parameters.AddWithValue("notes", (object?)notes ?? DBNull.Value);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    private static AdminContentVersionRecord Read(NpgsqlDataReader reader) => new(
        reader.GetInt64(0), reader.GetString(1), reader.GetString(2), reader.GetString(3), reader.GetString(4),
        reader.IsDBNull(5) ? null : reader.GetString(5), reader.GetString(6), reader.GetFieldValue<DateTimeOffset>(7),
        reader.IsDBNull(8) ? null : reader.GetString(8), reader.IsDBNull(9) ? null : reader.GetFieldValue<DateTimeOffset>(9),
        reader.IsDBNull(10) ? null : reader.GetString(10), reader.IsDBNull(11) ? null : reader.GetFieldValue<DateTimeOffset>(11),
        reader.IsDBNull(12) ? null : reader.GetFieldValue<DateTimeOffset>(12));

    public void Dispose() => _dataSource.Dispose();
}
