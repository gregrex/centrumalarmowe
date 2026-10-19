using Alarm112.Contracts;
using Alarm112.Infrastructure.Persistence;
using Microsoft.Extensions.Logging.Abstractions;

namespace Alarm112.Api.Tests;

/// <summary>
/// Verifies PostgreSQL outages are surfaced and never presented as durable cache success.
/// A closed local port keeps these tests independent of an installed database.
/// </summary>
public sealed class PostgresSessionStoreTests : IDisposable
{
    private const string UnreachableConnStr = "Host=127.0.0.1;Port=9;Database=noexist;Username=nobody;Password=bad;Timeout=1;Command Timeout=1";
    private readonly PostgresSessionStore _store = new(UnreachableConnStr, NullLogger<PostgresSessionStore>.Instance);

    public void Dispose() => _store.Dispose();

    private static SessionSnapshotDto MakeSnapshot(string id) =>
        new(id, "CODE1", "Lobby", [], [], [], []);

    [Fact]
    public void TryGet_WhenDatabaseUnavailable_ThrowsInsteadOfReportingMissingSession()
    {
        Assert.ThrowsAny<Exception>(() => _store.TryGet("s1"));
    }

    [Fact]
    public void GetOrAdd_WhenDatabaseUnavailable_DoesNotCallFactoryOrReturnEphemeralSnapshot()
    {
        var factoryCalled = false;

        Assert.ThrowsAny<Exception>(() => _store.GetOrAdd("s2", id =>
        {
            factoryCalled = true;
            return MakeSnapshot(id);
        }));

        Assert.False(factoryCalled);
    }

    [Fact]
    public void Save_WhenDatabaseUnavailable_ThrowsInsteadOfReportingSuccess()
    {
        Assert.ThrowsAny<Exception>(() => _store.Save(MakeSnapshot("s3")));
    }

    [Fact]
    public void GetActiveSessionIds_WhenDatabaseUnavailable_DoesNotReturnPartialLocalList()
    {
        Assert.ThrowsAny<Exception>(() => _store.GetActiveSessionIds());
    }

    [Fact]
    public void Remove_WhenDatabaseUnavailable_DoesNotReportSessionAsRemoved()
    {
        Assert.ThrowsAny<Exception>(() => _store.Remove("s4"));
    }

    [Fact]
    public void CanConnect_WhenDatabaseUnavailable_ReturnsFailureAndDiagnostic()
    {
        Assert.False(_store.CanConnect(out var error));
        Assert.False(string.IsNullOrWhiteSpace(error));
    }
}
