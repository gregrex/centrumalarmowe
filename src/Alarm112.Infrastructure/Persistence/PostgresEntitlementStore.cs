using Alarm112.Application.Interfaces;
using Alarm112.Application.Models;
using Npgsql;

namespace Alarm112.Infrastructure.Persistence;

/// <summary>
/// PostgreSQL store zakupow i uprawnień. Idempotentnosc opiera sie na skrocie tokenu,
/// indeksie (product_key, order_id) oraz warunkowym indeksie aktywnego uprawnienia.
/// Stany zapisujemy mowia Play Billing (male litery), dlatego mapowanie enumow jest jawne.
/// </summary>
public sealed class PostgresEntitlementStore : IEntitlementStore, IDisposable
{
    private readonly NpgsqlDataSource _dataSource;

    public PostgresEntitlementStore(string connectionString)
    {
        _dataSource = NpgsqlDataSource.Create(connectionString);
        EnsureTables();
    }

    /// <inheritdoc />
    public async Task<MonetizationPurchase> RecordPurchaseAsync(
        MonetizationPurchase purchase,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(purchase);

        await using var command = _dataSource.CreateCommand(
            $"""
            INSERT INTO monetization_purchases (
                purchase_id, subject_id, product_key, platform, play_product_id, order_id,
                purchase_token_hash, purchase_state, is_acknowledged, is_verified, purchase_time_utc,
                verified_at_utc, acknowledged_at_utc, refunded_at_utc, revoked_at_utc, failure_reason, audit_data)
            VALUES (
                @purchase_id, @subject_id, @product_key, @platform, @play_product_id, @order_id,
                @purchase_token_hash, @purchase_state, @is_acknowledged, @is_verified, @purchase_time_utc,
                @verified_at_utc, @acknowledged_at_utc, @refunded_at_utc, @revoked_at_utc, @failure_reason, @audit_data::jsonb)
            ON CONFLICT (purchase_id) DO UPDATE SET
                subject_id = EXCLUDED.subject_id,
                product_key = EXCLUDED.product_key,
                platform = EXCLUDED.platform,
                play_product_id = EXCLUDED.play_product_id,
                order_id = EXCLUDED.order_id,
                purchase_token_hash = EXCLUDED.purchase_token_hash,
                purchase_state = EXCLUDED.purchase_state,
                is_acknowledged = EXCLUDED.is_acknowledged,
                is_verified = EXCLUDED.is_verified,
                purchase_time_utc = EXCLUDED.purchase_time_utc,
                verified_at_utc = EXCLUDED.verified_at_utc,
                acknowledged_at_utc = EXCLUDED.acknowledged_at_utc,
                refunded_at_utc = EXCLUDED.refunded_at_utc,
                revoked_at_utc = EXCLUDED.revoked_at_utc,
                failure_reason = EXCLUDED.failure_reason,
                audit_data = EXCLUDED.audit_data
            RETURNING {PurchaseColumns}
            """);

        AddPurchaseParameters(command, purchase);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        return await ReadPurchaseAsync(reader, cancellationToken) ?? purchase;
    }

    /// <inheritdoc />
    public async Task<MonetizationPurchase?> GetPurchaseByIdAsync(string purchaseId, CancellationToken cancellationToken = default)
    {
        await using var command = _dataSource.CreateCommand(
            "SELECT " + PurchaseColumns + " FROM monetization_purchases WHERE purchase_id = @id");
        command.Parameters.AddWithValue("id", purchaseId ?? string.Empty);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        return await ReadPurchaseAsync(reader, cancellationToken);
    }

    /// <inheritdoc />
    public async Task<MonetizationPurchase?> FindPurchaseByTokenHashAsync(string purchaseTokenHash, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(purchaseTokenHash))
            return null;

        await using var command = _dataSource.CreateCommand(
            "SELECT " + PurchaseColumns + " FROM monetization_purchases WHERE purchase_token_hash = @hash LIMIT 1");
        command.Parameters.AddWithValue("hash", purchaseTokenHash.Trim().ToLowerInvariant());
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        return await ReadPurchaseAsync(reader, cancellationToken);
    }

    /// <inheritdoc />
    public async Task<MonetizationPurchase?> FindPurchaseByOrderIdAsync(
        string productKey,
        string orderId,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(productKey) || string.IsNullOrWhiteSpace(orderId))
            return null;

        await using var command = _dataSource.CreateCommand(
            "SELECT " + PurchaseColumns + " FROM monetization_purchases " +
            "WHERE lower(product_key) = lower(@product_key) AND order_id = @order_id " +
            "AND purchase_state <> 'revoked' LIMIT 1");
        command.Parameters.AddWithValue("product_key", productKey.Trim());
        command.Parameters.AddWithValue("order_id", orderId.Trim());
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        return await ReadPurchaseAsync(reader, cancellationToken);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<MonetizationPurchase>> ListPurchasesAsync(string subjectId, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(subjectId))
            return [];

        await using var command = _dataSource.CreateCommand(
            "SELECT " + PurchaseColumns + " FROM monetization_purchases WHERE subject_id = @subject " +
            "ORDER BY purchase_time_utc DESC NULLS LAST");
        command.Parameters.AddWithValue("subject", subjectId.Trim());
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);

        var purchases = new List<MonetizationPurchase>();
        while (await reader.ReadAsync(cancellationToken))
            purchases.Add(ReadPurchase(reader));
        return purchases;
    }

    /// <inheritdoc />
    public async Task<MonetizationPurchase?> UpdatePurchaseStateAsync(
        string purchaseId,
        MonetizationPurchaseState state,
        bool isAcknowledged,
        bool isVerified,
        DateTimeOffset now,
        string? failureReason,
        CancellationToken cancellationToken = default)
    {
        await using var command = _dataSource.CreateCommand(
            $"""
            UPDATE monetization_purchases
            SET purchase_state = @state,
                is_acknowledged = @is_acknowledged,
                is_verified = @is_verified,
                verified_at_utc = CASE WHEN @is_verified THEN COALESCE(verified_at_utc, @now) ELSE verified_at_utc END,
                acknowledged_at_utc = CASE WHEN @is_acknowledged THEN COALESCE(acknowledged_at_utc, @now) ELSE acknowledged_at_utc END,
                refunded_at_utc = CASE WHEN @state = 'refunded' THEN COALESCE(refunded_at_utc, @now) ELSE refunded_at_utc END,
                revoked_at_utc = CASE WHEN @state = 'revoked' THEN COALESCE(revoked_at_utc, @now) ELSE revoked_at_utc END,
                failure_reason = @failure_reason
            WHERE purchase_id = @id
            RETURNING {PurchaseColumns}
            """);
        command.Parameters.AddWithValue("id", purchaseId ?? string.Empty);
        command.Parameters.AddWithValue("state", ToStateToken(state));
        command.Parameters.AddWithValue("is_acknowledged", isAcknowledged);
        command.Parameters.AddWithValue("is_verified", isVerified);
        command.Parameters.AddWithValue("now", now);
        AddNullable(command, "failure_reason", failureReason);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        return await ReadPurchaseAsync(reader, cancellationToken);
    }

    /// <inheritdoc />
    public async Task<PlayerEntitlement> GrantEntitlementAsync(
        PlayerEntitlement entitlement,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(entitlement);

        await using (var existingCommand = _dataSource.CreateCommand(
            "SELECT " + EntitlementColumns + " FROM player_entitlements " +
            "WHERE subject_id = @subject AND lower(entitlement_key) = lower(@key) " +
            "AND revoked_at_utc IS NULL AND (expires_at_utc IS NULL OR expires_at_utc > @now) LIMIT 1"))
        {
            existingCommand.Parameters.AddWithValue("subject", entitlement.SubjectId);
            existingCommand.Parameters.AddWithValue("key", entitlement.EntitlementKey);
            existingCommand.Parameters.AddWithValue("now", entitlement.GrantedAtUtc);
            await using var existingReader = await existingCommand.ExecuteReaderAsync(cancellationToken);
            var existing = await ReadEntitlementAsync(existingReader, cancellationToken);
            if (existing is not null)
                return existing;
        }

        await using (var insertCommand = _dataSource.CreateCommand(
            """
            INSERT INTO player_entitlements (
                entitlement_id, subject_id, entitlement_key, source, purchase_id, granted_at_utc,
                expires_at_utc, revoked_at_utc, revocation_reason, created_by, audit_data)
            VALUES (
                @entitlement_id, @subject_id, @entitlement_key, @source, @purchase_id, @granted_at_utc,
                @expires_at_utc, @revoked_at_utc, @revocation_reason, @created_by, @audit_data::jsonb)
            ON CONFLICT DO NOTHING
            """))
        {
            AddEntitlementParameters(insertCommand, entitlement);
            await insertCommand.ExecuteNonQueryAsync(cancellationToken);
        }

        await using var winnerCommand = _dataSource.CreateCommand(
            "SELECT " + EntitlementColumns + " FROM player_entitlements " +
            "WHERE subject_id = @subject AND lower(entitlement_key) = lower(@key) " +
            "AND revoked_at_utc IS NULL AND (expires_at_utc IS NULL OR expires_at_utc > @now) LIMIT 1");
        winnerCommand.Parameters.AddWithValue("subject", entitlement.SubjectId);
        winnerCommand.Parameters.AddWithValue("key", entitlement.EntitlementKey);
        winnerCommand.Parameters.AddWithValue("now", entitlement.GrantedAtUtc);
        await using var winnerReader = await winnerCommand.ExecuteReaderAsync(cancellationToken);
        return await ReadEntitlementAsync(winnerReader, cancellationToken) ?? entitlement;
    }

    /// <inheritdoc />
    public async Task<PlayerEntitlement?> FindActiveEntitlementAsync(
        string subjectId,
        string entitlementKey,
        DateTimeOffset now,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(subjectId) || string.IsNullOrWhiteSpace(entitlementKey))
            return null;

        await using var command = _dataSource.CreateCommand(
            "SELECT " + EntitlementColumns + " FROM player_entitlements " +
            "WHERE subject_id = @subject AND lower(entitlement_key) = lower(@key) " +
            "AND revoked_at_utc IS NULL AND (expires_at_utc IS NULL OR expires_at_utc > @now) LIMIT 1");
        command.Parameters.AddWithValue("subject", subjectId.Trim());
        command.Parameters.AddWithValue("key", entitlementKey.Trim());
        command.Parameters.AddWithValue("now", now);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        return await ReadEntitlementAsync(reader, cancellationToken);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<PlayerEntitlement>> ListActiveEntitlementsAsync(
        string subjectId,
        DateTimeOffset now,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(subjectId))
            return [];

        await using var command = _dataSource.CreateCommand(
            "SELECT " + EntitlementColumns + " FROM player_entitlements " +
            "WHERE subject_id = @subject AND revoked_at_utc IS NULL " +
            "AND (expires_at_utc IS NULL OR expires_at_utc > @now) ORDER BY granted_at_utc DESC");
        command.Parameters.AddWithValue("subject", subjectId.Trim());
        command.Parameters.AddWithValue("now", now);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);

        var entitlements = new List<PlayerEntitlement>();
        while (await reader.ReadAsync(cancellationToken))
            entitlements.Add(ReadEntitlement(reader));
        return entitlements;
    }

    /// <inheritdoc />
    public async Task<int> RevokeEntitlementsForPurchaseAsync(
        string purchaseId,
        DateTimeOffset now,
        string reason,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(purchaseId))
            return 0;

        await using var command = _dataSource.CreateCommand(
            """
            UPDATE player_entitlements
            SET revoked_at_utc = @now,
                revocation_reason = @reason
            WHERE purchase_id = @id AND revoked_at_utc IS NULL
            """);
        command.Parameters.AddWithValue("now", now);
        command.Parameters.AddWithValue("reason", string.IsNullOrWhiteSpace(reason) ? "payment_reversed" : reason.Trim());
        command.Parameters.AddWithValue("id", purchaseId.Trim());
        return await command.ExecuteNonQueryAsync(cancellationToken);
    }

    /// <inheritdoc />
    public void Dispose() => _dataSource.Dispose();

    private const string PurchaseColumns =
        "purchase_id, subject_id, product_key, platform, play_product_id, order_id, purchase_token_hash, " +
        "purchase_state, is_acknowledged, is_verified, purchase_time_utc, verified_at_utc, acknowledged_at_utc, " +
        "refunded_at_utc, revoked_at_utc, failure_reason, audit_data";

    private const string EntitlementColumns =
        "entitlement_id, subject_id, entitlement_key, source, purchase_id, granted_at_utc, expires_at_utc, " +
        "revoked_at_utc, revocation_reason, created_by, audit_data";

    private static string ToStateToken(MonetizationPurchaseState state) => state.ToString().ToLowerInvariant();

    private static MonetizationPurchaseState ParseState(string value) =>
        Enum.Parse<MonetizationPurchaseState>(value, ignoreCase: true);

    private static string ToSourceToken(PlayerEntitlementSource source) => source switch
    {
        PlayerEntitlementSource.Promotion => "promotion",
        PlayerEntitlementSource.Administrator => "administrator",
        _ => "play_purchase"
    };

    private static PlayerEntitlementSource ParseSource(string value) => value.ToLowerInvariant() switch
    {
        "promotion" => PlayerEntitlementSource.Promotion,
        "administrator" => PlayerEntitlementSource.Administrator,
        _ => PlayerEntitlementSource.PlayPurchase
    };

    private static async Task<MonetizationPurchase?> ReadPurchaseAsync(NpgsqlDataReader reader, CancellationToken cancellationToken)
    {
        if (!await reader.ReadAsync(cancellationToken))
            return null;
        return ReadPurchase(reader);
    }

    private static MonetizationPurchase ReadPurchase(NpgsqlDataReader reader) => new(
        reader.GetString(0), reader.IsDBNull(1) ? null : reader.GetString(1), reader.GetString(2), reader.GetString(3),
        reader.GetString(4), reader.IsDBNull(5) ? null : reader.GetString(5), reader.GetString(6),
        ParseState(reader.GetString(7)), reader.GetBoolean(8), reader.GetBoolean(9), NullableDate(reader, 10),
        NullableDate(reader, 11), NullableDate(reader, 12), NullableDate(reader, 13), NullableDate(reader, 14),
        reader.IsDBNull(15) ? null : reader.GetString(15), reader.GetString(16));

    private static async Task<PlayerEntitlement?> ReadEntitlementAsync(NpgsqlDataReader reader, CancellationToken cancellationToken)
    {
        if (!await reader.ReadAsync(cancellationToken))
            return null;
        return ReadEntitlement(reader);
    }

    private static PlayerEntitlement ReadEntitlement(NpgsqlDataReader reader) => new(
        reader.GetString(0), reader.GetString(1), reader.GetString(2), ParseSource(reader.GetString(3)),
        reader.IsDBNull(4) ? null : reader.GetString(4), reader.GetFieldValue<DateTimeOffset>(5),
        NullableDate(reader, 6), NullableDate(reader, 7), reader.IsDBNull(8) ? null : reader.GetString(8),
        reader.GetString(9), reader.GetString(10));

    private static DateTimeOffset? NullableDate(NpgsqlDataReader reader, int ordinal) =>
        reader.IsDBNull(ordinal) ? null : reader.GetFieldValue<DateTimeOffset>(ordinal);

    private static void AddPurchaseParameters(NpgsqlCommand command, MonetizationPurchase purchase)
    {
        command.Parameters.AddWithValue("purchase_id", purchase.PurchaseId);
        AddNullable(command, "subject_id", purchase.SubjectId);
        command.Parameters.AddWithValue("product_key", purchase.ProductKey);
        command.Parameters.AddWithValue("platform", purchase.Platform);
        command.Parameters.AddWithValue("play_product_id", purchase.PlayProductId);
        AddNullable(command, "order_id", purchase.OrderId);
        command.Parameters.AddWithValue("purchase_token_hash", purchase.PurchaseTokenHash.ToLowerInvariant());
        command.Parameters.AddWithValue("purchase_state", ToStateToken(purchase.State));
        command.Parameters.AddWithValue("is_acknowledged", purchase.IsAcknowledged);
        command.Parameters.AddWithValue("is_verified", purchase.IsVerified);
        AddNullableDate(command, "purchase_time_utc", purchase.PurchaseTimeUtc);
        AddNullableDate(command, "verified_at_utc", purchase.VerifiedAtUtc);
        AddNullableDate(command, "acknowledged_at_utc", purchase.AcknowledgedAtUtc);
        AddNullableDate(command, "refunded_at_utc", purchase.RefundedAtUtc);
        AddNullableDate(command, "revoked_at_utc", purchase.RevokedAtUtc);
        AddNullable(command, "failure_reason", purchase.FailureReason);
        command.Parameters.AddWithValue("audit_data", purchase.AuditData);
    }

    private static void AddEntitlementParameters(NpgsqlCommand command, PlayerEntitlement entitlement)
    {
        command.Parameters.AddWithValue("entitlement_id", entitlement.EntitlementId);
        command.Parameters.AddWithValue("subject_id", entitlement.SubjectId);
        command.Parameters.AddWithValue("entitlement_key", entitlement.EntitlementKey);
        command.Parameters.AddWithValue("source", ToSourceToken(entitlement.Source));
        AddNullable(command, "purchase_id", entitlement.PurchaseId);
        command.Parameters.AddWithValue("granted_at_utc", entitlement.GrantedAtUtc);
        AddNullableDate(command, "expires_at_utc", entitlement.ExpiresAtUtc);
        AddNullableDate(command, "revoked_at_utc", entitlement.RevokedAtUtc);
        AddNullable(command, "revocation_reason", entitlement.RevocationReason);
        command.Parameters.AddWithValue("created_by", entitlement.CreatedBy);
        command.Parameters.AddWithValue("audit_data", entitlement.AuditData);
    }

    private static void AddNullable(NpgsqlCommand command, string name, string? value) =>
        command.Parameters.AddWithValue(name, (object?)value ?? DBNull.Value);

    private static void AddNullableDate(NpgsqlCommand command, string name, DateTimeOffset? value) =>
        command.Parameters.AddWithValue(name, value.HasValue ? value.Value : DBNull.Value);

    private void EnsureTables()
    {
        using var command = _dataSource.CreateCommand(
            """
            CREATE TABLE IF NOT EXISTS monetization_purchases (
                purchase_id varchar(64) PRIMARY KEY,
                subject_id varchar(200) NULL,
                product_key varchar(100) NOT NULL,
                platform varchar(32) NOT NULL,
                play_product_id varchar(200) NOT NULL,
                order_id varchar(200) NULL,
                purchase_token_hash char(64) NOT NULL UNIQUE,
                purchase_state varchar(32) NOT NULL,
                is_acknowledged boolean NOT NULL DEFAULT false,
                is_verified boolean NOT NULL DEFAULT false,
                purchase_time_utc TIMESTAMPTZ NULL,
                verified_at_utc TIMESTAMPTZ NULL,
                acknowledged_at_utc TIMESTAMPTZ NULL,
                refunded_at_utc TIMESTAMPTZ NULL,
                revoked_at_utc TIMESTAMPTZ NULL,
                failure_reason TEXT NULL,
                audit_data JSONB NOT NULL,
                CONSTRAINT ck_monetization_purchases_state
                    CHECK (purchase_state IN ('pending','purchased','acknowledged','verified','refunded','revoked'))
            );
            CREATE UNIQUE INDEX IF NOT EXISTS uq_monetization_purchases_active_order
                ON monetization_purchases(lower(product_key), order_id)
                WHERE order_id IS NOT NULL AND purchase_state <> 'revoked';
            CREATE INDEX IF NOT EXISTS ix_monetization_purchases_subject_product
                ON monetization_purchases(subject_id, lower(product_key));
            CREATE TABLE IF NOT EXISTS player_entitlements (
                entitlement_id varchar(64) PRIMARY KEY,
                subject_id varchar(200) NOT NULL,
                entitlement_key varchar(100) NOT NULL,
                source varchar(32) NOT NULL,
                purchase_id varchar(64) NULL REFERENCES monetization_purchases(purchase_id),
                granted_at_utc TIMESTAMPTZ NOT NULL,
                expires_at_utc TIMESTAMPTZ NULL,
                revoked_at_utc TIMESTAMPTZ NULL,
                revocation_reason TEXT NULL,
                created_by varchar(200) NOT NULL,
                audit_data JSONB NOT NULL,
                CONSTRAINT ck_player_entitlements_source
                    CHECK (source IN ('play_purchase','promotion','administrator')),
                CONSTRAINT ck_player_entitlements_expiry
                    CHECK (expires_at_utc IS NULL OR expires_at_utc > granted_at_utc)
            );
            CREATE UNIQUE INDEX IF NOT EXISTS uq_player_entitlements_active
                ON player_entitlements(subject_id, lower(entitlement_key))
                WHERE revoked_at_utc IS NULL;
            CREATE INDEX IF NOT EXISTS ix_player_entitlements_active_expiry
                ON player_entitlements(expires_at_utc)
                WHERE revoked_at_utc IS NULL;
            """);
        command.ExecuteNonQuery();
    }
}
