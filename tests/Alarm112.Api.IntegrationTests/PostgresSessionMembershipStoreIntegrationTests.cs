using System.Security.Cryptography;
using System.Text;
using Alarm112.Infrastructure.Persistence;
using Npgsql;

namespace Alarm112.Api.IntegrationTests;

public sealed class PostgresSessionMembershipStoreIntegrationTests
{
    [Fact]
    public async Task InviteAcceptanceIsSingleUseAndMembershipRevocationIsDurable()
    {
        var connectionString = Environment.GetEnvironmentVariable("ALARM112_TEST_POSTGRES");
        Assert.False(string.IsNullOrWhiteSpace(connectionString),
            "ALARM112_TEST_POSTGRES must point at an isolated PostgreSQL integration database.");

        var sessionId = $"it-{Guid.NewGuid():N}";
        var now = DateTimeOffset.UtcNow;
        var tokenHash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(Guid.NewGuid().ToString("N"))));
        await EnsureSchemaAsync(connectionString!);
        using var store = new PostgresSessionMembershipStore(connectionString!);

        try
        {
            Assert.True(store.RegisterOwner(sessionId, "owner", "CallOperator"));
            var inviteResults = await Task.WhenAll(
                Task.Run(() => store.CreateInvite(sessionId, "owner", "Dispatcher", tokenHash, now.AddHours(24))),
                Task.Run(() => store.CreateInvite(sessionId, "owner", "dispatcher", "F" + tokenHash[1..], now.AddHours(24))));
            Assert.Single(inviteResults, result => result is not null);
            var invite = inviteResults.Single(result => result is not null);
            Assert.NotNull(invite);
            Assert.Null(store.AcceptInvite(sessionId, tokenHash, "role-mismatch", "CrisisOfficer", now));

            var results = await Task.WhenAll(
                Task.Run(() => store.AcceptInvite(sessionId, invite!.TokenHash, "member-a", invite.Role, DateTimeOffset.UtcNow)),
                Task.Run(() => store.AcceptInvite(sessionId, invite.TokenHash, "member-b", invite.Role, DateTimeOffset.UtcNow)));

            Assert.Single(results, result => result is not null);
            var accepted = results.Single(result => result is not null)!;
            Assert.True(store.IsActiveMember(sessionId, accepted.SubjectId, invite.Role));
            var retry = store.AcceptInvite(sessionId, invite.TokenHash, accepted.SubjectId, invite.Role, DateTimeOffset.UtcNow);
            Assert.NotNull(retry);
            var storedMember = store.GetMember(sessionId, accepted.SubjectId);
            Assert.NotNull(storedMember);
            Assert.Equal(storedMember, retry);
            Assert.Equal(accepted.SessionId, retry!.SessionId);
            Assert.Equal(accepted.SubjectId, retry.SubjectId);
            Assert.Equal(accepted.Role, retry.Role);
            Assert.False(retry.IsOwner);
            Assert.Null(retry.RevokedAt);
            Assert.True(store.RevokeMember(sessionId, accepted.SubjectId, "owner", DateTimeOffset.UtcNow));
            Assert.Null(store.GetMember(sessionId, accepted.SubjectId));
            Assert.False(store.IsActiveMember(sessionId, accepted.SubjectId, invite.Role));

            var revokedTokenHash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(Guid.NewGuid().ToString("N"))));
            var revokedInvite = store.CreateInvite(sessionId, "owner", "Dispatcher", revokedTokenHash, DateTimeOffset.UtcNow.AddHours(1));
            Assert.NotNull(revokedInvite);
            Assert.True(store.RevokeInvite(sessionId, revokedInvite!.InviteId, "owner", DateTimeOffset.UtcNow));
            Assert.Null(store.AcceptInvite(sessionId, revokedTokenHash, "member-c", "Dispatcher", DateTimeOffset.UtcNow));

            var expiredTokenHash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(Guid.NewGuid().ToString("N"))));
            var creationTime = DateTimeOffset.UtcNow;
            var expiredInvite = store.CreateInvite(sessionId, "owner", "OperationsCoordinator", expiredTokenHash, creationTime.AddMinutes(1));
            Assert.NotNull(expiredInvite);
            Assert.Null(store.AcceptInvite(sessionId, expiredTokenHash, "member-d", "OperationsCoordinator", creationTime.AddMinutes(2)));
        }
        finally
        {
            await using var dataSource = NpgsqlDataSource.Create(connectionString!);
            await using (var invites = dataSource.CreateCommand("DELETE FROM session_invites WHERE session_id = @session"))
            {
                invites.Parameters.AddWithValue("session", sessionId);
                await invites.ExecuteNonQueryAsync();
            }
            await using (var members = dataSource.CreateCommand("DELETE FROM session_memberships WHERE session_id = @session"))
            {
                members.Parameters.AddWithValue("session", sessionId);
                await members.ExecuteNonQueryAsync();
            }
        }
    }

    private static async Task EnsureSchemaAsync(string connectionString)
    {
        var root = FindSolutionRoot();
        var migration = await File.ReadAllTextAsync(Path.Combine(root, "db", "schema", "026_session_memberships_invites.sql"));
        await using var dataSource = NpgsqlDataSource.Create(connectionString);
        await using var command = dataSource.CreateCommand(migration);
        await command.ExecuteNonQueryAsync();
    }

    private static string FindSolutionRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null)
        {
            if (File.Exists(Path.Combine(directory.FullName, "Alarm112.sln")))
                return directory.FullName;
            directory = directory.Parent;
        }
        throw new DirectoryNotFoundException("Could not locate Alarm112.sln.");
    }
}
