using System;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    /// <summary>
    /// Lei Heng D (lei_heng_d — Tiantui Star's Blade &amp; Tigermark Rounds):
    /// - Active (committed 1.1 s Reload cast): refills all chambers (6 base, 8 with Thumb Munitions) with Gold
    ///   Tigermark Rounds, or Crimson Savage Tigermark Rounds when Shin (心) / F Overdrive is active (or reloading from 0 with Savage Ignition).
    ///   Interrupting or cancelling before completion aborts without partial refill.
    /// - Passive Inner Strength [底力] (0..100): builds from skill hits, spent rounds, and damage taken/blocked;
    ///   reaching 100 ignites Shin (心) (+DR, +MS, flowing aura) until Inner Strength drains back to 0.
    /// - Passive Chachihu Momentum: grants up to +20% skill damage from bonus move speed above base, instantly
    ///   suppressed (0%, or 50% with Unbreakable Tiantui) while slowed or immobilized.
    /// - Tremor - Scorch: spending a Savage round on a Tremor Burst detonates (Burn + Tremor) stacks as bonus magical damage.
    /// </summary>
    public sealed class LeiHengD : Ability
    {
        public const string Name = "lei_heng_d";

        [ThreadStatic]
        internal static bool ApplyingBurnDot;

        public int BaseMaxAmmo { get; private set; } = 6;
        public int TalentBonusAmmo { get; private set; } = 2;
        public float InnerStrengthMax { get; private set; } = 100f;
        public float InnerStrengthPerHit { get; private set; } = 14f;
        public float InnerStrengthPerAmmo { get; private set; } = 8f;
        public float InnerStrengthPer100Taken { get; private set; } = 7.5f;
        public float ShinDrainPerSecond { get; private set; } = 9f;
        public float ShinDamageReduction { get; private set; } = 10f;
        public float ShinMoveSpeedBonus { get; private set; } = 45f;
        public float ChachihuBaseMoveSpeed { get; private set; } = 315f;
        public float ChachihuPctPer10Ms { get; private set; } = 2f;
        public float ChachihuMaxDamagePct { get; private set; } = 20f;
        public float BurnDpsPerStack { get; private set; } = 14f;
        public int BurnMaxStacks { get; private set; } = 12;
        public float BurnDuration { get; private set; } = 5f;
        public float TremorDuration { get; private set; } = 8f;
        public int TremorMaxStacks { get; private set; } = 10;
        public float TremorStunPerStack { get; private set; } = 0.15f;
        public float ScorchDamagePerStack { get; private set; } = 18f;
        public float UnbreakableChipRatio { get; private set; } = 0.35f;

        public int Ammo { get; internal set; } = 6;
        public LeiHengAmmoKind LoadedKind { get; internal set; } = LeiHengAmmoKind.Tigermark;
        public float InnerStrength { get; internal set; }
        public bool ShinActive { get; internal set; }
        public long LastBurstTick { get; internal set; } = -1;
        public int LastBurstTargetId { get; internal set; } = -1;
        public bool LastBurstWasScorch { get; internal set; }

        public override DamageKind DamageKind => DamageKind.Magical;
        protected override float MinCastTime => Math.Max(0.1f, CastTime - LeiHengTalents.QuickloadCastReduction);

        public static LeiHengD Of(Unit unit)
        {
            if (unit == null) return null;
            if (unit.Loadout == Loadouts.LeiHeng && unit.Abilities.Count > 4 && unit.Abilities[4] is LeiHengD d)
                return d;
            for (int i = 0; i < unit.Abilities.Count; i++)
                if (unit.Abilities[i] is LeiHengD found) return found;
            return null;
        }

        public static LeiHengD FromData()
        {
            var kv = HeroData.Ability(Name);
            var v = Kv1.Block(kv, "AbilityValues");
            int baseMax = Math.Clamp((int)Kv1.Float(v, "max_ammo", 6f), 1, 16);
            return new LeiHengD
            {
                CastTime = Kv1.Float(v, "custom_cast_time", 1.1f),
                Cooldown = Kv1.Float(v, "custom_cooldown", 4.0f),
                BaseMaxAmmo = baseMax,
                Ammo = baseMax,
                LoadedKind = LeiHengAmmoKind.Tigermark,
                TalentBonusAmmo = Math.Clamp((int)Kv1.Float(v, "talent_bonus_ammo", 2f), 0, 8),
                InnerStrengthMax = Kv1.Float(v, "inner_strength_max", 100f),
                InnerStrengthPerHit = Kv1.Float(v, "inner_strength_per_hit", 14f),
                InnerStrengthPerAmmo = Kv1.Float(v, "inner_strength_per_ammo", 8f),
                InnerStrengthPer100Taken = Kv1.Float(v, "inner_strength_per_100_taken", 7.5f),
                ShinDrainPerSecond = Kv1.Float(v, "shin_drain_per_second", 9f),
                ShinDamageReduction = Kv1.Float(v, "shin_damage_reduction", 10f),
                ShinMoveSpeedBonus = Kv1.Float(v, "shin_move_speed_bonus", 45f),
                ChachihuBaseMoveSpeed = Kv1.Float(v, "chachihu_base_ms", 315f),
                ChachihuPctPer10Ms = Kv1.Float(v, "chachihu_damage_pct_per_10_ms", 2f),
                ChachihuMaxDamagePct = Kv1.Float(v, "chachihu_max_damage_pct", 20f),
                BurnDpsPerStack = Kv1.Float(v, "burn_dps_per_stack", 14f),
                BurnMaxStacks = Math.Clamp((int)Kv1.Float(v, "burn_max_stacks", 12f), 1, 50),
                BurnDuration = Kv1.Float(v, "burn_duration", 5f),
                TremorDuration = Kv1.Float(v, "tremor_duration", 8f),
                TremorMaxStacks = Math.Clamp((int)Kv1.Float(v, "tremor_max_stacks", 10f), 1, 50),
                TremorStunPerStack = Kv1.Float(v, "tremor_stun_per_stack", 0.15f),
                ScorchDamagePerStack = Kv1.Float(v, "scorch_damage_per_combined_stack", 18f),
                UnbreakableChipRatio = Kv1.Float(v, "unbreakable_chip_ratio", 0.35f),
            };
        }

        public int EffectiveMaxAmmo(Unit caster) =>
            BaseMaxAmmo + (LeiHengTalents.HasThumbMunitions(caster) ? TalentBonusAmmo : 0);

        public override float CastTimeFor(Unit caster) =>
            Math.Max(0.1f, CastTime - (LeiHengTalents.HasQuickload(caster) ? LeiHengTalents.QuickloadCastReduction : 0f));

        public override float EffectiveCooldown(Unit caster) =>
            Math.Max(0.5f, Cooldown - (LeiHengTalents.HasQuickload(caster) ? LeiHengTalents.QuickloadCooldownReduction : 0f));

        public override (int current, int max) SlotCounter(Unit caster) => (Ammo, EffectiveMaxAmmo(caster));

        public override bool TryGetResourceBar(Unit caster, out ResourceBarState state)
        {
            var style = ShinActive ? ResourceBarStyle.ShinActive : ResourceBarStyle.Shin;
            state = new ResourceBarState(style, InnerStrength, 0f, InnerStrengthMax, stepTick: 25f);
            return true;
        }

        protected internal override bool CanCast(Simulation sim, Unit caster)
        {
            int max = EffectiveMaxAmmo(caster);
            bool wantsSavage = ShouldLoadSavage(caster, Ammo == 0);
            if (Ammo < max) return true;
            return wantsSavage && LoadedKind != LeiHengAmmoKind.Savage;
        }

        bool ShouldLoadSavage(Unit caster, bool wasEmpty) =>
            ShinActive
            || LeiHengOverdriveModifier.Of(caster) != null
            || (wasEmpty && LeiHengTalents.HasSavageIgnition(caster));

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            bool wasEmpty = Ammo <= 0;
            var kind = ShouldLoadSavage(caster, wasEmpty) ? LeiHengAmmoKind.Savage : LeiHengAmmoKind.Tigermark;
            LoadFullCylinder(caster, kind);
        }

        public void LoadFullCylinder(Unit caster, LeiHengAmmoKind kind)
        {
            Ammo = EffectiveMaxAmmo(caster);
            LoadedKind = kind == LeiHengAmmoKind.None ? LeiHengAmmoKind.Tigermark : kind;
        }

        public void RefundAmmo(Unit caster, int count, bool upgradeToSavage = false)
        {
            if (count <= 0) return;
            int max = EffectiveMaxAmmo(caster);
            Ammo = Math.Min(max, Ammo + count);
            if (upgradeToSavage || LoadedKind == LeiHengAmmoKind.None)
                LoadedKind = upgradeToSavage ? LeiHengAmmoKind.Savage : LeiHengAmmoKind.Tigermark;
        }

        public LeiHengAmmoKind ConsumeOneRound(Simulation sim, Unit caster)
        {
            if (Ammo <= 0) return LeiHengAmmoKind.None;
            var spent = LoadedKind == LeiHengAmmoKind.None ? LeiHengAmmoKind.Tigermark : LoadedKind;
            Ammo--;
            if (Ammo <= 0)
            {
                Ammo = 0;
                LoadedKind = LeiHengAmmoKind.None;
            }
            if (!ShinActive)
                GainInnerStrength(sim, caster, InnerStrengthPerAmmo);
            return spent;
        }

        /// <summary>Base hybrid attack power ((STR + AGI) * 0.5) boosted by Chachihu speed momentum unless slowed.</summary>
        public static float AttackPower(Unit caster)
        {
            if (caster == null) return 60f;
            float basePower = Math.Max(1f, (caster.Strength + caster.Agility) * 0.5f);
            float mult = ChachihuDamageMultiplier(caster);
            return basePower * mult;
        }

        public static bool IsSlowedForChachihu(Unit caster)
        {
            if (caster == null) return false;
            if (caster.IsStunned) return true;
            for (int i = 0; i < caster.modifiers.Count; i++)
            {
                if (caster.modifiers[i].MoveSpeedPercent < -0.01f)
                    return true;
            }
            return caster.CurrentMoveSpeed < (Of(caster)?.ChachihuBaseMoveSpeed ?? 315f) - 0.5f;
        }

        public static float ChachihuDamageMultiplier(Unit caster)
        {
            var d = Of(caster);
            if (d == null || caster == null || caster.ArePassivesDisabled) return 1f;
            bool slowed = IsSlowedForChachihu(caster);
            if (slowed && !LeiHengTalents.HasUnbreakableTiantui(caster))
                return 1f;
            float excessMs = Math.Max(0f, caster.CurrentMoveSpeed - d.ChachihuBaseMoveSpeed);
            if (excessMs <= 0.1f) return 1f;
            float bonusPct = Math.Min(d.ChachihuMaxDamagePct, (excessMs / 10f) * d.ChachihuPctPer10Ms);
            if (slowed) bonusPct *= 0.5f;
            return 1f + bonusPct * 0.01f;
        }

        public static bool CanTriggerUnbreakableChip(Unit caster, Unit defender, LeiHengAmmoKind spentAmmo)
        {
            if (spentAmmo == LeiHengAmmoKind.None || caster == null || defender == null) return false;
            if (!defender.IsAlive || defender.IsProtected || defender.IsComboProtected) return false;
            return LeiHengPreyModifier.HasFrom(defender, caster)
                || LeiHengOverdriveModifier.Of(caster) != null
                || LeiHengTalents.HasUnbreakableTiantui(caster);
        }

        public static void TryDealUnbreakableChip(Simulation sim, Unit caster, Unit defender, float rawFullDamage, LeiHengAmmoKind spentAmmo)
        {
            if (sim == null || !sim.IsAuthority || !(rawFullDamage > 0f)) return;
            if (!CanTriggerUnbreakableChip(caster, defender, spentAmmo)) return;
            var d = Of(caster);
            float ratio = LeiHengTalents.HasUnbreakableTiantui(caster)
                ? LeiHengTalents.UnbreakableCapstoneChipRatio
                : (d?.UnbreakableChipRatio ?? 0.35f);
            int burnStacks = LeiHengTalents.HasUnbreakableTiantui(caster)
                ? LeiHengTalents.UnbreakableCapstoneBurnStacks
                : (spentAmmo == LeiHengAmmoKind.Savage ? 2 : 1);
            sim.ApplyMagicalDamage(caster, defender, rawFullDamage * ratio, isDirect: true);
            d?.ApplyBurn(sim, caster, defender, burnStacks);
        }

        public void ApplyBurn(Simulation sim, Unit caster, Unit target, int stacks)
        {
            if (!sim.IsAuthority || stacks <= 0 || !sim.CanHitEnemy(caster, target)) return;
            int max = BurnMaxStacks + (LeiHengTalents.HasWhiteHeat(caster) ? LeiHengTalents.WhiteHeatBonusMaxStacks : 0);
            float dps = BurnDpsPerStack + (LeiHengTalents.HasWhiteHeat(caster) ? LeiHengTalents.WhiteHeatBonusDps : 0f);
            var existing = LeiHengBurnModifier.Of(target);
            if (existing == null)
            {
                existing = new LeiHengBurnModifier
                {
                    Parent = target,
                    Caster = caster,
                    Stacks = Math.Min(max, stacks),
                    MaxStacks = max,
                    DpsPerStack = dps,
                    TotalDuration = BurnDuration,
                    Remaining = BurnDuration,
                };
                target.modifiers.Add(existing);
            }
            else
            {
                existing.Caster = caster;
                existing.MaxStacks = Math.Max(existing.MaxStacks, max);
                existing.DpsPerStack = Math.Max(existing.DpsPerStack, dps);
                existing.Stacks = Math.Min(existing.MaxStacks, existing.Stacks + stacks);
                existing.TotalDuration = BurnDuration;
                existing.Remaining = Math.Max(existing.Remaining, BurnDuration);
            }
        }

        public void AddTremor(Simulation sim, Unit caster, Unit target, int stacks)
        {
            if (!sim.IsAuthority || stacks <= 0 || !sim.CanHitEnemy(caster, target)) return;
            var existing = TremorModifier.Of(target);
            if (existing == null)
            {
                existing = new TremorModifier
                {
                    Parent = target,
                    Caster = caster,
                    Stacks = Math.Min(TremorMaxStacks, stacks),
                    MaxStacks = TremorMaxStacks,
                    TotalDuration = TremorDuration,
                    StunPerStack = TremorStunPerStack,
                    Remaining = TremorDuration,
                };
                target.modifiers.Add(existing);
            }
            else
            {
                existing.Caster = caster;
                existing.Stacks = Math.Min(existing.MaxStacks, existing.Stacks + stacks);
                existing.Remaining = Math.Max(existing.Remaining, TremorDuration);
            }
        }

        /// <summary>Detonates Tremor into a stack-scaled stun; if triggered with a Savage round, also triggers Tremor - Scorch!</summary>
        public void TriggerTremorBurst(Simulation sim, Unit caster, Unit target, bool isScorch)
        {
            if (!sim.IsAuthority || !sim.CanHitEnemy(caster, target)) return;
            var tremor = TremorModifier.Of(target);
            var burn = LeiHengBurnModifier.Of(target);
            int tremorStacks = tremor?.Stacks ?? 0;
            int burnStacks = burn?.Stacks ?? 0;
            if (tremorStacks <= 0 && (!isScorch || burnStacks <= 0)) return;

            if (tremorStacks > 0)
            {
                float stunDur = Math.Clamp(tremorStacks * TremorStunPerStack, 0.15f, 1.8f);
                target.modifiers.Remove(tremor);
                sim.ApplyModifier<StunModifier>(target, caster, stunDur);
            }

            if (isScorch)
            {
                int combined = tremorStacks + burnStacks;
                if (combined > 0)
                {
                    float perStack = ScorchDamagePerStack
                        + (LeiHengTalents.HasScorchedSteel(caster) ? LeiHengTalents.ScorchedSteelBonusPerStack : 0f);
                    sim.ApplyMagicalDamage(caster, target, combined * perStack, isDirect: true);
                    if (burn != null)
                        burn.Stacks = Math.Max(1, (burn.Stacks + 1) / 2);
                }
            }

            LastBurstTick = sim.Tick;
            LastBurstTargetId = target.Id;
            LastBurstWasScorch = isScorch;
        }

        public void GainInnerStrength(Simulation sim, Unit caster, float rawAmount)
        {
            if (!sim.IsAuthority || caster == null || !caster.IsAlive || caster.ArePassivesDisabled || !(rawAmount > 0f)) return;
            if (ShinActive) return;
            float mult = 1f;
            if (LeiHengTalents.HasInnerGrit(caster)) mult *= LeiHengTalents.InnerGritGainMultiplier;
            if (caster.HasItem(ItemId.LeiHengRelic)) mult *= ItemCatalog.LeiHengRelicInnerStrengthMult;
            if (IlyasvielBlessingModifier.Of(caster) is IlyasvielBlessingModifier bless && bless.GainPct > 0f)
                mult *= 1f + bless.GainPct * 0.01f;

            InnerStrength = Math.Min(InnerStrengthMax, InnerStrength + rawAmount * mult);
            if (InnerStrength >= InnerStrengthMax - 1e-4f)
            {
                InnerStrength = InnerStrengthMax;
                ActivateShin(sim, caster);
            }
        }

        void ActivateShin(Simulation sim, Unit caster)
        {
            ShinActive = true;
            SyncShinModifier(sim, caster);
        }

        void SyncShinModifier(Simulation sim, Unit caster)
        {
            if (!sim.IsAuthority || caster == null) return;
            var existing = ShinModifier.Of(caster);
            if (!ShinActive || !caster.IsAlive)
            {
                if (existing != null) caster.modifiers.Remove(existing);
                return;
            }
            float dr = ShinDamageReduction + (LeiHengTalents.HasShinTempering(caster) ? LeiHengTalents.ShinTemperingBonusDr : 0f);
            float ms = ShinMoveSpeedBonus + (LeiHengTalents.HasShinTempering(caster) ? LeiHengTalents.ShinTemperingBonusMs : 0f);
            if (existing == null)
            {
                existing = new ShinModifier
                {
                    Parent = caster,
                    Caster = caster,
                    Remaining = 1f,
                    DamageReductionPercent = dr,
                    MoveSpeedFlatBonus = ms,
                };
                caster.modifiers.Add(existing);
            }
            else
            {
                existing.DamageReductionPercent = dr;
                existing.MoveSpeedFlatBonus = ms;
            }
        }

        internal void SyncTalents(Simulation sim, Unit caster, bool refillBonusAmmo = false)
        {
            if (!sim.IsAuthority || caster == null) return;
            int maxAmmo = EffectiveMaxAmmo(caster);
            if (refillBonusAmmo && Ammo < maxAmmo)
            {
                Ammo = Math.Min(maxAmmo, Ammo + TalentBonusAmmo);
                if (LoadedKind == LeiHengAmmoKind.None) LoadedKind = LeiHengAmmoKind.Tigermark;
            }
            else if (Ammo > maxAmmo)
            {
                Ammo = maxAmmo;
            }

            float bonusStr = LeiHengTalents.HasCapoPhysique(caster) ? LeiHengTalents.CapoPhysiqueBonusStat : 0f;
            float bonusAgi = LeiHengTalents.HasCapoPhysique(caster) ? LeiHengTalents.CapoPhysiqueBonusStat : 0f;
            float bonusMs = LeiHengTalents.HasTiantuiStride(caster) ? LeiHengTalents.TiantuiStrideMoveSpeed : 0f;
            var stats = LeiHengPassiveStatsModifier.Of(caster);
            if (bonusStr > 0f || bonusAgi > 0f || bonusMs > 0f)
            {
                if (stats == null)
                {
                    stats = new LeiHengPassiveStatsModifier { Parent = caster, Caster = caster, Remaining = 1f };
                    caster.modifiers.Add(stats);
                }
                stats.BonusStrength = bonusStr;
                stats.BonusAgility = bonusAgi;
                stats.BonusMoveSpeed = bonusMs;
            }
            else if (stats != null)
            {
                caster.modifiers.Remove(stats);
            }
            SyncShinModifier(sim, caster);
        }

        internal override void StepAbility(Simulation sim, Unit caster, float dt, float cdDt)
        {
            if (!sim.IsAuthority || !caster.IsAlive) return;
            if (ShinActive)
            {
                InnerStrength = Math.Max(0f, InnerStrength - ShinDrainPerSecond * dt);
                if (InnerStrength <= 1e-4f)
                {
                    InnerStrength = 0f;
                    ShinActive = false;
                }
                SyncShinModifier(sim, caster);

                // Perfected Flurry Red capstone: accelerate Q/E/R cooldown recovery while Shin is active.
                if (ShinActive && LeiHengTalents.HasPerfectedFlurry(caster) && cdDt > 0f)
                {
                    float extraCd = cdDt * (LeiHengTalents.PerfectedFlurryShinCdRate - 1f);
                    for (int i = 0; i < caster.abilities.Count; i++)
                    {
                        var ab = caster.abilities[i];
                        if (ab is LeiHengQ or LeiHengE or LeiHengR && ab.CooldownRemaining > 0f)
                            ab.CooldownRemaining = Math.Max(0f, ab.CooldownRemaining - extraCd);
                    }
                }
            }
        }

        internal override void OnOwnerDealtDamage(Simulation sim, Unit owner, Unit target, float damage)
        {
            if (ApplyingBurnDot || !(damage > 0f) || target == null || target.Kind != UnitKind.Hero) return;
            GainInnerStrength(sim, owner, InnerStrengthPerHit);
        }

        internal override void OnOwnerTookDamage(Simulation sim, Unit owner, Unit source, float damage)
        {
            if (!(damage > 0f) || source == null || source.Team == owner.Team) return;
            GainInnerStrength(sim, owner, (damage / 100f) * InnerStrengthPer100Taken);
        }

        internal override void OnOwnerKilled(Simulation sim, Unit caster)
        {
            ShinActive = false;
            InnerStrength = 0f;
            if (sim.IsAuthority) caster.modifiers.RemoveAll(m => m is ShinModifier);
        }

        internal override void OnRoundReset(Simulation sim, Unit caster)
        {
            ShinActive = false;
            InnerStrength = 0f;
            Ammo = EffectiveMaxAmmo(caster);
            LoadedKind = LeiHengAmmoKind.Tigermark;
            if (sim.IsAuthority)
            {
                caster.modifiers.RemoveAll(m => m is ShinModifier or LeiHengOverdriveModifier);
                SyncTalents(sim, caster);
            }
        }

        internal override bool HasSnapshotState => true;

        internal override void WriteState(BinaryWriter w)
        {
            w.Write(Ammo);
            w.Write((byte)LoadedKind);
            w.Write(InnerStrength);
            w.Write(ShinActive);
            w.Write(LastBurstTick);
            w.Write(LastBurstTargetId);
            w.Write(LastBurstWasScorch);
        }

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            Ammo = r.ReadInt32();
            byte rawKind = r.ReadByte();
            InnerStrength = r.ReadSingle();
            ShinActive = r.ReadBoolean();
            LastBurstTick = r.ReadInt64();
            LastBurstTargetId = r.ReadInt32();
            LastBurstWasScorch = r.ReadBoolean();
            if (Ammo < 0 || Ammo > 32 || rawKind > (byte)LeiHengAmmoKind.Savage
                || !float.IsFinite(InnerStrength) || InnerStrength < 0f || InnerStrength > InnerStrengthMax + 1f
                || LastBurstTick < -1 || LastBurstTargetId < -1)
                throw new InvalidDataException("Bad LeiHengD snapshot state.");
            LoadedKind = (LeiHengAmmoKind)rawKind;
        }

        internal override void ResetSnapshotState()
        {
            Ammo = BaseMaxAmmo;
            LoadedKind = LeiHengAmmoKind.Tigermark;
            InnerStrength = 0f;
            ShinActive = false;
            LastBurstTick = -1;
            LastBurstTargetId = -1;
            LastBurstWasScorch = false;
        }
    }
}
