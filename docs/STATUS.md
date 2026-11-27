# Status

Snapshot of the project; history is in git. Last update: 2026-11-27.

## Where we are

Step 6: Ikki Q/W/E/F, R book, D, T and F-F work. Zenitsu has Q/W/E/R/D/F/T and G combo.
The Fuyuki map is ported as editable native Unity assets (`Assets/Scenes/Fuyuki.unity`,
`MapWorld`, `MapSky`, `FuyukiNavBaker`, `MapNavGrid`, `NavPathfinder`), with
`Assets/Scenes/SampleScene.unity` retained on flat fallback. Lobby, `SettingsMenu` (Esc),
F10 solo training, and Ikki/Zenitsu skills work; Fuyuki navigation and HUD feel await user Play Mode checks.

## Last session (2026-11-27)

- Compacted full-state snapshots, parallelized `Fbt.Vfx` / `VfxPlayer`, added `GameSettings`
  and `SettingsMenu`, and overhauled MOBA HUD (`ClientOrderQueue`, `HeroPanel`).
- Ported Fuyuki from `fate-standalone` with editable layer/tree prefabs, 13 URP shaders,
  4 sky presets, occluder fading, `FuyukiNavBaker`, and pure-C# `MapNavGrid`.
- Added `Fbt.Core` A* (`NavPathfinder`), cliff/obstacle/boundary enforcement across walking,
  dashes, knockbacks, blinks, and `ZenitsuCombo`, plus precomputed step masks, connected
  components (`MapNavGrid.ComponentId`, `MapNavGrid.NearestFreeInComponent`), and held-RMB route reuse.
  All 477 EditMode tests pass.

## Not committed

Local Unity 6000.3.29f1 updates (`Packages/manifest.json`, `ProjectSettings/ProjectVersion.txt`) and `VmdlModelImporter` diffs left unstaged.

## Open threads, in order

1. User verifies Fuyuki navigation/cliffs/occluders and MOBA HUD in Play Mode.
2. User checks Zenitsu G/T/R/F/E and Ikki audio/F-F/T/D/book in Play Mode (with Latency Simulator).
3. Proceed to HUD Phases 3–4 (expanded world overhead bars, floating combat text, duel top bar).
4. Connect the user's F/book particles when ready; ask about Ikki combo effects.
5. First attacking projectile with hits, defenses, clashes and book W reflection.
6. Rounds, zone transitions (AOTK/UBW), masters, relic gating/bonuses and general order buffering.
