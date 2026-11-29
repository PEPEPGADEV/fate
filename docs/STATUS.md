# Status

Snapshot of the project; history is in git. Last update: 2026-11-29.

## Where we are

Step 6 & Step 7 + MOBA-fighting match systems (done 2026-11-29): Ikki and Zenitsu full kits,
batch-optimized Fuyuki (`Assets/Scenes/Fuyuki.unity`, `FuyukiMapOptimizer`, `FuyukiNavBaker`,
`MapNavGrid`), all 4 Masters & Seals (`Loadouts`), Rounds & Economy (`RoundState`, 5 s
`RoundState.InBuyPhase`, Grail, Relics, `Simulation.Rematch`), 9 Base Shop items, Kiritsugu's Black
Market (`BlackMarketState`, `BlackMarketPanel`), connected pre-match lobby & two-stage Servant/Master
draft + pause/reconnect (`GameNet`, `LobbyPhase`, `MatchMenu`), fog of war & line of sight
(`MapNavGrid.HasLineOfSight`, `MapNavGrid.CliffSightHeight`, `MapNavGrid.StampSightMask`,
`Simulation.IsVisibleToTeam`, `FogOfWarView`), `fate-standalone` MOBA HUD (`HeroPanel`,
`DuelTopBar`, `ScoreboardPanel`, `HudMinimap`, `UnitBars`), model hit-flash/status shader pass &
hardware cursors (`HoverOutlineRenderFeature`, `Assets/Fbt/View/HoverOutline.shader`, `GameCursor`),
F10 smart training dummy & hitbox viewer (`TrainingDummyState`, `GameNet.ShowHitboxes`), Source 2
`.vpcf` and WC3 `.mdx` VFX runtimes (`VfxPlayer`, `MdxInstance`, `Wc3RibbonTrail`, `Wc3MdxImporter`),
and unified presentation time scaling (`ViewClock`, `Effect.BindClock`) work across Core, Net, VFX,
and View.

## Last session (2026-11-29)

- Fixed overhead hero/master/ward HP bars (`UnitBars`, `Assets/Fbt/View/HudChrome.cs`, `GameHud`,
  `Assets/Fbt/View/Resources/Hud/GameHud.uss`: `left`/`top` positioning preserving USS centering,
  header row, `GradientBar`) and implemented the MOBA-fighting systems suite:
  - Connected pre-match room (Blue/Red/Spectator + Ready), 30 s Servant / 45 s Master draft, 1-click
    `GameNet.StartQuickPlay`, F9 `Simulation.Paused` with disconnect auto-pause &
    `ClientHelloBroadcast.ClientToken` reconnect, and host `Simulation.Rematch` /
    `GameNet.RequestReturnToDraft` (`Assets/Fbt/Net/GameNet.Lobby.cs`,
    `Assets/Fbt/View/MatchMenu.Lobby.cs`).
  - 5 s inter-round `RoundState.InBuyPhase`, `RoundEndReason` banners, deduplicated kill feed
    (`SimEventKind.HeroKilled`), and fog-safe `ScoreboardPanel` (`ActionBinding.Scoreboard`).
  - Elevation/tree/building fog of war (`MapNavGrid.NavSightBlocked` baked on tall opaque structures
    in `Assets/Data/Resources/Maps/fuyuki.nav.bytes` excluding river railings/retaining walls/props,
    `MapNavGrid.CliffSightHeight`, `MapNavGrid.HasLineOfSight`, `MapNavGrid.StampSightMask`,
    `Simulation.HasTeamSight`, `Simulation.IsVisibleToTeam`), world/water/minimap fog shroud + fogged
    enemy projectiles (`FogOfWarView`, `HoverOutlineRenderFeature` Pass 3, `HudMinimap`, `Effect.Hidden`),
    and URP status overlay shader pass (hit-flash, invulnerable/anti-stun, stun/silence, stealth in
    `Assets/Fbt/View/UnitViews.StatusFx.cs`).
  - Smart training dummy (`TrainingDummyState`, `Simulation.Dummy`: auto-face, LVL 1–5 block/parry,
    auto-heal, combo DPS card) and live combat hitbox overlay (`GameNet.ShowHitboxes`,
    `Assets/Fbt/View/GameHud.Overlays.cs`).
- Configured Windows x64 IL2CPP standalone build (Release, OptimizeSpeed, incremental build)
  in `ProjectSettings/ProjectSettings.asset`, set `Assets/Scenes/Fuyuki.unity` as scene `0` in
  `ProjectSettings/EditorBuildSettings.asset`, bound `Assets/Fbt/View/Vfx/Wc3Mdx.shader` on
  `VfxPlayer`, and added `Assets/link.xml` preserving `ScriptableRenderer.rendererFeatures`.

## Not committed

Nothing.

## Open threads, in order

1. Play Mode visual/feel check of Lobby/Draft, Buy-Time & `ScoreboardPanel`, Fog of War & model status FX, and F10 Smart Dummy + Hitboxes.
2. Port third hero (Nanaya) or remaining Ikki book particles when requested; tune `MapMetadata.SecretShop` and 1280×720 HUD spacing if needed.
