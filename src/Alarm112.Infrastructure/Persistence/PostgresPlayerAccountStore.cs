using Alarm112.Application.Interfaces;
using Alarm112.Application.Models;
using Npgsql;

namespace Alarm112.Infrastructure.Persistence;

/// <summary>
/// PostgreSQL store kont graczy. Unikalnosc nazwy usera pilnuje indeks
/// uq_player_accounts_username, a kolizja w wyScigu jest tlumaczona na wyjatek
/// InvalidOperationException, tak jak w wariancie pamieciowym.
/// </summary>
public sealed class PostgresPlayerAccountStore : IPlayerAccountStore, IDisposable
{
    private const string AccountColumns =
        "account_id, username, display_name, password_hash, created_at_utc, last_login_at_utc";

    private readonly NpgsqlDataSource _dataSource;

    public PostgresPlayerAccountStore(string connectionString)
    {
        _dataSource = NpgsqlDataSource.Create(connectionString);
        EnsureTables();
    }

    /// <inheritdoc />
    public async Task<PlayerAccount?> FindByUsernameAsync(string username, CancellationToken cancellationToken = default)
    {
        var normalized = (username ?? string.Empty).Trim().ToLowerInvariant();
        if (normalized.Length == 0)
            return null;

        await using var command = _dataSource.CreateCommand(
            "SELECT " + AccountColumns + " FROM player_accounts WHERE username = @username LIMIT 1");
        command.Parameters.AddWithValue("username", normalized);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        return await ReadAccountAsync(reader, cancellationToken);
    }

    /// <inheritdoc />
    public async Task<PlayerAccount?> FindByAccountIdAsync(string accountId, CancellationToken cancellationToken = default)
    {
        var key = (accountId ?? string.Empty).Trim();
        if (key.Length == 0)
            return null;

        await using var command = _dataSource.CreateCommand(
            "SELECT " + AccountColumns + " FROM player_accounts WHERE account_id = @account_id LIMIT 1");
        command.Parameters.AddWithValue("account_id", key);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        return await ReadAccountAsync(reader, cancellationToken);
    }

    /// <inheritdoc />
    public async Task<PlayerAccount> CreateAsync(PlayerAccount account, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(account);

        await using var command = _dataSource.CreateCommand(
            "INSERT INTO player_accounts (" +
            "account_id, username, display_name, password_hash, created_at_utc, last_login_at_utc, audit_data) " +
            "VALUES (" +
            "@account_id, @username, @display_name, @password_hash, @created_at_utc, @last_login_at_utc, @audit_data::jsonb) " +
            "ON CONFLICT (account_id) DO NOTHING " +
            "RETURNING " + AccountColumns);

        command.Parameters.AddWithValue("account_id", account.AccountId);
        command.Parameters.AddWithValue("username", account.Username);
        command.Parameters.AddWithValue("display_name", account.DisplayName);
        command.Parameters.AddWithValue("password_hash", account.PasswordHash);
        command.Parameters.AddWithValue("created_at_utc", account.CreatedAtUtc.UtcDateTime);
        command.Parameters.AddWithValue("last_login_at_utc", (object?)account.LastLoginAtUtc?.UtcDateTime ?? DBNull.Value);
        command.Parameters.AddWithValue("audit_data", BuildAudit(account));

        try
        {
            await using var reader = await command.ExecuteReaderAsync(cancellationToken);
            var stored = await ReadAccountAsync(reader, cancellationToken);
            if (stored is null)
                throw new InvalidOperationException("Player account already exists.");
            return stored;
        }
        catch (PostgresException exception) when (exception.SqlState == "23505")
        {
            // Unique violation na uq_player_accounts_username zamyka wyScig rejestracji.
            throw new InvalidOperationException("Player account already exists.", exception);
        }
    }

    /// <inheritdoc />
    public async Task MarkLoginAsync(string accountId, DateTimeOffset whenUtc, CancellationToken cancellationToken = default)
    {
        var key = (accountId ?? string.Empty).Trim();
        if (key.Length == 0)
            return;

        await using var command = _dataSource.CreateCommand(
            """
            UPDATE player_accounts
            SET last_login_at_utc = @last_login_at_utc,
                audit_data = audit_data || jsonb_build_object('lastLoginSource', @source)
            WHERE account_id = @account_id
            """);
        command.Parameters.AddWithValue("last_login_at_utc", whenUtc.UtcDateTime);
        command.Parameters.AddWithValue("source", "login");
        command.Parameters.AddWithValue("account_id", key);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    /// <inheritdoc />
    public void Dispose() => _dataSource.Dispose();

    private static string BuildAudit(PlayerAccount account) =>
        "{\"source\":\"register\",\"createdAtUtc\":\"" + account.CreatedAtUtc.ToString("O") + "\"}";

    private static async Task<PlayerAccount?> ReadAccountAsync(NpgsqlDataReader reader, CancellationToken cancellationToken)
    {
        if (!await reader.ReadAsync(cancellationToken))
            return null;

        return new PlayerAccount(
            reader.GetString(0),
            reader.GetString(1),
            reader.GetString(2),
            reader.GetString(3),
            new DateTimeOffset(reader.GetFieldValue<DateTime>(4), TimeSpan.Zero),
            reader.IsDBNull(5) ? null : new DateTimeOffset(reader.GetFieldValue<DateTime>(5), TimeSpan.Zero));
    }

    private void EnsureTables()
    {
        using var command = _dataSource.CreateCommand(
            """
            CREATE TABLE IF NOT EXISTS player_accounts (
                account_id VARCHAR(64) PRIMARY KEY,
                username VARCHAR(32) NOT NULL,
                display_name VARCHAR(64) NOT NULL,
                password_hash VARCHAR(200) NOT NULL,
                created_at_utc TIMESTAMPTZ NOT NULL,
                last_login_at_utc TIMESTAMPTZ NULL,
                audit_data JSONB NOT NULL,
                CONSTRAINT ck_player_accounts_username CHECK (
                    username = lower(username)
                    AND char_length(username) BETWEEN 3 AND 32
                    AND username ~ '^[a-z0-9._-]+$'
                ),
                CONSTRAINT ck_player_accounts_display_name CHECK (char_length(display_name) BETWEEN 1 AND 64),
                CONSTRAINT ck_player_accounts_password_hash CHECK (
                    password_hash LIKE 'pbkdf2$%'
                    AND char_length(password_hash) BETWEEN 20 AND 200
                )
            );
            CREATE UNIQUE INDEX IF NOT EXISTS uq_player_accounts_username ON player_accounts (username);
            CREATE INDEX IF NOT EXISTS ix_player_accounts_last_login
                ON player_accounts (last_login_at_utc)
                WHERE last_login_at_utc IS NOT NULL;
            """);
        command.ExecuteNonQuery();
    }
}
