using System;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    /// <summary>
    /// Li Shuwen D passive (li_shuwen_d_passive): standing still enters Meditation, restoring Health per second
    /// with a Yin-Yang aura, and every damage tick dealt shreds 1 STR/AGI/INT and 0.5% Magic Resistance on the target.
    /// With <see cref="LiShuwenTalents.LethalShadow"/> (Red #1), Meditation HP regen is replaced by Attack-Move dashes
    /// costing 25 Destruction each.
    /// </summary>
    public sealed class LiShuwenD : Ability, IAttackMoveBlinkAbility, IAttackUnitShadowAbility, IPassiveStatsAbility, IChargeAbility, IUniqueResourceRefillAbility
    {
        public const string Name = "li_shuwen_d_passive";

        public float StandDelay { get; private set; } = 0.5f;
        public float HealPerSecond { get; private set; } = 67.5f;
        public float ShredStatPerTick { get; private set; } = 1f;
        public float ShredMagicResistPerTick { get; private set; } = 0.0025f;
        public float ShredDuration { get; private set; } = 10f;
        public int ShredMaxStacks { get; private set; } = 50;
        public float KnockbackBaseMultiplier { get; private set; } = 1.0f;
        public float KnockbackDistancePerStack { get; private set; } = 0.045f;
        public float KnockbackSpeedPerStack { get; private set; } = 0.05f;
        public float RedBlinkDestructionCost { get; private set; } = 25f;
        public float RedBlinkRange { get; private set; } = 500f;
        public float RedBlinkSpeed { get; private set; } = 1900f;
        public float Red1ShredMoveSpeedPercentPerTick { get; private set; } = 1.0f;
        public float Red1ShredTurnRatePercentPerTick { get; private set; } = 1.0f;
        public float Red1ShredMaxMoveSpeedSlowPercent { get; private set; } = 75f;
        public float Red1ShredMaxTurnRateSlowPercent { get; private set; } = 80f;
        public int Red1ShredMaxStacks { get; private set; } = 50;
        public float Red1ShredDamageAmpPerStack { get; private set; } = 1.0f;
        public float Red1ShredStacksPerMaxHpPercent { get; private set; } = 0.5f;
        public float Red2MeditationCdPerSecond { get; private set; } = 0.5f;
        public float Red2ShredStatPerTick { get; private set; } = 1.5f;
        public float Red2ShredMagicResistPerTick { get; private set; } = 0.005f;
        public int Red2ShredMaxStacks { get; private set; } = 100;
        public int Red2MultiHitTicks { get; private set; } = 3;
        public float HarmonyMax { get; private set; } = 100f;
        public float HarmonyGainPerSecond { get; private set; } = 12.5f;
        public float HarmonyLossPer100Damage { get; private set; } = 8f;
        public float HarmonyLossPer100DamageTaken { get; private set; } = 2.5f;
        public float HarmonyMagicResistPerPoint { get; private set; } = 0.001f;
        public float HarmonyStatsPerPoint { get; private set; } = 0f;
        public float HarmonyHealPercentPerPoint { get; private set; } = 1.0f;
        public float HarmonyStealthDropThreshold { get; private set; } = 50f;
        public float HarmonyStealthBreakDuration { get; private set; } = 0.25f;
        public float HarmonyStealthMoveSpeedBonus { get; private set; } = 50f;
        public float ShadowStartRange { get; private set; } = 450f;
        public float ShadowMaxDuration { get; private set; } = 5.0f;
        public float ShadowCooldown { get; private set; } = 15f;
        public float ShadowTrueSightSpeedMultiplier { get; private set; } = 0.55f;
        public float ShadowTrueSightTurnMultiplier { get; private set; } = 0.18f;
        public float DestructionMax { get; private set; } = 100f;
        public float DestructionGainPer100Damage { get; private set; } = 3.75f;
        public float DestructionLossPerSecondMeditation { get; private set; } = 12.5f;
        public float DestructionLossPer100DamageTaken { get; private set; } = 1.25f;
        public float DestructionStatsPerPoint { get; private set; } = 0.2f;
        public float DestructionMoveSpeedPerPoint { get; private set; } = 2.0f;
        public float DestructionIncomingDamagePercentPerPoint { get; private set; } = 1.0f;

        const float ShadowFollowDistance = 108f;
        const float ShadowBreakRange = 750f;
        const float ShadowStopRadius = 18f;

        public float Harmony { get; private set; }
        public float Destruction { get; private set; }
        public bool HarmonyStealthActive { get; private set; }
        public float HarmonyStealthBreakRemaining { get; private set; }
        public bool RedBlinkReady { get; private set; }
        ushort harmonyCdrAppliedMask;
        public int ShadowTargetId { get; private set; } = -1;
        public bool HasShadowTargetPos { get; private set; }
        public Vector2 ShadowLastTargetPos { get; private set; }
        public float ShadowDurationRemaining { get; private set; }
        public float ShadowCooldownRemaining { get; internal set; }
        public bool IsShadowWalking => ShadowTargetId >= 0;
        bool hasShadowWaypoint;
        Vector2 shadowWaypoint;
        Vector2 shadowWaypointGoal;
        byte shadowRepathTicks;
        // Transient per-tick visibility cache shared only between StepAbility and StepPostTurn.
        long shadowCheckedTick = -1;
        int shadowCheckedTargetId = -1;
        Vector2 shadowCheckedCasterPos;
        Vector2 shadowCheckedTargetPos;

        public float EffectiveShadowCooldown(Unit caster) =>
            caster != null ? ShadowCooldown * caster.CooldownMultiplier : ShadowCooldown;

        public override (float remaining, float total) ChargeCooldown =>
            ShadowCooldownRemaining > 0f && ShadowCooldown > 0f
                ? (ShadowCooldownRemaining, ShadowCooldown)
                : (0f, 0f);

        float IChargeAbility.RefillCharges(Unit caster)
        {
            float refunded = ShadowCooldownRemaining;
            ShadowCooldownRemaining = 0f;
            return refunded;
        }

        bool IUniqueResourceRefillAbility.RefillUniqueResource(Simulation sim, Unit owner)
        {
            if (owner == null || !owner.IsAlive) return false;
            if (HasHarmonyBar(owner))
            {
                Harmony = HarmonyMax;
                if (LiShuwenTalents.HasGrandmasterFlow(owner))
                    HarmonyStealthActive = true;
            }
            if (HasDestructionBar(owner))
                Destruction = DestructionMax;
            return true;
        }

        public bool HasHarmonyBar(Unit caster) => !LiShuwenTalents.HasLethalShadow(caster);
        public bool HasDestructionBar(Unit caster) => !LiShuwenTalents.HasGrandmasterFlow(caster);

        public float DestructionFraction(Unit caster) =>
            caster != null && !caster.ArePassivesDisabled && HasDestructionBar(caster) && DestructionMax > 1e-4f
                ? Math.Clamp(Destruction / DestructionMax, 0f, 1f)
                : 0f;

        /// <summary>1.0x at 0 Destruction up to 2.0x at 100% Destruction (restores full speed on Red #1 dash &amp; Shadow F).</summary>
        public float DestructionSpeedMultiplier(Unit caster) => 1f + DestructionFraction(caster);

        /// <summary>At 100% Destruction, Red #1 Attack-Move dashes pass through buildings.</summary>
        public bool IsDestructionFull(Unit caster) =>
            caster != null && !caster.ArePassivesDisabled && HasDestructionBar(caster) && Destruction >= DestructionMax - 1e-3f;

        float IPassiveStatsAbility.AllStatsBonus(Unit owner)
        {
            if (owner == null || owner.ArePassivesDisabled) return 0f;
            float bonus = 0f;
            if (HasHarmonyBar(owner)) bonus += Harmony * HarmonyStatsPerPoint;
            return bonus;
        }

        float IPassiveStatsAbility.MaxHealthBonus(Unit owner) =>
            LiShuwenTalents.HasTemperedBody(owner) ? LiShuwenTalents.TemperedBodyMaxHealthBonus : 0f;

        float IPassiveStatsAbility.StrengthBonus(Unit owner) =>
            LiShuwenTalents.HasIronFist(owner) ? LiShuwenTalents.IronFistStrengthBonus : 0f;

        float IPassiveStatsAbility.AgilityBonus(Unit owner) =>
            (LiShuwenTalents.HasSwiftStep(owner) ? LiShuwenTalents.SwiftStepAgilityBonus : 0f)
            + (owner != null && !owner.ArePassivesDisabled && HasDestructionBar(owner)
                ? Destruction * DestructionStatsPerPoint
                : 0f);

        float IPassiveStatsAbility.MoveSpeedBonus(Unit owner) =>
            (LiShuwenTalents.HasSwiftStep(owner) ? LiShuwenTalents.SwiftStepMoveSpeedBonus : 0f)
            + (owner != null && !owner.ArePassivesDisabled && HasDestructionBar(owner)
                ? Destruction * DestructionMoveSpeedPerPoint
                : 0f)
            + (owner != null && !owner.ArePassivesDisabled
               && LiShuwenTalents.HasGrandmasterFlow(owner) && HarmonyStealthActive
               && HarmonyStealthBreakRemaining <= 1e-4f && !IsShadowWalking
                ? HarmonyStealthMoveSpeedBonus
                : 0f);

        float IPassiveStatsAbility.MagicResistanceBonus(Unit owner) =>
            owner != null && !owner.ArePassivesDisabled && HasHarmonyBar(owner)
                ? Harmony * HarmonyMagicResistPerPoint
                : 0f;

        bool IPassiveStatsAbility.ForcesZeroMagicResistance(Unit owner) =>
            LiShuwenTalents.HasLethalShadow(owner);

        float IPassiveStatsAbility.HealingEfficiencyPercent(Unit owner) =>
            owner != null && !owner.ArePassivesDisabled && HasHarmonyBar(owner)
                ? Harmony * HarmonyHealPercentPerPoint
                : 0f;

        float IPassiveStatsAbility.IncomingDamageAmpPercent(Unit owner) =>
            owner != null && !owner.ArePassivesDisabled && HasDestructionBar(owner)
                ? Destruction * DestructionIncomingDamagePercentPerPoint
                : 0f;

        bool IPassiveStatsAbility.GrantsPersistentInvisibility(Unit owner) =>
            owner != null && !owner.ArePassivesDisabled
            && LiShuwenTalents.HasGrandmasterFlow(owner) && HarmonyStealthActive
            && HarmonyStealthBreakRemaining <= 1e-4f && !IsShadowWalking;

        bool IPassiveStatsAbility.GrantsCamouflage(Unit owner) =>
            owner != null && !owner.ArePassivesDisabled
            && LiShuwenTalents.HasGrandmasterFlow(owner) && IsShadowWalking;

        public override bool TryGetResourceBar(Unit caster, out ResourceBarState state)
        {
            if (caster == null)
            {
                state = default;
                return false;
            }
            if (HasHarmonyBar(caster))
            {
                state = new ResourceBarState(ResourceBarStyle.Harmony, Harmony, 0f, HarmonyMax, stepTick: 25f);
                return true;
            }
            state = new ResourceBarState(ResourceBarStyle.Destruction, Destruction, 0f, DestructionMax, stepTick: 25f);
            return true;
        }

        public override bool TryGetSecondaryResourceBar(Unit caster, out ResourceBarState state)
        {
            if (caster != null && HasHarmonyBar(caster) && HasDestructionBar(caster))
            {
                state = new ResourceBarState(ResourceBarStyle.Destruction, Destruction, 0f, DestructionMax, stepTick: 25f);
                return true;
            }
            state = default;
            return false;
        }

        public float EffectiveShredStatPerTick(Unit caster) =>
            LiShuwenTalents.HasLethalShadow(caster) ? 0f
            : (LiShuwenTalents.HasGrandmasterFlow(caster) ? Red2ShredStatPerTick : ShredStatPerTick);

        public float EffectiveShredMagicResistPerTick(Unit caster) =>
            LiShuwenTalents.HasLethalShadow(caster) ? 0f
            : (LiShuwenTalents.HasGrandmasterFlow(caster) ? Red2ShredMagicResistPerTick : ShredMagicResistPerTick);

        public float EffectiveShredMoveSpeedSlowPerTick(Unit caster) =>
            LiShuwenTalents.HasLethalShadow(caster) ? Red1ShredMoveSpeedPercentPerTick : 0f;

        public float EffectiveShredTurnRateSlowPerTick(Unit caster) =>
            LiShuwenTalents.HasLethalShadow(caster) ? Red1ShredTurnRatePercentPerTick : 0f;

        public int EffectiveShredMaxStacks(Unit caster) =>
            LiShuwenTalents.HasLethalShadow(caster) ? Red1ShredMaxStacks
            : (LiShuwenTalents.HasGrandmasterFlow(caster) ? Red2ShredMaxStacks : ShredMaxStacks);

        public float EffectiveShredDamageAmpPerStack(Unit caster) =>
            LiShuwenTalents.HasLethalShadow(caster) ? Red1ShredDamageAmpPerStack : 0f;

        public float EffectiveShredDuration(Unit caster) =>
            ShredDuration + (LiShuwenTalents.HasYinYangFlow(caster) ? LiShuwenTalents.YinYangFlowShredDurationBonus : 0f);

        public float EffectiveHarmonyGainPerSecond(Unit caster) =>
            HarmonyGainPerSecond * (LiShuwenTalents.HasYinYangFlow(caster) ? 1f + LiShuwenTalents.YinYangFlowResourceGainPercent / 100f : 1f);

        public float EffectiveDestructionGainPer100Damage(Unit caster) =>
            DestructionGainPer100Damage * (LiShuwenTalents.HasYinYangFlow(caster) ? 1f + LiShuwenTalents.YinYangFlowResourceGainPercent / 100f : 1f);

        public float StillTime { get; private set; }
        public bool IsMeditating { get; private set; }
        public bool HasLastPosition { get; private set; }
        public Vector2 LastPosition { get; private set; }

        public override bool IsPassive => true;

        public override float RangeHintFor(Unit caster) =>
            caster != null && !caster.ArePassivesDisabled
                ? (LiShuwenTalents.HasGrandmasterFlow(caster) ? ShadowStartRange
                    : LiShuwenTalents.HasLethalShadow(caster) ? RedBlinkRange : 0f)
                : 0f;

        public override float AmbientRangeHintFor(Unit caster) =>
            caster != null && caster.IsAlive && !caster.ArePassivesDisabled
            && LiShuwenTalents.HasGrandmasterFlow(caster)
            && !IsShadowWalking && ShadowCooldownRemaining <= 1e-4f
            && (IsMeditating || HarmonyStealthActive)
                ? ShadowStartRange
                : 0f;

        public bool HasBlinkReady(Unit caster) =>
            caster != null && caster.IsAlive && !caster.ArePassivesDisabled
            && LiShuwenTalents.HasLethalShadow(caster) && RedBlinkReady;

        public static LiShuwenD FromData()
        {
            var values = Kv1.Block(HeroData.Ability(Name), "AbilityValues");
            return new LiShuwenD
            {
                StandDelay = Math.Max(0f, Kv1.Float(values, "stand_delay", 0.5f)),
                HealPerSecond = Math.Max(0f, Kv1.Float(values, "heal_per_second", 67.5f)),
                ShredStatPerTick = Math.Max(0f, Kv1.Float(values, "shred_stat_per_tick", 1f)),
                ShredMagicResistPerTick = Math.Max(0f, Kv1.Float(values, "shred_mr_percent_per_tick", 0.25f)) / 100f,
                ShredDuration = Math.Max(0.1f, Kv1.Float(values, "shred_duration", 10f)),
                ShredMaxStacks = Math.Max(1, (int)Kv1.Float(values, "shred_max_stacks", 50f)),
                KnockbackBaseMultiplier = Math.Clamp(Kv1.Float(values, "knockback_base_multiplier", 1.0f), 0.1f, 2f),
                KnockbackDistancePerStack = Math.Max(0f, Kv1.Float(values, "knockback_distance_per_stack", 0.045f)),
                KnockbackSpeedPerStack = Math.Max(0f, Kv1.Float(values, "knockback_speed_per_stack", 0.05f)),
                RedBlinkDestructionCost = Math.Max(0f, Kv1.Float(values, "red_blink_destruction_cost", 25f)),
                RedBlinkRange = Math.Max(50f, Kv1.Float(values, "red_blink_range", 500f)),
                RedBlinkSpeed = Math.Max(400f, Kv1.Float(values, "red_blink_speed", 1900f)),
                Red1ShredMoveSpeedPercentPerTick = Math.Max(0f, Kv1.Float(values, "red1_shred_ms_percent_per_tick", 1.0f)),
                Red1ShredTurnRatePercentPerTick = Math.Max(0f, Kv1.Float(values, "red1_shred_turn_percent_per_tick", 1.0f)),
                Red1ShredMaxMoveSpeedSlowPercent = Math.Clamp(Kv1.Float(values, "red1_shred_max_ms_slow_percent", 75f), 0f, 95f),
                Red1ShredMaxTurnRateSlowPercent = Math.Clamp(Kv1.Float(values, "red1_shred_max_turn_slow_percent", 80f), 0f, 95f),
                Red1ShredMaxStacks = Math.Max(1, (int)Kv1.Float(values, "red1_shred_max_stacks", 50f)),
                Red1ShredDamageAmpPerStack = Math.Max(0f, Kv1.Float(values, "red1_shred_damage_amp_percent_per_stack", 1.0f)),
                Red1ShredStacksPerMaxHpPercent = Math.Max(0f, Kv1.Float(values, "red1_shred_stacks_per_max_hp_percent", 0.5f)),
                Red2MeditationCdPerSecond = Math.Max(0f, Kv1.Float(values, "red2_meditation_cd_per_second", 0.5f)),
                Red2ShredStatPerTick = Math.Max(0f, Kv1.Float(values, "red2_shred_stat_per_tick", 1.5f)),
                Red2ShredMagicResistPerTick = Math.Max(0f, Kv1.Float(values, "red2_shred_mr_percent_per_tick", 0.5f)) / 100f,
                Red2ShredMaxStacks = Math.Max(1, (int)Kv1.Float(values, "red2_shred_max_stacks", 100f)),
                Red2MultiHitTicks = Math.Max(1, (int)Kv1.Float(values, "red2_multi_hit_ticks", 3f)),
                HarmonyMax = Math.Max(1f, Kv1.Float(values, "harmony_max", 100f)),
                HarmonyGainPerSecond = Math.Max(0f, Kv1.Float(values, "harmony_gain_per_second", 12.5f)),
                HarmonyLossPer100Damage = Math.Max(0f, Kv1.Float(values, "harmony_loss_per_100_damage", 8f)),
                HarmonyLossPer100DamageTaken = Math.Max(0f, Kv1.Float(values, "harmony_loss_per_100_damage_taken", 2.5f)),
                HarmonyMagicResistPerPoint = Math.Max(0f, Kv1.Float(values, "harmony_mr_percent_per_point", 0.1f)) / 100f,
                HarmonyStatsPerPoint = Math.Max(0f, Kv1.Float(values, "harmony_stats_per_point", 0f)),
                HarmonyHealPercentPerPoint = Math.Max(0f, Kv1.Float(values, "harmony_heal_percent_per_point", 1.0f)),
                HarmonyStealthDropThreshold = Math.Max(0f, Kv1.Float(values, "harmony_stealth_drop_threshold", 50f)),
                HarmonyStealthBreakDuration = Math.Max(0f, Kv1.Float(values, "harmony_stealth_break_duration", 0.25f)),
                HarmonyStealthMoveSpeedBonus = Math.Max(0f, Kv1.Float(values, "harmony_stealth_ms_bonus", 50f)),
                ShadowStartRange = Math.Max(50f, Kv1.Float(values, "shadow_start_range", 450f)),
                ShadowMaxDuration = Math.Max(0.1f, Kv1.Float(values, "shadow_duration", 5.0f)),
                ShadowCooldown = Math.Max(0f, Kv1.Float(values, "shadow_cooldown", 15f)),
                ShadowTrueSightSpeedMultiplier = Math.Clamp(Kv1.Float(values, "shadow_truesight_speed_multiplier", 0.55f), 0.1f, 1f),
                ShadowTrueSightTurnMultiplier = Math.Clamp(Kv1.Float(values, "shadow_truesight_turn_multiplier", 0.18f), 0.05f, 1f),
                DestructionMax = Math.Max(1f, Kv1.Float(values, "destruction_max", 100f)),
                DestructionGainPer100Damage = Math.Max(0f, Kv1.Float(values, "destruction_gain_per_100_damage", 3.75f)),
                DestructionLossPerSecondMeditation = Math.Max(0f, Kv1.Float(values, "destruction_loss_per_second_meditation", 12.5f)),
                DestructionLossPer100DamageTaken = Math.Max(0f, Kv1.Float(values, "destruction_loss_per_100_damage_taken", 1.25f)),
                DestructionStatsPerPoint = Math.Max(0f, Kv1.Float(values, "destruction_stats_per_point", 0.2f)),
                DestructionMoveSpeedPerPoint = Math.Max(0f, Kv1.Float(values, "destruction_ms_per_point", 2.0f)),
                DestructionIncomingDamagePercentPerPoint = Math.Max(0f, Kv1.Float(values, "destruction_incoming_damage_percent_per_point", 1.0f)),
            };
        }

        public static LiShuwenD Of(Unit unit)
        {
            if (unit == null) return null;
            if (unit.Loadout == Loadouts.LiShuwen && unit.Abilities.Count > 5 && unit.Abilities[5] is LiShuwenD d)
                return d;
            for (int i = 0; i < unit.Abilities.Count; i++)
                if (unit.Abilities[i] is LiShuwenD found) return found;
            return null;
        }

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target) { }

        internal void SyncTalents(Unit caster)
        {
            if (LiShuwenTalents.HasLethalShadow(caster))
            {
                StillTime = 0f;
                IsMeditating = false;
                ClearShadow();
                Harmony = 0f;
                HarmonyStealthActive = false;
                HarmonyStealthBreakRemaining = 0f;
                harmonyCdrAppliedMask = 0;
            }
            else
            {
                RedBlinkReady = false;
                if (!LiShuwenTalents.HasGrandmasterFlow(caster))
                {
                    HarmonyStealthActive = false;
                    HarmonyStealthBreakRemaining = 0f;
                    ShadowCooldownRemaining = 0f;
                    harmonyCdrAppliedMask = 0;
                    ClearShadow();
                }
                if (!HasDestructionBar(caster))
                    Destruction = 0f;
            }
        }

        internal override void OnOwnerOtherCastExecute(Simulation sim, Unit caster, Ability executed)
        {
            if (caster == null || executed == null || executed.IsPassive)
                return;
            // Path of Destruction: F (Shadow Clone) always arms the dash even without hitting;
            // all other non-combo skills arm it only on landing damage (OnSkillDamageDealt).
            if (!executed.IsCombo && executed is LiShuwenShadowF && LiShuwenTalents.HasLethalShadow(caster) && !caster.ArePassivesDisabled)
                RedBlinkReady = true;
            if (executed.CastFrom == null)
            {
                int idx = caster.abilities.IndexOf(executed);
                if ((uint)idx < 16u)
                    harmonyCdrAppliedMask &= (ushort)~(1 << idx);
            }
        }

        internal void AddHarmony(Unit caster, float amount)
        {
            if (caster == null || caster.ArePassivesDisabled || !HasHarmonyBar(caster) || !(amount > 0f))
                return;
            Harmony = Math.Min(HarmonyMax, Harmony + amount * caster.ResourceGainMultiplier);
            if (LiShuwenTalents.HasGrandmasterFlow(caster) && Harmony >= HarmonyMax - 1e-3f)
                HarmonyStealthActive = true;
        }

        internal void BreakHarmonyStealth()
        {
            HarmonyStealthActive = false;
            HarmonyStealthBreakRemaining = 0f;
            ClearShadow();
        }

        void ClearShadowWaypoint()
        {
            hasShadowWaypoint = false;
            shadowWaypoint = default;
            shadowWaypointGoal = default;
            shadowRepathTicks = 0;
        }

        void InvalidateShadowVisibilityCache()
        {
            shadowCheckedTick = -1;
            shadowCheckedTargetId = -1;
            shadowCheckedCasterPos = default;
            shadowCheckedTargetPos = default;
        }

        void ClearShadow()
        {
            ShadowTargetId = -1;
            HasShadowTargetPos = false;
            ShadowLastTargetPos = default;
            ShadowDurationRemaining = 0f;
            ClearShadowWaypoint();
            InvalidateShadowVisibilityCache();
        }

        internal static bool IsVisibleToAnyEnemy(Simulation sim, Unit caster)
        {
            if (sim == null || caster == null || !caster.IsAlive || caster.IsHiddenByItem)
                return false;
            var units = sim.Units;
            if (sim.Nav != null && sim.Nav.IsLoaded)
            {
                uint checkedTeams = 0u;
                if (sim.Rounds.Enabled && (caster.Team == 0 || caster.Team == 1))
                {
                    int opp = 1 - caster.Team;
                    checkedTeams |= 1u << opp;
                    if (sim.IsVisibleToTeam(caster, opp))
                        return true;
                }
                for (int i = 0; i < units.Count; i++)
                {
                    var u = units[i];
                    if (!u.IsAlive || u.Team == caster.Team) continue;
                    int team = u.Team;
                    if ((uint)team < 32u)
                    {
                        uint bit = 1u << team;
                        if ((checkedTeams & bit) != 0) continue;
                        checkedTeams |= bit;
                    }
                    if (sim.IsVisibleToTeam(caster, team))
                        return true;
                }
                return false;
            }

            bool selfRevealed = caster.RevealsOwnerToEnemies && !sim.HasLenStealth(caster);
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (!u.IsAlive || u.Team == caster.Team || u.IsHiddenByItem) continue;
                var vision = sim.GetUnitVision(u);
                if (vision.MaxRadius > 0f && vision.Contains(u.Position, caster.Position)
                    && (selfRevealed || !caster.IsInvisible || sim.HasTrueSight(caster, u.Team)))
                    return true;
            }
            return false;
        }

        bool IAttackUnitShadowAbility.TryStartAttackUnitShadow(Simulation sim, Unit caster, Unit target)
        {
            if (sim == null || caster == null || target == null || !caster.IsAlive || caster.ArePassivesDisabled
                || caster.IsStunned || caster.IsAnchored || caster.HasModifierActionBlocker
                || caster.IsHiddenByItem || LenJuggleModifier.Of(caster) != null)
                return false;
            if (!LiShuwenTalents.HasGrandmasterFlow(caster))
                return false;
            if (target.Kind != UnitKind.Hero || !target.IsAlive || target.Team == caster.Team
                || !target.IsTargetable || !sim.IsVisibleToTeam(target, caster.Team))
                return false;
            bool sameTarget = IsShadowWalking && ShadowTargetId == target.Id;
            if (!sameTarget)
            {
                bool unseenByTarget = !sim.IsVisibleToTeam(caster, target.Team);
                if (!IsMeditating && !IsShadowWalking && !unseenByTarget)
                    return false;
                if (!sim.Wtf && ShadowCooldownRemaining > 1e-4f)
                    return false;
                if (Vector2.DistanceSquared(caster.Position, target.Position) > ShadowStartRange * ShadowStartRange)
                    return false;

                var targetFwd = Simulation.SafeForward(target);
                caster.Position = FindShadowBackSpot(sim, target, targetFwd);
                Simulation.Face(caster, targetFwd, instant: true);
                caster.LastTeleportTick = sim.Tick;
                ShadowCooldownRemaining = sim.Wtf ? 0f : EffectiveShadowCooldown(caster);
                ShadowDurationRemaining = ShadowMaxDuration;
                ClearShadowWaypoint();
            }
            ShadowTargetId = target.Id;
            ShadowLastTargetPos = target.Position;
            HasShadowTargetPos = true;
            InvalidateShadowVisibilityCache();
            StillTime = 0f;
            IsMeditating = false;
            caster.MoveTarget = null;
            caster.AttackWardId = -1;
            caster.AttackSwingRemaining = 0f;
            caster.ClearPendingCast();
            caster.ClearPendingItem();
            return true;
        }

        void IAttackUnitShadowAbility.CancelShadow(Unit caster) => ClearShadow();

        bool CanContinueShadow(Simulation sim, Unit caster, out Unit target, bool reuseStepVisibility = false)
        {
            target = null;
            if (!IsShadowWalking || sim == null || caster == null || !caster.IsAlive || caster.ArePassivesDisabled
                || !LiShuwenTalents.HasGrandmasterFlow(caster))
                return false;
            if (caster.IsStunned || caster.IsAnchored || caster.HasModifierActionBlocker || caster.IsHiddenByItem
                || caster.LockRemaining > 0f || LenJuggleModifier.Of(caster) != null
                || caster.Dash != null || caster.Knockback != null || caster.Casting != null
                || caster.MoveTarget.HasValue || caster.HasPendingCast || caster.HasPendingItem
                || caster.AttackSwingRemaining > 0f || caster.AttackWardId >= 0 || caster.HasActionBlocker)
                return false;
            target = sim.GetUnit(ShadowTargetId);
            if (target == null || !target.IsAlive || target.Kind != UnitKind.Hero || target.Team == caster.Team
                || !target.IsTargetable
                || Vector2.DistanceSquared(caster.Position, target.Position) > ShadowBreakRange * ShadowBreakRange)
                return false;
            if (reuseStepVisibility
                && shadowCheckedTick == sim.Tick
                && shadowCheckedTargetId == target.Id
                && caster.Position == shadowCheckedCasterPos
                && target.Position == shadowCheckedTargetPos)
                return true;
            return sim.IsVisibleToTeam(target, caster.Team);
        }

        static Vector2 FindShadowBackSpot(Simulation sim, Unit target, Vector2 targetFwd)
        {
            var nav = sim.Nav;
            float baseAngle = MathF.Atan2(-targetFwd.Y, -targetFwd.X);
            if (nav == null || !nav.IsLoaded)
                return target.Position + new Vector2(MathF.Cos(baseAngle), MathF.Sin(baseAngle)) * ShadowFollowDistance;

            ReadOnlySpan<float> offsets = stackalloc float[] { 0f, 0.55f, -0.55f, 1.10f, -1.10f, 1.75f, -1.75f };
            ReadOnlySpan<float> dists = stackalloc float[] { ShadowFollowDistance, 78f };
            for (int d = 0; d < dists.Length; d++)
            {
                for (int i = 0; i < offsets.Length; i++)
                {
                    float a = baseAngle + offsets[i];
                    var cand = target.Position + new Vector2(MathF.Cos(a), MathF.Sin(a)) * dists[d];
                    if (nav.TraceSegment(target.Position, cand, out _))
                        return cand;
                }
            }
            return target.Position;
        }

        void ApplyMeditationRegen(Simulation sim, Unit caster, float dt, float cdDt)
        {
            if (sim.IsAuthority)
            {
                if (HealPerSecond > 0f)
                    sim.Heal(caster, HealPerSecond * dt);
                float harmonyGain = EffectiveHarmonyGainPerSecond(caster);
                if (HasHarmonyBar(caster) && harmonyGain > 0f)
                {
                    Harmony = Math.Min(HarmonyMax, Harmony + harmonyGain * dt * caster.ResourceGainMultiplier);
                    if (LiShuwenTalents.HasGrandmasterFlow(caster) && Harmony >= HarmonyMax - 1e-3f)
                        HarmonyStealthActive = true;
                }
                if (HasDestructionBar(caster) && DestructionLossPerSecondMeditation > 0f)
                    Destruction = Math.Max(0f, Destruction - DestructionLossPerSecondMeditation * dt);
            }
            if (LiShuwenTalents.HasGrandmasterFlow(caster) && Red2MeditationCdPerSecond > 0f && cdDt > 0f)
            {
                float cdStep = Red2MeditationCdPerSecond * cdDt;
                for (int i = 0; i < caster.abilities.Count; i++)
                {
                    var ab = caster.abilities[i];
                    if (!ab.IsCombo && !ab.IsPassive && ab.CooldownRemaining > 0f)
                        ab.CooldownRemaining = Math.Max(0f, ab.CooldownRemaining - cdStep);
                }
            }
        }

        bool IAttackMoveBlinkAbility.HasAttackMoveBlinkReady(Simulation sim, Unit caster, out float range)
        {
            if (HasBlinkReady(caster)) { range = RedBlinkRange; return true; }
            range = 0f;
            return false;
        }

        bool IAttackMoveBlinkAbility.TryAttackMoveBlink(Simulation sim, Unit caster, Vector2 point) =>
            TryRedBlink(sim, caster, point);

        internal bool TryRedBlink(Simulation sim, Unit caster, Vector2 point)
        {
            if (!HasBlinkReady(caster) || !Simulation.TryDirection(caster.Position, point, out var direction, out double distance))
                return false;
            float travel = (float)Math.Min(distance, RedBlinkRange);
            if (travel < 1f) return false;
            caster.Knockback = null;
            caster.MoveTarget = null;
            Simulation.Face(caster, direction, instant: true);
            var dest = caster.Position + direction * travel;
            float baseSpeed = RedBlinkSpeed > 1e-3f ? RedBlinkSpeed : 1900f;
            float speed = baseSpeed * DestructionSpeedMultiplier(caster);
            var dp = new DashParams
            {
                Duration = travel / speed + 0.05f,
                Level = 0,
                NoUnitHits = true,
                TerrainMode = IsDestructionFull(caster) ? DashTerrainMode.PassThroughAndSettle : DashTerrainMode.Stop,
            };
            sim.RecordBlink(caster, caster.Position);
            sim.StartDash(caster, this, dest, speed, dp);
            RedBlinkReady = false;
            return true;
        }

        internal void TryApplyHarmonyCooldownReduction(Simulation sim, Unit owner, Unit target, Ability sourceAbility)
        {
            if (!sim.IsAuthority || owner == null || target == null || target == owner || target.Team == owner.Team
                || owner.ArePassivesDisabled || !LiShuwenTalents.HasGrandmasterFlow(owner)
                || sourceAbility == null || sourceAbility.IsPassive)
                return;
            var cdAbility = sourceAbility.CastFrom ?? sourceAbility;
            int cdIdx = owner.abilities.IndexOf(cdAbility);
            if ((uint)cdIdx < 16u && (harmonyCdrAppliedMask & (ushort)(1 << cdIdx)) == 0)
            {
                harmonyCdrAppliedMask |= (ushort)(1 << cdIdx);
                int existingStacks = LiShuwenShredModifier.Of(target)?.Stacks ?? 0;
                if (existingStacks > 0 && cdAbility.CooldownRemaining > 0f)
                {
                    float reduction = cdAbility.EffectiveCooldown(owner) * Math.Min(1f, existingStacks / 100f);
                    cdAbility.CooldownRemaining = Math.Max(0f, cdAbility.CooldownRemaining - reduction);
                }
            }
        }

        internal void OnSkillDamageDealt(Simulation sim, Unit owner, Unit target, float damage, Ability sourceAbility = null)
        {
            if (!sim.IsAuthority || owner == null || target == null || target == owner || target.Team == owner.Team
                || !target.IsAlive || !(damage > 0f) || owner.ArePassivesDisabled)
                return;

            var mod = LiShuwenShredModifier.Of(target);

            // Path of Destruction (Red #1): hitting an enemy with any non-passive/non-combo skill arms the blink dash.
            if (LiShuwenTalents.HasLethalShadow(owner)
                && (sourceAbility == null || (!sourceAbility.IsPassive && !sourceAbility.IsCombo)))
                RedBlinkReady = true;

            // Path of Harmony (Red #2): hitting an enemy with a skill (including G) reduces that skill's cooldown
            // by 1% of its max cooldown per existing passive stack on the target (once per primary skill cast,
            // including recasts routed through CastFrom such as Q -> Q2).
            TryApplyHarmonyCooldownReduction(sim, owner, target, sourceAbility);

            float unitsOf100 = damage / 100f;
            if (HasHarmonyBar(owner) && HarmonyLossPer100Damage > 0f)
            {
                Harmony = Math.Max(0f, Harmony - unitsOf100 * HarmonyLossPer100Damage);
                if (HarmonyStealthActive && Harmony <= HarmonyStealthDropThreshold + 1e-3f)
                {
                    HarmonyStealthActive = false;
                    HarmonyStealthBreakRemaining = 0f;
                }
            }
            float destructionGain = EffectiveDestructionGainPer100Damage(owner);
            if (HasDestructionBar(owner) && destructionGain > 0f)
                Destruction = Math.Min(DestructionMax, Destruction + unitsOf100 * destructionGain * owner.ResourceGainMultiplier);

            float statPerTick = EffectiveShredStatPerTick(owner);
            float mrPerTick = EffectiveShredMagicResistPerTick(owner);
            float msSlowPerTick = EffectiveShredMoveSpeedSlowPerTick(owner);
            float turnSlowPerTick = EffectiveShredTurnRateSlowPerTick(owner);
            float dmgAmpPerStack = EffectiveShredDamageAmpPerStack(owner);
            if (statPerTick <= 0f && mrPerTick <= 0f && msSlowPerTick <= 0f && turnSlowPerTick <= 0f && dmgAmpPerStack <= 0f) return;

            float shredDur = EffectiveShredDuration(owner);
            int maxStacks = EffectiveShredMaxStacks(owner);
            bool red1 = LiShuwenTalents.HasLethalShadow(owner);
            int gainedStacks = 1;
            float nextRemainder = 0f;
            if (red1)
            {
                float pct = target.MaxHealth > 1e-3f ? (damage / target.MaxHealth) * 100f * Red1ShredStacksPerMaxHpPercent : 0f;
                float total = (mod?.StackRemainder ?? 0f) + pct;
                gainedStacks = (int)MathF.Floor(total + 1e-4f);
                nextRemainder = Math.Max(0f, total - gainedStacks);
                if (gainedStacks <= 0 && nextRemainder <= 1e-4f && mod == null) return;
            }

            if (mod == null)
            {
                int initialStacks = Math.Min(gainedStacks, maxStacks);
                target.modifiers.Add(new LiShuwenShredModifier
                {
                    Parent = target,
                    Caster = owner,
                    Remaining = shredDur,
                    TotalDuration = shredDur,
                    Stacks = initialStacks,
                    MaxStacks = maxStacks,
                    StatReductionPerStack = statPerTick,
                    MagicResistReductionPerStack = mrPerTick,
                    MoveSpeedSlowPercentPerStack = msSlowPerTick,
                    TurnRateSlowPercentPerStack = turnSlowPerTick,
                    MaxMoveSpeedSlowPercent = Red1ShredMaxMoveSpeedSlowPercent,
                    MaxTurnRateSlowPercent = Red1ShredMaxTurnRateSlowPercent,
                    DamageAmpPercentPerStack = dmgAmpPerStack,
                    StackRemainder = initialStacks >= maxStacks ? 0f : nextRemainder,
                });
                return;
            }
            mod.Caster = owner;
            mod.Remaining = Math.Max(mod.Remaining, shredDur);
            mod.TotalDuration = Math.Max(mod.TotalDuration, shredDur);
            mod.MaxStacks = maxStacks;
            mod.StatReductionPerStack = statPerTick;
            mod.MagicResistReductionPerStack = mrPerTick;
            mod.MoveSpeedSlowPercentPerStack = msSlowPerTick;
            mod.TurnRateSlowPercentPerStack = turnSlowPerTick;
            mod.MaxMoveSpeedSlowPercent = Red1ShredMaxMoveSpeedSlowPercent;
            mod.MaxTurnRateSlowPercent = Red1ShredMaxTurnRateSlowPercent;
            mod.DamageAmpPercentPerStack = dmgAmpPerStack;
            int updatedStacks = Math.Min(mod.Stacks + gainedStacks, mod.MaxStacks);
            mod.Stacks = updatedStacks;
            mod.StackRemainder = red1 && updatedStacks < mod.MaxStacks ? nextRemainder : 0f;
        }

        internal override void OnOwnerDealtDamage(Simulation sim, Unit owner, Unit target, float damage)
        {
            if (sim.IsAuthority && owner != null && target != null && target != owner && target.Team != owner.Team
                && damage > 0f && HarmonyStealthActive && HarmonyStealthBreakDuration > 0f)
                HarmonyStealthBreakRemaining = Math.Max(HarmonyStealthBreakRemaining, HarmonyStealthBreakDuration);
        }

        internal override void OnOwnerTookDamage(Simulation sim, Unit owner, Unit source, float damage)
        {
            if (!sim.IsAuthority || owner == null || !(damage > 0f))
                return;
            if (source != owner && IsShadowWalking)
                ClearShadow();
            if (source == owner)
                return;
            if (HarmonyStealthActive && HarmonyStealthBreakDuration > 0f)
                HarmonyStealthBreakRemaining = Math.Max(HarmonyStealthBreakRemaining, HarmonyStealthBreakDuration);
            if (owner.ArePassivesDisabled)
                return;
            if (HasHarmonyBar(owner) && HarmonyLossPer100DamageTaken > 0f)
            {
                Harmony = Math.Max(0f, Harmony - (damage / 100f) * HarmonyLossPer100DamageTaken);
                if (HarmonyStealthActive && Harmony <= HarmonyStealthDropThreshold + 1e-3f)
                {
                    HarmonyStealthActive = false;
                    HarmonyStealthBreakRemaining = 0f;
                }
            }
            if (HasDestructionBar(owner) && DestructionLossPer100DamageTaken > 0f)
                Destruction = Math.Max(0f, Destruction - (damage / 100f) * DestructionLossPer100DamageTaken);
        }

        internal override void StepWhileDead(Simulation sim, Unit caster, float dt)
        {
            if (ShadowCooldownRemaining > 0f)
                ShadowCooldownRemaining = sim.Wtf ? 0f : Math.Max(0f, ShadowCooldownRemaining - dt);
        }

        internal override void StepAbility(Simulation sim, Unit caster, float dt, float cdDt)
        {
            if (ShadowCooldownRemaining > 0f)
                ShadowCooldownRemaining = sim.Wtf ? 0f : Math.Max(0f, ShadowCooldownRemaining - cdDt);
            if (HarmonyStealthBreakRemaining > 0f)
                HarmonyStealthBreakRemaining = Math.Max(0f, HarmonyStealthBreakRemaining - dt);

            if (caster == null || !caster.IsAlive)
            {
                ClearState();
                HarmonyStealthActive = false;
                HarmonyStealthBreakRemaining = 0f;
                return;
            }

            if (HarmonyStealthActive && (!LiShuwenTalents.HasGrandmasterFlow(caster) || Harmony <= HarmonyStealthDropThreshold + 1e-3f))
            {
                HarmonyStealthActive = false;
                HarmonyStealthBreakRemaining = 0f;
            }

            if (LiShuwenTalents.HasLethalShadow(caster))
            {
                StillTime = 0f;
                IsMeditating = false;
                HarmonyStealthActive = false;
                HarmonyStealthBreakRemaining = 0f;
                LastPosition = caster.Position;
                HasLastPosition = true;
                return;
            }

            if (IsShadowWalking)
            {
                ShadowDurationRemaining = Math.Max(0f, ShadowDurationRemaining - dt);
                if (ShadowDurationRemaining > 1e-4f && CanContinueShadow(sim, caster, out var shadowTarget))
                {
                    shadowCheckedTick = sim.Tick;
                    shadowCheckedTargetId = shadowTarget.Id;
                    shadowCheckedCasterPos = caster.Position;
                    shadowCheckedTargetPos = shadowTarget.Position;
                    StillTime = 0f;
                    IsMeditating = false;
                    LastPosition = caster.Position;
                    HasLastPosition = true;
                    ApplyMeditationRegen(sim, caster, dt, cdDt);
                    return;
                }
                ClearShadow();
            }

            bool moved = HasLastPosition && Vector2.DistanceSquared(caster.Position, LastPosition) > 1e-2f;
            LastPosition = caster.Position;
            HasLastPosition = true;

            bool canMeditate = !caster.ArePassivesDisabled
                && !caster.IsStunned
                && !caster.IsAnchored
                && !caster.HasModifierActionBlocker
                && !caster.IsHiddenByItem
                && caster.LockRemaining <= 0f
                && LenJuggleModifier.Of(caster) == null
                && caster.Dash == null
                && caster.Knockback == null
                && caster.Casting == null
                && !caster.MoveTarget.HasValue
                && !caster.HasPendingCast
                && !caster.HasPendingItem
                && caster.AttackSwingRemaining <= 0f
                && caster.AttackWardId < 0
                && !caster.HasActionBlocker
                && !moved
                && (!sim.Rounds.Enabled || (sim.Rounds.Active && !sim.Rounds.InBuyPhase))
                && !IsVisibleToAnyEnemy(sim, caster);

            if (!canMeditate)
            {
                StillTime = 0f;
                IsMeditating = false;
                return;
            }

            if (!IsMeditating)
            {
                StillTime += dt;
                if (StillTime >= StandDelay - 1e-4f)
                {
                    StillTime = StandDelay;
                    IsMeditating = true;
                }
            }

            if (IsMeditating)
                ApplyMeditationRegen(sim, caster, dt, cdDt);
        }

        internal override bool StepPostTurn(Simulation sim, Unit caster, float dt)
        {
            if (!IsShadowWalking) return false;
            if (caster.bufferedOrders.Count > 0) return false;
            if (!CanContinueShadow(sim, caster, out _, reuseStepVisibility: true))
            {
                ClearShadow();
                return false;
            }
            return true;
        }

        internal override void FollowAfterDashes(Simulation sim, Unit caster)
        {
            if (!IsShadowWalking || caster == null || !caster.IsAlive || caster.bufferedOrders.Count > 0)
                return;
            if (!CanContinueShadow(sim, caster, out var target))
            {
                ClearShadow();
                return;
            }

            var targetPos = target.Position;
            float targetMoved = HasShadowTargetPos ? Vector2.Distance(targetPos, ShadowLastTargetPos) : 0f;
            if (targetMoved > ShadowBreakRange)
            {
                ClearShadow();
                return;
            }

            float stepDt = Simulation.TickDt * caster.TimeScale;
            float targetActualSpeed = stepDt > 1e-5f ? targetMoved / stepDt : 0f;
            ShadowLastTargetPos = targetPos;
            HasShadowTargetPos = true;

            var targetFwd = Simulation.SafeForward(target);
            var backSpot = FindShadowBackSpot(sim, target, targetFwd);
            float distToSpot = Vector2.Distance(caster.Position, backSpot);
            bool spottedByTrueSight = sim.HasTrueSight(caster, target.Team);

            if (distToSpot <= ShadowStopRadius && targetActualSpeed < 15f)
            {
                ClearShadowWaypoint();
                if (spottedByTrueSight)
                    Simulation.StepFacingToward(caster, targetFwd, ShadowTrueSightTurnMultiplier, stepDt);
                else
                    Simulation.Face(caster, targetFwd, instant: false);
                return;
            }

            float followSpeed;
            if (spottedByTrueSight)
            {
                followSpeed = Math.Max(80f, caster.CurrentMoveSpeed * ShadowTrueSightSpeedMultiplier);
            }
            else if (targetActualSpeed >= 15f)
            {
                float baseSpeed = Math.Max(targetActualSpeed, Math.Max(120f, target.CurrentMoveSpeed));
                float glue = Math.Clamp((distToSpot - ShadowStopRadius) * 4.0f, 0f, Math.Max(180f, baseSpeed * 0.35f));
                followSpeed = baseSpeed + glue;
            }
            else
            {
                float baseSpeed = Math.Max(caster.CurrentMoveSpeed, Math.Max(120f, target.CurrentMoveSpeed));
                float orbitGlue = Math.Clamp((distToSpot - ShadowStopRadius) * 5.0f, 0f, 450f);
                followSpeed = baseSpeed + orbitGlue;
            }

            bool stepped = sim.StepFollowToward(caster, backSpot, followSpeed, stepDt, out var stepDir,
                ref hasShadowWaypoint, ref shadowWaypoint, ref shadowWaypointGoal, ref shadowRepathTicks,
                updateFacing: !spottedByTrueSight);
            if (spottedByTrueSight)
            {
                var desiredFacing = (!stepped || Vector2.DistanceSquared(caster.Position, backSpot) <= 60f * 60f) ? targetFwd : stepDir;
                Simulation.StepFacingToward(caster, desiredFacing, ShadowTrueSightTurnMultiplier, stepDt);
            }
            else if (Vector2.DistanceSquared(caster.Position, backSpot) <= 60f * 60f)
            {
                Simulation.Face(caster, targetFwd, instant: false);
            }
        }

        void ClearState()
        {
            StillTime = 0f;
            IsMeditating = false;
            HasLastPosition = false;
            LastPosition = default;
            ClearShadow();
        }

        internal override void OnOwnerStunned(Simulation sim, Unit caster, bool subTick)
        {
            StillTime = 0f;
            IsMeditating = false;
            ClearShadow();
        }

        internal override void OnOwnerOtherCastStart(Simulation sim, Unit owner, Ability started) => ClearShadow();

        internal override void OnOwnerKilled(Simulation sim, Unit caster)
        {
            ClearState();
            Destruction = 0f;
            RedBlinkReady = false;
            HarmonyStealthActive = false;
            HarmonyStealthBreakRemaining = 0f;
        }

        internal override void ResetRoundUsage() => ShadowCooldownRemaining = 0f;
        internal override float ResetRoundUsageCooldown()
        {
            float rem = ShadowCooldownRemaining;
            ResetRoundUsage();
            return rem;
        }

        internal override void OnRoundReset(Simulation sim, Unit caster)
        {
            ClearState();
            HarmonyStealthActive = caster != null && LiShuwenTalents.HasGrandmasterFlow(caster)
                && ((HarmonyStealthActive && Harmony > HarmonyStealthDropThreshold + 1e-3f)
                    || Harmony >= HarmonyMax - 1e-3f);
            HarmonyStealthBreakRemaining = 0f;
            RedBlinkReady = false;
            harmonyCdrAppliedMask = 0;
            ShadowCooldownRemaining = 0f;
        }

        internal override void ResetSnapshotState()
        {
            ClearState();
            Harmony = 0f;
            Destruction = 0f;
            HarmonyStealthActive = false;
            HarmonyStealthBreakRemaining = 0f;
            RedBlinkReady = false;
            harmonyCdrAppliedMask = 0;
            ShadowCooldownRemaining = 0f;
        }

        internal override bool HasSnapshotState =>
            StillTime > 0f || IsMeditating || HasLastPosition || Harmony > 0f || Destruction > 0f
            || HarmonyStealthActive || HarmonyStealthBreakRemaining > 0f || RedBlinkReady || harmonyCdrAppliedMask != 0
            || IsShadowWalking || HasShadowTargetPos || ShadowDurationRemaining > 0f || ShadowCooldownRemaining > 0f
            || hasShadowWaypoint || shadowRepathTicks != 0;

        internal override void WriteState(BinaryWriter w)
        {
            w.Write(StillTime);
            w.Write(IsMeditating);
            w.Write(HasLastPosition);
            w.Write(LastPosition.X);
            w.Write(LastPosition.Y);
            w.Write(Harmony);
            w.Write(Destruction);
            w.Write(HarmonyStealthActive);
            w.Write(HarmonyStealthBreakRemaining);
            w.Write(RedBlinkReady);
            w.Write(harmonyCdrAppliedMask);
            w.Write((short)Math.Clamp(ShadowTargetId, -1, short.MaxValue));
            w.Write(HasShadowTargetPos);
            w.Write(ShadowLastTargetPos.X);
            w.Write(ShadowLastTargetPos.Y);
            w.Write(ShadowDurationRemaining);
            w.Write(ShadowCooldownRemaining);
            w.Write(hasShadowWaypoint);
            if (hasShadowWaypoint)
            {
                w.Write(shadowWaypoint.X);
                w.Write(shadowWaypoint.Y);
                w.Write(shadowWaypointGoal.X);
                w.Write(shadowWaypointGoal.Y);
                w.Write(shadowRepathTicks);
            }
        }

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            StillTime = r.ReadSingle();
            IsMeditating = r.ReadBoolean();
            HasLastPosition = r.ReadBoolean();
            float px = r.ReadSingle(), py = r.ReadSingle();
            Harmony = r.ReadSingle();
            Destruction = r.ReadSingle();
            HarmonyStealthActive = r.ReadBoolean();
            HarmonyStealthBreakRemaining = r.ReadSingle();
            RedBlinkReady = r.ReadBoolean();
            harmonyCdrAppliedMask = r.ReadUInt16();
            ShadowTargetId = r.ReadInt16();
            HasShadowTargetPos = r.ReadBoolean();
            float stx = r.ReadSingle(), sty = r.ReadSingle();
            ShadowDurationRemaining = r.ReadSingle();
            ShadowCooldownRemaining = r.ReadSingle();
            bool readHasWp = r.ReadBoolean();
            float wx = 0f, wy = 0f, gx = 0f, gy = 0f;
            byte readRepathTicks = 0;
            if (readHasWp)
            {
                wx = r.ReadSingle();
                wy = r.ReadSingle();
                gx = r.ReadSingle();
                gy = r.ReadSingle();
                readRepathTicks = r.ReadByte();
            }
            if (!(StillTime >= 0f && StillTime <= 60f) || !float.IsFinite(px) || !float.IsFinite(py)
                || !(Harmony >= 0f && Harmony <= 500f) || !(Destruction >= 0f && Destruction <= 500f)
                || !(HarmonyStealthBreakRemaining >= 0f && HarmonyStealthBreakRemaining <= 60f)
                || ShadowTargetId < -1 || (ShadowTargetId >= 0 && sim.GetUnit(ShadowTargetId) == null)
                || !float.IsFinite(stx) || !float.IsFinite(sty)
                || !(ShadowDurationRemaining >= 0f && ShadowDurationRemaining <= 60f)
                || !(ShadowCooldownRemaining >= 0f && ShadowCooldownRemaining <= 600f)
                || (readHasWp && (ShadowTargetId < 0 || !float.IsFinite(wx) || !float.IsFinite(wy)
                    || !float.IsFinite(gx) || !float.IsFinite(gy) || readRepathTicks > 4)))
                throw new InvalidDataException("Bad LiShuwenD state.");
            LastPosition = new Vector2(px, py);
            ShadowLastTargetPos = new Vector2(stx, sty);
            hasShadowWaypoint = readHasWp;
            shadowWaypoint = readHasWp ? new Vector2(wx, wy) : default;
            shadowWaypointGoal = readHasWp ? new Vector2(gx, gy) : default;
            shadowRepathTicks = readRepathTicks;
            InvalidateShadowVisibilityCache();
        }
    }
}
