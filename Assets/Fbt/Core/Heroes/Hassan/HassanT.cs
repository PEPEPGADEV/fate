using System;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    /// <summary>
    /// Hassan T — Sand Vortex Field («Песчаный вихрь»): deploys a large swirling desert sand cloud
    /// (<see cref="BaseCloudRadius"/> = 650 u) at the target point for <see cref="BaseCloudDuration"/> (9 s).
    /// Inside the sand cloud:
    /// <list type="bullet">
    /// <item>Hassan's <see cref="HassanQ"/> throwing dirks (including trap-fired dirks) are invisible to enemies.</item>
    /// <item>Hassan's <see cref="HassanF"/> knife traps become invisible even under True Sight.</item>
    /// <item>Hassan himself receives normal invisibility instead of optical camouflage while standing inside the cloud.</item>
    /// <item>Hostile units inside the cloud suffer -<see cref="SlowPct"/>% movement speed (run speed only) and -<see cref="VisionReduction"/> vision radius.</item>
    /// </list>
    /// </summary>
    public sealed class HassanT : Ability, IPassiveStatsAbility
    {
        public const string Name = "hassan_t";
        const float AuraRefreshDuration = 0.25f;

        // KV-backed tuning
        public float CastRange { get; private set; } = 750f;
        public float BaseCloudRadius { get; private set; } = 650f;
        public float BaseCloudDuration { get; private set; } = 9.0f;
        public float SlowPct { get; private set; } = 20f;
        public float VisionReduction { get; private set; } = 300f;

        // Snapshot-serialized runtime state
        public bool CloudActive { get; private set; }
        public Vector2 CloudCenter { get; private set; }
        public float CloudRadius { get; private set; }
        public float CloudRemaining { get; private set; }
        public float CloudTotalDuration { get; private set; }
        public byte CloudSeq { get; private set; }

        public override int BaseCombatLevel => 0;
        public override DamageKind DamageKind => DamageKind.None;
        public override bool AimOnHudClick => true;
        public override bool AllowsPointTarget(Unit caster) => true;
        public override float RangeHint => CastRange;
        public override float RangeHintFor(Unit caster) => CastRange;
        public override float AreaHint => BaseCloudRadius;
        public override float AreaHintFor(Unit caster) => EffectiveCloudRadius(caster);
        internal override bool BreaksInvisibilityOnCast => false;
        internal override bool TicksCooldownWhileDead => true;

        internal override bool HasSnapshotState => CloudActive || CloudSeq != 0;

        public static HassanT FromData() => new HassanT
        {
            CastTime = HeroData.Value(Name, "custom_cast_time", 0.15f),
            Cooldown = HeroData.Value(Name, "custom_cooldown", 24.0f),
            CastRange = HeroData.Value(Name, "range", 750f),
            BaseCloudRadius = HeroData.Value(Name, "radius", 650f),
            BaseCloudDuration = HeroData.Value(Name, "duration", 9.0f),
            SlowPct = HeroData.Value(Name, "slow_pct", 20f),
            VisionReduction = HeroData.Value(Name, "vision_reduction", 300f),
        };

        public static HassanT Of(Unit u) => u?.FindAbility<HassanT>();

        public float EffectiveCloudRadius(Unit caster) =>
            BaseCloudRadius
            + (HassanTalents.Has(caster, HassanTalents.DesertTempest) ? HassanTalents.DesertTempestRadiusBonus : 0f);

        public float EffectiveCloudDuration(Unit caster) =>
            BaseCloudDuration
            + (HassanTalents.Has(caster, HassanTalents.DesertTempest) ? HassanTalents.DesertTempestDurationBonus : 0f);

        public override float EffectiveCooldown(Unit caster)
        {
            float clamped = Math.Max(2.0f, Cooldown);
            return caster != null ? clamped * caster.CooldownMultiplier : clamped;
        }

        public void RefundCooldownSeconds(Unit caster, float seconds)
        {
            if (seconds > 0f && CooldownRemaining > 0f)
                CooldownRemaining = Math.Max(0f, CooldownRemaining - seconds);
        }

        public bool IsPointInCloud(Vector2 point) =>
            CloudActive
            && CloudRemaining > Simulation.Epsilon
            && CloudRadius > 0f
            && Vector2.DistanceSquared(point, CloudCenter) <= CloudRadius * CloudRadius;

        public static bool IsPointInOwnerCloud(Unit hassan, Vector2 point) =>
            Of(hassan) is HassanT ht && ht.IsPointInCloud(point);

        public static bool IsOwnerInCloud(Unit hassan) =>
            hassan != null && hassan.IsAlive && IsPointInOwnerCloud(hassan, hassan.Position);

        // ── IPassiveStatsAbility ─────────────────────────────────────────────

        bool IPassiveStatsAbility.GrantsPersistentInvisibility(Unit owner) =>
            owner != null && owner.IsAlive && IsPointInCloud(owner.Position);

        public override float ActiveWindowFraction(Simulation sim, Unit caster, out float remainingSeconds)
        {
            if (CloudActive && CloudRemaining > Simulation.Epsilon && CloudTotalDuration > 1e-4f)
            {
                remainingSeconds = CloudRemaining;
                return Math.Clamp(CloudRemaining / CloudTotalDuration, 0f, 1f);
            }
            remainingSeconds = 0f;
            return -1f;
        }

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            if (sim == null || caster == null || !caster.IsAlive) return;

            Vector2 center = ClampAreaCenter(sim, caster, target.Point);
            if (Vector2.DistanceSquared(caster.Position, center) > 16f * 16f)
                Simulation.Face(caster, Simulation.SafeDirection(caster.Position, center, caster.Facing, out _), instant: true);

            float radius = EffectiveCloudRadius(caster);
            float duration = EffectiveCloudDuration(caster);

            CloudActive = true;
            CloudCenter = center;
            CloudRadius = radius;
            CloudTotalDuration = duration;
            CloudRemaining = duration;
            CloudSeq = (byte)(CloudSeq >= 254 ? 1 : CloudSeq + 1);

            if (sim.IsAuthority)
                SyncEnemyDebuffs(sim, caster);

            EmitCue(sim, caster, HassanCues.SandCloudCast, center);
        }

        void StepCloud(Simulation sim, Unit caster, float dt)
        {
            if (!CloudActive) return;

            CloudRemaining -= dt;
            if (CloudRemaining <= Simulation.Epsilon)
            {
                ClearCloud(sim, caster);
                return;
            }

            if (sim != null && sim.IsAuthority)
                SyncEnemyDebuffs(sim, caster);
        }

        void SyncEnemyDebuffs(Simulation sim, Unit caster)
        {
            if (sim == null || !sim.IsAuthority || caster == null) return;

            float r2 = CloudRadius * CloudRadius;
            var units = sim.Units;
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (u == null) continue;

                var existing = FindOwnDebuff(u, caster);
                bool eligible = u.IsAlive
                    && u.Kind != UnitKind.Ward
                    && u.Kind != UnitKind.Objective
                    && !(u.Kind == UnitKind.Master && u.MasterState != MasterState.Active)
                    && sim.CanAffect(caster, u, isDirect: false)
                    && Vector2.DistanceSquared(u.Position, CloudCenter) <= r2;

                if (eligible)
                {
                    if (existing != null)
                    {
                        existing.Remaining = AuraRefreshDuration;
                        existing.SlowPercent = SlowPct;
                        existing.VisionReduction = VisionReduction;
                    }
                    else
                    {
                        var mod = sim.ApplyModifier<HassanSandCloudDebuffModifier>(u, caster, AuraRefreshDuration, isDirect: false);
                        if (mod != null)
                        {
                            mod.SlowPercent = SlowPct;
                            mod.VisionReduction = VisionReduction;
                        }
                    }
                }
                else if (existing != null)
                {
                    u.modifiers.Remove(existing);
                }
            }
        }

        void ClearCloud(Simulation sim, Unit caster)
        {
            CloudActive = false;
            CloudRemaining = 0f;
            CloudTotalDuration = 0f;
            CloudRadius = 0f;
            if (sim != null && sim.IsAuthority && caster != null)
                RemoveOwnDebuffs(sim, caster);
        }

        static HassanSandCloudDebuffModifier FindOwnDebuff(Unit target, Unit caster)
        {
            for (int i = 0; i < target.modifiers.Count; i++)
                if (target.modifiers[i] is HassanSandCloudDebuffModifier m && m.Caster == caster)
                    return m;
            return null;
        }

        static void RemoveOwnDebuffs(Simulation sim, Unit caster)
        {
            var units = sim.Units;
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                for (int j = u.modifiers.Count - 1; j >= 0; j--)
                {
                    if (u.modifiers[j] is HassanSandCloudDebuffModifier m && m.Caster == caster)
                        u.modifiers.RemoveAt(j);
                }
            }
        }

        internal override void StepAbility(Simulation sim, Unit caster, float dt, float cdDt) =>
            StepCloud(sim, caster, dt);

        internal override void StepWhileDead(Simulation sim, Unit caster, float dt)
        {
            if (CooldownRemaining > 0f)
                CooldownRemaining = CooldownRemaining - dt <= Simulation.Epsilon ? 0f : CooldownRemaining - dt;
            StepCloud(sim, caster, dt);
        }

        internal override void CancelActive(Simulation sim, Unit caster) =>
            ClearCloud(sim, caster);

        internal override void OnRoundReset(Simulation sim, Unit caster)
        {
            ClearCloud(sim, caster);
            CloudSeq = 0;
            CooldownRemaining = 0f;
        }

        // ── Snapshot Serialization ───────────────────────────────────────────

        internal override void ResetSnapshotState()
        {
            CloudActive = false;
            CloudCenter = default;
            CloudRadius = 0f;
            CloudRemaining = 0f;
            CloudTotalDuration = 0f;
            CloudSeq = 0;
        }

        internal override void WriteState(BinaryWriter w)
        {
            w.Write(CloudActive);
            w.Write(CloudSeq);
            if (!CloudActive) return;

            w.Write(CloudCenter.X);
            w.Write(CloudCenter.Y);
            w.Write(CloudRadius);
            w.Write(CloudRemaining);
            w.Write(CloudTotalDuration);
        }

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            bool active = r.ReadBoolean();
            byte seq = r.ReadByte();
            CloudSeq = seq;
            if (!active)
            {
                CloudActive = false;
                CloudCenter = default;
                CloudRadius = 0f;
                CloudRemaining = 0f;
                CloudTotalDuration = 0f;
                return;
            }

            var center = new Vector2(r.ReadSingle(), r.ReadSingle());
            float radius = r.ReadSingle();
            float rem = r.ReadSingle();
            float total = r.ReadSingle();
            if (!Simulation.IsFinite(center)
                || !(radius > 0f && radius <= 5000f)
                || !(rem >= 0f && rem <= 60f)
                || !(total > 0f && total <= 60f))
                throw new InvalidDataException("Bad HassanT sand cloud state.");

            CloudActive = true;
            CloudCenter = center;
            CloudRadius = radius;
            CloudRemaining = rem;
            CloudTotalDuration = total;
        }
    }
}
