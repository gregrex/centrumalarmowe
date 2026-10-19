using Alarm112.Application.Interfaces;
using Alarm112.Application.Models;
using Npgsql;

namespace Alarm112.Infrastructure.Persistence;

public sealed class PostgresSessionMembershipStore(string connectionString) : ISessionMembershipStore, IDisposable
{
    private readonly NpgsqlDataSource _dataSource = NpgsqlDataSource.Create(connectionString);

    public bool RegisterOwner(string sessionId, string subjectId, string role)
    {
        using var command = _dataSource.CreateCommand(
            "INSERT INTO session_memberships (session_id, subject_id, role_id, is_owner) " +
            "VALUES (@session, @subject, @role, true) ON CONFLICT DO NOTHING RETURNING 1");
        command.Parameters.AddWithValue("session", sessionId);
        command.Parameters.AddWithValue("subject", subjectId);
        command.Parameters.AddWithValue("role", role);
        return command.ExecuteScalar() is not null;
    }

    public SessionMember? GetMember(string sessionId, string subjectId)
    {
        using var command = _dataSource.CreateCommand(
            "SELECT session_id, subject_id, role_id, is_owner, joined_at, revoked_at " +
            "FROM session_memberships WHERE session_id = @session AND subject_id = @subject AND revoked_at IS NULL");
        command.Parameters.AddWithValue("session", sessionId);
        command.Parameters.AddWithValue("subject", subjectId);
        using var reader = command.ExecuteReader();
        return reader.Read() ? ReadMember(reader) : null;
    }

    public bool IsActiveMember(string sessionId, string subjectId, string role)
    {
        using var command = _dataSource.CreateCommand(
            "SELECT EXISTS (SELECT 1 FROM session_memberships WHERE session_id = @session " +
            "AND subject_id = @subject AND lower(role_id) = lower(@role) AND revoked_at IS NULL)");
        command.Parameters.AddWithValue("session", sessionId);
        command.Parameters.AddWithValue("subject", subjectId);
        command.Parameters.AddWithValue("role", role);
        return command.ExecuteScalar() is true;
    }

    public IReadOnlyList<SessionMember> GetActiveMembers(string sessionId)
    {
        using var command = _dataSource.CreateCommand("SELECT session_id, subject_id, role_id, is_owner, joined_at, revoked_at FROM session_memberships WHERE session_id = @session AND revoked_at IS NULL ORDER BY joined_at");
        command.Parameters.AddWithValue("session", sessionId);
        using var reader = command.ExecuteReader();
        var members = new List<SessionMember>();
        while (reader.Read()) members.Add(ReadMember(reader));
        return members;
    }

    public SessionInvite? CreateInvite(
        string sessionId,
        string ownerSubjectId,
        string role,
        string tokenHash,
        DateTimeOffset expiresAt)
    {
        using var connection = _dataSource.OpenConnection();
        using var transaction = connection.BeginTransaction();
        using (var ownerCheck = connection.CreateCommand())
        {
            ownerCheck.Transaction = transaction;
            ownerCheck.CommandText =
                "SELECT EXISTS (SELECT 1 FROM session_memberships WHERE session_id = @session " +
                "AND subject_id = @owner AND is_owner AND revoked_at IS NULL)";
            ownerCheck.Parameters.AddWithValue("session", sessionId);
            ownerCheck.Parameters.AddWithValue("owner", ownerSubjectId);
            if (ownerCheck.ExecuteScalar() is not true)
            {
                transaction.Rollback();
                return null;
            }
        }
        using (var expire = connection.CreateCommand())
        {
            expire.Transaction = transaction;
            expire.CommandText = "UPDATE session_invites SET revoked_at = @now WHERE session_id = @session AND accepted_at IS NULL AND revoked_at IS NULL AND expires_at <= @now";
            expire.Parameters.AddWithValue("now", DateTimeOffset.UtcNow);
            expire.Parameters.AddWithValue("session", sessionId);
            expire.ExecuteNonQuery();
        }
        using (var roleLock = connection.CreateCommand())
        {
            roleLock.Transaction = transaction;
            roleLock.CommandText = "SELECT pg_advisory_xact_lock(hashtextextended(@session || ':' || lower(@role), 0))";
            roleLock.Parameters.AddWithValue("session", sessionId);
            roleLock.Parameters.AddWithValue("role", role);
            roleLock.ExecuteNonQuery();
        }
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText =
            "INSERT INTO session_invites (session_id, role_id, created_by_subject_id, token_hash, expires_at) " +
            "SELECT @session, @role, @owner, @hash, @expires " +
            "WHERE EXISTS (SELECT 1 FROM session_memberships WHERE session_id = @session " +
            "AND subject_id = @owner AND is_owner AND revoked_at IS NULL) " +
            "AND NOT EXISTS (SELECT 1 FROM session_memberships WHERE session_id = @session " +
            "AND lower(role_id) = lower(@role) AND revoked_at IS NULL) " +
            "AND NOT EXISTS (SELECT 1 FROM session_invites WHERE session_id = @session " +
            "AND lower(role_id) = lower(@role) AND accepted_at IS NULL AND revoked_at IS NULL) " +
            "RETURNING invite_id, created_at";
        command.Parameters.AddWithValue("session", sessionId);
        command.Parameters.AddWithValue("role", role);
        command.Parameters.AddWithValue("owner", ownerSubjectId);
        command.Parameters.AddWithValue("hash", tokenHash);
        command.Parameters.AddWithValue("expires", expiresAt);

        Guid? inviteId = null;
        DateTimeOffset createdAt = default;
        using (var reader = command.ExecuteReader())
        {
            if (reader.Read())
            {
                inviteId = reader.GetGuid(0);
                createdAt = reader.GetFieldValue<DateTimeOffset>(1);
            }
        }
        if (inviteId is null)
        {
            transaction.Rollback();
            return null;
        }
        transaction.Commit();
        return new SessionInvite(inviteId.Value, sessionId, role, ownerSubjectId, createdAt, expiresAt, tokenHash);
    }

    public SessionMember? AcceptInvite(string sessionId, string tokenHash, string subjectId, string requestedRole, DateTimeOffset now)
    {
        using var connection = _dataSource.OpenConnection();
        using var transaction = connection.BeginTransaction();
        SessionInvite? invite;
        using (var select = connection.CreateCommand())
        {
            select.Transaction = transaction;
            select.CommandText =
                "SELECT invite_id, session_id, role_id, created_by_subject_id, created_at, expires_at, token_hash, " +
                "accepted_by_subject_id, accepted_at, revoked_at FROM session_invites " +
                "WHERE session_id = @session AND token_hash = @hash FOR UPDATE";
            select.Parameters.AddWithValue("session", sessionId);
            select.Parameters.AddWithValue("hash", tokenHash);
            using var reader = select.ExecuteReader();
            invite = reader.Read() ? ReadInvite(reader) : null;
        }

        if (invite is null || invite.RevokedAt is not null || invite.ExpiresAt <= now ||
            !string.Equals(invite.Role, requestedRole, StringComparison.OrdinalIgnoreCase))
        {
            transaction.Rollback();
            return null;
        }
        if (invite.AcceptedAt is not null)
        {
            var acceptedMember = invite.AcceptedBySubjectId == subjectId
                ? GetMember(sessionId, subjectId)
                : null;
            transaction.Commit();
            return acceptedMember;
        }

        using (var insert = connection.CreateCommand())
        {
            insert.Transaction = transaction;
            insert.CommandText =
                "INSERT INTO session_memberships (session_id, subject_id, role_id, is_owner, joined_at) " +
                "VALUES (@session, @subject, @role, false, @joined) " +
                "ON CONFLICT (session_id, subject_id) DO UPDATE SET role_id = EXCLUDED.role_id, " +
                "is_owner = false, joined_at = EXCLUDED.joined_at, revoked_at = NULL " +
                "WHERE session_memberships.is_owner = false AND session_memberships.revoked_at IS NOT NULL";
            insert.Parameters.AddWithValue("session", sessionId);
            insert.Parameters.AddWithValue("subject", subjectId);
            insert.Parameters.AddWithValue("role", invite.Role);
            insert.Parameters.AddWithValue("joined", now);
            if (insert.ExecuteNonQuery() == 0)
            {
                transaction.Rollback();
                return null;
            }
        }

        using (var update = connection.CreateCommand())
        {
            update.Transaction = transaction;
            update.CommandText =
                "UPDATE session_invites SET accepted_by_subject_id = @subject, accepted_at = @now " +
                "WHERE invite_id = @id AND accepted_at IS NULL AND revoked_at IS NULL";
            update.Parameters.AddWithValue("subject", subjectId);
            update.Parameters.AddWithValue("now", now);
            update.Parameters.AddWithValue("id", invite.InviteId);
            if (update.ExecuteNonQuery() != 1)
            {
                transaction.Rollback();
                return null;
            }
        }

        transaction.Commit();
        return new SessionMember(sessionId, subjectId, invite.Role, false, now);
    }

    public bool RevokeInvite(string sessionId, Guid inviteId, string ownerSubjectId, DateTimeOffset now)
    {
        using var command = _dataSource.CreateCommand(
            "UPDATE session_invites SET revoked_at = @now WHERE invite_id = @id AND session_id = @session " +
            "AND accepted_at IS NULL AND revoked_at IS NULL AND EXISTS (SELECT 1 FROM session_memberships " +
            "WHERE session_id = @session AND subject_id = @owner AND is_owner AND revoked_at IS NULL)");
        command.Parameters.AddWithValue("now", now);
        command.Parameters.AddWithValue("id", inviteId);
        command.Parameters.AddWithValue("session", sessionId);
        command.Parameters.AddWithValue("owner", ownerSubjectId);
        return command.ExecuteNonQuery() == 1;
    }

    public bool RevokeMember(string sessionId, string subjectId, string ownerSubjectId, DateTimeOffset now)
    {
        using var command = _dataSource.CreateCommand(
            "UPDATE session_memberships target SET revoked_at = @now WHERE target.session_id = @session " +
            "AND target.subject_id = @subject AND target.is_owner = false AND target.revoked_at IS NULL " +
            "AND EXISTS (SELECT 1 FROM session_memberships owner WHERE owner.session_id = @session " +
            "AND owner.subject_id = @owner AND owner.is_owner AND owner.revoked_at IS NULL)");
        command.Parameters.AddWithValue("now", now);
        command.Parameters.AddWithValue("session", sessionId);
        command.Parameters.AddWithValue("subject", subjectId);
        command.Parameters.AddWithValue("owner", ownerSubjectId);
        return command.ExecuteNonQuery() == 1;
    }

    private static SessionMember ReadMember(NpgsqlDataReader reader) => new(
        reader.GetString(0), reader.GetString(1), reader.GetString(2), reader.GetBoolean(3),
        reader.GetFieldValue<DateTimeOffset>(4), reader.IsDBNull(5) ? null : reader.GetFieldValue<DateTimeOffset>(5));

    private static SessionInvite ReadInvite(NpgsqlDataReader reader) => new(
        reader.GetGuid(0), reader.GetString(1), reader.GetString(2), reader.GetString(3),
        reader.GetFieldValue<DateTimeOffset>(4), reader.GetFieldValue<DateTimeOffset>(5), reader.GetString(6),
        reader.IsDBNull(7) ? null : reader.GetString(7),
        reader.IsDBNull(8) ? null : reader.GetFieldValue<DateTimeOffset>(8),
        reader.IsDBNull(9) ? null : reader.GetFieldValue<DateTimeOffset>(9));

    public void Dispose() => _dataSource.Dispose();
}
