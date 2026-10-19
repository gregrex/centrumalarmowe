using Alarm112.Application.Interfaces;
using Alarm112.Application.Models;
using Npgsql;

namespace Alarm112.Infrastructure.Persistence;

public sealed class PostgresLiveOpsFeedbackStore : ILiveOpsFeedbackStore, IDisposable
{
    private readonly NpgsqlDataSource _dataSource;

    public PostgresLiveOpsFeedbackStore(string connectionString)
        => _dataSource = NpgsqlDataSource.Create(connectionString);

    public async Task<LiveOpsFeedbackRecord> CreateAsync(LiveOpsFeedbackRecord record, CancellationToken cancellationToken = default)
    {
        await using var command = _dataSource.CreateCommand("""
            insert into liveops_feedback
                (build_id, title, severity, description, recommended_action, owner, status, session_id,
                 created_at_utc, updated_at_utc)
            values (@build_id, @title, @severity, @description, @recommended_action, @owner, @status, @session_id,
                    @created_at_utc, @updated_at_utc)
            returning id, created_at_utc, updated_at_utc
            """);
        AddParameters(command, record);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        if (!await reader.ReadAsync(cancellationToken)) throw new InvalidOperationException("Feedback insert returned no row.");
        return record with { Id = reader.GetInt64(0), CreatedAtUtc = reader.GetFieldValue<DateTimeOffset>(1), UpdatedAtUtc = reader.GetFieldValue<DateTimeOffset>(2) };
    }

    public async Task<IReadOnlyList<LiveOpsFeedbackRecord>> ListAsync(
        string? buildId, string? status, int limit, CancellationToken cancellationToken = default)
    {
        var result = new List<LiveOpsFeedbackRecord>();
        await using var command = _dataSource.CreateCommand("""
            select id, build_id, title, severity, description, recommended_action, owner, status, session_id,
                   created_at_utc, updated_at_utc
            from liveops_feedback
            where (cast(@build_id as varchar) is null or build_id = @build_id)
              and (cast(@status as varchar) is null or status = @status)
            order by updated_at_utc desc
            limit @limit
            """);
        command.Parameters.Add(new NpgsqlParameter("build_id", NpgsqlTypes.NpgsqlDbType.Varchar)
        {
            Value = (object?)buildId ?? DBNull.Value
        });
        command.Parameters.Add(new NpgsqlParameter("status", NpgsqlTypes.NpgsqlDbType.Varchar)
        {
            Value = (object?)status ?? DBNull.Value
        });
        command.Parameters.AddWithValue("limit", Math.Clamp(limit, 1, 500));
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken)) result.Add(Read(reader));
        return result;
    }

    public async Task<LiveOpsFeedbackRecord?> UpdateAsync(
        long id, LiveOpsFeedbackRecord update, CancellationToken cancellationToken = default)
    {
        await using var command = _dataSource.CreateCommand("""
            update liveops_feedback
            set severity=@severity, description=@description, recommended_action=@recommended_action,
                owner=@owner, status=@status, updated_at_utc=@updated_at_utc
            where id=@id
            returning id, build_id, title, severity, description, recommended_action, owner, status, session_id,
                      created_at_utc, updated_at_utc
            """);
        command.Parameters.AddWithValue("id", id);
        command.Parameters.AddWithValue("severity", update.Severity);
        command.Parameters.AddWithValue("description", update.Description);
        command.Parameters.AddWithValue("recommended_action", update.RecommendedAction);
        command.Parameters.AddWithValue("owner", update.Owner);
        command.Parameters.AddWithValue("status", update.Status);
        command.Parameters.AddWithValue("updated_at_utc", update.UpdatedAtUtc);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        return await reader.ReadAsync(cancellationToken) ? Read(reader) : null;
    }

    private static void AddParameters(NpgsqlCommand command, LiveOpsFeedbackRecord record)
    {
        command.Parameters.AddWithValue("build_id", record.BuildId);
        command.Parameters.AddWithValue("title", record.Title);
        command.Parameters.AddWithValue("severity", record.Severity);
        command.Parameters.AddWithValue("description", record.Description);
        command.Parameters.AddWithValue("recommended_action", record.RecommendedAction);
        command.Parameters.AddWithValue("owner", record.Owner);
        command.Parameters.AddWithValue("status", record.Status);
        command.Parameters.AddWithValue("session_id", (object?)record.SessionId ?? DBNull.Value);
        command.Parameters.AddWithValue("created_at_utc", record.CreatedAtUtc);
        command.Parameters.AddWithValue("updated_at_utc", record.UpdatedAtUtc);
    }

    private static LiveOpsFeedbackRecord Read(NpgsqlDataReader reader) => new(
        reader.GetInt64(0), reader.GetString(1), reader.GetString(2), reader.GetString(3), reader.GetString(4),
        reader.GetString(5), reader.GetString(6), reader.GetString(7), reader.IsDBNull(8) ? null : reader.GetString(8),
        reader.GetFieldValue<DateTimeOffset>(9), reader.GetFieldValue<DateTimeOffset>(10));

    public void Dispose() => _dataSource.Dispose();
}
