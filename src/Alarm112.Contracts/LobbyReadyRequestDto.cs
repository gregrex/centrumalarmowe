using System.ComponentModel.DataAnnotations;

namespace Alarm112.Contracts;

/// <summary>
/// Gotowosc gracza w lobby coop (docs/network/12). Host moze wystartowac sesje rowniez gdy
/// nie wszyscy sa gotowi - swiadome uproszczenie MVP, zeby telefon nie moze zablokowac lobby.
/// </summary>
public sealed class LobbyReadyRequestDto
{
    [Required(ErrorMessage = "PlayerId is required.")]
    [StringLength(64, MinimumLength = 1, ErrorMessage = "PlayerId must be 1-64 characters.")]
    [RegularExpression(@"^[a-zA-Z0-9\-_.]+$", ErrorMessage = "PlayerId contains invalid characters.")]
    public required string PlayerId { get; set; }

    public bool IsReady { get; set; }
}