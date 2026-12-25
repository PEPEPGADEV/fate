using System;
using System.Collections.Generic;
using System.IO;

namespace Fbt.Core
{
    public enum VespaShinPhase : byte
    {
        Charging = 0,
        ShinActive = 1,
        DualMang = 2,
    }

    /// <summary>
    /// Vespa D passive (vespa_d_passive): Tremor / Tremor Burst plus the Shin (心) and Mang (望)
    /// resource cycle (0..1500 charge from damage dealt and taken -> Shin + 1 Mang -> drain by
    /// hits (-50) and damage taken (1:1) -> Dual Mang -> 8s out of combat drops 2nd Mang and
    /// immediately restores full 1500 Shin + Shin effect).
    /// </summary>
    public sealed class VespaD : Ability, ISameTickStunGuardAbility, ITremorBurstListener, IUniqueResourceRefillAbility
    {
        public const string Name = "vespa_d_passive";

        public const float DefaultBleedDuration = 9f;
        public const int DefaultBleedMaxStacks = 20;
        public const float DefaultBleedAgiMultiplier = 0.081f;
        public const int DefaultBleedStackDecay = 2;
        public const float DefaultBleedTremorBurstRatio = 0.75f;

        public float TremorDuration { get; private set; }
        public int MaxTremorStacks { get; private set; }
        public float StunPerStack { get; private set; }
        public float ShinMax { get; private set; } = 1500f;
        public float ShinHitDrain { get; private set; } = 50f;
        public float ShinDamageReductionPercent { get; private set; } = 10f;
        public float ShinMoveSpeedBonus { get; private set; } = 50f;
        public int ShinShieldLevelBonus { get; private set; } = 1;
        public float MangAgilityPerStack { get; private set; } = 0f;
        public float DualMangOutOfCombatTime { get; private set; } = 8f;
        public float MangMasteryFirstAgi { get; private set; } = VespaTalents.MangMasteryFirstStackAgi;
        public float MangMasterySecondAgi { get; private set; } = VespaTalents.MangMasterySecondStackAgi;
        public float ShinMasteryDrBonus { get; private set; } = VespaTalents.ShinMasteryBonusDrPercent;
        public float ShinMasteryMsBonus { get; private set; } = VespaTalents.ShinMasteryBonusMoveSpeed;
        public float ShinBarrierMaxHpPercent { get; private set; } = VespaTalents.ProtectionOfHeartBarrierPercent;
        public float BleedDuration { get; private set; } = DefaultBleedDuration;
        public int BleedMaxStacks { get; private set; } = DefaultBleedMaxStacks;
        public float BleedAgiMultiplier { get; private set; } = DefaultBleedAgiMultiplier;
        public int BleedStackDecay { get; private set; } = DefaultBleedStackDecay;
        public float BleedTremorBurstRatio { get; private set; } = DefaultBleedTremorBurstRatio;
        public float WaspstingDamageAmpPerStack { get; private set; } = VespaTalents.WaspstingDamageAmpPerStack;
        public float WaspstingStatReductionPerStack { get; private set; } = VespaTalents.WaspstingStatReductionPerStack;
        public float WaspstingStatDebuffDuration { get; private set; } = VespaTalents.WaspstingStatDebuffDuration;
        public float HwandoShinLifestealPercent { get; private set; } = VespaTalents.HwandoShinLifestealPercent;

        public VespaShinPhase ShinPhase { get; private set; } = VespaShinPhase.Charging;
        public float ShinCharge { get; private set; }
        public int MangStacks { get; private set; }
        public float OutOfCombatTime { get; private set; }
        public bool ShinBarrierGranted { get; private set; }
        public long LastShinActivateTick { get; private set; } = -1;
        public long LastBurstTick { get; private set; } = -1;
        public int LastBurstTargetId { get; private set; } = -1;

        struct SplitBurstTrack
        {
            public int LastPartIndex;
            public int PartCount;
            public int AccumulatedStacks;
            public long LastTick;
        }

        // Authority-only accumulator across parts of a split Tremor Burst so Beesting Bleed and Waspsting Reverb
        // match a whole burst without losing stacks to per-part floor/max truncation.
        readonly Dictionary<int, SplitBurstTrack> splitBurstTracks = new Dictionary<int, SplitBurstTrack>();

        public VespaTDash HarpoonDash { get; internal set; }
        public VespaHwandoD HwandoActive { get; internal set; }

        public override bool IsPassive => true;
        internal override bool HasActiveForm => true;

        protected internal override Ability ActiveForm(Simulation sim, Unit caster)
        {
            if (HarpoonDash != null && VespaTalents.HasGungnirMastery(caster)
                && VespaT.Of(caster) is VespaT t && t.IsAnchoredOut)
                return HarpoonDash;
            if (HwandoActive != null && VespaTalents.HasHwando(caster))
                return HwandoActive;
            return this;
        }
        public float DualMangDecayRemaining => ShinPhase == VespaShinPhase.DualMang
            ? Math.Max(0f, DualMangOutOfCombatTime - OutOfCombatTime)
            : 0f;

        public override bool TryGetResourceBar(Unit caster, out ResourceBarState state)
        {
            var style = ShinPhase == VespaShinPhase.ShinActive
                ? ResourceBarStyle.ShinActive
                : ResourceBarStyle.Shin;
            state = new ResourceBarState(style, ShinCharge, 0f, ShinMax, stepTick: 300f);
            return true;
        }

        public static VespaD Of(Unit unit)
        {
            if (unit == null) return null;
            if (unit.Loadout == Loadouts.Vespa && unit.Abilities.Count > 5 && unit.Abilities[5] is VespaD d)
                return d;
            for (int i = 0; i < unit.Abilities.Count; i++)
                if (unit.Abilities[i] is VespaD found) return found;
            return null;
        }

        public static VespaD FromData()
        {
            var values = Kv1.Block(HeroData.Ability(Name), "AbilityValues");
            return new VespaD
            {
                TremorDuration = Kv1.Float(values, "tremor_duration", 9f),
                MaxTremorStacks = Math.Max(1, (int)Kv1.Float(values, "max_tremor_stacks", 10f)),
                StunPerStack = Kv1.Float(values, "stun_per_stack", 0.2f),
                ShinMax = Math.Max(1f, Kv1.Float(values, "shin_max", 1500f)),
                ShinHitDrain = Math.Max(0f, Kv1.Float(values, "shin_hit_drain", 50f)),
                ShinDamageReductionPercent = Math.Clamp(Kv1.Float(values, "shin_damage_reduction_pct", 10f), 0f, 90f),
                ShinMoveSpeedBonus = Math.Max(0f, Kv1.Float(values, "shin_move_speed_bonus", 50f)),
                ShinShieldLevelBonus = Math.Max(0, (int)Kv1.Float(values, "shin_shield_level_bonus", 1f)),
                MangAgilityPerStack = Math.Max(0f, Kv1.Float(values, "mang_agility_per_stack", 0f)),
                DualMangOutOfCombatTime = Math.Max(0.1f, Kv1.Float(values, "dual_mang_out_of_combat_time", 8f)),
                MangMasteryFirstAgi = Math.Max(0f, Kv1.Float(values, "mang_mastery_agility_1", VespaTalents.MangMasteryFirstStackAgi)),
                MangMasterySecondAgi = Math.Max(0f, Kv1.Float(values, "mang_mastery_agility_2", VespaTalents.MangMasterySecondStackAgi)),
                ShinMasteryDrBonus = Math.Clamp(Kv1.Float(values, "shin_mastery_damage_reduction_pct", VespaTalents.ShinMasteryBonusDrPercent), 0f, 90f),
                ShinMasteryMsBonus = Math.Max(0f, Kv1.Float(values, "shin_mastery_move_speed_bonus", VespaTalents.ShinMasteryBonusMoveSpeed)),
                ShinBarrierMaxHpPercent = Math.Clamp(Kv1.Float(values, "shin_barrier_max_hp_pct", VespaTalents.ProtectionOfHeartBarrierPercent), 0f, 100f),
                BleedDuration = Math.Max(0.1f, Kv1.Float(values, "bleed_duration", DefaultBleedDuration)),
                BleedMaxStacks = Math.Max(1, (int)Kv1.Float(values, "bleed_max_stacks", DefaultBleedMaxStacks)),
                BleedAgiMultiplier = Math.Max(0f, Kv1.Float(values, "bleed_agi_multiplier", DefaultBleedAgiMultiplier)),
                BleedStackDecay = Math.Max(1, (int)Kv1.Float(values, "bleed_stack_decay", DefaultBleedStackDecay)),
                BleedTremorBurstRatio = Math.Clamp(Kv1.Float(values, "bleed_tremor_burst_ratio", DefaultBleedTremorBurstRatio), 0f, 5f),
                WaspstingDamageAmpPerStack = Math.Clamp(Kv1.Float(values, "waspsting_damage_amp_per_stack", VespaTalents.WaspstingDamageAmpPerStack), 0f, 50f),
                WaspstingStatReductionPerStack = Math.Clamp(Kv1.Float(values, "waspsting_stat_reduction_per_stack", VespaTalents.WaspstingStatReductionPerStack), 0f, 50f),
                WaspstingStatDebuffDuration = Math.Max(0.1f, Kv1.Float(values, "waspsting_stat_debuff_duration", VespaTalents.WaspstingStatDebuffDuration)),
                HwandoShinLifestealPercent = Math.Clamp(Kv1.Float(values, "hwando_shin_lifesteal_pct", VespaTalents.HwandoShinLifestealPercent), 0f, 100f),
            };
        }

        internal static bool ShouldBlockSameTickStun(Simulation sim, Unit target) =>
            sim != null && target != null && !target.ArePassivesDisabled
            && VespaTalents.HasHwando(target) && Of(target) is VespaD d && d.LastShinActivateTick == sim.Tick;

        bool ISameTickStunGuardAbility.BlocksSameTickStun(Simulation sim, Unit target, Modifier stun) =>
            stun != null && stun.CanDispel(strong: false, buffs: false, debuffs: true) && ShouldBlockSameTickStun(sim, target);

        static void CleanseDispellableStuns(Simulation sim, Unit caster)
        {
            if (sim == null || !sim.IsAuthority || caster == null || !caster.IsAlive) return;
            for (int i = caster.modifiers.Count - 1; i >= 0; i--)
            {
                var m = caster.modifiers[i];
                if (!m.Stuns || !m.CanDispel(strong: false, buffs: false, debuffs: true)) continue;
                caster.modifiers.RemoveAt(i);
                m.OnDispelled(sim, caster);
            }
        }

        void EnterShinActive(Simulation sim, Unit caster)
        {
            ShinPhase = VespaShinPhase.ShinActive;
            ShinCharge = ShinMax;
            if (MangStacks < 1) MangStacks = 1;
            OutOfCombatTime = 0f;
            ShinBarrierGranted = false;
            LastShinActivateTick = sim?.Tick ?? -1;
            if (VespaTalents.HasHwando(caster))
                CleanseDispellableStuns(sim, caster);
        }

        void EnterDualMang()
        {
            ShinPhase = VespaShinPhase.DualMang;
            ShinCharge = 0f;
            MangStacks = 2;
            OutOfCombatTime = 0f;
            ShinBarrierGranted = false;
        }

        internal void SyncTalents(Simulation sim, Unit caster) => SyncShinAndMangModifiers(sim, caster);

        bool IUniqueResourceRefillAbility.RefillUniqueResource(Simulation sim, Unit owner, float fraction)
        {
            if (owner == null || !owner.IsAlive || !(fraction > 0f)) return false;
            if (sim != null && sim.IsAuthority)
            {
                float f = Math.Clamp(fraction, 0f, 1f);
                if (ShinPhase == VespaShinPhase.DualMang)
                {
                    OutOfCombatTime = Math.Min(DualMangOutOfCombatTime, OutOfCombatTime + DualMangOutOfCombatTime * f);
                    if (OutOfCombatTime >= DualMangOutOfCombatTime - 1e-4f)
                    {
                        MangStacks = 1;
                        EnterShinActive(sim, owner);
                    }
                }
                else if (ShinPhase == VespaShinPhase.ShinActive)
                {
                    ShinCharge = Math.Min(ShinMax, ShinCharge + ShinMax * f);
                }
                else
                {
                    ShinCharge = Math.Min(ShinMax, ShinCharge + ShinMax * f);
                    if (ShinCharge >= ShinMax - 1e-4f)
                        EnterShinActive(sim, owner);
                }
                SyncShinAndMangModifiers(sim, owner);
            }
            return true;
        }

        void SyncShinAndMangModifiers(Simulation sim, Unit caster)
        {
            if (!sim.IsAuthority || caster == null) return;
            bool wantShin = caster.IsAlive && ShinPhase == VespaShinPhase.ShinActive;
            var shin = ShinModifier.Of(caster);
            if (!wantShin)
            {
                if (shin != null) caster.modifiers.Remove(shin);
                ShinBarrierGranted = false;
            }
            else
            {
                float effDr = Math.Clamp(ShinDamageReductionPercent + (VespaTalents.HasShinMastery(caster) ? ShinMasteryDrBonus : 0f), 0f, 90f);
                float effMs = ShinMoveSpeedBonus + (VespaTalents.HasShinMastery(caster) ? ShinMasteryMsBonus : 0f);
                int effShieldBonus = VespaTalents.HasHwando(caster) ? ShinShieldLevelBonus : 0;
                bool hasBarrierTalent = VespaTalents.HasProtectionOfHeart(caster);
                if (shin != null)
                {
                    shin.DamageReductionPercent = effDr;
                    shin.MoveSpeedFlatBonus = effMs;
                    shin.ShieldLevelBonus = effShieldBonus;
                    if (hasBarrierTalent && !ShinBarrierGranted)
                    {
                        float barrier = Math.Max(0f, caster.MaxHealth * (ShinBarrierMaxHpPercent / 100f));
                        shin.Barrier = barrier;
                        shin.BarrierMax = barrier;
                        ShinBarrierGranted = true;
                    }
                    else if (!hasBarrierTalent && (shin.Barrier > 0f || shin.BarrierMax > 0f))
                    {
                        shin.Barrier = 0f;
                        shin.BarrierMax = 0f;
                    }
                }
                else
                {
                    float barrier = hasBarrierTalent ? Math.Max(0f, caster.MaxHealth * (ShinBarrierMaxHpPercent / 100f)) : 0f;
                    if (hasBarrierTalent) ShinBarrierGranted = true;
                    caster.modifiers.Add(new ShinModifier
                    {
                        Parent = caster,
                        Caster = caster,
                        Remaining = 1f,
                        DamageReductionPercent = effDr,
                        MoveSpeedFlatBonus = effMs,
                        ShieldLevelBonus = effShieldBonus,
                        Barrier = barrier,
                        BarrierMax = barrier,
                    });
                }
            }

            int wantMang = caster.IsAlive ? Math.Clamp(MangStacks, 0, 2) : 0;
            var mang = MangModifier.Of(caster);
            if (wantMang <= 0)
            {
                if (mang != null) caster.modifiers.Remove(mang);
            }
            else
            {
                float agiBonus = VespaTalents.HasMangMastery(caster)
                    ? (wantMang >= 2 ? MangMasterySecondAgi : MangMasteryFirstAgi)
                    : wantMang * MangAgilityPerStack;
                if (mang != null)
                {
                    mang.Stacks = wantMang;
                    mang.AgilityBonusAmount = agiBonus;
                }
                else
                {
                    caster.modifiers.Add(new MangModifier
                    {
                        Parent = caster,
                        Caster = caster,
                        Remaining = 1f,
                        Stacks = wantMang,
                        AgilityBonusAmount = agiBonus,
                    });
                }
            }
        }

        void ClearShinAndMang(Simulation sim, Unit caster)
        {
            ShinPhase = VespaShinPhase.Charging;
            ShinCharge = 0f;
            MangStacks = 0;
            OutOfCombatTime = 0f;
            ShinBarrierGranted = false;
            LastShinActivateTick = -1;
            SyncShinAndMangModifiers(sim, caster);
        }

        static bool CanHitTremorTarget(Simulation sim, Unit caster, Unit target, bool isDirect, bool allowFriendly)
        {
            if (!allowFriendly) return sim.CanHitEnemy(caster, target, isDirect);
            return caster != null && target != null && target != caster
                && !target.IsComboProtected && !target.IsProtected
                && sim.CanAffect(caster, target, isDirect);
        }

        /// <summary>Vespa's Tremor: shared <see cref="StatusEffects.AddTremor"/> with D's KV numbers; Beesting adds Hemorrhage + Bleed, Waspsting adds Reverb.</summary>
        internal static void ApplyTremor(Simulation sim, Unit caster, Unit target, int stacks, bool allowFriendly = false)
        {
            if (!sim.IsAuthority || stacks <= 0 || caster == null || caster.ArePassivesDisabled) return;

            var passive = Of(caster);
            var p = passive != null
                ? new TremorParams(passive.MaxTremorStacks, passive.TremorDuration, passive.StunPerStack)
                : new TremorParams(10, 9f, 0.2f);

            bool hasBeesting = VespaTalents.HasBeesting(caster);
            bool hasWaspsting = VespaTalents.HasWaspsting(caster);
            var addedFlavors = (hasBeesting ? TremorFlavor.Hemorrhage : TremorFlavor.None)
                | (hasWaspsting ? TremorFlavor.Reverb : TremorFlavor.None);
            float reverbAmp = hasWaspsting ? (passive?.WaspstingDamageAmpPerStack ?? VespaTalents.WaspstingDamageAmpPerStack) : 0f;

            if (!StatusEffects.AddTremor(sim, caster, target, stacks, p, addedFlavors, reverbAmp, allowFriendly, isDirect: true))
                return;
            if (hasBeesting)
                ApplyBleed(sim, caster, target, stacks, allowFriendly);
        }

        internal static void ApplyBleed(Simulation sim, Unit caster, Unit target, int stacks, bool allowFriendly = false)
        {
            if (!sim.IsAuthority || stacks <= 0 || caster == null || caster.ArePassivesDisabled
                || !CanHitTremorTarget(sim, caster, target, isDirect: true, allowFriendly))
                return;
            if (sim.IsCounterBlocked(caster, target)) return;
            if (!sim.TryClaimSharedPairDebuff(target, caster, Simulation.SharedDebuffTagBleed, out var host)) return;

            var passive = Of(caster);
            float duration = passive != null ? passive.BleedDuration : DefaultBleedDuration;
            int maxStacks = passive != null ? passive.BleedMaxStacks : DefaultBleedMaxStacks;
            float agiMult = passive != null ? passive.BleedAgiMultiplier : DefaultBleedAgiMultiplier;
            int stackDecay = passive != null ? passive.BleedStackDecay : DefaultBleedStackDecay;

            var existing = VespaBleedModifier.Of(host);
            if (existing != null)
            {
                existing.Caster = caster;
                existing.MaxStacks = Math.Max(existing.MaxStacks, maxStacks);
                existing.Stacks = Math.Min(existing.MaxStacks, existing.Stacks + stacks);
                existing.TotalDuration = duration;
                existing.Remaining = Math.Max(existing.Remaining, duration);
                existing.AgiMultiplier = agiMult;
                existing.StackDecay = stackDecay;
                existing.ScaleWithStrength = false;
                return;
            }

            host.modifiers.Add(new VespaBleedModifier
            {
                Parent = host,
                Caster = caster,
                Remaining = duration,
                Stacks = Math.Min(maxStacks, stacks),
                MaxStacks = maxStacks,
                TotalDuration = duration,
                AgiMultiplier = agiMult,
                StackDecay = stackDecay,
            });
        }

        TremorFlavor ITremorBurstListener.ContributeTremorBurstFlavors(Unit owner) =>
            owner == null || owner.ArePassivesDisabled
                ? TremorFlavor.None
                : (VespaTalents.HasBeesting(owner) ? TremorFlavor.Hemorrhage : TremorFlavor.None)
                  | (VespaTalents.HasWaspsting(owner) ? TremorFlavor.Reverb : TremorFlavor.None);

        void ITremorBurstListener.OnTremorBurst(Simulation sim, Unit owner, Unit burster, Unit target, int stacks,
            ref TremorFlavor remainingFlavors, bool allowFriendly, bool forceScorch, TremorBurstPart part)
        {
            if (owner == null || owner.ArePassivesDisabled || !target.IsAlive) return;
            bool wantsHemorrhage = (remainingFlavors & TremorFlavor.Hemorrhage) != 0 && VespaTalents.HasBeesting(owner);
            bool wantsReverb = (remainingFlavors & TremorFlavor.Reverb) != 0 && VespaTalents.HasWaspsting(owner);
            if (!wantsHemorrhage && !wantsReverb) return;

            var debuffHost = sim.HealthPoolUnit(target);
            int hostId = debuffHost?.Id ?? target.Id;
            int safeStacks = Math.Max(0, stacks);
            int prevAccum = 0;
            int accum = safeStacks;

            if (part.Count <= 1)
            {
                splitBurstTracks.Remove(hostId);
            }
            else
            {
                if (part.Index > 0 && splitBurstTracks.TryGetValue(hostId, out var prev)
                    && prev.PartCount == part.Count
                    && part.Index > prev.LastPartIndex
                    && sim.Tick - prev.LastTick <= 10 * Simulation.TickRate)
                {
                    prevAccum = prev.AccumulatedStacks;
                }
                accum = prevAccum + safeStacks;
                if (part.IsFinal)
                    splitBurstTracks.Remove(hostId);
                else
                    splitBurstTracks[hostId] = new SplitBurstTrack
                    {
                        LastPartIndex = part.Index,
                        PartCount = part.Count,
                        AccumulatedStacks = accum,
                        LastTick = sim.Tick,
                    };
            }

            if (safeStacks <= 0) return;

            if (wantsHemorrhage)
            {
                remainingFlavors &= ~TremorFlavor.Hemorrhage;
                float ratio = BleedTremorBurstRatio;
                int bonusBleed = (int)MathF.Floor(accum * ratio + 1e-4f) - (int)MathF.Floor(prevAccum * ratio + 1e-4f);
                if (bonusBleed > 0)
                    ApplyBleed(sim, owner, target, bonusBleed, allowFriendly);
            }
            if (wantsReverb)
            {
                remainingFlavors &= ~TremorFlavor.Reverb;
                float statPerStack = WaspstingStatReductionPerStack;
                float debuffDur = WaspstingStatDebuffDuration;
                int reverbStacks = Math.Min(MaxTremorStacks, accum);
                if (statPerStack > 0f && debuffDur > 0f && debuffHost != null && debuffHost.IsAlive && reverbStacks > 0)
                {
                    var existing = debuffHost.FindModifier<TremorReverbDebuffModifier>();
                    if (existing != null)
                    {
                        existing.Caster = owner;
                        existing.Stacks = Math.Max(existing.Stacks, reverbStacks);
                        existing.StatReductionPerStack = Math.Max(existing.StatReductionPerStack, statPerStack);
                        existing.TotalDuration = Math.Max(existing.TotalDuration, debuffDur);
                        existing.Remaining = Math.Max(existing.Remaining, debuffDur);
                    }
                    else
                    {
                        debuffHost.modifiers.Add(new TremorReverbDebuffModifier
                        {
                            Parent = debuffHost,
                            Caster = owner,
                            Remaining = debuffDur,
                            Stacks = reverbStacks,
                            StatReductionPerStack = statPerStack,
                            TotalDuration = debuffDur,
                        });
                    }
                }
            }
        }

        internal static float TriggerTremorBurst(Simulation sim, Unit caster, Unit target, bool allowFriendly = false)
        {
            if (!sim.IsAuthority || !CanHitTremorTarget(sim, caster, target, isDirect: false, allowFriendly)) return 0f;
            var tremor = TremorModifier.Of(sim.HealthPoolUnit(target));
            if (tremor == null || tremor.Stacks <= 0) return 0f;

            float stun = sim.DetonateTremorBurst(caster, target, allowFriendly, forceScorch: false, maxStunDuration: 0f, out _);
            var passive = Of(caster);
            if (passive != null)
            {
                passive.LastBurstTick = sim.Tick;
                passive.LastBurstTargetId = target.Id;
            }
            return stun;
        }

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target) { }

        internal override void OnOwnerDealtDamage(Simulation sim, Unit owner, Unit target, float damage)
        {
            if (!sim.IsAuthority || owner == null || !owner.IsAlive || damage <= 0f) return;
            OutOfCombatTime = 0f;
            if (owner.ArePassivesDisabled) return;
            bool wasShinActive = ShinPhase == VespaShinPhase.ShinActive;
            if (wasShinActive && VespaTalents.HasHwando(owner) && HwandoShinLifestealPercent > 0f)
                sim.Heal(owner, damage * (HwandoShinLifestealPercent / 100f));
            if (ShinPhase == VespaShinPhase.Charging)
            {
                ShinCharge = Math.Min(ShinMax, ShinCharge + damage * owner.ResourceGainMultiplier);
                if (ShinCharge >= ShinMax - 1e-4f) EnterShinActive(sim, owner);
            }
            else if (wasShinActive)
            {
                ShinCharge = Math.Max(0f, ShinCharge - ShinHitDrain);
                if (ShinCharge <= 1e-4f) EnterDualMang();
            }
            SyncShinAndMangModifiers(sim, owner);
        }

        internal void AddShinChargeFromBlockedDamage(Simulation sim, Unit owner, float damage)
        {
            if (!sim.IsAuthority || owner == null || !owner.IsAlive || !(damage > 0f) || owner.ArePassivesDisabled) return;
            OutOfCombatTime = 0f;
            if (ShinPhase == VespaShinPhase.Charging)
            {
                ShinCharge = Math.Min(ShinMax, ShinCharge + damage * owner.ResourceGainMultiplier);
                if (ShinCharge >= ShinMax - 1e-4f) EnterShinActive(sim, owner);
                SyncShinAndMangModifiers(sim, owner);
            }
        }

        internal override void OnOwnerTookDamage(Simulation sim, Unit owner, Unit source, float damage)
        {
            if (!sim.IsAuthority || owner == null || !owner.IsAlive || damage <= 0f) return;
            OutOfCombatTime = 0f;
            if (owner.ArePassivesDisabled) return;
            if (ShinPhase == VespaShinPhase.Charging)
            {
                ShinCharge = Math.Min(ShinMax, ShinCharge + damage * owner.ResourceGainMultiplier);
                if (ShinCharge >= ShinMax - 1e-4f) EnterShinActive(sim, owner);
            }
            else if (ShinPhase == VespaShinPhase.ShinActive)
            {
                ShinCharge = Math.Max(0f, ShinCharge - damage);
                if (ShinCharge <= 1e-4f) EnterDualMang();
            }
            SyncShinAndMangModifiers(sim, owner);
        }

        internal override void StepAbility(Simulation sim, Unit caster, float dt, float cdDt)
        {
            if (!sim.IsAuthority || caster == null || !caster.IsAlive) return;
            if (ShinPhase == VespaShinPhase.DualMang)
            {
                OutOfCombatTime = Math.Min(DualMangOutOfCombatTime, OutOfCombatTime + dt);
                if (!caster.ArePassivesDisabled && OutOfCombatTime >= DualMangOutOfCombatTime - 1e-4f)
                {
                    MangStacks = 1;
                    EnterShinActive(sim, caster);
                }
            }
            SyncShinAndMangModifiers(sim, caster);
        }

        internal override void OnOwnerKilled(Simulation sim, Unit caster) => ClearShinAndMang(sim, caster);

        internal override void OnRoundReset(Simulation sim, Unit caster)
        {
            ClearShinAndMang(sim, caster);
            ResetSnapshotState();
        }

        internal override bool HasSnapshotState =>
            ShinPhase != VespaShinPhase.Charging || ShinCharge > 0f || MangStacks > 0 || OutOfCombatTime > 0f
            || ShinBarrierGranted || LastShinActivateTick >= 0
            || LastBurstTick >= 0 || LastBurstTargetId >= 0;

        internal override void WriteState(BinaryWriter w)
        {
            w.Write((byte)ShinPhase);
            w.Write(ShinCharge);
            w.Write(MangStacks);
            w.Write(OutOfCombatTime);
            w.Write(ShinBarrierGranted);
            w.Write(LastShinActivateTick);
            w.Write(LastBurstTick);
            w.Write(LastBurstTargetId);
        }

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            byte phaseByte = r.ReadByte();
            ShinCharge = r.ReadSingle();
            MangStacks = r.ReadInt32();
            OutOfCombatTime = r.ReadSingle();
            ShinBarrierGranted = r.ReadBoolean();
            LastShinActivateTick = r.ReadInt64();
            LastBurstTick = r.ReadInt64();
            LastBurstTargetId = r.ReadInt32();
            if (phaseByte > (byte)VespaShinPhase.DualMang
                || !(ShinCharge >= 0f && ShinCharge <= ShinMax + 1f)
                || MangStacks < 0 || MangStacks > 2
                || !(OutOfCombatTime >= 0f && OutOfCombatTime <= 60f)
                || LastShinActivateTick < -1 || LastShinActivateTick > sim.Tick
                || LastBurstTick < -1 || LastBurstTick > sim.Tick
                || LastBurstTargetId < -1
                || (LastBurstTargetId >= 0 && sim.GetUnit(LastBurstTargetId) == null))
                throw new InvalidDataException("Bad VespaD state.");
            ShinPhase = (VespaShinPhase)phaseByte;
        }

        internal override void ResetSnapshotState()
        {
            ShinPhase = VespaShinPhase.Charging;
            ShinCharge = 0f;
            MangStacks = 0;
            OutOfCombatTime = 0f;
            ShinBarrierGranted = false;
            LastShinActivateTick = -1;
            LastBurstTick = -1;
            LastBurstTargetId = -1;
            splitBurstTracks.Clear();
        }
    }

}
