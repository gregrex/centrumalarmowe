using System.ComponentModel.DataAnnotations;

namespace Alarm112.Contracts;

/// <summary>
/// Polecenie akcji dyspozytora — assign / reroute / reinforce / hold.
/// Idempotentne: CorrelationId zabezpiecza przed duplikatami.
/// </summary>
public sealed class DispatchActionDto : IValidatableObject
{
    [Required]
    [StringLength(128, MinimumLength = 1)]
    [RegularExpression(@"^[a-zA-Z0-9\-_]+$", ErrorMessage = "SessionId contains invalid characters.")]
    public required string SessionId { get; set; }

    [Required]
    [StringLength(64, MinimumLength = 1)]
    public required string ActorId { get; set; }

    [Required]
    [AllowedValues("Dispatcher", "OperationsCoordinator", "CrisisOfficer",
        ErrorMessage = "ActorRole must be one of: Dispatcher, OperationsCoordinator, CrisisOfficer.")]
    public required string ActorRole { get; set; }

    [Required]
    [AllowedValues("assign", "reroute", "reinforce", "hold",
        ErrorMessage = "ActionType must be one of: assign, reroute, reinforce, hold.")]
    public required string ActionType { get; set; }

    /// <summary>Identyfikator jednostki ratowniczej. Wymagany dla assign/reroute/reinforce/hold.</summary>
    [Required]
    [StringLength(64, MinimumLength = 1)]
    [RegularExpression(@"^[a-zA-Z0-9\-_\.]+$")]
    public required string UnitId { get; set; }

    /// <summary>Cel incydent. Wymagany dla assign/reroute/reinforce. Opcjonalny dla hold.</summary>
    [StringLength(64)]
    [RegularExpression(@"^[a-zA-Z0-9\-_\.]*$")]
    public string? IncidentId { get; set; }

    [Required]
    [StringLength(64, MinimumLength = 1)]
    public required string CorrelationId { get; set; }

    public bool IsBot { get; set; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        // Business rule: only the hold action may omit an incident target.
        if (ActionType is not "hold" && string.IsNullOrWhiteSpace(IncidentId))
        {
            yield return new ValidationResult(
                "IncidentId is required for assign, reroute and reinforce actions.",
                [nameof(IncidentId)]);
        }
    }
}
