using Alarm112.Contracts;

namespace Alarm112.Application.Interfaces;

/// <summary>
/// Wspoldzielony, serializowalny stan pojedynczej shared action w kolejce (docs/network/08).
/// Reprezentacja przetrzymywana w <see cref="ISharedActionStateStore"/>, dzieki czemu wiele wezlow
/// API widzi te sama kolejke (multi-node). Mapuje 1:1 z wewnetrznym Entirem koordynatora.
/// </summary>
public sealed record SharedActionContributionState(
    string Role,
    bool IsBot,
    string ReasonCode);

public sealed record SharedActionEntryState(
    string SessionId,
    string SharedActionId,
    string IncidentId,
    string ActionType,
    string RequestedByRole,
    IReadOnlyList<string> RequiredRoles,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset ExpiresAtUtc,
    string State,
    string ResultCode,
    DateTimeOffset? CompletedAtUtc,
    IReadOnlyList<SharedActionContributionState> Acks,
    IReadOnlyList<string> ReasonCodes,
    IReadOnlyList<SessionTimelineItemDto> Timeline);
