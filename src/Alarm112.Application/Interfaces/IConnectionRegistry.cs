namespace Alarm112.Application.Interfaces;

/// <summary>
/// Śledzi mapowanie connectionId SignalR → (sessionId, role).
/// Używany do bot takeover po rozłączeniu gracza i przywrócenia roli przy reconnect.
/// Thread-safe Singleton — musi być bezpieczny dla wielu wątków SignalR.
/// </summary>
public interface IConnectionRegistry
{
    /// <summary>
    /// Rejestruje połączenie gracza pod daną rolą w sesji.
    /// Jeśli connectionId już istnieje — nadpisuje wpis.
    /// </summary>
    void Register(string connectionId, string sessionId, string role);

    /// <summary>Refreshes the presence lease for an active claimed role.</summary>
    bool Refresh(string connectionId, string sessionId, string role);

    /// <summary>
    /// Usuwa wpis połączenia (np. po OnDisconnectedAsync).
    /// </summary>
    /// <returns>true jeśli wpis istniał i został usunięty.</returns>
    bool Unregister(string connectionId, out string sessionId, out string role);

    /// <summary>
    /// Pobiera sessionId i rolę dla danego connectionId.
    /// </summary>
    /// <returns>true jeśli wpis istnieje.</returns>
    bool TryGet(string connectionId, out string sessionId, out string role);

    /// <summary>
    /// Zwraca listę connectionIds zarejestrowanych dla podanej sesji i roli.
    /// Używane do weryfikacji czy rola ma aktywnego gracza.
    /// </summary>
    IReadOnlyList<string> GetConnectionsForRole(string sessionId, string role);
}
