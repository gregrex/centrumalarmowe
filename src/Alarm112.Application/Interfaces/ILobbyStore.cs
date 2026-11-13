using Alarm112.Contracts;

namespace Alarm112.Application.Interfaces;

/// <summary>
/// Trwały w ramach procesu magazyn stanu lobby coop. Kluczem jest lobbyId,
/// dodatkowy indeks po kodzie zaproszenia umozliwia dolaczenie bez znajomosci id.
/// </summary>
public interface ILobbyStore
{
    LobbyDto? FindById(string lobbyId);
    LobbyDto? FindByCode(string lobbyCode);
    bool CodeExists(string lobbyCode);
    void Save(LobbyDto lobby);
}