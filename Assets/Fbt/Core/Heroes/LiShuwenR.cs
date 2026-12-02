using System;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    /// <summary>
    /// Li Shuwen R (li_shuwen_r): 0.5s unit-targeted cast that teleports past the target along Shuwen's
    /// cast direction for 3 rapid strikes (each with knockback and stun), then teleports to the opposite side for 3 more strikes.
    /// </summary>
    public sealed class LiShuwenR : Ability
    {
        public const string Name = "li_shuwen_r";
        public const int AnimCount = 5;
        // Fixed 6-hit kata: attack_1 -> zp2 -> cc | [teleport] | attack_1 -> zp -> attack_2 (finisher).
        static readonly int[] StrikeAnimOrder = { 0, 4, 2, 0, 3, 1 };

        public int CombatLevel { get; set; } = 2;
        public float CastRange { get; private set; }
        public float LeashRange { get; private set; }
        public float TeleportOffset { get; private set; }
        public int StrikesPerPhase { get; private set; } = 3;
        public float StrikeWindup { get; private set; }
        public float StrikeInterval { get; private set; }
        public float StrikeDamageMultiplier { get; private set; }
        public float StrikeKnockbackDistance { get; private set; }
        public float StrikeKnockbackDuration { get; private set; }
        public float StrikeStunDuration { get; private set; }
        public float DisorientDuration { get; private set; } = 2.5f;
        public float DisorientStepDegrees { get; private set; } = 85f;
        public float DisorientMinOffset { get; private set; } = 70f;
        public float GlassesRange { get; private set; } = 1100f;
        public float GlassesSpeed { get; private set; } = 1650f;
        public float GlassesRadius { get; private set; } = 95f;

        public bool Active { get; private set; }
        public int TargetId { get; private set; } = -1;
        public int StrikeIndex { get; private set; }
        public bool WaitingHit { get; private set; }
        public float Timer { get; private set; }
        public Vector2 SavedTargetFacing { get; private set; }
        public int StrikeSeq { get; private set; }
        public int HitSeq { get; private set; }
        public int CurrentAnimIndex { get; private set; } = -1;
        public int ActiveProjectileId { get; private set; } = -1;
        public int GlassesThrowSeq { get; private set; }
        bool blinkGranted;

        public bool IsCastingGlassesThrow(Unit caster) => caster?.Casting == this && caster.CastTarget.Unit == null;

        public static LiShuwenR FromData()
        {
            var kv = HeroData.Ability(Name);
            var values = Kv1.Block(kv, "AbilityValues");
            return new LiShuwenR
            {
                CombatLevel = (int)Kv1.Float(kv, "CombatLevel", 2f),
                CastTime = Kv1.Float(values, "custom_cast_time"),
                Cooldown = Kv1.Float(values, "custom_cooldown"),
                CastRange = Kv1.Float(values, "cast_range"),
                LeashRange = Kv1.Float(values, "leash_range"),
                TeleportOffset = Kv1.Float(values, "teleport_offset"),
                StrikesPerPhase = Math.Max(1, (int)Kv1.Float(values, "strikes_per_phase", 3f)),
                StrikeWindup = Kv1.Float(values, "strike_windup"),
                StrikeInterval = Kv1.Float(values, "strike_interval"),
                StrikeDamageMultiplier = Kv1.Float(values, "strike_damage_multiplier"),
                StrikeKnockbackDistance = Kv1.Float(values, "strike_knockback_distance"),
                StrikeKnockbackDuration = Kv1.Float(values, "strike_knockback_duration"),
                StrikeStunDuration = Kv1.Float(values, "strike_stun_duration"),
                DisorientDuration = Kv1.Float(values, "disorient_duration", 2.5f),
                DisorientStepDegrees = Kv1.Float(values, "disorient_step_degrees", 85f),
                DisorientMinOffset = Kv1.Float(values, "disorient_min_offset", 70f),
                GlassesRange = Kv1.Float(values, "glasses_range", 1100f),
                GlassesSpeed = Kv1.Float(values, "glasses_speed", 1650f),
                GlassesRadius = Kv1.Float(values, "glasses_radius", 95f),
            };
        }

        public static LiShuwenR Of(Unit unit)
        {
            if (unit == null) return null;
            if (unit.Loadout == Loadouts.LiShuwen && unit.Abilities.Count > 3 && unit.Abilities[3] is LiShuwenR r)
                return r;
            for (int i = 0; i < unit.Abilities.Count; i++)
                if (unit.Abilities[i] is LiShuwenR found) return found;
            return null;
        }

        public override bool RequiresUnitTarget => true;
        public override bool AllowsPointTarget(Unit caster) => LiShuwenTalents.HasPhantomAssault(caster);
        public override float UnitCastRange => CastRange;
        public override float RangeHint => CastRange;
        public override float RangeHintFor(Unit caster) => LiShuwenTalents.HasPhantomAssault(caster) ? GlassesRange : CastRange;
        public override bool AimOnHudClick => true;
        public override DamageKind DamageKind => DamageKind.Magical;
        public override DamageKind DamageKindFor(Unit caster) => LiShuwenTalents.SkillDamageKind(caster);
        public override int BaseCombatLevel => CombatLevel;
        public override int EffectiveCombatLevel(Unit caster) => LiShuwenTalents.EffectiveSkillLevel(caster, CombatLevel);

        protected internal override bool CanCast(Simulation sim, Unit caster) => !Active;

        protected internal override bool CanTarget(Simulation sim, Unit caster, CastTarget target)
        {
            if (caster.Casting == this) return true;
            if (target.Unit == null) return LiShuwenTalents.HasPhantomAssault(caster);
            return sim.CanHitEnemy(caster, target.Unit, isDirect: true)
                && sim.IsVisibleToTeam(target.Unit, caster.Team);
        }

        protected internal override bool CanCompleteCast(Simulation sim, Unit caster, CastTarget target)
        {
            if (target.Unit == null) return LiShuwenTalents.HasPhantomAssault(caster);
            return sim.CanHitEnemy(caster, target.Unit, isDirect: true)
                && sim.IsVisibleToTeam(target.Unit, caster.Team)
                && Vector2.DistanceSquared(caster.Position, sim.SeenPosition(caster, target.Unit)) <= LeashRange * LeashRange;
        }

        internal override bool BlocksActions(Unit caster) => Active;
        internal override bool IsDirectOnlyActive(Unit caster) => Active && LiShuwenTalents.HasPhantomAssault(caster);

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
            if (victim == null)
            {
                if (!LiShuwenTalents.HasPhantomAssault(caster)) return;
                var dir = Simulation.SafeDirection(caster.Position, target.Point, caster.Facing, out _);
                Simulation.Face(caster, dir, instant: true);
                var pp = ProjectileParams.Linear(GlassesRadius, EffectiveCombatLevel(caster), destroyOnHit: true, dieWithSource: true);
                float duration = GlassesSpeed > 0f ? GlassesRange / GlassesSpeed + 0.15f : 0.75f;
                var proj = sim.LaunchProjectile(caster, this, dir, GlassesSpeed, GlassesRange, duration, pp);
                ActiveProjectileId = proj.Id;
                GlassesThrowSeq++;
                return;
            }
            if (!sim.CanHitEnemy(caster, victim, isDirect: true)) return;
            if (Vector2.Distance(caster.Position, sim.SeenPosition(caster, victim)) > LeashRange) return;

            StartStrikeSequence(sim, caster, victim, Simulation.SafeForward(caster));
        }

        void StartStrikeSequence(Simulation sim, Unit caster, Unit victim, Vector2 approachDir)
        {
            var normApproach = approachDir.LengthSquared() > 1e-6f ? Vector2.Normalize(approachDir) : Simulation.SafeForward(caster);
            TargetId = victim.Id;
            // Negated approach direction so Phase 1 teleports past the target (+approachDir) and strikes back along -approachDir.
            SavedTargetFacing = -normApproach;

            caster.ClearPendingCast();
            caster.ClearPendingItem();
            caster.AttackWardId = -1;
            caster.AttackSwingRemaining = 0f;

            Active = true;
            StrikeIndex = 0;
            blinkGranted = false;
            TeleportRelativeToTarget(sim, caster, victim, behind: true);
            BeginStrike();
        }

        protected internal override float EstimateProjectileHitDamage(Simulation sim, Unit source, Projectile projectile, Unit target) =>
            source != null && target != null
                ? LiShuwenTalents.EstimateSkillDamage(sim, source, target, source.Agility * StrikeDamageMultiplier)
                : 0f;

        protected internal override bool OnProjectileParried(Simulation sim, Unit source, Projectile projectile, Unit parrier)
        {
            if (projectile != null && ActiveProjectileId == projectile.Id)
                ActiveProjectileId = -1;
            return true;
        }

        protected internal override void OnProjectileHit(Simulation sim, Unit source, Projectile projectile, Unit target)
        {
            if (projectile != null && ActiveProjectileId == projectile.Id)
                ActiveProjectileId = -1;
            if (projectile == null || projectile.Parried || source == null || target == null || target.Id == source.Id) return;
            if (Active || !source.IsAlive || source.IsStunned
                || source.IsComboAnchored || source.HasActionBlocker || source.HasModifierActionBlocker)
                return;
            if (!sim.CanHitEnemy(source, target, isDirect: true)) return;

            if (source.Dash != null) sim.EndDash(source, DashEnd.Interrupted);
            if (source.Casting != null) sim.CancelCast(source, startCooldown: false);
            StartStrikeSequence(sim, source, target, projectile.Direction);
        }

        protected internal override void OnProjectileFinish(Simulation sim, Unit source, Projectile projectile, ProjectileEnd reason)
        {
            if (projectile != null && ActiveProjectileId == projectile.Id)
                ActiveProjectileId = -1;
        }

        internal override bool StepPostTurn(Simulation sim, Unit caster, float dt)
        {
            if (!Active) return false;
            var victim = sim.GetUnit(TargetId);
            if (!caster.IsAlive || caster.IsStunned || victim == null || !victim.IsAlive || !victim.IsTargetable || victim.IsHiddenByItem)
            {
                StopSequence();
                return false;
            }

            var faceDir = Simulation.SafeDirection(caster.Position, victim.Position, caster.Facing, out _);
            Simulation.Face(caster, faceDir, instant: true);

            // Lunge forward INTO the punch during the 0.10s windup, then plant feet solid on impact (zero ice-skating).
            if (WaitingHit && StrikeWindup > 1e-4f)
            {
                var axis = SavedTargetFacing.LengthSquared() > 1e-6f ? SavedTargetFacing : -Simulation.SafeForward(caster);
                var strikeAxis = StrikeIndex < StrikesPerPhase ? axis : -axis;
                float ahead = Vector2.Dot(victim.Position - caster.Position, strikeAxis);
                const float contactSep = 105f;
                float budget = ahead - contactSep;
                float speed = StrikeKnockbackDistance / StrikeWindup;
                if (speed > 0f && budget > 1e-3f)
                {
                    float step = Math.Min(budget, speed * dt);
                    var desired = caster.Position + strikeAxis * step;
                    if (sim.Nav != null && sim.Nav.IsLoaded && !sim.Nav.TraceSegment(caster.Position, desired, out var safe))
                        desired = safe;
                    caster.Position = sim.FindClearSpace(caster, desired);
                }
            }

            Timer -= dt;
            if (Timer > 1e-4f) return true;

            if (WaitingHit)
            {
                var seen = sim.SeenPosition(caster, victim);
                var strikeDir = Simulation.SafeDirection(caster.Position, seen, caster.Facing, out _);
                Simulation.Face(caster, strikeDir, instant: true);
                var def = sim.ResolveDefense(victim, EffectiveCombatLevel(caster), strikeDir, caster.Position, canParry: false, out _, seen,
                    blockedDamage: LiShuwenTalents.EstimateSkillDamage(sim, caster, victim, caster.Agility * StrikeDamageMultiplier));
                if (def != DefenseResult.Blocked && def != DefenseResult.Parried)
                {
                    float dealt = LiShuwenTalents.DealSkillDamage(sim, caster, victim, caster.Agility * StrikeDamageMultiplier,
                        out bool landed, grantBlink: !blinkGranted);
                    if (landed) blinkGranted = true;
                    bool countered = sim.IsAuthority ? dealt <= 0f : LiShuwenF.Of(victim)?.Stage == LiShuwenFStage.Stance;
                    if (!countered)
                    {
                        HitSeq++;
                        if (victim.IsAlive)
                        {
                            if (StrikeStunDuration > 0f)
                                sim.ApplyModifier<StunModifier>(victim, caster, StrikeStunDuration);
                            if (StrikeKnockbackDistance > 0f && StrikeKnockbackDuration > 0f)
                                sim.ApplyKnockback(victim, caster, strikeDir, StrikeKnockbackDistance, StrikeKnockbackDuration);
                            if (LiShuwenTalents.HasPhantomAssault(caster))
                                ApplyDisorient(sim, caster, victim, StrikeIndex);
                        }
                    }
                }

                if (!victim.IsAlive || StrikeIndex + 1 >= StrikesPerPhase * 2)
                {
                    StopSequence();
                    return true;
                }
                WaitingHit = false;
                Timer = StrikeInterval;
                return true;
            }

            StrikeIndex++;
            if (StrikeIndex == StrikesPerPhase)
                TeleportRelativeToTarget(sim, caster, victim, behind: false);
            BeginStrike();
            return true;
        }

        void TeleportRelativeToTarget(Simulation sim, Unit caster, Unit victim, bool behind)
        {
            var axis = SavedTargetFacing.LengthSquared() > 1e-6f ? SavedTargetFacing : -Simulation.SafeForward(caster);
            var desired = victim.Position + (behind ? -axis : axis) * TeleportOffset;
            caster.Position = sim.FindClearSpace(caster, desired);
            caster.LastTeleportTick = sim.Tick;
            caster.MoveTarget = null;
            caster.Knockback = null;
            var faceDir = Simulation.SafeDirection(caster.Position, victim.Position, behind ? axis : -axis, out _);
            Simulation.Face(caster, faceDir, instant: true);
        }

        void BeginStrike()
        {
            CurrentAnimIndex = StrikeAnimOrder[StrikeIndex % StrikeAnimOrder.Length];
            StrikeSeq++;
            WaitingHit = true;
            Timer = StrikeWindup;
        }

        void StopSequence()
        {
            Active = false;
            TargetId = -1;
            StrikeIndex = 0;
            WaitingHit = false;
            Timer = 0f;
            SavedTargetFacing = default;
        }

        internal override void OnOwnerStunned(Simulation sim, Unit caster, bool subTick) => StopSequence();
        internal override void OnOwnerKilled(Simulation sim, Unit caster)
        {
            StopSequence();
            ActiveProjectileId = -1;
        }
        internal override void CancelActive(Simulation sim, Unit caster) => StopSequence();

        internal override void OnRoundReset(Simulation sim, Unit caster) => ResetSnapshotState();

        internal override void ResetSnapshotState()
        {
            StopSequence();
            StrikeSeq = 0;
            HitSeq = 0;
            CurrentAnimIndex = -1;
            ActiveProjectileId = -1;
            GlassesThrowSeq = 0;
        }

        internal override bool HasSnapshotState =>
            Active || StrikeSeq != 0 || HitSeq != 0 || CurrentAnimIndex >= 0 || ActiveProjectileId >= 0 || GlassesThrowSeq != 0;

        internal override void WriteState(BinaryWriter w)
        {
            w.Write(Active);
            w.Write(TargetId);
            w.Write((byte)StrikeIndex);
            w.Write(WaitingHit);
            w.Write(Timer);
            w.Write(SavedTargetFacing.X);
            w.Write(SavedTargetFacing.Y);
            w.Write(StrikeSeq);
            w.Write(HitSeq);
            w.Write((sbyte)CurrentAnimIndex);
            w.Write(ActiveProjectileId);
            w.Write(GlassesThrowSeq);
        }

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            Active = r.ReadBoolean();
            TargetId = r.ReadInt32();
            StrikeIndex = r.ReadByte();
            WaitingHit = r.ReadBoolean();
            Timer = r.ReadSingle();
            float fx = r.ReadSingle();
            float fy = r.ReadSingle();
            StrikeSeq = r.ReadInt32();
            HitSeq = r.ReadInt32();
            CurrentAnimIndex = r.ReadSByte();
            ActiveProjectileId = r.ReadInt32();
            GlassesThrowSeq = r.ReadInt32();

            if (!(Timer >= 0f && Timer <= 10f)
                || !float.IsFinite(fx) || !float.IsFinite(fy)
                || StrikeIndex > 32
                || CurrentAnimIndex < -1 || CurrentAnimIndex >= AnimCount
                || StrikeSeq < 0
                || HitSeq < 0
                || ActiveProjectileId < -1
                || GlassesThrowSeq < 0
                || TargetId < -1 || (TargetId >= 0 && sim.GetUnit(TargetId) == null)
                || (Active && TargetId < 0))
                throw new InvalidDataException("Bad LiShuwenR state.");

            var f = new Vector2(fx, fy);
            SavedTargetFacing = f.LengthSquared() > 1e-6f ? Vector2.Normalize(f) : default;
        }

        void ApplyDisorient(Simulation sim, Unit caster, Unit victim, int strikeIndex)
        {
            if (!sim.IsAuthority || !(DisorientDuration > 0f) || !sim.CanAffect(caster, victim, isDirect: true)) return;
            var mod = LiShuwenDisorientModifier.Of(victim);
            float currentYaw = mod != null ? mod.YawDegrees : 0f;
            float nextYaw = ComputeNextDisorientYaw(currentYaw, strikeIndex, StrikesPerPhase, DisorientStepDegrees, DisorientMinOffset, out float step);
            if (mod == null)
            {
                mod = new LiShuwenDisorientModifier
                {
                    Parent = victim,
                    Caster = caster,
                    Remaining = DisorientDuration,
                    TotalDuration = DisorientDuration,
                    YawDegrees = nextYaw,
                    LastStepDegrees = step,
                    HitSeq = 1,
                };
                mod.ScrambleLayout(sim, caster, victim, 1);
                victim.modifiers.Add(mod);
                return;
            }
            mod.Caster = caster;
            mod.Remaining = Math.Max(mod.Remaining, DisorientDuration);
            mod.TotalDuration = Math.Max(mod.TotalDuration, DisorientDuration);
            mod.YawDegrees = nextYaw;
            mod.LastStepDegrees = step;
            mod.HitSeq++;
            mod.ScrambleLayout(sim, caster, victim, mod.HitSeq);
        }

        internal static float NormalizeYaw(float degrees)
        {
            if (!float.IsFinite(degrees)) return 0f;
            float a = degrees % 360f;
            if (a > 180f) a -= 360f;
            else if (a < -180f) a += 360f;
            return a;
        }

        internal static float ComputeNextDisorientYaw(float currentYaw, int strikeIndex, int strikesPerPhase,
            float stepDegrees, float minOffsetDegrees, out float appliedDelta)
        {
            float dir = strikesPerPhase > 0 && strikeIndex >= strikesPerPhase ? -1f : 1f;
            float baseStep = MathF.Max(15f, MathF.Abs(stepDegrees));
            float minOff = Math.Clamp(minOffsetDegrees, 0f, 150f);
            float delta = dir * baseStep;
            float candidate = NormalizeYaw(currentYaw + delta);
            if (minOff > 0f && MathF.Abs(candidate) < minOff)
            {
                float push = dir > 0f ? (minOff - candidate) + 25f : -(minOff + candidate) - 25f;
                delta += push;
                candidate = NormalizeYaw(currentYaw + delta);
            }
            appliedDelta = Math.Clamp(delta, -359f, 359f);
            return candidate;
        }
    }

    /// <summary>
    /// Camera &amp; control disorientation debuff applied on each landed strike of talented Li Shuwen R
    /// (<see cref="LiShuwenTalents.PhantomAssault"/>). Rotates the afflicted player's camera around their view focus
    /// and randomly permutes their active skill and inventory keybind layouts on each hit.
    /// </summary>
    public sealed class LiShuwenDisorientModifier : Modifier
    {
        public const int SkillSlotCount = 8;
        public const int ItemSlotCount = ItemCatalog.MainSlotCount;

        readonly byte[] skillKeySlots = { 0, 1, 2, 3, 4, 5, 6, 7 };
        readonly byte[] itemKeySlots = { 0, 1, 2, 3, 4, 5 };

        public float YawDegrees { get; internal set; }
        public float LastStepDegrees { get; internal set; }
        public float TotalDuration { get; internal set; } = 2.5f;
        public int HitSeq { get; internal set; }

        public override bool CanDispel(bool strong, bool buffs, bool debuffs) => debuffs;

        /// <summary>Keybind slot (0..7) that currently activates <paramref name="actualSlot"/>.</summary>
        public int SkillKeyForSlot(int actualSlot) =>
            (uint)actualSlot < SkillSlotCount ? skillKeySlots[actualSlot] : actualSlot;

        /// <summary>Actual ability slot (0..7) triggered when pressing keybind <paramref name="keySlot"/>.</summary>
        public int SkillSlotForKey(int keySlot)
        {
            if ((uint)keySlot >= SkillSlotCount) return keySlot;
            for (int i = 0; i < SkillSlotCount; i++)
                if (skillKeySlots[i] == keySlot) return i;
            return keySlot;
        }

        /// <summary>Item keybind slot (0..5) that currently activates inventory slot <paramref name="actualItemSlot"/>.</summary>
        public int ItemKeyForSlot(int actualItemSlot) =>
            (uint)actualItemSlot < ItemSlotCount ? itemKeySlots[actualItemSlot] : actualItemSlot;

        /// <summary>Actual inventory slot (0..5) triggered when pressing item keybind <paramref name="keyItemSlot"/>.</summary>
        public int ItemSlotForKey(int keyItemSlot)
        {
            if ((uint)keyItemSlot >= ItemSlotCount) return keyItemSlot;
            for (int i = 0; i < ItemSlotCount; i++)
                if (itemKeySlots[i] == keyItemSlot) return i;
            return keyItemSlot;
        }

        public static LiShuwenDisorientModifier Of(Unit unit)
        {
            if (unit != null)
                for (int i = 0; i < unit.modifiers.Count; i++)
                    if (unit.modifiers[i] is LiShuwenDisorientModifier m) return m;
            return null;
        }

        internal void ScrambleLayout(Simulation sim, Unit caster, Unit victim, int hitSeq)
        {
            ulong state = MixSeed(sim?.Tick ?? 0, caster?.Id ?? 0, victim?.Id ?? 0, hitSeq,
                victim?.Position ?? default, caster?.Position ?? default);

            Span<int> eligible = stackalloc int[SkillSlotCount];
            int eligibleCount = 0;
            if (victim != null)
            {
                var slots = Loadouts.Slots(victim.Loadout);
                for (int s = 0; s < SkillSlotCount && s < slots.Count; s++)
                {
                    int abIdx = slots[s];
                    if (abIdx < 0 || abIdx >= victim.Abilities.Count) continue;
                    if (victim.Abilities[abIdx].IsPassive) continue;
                    if (sim != null && !sim.IsSlotVisible(victim, abIdx)) continue;
                    eligible[eligibleCount++] = s;
                }
            }
            ShuffleSubsetDerangement(skillKeySlots, eligible.Slice(0, eligibleCount), ref state);

            Span<int> allItems = stackalloc int[ItemSlotCount];
            for (int i = 0; i < ItemSlotCount; i++) allItems[i] = i;
            ShuffleSubsetDerangement(itemKeySlots, allItems, ref state);
        }

        static void ShuffleSubsetDerangement(byte[] map, ReadOnlySpan<int> subset, ref ulong state)
        {
            int n = subset.Length;
            Span<byte> prev = stackalloc byte[map.Length];
            for (int i = 0; i < map.Length; i++) prev[i] = map[i];

            for (int i = 0; i < map.Length; i++) map[i] = (byte)i;
            if (n < 2) return;

            Span<int> values = stackalloc int[n];
            for (int attempt = 0; attempt < 12; attempt++)
            {
                for (int i = 0; i < n; i++) values[i] = subset[i];
                for (int i = n - 1; i > 0; i--)
                {
                    int j = (int)(NextU64(ref state) % (ulong)(i + 1));
                    (values[i], values[j]) = (values[j], values[i]);
                }

                bool derangement = true;
                bool changed = false;
                for (int i = 0; i < n; i++)
                {
                    if (values[i] == subset[i]) { derangement = false; break; }
                    if (values[i] != prev[subset[i]]) changed = true;
                }
                if (derangement && (changed || n == 2))
                {
                    for (int i = 0; i < n; i++) map[subset[i]] = (byte)values[i];
                    return;
                }
            }

            // Guaranteed fallback: Sattolo cyclic shift (every element moves, and picks a shift different from prev when n >= 3).
            int shift = 1 + (int)(NextU64(ref state) % (ulong)(n - 1));
            if (n >= 3 && subset[shift % n] == prev[subset[0]])
                shift = shift % (n - 1) + 1;
            for (int i = 0; i < n; i++)
                map[subset[i]] = (byte)subset[(i + shift) % n];
        }

        static ulong MixSeed(long tick, int casterId, int victimId, int hitSeq, Vector2 victimPos, Vector2 casterPos)
        {
            ulong h = 0x9E3779B97F4A7C15UL;
            h ^= (ulong)tick + 0xBF58476D1CE4E5B9UL;
            h = SplitMix64(h);
            h ^= ((ulong)(uint)casterId << 32) | (uint)victimId;
            h = SplitMix64(h);
            h ^= ((ulong)(uint)hitSeq << 32) | (uint)BitConverter.SingleToInt32Bits(victimPos.X);
            h = SplitMix64(h);
            h ^= ((ulong)(uint)BitConverter.SingleToInt32Bits(victimPos.Y) << 32) | (uint)BitConverter.SingleToInt32Bits(casterPos.X);
            h = SplitMix64(h);
            return h == 0 ? 0xD1B54A32D192ED03UL : h;
        }

        static ulong NextU64(ref ulong state)
        {
            state += 0x9E3779B97F4A7C15UL;
            return SplitMix64(state);
        }

        static ulong SplitMix64(ulong x)
        {
            x = (x ^ (x >> 30)) * 0xBF58476D1CE4E5B9UL;
            x = (x ^ (x >> 27)) * 0x94D049BB133111EBUL;
            return x ^ (x >> 31);
        }

        internal override void Write(BinaryWriter w)
        {
            w.Write(YawDegrees);
            w.Write(LastStepDegrees);
            w.Write(TotalDuration);
            w.Write(HitSeq);
            for (int i = 0; i < SkillSlotCount; i++) w.Write(skillKeySlots[i]);
            for (int i = 0; i < ItemSlotCount; i++) w.Write(itemKeySlots[i]);
        }

        internal override void Read(BinaryReader r)
        {
            YawDegrees = r.ReadSingle();
            LastStepDegrees = r.ReadSingle();
            TotalDuration = r.ReadSingle();
            HitSeq = r.ReadInt32();
            int skillMask = 0;
            for (int i = 0; i < SkillSlotCount; i++)
            {
                byte v = r.ReadByte();
                if (v >= SkillSlotCount) throw new InvalidDataException("Bad LiShuwenDisorient skill map.");
                skillKeySlots[i] = v;
                skillMask |= 1 << v;
            }
            int itemMask = 0;
            for (int i = 0; i < ItemSlotCount; i++)
            {
                byte v = r.ReadByte();
                if (v >= ItemSlotCount) throw new InvalidDataException("Bad LiShuwenDisorient item map.");
                itemKeySlots[i] = v;
                itemMask |= 1 << v;
            }
            if (!float.IsFinite(YawDegrees) || MathF.Abs(YawDegrees) > 180.01f
                || !float.IsFinite(LastStepDegrees) || MathF.Abs(LastStepDegrees) > 360.01f
                || !(TotalDuration > 0f && TotalDuration <= 60f)
                || HitSeq < 0
                || skillMask != (1 << SkillSlotCount) - 1
                || itemMask != (1 << ItemSlotCount) - 1)
                throw new InvalidDataException("Bad LiShuwenDisorient modifier.");
        }
    }
}
