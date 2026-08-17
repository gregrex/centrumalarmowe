# ⚠️ Stride WebAssembly — Status i Alternatywa

## Stan wsparcia WASM w Stride 4.x

**Stride nie posiada oficjalnego, stabilnego wsparcia WebAssembly** (stan: maj 2026).
Ograniczenia:
- Stride renderuje przez Vulkan/D3D12/Metal/OpenGL ES — brak WebGPU/WebGL backend w mainline.
- Brak oficjalnej paczki `Stride.Web` ani `Stride.Graphics.WebGL`.
- Eksperymenty społeczności istnieją (np. porty przez Emscripten), ale nie nadają się do produkcji.

## Zalecana architektura dla webowego klienta

Zamiast portować Stride na WASM, zbuduj **osobny klient webowy w Blazor WebAssembly**,
który łączy się z tym samym backendem SignalR. Stride (PC/Mobile) i Blazor (Web) współdzielą:
- Kontrakty (`Alarm112.Contracts` — DTOs)
- Backend API i hub SignalR
- Content JSON (`data/content/`)

```
Alarm112.Web/
├── Alarm112.Web.csproj          ← Blazor WASM (.NET 10)
├── Program.cs
├── Pages/
│   ├── Index.razor              ← Home / menu
│   ├── Lobby.razor              ← Lobby coop
│   └── Session.razor            ← Widok operatora (uproszczony)
├── Services/
│   ├── SessionHubClient.cs      ← SignalR client (identyczny z Stride)
│   └── ReferenceDataService.cs  ← Ładowanie content JSON
└── wwwroot/
    └── index.html
```

## Blazor Web — projekt .csproj

```xml
<Project Sdk="Microsoft.NET.Sdk.BlazorWebAssembly">
  <PropertyGroup>
    <TargetFramework>net10.0</TargetFramework>
    <Nullable>enable</Nullable>
  </PropertyGroup>
  <ItemGroup>
    <PackageReference Include="Microsoft.AspNetCore.SignalR.Client" Version="10.0.8" />
    <!-- Shared contracts from backend -->
    <ProjectReference Include="..\..\src\Alarm112.Contracts\Alarm112.Contracts.csproj" />
  </ItemGroup>
</Project>
```

## Monitoruj roadmapę Stride WASM

- GitHub issue: https://github.com/stride3d/stride/issues (szukaj "WebAssembly" / "WASM")
- Gdy Stride doda oficjalny WASM backend, launcher tutaj zastąpi Blazor.

## Jeśli WASM jest absolutnie wymagany już teraz

Rozważ **Godot 4 Web Export** lub **Stride WebGL** jako alternatywę dla webowego klienta.
Backend SignalR pozostaje wspólny dla wszystkich klientów.
