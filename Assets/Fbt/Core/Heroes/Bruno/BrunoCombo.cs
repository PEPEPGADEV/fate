using System;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    public enum BrunoComboStage : byte
    {
        None = 0,
        StandDash = 1,
        StandRush = 2,
        Launching = 3,
        Approach = 4,
        DuoBeatdown = 5,
        TrioBeatdown = 6,
        Outro = 7,
    }

    /// <summary>
    /// Bruno G combo (bruno_combo — «ВРАГ?!» / Passione Gang Beatdown): requires <see cref="ItemId.BrunoRelic"/>
    /// in round matches and is once per round. Sticky Fingers surges forward in a LVL 4 Stand dash. On contacting
    /// an enemy hero (or active Master), Sticky Fingers locks them in place for a brief (<= 1.5 s) close-quarters
    /// Stand Rush before blasting them far away onto clear ground, where Mista, Narancia, and Abbacchio step in for
    /// the gang beatdown.
    /// </summary>
    public sealed class BrunoCombo : Ability
    {
        public const string Name = "bruno_combo";

        public const int CueLaunch = 1;
        public const int CueVictimLand = 2;
        public const int CueApproachStart = 3;
        public const int CueStompMista = 4;
        public const int CueStompNarancia = 5;
        public const int CueAbbacchioJoin = 6;
        public const int CueStompAbbacchio = 7;
        public const int CueFinisher = 8;
        public const int CueDashStart = 9;
        public const int CueRushStart = 10;
        public const int CueRushHit = 11;
        public const int CueRushLaunchWindup = 12;
        public const int CueClash = 13;

        const float StandDashStartOffset = 36f;

        // Rhythmic kick timings (seconds within each beatdown stage) and kicker tag:
        // 0 = Mista, 1 = Narancia, 2 = Abbacchio.
        // DuoBeatdown starts slow and deliberate while Abbacchio turns around and strolls in.
        static readonly (float Time, byte Kicker)[] DuoSchedule =
        {
            (0.15f, 0), // Mista slow stomp 1
            (0.74f, 1), // Narancia slow axe-kick 1
            (1.32f, 0), // Mista slow stomp 2
            (1.88f, 1), // Narancia slow front-kick
        };

        // TrioBeatdown kicks accelerate from Abbacchio's fast 3-kick entry into a relentless JoJo flurry.
        static readonly (float Time, byte Kicker)[] TrioSchedule =
        {
            (0.12f, 2), // Abbacchio fast 3-kick combo hit 1
            (0.36f, 0), // Mista stomp
            (0.56f, 2), // Abbacchio fast 3-kick combo hit 2
            (0.71f, 2), // Abbacchio fast 3-kick combo hit 3
            (0.89f, 1), // Narancia axe-kick
            (1.08f, 0), // Mista stomp
            (1.24f, 2), // Abbacchio fast heavy kick
            (1.41f, 1), // Narancia front-kick
            (1.57f, 0), // Mista stomp
            (1.71f, 2), // Abbacchio 2nd fast combo hit 1
            (1.86f, 1), // Narancia axe-kick
            (1.99f, 0), // Mista stomp
            (2.11f, 2), // Abbacchio 2nd fast combo hit 2
            (2.23f, 1), // Narancia front-kick
            (2.34f, 2), // Abbacchio 2nd fast combo hit 3
            (2.45f, 0), // Mista stomp
            (2.55f, 1), // Narancia axe-kick
            (2.65f, 2), // Abbacchio rapid kick
            (2.74f, 0), // Mista stomp
        };

        public int CombatLevel { get; set; } = 4;
        public float DashDistance { get; private set; } = 780f;
        public float DashSpeed { get; private set; } = 2450f;
        public float HitRadius { get; private set; } = 105f;
        public float ForwardRadius { get; private set; } = 70f;
        public float CollisionRadius { get; private set; } = 95f;
        public float RushBarrageDuration { get; private set; } = 1.18f;
        public int RushHitCount { get; private set; } = 10;
        public float RushHitDamageMultiplier { get; private set; } = 0.16f;
        public float RushFinisherWindup { get; private set; } = 0.22f;
        public float StandOffsetFromVictim { get; private set; } = 72f;
        public float LaunchDistance { get; private set; } = 950f;
        public float LaunchHeight { get; private set; } = 260f;
        public float LaunchDuration { get; private set; } = 0.72f;
        public float ApproachDuration { get; private set; } = 1.55f;
        public float DuoDuration { get; private set; } = 2.20f;
        public float TrioDuration { get; private set; } = 2.85f;
        public float OutroDuration { get; private set; } = 0.65f;
        public float LaunchDamageMultiplier { get; private set; } = 1.00f;
        public float KickDamageMultiplier { get; private set; } = 0.24f;
        public float FinisherDamageMultiplier { get; private set; } = 2.88f;
        public float PostStunDuration { get; private set; } = 0.55f;

        public BrunoComboStage Stage { get; private set; }
        public int VictimId { get; private set; } = -1;
        public float StageElapsed { get; private set; }
        public float TotalElapsed { get; private set; }
        public Vector2 LaunchStartPos { get; private set; }
        public Vector2 LandPos { get; private set; }
        public Vector2 LaunchDir { get; private set; } = Vector2.UnitX;
        public int NextKickIndex { get; private set; }
        public int RushHitsDone { get; private set; }
        public bool LaunchWindupEmitted { get; private set; }
        public bool UsedThisRound { get; internal set; }

        public float RushTotalDuration => RushBarrageDuration + RushFinisherWindup;
        public bool Active => Stage != BrunoComboStage.None;
        public bool IsControllingStand =>
            Stage == BrunoComboStage.StandDash
            || Stage == BrunoComboStage.StandRush
            || (Stage == BrunoComboStage.Launching && StageElapsed < 0.25f);
        public bool IsVictimHeld =>
            VictimId >= 0 && (Stage == BrunoComboStage.StandRush
                || Stage == BrunoComboStage.Launching
                || Stage == BrunoComboStage.Approach
                || Stage == BrunoComboStage.DuoBeatdown
                || Stage == BrunoComboStage.TrioBeatdown);

        public static BrunoCombo Of(Unit unit) => unit?.FindAbility<BrunoCombo>();

        public static BrunoCombo FromData()
        {
            var kv = HeroData.Ability(Name);
            var v = Kv1.Block(kv, "AbilityValues");
            float F(string key, float def) => Kv1.Float(v, key, def);
            float windup = Math.Clamp(F("rush_finisher_windup", 0.22f), 0.10f, 0.30f);
            float barrage = Math.Clamp(F("rush_barrage_duration", 1.18f), 0.30f, Math.Max(0.30f, 1.50f - windup));
            return new BrunoCombo
            {
                CombatLevel = Math.Max(1, (int)Kv1.Float(kv, "CombatLevel", 4f)),
                CastTime = Math.Max(0.02f, F("custom_cast_time", 0.16f)),
                Cooldown = Math.Max(1f, F("custom_cooldown", 240.0f)),
                DashDistance = Math.Clamp(F("dash_distance", 780f), 200f, 1400f),
                DashSpeed = Math.Clamp(F("dash_speed", 2450f), 800f, 5000f),
                HitRadius = Math.Clamp(F("hit_radius", 105f), 45f, 220f),
                ForwardRadius = Math.Clamp(F("forward_radius", 70f), 0f, 180f),
                CollisionRadius = Math.Clamp(F("collision_radius", 95f), 45f, 200f),
                RushBarrageDuration = barrage,
                RushHitCount = Math.Clamp((int)F("rush_hit_count", 10f), 2, 24),
                RushHitDamageMultiplier = Math.Max(0f, F("rush_hit_damage_multiplier", 0.16f)),
                RushFinisherWindup = windup,
                StandOffsetFromVictim = Math.Clamp(F("stand_offset_from_victim", 72f), 45f, 130f),
                LaunchDistance = Math.Max(300f, F("launch_distance", 950f)),
                LaunchHeight = Math.Max(60f, F("launch_height", 260f)),
                LaunchDuration = Math.Max(0.20f, F("launch_duration", 0.72f)),
                ApproachDuration = Math.Max(0.30f, F("approach_duration", 1.55f)),
                DuoDuration = Math.Max(0.50f, F("duo_duration", 2.20f)),
                TrioDuration = Math.Max(0.80f, F("trio_duration", 2.85f)),
                OutroDuration = Math.Max(0.20f, F("outro_duration", 0.65f)),
                LaunchDamageMultiplier = Math.Max(0f, F("launch_damage_multiplier", 1.00f)),
                KickDamageMultiplier = Math.Max(0f, F("kick_damage_multiplier", 0.24f)),
                FinisherDamageMultiplier = Math.Max(0f, F("finisher_damage_multiplier", 2.88f)),
                PostStunDuration = Math.Max(0f, F("post_stun_duration", 0.55f)),
            };
        }

        public override int BaseCombatLevel => CombatLevel;
        public override int EffectiveCombatLevel(Unit caster) => Simulation.BoostCombatLevel(caster, CombatLevel);
        public override DamageKind DamageKind => DamageKind.Magical;
        public override bool IsCombo => true;
        public override bool AimOnHudClick => true;
        public override float RangeHint => DashDistance + StandDashStartOffset;
        internal override bool AffectsUnitHeight => true;

        public override float ActiveWindowFraction(Simulation sim, Unit caster, out float remainingSeconds)
        {
            if (Stage == BrunoComboStage.StandRush)
            {
                float total = RushTotalDuration;
                remainingSeconds = Math.Max(0f, total - StageElapsed);
                return total > 0f ? Math.Clamp(remainingSeconds / total, 0f, 1f) : -1f;
            }
            remainingSeconds = 0f;
            return -1f;
        }

        public override bool IsLocked(Simulation sim, Unit caster) =>
            sim != null && sim.Rounds.Enabled && (caster == null || !caster.HasItem(ItemId.BrunoRelic));

        public override bool IsExhausted(Simulation sim, Unit caster) =>
            UsedThisRound && !Active && (sim == null || !sim.Wtf);

        protected internal override bool CanCast(Simulation sim, Unit caster)
        {
            if (Active) return false;
            if (sim.Rounds.Enabled && (!caster.HasItem(ItemId.BrunoRelic) || (UsedThisRound && !sim.Wtf))) return false;
            var q = BrunoQ.Of(caster);
            if (q != null && q.Phase != BrunoQPhase.None) return false;
            var d = BrunoD.Of(caster);
            if (d != null && d.Phase != BrunoZipperPhase.None && d.Phase != BrunoZipperPhase.Approaching)
                return false;
            var w = BrunoW.Of(caster);
            if (w != null && w.Phase != BrunoWPhase.None && w.Phase != BrunoWPhase.Approaching)
                return false;
            if (BrunoE.Of(caster)?.IsDashing == true) return false;
            var r = BrunoR.Of(caster);
            if (r != null && r.Phase != BrunoRPhase.None) return false;
            var t = BrunoT.Of(caster);
            if (t != null && t.Phase != BrunoTPhase.None) return false;
            var arr = BrunoTArrivederci.Of(caster);
            if (arr != null && arr.Phase != BrunoArrivederciPhase.None) return false;
            if (BrunoStandBarrier.IsHolding(caster)) return false;
            var standCtrl = BrunoStandController.Of(caster);
            if (standCtrl != null && standCtrl.IsStandStunned(sim)) return false;
            return true;
        }

        protected internal override bool CanCompleteCast(Simulation sim, Unit caster, CastTarget target)
        {
            var standCtrl = BrunoStandController.Of(caster);
            return standCtrl == null || !standCtrl.IsStandStunned(sim);
        }

        internal override bool BlocksActions(Unit caster) => IsControllingStand;
        internal override bool BlocksOrder(Unit caster, Order order) =>
            IsControllingStand && order.Kind != OrderKind.Aim;
        internal override bool IsComboProtectedActive(Unit caster) =>
            Stage == BrunoComboStage.StandRush || (Stage == BrunoComboStage.Launching && StageElapsed < 0.25f);
        internal override bool IgnoresStunDuringActive(Unit caster) =>
            Stage == BrunoComboStage.StandRush || (Stage == BrunoComboStage.Launching && StageElapsed < 0.25f);
        internal override bool IsComboAnchoredActive(Unit caster) =>
            (caster != null && caster.IsAlive && caster.Casting == this)
            || IsControllingStand;
        internal override bool BlocksTargetKnockback(Unit owner, Unit target) =>
            IsVictimHeld && target != null && target.Id == VictimId;

        internal override float UnitHeight(Simulation sim, Unit owner, Unit unit)
        {
            if (unit == null || unit.Id != VictimId) return 0f;
            if (Stage == BrunoComboStage.Launching)
            {
                float t = Math.Clamp(StageElapsed / Math.Max(0.05f, LaunchDuration), 0f, 1f);
                return LaunchHeight * MathF.Sin(t * MathF.PI);
            }
            return 0f;
        }

        protected internal override void OnCastStart(Simulation sim, Unit caster)
        {
            var d = BrunoD.Of(caster);
            if (d != null && d.Phase == BrunoZipperPhase.Approaching)
                d.CancelActive(sim, caster);

            var aimPt = caster.CastTarget.Unit != null ? caster.CastTarget.Unit.Position : caster.CastTarget.Point;
            var dir = Simulation.SafeDirection(caster.Position, aimPt, caster.Facing, out _);
            Simulation.Face(caster, dir, instant: true);
            caster.MoveTarget = null;

            var standCtrl = BrunoStandController.Of(caster);
            if (standCtrl != null)
            {
                var startPos = ComputeDashStartSpot(sim, caster, standCtrl, dir);
                float hold = Math.Max(0.32f, CastTimeFor(caster) + 0.18f);
                standCtrl.SummonOrCommandStand(sim, caster, startPos, dir,
                    BrunoStandAction.ComboDash, actionDuration: hold, holdDuration: hold);
            }
        }

        protected internal override void OnCastInterrupted(Simulation sim, Unit caster)
        {
            var stand = BrunoStandController.Of(caster)?.GetActiveStand(sim);
            if (stand != null && BrunoStandCore.Of(stand) is BrunoStandCore core
                && core.Action == BrunoStandAction.ComboDash)
                core.SetAction(BrunoStandAction.Idle, 0f, default);
        }

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            var d = BrunoD.Of(caster);
            if (d != null && d.Phase == BrunoZipperPhase.Approaching)
                d.CancelActive(sim, caster);

            var aimPt = target.Unit != null ? target.Unit.Position : target.Point;
            var dir = Simulation.SafeDirection(caster.Position, aimPt, caster.Facing, out _);
            Simulation.Face(caster, dir, instant: true);
            caster.MoveTarget = null;

            var standCtrl = BrunoStandController.Of(caster);
            if (standCtrl == null || standCtrl.IsStandStunned(sim))
            {
                CooldownRemaining = 0f;
                return;
            }

            var startPos = ComputeDashStartSpot(sim, caster, standCtrl, dir);
            float dashDur = DashDistance / Math.Max(200f, DashSpeed);
            var stand = standCtrl.SummonOrCommandStand(sim, caster, startPos, dir,
                BrunoStandAction.ComboDash, actionDuration: dashDur + 0.18f, holdDuration: 0f);
            if (stand == null || Simulation.IsEffectivelyStunned(stand))
                return;

            var standCore = BrunoStandCore.Of(stand);
            if (standCore == null) return;

            if (Vector2.DistanceSquared(stand.Position, startPos) > 64f * 64f)
                stand.LastTeleportTick = sim.Tick;
            stand.Position = startPos;
            for (int h = 0; h < stand.history.Length; h++) stand.history[h] = startPos;
            stand.Knockback = null;
            stand.MoveTarget = null;
            Simulation.Face(stand, dir, instant: true);

            standCtrl.Returning = false;
            standCtrl.AnchorOverrideRemaining = 0f;
            standCtrl.ActiveRemaining = Math.Max(standCtrl.ActiveRemaining, dashDur + 2.5f);

            int lvl = Simulation.BoostCombatLevel(caster, CombatLevel, out int clampDelta);
            var rawDest = startPos + dir * DashDistance;
            var dp = new DashParams
            {
                Duration = dashDur + 0.10f,
                HitRadius = HitRadius,
                ForwardRadius = ForwardRadius,
                FrontOnly = false,
                CollisionRadius = CollisionRadius,
                Level = lvl,
                LevelClampDelta = (sbyte)clampDelta,
                StopOnHit = false,
                KeepFacing = true,
                TerrainMode = DashTerrainMode.Stop,
            };

            Stage = BrunoComboStage.StandDash;
            VictimId = -1;
            StageElapsed = 0f;
            TotalElapsed = 0f;
            LaunchStartPos = startPos;
            LandPos = startPos;
            LaunchDir = dir;
            NextKickIndex = 0;
            RushHitsDone = 0;
            LaunchWindupEmitted = false;

            sim.StartDash(stand, standCore, rawDest, DashSpeed, dp);
            EmitCue(sim, caster, CueDashStart, startPos);

            if (stand.Dash == null)
            {
                if (!TryPointBlankContact(sim, caster, stand, dir, lvl, clampDelta))
                {
                    End(sim, caster);
                    if (standCore.Action == BrunoStandAction.ComboDash)
                        standCore.SetAction(BrunoStandAction.Idle, 0f, default);
                }
            }
        }

        internal float EstimateStandDashHitDamage(Simulation sim, Unit owner, Unit stand, DashState dash, Unit target)
        {
            if (sim == null || owner == null || target == null) return 0f;
            float estTotal = owner.Agility * (RushHitDamageMultiplier * Math.Max(1, RushHitCount)
                + LaunchDamageMultiplier + FinisherDamageMultiplier
                + KickDamageMultiplier * (DuoSchedule.Length + TrioSchedule.Length));
            return sim.EstimateHitDamage(owner, target, estTotal, magical: true);
        }

        internal void OnStandDashHit(Simulation sim, Unit owner, Unit stand, Unit target)
        {
            if (Stage != BrunoComboStage.StandDash || sim == null || owner == null || !owner.IsAlive
                || stand == null || target == null || !target.IsAlive)
                return;
            if (target == owner || target == stand) return;
            if (stand.Dash?.Parried == true && target.Team == owner.Team) return;

            var victim = target.SharesOwnerHealth ? sim.GetHero(target) : target;
            if (victim == null || victim == owner || !IsValidVictim(owner, victim) || !sim.CanAffect(owner, victim, isDirect: true))
                return;

            StartStandRush(sim, owner, stand, victim);
        }

        internal void OnStandDashFinish(Simulation sim, Unit owner, Unit stand, DashState dash, DashEnd reason)
        {
            if (Stage != BrunoComboStage.StandDash) return;

            if (reason == DashEnd.Collide && owner != null && stand != null)
                EmitCue(sim, owner, CueClash, stand.Position);

            End(sim, owner);

            if (stand != null && stand.IsAlive && !Simulation.IsEffectivelyStunned(stand))
            {
                var core = BrunoStandCore.Of(stand);
                if (core != null && core.Action == BrunoStandAction.ComboDash)
                    core.SetAction(BrunoStandAction.Idle, 0f, default);
                var ctrl = BrunoStandController.Of(owner);
                if (ctrl != null)
                    ctrl.AnchorOverrideRemaining = 0f;
            }
        }

        bool TryPointBlankContact(Simulation sim, Unit owner, Unit stand, Vector2 dir, int lvl, int clampDelta)
        {
            float reach = HitRadius + ForwardRadius + Simulation.HullRadius;
            float reachSq = reach * reach;
            Unit best = null;
            float bestDistSq = float.PositiveInfinity;

            for (int i = 0; i < sim.Units.Count; i++)
            {
                var u = sim.Units[i];
                if (u == owner || u == stand || !IsValidVictim(owner, u) || !sim.CanAffect(owner, u, isDirect: true))
                    continue;
                var seen = sim.SeenPosition(owner, u);
                float d2 = Vector2.DistanceSquared(stand.Position, seen);
                if (d2 > reachSq || d2 >= bestDistSq) continue;
                best = u;
                bestDistSq = d2;
            }
            if (best == null) return false;

            if (best.Dash is DashState td && (td.Params.Level > 0 || td.Params.ClashesAtZeroLevel)
                && td.PendingEnd == null && best.IsAlive && !Simulation.IsEffectivelyStunned(best) && !best.IsHiddenFromMap)
            {
                int atkLvl = Simulation.BoostLevelAgainst(stand, best, lvl, clampDelta, minLevel: 1);
                int defLvl = Simulation.BoostLevelAgainst(best, stand, td.Params.Level, td.Params.LevelClampDelta, minLevel: td.Params.ClashesAtZeroLevel ? 0 : 1);
                if (defLvl >= atkLvl)
                {
                    bool equal = defLvl == atkLvl;
                    sim.EmitEvent(stand.Id, equal ? SimEventKind.AttackClash : SimEventKind.DefensePierced);
                    if (equal && best.Dash == td)
                    {
                        sim.EndDash(best, DashEnd.Collide);
                        sim.EmitEvent(best.Id, SimEventKind.AttackClash);
                    }
                    EmitCue(sim, owner, CueClash, stand.Position);
                    return false;
                }
            }

            var seenBest = sim.SeenPosition(owner, best);
            var strikeDir = Simulation.SafeDirection(owner.Position, seenBest, dir, out _);
            var def = sim.ResolveDefense(best, lvl, strikeDir, stand.Position, canParry: false, out _, seenBest,
                blockedDamage: EstimateStandDashHitDamage(sim, owner, stand, null, best),
                attackerAbility: this, attacker: owner, attackLevelClampDelta: clampDelta);
            if (def == DefenseResult.Blocked || def == DefenseResult.Parried)
                return false;

            StartStandRush(sim, owner, stand, best);
            return Stage == BrunoComboStage.StandRush;
        }

        void StartStandRush(Simulation sim, Unit owner, Unit stand, Unit victim)
        {
            // Flip stage BEFORE EndDash so OnStandDashFinish treats this as a hit rather than a whiff.
            Stage = BrunoComboStage.StandRush;
            if (stand.Dash != null)
                sim.EndDash(stand, DashEnd.Hit);

            if (sim.Rounds.Enabled && !sim.Wtf) UsedThisRound = true;

            // G combo privilege: end enemy active combos cleanly before holding and rushing.
            sim.ForceEndHeroCombos(victim);
            victim.MoveTarget = null;
            victim.Knockback = null;
            victim.AttackWardId = -1;
            victim.AttackSwingRemaining = 0f;
            sim.CancelCast(victim, startCooldown: false);
            sim.EndDash(victim, DashEnd.Interrupted);

            var dir = Vector2.DistanceSquared(owner.Position, victim.Position) > 16f * 16f
                ? Simulation.SafeDirection(owner.Position, victim.Position, LaunchDir, out _)
                : LaunchDir;
            LaunchDir = dir;

            var startPos = sim.Nav != null && sim.Nav.IsLoaded ? sim.SettleOnNav(victim.Position) : victim.Position;
            victim.Position = startPos;
            Simulation.Face(owner, dir, instant: true);
            Simulation.Face(stand, dir, instant: true);
            Simulation.Face(victim, -dir, instant: true);

            VictimId = victim.Id;
            StageElapsed = 0f;
            TotalElapsed = 0f;
            LaunchStartPos = startPos;
            LandPos = ComputeLandingPoint(sim, startPos, dir, LaunchDistance);
            NextKickIndex = 0;
            RushHitsDone = 1;
            LaunchWindupEmitted = false;

            var standCtrl = BrunoStandController.Of(owner);
            if (standCtrl != null)
            {
                var rushSpot = ComputeStandRushSpot(sim, startPos, dir);
                stand.Position = rushSpot;
                stand.Knockback = null;
                stand.MoveTarget = null;
                standCtrl.Returning = false;
                standCtrl.AnchorPosition = rushSpot;
                standCtrl.AnchorFacing = dir;
                standCtrl.AnchorOverrideRemaining = RushTotalDuration + 0.35f;
                standCtrl.ActiveRemaining = Math.Max(standCtrl.ActiveRemaining, RushTotalDuration + 1.8f);
                BrunoStandCore.Of(stand)?.SetAction(BrunoStandAction.ComboRushBarrage, RushBarrageDuration + 0.25f, startPos);
            }

            float totalHold = RushTotalDuration + LaunchDuration + ApproachDuration + DuoDuration + TrioDuration + PostStunDuration;
            if (sim.IsAuthority)
            {
                using (sim.BeginAbilityDamageScope(owner, this))
                {
                    sim.ApplyModifier<StunModifier>(victim, owner, totalHold, isDirect: true);
                    ApplyNonLethalRushDamage(sim, owner, victim, owner.Agility * RushHitDamageMultiplier);
                }
            }

            EmitCue(sim, owner, CueRushStart, startPos);
        }

        internal override void StepWhileDead(Simulation sim, Unit caster, float dt) => StepAbility(sim, caster, dt, 0f);

        internal override void StepAbility(Simulation sim, Unit caster, float dt, float cdDt)
        {
            if (!Active) return;

            StageElapsed += dt;
            TotalElapsed += dt;

            if (Stage == BrunoComboStage.Outro)
            {
                if (StageElapsed >= OutroDuration) End(sim, caster);
                return;
            }

            if (Stage == BrunoComboStage.StandDash)
            {
                StepStandDash(sim, caster);
                return;
            }

            var victim = VictimId >= 0 ? sim.GetUnit(VictimId) : null;
            if (victim == null || !victim.IsAlive)
            {
                if (Stage == BrunoComboStage.StandRush)
                    End(sim, caster);
                else
                    EnterOutro(sim, caster);
                return;
            }

            switch (Stage)
            {
                case BrunoComboStage.StandRush:
                    StepStandRush(sim, caster, victim);
                    break;
                case BrunoComboStage.Launching:
                    StepLaunching(sim, caster, victim);
                    break;
                case BrunoComboStage.Approach:
                    KeepVictimGrounded(victim);
                    if (StageElapsed >= ApproachDuration)
                    {
                        Stage = BrunoComboStage.DuoBeatdown;
                        StageElapsed = 0f;
                        NextKickIndex = 0;
                    }
                    break;
                case BrunoComboStage.DuoBeatdown:
                    KeepVictimGrounded(victim);
                    StepKickSchedule(sim, caster, victim, DuoSchedule);
                    if (Stage == BrunoComboStage.DuoBeatdown && StageElapsed >= DuoDuration)
                    {
                        Stage = BrunoComboStage.TrioBeatdown;
                        StageElapsed = 0f;
                        NextKickIndex = 0;
                        EmitCue(sim, caster, CueAbbacchioJoin, LandPos);
                    }
                    break;
                case BrunoComboStage.TrioBeatdown:
                    KeepVictimGrounded(victim);
                    StepKickSchedule(sim, caster, victim, TrioSchedule);
                    if (Stage == BrunoComboStage.TrioBeatdown && StageElapsed >= TrioDuration)
                    {
                        if (sim.IsAuthority)
                        {
                            float finDmg = caster.Agility * FinisherDamageMultiplier;
                            if (finDmg > 0f)
                                sim.ApplyMagicalDamage(caster, victim, finDmg, isDirect: true);
                            if (victim.IsAlive && PostStunDuration > 0f)
                                sim.ApplyModifier<StunModifier>(victim, caster, PostStunDuration, isDirect: true);
                        }
                        EmitCue(sim, caster, CueFinisher, LandPos);
                        EnterOutro(sim, caster);
                    }
                    break;
            }
        }

        void StepStandDash(Simulation sim, Unit caster)
        {
            if (caster == null || !caster.IsAlive || caster.IsHiddenFromMap)
            {
                End(sim, caster);
                return;
            }
            var standCtrl = BrunoStandController.Of(caster);
            var stand = standCtrl?.GetActiveStand(sim);
            if (stand == null || !stand.IsAlive || Simulation.IsEffectivelyStunned(stand) || stand.Dash == null)
            {
                End(sim, caster);
                return;
            }
            Simulation.Face(caster, LaunchDir, instant: true);
            caster.MoveTarget = null;
            standCtrl.ActiveRemaining = Math.Max(standCtrl.ActiveRemaining, 1.8f);
            var core = BrunoStandCore.Of(stand);
            if (core != null && (core.Action != BrunoStandAction.ComboDash || core.ActionRemaining < 0.20f))
                core.SetAction(BrunoStandAction.ComboDash, 0.30f, stand.Position);
        }

        void StepStandRush(Simulation sim, Unit caster, Unit victim)
        {
            if (caster == null || !caster.IsAlive)
            {
                End(sim, caster);
                return;
            }

            victim.Position = LaunchStartPos;
            victim.MoveTarget = null;
            victim.Knockback = null;
            Simulation.Face(victim, -LaunchDir, instant: true);
            Simulation.Face(caster, LaunchDir, instant: true);
            caster.MoveTarget = null;

            var standCtrl = BrunoStandController.Of(caster);
            var stand = standCtrl?.GetActiveStand(sim);
            bool inWindup = StageElapsed >= RushBarrageDuration;
            if (stand != null && standCtrl != null)
            {
                var rushSpot = ComputeStandRushSpot(sim, LaunchStartPos, LaunchDir);
                standCtrl.Returning = false;
                standCtrl.AnchorPosition = rushSpot;
                standCtrl.AnchorFacing = LaunchDir;
                standCtrl.AnchorOverrideRemaining = Math.Max(standCtrl.AnchorOverrideRemaining, 0.28f);
                standCtrl.ActiveRemaining = Math.Max(standCtrl.ActiveRemaining, 1.8f);
                Simulation.Face(stand, LaunchDir, instant: true);
                var wantAct = inWindup ? BrunoStandAction.ComboRushLaunch : BrunoStandAction.ComboRushBarrage;
                var core = BrunoStandCore.Of(stand);
                if (core != null && core.Action != wantAct)
                    core.SetAction(wantAct, 0.45f, LaunchStartPos);
            }

            int totalHits = Math.Max(2, RushHitCount);
            while (RushHitsDone < totalHits)
            {
                float hitTime = (RushHitsDone / (float)totalHits) * RushBarrageDuration;
                if (StageElapsed < hitTime) break;
                RushHitsDone++;

                if (sim.IsAuthority && victim.IsAlive && RushHitDamageMultiplier > 0f)
                    ApplyNonLethalRushDamage(sim, caster, victim, caster.Agility * RushHitDamageMultiplier);
                EmitCue(sim, caster, CueRushHit, LaunchStartPos);
            }

            if (!LaunchWindupEmitted && inWindup)
            {
                LaunchWindupEmitted = true;
                if (stand != null && standCtrl != null)
                {
                    standCtrl.AnchorOverrideRemaining = Math.Max(standCtrl.AnchorOverrideRemaining, RushFinisherWindup + 0.28f);
                    standCtrl.ActiveRemaining = Math.Max(standCtrl.ActiveRemaining, RushFinisherWindup + 1.5f);
                    BrunoStandCore.Of(stand)?.SetAction(BrunoStandAction.ComboRushLaunch, RushFinisherWindup + 0.24f, LaunchStartPos);
                }
                EmitCue(sim, caster, CueRushLaunchWindup, LaunchStartPos);
            }

            if (StageElapsed >= RushTotalDuration)
            {
                Stage = BrunoComboStage.Launching;
                StageElapsed = 0f;
                NextKickIndex = 0;
                if (sim.IsAuthority && victim.IsAlive && LaunchDamageMultiplier > 0f)
                    ApplyNonLethalRushDamage(sim, caster, victim, caster.Agility * LaunchDamageMultiplier);

                if (stand != null && standCtrl != null)
                {
                    standCtrl.AnchorOverrideRemaining = 0.24f;
                    standCtrl.ActiveRemaining = Math.Max(standCtrl.ActiveRemaining, 1.8f);
                    BrunoStandCore.Of(stand)?.SetAction(BrunoStandAction.ComboRushLaunch, 0.24f, LaunchStartPos);
                }
                EmitCue(sim, caster, CueLaunch, LaunchStartPos);
            }
        }

        void StepLaunching(Simulation sim, Unit caster, Unit victim)
        {
            float t = Math.Clamp(StageElapsed / Math.Max(0.05f, LaunchDuration), 0f, 1f);
            // Smooth ease-out horizontal travel with parabolic vertical arc (UnitHeight).
            float horiz = 1f - (1f - t) * (1f - t) * 0.25f - (1f - t) * 0.75f;
            victim.Position = Vector2.Lerp(LaunchStartPos, LandPos, horiz);
            victim.MoveTarget = null;
            victim.Knockback = null;

            if (t >= 1f)
            {
                victim.Position = LandPos;
                Stage = BrunoComboStage.Approach;
                StageElapsed = 0f;
                NextKickIndex = 0;
                EmitCue(sim, caster, CueVictimLand, LandPos);
                EmitCue(sim, caster, CueApproachStart, LandPos);
            }
        }

        void KeepVictimGrounded(Unit victim)
        {
            victim.Position = LandPos;
            victim.MoveTarget = null;
            victim.Knockback = null;
        }

        void StepKickSchedule(Simulation sim, Unit caster, Unit victim, (float Time, byte Kicker)[] schedule)
        {
            while (NextKickIndex < schedule.Length && StageElapsed >= schedule[NextKickIndex].Time)
            {
                byte kicker = schedule[NextKickIndex].Kicker;
                NextKickIndex++;
                int cue = kicker == 0 ? CueStompMista : kicker == 1 ? CueStompNarancia : CueStompAbbacchio;
                if (sim.IsAuthority)
                {
                    float dmg = caster.Agility * KickDamageMultiplier;
                    if (dmg > 0f)
                        sim.ApplyMagicalDamage(caster, victim, dmg, isDirect: true);
                }
                EmitCue(sim, caster, cue, LandPos);
                if (!victim.IsAlive)
                {
                    EmitCue(sim, caster, CueFinisher, LandPos);
                    EnterOutro(sim, caster);
                    return;
                }
            }
        }

        static void ApplyNonLethalRushDamage(Simulation sim, Unit caster, Unit victim, float rawDmg)
        {
            if (rawDmg <= 0f || victim.Health <= 1.5f) return;
            float est = sim.EstimateHitDamage(caster, victim, rawDmg, magical: true);
            float maxSafe = Math.Max(0f, victim.Health - 2f);
            if (est > maxSafe && est > 1e-4f)
                rawDmg *= (maxSafe / est) * 0.95f;
            if (rawDmg > 1e-3f)
                sim.ApplyMagicalDamage(caster, victim, rawDmg, isDirect: true);
        }

        void EnterOutro(Simulation sim, Unit caster)
        {
            Stage = BrunoComboStage.Outro;
            StageElapsed = 0f;
        }

        void End(Simulation sim, Unit caster)
        {
            var prevStage = Stage;
            int prevVictimId = VictimId;
            Stage = BrunoComboStage.None;
            VictimId = -1;
            StageElapsed = 0f;
            TotalElapsed = 0f;
            NextKickIndex = 0;
            RushHitsDone = 0;
            LaunchWindupEmitted = false;

            if (sim != null && prevVictimId >= 0 && prevStage != BrunoComboStage.None && prevStage != BrunoComboStage.Outro)
            {
                var victim = sim.GetUnit(prevVictimId);
                if (victim != null && victim.IsAlive)
                {
                    if (sim.IsAuthority)
                    {
                        for (int i = victim.modifiers.Count - 1; i >= 0; i--)
                            if (victim.modifiers[i] is StunModifier sm && (caster == null || sm.Caster == caster))
                                victim.modifiers.RemoveAt(i);
                    }
                    if (prevStage == BrunoComboStage.Launching)
                    {
                        victim.Position = sim.Nav != null && sim.Nav.IsLoaded
                            ? sim.FindClearSpace(victim, sim.SettleOnNav(victim.Position))
                            : sim.FindClearSpace(victim, victim.Position);
                    }
                }
            }

            if (caster != null && sim != null)
            {
                var stand = BrunoStandController.Of(caster)?.GetActiveStand(sim);
                if (stand != null)
                {
                    if (prevStage == BrunoComboStage.StandDash && stand.Dash != null)
                        sim.EndDash(stand, DashEnd.Interrupted);
                    var core = BrunoStandCore.Of(stand);
                    if (core != null && core.IsComboAction)
                        core.SetAction(BrunoStandAction.Idle, 0f, default);
                }
            }
        }

        static Vector2 ComputeDashStartSpot(Simulation sim, Unit caster, BrunoStandController ctrl, Vector2 dir)
        {
            var desired = caster.Position + dir * StandDashStartOffset;
            desired = ctrl.ClampToLeash(caster, desired);
            if (sim.Nav != null && sim.Nav.IsLoaded)
                desired = sim.ClampBlink(caster.Position, desired);
            return desired;
        }

        Vector2 ComputeStandRushSpot(Simulation sim, Vector2 victimPos, Vector2 dir)
        {
            var desired = victimPos - dir * StandOffsetFromVictim;
            if (sim.Nav != null && sim.Nav.IsLoaded)
                desired = sim.ClampBlink(victimPos, desired);
            return desired;
        }

        static bool IsValidVictim(Unit caster, Unit u) =>
            u != null && u.IsAlive && u.Id != caster.Id && u.Team != caster.Team
            && (u.Kind == UnitKind.Hero || (u.Kind == UnitKind.Master && u.MasterState == MasterState.Active))
            && !u.IsProtected && !u.IsHiddenFromMap && !u.IsComboProtected;

        static Vector2 ComputeLandingPoint(Simulation sim, Vector2 start, Vector2 dir, float dist)
        {
            var desired = start + dir * dist;
            if (sim.Nav == null || !sim.Nav.IsLoaded) return desired;

            if (!sim.Nav.TraceDashSegment(start, desired, out var safeEnd))
                desired = safeEnd;

            // Pull back slightly from obstacles so all 3 gang members have clear standing space around LandPos.
            var pos = desired;
            for (int step = 0; step < 6; step++)
            {
                if (IsOpenClearing(sim.Nav, pos, 115f)) return pos;
                pos -= dir * 90f;
                if (Vector2.DistanceSquared(pos, start) < 160f * 160f) break;
            }
            return sim.Nav.IsWalkablePoint(desired.X, desired.Y) ? desired : start;
        }

        static bool IsOpenClearing(MapNavGrid nav, Vector2 center, float radius)
        {
            if (!nav.IsWalkablePoint(center.X, center.Y)) return false;
            return nav.IsWalkablePoint(center.X + radius, center.Y)
                && nav.IsWalkablePoint(center.X - radius, center.Y)
                && nav.IsWalkablePoint(center.X, center.Y + radius)
                && nav.IsWalkablePoint(center.X, center.Y - radius);
        }

        void EmitCue(Simulation sim, Unit caster, int cue, Vector2 pos)
        {
            int idx = caster.abilities.IndexOf(this);
            if (idx >= 0) sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, idx, position: pos, secondaryId: cue);
        }

        internal override void CancelActive(Simulation sim, Unit caster) => End(sim, caster);
        internal override void ForceEndCombo(Simulation sim, Unit caster)
        {
            if (caster != null && caster.Casting == this) sim.CancelCast(caster, startCooldown: false);
            else End(sim, caster);
        }
        internal override void ResetRoundUsage() => UsedThisRound = false;
        internal override void OnOwnerKilled(Simulation sim, Unit owner)
        {
            if (Stage == BrunoComboStage.StandDash || Stage == BrunoComboStage.StandRush || Stage == BrunoComboStage.Launching)
                End(sim, owner);
        }
        internal override void OnRoundReset(Simulation sim, Unit caster) { ForceEndCombo(sim, caster); UsedThisRound = false; }

        internal override bool HasSnapshotState => Stage != BrunoComboStage.None || UsedThisRound;
        internal override void ResetSnapshotState()
        {
            Stage = BrunoComboStage.None;
            VictimId = -1;
            StageElapsed = TotalElapsed = 0f;
            LaunchStartPos = LandPos = default;
            LaunchDir = Vector2.UnitX;
            NextKickIndex = 0;
            RushHitsDone = 0;
            LaunchWindupEmitted = false;
            UsedThisRound = false;
        }

        internal override void WriteState(BinaryWriter w)
        {
            w.Write((byte)Stage);
            w.Write(VictimId);
            w.Write(StageElapsed);
            w.Write(TotalElapsed);
            w.Write(LaunchStartPos.X); w.Write(LaunchStartPos.Y);
            w.Write(LandPos.X); w.Write(LandPos.Y);
            w.Write(LaunchDir.X); w.Write(LaunchDir.Y);
            w.Write(NextKickIndex);
            w.Write(RushHitsDone);
            w.Write(LaunchWindupEmitted);
            w.Write(UsedThisRound);
        }

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            Stage = (BrunoComboStage)r.ReadByte();
            VictimId = r.ReadInt32();
            StageElapsed = r.ReadSingle();
            TotalElapsed = r.ReadSingle();
            LaunchStartPos = new Vector2(r.ReadSingle(), r.ReadSingle());
            LandPos = new Vector2(r.ReadSingle(), r.ReadSingle());
            LaunchDir = new Vector2(r.ReadSingle(), r.ReadSingle());
            NextKickIndex = r.ReadInt32();
            RushHitsDone = r.ReadInt32();
            LaunchWindupEmitted = r.ReadBoolean();
            UsedThisRound = r.ReadBoolean();
            if ((byte)Stage > (byte)BrunoComboStage.Outro
                || VictimId < -1 || VictimId >= sim.Units.Count
                || !(StageElapsed >= 0f && StageElapsed <= 15f)
                || !(TotalElapsed >= 0f && TotalElapsed <= 20f)
                || NextKickIndex < 0 || NextKickIndex > 32
                || RushHitsDone < 0 || RushHitsDone > 32
                || !Simulation.IsFinite(LaunchStartPos)
                || !Simulation.IsFinite(LandPos)
                || !Simulation.IsFinite(LaunchDir))
                throw new InvalidDataException("Bad BrunoCombo state.");
        }
    }
}
