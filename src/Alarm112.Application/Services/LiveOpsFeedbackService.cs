using Alarm112.Application.Interfaces;
using Alarm112.Application.Models;
using Alarm112.Contracts;

namespace Alarm112.Application.Services;

public sealed class LiveOpsFeedbackService(
    ILiveOpsFeedbackStore store,
    TimeProvider clock) : ILiveOpsFeedbackService
{
    private static readonly HashSet<string> Severities = new(StringComparer.OrdinalIgnoreCase) { "P0", "P1", "P2", "P3" };
    private static readonly HashSet<string> Statuses = new(StringComparer.OrdinalIgnoreCase) { "Open", "Triaged", "InProgress", "Resolved", "Rejected" };

    public async Task<LiveOpsFeedbackAcceptedDto> CreateAsync(
        LiveOpsFeedbackRequestDto request,
        CancellationToken cancellationToken = default)
    {
        var error = Validate(request.BuildId, request.Title, request.Severity, request.Description,
            request.RecommendedAction, request.Owner, request.Status);
        if (error is not null) return new LiveOpsFeedbackAcceptedDto(false, null, error);
        var now = clock.GetUtcNow();
        var record = new LiveOpsFeedbackRecord(
            0, request.BuildId.Trim(), request.Title.Trim(), request.Severity.Trim().ToUpperInvariant(),
            request.Description.Trim(), request.RecommendedAction.Trim(), request.Owner.Trim(),
            request.Status.Trim(), string.IsNullOrWhiteSpace(request.SessionId) ? null : request.SessionId.Trim(), now, now);
        var created = await store.CreateAsync(record, cancellationToken);
        return new LiveOpsFeedbackAcceptedDto(true, ToDto(created), "Feedback created.");
    }

    public async Task<IReadOnlyCollection<LiveOpsFeedbackDto>> ListAsync(
        string? buildId, string? status, int limit = 100,
        CancellationToken cancellationToken = default)
        => (await store.ListAsync(Clean(buildId), Clean(status), Math.Clamp(limit, 1, 500), cancellationToken))
            .Select(ToDto).ToArray();

    public async Task<LiveOpsFeedbackAcceptedDto> UpdateAsync(
        long id, LiveOpsFeedbackUpdateDto request,
        CancellationToken cancellationToken = default)
    {
        if (id < 1) return new LiveOpsFeedbackAcceptedDto(false, null, "Feedback id is invalid.");
        var current = (await store.ListAsync(null, null, 500, cancellationToken)).FirstOrDefault(item => item.Id == id);
        if (current is null) return new LiveOpsFeedbackAcceptedDto(false, null, "Feedback was not found.");
        var severity = Clean(request.Severity) ?? current.Severity;
        var action = Clean(request.RecommendedAction) ?? current.RecommendedAction;
        var owner = Clean(request.Owner) ?? current.Owner;
        var status = Clean(request.Status) ?? current.Status;
        var description = Clean(request.Description) ?? current.Description;
        var error = Validate(current.BuildId, current.Title, severity, description, action, owner, status);
        if (error is not null) return new LiveOpsFeedbackAcceptedDto(false, null, error);
        var updated = await store.UpdateAsync(id, current with
        {
            Severity = severity.ToUpperInvariant(), RecommendedAction = action,
            Owner = owner, Status = status, Description = description, UpdatedAtUtc = clock.GetUtcNow()
        }, cancellationToken);
        return updated is null
            ? new LiveOpsFeedbackAcceptedDto(false, null, "Feedback was not found.")
            : new LiveOpsFeedbackAcceptedDto(true, ToDto(updated), "Feedback updated.");
    }

    private static string? Validate(string buildId, string title, string severity, string description,
        string recommendedAction, string owner, string status)
    {
        if (string.IsNullOrWhiteSpace(buildId) || buildId.Length > 120) return "BuildId is required and must be at most 120 characters.";
        if (string.IsNullOrWhiteSpace(title) || title.Length > 200) return "Title is required and must be at most 200 characters.";
        if (!Severities.Contains(severity)) return "Severity must be P0, P1, P2 or P3.";
        if (string.IsNullOrWhiteSpace(description) || description.Length > 4000) return "Description is required and must be at most 4000 characters.";
        if (string.IsNullOrWhiteSpace(recommendedAction) || recommendedAction.Length > 1000) return "RecommendedAction is required and must be at most 1000 characters.";
        if (string.IsNullOrWhiteSpace(owner) || owner.Length > 120) return "Owner is required and must be at most 120 characters.";
        if (!Statuses.Contains(status)) return "Status must be Open, Triaged, InProgress, Resolved or Rejected.";
        return null;
    }

    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    private static LiveOpsFeedbackDto ToDto(LiveOpsFeedbackRecord item) => new(
        item.Id, item.BuildId, item.Title, item.Severity, item.Description, item.RecommendedAction,
        item.Owner, item.Status, item.SessionId, item.CreatedAtUtc, item.UpdatedAtUtc);
}
