namespace Fbt.Core
{
    /// <summary>
    /// 14-node talent indices and balance constants for Hassan of the Cursed Arm (<see cref="Loadouts.Hassan"/>).
    /// Design invariant: zero talents modify or buff <see cref="HassanCombo"/> (G).
    /// </summary>
    public static class HassanTalents
    {
        // Whites (0..7)
        public const int DesertVeil = 0;
        public const int VirulentBlade = 1;
        public const int SwiftWrist = 2;
        public const int WindAcrobat = 3;
        public const int SandstormShroud = 4;
        public const int StitchedFlesh = 5;
        public const int DesertTempest = 6;
        public const int ArteryPulse = 7;

        // Yellows (8..11, unrestricted)
        public const int WallShadow = 8;
        public const int AmbushWeb = 9;
        public const int PhantomCloak = 10;
        public const int DjinnGale = 11;

        // Reds (12..13, mutually exclusive)
        public const int ShitCoatedKnives = 12;
        public const int VesselOfShaytan = 13;

        // White 0: Пелена пустыни (D)
        public const float DesertVeilDelayReduction = 0.45f;
        public const float DesertVeilLingerBonus = 0.75f;
        public const float DesertVeilMoveSpeedBonus = 20f;

        // White 1: Густой яд (D / Q / W / E)
        public const float VirulentBladePoisonMult = 1.15f;
        public const float VirulentBladeDecayDelayBonus = 1.0f;

        // White 2: Хлёсткая кисть (Q)
        public const float SwiftWristCooldownReduction = 1.20f;
        public const float SwiftWristRangeBonus = 150f;

        // White 3: Акробат ветра (W)
        public const float WindAcrobatDistanceBonus = 140f;
        public const float WindAcrobatRestoreReduction = 2.0f;

        // White 4: Живые швы (E)
        public const float SandstormShroudStanceDurationBonus = 1.0f;
        public const float SandstormShroudFinisherCarveBonusPct = 7f;
        public const float SandstormShroudCooldownReduction = 1.5f;

        // White 5: Сшитая плоть (характеристики)
        public const float StitchedFleshHealthBonus = 200f;
        public const float StitchedFleshAgilityBonus = 8f;

        // White 6: Песчаная западня (T + F)
        public const float DesertTempestRadiusBonus = 120f;
        public const float DesertTempestDurationBonus = 2.0f;
        public const int DesertTempestExtraTraps = 1;
        public const float DesertTempestTrapStealthGain = 2.5f;
        public const float DesertTempestTrapSlotCooldownReduction = 3.0f;

        // White 7: Пульс артерии (R + D)
        public const float ArteryPulseSenseRadiusBonus = 400f;
        public const float ArteryPulseZabaniyaRangeBonus = 150f;
        public const float ArteryPulseArmDelayReduction = 0.25f;

        // Yellow 8: Тень на карнизе (W + Q)
        public const int WallShadowMaxWallQThrows = 2;
        public const float WallShadowReboundHeroCooldownRefund = 3.5f;

        // Yellow 9: Паутина Аламута (F + Q)
        public const int AmbushWebTrapDirkCount = 3;
        public const int AmbushWebTrapMaxHitsPerTarget = 2;
        public const float AmbushWebTrapSpreadDeg = 9f;
        public const float AmbushWebRootDuration = 0.55f;
        public const float AmbushWebRootTargetCooldown = 4.0f;

        // Yellow 10: Плащ-обманка (D + E + R)
        public const float PhantomCloakRecastWindowBonus = 1.5f;
        public const float PhantomCloakCloneHealth = 450f;
        public const float PhantomCloakBurstRadius = 280f;
        public const float PhantomCloakBurstAgiMult = 0.85f;
        public const float PhantomCloakBurstPoisonAgiMult = 1.25f;
        public const int PhantomCloakBurstPoisonStacks = 2;

        // Yellow 11: Голод Шайтана (E + Q в стойке)
        public const float DjinnGaleUnsealCarvePct = 20f;
        public const int DjinnGaleBonusShotgunDirks = 1;
        public const int DjinnGaleBonusShotgunHitCap = 1;
        public const float DjinnGaleFinisherCamoDuration = 1.8f;

        // Red 12: Я ОБМАЗАЛ НОЖИ ГОВНОМ (Яд + Q + D)
        public const float ShitKnivesSlowPerStackPct = 4.5f;
        public const float ShitKnivesMaxSlowPct = 36f;
        public const int ShitKnivesMaxSlowStacks = 8;
        public const float ShitKnivesHealCleanseEfficiency = 0.50f;
        public const float ShitKnivesTickDpsMult = 1.6f;
        public const int ShitKnivesExtraQCharges = 2;
        public const float ShitKnivesRicochetRadius = 500f;
        public const float ShitKnivesRicochetScale = 0.65f;

        // Red 13: Сосуд Шайтана (E + R — анти-врыв и ближняя дуэль)
        public const int VesselTransplantCombatLevel = 3;
        public const float VesselTransplantDamageReductionPct = 20f;
        public const float VesselTransplantAttackRange = 340f;
        public const float VesselCursedBloodRadius = 360f;
        public const float VesselCursedBloodPoisonAgiMult = 0.85f;
        public const float VesselCursedBloodCooldown = 0.45f;
        public const float VesselCursedBloodMinDamage = 15f;
        public const float VesselFinisherZabaniyaCdRefund = 4.0f;
        public const int VesselZabaniyaCombatLevel = 3;
        public const float VesselZabaniyaSpeedMult = 1.20f;
        public const float VesselZabaniyaCrushWindup = 0.95f;
        public const float VesselZabaniyaCrushDamageReductionPct = 25f;
        public const float VesselZabaniyaMaxHpPctBonus = 3f;

        public static bool Has(Unit unit, int index) =>
            unit != null && unit.Loadout == Loadouts.Hassan && unit.HasTalent(index);

        public static void OnTalentsChanged(Simulation sim, Unit hero)
        {
            if (hero == null || hero.Loadout != Loadouts.Hassan) return;
            HassanQ.Of(hero)?.OnTalentsChanged(hero);
            HassanF.Of(hero)?.OnTalentsChanged(sim, hero);
        }
    }
}
