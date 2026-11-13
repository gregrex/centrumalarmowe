using System.Text.Json;
using Alarm112.Application.Factories;
using Alarm112.Application.Interfaces;
using Alarm112.Contracts;
using Alarm112.Domain;
using Microsoft.Extensions.Logging;

namespace Alarm112.Application.Services;

/// <summary>
/// Zarządza sesjami gry: tworzenie, odczyt, aplikowanie akcji gracza/bota oraz idempotentna deduplikacja.
/// </summary>
/// <remarks>
/// Idempotency cache akcji jest przechowywany w <see cref="IDistributedCacheService"/>
/// (Redis w produkcji, InMemory w dev/testach) — bezpieczne dla wdrożeń wielowęzłowych.
/// Locki sesji używają <see cref="IDistributedLockService"/>: Redis w produkcji (multi-node safe),
/// SemaphoreSlim w dev/testach.
/// </remarks>
public sealed class SessionService : ISessionService
{
    private static readonly TimeSpan ActionIdempotencyTtl = TimeSpan.FromMinutes(5);
    private static readonly TimeSpan SessionLockTtl = TimeSpan.FromSeconds(10);
    private static readonly TimeSpan SessionLockTimeout = TimeSpan.FromSeconds(8);

    private readonly ISessionStore _store;
    private readonly IDistributedCacheService _cache;
    private readonly IDistributedLockService _lockService;
    private readonly ILogger<SessionService> _logger;
    private readonly IIncidentCategoryCatalog? _categories;

    public SessionService(
        ISessionStore store,
        IDistributedCacheService cache,
        IDistributedLockService lockService,
        ILogger<SessionService> logger,
        IIncidentCategoryCatalog? categories = null)
    {
        _store = store;
        _cache = cache;
        _lockService = lockService;
        _logger = logger;
        _categories = categories;
    }

    /// <summary>Zwraca snapshot sesji lub <c>null</c> gdy sesja nie istnieje.</summary>
    public Task<SessionSnapshotDto?> GetSnapshotAsync(string sessionId, CancellationToken cancellationToken)
    {
        var snapshot = _store.TryGet(sessionId);
        return Task.FromResult(snapshot);
    }

    /// <summary>Tworzy nową sesję demo na podstawie <see cref="DemoFactory"/> i zapisuje ją w store.</summary>
    public Task<SessionSnapshotDto> CreateDemoSessionAsync(CancellationToken cancellationToken)
    {
        // Reserve this prefix so the API's anonymous-demo gate can distinguish
        // public demo sessions from private/showcase sessions by opaque ID.
        var sessionId = $"demo-{Guid.NewGuid():N}";
        var snapshot = DemoFactory.Create(sessionId);
        _store.Save(snapshot);
        return Task.FromResult(snapshot);
    }

    /// <summary>
    /// Tworzy sesję showcase z polską treścią (4 incydenty, 5 jednostek) do demonstracji HUD-a
    /// operatora i dyspozytora. Używana przez <c>POST /api/v1/showcase/start</c>.
    /// </summary>
    public Task<SessionSnapshotDto> CreateShowcaseSessionAsync(CancellationToken cancellationToken)
    {
        var sessionId = Guid.NewGuid().ToString("N");
        var snapshot = ShowcaseSessionFactory.Create(sessionId);
        _store.Save(snapshot);
        return Task.FromResult(snapshot);
    }

    /// <summary>Zwraca stronicowaną listę aktywnych sesji.</summary>
    public Task<PaginatedListDto<SessionSnapshotDto>> GetActiveSessionsAsync(int page, int pageSize, CancellationToken cancellationToken)
        => ListActiveSessionsAsync(page, pageSize, null, cancellationToken);

    /// <summary>Returns active sessions for operational/admin views, optionally filtered by lifecycle state.</summary>
    public Task<PaginatedListDto<SessionSnapshotDto>> ListActiveSessionsAsync(
        int page,
        int pageSize,
        string? state,
        CancellationToken cancellationToken)
    {
        if (page < 1) page = 1;
        pageSize = Math.Clamp(pageSize, 1, 100);

        var snapshots = _store.GetActiveSessionIds()
            .Select(id => _store.TryGet(id))
            .Where(snapshot => snapshot is not null)
            .Cast<SessionSnapshotDto>()
            .Where(snapshot => string.IsNullOrWhiteSpace(state) ||
                               string.Equals(snapshot.State, state, StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(snapshot => snapshot.LastUpdatedAt)
            .ThenBy(snapshot => snapshot.SessionId, StringComparer.Ordinal)
            .ToList();

        var totalCount = snapshots.Count;
        var totalPages = (int)Math.Ceiling(totalCount / (double)pageSize);

        var items = snapshots
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToList();

        return Task.FromResult(new PaginatedListDto<SessionSnapshotDto>(
            page,
            pageSize,
            totalCount,
            totalPages,
            items));
    }

    /// <summary>
    /// Przetwarza akcję gracza lub bota w kontekście sesji.
    /// Idempotentne: ponowne wywołanie z tym samym <c>CorrelationId</c> zwraca poprzedni wynik z <c>Duplicate=true</c>.
    /// </summary>
    public Task<SessionActionResultDto> ApplyActionAsync(
        string sessionId,
        SessionActionDto action,
        CancellationToken cancellationToken) =>
        ApplyActionCoreAsync(sessionId, action, requireBotRole: false, cancellationToken);

    public Task<SessionActionResultDto> ApplyBotActionAsync(
        string sessionId,
        SessionActionDto action,
        CancellationToken cancellationToken) =>
        ApplyActionCoreAsync(sessionId, action, requireBotRole: true, cancellationToken);

    private async Task<SessionActionResultDto> ApplyActionCoreAsync(
        string sessionId,
        SessionActionDto action,
        bool requireBotRole,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (!string.Equals(action.SessionId, sessionId, StringComparison.Ordinal))
        {
            return new SessionActionResultDto(
                false,
                sessionId,
                action.ActionType,
                "SessionId in the request body must match the route sessionId.");
        }

        var cacheKey = $"session:idem:{sessionId}:{action.CorrelationId}";
        var cachedResult = await _cache.GetAsync<SessionActionResultDto>(cacheKey, cancellationToken);
        if (cachedResult is not null)
            return cachedResult with { Duplicate = true, Message = $"Action '{action.ActionType}' already processed for correlation '{action.CorrelationId}'." };

        var sessionLock = await _lockService.AcquireAsync(
            $"session:{sessionId}", SessionLockTtl, SessionLockTimeout, cancellationToken);
        await using (sessionLock)
        {
            // Double-check after acquiring lock
            cachedResult = await _cache.GetAsync<SessionActionResultDto>(cacheKey, cancellationToken);
            if (cachedResult is not null)
                return cachedResult with { Duplicate = true, Message = $"Action '{action.ActionType}' already processed for correlation '{action.CorrelationId}'." };

            var snapshot = NormalizeSnapshot(_store.GetOrAdd(sessionId, id => DemoFactory.Create(id)));
            if (!SessionStateMachine.TryParse(snapshot.State, out var sessionState) ||
                sessionState is not (SessionState.Active or SessionState.Recovery))
            {
                var rejected = new SessionActionResultDto(
                    false,
                    sessionId,
                    action.ActionType,
                    $"Actions are not accepted while session is in state '{snapshot.State}'.");
                await _cache.SetAsync(cacheKey, rejected, ActionIdempotencyTtl, cancellationToken);
                return rejected;
            }

            if (requireBotRole && !snapshot.Roles.Any(role =>
                    string.Equals(role.Role, action.Role, StringComparison.OrdinalIgnoreCase) &&
                    !role.HasHuman && role.HasBot))
            {
                var rejected = new SessionActionResultDto(
                    false,
                    sessionId,
                    action.ActionType,
                    $"Bot no longer controls role '{action.Role}'.");
                await _cache.SetAsync(cacheKey, rejected, ActionIdempotencyTtl, cancellationToken);
                return rejected;
            }

            var outcome = action.ActionType switch
            {
                "dispatch" => ApplyDispatch(snapshot, action),
                "escalate" => await ApplyEscalationAsync(snapshot, action, cancellationToken),
                "resolve" => ApplyResolve(snapshot, action),
                "coordinate" => ApplyCoordinate(snapshot, action),
                "crisis_activate" => ApplyCrisisActivation(snapshot, action),
                _ => new ActionOutcome(snapshot, false, $"Unsupported action type '{action.ActionType}'.")
            };

            _store.Save(outcome.Snapshot);

            var result = new SessionActionResultDto(
                outcome.Success,
                sessionId,
                action.ActionType,
                outcome.Message);

            await _cache.SetAsync(cacheKey, result, ActionIdempotencyTtl, cancellationToken);
            return result;
        }
    }

    /// <inheritdoc/>
    public async Task<SessionStateTransitionDto> TransitionStateAsync(
        string sessionId,
        string targetState,
        string? reason,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var sessionLock = await _lockService.AcquireAsync(
            $"session:{sessionId}", SessionLockTtl, SessionLockTimeout, cancellationToken);
        await using (sessionLock)
        {
            var snapshot = _store.TryGet(sessionId);
            if (snapshot is null)
            {
                return new SessionStateTransitionDto(
                    false, sessionId, "Unknown", targetState, "Session was not found.");
            }

            if (!SessionStateMachine.TryParse(snapshot.State, out var current))
            {
                return new SessionStateTransitionDto(
                    false, sessionId, snapshot.State, targetState, "Current session state is invalid.");
            }

            if (!SessionStateMachine.TryParse(targetState, out var target))
            {
                return new SessionStateTransitionDto(
                    false, sessionId, current.ToString(), targetState, "Target session state is invalid.");
            }

            if (current == target)
            {
                return new SessionStateTransitionDto(
                    true, sessionId, current.ToString(), target.ToString(), "Session is already in the requested state.");
            }

            if (!SessionStateMachine.CanTransition(current, target))
            {
                return new SessionStateTransitionDto(
                    false,
                    sessionId,
                    current.ToString(),
                    target.ToString(),
                    $"Transition {current} -> {target} is not allowed.");
            }

            var message = string.IsNullOrWhiteSpace(reason)
                ? $"Session transitioned from {current} to {target}."
                : $"Session transitioned from {current} to {target}: {reason.Trim()}";
            var updated = AppendAlert(
                snapshot with { State = target.ToString(), LastUpdatedAt = DateTimeOffset.UtcNow },
                $"STATE-{Guid.NewGuid():N}",
                message,
                target == SessionState.Archived ? "Info" : "Warning");

            _store.Save(updated);
            _logger.LogInformation("Session {SessionId} transitioned {FromState} -> {ToState}. Reason: {Reason}",
                sessionId, current, target, reason ?? "n/a");

            return new SessionStateTransitionDto(true, sessionId, current.ToString(), target.ToString(), message);
        }
    }

    private SessionSnapshotDto NormalizeSnapshot(SessionSnapshotDto snapshot)
    {
        var normalizedRoles = snapshot.Roles
            .Select(role => role with { Role = NormalizeRole(role.Role) })
            .ToList();

        var normalizedIncidents = snapshot.Incidents
            .Select(incident => incident with { Status = NormalizeIncidentStatus(incident.Status) })
            .ToList();

        var normalizedUnits = snapshot.Units
            .Select(unit => unit with { Status = NormalizeUnitStatus(unit.Status) })
            .ToList();

        return snapshot with
        {
            Roles = normalizedRoles,
            Incidents = normalizedIncidents,
            Units = normalizedUnits
        };
    }

    private ActionOutcome ApplyDispatch(SessionSnapshotDto snapshot, SessionActionDto action)
    {
        if (!TryParsePayload(action, "dispatch", out var payload, out var parseFailure))
            return new ActionOutcome(snapshot, false, parseFailure);

        if (string.IsNullOrWhiteSpace(payload.IncidentId) || string.IsNullOrWhiteSpace(payload.UnitId))
        {
            return new ActionOutcome(snapshot, false, "Dispatch requires both incidentId and unitId in payloadJson.");
        }

        var incident = snapshot.Incidents.FirstOrDefault(i => i.IncidentId == payload.IncidentId);
        if (incident is null)
            return new ActionOutcome(snapshot, false, $"Incident '{payload.IncidentId}' was not found.");

        if (!string.Equals(incident.Status, "pending", StringComparison.OrdinalIgnoreCase) &&
            !string.Equals(incident.Status, "escalated", StringComparison.OrdinalIgnoreCase))
        {
            return new ActionOutcome(snapshot, false, $"Incident '{payload.IncidentId}' is not dispatchable from status '{incident.Status}'.");
        }

        var unit = snapshot.Units.FirstOrDefault(u => u.UnitId == payload.UnitId);
        if (unit is null)
            return new ActionOutcome(snapshot, false, $"Unit '{payload.UnitId}' was not found.");

        if (!string.Equals(unit.Status, "available", StringComparison.OrdinalIgnoreCase))
            return new ActionOutcome(snapshot, false, $"Unit '{payload.UnitId}' is not available from status '{unit.Status}'.");

        var updatedIncidents = snapshot.Incidents
            .Select(i => i.IncidentId == payload.IncidentId
                ? i with { Status = "dispatched" }
                : i)
            .ToList();

        var updatedUnits = snapshot.Units
            .Select(u => u.UnitId == payload.UnitId
                ? u with { Status = "dispatched" }
                : u)
            .ToList();

        return new ActionOutcome(
            AppendAlert(snapshot with { Incidents = updatedIncidents, Units = updatedUnits }, action, $"Dispatch assigned {payload.UnitId} to {payload.IncidentId}.", "Info"),
            true,
            $"Action 'dispatch' applied by {action.ActorId}.");
    }

    private async Task<ActionOutcome> ApplyEscalationAsync(
        SessionSnapshotDto snapshot,
        SessionActionDto action,
        CancellationToken cancellationToken)
    {
        var rules = await ResolveCategoryRulesAsync(cancellationToken);
        if (!TryParsePayload(action, "escalate", out var payload, out var parseFailure))
            return new ActionOutcome(snapshot, false, parseFailure);

        if (string.IsNullOrWhiteSpace(payload.IncidentId))
            return new ActionOutcome(snapshot, false, "Escalate requires incidentId in payloadJson.");

        var incident = snapshot.Incidents.FirstOrDefault(i => i.IncidentId == payload.IncidentId);
        if (incident is null)
            return new ActionOutcome(snapshot, false, $"Incident '{payload.IncidentId}' was not found.");

        if (string.Equals(incident.Status, "resolved", StringComparison.OrdinalIgnoreCase))
            return new ActionOutcome(snapshot, false, $"Incident '{payload.IncidentId}' is already resolved.");

        if (string.Equals(incident.Status, "escalated", StringComparison.OrdinalIgnoreCase))
        {
            return new ActionOutcome(snapshot, false, $"Incident '{payload.IncidentId}' is already escalated.");
        }

        var category = string.IsNullOrWhiteSpace(payload.Category)
            ? null
            : rules.Resolve(payload.Category);

        var updatedIncidents = snapshot.Incidents
            .Select(i => i.IncidentId == payload.IncidentId
                ? category is null
                    ? i with { Status = "escalated" }
                    : i with { Status = "escalated", Category = category.Key }
                : i)
            .ToList();

        var alertMessage = category is null
            ? $"Incident {payload.IncidentId} escalated."
            : $"Incident {payload.IncidentId} escalated with category {category.Key}.";

        return new ActionOutcome(
            AppendAlert(snapshot with { Incidents = updatedIncidents }, action, alertMessage, "Warning"),
            true,
            $"Action 'escalate' applied by {action.ActorId}.");
    }

    private ActionOutcome ApplyResolve(SessionSnapshotDto snapshot, SessionActionDto action)
    {
        if (!TryParsePayload(action, "resolve", out var payload, out var parseFailure))
            return new ActionOutcome(snapshot, false, parseFailure);

        if (string.IsNullOrWhiteSpace(payload.IncidentId) || string.IsNullOrWhiteSpace(payload.UnitId))
        {
            return new ActionOutcome(snapshot, false, "Resolve requires both incidentId and unitId in payloadJson.");
        }

        var incident = snapshot.Incidents.FirstOrDefault(i => i.IncidentId == payload.IncidentId);
        if (incident is null)
            return new ActionOutcome(snapshot, false, $"Incident '{payload.IncidentId}' was not found.");

        if (string.Equals(incident.Status, "resolved", StringComparison.OrdinalIgnoreCase))
        {
            return new ActionOutcome(snapshot, false, $"Incident '{payload.IncidentId}' is already resolved.");
        }

        var unit = snapshot.Units.FirstOrDefault(u => u.UnitId == payload.UnitId);
        if (unit is null)
            return new ActionOutcome(snapshot, false, $"Unit '{payload.UnitId}' was not found.");

        var updatedIncidents = snapshot.Incidents
            .Select(i => i.IncidentId == payload.IncidentId
                ? i with { Status = "resolved" }
                : i)
            .ToList();

        var updatedUnits = snapshot.Units
            .Select(u => u.UnitId == payload.UnitId
                ? u with { Status = "available" }
                : u)
            .ToList();

        return new ActionOutcome(
            AppendAlert(snapshot with { Incidents = updatedIncidents, Units = updatedUnits }, action, $"Incident {payload.IncidentId} resolved by {payload.UnitId}.", "Info"),
            true,
            $"Action 'resolve' applied by {action.ActorId}.");
    }

    private ActionOutcome ApplyCoordinate(SessionSnapshotDto snapshot, SessionActionDto action)
    {
        if (!TryParsePayload(action, "coordinate", out var payload, out var parseFailure))
            return new ActionOutcome(snapshot, false, parseFailure);

        if (string.IsNullOrWhiteSpace(payload.Signal))
            return new ActionOutcome(snapshot, false, "Coordinate requires signal in payloadJson.");

        var incidentSuffix = string.IsNullOrWhiteSpace(payload.IncidentId)
            ? string.Empty
            : $" dla incydentu {payload.IncidentId}";
        var message = $"Koordynacja: {payload.Signal}{incidentSuffix}.";
        return new ActionOutcome(
            AppendAlert(snapshot, action, message, "Info"),
            true,
            $"Action 'coordinate' applied by {action.ActorId}.");
    }

    private ActionOutcome ApplyCrisisActivation(SessionSnapshotDto snapshot, SessionActionDto action)
    {
        if (!TryParsePayload(action, "crisis_activate", out var payload, out var parseFailure))
            return new ActionOutcome(snapshot, false, parseFailure);

        if (string.IsNullOrWhiteSpace(payload.ProcedureType))
            return new ActionOutcome(snapshot, false, "Crisis activation requires procedureType in payloadJson.");

        var updatedIncidents = snapshot.Incidents
            .Select(incident => string.Equals(incident.Severity, "critical", StringComparison.OrdinalIgnoreCase) &&
                               !string.Equals(incident.Status, "resolved", StringComparison.OrdinalIgnoreCase)
                ? incident with { Status = "escalated" }
                : incident)
            .ToList();

        var message = $"Aktywowano procedurę kryzysową: {payload.ProcedureType}.";
        return new ActionOutcome(
            AppendAlert(snapshot with { Incidents = updatedIncidents }, action, message, "Critical"),
            true,
            $"Action 'crisis_activate' applied by {action.ActorId}.");
    }

    /// <summary>Slownik kategorii dla eskalacji operatora; brak katalogu = defaulty MVP.</summary>
    private async Task<IncidentCategoryRules> ResolveCategoryRulesAsync(CancellationToken cancellationToken)
        => _categories is null
            ? IncidentCategoryPolicy.Default()
            : await _categories.GetRulesAsync(cancellationToken);

    private bool TryParsePayload(SessionActionDto action, string actionName, out ActionPayload payload, out string failureMessage)
    {
        payload = new ActionPayload(null, null, null, null, null);

        if (string.IsNullOrWhiteSpace(action.PayloadJson))
        {
            failureMessage = $"Action '{actionName}' requires payloadJson.";
            return false;
        }

        try
        {
            using var doc = JsonDocument.Parse(action.PayloadJson);
            payload = new ActionPayload(
                doc.RootElement.TryGetProperty("incidentId", out var incidentId) && incidentId.ValueKind == JsonValueKind.String
                    ? incidentId.GetString()
                    : null,
                doc.RootElement.TryGetProperty("unitId", out var unitId) && unitId.ValueKind == JsonValueKind.String
                    ? unitId.GetString()
                    : null,
                doc.RootElement.TryGetProperty("signal", out var signal) && signal.ValueKind == JsonValueKind.String
                    ? signal.GetString()
                    : null,
                doc.RootElement.TryGetProperty("procedureType", out var procedureType) && procedureType.ValueKind == JsonValueKind.String
                    ? procedureType.GetString()
                    : null,
                doc.RootElement.TryGetProperty("category", out var category) && category.ValueKind == JsonValueKind.String
                    ? category.GetString()
                    : null);
            failureMessage = string.Empty;
            return true;
        }
        catch (JsonException ex)
        {
            _logger.LogError(ex, "{ActionName}: failed to parse PayloadJson for actor {ActorId}", actionName, action.ActorId);
            failureMessage = $"Action '{actionName}' payloadJson is invalid JSON.";
            return false;
        }
    }

    private static string NormalizeRole(string role) =>
        role switch
        {
            "Operator" or "CallOperator" or "role.operator" => "CallOperator",
            "Dispatcher" or "role.dispatcher" => "Dispatcher",
            "Coordinator" or "OperationsCoordinator" or "role.coordinator" => "OperationsCoordinator",
            "CrisisOfficer" or "role.crisis_officer" => "CrisisOfficer",
            _ => role
        };

    private static string NormalizeIncidentStatus(string status) =>
        status switch
        {
            "New" or "new" or "Queued" or "queued" => "pending",
            "Assigned" or "assigned" or "OnRoute" or "onroute" => "dispatched",
            "Resolved" => "resolved",
            "Escalated" => "escalated",
            _ => status.ToLowerInvariant()
        };

    private static string NormalizeUnitStatus(string status) =>
        status switch
        {
            "Available" => "available",
            "OnRoute" or "Busy" or "Assigned" => "dispatched",
            _ => status.ToLowerInvariant()
        };

    private static SessionSnapshotDto AppendAlert(SessionSnapshotDto snapshot, SessionActionDto action, string message, string severity)
        => AppendAlert(snapshot, $"ACT-{action.CorrelationId}", message, severity);

    private static SessionSnapshotDto AppendAlert(SessionSnapshotDto snapshot, string alertId, string message, string severity)
    {
        var alerts = snapshot.Alerts.ToList();
        alerts.Add(new HudAlertDto(alertId, message, severity));
        return snapshot with { Alerts = alerts.TakeLast(10).ToArray() };
    }

    private sealed record ActionPayload(string? IncidentId, string? UnitId, string? Signal, string? ProcedureType, string? Category = null);
    private sealed record ActionOutcome(SessionSnapshotDto Snapshot, bool Success, string Message);

    // ── Presence — disconnect / reconnect ─────────────────────────────────────

    /// <inheritdoc/>
    public async Task HandlePlayerDisconnectAsync(string sessionId, string role, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var sessionLock = await _lockService.AcquireAsync(
            $"session:{sessionId}", SessionLockTtl, SessionLockTimeout, cancellationToken);
        await using (sessionLock)
        {
            var snapshot = _store.TryGet(sessionId);
            if (snapshot is null)
            {
                _logger.LogWarning("HandlePlayerDisconnect: session {SessionId} not found", sessionId);
                return;
            }

            var roleSlot = snapshot.Roles.FirstOrDefault(r =>
                string.Equals(r.Role, role, StringComparison.OrdinalIgnoreCase));
            if (roleSlot is null || !roleSlot.HasHuman)
                return;

            var updatedRoles = snapshot.Roles
                .Select(r => string.Equals(r.Role, role, StringComparison.OrdinalIgnoreCase)
                    ? r with { HasHuman = false, HasBot = true }
                    : r)
                .ToList();

            var nextState = snapshot.State;
            if (SessionStateMachine.TryParse(snapshot.State, out var current) &&
                current == SessionState.Active &&
                SessionStateMachine.CanTransition(current, SessionState.Recovery))
            {
                nextState = SessionState.Recovery.ToString();
            }

            var mutated = AppendAlert(
                snapshot with
                {
                    State = nextState,
                    Roles = updatedRoles,
                    LastUpdatedAt = DateTimeOffset.UtcNow
                },
                $"BOT-{Guid.NewGuid():N}",
                $"Bot przejął rolę {role} po rozłączeniu gracza.",
                "Warning");
            _store.Save(mutated);
            await _cache.SetAsync(
                $"bot:takeover:{sessionId}:{role}",
                "1",
                TimeSpan.FromHours(2),
                cancellationToken);

            _logger.LogInformation("Player disconnected from session {SessionId} role {Role} — bot takeover; state {State}",
                sessionId, role, nextState);
        }
    }

    /// <inheritdoc/>
    public async Task<bool> HandlePlayerReconnectAsync(string sessionId, string role, string occupantId, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var sessionLock = await _lockService.AcquireAsync(
            $"session:{sessionId}", SessionLockTtl, SessionLockTimeout, cancellationToken);
        await using (sessionLock)
        {
            var snapshot = _store.TryGet(sessionId);
            if (snapshot is null)
            {
                _logger.LogWarning("HandlePlayerReconnect: session {SessionId} not found", sessionId);
                return false;
            }

            var roleSlot = snapshot.Roles.FirstOrDefault(r =>
                string.Equals(r.Role, role, StringComparison.OrdinalIgnoreCase));
            if (roleSlot is null ||
                (roleSlot.HasHuman && !string.Equals(roleSlot.OccupantId, occupantId, StringComparison.Ordinal) &&
                 roleSlot.OccupantId is not ("operator-1" or "coord-1" or "player.local")) ||
                snapshot.Roles.Any(r =>
                    !string.Equals(r.Role, role, StringComparison.OrdinalIgnoreCase) &&
                    r.HasHuman && string.Equals(r.OccupantId, occupantId, StringComparison.Ordinal)))
            {
                _logger.LogInformation(
                    "Rejecting role claim for occupant {OccupantId} in session {SessionId} role {Role}; slot is owned by {CurrentOccupantId}",
                    occupantId, sessionId, role, roleSlot?.OccupantId);
                return false;
            }

            var updatedRoles = snapshot.Roles
                .Select(r => string.Equals(r.Role, role, StringComparison.OrdinalIgnoreCase)
                    ? r with { HasHuman = true, HasBot = false, OccupantId = occupantId }
                    : r)
                .ToList();

            await _cache.RemoveAsync($"bot:takeover:{sessionId}:{role}", cancellationToken);
            var nextState = snapshot.State;
            if (SessionStateMachine.TryParse(snapshot.State, out var current) &&
                current == SessionState.Recovery &&
                !await HasActiveBotTakeoversAsync(sessionId, updatedRoles, cancellationToken) &&
                SessionStateMachine.CanTransition(current, SessionState.Active))
            {
                nextState = SessionState.Active.ToString();
            }

            var mutated = AppendAlert(
                snapshot with
                {
                    State = nextState,
                    Roles = updatedRoles,
                    LastUpdatedAt = DateTimeOffset.UtcNow
                },
                $"RECONNECT-{Guid.NewGuid():N}",
                $"Gracz {occupantId} odzyskał rolę {role}; bot przekazał sterowanie.",
                "Info");
            _store.Save(mutated);

            // Okno ochronne: 10s po reconnect bot NIE ingeruje w tę rolę
            var protectionKey = $"bot:protected:{sessionId}:{role}";
            await _cache.SetAsync(protectionKey, "1", TimeSpan.FromSeconds(10), cancellationToken);

            _logger.LogInformation(
                "Player {OccupantId} reconnected to session {SessionId} role {Role} — bot released, protection window set; state {State}",
                occupantId, sessionId, role, nextState);
            return true;
        }
    }

    private async Task<bool> HasActiveBotTakeoversAsync(
        string sessionId,
        IReadOnlyCollection<RoleSlotDto> roles,
        CancellationToken cancellationToken)
    {
        var takeoverChecks = roles
            .Where(role => role.HasBot)
            .Select(role => _cache.GetAsync<string>(
                $"bot:takeover:{sessionId}:{role.Role}", cancellationToken));
        var activeTakeovers = await Task.WhenAll(takeoverChecks);
        return activeTakeovers.Any(value => value is not null);
    }
}
