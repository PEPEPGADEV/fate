using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    public enum BillyComboStage : byte
    {
        None = 0,
        Leap = 1,
        Aiming = 2,
        FinishHold = 3,
    }

    public enum BillyShotZone : byte
    {
        Miss = 0,
        Body = 1,
        Head = 2,
    }

    /// <summary>
    /// Billy G combo (billy_combo — Six-Shot Hollow Sight / «Шесть выстрелов»):
    /// Requires <see cref="ItemId.BillyRelic"/> and is once per round in round matches (240 s CD, LVL 3).
    /// Billy leaps backward reloading all 6 revolver rounds while shifting the camera into first-person iron-sight
    /// aiming, revealing every living enemy through fog and walls. Pressing Q (or LMB in View) fires up to 6
    /// global-range high-velocity LVL 3 wall-piercing shots wherever Billy aims with a chambering delay between
    /// rounds; damage scales up with shot distance from <see cref="CloseRangeDamageMult"/> at close range to full
    /// sniper power at <see cref="FullRangeDist"/>, body shots never stun, long-range headshots
    /// (<see cref="StunMinRange"/>+) apply a brief stun subject to a per-target lockout (<see cref="StunTargetCooldown"/>)
    /// to prevent permastunning, and the 6th final round stacks an additional multiplier.
    /// Strong undispellable stun, death, or own Stop/cancel exits early.
    /// </summary>
    public sealed class BillyCombo : Ability, IFirstPersonAimAbility
    {
        public const string Name = "billy_combo";
        public const float FirstPersonEyeHeight = 180f;
        const int MaxActiveRays = 16;

        public const int CueLeapReload = 1;
        public const int CueAimEnter = 2;
        public const int CueShot = 3;
        public const int CueFinalShot = 4;
        public const int CueHit = 5;
        public const int CueFinalHit = 6;
        public const int CueEnd = 7;
        public const int CueHeadshotHit = 8;
        public const int CueFinalHeadshotHit = 9;

        public const byte VariantShot = 1;
        public const byte VariantFinalShot = 2;

        struct ShotRay
        {
            public int ProjectileId;
            public Vector2 Origin;
            public float OriginZ;
            public float PitchRad;
        }

        struct StunLockout
        {
            public int TargetId;
            public float Remaining;
        }

        public static short EncodeCue(int kind, int extra = -1) =>
            (short)((kind << 10) | (extra >= 0 ? (extra & 0x3FF) : 0x3FF));

        public static void DecodeCue(int secondaryId, out int kind, out int extra)
        {
            kind = (secondaryId >> 10) & 0x1F;
            int raw = secondaryId & 0x3FF;
            extra = raw == 0x3FF ? -1 : raw;
        }

        public int CombatLevel { get; set; } = 3;
        public float LeapDistance { get; set; } = 420f;
        public float LeapSpeed { get; set; } = 1200f;
        public float LeapHeight { get; set; } = 110f;
        public float AimDuration { get; set; } = 10f;
        public float CancelGrace { get; set; } = 0.35f;
        public int MaxShots { get; set; } = 6;
        public float ShotCooldown { get; set; } = 0.55f;
        public float FinishHoldDuration { get; set; } = 0.55f;
        public float ShotRange { get; set; } = 25000f;
        public float ShotWidth { get; set; } = 72f;
        public float ShotSpeed { get; set; } = 24000f;
        public float AgiMult { get; set; } = 3.40f;
        public float CloseRangeDist { get; set; } = 600f;
        public float FullRangeDist { get; set; } = 1800f;
        public float CloseRangeDamageMult { get; set; } = 0.50f;
        public float FinalShotMult { get; set; } = 1.5f;
        public float HitStun { get; set; } = 0.0f;
        public float HeadshotMult { get; set; } = 1.30f;
        public float HeadshotStun { get; set; } = 0.35f;
        public float StunMinRange { get; set; } = 1000f;
        public float StunTargetCooldown { get; set; } = 1.5f;
        public float HeadshotRadius { get; set; } = 26f;
        public float HeadshotHeightBelow { get; set; } = 20f;
        public float HeadshotHeightAbove { get; set; } = 24f;

        public BillyComboStage Stage { get; private set; }
        public float StageElapsed { get; private set; }
        public float StageDuration { get; private set; }
        public Vector2 AimDir { get; private set; } = Vector2.UnitX;
        public float LastShotPitch { get; private set; }
        public int ShotsRemaining { get; private set; }
        public int ShotsFired { get; private set; }
        public float ShotDelayRemaining { get; private set; }
        public bool UsedThisRound { get; internal set; }

        readonly List<ShotRay> activeRays = new List<ShotRay>(MaxActiveRays);
        readonly List<StunLockout> stunLockouts = new List<StunLockout>(MaxActiveRays);

        public BillyComboShot ShotAbility { get; internal set; }

        public bool Active => Stage != BillyComboStage.None;
        public float LeapDuration => LeapSpeed > 1f ? Math.Max(0.18f, LeapDistance / LeapSpeed) : 0.35f;
        public float StageProgress => StageDuration > 1e-4f ? Math.Clamp(StageElapsed / StageDuration, 0f, 1f) : 1f;

        public static BillyCombo FromData()
        {
            var kv = HeroData.Ability(Name);
            var v = Kv1.Block(kv, "AbilityValues");
            return new BillyCombo
            {
                CombatLevel = Math.Max(1, (int)Kv1.Float(kv, "CombatLevel", 3f)),
                CastTime = Math.Max(0f, Kv1.Float(v, "custom_cast_time", 0.25f)),
                Cooldown = Math.Max(0f, Kv1.Float(v, "custom_cooldown", 240f)),
                LeapDistance = Math.Max(80f, Kv1.Float(v, "leap_distance", 420f)),
                LeapSpeed = Math.Max(200f, Kv1.Float(v, "leap_speed", 1200f)),
                LeapHeight = Math.Max(0f, Kv1.Float(v, "leap_height", 110f)),
                AimDuration = Math.Max(1f, Kv1.Float(v, "aim_duration", 10f)),
                CancelGrace = Math.Max(0f, Kv1.Float(v, "cancel_grace", 0.35f)),
                MaxShots = Math.Clamp((int)Kv1.Float(v, "max_shots", 6f), 1, 12),
                ShotCooldown = Math.Max(0.05f, Kv1.Float(v, "shot_cooldown", 0.55f)),
                FinishHoldDuration = Math.Max(0.1f, Kv1.Float(v, "finish_hold", 0.55f)),
                ShotRange = Math.Max(500f, Kv1.Float(v, "shot_range", 25000f)),
                ShotWidth = Math.Max(24f, Kv1.Float(v, "shot_width", 72f)),
                ShotSpeed = Math.Max(1000f, Kv1.Float(v, "shot_speed", 24000f)),
                AgiMult = Math.Max(0f, Kv1.Float(v, "agi_mult", 3.40f)),
                CloseRangeDist = Math.Max(0f, Kv1.Float(v, "close_range_dist", 600f)),
                FullRangeDist = Math.Max(1f, Kv1.Float(v, "full_range_dist", 1800f)),
                CloseRangeDamageMult = Math.Clamp(Kv1.Float(v, "close_range_damage_mult", 0.50f), 0.1f, 1f),
                FinalShotMult = Math.Max(1f, Kv1.Float(v, "final_shot_mult", 1.5f)),
                HitStun = Math.Max(0f, Kv1.Float(v, "hit_stun", 0.0f)),
                HeadshotMult = Math.Max(1f, Kv1.Float(v, "headshot_mult", 1.30f)),
                HeadshotStun = Math.Max(0f, Kv1.Float(v, "headshot_stun", 0.35f)),
                StunMinRange = Math.Max(0f, Kv1.Float(v, "stun_min_range", 1000f)),
                StunTargetCooldown = Math.Max(0f, Kv1.Float(v, "stun_target_cooldown", 1.5f)),
                HeadshotRadius = Math.Max(8f, Kv1.Float(v, "headshot_radius", 26f)),
                HeadshotHeightBelow = Math.Max(6f, Kv1.Float(v, "headshot_height_below", 20f)),
                HeadshotHeightAbove = Math.Max(8f, Kv1.Float(v, "headshot_height_above", 24f)),
            };
        }

        public static BillyCombo Of(Unit unit)
        {
            if (unit == null) return null;
            var list = unit.Abilities;
            if (unit.Loadout == Loadouts.Billy)
                return list.Count > 7 ? list[7] as BillyCombo : null;
            for (int i = 0; i < list.Count; i++)
                if (list[i] is BillyCombo g) return g;
            return null;
        }

        internal static float GroundHeight(Simulation sim, Vector2 pos) =>
            sim?.Nav != null && sim.Nav.IsLoaded ? sim.Nav.GroundHeight(pos.X, pos.Y) : 0f;

        internal static float EyeOriginZ(Simulation sim, Unit caster) =>
            caster != null
                ? GroundHeight(sim, caster.Position) + (sim?.UnitHeight(caster) ?? 0f) + FirstPersonEyeHeight
                : FirstPersonEyeHeight;

        /// <summary>Returns the exact 3D eye-ray elevation pitch (radians) from <paramref name="caster"/> to <paramref name="target"/>'s animated head.</summary>
        public static float HeadshotPitchTo(Simulation sim, Unit caster, Unit target, float maxPitchRad = 0.70f)
        {
            if (caster == null || target == null) return 0f;
            Loadouts.HeadOffset(sim, target, out float headFwd, out float headH);
            var headPos2 = target.Position + SafeTargetFacing(target) * headFwd;
            float dist = MathF.Max(1f, Vector2.Distance(caster.Position, headPos2));
            float originZ = EyeOriginZ(sim, caster);
            float headZ = GroundHeight(sim, target.Position) + (sim?.UnitHeight(target) ?? 0f) + headH;
            return Math.Clamp(MathF.Atan2(headZ - originZ, dist), -maxPitchRad, maxPitchRad);
        }

        static Vector2 SafeTargetFacing(Unit target) =>
            target != null && target.Facing.LengthSquared() > 1e-6f ? Vector2.Normalize(target.Facing) : Vector2.UnitX;

        /// <summary>Looks up the stored 3D launch ray for an in-flight <see cref="BillyCombo"/> projectile.</summary>
        public bool TryGetShotRay(int projectileId, out Vector2 origin, out float originZ, out float pitchRad)
        {
            for (int i = activeRays.Count - 1; i >= 0; i--)
            {
                if (activeRays[i].ProjectileId == projectileId)
                {
                    origin = activeRays[i].Origin;
                    originZ = activeRays[i].OriginZ;
                    pitchRad = activeRays[i].PitchRad;
                    return true;
                }
            }
            origin = default;
            originZ = 0f;
            pitchRad = 0f;
            return false;
        }

        /// <summary>
        /// Evaluates whether a 3D eye ray intersects <paramref name="target"/>'s 3D head or body cylinder (including airborne
        /// <see cref="Simulation.UnitHeight"/> and steep pitch angles via exact ray-cylinder chord Z overlap).
        /// Shared by <see cref="BillyCombo"/>, Red 1 <see cref="BillyQ"/>, and the first-person reticle lock preview.
        /// </summary>
        public static BillyShotZone EvaluateRayZone(
            Simulation sim, Vector2 origin, float originZ, Vector2 dir2, float pitchRad,
            float maxRange, float bodyHalfWidth, float headRadius, float headBelow, float headAbove, Unit target)
        {
            if (target == null || !target.IsAlive) return BillyShotZone.Miss;
            if (dir2.LengthSquared() < 1e-6f) return BillyShotZone.Miss;
            dir2 = Vector2.Normalize(dir2);

            float tanPitch = MathF.Tan(pitchRad);
            float targetFootZ = GroundHeight(sim, target.Position) + (sim?.UnitHeight(target) ?? 0f);
            Loadouts.HeadOffset(sim, target, out float headFwd, out float headH);

            float targetHull = target.HullRadius;
            float extraHull = target.ExtraHullRadius;
            if (target.Kind != UnitKind.Ward)
            {
                var headPos2 = target.Position + SafeTargetFacing(target) * headFwd;
                var deltaH = headPos2 - origin;
                float alongH = Vector2.Dot(deltaH, dir2);
                if (alongH >= -targetHull && alongH <= maxRange + targetHull)
                {
                    float clampedH = MathF.Max(0f, alongH);
                    float effR = headRadius + extraHull * 0.5f + MathF.Min(10f, clampedH * 0.0008f);
                    float perpH = MathF.Abs(deltaH.X * dir2.Y - deltaH.Y * dir2.X);
                    if (perpH <= effR)
                    {
                        float halfChord = MathF.Sqrt(MathF.Max(0f, effR * effR - perpH * perpH));
                        float t0 = MathF.Max(0f, alongH - halfChord);
                        float t1 = MathF.Min(maxRange + targetHull, alongH + halfChord);
                        if (t1 >= t0)
                        {
                            float z0 = (originZ + t0 * tanPitch) - targetFootZ;
                            float z1 = (originZ + t1 * tanPitch) - targetFootZ;
                            float zLo = MathF.Min(z0, z1);
                            float zHi = MathF.Max(z0, z1);
                            if (zHi >= headH - headBelow && zLo <= headH + headAbove)
                                return BillyShotZone.Head;
                        }
                    }
                }
            }

            var deltaB = target.Position - origin;
            float alongB = Vector2.Dot(deltaB, dir2);
            if (alongB < -targetHull || alongB > maxRange + targetHull)
                return BillyShotZone.Miss;
            float clampedB = MathF.Max(0f, alongB);
            float effBodyR = bodyHalfWidth + extraHull + MathF.Min(10f, clampedB * 0.0008f);
            float perpB = MathF.Abs(deltaB.X * dir2.Y - deltaB.Y * dir2.X);
            if (perpB > effBodyR)
                return BillyShotZone.Miss;

            float bodyHalfChord = MathF.Sqrt(MathF.Max(0f, effBodyR * effBodyR - perpB * perpB));
            float bt0 = MathF.Max(0f, alongB - bodyHalfChord);
            float bt1 = MathF.Min(maxRange + targetHull, alongB + bodyHalfChord);
            if (bt1 < bt0)
                return BillyShotZone.Miss;
            float bz0 = (originZ + bt0 * tanPitch) - targetFootZ;
            float bz1 = (originZ + bt1 * tanPitch) - targetFootZ;
            float bzLo = MathF.Min(bz0, bz1);
            float bzHi = MathF.Max(bz0, bz1);
            float bodyBottomZ = target.Kind == UnitKind.Ward ? -24f : -12f;
            float bodyTopZ = target.Kind == UnitKind.Ward ? headH : (headH - headBelow);
            return bzHi >= bodyBottomZ && bzLo <= bodyTopZ ? BillyShotZone.Body : BillyShotZone.Miss;
        }

        /// <summary>
        /// Evaluates whether a 3D iron-sight ray hits <paramref name="target"/>'s 3D head or body silhouette, or misses.
        /// Uses a tight two-cylinder character volume (torso/legs + pose-shifted narrower head) anchored to terrain + unit height.
        /// Shared by authoritative server hit detection and the first-person reticle lock preview.
        /// </summary>
        public BillyShotZone EvaluateShotZone(Simulation sim, Vector2 origin, float originZ, Vector2 dir2, float pitchRad, Unit target) =>
            EvaluateRayZone(sim, origin, originZ, dir2, pitchRad, ShotRange, ShotWidth * 0.5f, HeadshotRadius, HeadshotHeightBelow, HeadshotHeightAbove, target);

        BillyShotZone EvaluateProjectileZone(Simulation sim, Projectile projectile, Unit target)
        {
            if (projectile == null || target == null) return BillyShotZone.Body;
            if (projectile.Parried || projectile.BatBoostCount > 0) return BillyShotZone.Body;
            if (!TryGetShotRay(projectile.Id, out var origin, out float originZ, out float pitchRad))
                return BillyShotZone.Body;
            return EvaluateShotZone(sim, origin, originZ, projectile.Direction, pitchRad, target);
        }

        public override bool IsCombo => true;
        // 3D sniper bullets deal damage directly to shared-health companions (shared HP pool) instead of passing through them.
        internal override bool IgnoresSharedCompanionHit(Simulation sim, Unit caster) => false;
        public override int BaseCombatLevel => CombatLevel;
        public override int EffectiveCombatLevel(Unit caster) => Simulation.BoostCombatLevel(caster, CombatLevel);
        public override DamageKind DamageKind => DamageKind.Magical;
        public override float RangeHint => 0f;
        public override bool AimOnHudClick => true;

        public override bool IsLocked(Simulation sim, Unit caster) =>
            sim != null && sim.Rounds.Enabled && (caster == null || !caster.HasItem(ItemId.BillyRelic));
        public override bool IsExhausted(Simulation sim, Unit caster) =>
            sim != null && sim.Rounds.Enabled && !sim.Wtf && UsedThisRound;
        internal override void ResetRoundUsage() => UsedThisRound = false;
        protected internal override bool CanCast(Simulation sim, Unit caster) =>
            !Active && (!sim.Rounds.Enabled || (caster.HasItem(ItemId.BillyRelic) && (!UsedThisRound || sim.Wtf)));

        internal override bool AffectsUnitHeight => true;
        internal override bool AllowsDashWhileComboAnchored => true;
        internal override bool BlocksActions(Unit caster) => Active;
        internal override bool AllowsOrderBuffering(Unit caster) => !Active && caster?.Casting != this;
        internal override bool IsComboAnchoredActive(Unit caster) =>
            Stage == BillyComboStage.Leap || (caster != null && caster.IsAlive && caster.Casting == this);
        internal override bool IgnoresStunDuringActive(Unit caster) => Active;
        internal override bool BlocksTargetKnockback(Unit owner, Unit target) => Active && owner == target;
        internal override bool GrantsEnemyFogVisionActive(Unit caster) =>
            Stage == BillyComboStage.Leap || Stage == BillyComboStage.Aiming;
        internal override bool RevealsOwnerToEnemiesActive(Unit caster) =>
            Active || (caster != null && caster.IsAlive && caster.Casting == this);

        public override bool HidesHud(Unit caster) => Active;
        public override bool HidesOtherSlots(Unit caster, int slotAbilityIndex) => Active;
        public override bool CanSteerActive(Unit caster) => Stage == BillyComboStage.Aiming;

        protected internal override Ability OverrideSlotForm(Simulation sim, Unit caster, Ability slot) =>
            Active && ShotAbility != null && ShotAbility.CastFrom == slot ? ShotAbility : null;

        public bool IsFirstPersonActive(Unit caster) => Active && caster != null && caster.IsAlive;
        public bool IsFirstPersonAimReady(Unit caster) => Stage == BillyComboStage.Aiming && caster != null && caster.IsAlive;
        public bool CanFireFirstPersonShot(Unit caster) =>
            Stage == BillyComboStage.Aiming && ShotsRemaining > 0 && ShotDelayRemaining <= 1e-4f
            && caster != null && caster.IsAlive && !Simulation.HasUndispellableStun(caster) && !caster.IsSilenced;
        public int FirstPersonShotsRemaining => ShotsRemaining;
        public int FirstPersonMaxShots => MaxShots;
        public float FirstPersonAimRemaining => Stage == BillyComboStage.Aiming
            ? Math.Max(0f, AimDuration - StageElapsed)
            : (Stage == BillyComboStage.Leap ? AimDuration : 0f);
        public float FirstPersonAimDuration => AimDuration;
        public float FirstPersonShotDelayRemaining => ShotDelayRemaining;
        public float FirstPersonShotCooldown => ShotCooldown;
        public float FirstPersonBlend => Stage switch
        {
            BillyComboStage.Leap => StageProgress,
            BillyComboStage.Aiming => 1f,
            BillyComboStage.FinishHold => Math.Clamp(1f - Math.Max(0f, StageProgress - 0.55f) / 0.45f, 0f, 1f),
            _ => 0f,
        };
        public int FirstPersonFireSlot => 0;
        public float EvaluateFirstPersonPowerScale(float distance) => DistanceDamageMultiplier(distance);
        public float FirstPersonStunMinRange => StunMinRange;

        /// <summary>Returns the sniper distance damage multiplier (<see cref="CloseRangeDamageMult"/> up close, ramping to 1.0 at <see cref="FullRangeDist"/>+).</summary>
        public float DistanceDamageMultiplier(float distance)
        {
            if (float.IsNaN(distance) || distance >= FullRangeDist) return 1f;
            if (distance <= CloseRangeDist || FullRangeDist <= CloseRangeDist + 1e-3f) return CloseRangeDamageMult;
            float t = (distance - CloseRangeDist) / (FullRangeDist - CloseRangeDist);
            return CloseRangeDamageMult + (1f - CloseRangeDamageMult) * Math.Clamp(t, 0f, 1f);
        }

        float ShotDistance(Projectile projectile, Unit target)
        {
            if (projectile == null || target == null) return float.PositiveInfinity;
            if (projectile.Parried || projectile.BatBoostCount > 0) return float.PositiveInfinity;
            if (!TryGetShotRay(projectile.Id, out var origin, out _, out _)) return float.PositiveInfinity;
            return Vector2.Distance(origin, target.Position);
        }

        bool IsTargetStunLocked(int targetId)
        {
            for (int i = 0; i < stunLockouts.Count; i++)
                if (stunLockouts[i].TargetId == targetId && stunLockouts[i].Remaining > 1e-4f)
                    return true;
            return false;
        }

        void ArmTargetStunLock(int targetId)
        {
            if (StunTargetCooldown <= 1e-4f) return;
            for (int i = 0; i < stunLockouts.Count; i++)
            {
                if (stunLockouts[i].TargetId == targetId)
                {
                    stunLockouts[i] = new StunLockout { TargetId = targetId, Remaining = StunTargetCooldown };
                    return;
                }
            }
            if (stunLockouts.Count >= MaxActiveRays) stunLockouts.RemoveAt(0);
            stunLockouts.Add(new StunLockout { TargetId = targetId, Remaining = StunTargetCooldown });
        }

        public override float ActiveWindowFraction(Simulation sim, Unit caster, out float remainingSeconds)
        {
            if (Stage == BillyComboStage.Aiming && AimDuration > 1e-4f)
            {
                remainingSeconds = Math.Max(0f, AimDuration - StageElapsed);
                return Math.Clamp(remainingSeconds / AimDuration, 0f, 1f);
            }
            remainingSeconds = 0f;
            return -1f;
        }

        internal override float UnitHeight(Simulation sim, Unit owner, Unit unit)
        {
            if (unit != owner || Stage != BillyComboStage.Leap || LeapHeight <= 0f) return 0f;
            float p = StageProgress;
            return 4f * p * (1f - p) * LeapHeight;
        }

        internal override bool BlocksOrder(Unit caster, Order order)
        {
            if (!Active) return caster != null && caster.IsAlive && caster.Casting == this;
            if (order.Kind == OrderKind.Cast && ShotAbility != null)
            {
                int shotIdx = caster.abilities.IndexOf(ShotAbility);
                if (order.AbilityIndex == 0 || order.AbilityIndex == shotIdx)
                    return false;
            }
            return true;
        }

        internal override bool OnOwnerOrder(Simulation sim, Unit caster, Order order)
        {
            if (Stage != BillyComboStage.Aiming) return false;
            int selfIdx = caster.abilities.IndexOf(this);
            bool isCancelOrder = order.Kind == OrderKind.Stop
                || (order.Kind == OrderKind.Cast && order.AbilityIndex == selfIdx);
            if (!isCancelOrder) return false;
            if (StageElapsed < CancelGrace) return true;
            EndCombo(sim, caster, emitEnd: true);
            return true;
        }

        protected internal override bool OnActiveAim(Simulation sim, Unit caster, Vector2 point)
        {
            if (Stage != BillyComboStage.Aiming || !caster.IsAlive) return false;
            var dir = Simulation.SafeDirection(caster.Position, point, AimDir, out _);
            AimDir = dir;
            Simulation.Face(caster, dir, instant: true);
            return true;
        }

        protected internal override void OnCastStart(Simulation sim, Unit caster)
        {
            var dir = Simulation.SafeDirection(caster.Position, caster.CastTarget.Point, caster.Facing, out _);
            AimDir = dir;
            Simulation.Face(caster, dir, instant: true);
            caster.MoveTarget = null;
        }

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            if (sim.Rounds.Enabled && !sim.Wtf) UsedThisRound = true;
            var forward = Simulation.SafeDirection(caster.Position, target.Point, AimDir, out _);
            AimDir = forward;
            Simulation.Face(caster, forward, instant: true);
            caster.MoveTarget = null;
            caster.Knockback = null;

            BillyD.Of(caster)?.Refill(sim, caster, animate: true);

            Stage = BillyComboStage.Leap;
            StageElapsed = 0f;
            StageDuration = LeapDuration;
            ShotsRemaining = MaxShots;
            ShotsFired = 0;
            ShotDelayRemaining = 0f;
            LastShotPitch = 0f;

            var back = -forward;
            var dash = new DashParams
            {
                Duration = LeapDuration + 0.05f,
                HitRadius = 0f,
                ForwardRadius = -1f,
                CollisionRadius = 0f,
                Level = 0,
                NoUnitHits = true,
                KeepFacing = true,
                TerrainMode = DashTerrainMode.PassThroughAndSettle,
            };
            sim.StartDash(caster, this, caster.Position + back * LeapDistance, LeapSpeed, dash);

            int abIdx = caster.abilities.IndexOf(this);
            sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, abIdx, position: caster.Position,
                secondaryId: EncodeCue(CueLeapReload));
        }

        internal bool TryFireShot(Simulation sim, Unit caster, CastTarget target)
        {
            if (Stage != BillyComboStage.Aiming || ShotsRemaining <= 0 || ShotDelayRemaining > 1e-4f)
                return false;
            if (!caster.IsAlive || Simulation.HasUndispellableStun(caster) || caster.IsSilenced)
                return false;

            var dir = Simulation.SafeDirection(caster.Position, target.Point, AimDir, out _);
            AimDir = dir;
            Simulation.Face(caster, dir, instant: true);
            float pitch = float.IsFinite(target.Angle) ? Math.Clamp(target.Angle, -0.70f, 0.70f) : 0f;
            LastShotPitch = pitch;

            ShotsRemaining--;
            ShotsFired++;
            ShotDelayRemaining = ShotCooldown;
            bool isFinal = ShotsRemaining == 0;

            float dur = ShotSpeed > 1f ? ShotRange / ShotSpeed + 0.25f : 2.0f;
            var pp = ProjectileParams.Linear(radius: ShotWidth * 0.5f + 42f, level: EffectiveCombatLevel(caster), destroyOnHit: false);
            pp.StopOnTerrain = false;
            pp.StopOnProps = false;
            var proj = sim.LaunchProjectile(caster, this, dir, ShotSpeed, ShotRange, dur, pp);
            if (proj != null)
            {
                proj.Variant = isFinal ? VariantFinalShot : VariantShot;
                if (activeRays.Count >= MaxActiveRays) activeRays.RemoveAt(0);
                float originZ = GroundHeight(sim, caster.Position) + sim.UnitHeight(caster) + FirstPersonEyeHeight;
                activeRays.Add(new ShotRay
                {
                    ProjectileId = proj.Id,
                    Origin = caster.Position,
                    OriginZ = originZ,
                    PitchRad = pitch,
                });
            }

            int abIdx = caster.abilities.IndexOf(this);
            sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, abIdx, position: caster.Position + dir * 200f,
                secondaryId: EncodeCue(isFinal ? CueFinalShot : CueShot, ShotsFired));

            if (ShotAbility != null)
            {
                int shotIdx = caster.abilities.IndexOf(ShotAbility);
                if (shotIdx >= 0)
                {
                    sim.RecordCastStart(caster, shotIdx);
                    sim.RecordCastExecute(caster, shotIdx);
                }
            }
            sim.NotifyCastStarted(caster);

            if (isFinal)
            {
                Stage = BillyComboStage.FinishHold;
                StageElapsed = 0f;
                StageDuration = FinishHoldDuration;
            }
            return true;
        }

        internal override void StepAlways(Simulation sim, Unit caster)
        {
            if (stunLockouts.Count == 0) return;
            float dt = Simulation.TickDt * (caster != null ? caster.TimeScale : 1f);
            for (int i = stunLockouts.Count - 1; i >= 0; i--)
            {
                float rem = stunLockouts[i].Remaining - dt;
                if (rem <= 1e-5f) stunLockouts.RemoveAt(i);
                else stunLockouts[i] = new StunLockout { TargetId = stunLockouts[i].TargetId, Remaining = rem };
            }
        }

        internal override void StepAbility(Simulation sim, Unit caster, float dt, float cdDt)
        {
            if (!Active) return;
            if (!caster.IsAlive)
            {
                EndCombo(sim, caster, emitEnd: false);
                return;
            }

            if (Simulation.HasUndispellableStun(caster))
            {
                EndCombo(sim, caster, emitEnd: true);
                return;
            }

            StageElapsed += dt;
            if (ShotDelayRemaining > 0f)
                ShotDelayRemaining = Math.Max(0f, ShotDelayRemaining - dt);

            if (Stage == BillyComboStage.Leap)
            {
                Simulation.Face(caster, AimDir, instant: true);
                if (StageElapsed >= StageDuration - 1e-4f)
                {
                    if (caster.Dash != null && caster.Dash.AbilityIndex == caster.abilities.IndexOf(this))
                        sim.EndDash(caster, DashEnd.Completed);
                    Stage = BillyComboStage.Aiming;
                    StageElapsed = 0f;
                    StageDuration = AimDuration;
                    ShotDelayRemaining = 0f;
                    int abIdx = caster.abilities.IndexOf(this);
                    sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, abIdx, position: caster.Position,
                        secondaryId: EncodeCue(CueAimEnter));
                }
                return;
            }

            if (Stage == BillyComboStage.Aiming)
            {
                Simulation.Face(caster, AimDir, instant: true);
                if (StageElapsed >= StageDuration - 1e-4f)
                    EndCombo(sim, caster, emitEnd: true);
                return;
            }

            if (Stage == BillyComboStage.FinishHold)
            {
                Simulation.Face(caster, AimDir, instant: true);
                if (StageElapsed >= StageDuration - 1e-4f)
                    EndCombo(sim, caster, emitEnd: true);
            }
        }

        internal override bool CanProjectileHitTarget(Simulation sim, Unit source, Projectile projectile, Unit target) =>
            EvaluateProjectileZone(sim, projectile, target) != BillyShotZone.Miss;

        protected internal override float EstimateProjectileHitDamage(Simulation sim, Unit source, Projectile projectile, Unit target)
        {
            var attacker = sim.EffectiveProjectileAttacker(projectile, source);
            var zone = EvaluateProjectileZone(sim, projectile, target);
            float distMult = DistanceDamageMultiplier(ShotDistance(projectile, target));
            float mult = (projectile.Variant == VariantFinalShot ? FinalShotMult : 1f)
                * (zone == BillyShotZone.Head ? HeadshotMult : 1f)
                * distMult;
            float raw = attacker.Agility * AgiMult * mult;
            return sim.EstimateHitDamage(attacker, target, raw, magical: true);
        }

        protected internal override void OnProjectileHit(Simulation sim, Unit source, Projectile projectile, Unit target)
        {
            var attacker = sim.EffectiveProjectileAttacker(projectile, source);
            bool isFinal = projectile.Variant == VariantFinalShot;
            bool isHeadshot = EvaluateProjectileZone(sim, projectile, target) == BillyShotZone.Head;
            float shotDist = ShotDistance(projectile, target);
            float distMult = DistanceDamageMultiplier(shotDist);
            float mult = (isFinal ? FinalShotMult : 1f) * (isHeadshot ? HeadshotMult : 1f) * distMult;
            float raw = attacker.Agility * AgiMult * mult;
            float dealt = sim.ApplyMagicalDamage(attacker, target, raw, isDirect: true);
            if (sim.WasHitCountered(attacker, target, dealt)) return;

            float rawStun = isHeadshot ? Math.Max(HitStun, HeadshotStun) : HitStun;
            if (rawStun > 0f && target.IsAlive && shotDist >= StunMinRange - 1e-3f && !IsTargetStunLocked(target.Id))
            {
                sim.ApplyModifier<StunModifier>(target, attacker, rawStun, isDirect: true);
                ArmTargetStunLock(target.Id);
            }

            int abIdx = source.abilities.IndexOf(this);
            int cueKind = isHeadshot
                ? (isFinal ? CueFinalHeadshotHit : CueHeadshotHit)
                : (isFinal ? CueFinalHit : CueHit);
            sim.EmitEvent(source.Id, SimEventKind.AbilityCue, abIdx, position: target.Position,
                secondaryId: EncodeCue(cueKind, target.Id));
        }

        protected internal override void OnProjectileFinish(Simulation sim, Unit source, Projectile projectile, ProjectileEnd reason)
        {
            if (projectile == null) return;
            for (int i = activeRays.Count - 1; i >= 0; i--)
            {
                if (activeRays[i].ProjectileId == projectile.Id)
                {
                    activeRays.RemoveAt(i);
                    break;
                }
            }
        }

        void EndCombo(Simulation sim, Unit caster, bool emitEnd)
        {
            if (!Active) return;
            if (caster.Dash != null && caster.Dash.AbilityIndex == caster.abilities.IndexOf(this))
                sim.EndDash(caster, DashEnd.Interrupted);
            Stage = BillyComboStage.None;
            StageElapsed = 0f;
            StageDuration = 0f;
            ShotsRemaining = 0;
            ShotsFired = 0;
            ShotDelayRemaining = 0f;
            LastShotPitch = 0f;
            if (emitEnd)
            {
                int abIdx = caster.abilities.IndexOf(this);
                sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, abIdx, position: caster.Position,
                    secondaryId: EncodeCue(CueEnd));
            }
        }

        internal override void OnOwnerStunned(Simulation sim, Unit caster, bool subTick)
        {
            if (Active && Simulation.HasUndispellableStun(caster))
                EndCombo(sim, caster, emitEnd: true);
        }

        internal override void OnOwnerKilled(Simulation sim, Unit caster) => EndCombo(sim, caster, emitEnd: false);
        internal override void CancelActive(Simulation sim, Unit caster) => EndCombo(sim, caster, emitEnd: false);
        internal override void ForceEndCombo(Simulation sim, Unit caster)
        {
            if (caster.Casting == this) sim.CancelCast(caster, startCooldown: false);
            else EndCombo(sim, caster, emitEnd: false);
        }
        internal override void OnRoundReset(Simulation sim, Unit caster)
        {
            ForceEndCombo(sim, caster);
            activeRays.Clear();
            stunLockouts.Clear();
            UsedThisRound = false;
        }

        internal override bool HasSnapshotState =>
            Stage != BillyComboStage.None || StageElapsed != 0f || StageDuration != 0f
            || ShotsRemaining != 0 || ShotsFired != 0 || ShotDelayRemaining != 0f
            || LastShotPitch != 0f || UsedThisRound || activeRays.Count > 0 || stunLockouts.Count > 0;

        internal override void ResetSnapshotState()
        {
            Stage = BillyComboStage.None;
            StageElapsed = StageDuration = ShotDelayRemaining = LastShotPitch = 0f;
            AimDir = Vector2.UnitX;
            ShotsRemaining = ShotsFired = 0;
            UsedThisRound = false;
            activeRays.Clear();
            stunLockouts.Clear();
        }

        internal override void WriteState(BinaryWriter w)
        {
            w.Write((byte)Stage);
            w.Write(StageElapsed);
            w.Write(StageDuration);
            w.Write(AimDir.X);
            w.Write(AimDir.Y);
            w.Write(LastShotPitch);
            w.Write((byte)Math.Clamp(ShotsRemaining, 0, 255));
            w.Write((byte)Math.Clamp(ShotsFired, 0, 255));
            w.Write(ShotDelayRemaining);
            w.Write(UsedThisRound);
            int rayCount = Math.Min(activeRays.Count, MaxActiveRays);
            w.Write((byte)rayCount);
            for (int i = 0; i < rayCount; i++)
            {
                var ray = activeRays[i];
                w.Write(ray.ProjectileId);
                w.Write(ray.Origin.X);
                w.Write(ray.Origin.Y);
                w.Write(ray.OriginZ);
                w.Write(ray.PitchRad);
            }
            int lockCount = Math.Min(stunLockouts.Count, MaxActiveRays);
            w.Write((byte)lockCount);
            for (int i = 0; i < lockCount; i++)
            {
                w.Write(stunLockouts[i].TargetId);
                w.Write(stunLockouts[i].Remaining);
            }
        }

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            byte st = r.ReadByte();
            float elapsed = r.ReadSingle();
            float dur = r.ReadSingle();
            var dir = new Vector2(r.ReadSingle(), r.ReadSingle());
            float pitch = r.ReadSingle();
            int rem = r.ReadByte();
            int fired = r.ReadByte();
            float delay = r.ReadSingle();
            bool used = r.ReadBoolean();
            int rayCount = r.ReadByte();
            if (st > (byte)BillyComboStage.FinishHold
                || !(elapsed >= 0f && elapsed <= 30f)
                || !(dur >= 0f && dur <= 30f)
                || !Simulation.IsFinite(dir) || dir.LengthSquared() < 1e-6f
                || !float.IsFinite(pitch) || MathF.Abs(pitch) > 1.2f
                || rem > MaxShots || fired > MaxShots
                || !(delay >= 0f && delay <= 10f)
                || rayCount > MaxActiveRays)
                throw new InvalidDataException("Bad BillyCombo state.");
            activeRays.Clear();
            for (int i = 0; i < rayCount; i++)
            {
                int projId = r.ReadInt32();
                var orig = new Vector2(r.ReadSingle(), r.ReadSingle());
                float origZ = r.ReadSingle();
                float rPitch = r.ReadSingle();
                if (projId < 1 || !Simulation.IsFinite(orig)
                    || !float.IsFinite(origZ) || MathF.Abs(origZ) > 50000f
                    || !float.IsFinite(rPitch) || MathF.Abs(rPitch) > 1.2f)
                    throw new InvalidDataException("Bad BillyCombo shot ray.");
                activeRays.Add(new ShotRay
                {
                    ProjectileId = projId,
                    Origin = orig,
                    OriginZ = origZ,
                    PitchRad = rPitch,
                });
            }
            int lockCount = r.ReadByte();
            if (lockCount > MaxActiveRays)
                throw new InvalidDataException("Bad BillyCombo stun lockout count.");
            stunLockouts.Clear();
            for (int i = 0; i < lockCount; i++)
            {
                int targetId = r.ReadInt32();
                float lockRem = r.ReadSingle();
                if (targetId < 0 || !(lockRem >= 0f && lockRem <= 30f))
                    throw new InvalidDataException("Bad BillyCombo stun lockout.");
                stunLockouts.Add(new StunLockout { TargetId = targetId, Remaining = lockRem });
            }
            Stage = (BillyComboStage)st;
            StageElapsed = elapsed;
            StageDuration = dur;
            AimDir = Vector2.Normalize(dir);
            LastShotPitch = pitch;
            ShotsRemaining = rem;
            ShotsFired = fired;
            ShotDelayRemaining = delay;
            UsedThisRound = used;
        }
    }

    /// <summary>Active Q-slot trigger while <see cref="BillyCombo"/> is aiming in first person.</summary>
    public sealed class BillyComboShot : Ability
    {
        public BillyCombo Owner { get; }

        internal BillyComboShot(BillyCombo owner)
        {
            Owner = owner;
        }

        public override int BaseCombatLevel => Owner.CombatLevel;
        public override int EffectiveCombatLevel(Unit caster) => Owner.EffectiveCombatLevel(caster);
        public override DamageKind DamageKind => DamageKind.Magical;
        public override float RangeHint => 0f;
        public override (int current, int max) SlotCounter(Unit caster) => (Owner.ShotsRemaining, Owner.MaxShots);
        public override bool CanUseInCurrentState(Simulation sim, Unit caster) => Owner.CanFireFirstPersonShot(caster);

        public override float ActiveWindowFraction(Simulation sim, Unit caster, out float remainingSeconds)
        {
            if (Owner.Stage == BillyComboStage.Aiming && Owner.AimDuration > 1e-4f)
            {
                remainingSeconds = Math.Max(0f, Owner.AimDuration - Owner.StageElapsed);
                return Math.Clamp(remainingSeconds / Owner.AimDuration, 0f, 1f);
            }
            remainingSeconds = 0f;
            return -1f;
        }

        protected internal override bool TryInterceptCast(Simulation sim, Unit caster, CastTarget target, out bool handled)
        {
            handled = Owner.TryFireShot(sim, caster, target);
            return true;
        }

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target) =>
            Owner.TryFireShot(sim, caster, target);
    }
}
