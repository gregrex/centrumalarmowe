namespace Alarm112.Application.Models;

/// <summary>
/// Blad domenowy operacji na lobby coop. Kod jest stabilnym identyfikatorem bledu
/// (np. role_taken, lobby_started), ktory warstwa HTTP mapuje na status odpowiedzi.
/// </summary>
public sealed class LobbyDomainException : Exception
{
    public LobbyDomainException(string code)
        : base(code)
    {
        Code = code;
    }

    public string Code { get; }
}