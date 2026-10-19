using Alarm112.Application.Interfaces;
using Alarm112.Application.Models;

namespace Alarm112.Infrastructure.Persistence;

public sealed class InMemorySessionMembershipStore : ISessionMembershipStore
{
    private readonly object _gate = new();
    private readonly Dictionary<(string SessionId, string SubjectId), SessionMember> _members = [];
    private readonly Dictionary<Guid, SessionInvite> _invites = [];

    public bool RegisterOwner(string sessionId, string subjectId, string role)
    {
        lock (_gate)
        {
            if (_members.Values.Any(member =>
                    member.SessionId == sessionId && member.RevokedAt is null))
                return false;

            _members[(sessionId, subjectId)] = new SessionMember(
                sessionId, subjectId, role, true, DateTimeOffset.UtcNow);
            return true;
        }
    }

    public SessionMember? GetMember(string sessionId, string subjectId)
    {
        lock (_gate)
            return _members.TryGetValue((sessionId, subjectId), out var member) && member.RevokedAt is null
                ? member
                : null;
    }

    public bool IsActiveMember(string sessionId, string subjectId, string role)
    {
        var member = GetMember(sessionId, subjectId);
        return member is not null && string.Equals(member.Role, role, StringComparison.OrdinalIgnoreCase);
    }

    public IReadOnlyList<SessionMember> GetActiveMembers(string sessionId)
    {
        lock (_gate) return _members.Values.Where(m => m.SessionId == sessionId && m.RevokedAt is null).ToArray();
    }

    public SessionInvite? CreateInvite(
        string sessionId,
        string ownerSubjectId,
        string role,
        string tokenHash,
        DateTimeOffset expiresAt)
    {
        lock (_gate)
        {
            if (expiresAt <= DateTimeOffset.UtcNow ||
                !IsOwner(sessionId, ownerSubjectId) ||
                _members.Values.Any(member => member.SessionId == sessionId && member.RevokedAt is null &&
                    string.Equals(member.Role, role, StringComparison.OrdinalIgnoreCase)) ||
                _invites.Values.Any(invite => invite.SessionId == sessionId && invite.AcceptedAt is null &&
                    invite.RevokedAt is null && invite.ExpiresAt > DateTimeOffset.UtcNow &&
                    string.Equals(invite.Role, role, StringComparison.OrdinalIgnoreCase)) ||
                _invites.Values.Any(invite => invite.TokenHash == tokenHash))
                return null;

            var invite = new SessionInvite(
                Guid.NewGuid(), sessionId, role, ownerSubjectId, DateTimeOffset.UtcNow, expiresAt, tokenHash);
            _invites.Add(invite.InviteId, invite);
            return invite;
        }
    }

    public SessionMember? AcceptInvite(string sessionId, string tokenHash, string subjectId, string requestedRole, DateTimeOffset now)
    {
        lock (_gate)
        {
            var invite = _invites.Values.FirstOrDefault(candidate =>
                candidate.SessionId == sessionId && candidate.TokenHash == tokenHash);
            if (invite is null || invite.RevokedAt is not null || invite.ExpiresAt <= now ||
                !string.Equals(invite.Role, requestedRole, StringComparison.OrdinalIgnoreCase))
                return null;

            if (invite.AcceptedAt is not null)
                return invite.AcceptedBySubjectId == subjectId ? GetMember(sessionId, subjectId) : null;

            if (_members.TryGetValue((sessionId, subjectId), out var existing) && existing.RevokedAt is null)
                return null;
            if (_members.Values.Any(member => member.SessionId == sessionId && member.RevokedAt is null &&
                string.Equals(member.Role, invite.Role, StringComparison.OrdinalIgnoreCase)))
                return null;

            var member = new SessionMember(sessionId, subjectId, invite.Role, false, now);
            _members[(sessionId, subjectId)] = member;
            _invites[invite.InviteId] = invite with { AcceptedBySubjectId = subjectId, AcceptedAt = now };
            return member;
        }
    }

    public bool RevokeInvite(string sessionId, Guid inviteId, string ownerSubjectId, DateTimeOffset now)
    {
        lock (_gate)
        {
            if (!IsOwner(sessionId, ownerSubjectId) || !_invites.TryGetValue(inviteId, out var invite) ||
                invite.SessionId != sessionId || invite.AcceptedAt is not null || invite.RevokedAt is not null)
                return false;

            _invites[inviteId] = invite with { RevokedAt = now };
            return true;
        }
    }

    public bool RevokeMember(string sessionId, string subjectId, string ownerSubjectId, DateTimeOffset now)
    {
        lock (_gate)
        {
            if (!IsOwner(sessionId, ownerSubjectId) ||
                !_members.TryGetValue((sessionId, subjectId), out var member) ||
                member.IsOwner || member.RevokedAt is not null)
                return false;

            _members[(sessionId, subjectId)] = member with { RevokedAt = now };
            return true;
        }
    }

    private bool IsOwner(string sessionId, string subjectId) =>
        _members.TryGetValue((sessionId, subjectId), out var member) &&
        member.IsOwner && member.RevokedAt is null;
}
