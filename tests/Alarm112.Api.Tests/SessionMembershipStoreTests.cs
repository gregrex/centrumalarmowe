using Alarm112.Infrastructure.Persistence;

namespace Alarm112.Api.Tests;

public sealed class SessionMembershipStoreTests
{
    [Fact]
    public void OwnerCanInviteOneMemberForRole_AndMemberCanBeRevoked()
    {
        var store = new InMemorySessionMembershipStore();
        var now = DateTimeOffset.UtcNow;
        Assert.True(store.RegisterOwner("session-1", "owner", "CallOperator"));
        Assert.False(store.RegisterOwner("session-1", "other-owner", "Dispatcher"));

        var invite = store.CreateInvite("session-1", "owner", "Dispatcher", Hash('a'), now.AddHours(24));
        Assert.NotNull(invite);
        Assert.Null(store.CreateInvite("session-1", "not-owner", "OperationsCoordinator", Hash('b'), now.AddHours(24)));
        Assert.Null(store.CreateInvite("session-1", "owner", "dispatcher", Hash('c'), now.AddHours(24)));

        var member = store.AcceptInvite("session-1", invite!.TokenHash, "member", "Dispatcher", now);
        Assert.NotNull(member);
        Assert.Equal("Dispatcher", member.Role);
        Assert.False(member.IsOwner);
        Assert.True(store.IsActiveMember("session-1", "member", "dispatcher"));
        Assert.Equal("member", store.AcceptInvite("session-1", invite.TokenHash, "member", "Dispatcher", now)?.SubjectId);
        Assert.Null(store.AcceptInvite("session-1", invite.TokenHash, "attacker", "Dispatcher", now));
        Assert.Null(store.AcceptInvite("session-1", invite.TokenHash, "attacker", "CrisisOfficer", now));

        Assert.False(store.RevokeMember("session-1", "member", "member", now));
        Assert.True(store.RevokeMember("session-1", "member", "owner", now));
        Assert.False(store.IsActiveMember("session-1", "member", "Dispatcher"));
        Assert.False(store.RevokeMember("session-1", "owner", "owner", now));
    }

    [Fact]
    public void InviteCanBeRevokedOrExpiresBeforeAcceptance()
    {
        var store = new InMemorySessionMembershipStore();
        var now = DateTimeOffset.UtcNow;
        Assert.True(store.RegisterOwner("session-2", "owner", "CallOperator"));

        var revoked = store.CreateInvite("session-2", "owner", "Dispatcher", Hash('d'), now.AddHours(24));
        Assert.NotNull(revoked);
        Assert.True(store.RevokeInvite("session-2", revoked!.InviteId, "owner", now));
        Assert.False(store.RevokeInvite("session-2", revoked.InviteId, "owner", now));
        Assert.Null(store.AcceptInvite("session-2", revoked.TokenHash, "member-1", "Dispatcher", now));

        var expired = store.CreateInvite("session-2", "owner", "OperationsCoordinator", Hash('e'), now.AddMinutes(1));
        Assert.NotNull(expired);
        Assert.Null(store.AcceptInvite("session-2", expired!.TokenHash, "member-2", "OperationsCoordinator", now.AddMinutes(2)));
    }

    private static string Hash(char value) => new(value, 64);
}
