# Status

Snapshot of the project; history is in git. Last update: 2026-12-05.

## Where we are

Steps 4–7 done: Ikki (`TalentCatalog.IkkiTree`), Zenitsu (`TalentCatalog.ZenitsuTree` & `ZenitsuTalents`), Vespa Crabro
(`TalentCatalog.VespaTree`) & Li Shuwen (`TalentCatalog.LiShuwenTree`, `LiShuwenCombo`) full `Q W E D F R T G` kits &
talents, Fuyuki (`Assets/Scenes/Fuyuki.unity`, `FuyukiMapOptimizer`, `FuyukiNavBaker`, `MapNavGrid`, `MapNightLight`),
5 Masters & Seals (`Loadouts`, incl. 7-stage Emiya Shirou), Rounds & Economy (`RoundState`, Grail, Relics,
`Simulation.Rematch`, 9 Base Shop items, `BlackMarketState`), lobby & draft + pause/reconnect (`GameNet`, `LobbyPhase`,
`MatchMenu`), Codex (`CodexPanel`, `KitInspectorView`), fog of war (`MapNavGrid.HasLineOfSight`, `FogOfWarView`), MOBA
HUD (`HeroPanel`, `DuelTopBar`, `ScoreboardPanel`, `HudMinimap`, `UnitBars`, `PlayerInput`), outline/cursors & hero
translucency (`HoverOutlineRenderFeature`, `Assets/Fbt/View/Resources/HeroTranslucent.shader`, `GameCursor`), F10 dummy
& hitboxes (`TrainingDummyState`, `GameNet.ShowHitboxes`), `.fbtmodel.json`/`.vmdl` FBX import (`VmdlModelImporter`),
Source 2 `.vpcf` & WC3 `.mdx` VFX (`VfxPlayer`, `MdxInstance`, `Wc3RibbonStrip.cs`, `Wc3MdxImporter`), Windows delta
launcher (`ReleasePublisherWindow`, `Tools/Launcher/publish-release.ps1`), and EditMode suites (`Fbt.Core.Tests`,
`Fbt.View.Tests`).

## Last session (2026-12-05)

- **Li Shuwen Shadow F `1.5` s scramble & Ilyasviel Blessing Harmony/Destruction gain** (`li_shuwen_abilities.kv.txt`, `LiShuwenShadowF.cs`, `TalentVisuals.LiShuwen.cs`, `AbilityVisuals.LiShuwen.cs`, `AbilityVisuals.Masters.cs`, `HudModifiers.cs`, `CodexCatalog.cs`): lowered `LiShuwenShadowF.ScrambleDuration` (`3.0 → 1.5` s), verified `LiShuwenD` Harmony/Destruction gain scales with `Unit.ResourceGainMultiplier` (`IlyasvielBlessingModifier` `+25%` / `+35%`, loss unscaled) with tests and updated Illya/Li Shuwen tooltips.
- **Hero damage balance pass & Ikki Cursed Shura cast-time drain** (`ikki_abilities.kv.txt`, `IkkiTalents.cs`, `Ikki.cs`, `IkkiCombo.cs`, `UnitViews.Ikki.cs`, `li_shuwen_abilities.kv.txt`, `LiShuwenTalents.cs`, `LiShuwenD.cs`, `LiShuwenCombo.cs`, `zenitsu.kv.txt`, `zenitsu_abilities.kv.txt`): tuned Ikki to `0.65×` (`-35%` net), unified Li Shuwen paths with `0.1` Destruction stats/pt, `0.25%` / `0.5%` MR shred, extra `-15%` on `LiShuwenT`, no backstab `×2` on `LiShuwenCombo` (G), Zenitsu T `-35%` / AGI `72 → 57`, and `+0.05` s / `10` s `IkkiShuraDrainModifier.CastTimePenalty`.
- **Len cat True Sight & Last Dream copy, Li Shuwen R `0.7` s disorient & Shadow-Walk upgrades** (`Ability.cs`, `MasterLen.cs`, `SimulationItems.Deployables.cs`, `LiShuwenD.cs`, `LiShuwenR.cs`, `AbilityVisuals.Masters.cs`): active Len cat True Sight (`1200` u LoS), clarified Last Dream copy, `LiShuwenR` `0.7` s disorient, unseen out-of-meditation Shadow-Walk with `15` s CD and True Sight slow follow/turning.
- **Prior batches (all uncommitted)**: Shadow-Walk True Sight/AoE/fast-follow/skill-only passive, R screen-flip roll, Shirou sequential 7 stages + F vision-cancel + immediate upgrade seal lift + `20` s F + self/ally orbit, Rin toggle, Len stealth, `ItemId.BlinkDagger`, `ItemId.FatePig` LVL 3/parry, 24 White talents + emblems, Shirou F rework, Li Shuwen kit/HUD/relic rework, Zenitsu talents, Master W/E seals, hero invisibility shader, F10 drawer.

## Not committed

Li Shuwen Shadow F `1.5` s scramble & Ilyasviel resource-gain tooltips/tests, hero damage balance & Ikki Cursed Shura cast-time drain, Len cat True Sight & Last Dream copy, Li Shuwen R `0.7` s disorient & Shadow-Walk unseen cast/True Sight slow/15 s CD, Shadow-Walk True Sight/fast-follow/skill-only passive/R screen-flip, Shirou F vision-cancel & immediate upgrade seal lift, Shirou sequential stages/complete icon, hero balance & Vespa-style talent copy, Rin toggle, Len stealth, `ItemId.BlinkDagger`, `ItemId.FatePig` LVL 3/parry, 24 White talents + emblems, Shirou F rework, Li Shuwen kit/HUD/relic rework, Zenitsu talents, Master W/E seals, hero invisibility shader, F10 drawer.

## Open threads, in order

1. Play Mode check: Ikki Cursed Shura cast-time scaling (+0.05 s/10 s) & animation impact sync on Q/W/E2/T (G untouched), tuned Ikki/Li Shuwen (`0.1` Destruction stats/pt) & Zenitsu T/AGI damage feel, Len cat True Sight & Last Dream copy, Li Shuwen Shadow-Walk unseen cast / 15 s CD / True Sight slow.
2. Design Shirou Stage 7 **Unlimited Blade Works (UBW)** when requested.
3. Replace/rework **Vespa F** (`VespaF`) placeholder WC3 VFX visuals; port next hero (Nanaya) when requested.
