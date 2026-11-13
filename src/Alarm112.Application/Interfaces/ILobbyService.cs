using Alarm112.Contracts;

namespace Alarm112.Application.Interfaces;

public interface ILobbyService
{
    Task<LobbyDto> CreateDemoLobbyAsync(CancellationToken cancellationToken);

    Task<LobbyDto> GetLobbyAsync(string lobbyIdOrCode, CancellationToken cancellationToken);

    Task<LobbyDto> CreateLobbyAsync(CreateCoopLobbyRequestDto request, CancellationToken cancellationToken);

    Task<LobbyDto> JoinLobbyAsync(string lobbyCode, JoinCoopLobbyRequestDto request, CancellationToken cancellationToken);

    Task<LobbyDto> LeaveLobbyAsync(string lobbyId, string playerId, CancellationToken cancellationToken);

    Task<CoopLobbyStartResultDto> StartLobbyAsync(string lobbyCode, CancellationToken cancellationToken);

    Task<LobbyDto> SetReadyAsync(string lobbyCode, LobbyReadyRequestDto request, CancellationToken cancellationToken);

    Task<LobbyDto> HeartbeatAsync(string lobbyCode, LobbyHeartbeatRequestDto request, CancellationToken cancellationToken);
}