# Status

Snapshot of the project; history is in git. Last update: 2026-11-28.

## Where we are

Step 6: Ikki and Zenitsu full kits (including G combos, audited & synced with current Dota addon),
Fuyuki (`Assets/Scenes/Fuyuki.unity`, `MapWorld`, `MapSky`, `FuyukiNavBaker`, `MapNavGrid`,
`NavPathfinder`), all 4 Masters & Command Seals (`Loadouts.Kiritsugu`, `Loadouts.Rin`,
`Loadouts.Ilyasviel`, `Loadouts.Len`), Rounds & Match Economy (`RoundState`, Holy Grail, Hero Relics,
`ItemId.ZelretchSword`), all 9 Base Shop items (including Wards & Sentry true sight), and Kiritsugu's
Black Market auction + 4 exclusives (`BlackMarketState`, `BlackMarketPanel`, `StrashilkaMineAbility`,
`StrashilkaHunterAbility`) work in Core, Net, VFX and View. `Assets/Scenes/SampleScene.unity` remains
as flat fallback. User Play Mode verification is pending for Fuyuki, Masters, Rounds/Economy, Shop & Black Market.

## Last session (2026-11-28)

- Ported all 9 Base Shop items (`SimulationItems.cs`, `ItemCatalog`): `ItemId.PigBrick` / `ItemId.PigBrickPoint`,
  `ItemId.GuardCharm` (`DefenseModifier.Persistent`), `ItemId.VanishStep` (`VanishStepModifier`),
  `ItemId.TohsakaTokiomi` / `ItemId.Bat` / `ItemId.Kawarimi` (`ReactionCharmModifier`), and
  `ItemId.WardObserver` / `ItemId.WardSentry` (`UnitKind.Ward`, melee `Order.AttackUnit`, 1050 u `Simulation.HasTrueSight`).
- Ported Kiritsugu Black Market (`BlackMarketState`, 30 s auction, 250g bids, 4 rarity tiers) + 4 exclusives
  (`ItemId.FatePig`, `ItemId.DanteClock` / `DanteClockModifier`, `ItemId.BlackMarketGuard` / `BlackMarketGuardModifier`,
  `ItemId.Strashilka` mine & Bashenan hunter combo), PvZ Crazy Dave trunk UI (`BlackMarketPanel`),
  10 missing VRF operators (`ItemOperators.cs`), 7 stock item models (`VfxImporter`), item audio/icons,
  `UnitViews` item VFX/audio/models, `MatchMenu` F10 Black Market controls, and `ShopAndBlackMarketTests`.
- Audited Ikki and Zenitsu against the current Dota addon: all KV numbers match; added
  `Simulation.ApplyMagicalDamage` so ReactionCharms check pre-resistance damage and `IkkiW`, `IkkiEE`,
  `IkkiT`, and `IkkiFF` apply target `Unit.MagicResistance` (matching Dota, while `IkkiQ` stays Pure);
  fixed `ZenitsuR` client prediction `Unit.OutgoingDamageMultiplier`.
- Fixed pig projectile visuals: `VfxImporter.ResolveGltfBaseColorUri` resolves glTF baseColorTexture
  (fixes PigBalloon and SoilRupture textures), item projectiles hold Dota's 160 height every tick,
  and end immediately on impact/expiry (`UnitViews`) instead of freezing static `pig_balloon_fx.prefab` for 1-2s.
- Fixed lobby/F10 HUD layout (`Assets/Fbt/View/Resources/Hud/GameHud.uss`), hid `MatchMenu` hero switcher
  until 2+ heroes exist, and enabled MOBA free-camera `CursorLockMode.Confined` + 20 px edge-pan
  (`FollowCamera`, `GameSettings.DefaultEdgePanWidth`).

## Not committed

None.

## Open threads, in order

1. User verifies Shop items, Black Market PvZ UI, Wards/True Sight, Rounds/Economy, Masters & Fuyuki in Play Mode.
2. Tune default `MapMetadata.SecretShop` placement in Fuyuki and HUD spacing at 1280×720 if needed.
3. Port third hero (Nanaya) or connect the user's Ikki base F and book particles when ready.
