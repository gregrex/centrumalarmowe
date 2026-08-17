# Asset Naming Convention (v26)

Wszystkie nowe placeholdery i finalne assety 2D musza trzymac ten sam schemat:

`<domain>_<subsystem>_<variant>_<size>_<state>.png`

Przyklady:

- `hud_dispatcher_base_2048x1024_idle.png`
- `icon_unit_firetruck_256x256_default.png`
- `map_marker_incident_fire_128x128_alert.png`
- `scene_showcase_parallax_back_4096x2048_day.png`

## Zasady

1. Uzywaj tylko `a-z`, `0-9` i `_` (bez spacji, bez znakow diakrytycznych).
2. Dla wariantow platformowych dodawaj sufiks: `_mobile`, `_web`, `_pc`.
3. Dla atlasow sprite'ow stosuj prefiks `atlas_` i mapowanie w `sprite_atlas_manifest.json`.
4. Placeholdery trzymaj pod `data/art/placeholders/` z ta sama nazwa docelowa.
5. Nie nadpisuj istniejacych nazw assetow bez aktualizacji referencji w `data/config/asset_catalog.json`.
