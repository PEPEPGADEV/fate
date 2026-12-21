using System;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    public enum VespaComboStage : byte
    {
        None = 0,
        Windup = 1,
        HarpoonFlight = 2,
        Pursuit = 3,
        CatchPause = 4,
        SlashDash = 5,
        SlashPause = 6,
        FinisherWindup = 7,
        FinisherDash = 8,
        RendSpaceFreeze = 9,
        RendSpaceHold = 10,
    }

    /// <summary>
    /// Vespa G combo (vespa_combo — Rend Space): requires Distortion detective relic in rounds.
    /// After a brief anchored windup (globally audible, reveals Vespa to all enemies on the map),
    /// hurls the harpoon up to 3000 units at extreme speed (LVL 2). On hit, the harpoon overshoots
    /// behind the victim while Vespa sprints behind them at blinding speed to catch it, then carves
    /// back and forth through the immobilized victim before finishing with a decapitating Rend Space slash.
    /// </summary>
    public sealed class VespaCombo : Ability
    {
        public const string Name = "vespa_combo";

        public int CombatLevel { get; set; } = 2;
        public float ProjectileRange { get; private set; } = 3000f;
        public float ProjectileSpeed { get; private set; } = 7500f;
        public float ProjectileRadius { get; private set; } = 105f;
        public float OvershootDistance { get; private set; } = 480f;
        public float PursuitSpeed { get; private set; } = 7600f;
        public float CatchPauseDuration { get; private set; } = 0.26f;
        public int SlashCount { get; private set; } = 4;
        public float SlashOvershoot { get; private set; } = 520f;
        public float SlashDuration { get; private set; } = 0.12f;
        public float SlashPauseDuration { get; private set; } = 0.15f;
        public float FinisherWindupDuration { get; private set; } = 0.68f;
        public float FinisherDashDuration { get; private set; } = 0.10f;
        public float FinisherOvershoot { get; private set; } = 580f;
        public float RendFreezeDuration { get; private set; } = 0.55f;
        public float RendHoldDuration { get; private set; } = 0.50f;
        public float ThrowDamageMultiplier { get; private set; } = 1.5f;
        public float SlashDamageMultiplier { get; private set; } = 1.1f;
        public float FinisherDamageMultiplier { get; private set; } = 6.1f;
        public int ThrowTremorStacks { get; private set; } = 2;
        public int SlashTremorStacks { get; private set; } = 2;
        public int FinisherTremorStacks { get; private set; } = 3;

        public VespaComboStage Stage { get; private set; } = VespaComboStage.None;
        public float StageRemaining { get; private set; }
        public float StageDuration { get; private set; }
        public int ActiveProjectileId { get; private set; } = -1;
        public int VictimId { get; private set; } = -1;
        public Vector2 VictimAnchor { get; private set; }
        public Vector2 ThrowDirection { get; private set; }
        public Vector2 StageStartPos { get; private set; }
        public Vector2 StageEndPos { get; private set; }
        public Vector2 HarpoonEndPos { get; private set; }
        public int SlashIndex { get; private set; }
        public byte OriginZone { get; private set; }
        bool comboHitDealt;

        public long LastThrowTick { get; private set; } = -1;
        public long LastCatchTick { get; private set; } = -1;
        public long LastSlashTick { get; private set; } = -1;
        public long LastRendSpaceCutTick { get; private set; } = -1;
        public long LastRendSpaceTick { get; private set; } = -1;
        public int LastRendSpaceVictimId { get; private set; } = -1;
        public bool LastRendSpaceLethal { get; private set; }
        public Vector2 LastRendSpacePos { get; private set; }
        public Vector2 LastRendSpaceDir { get; private set; }

        public bool Active => Stage != VespaComboStage.None;
        public bool Protected => Stage >= VespaComboStage.Pursuit;
        public bool HarpoonDetached => Stage == VespaComboStage.HarpoonFlight || Stage == VespaComboStage.Pursuit;
        public float StageProgress => StageDuration > 1e-4f
            ? Math.Clamp(1f - StageRemaining / StageDuration, 0f, 1f)
            : 1f;

        public static VespaCombo Of(Unit unit)
        {
            if (unit == null) return null;
            if (unit.Loadout == Loadouts.Vespa && unit.Abilities.Count > 9 && unit.Abilities[9] is VespaCombo combo)
                return combo;
            for (int i = 0; i < unit.Abilities.Count; i++)
                if (unit.Abilities[i] is VespaCombo found) return found;
            return null;
        }

        public static VespaCombo FromData()
        {
            var kv = HeroData.Ability(Name);
            var values = Kv1.Block(kv, "AbilityValues");
            return new VespaCombo
            {
                CombatLevel = Math.Max(1, (int)Kv1.Float(kv, "CombatLevel", 2f)),
                CastTime = Kv1.Float(values, "custom_cast_time", 0.65f),
                Cooldown = Kv1.Float(values, "custom_cooldown", 240f),
                ProjectileRange = Kv1.Float(values, "projectile_range", 3000f),
                ProjectileSpeed = Kv1.Float(values, "projectile_speed", 7500f),
                ProjectileRadius = Kv1.Float(values, "projectile_radius", 105f),
                OvershootDistance = Kv1.Float(values, "overshoot_distance", 480f),
                PursuitSpeed = Kv1.Float(values, "pursuit_speed", 7600f),
                CatchPauseDuration = Kv1.Float(values, "catch_pause_duration", 0.26f),
                SlashCount = Math.Clamp((int)Kv1.Float(values, "slash_count", 4f), 1, 8),
                SlashOvershoot = Kv1.Float(values, "slash_overshoot", 520f),
                SlashDuration = Kv1.Float(values, "slash_duration", 0.12f),
                SlashPauseDuration = Kv1.Float(values, "slash_pause_duration", 0.15f),
                FinisherWindupDuration = Kv1.Float(values, "finisher_windup_duration", 0.68f),
                FinisherDashDuration = Kv1.Float(values, "finisher_dash_duration", 0.10f),
                FinisherOvershoot = Kv1.Float(values, "finisher_overshoot", 580f),
                RendFreezeDuration = Kv1.Float(values, "rend_freeze_duration", 0.55f),
                RendHoldDuration = Kv1.Float(values, "rend_hold_duration", 0.50f),
                ThrowDamageMultiplier = Kv1.Float(values, "throw_damage_multiplier", 1.5f),
                SlashDamageMultiplier = Kv1.Float(values, "slash_damage_multiplier", 1.1f),
                FinisherDamageMultiplier = Kv1.Float(values, "finisher_damage_multiplier", 6.1f),
                ThrowTremorStacks = Math.Max(0, (int)Kv1.Float(values, "throw_tremor_stacks", 2f)),
                SlashTremorStacks = Math.Max(0, (int)Kv1.Float(values, "slash_tremor_stacks", 2f)),
                FinisherTremorStacks = Math.Max(0, (int)Kv1.Float(values, "finisher_tremor_stacks", 3f)),
            };
        }

        public override bool IsCombo => true;
        public override int BaseCombatLevel => CombatLevel;
        public override int EffectiveCombatLevel(Unit caster) => Simulation.BoostCombatLevel(caster, CombatLevel);
        public override DamageKind DamageKind => DamageKind.Magical;
        public override float RangeHint => ProjectileRange;
        public override bool AimOnHudClick => true;

        public override bool IsLocked(Simulation sim, Unit caster) =>
            sim != null && sim.Rounds.Enabled && (caster == null || !caster.HasItem(ItemId.VespaRelic));

        protected internal override bool CanCast(Simulation sim, Unit caster) =>
            !Active && (!sim.Rounds.Enabled || caster.HasItem(ItemId.VespaRelic));

        internal override bool BlocksActions(Unit caster) => Active;
        internal override bool BlocksOrder(Unit caster, Order order) => Active;
        internal override bool IsComboProtectedActive(Unit caster) => Protected;
        internal override bool IsComboAnchoredActive(Unit caster) => Active || (caster.IsAlive && caster.Casting == this);
        internal override bool RevealsOwnerToEnemiesActive(Unit caster) => Active || (caster.IsAlive && caster.Casting == this);
        internal override bool BlocksTargetKnockback(Unit owner, Unit target) =>
            Protected && VictimId >= 0 && target != null && target.Id == VictimId;

        internal override void ForceEndCombo(Simulation sim, Unit caster)
        {
            if (caster.Casting == this) sim.CancelCast(caster, startCooldown: false);
            else End(sim, caster);
        }

        internal override void OnRoundReset(Simulation sim, Unit caster)
        {
            ForceEndCombo(sim, caster);
            LastThrowTick = -1;
            LastCatchTick = -1;
            LastSlashTick = -1;
            LastRendSpaceCutTick = -1;
            LastRendSpaceTick = -1;
            LastRendSpaceVictimId = -1;
            LastRendSpaceLethal = false;
            LastRendSpacePos = default;
            LastRendSpaceDir = default;
        }

        internal override void OnOwnerStunned(Simulation sim, Unit caster, bool subTick)
        {
            if (Stage == VespaComboStage.HarpoonFlight && Simulation.HasUndispellableStun(caster))
                End(sim, caster);
        }

        internal override void OnOwnerKilled(Simulation sim, Unit caster) => End(sim, caster);

        protected internal override void OnCastStart(Simulation sim, Unit caster)
        {
            // Automatically reclaim Vespa's regular R harpoon if it is flying or impaled.
            VespaT.Of(caster)?.ClearHarpoon(sim);

            var dir = Simulation.SafeDirection(caster.Position, caster.CastTarget.Point, caster.Facing, out _);
            Simulation.Face(caster, dir, instant: true);
            caster.Knockback = null;
            caster.MoveTarget = null;
            CooldownRemaining = sim.Wtf ? 0f : Cooldown;
            ThrowDirection = dir;
            OriginZone = ResolveZone(sim, caster.Position);
            EnterStage(VespaComboStage.Windup, CastTimeFor(caster));
        }

        protected internal override void OnCastInterrupted(Simulation sim, Unit caster) => End(sim, caster);

        protected internal override void ApplyCompleteCooldown(Simulation sim, Unit caster) { }

        protected internal override void ApplyInterruptCooldown(Simulation sim, Unit caster, bool startCooldown, bool beforeCastStart = false)
        {
            if (!startCooldown) CooldownRemaining = 0f;
            else if (beforeCastStart) CooldownRemaining = sim.Wtf ? 0f : Cooldown;
        }

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            CooldownRemaining = sim.Wtf ? 0f : Math.Max(0f, Cooldown - CastTimeFor(caster));
            var dir = Simulation.SafeDirection(caster.Position, target.Point, ThrowDirection, out _);
            Simulation.Face(caster, dir, instant: true);
            ThrowDirection = dir;
            OriginZone = ResolveZone(sim, caster.Position);

            var pp = ProjectileParams.Linear(ProjectileRadius, EffectiveCombatLevel(caster), destroyOnHit: true, dieWithSource: true);
            float flightDuration = ProjectileSpeed > 0f ? ProjectileRange / ProjectileSpeed + 0.15f : 0.6f;
            var proj = sim.LaunchProjectile(caster, this, dir, ProjectileSpeed, ProjectileRange, flightDuration, pp);
            ActiveProjectileId = proj.Id;
            LastThrowTick = sim.Tick;
            comboHitDealt = false;
            EnterStage(VespaComboStage.HarpoonFlight, flightDuration);
        }

        protected internal override float EstimateProjectileHitDamage(Simulation sim, Unit source, Projectile projectile, Unit target)
        {
            if (Stage != VespaComboStage.HarpoonFlight || projectile == null || projectile.Id != ActiveProjectileId) return 0f;
            var attacker = sim.EffectiveProjectileAttacker(projectile, source);
            return sim.EstimateHitDamage(attacker, target, source.Agility * ThrowDamageMultiplier, magical: true);
        }

        protected internal override void OnProjectileHit(Simulation sim, Unit source, Projectile projectile, Unit target)
        {
            if (Stage != VespaComboStage.HarpoonFlight || projectile.Id != ActiveProjectileId) return;

            if (target == source)
            {
                var attacker = sim.EffectiveProjectileAttacker(projectile, source);
                sim.ApplyMagicalDamage(attacker, target, source.Agility * ThrowDamageMultiplier, isDirect: true);
                VespaD.ApplyTremor(sim, attacker, target, ThrowTremorStacks);
                ActiveProjectileId = -1;
                End(sim, source);
                return;
            }

            if (!IsVictimAliveForCombo(target))
            {
                ActiveProjectileId = -1;
                End(sim, source);
                return;
            }

            ActiveProjectileId = -1;
            ThrowDirection = Simulation.SafeForwardOr(projectile.Direction, ThrowDirection);
            VictimId = target.Id;
            VictimAnchor = target.Position;
            SlashIndex = 0;

            HarpoonEndPos = ClampOnRay(sim, VictimAnchor, ThrowDirection, OvershootDistance, OriginZone);
            StageStartPos = source.Position;
            StageEndPos = HarpoonEndPos;
            float dist = Vector2.Distance(StageStartPos, StageEndPos);
            float pursuitDur = PursuitSpeed > 0f ? Math.Clamp(dist / PursuitSpeed, 0.16f, 0.42f) : 0.25f;
            Simulation.Face(source, Simulation.SafeDirection(StageStartPos, StageEndPos, ThrowDirection, out _), instant: true);
            source.MoveTarget = null;
            source.Knockback = null;

            ApplyComboHold(sim, source, target);
            EnterStage(VespaComboStage.Pursuit, pursuitDur);

            ApplyComboDamage(sim, source, target, source.Agility * ThrowDamageMultiplier, lethal: false);
            VespaD.ApplyTremor(sim, source, target, ThrowTremorStacks, allowFriendly: true);

            if (!target.IsAlive || (sim.IsAuthority && !IsVictimAliveForCombo(target)))
            {
                End(sim, source);
                return;
            }
        }

        protected internal override void OnProjectileFinish(Simulation sim, Unit source, Projectile projectile, ProjectileEnd reason)
        {
            if (Stage != VespaComboStage.HarpoonFlight || projectile.Id != ActiveProjectileId) return;
            ActiveProjectileId = -1;
            End(sim, source);
        }

        internal override void StepAbility(Simulation sim, Unit caster, float dt, float cdDt)
        {
            if (!Active) return;
            if (!caster.IsAlive)
            {
                End(sim, caster);
                return;
            }

            if (Stage == VespaComboStage.Windup)
            {
                if (caster.Casting != this)
                {
                    End(sim, caster);
                    return;
                }
                StageRemaining = Math.Max(0f, caster.CastRemaining);
                return;
            }

            if (Stage == VespaComboStage.HarpoonFlight)
            {
                if (FindActiveProjectile(sim) == null)
                    End(sim, caster);
                else
                    StageRemaining = Math.Max(0f, StageRemaining - dt);
                return;
            }

            caster.MoveTarget = null;
            caster.Knockback = null;

            var victim = VictimId >= 0 ? sim.GetUnit(VictimId) : null;
            if (Stage < VespaComboStage.RendSpaceHold)
            {
                if (victim == null || (sim.IsAuthority && !IsVictimAliveForCombo(victim)))
                {
                    End(sim, caster);
                    return;
                }
                VictimAnchor = victim.Position;
                KeepVictimHeld(sim, caster, victim);
            }

            StageRemaining = Math.Max(0f, StageRemaining - dt);
            float progress = StageProgress;

            if (Stage == VespaComboStage.Pursuit || Stage == VespaComboStage.SlashDash || Stage == VespaComboStage.FinisherDash)
                caster.Position = Vector2.Lerp(StageStartPos, StageEndPos, progress);

            if (StageRemaining > 1e-4f) return;

            switch (Stage)
            {
                case VespaComboStage.Pursuit:
                    caster.Position = StageEndPos;
                    Simulation.Face(caster, Simulation.SafeDirection(caster.Position, VictimAnchor, -ThrowDirection, out _), instant: true);
                    LastCatchTick = sim.Tick;
                    EnterStage(VespaComboStage.CatchPause, CatchPauseDuration);
                    break;

                case VespaComboStage.CatchPause:
                    LaunchSlashPass(sim, caster);
                    break;

                case VespaComboStage.SlashDash:
                    caster.Position = StageEndPos;
                    ApplyComboDamage(sim, caster, victim, caster.Agility * SlashDamageMultiplier, lethal: false);
                    VespaD.ApplyTremor(sim, caster, victim, SlashTremorStacks, allowFriendly: true);
                    LastSlashTick = sim.Tick;
                    SlashIndex++;
                    Simulation.Face(caster, Simulation.SafeDirection(caster.Position, VictimAnchor, -Simulation.SafeForward(caster), out _), instant: true);
                    if (SlashIndex < SlashCount)
                        EnterStage(VespaComboStage.SlashPause, SlashPauseDuration);
                    else
                        EnterStage(VespaComboStage.FinisherWindup, FinisherWindupDuration);
                    break;

                case VespaComboStage.SlashPause:
                    LaunchSlashPass(sim, caster);
                    break;

                case VespaComboStage.FinisherWindup:
                    LaunchFinisherDash(sim, caster);
                    break;

                case VespaComboStage.FinisherDash:
                    caster.Position = StageEndPos;
                    BeginRendSpaceFreeze(sim);
                    EnterStage(VespaComboStage.RendSpaceFreeze, RendFreezeDuration);
                    break;

                case VespaComboStage.RendSpaceFreeze:
                    ResolveRendSpaceFinisher(sim, caster, victim);
                    EnterStage(VespaComboStage.RendSpaceHold, RendHoldDuration);
                    break;

                case VespaComboStage.RendSpaceHold:
                    End(sim, caster);
                    break;
            }
        }

        void LaunchSlashPass(Simulation sim, Unit caster)
        {
            var fallback = (SlashIndex % 2 == 0) ? -ThrowDirection : ThrowDirection;
            var dir = Simulation.SafeDirection(caster.Position, VictimAnchor, fallback, out _);
            StageStartPos = caster.Position;
            StageEndPos = ClampOnRay(sim, VictimAnchor, dir, SlashOvershoot, OriginZone);
            Simulation.Face(caster, dir, instant: true);
            EnterStage(VespaComboStage.SlashDash, SlashDuration);
        }

        void LaunchFinisherDash(Simulation sim, Unit caster)
        {
            var dir = Simulation.SafeDirection(caster.Position, VictimAnchor, -ThrowDirection, out _);
            StageStartPos = caster.Position;
            StageEndPos = ClampOnRay(sim, VictimAnchor, dir, FinisherOvershoot, OriginZone);
            Simulation.Face(caster, dir, instant: true);
            EnterStage(VespaComboStage.FinisherDash, FinisherDashDuration);
        }

        void BeginRendSpaceFreeze(Simulation sim)
        {
            var cutDir = Simulation.SafeDirection(StageStartPos, StageEndPos, ThrowDirection, out _);
            LastRendSpaceCutTick = sim.Tick;
            LastRendSpaceVictimId = VictimId;
            LastRendSpacePos = VictimAnchor;
            LastRendSpaceDir = cutDir;
            LastRendSpaceLethal = false;
        }

        static bool IsVictimAliveForCombo(Unit victim) =>
            victim != null && victim.IsAlive
            && (victim.Kind != UnitKind.Master || victim.MasterState == MasterState.Active || victim.MasterState == MasterState.LenLastStand);

        void ResolveRendSpaceFinisher(Simulation sim, Unit caster, Unit victim)
        {
            var cutDir = LastRendSpaceDir.LengthSquared() > 1e-6f
                ? LastRendSpaceDir
                : Simulation.SafeDirection(StageStartPos, StageEndPos, ThrowDirection, out _);
            bool lethal = false;
            if (IsVictimAliveForCombo(victim))
            {
                float raw = caster.Agility * FinisherDamageMultiplier;
                float preHp = victim.Health;
                bool blockedByProtection = victim.IsProtected || victim.IsComboProtected;
                float expectedFinal = blockedByProtection
                    ? 0f
                    : raw * (1f - victim.MagicResistance) * caster.OutgoingDamageMultiplier * (1f - victim.IncomingDamageReduction) * victim.IncomingDamageMultiplier;
                ApplyComboDamage(sim, caster, victim, raw, lethal: true);
                ClearComboHold(sim, caster, victim);
                if (IsVictimAliveForCombo(victim))
                {
                    VespaD.ApplyTremor(sim, caster, victim, FinisherTremorStacks, allowFriendly: true);
                    VespaD.TriggerTremorBurst(sim, caster, victim, allowFriendly: true);
                }
                lethal = sim.IsAuthority
                    ? (!victim.IsAlive || (victim.Kind == UnitKind.Master && victim.MasterState == MasterState.Downed))
                    : (!blockedByProtection && !sim.SurvivedHit(caster, victim, preHp, expectedFinal));
            }
            else
            {
                ClearComboHold(sim, caster, victim);
            }

            LastRendSpaceTick = sim.Tick;
            LastRendSpaceVictimId = VictimId;
            LastRendSpaceLethal = lethal;
            LastRendSpacePos = VictimAnchor;
            LastRendSpaceDir = cutDir;
        }

        void ApplyComboDamage(Simulation sim, Unit caster, Unit target, float rawAmount, bool lethal)
        {
            if (target == null || !target.IsAlive || !(rawAmount > 0f)) return;
            if (target.IsProtected || target.IsComboProtected) return;
            if (!sim.IsAuthority)
            {
                if (!comboHitDealt && caster.IsSkillOpponent(target) && VespaF.HitDealtSkillDamage(sim, caster, target, 0f, rawAmount))
                {
                    comboHitDealt = true;
                    VespaF.OnSkillDamageDealt(caster);
                }
                return;
            }
            using (sim.BeginAbilityDamageScope(caster, this))
            {
                if (!lethal && !sim.Dummy.IsInfiniteHpTarget(sim, target))
                {
                    float effScale = (1f - target.MagicResistance) * caster.OutgoingDamageMultiplier * (1f - target.IncomingDamageReduction) * target.IncomingDamageMultiplier;
                    float maxFinal;
                    if (target.Kind == UnitKind.Master)
                    {
                        bool anyHitDowns = target.MasterState == MasterState.LenLastStand
                            && MasterCoreAbility.Of(target)?.KeepsHealth != true;
                        maxFinal = anyHitDowns ? 0f : Math.Max(0f, target.Health - 2f);
                    }
                    else
                    {
                        maxFinal = Math.Max(0f, target.Health + target.Barrier - 1f);
                    }
                    rawAmount = effScale > 1e-5f ? Math.Min(rawAmount, maxFinal / effScale) : 0f;
                }
                if (rawAmount > 0f)
                {
                    float dealt = sim.ApplyMagicalDamage(caster, target, rawAmount, isDirect: true);
                    if (!comboHitDealt && caster.IsSkillOpponent(target) && dealt > 0f)
                    {
                        comboHitDealt = true;
                        VespaF.OnSkillDamageDealt(caster);
                    }
                }
            }
        }

        void ApplyComboHold(Simulation sim, Unit caster, Unit target)
        {
            if (!sim.IsAuthority || target == null || !target.IsAlive) return;
            sim.ForceEndHeroCombos(target);
            if (target.Casting != null) sim.CancelCast(target, startCooldown: true);
            if (target.Dash != null) sim.EndDash(target, DashEnd.Stunned);
            target.Knockback = null;
            target.MoveTarget = null;
            for (int i = target.modifiers.Count - 1; i >= 0; i--)
                if (target.modifiers[i] is VanishStepModifier v && !v.Hidden) target.modifiers.RemoveAt(i);

            var existing = VespaComboHoldModifier.Of(target, caster.Id);
            if (existing != null)
            {
                existing.Remaining = 4.0f;
            }
            else
            {
                target.modifiers.Add(new VespaComboHoldModifier
                {
                    Parent = target,
                    Caster = caster,
                    SourceUnitId = caster.Id,
                    Remaining = 4.0f,
                });
                for (int i = 0; i < target.abilities.Count; i++)
                    target.abilities[i].OnOwnerStunned(sim, target, subTick: true);
            }
        }

        static void KeepVictimHeld(Simulation sim, Unit caster, Unit target)
        {
            if (!sim.IsAuthority || target == null || !target.IsAlive) return;
            target.MoveTarget = null;
            target.Knockback = null;
            var hold = VespaComboHoldModifier.Of(target, caster.Id);
            if (hold != null) hold.Remaining = Math.Max(hold.Remaining, 1.5f);
        }

        static void ClearComboHold(Simulation sim, Unit caster, Unit target)
        {
            if (!sim.IsAuthority || target == null) return;
            int id = caster.Id;
            var mods = target.modifiers;
            for (int i = mods.Count - 1; i >= 0; i--)
                if (mods[i] is VespaComboHoldModifier h && h.SourceUnitId == id)
                    mods.RemoveAt(i);
        }

        internal void End(Simulation sim, Unit caster)
        {
            if (FindActiveProjectile(sim) is Projectile proj)
                sim.DestroyProjectile(proj, silent: true);
            if (VictimId >= 0 && sim?.GetUnit(VictimId) is Unit victim)
                ClearComboHold(sim, caster, victim);

            bool wasProtected = Protected;
            Stage = VespaComboStage.None;
            StageRemaining = 0f;
            StageDuration = 0f;
            ActiveProjectileId = -1;
            VictimId = -1;
            SlashIndex = 0;
            comboHitDealt = false;

            if (caster.Casting == this) caster.Casting = null;
            if (wasProtected && sim != null && caster.IsAlive)
            {
                if (sim.Nav != null && sim.Nav.IsLoaded)
                    caster.Position = sim.Nav.NearestFree(caster.Position, OriginZone);
                sim.SettleUnit(caster);
            }
        }

        void EnterStage(VespaComboStage next, float duration)
        {
            Stage = next;
            StageDuration = Math.Max(0f, duration);
            StageRemaining = StageDuration;
        }

        Projectile FindActiveProjectile(Simulation sim)
        {
            if (sim == null || ActiveProjectileId < 0) return null;
            for (int i = 0; i < sim.Projectiles.Count; i++)
                if (sim.Projectiles[i].Id == ActiveProjectileId) return sim.Projectiles[i];
            return null;
        }

        static byte ResolveZone(Simulation sim, Vector2 pos)
        {
            if (sim?.Nav == null || !sim.Nav.IsLoaded) return MapNavGrid.ZoneArena;
            byte z = sim.Nav.ZoneId(pos.X, pos.Y);
            return z == MapNavGrid.ZoneOutside ? MapNavGrid.ZoneArena : z;
        }

        static Vector2 ClampOnRay(Simulation sim, Vector2 anchor, Vector2 dir, float maxDistance, byte zone)
        {
            var d = Simulation.SafeForwardOr(dir, Vector2.UnitX);
            var desired = anchor + d * maxDistance;
            if (sim?.Nav == null || !sim.Nav.IsLoaded)
                return desired;

            if (IsWalkableInZone(sim.Nav, desired, zone))
                return desired;

            // Step backwards strictly along the exact cut ray so buildings/walls never deflect Vespa sideways off-line.
            for (float dist = maxDistance - 24f; dist >= 64f; dist -= 24f)
            {
                var p = anchor + d * dist;
                if (IsWalkableInZone(sim.Nav, p, zone))
                    return p;
            }

            if (!sim.Nav.TraceSegment(anchor, desired, out var safeEnd))
                return safeEnd;
            return anchor + d * Math.Min(maxDistance, 64f);
        }

        static bool IsWalkableInZone(MapNavGrid nav, Vector2 p, byte zone) =>
            nav.IsWalkablePoint(p.X, p.Y) && (zone == MapNavGrid.ZoneOutside || nav.ZoneId(p.X, p.Y) == zone);

        internal override bool HasSnapshotState =>
            Stage != VespaComboStage.None || StageRemaining != 0f || StageDuration != 0f
            || ActiveProjectileId >= 0 || VictimId >= 0 || VictimAnchor != default
            || ThrowDirection != default || StageStartPos != default || StageEndPos != default
            || HarpoonEndPos != default || SlashIndex != 0 || OriginZone != 0 || comboHitDealt
            || LastThrowTick >= 0 || LastCatchTick >= 0 || LastSlashTick >= 0
            || LastRendSpaceCutTick >= 0 || LastRendSpaceTick >= 0 || LastRendSpaceVictimId >= 0 || LastRendSpaceLethal
            || LastRendSpacePos != default || LastRendSpaceDir != default;

        internal override void WriteState(BinaryWriter w)
        {
            w.Write((byte)Stage);
            w.Write(StageRemaining);
            w.Write(StageDuration);
            w.Write(ActiveProjectileId);
            w.Write(VictimId);
            w.Write(VictimAnchor.X); w.Write(VictimAnchor.Y);
            w.Write(ThrowDirection.X); w.Write(ThrowDirection.Y);
            w.Write(StageStartPos.X); w.Write(StageStartPos.Y);
            w.Write(StageEndPos.X); w.Write(StageEndPos.Y);
            w.Write(HarpoonEndPos.X); w.Write(HarpoonEndPos.Y);
            w.Write(SlashIndex);
            w.Write(OriginZone);
            w.Write(comboHitDealt);
            w.Write(LastThrowTick);
            w.Write(LastCatchTick);
            w.Write(LastSlashTick);
            w.Write(LastRendSpaceCutTick);
            w.Write(LastRendSpaceTick);
            w.Write(LastRendSpaceVictimId);
            w.Write(LastRendSpaceLethal);
            w.Write(LastRendSpacePos.X); w.Write(LastRendSpacePos.Y);
            w.Write(LastRendSpaceDir.X); w.Write(LastRendSpaceDir.Y);
        }

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            byte stageByte = r.ReadByte();
            StageRemaining = r.ReadSingle();
            StageDuration = r.ReadSingle();
            ActiveProjectileId = r.ReadInt32();
            VictimId = r.ReadInt32();
            VictimAnchor = new Vector2(r.ReadSingle(), r.ReadSingle());
            ThrowDirection = new Vector2(r.ReadSingle(), r.ReadSingle());
            StageStartPos = new Vector2(r.ReadSingle(), r.ReadSingle());
            StageEndPos = new Vector2(r.ReadSingle(), r.ReadSingle());
            HarpoonEndPos = new Vector2(r.ReadSingle(), r.ReadSingle());
            SlashIndex = r.ReadInt32();
            OriginZone = r.ReadByte();
            comboHitDealt = r.ReadBoolean();
            LastThrowTick = r.ReadInt64();
            LastCatchTick = r.ReadInt64();
            LastSlashTick = r.ReadInt64();
            LastRendSpaceCutTick = r.ReadInt64();
            LastRendSpaceTick = r.ReadInt64();
            LastRendSpaceVictimId = r.ReadInt32();
            LastRendSpaceLethal = r.ReadBoolean();
            LastRendSpacePos = new Vector2(r.ReadSingle(), r.ReadSingle());
            LastRendSpaceDir = new Vector2(r.ReadSingle(), r.ReadSingle());

            if (stageByte > (byte)VespaComboStage.RendSpaceHold
                || !(StageRemaining >= 0f && StageRemaining <= 30f)
                || !(StageDuration >= 0f && StageDuration <= 30f)
                || ActiveProjectileId < -1
                || VictimId < -1 || (VictimId >= 0 && sim.GetUnit(VictimId) == null)
                || !Simulation.IsFinite(VictimAnchor)
                || !Simulation.IsFinite(ThrowDirection)
                || !Simulation.IsFinite(StageStartPos)
                || !Simulation.IsFinite(StageEndPos)
                || !Simulation.IsFinite(HarpoonEndPos)
                || SlashIndex < 0 || SlashIndex > 16
                || LastThrowTick < -1 || LastThrowTick > sim.Tick
                || LastCatchTick < -1 || LastCatchTick > sim.Tick
                || LastSlashTick < -1 || LastSlashTick > sim.Tick
                || LastRendSpaceCutTick < -1 || LastRendSpaceCutTick > sim.Tick
                || LastRendSpaceTick < -1 || LastRendSpaceTick > sim.Tick
                || LastRendSpaceVictimId < -1 || (LastRendSpaceVictimId >= 0 && sim.GetUnit(LastRendSpaceVictimId) == null)
                || !Simulation.IsFinite(LastRendSpacePos)
                || !Simulation.IsFinite(LastRendSpaceDir))
                throw new InvalidDataException("Bad VespaCombo state.");

            Stage = (VespaComboStage)stageByte;
            if (ThrowDirection.LengthSquared() > 1e-6f) ThrowDirection = Vector2.Normalize(ThrowDirection);
            if (LastRendSpaceDir.LengthSquared() > 1e-6f) LastRendSpaceDir = Vector2.Normalize(LastRendSpaceDir);
        }

        internal override void ResetSnapshotState()
        {
            Stage = VespaComboStage.None;
            StageRemaining = 0f;
            StageDuration = 0f;
            ActiveProjectileId = -1;
            VictimId = -1;
            VictimAnchor = default;
            ThrowDirection = default;
            StageStartPos = default;
            StageEndPos = default;
            HarpoonEndPos = default;
            SlashIndex = 0;
            OriginZone = 0;
            comboHitDealt = false;
            LastThrowTick = -1;
            LastCatchTick = -1;
            LastSlashTick = -1;
            LastRendSpaceCutTick = -1;
            LastRendSpaceTick = -1;
            LastRendSpaceVictimId = -1;
            LastRendSpaceLethal = false;
            LastRendSpacePos = default;
            LastRendSpaceDir = default;
        }

        internal override void ValidateSnapshotState(Unit caster)
        {
            if (Active && !caster.IsAlive)
                throw new InvalidDataException("Active VespaCombo on dead caster.");
            if (Stage == VespaComboStage.Windup != (caster.Casting == this))
                throw new InvalidDataException("VespaCombo Windup stage does not match caster.Casting.");
        }
    }

    /// <summary>
    /// Unpurgable combo stun-hold pinning the victim in place during <see cref="VespaCombo"/> slashes
    /// until the Rend Space finisher lands or the combo ends.
    /// </summary>
    public sealed class VespaComboHoldModifier : Modifier
    {
        public int SourceUnitId { get; internal set; } = -1;

        public override bool Stuns => true;
        public override bool BlocksActions => true;
        public override bool Anchors => true;
        public override float MoveSpeedAbsolute => 0f;
        internal override int DamageRecapAbilityIndex(Unit caster) =>
            caster != null && caster.FindAbility<VespaCombo>() is Ability ab ? caster.abilities.IndexOf(ab) : -1;

        public static VespaComboHoldModifier Of(Unit target, int sourceUnitId = -1)
        {
            if (target == null) return null;
            for (int i = 0; i < target.modifiers.Count; i++)
            {
                if (target.modifiers[i] is VespaComboHoldModifier h
                    && (sourceUnitId < 0 || h.SourceUnitId == sourceUnitId))
                    return h;
            }
            return null;
        }

        internal override void Write(BinaryWriter w) => w.Write(SourceUnitId);

        internal override void Read(BinaryReader r)
        {
            SourceUnitId = r.ReadInt32();
            if (SourceUnitId < -1) throw new InvalidDataException("Bad VespaComboHoldModifier.");
        }
    }
}
