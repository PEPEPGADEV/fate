namespace Fbt.Core
{
    /// <summary>
    /// Billy the Kid talent node indices, constants, and synchronization hooks for <see cref="TalentCatalog.BillyTree"/>.
    /// </summary>
    public static class BillyTalents
    {
        // White talents (0..7, unrestricted)
        /// <summary>White 1 — Long Barrel («Удлинённый ствол»): +100 range on Q and W (1000 -&gt; 1100; 1600 -&gt; 1700 under E).</summary>
        public const int LongBarrel = 0;
        /// <summary>White 2 — Hollow Point («Тяжёлая пуля»): slightly raises Q Agility damage scaling (+0.35x primary, +0.20x ricochet).</summary>
        public const int HollowPoint = 1;
        /// <summary>White 3 — Quick Hands («Ловкие руки»): +8 permanent Agility (66 -&gt; 74).</summary>
        public const int QuickHands = 2;
        /// <summary>White 4 — Eagle Eye («Орлиный глаз»): +300 hero vision radius (1800 -&gt; 2100).</summary>
        public const int EagleEye = 3;
        /// <summary>White 5 — Deadeye («Роковой полдень»): +0.40x AGI base R damage (2.40 -&gt; 2.80; max 3x: 7.20 -&gt; 8.40) and +15% Pure damage conversion under D (15% -&gt; 30%).</summary>
        public const int Deadeye = 4;
        /// <summary>White 6 — Slip Guard («Защитный отскок»): grants a 360° LVL 1 shield for the duration of the E backdash.</summary>
        public const int SlipGuard = 5;
        /// <summary>White 7 — Lucky Coin («Счастливая монета»): +100 Max Health (1900 -&gt; 2000) and +30 Move Speed (330 -&gt; 360).</summary>
        public const int LuckyCoin = 6;
        /// <summary>White 8 — Steady Aim («Затяжной прицел»): extends E post-dash buff by +1.5 s (3.0 -&gt; 4.5 s) and adds +10 bonus Agility (+10 -&gt; +20).</summary>
        public const int SteadyAim = 7;

        // Yellow talents (8..11, unrestricted combination)
        /// <summary>Yellow 1 — Stash («Заначка»): pressing Reload (F) reduces remaining cooldown of all other abilities by 6 s and grants 600 move speed with move-speed slow immunity for 2 s.</summary>
        public const int Stash = 8;
        /// <summary>Yellow 2 — Art of Escape («Искусство побега»): E passes through terrain again, and hitting with D-empowered E fan bullets limits victim vision to 200 u for 1.5 s.</summary>
        public const int EscapeArt = 9;
        /// <summary>Yellow 3 — Thunderer («Громовержец»): unlocks T ambush stance (40 s CD, 0.5 s stun per bullet, -7.5% MR per stack).</summary>
        public const int Thunderer = 10;
        /// <summary>Yellow 4 — Wanted («Разыскивается» / Young Outlaw Leader): marks an enemy hero Wanted each round (top-bar pick window + fog sense pings; kill/assist awards +1500 gold to Billy, +750 to participating allies, and 500 barrier + +30% MS for 10 s within 1500 u).</summary>
        public const int Wanted = 11;

        // Red talents (12..13, mutually exclusive)
        /// <summary>Red 1 — Gunfighter's Eyes («Глазами стрелка»): permanent first-person mode (no Noir filter), FPS controls, fast non-ricochet non-clashable LMB Q (no combat LVL), free D-empowered RMB W, 2 s Reload (10 s Stash ICD), directional Shift-dash, D permanently armed.</summary>
        public const int FirstPerson = 12;
        /// <summary>Red 2 — Quickdraw («Быстрая рука»): removes Q and W cast points (Q damage -15%, W primary bullet +75% faster, W damage -30%, W+D stun 0.15 s/pellet), lets E target an enemy within 750 u to backdash into a 6-shot / 3.2 s rapid-Q stance (instant Q refresh on entry, 0.1 s CD, LVL 0, straight non-ricochet, 55% Q damage, no D bullet spend, exit on movement), and makes R ignore regular stuns.</summary>
        public const int Quickdraw = 13;

        // White 1..8 tuning
        public const float LongBarrelRangeBonus = 100f;
        public const float HollowPointQPrimaryAgiBonus = 0.35f;
        public const float HollowPointQRicochetAgiBonus = 0.20f;
        public const float QuickHandsAgilityBonus = 8f;
        public const float EagleEyeVisionBonus = 300f;
        public const float DeadeyeRAgiMultBonus = 0.40f;
        public const float DeadeyeRPurePctBonus = 15f;
        public const int SlipGuardShieldLevel = 1;
        public const float SlipGuardShieldAngle = 360f;
        public const float LuckyCoinMaxHealthBonus = 100f;
        public const float LuckyCoinMoveSpeedBonus = 30f;
        public const float SteadyAimBuffDurationBonus = 1.5f;
        public const float SteadyAimBonusAgi = 10f;

        // Yellow 1 tuning
        public const float StashCooldownReduction = 6f;
        public const float StashHasteMoveSpeed = 600f;
        public const float StashHasteDuration = 2f;

        // Yellow 2 tuning
        public const float EscapeArtBlindDuration = 1.5f;
        public const float EscapeArtVisionCap = 200f;

        // Yellow 4 tuning (adapted from Dota fate/balance billy_wanted.lua)
        public const float WantedPickDuration = 15f;
        public const float WantedSenseRadius = 3000f;
        public const float WantedSenseInterval = 5f;
        public const float WantedSenseShowDuration = 2f;
        public const int WantedGoldBilly = 1500;
        public const int WantedGoldAlly = 750;
        public const float WantedRewardRadius = 1500f;
        public const float WantedBarrierAmount = 500f;
        public const float WantedMoveSpeedPct = 30f;
        public const float WantedRewardDuration = 10f;

        // Red 1 tuning
        public const float FirstPersonQCooldown = 0.45f;
        public const float FirstPersonQCastTime = 0f;
        public const float FirstPersonQDamageMult = 0.60f;
        public const float FirstPersonWCastTime = 0.16f;
        public const float FirstPersonWDamageMult = 0.80f;
        public const float FirstPersonHeadshotMult = 1.35f;
        public const float FirstPersonQHeadRadius = 28f;
        public const float FirstPersonQHeadBelow = 22f;
        public const float FirstPersonQHeadAbove = 26f;
        public const float FirstPersonQMaxPitchRad = 1.32f;
        public const float FirstPersonReloadCooldown = 2f;
        public const float FirstPersonStashInternalCooldown = 10f;
        public const float FirstPersonJumpVelocity = 560f;
        public const float FirstPersonJumpGravity = 1680f;
        public const float FirstPersonJumpStepUp = 22f;
        public const float FirstPersonPropWalkStepUp = 36f;
        public const float FirstPersonJumpBuffer = 0.14f;
        public const float FirstPersonBhopWindow = 0.15f;
        public const float FirstPersonBhopStartBonus = 15f;
        public const float FirstPersonBhopGainPerHop = 22f;
        public const float FirstPersonBhopStrafeBonus = 12f;
        public const float FirstPersonBhopMaxMoveSpeed = 500f;
        public const float FirstPersonBhopMaxBonus = 170f;
        public const float FirstPersonBhopDecayRate = 420f;
        public const float FirstPersonKnifeMoveSpeedBonus = 70f;
        public const float FirstPersonKnifeBhopMaxMoveSpeed = 750f;
        public const float FirstPersonKnifeBhopMaxBonus = 350f;
        public const float FirstPersonKnifeBhopGainPerHop = 30f;
        public const float FirstPersonKnifeBhopStrafeBonus = 18f;
        public const float FirstPersonKnifeLightCooldown = 0.42f;
        public const float FirstPersonKnifeHeavyCooldown = 0.85f;
        public const float FirstPersonKnifeLightRange = 235f;
        public const float FirstPersonKnifeHeavyRange = 245f;
        public const float FirstPersonKnifeLightDamage = 40f;
        public const float FirstPersonKnifeHeavyDamage = 80f;
        public const float FirstPersonKnifeHeavyBackstabDamage = 120f;
        public const float FirstPersonKnifeLightHalfAngleDeg = 62f;
        public const float FirstPersonKnifeHeavyHalfAngleDeg = 48f;
        public const float FirstPersonKnifeBackstabDotThreshold = 0.35f;

        // Red 2 tuning — Quickdraw («Быстрая рука»)
        public const float QuickdrawQCastTime = 0f;
        public const float QuickdrawQDamageMult = 0.85f;
        public const float QuickdrawWCastTime = 0f;
        public const float QuickdrawWSpeedMult = 1.75f;
        public const float QuickdrawWDamageMult = 0.70f;
        public const float QuickdrawWDStunPerPellet = 0.15f;
        public const float QuickdrawETargetRange = 750f;
        public const int QuickdrawStanceMaxShots = 6;
        public const float QuickdrawStanceMaxDuration = 3.2f;
        public const float QuickdrawStanceQCooldown = 0.1f;
        public const float QuickdrawStanceQDamageMult = 0.55f;

        public static bool Has(Unit unit, int index) =>
            unit != null && unit.Loadout == Loadouts.Billy && unit.HasTalent(index);

        public static bool HasLongBarrel(Unit unit) => Has(unit, LongBarrel);
        public static bool HasHollowPoint(Unit unit) => Has(unit, HollowPoint);
        public static bool HasQuickHands(Unit unit) => Has(unit, QuickHands);
        public static bool HasEagleEye(Unit unit) => Has(unit, EagleEye);
        public static bool HasDeadeye(Unit unit) => Has(unit, Deadeye);
        public static bool HasSlipGuard(Unit unit) => Has(unit, SlipGuard);
        public static bool HasLuckyCoin(Unit unit) => Has(unit, LuckyCoin);
        public static bool HasSteadyAim(Unit unit) => Has(unit, SteadyAim);

        public static bool HasStash(Unit unit) => Has(unit, Stash);
        public static bool HasEscapeArt(Unit unit) => Has(unit, EscapeArt);
        public static bool HasThunderer(Unit unit) => Has(unit, Thunderer);
        public static bool HasWanted(Unit unit) => Has(unit, Wanted);

        public static bool HasFirstPerson(Unit unit) => Has(unit, FirstPerson);
        public static bool HasQuickdraw(Unit unit) => Has(unit, Quickdraw);

        internal static void OnTalentsChanged(Simulation sim, Unit hero, int unlockedNodeIndex)
        {
            if (hero == null || hero.Loadout != Loadouts.Billy) return;
            if (!HasSlipGuard(hero))
                sim?.RemoveDefense(hero, BillyE.Of(hero));
            if (!HasQuickdraw(hero))
                BillyE.Of(hero)?.CancelActive(sim, hero);
            if (!HasStash(hero) && sim != null && sim.IsAuthority)
            {
                for (int i = hero.modifiers.Count - 1; i >= 0; i--)
                    if (hero.modifiers[i] is BillyStashHasteModifier)
                        hero.modifiers.RemoveAt(i);
            }
            if (!HasStash(hero) || !HasFirstPerson(hero))
                BillyF.Of(hero)?.ClearStashCooldown();
            if (!HasThunderer(hero))
            {
                if (hero.Casting is BillyT) sim?.CancelCast(hero, startCooldown: false);
                BillyT.Of(hero)?.CancelActive(sim, hero);
            }
            var d = BillyD.Of(hero);
            d?.SyncFirstPersonTalent(sim, hero, unlockedNodeIndex);
            d?.SyncWantedTalent(sim, hero, unlockedNodeIndex);
        }
    }
}
