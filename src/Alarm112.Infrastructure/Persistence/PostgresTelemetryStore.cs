using Alarm112.Application.Interfaces;
using Alarm112.Application.Models;
using Npgsql;

namespace Alarm112.Infrastructure.Persistence;

public sealed class PostgresTelemetryStore : ITelemetryStore, IDisposable
{
    private readonly NpgsqlDataSource _dataSource;

    public PostgresTelemetryStore(string connectionString)
        => _dataSource = NpgsqlDataSource.Create(connectionString);

    public async Task AppendAsync(TelemetryEventRecord record, CancellationToken cancellationToken = default)
    {
        await using var command = _dataSource.CreateCommand("""
            insert into telemetry_event_log
                (id, event_name, player_id, session_id, role_id, screen, action_context,
                 success, duration_ms, build_id, payload, consent_granted, created_at_utc)
            values
                (@id, @event_name, @player_id, @session_id, @role_id, @screen, @action_context,
                 @success, @duration_ms, @build_id, @payload::jsonb, @consent_granted, @created_at_utc)
            """);
        command.Parameters.AddWithValue("id", Guid.Parse(record.Id));
        command.Parameters.AddWithValue("event_name", record.EventName);
        AddNullable(command, "player_id", record.PlayerId);
        AddNullable(command, "session_id", record.SessionId);
        AddNullable(command, "role_id", record.Role);
        AddNullable(command, "screen", record.Screen);
        AddNullable(command, "action_context", record.ActionContext);
        AddNullable(command, "success", record.Success);
        AddNullable(command, "duration_ms", record.DurationMs);
        AddNullable(command, "build_id", record.BuildId);
        AddNullable(command, "payload", record.PayloadJson);
        command.Parameters.AddWithValue("consent_granted", record.ConsentGranted);
        command.Parameters.AddWithValue("created_at_utc", record.CreatedAtUtc);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<TelemetryEventRecord>> GetSinceAsync(
        DateTimeOffset fromUtc, DateTimeOffset toUtc, int limit,
        CancellationToken cancellationToken = default)
    {
        var result = new List<TelemetryEventRecord>();
        await using var command = _dataSource.CreateCommand("""
            select id::text, event_name, player_id, session_id, role_id, screen, action_context,
                   success, duration_ms, build_id, payload::text, consent_granted, created_at_utc
            from telemetry_event_log
            where created_at_utc >= @from_utc and created_at_utc <= @to_utc
            order by created_at_utc desc
            limit @limit
            """);
        command.Parameters.AddWithValue("from_utc", fromUtc);
        command.Parameters.AddWithValue("to_utc", toUtc);
        command.Parameters.AddWithValue("limit", Math.Clamp(limit, 1, 5000));
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken)) result.Add(Read(reader));
        return result;
    }

    public async Task<int> DeleteBeforeAsync(DateTimeOffset cutoffUtc, CancellationToken cancellationToken = default)
    {
        await using var command = _dataSource.CreateCommand("delete from telemetry_event_log where created_at_utc < @cutoff_utc");
        command.Parameters.AddWithValue("cutoff_utc", cutoffUtc);
        return await command.ExecuteNonQueryAsync(cancellationToken);
    }

    private static TelemetryEventRecord Read(NpgsqlDataReader reader) => new(
        reader.GetString(0), reader.GetString(1), NullableString(reader, 2), NullableString(reader, 3),
        NullableString(reader, 4), NullableString(reader, 5), NullableString(reader, 6),
        reader.IsDBNull(7) ? null : reader.GetBoolean(7),
        reader.IsDBNull(8) ? null : reader.GetInt32(8), NullableString(reader, 9), NullableString(reader, 10),
        reader.GetBoolean(11), reader.GetFieldValue<DateTimeOffset>(12));

    private static string? NullableString(NpgsqlDataReader reader, int index)
        => reader.IsDBNull(index) ? null : reader.GetString(index);

    private static void AddNullable(NpgsqlCommand command, string name, object? value)
        => command.Parameters.AddWithValue(name, value ?? DBNull.Value);

    public void Dispose() => _dataSource.Dispose();
}
