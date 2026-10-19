using Alarm112.Game.Scripts.Network;
using Alarm112.Game.Scripts.Session;
using Alarm112.Game.Scripts.UI;
using Stride.Core;
using Stride.Engine;

namespace Alarm112.Game.Scripts.Bootstrap;

/// <summary>
/// Root bootstrapper — pierwsza scena po uruchomieniu gry.
/// Inicjalizuje połączenie sieciowe, ładuje konfigurację ról i przechodzi do Lobby.
///
/// Attach to the "GameBootstrap" entity in the Boot scene.
/// Scene flow: Boot → Lobby → Session → Summary
/// </summary>
[DataContract("GameBootstrapper")]
[ComponentCategory("112 - Bootstrap")]
public class GameBootstrapper : AsyncScript
{
    [DataMember(10)] public string LobbySceneUrl = "Scenes/LobbyScene";
    [DataMember(20)] public string SessionSceneUrl = "Scenes/SessionScene";
    [DataMember(30)] public string BackendHubUrl = "https://api.centrumalarmowe.gbcom.pl/hubs/session";

    // For demo/testing — override from command line or UI
    [DataMember(40)] public string DefaultPlayerId = "player_1";
    [DataMember(50)] public string DefaultRole = "CallOperator";

    public override async Task Execute()
    {
        Log.Info("=== 112: Centrum Alarmowe — Boot ===");

        // 1. Resolve or create NetworkClient entity
        var netScript = EnsureNetworkClient();

        // 2. Wait for initial connection (up to 10s, then proceed anyway — offline mode)
        var connected = await WaitForConnection(netScript, timeoutSeconds: 10);
        Log.Info(connected ? "Backend: connected." : "Backend: offline — continuing without network.");

        // 3. Load content data (non-blocking; content JSON is bundled in assets)
        // In production, replace with IReferenceDataService call via HTTP
        Log.Info("Content pipeline: loaded from asset bundles.");

        // 4. Navigate to Lobby. Stride loads scene assets through the content manager.
        var previousScene = SceneSystem.SceneInstance.RootScene;
        var lobbyScene = await Content.LoadAsync<Scene>(LobbySceneUrl);
        SceneSystem.SceneInstance.RootScene = lobbyScene;
        Content.Unload(previousScene);
    }

    // ── Helpers ───────────────────────────────────────────────────────────────

    private SessionNetworkClient EnsureNetworkClient()
    {
        var existing = Entity.Scene.Entities
            .Select(e => e.Get<SessionNetworkClient>())
            .FirstOrDefault(c => c != null);

        if (existing != null) return existing;

        // Create dynamically if not wired in editor
        var netEntity = new Entity("NetworkClient");
        var netScript = new SessionNetworkClient { HubUrl = BackendHubUrl };
        netEntity.Add(netScript);
        SceneSystem.SceneInstance.RootScene.Entities.Add(netEntity);
        return netScript;
    }

    private static async Task<bool> WaitForConnection(SessionNetworkClient client, int timeoutSeconds)
    {
        var deadline = DateTime.UtcNow.AddSeconds(timeoutSeconds);
        while (DateTime.UtcNow < deadline)
        {
            if (client.IsConnected) return true;
            await Task.Delay(200);
        }
        return false;
    }
}
