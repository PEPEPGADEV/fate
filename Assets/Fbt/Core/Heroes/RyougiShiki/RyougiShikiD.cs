using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    public enum RyougiShikiDPhase : byte
    {
        None = 0,
        Vaulting = 1,
        FallingInterrupted = 2,
    }

    public struct RyougiShikiGroundKnife
    {
        public int Id;
        public Vector2 Position;
        public float Remaining;
        public float TotalDuration;
        public float ArmRemaining;
        public float FacingAngle;
    }

    /// <summary>
    /// Ryougi Shiki D (<c>ryougi_shiki_d</c>, active + passive):
    /// <para><b>Active</b>: vaults over a targeted enemy unit in a high arc, landing behind them and dropping a
    /// ground knife directly underneath the target as she passes overhead.</para>
    /// <para><b>Passive</b>: manages knives left on the ground by her skills (<see cref="KnifeLifetime"/> s, up to
    /// <see cref="MaxKnives"/>). Moving near a knife or dashing through it with <see cref="RyougiShikiW"/> picks it
    /// up, performing a circular slash around Ryougi and immediately resetting <see cref="RyougiShikiW"/>'s cooldown.</para>
    /// </summary>
    public sealed class RyougiShikiD : Ability
    {
        public const string Name = "ryougi_shiki_d";

        const int HardMaxKnives = 16;
        const float InterruptedFallDuration = 0.16f;
        const float LiveDropTrackRadius = 280f;

        // Active vault parameters
        public float CastRange { get; set; } = 420f;
        public float LeashRange { get; set; } = 560f;
        public float VaultOvershoot { get; set; } = 175f;
        public float MinVaultDistance { get; set; } = 260f;
        public float MaxVaultDistance { get; set; } = 620f;
        public float VaultSpeed { get; set; } = 1200f;
        public float MinVaultDuration { get; set; } = 0.36f;
        public float MaxVaultDuration { get; set; } = 0.46f;
        public float VaultPeakHeight { get; set; } = 85f;
        public float DropKnifeArmDelay { get; set; } = 0.14f;

        // Passive ground-knife parameters
        public int CombatLevel { get; set; } = 1;
        public float KnifeLifetime { get; set; } = 6.0f;
        public int MaxKnives { get; set; } = 6;
        public float PickupRadius { get; set; } = 95f;
        public float PickupSlashRadius { get; set; } = 210f;
        public float PickupSlashAgiMult { get; set; } = 1.15f;

        // Active vault snapshot-serialized runtime state
        public RyougiShikiDPhase Phase { get; internal set; }
        public float VaultTimer { get; internal set; }
        public float VaultDuration { get; internal set; }
        public Vector2 VaultStartPos { get; internal set; }
        public Vector2 VaultEndPos { get; internal set; }
        public Vector2 VaultTargetPos { get; internal set; }
        public int VaultTargetId { get; internal set; } = -1;
        public float VaultDropFraction { get; internal set; } = 0.5f;
        public float CasterHeight { get; internal set; }
        public float FallStartHeight { get; internal set; }
        public bool KnifeDropped { get; internal set; }

        readonly List<RyougiShikiGroundKnife> knives = new List<RyougiShikiGroundKnife>(8);
        int nextKnifeId;

        public IReadOnlyList<RyougiShikiGroundKnife> Knives => knives;

        public static RyougiShikiD Of(Unit unit) => unit?.FindAbility<RyougiShikiD>();

        public static RyougiShikiD FromData()
        {
            var kv = HeroData.Ability(Name);
            var v = Kv1.Block(kv, "AbilityValues");
            float minDur = Math.Max(0.10f, Kv1.Float(v, "min_vault_duration", 0.36f));
            float maxDur = Math.Max(minDur, Kv1.Float(v, "max_vault_duration", 0.46f));
            float minDist = Math.Max(80f, Kv1.Float(v, "min_vault_distance", 260f));
            float maxDist = Math.Max(minDist, Kv1.Float(v, "max_vault_distance", 620f));
            return new RyougiShikiD
            {
                CombatLevel = Math.Max(1, (int)MathF.Round(Kv1.Float(kv, "CombatLevel", 1f))),
                CastTime = Math.Max(0f, Kv1.Float(v, "custom_cast_time", 0.06f)),
                Cooldown = Math.Max(0.5f, Kv1.Float(v, "custom_cooldown", 11.0f)),
                CastRange = Math.Max(120f, Kv1.Float(v, "cast_range", 420f)),
                LeashRange = Math.Max(160f, Kv1.Float(v, "leash_range", 560f)),
                VaultOvershoot = Math.Max(40f, Kv1.Float(v, "vault_overshoot", 175f)),
                MinVaultDistance = minDist,
                MaxVaultDistance = maxDist,
                VaultSpeed = Math.Max(400f, Kv1.Float(v, "vault_speed", 1200f)),
                MinVaultDuration = minDur,
                MaxVaultDuration = maxDur,
                VaultPeakHeight = Math.Max(0f, Kv1.Float(v, "vault_peak_height", 85f)),
                DropKnifeArmDelay = Math.Max(0f, Kv1.Float(v, "drop_knife_arm_delay", 0.14f)),
                KnifeLifetime = Math.Max(0.5f, Kv1.Float(v, "knife_lifetime", 6.0f)),
                MaxKnives = Math.Clamp((int)MathF.Round(Kv1.Float(v, "max_knives", 6f)), 1, HardMaxKnives),
                PickupRadius = Math.Max(24f, Kv1.Float(v, "pickup_radius", 95f)),
                PickupSlashRadius = Math.Max(40f, Kv1.Float(v, "pickup_slash_radius", 210f)),
                PickupSlashAgiMult = Math.Max(0f, Kv1.Float(v, "pickup_slash_agi_mult", 1.15f)),
            };
        }

        public override bool IsPassive => false;
        public override bool RequiresUnitTarget => true;
        public override float UnitCastRange => CastRange;
        public override float RangeHint => CastRange;
        public override bool AimOnHudClick => true;
        public override int BaseCombatLevel => CombatLevel;
        public override int EffectiveCombatLevel(Unit caster) => Simulation.BoostCombatLevel(caster, CombatLevel);
        public override DamageKind DamageKind => DamageKind.Magical;
        public override (int current, int max) SlotCounter(Unit caster) => (knives.Count, MaxKnives);

        internal override bool AffectsUnitHeight => true;
        internal override bool GrantsFreePathingActive(Unit caster) => Phase == RyougiShikiDPhase.Vaulting;
        internal override bool BlocksActions(Unit caster) => Phase == RyougiShikiDPhase.Vaulting;

        internal override float UnitHeight(Simulation sim, Unit owner, Unit unit) =>
            unit == owner && (Phase == RyougiShikiDPhase.Vaulting || Phase == RyougiShikiDPhase.FallingInterrupted)
                ? Math.Max(0f, CasterHeight)
                : 0f;

        public float RawPickupSlashDamage(Unit caster) => (caster?.Agility ?? 0f) * PickupSlashAgiMult;

        protected internal override bool CanCast(Simulation sim, Unit caster) =>
            !caster.IsRooted && Phase == RyougiShikiDPhase.None;

        protected internal override bool CanTarget(Simulation sim, Unit caster, CastTarget target)
        {
            if (caster.Casting == this) return true;
            return target.Unit != null
                && sim.CanHitEnemy(caster, target.Unit, isDirect: true)
                && sim.IsVisibleTo(target.Unit, caster);
        }

        protected internal override bool CanCompleteCast(Simulation sim, Unit caster, CastTarget target)
        {
            if (caster.IsRooted) return false;
            return target.Unit != null
                && sim.CanHitEnemy(caster, target.Unit, isDirect: true)
                && sim.IsVisibleTo(target.Unit, caster)
                && Vector2.DistanceSquared(caster.Position, sim.SeenPosition(caster, target.Unit)) <= LeashRange * LeashRange;
        }

        protected internal override void OnCastStart(Simulation sim, Unit caster)
        {
            var target = caster.CastTarget.Unit;
            var aim = target != null ? sim.SeenPosition(caster, target) : caster.CastTarget.Point;
            var dir = Simulation.SafeDirection(caster.Position, aim, caster.Facing, out _);
            Simulation.Face(caster, dir, instant: true);
        }

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            var victim = target.Unit;
            if (victim == null || caster.IsRooted)
            {
                CooldownRemaining = 0f;
                return;
            }

            var targetPos = sim.SeenPosition(caster, victim);
            var dir = Simulation.SafeDirection(caster.Position, targetPos, caster.Facing, out double distToTarget);
            Simulation.Face(caster, dir, instant: true);
            caster.MoveTarget = null;
            caster.Knockback = null;

            float desiredTotal = Math.Clamp((float)distToTarget + VaultOvershoot, MinVaultDistance, MaxVaultDistance);
            var rawEnd = caster.Position + dir * desiredTotal;
            if (sim.Nav != null && sim.Nav.IsLoaded)
            {
                if (!sim.Nav.TraceDashSegment(caster.Position, rawEnd, out var safe))
                    rawEnd = safe;
                rawEnd = sim.SettleOnNav(rawEnd);
            }

            float actualTotal = Vector2.Distance(caster.Position, rawEnd);
            float dur = Math.Clamp(actualTotal / Math.Max(1f, VaultSpeed), MinVaultDuration, MaxVaultDuration);
            float dropFrac = actualTotal > 1f
                ? Math.Clamp((float)distToTarget / actualTotal, 0.42f, 0.68f)
                : 0.56f;

            Phase = RyougiShikiDPhase.Vaulting;
            VaultTimer = 0f;
            VaultDuration = dur;
            VaultStartPos = caster.Position;
            VaultEndPos = rawEnd;
            VaultTargetPos = targetPos;
            VaultTargetId = victim.Id;
            VaultDropFraction = dropFrac;
            CasterHeight = 0f;
            FallStartHeight = 0f;
            KnifeDropped = false;

            EmitCue(sim, caster, RyougiShikiCues.DVault, caster.Position);
        }

        /// <summary>Plants a knife on the ground (settled onto nav when loaded), enforcing <see cref="MaxKnives"/>.</summary>
        internal int SpawnKnife(Simulation sim, Unit caster, Vector2 position, float facingAngle = 0f, float armDelay = 0.06f)
        {
            if (sim == null || caster == null || !float.IsFinite(position.X) || !float.IsFinite(position.Y))
                return -1;
            var settled = sim.Nav != null && sim.Nav.IsLoaded ? sim.SettleOnNav(position) : position;
            int cap = Math.Clamp(MaxKnives, 1, HardMaxKnives);
            while (knives.Count >= cap)
                knives.RemoveAt(0);
            int id = ++nextKnifeId;
            if (id <= 0) { nextKnifeId = 1; id = 1; }
            knives.Add(new RyougiShikiGroundKnife
            {
                Id = id,
                Position = settled,
                Remaining = KnifeLifetime,
                TotalDuration = KnifeLifetime,
                ArmRemaining = Math.Max(0f, armDelay),
                FacingAngle = float.IsFinite(facingAngle) ? facingAngle : 0f,
            });
            EmitCue(sim, caster, RyougiShikiCues.KnifeSpawn, settled);
            return id;
        }

        internal bool TryFindKnifeById(int id, out RyougiShikiGroundKnife found)
        {
            for (int i = 0; i < knives.Count; i++)
            {
                if (knives[i].Id == id)
                {
                    found = knives[i];
                    return true;
                }
            }
            found = default;
            return false;
        }

        /// <summary>Finds the ground knife closest to <paramref name="cursorPos"/> within <paramref name="snapRadius"/> and within <paramref name="maxCastRange"/> of <paramref name="casterPos"/>.</summary>
        public bool TryFindClosestKnife(Vector2 casterPos, Vector2 cursorPos, float maxCastRange, float snapRadius, out RyougiShikiGroundKnife found)
        {
            found = default;
            float rangeSq = maxCastRange * maxCastRange;
            float bestSq = snapRadius * snapRadius;
            bool any = false;
            for (int i = 0; i < knives.Count; i++)
            {
                var k = knives[i];
                if (Vector2.DistanceSquared(casterPos, k.Position) > rangeSq) continue;
                float dSq = Vector2.DistanceSquared(cursorPos, k.Position);
                if (dSq <= bestSq)
                {
                    bestSq = dSq;
                    found = k;
                    any = true;
                }
            }
            return any;
        }

        internal static bool CanPickUpNow(Simulation sim, Unit caster)
        {
            if (sim == null || caster == null || !caster.IsAlive || caster.IsHiddenFromMap) return false;
            var d = Of(caster);
            if (d != null && d.Phase == RyougiShikiDPhase.Vaulting) return false;
            return sim.UnitHeight(caster) < 60f;
        }

        /// <summary>Picks up any armed ground knife within <see cref="PickupRadius"/> of <paramref name="center"/>.</summary>
        internal int TryPickupKnivesAt(Simulation sim, Unit caster, Vector2 center, bool ignoreArmDelay = false)
        {
            if (!CanPickUpNow(sim, caster) || knives.Count == 0) return 0;
            float rSq = PickupRadius * PickupRadius;
            int picked = 0;
            for (int i = knives.Count - 1; i >= 0; i--)
            {
                var k = knives[i];
                if (!ignoreArmDelay && k.ArmRemaining > 1e-5f) continue;
                if (Vector2.DistanceSquared(center, k.Position) > rSq) continue;
                knives.RemoveAt(i);
                TriggerKnifePickup(sim, caster, k);
                picked++;
            }
            return picked;
        }

        /// <summary>Picks up any armed ground knives touched along segment [<paramref name="from"/>, <paramref name="to"/>].</summary>
        internal int TryPickupKnivesAlongSegment(Simulation sim, Unit caster, Vector2 from, Vector2 to, bool ignoreArmDelay = false)
        {
            if (!CanPickUpNow(sim, caster) || knives.Count == 0) return 0;
            float rSq = PickupRadius * PickupRadius;
            var seg = to - from;
            float lenSq = seg.LengthSquared();
            int picked = 0;
            for (int i = knives.Count - 1; i >= 0; i--)
            {
                var k = knives[i];
                if (!ignoreArmDelay && k.ArmRemaining > 1e-5f) continue;
                float t = lenSq > 1e-6f ? Math.Clamp(Vector2.Dot(k.Position - from, seg) / lenSq, 0f, 1f) : 0f;
                var closest = from + seg * t;
                if (Vector2.DistanceSquared(closest, k.Position) > rSq) continue;
                knives.RemoveAt(i);
                TriggerKnifePickup(sim, caster, k);
                picked++;
            }
            return picked;
        }

        void TriggerKnifePickup(Simulation sim, Unit caster, in RyougiShikiGroundKnife knife)
        {
            EmitCue(sim, caster, RyougiShikiCues.KnifePickup, caster.Position);
            RyougiShikiW.Of(caster)?.OnKnifePickedUp(sim, caster);

            if (caster.ArePassivesDisabled) return;

            int abIdx = caster.abilities.IndexOf(this);
            if (abIdx < 0) return;

            int atkLvl = Simulation.BoostCombatLevel(caster, CombatLevel, out int clampDelta);
            float rawDmg = RawPickupSlashDamage(caster);
            var center = caster.Position;
            var units = sim.Units;

            using (sim.Acting(caster, abIdx))
            {
                for (int i = 0; i < units.Count; i++)
                {
                    var u = units[i];
                    if (u == caster || !sim.CanHitEnemy(caster, u, isDirect: false)) continue;
                    float reach = PickupSlashRadius + u.HullRadius;
                    if (Vector2.DistanceSquared(center, u.Position) > reach * reach) continue;

                    var dir = Simulation.SafeDirection(center, u.Position, caster.Facing, out _);
                    var def = sim.ResolveDefense(u, atkLvl, dir, center, canParry: false, out _,
                        blockedDamage: sim.EstimateHitDamage(caster, u, rawDmg, magical: true),
                        attackerAbility: this, attacker: caster, attackLevelClampDelta: clampDelta);
                    if (def == DefenseResult.Blocked || def == DefenseResult.Parried) continue;

                    sim.ApplyMagicalDamage(caster, u, rawDmg, isDirect: false);
                }
            }
        }

        internal override void StepAbility(Simulation sim, Unit caster, float dt, float cdDt)
        {
            TickKnives(dt);
            StepVault(sim, caster, dt);
            TryPickupKnivesAt(sim, caster, caster.Position);
        }

        internal override void StepWhileDead(Simulation sim, Unit caster, float dt)
        {
            TickKnives(dt);
        }

        void StepVault(Simulation sim, Unit caster, float dt)
        {
            if (Phase == RyougiShikiDPhase.None || !(dt > 0f)) return;

            if (Phase == RyougiShikiDPhase.Vaulting)
            {
                VaultTimer += dt;
                float dur = Math.Max(0.01f, VaultDuration);
                float u = Math.Clamp(VaultTimer / dur, 0f, 1f);

                if (!caster.IsRooted)
                {
                    // Snappy spring takeoff with controlled athletic touchdown matching atk_sp01's somersault arc.
                    float horizU = u * (1.10f - 0.10f * u);
                    var desired = VaultStartPos + (VaultEndPos - VaultStartPos) * horizU;
                    caster.Position = sim.Nav != null && sim.Nav.IsLoaded ? sim.SettleOnNav(desired) : desired;
                }

                float arc = 4f * u * (1f - u);
                CasterHeight = Math.Max(0f, VaultPeakHeight * arc);

                if (!KnifeDropped && u >= VaultDropFraction)
                    DropKnifeUnderTarget(sim, caster);

                if (u >= 1f)
                {
                    if (!KnifeDropped)
                        DropKnifeUnderTarget(sim, caster);
                    ResetVaultState();
                    EmitCue(sim, caster, RyougiShikiCues.DLand, caster.Position);
                }
                return;
            }

            if (Phase == RyougiShikiDPhase.FallingInterrupted)
            {
                VaultTimer += dt;
                float u = Math.Clamp(VaultTimer / InterruptedFallDuration, 0f, 1f);
                CasterHeight = Math.Max(0f, FallStartHeight * (1f - u * u));
                if (u >= 1f)
                    ResetVaultState();
            }
        }

        Vector2 ResolveDropPoint(Simulation sim, Unit caster)
        {
            if (VaultTargetId >= 0 && sim.GetUnit(VaultTargetId) is Unit liveTarget && liveTarget.IsAlive
                && Vector2.DistanceSquared(caster.Position, liveTarget.Position) <= LiveDropTrackRadius * LiveDropTrackRadius)
                return liveTarget.Position;
            if (Vector2.DistanceSquared(caster.Position, VaultTargetPos) <= LiveDropTrackRadius * LiveDropTrackRadius)
                return VaultTargetPos;
            return caster.Position;
        }

        void DropKnifeUnderTarget(Simulation sim, Unit caster)
        {
            KnifeDropped = true;
            var dropPos = ResolveDropPoint(sim, caster);
            VaultTargetPos = dropPos;
            var vaultDir = Simulation.SafeDirection(VaultStartPos, VaultEndPos, caster.Facing, out _);
            float knifeAngle = MathF.Atan2(vaultDir.Y, vaultDir.X);
            SpawnKnife(sim, caster, dropPos, knifeAngle, armDelay: DropKnifeArmDelay);
            EmitCue(sim, caster, RyougiShikiCues.DKnifeDrop, dropPos);
        }

        void TickKnives(float dt)
        {
            if (knives.Count == 0 || !(dt > 0f)) return;
            for (int i = knives.Count - 1; i >= 0; i--)
            {
                var k = knives[i];
                k.Remaining -= dt;
                if (k.ArmRemaining > 0f) k.ArmRemaining = Math.Max(0f, k.ArmRemaining - dt);
                if (k.Remaining <= 0f)
                    knives.RemoveAt(i);
                else
                    knives[i] = k;
            }
        }

        internal override void OnOwnerStunned(Simulation sim, Unit caster, bool subTick)
        {
            if (Phase == RyougiShikiDPhase.None) return;
            if (Phase == RyougiShikiDPhase.Vaulting && CasterHeight > 1f)
            {
                Phase = RyougiShikiDPhase.FallingInterrupted;
                FallStartHeight = CasterHeight;
                VaultTimer = 0f;
                KnifeDropped = true;
            }
            else if (Phase != RyougiShikiDPhase.FallingInterrupted)
            {
                ResetVaultState();
            }
        }

        internal override void OnUnitDisplaced(Simulation sim, Unit owner, Unit displaced, Ability source)
        {
            if (displaced != owner || source == this || Phase == RyougiShikiDPhase.None) return;
            if (Phase == RyougiShikiDPhase.Vaulting && CasterHeight > 1f)
            {
                Phase = RyougiShikiDPhase.FallingInterrupted;
                FallStartHeight = CasterHeight;
                VaultTimer = 0f;
                KnifeDropped = true;
            }
            else if (Phase != RyougiShikiDPhase.FallingInterrupted)
            {
                ResetVaultState();
            }
        }

        internal override void OnOwnerKilled(Simulation sim, Unit caster) => ResetVaultState();

        internal override void CancelActive(Simulation sim, Unit caster)
        {
            knives.Clear();
            ResetVaultState();
        }

        internal override void OnRoundReset(Simulation sim, Unit caster)
        {
            knives.Clear();
            nextKnifeId = 0;
            ResetVaultState();
        }

        void ResetVaultState()
        {
            Phase = RyougiShikiDPhase.None;
            VaultTimer = 0f;
            VaultDuration = 0f;
            VaultStartPos = default;
            VaultEndPos = default;
            VaultTargetPos = default;
            VaultTargetId = -1;
            VaultDropFraction = 0.5f;
            CasterHeight = 0f;
            FallStartHeight = 0f;
            KnifeDropped = false;
        }

        internal override bool HasSnapshotState =>
            knives.Count > 0 || nextKnifeId != 0 || Phase != RyougiShikiDPhase.None || CasterHeight > 0f;

        internal override void WriteState(BinaryWriter w)
        {
            w.Write(nextKnifeId);
            int count = Math.Min(knives.Count, HardMaxKnives);
            w.Write((byte)count);
            for (int i = 0; i < count; i++)
            {
                var k = knives[i];
                w.Write(k.Id);
                w.Write(k.Position.X);
                w.Write(k.Position.Y);
                w.Write(k.Remaining);
                w.Write(k.TotalDuration);
                w.Write(k.ArmRemaining);
                w.Write(k.FacingAngle);
            }

            bool hasVault = Phase != RyougiShikiDPhase.None || CasterHeight > 0f;
            w.Write(hasVault);
            if (hasVault)
            {
                w.Write((byte)Phase);
                w.Write(VaultTimer);
                w.Write(VaultDuration);
                w.Write(VaultStartPos.X);
                w.Write(VaultStartPos.Y);
                w.Write(VaultEndPos.X);
                w.Write(VaultEndPos.Y);
                w.Write(VaultTargetPos.X);
                w.Write(VaultTargetPos.Y);
                w.Write(VaultTargetId);
                w.Write(VaultDropFraction);
                w.Write(CasterHeight);
                w.Write(FallStartHeight);
                w.Write(KnifeDropped);
            }
        }

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            knives.Clear();
            ResetVaultState();
            nextKnifeId = r.ReadInt32();
            byte count = r.ReadByte();
            if (nextKnifeId < 0 || count > HardMaxKnives)
                throw new InvalidDataException($"Corrupt RyougiShikiD state: nextId={nextKnifeId}, count={count}");
            for (int i = 0; i < count; i++)
            {
                int id = r.ReadInt32();
                float px = r.ReadSingle();
                float py = r.ReadSingle();
                float rem = r.ReadSingle();
                float total = r.ReadSingle();
                float arm = r.ReadSingle();
                float angle = r.ReadSingle();
                if (id <= 0 || !float.IsFinite(px) || !float.IsFinite(py)
                    || !float.IsFinite(rem) || rem < 0f
                    || !float.IsFinite(total) || total <= 0f
                    || !float.IsFinite(arm) || arm < 0f
                    || !float.IsFinite(angle))
                    throw new InvalidDataException("Corrupt RyougiShikiD ground knife entry.");
                knives.Add(new RyougiShikiGroundKnife
                {
                    Id = id,
                    Position = new Vector2(px, py),
                    Remaining = rem,
                    TotalDuration = total,
                    ArmRemaining = arm,
                    FacingAngle = angle,
                });
            }

            bool hasVault = r.ReadBoolean();
            if (hasVault)
            {
                byte phaseByte = r.ReadByte();
                float vTimer = r.ReadSingle();
                float vDur = r.ReadSingle();
                float sx = r.ReadSingle();
                float sy = r.ReadSingle();
                float ex = r.ReadSingle();
                float ey = r.ReadSingle();
                float tx = r.ReadSingle();
                float ty = r.ReadSingle();
                int targetId = r.ReadInt32();
                float dropFrac = r.ReadSingle();
                float ch = r.ReadSingle();
                float fh = r.ReadSingle();
                bool dropped = r.ReadBoolean();

                if (phaseByte > (byte)RyougiShikiDPhase.FallingInterrupted
                    || !float.IsFinite(vTimer) || vTimer < 0f
                    || !float.IsFinite(vDur) || vDur < 0f
                    || !float.IsFinite(sx) || !float.IsFinite(sy)
                    || !float.IsFinite(ex) || !float.IsFinite(ey)
                    || !float.IsFinite(tx) || !float.IsFinite(ty)
                    || targetId < -1
                    || !float.IsFinite(dropFrac) || dropFrac < 0f || dropFrac > 1f
                    || !float.IsFinite(ch) || ch < 0f
                    || !float.IsFinite(fh) || fh < 0f)
                    throw new InvalidDataException("Corrupt RyougiShikiD vault snapshot state.");

                Phase = (RyougiShikiDPhase)phaseByte;
                VaultTimer = vTimer;
                VaultDuration = vDur;
                VaultStartPos = new Vector2(sx, sy);
                VaultEndPos = new Vector2(ex, ey);
                VaultTargetPos = new Vector2(tx, ty);
                VaultTargetId = targetId;
                VaultDropFraction = dropFrac;
                CasterHeight = ch;
                FallStartHeight = fh;
                KnifeDropped = dropped;
            }
        }

        internal override void ResetSnapshotState()
        {
            knives.Clear();
            nextKnifeId = 0;
            ResetVaultState();
        }
    }
}
