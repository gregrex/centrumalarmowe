namespace Alarm112.Application.Models;

public sealed record AdminContentVersionRecord(
    long Id,
    string BundleKey,
    string Revision,
    string PayloadJson,
    string LifecycleState,
    string? Notes,
    string CreatedBy,
    DateTimeOffset CreatedAtUtc,
    string? ReviewedBy,
    DateTimeOffset? ReviewedAtUtc,
    string? ReleasedBy,
    DateTimeOffset? ReleasedAtUtc,
    DateTimeOffset? ArchivedAtUtc);
