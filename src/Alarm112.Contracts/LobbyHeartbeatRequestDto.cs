using System.ComponentModel.DataAnnotations;

namespace Alarm112.Contracts;

/// <summary>
/// Utrzymanie obecnosci w lobby coop (docs/network/04). Serwer odswieza LastSeenUtc,
/// a gracz bez heartbeatu dluzej niz okno reconnect jest oznaczany jako rozlaczony.
/// </summary>
public sealed class LobbyHeartbeatRequestDto
{
    [Required(ErrorMessage = "PlayerId is required.")]
    [StringLength(64, MinimumLength = 1, ErrorMessage = "PlayerId must be 1-64 characters.")]
    [RegularExpression(@"^[a-zA-Z0-9\-_.]+$", ErrorMessage = "PlayerId contains invalid characters.")]
    public required string PlayerId { get; set; }
}