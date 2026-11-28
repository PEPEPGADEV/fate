# Status

Snapshot of the project; history is in git. Last update: 2026-11-28.

## Where we are

Step 6: Ikki and Zenitsu full kits (including G combos), Fuyuki (`Assets/Scenes/Fuyuki.unity`,
`MapWorld`, `MapSky`, `FuyukiNavBaker`, `MapNavGrid`, `NavPathfinder`), all 4 Masters & Command
Seals (`Loadouts.Kiritsugu`, `Loadouts.Rin`, `Loadouts.Ilyasviel`, `Loadouts.Len`, 4 Common Seals,
Empowered Seals, Master Upgrades), and core Rounds & Match Economy (`RoundState`, `ItemCatalog`,
6+6 `Unit.Inventory`, Holy Grail shards & 4 boons, Hero Relics, Rin's `ItemId.ZelretchSword`,
Base/Secret Shop zones, `MatchActionBroadcast`, HUD round/economy/Grail/shop panels) work in Core,
Net, VFX and View, pushed to `origin/main` (`6a83e01`). `Assets/Scenes/SampleScene.unity` remains
as flat fallback. User Play Mode verification is pending for Fuyuki, Masters, Ikki G and Rounds/Economy.

## Last session (2026-11-28)

- Ported core Rounds & Match Economy (`Assets/Fbt/Core/Match`): 120 s rounds, `+2500` gold, first to
  12 wins, 7 s defeat confirmation, 1200 u / 15 s capture zone (no decay, ignores `Unit.IsComboProtected`),
  end-of-round combo termination + spawn return + 50% HP heal, `once_per_round` reset (`IkkiF`, `ZenitsuD`),
  round 6 Holy Grail shards (2 for Kiritsugu, 1 for others) and all 4 boons (`AntiStunModifier` /
  `ItemId.HolyGrailAntiStun`), Hero Relics gating Ikki G/F-F and Zenitsu F/G (`Ability.IsLocked`),
  and Rin's auto-synced `ItemId.ZelretchSword` (base 360 s vs upgraded sum/5 s refresh).
- Wired `GameNet` (`MatchActionBroadcast`, alternating teams, round auto-start & fair first-round
  reset, F10 round/economy controls), `MapMetadata` capture zone & Secret Shop geometry,
  `CreateSpiralSphere` + `particles/items2_fx/refresher.vpcf`, item audio/icons, HUD economy/stash/
  Grail/shop panels, 1–6 hotkeys, ground zone/shop rings, `MapSky.PresetForRound`, and `MatchEconomyTests` (11 tests).
- Deferred regular shop items (`pig_brick`, `guard_charm`, `vanish_step`, reaction charms, wards)
  and Kiritsugu Black Market auction to a separate pass per user scope.

## Not committed

Clean except 8 pre-existing `.meta` files (`zenitsu_anim_fixed.fbx.meta`, 7 `ikki_*.png.meta`).

## Open threads, in order

1. User verifies Rounds & Match Economy, Relic shop/locks, Holy Grail, Zelretch Sword, Masters & Fuyuki in Play Mode (and runs Unity Editor Test Runner).
2. Tune default `MapMetadata.SecretShop` placement in Fuyuki and HUD spacing at 1280×720 if needed.
3. Port regular shop items + Kiritsugu Black Market auction, or third hero (Nanaya).
4. Connect the user's Ikki base F and book particles when ready.
