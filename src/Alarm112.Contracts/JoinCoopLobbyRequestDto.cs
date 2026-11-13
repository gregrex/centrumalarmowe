using System.ComponentModel.DataAnnotations;

namespace Alarm112.Contracts;

/// <summary>Dolaczenie do lobby coop po kodzie zaproszenia (docs/network/06).</summary>
public sealed class JoinCoopLobbyRequestDto
{
    [Required(ErrorMessage = "PlayerId is required.")]
    [StringLength(64, MinimumLength = 1, ErrorMessage = "PlayerId must be 1-64 characters.")]
    [RegularExpression(@"^[a-zA-Z0-9\-_.]+$", ErrorMessage = "PlayerId contains invalid characters.")]
    public required string PlayerId { get; set; }

    [Required(ErrorMessage = "DisplayName is required.")]
    [StringLength(48, MinimumLength = 1, ErrorMessage = "DisplayName must be 1-48 characters.")]
    public required string DisplayName { get; set; }

    [Required(ErrorMessage = "Role is required.")]
    [AllowedValues("CallOperator", "Dispatcher", "OperationsCoordinator", "CrisisOfficer", "role.operator", "role.dispatcher", "role.coordinator", "role.crisis_officer",
        ErrorMessage = "Role must be one of: CallOperator, Dispatcher, OperationsCoordinator, CrisisOfficer.")]
    public required string Role { get; set; }
}