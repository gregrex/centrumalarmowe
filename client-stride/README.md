# 112: Centrum Alarmowe — Stride Client

Cross-platform game client built with **Stride Engine 4.3** (.NET 10).

## Struktura solucji

```
Alarm112.Stride.sln
├── Alarm112.Game/          ← Shared: logika gry, skrypty, assety (class library)
├── Alarm112.Windows/       ← PC launcher (Windows, D3D11)
├── Alarm112.Android/       ← Android launcher (OpenGL ES 3.0 / Vulkan)
├── Alarm112.iOS/           ← iOS launcher (Metal) — wymaga macOS + Xcode
└── Alarm112.Web/           ← Blazor WASM fallback (Stride nie ma WASM — czytaj README)
```

## Wymagane workloady .NET

```powershell
# Android
dotnet workload install android

# iOS (tylko macOS)
dotnet workload install ios

# MAUI (opcjonalnie, jeśli używasz MAUI Blazor Hybrid)
dotnet workload install maui
```

## Wymagane narzędzia

| Narzędzie | Wersja | Cel |
|-----------|--------|-----|
| .NET SDK  | 10.0.302+ | Wszystkie platformy |
| Stride GameStudio | 4.2.x | Edycja assetów, scen, UI Pages |
| Android SDK / NDK | API 26+ | Build Android |
| Xcode | 15+ | Build iOS (macOS only) |
| Visual Studio 2022 | 17.8+ | IDE (Windows) |

## Build

```powershell
# Web (Blazor WASM)
dotnet build Alarm112.Web/Alarm112.Web.csproj

# PC (Debug)
dotnet build Alarm112.Windows/Alarm112.Windows.csproj

# Native Stride host (local 2D runtime; default)
dotnet run --project Alarm112.Windows/Alarm112.Windows.csproj

# Diagnostic WinForms fallback
dotnet run --project Alarm112.Windows/Alarm112.Windows.csproj -- --fallback

# PC (Release)
dotnet publish Alarm112.Windows/Alarm112.Windows.csproj -c Release -r win-x64 --self-contained

# Android (Debug APK)
dotnet build Alarm112.Android/Alarm112.Android.csproj -c Debug

# Android (Release AAB — dla Google Play)
dotnet publish Alarm112.Android/Alarm112.Android.csproj -c Release -r android-arm64

# iOS (na macOS)
dotnet publish Alarm112.iOS/Alarm112.iOS.csproj -c Release -r ios-arm64
```

Szczegółowy stan migracji i uruchomienie klienta webowego opisuje `../docs/platform-migration.md`.

## Konfiguracja graficzna per platforma

| Platforma | Backend    | Graphics Profile | Uwagi |
|-----------|-----------|-----------------|-------|
| Windows   | D3D 11    | Level_11_0      | Domyślny; Level_12_0 dla zaawansowanych efektów |
| Android   | Vulkan / OpenGL ES 3.0 | Level_10_0 | Automatyczny fallback w Stride |
| iOS       | Metal     | Level_10_0      | Metal wymagany, OpenGL ES porzucone przez Apple |
| Web       | n/d (Blazor) | n/d          | Brak Stride WASM — patrz `Alarm112.Web/README.md` |

## Profil mobilny — ograniczenia

- **Shadery**: unikaj złożonych efektów post-process; używaj `LowQuality` preset w Stride Rendering Settings.
- **Render Target**: max 1080×1920 (portrait). Wyższe rozdzielczości → downscale via `UIScaleManager`.
- **Mipmapy**: zawsze włączone dla tekstur mobilnych (redukuje aliasing i pobór pamięci GPU).
- **Kompresja tekstur**: ETC2 (Android) / ASTC (iOS/Android 5.0+) — ustaw w Stride Texture Import Settings.
- **Draw calls**: cel < 100 draw calls per frame na mid-range (2022) urządzeniu mobilnym.

## Kluczowe skrypty

| Skrypt | Opis |
|--------|------|
| `PlatformInputManager` | Klawiatura+mysz na PC, virtual joystick na Mobile |
| `VirtualJoystickScript` | On-screen joystick dla Android/iOS |
| `SessionNetworkClient` | SignalR AsyncScript — połączenie z backendem |
| `Alarm112.Web/SessionHubClient` | SignalR web adapter — join/claim, reconnect i sygnał odświeżenia snapshotu |
| `ClientTelemetryClient` | consent-gated POST eventów gameplayu; błędy sieci nie blokują sesji |
| `GameSessionManager` | Stan sesji, routing eventów, lista incydentów |
| `UIScaleManager` | Skalowanie UI 1080×1920 → dowolna rozdzielczość |
| `RoleHudController` | 4 panele HUD (CallOperator/Dispatcher/Coordinator/CrisisOfficer) |

## Architektura sieci

```
Stride/Stride Client
    └── SessionNetworkClient (AsyncScript)
            └── SignalR → /hubs/session
                    └── Alarm112.Api (backend)
                            ├── GameSessionManager.cs (server)
                            └── BotDirector (AI fallback)
```

## Uwagi projektowe

- Wszystkie dane scenariuszy/ról/incydentów ładowane z `data/content/` przez `IReferenceDataService`.
- Nigdy nie hardcoduj tekstu UI w C# — używaj JSON bundli (`data/ui/`).
- `SessionActionDto.CorrelationId` to GUID — każda akcja gracza jest idempotentna.
- Jeśli gracz rozłączy się, backend automatycznie aktywuje `IBotDirector` dla jego roli.
- Webowy vertical slice łączy się z `/hubs/session`, zgłasza rolę `Dispatcher`, ponawia handshake po reconnect oraz odświeża autorytatywny snapshot po każdym envelope. Polling 15 s pozostaje bezpiecznym fallbackiem.
- Klient kopiuje moduł Hot Reload generowany przez SDK w `obj` do `_framework` (`CopyHotReloadModuleToWebRoot`), dzięki czemu statyczny artefakt serwowany pod `/game` nie zależy od devservera.
