using System;
using System.Collections.Generic;
using System.Numerics;

namespace Fbt.Core
{
    public enum ValencinaCervoStage : byte { None, Lunge, Open, Windup, Stance }

    // Sezionatura di Cervo: a lunge, then three hits on further D presses (rhythm), each stepping toward the target,
    // a double Tremor Burst on the last one and a low stance in which she can be punished.
    public sealed partial class ValencinaD : ITremorBurstListener
    {
        public const int CervoHits = 3;

        public float LungeDistance { get; private set; } = 400f;
        public float LungeSpeed { get; private set; } = 1400f;
        public float LungeHitRadius { get; private set; } = 110f;
        public float LungeCollisionRadius { get; private set; } = 100f;
        public float LungeDamageMultiplier { get; private set; } = 1f;
        /// <summary>Window of each hit in overheat; otherwise it is the scale (<see cref="ChainSeconds"/>).</summary>
        public float ChainWindow { get; private set; } = 1.5f;
        public float HitStep { get; private set; } = 120f;
        public float HitTurnDeg { get; private set; } = 30f;
        public float HitRadius { get; private set; } = 250f;
        public float HitAngle { get; private set; } = 200f;
        public int FinalHitLevel { get; private set; } = 2;
        public float StanceDuration { get; private set; } = 0.35f;
        public float BurstMaxStun { get; private set; } = 2f;
        public float BurstMinGap { get; private set; } = 0.2f;
        /// <summary>The Bursts of the last hit also set off Scorch. Other skills have their own flag (<see cref="ValencinaPass.Scorch"/>).</summary>
        public bool CervoScorch { get; private set; }
        public float ScorchDamagePerBurn { get; private set; } = 12f;
        public int ScorchBurnStacks { get; private set; } = 1;
        readonly float[] hitDamage = { 1f, 1f, 1.5f };
        readonly float[] hitWindup = { 0.14f, 0.14f, 0.2f };
        readonly float[] hitZoneStart = { 0.25f, 0.31f, 0.39f };

        public ValencinaCervoStage Stage { get; internal set; }
        /// <summary>Cervo hit waiting for a press or being struck, 1..<see cref="CervoHits"/> (0 during the lunge).</summary>
        public int CervoHit { get; internal set; }
        public float StageRemaining { get; internal set; }
        public float CervoElapsed { get; internal set; }
        public Vector2 CervoDirection { get; internal set; }
        public bool PressGolden { get; internal set; }
        internal bool LungeUnbreakable { get; set; }

        // Authority only: the next part of a split Burst, waiting for the stun of the last one to end.
        readonly List<(int targetId, Ability source, float remaining, int part, int parts, float maxStun, bool scorch)> bursts = new List<(int, Ability, float, int, int, float, bool)>();
        Ability burstSource; // of the Burst going off now
        readonly List<Unit> hitScratch = new List<Unit>();

        void LoadCervo(Dictionary<string, object> v)
        {
            LungeDistance = Math.Max(1f, Kv1.Float(v, "lunge_distance", 400f));
            LungeSpeed = Math.Max(1f, Kv1.Float(v, "lunge_speed", 1400f));
            LungeHitRadius = Math.Max(1f, Kv1.Float(v, "lunge_hit_radius", 110f));
            LungeCollisionRadius = Math.Max(1f, Kv1.Float(v, "lunge_collision_radius", 100f));
            LungeDamageMultiplier = Kv1.Float(v, "lunge_damage_multiplier", 1f);
            LoadForesight(v);
            ChainWindow = Math.Clamp(Kv1.Float(v, "chain_window", 1.5f), 0.1f, 30f);
            HitStep = Math.Max(0f, Kv1.Float(v, "hit_step", 120f));
            HitTurnDeg = Math.Clamp(Kv1.Float(v, "hit_turn_deg", 30f), 0f, 180f);
            HitRadius = Math.Max(1f, Kv1.Float(v, "hit_radius", 250f));
            HitAngle = Math.Clamp(Kv1.Float(v, "hit_angle", 200f), 1f, 360f);
            FinalHitLevel = Math.Clamp((int)Kv1.Float(v, "hit3_level", 2f), 1, 5);
            StanceDuration = Math.Clamp(Kv1.Float(v, "stance_duration", 0.35f), 0f, 10f);
            BurstMaxStun = Math.Max(0f, Kv1.Float(v, "burst_max_stun", 2f));
            BurstMinGap = Math.Max(0f, Kv1.Float(v, "burst_min_gap", 0.2f));
            CervoScorch = Kv1.Float(v, "burst_scorch", 1f) > 0f;
            ScorchDamagePerBurn = Math.Max(0f, Kv1.Float(v, "scorch_damage_per_burn", 12f));
            ScorchBurnStacks = Math.Max(0, (int)Kv1.Float(v, "scorch_burn_stacks", 1f));
            for (int i = 0; i < CervoHits; i++)
            {
                hitDamage[i] = Kv1.Float(v, $"hit{i + 1}_damage_multiplier", hitDamage[i]);
                hitWindup[i] = Math.Clamp(Kv1.Float(v, $"hit{i + 1}_windup", hitWindup[i]), 0f, 10f);
                hitZoneStart[i] = Kv1.Float(v, $"hit{i + 1}_zone_start", hitZoneStart[i]);
            }
        }

        int HitLevel(int hit) => hit >= CervoHits ? FinalHitLevel : CombatLevel;
        public float HitDamage(int hit) => hitDamage[Math.Clamp(hit, 1, CervoHits) - 1];
        public float HitWindup(int hit) => hitWindup[Math.Clamp(hit, 1, CervoHits) - 1];

        protected internal override bool CanCast(Simulation sim, Unit caster) => Stage == ValencinaCervoStage.None;

        public override bool CanUseInCurrentState(Simulation sim, Unit caster) =>
            Stage == ValencinaCervoStage.None ? base.CanUseInCurrentState(sim, caster)
            : CanForesee(caster) || (Stage == ValencinaCervoStage.Open && Simulation.CanAct(caster));

        // The cooldown runs from the lunge: without this the input refuses Foresight and the three hits.
        public override bool CanBypassCooldown(Unit caster) => Stage != ValencinaCervoStage.None;

        public override float ActiveWindowFraction(Simulation sim, Unit caster, out float remainingSeconds)
        {
            bool open = Stage == ValencinaCervoStage.Open;
            return WindowFraction(caster, open ? StageRemaining : 0f, ChainWindow, out remainingSeconds);
        }

        internal override bool BlocksActions(Unit caster) => Stage == ValencinaCervoStage.Windup || Stage == ValencinaCervoStage.Stance;

        internal override bool CanInterceptCast(Simulation sim, Unit caster) => Stage == ValencinaCervoStage.Open || CanForesee(caster);

        // Further D presses never start a new cast: Foresight early in the lunge, then one press per hit.
        protected internal override bool TryInterceptCast(Simulation sim, Unit caster, CastTarget target, out bool handled)
        {
            handled = false;
            if (Stage == ValencinaCervoStage.None) return false;
            if (!caster.IsAlive || caster.IsStunned) return true;
            if (CanForesee(caster))
            {
                Foresee(sim, caster);
                handled = true;
            }
            else if (Stage == ValencinaCervoStage.Open && Simulation.CanAct(caster))
            {
                BeginWindup(sim, caster, target.Point);
                handled = true;
            }
            return true;
        }

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            if (caster.IsComboAnchored) return;
            var dir = Simulation.SafeDirection(caster.Position, target.Point, caster.Facing, out _);
            var strike = BeginStrike(caster, CombatLevel, golden: false, opener: true);
            ClearCervo();
            StopRhythm();
            Stage = ValencinaCervoStage.Lunge;
            CervoDirection = dir;
            LungeUnbreakable = strike.Unbreakable;
            caster.Knockback = null;
            Cue(sim, caster, ValencinaCue.Lunge);
            sim.StartDash(caster, this, caster.Position + dir * LungeDistance, LungeSpeed, new DashParams
            {
                Duration = LungeDistance / LungeSpeed, HitRadius = LungeHitRadius, ForwardRadius = -1f, CollisionRadius = LungeCollisionRadius,
                Level = strike.Level, LevelClampDelta = (sbyte)strike.ClampDelta, TerrainMode = DashTerrainMode.Slide,
            });
            if (caster.Dash == null) EndCervo(sim, caster);
            else caster.Dash.ClashDamageScale = strike.Scale;
        }

        bool IDashTargetFilter.DashCanHit(Simulation sim, Unit caster, DashState dash, Unit target) => ValencinaT.CanPursue(caster, target);
        bool IUnbreakableAttack.IsUnbreakable(Unit caster, DashState dash) => LungeUnbreakable;
        float IUnbreakableAttack.LostClashDamageScale(Unit caster, DashState dash) => LostClashScale;

        Strike LungeStrike(Unit caster) => new Strike
        {
            Level = caster.Dash?.Params.Level ?? CombatLevel, Opener = true, Unbreakable = LungeUnbreakable, Scale = caster.Dash?.ClashDamageScale ?? 1f,
        };

        protected internal override float EstimateDashHitDamage(Simulation sim, Unit caster, DashState dash, Unit target) =>
            sim.EstimateHitDamage(caster, target, RawDamage(caster, LungeDamageMultiplier, LungeStrike(caster)), magical: true);

        protected internal override void OnDashHit(Simulation sim, Unit caster, Unit target) =>
            DealStrike(sim, caster, this, target, LungeDamageMultiplier, LungeStrike(caster));

        protected internal override void OnDashFinish(Simulation sim, Unit caster, DashState dash, DashEnd reason)
        {
            LungeUnbreakable = false;
            if (Stage != ValencinaCervoStage.Lunge) return;
            if (!caster.IsAlive || reason == DashEnd.Stunned || reason == DashEnd.Interrupted)
            {
                EndCervo(sim, caster);
                return;
            }
            FaceLungeTarget(sim, caster, dash);
            AdvanceCervo(sim, caster);
        }

        // The lunge passes through its target: without this turn the 30 degree hits would swing away from it.
        static void FaceLungeTarget(Simulation sim, Unit caster, DashState dash)
        {
            for (int i = 0; i < dash.hitIds.Count; i++)
            {
                var target = sim.GetUnit(dash.hitIds[i]);
                if (target == null || !target.IsAlive) continue;
                if (Simulation.TryDirection(caster.Position, sim.SeenPosition(caster, target), out var dir, out _))
                    Simulation.Face(caster, dir, instant: true);
                return;
            }
        }

        // The lunge or a hit is over (struck or cancelled): wait for the next press, or take the stance that ends the series.
        // After a missed press the caller takes its price once the hit has landed.
        void AdvanceCervo(Simulation sim, Unit caster)
        {
            // Its last hit on the beat means all of them were: any miss before it would have ended the series.
            bool bows = CervoHit >= CervoHits && !(PressGolden && ValencinaTalents.Has(caster, ValencinaTalents.NoBow));
            PressGolden = false;
            if (CervoHit >= CervoHits || MissPending || CutPending)
            {
                Stage = ValencinaCervoStage.Stance;
                StageRemaining = Math.Max(bows ? StanceDuration : 0f, MissPending ? MissStance : 0f);
                if (bows && !MissPending) Cue(sim, caster, ValencinaCue.Stance);
                return;
            }
            CervoHit++;
            Stage = ValencinaCervoStage.Open;
            StageRemaining = OpenWindow(caster, ChainWindow);
            StartRhythm(caster, ValencinaRhythmChain.Cervo, hitZoneStart[CervoHit - 1]);
        }

        void BeginWindup(Simulation sim, Unit caster, Vector2 point)
        {
            PressGolden = JudgePress(caster, ValencinaRhythmChain.Cervo);
            OnSkillStart(sim, caster, this);
            Stage = ValencinaCervoStage.Windup;
            StageRemaining = HitWindup(CervoHit);
            caster.MoveTarget = null;
            caster.AttackWardId = -1;
            caster.AttackSwingRemaining = 0f;
            caster.ClearPendingItem();
            caster.ClearPendingCast();
            CervoDirection = AimAhead(sim, caster, point, HitRadius + HitStep + Simulation.HullRadius, HitTurnDeg);
            Simulation.Face(caster, CervoDirection, instant: true);
        }

        /// <summary>From her facing, at most <paramref name="limitDeg"/> toward the nearest visible enemy in reach (while hunting, only the prey), else toward the cursor.</summary>
        internal static Vector2 AimAhead(Simulation sim, Unit caster, Vector2 point, float reach, float limitDeg, bool heroesOnly = false)
        {
            var forward = Simulation.SafeForward(caster);
            var goal = point;
            float best = reach;
            for (int i = 0; i < sim.Units.Count; i++)
            {
                var enemy = sim.Units[i];
                if (!sim.CanHitEnemy(caster, enemy) || !sim.IsVisibleToTeam(enemy, caster.Team) || !ValencinaT.CanPursue(caster, enemy)
                    || (heroesOnly && enemy.Kind != UnitKind.Hero)) continue;
                var seen = sim.SeenPosition(caster, enemy);
                float dist = Vector2.Distance(caster.Position, seen);
                if (dist >= best) continue;
                best = dist;
                goal = seen;
            }
            return Simulation.TryDirection(caster.Position, goal, out var wanted, out _) ? TurnToward(forward, wanted, limitDeg) : forward;
        }

        /// <summary><paramref name="forward"/> turned toward <paramref name="wanted"/> by at most <paramref name="limitDeg"/> (both normalized).</summary>
        internal static Vector2 TurnToward(Vector2 forward, Vector2 wanted, float limitDeg)
        {
            float angle = MathF.Atan2(forward.X * wanted.Y - forward.Y * wanted.X, Vector2.Dot(forward, wanted));
            float limit = limitDeg * MathF.PI / 180f;
            if (MathF.Abs(angle) <= limit) return wanted;
            float turn = MathF.Sign(angle) * limit;
            float c = MathF.Cos(turn), s = MathF.Sin(turn);
            return Vector2.Normalize(new Vector2(forward.X * c - forward.Y * s, forward.X * s + forward.Y * c));
        }

        void StepCervo(Simulation sim, Unit caster, float dt)
        {
            if (Stage == ValencinaCervoStage.None) return;
            CervoElapsed = Math.Min(60f, CervoElapsed + dt);
            if (Stage != ValencinaCervoStage.Open || IsDashing(caster)) return;
            StageRemaining -= dt * RhythmRate;
            if (StageRemaining <= TimeEps) EndCervo(sim, caster);
        }

        internal override bool StepPostTurn(Simulation sim, Unit caster, float dt)
        {
            if (Stage == ValencinaCervoStage.Windup)
            {
                Simulation.Face(caster, CervoDirection, instant: true);
                StageRemaining -= dt * CastRate(caster);
                if (StageRemaining <= TimeEps) StrikeCervo(sim, caster);
                return true;
            }
            if (Stage == ValencinaCervoStage.Stance)
            {
                StageRemaining -= dt;
                if (StageRemaining <= TimeEps) EndCervo(sim, caster);
                return true;
            }
            return false;
        }

        void StrikeCervo(Simulation sim, Unit caster)
        {
            int hit = CervoHit;
            var dir = CervoDirection;
            bool weakened = PendingScale < 1f;
            var strike = BeginStrike(caster, HitLevel(hit), PressGolden);
            if (hit >= CervoHits)
            {
                strike.Tears = !weakened;
                strike.Scale *= SlipDamageScale;
            }
            // The stage moves on first: an answer to this hit must not cancel it a second time.
            AdvanceCervo(sim, caster);
            MeleeStep.Forward(sim, caster, dir, HitStep);
            Cue(sim, caster, (ValencinaCue)((int)ValencinaCue.Cervo1 + hit - 1), strike.Golden, strike.Spent);
            ExecuteArc(sim, caster, this, dir, HitRadius, HitAngle, hitDamage[hit - 1], strike, hitScratch);
            // A lost clash leaves an unbreakable hit its damage but takes its control.
            if (hit >= CervoHits && !weakened)
                foreach (var target in hitScratch) StartBursts(sim, caster, target, this, 2, BurstMaxStun, CervoScorch);
            hitScratch.Clear();
            PayMiss(sim, caster);
        }

        /// <summary>
        /// A Burst in <paramref name="parts"/> parts, each stunning for at most <paramref name="maxStun"/>: short stuns instead of one,
        /// the next part detonates when the last stun ends. All of them belong to the cast of <paramref name="source"/>.
        /// Nothing scorches in overheat.
        /// </summary>
        internal void StartBursts(Simulation sim, Unit caster, Unit target, Ability source, int parts, float maxStun, bool scorch)
        {
            if (sim.IsAuthority) DetonatePart(sim, caster, target, source, 0, parts, maxStun, scorch && !Overheated);
        }

        void DetonatePart(Simulation sim, Unit caster, Unit target, Ability source, int part, int parts, float maxStun, bool scorch)
        {
            if (!target.IsAlive) return;
            burstSource = source;
            using (sim.Acting(caster, source))
            {
                bool hadBurn = (BurnModifier.Of(sim.HealthPoolUnit(target))?.Stacks ?? 0) > 0;
                float stun = sim.DetonateTremorBurst(caster, target, allowFriendly: false, scorch, maxStun, out bool scorched, new TremorBurstPart(part, parts));
                if (stun > 0f) GainSpada(caster);
                if (stun > 0f || (scorched && hadBurn)) CueBurst(sim, caster, target, part, scorched);
                // Scorch goes on with its other parts even when the Tremor ran out early.
                if ((stun > 0f || (scorch && scorched)) && part + 1 < parts)
                    bursts.Add((target.Id, source, Math.Max(BurstMinGap, stun), part + 1, parts, maxStun, scorch));
            }
        }

        TremorFlavor ITremorBurstListener.ContributeTremorBurstFlavors(Unit owner) => TremorFlavor.None;

        void ITremorBurstListener.OnTremorBurst(Simulation sim, Unit owner, Unit burster, Unit target, int stacks,
            ref TremorFlavor remainingFlavors, bool allowFriendly, bool forceScorch, TremorBurstPart part)
        {
            if (!forceScorch || owner != burster || (remainingFlavors & TremorFlavor.Scorch) == 0) return;
            remainingFlavors &= ~TremorFlavor.Scorch;
            // The listener runs as D: the Scorch belongs to the strike that set it off.
            using (sim.Acting(owner, burstSource ?? this)) StatusEffects.DealScorch(sim, owner, target, ScorchDamagePerBurn, part);
            if (target.IsAlive && part.IsFinal) StatusEffects.ApplyBurn(sim, owner, target, ScorchBurnStacks, Burn, allowFriendly, source: this);
        }

        void StepBursts(Simulation sim, Unit caster, float dt)
        {
            for (int i = bursts.Count - 1; i >= 0; i--)
            {
                var (targetId, source, remaining, part, parts, maxStun, scorch) = bursts[i];
                remaining -= dt;
                if (remaining > TimeEps)
                {
                    bursts[i] = (targetId, source, remaining, part, parts, maxStun, scorch);
                    continue;
                }
                bursts.RemoveAt(i);
                if (sim.GetUnit(targetId) is Unit target)
                    using (sim.Acting(caster, source)) DetonatePart(sim, caster, target, source, part, parts, maxStun, scorch);
            }
        }

        void EndCervo(Simulation sim, Unit caster, bool overheats = true)
        {
            if (Stage == ValencinaCervoStage.None) return;
            ClearCervo();
            DropRhythm(ValencinaRhythmChain.Cervo);
            if (overheats && caster.IsAlive) TryOverheat(sim, caster);
        }

        void ClearCervo()
        {
            Stage = ValencinaCervoStage.None;
            CervoHit = 0;
            StageRemaining = CervoElapsed = 0f;
            CervoDirection = default;
            PressGolden = Foreseeing = LungeUnbreakable = MissPending = CutPending = PressDoubled = false;
            Slips = 0;
            PendingScale = 1f;
        }

        internal override void OnOwnerStunned(Simulation sim, Unit caster, bool subTick)
        {
            if (!Simulation.IsEffectivelyStunned(caster)) return;
            arcRemaining = 0f;
            EndCervo(sim, caster);
            DropStunnedChains(sim, caster);
        }
    }
}
