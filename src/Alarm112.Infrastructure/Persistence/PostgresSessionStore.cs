using System.Text.Json;
using Alarm112.Application.Interfaces;
using Alarm112.Contracts;
using Microsoft.Extensions.Logging;
using Npgsql;

namespace Alarm112.Infrastructure.Persistence;

/// <summary>
/// PostgreSQL-backed session store using a dedicated <c>session_snapshots</c> table.
/// The DDL <c>sessions</c> table stores game-session metadata — this store writes
/// runtime JSON blobs to a separate table to avoid schema conflicts.
/// </summary>
public sealed class PostgresSessionStore : ISessionStore, IDisposable
{
    private readonly NpgsqlDataSource _dataSource;
    private readonly ILogger<PostgresSessionStore> _logger;
    private static readonly JsonSerializerOptions _json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = false
    };

    public PostgresSessionStore(string connectionString, ILogger<PostgresSessionStore> logger)
    {
        _logger = logger;
        _dataSource = NpgsqlDataSource.Create(connectionString);
        EnsureTableExists();
    }

    /// <summary>Pobiera autorytatywny snapshot sesji z PostgreSQL.</summary>
    /// <param name="sessionId">Identyfikator sesji.</param>
    /// <returns>Snapshot sesji lub <c>null</c> jeśli sesja nie istnieje.</returns>
    public SessionSnapshotDto? TryGet(string sessionId)
    {
        using var cmd = _dataSource.CreateCommand(
            "SELECT snapshot FROM session_snapshots WHERE session_id = @id LIMIT 1");
        cmd.Parameters.AddWithValue("id", sessionId);
        using var reader = cmd.ExecuteReader();
        if (reader.Read())
        {
            var json = reader.GetString(0);
            return JsonSerializer.Deserialize<SessionSnapshotDto>(json, _json)!;
        }
        return null;
    }

    /// <summary>
    /// Pobiera snapshot sesji lub tworzy nowy przez <paramref name="factory"/> jeśli nie istnieje.
    /// Nowy snapshot jest natychmiast zapisywany do PostgreSQL. Błąd bazy nie jest
    /// zastępowany lokalnym cache'em, ponieważ taki sukces byłby nietrwały.
    /// </summary>
    /// <param name="sessionId">Identyfikator sesji.</param>
    /// <param name="factory">Delegat tworzący nowy snapshot gdy brak w bazie.</param>
    /// <returns>Istniejący lub nowo utworzony snapshot sesji.</returns>
    public SessionSnapshotDto GetOrAdd(string sessionId, Func<string, SessionSnapshotDto> factory)
    {
        using var connection = _dataSource.OpenConnection();
        using var transaction = connection.BeginTransaction();

        // Serialize GetOrAdd calls for the same ID across API nodes. A 32-bit
        // hash collision only serializes unrelated IDs; it cannot merge their rows.
        using (var lockCommand = connection.CreateCommand())
        {
            lockCommand.Transaction = transaction;
            lockCommand.CommandText = "SELECT pg_advisory_xact_lock(hashtext(@id))";
            lockCommand.Parameters.AddWithValue("id", sessionId);
            lockCommand.ExecuteNonQuery();
        }

        using (var selectCommand = connection.CreateCommand())
        {
            selectCommand.Transaction = transaction;
            selectCommand.CommandText = "SELECT snapshot FROM session_snapshots WHERE session_id = @id LIMIT 1";
            selectCommand.Parameters.AddWithValue("id", sessionId);
            using var reader = selectCommand.ExecuteReader();
            if (reader.Read())
            {
                var existing = JsonSerializer.Deserialize<SessionSnapshotDto>(reader.GetString(0), _json)!;
                reader.Close();
                transaction.Commit();
                return existing;
            }
        }

        var newSnapshot = factory(sessionId);
        var json = JsonSerializer.Serialize(newSnapshot, _json);
        using (var insertCommand = connection.CreateCommand())
        {
            insertCommand.Transaction = transaction;
            insertCommand.CommandText =
                "INSERT INTO session_snapshots (session_id, snapshot, updated_at) VALUES (@id, @snap::jsonb, now())";
            insertCommand.Parameters.AddWithValue("id", sessionId);
            insertCommand.Parameters.AddWithValue("snap", json);
            insertCommand.ExecuteNonQuery();
        }

        transaction.Commit();
        return newSnapshot;
    }

    /// <summary>
    /// Zapisuje snapshot sesji do PostgreSQL (UPSERT). Błąd zapisu propaguje się do
    /// wywołującego; cache in-process nie może udawać trwałego zapisu.
    /// </summary>
    /// <param name="snapshot">Snapshot sesji do zapisania.</param>
    public void Save(SessionSnapshotDto snapshot)
    {
        var json = JsonSerializer.Serialize(snapshot, _json);
        using var cmd = _dataSource.CreateCommand(
            """
            INSERT INTO session_snapshots (session_id, snapshot, updated_at)
            VALUES (@id, @snap::jsonb, now())
            ON CONFLICT (session_id) DO UPDATE
              SET snapshot   = EXCLUDED.snapshot,
                  updated_at = EXCLUDED.updated_at
            """);
        cmd.Parameters.AddWithValue("id", snapshot.SessionId);
        cmd.Parameters.AddWithValue("snap", json);
        cmd.ExecuteNonQuery();
    }

    /// <summary>Zwraca identyfikatory sesji zmienianych w ciągu ostatnich 2 godzin.</summary>
    public IReadOnlyList<string> GetActiveSessionIds()
    {
        var ids = new List<string>();
        using var cmd = _dataSource.CreateCommand(
            "SELECT session_id FROM session_snapshots WHERE updated_at > now() - INTERVAL '2 hours'");
        using var reader = cmd.ExecuteReader();
        while (reader.Read()) ids.Add(reader.GetString(0));
        return ids;
    }

    /// <summary>Sprawdza połączenie z PostgreSQL oraz dostępność tabeli sesji i wymaganych kolumn.</summary>
    /// <param name="error">Komunikat błędu połączenia lub <c>null</c> jeśli sukces.</param>
    /// <returns><c>true</c> jeśli baza jest osiągalna; <c>false</c> w przeciwnym razie.</returns>
    public bool CanConnect(out string? error)
    {
        try
        {
            using var cmd = _dataSource.CreateCommand(
                "SELECT session_id, snapshot, updated_at FROM session_snapshots LIMIT 0");
            _ = cmd.ExecuteScalar();
            error = null;
            return true;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "PostgresSessionStore.CanConnect: DB connectivity check failed");
            error = ex.Message;
            return false;
        }
    }

    private void EnsureTableExists()
    {
        try
        {
            using var cmd = _dataSource.CreateCommand(
                """
                CREATE TABLE IF NOT EXISTS session_snapshots (
                    session_id  TEXT PRIMARY KEY,
                    snapshot    JSONB NOT NULL,
                    updated_at  TIMESTAMPTZ NOT NULL DEFAULT now()
                );
                CREATE INDEX IF NOT EXISTS idx_session_snapshots_updated ON session_snapshots(updated_at);
                """);
            cmd.ExecuteNonQuery();
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "PostgresSessionStore: could not ensure session_snapshots table (may already exist)");
        }
    }

    public void Dispose() => _dataSource.Dispose();

    /// <summary>Usuwa sesję z PostgreSQL.</summary>
    public bool Remove(string sessionId)
    {
        using var conn = _dataSource.OpenConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "DELETE FROM session_snapshots WHERE session_id = @id";
        cmd.Parameters.AddWithValue("id", sessionId);
        return cmd.ExecuteNonQuery() > 0;
    }
}
