# Status

Snapshot of the project; history is in git. Last update: 2026-11-27.

## Where we are

Step 6: Ikki and Zenitsu full kits (including G combos), the Fuyuki map (`Assets/Scenes/Fuyuki.unity`,
`MapWorld`, `MapSky`, `FuyukiNavBaker`, `MapNavGrid`, `NavPathfinder`), and the complete Masters &
Command Seals system (`Loadouts.Kiritsugu`, `Loadouts.Rin`, `Loadouts.Ilyasviel`, `Loadouts.Len`,
4 Common Seals, Empowered Seals and Master Upgrades) work in Core, Net, VFX and View, with
`Assets/Scenes/SampleScene.unity` retained on flat fallback. Lobby picks both hero and Master; Tab
(`ActionBinding.SwitchControl`) and the HUD Master card switch Hero ↔ Master; `SettingsMenu` (Esc),
`MusicPanelView` and `GameAudioManager` configure controls/camera/HUD/audio/video; F10 (`MatchMenu`)
controls solo training, Master swap, Master Upgrade and Empowered Seals toggles.

## Last session (2026-11-27)

- Ported Fuyuki with editable layer/tree prefabs, URP shaders, sky presets, `FuyukiNavBaker`,
  `MapNavGrid`, `NavPathfinder` A* pathfinding, procedural staircases, night lights, `GameAudioManager` /
  `MusicLibrary` / `MusicPanelView`, and expanded `GameSettings` / `SettingsMenu`.
- Ported Ikki G combo (`IkkiCombo`), unified attacking projectiles (`SimulationProjectile.cs`),
  `DuelTopBar`, and segmented `UnitBars` with floating combat text.
- Ported `MasterCore`, `ManaRestoreAbility`, `Simulation.Dispel`/`Simulation.Heal`, `Order.ForMaster`
  (`0x80` wire bit), 4 Common Seals (`MasterSeals.cs`) + Empowered Seals, and all 4 Masters
  (`KiritsuguShot` + Ambush, `RinBarrage` + close stones, `IlyasvielBlessing` + `HeraclesCharge`,
  `LenDream` + `LenCatDash` clone-trap juggle + `LenSwap` decoy + Last Dream).
- Imported 6 Master/Summon FBX models (`Assets/Art/Masters`), 20 HUD icons/portraits, 21 audio
  clips, 16 VRF particle operators (`MasterOperators.cs`), stock VPK effects/override materials
  and 4 stock glTF particle meshes (`VfxImporter`, `VfxModelTable`) with non-destructive VFX sync.
- Wired Tab control switching, `HeroPanel` `ResourceBarStyle.Seals`, clickable Master status
  card in `GameHud`, Lobby/F10 Master & upgrade controls, scene model bindings and EditMode tests
  (`MasterSealsTests`, `MasterAbilitiesTests`, `MasterSyncTests`, `MasterVfxTests`, `MasterPresentationTests`).
- Verified and fixed model & VFX presentation: `VmdlModel.StripMeshSuffix` for Blender hand
  bodygroups (Rin/Ilyasviel), `VmdlModel.BodygroupNodes` removal of unreferenced WC3 floor shadow
  quads (`qs.fbx`, `lencat.fbx`) and FBX `Renderer` visibility curves (including `htyh2222.fbx`),
  immediate frame-0 `Bodygroups` evaluation in `UnitViews` and `VfxModelDrawer`, 4-shot
  `RinBarrage` clip restarts, `IlyasvielBlessing` cast rate, grounded `LenCatDash` clone traps, and
  Ringmaster/Abaddon stock child VFX extraction.

## Not committed

Clean working tree on `main`.

## Open threads, in order

1. User checks Fuyuki navigation, Masters & Command Seals, HUD switching (`Tab` / Master card), Ikki G and VFX in Play Mode.
2. User checks Zenitsu G/T/R/F/E and Ikki audio/F-F/T/D/book in Play Mode + Latency Simulator.
3. Connect the user's Ikki base F and book particles when ready.
4. Port third hero (Nanaya) or rounds, map zones, relics/Zelretch and Black Market economy.
