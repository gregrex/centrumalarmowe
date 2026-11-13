using System.Collections.Concurrent;
using System.Security.Cryptography;
using Alarm112.Application.Factories;
using Alarm112.Application.Interfaces;
using Alarm112.Application.Models;
using Alarm112.Contracts;

namespace Alarm112.Application.Services;

/// <summary>
/// Lobby coop: tworzenie, dołączanie po kodzie, opuszczanie i start sesji.
/// Stan lobby żyje w procesie (ILobbyStore), a po starcie autorytet rozgrywki przejmuje ISessionStore.
/// Obsada ludzka nie duplikuje ról (AGENTS.md pkt 3), braki ról domykają boty (AGENTS.md pkt 8).
/// </summary>
public sealed class LobbyService : ILobbyService
{
    private const string DemoLobbyId = "LOBBY-DEMO";
    private const string DemoLobbyCode = "112ABC";
    private const string ScenarioId = "scenario.verticalslice.quickplay";
    private const string LockPrefix = "lobby:";
    private const string CodeAlphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
    private const int LobbyCodeLength = 6;
    private const int SessionCodeLength = 5;
    private const int CodeRetries = 25;
    private static readonly TimeSpan LockTtl = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan LockWait = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan InviteTtl = TimeSpan.FromHours(1);

    private readonly ILobbyStore _store;
    private readonly ISessionStore _sessions;
    private readonly ISessionMembershipStore _memberships;
    private readonly IDistributedLockService _locks;
    private readonly LobbyPresenceOptions _presence;
    private readonly TimeProvider _time;
    private readonly ConcurrentDictionary<string, SemaphoreSlim> _localLocks = new(StringComparer.Ordinal);
    private readonly SemaphoreSlim _creationLock = new(1, 1);

    public LobbyService(
        ILobbyStore store,
        ISessionStore sessions,
        ISessionMembershipStore memberships,
        IDistributedLockService locks,
        LobbyPresenceOptions presence,
        TimeProvider timeProvider)
    {
        _store = store;
        _sessions = sessions;
        _memberships = memberships;
        _locks = locks;
        _presence = presence;
        _time = timeProvider;
    }

    public Task<LobbyDto> CreateDemoLobbyAsync(CancellationToken cancellationToken)
    {
        var existing = _store.FindById(DemoLobbyId);
        if (existing is not null)
            return Task.FromResult(existing);

        var lobby = BuildDemoLobby();
        _store.Save(lobby);
        return Task.FromResult(lobby);
    }

    public Task<LobbyDto> GetLobbyAsync(string lobbyIdOrCode, CancellationToken cancellationToken)
    {
        var lobby = Resolve(lobbyIdOrCode);
        if (lobby is null &&
            (string.Equals(lobbyIdOrCode, DemoLobbyId, StringComparison.Ordinal) ||
             string.Equals(lobbyIdOrCode, DemoLobbyCode, StringComparison.OrdinalIgnoreCase)))
        {
            lobby = BuildDemoLobby();
            _store.Save(lobby);
        }

        if (lobby is null)
            return Task.FromException<LobbyDto>(new LobbyDomainException("lobby_not_found"));

        return WithLobbyLockAsync(lobby.LobbyId, () => TouchCoreAsync(lobby.LobbyId), cancellationToken);
    }

    public async Task<LobbyDto> CreateLobbyAsync(CreateCoopLobbyRequestDto request, CancellationToken cancellationToken)
    {
        var hostRole = VerticalSliceFactory.NormalizeRole(request.HostRole);
        var hostPlayerId = string.IsNullOrWhiteSpace(request.HostPlayerId)
            ? "player-" + Guid.NewGuid().ToString("N")
            : request.HostPlayerId;

        await _creationLock.WaitAsync(cancellationToken);
        try
        {
            string? code = null;
            for (var attempt = 0; attempt < CodeRetries && code is null; attempt++)
            {
                var candidate = RandomCode(LobbyCodeLength);
                if (!_store.CodeExists(candidate) && !string.Equals(candidate, DemoLobbyCode, StringComparison.OrdinalIgnoreCase))
                    code = candidate;
            }

            if (code is null)
                throw new LobbyDomainException("lobby_code_exhausted");

            var lobby = new LobbyDto(
                Guid.NewGuid().ToString("N"),
                code,
                LobbyStates.WaitingForPlayers,
                ScenarioId,
                [new LobbyPlayerDto(hostPlayerId, request.HostDisplayName, hostRole, false, false, true, _time.GetUtcNow())],
                true,
                hostPlayerId,
                null);

            _store.Save(lobby);
            return lobby;
        }
        finally
        {
            _creationLock.Release();
        }
    }

    public Task<LobbyDto> JoinLobbyAsync(string lobbyCode, JoinCoopLobbyRequestDto request, CancellationToken cancellationToken)
    {
        var resolved = Resolve(lobbyCode) ?? throw new LobbyDomainException("lobby_not_found");
        return WithLobbyLockAsync(resolved.LobbyId, () => JoinCoreAsync(resolved.LobbyId, request), cancellationToken);
    }

    public Task<LobbyDto> LeaveLobbyAsync(string lobbyId, string playerId, CancellationToken cancellationToken) =>
        WithLobbyLockAsync(lobbyId, () => LeaveCoreAsync(lobbyId, playerId), cancellationToken);

    public Task<CoopLobbyStartResultDto> StartLobbyAsync(string lobbyCode, CancellationToken cancellationToken)
    {
        var resolved = Resolve(lobbyCode) ?? throw new LobbyDomainException("lobby_not_found");
        return WithLobbyLockAsync(resolved.LobbyId, () => StartCoreAsync(resolved.LobbyId), cancellationToken);
    }

    public Task<LobbyDto> SetReadyAsync(string lobbyCode, LobbyReadyRequestDto request, CancellationToken cancellationToken)
    {
        var resolved = Resolve(lobbyCode) ?? throw new LobbyDomainException("lobby_not_found");
        return WithLobbyLockAsync(resolved.LobbyId, () => SetReadyCoreAsync(resolved.LobbyId, request), cancellationToken);
    }

    public Task<LobbyDto> HeartbeatAsync(string lobbyCode, LobbyHeartbeatRequestDto request, CancellationToken cancellationToken)
    {
        var resolved = Resolve(lobbyCode) ?? throw new LobbyDomainException("lobby_not_found");
        return WithLobbyLockAsync(resolved.LobbyId, () => HeartbeatCoreAsync(resolved.LobbyId, request), cancellationToken);
    }

    private Task<LobbyDto> JoinCoreAsync(string lobbyId, JoinCoopLobbyRequestDto request)
    {
        var current = RequireLobby(lobbyId);
        if (string.Equals(current.State, LobbyStates.InMatch, StringComparison.Ordinal))
            throw new LobbyDomainException("lobby_started");

        var role = VerticalSliceFactory.NormalizeRole(request.Role);

        if (current.Players.Any(player => string.Equals(player.PlayerId, request.PlayerId, StringComparison.Ordinal)))
            throw new LobbyDomainException("player_in_lobby");

        if (current.Players.Any(player => !player.IsBot &&
                string.Equals(VerticalSliceFactory.NormalizeRole(player.RoleId), role, StringComparison.Ordinal)))
            throw new LobbyDomainException("role_taken");

        var players = current.Players.ToList();
        players.Add(new LobbyPlayerDto(request.PlayerId, request.DisplayName, role, false, false, true, _time.GetUtcNow()));

        var joined = ApplyPresence(current with { Players = players });
        _store.Save(joined);
        return Task.FromResult(joined);
    }

    private Task<LobbyDto> LeaveCoreAsync(string lobbyId, string playerId)
    {
        var current = RequireLobby(lobbyId);
        if (string.Equals(current.State, LobbyStates.InMatch, StringComparison.Ordinal))
            throw new LobbyDomainException("lobby_started");

        var remaining = current.Players
            .Where(player => !string.Equals(player.PlayerId, playerId, StringComparison.Ordinal))
            .ToList();

        if (remaining.Count == current.Players.Count)
            throw new LobbyDomainException("player_not_in_lobby");

        var host = string.Equals(current.HostPlayerId, playerId, StringComparison.Ordinal)
            ? remaining.FirstOrDefault(player => !player.IsBot)?.PlayerId
            : current.HostPlayerId;

        var left = ApplyPresence(current with { Players = remaining, HostPlayerId = host });
        _store.Save(left);
        return Task.FromResult(left);
    }

    private Task<CoopLobbyStartResultDto> StartCoreAsync(string lobbyId)
    {
        var current = RequireLobby(lobbyId);

        if (string.Equals(current.State, LobbyStates.InMatch, StringComparison.Ordinal) && current.SessionId is not null)
        {
            var resumed = _sessions.TryGet(current.SessionId);
            if (resumed is not null)
                return Task.FromResult(new CoopLobbyStartResultDto(current, resumed));
        }

        if (string.IsNullOrWhiteSpace(current.HostPlayerId))
            throw new LobbyDomainException("host_required");

        var humans = current.Players
            .Where(player => !player.IsBot)
            .Select(player => new LobbyOccupant(player.PlayerId, player.DisplayName, VerticalSliceFactory.NormalizeRole(player.RoleId)))
            .ToList();

        if (humans.Count == 0)
            throw new LobbyDomainException("lobby_empty");

        var occupants = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var human in humans)
            occupants[human.Role] = human.PlayerId;

        var sessionId = "coop-" + Guid.NewGuid().ToString("N");
        var sessionCode = RandomCode(SessionCodeLength);
        var session = VerticalSliceFactory.CreateCoopSession(sessionId, sessionCode, occupants);
        _sessions.Save(session);

        var host = humans.FirstOrDefault(human => string.Equals(human.PlayerId, current.HostPlayerId, StringComparison.Ordinal)) ?? humans[0];
        var now = DateTimeOffset.UtcNow;
        _memberships.RegisterOwner(sessionId, host.PlayerId, host.Role);

        foreach (var human in humans)
        {
            if (string.Equals(human.PlayerId, host.PlayerId, StringComparison.Ordinal))
                continue;

            var invite = _memberships.CreateInvite(sessionId, host.PlayerId, human.Role, Guid.NewGuid().ToString("N"), now.Add(InviteTtl));
            if (invite is not null)
                _memberships.AcceptInvite(sessionId, invite.TokenHash, human.PlayerId, human.Role, now);
        }

        var roster = humans
            .Select(human => new LobbyPlayerDto(human.PlayerId, human.DisplayName, human.Role, false, true, true))
            .ToList();

        foreach (var role in VerticalSliceFactory.CanonicalRoles)
        {
            if (!occupants.ContainsKey(role))
                roster.Add(new LobbyPlayerDto("bot." + role.ToLowerInvariant(), "BOT " + role, role, true, true, true));
        }

        var started = current with
        {
            State = LobbyStates.InMatch,
            Players = roster,
            BotFillEnabled = true,
            SessionId = sessionId
        };

        _store.Save(started);
        return Task.FromResult(new CoopLobbyStartResultDto(started, session));
    }

    private sealed record LobbyOccupant(string PlayerId, string DisplayName, string Role);

    private Task<LobbyDto> TouchCoreAsync(string lobbyId)
    {
        var current = RequireLobby(lobbyId);
        var swept = ApplyPresence(current);
        if (!swept.Equals(current))
            _store.Save(swept);

        return Task.FromResult(swept);
    }

    private Task<LobbyDto> SetReadyCoreAsync(string lobbyId, LobbyReadyRequestDto request)
    {
        var current = RequireLobby(lobbyId);
        if (string.Equals(current.State, LobbyStates.InMatch, StringComparison.Ordinal))
            throw new LobbyDomainException("lobby_started");

        var players = current.Players.ToList();
        var index = players.FindIndex(player => string.Equals(player.PlayerId, request.PlayerId, StringComparison.Ordinal));
        if (index < 0 || players[index].IsBot)
            throw new LobbyDomainException("player_not_in_lobby");

        players[index] = players[index] with { IsReady = request.IsReady, LastSeenUtc = _time.GetUtcNow() };
        var updated = ApplyPresence(current with { Players = players });
        _store.Save(updated);
        return Task.FromResult(updated);
    }

    private Task<LobbyDto> HeartbeatCoreAsync(string lobbyId, LobbyHeartbeatRequestDto request)
    {
        var current = RequireLobby(lobbyId);
        var players = current.Players.ToList();
        var index = players.FindIndex(player => string.Equals(player.PlayerId, request.PlayerId, StringComparison.Ordinal));
        if (index < 0)
            throw new LobbyDomainException("player_not_in_lobby");

        if (players[index].IsBot)
            return Task.FromResult(ApplyPresence(current));

        players[index] = players[index] with { IsConnected = true, LastSeenUtc = _time.GetUtcNow() };
        var updated = ApplyPresence(current with { Players = players });
        _store.Save(updated);
        return Task.FromResult(updated);
    }

    /// <summary>
    /// Presence sweep plus przeliczenie stanu lobby. Gracz bez LastSeenUtc (demo lobby) zostaje
    /// polaczony, a rola rozlaczonego gracza pozostaje zarezerwowana w oknie reconnect (docs/network/04).
    /// </summary>
    private LobbyDto ApplyPresence(LobbyDto lobby)
    {
        var now = _time.GetUtcNow();
        var window = _presence.ReconnectWindow;
        var players = lobby.Players.ToList();
        var changed = false;
        for (var i = 0; i < players.Count; i++)
        {
            var player = players[i];
            var connected = player.LastSeenUtc is null || now - player.LastSeenUtc.Value <= window;
            if (player.IsConnected == connected)
                continue;

            players[i] = player with { IsConnected = connected };
            changed = true;
        }

        var swept = changed ? lobby with { Players = players } : lobby;
        var state = RecomputeState(swept);
        return string.Equals(swept.State, state, StringComparison.Ordinal) ? swept : swept with { State = state };
    }

    /// <summary>
    /// ReadyCheck pojawia sie gdy wszyscy gracze-ludzie sa gotowi (docs/network/12).
    /// InMatch jest stanem koncowym lobby i nie jest nadpisywane.
    /// </summary>
    private static string RecomputeState(LobbyDto lobby)
    {
        if (string.Equals(lobby.State, LobbyStates.InMatch, StringComparison.Ordinal))
            return LobbyStates.InMatch;

        var humans = lobby.Players.Where(player => !player.IsBot).ToList();
        return humans.Count > 0 && humans.All(player => player.IsReady)
            ? LobbyStates.ReadyCheck
            : LobbyStates.WaitingForPlayers;
    }

    private LobbyDto RequireLobby(string lobbyId) =>
        _store.FindById(lobbyId) ?? throw new LobbyDomainException("lobby_not_found");

    private LobbyDto? Resolve(string lobbyIdOrCode)
    {
        var byId = _store.FindById(lobbyIdOrCode);
        return byId ?? _store.FindByCode(lobbyIdOrCode);
    }

    private static LobbyDto BuildDemoLobby()
    {
        IReadOnlyCollection<LobbyPlayerDto> players =
        [
            new("player.local", "Gracz lokalny", "role.operator", false, true, true),
            new("bot.dispatcher", "BOT Dispatcher", "role.dispatcher", true, true, true),
            new("bot.coordinator", "BOT Coordinator", "role.coordinator", true, true, true),
            new("bot.crisis", "BOT Crisis", "role.crisis_officer", true, true, true)
        ];

        return new LobbyDto(
            DemoLobbyId,
            DemoLobbyCode,
            LobbyStates.WaitingForPlayers,
            ScenarioId,
            players,
            true,
            "player.local",
            null);
    }

    private static string RandomCode(int length)
    {
        var chars = new char[length];
        for (var i = 0; i < length; i++)
            chars[i] = CodeAlphabet[RandomNumberGenerator.GetInt32(CodeAlphabet.Length)];

        return new string(chars);
    }

    private async Task<T> WithLobbyLockAsync<T>(string lobbyId, Func<Task<T>> operation, CancellationToken cancellationToken)
    {
        var local = _localLocks.GetOrAdd(lobbyId, _ => new SemaphoreSlim(1, 1));
        await local.WaitAsync(cancellationToken);
        try
        {
            await using var handle = await _locks.AcquireAsync(LockPrefix + lobbyId, LockTtl, LockWait, cancellationToken);
            return await operation();
        }
        finally
        {
            local.Release();
        }
    }
}