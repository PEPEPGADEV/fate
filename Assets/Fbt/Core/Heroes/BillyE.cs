using System;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    /// <summary>
    /// Billy E — Skedaddle: LVL 0 backdash away from cursor (stops on walls; passes through walls with Yellow 2
    /// <see cref="BillyTalents.EscapeArt"/>) + 3 s buff (+600 Q/W range, +600 vision, +40 AGI).
    /// Under D: spends 1 bullet to fire 3 LVL 1 linear fan bullets toward the cursor (with Yellow 2, limits hit enemies' vision to 200 u for 1.5 s).
    /// </summary>
    public sealed class BillyE : Ability
    {
        public const string Name = "billy_skedaddle";
        public const short CueDashPlain = 1;
        public const short CueDashShoot = 2;
        public const short CueBulletHit = 3;
        public const short CueStanceEnter = 4;
        public const short CueStanceExit = 5;
        public const byte VariantFanBullet = 1;

        public int CombatLevel { get; set; } = 1;
        public float DashDistance { get; set; } = 600f;
        public float DashSpeed { get; set; } = 2000f;
        public float BuffDuration { get; set; } = 3f;
        public float BonusRange { get; set; } = 600f;
        public float BonusVision { get; set; } = 600f;
        public float BonusAgi { get; set; } = 10f;
        public int BulletCount { get; set; } = 3;
        public float BulletSpread { get; set; } = 15f;
        public float BulletRange { get; set; } = 900f;
        public float BulletWidth { get; set; } = 70f;
        public float BulletSpeed { get; set; } = 7000f;
        public float BulletAgiMult { get; set; } = 1.20f;

        public bool LastDashUsedD { get; private set; }
        public bool StancePending { get; private set; }
        public bool InStance { get; private set; }
        public int StanceShotsRemaining { get; private set; }
        public float StanceRemaining { get; private set; }
        public float SavedNormalQCooldown { get; private set; }

        public override int BaseCombatLevel => CombatLevel;
        public override int EffectiveCombatLevel(Unit caster) => Simulation.BoostCombatLevel(caster, CombatLevel);
        public int EffectiveDashDefenseLevel(Unit caster) =>
            BillyTalents.HasSlipGuard(caster) ? Simulation.BoostDefenseLevel(caster, BillyTalents.SlipGuardShieldLevel) : 0;
        public float EffectiveBuffDuration(Unit caster) =>
            BuffDuration + (BillyTalents.HasSteadyAim(caster) ? BillyTalents.SteadyAimBuffDurationBonus : 0f);
        public float EffectiveBonusAgi(Unit caster) =>
            BonusAgi + (BillyTalents.HasSteadyAim(caster) ? BillyTalents.SteadyAimBonusAgi : 0f);
        public override DamageKind DamageKind => DamageKind.Magical;
        public override float RangeHint => DashDistance;
        public override float RangeHintFor(Unit caster) =>
            BillyTalents.HasQuickdraw(caster) ? BillyTalents.QuickdrawETargetRange : DashDistance;
        public override float InnerRangeHintFor(Unit caster) =>
            BillyTalents.HasQuickdraw(caster) ? DashDistance : 0f;
        public override float AmbientRangeHintFor(Unit caster) =>
            BillyTalents.HasQuickdraw(caster) && IsReady && !InStance && !StancePending
                ? BillyTalents.QuickdrawETargetRange
                : 0f;
        public override bool AimOnHudClick => true;
        public override bool AllowsOptionalUnitTarget(Unit caster) => BillyTalents.HasQuickdraw(caster);

        protected internal override bool CanTarget(Simulation sim, Unit caster, CastTarget target)
        {
            if (target.Unit == null) return true;
            return sim != null && caster != null && BillyTalents.HasQuickdraw(caster)
                && target.Unit.Kind != UnitKind.Ward
                && target.Unit.Team != caster.Team
                && sim.CanHitEnemy(caster, target.Unit, isDirect: true);
        }

        public override float ActiveWindowFraction(Simulation sim, Unit caster, out float remainingSeconds)
        {
            if (InStance && BillyTalents.QuickdrawStanceMaxDuration > 1e-4f)
            {
                remainingSeconds = Math.Max(0f, StanceRemaining);
                return Math.Clamp(remainingSeconds / BillyTalents.QuickdrawStanceMaxDuration, 0f, 1f);
            }
            remainingSeconds = 0f;
            return -1f;
        }

        public override (int current, int max) SlotCounter(Unit caster) =>
            InStance ? (StanceShotsRemaining, BillyTalents.QuickdrawStanceMaxShots) : (0, 0);

        public static BillyE FromData() => new BillyE
        {
            CombatLevel = (int)Kv1.Float(HeroData.Ability(Name), "CombatLevel", 1f),
            CastTime = HeroData.Value(Name, "custom_cast_time"),
            Cooldown = HeroData.Value(Name, "custom_cooldown"),
            DashDistance = HeroData.Value(Name, "dash_distance"),
            DashSpeed = HeroData.Value(Name, "dash_speed"),
            BuffDuration = HeroData.Value(Name, "buff_duration"),
            BonusRange = HeroData.Value(Name, "bonus_range"),
            BonusVision = HeroData.Value(Name, "bonus_vision"),
            BonusAgi = HeroData.Value(Name, "bonus_agi"),
            BulletCount = Math.Max(1, (int)HeroData.Value(Name, "bullet_count")),
            BulletSpread = HeroData.Value(Name, "bullet_spread"),
            BulletRange = HeroData.Value(Name, "bullet_range"),
            BulletWidth = HeroData.Value(Name, "bullet_width"),
            BulletSpeed = HeroData.Value(Name, "bullet_speed"),
            BulletAgiMult = HeroData.Value(Name, "bullet_agi_mult"),
        };

        public static BillyE Of(Unit unit)
        {
            if (unit == null) return null;
            var list = unit.Abilities;
            if (unit.Loadout == Loadouts.Billy)
                return list.Count > 2 ? list[2] as BillyE : null;
            for (int i = 0; i < list.Count; i++)
                if (list[i] is BillyE e) return e;
            return null;
        }

        protected internal override void OnCastStart(Simulation sim, Unit caster)
        {
            var aimPoint = caster.CastTarget.Unit != null && caster.CastTarget.Unit.IsAlive
                ? sim.SeenPosition(caster, caster.CastTarget.Unit)
                : caster.CastTarget.Point;
            var dir = Simulation.SafeDirection(caster.Position, aimPoint, caster.Facing, out _);
            Simulation.Face(caster, dir, instant: true);
        }

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            if (InStance) ExitStance(sim, caster, emitCue: false);
            StancePending = false;

            bool targetedStance = false;
            Vector2 aimPoint = target.Point;
            if (BillyTalents.HasQuickdraw(caster) && target.Unit != null && target.Unit.IsAlive
                && target.Unit.Kind != UnitKind.Ward && target.Unit.Team != caster.Team
                && sim.CanHitEnemy(caster, target.Unit, isDirect: true))
            {
                aimPoint = sim.SeenPosition(caster, target.Unit);
                float maxLeash = BillyTalents.QuickdrawETargetRange + 150f;
                if (Vector2.DistanceSquared(caster.Position, aimPoint) <= maxLeash * maxLeash)
                    targetedStance = true;
            }

            var forward = Simulation.SafeDirection(caster.Position, aimPoint, caster.Facing, out _);
            Simulation.Face(caster, forward, instant: true);
            var dashDir = BillyTalents.HasFirstPerson(caster) && target.IsVector && float.IsFinite(target.Angle)
                ? new Vector2(MathF.Cos(target.Angle), MathF.Sin(target.Angle))
                : -forward;
            var shootDir = -dashDir;

            var dash = new DashParams
            {
                Duration = DashSpeed > 1f ? DashDistance / DashSpeed + 0.05f : 0.35f,
                HitRadius = 0f,
                ForwardRadius = -1f,
                CollisionRadius = 0f,
                Level = 0,
                NoUnitHits = true,
                KeepFacing = true,
                TerrainMode = BillyTalents.HasEscapeArt(caster) ? DashTerrainMode.PassThroughAndSettle : DashTerrainMode.Stop,
            };
            int shieldLevel = EffectiveDashDefenseLevel(caster);
            if (shieldLevel > 0)
                sim.ApplyDefense(caster, caster, shieldLevel, dash.Duration, BillyTalents.SlipGuardShieldAngle, ParryKind.None, source: this);
            caster.Knockback = null;
            StancePending = targetedStance;
            sim.StartDash(caster, this, caster.Position + dashDir * DashDistance, DashSpeed, dash);
            if (caster.Dash == null)
            {
                if (shieldLevel > 0) sim.RemoveDefense(caster, this);
                if (StancePending) EnterStance(sim, caster);
            }

            float buffDur = EffectiveBuffDuration(caster);
            var buff = sim.ApplyModifier<BillySkedaddleBuffModifier>(caster, caster, buffDur);
            if (buff != null)
            {
                buff.BonusAgi = EffectiveBonusAgi(caster);
                buff.BonusVision = BonusVision;
                buff.BonusRange = BonusRange;
                buff.TotalDuration = buffDur;
            }

            bool dUsed = BillyD.Of(caster)?.TrySpend(sim, caster, 1, requireArmed: true) ?? false;
            LastDashUsedD = dUsed;
            int idx = caster.abilities.IndexOf(this);
            sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, idx, position: caster.Position,
                secondaryId: dUsed ? CueDashShoot : CueDashPlain);

            if (!dUsed) return;

            int count = Math.Max(1, BulletCount);
            float halfRad = BulletSpread * 0.5f * (MathF.PI / 180f);
            float baseAngle = MathF.Atan2(shootDir.Y, shootDir.X);
            float dur = BulletSpeed > 1f ? BulletRange / BulletSpeed + 0.1f : 0.5f;
            var pp = ProjectileParams.Linear(radius: BulletWidth * 0.5f, level: EffectiveCombatLevel(caster), destroyOnHit: true);
            for (int i = 0; i < count; i++)
            {
                float t = count > 1 ? (float)i / (count - 1) : 0.5f;
                float ang = baseAngle - halfRad + 2f * halfRad * t;
                var dir = new Vector2(MathF.Cos(ang), MathF.Sin(ang));
                var proj = sim.LaunchProjectile(caster, this, dir, BulletSpeed, BulletRange, dur, pp);
                if (proj != null) proj.Variant = VariantFanBullet;
            }
        }

        void EnterStance(Simulation sim, Unit caster)
        {
            StancePending = false;
            if (caster == null || !caster.IsAlive || !BillyTalents.HasQuickdraw(caster)) return;
            InStance = true;
            StanceShotsRemaining = BillyTalents.QuickdrawStanceMaxShots;
            StanceRemaining = BillyTalents.QuickdrawStanceMaxDuration;
            caster.MoveTarget = null;
            if (BillyQ.Of(caster) is BillyQ q)
            {
                SavedNormalQCooldown = q.CooldownRemaining;
                q.CooldownRemaining = 0f;
            }
            int idx = caster.abilities.IndexOf(this);
            sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, idx, position: caster.Position, secondaryId: CueStanceEnter);
        }

        internal void ConsumeStanceShot(Simulation sim, Unit caster)
        {
            if (!InStance) return;
            StanceShotsRemaining = Math.Max(0, StanceShotsRemaining - 1);
            if (StanceShotsRemaining <= 0)
                ExitStance(sim, caster, emitCue: true);
        }

        void ExitStance(Simulation sim, Unit caster, bool emitCue)
        {
            if (!InStance)
            {
                StanceShotsRemaining = 0;
                SavedNormalQCooldown = 0f;
                return;
            }
            bool firedInStance = StanceShotsRemaining < BillyTalents.QuickdrawStanceMaxShots;
            InStance = false;
            StanceShotsRemaining = 0;
            StanceRemaining = 0f;
            if (caster != null && BillyQ.Of(caster) is BillyQ q)
            {
                float restoreCd = SavedNormalQCooldown;
                if (firedInStance && !(sim != null && sim.Wtf))
                    restoreCd = Math.Max(restoreCd, q.Cooldown * caster.CooldownMultiplier);
                if (restoreCd > q.CooldownRemaining)
                    q.CooldownRemaining = restoreCd;
            }
            SavedNormalQCooldown = 0f;
            if (emitCue && sim != null && caster != null)
            {
                int idx = caster.abilities.IndexOf(this);
                sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, idx, position: caster.Position, secondaryId: CueStanceExit);
            }
        }

        protected internal override void OnDashFinish(Simulation sim, Unit caster, DashState dash, DashEnd reason)
        {
            sim.RemoveDefense(caster, this);
            if (!StancePending) return;
            StancePending = false;
            if (caster != null && caster.IsAlive && !Simulation.IsEffectivelyStunned(caster)
                && BillyTalents.HasQuickdraw(caster)
                && (reason == DashEnd.Completed || reason == DashEnd.Blocked))
            {
                EnterStance(sim, caster);
            }
        }

        internal override void StepAbility(Simulation sim, Unit caster, float dt, float cdDt)
        {
            if (SavedNormalQCooldown > 0f)
                SavedNormalQCooldown = SavedNormalQCooldown - cdDt <= 1e-4f ? 0f : SavedNormalQCooldown - cdDt;
            if (!InStance)
            {
                SavedNormalQCooldown = 0f;
                return;
            }
            if (!caster.IsAlive || !BillyTalents.HasQuickdraw(caster) || Simulation.IsEffectivelyStunned(caster)
                || caster.Knockback != null || caster.MoveTarget.HasValue)
            {
                ExitStance(sim, caster, emitCue: true);
                return;
            }
            StanceRemaining = StanceRemaining - dt <= 1e-4f ? 0f : StanceRemaining - dt;
            if (StanceRemaining <= 0f)
                ExitStance(sim, caster, emitCue: true);
        }

        internal override bool OnOwnerOrder(Simulation sim, Unit caster, Order order)
        {
            if (!InStance) return false;
            if (order.Kind == OrderKind.Move || order.Kind == OrderKind.AttackMove || order.Kind == OrderKind.Stop)
                ExitStance(sim, caster, emitCue: true);
            return false;
        }

        internal override void OnOwnerOtherCastStart(Simulation sim, Unit caster, Ability other)
        {
            if (InStance && !(other is BillyQ || other is BillyW || other is BillyD || other is BillyF))
                ExitStance(sim, caster, emitCue: true);
        }

        internal override void OnOwnerOtherCastExecute(Simulation sim, Unit caster, Ability executed)
        {
            if (executed is BillyF && BillyTalents.HasStash(caster) && SavedNormalQCooldown > 0f)
                SavedNormalQCooldown = Math.Max(0f, SavedNormalQCooldown - BillyTalents.StashCooldownReduction);
        }

        internal override void OnOwnerStunned(Simulation sim, Unit caster, bool subTick)
        {
            StancePending = false;
            ExitStance(sim, caster, emitCue: true);
        }

        internal override void OnOwnerKilled(Simulation sim, Unit caster)
        {
            StancePending = false;
            ExitStance(sim, caster, emitCue: false);
        }

        internal override void OnUnitDisplaced(Simulation sim, Unit owner, Unit displaced, Ability source)
        {
            if (owner != null && owner == displaced && source != this)
            {
                StancePending = false;
                ExitStance(sim, owner, emitCue: true);
            }
        }

        internal override void CancelActive(Simulation sim, Unit caster)
        {
            StancePending = false;
            ExitStance(sim, caster, emitCue: false);
        }

        protected internal override float EstimateProjectileHitDamage(Simulation sim, Unit source, Projectile projectile, Unit target)
        {
            var attacker = sim.EffectiveProjectileAttacker(projectile, source);
            return sim.EstimateHitDamage(attacker, target, attacker.Agility * BulletAgiMult, magical: true);
        }

        protected internal override void OnProjectileHit(Simulation sim, Unit source, Projectile projectile, Unit target)
        {
            var attacker = sim.EffectiveProjectileAttacker(projectile, source);
            float raw = attacker.Agility * BulletAgiMult;
            float dealt = sim.ApplyMagicalDamage(attacker, target, raw);
            if (sim.WasHitCountered(attacker, target, dealt)) return;
            if (BillyTalents.HasEscapeArt(attacker) && target.IsAlive)
            {
                var blind = sim.ApplyModifier<BillyEscapeBlindModifier>(target, attacker, BillyTalents.EscapeArtBlindDuration);
                if (blind != null)
                {
                    blind.VisionCap = BillyTalents.EscapeArtVisionCap;
                    blind.TotalDuration = BillyTalents.EscapeArtBlindDuration;
                }
            }
            int idx = source.abilities.IndexOf(this);
            sim.EmitEvent(source.Id, SimEventKind.AbilityCue, idx, position: target.Position, secondaryId: CueBulletHit);
        }

        internal override void OnRoundReset(Simulation sim, Unit caster)
        {
            LastDashUsedD = false;
            StancePending = false;
            InStance = false;
            StanceShotsRemaining = 0;
            StanceRemaining = 0f;
            SavedNormalQCooldown = 0f;
        }

        internal override bool HasSnapshotState =>
            LastDashUsedD || StancePending || InStance || StanceShotsRemaining != 0
            || StanceRemaining > 0f || SavedNormalQCooldown > 0f;

        internal override void ResetSnapshotState()
        {
            LastDashUsedD = false;
            StancePending = false;
            InStance = false;
            StanceShotsRemaining = 0;
            StanceRemaining = 0f;
            SavedNormalQCooldown = 0f;
        }

        internal override void WriteState(BinaryWriter w)
        {
            byte flags = (byte)((LastDashUsedD ? 1 : 0)
                | (StancePending ? 2 : 0)
                | (InStance ? 4 : 0)
                | (SavedNormalQCooldown > 0f ? 8 : 0));
            w.Write(flags);
            if (InStance)
            {
                w.Write(StanceRemaining);
                w.Write((byte)Math.Clamp(StanceShotsRemaining, 0, 255));
            }
            if (SavedNormalQCooldown > 0f) w.Write(SavedNormalQCooldown);
        }

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            byte flags = r.ReadByte();
            if ((flags & ~0x0F) != 0) throw new InvalidDataException("Bad BillyE flags.");
            bool usedD = (flags & 1) != 0;
            bool pending = (flags & 2) != 0;
            bool inStance = (flags & 4) != 0;
            bool hasSavedQ = (flags & 8) != 0;
            float stanceRem = inStance ? r.ReadSingle() : 0f;
            int stanceShots = inStance ? r.ReadByte() : 0;
            float savedQ = hasSavedQ ? r.ReadSingle() : 0f;
            if (inStance && (!(stanceRem >= 0f && stanceRem <= 30f) || stanceShots > 32))
                throw new InvalidDataException("Bad BillyE stance state.");
            if (hasSavedQ && !(savedQ >= 0f && savedQ <= 60f))
                throw new InvalidDataException("Bad BillyE saved Q cooldown.");
            LastDashUsedD = usedD;
            StancePending = pending;
            InStance = inStance;
            StanceShotsRemaining = stanceShots;
            StanceRemaining = stanceRem;
            SavedNormalQCooldown = savedQ;
        }
    }
}
