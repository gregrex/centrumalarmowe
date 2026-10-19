using Alarm112.Application.Interfaces;
using Alarm112.Application.Models;
using Npgsql;

namespace Alarm112.Infrastructure.Persistence;

/// <summary>
/// PostgreSQL store prób i grantów. SSV oraz utworzenie grantu są wykonywane w jednej
/// transakcji z blokadą próby i unikalnym indeksem transaction_id.
/// </summary>
public sealed class PostgresRewardedAdStore : IRewardedAdStore, IDisposable
{
    private readonly NpgsqlDataSource _dataSource;

    public PostgresRewardedAdStore(string connectionString)
    {
        _dataSource = NpgsqlDataSource.Create(connectionString);
        EnsureTables();
    }

    public async Task<AdRewardAttempt> CreateAttemptAsync(AdRewardAttempt attempt, string customData, CancellationToken cancellationToken = default)
    {
        await using var command = _dataSource.CreateCommand(
            """
            INSERT INTO ad_reward_attempts (
                id, user_id, anonymous_installation_id, content_key, platform, ad_unit_id, status,
                created_at_utc, expires_at_utc, custom_data_nonce_hash, expected_reward_type,
                expected_reward_amount, reward_unlock_duration_minutes, reward_unlock_usage_limit,
                client_app_version, device_installation_id_hash)
            VALUES (@id, @user_id, @anonymous_installation_id, @content_key, @platform, @ad_unit_id, @status,
                @created_at_utc, @expires_at_utc, @custom_data_nonce_hash, @expected_reward_type,
                @expected_reward_amount, @reward_unlock_duration_minutes, @reward_unlock_usage_limit,
                @client_app_version, @device_installation_id_hash)
            """);
        AddAttemptParameters(command, attempt);
        await command.ExecuteNonQueryAsync(cancellationToken);
        return attempt;
    }

    public async Task<AdRewardAttempt?> GetAttemptAsync(string attemptId, CancellationToken cancellationToken = default)
    {
        await using var command = _dataSource.CreateCommand(AttemptSelect + " WHERE id = @id");
        command.Parameters.AddWithValue("id", attemptId);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        return await ReadAttemptAsync(reader, cancellationToken);
    }

    public async Task<AdRewardAttempt?> FindAttemptByCustomDataHashAsync(string customDataHash, CancellationToken cancellationToken = default)
    {
        await using var command = _dataSource.CreateCommand(AttemptSelect + " WHERE custom_data_nonce_hash = @hash");
        command.Parameters.AddWithValue("hash", customDataHash);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        return await ReadAttemptAsync(reader, cancellationToken);
    }

    public async Task<AdRewardAttempt?> MarkClientRewardReportedAsync(string attemptId, DateTimeOffset now, CancellationToken cancellationToken = default)
    {
        await using var connection = await _dataSource.OpenConnectionAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText =
            """
            UPDATE ad_reward_attempts
            SET status = 'ClientRewardReported', client_reward_reported_at_utc = @now
            WHERE id = @id AND expires_at_utc > @now
              AND status NOT IN ('Cancelled', 'Expired', 'Failed', 'Rejected', 'Consumed', 'AccessGranted')
            """;
        command.Parameters.AddWithValue("id", attemptId);
        command.Parameters.AddWithValue("now", now);
        await command.ExecuteNonQueryAsync(cancellationToken);
        return await GetAttemptAsync(attemptId, cancellationToken);
    }

    public async Task<AdRewardAttempt?> CancelAttemptAsync(string attemptId, DateTimeOffset now, CancellationToken cancellationToken = default)
    {
        await using var connection = await _dataSource.OpenConnectionAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText =
            """
            UPDATE ad_reward_attempts
            SET status = 'Cancelled'
            WHERE id = @id AND status NOT IN ('Cancelled', 'Expired', 'Failed', 'Rejected', 'Consumed', 'AccessGranted')
            """;
        command.Parameters.AddWithValue("id", attemptId);
        await command.ExecuteNonQueryAsync(cancellationToken);
        return await GetAttemptAsync(attemptId, cancellationToken);
    }

    public async Task<RewardedAdSsvResult> ProcessVerifiedSsvAsync(
        AdMobSsvCallback callback,
        string customDataHash,
        DateTimeOffset now,
        string auditData,
        CancellationToken cancellationToken = default)
    {
        await using var connection = await _dataSource.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

        await using var attemptCommand = connection.CreateCommand();
        attemptCommand.Transaction = transaction;
        attemptCommand.CommandText = AttemptSelect + " WHERE custom_data_nonce_hash = @hash FOR UPDATE";
        attemptCommand.Parameters.AddWithValue("hash", customDataHash);
        await using var reader = await attemptCommand.ExecuteReaderAsync(cancellationToken);
        var attempt = await ReadAttemptAsync(reader, cancellationToken);
        await reader.DisposeAsync();
        if (attempt is null)
        {
            await transaction.RollbackAsync(cancellationToken);
            return new(false, false, "attempt_not_found");
        }

        await using var duplicateCommand = connection.CreateCommand();
        duplicateCommand.Transaction = transaction;
        duplicateCommand.CommandText = "SELECT id FROM content_access_grants WHERE admob_transaction_id = @transaction_id LIMIT 1";
        duplicateCommand.Parameters.AddWithValue("transaction_id", callback.TransactionId!);
        var duplicateGrantId = await duplicateCommand.ExecuteScalarAsync(cancellationToken) as string;
        if (!string.IsNullOrWhiteSpace(duplicateGrantId))
        {
            await transaction.CommitAsync(cancellationToken);
            return new(true, true, "duplicate", attempt.Id, duplicateGrantId);
        }

        if (attempt.ExpiresAtUtc <= now || attempt.Status is AdRewardAttemptStatus.Cancelled or AdRewardAttemptStatus.Expired or
            AdRewardAttemptStatus.Failed or AdRewardAttemptStatus.Rejected or AdRewardAttemptStatus.Consumed)
        {
            await transaction.RollbackAsync(cancellationToken);
            return new(false, false, "attempt_rejected", attempt.Id);
        }

        var grantId = Guid.NewGuid().ToString("N");
        var expires = attempt.RewardUnlockDurationMinutes > 0
            ? now.AddMinutes(attempt.RewardUnlockDurationMinutes)
            : (DateTimeOffset?)null;
        var remainingUses = attempt.RewardUnlockUsageLimit > 0
            ? attempt.RewardUnlockUsageLimit
            : expires is not null ? 0 : 1;

        await using var grantCommand = connection.CreateCommand();
        grantCommand.Transaction = transaction;
        grantCommand.CommandText =
            """
            INSERT INTO content_access_grants (
                id, user_id, content_key, source, ad_reward_attempt_id, admob_transaction_id,
                granted_at_utc, expires_at_utc, remaining_uses, created_by, audit_data)
            VALUES (@id, @user_id, @content_key, 'RewardedAd', @attempt_id, @transaction_id,
                @granted_at_utc, @expires_at_utc, @remaining_uses, 'admob-ssv', @audit_data::jsonb)
            """;
        grantCommand.Parameters.AddWithValue("id", grantId);
        grantCommand.Parameters.AddWithValue("user_id", attempt.UserId!);
        grantCommand.Parameters.AddWithValue("content_key", attempt.ContentKey);
        grantCommand.Parameters.AddWithValue("attempt_id", attempt.Id);
        grantCommand.Parameters.AddWithValue("transaction_id", callback.TransactionId!);
        grantCommand.Parameters.AddWithValue("granted_at_utc", now);
        AddNullable(grantCommand, "expires_at_utc", expires);
        grantCommand.Parameters.AddWithValue("remaining_uses", remainingUses);
        grantCommand.Parameters.AddWithValue("audit_data", auditData);
        await grantCommand.ExecuteNonQueryAsync(cancellationToken);

        await using var updateCommand = connection.CreateCommand();
        updateCommand.Transaction = transaction;
        updateCommand.CommandText =
            """
            UPDATE ad_reward_attempts
            SET status = 'AccessGranted', ssv_received_at_utc = @now, verified_at_utc = @now,
                completed_at_utc = @now, admob_transaction_id = @transaction_id, ad_network_id = @ad_network_id
            WHERE id = @id
            """;
        updateCommand.Parameters.AddWithValue("now", now);
        updateCommand.Parameters.AddWithValue("transaction_id", callback.TransactionId!);
        AddNullable(updateCommand, "ad_network_id", callback.AdNetwork);
        updateCommand.Parameters.AddWithValue("id", attempt.Id);
        await updateCommand.ExecuteNonQueryAsync(cancellationToken);

        await transaction.CommitAsync(cancellationToken);
        return new(true, false, "access_granted", attempt.Id, grantId);
    }

    public async Task<ContentAccessGrant?> GetGrantAsync(string userId, string contentKey, DateTimeOffset now, CancellationToken cancellationToken = default)
    {
        await using var command = _dataSource.CreateCommand(GrantSelect +
            " WHERE user_id = @user_id AND content_key = @content_key AND revoked_at_utc IS NULL AND consumed_at_utc IS NULL" +
            " AND (expires_at_utc IS NULL OR expires_at_utc > @now) AND (remaining_uses > 0 OR expires_at_utc IS NOT NULL)" +
            " ORDER BY granted_at_utc DESC LIMIT 1");
        command.Parameters.AddWithValue("user_id", userId);
        command.Parameters.AddWithValue("content_key", contentKey);
        command.Parameters.AddWithValue("now", now);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        return await ReadGrantAsync(reader, cancellationToken);
    }

    public async Task<ContentAccessGrant?> ConsumeGrantAsync(string grantId, string userId, string contentKey, DateTimeOffset now, CancellationToken cancellationToken = default)
    {
        await using var command = _dataSource.CreateCommand(
            """
            UPDATE content_access_grants
            SET remaining_uses = CASE WHEN remaining_uses > 0 THEN remaining_uses - 1 ELSE remaining_uses END,
                consumed_at_utc = CASE WHEN remaining_uses = 1 THEN @now ELSE consumed_at_utc END
            WHERE id = @id AND user_id = @user_id AND content_key = @content_key
              AND revoked_at_utc IS NULL AND consumed_at_utc IS NULL
              AND (expires_at_utc IS NULL OR expires_at_utc > @now)
              AND (remaining_uses > 0 OR expires_at_utc IS NOT NULL)
            RETURNING id, user_id, content_key, source, ad_reward_attempt_id, admob_transaction_id,
                      granted_at_utc, expires_at_utc, remaining_uses, consumed_at_utc, revoked_at_utc,
                      created_by, audit_data
            """);
        command.Parameters.AddWithValue("id", grantId);
        command.Parameters.AddWithValue("user_id", userId);
        command.Parameters.AddWithValue("content_key", contentKey);
        command.Parameters.AddWithValue("now", now);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        return await ReadGrantAsync(reader, cancellationToken);
    }

    public void Dispose() => _dataSource.Dispose();

    private const string AttemptSelect =
        "SELECT id, user_id, anonymous_installation_id, content_key, platform, ad_unit_id, status, " +
        "created_at_utc, expires_at_utc, client_reward_reported_at_utc, ssv_received_at_utc, verified_at_utc, " +
        "completed_at_utc, failed_at_utc, failure_reason, custom_data_nonce_hash, expected_reward_type, " +
        "expected_reward_amount, reward_unlock_duration_minutes, reward_unlock_usage_limit, admob_transaction_id, " +
        "ad_network_id, client_app_version, device_installation_id_hash FROM ad_reward_attempts";

    private const string GrantSelect =
        "SELECT id, user_id, content_key, source, ad_reward_attempt_id, admob_transaction_id, granted_at_utc, " +
        "expires_at_utc, remaining_uses, consumed_at_utc, revoked_at_utc, created_by, audit_data FROM content_access_grants";

    private static async Task<AdRewardAttempt?> ReadAttemptAsync(NpgsqlDataReader reader, CancellationToken cancellationToken)
    {
        if (!await reader.ReadAsync(cancellationToken)) return null;
        return new AdRewardAttempt(
            reader.GetString(0), reader.IsDBNull(1) ? null : reader.GetString(1), reader.IsDBNull(2) ? null : reader.GetString(2),
            reader.GetString(3), reader.GetString(4), reader.GetString(5), Enum.Parse<AdRewardAttemptStatus>(reader.GetString(6)),
            reader.GetFieldValue<DateTimeOffset>(7), reader.GetFieldValue<DateTimeOffset>(8), NullableDate(reader, 9), NullableDate(reader, 10),
            NullableDate(reader, 11), NullableDate(reader, 12), NullableDate(reader, 13), reader.IsDBNull(14) ? null : reader.GetString(14),
            reader.GetString(15), reader.GetString(16), reader.GetInt32(17), reader.GetInt32(18), reader.GetInt32(19),
            reader.IsDBNull(20) ? null : reader.GetString(20), reader.IsDBNull(21) ? null : reader.GetString(21),
            reader.IsDBNull(22) ? null : reader.GetString(22), reader.IsDBNull(23) ? null : reader.GetString(23));
    }

    private static async Task<ContentAccessGrant?> ReadGrantAsync(NpgsqlDataReader reader, CancellationToken cancellationToken)
    {
        if (!await reader.ReadAsync(cancellationToken)) return null;
        return new ContentAccessGrant(
            reader.GetString(0), reader.GetString(1), reader.GetString(2), Enum.Parse<ContentAccessGrantSource>(reader.GetString(3)),
            reader.GetString(4), reader.GetString(5), reader.GetFieldValue<DateTimeOffset>(6), NullableDate(reader, 7), reader.GetInt32(8),
            NullableDate(reader, 9), NullableDate(reader, 10), reader.GetString(11), reader.GetString(12));
    }

    private static DateTimeOffset? NullableDate(NpgsqlDataReader reader, int ordinal) => reader.IsDBNull(ordinal) ? null : reader.GetFieldValue<DateTimeOffset>(ordinal);

    private static void AddAttemptParameters(NpgsqlCommand command, AdRewardAttempt attempt)
    {
        command.Parameters.AddWithValue("id", attempt.Id);
        AddNullable(command, "user_id", attempt.UserId);
        AddNullable(command, "anonymous_installation_id", attempt.AnonymousInstallationId);
        command.Parameters.AddWithValue("content_key", attempt.ContentKey);
        command.Parameters.AddWithValue("platform", attempt.Platform);
        command.Parameters.AddWithValue("ad_unit_id", attempt.AdUnitId);
        command.Parameters.AddWithValue("status", attempt.Status.ToString());
        command.Parameters.AddWithValue("created_at_utc", attempt.CreatedAtUtc);
        command.Parameters.AddWithValue("expires_at_utc", attempt.ExpiresAtUtc);
        command.Parameters.AddWithValue("custom_data_nonce_hash", attempt.CustomDataNonceHash);
        command.Parameters.AddWithValue("expected_reward_type", attempt.ExpectedRewardType);
        command.Parameters.AddWithValue("expected_reward_amount", attempt.ExpectedRewardAmount);
        command.Parameters.AddWithValue("reward_unlock_duration_minutes", attempt.RewardUnlockDurationMinutes);
        command.Parameters.AddWithValue("reward_unlock_usage_limit", attempt.RewardUnlockUsageLimit);
        AddNullable(command, "client_app_version", attempt.ClientAppVersion);
        AddNullable(command, "device_installation_id_hash", attempt.DeviceInstallationIdHash);
    }

    private static void AddNullable(NpgsqlCommand command, string name, object? value) =>
        command.Parameters.AddWithValue(name, value ?? DBNull.Value);

    private void EnsureTables()
    {
        using var command = _dataSource.CreateCommand(
            """
            CREATE TABLE IF NOT EXISTS ad_reward_attempts (
                id TEXT PRIMARY KEY,
                user_id TEXT NULL,
                anonymous_installation_id TEXT NULL,
                content_key TEXT NOT NULL,
                platform TEXT NOT NULL,
                ad_unit_id TEXT NOT NULL,
                status TEXT NOT NULL,
                created_at_utc TIMESTAMPTZ NOT NULL,
                expires_at_utc TIMESTAMPTZ NOT NULL,
                client_reward_reported_at_utc TIMESTAMPTZ NULL,
                ssv_received_at_utc TIMESTAMPTZ NULL,
                verified_at_utc TIMESTAMPTZ NULL,
                completed_at_utc TIMESTAMPTZ NULL,
                failed_at_utc TIMESTAMPTZ NULL,
                failure_reason TEXT NULL,
                custom_data_nonce_hash TEXT NOT NULL UNIQUE,
                expected_reward_type TEXT NOT NULL,
                expected_reward_amount INTEGER NOT NULL,
                reward_unlock_duration_minutes INTEGER NOT NULL DEFAULT 0,
                reward_unlock_usage_limit INTEGER NOT NULL DEFAULT 0,
                admob_transaction_id TEXT NULL UNIQUE,
                ad_network_id TEXT NULL,
                client_app_version TEXT NULL,
                device_installation_id_hash TEXT NULL
            );
            CREATE INDEX IF NOT EXISTS idx_ad_reward_attempts_user_content ON ad_reward_attempts(user_id, content_key);
            CREATE TABLE IF NOT EXISTS content_access_grants (
                id TEXT PRIMARY KEY,
                user_id TEXT NOT NULL,
                content_key TEXT NOT NULL,
                source TEXT NOT NULL,
                ad_reward_attempt_id TEXT NOT NULL UNIQUE REFERENCES ad_reward_attempts(id),
                admob_transaction_id TEXT NOT NULL UNIQUE,
                granted_at_utc TIMESTAMPTZ NOT NULL,
                expires_at_utc TIMESTAMPTZ NULL,
                remaining_uses INTEGER NOT NULL,
                consumed_at_utc TIMESTAMPTZ NULL,
                revoked_at_utc TIMESTAMPTZ NULL,
                created_by TEXT NOT NULL,
                audit_data JSONB NOT NULL
            );
            CREATE INDEX IF NOT EXISTS idx_content_access_grants_user_content ON content_access_grants(user_id, content_key);
            """);
        command.ExecuteNonQuery();
    }
}
