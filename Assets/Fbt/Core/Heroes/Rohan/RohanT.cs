using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    /// <summary>
    /// Kishibe Rohan T («Behold my beautiful art!», rohan_t):
    /// Rohan begins to glow softly and holds a manga drawing sheet up in front of himself for 3.0 s,
    /// freely rotating toward the cursor while standing in place. Any enemy hero within the frontal
    /// 150-degree, 700-unit cone who looks at the drawing for 1.0 s or longer has their face turned
    /// into a book, receiving Silence (blocks skills) and Mute (blocks items) for 2.0 s (dispellable
    /// by Master seals). Looking away for 0.5 s resets that enemy's gaze timer.
    /// </summary>
    public sealed class RohanT : Ability
    {
        public const string Name = "rohan_t";
        public const int CueStart = 0;
        public const int CueBookFace = 1;
        public const int CueEnd = 2;
        public const int CueAbort = 3;

        const int MaxTrackedUnits = 16;

        struct GazeEntry
        {
            public int UnitId;
            public float LookTime;
            public float LookAwayTime;
            public bool Triggered;
            public bool CurrentlyLooking;
            public bool VisitedThisTick;
        }

        public static int EncodeCue(int victimId, int cueKind, int hudSlot = 0xF) =>
            (victimId << 8) | ((hudSlot & 0xF) << 4) | (cueKind & 0xF);

        public static void DecodeCue(int secondaryId, out int victimId, out int cueKind)
        {
            victimId = secondaryId >> 8;
            cueKind = secondaryId & 0xF;
        }

        public static void DecodeCue(int secondaryId, out int victimId, out int cueKind, out int hudSlot)
        {
            victimId = secondaryId >> 8;
            hudSlot = (secondaryId >> 4) & 0xF;
            cueKind = secondaryId & 0xF;
        }

        public float Duration { get; private set; } = 3.0f;
        public float ConeRange { get; private set; } = 700f;
        public float ConeAngle { get; private set; } = 150f;
        public float EnemyLookHalfAngle { get; private set; } = 85f;
        public float GazeRequired { get; private set; } = 1.0f;
        public float LookAwayReset { get; private set; } = 0.5f;
        public float DebuffDuration { get; private set; } = 2.0f;
        public float TurnRateScale { get; private set; } = 0.15f;
        public float CancelDelay { get; private set; } = 0.5f;

        public float ActiveRemaining { get; private set; }
        public bool IsShowingArt => ActiveRemaining > 0f;
        public float ActiveElapsed => IsShowingArt ? Math.Max(0f, Duration - ActiveRemaining) : 0f;
        public bool CanCancelNow => IsShowingArt && ActiveElapsed >= CancelDelay - Simulation.Epsilon;

        Vector2 aimDir = Vector2.UnitX;
        float pushTimer;
        readonly List<GazeEntry> gazeEntries = new List<GazeEntry>(8);

        public static RohanT Of(Unit u) => u?.FindAbility<RohanT>();

        public float EffectiveConeRange(Unit caster) =>
            ConeRange + (RohanTalents.HasImmortalArt(caster) ? RohanTalents.ImmortalArtRangeBonus : 0f);

        public float EffectiveConeAngle(Unit caster) =>
            RohanCombo.IsAwakened(caster) ? 360f : ConeAngle;

        public static RohanT FromData()
        {
            var kv = HeroData.Ability(Name);
            var values = Kv1.Block(kv, "AbilityValues");
            return new RohanT
            {
                CastTime = Kv1.Float(values, "custom_cast_time", 0.22f),
                Cooldown = Kv1.Float(values, "custom_cooldown", 24.0f),
                Duration = Math.Max(0.1f, Kv1.Float(values, "duration", 3.0f)),
                ConeRange = Math.Max(100f, Kv1.Float(values, "cone_range", 700f)),
                ConeAngle = Math.Clamp(Kv1.Float(values, "cone_angle", 150f), 10f, 360f),
                EnemyLookHalfAngle = Math.Clamp(Kv1.Float(values, "enemy_look_half_angle", 85f), 15f, 180f),
                GazeRequired = Math.Max(0.05f, Kv1.Float(values, "gaze_required", 1.0f)),
                LookAwayReset = Math.Max(0.05f, Kv1.Float(values, "look_away_reset", 0.5f)),
                DebuffDuration = Math.Max(0.1f, Kv1.Float(values, "debuff_duration", 2.0f)),
                TurnRateScale = Math.Clamp(Kv1.Float(values, "turn_rate_scale", 0.15f), 0.02f, 1.0f),
                CancelDelay = Math.Max(0f, Kv1.Float(values, "cancel_delay", 0.5f)),
            };
        }

        public override DamageKind DamageKind => DamageKind.None;
        public override float RangeHint => ConeRange;
        public override float RangeHintFor(Unit caster) => EffectiveConeRange(caster);
        public override float AreaHint => ConeRange;
        public override float AreaHintFor(Unit caster) => EffectiveConeRange(caster);
        public override float InnerRangeHintFor(Unit caster) =>
            RohanTalents.HasImmortalArt(caster) ? RohanTalents.ImmortalArtPushRadius : 0f;
        public override float ConeAngleHintFor(Unit caster) =>
            RohanCombo.IsAwakened(caster) ? 0f : ConeAngle;
        public override Vector2 ClampAreaCenter(Simulation sim, Unit caster, Vector2 point) =>
            RohanCombo.IsAwakened(caster) && caster != null ? caster.Position : point;
        public override bool AimOnHudClick => true;
        public override bool AimOnHudClickFor(Unit caster) => !IsShowingArt;
        public override bool CanBypassCooldown(Unit caster) => IsShowingArt;
        public override bool CanSteerCast => true;
        public override bool CanSteerActive(Unit caster) => IsShowingArt;

        protected internal override bool CanCast(Simulation sim, Unit caster) => !IsShowingArt;
        internal override bool BlocksActions(Unit caster) => IsShowingArt;
        internal override bool BlocksOrder(Unit caster, Order order)
        {
            if (!IsShowingArt) return false;
            if (order.Kind == OrderKind.Aim) return false;
            if (order.Kind == OrderKind.Stop) return !CanCancelNow;
            int selfIdx = caster != null ? caster.abilities.IndexOf(this) : -1;
            if (order.Kind == OrderKind.Cast && selfIdx >= 0 && order.AbilityIndex == selfIdx)
                return !CanCancelNow;
            return true;
        }
        internal override bool AllowsOrderBuffering(Unit caster) => !IsShowingArt;

        public override float ActiveWindowFraction(Simulation sim, Unit caster, out float remainingSeconds)
        {
            if (IsShowingArt && Duration > 1e-4f)
            {
                remainingSeconds = ActiveRemaining;
                return Math.Clamp(ActiveRemaining / Duration, 0f, 1f);
            }
            remainingSeconds = 0f;
            return -1f;
        }

        /// <summary>Queries an enemy hero's live gaze build-up toward Rohan's held drawing (0..1).</summary>
        public bool TryGetGazeProgress(int unitId, out float progress01, out bool isLooking, out bool triggered)
        {
            if (IsShowingArt && unitId >= 0)
            {
                for (int i = 0; i < gazeEntries.Count; i++)
                {
                    var g = gazeEntries[i];
                    if (g.UnitId != unitId) continue;
                    progress01 = GazeRequired > 1e-4f ? Math.Clamp(g.LookTime / GazeRequired, 0f, 1f) : (g.Triggered ? 1f : 0f);
                    isLooking = g.CurrentlyLooking;
                    triggered = g.Triggered;
                    return true;
                }
            }
            progress01 = 0f;
            isLooking = false;
            triggered = false;
            return false;
        }

        protected internal override void OnCastStart(Simulation sim, Unit caster)
        {
            aimDir = Simulation.SafeDirection(caster.Position, caster.CastTarget.Point, caster.Facing, out _);
            Simulation.Face(caster, aimDir, instant: true);
        }

        protected internal override bool OnCastAim(Simulation sim, Unit caster, Vector2 point)
        {
            if (!Simulation.IsFinite(point)) return false;
            caster.CastTarget = CastTarget.At(point);
            aimDir = Simulation.SafeDirection(caster.Position, point, aimDir, out _);
            Simulation.Face(caster, aimDir, instant: false);
            return true;
        }

        protected internal override bool OnActiveAim(Simulation sim, Unit caster, Vector2 point)
        {
            if (!IsShowingArt || !Simulation.IsFinite(point)) return false;
            aimDir = Simulation.SafeDirection(caster.Position, point, aimDir, out _);
            return true;
        }

        internal override bool OnOwnerOrder(Simulation sim, Unit caster, Order order)
        {
            if (!IsShowingArt) return false;
            int selfIdx = caster != null ? caster.abilities.IndexOf(this) : -1;
            bool isCancelOrder = order.Kind == OrderKind.Stop
                || (order.Kind == OrderKind.Cast && selfIdx >= 0 && order.AbilityIndex == selfIdx);
            if (!isCancelOrder) return false;
            if (!CanCancelNow) return true;
            EndShowArt(sim, caster, aborted: true);
            return true;
        }

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            aimDir = Simulation.SafeDirection(caster.Position, target.Point, aimDir, out _);
            Simulation.Face(caster, aimDir, instant: true);
            ActiveRemaining = Duration;
            pushTimer = 0f;
            gazeEntries.Clear();
            caster.MoveTarget = null;
            caster.AttackWardId = -1;
            caster.AttackSwingRemaining = 0f;

            if (RohanTalents.HasImmortalArt(caster))
            {
                float effRange = EffectiveConeRange(caster);
                float coneCosHalf = RohanCombo.IsAwakened(caster) ? -1.1f : MathF.Cos(ConeAngle * 0.5f * (MathF.PI / 180f));
                SyncImmortalArtSlow(sim, caster, aimDir, effRange * effRange, coneCosHalf);
                PushNearbyEnemies(sim, caster);
                pushTimer = RohanTalents.ImmortalArtPushInterval;
            }

            EmitCue(sim, caster, victimId: -1, caster.Position, CueStart);
        }

        internal override void StepAbility(Simulation sim, Unit caster, float dt, float cdDt)
        {
            if (!IsShowingArt) return;

            if (caster == null || !caster.IsAlive || Simulation.IsEffectivelyStunned(caster) || caster.IsSilenced)
            {
                EndShowArt(sim, caster, aborted: true);
                return;
            }

            Simulation.StepFacingToward(caster, aimDir, TurnRateScale, dt);

            for (int i = 0; i < gazeEntries.Count; i++)
            {
                var e = gazeEntries[i];
                e.VisitedThisTick = false;
                gazeEntries[i] = e;
            }

            float effRange = EffectiveConeRange(caster);
            float rangeSq = effRange * effRange;
            float coneCosHalf = RohanCombo.IsAwakened(caster) ? -1.1f : MathF.Cos(ConeAngle * 0.5f * (MathF.PI / 180f));
            float lookCosHalf = MathF.Cos(EnemyLookHalfAngle * (MathF.PI / 180f));
            Vector2 rohanFwd = Simulation.SafeForward(caster);
            bool hasImmortalArt = RohanTalents.HasImmortalArt(caster);

            if (hasImmortalArt)
            {
                SyncImmortalArtSlow(sim, caster, rohanFwd, rangeSq, coneCosHalf);
                if (pushTimer <= 0f)
                {
                    PushNearbyEnemies(sim, caster);
                    pushTimer = RohanTalents.ImmortalArtPushInterval;
                }
                else
                {
                    pushTimer -= dt;
                    while (pushTimer <= 1e-4f && ActiveRemaining > dt + 1e-4f)
                    {
                        pushTimer += RohanTalents.ImmortalArtPushInterval;
                        PushNearbyEnemies(sim, caster);
                    }
                }
            }

            var units = sim.Units;
            for (int i = 0; i < units.Count; i++)
            {
                var enemy = units[i];
                if (enemy == null || enemy.Kind != UnitKind.Hero || !sim.CanHitEnemy(caster, enemy, isDirect: false)
                    || sim.IsCounterBlocked(caster, enemy))
                    continue;

                bool looking = IsEnemyLookingAtArt(sim, caster, rohanFwd, enemy, rangeSq, coneCosHalf, lookCosHalf);
                int idx = FindGazeIndex(enemy.Id);
                if (idx < 0)
                {
                    if (!looking || gazeEntries.Count >= MaxTrackedUnits) continue;
                    gazeEntries.Add(new GazeEntry
                    {
                        UnitId = enemy.Id,
                        LookTime = 0f,
                        LookAwayTime = 0f,
                        Triggered = false,
                        CurrentlyLooking = false,
                        VisitedThisTick = true,
                    });
                    idx = gazeEntries.Count - 1;
                }

                var entry = gazeEntries[idx];
                entry.VisitedThisTick = true;

                if (entry.Triggered)
                {
                    entry.CurrentlyLooking = false;
                    gazeEntries[idx] = entry;
                    continue;
                }

                if (looking)
                {
                    entry.CurrentlyLooking = true;
                    entry.LookAwayTime = 0f;
                    entry.LookTime += dt;
                    if (entry.LookTime >= GazeRequired - Simulation.Epsilon)
                    {
                        entry.Triggered = true;
                        entry.CurrentlyLooking = false;
                        entry.LookTime = GazeRequired;
                        gazeEntries[idx] = entry;

                        int pickedHudSlot = 0xF;
                        bool appliedBook = !sim.IsAuthority;
                        if (sim.IsAuthority)
                        {
                            var mod = sim.ApplyModifier<RohanArtBookModifier>(enemy, caster, DebuffDuration, isDirect: false);
                            if (mod != null)
                            {
                                appliedBook = true;
                                mod.TotalDuration = DebuffDuration;

                                if (hasImmortalArt)
                                {
                                    var ripE = RohanE.Of(caster);
                                    float ripDur = ripE != null
                                        ? ripE.EffectiveDisableDuration(caster)
                                        : RohanTalents.RippedPageDurationFor(caster, 5.0f);
                                    int salt = unchecked((enemy.Id << 4) ^ (int)(sim.Tick & 0xFFFF));
                                    RohanE.TryRipRandomSkill(sim, caster, enemy, ripDur, salt, out pickedHudSlot, this);
                                }
                            }
                        }
                        if (appliedBook)
                            EmitCue(sim, caster, enemy.Id, enemy.Position, CueBookFace, pickedHudSlot);
                        continue;
                    }
                }
                else
                {
                    entry.CurrentlyLooking = false;
                    if (entry.LookTime > 0f)
                    {
                        entry.LookAwayTime += dt;
                        if (entry.LookAwayTime >= LookAwayReset - Simulation.Epsilon)
                        {
                            entry.LookTime = 0f;
                            entry.LookAwayTime = 0f;
                        }
                    }
                }

                gazeEntries[idx] = entry;
            }

            // Advance look-away decay for any tracked hero that died, hid, or turned untargetable, and prune zero entries.
            for (int i = gazeEntries.Count - 1; i >= 0; i--)
            {
                var entry = gazeEntries[i];
                if (!entry.VisitedThisTick && !entry.Triggered)
                {
                    entry.CurrentlyLooking = false;
                    if (entry.LookTime > 0f)
                    {
                        entry.LookAwayTime += dt;
                        if (entry.LookAwayTime >= LookAwayReset - Simulation.Epsilon)
                        {
                            entry.LookTime = 0f;
                            entry.LookAwayTime = 0f;
                        }
                    }
                    gazeEntries[i] = entry;
                }

                if (!entry.Triggered && entry.LookTime <= 0f && !entry.CurrentlyLooking)
                    gazeEntries.RemoveAt(i);
            }

            ActiveRemaining = Math.Max(0f, ActiveRemaining - dt);
            if (ActiveRemaining <= Simulation.Epsilon)
                EndShowArt(sim, caster, aborted: false);
        }

        static bool IsEnemyLookingAtArt(Simulation sim, Unit caster, Vector2 rohanFwd, Unit enemy,
            float rangeSq, float coneCosHalf, float lookCosHalf)
        {
            Vector2 toEnemy = enemy.Position - caster.Position;
            float distSq = toEnemy.LengthSquared();
            if (distSq > rangeSq) return false;
            if (!sim.IsVisibleTo(caster, enemy) || sim.IsCamouflagedFrom(caster, enemy)) return false;

            Vector2 enemyFwd = Simulation.SafeForward(enemy);
            if (distSq > 1e-4f)
            {
                float invDist = 1f / MathF.Sqrt(distSq);
                Vector2 dirToEnemy = toEnemy * invDist;
                if (coneCosHalf > -1f && Vector2.Dot(rohanFwd, dirToEnemy) < coneCosHalf)
                    return false;
                if (Vector2.Dot(enemyFwd, -dirToEnemy) < lookCosHalf)
                    return false;
            }
            else if (coneCosHalf > -1f)
            {
                if (Vector2.Dot(enemyFwd, -rohanFwd) < lookCosHalf)
                    return false;
            }
            return true;
        }

        int FindGazeIndex(int unitId)
        {
            for (int i = 0; i < gazeEntries.Count; i++)
                if (gazeEntries[i].UnitId == unitId) return i;
            return -1;
        }

        internal override bool StepPostTurn(Simulation sim, Unit caster, float dt) => IsShowingArt;

        internal override void OnOwnerStunned(Simulation sim, Unit caster, bool subTick)
        {
            if (IsShowingArt) EndShowArt(sim, caster, aborted: true);
        }

        internal override void CancelActive(Simulation sim, Unit caster)
        {
            if (IsShowingArt) EndShowArt(sim, caster, aborted: true);
        }

        internal override void OnOwnerKilled(Simulation sim, Unit caster)
        {
            if (IsShowingArt) EndShowArt(sim, caster, aborted: true);
        }

        static bool IsEnemyInArtCone(Unit caster, Vector2 rohanFwd, Unit enemy, float rangeSq, float coneCosHalf)
        {
            Vector2 toEnemy = enemy.Position - caster.Position;
            float distSq = toEnemy.LengthSquared();
            if (distSq > rangeSq) return false;
            if (coneCosHalf > -1f && distSq > 1e-4f)
            {
                float invDist = 1f / MathF.Sqrt(distSq);
                Vector2 dirToEnemy = toEnemy * invDist;
                if (Vector2.Dot(rohanFwd, dirToEnemy) < coneCosHalf)
                    return false;
            }
            return true;
        }

        static void SyncImmortalArtSlow(Simulation sim, Unit caster, Vector2 rohanFwd, float rangeSq, float coneCosHalf)
        {
            if (sim == null || !sim.IsAuthority || caster == null) return;
            var units = sim.Units;
            for (int i = 0; i < units.Count; i++)
            {
                var enemy = units[i];
                if (enemy == null) continue;
                bool inCone = enemy.Kind != UnitKind.Ward
                    && sim.CanHitEnemy(caster, enemy, isDirect: false)
                    && IsEnemyInArtCone(caster, rohanFwd, enemy, rangeSq, coneCosHalf);
                if (inCone)
                {
                    var slow = sim.ApplyModifier<RohanArtSlowModifier>(enemy, caster, RohanTalents.ImmortalArtSlowLinger, isDirect: false);
                    if (slow != null) slow.SlowPercent = RohanTalents.ImmortalArtSlowPercent;
                }
                else
                {
                    RemoveArtSlowFromUnit(enemy, caster);
                }
            }
        }

        internal static void ClearArtSlowFrom(Simulation sim, Unit caster)
        {
            if (sim == null || !sim.IsAuthority || caster == null) return;
            var units = sim.Units;
            for (int i = 0; i < units.Count; i++)
                RemoveArtSlowFromUnit(units[i], caster);
        }

        static void RemoveArtSlowFromUnit(Unit unit, Unit caster)
        {
            if (unit == null) return;
            for (int i = unit.modifiers.Count - 1; i >= 0; i--)
                if (unit.modifiers[i] is RohanArtSlowModifier m && m.Caster == caster)
                    unit.modifiers.RemoveAt(i);
        }

        void PushNearbyEnemies(Simulation sim, Unit caster)
        {
            if (sim == null || !sim.IsAuthority || caster == null) return;
            float r2 = RohanTalents.ImmortalArtPushRadius * RohanTalents.ImmortalArtPushRadius;
            var fallbackDir = Simulation.SafeForward(caster);
            var units = sim.Units;
            for (int i = 0; i < units.Count; i++)
            {
                var enemy = units[i];
                if (!sim.CanHitEnemy(caster, enemy, isDirect: false) || !CanPushEnemy(sim, caster, enemy))
                    continue;
                var delta = sim.SeenPosition(caster, enemy) - caster.Position;
                float d2 = delta.LengthSquared();
                if (d2 > r2) continue;
                var dir = d2 > 1e-4f ? delta : fallbackDir;
                if (HasShieldCovering(enemy, dir)) continue;
                sim.ApplyKnockback(enemy, caster, dir,
                    RohanTalents.ImmortalArtPushDistance, RohanTalents.ImmortalArtPushDuration,
                    height: 0f, isDirect: false, source: this);
            }
        }

        internal static bool HasShieldCovering(Unit enemy, Vector2 pushTravel)
        {
            if (enemy == null) return false;
            float travelLen = pushTravel.Length();
            float facingLen = enemy.Facing.Length();
            for (int i = 0; i < enemy.modifiers.Count; i++)
            {
                if (enemy.modifiers[i] is not DefenseModifier d || d.ProjectilesOnly) continue;
                if (d.Angle >= 360f) return true;
                if (travelLen < 1e-6f || facingLen < 1e-6f) continue;
                float dot = -Vector2.Dot(enemy.Facing, pushTravel) / (travelLen * facingLen);
                if (dot >= MathF.Cos(d.Angle * MathF.PI / 360f) - 1e-6f) return true;
            }
            return false;
        }

        internal static bool CanPushEnemy(Simulation sim, Unit caster, Unit enemy)
        {
            if (enemy == null || !enemy.IsAlive || enemy.IsHiddenFromMap) return false;
            if (enemy.IsComboProtected || enemy.IsComboAnchored || enemy.IsAnchored || enemy.IsProtected)
                return false;
            if (enemy.Casting != null && enemy.Casting.IsCombo)
                return false;
            if (Simulation.IgnoresActiveStun(enemy) || ReactionCharmModifier.IsStunGuarded(enemy))
                return false;
            if (sim.IsKnockbackBlocked(enemy, caster))
                return false;
            if (enemy.Dash != null)
            {
                var d = enemy.Dash;
                if (d.Params.Level > 0 || d.Params.ClashesAtZeroLevel)
                    return false;
                if (d.AbilityIndex >= 0 && d.AbilityIndex < enemy.abilities.Count)
                {
                    var dashAb = enemy.abilities[d.AbilityIndex];
                    if (dashAb.IsCombo || dashAb.IgnoresStunDuringDash(enemy, d) || dashAb.DeflectsClashingAttacks(enemy, d))
                        return false;
                }
            }
            return true;
        }

        void EndShowArt(Simulation sim, Unit caster, bool aborted)
        {
            ClearState();
            ClearArtSlowFrom(sim, caster);
            if (sim != null && caster != null)
                EmitCue(sim, caster, victimId: -1, caster.Position, aborted ? CueAbort : CueEnd);
        }

        void ClearState()
        {
            ActiveRemaining = 0f;
            pushTimer = 0f;
            gazeEntries.Clear();
        }

        void EmitCue(Simulation sim, Unit caster, int victimId, Vector2 pos, int cueKind, int hudSlot = 0xF)
        {
            int idx = caster.abilities.IndexOf(this);
            if (idx < 0) return;
            sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, idx, position: pos,
                secondaryId: EncodeCue(victimId, cueKind, hudSlot));
        }

        internal override bool HasSnapshotState => IsShowingArt || gazeEntries.Count > 0 || pushTimer != 0f;

        internal override void WriteState(BinaryWriter w)
        {
            w.Write(ActiveRemaining);
            w.Write(pushTimer);
            w.Write(aimDir.X);
            w.Write(aimDir.Y);
            int count = Math.Min(gazeEntries.Count, MaxTrackedUnits);
            w.Write((byte)count);
            for (int i = 0; i < count; i++)
            {
                var g = gazeEntries[i];
                w.Write(g.UnitId);
                w.Write(g.LookTime);
                w.Write(g.LookAwayTime);
                byte flags = (byte)((g.Triggered ? 1 : 0) | (g.CurrentlyLooking ? 2 : 0));
                w.Write(flags);
            }
        }

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            float rem = r.ReadSingle();
            float pt = r.ReadSingle();
            float ax = r.ReadSingle();
            float ay = r.ReadSingle();
            byte count = r.ReadByte();
            if (!(rem >= 0f) || float.IsInfinity(rem) || rem > 60f
                || !float.IsFinite(pt) || pt < -1f || pt > 5f
                || !float.IsFinite(ax) || !float.IsFinite(ay)
                || count > MaxTrackedUnits)
                throw new InvalidDataException("Bad RohanT state.");

            ActiveRemaining = rem;
            pushTimer = pt;
            aimDir = Simulation.SafeForwardOr(new Vector2(ax, ay), Vector2.UnitX);
            gazeEntries.Clear();
            for (int i = 0; i < count; i++)
            {
                int uid = r.ReadInt32();
                float lt = r.ReadSingle();
                float lat = r.ReadSingle();
                byte flags = r.ReadByte();
                if (uid < 0 || uid >= sim.Units.Count
                    || !(lt >= 0f) || float.IsInfinity(lt) || lt > 60f
                    || !(lat >= 0f) || float.IsInfinity(lat) || lat > 60f
                    || (flags & ~3) != 0)
                    throw new InvalidDataException("Bad RohanT gaze entry.");
                gazeEntries.Add(new GazeEntry
                {
                    UnitId = uid,
                    LookTime = lt,
                    LookAwayTime = lat,
                    Triggered = (flags & 1) != 0,
                    CurrentlyLooking = (flags & 2) != 0,
                });
            }
        }

        internal override void ResetSnapshotState()
        {
            ClearState();
            aimDir = Vector2.UnitX;
        }
    }
}
