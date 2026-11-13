namespace Alarm112.Application.Models;

/// <summary>
/// Okno obecnosci w lobby coop. docs/network/04 podaje przedzial produktowy 30-90 s;
/// konfiguracja jest clampowana do 5-600 s, aby bledne ustawienie nie zablokowalo lobby.
/// Wartosc nie dodatnia oznacza domyslne okno 60 s.
/// </summary>
public sealed record LobbyPresenceOptions(int ReconnectWindowSeconds)
{
    public const int DefaultReconnectWindowSeconds = 60;
    public const int MinReconnectWindowSeconds = 5;
    public const int MaxReconnectWindowSeconds = 600;

    public int EffectiveReconnectWindowSeconds =>
        ReconnectWindowSeconds <= 0
            ? DefaultReconnectWindowSeconds
            : Math.Clamp(ReconnectWindowSeconds, MinReconnectWindowSeconds, MaxReconnectWindowSeconds);

    public TimeSpan ReconnectWindow => TimeSpan.FromSeconds(EffectiveReconnectWindowSeconds);
}