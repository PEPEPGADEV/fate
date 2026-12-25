using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    /// <summary>
    /// Billy Q — Trickshot (LVL 1, Magical): vector-targeted primary piercing bullet to anchor point,
    /// followed by a vector-aimed linear 1st ricochet (and +3 auto-chaining tracking ricochets under D).
    /// Grants +300% quick-turn buff for 1.5 s.
    /// </summary>
    public sealed class BillyQ : Ability, IVectorBounceAbility
    {
        public const string Name = "billy_trickshot";
        public const short CueShoot = 1;
        public const short CueShootD = 2;
        public const short CueGroundRicochet = 3;
        public const short CueGroundRicochetD = 4;
        public const short CueUnitRicochet = 5;
        public const short CueHit = 6;
        public const short CueHitD = 7;
        public const short CueShootStance = 8;
        public const short CueHeadshotBase = 100;

        public static short EncodeHeadshotCue(int targetUnitId) =>
            (short)(CueHeadshotBase + Math.Clamp(targetUnitId, 0, short.MaxValue - CueHeadshotBase));

        public static bool TryDecodeHeadshotCue(int secondaryId, out int targetUnitId)
        {
            if (secondaryId >= CueHeadshotBase)
            {
                targetUnitId = secondaryId - CueHeadshotBase;
                return true;
            }
            targetUnitId = -1;
            return false;
        }

        public const byte VariantPrimary = 0;
        public const byte VariantPrimaryD = 1;
        public const byte VariantRicochet = 2;
        public const byte VariantRicochetD = 3;
        public const byte VariantStance = 4;

        const float MinAnchorDistance = 60f;
        const int MaxActiveChains = 16;
        const int MaxActiveFpRays = 16;

        public int CombatLevel { get; set; } = 1;
        public float Range { get; set; } = 1000f;
        public float Width { get; set; } = 90f;
        public float Speed { get; set; } = 7000f;
        public float RicochetRange { get; set; } = 450f;
        public float AutoRicochetRange { get; set; } = 400f;
        public float RicochetSpeed { get; set; } = 6000f;
        public int Ricochets { get; set; } = 1;
        public int DExtraRicochets { get; set; } = 3;
        public float AgiMult { get; set; } = 2.35f;
        public float RicochetAgiMult { get; set; } = 1.60f;
        public float QuickTurnDuration { get; set; } = 1.5f;
        public float QuickTurnPct { get; set; } = 300f;

        sealed class ChainEntry
        {
            public int ProjectileId;
            public bool Empowered;
            public bool IsRicochet;
            public Vector2 BounceDir;
            public byte AutoBouncesLeft;
            public readonly List<int> HitIds = new List<int>(4);
        }

        struct FpShotRay
        {
            public int ProjectileId;
            public Vector2 Origin;
            public float OriginZ;
            public float PitchRad;
        }

        readonly List<ChainEntry> chains = new List<ChainEntry>(4);
        readonly List<ChainEntry> chainPool = new List<ChainEntry>(4);
        readonly List<FpShotRay> fpRays = new List<FpShotRay>(4);

        ChainEntry RentChain()
        {
            if (chainPool.Count > 0)
            {
                int last = chainPool.Count - 1;
                var entry = chainPool[last];
                chainPool.RemoveAt(last);
                entry.HitIds.Clear();
                return entry;
            }
            return new ChainEntry();
        }

        void ReturnChain(ChainEntry entry)
        {
            if (entry == null) return;
            entry.HitIds.Clear();
            if (chainPool.Count < MaxActiveChains)
                chainPool.Add(entry);
        }

        void RemoveChainAt(int index)
        {
            var entry = chains[index];
            chains.RemoveAt(index);
            ReturnChain(entry);
        }

        void ClearChains()
        {
            for (int i = 0; i < chains.Count; i++)
                ReturnChain(chains[i]);
            chains.Clear();
        }

        public override int BaseCombatLevel => CombatLevel;
        public override int EffectiveCombatLevel(Unit caster) =>
            BillyTalents.HasFirstPerson(caster) ? 0
            : IsQuickdrawStance(caster) ? Simulation.BoostWeakCombatLevel(caster, 0)
            : Simulation.BoostCombatLevel(caster, CombatLevel);
        public override DamageKind DamageKind => DamageKind.Magical;
        internal override AbilityMimicKind MimicKind => AbilityMimicKind.WindBlade;
        public override float RangeHint => Range;
        public override float RangeHintFor(Unit caster) => EffectiveRange(caster);
        public override bool AimOnHudClick => true;

        public static bool IsQuickdrawStance(Unit caster) =>
            BillyTalents.HasQuickdraw(caster) && (BillyE.Of(caster)?.InStance ?? false);

        public override (int current, int max) SlotCounter(Unit caster) =>
            IsQuickdrawStance(caster) && BillyE.Of(caster) is BillyE be
                ? (be.StanceShotsRemaining, BillyTalents.QuickdrawStanceMaxShots)
                : (0, 0);

        public bool AlwaysEngagesVector => true;
        public bool CanVectorCast(Unit caster) =>
            !BillyTalents.HasFirstPerson(caster) && !IsQuickdrawStance(caster);

        public override float EffectiveCooldown(Unit caster)
        {
            float baseCd = BillyTalents.HasFirstPerson(caster) ? BillyTalents.FirstPersonQCooldown
                : IsQuickdrawStance(caster) ? BillyTalents.QuickdrawStanceQCooldown
                : Cooldown;
            return baseCd * (caster != null ? caster.CooldownMultiplier : 1f);
        }

        public override float CastTimeFor(Unit caster) =>
            BillyTalents.HasFirstPerson(caster) ? BillyTalents.FirstPersonQCastTime
            : BillyTalents.HasQuickdraw(caster) ? BillyTalents.QuickdrawQCastTime
            : CastTime;

        protected override float MinCastTime =>
            MathF.Min(CastTime, MathF.Min(BillyTalents.FirstPersonQCastTime, BillyTalents.QuickdrawQCastTime));

        internal override bool PreservesMoveOnCastFor(Unit caster) => BillyTalents.HasFirstPerson(caster);

        public override float CastAnimationRateScale(Unit caster) =>
            CastTime > 0f && BillyTalents.HasFirstPerson(caster) && BillyTalents.FirstPersonQCastTime > 0f
                ? CastTime / BillyTalents.FirstPersonQCastTime
                : 1f;

        protected internal override bool CanCast(Simulation sim, Unit caster) =>
            !BillyTalents.HasFirstPerson(caster) || (BillyD.Of(caster)?.Bullets ?? 0) > 0;

        public float EffectiveRange(Unit caster) =>
            Range + (BillySkedaddleBuffModifier.Of(caster)?.BonusRange ?? 0f)
            + (BillyTalents.HasLongBarrel(caster) ? BillyTalents.LongBarrelRangeBonus : 0f);

        public float EffectivePrimaryAgiMult(Unit caster) =>
            AgiMult + (BillyTalents.HasHollowPoint(caster) ? BillyTalents.HollowPointQPrimaryAgiBonus : 0f);

        public float EffectiveAgiMult(Unit caster) =>
            EffectivePrimaryAgiMult(caster)
            * (BillyTalents.HasFirstPerson(caster) ? BillyTalents.FirstPersonQDamageMult
                : IsQuickdrawStance(caster) ? BillyTalents.QuickdrawStanceQDamageMult
                : BillyTalents.HasQuickdraw(caster) ? BillyTalents.QuickdrawQDamageMult
                : 1f);

        public float EffectiveRicochetAgiMult(Unit caster) =>
            (RicochetAgiMult + (BillyTalents.HasHollowPoint(caster) ? BillyTalents.HollowPointQRicochetAgiBonus : 0f))
            * (BillyTalents.HasQuickdraw(caster) ? BillyTalents.QuickdrawQDamageMult : 1f);

        public bool ComputeVectorRoute(Simulation sim, Unit caster, Vector2 aimPoint, float? bounceAngle,
            out Vector2 firstHit, out Vector2 hitNormal, out Vector2 secondEnd)
        {
            float maxRange = EffectiveRange(caster);
            var dir1 = Simulation.SafeDirection(caster.Position, aimPoint, caster.Facing, out double rawDist);
            float dist = Math.Clamp((float)rawDist, MinAnchorDistance, Math.Max(MinAnchorDistance, maxRange));
            firstHit = caster.Position + dir1 * dist;
            hitNormal = Vector2.Zero;
            var dir2 = bounceAngle.HasValue && float.IsFinite(bounceAngle.Value)
                ? new Vector2(MathF.Cos(bounceAngle.Value), MathF.Sin(bounceAngle.Value))
                : dir1;
            secondEnd = firstHit + dir2 * RicochetRange;
            return true;
        }

        public static BillyQ FromData() => new BillyQ
        {
            CombatLevel = (int)Kv1.Float(HeroData.Ability(Name), "CombatLevel", 1f),
            CastTime = HeroData.Value(Name, "custom_cast_time"),
            Cooldown = HeroData.Value(Name, "custom_cooldown"),
            Range = HeroData.Value(Name, "range"),
            Width = HeroData.Value(Name, "width"),
            Speed = HeroData.Value(Name, "speed"),
            RicochetRange = HeroData.Value(Name, "ricochet_range"),
            AutoRicochetRange = HeroData.Value(Name, "auto_ricochet_range"),
            RicochetSpeed = HeroData.Value(Name, "ricochet_speed"),
            Ricochets = Math.Max(1, (int)HeroData.Value(Name, "ricochets")),
            DExtraRicochets = Math.Max(0, (int)HeroData.Value(Name, "d_extra_ricochets")),
            AgiMult = HeroData.Value(Name, "agi_mult"),
            RicochetAgiMult = HeroData.Value(Name, "ricochet_agi_mult"),
            QuickTurnDuration = HeroData.Value(Name, "quick_turn_duration"),
            QuickTurnPct = HeroData.Value(Name, "quick_turn_pct"),
        };

        public static BillyQ Of(Unit unit)
        {
            if (unit == null) return null;
            var list = unit.Abilities;
            if (unit.Loadout == Loadouts.Billy)
                return list.Count > 0 ? list[0] as BillyQ : null;
            for (int i = 0; i < list.Count; i++)
                if (list[i] is BillyQ q) return q;
            return null;
        }

        protected internal override void OnCastStart(Simulation sim, Unit caster)
        {
            var dir = Simulation.SafeDirection(caster.Position, caster.CastTarget.Point, caster.Facing, out _);
            Simulation.Face(caster, dir, instant: true);
        }

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            bool fp = BillyTalents.HasFirstPerson(caster);
            bool stance = !fp && IsQuickdrawStance(caster);
            float maxRange = EffectiveRange(caster);
            var dir1 = Simulation.SafeDirection(caster.Position, target.Point, caster.Facing, out double rawDist);
            float dist = (fp || stance)
                ? Math.Max(MinAnchorDistance, maxRange)
                : Math.Clamp((float)rawDist, MinAnchorDistance, Math.Max(MinAnchorDistance, maxRange));
            Simulation.Face(caster, dir1, instant: true);

            var bounceDir = target.IsVector && float.IsFinite(target.Angle)
                ? new Vector2(MathF.Cos(target.Angle), MathF.Sin(target.Angle))
                : dir1;

            bool dUsed;
            if (fp)
            {
                if (!(BillyD.Of(caster)?.TrySpend(sim, caster, 1, requireArmed: false) ?? false))
                    return;
                dUsed = true;
            }
            else if (stance)
            {
                dUsed = false;
            }
            else
            {
                dUsed = BillyD.Of(caster)?.TrySpend(sim, caster, 1, requireArmed: true) ?? false;
            }

            var qt = sim.ApplyModifier<BillyQuickTurnModifier>(caster, caster, QuickTurnDuration);
            if (qt != null)
            {
                qt.TurnPercent = QuickTurnPct;
                qt.TotalDuration = QuickTurnDuration;
            }

            int idx = caster.abilities.IndexOf(this);
            sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, idx, position: caster.Position,
                secondaryId: stance ? CueShootStance : (dUsed ? CueShootD : CueShoot));

            float dur = Speed > 1f ? dist / Speed + 0.1f : 0.4f;
            float hitRadius = fp ? Width * 0.5f + 42f : Width * 0.5f;
            var pp = ProjectileParams.Linear(radius: hitRadius, level: EffectiveCombatLevel(caster), destroyOnHit: false);
            if (fp || stance) pp.CollideWithAttacks = true;
            if (fp)
            {
                pp.Level = 0;
                pp.LevelLocked = true;
                pp.CanHitWards = true;
            }
            var proj = sim.LaunchProjectile(caster, this, dir1, Speed, dist, dur, pp);
            if (proj == null)
            {
                if (stance) BillyE.Of(caster)?.ConsumeStanceShot(sim, caster);
                return;
            }
            proj.Variant = stance ? VariantStance : (dUsed ? VariantPrimaryD : VariantPrimary);

            if (stance)
            {
                BillyE.Of(caster)?.ConsumeStanceShot(sim, caster);
                return;
            }

            if (fp)
            {
                float pitch = target.IsVector && float.IsFinite(target.Angle)
                    ? Math.Clamp(target.Angle, -BillyTalents.FirstPersonQMaxPitchRad, BillyTalents.FirstPersonQMaxPitchRad)
                    : 0f;
                if (fpRays.Count >= MaxActiveFpRays) fpRays.RemoveAt(0);
                fpRays.Add(new FpShotRay
                {
                    ProjectileId = proj.Id,
                    Origin = caster.Position,
                    OriginZ = BillyCombo.EyeOriginZ(sim, caster),
                    PitchRad = pitch,
                });
                return;
            }

            if (chains.Count >= MaxActiveChains) RemoveChainAt(0);
            var newChain = RentChain();
            newChain.ProjectileId = proj.Id;
            newChain.Empowered = dUsed;
            newChain.IsRicochet = false;
            newChain.BounceDir = bounceDir;
            newChain.AutoBouncesLeft = (byte)(dUsed ? DExtraRicochets : 0);
            chains.Add(newChain);
        }

        ChainEntry FindChain(int projectileId, out int index)
        {
            for (int i = 0; i < chains.Count; i++)
            {
                if (chains[i].ProjectileId == projectileId)
                {
                    index = i;
                    return chains[i];
                }
            }
            index = -1;
            return null;
        }

        /// <summary>Looks up the stored 3D first-person launch ray for an in-flight Red 1 <see cref="BillyQ"/> projectile.</summary>
        public bool TryGetShotRay(int projectileId, out Vector2 origin, out float originZ, out float pitchRad)
        {
            for (int i = fpRays.Count - 1; i >= 0; i--)
            {
                if (fpRays[i].ProjectileId == projectileId)
                {
                    origin = fpRays[i].Origin;
                    originZ = fpRays[i].OriginZ;
                    pitchRad = fpRays[i].PitchRad;
                    return true;
                }
            }
            origin = default;
            originZ = 0f;
            pitchRad = 0f;
            return false;
        }

        /// <summary>Evaluates whether a Red 1 first-person Q 3D ray hits <paramref name="target"/>'s head or body, or misses.</summary>
        public BillyShotZone EvaluateFpShotZone(
            Simulation sim, Vector2 origin, float originZ, Vector2 dir2, float pitchRad,
            Unit caster, Unit target, float rangeOverride = -1f) =>
            BillyCombo.EvaluateRayZone(
                sim, origin, originZ, dir2, pitchRad,
                rangeOverride > 0f ? rangeOverride : EffectiveRange(caster), Width * 0.5f,
                BillyTalents.FirstPersonQHeadRadius, BillyTalents.FirstPersonQHeadBelow, BillyTalents.FirstPersonQHeadAbove,
                target);

        BillyShotZone EvaluateFpProjectileZone(Simulation sim, Unit source, Projectile projectile, Unit target)
        {
            if (projectile == null || target == null || projectile.Parried || projectile.BatBoostCount > 0)
                return BillyShotZone.Body;
            if (!TryGetShotRay(projectile.Id, out var origin, out float originZ, out float pitchRad))
                return BillyShotZone.Body;
            return EvaluateFpShotZone(sim, origin, originZ, projectile.Direction, pitchRad, source, target);
        }

        internal override bool CanProjectileHitTarget(Simulation sim, Unit source, Projectile projectile, Unit target)
        {
            if (projectile == null || projectile.Parried || projectile.BatBoostCount > 0)
                return true;
            if (!TryGetShotRay(projectile.Id, out var origin, out float originZ, out float pitchRad))
                return true;
            return EvaluateFpShotZone(sim, origin, originZ, projectile.Direction, pitchRad, source, target) != BillyShotZone.Miss;
        }

        float ResolveProjectileAgiMult(Unit attacker, Unit source, Projectile projectile)
        {
            bool hasQuickdraw = BillyTalents.HasQuickdraw(attacker) || (attacker != source && BillyTalents.HasQuickdraw(source));
            bool isRicochet = projectile.Variant == VariantRicochet || projectile.Variant == VariantRicochetD;
            if (isRicochet)
            {
                float ricBase = RicochetAgiMult + (BillyTalents.HasHollowPoint(attacker) ? BillyTalents.HollowPointQRicochetAgiBonus : 0f);
                return hasQuickdraw ? ricBase * BillyTalents.QuickdrawQDamageMult : ricBase;
            }
            bool isStance = projectile.Variant == VariantStance;
            float baseMult = EffectivePrimaryAgiMult(attacker);
            if (isStance) return baseMult * BillyTalents.QuickdrawStanceQDamageMult;
            if (BillyTalents.HasFirstPerson(attacker) || (attacker != source && BillyTalents.HasFirstPerson(source)))
                return baseMult * BillyTalents.FirstPersonQDamageMult;
            if (hasQuickdraw) return baseMult * BillyTalents.QuickdrawQDamageMult;
            return baseMult;
        }

        protected internal override float EstimateProjectileHitDamage(Simulation sim, Unit source, Projectile projectile, Unit target)
        {
            var attacker = sim.EffectiveProjectileAttacker(projectile, source);
            bool isHeadshot = target != null && target.Kind != UnitKind.Ward
                && EvaluateFpProjectileZone(sim, source, projectile, target) == BillyShotZone.Head;
            float mult = ResolveProjectileAgiMult(attacker, source, projectile);
            float raw = attacker.Agility * mult * (isHeadshot ? BillyTalents.FirstPersonHeadshotMult : 1f);
            return sim.EstimateHitDamage(attacker, target, raw, magical: true);
        }

        protected internal override void OnProjectileHit(Simulation sim, Unit source, Projectile projectile, Unit target)
        {
            var attacker = sim.EffectiveProjectileAttacker(projectile, source);
            int idx = source.abilities.IndexOf(this);
            if (target.Kind == UnitKind.Ward)
            {
                sim.DamageWardHit(attacker, target);
                sim.EmitEvent(source.Id, SimEventKind.AbilityCue, idx, position: target.Position, secondaryId: CueHitD);
                return;
            }
            bool isRicochet = projectile.Variant == VariantRicochet || projectile.Variant == VariantRicochetD;
            bool empowered = projectile.Variant == VariantPrimaryD || projectile.Variant == VariantRicochetD;
            bool isHeadshot = !isRicochet && EvaluateFpProjectileZone(sim, source, projectile, target) == BillyShotZone.Head;
            float mult = ResolveProjectileAgiMult(attacker, source, projectile);
            float raw = attacker.Agility * mult * (isHeadshot ? BillyTalents.FirstPersonHeadshotMult : 1f);
            float dealt = sim.ApplyMagicalDamage(attacker, target, raw);
            if (sim.WasHitCountered(attacker, target, dealt)) return;

            sim.EmitEvent(source.Id, SimEventKind.AbilityCue, idx, position: target.Position,
                secondaryId: isHeadshot ? EncodeHeadshotCue(target.Id) : (empowered ? CueHitD : CueHit));

            if (!isRicochet || projectile.Parried) return;
            var entry = FindChain(projectile.Id, out int entryIdx);
            if (entry == null || entry.AutoBouncesLeft <= 0) return;

            if (!entry.HitIds.Contains(target.Id))
                entry.HitIds.Add(target.Id);
            if (sim.GetSharedHealthPartner(target) is Unit sharedPartner && !entry.HitIds.Contains(sharedPartner.Id))
                entry.HitIds.Add(sharedPartner.Id);

            var nextTarget = FindNextRicochetTarget(sim, attacker, target.Position, entry.HitIds);
            if (nextTarget != null)
            {
                sim.EmitEvent(source.Id, SimEventKind.AbilityCue, idx, position: target.Position, secondaryId: CueUnitRicochet);
                var tp = ProjectileParams.Tracking(nextTarget.Id, radius: Width * 0.45f, level: EffectiveCombatLevel(attacker));
                var nextProj = sim.LaunchTrackingProjectile(source, this, nextTarget, RicochetSpeed, 2f, tp, origin: target.Position);
                if (nextProj != null)
                {
                    nextProj.Variant = entry.Empowered ? VariantRicochetD : VariantRicochet;
                    entry.ProjectileId = nextProj.Id;
                    entry.AutoBouncesLeft--;
                }
                else
                {
                    RemoveChainAt(entryIdx);
                }
                projectile.PendingEnd = ProjectileEnd.Hit;
            }
            else
            {
                RemoveChainAt(entryIdx);
            }
        }

        Unit FindNextRicochetTarget(Simulation sim, Unit attacker, Vector2 origin, List<int> alreadyHit)
        {
            float maxSq = AutoRicochetRange * AutoRicochetRange;
            Unit best = null;
            float bestDistSq = float.PositiveInfinity;
            for (int i = 0; i < sim.Units.Count; i++)
            {
                var u = sim.Units[i];
                if (alreadyHit.Contains(u.Id)) continue;
                if (!sim.CanHitEnemy(attacker, u, isDirect: true) || !sim.IsVisibleTo(u, attacker)) continue;
                float dSq = Vector2.DistanceSquared(origin, sim.SeenPosition(attacker, u));
                if (dSq <= maxSq && dSq < bestDistSq)
                {
                    bestDistSq = dSq;
                    best = u;
                }
            }
            return best;
        }

        protected internal override void OnProjectileFinish(Simulation sim, Unit source, Projectile projectile, ProjectileEnd reason)
        {
            for (int i = fpRays.Count - 1; i >= 0; i--)
                if (fpRays[i].ProjectileId == projectile.Id) fpRays.RemoveAt(i);

            var entry = FindChain(projectile.Id, out int entryIdx);
            if (entry == null) return;

            if (!entry.IsRicochet)
            {
                if (projectile.Parried || (reason != ProjectileEnd.Distance && reason != ProjectileEnd.Duration))
                {
                    RemoveChainAt(entryIdx);
                    return;
                }
                int idx = source.abilities.IndexOf(this);
                sim.EmitEvent(source.Id, SimEventKind.AbilityCue, idx, position: projectile.Position,
                    secondaryId: entry.Empowered ? CueGroundRicochetD : CueGroundRicochet);

                float dur = RicochetSpeed > 1f ? RicochetRange / RicochetSpeed + 0.1f : 0.4f;
                var rp = ProjectileParams.Linear(radius: Width * 0.5f, level: EffectiveCombatLevel(source), destroyOnHit: false);
                var ricProj = sim.LaunchProjectile(source, this, entry.BounceDir, RicochetSpeed, RicochetRange, dur, rp, origin: projectile.Position);
                if (ricProj != null)
                {
                    ricProj.Variant = entry.Empowered ? VariantRicochetD : VariantRicochet;
                    entry.ProjectileId = ricProj.Id;
                    entry.IsRicochet = true;
                }
                else
                {
                    RemoveChainAt(entryIdx);
                }
                return;
            }

            RemoveChainAt(entryIdx);
        }

        internal override void OnRoundReset(Simulation sim, Unit caster) { ClearChains(); fpRays.Clear(); }
        internal override bool HasSnapshotState => chains.Count > 0 || fpRays.Count > 0;
        internal override void ResetSnapshotState() { ClearChains(); fpRays.Clear(); }

        internal override void WriteState(BinaryWriter w)
        {
            w.Write((byte)chains.Count);
            for (int i = 0; i < chains.Count; i++)
            {
                var c = chains[i];
                w.Write(c.ProjectileId);
                byte flags = (byte)((c.Empowered ? 1 : 0) | (c.IsRicochet ? 2 : 0));
                w.Write(flags);
                w.Write(c.BounceDir.X);
                w.Write(c.BounceDir.Y);
                w.Write(c.AutoBouncesLeft);
                Simulation.WriteTargetIds(w, c.HitIds);
            }
            w.Write((byte)fpRays.Count);
            for (int i = 0; i < fpRays.Count; i++)
            {
                var r = fpRays[i];
                w.Write(r.ProjectileId);
                w.Write(r.Origin.X);
                w.Write(r.Origin.Y);
                w.Write(r.OriginZ);
                w.Write(r.PitchRad);
            }
        }

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            int count = r.ReadByte();
            if (count > MaxActiveChains) throw new InvalidDataException("Bad BillyQ chain count.");
            for (int i = 0; i < count; i++)
            {
                int projId = r.ReadInt32();
                byte flags = r.ReadByte();
                var dir = new Vector2(r.ReadSingle(), r.ReadSingle());
                byte autoLeft = r.ReadByte();
                if (projId < 1 || !Simulation.IsFinite(dir) || dir.LengthSquared() < 1e-6f || autoLeft > 16)
                    throw new InvalidDataException("Bad BillyQ chain entry.");
                ChainEntry entry;
                if (i < chains.Count)
                {
                    entry = chains[i];
                }
                else
                {
                    entry = RentChain();
                    chains.Add(entry);
                }
                entry.ProjectileId = projId;
                entry.Empowered = (flags & 1) != 0;
                entry.IsRicochet = (flags & 2) != 0;
                entry.BounceDir = Vector2.Normalize(dir);
                entry.AutoBouncesLeft = autoLeft;
                Simulation.ReadTargetIds(r, sim, entry.HitIds, errMsg: "Bad BillyQ hit ids.");
            }
            if (chains.Count > count)
            {
                for (int i = count; i < chains.Count; i++)
                    ReturnChain(chains[i]);
                chains.RemoveRange(count, chains.Count - count);
            }
            int rayCount = r.ReadByte();
            if (rayCount > MaxActiveFpRays) throw new InvalidDataException("Bad BillyQ fp ray count.");
            fpRays.Clear();
            for (int i = 0; i < rayCount; i++)
            {
                int projId = r.ReadInt32();
                var origin = new Vector2(r.ReadSingle(), r.ReadSingle());
                float originZ = r.ReadSingle();
                float pitchRad = r.ReadSingle();
                if (projId < 1 || !Simulation.IsFinite(origin) || !float.IsFinite(originZ)
                    || !float.IsFinite(pitchRad) || MathF.Abs(pitchRad) > 1.50f)
                    throw new InvalidDataException("Bad BillyQ fp ray entry.");
                fpRays.Add(new FpShotRay
                {
                    ProjectileId = projId,
                    Origin = origin,
                    OriginZ = originZ,
                    PitchRad = pitchRad,
                });
            }
        }
    }
}
