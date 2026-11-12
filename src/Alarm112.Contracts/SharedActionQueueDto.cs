namespace Alarm112.Contracts;

/// <summary>
/// Stan pojedynczej shared action w kolejce potwierdzan (docs/network/08, docs/ui/16).
/// </summary>
public sealed record SharedActionQueueItemDto(
    string SharedActionId,
    string IncidentId,
    string ActionType,
    string State,
    string RequestedByRole,
    IReadOnlyCollection<string> RequiredRoles,
    IReadOnlyCollection<string> AckedRoles,
    IReadOnlyCollection<string> BotAssistedRoles,
    IReadOnlyCollection<string> ReasonCodes,
    string ResultCode,
    int SecondsRemaining,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset ExpiresAtUtc);

/// <summary>
/// Podglad kolejki shared actions dla HUDu: liczniki stanow + timeline reason codes.
/// </summary>
public sealed record SharedActionQueueDto(
    string SessionId,
    int AwaitingAck,
    int Resolved,
    int Conflict,
    int Expired,
    IReadOnlyCollection<SharedActionQueueItemDto> Items,
    IReadOnlyCollection<SessionTimelineItemDto> Timeline);