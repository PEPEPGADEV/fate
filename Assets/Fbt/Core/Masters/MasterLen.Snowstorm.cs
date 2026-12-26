using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    /// <summary>
    /// Sleep mark applied to enemy heroes struck by Master Len's upgraded R (<see cref="LenSleepOrb"/>).
    /// Reveals the marked hero through fog of war to Len's team so recast R (<see cref="LenSnowstorm"/>)
    /// can select them globally. Cleared by strong dispel or consumed when the snowstorm begins.
    /// </summary>
    public sealed class LenSleepMarkModifier : Modifier
    {
        public sbyte ViewerTeam { get; internal set; } = -1;
        public float TotalDuration { get; internal set; } = LenSleepOrb.DefaultMarkDuration;

        public override bool RevealsParentThroughFogToTeam(int viewerTeam) =>
            ViewerTeam >= 0 && viewerTeam == ViewerTeam;

        public override bool RevealsParentWithTrueSightToTeam(int viewerTeam) =>
            ViewerTeam >= 0 && viewerTeam == ViewerTeam;

        public override bool CanDispel(bool strong, bool buffs, bool debuffs) => strong && debuffs;
        internal override bool RemovedOnCasterLoadoutChange => true;

        public static LenSleepMarkModifier Of(Unit unit, Unit caster = null)
        {
            if (unit == null) return null;
            for (int i = 0; i < unit.modifiers.Count; i++)
            {
                if (unit.modifiers[i] is LenSleepMarkModifier m && (caster == null || m.Caster == caster))
                    return m;
            }
            return null;
        }

        internal override void Write(BinaryWriter w)
        {
            w.Write(ViewerTeam);
            w.Write(TotalDuration);
        }

        internal override void Read(BinaryReader r)
        {
            ViewerTeam = r.ReadSByte();
            TotalDuration = r.ReadSingle();
            if (ViewerTeam < -1 || ViewerTeam > 1
                || !(TotalDuration >= 0f && TotalDuration <= 60f) || float.IsNaN(TotalDuration))
                throw new InvalidDataException("Bad Len sleep mark modifier.");
        }
    }

    /// <summary>
    /// Environmental blizzard debuff applied to the enemy trapped inside Master Len's 20 s
    /// <see cref="LenSnowstorm"/> arena: slows movement speed and cuts vision to personal-only near-sight.
    /// </summary>
    public sealed class LenSnowstormDebuffModifier : Modifier
    {
        public float MoveSlowPercent { get; internal set; } = LenSnowstorm.DefaultMoveSlowPct;
        public float VisionCap { get; internal set; } = LenSnowstorm.DefaultEnemyVisionCap;
        public float TotalDuration { get; internal set; } = LenSnowstorm.DefaultStormDuration;

        public override float MoveSpeedPercent => -MoveSlowPercent;
        public override float VisionRadiusCap => VisionCap;
        public override bool IsolatesOwnerVision => true;
        public override bool CanDispel(bool strong, bool buffs, bool debuffs) => false;
        internal override bool RemovedOnCasterLoadoutChange => true;

        public static LenSnowstormDebuffModifier Of(Unit unit, Unit caster = null)
        {
            if (unit == null) return null;
            for (int i = 0; i < unit.modifiers.Count; i++)
            {
                if (unit.modifiers[i] is LenSnowstormDebuffModifier m && (caster == null || m.Caster == caster))
                    return m;
            }
            return null;
        }

        internal override void Write(BinaryWriter w)
        {
            w.Write(MoveSlowPercent);
            w.Write(VisionCap);
            w.Write(TotalDuration);
        }

        internal override void Read(BinaryReader r)
        {
            MoveSlowPercent = r.ReadSingle();
            VisionCap = r.ReadSingle();
            TotalDuration = r.ReadSingle();
            if (!(MoveSlowPercent >= 0f && MoveSlowPercent <= 100f) || float.IsNaN(MoveSlowPercent)
                || !(VisionCap >= 0f && VisionCap <= 5000f) || float.IsNaN(VisionCap)
                || !(TotalDuration >= 0f && TotalDuration <= 60f) || float.IsNaN(TotalDuration))
                throw new InvalidDataException("Bad Len snowstorm debuff modifier.");
        }
    }

    /// <summary>
    /// 3 s drowsy-sight debuff applied to enemy heroes struck by Master Len's upgraded R (<see cref="LenSleepOrb"/>):
    /// reduces how far the victim can see Len's own Hero by 75% (to 25% of personal sight), ignoring shared ally,
    /// ward, base, and capture-zone sight for that Hero while leaving vision of everything else unchanged.
    /// </summary>
    public sealed class LenSleepSightModifier : Modifier
    {
        public int HiddenHeroId { get; internal set; } = -1;
        public float VisionReductionPercent { get; internal set; } = LenSleepOrb.DefaultHeroVisionReductionPct;
        public float TotalDuration { get; internal set; } = LenSleepOrb.DefaultHeroVisionReductionDuration;

        public override bool TryGetPersonalTargetVisionMultiplier(Unit target, out float visionMultiplier)
        {
            if (target != null && HiddenHeroId >= 0 && target.Id == HiddenHeroId)
            {
                visionMultiplier = Math.Clamp(1f - VisionReductionPercent / 100f, 0f, 1f);
                return true;
            }
            visionMultiplier = 1f;
            return false;
        }

        public override bool CanDispel(bool strong, bool buffs, bool debuffs) => strong && debuffs;
        internal override bool RemovedOnCasterLoadoutChange => true;

        public static LenSleepSightModifier Of(Unit unit, Unit caster = null)
        {
            if (unit == null) return null;
            for (int i = 0; i < unit.modifiers.Count; i++)
            {
                if (unit.modifiers[i] is LenSleepSightModifier m && (caster == null || m.Caster == caster))
                    return m;
            }
            return null;
        }

        internal override void Write(BinaryWriter w)
        {
            w.Write(HiddenHeroId);
            w.Write(VisionReductionPercent);
            w.Write(TotalDuration);
        }

        internal override void Read(BinaryReader r)
        {
            HiddenHeroId = r.ReadInt32();
            VisionReductionPercent = r.ReadSingle();
            TotalDuration = r.ReadSingle();
            if (HiddenHeroId < -1
                || !(VisionReductionPercent >= 0f && VisionReductionPercent <= 100f) || float.IsNaN(VisionReductionPercent)
                || !(TotalDuration >= 0f && TotalDuration <= 60f) || float.IsNaN(TotalDuration))
                throw new InvalidDataException("Bad Len sleep sight modifier.");
        }
    }

    /// <summary>Phase of Master Len's <see cref="LenSnowstorm"/>: brief mirror-shatter intro in Fuyuki, then 20 s duel in ZoneSnow.</summary>
    public enum LenSnowstormStage : byte
    {
        None = 0,
        Intro = 1,
        Active = 2,
    }

    /// <summary>
    /// Brief cinematic stasis modifier applied to both duelists during <see cref="LenSnowstormStage.Intro"/>
    /// so neither hero can act or be interrupted by stray hits while the mirror-shatter transition plays.
    /// Also applied to Master Len with <see cref="RevealToTeam"/> set to the enemy's team so the enemy's
    /// close-up intro camera always sees Len clearly even across walls/fog.
    /// </summary>
    public sealed class LenSnowstormIntroModifier : Modifier
    {
        public sbyte RevealToTeam { get; internal set; } = -1;

        public override bool BlocksActions => true;
        public override bool Anchors => true;
        public override bool DisablesTeleport => true;
        public override bool GrantsComboProtection => true;
        public override bool RevealsParentThroughFogToTeam(int viewerTeam) =>
            RevealToTeam >= 0 && viewerTeam == RevealToTeam;
        public override bool RevealsParentWithTrueSightToTeam(int viewerTeam) =>
            RevealToTeam >= 0 && viewerTeam == RevealToTeam;
        public override bool CanDispel(bool strong, bool buffs, bool debuffs) => false;
        internal override bool RemovedOnCasterLoadoutChange => true;

        public static LenSnowstormIntroModifier Of(Unit unit, Unit caster = null)
        {
            if (unit == null) return null;
            for (int i = 0; i < unit.modifiers.Count; i++)
            {
                if (unit.modifiers[i] is LenSnowstormIntroModifier m && (caster == null || m.Caster == caster))
                    return m;
            }
            return null;
        }

        internal override void Write(BinaryWriter w) => w.Write(RevealToTeam);

        internal override void Read(BinaryReader r)
        {
            RevealToTeam = r.ReadSByte();
            if (RevealToTeam < -1 || RevealToTeam > 1)
                throw new InvalidDataException("Bad Len snowstorm intro modifier.");
        }
    }

    /// <summary>
    /// Upgraded Master Len R: Fantasy Bubble (WC3 jo_fbt A048). Castable both in cat form (exits cat
    /// at the cat's position) and without cat form (manifests beside her Hero): channels for 0.7 s
    /// and launches an unclashable orb through walls and enemies that places <see cref="LenSleepMarkModifier"/>
    /// on every enemy hero struck. While any enemy hero bears the mark and <see cref="LenSnowstorm"/> is off
    /// cooldown, slot R swaps to it.
    /// </summary>
    public sealed class LenSleepOrb : MasterCastAbility
    {
        public const string Name = "player_support_len_sleep_orb";
        public const float SpawnOffset = 50f;
        public const float ManifestOffset = 115f;
        public const float DefaultCastTime = 0.7f;
        public const float DefaultLingerDuration = 0.5f;
        public const float DefaultCooldown = 70f;
        public const float DefaultProjectileSpeed = 1950f;
        public const float DefaultProjectileRange = 1700f;
        public const float DefaultProjectileRadius = 160f;
        public const float DefaultProjectileLifetime = 1.6f;
        public const float DefaultMarkDuration = 3f;
        public const float DefaultHeroVisionReductionDuration = 3f;
        public const float DefaultHeroVisionReductionPct = 75f;

        public const int CueCastStart = 1;
        public const int CueOrbLaunch = 2;
        public const int CueMarkApplied = 3;
        public const int CueStormEnter = 4;
        public const int CueStormEnterOrigin = 5;
        public const int CueStormExit = 6;
        public const int CueStormIntro = 7;
        public const int CueStormIntroShatter = 8;

        public float LingerDuration { get; set; } = DefaultLingerDuration;
        public float ProjectileSpeed { get; set; } = DefaultProjectileSpeed;
        public float ProjectileRange { get; set; } = DefaultProjectileRange;
        public float ProjectileRadius { get; set; } = DefaultProjectileRadius;
        public float ProjectileLifetime { get; set; } = DefaultProjectileLifetime;
        public float MarkDuration { get; set; } = DefaultMarkDuration;
        public float HeroVisionReductionDuration { get; set; } = DefaultHeroVisionReductionDuration;
        public float HeroVisionReductionPct { get; set; } = DefaultHeroVisionReductionPct;

        public LenSnowstorm Storm { get; internal set; }
        public Vector2 AimDirection { get; private set; } = Vector2.UnitX;

        public override bool AimOnHudClick => true;
        public override bool AllowsPointTarget(Unit caster) => true;
        public override bool CenterRangeOnOwnerHero => false;
        public override float RangeHint => ProjectileRange;
        internal override bool HasActiveForm => Storm != null;
        internal override bool IsHiddenSlot(Unit caster) => caster != null && !caster.MasterUpgraded;

        protected internal override Ability ActiveForm(Simulation sim, Unit caster) =>
            caster != null && caster.MasterUpgraded && Storm != null
            && (sim == null || !sim.Rounds.Duel.IsActive)
            && !Storm.StormActive && Storm.CooldownRemaining <= Simulation.Epsilon
            && Storm.HasMarkedEnemy(sim, caster)
                ? (Ability)Storm
                : this;

        public static LenSleepOrb FromData()
        {
            float Val(string key, float fallback) =>
                HeroData.HasAbility(Name)
                    ? Kv1.Float(Kv1.Block(HeroData.Ability(Name), "AbilityValues"), key, fallback)
                    : fallback;

            var kv = HeroData.HasAbility(Name) ? HeroData.Ability(Name) : null;
            return new LenSleepOrb
            {
                BaseManaCost = kv != null ? (int)Kv1.Float(kv, "AbilityManaCost", 0f) : 0,
                CastTime = Val("custom_cast_time", DefaultCastTime),
                LingerDuration = Val("linger_duration", DefaultLingerDuration),
                Cooldown = Val("custom_cooldown", DefaultCooldown),
                ProjectileSpeed = Val("projectile_speed", DefaultProjectileSpeed),
                ProjectileRange = Val("projectile_range", DefaultProjectileRange),
                ProjectileRadius = Val("projectile_radius", DefaultProjectileRadius),
                ProjectileLifetime = Val("projectile_lifetime", DefaultProjectileLifetime),
                MarkDuration = Val("mark_duration", DefaultMarkDuration),
                HeroVisionReductionDuration = Val("hero_vision_reduction_duration", DefaultHeroVisionReductionDuration),
                HeroVisionReductionPct = Val("hero_vision_reduction_pct", DefaultHeroVisionReductionPct),
            };
        }

        public static LenSleepOrb Of(Unit master)
        {
            if (master != null)
                for (int i = 0; i < master.Abilities.Count; i++)
                    if (master.Abilities[i] is LenSleepOrb o) return o;
            return null;
        }

        protected override bool ExtraCanCast(Simulation sim, Unit caster, Unit hero)
        {
            if (!caster.MasterUpgraded) return false;
            if (caster.MasterState != MasterState.Parked && caster.MasterState != MasterState.Active) return false;
            var dashStage = LenCatDash.Of(caster)?.Stage ?? LenDashStage.None;
            if (dashStage != LenDashStage.None && dashStage != LenDashStage.Linger) return false;
            return !(Storm != null && Storm.StormActive);
        }

        protected internal override void OnCastStart(Simulation sim, Unit caster)
        {
            base.OnCastStart(sim, caster);
            var hero = sim.GetMasterTargetHero(caster);
            if (caster.MasterState == MasterState.Parked)
            {
                var originPos = hero != null ? hero.Position : caster.Position;
                var fallbackFwd = hero != null ? MasterCore.SafeForward(hero) : MasterCore.SafeForward(caster);
                AimDirection = MasterCore.SafeDirection(originPos, caster.CastTarget.Point, fallbackFwd);
                var spawnPos = originPos + AimDirection * ManifestOffset;
                MasterCore.Manifest(sim, caster, CastTimeFor(caster) + LingerDuration, spawnPos);
            }
            else
            {
                AimDirection = MasterCore.SafeDirection(caster.Position, caster.CastTarget.Point, MasterCore.SafeForward(caster));
                MasterCoreAbility.Of(caster)?.SetReturnTimer(CastTimeFor(caster) + LingerDuration);
            }
            caster.MasterIsLenCat = false;
            caster.modifiers.RemoveAll(m => m is InvisibleModifier);
            caster.MoveTarget = null;
            Simulation.Face(caster, AimDirection, instant: true);
            caster.MasterCastFacingLocked = true;
            sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, caster.abilities.IndexOf(this),
                position: caster.Position, secondaryId: CueCastStart);
        }

        protected internal override void OnCastInterrupted(Simulation sim, Unit caster)
        {
            if (caster != null) caster.MasterCastFacingLocked = false;
            base.OnCastInterrupted(sim, caster);
        }

        internal override void CancelActive(Simulation sim, Unit owner)
        {
            if (owner != null) owner.MasterCastFacingLocked = false;
            ClearMarksBy(sim, owner);
            ClearSightDebuffsBy(sim, owner);
        }

        internal override void OnRoundReset(Simulation sim, Unit owner)
        {
            if (owner != null) owner.MasterCastFacingLocked = false;
            ClearMarksBy(sim, owner);
            ClearSightDebuffsBy(sim, owner);
        }

        internal override void StepAbility(Simulation sim, Unit master, float masterDt, float heroDt)
        {
            if (master.Casting != this) return;
            var hero = sim.GetMasterTargetHero(master);
            if (hero == null || !hero.IsAlive)
                sim.CancelCast(master, startCooldown: true);
        }

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            caster.MasterCastFacingLocked = false;
            StartMasterCooldown(sim, caster, CastTimeFor(caster));

            var hero = sim.GetMasterTargetHero(caster);
            if (hero == null || !hero.IsAlive)
            {
                MasterCore.ReturnWhenFree(caster);
                return;
            }

            var dir = AimDirection.LengthSquared() > 1e-4f
                ? Vector2.Normalize(AimDirection)
                : MasterCore.SafeDirection(caster.Position, target.Point, MasterCore.SafeForward(caster));
            var origin = caster.Position + dir * SpawnOffset;

            var p = new ProjectileParams
            {
                Radius = ProjectileRadius,
                ForwardRadius = -1f,
                CollisionRadius = ProjectileRadius,
                Level = 0,
                CollideWithAttacks = false,
                HitUnits = true,
                DestroyOnHit = false,
                RehitDelay = -1f,
                DirectOnly = false,
                DieWithSource = false,
                StopOnTerrain = false,
                StopOnProps = false,
                CanHitWards = false,
                TargetUnitId = -1,
            };
            sim.LaunchProjectile(caster, this, dir, ProjectileSpeed, ProjectileRange, ProjectileLifetime, p, origin: origin);
            sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, caster.abilities.IndexOf(this),
                position: origin, secondaryId: CueOrbLaunch);
        }

        internal override bool CanProjectileHitTarget(Simulation sim, Unit source, Projectile projectile, Unit target) =>
            target != null && source != null && target.Kind == UnitKind.Hero && sim.AreHostile(source, target);

        protected internal override void OnProjectileHit(Simulation sim, Unit source, Projectile projectile, Unit target)
        {
            if (source == null || target == null || target.Kind != UnitKind.Hero || !target.IsAlive || !target.IsTargetable)
                return;
            if (!sim.AreHostile(source, target)) return;

            if (sim.IsAuthority)
            {
                var existing = LenSleepMarkModifier.Of(target, source);
                if (existing != null)
                {
                    existing.Remaining = MarkDuration;
                    existing.TotalDuration = MarkDuration;
                    existing.ViewerTeam = (sbyte)source.Team;
                }
                else
                {
                    var mod = sim.ApplyModifier<LenSleepMarkModifier>(target, source, MarkDuration);
                    if (mod != null)
                    {
                        mod.ViewerTeam = (sbyte)source.Team;
                        mod.TotalDuration = MarkDuration;
                    }
                }

                int hiddenHeroId = sim.GetMasterTargetHero(source)?.Id ?? source.OwnerUnitId;
                if (HeroVisionReductionDuration > 0f && HeroVisionReductionPct > 0f && hiddenHeroId >= 0)
                {
                    var sight = LenSleepSightModifier.Of(target, source);
                    if (sight != null)
                    {
                        sight.Remaining = HeroVisionReductionDuration;
                        sight.TotalDuration = HeroVisionReductionDuration;
                        sight.HiddenHeroId = hiddenHeroId;
                        sight.VisionReductionPercent = HeroVisionReductionPct;
                    }
                    else
                    {
                        var added = sim.ApplyModifier<LenSleepSightModifier>(target, source, HeroVisionReductionDuration);
                        if (added != null)
                        {
                            added.HiddenHeroId = hiddenHeroId;
                            added.VisionReductionPercent = HeroVisionReductionPct;
                            added.TotalDuration = HeroVisionReductionDuration;
                        }
                    }
                }
            }

            sim.EmitEvent(source.Id, SimEventKind.AbilityCue, source.abilities.IndexOf(this),
                position: target.Position, secondaryId: CueMarkApplied);
        }

        public override bool HasTargetMark(Unit owner, int targetId, out float remainingSeconds)
        {
            var target = owner?.ownerSim?.GetUnit(targetId);
            if (target != null && target.Kind == UnitKind.Hero && target.IsAlive && owner.IsHostile(target))
            {
                var mark = LenSleepMarkModifier.Of(target, owner);
                if (mark != null && mark.Remaining > 1e-4f)
                {
                    remainingSeconds = mark.Remaining;
                    return true;
                }
            }
            remainingSeconds = 0f;
            return false;
        }

        public override string TargetMarkLabel => "Zzz";
        public override string TargetMarkStyleClass => "world-mark-sleep";

        public override float ActiveWindowFraction(Simulation sim, Unit caster, out float remainingSeconds)
        {
            if (Storm != null && Storm.StormActive && Storm.StormTotalDuration > 0f && Storm.StormRemaining > 0f)
            {
                remainingSeconds = Storm.StormRemaining;
                return Math.Clamp(Storm.StormRemaining / Storm.StormTotalDuration, 0f, 1f);
            }
            remainingSeconds = 0f;
            return -1f;
        }

        internal static void ClearMarksBy(Simulation sim, Unit owner)
        {
            if (sim == null || owner == null) return;
            var units = sim.Units;
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                for (int m = u.modifiers.Count - 1; m >= 0; m--)
                    if (u.modifiers[m] is LenSleepMarkModifier mark && mark.Caster == owner)
                        u.modifiers.RemoveAt(m);
            }
        }

        internal static void ClearSightDebuffsBy(Simulation sim, Unit owner)
        {
            if (sim == null || owner == null) return;
            var units = sim.Units;
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                for (int m = u.modifiers.Count - 1; m >= 0; m--)
                    if (u.modifiers[m] is LenSleepSightModifier sight && sight.Caster == owner)
                        u.modifiers.RemoveAt(m);
            }
        }

        internal override bool HasSnapshotState => AimDirection != Vector2.UnitX;

        internal override void WriteState(BinaryWriter w)
        {
            w.Write(AimDirection.X);
            w.Write(AimDirection.Y);
        }

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            AimDirection = new Vector2(r.ReadSingle(), r.ReadSingle());
            if (!Simulation.IsFinite(AimDirection))
                throw new InvalidDataException("Bad Len sleep orb state.");
        }

        internal override void ResetSnapshotState()
        {
            AimDirection = Vector2.UnitX;
        }
    }

    /// <summary>
    /// Upgraded Master Len R recast: selects an enemy hero with <see cref="LenSleepMarkModifier"/> globally
    /// and pulls both Len's Hero and the chosen enemy into an isolated 20 s 1v1 snowstorm arena
    /// (<see cref="MapNavGrid.ZoneSnow"/>). The storm slows the enemy (-35% MS) and restricts their vision
    /// to 400 u personal-only sight, returning survivor(s) to Fuyuki when 20 s elapse or either duelist dies.
    /// </summary>
    public sealed class LenSnowstorm : MasterAbilityBase
    {
        public const string Name = "player_support_len_snowstorm";
        public const float DefaultCooldown = 360f;
        public const float DefaultCastRange = 1000f;
        public const float DefaultIntroDuration = 1.25f;
        public const float IntroShatterLeadTime = 0.26f;
        public const float DefaultStormDuration = 20f;
        public const float DefaultMoveSlowPct = 35f;
        public const float DefaultEnemyVisionCap = 400f;
        public const float DefaultDuelHalfSpacing = 500f;

        public float CastRange { get; set; } = DefaultCastRange;
        public float IntroDuration { get; set; } = DefaultIntroDuration;
        public float StormDuration { get; set; } = DefaultStormDuration;
        public float MoveSlowPct { get; set; } = DefaultMoveSlowPct;
        public float EnemyVisionCap { get; set; } = DefaultEnemyVisionCap;
        public float DuelHalfSpacing { get; set; } = DefaultDuelHalfSpacing;

        public LenSleepOrb Orb { get; internal set; }

        public LenSnowstormStage Stage { get; private set; }
        public float IntroElapsed { get; private set; }
        public bool IntroShatterEmitted { get; private set; }
        public Vector2 LenIntroPos { get; private set; }
        public Vector2 LenIntroFacing { get; private set; } = Vector2.UnitX;

        public bool StormActive => Stage != LenSnowstormStage.None;
        public sbyte ArenaSlot { get; private set; } = -1;
        public float StormRemaining { get; private set; }
        public float StormTotalDuration { get; private set; }
        public int HeroId { get; private set; } = -1;
        public int EnemyId { get; private set; } = -1;
        public Vector2 HeroReturnPos { get; private set; }
        public Vector2 EnemyReturnPos { get; private set; }

        public override bool BypassesMasterBusy => true;
        public override bool RequiresUnitTarget => true;
        public override bool CenterRangeOnOwnerHero => true;
        public override float RangeHint => CastRange;
        public override float UnitCastRange => CastRange;

        public static LenSnowstorm FromData()
        {
            float Val(string key, float fallback) =>
                HeroData.HasAbility(Name)
                    ? Kv1.Float(Kv1.Block(HeroData.Ability(Name), "AbilityValues"), key, fallback)
                    : fallback;

            return new LenSnowstorm
            {
                BaseManaCost = 0,
                Cooldown = Val("custom_cooldown", DefaultCooldown),
                CastRange = Val("cast_range", DefaultCastRange),
                IntroDuration = Val("intro_duration", DefaultIntroDuration),
                StormDuration = Val("storm_duration", DefaultStormDuration),
                MoveSlowPct = Val("move_slow_pct", DefaultMoveSlowPct),
                EnemyVisionCap = Val("enemy_vision_cap", DefaultEnemyVisionCap),
                DuelHalfSpacing = Val("duel_half_spacing", DefaultDuelHalfSpacing),
            };
        }

        public static LenSnowstorm Of(Unit master)
        {
            if (master != null)
                for (int i = 0; i < master.Abilities.Count; i++)
                    if (master.Abilities[i] is LenSnowstorm s) return s;
            return null;
        }

        public static bool IsAnySnowstormActive(Simulation sim)
        {
            if (sim == null) return false;
            var units = sim.Units;
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (u.Kind != UnitKind.Master) continue;
                var storm = Of(u);
                if (storm != null && storm.StormActive) return true;
            }
            return false;
        }

        public static bool IsSnowSlotActive(Simulation sim, int slot)
        {
            if (sim == null || slot < 0 || slot >= MapNavGrid.MaxSnowArenaSlots) return false;
            var units = sim.Units;
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (u.Kind != UnitKind.Master) continue;
                var storm = Of(u);
                if (storm != null && storm.StormActive && storm.ArenaSlot == slot) return true;
            }
            return false;
        }

        public static bool IsUnitInAnySnowstorm(Simulation sim, int unitId) =>
            SnowstormSlotOfUnit(sim, unitId) >= 0;

        public static int SnowstormSlotOfUnit(Simulation sim, int unitId)
        {
            if (sim == null || unitId < 0) return -1;
            var units = sim.Units;
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (u.Kind != UnitKind.Master) continue;
                var storm = Of(u);
                if (storm != null && storm.StormActive && (storm.HeroId == unitId || storm.EnemyId == unitId))
                    return storm.ArenaSlot;
            }
            return -1;
        }

        public static bool AreInSameArena(Simulation sim, Unit a, Unit b) =>
            a != null && b != null && SnowstormSlotOfUnit(sim, a.Id) == SnowstormSlotOfUnit(sim, b.Id);

        /// <summary>
        /// True while an active Master Len Snowstorm isolates an opposing team's last remaining live hero(es),
        /// leaving zero live opposing round heroes outside Snowstorm arenas so Len's teammates cannot capture the zone uncontested.
        /// </summary>
        public static bool IsCaptureZoneSuspended(Simulation sim)
        {
            if (sim == null) return false;
            var units = sim.Units;
            int capturedEnemyTeamMask = 0;
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (u.Kind != UnitKind.Master) continue;
                var storm = Of(u);
                if (storm == null || !storm.StormActive) continue;
                var enemy = sim.GetUnit(storm.EnemyId);
                if (enemy != null && Simulation.IsRoundHero(enemy) && (enemy.IsAlive || enemy.RoundRevivePending))
                    capturedEnemyTeamMask |= 1 << enemy.Team;
            }
            if (capturedEnemyTeamMask == 0) return false;

            int outsideAliveMask = 0;
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (!Simulation.IsRoundHero(u) || !u.IsAlive) continue;
                if ((capturedEnemyTeamMask & (1 << u.Team)) == 0) continue;
                if (IsUnitInAnySnowstorm(sim, u.Id) || sim.IsInVoidTrial(u)) continue;
                outsideAliveMask |= 1 << u.Team;
            }
            return (capturedEnemyTeamMask & ~outsideAliveMask) != 0;
        }

        public static int FindFreeArenaSlot(Simulation sim)
        {
            if (sim == null) return 0;
            uint usedMask = 0u;
            var units = sim.Units;
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (u.Kind != UnitKind.Master) continue;
                var storm = Of(u);
                if (storm != null && storm.StormActive
                    && storm.ArenaSlot >= 0 && storm.ArenaSlot < MapNavGrid.MaxSnowArenaSlots)
                    usedMask |= 1u << storm.ArenaSlot;
            }
            for (int slot = 0; slot < MapNavGrid.MaxSnowArenaSlots; slot++)
            {
                if ((usedMask & (1u << slot)) == 0u) return slot;
            }
            return -1;
        }

        public bool HasMarkedEnemy(Simulation sim, Unit caster)
        {
            if (sim == null || caster == null) return false;
            var units = sim.Units;
            for (int i = 0; i < units.Count; i++)
            {
                if (IsValidMarkedTarget(sim, caster, units[i]))
                    return true;
            }
            return false;
        }

        static bool IsValidMarkedTarget(Simulation sim, Unit caster, Unit target) =>
            target != null
            && caster != null
            && target.Kind == UnitKind.Hero
            && target.IsAlive
            && (sim != null ? sim.AreHostile(caster, target) : caster.IsHostile(target))
            && !target.IsHiddenFromMap
            && !target.IsHiddenByItem
            && !target.IsComboProtected
            && !target.IsProtected
            && !target.IsAnchored
            && !target.IsTeleportLocked
            && (sim == null || !IsUnitInAnySnowstorm(sim, target.Id))
            && LenSleepMarkModifier.Of(target, caster) != null;

        public override float ActiveWindowFraction(Simulation sim, Unit caster, out float remainingSeconds)
        {
            remainingSeconds = 0f;
            if (sim == null || caster == null || StormActive || CooldownRemaining > Simulation.Epsilon) return -1f;
            float maxRem = 0f;
            float maxTotal = Orb != null && Orb.MarkDuration > 0f ? Orb.MarkDuration : LenSleepOrb.DefaultMarkDuration;
            var units = sim.Units;
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (!IsValidMarkedTarget(sim, caster, u)) continue;
                var mark = LenSleepMarkModifier.Of(u, caster);
                if (mark != null && mark.Remaining > maxRem)
                {
                    maxRem = mark.Remaining;
                    if (mark.TotalDuration > 0f) maxTotal = mark.TotalDuration;
                }
            }
            if (maxRem <= 1e-4f) return -1f;
            remainingSeconds = maxRem;
            return Math.Clamp(maxRem / MathF.Max(0.01f, maxTotal), 0f, 1f);
        }

        static bool IsSpecialEventBlockingSnowstorm(Simulation sim) =>
            sim != null && (sim.Rounds.Duel.IsActive || sim.Rounds.TohnoMansionEvent.Active || sim.Rounds.PepsimanRace.IsActive);

        protected override bool ExtraCanCast(Simulation sim, Unit caster, Unit hero) =>
            caster.MasterUpgraded
            && !IsSpecialEventBlockingSnowstorm(sim)
            && (sim == null || !sim.Rounds.Enabled || (sim.Rounds.Active && !sim.Rounds.PendingNextRound))
            && CooldownRemaining <= Simulation.Epsilon
            && !StormActive
            && hero != null && hero.IsAlive
            && (sim == null || (!IsUnitInAnySnowstorm(sim, hero.Id) && FindFreeArenaSlot(sim) >= 0))
            && !hero.IsComboProtected && !hero.IsAnchored && !hero.IsTeleportLocked && !hero.IsHiddenByItem
            && HasMarkedEnemy(sim, caster);

        protected internal override bool CanTarget(Simulation sim, Unit caster, CastTarget target) =>
            !IsSpecialEventBlockingSnowstorm(sim) && IsValidMarkedTarget(sim, caster, target.Unit);

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            if (sim == null || IsSpecialEventBlockingSnowstorm(sim)) return;
            var hero = sim.GetMasterTargetHero(caster);
            var enemy = target.Unit;
            if (hero == null || !hero.IsAlive || !IsValidMarkedTarget(sim, caster, enemy)) return;
            if (CooldownRemaining > Simulation.Epsilon || StormActive || IsUnitInAnySnowstorm(sim, hero.Id)) return;
            if (hero.IsComboProtected || hero.IsAnchored || hero.IsTeleportLocked || hero.IsHiddenByItem) return;
            if (CastRange > 0f && Vector2.DistanceSquared(hero.Position, sim.SeenPosition(caster, enemy)) > CastRange * CastRange) return;

            int arenaSlot = FindFreeArenaSlot(sim);
            if (arenaSlot < 0) return;

            StartMasterCooldown(sim, caster);
            LenSleepOrb.ClearMarksBy(sim, caster);

            if (caster.Casting != null)
                sim.CancelCast(caster, startCooldown: false);
            if (caster.MasterState == MasterState.Active)
                MasterCore.ReturnToHolding(sim, caster);

            ArenaSlot = (sbyte)arenaSlot;
            HeroId = hero.Id;
            EnemyId = enemy.Id;
            HeroReturnPos = hero.Position;
            EnemyReturnPos = enemy.Position;
            StormTotalDuration = StormDuration;
            StormRemaining = StormDuration;
            IntroElapsed = 0f;
            IntroShatterEmitted = false;

            InterruptForStorm(sim, hero);
            InterruptForStorm(sim, enemy);

            if (IntroDuration <= Simulation.Epsilon)
            {
                Stage = LenSnowstormStage.Intro;
                EnterSnowArena(sim, caster, hero, enemy);
                return;
            }

            Stage = LenSnowstormStage.Intro;
            var faceToEnemy = MasterCore.SafeDirection(HeroReturnPos, EnemyReturnPos, MasterCore.SafeForward(hero));
            Simulation.Face(hero, faceToEnemy, instant: true);
            Simulation.Face(enemy, -faceToEnemy, instant: true);

            if (sim.IsAuthority)
            {
                sim.ApplyModifier<LenSnowstormIntroModifier>(hero, caster, IntroDuration + 0.15f);
                sim.ApplyModifier<LenSnowstormIntroModifier>(enemy, caster, IntroDuration + 0.15f);
            }

            // Materialize Master Len beside her Hero for the mirror-shatter cinematic push-in.
            var desiredLenPos = HeroReturnPos + faceToEnemy * 115f;
            LenIntroPos = FindReturnSpace(sim, caster, desiredLenPos);
            LenIntroFacing = faceToEnemy;
            caster.MasterState = MasterState.Active;
            caster.MasterIsLenCat = false;
            caster.modifiers.RemoveAll(m => m is InvisibleModifier);
            caster.MoveTarget = null;
            MasterCore.SnapUnit(sim, caster, LenIntroPos);
            Simulation.Face(caster, LenIntroFacing, instant: true);
            caster.MasterCastFacingLocked = true;
            MasterCoreAbility.Of(caster)?.SetReturnTimer(IntroDuration + 0.15f);
            if (sim.IsAuthority)
            {
                var lenReveal = sim.ApplyModifier<LenSnowstormIntroModifier>(caster, caster, IntroDuration + 0.15f, bypassInvulnerability: true);
                if (lenReveal != null) lenReveal.RevealToTeam = (sbyte)enemy.Team;
            }

            int orbIdx = Orb != null ? caster.abilities.IndexOf(Orb) : caster.abilities.IndexOf(this);
            sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, orbIdx, position: LenIntroPos, secondaryId: LenSleepOrb.CueStormIntro);
        }

        internal override void StepAlways(Simulation sim, Unit owner)
        {
            if (Stage == LenSnowstormStage.None) return;
            var hero = sim.GetUnit(HeroId);
            var enemy = sim.GetUnit(EnemyId);
            bool duelistLost = hero == null || (!hero.IsAlive && !hero.RoundRevivePending)
                || enemy == null || (!enemy.IsAlive && !enemy.RoundRevivePending);

            if (Stage == LenSnowstormStage.Intro)
            {
                if (duelistLost)
                {
                    EndStorm(sim, owner, teleportBack: false);
                    return;
                }
                IntroElapsed += Simulation.TickDt * sim.GlobalTimeScale;
                float shatterAt = MathF.Max(0f, IntroDuration - IntroShatterLeadTime);
                if (!IntroShatterEmitted && IntroElapsed >= shatterAt)
                {
                    IntroShatterEmitted = true;
                    int orbIdx = Orb != null ? owner.abilities.IndexOf(Orb) : owner.abilities.IndexOf(this);
                    sim.EmitEvent(owner.Id, SimEventKind.AbilityCue, orbIdx, position: LenIntroPos, secondaryId: LenSleepOrb.CueStormIntroShatter);
                }
                if (IntroElapsed >= IntroDuration)
                    EnterSnowArena(sim, owner, hero, enemy);
                return;
            }

            StormRemaining = MathF.Max(0f, StormRemaining - Simulation.TickDt * sim.GlobalTimeScale);
            if (duelistLost || StormRemaining <= Simulation.Epsilon)
            {
                // Defer arena exit while either living duelist is inside an active combo/cutscene/anchor
                // so the storm neither cuts off G combos nor closes early while the combo still anchors
                // positions in ZoneSnow and snaps the survivor back into the snow arena.
                if (ShouldHoldStormExit(sim, hero, enemy))
                {
                    if (!duelistLost)
                        SyncEnemyDebuff(sim, owner, enemy);
                    return;
                }
                EndStorm(sim, owner, teleportBack: true);
                return;
            }
            SyncEnemyDebuff(sim, owner, enemy);
        }

        static bool ShouldHoldStormExit(Simulation sim, Unit hero, Unit enemy) =>
            IsDuelistHeldInStorm(sim, hero, enemy) || IsDuelistHeldInStorm(sim, enemy, hero);

        static bool IsDuelistHeldInStorm(Simulation sim, Unit unit, Unit other)
        {
            if (unit == null || !unit.IsAlive) return false;
            if (unit.IsComboProtected || unit.IsComboAnchored || unit.IsAnchored)
                return true;
            if (unit.Casting != null && unit.Casting.IsCombo)
                return true;
            if (other != null && other.IsAlive)
            {
                for (int i = 0; i < unit.abilities.Count; i++)
                {
                    var ab = unit.abilities[i];
                    if (ab.IsCombo && ab.BlocksTargetKnockback(unit, other))
                        return true;
                }
            }
            var partner = sim.GetSharedHealthPartner(unit);
            if (partner != null && partner.IsAlive
                && (partner.IsComboProtected || partner.IsComboAnchored || partner.IsAnchored))
                return true;
            return false;
        }

        void EnterSnowArena(Simulation sim, Unit caster, Unit hero, Unit enemy)
        {
            ClearIntroModifiers(sim, caster);
            if (caster != null)
            {
                caster.MasterCastFacingLocked = false;
                if (caster.Casting != null)
                    sim.CancelCast(caster, startCooldown: false);
                if (caster.MasterState == MasterState.Active)
                    MasterCore.ReturnToHolding(sim, caster);
                if (LenDream.Of(caster) is LenDream dream) dream.CooldownRemaining = 0f;
                if (LenSwap.Of(caster) is LenSwap swap) swap.CooldownRemaining = 0f;
            }

            Stage = LenSnowstormStage.Active;
            StormRemaining = StormTotalDuration > 0f ? StormTotalDuration : StormDuration;
            HeroReturnPos = hero.Position;
            EnemyReturnPos = enemy.Position;

            int slot = ArenaSlot >= 0 && ArenaSlot < MapNavGrid.MaxSnowArenaSlots ? ArenaSlot : 0;
            var arenaCenter = GetSnowArenaCenter(sim, slot);
            var duelDir = MasterCore.SafeDirection(HeroReturnPos, EnemyReturnPos, Vector2.UnitX);
            float spacing = MathF.Min(DuelHalfSpacing, MapNavGrid.SnowArenaWalkRadius - 128f);
            var heroDest = FindSnowSpace(sim, hero, arenaCenter - duelDir * spacing, slot);
            var enemyDest = FindSnowSpace(sim, enemy, arenaCenter + duelDir * spacing, slot);

            TransferDuelist(sim, hero, heroDest, duelDir);
            TransferDuelist(sim, enemy, enemyDest, -duelDir);

            sim.RemoveTemporaryPropsInSnowSlot(slot);
            if (Simulation.UsesInteractiveMapProps(hero))
                SpawnSnowArenaProps(sim, arenaCenter, duelDir, slot);

            SyncEnemyDebuff(sim, caster, enemy);

            int orbIdx = Orb != null ? caster.abilities.IndexOf(Orb) : caster.abilities.IndexOf(this);
            // Emit origin vanish snaps on the exact tick duelists leave Fuyuki so bystanders see a crisp instant vanish.
            sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, orbIdx, position: HeroReturnPos, secondaryId: LenSleepOrb.CueStormEnterOrigin);
            sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, orbIdx, position: EnemyReturnPos, secondaryId: LenSleepOrb.CueStormEnterOrigin);
            sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, orbIdx, position: arenaCenter, secondaryId: LenSleepOrb.CueStormEnter);
        }

        internal override void FollowAfterDashes(Simulation sim, Unit owner)
        {
            if (Stage != LenSnowstormStage.Active) return;
            int slot = ArenaSlot >= 0 && ArenaSlot < MapNavGrid.MaxSnowArenaSlots ? ArenaSlot : 0;
            KeepInSnowArena(sim, sim.GetUnit(HeroId), slot);
            KeepInSnowArena(sim, sim.GetUnit(EnemyId), slot);
        }

        internal override void OnRoundReturn(Simulation sim, Unit owner) =>
            EndStorm(sim, owner, teleportBack: false);

        internal override void OnRoundReset(Simulation sim, Unit owner) =>
            EndStorm(sim, owner, teleportBack: false);

        internal override void CancelActive(Simulation sim, Unit owner) =>
            EndStorm(sim, owner, teleportBack: true, forceEndHeldCombos: true);

        internal override void OnOwnerKilled(Simulation sim, Unit owner) =>
            EndStorm(sim, owner, teleportBack: true, forceEndHeldCombos: true);

        void EndStorm(Simulation sim, Unit owner, bool teleportBack, bool forceEndHeldCombos = false)
        {
            var prevStage = Stage;
            int prevSlot = ArenaSlot >= 0 && ArenaSlot < MapNavGrid.MaxSnowArenaSlots ? ArenaSlot : 0;
            var hero = HeroId >= 0 ? sim?.GetUnit(HeroId) : null;
            var enemy = EnemyId >= 0 ? sim?.GetUnit(EnemyId) : null;
            var heroRet = HeroReturnPos;
            var enemyRet = EnemyReturnPos;

            Stage = LenSnowstormStage.None;
            ArenaSlot = -1;
            IntroElapsed = 0f;
            IntroShatterEmitted = false;
            LenIntroPos = default;
            LenIntroFacing = Vector2.UnitX;
            StormRemaining = 0f;
            StormTotalDuration = 0f;
            HeroId = -1;
            EnemyId = -1;
            HeroReturnPos = default;
            EnemyReturnPos = default;

            ClearIntroModifiers(sim, owner);
            if (sim != null && owner != null)
            {
                var units = sim.Units;
                for (int i = 0; i < units.Count; i++)
                {
                    var u = units[i];
                    for (int m = u.modifiers.Count - 1; m >= 0; m--)
                        if (u.modifiers[m] is LenSnowstormDebuffModifier d && d.Caster == owner)
                            u.modifiers.RemoveAt(m);
                }
            }

            if (prevStage == LenSnowstormStage.Intro && owner != null)
            {
                owner.MasterCastFacingLocked = false;
                if (owner.MasterState == MasterState.Active)
                    MasterCore.ReturnToHolding(sim, owner);
            }

            if (prevStage != LenSnowstormStage.Active || sim == null) return;

            sim.RemoveTemporaryPropsInSnowSlot(prevSlot);
            ReturnActiveMasterFromSnow(sim, hero, prevSlot);
            ReturnActiveMasterFromSnow(sim, enemy, prevSlot);

            if (!teleportBack || (sim.Rounds.Enabled && (!sim.Rounds.Active || sim.Rounds.PendingNextRound)))
                return;

            ReturnDuelistFromSnow(sim, hero, enemy, heroRet, forceEndHeldCombos);
            ReturnDuelistFromSnow(sim, enemy, hero, enemyRet, forceEndHeldCombos);

            if (owner != null)
            {
                int orbIdx = Orb != null ? owner.abilities.IndexOf(Orb) : owner.abilities.IndexOf(this);
                if (hero != null && hero.IsAlive)
                    sim.EmitEvent(owner.Id, SimEventKind.AbilityCue, orbIdx, position: hero.Position, secondaryId: LenSleepOrb.CueStormExit);
                if (enemy != null && enemy.IsAlive)
                    sim.EmitEvent(owner.Id, SimEventKind.AbilityCue, orbIdx, position: enemy.Position, secondaryId: LenSleepOrb.CueStormExit);
            }
        }

        static void ReturnDuelistFromSnow(Simulation sim, Unit unit, Unit other, Vector2 returnPos, bool forceEndHeldCombos)
        {
            if (unit == null) return;
            if (unit.IsAlive)
            {
                // Teardown only (Master swap / kill): never called on normal StepAlways exit, which waits for combos to end naturally.
                if (forceEndHeldCombos && IsDuelistHeldInStorm(sim, unit, other))
                    sim.ForceEndHeroCombos(unit);
                TransferDuelist(sim, unit, FindReturnSpace(sim, unit, returnPos), MasterCore.SafeForward(unit));
            }
            else if (unit.RoundRevivePending)
                MasterCore.SnapUnit(sim, unit, FindReturnSpace(sim, unit, returnPos));
        }

        static void ClearIntroModifiers(Simulation sim, Unit owner)
        {
            if (sim == null || owner == null) return;
            var units = sim.Units;
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                for (int m = u.modifiers.Count - 1; m >= 0; m--)
                    if (u.modifiers[m] is LenSnowstormIntroModifier intro && intro.Caster == owner)
                        u.modifiers.RemoveAt(m);
            }
        }

        static void InterruptForStorm(Simulation sim, Unit unit)
        {
            if (unit == null || !unit.IsAlive) return;
            if (unit.Casting != null && !unit.Casting.IsCombo)
                sim.CancelCast(unit, startCooldown: true);
            if (unit.Dash != null)
                sim.EndDash(unit, DashEnd.Interrupted);
            sim.DisplaceUnit(unit);
            for (int i = 0; i < unit.abilities.Count; i++)
                if (!unit.abilities[i].IsCombo)
                    unit.abilities[i].CancelActive(sim, unit);
            unit.Knockback = null;
            unit.MoveTarget = null;
            unit.ClearPendingCast();
            unit.ClearBufferedOrders();
        }

        void SyncEnemyDebuff(Simulation sim, Unit owner, Unit enemy)
        {
            if (sim == null || !sim.IsAuthority || owner == null || enemy == null || !enemy.IsAlive) return;
            float debuffDur = MathF.Max(Simulation.TickDt * 2f, StormRemaining);
            var existing = LenSnowstormDebuffModifier.Of(enemy, owner);
            var mod = existing ?? sim.ApplyModifier<LenSnowstormDebuffModifier>(enemy, owner, debuffDur);
            if (mod != null)
            {
                mod.Remaining = debuffDur;
                mod.TotalDuration = StormTotalDuration > 0f ? StormTotalDuration : StormDuration;
                mod.MoveSlowPercent = MoveSlowPct;
                mod.VisionCap = EnemyVisionCap;
            }
        }

        static void TransferDuelist(Simulation sim, Unit unit, Vector2 destination, Vector2 facing)
        {
            if (unit == null || !unit.IsAlive) return;
            InterruptForStorm(sim, unit);
            MasterCore.SnapUnit(sim, unit, destination);
            Simulation.Face(unit, facing, instant: true);
            if (sim.GetSharedHealthPartner(unit) is Unit partner && partner.IsAlive && !partner.IsHiddenFromMap)
            {
                MasterCore.SnapUnit(sim, partner, destination);
                Simulation.Face(partner, facing, instant: true);
            }
        }

        static void ReturnActiveMasterFromSnow(Simulation sim, Unit hero, int slot)
        {
            if (hero == null) return;
            for (int i = 0; i < sim.Units.Count; i++)
            {
                var u = sim.Units[i];
                if (u.Kind != UnitKind.Master || !sim.AreAllies(u, hero) || u.MasterState != MasterState.Active) continue;
                if (IsInSnowSlot(sim, u.Position, slot))
                {
                    if (u.Casting != null) sim.CancelCast(u, startCooldown: false);
                    MasterCore.ReturnToHolding(sim, u);
                }
            }
        }

        static bool IsInSnowSlot(Simulation sim, Vector2 pos, int slot)
        {
            if (MapNavGrid.SnowArenaSlotOf(pos.X, pos.Y) != slot) return false;
            if (sim.Nav != null && sim.Nav.IsLoaded)
                return sim.Nav.ZoneId(pos.X, pos.Y) == MapNavGrid.ZoneSnow;
            var center = GetSnowArenaCenter(sim, slot);
            return Vector2.DistanceSquared(pos, center)
                <= (MapNavGrid.SnowArenaWalkRadius + 256f) * (MapNavGrid.SnowArenaWalkRadius + 256f);
        }

        static void KeepInSnowArena(Simulation sim, Unit unit, int slot)
        {
            if (sim == null || unit == null || !unit.IsAlive || unit.IsHiddenFromMap) return;
            var center = GetSnowArenaCenter(sim, slot);
            if (sim.Nav != null && sim.Nav.IsLoaded)
            {
                if (MapNavGrid.SnowArenaSlotOf(unit.Position.X, unit.Position.Y) == slot
                    && sim.Nav.ZoneId(unit.Position.X, unit.Position.Y) == MapNavGrid.ZoneSnow)
                    return;
                Vector2 probe = MapNavGrid.SnowArenaSlotOf(unit.Position.X, unit.Position.Y) == slot
                    ? unit.Position
                    : center + MasterCore.SafeDirection(center, unit.Position, Vector2.UnitX) * (MapNavGrid.SnowArenaWalkRadius - 64f);
                var back = sim.Nav.NearestFree(probe, MapNavGrid.ZoneSnow);
                if (MapNavGrid.SnowArenaSlotOf(back.X, back.Y) != slot
                    || sim.Nav.ZoneId(back.X, back.Y) != MapNavGrid.ZoneSnow)
                    back = center;
                if (unit.Dash != null) sim.EndDash(unit, DashEnd.Interrupted);
                unit.Knockback = null;
                MasterCore.SnapUnit(sim, unit, back);
            }
            else
            {
                var delta = unit.Position - center;
                float maxR = MapNavGrid.SnowArenaWalkRadius;
                if (delta.LengthSquared() <= maxR * maxR) return;
                var dir = MasterCore.SafeDirection(center, unit.Position, Vector2.UnitX);
                if (unit.Dash != null) sim.EndDash(unit, DashEnd.Interrupted);
                unit.Knockback = null;
                MasterCore.SnapUnit(sim, unit, center + dir * (maxR - 8f));
            }
        }

        public static Vector2 GetSnowArenaCenter(Simulation sim) => GetSnowArenaCenter(sim, 0);

        public static Vector2 GetSnowArenaCenter(Simulation sim, int slot)
        {
            Vector2 baseCenter = MapNavGrid.SnowArenaCenter;
            if (sim?.Nav != null && sim.Nav.IsLoaded
                && sim.Nav.TryGetZoneWalkBounds(MapNavGrid.ZoneSnow, out var min, out var max))
                baseCenter = (min + max) * 0.5f;
            return slot > 0 && slot < MapNavGrid.MaxSnowArenaSlots
                ? new Vector2(baseCenter.X - slot * MapNavGrid.SnowArenaSlotSpacing, baseCenter.Y)
                : baseCenter;
        }

        static readonly (MapPropKind kind, float fwdOffset, float rightOffset, float yawOffsetDeg)[] SnowArenaPropLayout =
        {
            // 4 tall conductive frosted lamp pillars (W grapple anchors + Hei electrification + Metal Bat prop-slam/batting)
            (MapPropKind.StreetLamp,    0f,  540f,   0f),
            (MapPropKind.StreetLamp,    0f, -540f, 180f),
            (MapPropKind.StreetLamp,  920f,    0f, 180f),
            (MapPropKind.StreetLamp, -920f,    0f,   0f),
            // 4 tall snow-laden winter pines (highest W grapple anchors + heavy Metal Bat batting & prop-slam)
            (MapPropKind.Tree,        680f,  720f,  25f),
            (MapPropKind.Tree,        680f, -720f, 115f),
            (MapPropKind.Tree,       -680f,  720f, 205f),
            (MapPropKind.Tree,       -680f, -720f, 295f),
            // 2 snow-dusted benches (heavy pullable for Hei Q + Metal Bat prop-slam/batting)
            (MapPropKind.Bench,       300f,  360f,  90f),
            (MapPropKind.Bench,      -300f, -360f, 270f),
            // 2 frosted crates (pullable + fast Metal Bat batting)
            (MapPropKind.Crate,      -300f,  360f,  35f),
            (MapPropKind.Crate,       300f, -360f, 215f),
            // 2 frosted hydrants (conductive + pullable + fast Metal Bat batting)
            (MapPropKind.Hydrant,    -760f,  320f,  45f),
            (MapPropKind.Hydrant,     760f, -320f, 225f),
        };

        static void SpawnSnowArenaProps(Simulation sim, Vector2 arenaCenter, Vector2 duelDir, int slot)
        {
            var fwd = duelDir.LengthSquared() > 1e-4f ? Vector2.Normalize(duelDir) : Vector2.UnitX;
            var right = new Vector2(-fwd.Y, fwd.X);
            float baseYaw = MathF.Atan2(fwd.Y, fwd.X);
            const DynamicPropFlags snowFlags = DynamicPropFlags.Upright | DynamicPropFlags.SnowThemed;

            for (int i = 0; i < SnowArenaPropLayout.Length; i++)
            {
                var spec = SnowArenaPropLayout[i];
                var desired = arenaCenter + fwd * spec.fwdOffset + right * spec.rightOffset;
                if (sim.Nav != null && sim.Nav.IsLoaded)
                {
                    if (MapNavGrid.SnowArenaSlotOf(desired.X, desired.Y) != slot
                        || !sim.Nav.IsTraversableInZone(desired.X, desired.Y, MapNavGrid.ZoneSnow))
                    {
                        var nearest = sim.Nav.NearestFree(desired, MapNavGrid.ZoneSnow);
                        if (MapNavGrid.SnowArenaSlotOf(nearest.X, nearest.Y) == slot)
                            desired = nearest;
                    }
                }
                float yaw = baseYaw + spec.yawOffsetDeg * (MathF.PI / 180f);
                sim.SpawnRestingProp(spec.kind, desired, yaw, snowFlags);
            }
        }

        static Vector2 FindSnowSpace(Simulation sim, Unit unit, Vector2 desired, int slot)
        {
            if (sim.Nav != null && sim.Nav.IsLoaded)
            {
                if (MapNavGrid.SnowArenaSlotOf(desired.X, desired.Y) == slot
                    && sim.Nav.IsTraversableInZone(desired.X, desired.Y, MapNavGrid.ZoneSnow))
                    return sim.FindClearSpace(unit, desired);
                var nearest = sim.Nav.NearestFree(desired, MapNavGrid.ZoneSnow);
                if (MapNavGrid.SnowArenaSlotOf(nearest.X, nearest.Y) != slot)
                    nearest = GetSnowArenaCenter(sim, slot);
                return sim.FindClearSpace(unit, nearest);
            }
            return sim.FindClearSpace(unit, desired);
        }

        static Vector2 FindReturnSpace(Simulation sim, Unit unit, Vector2 desired)
        {
            if (sim.Nav != null && sim.Nav.IsLoaded)
            {
                byte returnZone = sim.Rounds.Duel.IsFighting ? MapNavGrid.ZoneDuel : MapNavGrid.ZoneArena;
                if (sim.Nav.IsTraversableInZone(desired.X, desired.Y, returnZone))
                    return sim.FindClearSpace(unit, desired);
                return sim.FindClearSpace(unit, sim.Nav.NearestFree(desired, returnZone));
            }
            return sim.FindClearSpace(unit, desired);
        }

        internal override bool HasSnapshotState => Stage != LenSnowstormStage.None || ArenaSlot >= 0 || IntroElapsed > 0f || IntroShatterEmitted
            || LenIntroPos != default || LenIntroFacing != Vector2.UnitX
            || StormRemaining > 0f || StormTotalDuration > 0f
            || HeroId != -1 || EnemyId != -1 || HeroReturnPos != default || EnemyReturnPos != default;

        internal override void WriteState(BinaryWriter w)
        {
            w.Write((byte)Stage);
            w.Write(ArenaSlot);
            w.Write(IntroElapsed);
            w.Write(IntroShatterEmitted);
            w.Write(LenIntroPos.X);
            w.Write(LenIntroPos.Y);
            w.Write(LenIntroFacing.X);
            w.Write(LenIntroFacing.Y);
            w.Write(StormRemaining);
            w.Write(StormTotalDuration);
            w.Write(HeroId);
            w.Write(EnemyId);
            w.Write(HeroReturnPos.X);
            w.Write(HeroReturnPos.Y);
            w.Write(EnemyReturnPos.X);
            w.Write(EnemyReturnPos.Y);
        }

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            byte stageByte = r.ReadByte();
            ArenaSlot = r.ReadSByte();
            IntroElapsed = r.ReadSingle();
            IntroShatterEmitted = r.ReadBoolean();
            LenIntroPos = new Vector2(r.ReadSingle(), r.ReadSingle());
            LenIntroFacing = new Vector2(r.ReadSingle(), r.ReadSingle());
            StormRemaining = r.ReadSingle();
            StormTotalDuration = r.ReadSingle();
            HeroId = r.ReadInt32();
            EnemyId = r.ReadInt32();
            HeroReturnPos = new Vector2(r.ReadSingle(), r.ReadSingle());
            EnemyReturnPos = new Vector2(r.ReadSingle(), r.ReadSingle());
            bool badSlot = stageByte == (byte)LenSnowstormStage.None
                ? ArenaSlot != -1
                : ArenaSlot < 0 || ArenaSlot >= MapNavGrid.MaxSnowArenaSlots;
            if (stageByte > (byte)LenSnowstormStage.Active
                || badSlot
                || !(IntroElapsed >= 0f && IntroElapsed <= 15f) || float.IsNaN(IntroElapsed)
                || !Simulation.IsFinite(LenIntroPos) || !Simulation.IsFinite(LenIntroFacing)
                || !(StormRemaining >= 0f && StormRemaining <= 60f) || float.IsNaN(StormRemaining)
                || !(StormTotalDuration >= 0f && StormTotalDuration <= 60f) || float.IsNaN(StormTotalDuration)
                || (HeroId != -1 && sim.GetUnit(HeroId) == null)
                || (EnemyId != -1 && sim.GetUnit(EnemyId) == null)
                || !Simulation.IsFinite(HeroReturnPos) || !Simulation.IsFinite(EnemyReturnPos))
                throw new InvalidDataException("Bad Len snowstorm state.");
            Stage = (LenSnowstormStage)stageByte;
        }

        internal override void ResetSnapshotState()
        {
            Stage = LenSnowstormStage.None;
            ArenaSlot = -1;
            IntroElapsed = 0f;
            IntroShatterEmitted = false;
            LenIntroPos = default;
            LenIntroFacing = Vector2.UnitX;
            StormRemaining = 0f;
            StormTotalDuration = 0f;
            HeroId = -1;
            EnemyId = -1;
            HeroReturnPos = default;
            EnemyReturnPos = default;
        }
    }
}
