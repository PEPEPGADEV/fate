using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    /// <summary>
    /// Fate route F: Caliburn — Shirou manifests in front of his hero, projects Caliburn, and unleashes a wide golden
    /// cleave wave forward dealing heavy magical damage, stun, and knockback. At Stage 5 + Master Upgrade, Avalon's
    /// light also heals his hero (and nearby allied heroes in the wave).
    /// </summary>
    public sealed class ShiroCaliburn : MasterCastAbility, IRightClickToggleAbility
    {
        public const string Name = "player_support_shiro_caliburn";
        public const int CueStrike = 1, CueHit = 2, CueAvalonHeal = 3;

        public float LingerDuration { get; set; } = 0.44f;
        public float Range { get; set; } = 850f;
        public float WaveLength { get; set; } = 650f;
        public float WaveHalfWidth { get; set; } = 95f;
        public float WaveSpeed { get; set; } = 2300f;
        public float IntMultiplier { get; set; } = 3.2f;
        public float BaseDamage { get; set; } = 80f;
        public float Stage7IntMultiplier { get; set; } = 4.0f;
        public float Stage7BaseDamage { get; set; } = 140f;
        public float StunDuration { get; set; } = 0.60f;
        public float KnockbackDistance { get; set; } = 260f;
        public float KnockbackDuration { get; set; } = 0.25f;
        public float AvalonHealPercent { get; set; } = 12f;

        public Vector2 AimPoint { get; private set; }
        public Vector2 AimDirection { get; private set; } = Vector2.UnitX;
        public bool WaveActive { get; private set; }
        public Vector2 WaveOrigin { get; private set; }
        public Vector2 WaveDirection { get; private set; } = Vector2.UnitX;
        public float WaveProgress { get; private set; }
        readonly List<int> waveHitIds = new List<int>(8);

        public override bool RequiresHeroUnstunned => true;
        public override bool AimOnHudClick => true;
        public override bool CenterRangeOnOwnerHero => true;
        public override bool AllowsPointTarget(Unit caster) => true;
        public override int BaseCombatLevel => 2;
        public override int EffectiveCombatLevel(Unit caster) => ShiroEvolution.HasStage(caster, 7) ? 3 : 2;
        public override DamageKind DamageKind => DamageKind.Magical;
        public override float RangeHint => WaveLength;
        public override Ability AltSlotAbility(Simulation sim, Unit caster) => (CastFrom as ShiroSwordBarrage)?.Avalon;

        public bool CanRightClickToggle(Unit caster) =>
            CastFrom is ShiroSwordBarrage b && b.CanRightClickToggle(caster);

        public bool ToggleRightClickMode(Simulation sim, Unit caster) =>
            CastFrom is ShiroSwordBarrage b && b.ToggleRightClickMode(sim, caster);

        public static ShiroCaliburn FromData()
        {
            float Val(string key, float fallback) =>
                HeroData.HasAbility(Name)
                    ? Kv1.Float(Kv1.Block(HeroData.Ability(Name), "AbilityValues"), key, fallback)
                    : fallback;

            return new ShiroCaliburn
            {
                CastTime = Val("custom_cast_time", 0.44f),
                LingerDuration = Val("linger_duration", 0.44f),
                Cooldown = Val("custom_cooldown", 25f),
                Range = Val("range", 850f),
                WaveLength = Val("wave_length", 650f),
                WaveHalfWidth = Val("wave_half_width", 95f),
                WaveSpeed = Val("wave_speed", 2300f),
                IntMultiplier = Val("int_multiplier", 3.2f),
                BaseDamage = Val("base_damage", 80f),
                Stage7IntMultiplier = Val("stage7_int_multiplier", 4.0f),
                Stage7BaseDamage = Val("stage7_base_damage", 140f),
                StunDuration = Val("stun_duration", 0.60f),
                KnockbackDistance = Val("knockback_distance", 260f),
                KnockbackDuration = Val("knockback_duration", 0.25f),
                AvalonHealPercent = Val("avalon_heal_pct", 12f),
            };
        }

        public static ShiroCaliburn Of(Unit master)
        {
            if (master != null)
                for (int i = 0; i < master.Abilities.Count; i++)
                    if (master.Abilities[i] is ShiroCaliburn c) return c;
            return null;
        }

        protected internal override void OnCastStart(Simulation sim, Unit caster)
        {
            base.OnCastStart(sim, caster);
            (CastFrom as ShiroSwordBarrage)?.SyncSharedCooldown(CooldownRemaining);
            var hero = sim.GetMasterTargetHero(caster);
            if (hero == null || !hero.IsAlive) return;

            AimPoint = caster.CastTarget.Point;
            AimDirection = MasterCore.SafeDirection(hero.Position, AimPoint, MasterCore.SafeForward(hero));
            Vector2 desired = hero.Position + AimDirection * 70f;
            Vector2 spawnPos = sim.Nav != null && !sim.Nav.IsWalkablePoint(desired.X, desired.Y) ? hero.Position : desired;
            MasterCore.Manifest(sim, caster, CastTime + LingerDuration, spawnPos);
            Simulation.Face(caster, AimDirection, instant: true);
            caster.MasterCastFacingLocked = true;
        }

        protected internal override void OnCastInterrupted(Simulation sim, Unit caster)
        {
            caster.MasterCastFacingLocked = false;
            (CastFrom as ShiroSwordBarrage)?.SyncSharedCooldown(CooldownRemaining);
            base.OnCastInterrupted(sim, caster);
        }

        internal override void CancelActive(Simulation sim, Unit caster)
        {
            WaveActive = false;
            WaveProgress = 0f;
            waveHitIds.Clear();
            if (caster != null) caster.MasterCastFacingLocked = false;
        }

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            StartMasterCooldown(sim, caster, CastTime);
            (CastFrom as ShiroSwordBarrage)?.SyncSharedCooldown(CooldownRemaining);
            caster.MasterCastFacingLocked = false;

            var hero = sim.GetMasterTargetHero(caster);
            if (hero == null || !hero.IsAlive) return;

            var dir = AimDirection.LengthSquared() > 1e-4f ? Vector2.Normalize(AimDirection) : MasterCore.SafeForward(caster);
            var origin = caster.Position + dir * 60f;
            var right = new Vector2(-dir.Y, dir.X);
            int abIndex = caster.abilities.IndexOf(this);

            sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, abIndex, position: origin, secondaryId: CueStrike);

            WaveActive = true;
            WaveOrigin = origin;
            WaveDirection = dir;
            WaveProgress = MathF.Min(WaveLength, 100f);
            waveHitIds.Clear();
            SweepWaveFront(sim, caster, hero, abIndex, WaveProgress);

            if (sim.IsAuthority)
            {
                // Stage 5 + Master Upgrade: Avalon blessing heals owner hero and nearby allied heroes.
                if (caster.MasterUpgraded && ShiroEvolution.HasStage(caster, 5) && AvalonHealPercent > 0f)
                {
                    float frac = AvalonHealPercent / 100f;
                    for (int i = 0; i < sim.Units.Count; i++)
                    {
                        var ally = sim.Units[i];
                        if (ally.Kind != UnitKind.Hero || ally.Team != hero.Team || !ally.IsAlive || ally.HealingDisabled) continue;
                        bool inRange = ally == hero || Vector2.Distance(origin, ally.Position) <= 360f;
                        if (!inRange)
                        {
                            var d = ally.Position - origin;
                            float p = Vector2.Dot(d, dir);
                            inRange = p >= -40f && p <= WaveLength && MathF.Abs(Vector2.Dot(d, right)) <= WaveHalfWidth + 60f;
                        }
                        if (!inRange) continue;
                        sim.Heal(ally, ally.MaxHealth * frac);
                        sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, abIndex, position: ally.Position, secondaryId: CueAvalonHeal);
                    }
                }
            }
        }

        internal override void StepAbility(Simulation sim, Unit caster, float masterDt, float heroDt)
        {
            if (!WaveActive || caster == null || !caster.IsAlive) return;
            var hero = sim.GetMasterTargetHero(caster);
            if (hero == null || !hero.IsAlive)
            {
                WaveActive = false;
                waveHitIds.Clear();
                return;
            }
            float speed = MathF.Max(200f, WaveSpeed);
            WaveProgress = MathF.Min(WaveLength, WaveProgress + speed * masterDt);
            SweepWaveFront(sim, caster, hero, caster.abilities.IndexOf(this), WaveProgress);
            if (WaveProgress >= WaveLength - 0.5f)
            {
                WaveActive = false;
                waveHitIds.Clear();
            }
        }

        void SweepWaveFront(Simulation sim, Unit caster, Unit hero, int abIndex, float maxDist)
        {
            if (!sim.IsAuthority) return;
            const float TargetRadius = 36f;
            var dir = WaveDirection;
            var right = new Vector2(-dir.Y, dir.X);
            int level = EffectiveCombatLevel(caster);
            bool stage7 = ShiroEvolution.HasStage(caster, 7);
            float rawDamage = hero.Intelligence * (stage7 ? Stage7IntMultiplier : IntMultiplier) + (stage7 ? Stage7BaseDamage : BaseDamage);

            for (int i = 0; i < sim.Units.Count; i++)
            {
                var enemy = sim.Units[i];
                if (enemy.Team == hero.Team || !sim.CanHitEnemy(hero, enemy, isDirect: false)) continue;
                if (waveHitIds.Contains(enemy.Id)) continue;
                var delta = enemy.Position - WaveOrigin;
                float proj = Vector2.Dot(delta, dir);
                if (proj < -60f || proj > maxDist + TargetRadius) continue;
                float lat = MathF.Abs(Vector2.Dot(delta, right));
                if (lat > WaveHalfWidth + TargetRadius) continue;

                waveHitIds.Add(enemy.Id);
                if (sim.ResolveDefense(enemy, level, dir, WaveOrigin, canParry: false, out _) == DefenseResult.Blocked)
                    continue;

                var prevSource = sim.activeDamageSource;
                sim.activeDamageSource = DamageSourceKind.Master;
                try { sim.ApplyMagicalDamage(hero, enemy, rawDamage, isDirect: false); }
                finally { sim.activeDamageSource = prevSource; }

                if (enemy.IsAlive && enemy.IsTargetable)
                {
                    if (StunDuration > 0f)
                        sim.ApplyModifier<StunModifier>(enemy, hero, StunDuration, isDirect: false);
                    if (KnockbackDistance > 0f && KnockbackDuration > 0f)
                        sim.ApplyKnockback(enemy, hero, dir, KnockbackDistance, KnockbackDuration, isDirect: false);
                }
                sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, abIndex, position: enemy.Position, secondaryId: CueHit);
            }
        }

        internal override bool HasSnapshotState => AimPoint != default || AimDirection != Vector2.UnitX || WaveActive;

        internal override void WriteState(BinaryWriter w)
        {
            w.Write(AimPoint.X); w.Write(AimPoint.Y);
            w.Write(AimDirection.X); w.Write(AimDirection.Y);
            w.Write(WaveActive);
            if (WaveActive)
            {
                w.Write(WaveOrigin.X); w.Write(WaveOrigin.Y);
                w.Write(WaveDirection.X); w.Write(WaveDirection.Y);
                w.Write(WaveProgress);
                byte count = (byte)Math.Min(waveHitIds.Count, 16);
                w.Write(count);
                for (int i = 0; i < count; i++) w.Write(waveHitIds[i]);
            }
        }

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            var pt = new Vector2(r.ReadSingle(), r.ReadSingle());
            var dir = new Vector2(r.ReadSingle(), r.ReadSingle());
            bool active = r.ReadBoolean();
            if (!Simulation.IsFinite(pt) || !Simulation.IsFinite(dir) || dir.LengthSquared() < 1e-6f)
                throw new InvalidDataException("Bad ShiroCaliburn state.");
            AimPoint = pt;
            AimDirection = Vector2.Normalize(dir);
            WaveActive = active;
            waveHitIds.Clear();
            if (active)
            {
                var orig = new Vector2(r.ReadSingle(), r.ReadSingle());
                var wdir = new Vector2(r.ReadSingle(), r.ReadSingle());
                float prog = r.ReadSingle();
                byte count = r.ReadByte();
                if (!Simulation.IsFinite(orig) || !Simulation.IsFinite(wdir) || wdir.LengthSquared() < 1e-6f
                    || !float.IsFinite(prog) || prog < 0f || prog > 2000f || count > 16)
                    throw new InvalidDataException("Bad ShiroCaliburn wave state.");
                WaveOrigin = orig;
                WaveDirection = Vector2.Normalize(wdir);
                WaveProgress = prog;
                for (int i = 0; i < count; i++) waveHitIds.Add(r.ReadInt32());
            }
            else
            {
                WaveOrigin = default;
                WaveDirection = Vector2.UnitX;
                WaveProgress = 0f;
            }
        }

        internal override void ResetSnapshotState()
        {
            AimPoint = default;
            AimDirection = Vector2.UnitX;
            WaveActive = false;
            WaveOrigin = default;
            WaveDirection = Vector2.UnitX;
            WaveProgress = 0f;
            waveHitIds.Clear();
        }
    }

    /// <summary>
    /// Heaven's Feel route F (mode 1): Nine Lives Blade Works — Shirou projects Berserker's axe-sword, dashes rapidly
    /// to the targeted enemy hero, and unleashes 8 rapid slashes followed by a heavy 9th cleave. Right-clicking F
    /// toggles between Nine Lives and Azoth (sharing cooldown).
    /// </summary>
    public sealed class ShiroNineLives : MasterCastAbility, IRightClickToggleAbility
    {
        public const string Name = "player_support_shiro_nine_lives";
        public const int CueDashStart = 1, CueSlash = 2, CueFinisher = 3;

        public enum StrikePhase : byte { Idle = 0, Dashing = 1, Flurry = 2, FinisherWait = 3 }

        public const float SlashImpactFraction = 0.58f;

        public float LingerDuration { get; set; } = 0.55f;
        public float Range { get; set; } = 750f;
        public float DashSpeed { get; set; } = 2100f;
        public float DashMaxDuration { get; set; } = 0.45f;
        public float DashStopDistance { get; set; } = 145f;
        public int SlashCount { get; set; } = 8;
        public float SlashInterval { get; set; } = 0.12f;
        public float FinisherDelay { get; set; } = 0.28f;
        public float MaxReach { get; set; } = 340f;
        public float FlurryIntMultiplier { get; set; } = 2.8f;
        public float FlurryBaseDamage { get; set; } = 60f;
        public float FinisherIntMultiplier { get; set; } = 1.6f;
        public float FinisherBaseDamage { get; set; } = 90f;
        public float Stage7DamageMult { get; set; } = 1.25f;
        public float SlashMicroStun { get; set; } = 0.15f;
        public float FinisherStun { get; set; } = 0.55f;
        public float FinisherKnockbackDistance { get; set; } = 300f;
        public float FinisherKnockbackDuration { get; set; } = 0.28f;

        public StrikePhase Phase { get; private set; }
        public int TargetUnitId { get; private set; } = -1;
        public float PhaseTimer { get; private set; }
        public byte SlashesDone { get; private set; }
        public bool SlashHitDone { get; private set; }
        public float DashStartDistance { get; private set; }

        public bool IsActiveSequence => Phase != StrikePhase.Idle;

        public override bool RequiresHeroUnstunned => true;
        public override bool AimOnHudClick => true;
        public override bool CenterRangeOnOwnerHero => true;
        public override bool RequiresUnitTarget => true;
        public override bool AllowsPointTarget(Unit caster) => false;
        public override int BaseCombatLevel => 2;
        public override int EffectiveCombatLevel(Unit caster) => ShiroEvolution.HasStage(caster, 7) ? 3 : 2;
        public override DamageKind DamageKind => DamageKind.Pure;
        public override float RangeHint => Range;
        public override Ability AltSlotAbility(Simulation sim, Unit caster) => (CastFrom as ShiroSwordBarrage)?.Azoth;

        public bool CanRightClickToggle(Unit caster) =>
            CastFrom is ShiroSwordBarrage b && b.CanRightClickToggle(caster);

        public bool ToggleRightClickMode(Simulation sim, Unit caster) =>
            CastFrom is ShiroSwordBarrage b && b.ToggleRightClickMode(sim, caster);

        public static ShiroNineLives FromData()
        {
            float Val(string key, float fallback) =>
                HeroData.HasAbility(Name)
                    ? Kv1.Float(Kv1.Block(HeroData.Ability(Name), "AbilityValues"), key, fallback)
                    : fallback;

            return new ShiroNineLives
            {
                CastTime = Val("custom_cast_time", 0.42f),
                LingerDuration = Val("linger_duration", 0.55f),
                Cooldown = Val("custom_cooldown", 25f),
                Range = Val("range", 750f),
                DashSpeed = Val("dash_speed", 2100f),
                DashMaxDuration = Val("dash_max_duration", 0.45f),
                DashStopDistance = Val("dash_stop_distance", 145f),
                SlashCount = Math.Clamp((int)Val("slash_count", 8f), 1, 12),
                SlashInterval = Val("slash_interval", 0.12f),
                FinisherDelay = Val("finisher_delay", 0.28f),
                MaxReach = Val("max_reach", 340f),
                FlurryIntMultiplier = Val("flurry_int_multiplier", 2.8f),
                FlurryBaseDamage = Val("flurry_base_damage", 60f),
                FinisherIntMultiplier = Val("finisher_int_multiplier", 1.6f),
                FinisherBaseDamage = Val("finisher_base_damage", 90f),
                Stage7DamageMult = Val("stage7_damage_mult", 1.25f),
                SlashMicroStun = Val("slash_microstun", 0.15f),
                FinisherStun = Val("finisher_stun", 0.55f),
                FinisherKnockbackDistance = Val("finisher_knockback_distance", 300f),
                FinisherKnockbackDuration = Val("finisher_knockback_duration", 0.28f),
            };
        }

        public static ShiroNineLives Of(Unit master)
        {
            if (master != null)
                for (int i = 0; i < master.Abilities.Count; i++)
                    if (master.Abilities[i] is ShiroNineLives nl) return nl;
            return null;
        }

        protected internal override bool CanTarget(Simulation sim, Unit caster, CastTarget target)
        {
            var hero = sim?.GetMasterTargetHero(caster);
            var enemy = target.Unit;
            return hero != null && hero.IsAlive
                && enemy != null && enemy.IsAlive && enemy.Team != hero.Team
                && sim.CanHitEnemy(hero, enemy, isDirect: true)
                && sim.IsVisibleTo(enemy, hero)
                && Vector2.Distance(hero.Position, sim.SeenPosition(caster, enemy)) <= Range;
        }

        protected internal override bool CanCompleteCast(Simulation sim, Unit caster, CastTarget target)
        {
            var hero = sim?.GetMasterTargetHero(caster);
            var enemy = sim?.GetUnit(TargetUnitId) ?? target.Unit;
            return hero != null && hero.IsAlive
                && enemy != null && enemy.IsAlive && enemy.Team != hero.Team
                && sim.CanHitEnemy(hero, enemy, isDirect: true)
                && sim.IsVisibleTo(enemy, hero);
        }

        protected internal override void OnCastStart(Simulation sim, Unit caster)
        {
            base.OnCastStart(sim, caster);
            (CastFrom as ShiroSwordBarrage)?.SyncSharedCooldown(CooldownRemaining);
            var hero = sim.GetMasterTargetHero(caster);
            var enemy = caster.CastTarget.Unit;
            if (hero == null || !hero.IsAlive) return;

            TargetUnitId = enemy?.Id ?? -1;
            Phase = StrikePhase.Idle;
            PhaseTimer = 0f;
            SlashesDone = 0;
            SlashHitDone = false;
            DashStartDistance = 0f;

            var dir = enemy != null
                ? MasterCore.SafeDirection(hero.Position, enemy.Position, MasterCore.SafeForward(hero))
                : MasterCore.SafeForward(hero);
            var spawnPos = hero.Position - dir * 130f;
            if (sim.Nav != null && !sim.Nav.IsWalkablePoint(spawnPos.X, spawnPos.Y)) spawnPos = hero.Position;
            float totalDur = CastTime + DashMaxDuration + SlashCount * SlashInterval + FinisherDelay + LingerDuration;
            MasterCore.Manifest(sim, caster, totalDur, spawnPos);
            Simulation.Face(caster, dir, instant: true);
            caster.MasterCastFacingLocked = true;
        }

        protected internal override void OnCastInterrupted(Simulation sim, Unit caster)
        {
            ClearSequence(caster);
            (CastFrom as ShiroSwordBarrage)?.SyncSharedCooldown(CooldownRemaining);
            base.OnCastInterrupted(sim, caster);
        }

        internal override void CancelActive(Simulation sim, Unit caster) => ClearSequence(caster);

        void ClearSequence(Unit caster)
        {
            Phase = StrikePhase.Idle;
            TargetUnitId = -1;
            PhaseTimer = 0f;
            SlashesDone = 0;
            SlashHitDone = false;
            DashStartDistance = 0f;
            if (caster != null) caster.MasterCastFacingLocked = false;
        }

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            StartMasterCooldown(sim, caster, CastTime);
            (CastFrom as ShiroSwordBarrage)?.SyncSharedCooldown(CooldownRemaining);

            var hero = sim.GetMasterTargetHero(caster);
            var enemy = sim.GetUnit(TargetUnitId) ?? target.Unit;
            if (hero == null || !hero.IsAlive || enemy == null || !enemy.IsAlive || !sim.CanHitEnemy(hero, enemy, isDirect: true))
            {
                ClearSequence(caster);
                MasterCore.ReturnWhenFree(caster);
                return;
            }

            TargetUnitId = enemy.Id;
            Phase = StrikePhase.Dashing;
            PhaseTimer = DashMaxDuration;
            SlashesDone = 0;
            SlashHitDone = false;
            DashStartDistance = MathF.Max(1f, Vector2.Distance(caster.Position, enemy.Position) - DashStopDistance);
            var dir = MasterCore.SafeDirection(caster.Position, enemy.Position, MasterCore.SafeForward(caster));
            Simulation.Face(caster, dir, instant: true);
            sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, caster.abilities.IndexOf(this), position: caster.Position, secondaryId: CueDashStart);
        }

        internal override void StepAbility(Simulation sim, Unit caster, float masterDt, float heroDt)
        {
            if (Phase == StrikePhase.Idle || caster == null || !caster.IsAlive) return;
            var hero = sim.GetMasterTargetHero(caster);
            var enemy = sim.GetUnit(TargetUnitId);
            if (hero == null || !hero.IsAlive || enemy == null || !enemy.IsAlive)
            {
                EndSequence(sim, caster);
                return;
            }

            var toEnemy = enemy.Position - caster.Position;
            float dist = toEnemy.Length();
            var dir = dist > 1e-3f ? toEnemy / dist : MasterCore.SafeForward(caster);
            Simulation.Face(caster, dir, instant: true);

            if (Phase == StrikePhase.Dashing)
            {
                if (dist > Range + 400f)
                {
                    EndSequence(sim, caster);
                    return;
                }
                float step = DashSpeed * masterDt;
                float needed = MathF.Max(0f, dist - DashStopDistance);
                Vector2 next = caster.Position + dir * MathF.Min(step, needed);
                caster.Position = sim.Nav != null && !sim.Nav.IsWalkablePoint(next.X, next.Y) ? caster.Position : next;
                dist = Vector2.Distance(caster.Position, enemy.Position);
                PhaseTimer -= masterDt;
                if (dist <= DashStopDistance + 12f)
                {
                    Phase = StrikePhase.Flurry;
                    PhaseTimer = SlashInterval;
                    SlashHitDone = false;
                }
                else if (PhaseTimer <= 0f)
                {
                    if (dist <= MaxReach)
                    {
                        Phase = StrikePhase.Flurry;
                        PhaseTimer = SlashInterval;
                        SlashHitDone = false;
                    }
                    else
                    {
                        EndSequence(sim, caster);
                    }
                }
                return;
            }

            if (Phase == StrikePhase.Flurry)
            {
                // Keep Shirou close while target is within melee follow-up reach, never chasing across the map.
                if (dist > DashStopDistance && dist <= MaxReach)
                {
                    float follow = MathF.Min(dist - DashStopDistance, DashSpeed * 0.55f * masterDt);
                    Vector2 next = caster.Position + dir * follow;
                    if (sim.Nav == null || sim.Nav.IsWalkablePoint(next.X, next.Y)) caster.Position = next;
                    dist = Vector2.Distance(caster.Position, enemy.Position);
                }

                PhaseTimer -= masterDt;
                float hitThreshold = SlashInterval * (1f - SlashImpactFraction);
                if (!SlashHitDone && PhaseTimer <= hitThreshold)
                {
                    SlashHitDone = true;
                    if (dist <= MaxReach && sim.CanHitEnemy(hero, enemy, isDirect: true))
                    {
                        int level = EffectiveCombatLevel(caster);
                        if (sim.IsAuthority && sim.ResolveDefense(enemy, level, dir, caster.Position, canParry: false, out _) != DefenseResult.Blocked)
                        {
                            float mult = ShiroEvolution.HasStage(caster, 7) ? Stage7DamageMult : 1f;
                            float dmg = ((hero.Intelligence * FlurryIntMultiplier + FlurryBaseDamage) * mult) / Math.Max(1, SlashCount);
                            var prevSource = sim.activeDamageSource;
                            sim.activeDamageSource = DamageSourceKind.Master;
                            try { sim.ApplyDamage(hero, enemy, dmg, isDirect: true); }
                            finally { sim.activeDamageSource = prevSource; }
                            if (enemy.IsAlive && enemy.IsTargetable && SlashMicroStun > 0f)
                                sim.ApplyModifier<StunModifier>(enemy, hero, SlashMicroStun, isDirect: true);
                        }
                        sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, caster.abilities.IndexOf(this), position: enemy.Position, secondaryId: CueSlash);
                    }
                }

                if (PhaseTimer > 0f) return;

                SlashesDone++;
                SlashHitDone = false;
                if (SlashesDone >= SlashCount)
                {
                    Phase = StrikePhase.FinisherWait;
                    PhaseTimer = FinisherDelay;
                }
                else
                {
                    PhaseTimer = SlashInterval;
                }
                return;
            }

            if (Phase == StrikePhase.FinisherWait)
            {
                if (dist > DashStopDistance && dist <= MaxReach)
                {
                    float follow = MathF.Min(dist - DashStopDistance, DashSpeed * 0.55f * masterDt);
                    Vector2 next = caster.Position + dir * follow;
                    if (sim.Nav == null || sim.Nav.IsWalkablePoint(next.X, next.Y)) caster.Position = next;
                    dist = Vector2.Distance(caster.Position, enemy.Position);
                }

                PhaseTimer -= masterDt;
                if (PhaseTimer > 0f) return;

                if (dist <= MaxReach && sim.CanHitEnemy(hero, enemy, isDirect: true))
                {
                    int level = EffectiveCombatLevel(caster);
                    if (sim.IsAuthority && sim.ResolveDefense(enemy, level, dir, caster.Position, canParry: false, out _) != DefenseResult.Blocked)
                    {
                        float mult = ShiroEvolution.HasStage(caster, 7) ? Stage7DamageMult : 1f;
                        float dmg = (hero.Intelligence * FinisherIntMultiplier + FinisherBaseDamage) * mult;
                        var prevSource = sim.activeDamageSource;
                        sim.activeDamageSource = DamageSourceKind.Master;
                        try { sim.ApplyDamage(hero, enemy, dmg, isDirect: true); }
                        finally { sim.activeDamageSource = prevSource; }
                        if (enemy.IsAlive && enemy.IsTargetable)
                        {
                            if (FinisherStun > 0f)
                                sim.ApplyModifier<StunModifier>(enemy, hero, FinisherStun, isDirect: true);
                            if (FinisherKnockbackDistance > 0f && FinisherKnockbackDuration > 0f)
                                sim.ApplyKnockback(enemy, hero, dir, FinisherKnockbackDistance, FinisherKnockbackDuration, isDirect: true);
                        }
                    }
                    sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, caster.abilities.IndexOf(this), position: enemy.Position, secondaryId: CueFinisher);
                }

                EndSequence(sim, caster);
            }
        }

        void EndSequence(Simulation sim, Unit caster)
        {
            ClearSequence(caster);
            if (caster != null && sim != null)
                MasterCore.Manifest(sim, caster, LingerDuration, caster.Position);
        }

        internal override bool HasSnapshotState =>
            Phase != StrikePhase.Idle || TargetUnitId != -1 || PhaseTimer != 0f || SlashesDone != 0 || SlashHitDone || DashStartDistance != 0f;

        internal override void WriteState(BinaryWriter w)
        {
            w.Write((byte)Phase);
            w.Write(TargetUnitId);
            w.Write(PhaseTimer);
            w.Write(SlashesDone);
            w.Write(SlashHitDone);
            w.Write(DashStartDistance);
        }

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            byte phase = r.ReadByte();
            int tid = r.ReadInt32();
            float timer = r.ReadSingle();
            byte done = r.ReadByte();
            bool hitDone = r.ReadBoolean();
            float startDist = r.ReadSingle();
            if (phase > (byte)StrikePhase.FinisherWait || (tid != -1 && sim.GetUnit(tid) == null)
                || !float.IsFinite(timer) || timer < -1f || timer > 10f || done > 16
                || !float.IsFinite(startDist) || startDist < 0f || startDist > 5000f)
                throw new InvalidDataException("Bad ShiroNineLives state.");
            Phase = (StrikePhase)phase;
            TargetUnitId = tid;
            PhaseTimer = timer;
            SlashesDone = done;
            SlashHitDone = hitDone;
            DashStartDistance = startDist;
        }

        internal override void ResetSnapshotState()
        {
            Phase = StrikePhase.Idle;
            TargetUnitId = -1;
            PhaseTimer = 0f;
            SlashesDone = 0;
            SlashHitDone = false;
            DashStartDistance = 0f;
        }
    }

    /// <summary>
    /// Heaven's Feel route F (mode 2): Azoth Dagger — Shirou manifests beside the targeted enemy hero and delivers a
    /// pinpoint strike that applies a Strong Dispel (stripping enemy buffs), deals magical damage, and briefly stuns.
    /// At Stage 5 + Master Upgrade, stripping at least one buff refunds part of F's cooldown.
    /// </summary>
    public sealed class ShiroAzoth : MasterCastAbility, IRightClickToggleAbility
    {
        public const string Name = "player_support_shiro_azoth";
        public const int CueHit = 1, CueDispelHit = 2;

        public float LingerDuration { get; set; } = 0.58f;
        public float Range { get; set; } = 850f;
        public float MaxStrikeReach { get; set; } = 360f;
        public float IntMultiplier { get; set; } = 2.4f;
        public float BaseDamage { get; set; } = 75f;
        public float Stage7IntMultiplier { get; set; } = 3.2f;
        public float Stage7BaseDamage { get; set; } = 120f;
        public float StunDuration { get; set; } = 0.45f;
        public float DispelCooldownRefundPercent { get; set; } = 35f;

        public int TargetUnitId { get; private set; } = -1;

        public override bool RequiresHeroUnstunned => true;
        public override bool AimOnHudClick => true;
        public override bool CenterRangeOnOwnerHero => true;
        public override bool RequiresUnitTarget => true;
        public override bool AllowsPointTarget(Unit caster) => false;
        public override int BaseCombatLevel => 2;
        public override int EffectiveCombatLevel(Unit caster) => ShiroEvolution.HasStage(caster, 7) ? 3 : 2;
        public override DamageKind DamageKind => DamageKind.Magical;
        public override float RangeHint => Range;
        public override Ability AltSlotAbility(Simulation sim, Unit caster) => (CastFrom as ShiroSwordBarrage)?.NineLives;
        public override bool IsToggleOn(Unit caster) => true;

        public bool CanRightClickToggle(Unit caster) =>
            CastFrom is ShiroSwordBarrage b && b.CanRightClickToggle(caster);

        public bool ToggleRightClickMode(Simulation sim, Unit caster) =>
            CastFrom is ShiroSwordBarrage b && b.ToggleRightClickMode(sim, caster);

        public static ShiroAzoth FromData()
        {
            float Val(string key, float fallback) =>
                HeroData.HasAbility(Name)
                    ? Kv1.Float(Kv1.Block(HeroData.Ability(Name), "AbilityValues"), key, fallback)
                    : fallback;

            return new ShiroAzoth
            {
                CastTime = Val("custom_cast_time", 0.38f),
                LingerDuration = Val("linger_duration", 0.58f),
                Cooldown = Val("custom_cooldown", 25f),
                Range = Val("range", 850f),
                MaxStrikeReach = Val("max_strike_reach", 360f),
                IntMultiplier = Val("int_multiplier", 2.4f),
                BaseDamage = Val("base_damage", 75f),
                Stage7IntMultiplier = Val("stage7_int_multiplier", 3.2f),
                Stage7BaseDamage = Val("stage7_base_damage", 120f),
                StunDuration = Val("stun_duration", 0.45f),
                DispelCooldownRefundPercent = Val("dispel_cd_refund_pct", 35f),
            };
        }

        public static ShiroAzoth Of(Unit master)
        {
            if (master != null)
                for (int i = 0; i < master.Abilities.Count; i++)
                    if (master.Abilities[i] is ShiroAzoth az) return az;
            return null;
        }

        protected internal override bool CanTarget(Simulation sim, Unit caster, CastTarget target)
        {
            var hero = sim?.GetMasterTargetHero(caster);
            var enemy = target.Unit;
            return hero != null && hero.IsAlive
                && enemy != null && enemy.IsAlive && enemy.Team != hero.Team
                && sim.CanHitEnemy(hero, enemy, isDirect: true)
                && sim.IsVisibleTo(enemy, hero)
                && Vector2.Distance(hero.Position, sim.SeenPosition(caster, enemy)) <= Range;
        }

        protected internal override bool CanCompleteCast(Simulation sim, Unit caster, CastTarget target)
        {
            var hero = sim?.GetMasterTargetHero(caster);
            var enemy = sim?.GetUnit(TargetUnitId) ?? target.Unit;
            return hero != null && hero.IsAlive
                && enemy != null && enemy.IsAlive && enemy.Team != hero.Team
                && sim.CanHitEnemy(hero, enemy, isDirect: true)
                && sim.IsVisibleTo(enemy, hero);
        }

        protected internal override void OnCastStart(Simulation sim, Unit caster)
        {
            base.OnCastStart(sim, caster);
            (CastFrom as ShiroSwordBarrage)?.SyncSharedCooldown(CooldownRemaining);
            var hero = sim.GetMasterTargetHero(caster);
            var enemy = caster.CastTarget.Unit;
            if (hero == null || !hero.IsAlive) return;

            TargetUnitId = enemy?.Id ?? -1;
            var toHero = enemy != null
                ? MasterCore.SafeDirection(enemy.Position, hero.Position, -MasterCore.SafeForward(hero))
                : -MasterCore.SafeForward(hero);
            Vector2 desired = enemy != null ? enemy.Position + toHero * 185f : hero.Position;
            Vector2 mid = enemy != null ? enemy.Position + toHero * 110f : hero.Position;
            Vector2 spawnPos = sim.Nav == null || sim.Nav.IsWalkablePoint(desired.X, desired.Y)
                ? desired
                : (sim.Nav.IsWalkablePoint(mid.X, mid.Y) ? mid : (enemy != null ? enemy.Position : hero.Position));
            MasterCore.Manifest(sim, caster, CastTime + LingerDuration, spawnPos);
            Simulation.Face(caster, -toHero, instant: true);
            caster.MasterCastFacingLocked = true;
        }

        internal override void StepAbility(Simulation sim, Unit caster, float masterDt, float heroDt)
        {
            if (caster == null || !caster.IsAlive || caster.Casting != this) return;
            var enemy = sim?.GetUnit(TargetUnitId);
            if (enemy == null || !enemy.IsAlive) return;
            var delta = enemy.Position - caster.Position;
            float dist = delta.Length();
            var dir = dist > 1e-3f ? delta / dist : MasterCore.SafeForward(caster);
            Simulation.Face(caster, dir, instant: true);
            const float StopDist = 96f;
            if (dist > StopDist)
            {
                float rem = MathF.Max(masterDt, caster.CastRemaining);
                float step = MathF.Min(dist - StopDist, ((dist - StopDist) / rem) * masterDt * 1.18f);
                var next = caster.Position + dir * step;
                if (sim.Nav == null || sim.Nav.IsWalkablePoint(next.X, next.Y))
                    caster.Position = next;
            }
        }

        protected internal override void OnCastInterrupted(Simulation sim, Unit caster)
        {
            TargetUnitId = -1;
            caster.MasterCastFacingLocked = false;
            (CastFrom as ShiroSwordBarrage)?.SyncSharedCooldown(CooldownRemaining);
            base.OnCastInterrupted(sim, caster);
        }

        internal override void CancelActive(Simulation sim, Unit caster)
        {
            TargetUnitId = -1;
            if (caster != null) caster.MasterCastFacingLocked = false;
        }

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            StartMasterCooldown(sim, caster, CastTime);
            (CastFrom as ShiroSwordBarrage)?.SyncSharedCooldown(CooldownRemaining);
            int targetId = TargetUnitId;
            TargetUnitId = -1;
            caster.MasterCastFacingLocked = false;

            var hero = sim.GetMasterTargetHero(caster);
            var enemy = sim.GetUnit(targetId) ?? target.Unit;
            if (hero == null || !hero.IsAlive || enemy == null || !enemy.IsAlive || !sim.CanHitEnemy(hero, enemy, isDirect: true))
                return;

            float dist = Vector2.Distance(caster.Position, enemy.Position);
            if (dist > MaxStrikeReach) return;

            var dir = MasterCore.SafeDirection(caster.Position, enemy.Position, MasterCore.SafeForward(caster));
            Simulation.Face(caster, dir, instant: true);
            int level = EffectiveCombatLevel(caster);
            if (sim.IsAuthority && sim.ResolveDefense(enemy, level, dir, caster.Position, canParry: false, out _) == DefenseResult.Blocked)
                return;

            bool dispelledAny = false;
            if (sim.IsAuthority)
            {
                for (int i = 0; i < enemy.modifiers.Count; i++)
                {
                    if (enemy.modifiers[i].CanDispel(strong: true, buffs: true, debuffs: false))
                    {
                        dispelledAny = true;
                        break;
                    }
                }
                sim.Dispel(enemy, strong: true, buffs: true, debuffs: false);

                bool stage7 = ShiroEvolution.HasStage(caster, 7);
                float dmg = hero.Intelligence * (stage7 ? Stage7IntMultiplier : IntMultiplier) + (stage7 ? Stage7BaseDamage : BaseDamage);
                var prevSource = sim.activeDamageSource;
                sim.activeDamageSource = DamageSourceKind.Master;
                try { sim.ApplyMagicalDamage(hero, enemy, dmg, isDirect: true); }
                finally { sim.activeDamageSource = prevSource; }

                if (enemy.IsAlive && enemy.IsTargetable && StunDuration > 0f)
                    sim.ApplyModifier<StunModifier>(enemy, hero, StunDuration, isDirect: true);

                if (dispelledAny && caster.MasterUpgraded && ShiroEvolution.HasStage(caster, 5) && DispelCooldownRefundPercent > 0f)
                {
                    float keep = Math.Clamp(1f - DispelCooldownRefundPercent / 100f, 0f, 1f);
                    CooldownRemaining *= keep;
                    (CastFrom as ShiroSwordBarrage)?.SyncSharedCooldown(CooldownRemaining);
                }
            }

            sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, caster.abilities.IndexOf(this), position: enemy.Position,
                secondaryId: dispelledAny ? CueDispelHit : CueHit);
        }

        internal override bool HasSnapshotState => TargetUnitId != -1;
        internal override void WriteState(BinaryWriter w) => w.Write(TargetUnitId);
        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            int tid = r.ReadInt32();
            if (tid != -1 && sim.GetUnit(tid) == null) throw new InvalidDataException("Bad ShiroAzoth state.");
            TargetUnitId = tid;
        }
        internal override void ResetSnapshotState() => TargetUnitId = -1;
    }

    /// <summary>
    /// Fate route Avalon sanctuary buff on a protected hero: heavy damage reduction, slow immunity,
    /// rapid Avalon regeneration, and (at Stage 5 + Master Upgrade) a one-shot golden counter-pulse
    /// when Avalon's 360-degree shield blocks an enemy attack.
    /// </summary>
    public sealed class ShiroAvalonModifier : Modifier
    {
        public float TotalDuration { get; internal set; } = 1.6f;
        public float DamageReductionPct { get; internal set; } = 60f;
        public float HealPerSec { get; internal set; }
        public byte DefenseLevel { get; internal set; } = 3;
        public bool CounterArmed { get; internal set; }
        public float CounterRadius { get; internal set; } = 340f;
        public float CounterDamage { get; internal set; }
        public float CounterStun { get; internal set; } = 0.40f;
        public float CounterKnockbackDist { get; internal set; } = 220f;
        public float CounterKnockbackDur { get; internal set; } = 0.22f;
        public int MasterUnitId { get; internal set; } = -1;

        public override float IncomingDamageReductionPercent => DamageReductionPct;
        public override bool IgnoresMoveSpeedSlows => true;
        public override bool CanDispel(bool strong, bool buffs, bool debuffs) => buffs && strong;

        public static ShiroAvalonModifier Of(Unit unit)
        {
            if (unit != null)
                for (int i = 0; i < unit.modifiers.Count; i++)
                    if (unit.modifiers[i] is ShiroAvalonModifier m) return m;
            return null;
        }

        internal override bool StepModifier(Simulation sim, Unit unit, float dt, ref bool syncTime)
        {
            if (sim != null && sim.IsAuthority && unit != null && unit.IsAlive && !unit.HealingDisabled && HealPerSec > 0f && unit.Health < unit.MaxHealth)
                sim.Heal(unit, HealPerSec * dt);
            return base.StepModifier(sim, unit, dt, ref syncTime);
        }

        internal override void OnParentDefenseBlocked(Simulation sim, Unit target, Unit attacker, bool parried)
        {
            if (!CounterArmed || sim == null || !sim.IsAuthority || target == null || !target.IsAlive) return;
            CounterArmed = false;

            var master = sim.GetUnit(MasterUnitId);
            var avalon = ShiroAvalon.Of(master);
            int abIdx = master != null && avalon != null ? master.abilities.IndexOf(avalon) : -1;
            var origin = target.Position;
            int level = Math.Clamp((int)DefenseLevel, 1, 5);

            for (int i = 0; i < sim.Units.Count; i++)
            {
                var enemy = sim.Units[i];
                if (enemy.Team == target.Team || !sim.CanHitEnemy(target, enemy, isDirect: false)) continue;
                float dist = Vector2.Distance(origin, enemy.Position);
                if (dist > CounterRadius + 36f) continue;

                var dir = MasterCore.SafeDirection(origin, enemy.Position, MasterCore.SafeForward(target));
                if (sim.ResolveDefense(enemy, level, dir, origin, canParry: false, out _) == DefenseResult.Blocked)
                    continue;

                var prevSource = sim.activeDamageSource;
                sim.activeDamageSource = DamageSourceKind.Master;
                try { sim.ApplyMagicalDamage(target, enemy, CounterDamage, isDirect: false); }
                finally { sim.activeDamageSource = prevSource; }

                if (enemy.IsAlive && enemy.IsTargetable)
                {
                    if (CounterStun > 0f)
                        sim.ApplyModifier<StunModifier>(enemy, target, CounterStun, isDirect: false);
                    if (CounterKnockbackDist > 0f && CounterKnockbackDur > 0f)
                        sim.ApplyKnockback(enemy, target, dir, CounterKnockbackDist, CounterKnockbackDur, isDirect: false);
                }
            }

            if (master != null && abIdx >= 0)
                sim.EmitEvent(master.Id, SimEventKind.AbilityCue, abIdx, position: origin, secondaryId: ShiroAvalon.CueCounterPulse);
        }

        internal override void Write(BinaryWriter w)
        {
            w.Write(TotalDuration);
            w.Write(DamageReductionPct);
            w.Write(HealPerSec);
            w.Write(DefenseLevel);
            w.Write(CounterArmed);
            w.Write(CounterRadius);
            w.Write(CounterDamage);
            w.Write(CounterStun);
            w.Write(CounterKnockbackDist);
            w.Write(CounterKnockbackDur);
            w.Write(MasterUnitId);
        }

        internal override void Read(BinaryReader r)
        {
            TotalDuration = r.ReadSingle();
            DamageReductionPct = r.ReadSingle();
            HealPerSec = r.ReadSingle();
            DefenseLevel = r.ReadByte();
            CounterArmed = r.ReadBoolean();
            CounterRadius = r.ReadSingle();
            CounterDamage = r.ReadSingle();
            CounterStun = r.ReadSingle();
            CounterKnockbackDist = r.ReadSingle();
            CounterKnockbackDur = r.ReadSingle();
            MasterUnitId = r.ReadInt32();
            if (!float.IsFinite(TotalDuration) || TotalDuration < 0f || TotalDuration > 30f
                || !float.IsFinite(DamageReductionPct) || DamageReductionPct < 0f || DamageReductionPct > 100f
                || !float.IsFinite(HealPerSec) || HealPerSec < 0f || HealPerSec > 5000f
                || DefenseLevel > 6 || !float.IsFinite(CounterRadius) || CounterRadius < 0f || CounterRadius > 2000f
                || !float.IsFinite(CounterDamage) || CounterDamage < 0f || CounterDamage > 10000f
                || !float.IsFinite(CounterStun) || CounterStun < 0f || CounterStun > 10f
                || !float.IsFinite(CounterKnockbackDist) || CounterKnockbackDist < 0f || CounterKnockbackDist > 2000f
                || !float.IsFinite(CounterKnockbackDur) || CounterKnockbackDur < 0f || CounterKnockbackDur > 5f
                || MasterUnitId < -1)
                throw new InvalidDataException("Bad ShiroAvalonModifier state.");
        }
    }

    /// <summary>
    /// Fate route F (mode 2): Avalon — Shirou manifests beside his hero (or targeted allied hero), applying a Strong
    /// Dispel of debuffs, a 360-degree LVL 3 (LVL 4 at Stage 7) shield, heavy damage reduction, slow immunity, and rapid
    /// regeneration. At Stage 5 + Master Upgrade, blocking an attack releases a golden counter-pulse.
    /// </summary>
    public sealed class ShiroAvalon : MasterCastAbility, IRightClickToggleAbility
    {
        public const string Name = "player_support_shiro_avalon";
        public const int CueActivate = 1, CueCounterPulse = 2;

        public float LingerDuration { get; set; } = 0.60f;
        public float Range { get; set; } = 900f;
        public float SanctuaryDuration { get; set; } = 1.6f;
        public float Stage7SanctuaryDuration { get; set; } = 1.8f;
        public float DamageReductionPercent { get; set; } = 60f;
        public float Stage7DamageReductionPercent { get; set; } = 80f;
        public float HealPercent { get; set; } = 18f;
        public float Stage7HealPercent { get; set; } = 25f;
        public float CounterRadius { get; set; } = 340f;
        public float CounterIntMultiplier { get; set; } = 2.2f;
        public float CounterBaseDamage { get; set; } = 80f;
        public float CounterStun { get; set; } = 0.40f;
        public float CounterKnockbackDistance { get; set; } = 220f;
        public float CounterKnockbackDuration { get; set; } = 0.22f;

        public int TargetHeroId { get; private set; } = -1;

        public override bool RequiresHeroUnstunned => false;
        public override bool AimOnHudClick => true;
        public override bool CenterRangeOnOwnerHero => true;
        public override bool AllowsOptionalUnitTarget(Unit caster) => true;
        public override bool AllowsPointTarget(Unit caster) => true;
        public override int BaseCombatLevel => 3;
        public override int EffectiveCombatLevel(Unit caster) => ShiroEvolution.HasStage(caster, 7) ? 4 : 3;
        public override DamageKind DamageKind => DamageKind.Magical;
        public override float RangeHint => Range;
        public override Ability AltSlotAbility(Simulation sim, Unit caster) => (CastFrom as ShiroSwordBarrage)?.Caliburn;
        public override bool IsToggleOn(Unit caster) => true;

        public bool CanRightClickToggle(Unit caster) =>
            CastFrom is ShiroSwordBarrage b && b.CanRightClickToggle(caster);

        public bool ToggleRightClickMode(Simulation sim, Unit caster) =>
            CastFrom is ShiroSwordBarrage b && b.ToggleRightClickMode(sim, caster);

        public static ShiroAvalon FromData()
        {
            float Val(string key, float fallback) =>
                HeroData.HasAbility(Name)
                    ? Kv1.Float(Kv1.Block(HeroData.Ability(Name), "AbilityValues"), key, fallback)
                    : fallback;

            return new ShiroAvalon
            {
                CastTime = Val("custom_cast_time", 0.25f),
                LingerDuration = Val("linger_duration", 0.60f),
                Cooldown = Val("custom_cooldown", 25f),
                Range = Val("range", 900f),
                SanctuaryDuration = Val("duration", 1.6f),
                Stage7SanctuaryDuration = Val("stage7_duration", 1.8f),
                DamageReductionPercent = Val("damage_reduction_pct", 60f),
                Stage7DamageReductionPercent = Val("stage7_damage_reduction_pct", 80f),
                HealPercent = Val("heal_pct", 18f),
                Stage7HealPercent = Val("stage7_heal_pct", 25f),
                CounterRadius = Val("counter_radius", 340f),
                CounterIntMultiplier = Val("counter_int_multiplier", 2.2f),
                CounterBaseDamage = Val("counter_base_damage", 80f),
                CounterStun = Val("counter_stun", 0.40f),
                CounterKnockbackDistance = Val("counter_knockback_distance", 220f),
                CounterKnockbackDuration = Val("counter_knockback_duration", 0.22f),
            };
        }

        public static ShiroAvalon Of(Unit master)
        {
            if (master != null)
                for (int i = 0; i < master.Abilities.Count; i++)
                    if (master.Abilities[i] is ShiroAvalon av) return av;
            return null;
        }

        Unit ResolveAllyHero(Simulation sim, Unit caster, CastTarget target)
        {
            var hero = sim?.GetMasterTargetHero(caster);
            if (hero == null || !hero.IsAlive) return null;
            if (target.Unit != null && target.Unit.Team == hero.Team && target.Unit.Kind == UnitKind.Hero
                && target.Unit.IsAlive && Vector2.Distance(hero.Position, target.Unit.Position) <= Range)
                return target.Unit;
            return hero;
        }

        protected internal override bool CanTarget(Simulation sim, Unit caster, CastTarget target)
        {
            var hero = sim?.GetMasterTargetHero(caster);
            if (hero == null || !hero.IsAlive) return false;
            if (target.Unit == null) return true;
            return target.Unit == caster || target.Unit == hero
                || (target.Unit.Team == hero.Team && target.Unit.Kind == UnitKind.Hero
                    && target.Unit.IsAlive && Vector2.Distance(hero.Position, target.Unit.Position) <= Range);
        }

        protected internal override void OnCastStart(Simulation sim, Unit caster)
        {
            base.OnCastStart(sim, caster);
            (CastFrom as ShiroSwordBarrage)?.SyncSharedCooldown(CooldownRemaining);
            var ally = ResolveAllyHero(sim, caster, caster.CastTarget);
            if (ally == null) return;

            TargetHeroId = ally.Id;
            var fwd = MasterCore.SafeForward(ally);
            var desired = ally.Position - fwd * 120f;
            var spawnPos = sim.Nav != null && !sim.Nav.IsWalkablePoint(desired.X, desired.Y) ? ally.Position : desired;
            MasterCore.Manifest(sim, caster, CastTime + LingerDuration, spawnPos);
            Simulation.Face(caster, fwd, instant: true);
            caster.MasterCastFacingLocked = true;
        }

        protected internal override void OnCastInterrupted(Simulation sim, Unit caster)
        {
            TargetHeroId = -1;
            caster.MasterCastFacingLocked = false;
            (CastFrom as ShiroSwordBarrage)?.SyncSharedCooldown(CooldownRemaining);
            base.OnCastInterrupted(sim, caster);
        }

        internal override void CancelActive(Simulation sim, Unit caster)
        {
            TargetHeroId = -1;
            if (caster != null) caster.MasterCastFacingLocked = false;
        }

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            StartMasterCooldown(sim, caster, CastTime);
            (CastFrom as ShiroSwordBarrage)?.SyncSharedCooldown(CooldownRemaining);
            int targetId = TargetHeroId;
            TargetHeroId = -1;
            caster.MasterCastFacingLocked = false;

            var ownerHero = sim.GetMasterTargetHero(caster);
            if (ownerHero == null || !ownerHero.IsAlive) return;
            var ally = sim.GetUnit(targetId);
            if (ally == null || !ally.IsAlive || ally.Team != ownerHero.Team || ally.Kind != UnitKind.Hero)
                ally = ownerHero;

            if (sim.IsAuthority)
            {
                bool stage7 = ShiroEvolution.HasStage(caster, 7);
                int level = EffectiveCombatLevel(caster);
                float dur = stage7 ? Stage7SanctuaryDuration : SanctuaryDuration;
                float dr = stage7 ? Stage7DamageReductionPercent : DamageReductionPercent;
                float healFrac = (stage7 ? Stage7HealPercent : HealPercent) / 100f;

                sim.Dispel(ally, strong: true, buffs: false, debuffs: true);
                sim.ApplyDefense(ally, caster, level, dur, 360f, ParryKind.None, source: null, persistent: true);

                var mod = sim.ApplyModifier<ShiroAvalonModifier>(ally, caster, dur, bypassInvulnerability: true);
                if (mod != null)
                {
                    mod.TotalDuration = dur;
                    mod.DamageReductionPct = dr;
                    mod.HealPerSec = dur > 1e-3f ? (ally.MaxHealth * healFrac) / dur : 0f;
                    mod.DefenseLevel = (byte)level;
                    mod.CounterArmed = caster.MasterUpgraded && ShiroEvolution.HasStage(caster, 5);
                    mod.CounterRadius = CounterRadius;
                    mod.CounterDamage = ownerHero.Intelligence * CounterIntMultiplier + CounterBaseDamage;
                    mod.CounterStun = CounterStun;
                    mod.CounterKnockbackDist = CounterKnockbackDistance;
                    mod.CounterKnockbackDur = CounterKnockbackDuration;
                    mod.MasterUnitId = caster.Id;
                }
            }

            sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, caster.abilities.IndexOf(this), position: ally.Position, secondaryId: CueActivate);
        }

        internal override bool HasSnapshotState => TargetHeroId != -1;
        internal override void WriteState(BinaryWriter w) => w.Write(TargetHeroId);
        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            int tid = r.ReadInt32();
            if (tid != -1 && sim.GetUnit(tid) == null) throw new InvalidDataException("Bad ShiroAvalon state.");
            TargetHeroId = tid;
        }
        internal override void ResetSnapshotState() => TargetHeroId = -1;
    }
}
