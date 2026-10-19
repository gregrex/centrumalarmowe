using Alarm112.Application.Models;

namespace Alarm112.Application.Interfaces;

public interface ISessionMembershipStore
{
    bool RegisterOwner(string sessionId, string subjectId, string role);
    SessionMember? GetMember(string sessionId, string subjectId);
    IReadOnlyList<SessionMember> GetActiveMembers(string sessionId);
    bool IsActiveMember(string sessionId, string subjectId, string role);
    SessionInvite? CreateInvite(
        string sessionId,
        string ownerSubjectId,
        string role,
        string tokenHash,
        DateTimeOffset expiresAt);
    SessionMember? AcceptInvite(string sessionId, string tokenHash, string subjectId, string requestedRole, DateTimeOffset now);
    bool RevokeInvite(string sessionId, Guid inviteId, string ownerSubjectId, DateTimeOffset now);
    bool RevokeMember(string sessionId, string subjectId, string ownerSubjectId, DateTimeOffset now);
}
