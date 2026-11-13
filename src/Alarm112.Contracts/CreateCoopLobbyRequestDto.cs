using System.ComponentModel.DataAnnotations;

namespace Alarm112.Contracts;

/// <summary>Zasada nowego lobby coop: host podaje role, ktora zajmuje (docs/network/06).</summary>
public sealed class CreateCoopLobbyRequestDto
{
    [Required(ErrorMessage = "HostRole is required.")]
    [AllowedValues("CallOperator", "Dispatcher", "OperationsCoordinator", "CrisisOfficer", "role.operator", "role.dispatcher", "role.coordinator", "role.crisis_officer",
        ErrorMessage = "HostRole must be one of: CallOperator, Dispatcher, OperationsCoordinator, CrisisOfficer.")]
    public required string HostRole { get; set; }

    [Required(ErrorMessage = "HostDisplayName is required.")]
    [StringLength(48, MinimumLength = 1, ErrorMessage = "HostDisplayName must be 1-48 characters.")]
    public required string HostDisplayName { get; set; }

    [StringLength(64, MinimumLength = 1, ErrorMessage = "HostPlayerId must be 1-64 characters.")]
    [RegularExpression(@"^[a-zA-Z0-9\-_.]+$", ErrorMessage = "HostPlayerId contains invalid characters.")]
    public string? HostPlayerId { get; set; }
}