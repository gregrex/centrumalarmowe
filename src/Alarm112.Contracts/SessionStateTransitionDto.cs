using System.ComponentModel.DataAnnotations;

namespace Alarm112.Contracts;

public sealed class SessionStateTransitionRequest
{
    [Required]
    [AllowedValues("Draft", "Lobby", "Countdown", "Active", "Recovery", "Summary", "Archived")]
    public required string TargetState { get; set; }

    [StringLength(256)]
    public string? Reason { get; set; }
}

public sealed record SessionStateTransitionDto(
    bool Success,
    string SessionId,
    string FromState,
    string ToState,
    string Message);
