using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    /// <summary>
    /// Hei G combo (hei_combo — Citywide Blackout): requires <see cref="ItemId.HeiRelic"/> and is once per round
    /// in round matches (usable during Buy Phase to immediately trigger blackout for the entire current round;
    /// in solo/no-buy-phase sandbox activates immediately for <see cref="SandboxDuration"/>). Plunges the entire arena into
    /// night, caps opposing heroes' vision radius to <see cref="EnemyVisionCap"/> via <see cref="HeiBlackoutModifier"/>
    /// (preserving shared team/ward/base/zone vision), grants <see cref="HeiW"/> +1 max charge and halves its charge
    /// restore cooldown, and electrifies conductive street props to shock nearby enemies.
    /// </summary>
    public sealed class HeiCombo : Ability
    {
        public const string Name = "hei_combo";
        public const int BlackoutBonusWCharges = 1;
        public const float BlackoutWCooldownMultiplier = 0.5f;

        public const int CueBlackoutStart = 2;
        public const int CuePropShockBase = 1000;

        const int MaxPropCooldowns = 128;
        const int MaxTargetCooldowns = 64;

        struct PropCooldown
        {
            public int PropId;
            public float Remaining;
        }

        struct TargetCooldown
        {
            public int UnitId;
            public float Remaining;
        }

        public float EnemyVisionCap { get; set; } = 900f;
        public float PropShockRange { get; set; } = 100f;
        public float PropShockAgiMult { get; set; } = 0.64f;
        public float PropShockStun { get; set; } = 0f;
        public float PropShockSlowPercent { get; set; } = 80f;
        public float PropShockSlowDuration { get; set; } = 0.85f;
        public float PropShockPropCooldown { get; set; } = 2.5f;
        public float PropShockTargetCooldown { get; set; } = 1.4f;
        public float SandboxDuration { get; set; } = 30.0f;

        public bool Active { get; internal set; }
        public bool UsedThisRound { get; internal set; }
        public float SandboxRemaining { get; internal set; }

        readonly List<PropCooldown> propCooldowns = new List<PropCooldown>(16);
        readonly List<TargetCooldown> targetCooldowns = new List<TargetCooldown>(8);
        bool blackoutSynced;
        ulong lastBlackoutSyncHash;

        public static HeiCombo FromData()
        {
            var data = HeroData.Ability(Name);
            var v = Kv1.Block(data, "AbilityValues");
            return new HeiCombo
            {
                CastTime = Math.Max(0f, Kv1.Float(v, "custom_cast_time", 0.50f)),
                Cooldown = Math.Max(0f, Kv1.Float(v, "custom_cooldown", 500.0f)),
                EnemyVisionCap = Math.Clamp(Kv1.Float(v, "enemy_vision_cap", 900f), 0f, 5000f),
                PropShockRange = Math.Max(0f, Kv1.Float(v, "prop_shock_range", 100f)),
                PropShockAgiMult = Math.Max(0f, Kv1.Float(v, "prop_shock_agi_mult", 0.64f)),
                PropShockStun = Math.Max(0f, Kv1.Float(v, "prop_shock_stun", 0f)),
                PropShockSlowPercent = Math.Clamp(Kv1.Float(v, "prop_shock_slow_pct", 80f), 0f, 99f),
                PropShockSlowDuration = Math.Max(0f, Kv1.Float(v, "prop_shock_slow_duration", 0.85f)),
                PropShockPropCooldown = Math.Max(0.1f, Kv1.Float(v, "prop_shock_prop_cooldown", 2.5f)),
                PropShockTargetCooldown = Math.Max(0.1f, Kv1.Float(v, "prop_shock_target_cooldown", 1.4f)),
                SandboxDuration = Math.Max(1f, Kv1.Float(v, "sandbox_duration", 30.0f)),
            };
        }

        public static HeiCombo Of(Unit unit) => unit?.FindAbility<HeiCombo>();

        public override bool IsCombo => true;
        public override bool UsableInBuyPhase => true;
        public override bool AimOnHudClick => false;
        public override int BaseCombatLevel => 0;
        public override DamageKind DamageKind => DamageKind.Magical;

        public bool IsActiveFor(Unit caster) => Active;
        public float RawPropShockDamage(Unit caster) => (caster?.Agility ?? 0f) * PropShockAgiMult;

        public override bool IsLocked(Simulation sim, Unit caster) =>
            sim != null && sim.Rounds.Enabled && (caster == null || !caster.HasItem(ItemId.HeiRelic));

        public override bool IsExhausted(Simulation sim, Unit caster) =>
            sim != null && sim.Rounds.Enabled && !sim.Rounds.HasNoBuyPhase && !sim.Wtf && (UsedThisRound || Active);

        protected internal override bool CanCast(Simulation sim, Unit caster) =>
            !Active
            && (!sim.Rounds.Enabled
                || ((sim.Rounds.InBuyPhase || sim.Rounds.HasNoBuyPhase)
                    && caster.HasItem(ItemId.HeiRelic)
                    && (!UsedThisRound || sim.Wtf || sim.Rounds.HasNoBuyPhase)));

        public override float ActiveWindowFraction(Simulation sim, Unit caster, out float remainingSeconds)
        {
            if (Active)
            {
                remainingSeconds = SandboxRemaining > 1e-4f ? SandboxRemaining : 0f;
                return SandboxRemaining > 1e-4f && SandboxDuration > 0f
                    ? Math.Clamp(SandboxRemaining / SandboxDuration, 0f, 1f)
                    : 1f;
            }
            remainingSeconds = 0f;
            return -1f;
        }

        public override bool ForcesNightSkyActive(Unit owner) => Active;
        public override bool ElectrifiesConductivePropsActive(Unit owner) => Active;

        internal override bool HasSnapshotState =>
            Active || UsedThisRound || SandboxRemaining > 1e-4f
            || propCooldowns.Count > 0 || targetCooldowns.Count > 0;

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            if (sim.Rounds.Enabled && !sim.Rounds.HasNoBuyPhase && !sim.Wtf)
                UsedThisRound = true;
            // Round-wide Citywide Blackout persists until round end (OnRoundReset) in both match and solo modes.
            // Intentionally does NOT override ForceEndCombo or CancelActive so enemy combos calling
            // ForceEndHeroCombos and Master support teleports never extinguish an active Blackout;
            // loadout swaps clear HeiBlackoutModifier via RemovedOnCasterLoadoutChange and fresh-match resets clear all state.
            ActivateBlackout(sim, caster, sandboxDuration: 0f);
        }

        protected internal override void ApplyCompleteCooldown(Simulation sim, Unit caster)
        {
            // In Buy-Phase round matches, the 500 s cooldown begins only after the blackout round ends (OnRoundEnded).
            if (sim == null || !sim.Rounds.Enabled || sim.Rounds.HasNoBuyPhase)
                base.ApplyCompleteCooldown(sim, caster);
        }

        internal override void OnRoundEnded(Simulation sim, Unit caster, int winnerTeam)
        {
            if (Active && sim != null && sim.Rounds.Enabled && !sim.Rounds.HasNoBuyPhase && !sim.Wtf)
                CooldownRemaining = EffectiveCooldown(caster);
        }

        internal override void OnRoundReset(Simulation sim, Unit caster) => DeactivateBlackout(sim, caster);

        internal override void ResetRoundUsage() => UsedThisRound = false;

        void ActivateBlackout(Simulation sim, Unit caster, float sandboxDuration)
        {
            Active = true;
            SandboxRemaining = sandboxDuration;
            propCooldowns.Clear();
            targetCooldowns.Clear();

            HeiW.Of(caster)?.RefillCharges(caster);
            SyncEnemyBlackoutModifiers(sim, caster, force: true);

            if (sim != null && caster != null)
            {
                int idx = caster.abilities.IndexOf(this);
                if (idx >= 0)
                    sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, idx, position: caster.Position, secondaryId: CueBlackoutStart);
            }
        }

        void DeactivateBlackout(Simulation sim, Unit caster)
        {
            Active = false;
            SandboxRemaining = 0f;
            blackoutSynced = false;
            propCooldowns.Clear();
            targetCooldowns.Clear();

            if (sim != null && sim.IsAuthority && caster != null)
            {
                var units = sim.Units;
                for (int i = 0; i < units.Count; i++)
                {
                    var u = units[i];
                    if (u == null) continue;
                    for (int m = u.modifiers.Count - 1; m >= 0; m--)
                        if (u.modifiers[m] is HeiBlackoutModifier blackout && blackout.Caster == caster)
                            u.modifiers.RemoveAt(m);
                }
            }
        }

        void SyncEnemyBlackoutModifiers(Simulation sim, Unit caster, bool force = false)
        {
            if (sim == null || !sim.IsAuthority || caster == null) return;
            var units = sim.Units;
            bool hitsAllies = caster.HitsAllies();
            bool duelActive = sim.Rounds.Duel.IsActive;
            ulong stateHash = 14695981039346656037UL;
            stateHash = (stateHash ^ (uint)units.Count) * 1099511628211UL;
            stateHash = (stateHash ^ (uint)BitConverter.SingleToInt32Bits(EnemyVisionCap)) * 1099511628211UL;
            stateHash = (stateHash ^ ((hitsAllies ? 1u : 0u) | (sim.IsFreeForAll ? 2u : 0u))) * 1099511628211UL;
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (u == null || u.Kind != UnitKind.Hero) continue;
                uint bits = (uint)u.Id
                    | (u.IsAlive ? (1u << 16) : 0u)
                    | ((uint)(u.Team & 3) << 17)
                    | (duelActive && sim.IsBenchedInDuel(u) ? (1u << 19) : 0u)
                    | (u.modifiers.Count == 0 ? (1u << 20) : 0u);
                stateHash = (stateHash ^ bits) * 1099511628211UL;
            }
            if (!force && blackoutSynced && stateHash == lastBlackoutSyncHash) return;
            blackoutSynced = true;
            lastBlackoutSyncHash = stateHash;

            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (u == null || u.Kind != UnitKind.Hero || sim.IsBenchedInDuel(u)) continue;
                var existing = HeiBlackoutModifier.Of(u, caster);
                // The round-long aura must stop affecting allies as soon as friendly fire ends.
                if (!caster.IsSkillOpponent(u))
                {
                    if (existing != null) u.modifiers.Remove(existing);
                    continue;
                }
                if (existing != null)
                {
                    existing.VisionCap = EnemyVisionCap;
                }
                else
                {
                    u.modifiers.Add(new HeiBlackoutModifier
                    {
                        Parent = u,
                        Caster = caster,
                        Remaining = 1f,
                        VisionCap = EnemyVisionCap,
                    });
                }
            }
        }

        internal override void StepAlways(Simulation sim, Unit caster)
        {
            if (!Active || sim == null || caster == null) return;
            float dt = Simulation.TickDt * sim.GlobalTimeScale;

            for (int i = propCooldowns.Count - 1; i >= 0; i--)
            {
                float rem = propCooldowns[i].Remaining - dt;
                if (rem <= 1e-4f)
                    propCooldowns.RemoveAt(i);
                else
                    propCooldowns[i] = new PropCooldown { PropId = propCooldowns[i].PropId, Remaining = rem };
            }

            for (int i = targetCooldowns.Count - 1; i >= 0; i--)
            {
                float rem = targetCooldowns[i].Remaining - dt;
                if (rem <= 1e-4f)
                    targetCooldowns.RemoveAt(i);
                else
                    targetCooldowns[i] = new TargetCooldown { UnitId = targetCooldowns[i].UnitId, Remaining = rem };
            }

            if (SandboxRemaining > 1e-4f)
            {
                SandboxRemaining = MathF.Max(0f, SandboxRemaining - dt);
                if (SandboxRemaining <= 1e-4f)
                {
                    DeactivateBlackout(sim, caster);
                    return;
                }
            }

            if (!sim.IsAuthority) return;
            SyncEnemyBlackoutModifiers(sim, caster);
            if (sim.Rounds.InBuyPhase) return;

            StepConductivePropShocks(sim, caster);
        }

        void StepConductivePropShocks(Simulation sim, Unit caster)
        {
            var units = sim.Units;
            var dynProps = sim.DynamicProps;
            var nav = sim.Nav;
            bool hasStaticProps = nav != null && nav.PropCount > 0;
            bool allowClutter = hasStaticProps && sim.HasInteractivePropBatter();
            int selfIdx = caster.abilities.IndexOf(this);

            for (int i = 0; i < units.Count; i++)
            {
                var enemy = units[i];
                if (enemy == null || !enemy.IsAlive
                    || !enemy.IsTargetable || enemy.IsHiddenByItem || enemy.IsHiddenFromMap || enemy.IsComboProtected)
                    continue;

                bool validKind = enemy.Kind == UnitKind.Hero
                    || (enemy.Kind == UnitKind.Master && (enemy.MasterState == MasterState.Active || enemy.MasterState == MasterState.LenLastStand))
                    || (enemy.Kind == UnitKind.Summon && enemy.Loadout != Loadouts.StrashilkaMine && enemy.Loadout != Loadouts.StrashilkaHunter && enemy.Loadout != Loadouts.Squash && enemy.Loadout != Loadouts.HitogamiRat);
                if (!validKind) continue;
                if (IsTargetOnCooldown(enemy.Id)) continue;
                if (!sim.CanHitEnemy(caster, enemy, isDirect: false) || sim.IsCamouflagedFrom(enemy, caster)) continue;

                int bestPropId = -1;
                Vector2 bestPropPos = default;
                float bestDistSq = float.MaxValue;
                int bestStaticIndex = int.MaxValue;

                for (int d = 0; d < dynProps.Count; d++)
                {
                    var dp = dynProps[d];
                    if (dp.State != DynamicPropState.Resting && dp.State != DynamicPropState.Airborne) continue;
                    if (!MapPropDef.IsConductiveKind(dp.Kind)) continue;
                    float reach = dp.Radius + PropShockRange;
                    float d2 = Vector2.DistanceSquared(enemy.Position, dp.Position);
                    if (d2 > reach * reach || d2 >= bestDistSq) continue;
                    if (sim.IsPropElectrified(dp.Id) || IsPropOnCooldown(dp.Id)) continue;
                    bestDistSq = d2;
                    bestStaticIndex = -1;
                    bestPropId = dp.Id;
                    bestPropPos = dp.Position;
                }

                if (hasStaticProps)
                {
                    var staticProps = nav.Props;
                    foreach (int p in nav.QueryPropsInRadius(enemy.Position, PropShockRange))
                    {
                        var def = staticProps[p];
                        if (!MapPropDef.IsConductiveKind(def.Kind)) continue;
                        float reach = def.Radius + PropShockRange;
                        float d2 = Vector2.DistanceSquared(enemy.Position, def.Position);
                        if (d2 > reach * reach || d2 > bestDistSq || (d2 == bestDistSq && p >= bestStaticIndex)) continue;
                        if (MapPropDef.IsProceduralClutterKind(def.Kind) && !allowClutter) continue;
                        if (sim.FindDynamicProp(def.Id) != null) continue;
                        if (sim.IsPropElectrified(def.Id) || IsPropOnCooldown(def.Id)) continue;
                        bestDistSq = d2;
                        bestStaticIndex = p;
                        bestPropId = def.Id;
                        bestPropPos = def.Position;
                    }
                }

                if (bestPropId < 0) continue;

                AddPropCooldown(bestPropId, PropShockPropCooldown);
                AddTargetCooldown(enemy.Id, PropShockTargetCooldown);

                float rawDmg = RawPropShockDamage(caster);
                float dealt = 0f;
                if (rawDmg > 0f)
                {
                    var prevSource = sim.activeDamageSource;
                    sim.activeDamageSource = DamageSourceKind.Ability;
                    try { dealt = sim.ApplyMagicalDamage(caster, enemy, rawDmg, isDirect: false); }
                    finally { sim.activeDamageSource = prevSource; }
                }

                bool countered = rawDmg > 0f ? sim.WasHitCountered(caster, enemy, dealt) : sim.IsCounterBlocked(caster, enemy);
                if (!countered && enemy.IsAlive && enemy.IsTargetable)
                {
                    if (PropShockStun > 0f && !enemy.IsAnchored)
                        sim.ApplyModifier<StunModifier>(enemy, caster, PropShockStun, isDirect: false);
                    if (PropShockSlowPercent > 0f && PropShockSlowDuration > 0f)
                    {
                        var slow = sim.ApplyModifier<HeiComboPropSlowModifier>(enemy, caster, PropShockSlowDuration, isDirect: false);
                        if (slow != null)
                        {
                            slow.TotalDuration = PropShockSlowDuration;
                            slow.SlowPercent = PropShockSlowPercent;
                        }
                    }
                }

                if (selfIdx >= 0)
                    sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, selfIdx, position: bestPropPos, secondaryId: CuePropShockBase + enemy.Id);
            }

            if (sim.IsAuthority && !sim.Rounds.InBuyPhase && caster.IsAlive && !caster.IsHiddenFromMap
                && !IsTargetOnCooldown(caster.Id))
            {
                int bestPropId = -1;
                Vector2 bestPropPos = default;
                float bestDistSq = float.MaxValue;
                int bestStaticIndex = int.MaxValue;

                for (int d = 0; d < dynProps.Count; d++)
                {
                    var dp = dynProps[d];
                    if (dp.State != DynamicPropState.Resting && dp.State != DynamicPropState.Airborne) continue;
                    if (!MapPropDef.IsConductiveKind(dp.Kind)) continue;
                    if (sim.IsPropElectrified(dp.Id)) continue;
                    float reach = dp.Radius + PropShockRange;
                    float d2 = Vector2.DistanceSquared(caster.Position, dp.Position);
                    if (d2 <= reach * reach && d2 < bestDistSq)
                    {
                        bestDistSq = d2;
                        bestStaticIndex = -1;
                        bestPropId = dp.Id;
                        bestPropPos = dp.Position;
                    }
                }

                if (hasStaticProps)
                {
                    var staticProps = nav.Props;
                    foreach (int p in nav.QueryPropsInRadius(caster.Position, PropShockRange))
                    {
                        var def = staticProps[p];
                        if (!MapPropDef.IsConductiveKind(def.Kind)) continue;
                        float reach = def.Radius + PropShockRange;
                        float d2 = Vector2.DistanceSquared(caster.Position, def.Position);
                        if (d2 > reach * reach || d2 > bestDistSq || (d2 == bestDistSq && p >= bestStaticIndex)) continue;
                        if (MapPropDef.IsProceduralClutterKind(def.Kind) && !allowClutter) continue;
                        if (sim.FindDynamicProp(def.Id) != null) continue;
                        if (sim.IsPropElectrified(def.Id)) continue;
                        bestDistSq = d2;
                        bestStaticIndex = p;
                        bestPropId = def.Id;
                        bestPropPos = def.Position;
                    }
                }

                if (bestPropId >= 0)
                {
                    AddTargetCooldown(caster.Id, HeiTalents.ElectricPropSurgeIcd);
                    HeiD.Of(caster)?.OnElectrifiedPropShock(sim, caster, bestPropId, bestPropPos);
                    if (selfIdx >= 0)
                        sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, selfIdx, position: bestPropPos, secondaryId: CuePropShockBase + caster.Id);
                }
            }
        }

        bool IsPropOnCooldown(int propId)
        {
            for (int i = 0; i < propCooldowns.Count; i++)
                if (propCooldowns[i].PropId == propId && propCooldowns[i].Remaining > 1e-4f)
                    return true;
            return false;
        }

        bool IsTargetOnCooldown(int unitId)
        {
            for (int i = 0; i < targetCooldowns.Count; i++)
                if (targetCooldowns[i].UnitId == unitId && targetCooldowns[i].Remaining > 1e-4f)
                    return true;
            return false;
        }

        void AddPropCooldown(int propId, float duration)
        {
            if (duration <= 1e-4f) return;
            for (int i = 0; i < propCooldowns.Count; i++)
            {
                if (propCooldowns[i].PropId == propId)
                {
                    propCooldowns[i] = new PropCooldown { PropId = propId, Remaining = MathF.Max(propCooldowns[i].Remaining, duration) };
                    return;
                }
            }
            var entry = new PropCooldown { PropId = propId, Remaining = duration };
            if (propCooldowns.Count >= MaxPropCooldowns)
            {
                int minIdx = 0;
                for (int i = 1; i < propCooldowns.Count; i++)
                    if (propCooldowns[i].Remaining < propCooldowns[minIdx].Remaining) minIdx = i;
                propCooldowns[minIdx] = entry;
            }
            else
            {
                propCooldowns.Add(entry);
            }
        }

        void AddTargetCooldown(int unitId, float duration)
        {
            if (duration <= 1e-4f) return;
            for (int i = 0; i < targetCooldowns.Count; i++)
            {
                if (targetCooldowns[i].UnitId == unitId)
                {
                    targetCooldowns[i] = new TargetCooldown { UnitId = unitId, Remaining = MathF.Max(targetCooldowns[i].Remaining, duration) };
                    return;
                }
            }
            var entry = new TargetCooldown { UnitId = unitId, Remaining = duration };
            if (targetCooldowns.Count >= MaxTargetCooldowns)
            {
                int minIdx = 0;
                for (int i = 1; i < targetCooldowns.Count; i++)
                    if (targetCooldowns[i].Remaining < targetCooldowns[minIdx].Remaining) minIdx = i;
                targetCooldowns[minIdx] = entry;
            }
            else
            {
                targetCooldowns.Add(entry);
            }
        }

        internal override void WriteState(BinaryWriter w)
        {
            bool hasSandbox = SandboxRemaining > 1e-4f;
            byte flags = (byte)(
                (Active ? 1 : 0)
                | (UsedThisRound ? 2 : 0)
                | (hasSandbox ? 4 : 0));
            w.Write(flags);
            if (hasSandbox)
                w.Write(SandboxRemaining);

            int propCount = Math.Min(propCooldowns.Count, MaxPropCooldowns);
            w.Write((byte)propCount);
            for (int i = 0; i < propCount; i++)
            {
                w.Write(propCooldowns[i].PropId);
                w.Write(propCooldowns[i].Remaining);
            }

            int targetCount = Math.Min(targetCooldowns.Count, MaxTargetCooldowns);
            w.Write((byte)targetCount);
            for (int i = 0; i < targetCount; i++)
            {
                w.Write(targetCooldowns[i].UnitId);
                w.Write(targetCooldowns[i].Remaining);
            }
        }

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            byte flags = r.ReadByte();
            if ((flags & ~0x07) != 0)
                throw new InvalidDataException("Bad HeiCombo flags.");
            Active = (flags & 1) != 0;
            UsedThisRound = (flags & 2) != 0;
            bool hasSandbox = (flags & 4) != 0;
            if (hasSandbox)
            {
                float rem = r.ReadSingle();
                if (!(rem >= 0f && rem <= 300f))
                    throw new InvalidDataException("Bad HeiCombo sandbox remaining.");
                SandboxRemaining = rem;
            }
            else
            {
                SandboxRemaining = 0f;
            }

            int propCount = r.ReadByte();
            if (propCount > MaxPropCooldowns)
                throw new InvalidDataException("Bad HeiCombo prop cooldown count.");
            propCooldowns.Clear();
            for (int i = 0; i < propCount; i++)
            {
                int propId = r.ReadInt32();
                float rem = r.ReadSingle();
                if (propId < 0 || !(rem >= 0f && rem <= 60f))
                    throw new InvalidDataException("Bad HeiCombo prop cooldown entry.");
                propCooldowns.Add(new PropCooldown { PropId = propId, Remaining = rem });
            }

            int targetCount = r.ReadByte();
            if (targetCount > MaxTargetCooldowns)
                throw new InvalidDataException("Bad HeiCombo target cooldown count.");
            targetCooldowns.Clear();
            for (int i = 0; i < targetCount; i++)
            {
                int unitId = r.ReadInt32();
                float rem = r.ReadSingle();
                if (unitId < 0 || !(rem >= 0f && rem <= 60f))
                    throw new InvalidDataException("Bad HeiCombo target cooldown entry.");
                targetCooldowns.Add(new TargetCooldown { UnitId = unitId, Remaining = rem });
            }
            blackoutSynced = false;
        }

        internal override void ResetSnapshotState()
        {
            Active = false;
            UsedThisRound = false;
            SandboxRemaining = 0f;
            blackoutSynced = false;
            propCooldowns.Clear();
            targetCooldowns.Clear();
        }
    }
}
