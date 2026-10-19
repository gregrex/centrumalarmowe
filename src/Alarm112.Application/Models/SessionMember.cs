namespace Alarm112.Application.Models;

public sealed record SessionMember(
    string SessionId,
    string SubjectId,
    string Role,
    bool IsOwner,
    DateTimeOffset JoinedAt,
    DateTimeOffset? RevokedAt = null);

public sealed record SessionInvite(
    Guid InviteId,
    string SessionId,
    string Role,
    string CreatedBySubjectId,
    DateTimeOffset CreatedAt,
    DateTimeOffset ExpiresAt,
    string TokenHash,
    string? AcceptedBySubjectId = null,
    DateTimeOffset? AcceptedAt = null,
    DateTimeOffset? RevokedAt = null);
