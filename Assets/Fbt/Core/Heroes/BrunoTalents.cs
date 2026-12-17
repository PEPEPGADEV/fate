namespace Fbt.Core
{
    /// <summary>
    /// Bruno Bucciarati talent node indices and tuning constants (mapped onto <see cref="TalentCatalog.BrunoTree"/>).
    /// </summary>
    public static class BrunoTalents
    {
        // White talents (0..7, simple stat/skill upgrades, zero cooldown reductions)
        /// <summary>White 1 — Хладнокровие капо: passive +10 Agility (66 -&gt; 76).</summary>
        public const int CapoAgility = 0;
        /// <summary>White 2 — Удлинённая молния: Q +200 cast range (950 -&gt; 1150), +400 projectile speed (2100 -&gt; 2500), +0.35× AGI hit damage.</summary>
        public const int LongZipperArm = 1;
        /// <summary>White 3 — Скольжение по шву: W +250 track length (1050 -&gt; 1300), +350 dash speed (2150 -&gt; 2500), +0.40× AGI kick damage.</summary>
        public const int SwiftZipperGlide = 2;
        /// <summary>White 4 — Чистый разрез: E +90 dash distance (600 -&gt; 690), +0.45× AGI E2 rip damage, +0.6 s E2 slow duration (1.6 -&gt; 2.2 s).</summary>
        public const int CleanSplit = 3;
        /// <summary>White 5 — Воля лидера: passive +200 Max HP (2000 -&gt; 2200) and +25 Move Speed (330 -&gt; 355).</summary>
        public const int LeaderResolve = 4;
        /// <summary>White 6 — Несокрушимый барьер: D barrier +10% Max HP (25% -&gt; 35%), +3%/s barrier regen (6% -&gt; 9%/s).</summary>
        public const int SteadfastBarrier = 5;
        /// <summary>White 7 — Глубокий карман: F +1 max portal &amp; +1 cast charge (3 -&gt; 4), +400 link range (2000 -&gt; 2400), +0.35× AGI F→W and F→E damage.</summary>
        public const int DeepPocket = 6;
        /// <summary>White 8 — Ари-Ари!: R +15% damage; T and Arrivederci +150 airborne search radius and +0.40× AGI slam/finisher damage.</summary>
        public const int RelentlessAri = 7;

        // Yellow talents (8..11, all 4 learnable)
        /// <summary>
        /// Yellow 1 — Are you prepared?: after pulling an enemy into a portal via F → E, Bruno &amp; Sticky Fingers
        /// pummel them inside the pocket dimension before spitting them high out of the entry portal (knockup for T).
        /// </summary>
        public const int AreYouPrepared = 8;

        /// <summary>
        /// Yellow 2 — ЭКСПЕРТ ПО ДЫРОЧКАМ: grants Bruno a 2nd portal-enter charge (recharging sequentially
        /// on BrunoD.ReenterCooldown while outside portals).
        /// </summary>
        public const int HoleExpert = 9;

        /// <summary>
        /// Yellow 3 — Unzip your ass: Bruno &amp; Sticky Fingers skill hits apply zipper marks onto enemies (Q/W/F→W/F→E/T = 1,
        /// E2 rips = 3 separate marks, R &amp; Arrivederci = 5, G &amp; auto-attacks = 0). Moving ≥ 600 u away from Bruno
        /// detonates all marks together for 0.50 × AGI magical damage per mark once no new marks have been applied for 0.5 s.
        /// </summary>
        public const int UnzipYourAss = 10;

        /// <summary>
        /// Yellow 4 — ZIPPER MINE: pressing F with cursor on a portal holding an enemy snaps the zipper shut on them
        /// waist-deep (1.5 s stun + magical damage), ejects anyone inside harmlessly, and puts that portal's mine on cooldown
        /// instead of closing it.
        /// </summary>
        public const int ZipperMine = 11;

        // Red talents (12..13, mutually exclusive)
        /// <summary>
        /// Red 1 — Old opezdal memories: Bruno may place new zipper portals (F) while hidden inside a portal
        /// (originating from the linked portal nearest the cursor, with a 0.26 + 0.20 = 0.46 s enemy-visible forming delay),
        /// regenerates 1.5% Max HP/s while hidden inside a portal, stays hidden +1.0 s longer, and entering a portal is no longer
        /// interrupted by stuns (still cannot initiate while stunned).
        /// </summary>
        public const int OldOpezdalMemories = 12;

        /// <summary>
        /// Red 2 — Random bullshit go: Bruno may cast non-teleport items while hidden inside a portal (launching from
        /// the portal nearest his cursor), portals become invisible (revealed by True Sight) and place +200 u farther,
        /// and allied heroes may teleport through Bruno's portals on a personal 20 s cooldown.
        /// </summary>
        public const int RandomBullshitGo = 13;

        // White talents (0..7) tuning
        public const float CapoAgilityBonus = 10f;
        public const float LongZipperQRangeBonus = 200f;
        public const float LongZipperQSpeedBonus = 400f;
        public const float LongZipperQHitAgiBonus = 0.35f;
        public const float SwiftGlideWTrackLengthBonus = 250f;
        public const float SwiftGlideWDashSpeedBonus = 350f;
        public const float SwiftGlideWKickAgiBonus = 0.40f;
        public const float CleanSplitEDashDistanceBonus = 90f;
        public const float CleanSplitE2RipAgiBonus = 0.45f;
        public const float CleanSplitE2SlowDurationBonus = 0.60f;
        public const float LeaderResolveMaxHealthBonus = 200f;
        public const float LeaderResolveMoveSpeedBonus = 25f;
        public const float SteadfastBarrierHpPctBonus = 10f;
        public const float SteadfastBarrierRegenPctBonus = 3.0f;
        public const int DeepPocketBonusPortals = 1;
        public const float DeepPocketLinkRangeBonus = 400f;
        public const float DeepPocketExitDamageAgiBonus = 0.35f;
        public const float RelentlessAriRDamageMultiplier = 1.15f;
        public const float RelentlessAriTSearchRadiusBonus = 150f;
        public const float RelentlessAriTDamageAgiBonus = 0.40f;

        // Red 1 (Old opezdal memories) tuning
        public const float OldOpezdalHiddenHealPercentPerSec = 0.015f;
        public const float OldOpezdalBonusHideDuration = 1.0f;
        public const float OldOpezdalHiddenPlaceExtraDelay = 0.20f;

        // Red 2 (Random bullshit go) tuning
        public const float RandomBullshitBonusCastRange = 200f;
        public const float AllyPortalCooldown = 20.0f;
        public const float AllyPortalEnterDuration = 0.42f;
        public const float AllyPortalHideDuration = 3.0f;
        public const float AllyPortalMinHideDuration = 0.20f;
        public const float AllyPortalExitDuration = 0.36f;

        // Yellow 1 (Are you prepared?) tuning
        public const float AreYouPreparedBeatdownDuration = 1.32f;
        public const int AreYouPreparedBeatdownHits = 8;
        public const float AreYouPreparedHitAgiMult = 0.25f;
        public const float AreYouPreparedFinisherAgiMult = 1.60f;
        public const float AreYouPreparedSpitKnockupHeight = 330f;
        public const float AreYouPreparedSpitKnockupDistance = 110f;
        public const float AreYouPreparedSpitKnockupDuration = 1.05f;
        public const float AreYouPreparedSpitRootDuration = 1.05f;

        // Yellow 2 (ЭКСПЕРТ ПО ДЫРОЧКАМ) tuning
        public const int HoleExpertEnterCharges = 2;

        // Yellow 3 (Unzip your ass) tuning
        public const float UnzipMarkDetonateRange = 600f;
        public const float UnzipMarkDetonateGrace = 0.50f;
        public const float UnzipMarkDamagePerStackAgiMult = 0.50f;
        public const float UnzipMarkDuration = 12.0f;
        public const int UnzipMarkMaxStacks = 20;

        // Yellow 4 (ZIPPER MINE) tuning
        public const float ZipperMineTriggerRadius = 140f;
        public const float ZipperMineClickRadius = 195f;
        public const float ZipperMineStunDuration = 1.50f;
        public const float ZipperMinePortalCooldown = 10.0f;
        public const float ZipperMineDamageAgiMult = 1.60f;
        public const int ZipperMineCombatLevel = 1;
        public const float ZipperMineEjectDistance = 95f;
        public const float ZipperMineEjectHeight = 140f;
        public const float ZipperMineEjectDuration = 0.34f;

        public static bool Has(Unit unit, int index) =>
            unit != null && unit.Loadout == Loadouts.Bruno && unit.HasTalent(index);

        public static bool HasCapoAgility(Unit unit) => Has(unit, CapoAgility);
        public static bool HasLongZipperArm(Unit unit) => Has(unit, LongZipperArm);
        public static bool HasSwiftZipperGlide(Unit unit) => Has(unit, SwiftZipperGlide);
        public static bool HasCleanSplit(Unit unit) => Has(unit, CleanSplit);
        public static bool HasLeaderResolve(Unit unit) => Has(unit, LeaderResolve);
        public static bool HasSteadfastBarrier(Unit unit) => Has(unit, SteadfastBarrier);
        public static bool HasDeepPocket(Unit unit) => Has(unit, DeepPocket);
        public static bool HasRelentlessAri(Unit unit) => Has(unit, RelentlessAri);

        public static bool HasAreYouPrepared(Unit unit) => Has(unit, AreYouPrepared);
        public static bool HasHoleExpert(Unit unit) => Has(unit, HoleExpert);
        public static bool HasUnzipYourAss(Unit unit) => Has(unit, UnzipYourAss);
        public static bool HasZipperMine(Unit unit) => Has(unit, ZipperMine);
        public static bool HasOldOpezdalMemories(Unit unit) => Has(unit, OldOpezdalMemories);
        public static bool HasRandomBullshitGo(Unit unit) => Has(unit, RandomBullshitGo);

        internal static void OnTalentsChanged(Simulation sim, Unit hero, int unlockedNode)
        {
            if (hero == null || hero.Loadout != Loadouts.Bruno) return;
            BrunoD.Of(hero)?.OnTalentsChanged(sim, hero, unlockedNode);
            BrunoStandController.Of(hero)?.OnTalentsChanged(sim, hero);
        }
    }
}
