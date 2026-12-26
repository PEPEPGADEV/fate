namespace Fbt.Core
{
    /// <summary>
    /// Okada Izo's 14-node talent emblem indices and tuning constants matching <see cref="TalentCatalog.OkadaTree"/>.
    /// Yellow 8..11 are 4 unrestricted build-defining mechanical upgrades; Red 12..13 are mutually exclusive capstones.
    /// Zero talents modify or buff G (<see cref="OkadaCombo"/>).
    /// </summary>
    public static class OkadaTalents
    {
        // White nodes (0..7 — 1 Manslayer stat petal + 1 focused mechanical petal per Q/W/F/E/D/R/T)
        /// <summary>White 0 — «Кровь хитокири»: +8 AGI and +20 Move Speed, doubled (+16 AGI, +40 MS) while Manslayer (D) is active.</summary>
        public const int HitokiriBlood = 0;
        /// <summary>White 1 — «Сжатый шаг»: +120 Q cast range; hitting an enemy hero with Q reduces current W and E cooldowns by 1.0 s (once per cast).</summary>
        public const int CompressedStride = 1;
        /// <summary>White 2 — «Обманный блик»: W iaido decoys start at 30% charge and last +0.8 s longer; swapping with a clone (W2 / Phantom swap) grants +25% Move Speed for 1.5 s.</summary>
        public const int PhantomGlint = 2;
        /// <summary>White 3 — «Петля на горло»: +100 F cast range, -0.06 s F snap delay (0.36 -> 0.30 s), and caught enemies lose 10% Magic Resistance for 3.5 s.</summary>
        public const int ThroatNoose = 3;
        /// <summary>White 4 — «Холодные ножны»: +100 E iaido lunge distance, cancelling E stance refunds 60% cooldown (instead of 50%), and proximity auto-counter deals +0.28x AGI bonus damage.</summary>
        public const int ColdSheath = 4;
        /// <summary>White 5 — «Нервы дуэлянта»: +1.5 s active Manslayer duration (4.5 -> 6.0 s) and successful D parry reduces current Q/W/E/F cooldowns by 1.0 s (whiff CD unchanged).</summary>
        public const int DuelistNerves = 5;
        /// <summary>White 6 — «Зеркало клинка»: stolen R techniques deal +15% damage, gain +15% reach/range, and casting R grants or extends Manslayer by 2.0 s.</summary>
        public const int BladeMirror = 6;
        /// <summary>White 7 — «Граница тишины»: +70 T Domain of Silence radius (380 -> 450) and each domain slash wave slows hit enemies by 25% for 0.5 s.</summary>
        public const int SilenceBorder = 7;

        // Yellow nodes (8..11 — 4 unrestricted mechanical upgrades, all 4 learnable)
        /// <summary>Yellow 8 — «Взгляд гения»: passive R sight-copy of nearby enemy hero casts (LVL 1, 12 s CD) + D-parry stolen R always Manslayer-empowered with +15% damage (no recast).</summary>
        public const int GeniusEye = 8;
        /// <summary>Yellow 9 — «Сжатый шаг · Ловушка»: Q mid-dash recast stops in place with a 250 u circle slash (0.80x AGI), Q roots for 0.60 s, and Q/E dashing through charging F Pincers snaps F immediately and grants 2.5 s Manslayer.</summary>
        public const int CompressedStep = 9;
        /// <summary>Yellow 10 — «Выдержка ножен»: E stance &amp; W decoys charge 50% faster, cancelling E stores the charge for 1.5 s (up to +40% damage on next Q/W/F/R), and charged E/W slashes destroy enemy projectiles (LVL ≤ 1 at ≥50%, LVL ≤ 2 + Pure E damage at 100%, no stun).</summary>
        public const int SheathPoise = 10;
        /// <summary>Yellow 11 — «Небо того дня»: T early recast after 0.45 s + Blood Thread (+250 u reach on ≥2-hit enemies for 0.6 s), +300 u passive D radius with +25% haste (4 s) &amp; 2000 u reveal (5 s, no CD reset / no heal), and dealing hero damage extends active Manslayer.</summary>
        public const int SkyOnThatDay = 11;

        // Red nodes (12..13 — mutually exclusive capstones)
        /// <summary>
        /// Red 12 — «Театр теней Тосы»: up to 3 persistent W-style iaido clones (6 s, W gains 2 charges, Q &amp; E also plant clones),
        /// W position swap with clone nearest cursor (3.5 s CD), synchronized cross-iaido lunges on E/trap/T with anti-oneshot scaling.
        /// </summary>
        public const int PhantomIaido = 12;
        /// <summary>
        /// Red 13 — «Колебание — поражение»: Sekiro-style infinite D deflect chains (0 s CD on deflect, parry-cancel own dashes/casts,
        /// shrinking parry window per consecutive deflect, 0.10 s Perfect Parry window deflecting up to LVL 3), enemy Posture buildup,
        /// Mikiri dash counter, and Pure Deathblow (no healing).
        /// </summary>
        public const int SteelRhythm = 13;

        // White tuning
        public const float HitokiriBloodBaseAgi = 5f;
        public const float HitokiriBloodBaseMs = 12f;
        public const float CompressedStrideBonusQRange = 120f;
        public const float CompressedStrideWECooldownReduction = 1.00f;
        public const float PhantomGlintBaseCharge = 0.30f;
        public const float PhantomGlintBonusDuration = 0.80f;
        public const float PhantomGlintSwapHastePercent = 25f;
        public const float PhantomGlintSwapHasteDuration = 1.50f;
        public const float ThroatNooseBonusFRange = 100f;
        public const float ThroatNooseDelayReduction = 0.06f;
        public const float ThroatNooseMagicResistReduction = 0.10f;
        public const float ThroatNooseShredDuration = 3.50f;
        public const float ColdSheathBonusEDashDist = 100f;
        public const float ColdSheathCancelRefundFraction = 0.60f;
        public const float ColdSheathCounterBonusAgiMult = 0.28f;
        public const float DuelistNervesActiveDurationBonus = 1.50f;
        public const float DuelistNervesParryCdr = 1.00f;
        public const float BladeMirrorDamageBonus = 0.10f;
        public const float BladeMirrorRangeBonus = 0.15f;
        public const float BladeMirrorManslayerDuration = 2.00f;
        public const float SilenceBorderBonusRadius = 70f;
        public const float SilenceBorderSlowPercent = 25f;
        public const float SilenceBorderSlowDuration = 0.50f;

        // Yellow 8 (GeniusEye) tuning
        public const float GeniusEyeObserveRadius = 600f;
        public const float GeniusEyeDecoyObserveRadius = 320f;
        public const float GeniusEyeObserveCooldown = 12.0f;
        public const float GeniusEyeParryDamageBonus = 0.15f;

        // Yellow 9 (CompressedStep) tuning
        public const float CompressedStepBrakeSlashRadius = 250f;
        public const float CompressedStepBrakeSlashAgiMult = 0.80f;
        public const float CompressedStepQRootDuration = 0.60f;
        public const float CompressedStepFSnapDelay = 0.04f;
        public const float CompressedStepFManslayerDuration = 2.5f;
        public const float CompressedStepFExtraPull = 60f;

        // Yellow 10 (SheathPoise) tuning
        public const float SheathPoiseChargeRateMult = 1.50f;
        public const float SheathPoiseCarryDuration = 1.50f;
        public const float SheathPoiseCarryMaxDamageBonus = 0.25f;
        public const float SheathPoiseSliceMinCharge = 0.50f;
        public const float SheathPoiseFullChargeThreshold = 0.98f;
        public const float SheathPoiseFullChargeDamageBonus = 0.15f;

        // Yellow 11 (SkyOnThatDay) tuning
        public const float SkyDomainEarlyRecastMinElapsed = 0.45f;
        public const float SkyDomainMinFinisherScale = 0.55f;
        public const int SkyBloodThreadMinHits = 2;
        public const float SkyBloodThreadExtraRange = 250f;
        public const float SkyBloodThreadGraceDuration = 0.60f;
        public const float SkyPassiveRadiusBonus = 300f;
        public const float SkyHastePercent = 25f;
        public const float SkyHasteDuration = 4.0f;
        public const float SkyVisionRadius = 2000f;
        public const float SkyVisionDuration = 5.0f;
        public const float SkyManslayerExtendPerHit = 0.65f;
        public const float SkyManslayerExtendInternalCd = 0.45f;
        public const float SkyManslayerExtendCap = 6.0f;

        // Red 12 (PhantomIaido) tuning
        public const int PhantomIaidoMaxDecoys = 3;
        public const int PhantomIaidoWCharges = 2;
        public const float PhantomIaidoWCastGap = 0.35f;
        public const float PhantomIaidoDecoyDuration = 6.0f;
        public const float PhantomIaidoChargeFullTime = 2.60f;
        public const float PhantomIaidoSwapCooldown = 3.50f;
        public const float PhantomIaidoCursorSwapRadius = 175f;
        public const float PhantomIaidoESidestepDistance = 160f;
        public const float PhantomIaidoChainRange = 750f;
        public const float PhantomIaidoChainDelay = 0.18f;
        public const float PhantomIaidoSyncLungeRange = 560f;
        public const float PhantomIaidoRepeatDamageScale = 0.45f;
        public const float PhantomIaidoRepeatWindow = 0.50f;

        // Red 13 (SteelRhythm — Sekiro deflect mastery, zero healing) tuning
        public const float SteelRhythmWindowShrinkPerParry = 0.08f;
        public const float SteelRhythmMinParryDuration = 0.22f;
        public const float SteelRhythmStreakDuration = 4.0f;
        public const float SteelRhythmPerfectParryWindow = 0.10f;
        public const float SteelRhythmPerfectPostureMult = 1.60f;
        public const float SteelRhythmPostureDuration = 5.0f;
        public const float SteelRhythmPostureProjectile = 25f;
        public const float SteelRhythmPostureMelee = 35f;
        public const float SteelRhythmPostureMikiri = 55f;
        public const float SteelRhythmPosturePer100Damage = 4.5f;
        public const float SteelRhythmPostureDamageHitCap = 20f;
        public const float SteelRhythmMikiriRootDuration = 0.85f;
        public const float SteelRhythmMeleeCounterRange = 440f;
        public const float SteelRhythmMeleeCounterAgiMult = 0.92f;
        public const float SteelRhythmReflectedSpeedMult = 1.35f;
        public const float SteelRhythmPostureBreakStun = 0.85f;
        public const float SteelRhythmDeathblowWindow = 3.5f;
        public const float SteelRhythmDeathblowDashRange = 680f;
        public const float SteelRhythmDeathblowActiveAgiMult = 2.24f;
        public const float SteelRhythmDeathblowActiveMissingHpFraction = 0.064f;
        public const float SteelRhythmDeathblowProcAgiMult = 1.28f;
        public const float SteelRhythmDeathblowProcMissingHpFraction = 0.048f;

        public static bool Has(Unit u, int node) => u != null && u.Loadout == Loadouts.Okada && u.HasTalent(node);
        public static bool HasHitokiriBlood(Unit u) => Has(u, HitokiriBlood);
        public static bool HasCompressedStride(Unit u) => Has(u, CompressedStride);
        public static bool HasPhantomGlint(Unit u) => Has(u, PhantomGlint);
        public static bool HasThroatNoose(Unit u) => Has(u, ThroatNoose);
        public static bool HasColdSheath(Unit u) => Has(u, ColdSheath);
        public static bool HasDuelistNerves(Unit u) => Has(u, DuelistNerves);
        public static bool HasBladeMirror(Unit u) => Has(u, BladeMirror);
        public static bool HasSilenceBorder(Unit u) => Has(u, SilenceBorder);

        public static bool HasGeniusEye(Unit u) => Has(u, GeniusEye);
        public static bool HasCompressedStep(Unit u) => Has(u, CompressedStep);
        public static bool HasSheathPoise(Unit u) => Has(u, SheathPoise);
        public static bool HasSkyOnThatDay(Unit u) => Has(u, SkyOnThatDay);

        public static bool HasPhantomIaido(Unit u) => Has(u, PhantomIaido);
        public static bool HasSteelRhythm(Unit u) => Has(u, SteelRhythm);

        internal static void OnTalentsChanged(Simulation sim, Unit hero, int unlockedNodeIndex)
        {
            if (hero == null || hero.Loadout != Loadouts.Okada) return;
            if (unlockedNodeIndex == PhantomIaido)
                OkadaW.Of(hero)?.OnPhantomIaidoUnlocked(hero);
        }
    }
}
