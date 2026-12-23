using System;
using System.Numerics;

namespace Fbt.Core
{
    // Dota ikki_r.lua: R stays available while Q/W/E swap; E's marker keeps flying.
    public sealed class IkkiR : Ability
    {
        public bool Open { get; internal set; }
        public byte QueuedToggles { get; internal set; }
        public IkkiBookDash[] Dashes { get; internal set; }

        public static IkkiR Of(Unit caster)
        {
            if (caster == null) return null;
            var list = caster.Abilities;
            if (caster.Loadout == Loadouts.Ikki)
                return list.Count > 5 ? list[5] as IkkiR : null;
            if (caster.Loadout != null) return null;
            for (int i = 0; i < list.Count; i++)
                if (list[i] is IkkiR book) return book;
            return null;
        }

        public override bool CanUseWhileStunned => true;
        internal override bool BreaksInvisibilityOnCast => false;

        internal bool Toggle(Unit caster)
        {
            if (!caster.IsAlive || caster.HasModifierActionBlocker) return false;
            if (Open || caster.IsStunned || Simulation.CanAct(caster) || IkkiBookDash.IsBackward(caster))
            {
                Open = !Open;
                if (caster.IsStunned) QueuedToggles = 0;
            }
            else QueuedToggles = (byte)Math.Min(2, QueuedToggles + 1);
            return true;
        }

        internal void Step(Unit caster)
        {
            if (QueuedToggles == 0 || !Simulation.CanAct(caster)) return;
            QueuedToggles--;
            Open = !Open;
        }

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target) => Toggle(caster);
        internal override bool BypassesOrderBuffer => true;
        protected internal override bool TryInterceptCast(Simulation sim, Unit caster, CastTarget target, out bool handled)
        {
            handled = Toggle(caster);
            return true;
        }
        protected internal override Ability OverrideSlotForm(Simulation sim, Unit caster, Ability slot)
        {
            if (Open && Dashes != null)
                for (int i = 0; i < Dashes.Length; i++)
                    if (Dashes[i].CastFrom == slot) return Dashes[i];
            return null;
        }
        internal override void StepAbility(Simulation sim, Unit caster, float dt, float cdDt) => Step(caster);
        internal override void OnRoundReset(Simulation sim, Unit caster) { Open = false; QueuedToggles = 0; }

        public override bool IsToggleOn(Unit caster) => Open;
        public override bool ShowsToggleBuffInHud => true;
        public override bool CanUseInCurrentState(Simulation sim, Unit caster) =>
            caster.IsAlive && !caster.HasModifierActionBlocker && (Open || caster.IsStunned || Simulation.CanAct(caster) || IkkiBookDash.IsBackward(caster) || QueuedToggles < 2);
        public override int QueuedOrderCount(Unit caster, int abilityIndex) =>
            abilityIndex >= 0 && abilityIndex < caster.abilities.Count && caster.abilities[abilityIndex] == this ? QueuedToggles : 0;

        internal override bool HasSnapshotState => Open || QueuedToggles != 0;
        internal override void WriteState(System.IO.BinaryWriter w) { w.Write(Open); w.Write(QueuedToggles); }
        internal override void ReadState(System.IO.BinaryReader r, Simulation sim, Unit caster)
        {
            Open = r.ReadBoolean();
            QueuedToggles = r.ReadByte();
            if (QueuedToggles > 2) throw new System.IO.InvalidDataException("Bad book toggle queue.");
        }
        internal override void ResetSnapshotState() { Open = false; QueuedToggles = 0; }
        internal override void OnOwnerKilled(Simulation sim, Unit caster) { Open = false; QueuedToggles = 0; }
    }

    // Dota ikki_common.lua BookDashExecute; all three are instant, harmless utility dashes.
    public sealed class IkkiBookDash : Ability, IRightClickToggleAbility, IParryRedirectAbility
    {
        public const string Q = "ikki_r_q", W = "ikki_r_w", E = "ikki_r_e";
        /// <summary>Maximum pursuit distance multiplier relative to Book E's effective cast/dash distance (600 -> 750; 700 -> 875 with White 6).</summary>
        public const float MaxPursuitMultiplier = 1.25f;
        public string Name { get; private set; }
        public int CombatLevel { get; private set; }
        public float Speed { get; private set; }
        public float Distance { get; private set; }
        public float AccelerationDuration { get; private set; }
        public float AccelerationStart { get; private set; }
        public float CastRange { get; private set; }
        public float StopMargin { get; private set; }
        public float InvisibilityDuration { get; private set; }
        public override bool RequiresUnitTarget => Name == E;
        public float EffectiveDashDistance(Unit caster) =>
            Distance + (IkkiTalents.HasMasterPages(caster) ? IkkiTalents.MasterPagesBookRangeBonus : 0f);
        public float EffectiveCastRange(Unit caster) =>
            Name == E ? CastRange + (IkkiTalents.HasMasterPages(caster) ? IkkiTalents.MasterPagesBookRangeBonus : 0f) : 0f;
        public override float UnitCastRange => Name == E ? CastRange : 0f;
        public override float UnitCastRangeFor(Unit caster) => EffectiveCastRange(caster);
        public override float EffectiveCooldown(Unit caster) =>
            IkkiTalents.ScaleCooldown(caster, Cooldown, IkkiTalents.HasMasterPages(caster) ? IkkiTalents.MasterPagesBookCdReduction : 0f);
        public float EffectiveMaxPursuitDistance(Unit caster) =>
            Name == E ? EffectiveDashDistance(caster) * MaxPursuitMultiplier : 0f;
        public float EffectiveInvisibilityDuration(Unit caster) =>
            (Name == Q || Name == E) && IkkiTalents.HasBookMastery(caster)
                ? IkkiTalents.BookMasteryInvisibilityDuration
                : 0f;
        public override int BaseCombatLevel => CombatLevel;
        public override int EffectiveCombatLevel(Unit caster) =>
            Name == W
                ? IkkiCommon.Level(caster, CombatLevel + (IkkiTalents.HasBookMastery(caster) ? IkkiTalents.BookMasteryBookWLevelBonus : 0))
                : CombatLevel;
        public override float RangeHint => Name == E ? CastRange : Distance;
        public override float RangeHintFor(Unit caster) => Name == E ? EffectiveCastRange(caster) : EffectiveDashDistance(caster);
        public bool CursorAim { get; internal set; }
        public override bool IsToggleOn(Unit caster) => Name == Q && CursorAim;
        public override bool AimOnHudClickFor(Unit caster) =>
            Name == Q && !CanRecastNow(caster) ? CursorAim : base.AimOnHudClickFor(caster);
        public bool CanRightClickToggle(Unit caster) => Name == Q;
        public bool ToggleRightClickMode(Simulation sim, Unit caster)
        {
            if (Name != Q) return false;
            CursorAim = !CursorAim;
            return true;
        }
        internal override bool HasSnapshotState => Name == Q && CursorAim;
        internal override void WriteState(System.IO.BinaryWriter w) => w.Write(CursorAim);
        internal override void ReadState(System.IO.BinaryReader r, Simulation sim, Unit caster)
        {
            CursorAim = r.ReadBoolean();
            if (CursorAim && Name != Q) throw new System.IO.InvalidDataException("Bad IkkiBookDash cursor aim state.");
        }
        internal override void ResetSnapshotState() => CursorAim = false;
        public override Ability AltSlotAbility(Simulation sim, Unit caster) => CastFrom?.ActiveForm(sim, caster);
        public bool CanRecastNow(Unit caster) =>
            Name == Q && caster.Dash?.AbilityIndex == caster.abilities.IndexOf(this) && caster.IsAlive && !caster.IsStunned;
        public override bool CanBypassCooldown(Unit caster) => CanRecastNow(caster);
        public override bool CanUseInCurrentState(Simulation sim, Unit caster) =>
            CanRecastNow(caster) || (IsBackward(caster) && IsReady && CanCast(sim, caster)) || base.CanUseInCurrentState(sim, caster);
        internal override bool CancelsDashOnOrder(Unit caster) => Name == W;
        internal override bool DeflectsClashingAttacks(Unit caster, DashState dash) => Name == W;
        protected internal override void OnDefenseParried(Simulation sim, Unit caster, Vector2 travel)
        {
            IkkiTalents.OnParry(caster);
            if (Name == W && IkkiTalents.HasBookMastery(caster))
            {
                CooldownRemaining = 0f;
                sim.ApplyModifier<InvisibleModifier>(caster, caster, IkkiTalents.BookMasteryBookWParryInvisDuration);
            }
        }

        bool IParryRedirectAbility.TryChooseParryRedirectTarget(Simulation sim, Unit defender, Unit attacker, Vector2 attackPosition, out Unit redirectTarget)
        {
            if (Name == W)
                return IkkiTalents.TryChooseParryRedirectTarget(sim, defender, attacker, attackPosition, out redirectTarget);
            redirectTarget = null;
            return false;
        }
        protected internal override bool TryInterceptCast(Simulation sim, Unit caster, CastTarget target, out bool handled)
        {
            if (Recast(sim, caster, target)) { handled = true; return true; }
            handled = false;
            return false;
        }
        public override float ActiveWindowFraction(Simulation sim, Unit caster, out float remainingSeconds)
        {
            if (CanRecastNow(caster) && caster.Dash.Params.Duration > 0f)
            {
                remainingSeconds = Math.Max(0f, caster.Dash.Params.Duration - caster.Dash.Elapsed);
                return Math.Clamp(remainingSeconds / caster.Dash.Params.Duration, 0f, 1f);
            }
            remainingSeconds = 0f;
            return -1f;
        }
        internal override bool IsDirectOnlyActive(Unit caster) => Name == W && caster.Dash is DashState dash
            && dash.PendingEnd != DashEnd.Collide && dash.AbilityIndex >= 0 && caster.Abilities[dash.AbilityIndex] == this;

        public static IkkiBookDash FromData(string name) => new IkkiBookDash
        {
            Name = name,
            CombatLevel = (int)Kv1.Float(HeroData.Ability(name), "CombatLevel"),
            Cooldown = HeroData.Value(name, "custom_cooldown"),
            Speed = HeroData.Value(name, "dash_speed"),
            Distance = HeroData.Value(name, "dash_distance"),
            AccelerationDuration = name == W ? HeroData.Value(name, "acceleration_duration") : 0f,
            AccelerationStart = name == W ? HeroData.Value(name, "acceleration_start_pct") / 100f : 1f,
            CastRange = name == E ? Kv1.Float(HeroData.Ability(name), "AbilityCastRange") : 0f,
            StopMargin = name == E ? HeroData.Value(name, "target_stop_margin") : 0f,
            InvisibilityDuration = name == E || name == Q ? HeroData.Value(E, "invisibility_duration") : 0f,
        };

        public static bool IsBackward(Unit caster) =>
            caster.Dash is DashState d && d.AbilityIndex >= 0 && caster.Abilities[d.AbilityIndex] is IkkiBookDash b && b.Name == W;

        protected internal override bool CanCast(Simulation sim, Unit caster) => IkkiR.Of(caster)?.Open == true;

        protected internal override bool CanTarget(Simulation sim, Unit caster, CastTarget target) =>
            !RequiresUnitTarget || (target.Unit != null && target.Unit != caster && target.Unit.IsTargetable
                && sim.IsVisibleTo(target.Unit, caster));

        internal bool Recast(Simulation sim, Unit caster, CastTarget target = default)
        {
            if (Name != Q || caster.Dash?.AbilityIndex != caster.abilities.IndexOf(this) || !caster.IsAlive || caster.IsStunned) return false;
            sim.EndDash(caster, DashEnd.Interrupted);
            IkkiR.Of(caster).Open = false;
            CastFrom.CooldownRemaining = 0f;
            var castTarget = CastFrom is IkkiQ q && q.CursorAim && target.Point != default ? target : CastTarget.None;
            return sim.IssueCast(caster, CastFrom, castTarget);
        }

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            var direction = IkkiCommon.Forward(caster);
            if (Name == Q && CursorAim
                && Simulation.TryDirection(caster.Position, target.Point, out var aimDir, out _))
            {
                direction = aimDir;
                Simulation.Face(caster, direction, instant: true);
            }
            float distance = EffectiveDashDistance(caster);
            if (Name == W) direction = -direction;
            if (Name == E)
            {
                if (target.Unit == null || !target.Unit.IsAlive) return;
                caster.Abilities[0].CooldownRemaining = 0f;
                IkkiR.Of(caster).Open = false;
                bool bookMastery = IkkiTalents.HasBookMastery(caster);
                float stopDist = 2f * Simulation.HullRadius + StopMargin;
                float maxPursuit = EffectiveMaxPursuitDistance(caster);
                if (bookMastery)
                {
                    var behindDir = -Simulation.SafeForward(target.Unit);
                    var goal = target.Unit.Position + behindDir * stopDist;
                    if (sim.Nav != null && sim.Nav.IsLoaded && !sim.Nav.TraceDashSegment(target.Unit.Position, goal, out var safeBehind))
                        goal = safeBehind;
                    var toGoal = goal - caster.Position;
                    float initialGap = toGoal.Length();
                    if (initialGap <= 1f)
                    {
                        if (Simulation.TryDirection(caster.Position, target.Unit.Position, out var toFace, out _))
                            Simulation.Face(caster, toFace, instant: true);
                        sim.ApplyModifier<InvisibleModifier>(caster, caster, IkkiTalents.BookMasteryInvisibilityDuration);
                        sim.ApplyModifier<IkkiBookEmpowerModifier>(caster, caster, IkkiTalents.BookMasteryEmpoweredQDuration);
                        return;
                    }
                    var pe = new DashParams
                    {
                        Duration = maxPursuit / Speed,
                        NoUnitHits = true,
                        KeepFacing = false,
                        CollisionRadius = 120f,
                        Level = 0,
                        TerrainMode = DashTerrainMode.Stop,
                    };
                    sim.StartDash(caster, this, goal, Speed, pe);
                    if (caster.Dash != null)
                    {
                        caster.Dash.TargetUnitId = target.Unit.Id;
                        caster.Dash.TargetStopDistance = stopDist;
                        caster.Dash.TargetBehind = true;
                        caster.Dash.MaxTrackDistance = maxPursuit;
                        sim.ApplyModifier<InvisibleModifier>(caster, caster, IkkiTalents.BookMasteryInvisibilityDuration);
                        sim.ApplyModifier<IkkiBookEmpowerModifier>(caster, caster, IkkiTalents.BookMasteryEmpoweredQDuration);
                    }
                    return;
                }
                direction = target.Unit.Position - caster.Position;
                float gap = Math.Max(0f, direction.Length() - stopDist);
                if (gap <= 0.001f)
                {
                    if (direction.LengthSquared() > 1e-6f) Simulation.Face(caster, direction, instant: true);
                    return;
                }
                var dest = caster.Position + Vector2.Normalize(direction) * gap;
                var peBase = new DashParams
                {
                    Duration = maxPursuit / Speed,
                    NoUnitHits = true,
                    KeepFacing = false,
                    CollisionRadius = 120f,
                    Level = 0,
                    TerrainMode = DashTerrainMode.Stop,
                };
                sim.StartDash(caster, this, dest, Speed, peBase);
                if (caster.Dash != null)
                {
                    caster.Dash.TargetUnitId = target.Unit.Id;
                    caster.Dash.TargetStopDistance = stopDist;
                    caster.Dash.MaxTrackDistance = maxPursuit;
                }
                return;
            }
            if (distance <= 0.001f) return;
            bool passWalls = Name == Q && IkkiTalents.HasBookMastery(caster);
            var p = new DashParams
            {
                Duration = distance / Speed + AccelerationDuration,
                NoUnitHits = true,
                KeepFacing = Name == W,
                CollisionRadius = 120f, // Lua DashManager's DEFAULT_RADIUS, also used when target_type is NONE.
                Level = Name == W ? EffectiveCombatLevel(caster) : 0,
                AccelerationDuration = AccelerationDuration,
                AccelerationStart = AccelerationStart,
                TerrainMode = passWalls ? DashTerrainMode.PassThroughAndSettle : DashTerrainMode.Slide,
            };
            sim.StartDash(caster, this, caster.Position + Vector2.Normalize(direction) * distance, Speed, p);
            if (Name == Q && caster.Dash != null && IkkiTalents.HasBookMastery(caster))
                sim.ApplyModifier<InvisibleModifier>(caster, caster, IkkiTalents.BookMasteryInvisibilityDuration);
        }

        protected internal override void OnDashFinish(Simulation sim, Unit caster, DashState dash, DashEnd reason)
        {
            if (Name == E)
            {
                if (IkkiTalents.HasBookMastery(caster) && reason == DashEnd.Completed)
                {
                    if (dash.TargetUnitId >= 0 && sim.GetUnit(dash.TargetUnitId) is Unit t && t.IsAlive
                        && Simulation.TryDirection(caster.Position, t.Position, out var toTarget, out _))
                        Simulation.Face(caster, toTarget, instant: true);
                    sim.ApplyModifier<IkkiBookEmpowerModifier>(caster, caster, IkkiTalents.BookMasteryEmpoweredQDuration);
                }
                return;
            }
            if (Name != Q) return;
            if (dash.Params.TerrainMode == DashTerrainMode.PassThroughAndSettle)
            {
                var liveUnits = sim.Units;
                for (int i = 0; i < liveUnits.Count; i++)
                {
                    var u = liveUnits[i];
                    if (u != caster && sim.HasUnitCollision(u)
                        && Vector2.DistanceSquared(caster.Position, u.Position) < 4f * Simulation.HullRadius * Simulation.HullRadius)
                    {
                        caster.Position = sim.FindClearSpace(caster, caster.Position);
                        break;
                    }
                }
                return;
            }
            // Backtrack out of live hulls and blocked terrain when a book Q dash ends.
            var start = dash.Destination - caster.Facing * EffectiveDashDistance(caster);
            var delta = start - caster.Position;
            float length = delta.Length();
            byte zone = sim.Nav != null && sim.Nav.IsLoaded ? sim.Nav.ZoneId(caster.Position.X, caster.Position.Y) : MapNavGrid.ZoneArena;
            var units = sim.Units;
            for (float step = 0f; step <= length + 8f; step += 8f)
            {
                var at = length <= 0.001f ? caster.Position : caster.Position + delta * (Math.Min(step, length) / length);
                bool free = sim.Nav == null || !sim.Nav.IsLoaded || sim.Nav.IsTraversableInZone(at.X, at.Y, zone);
                if (free)
                    for (int i = 0; i < units.Count; i++)
                    {
                        var u = units[i];
                        if (u != caster && sim.HasUnitCollision(u) && Vector2.DistanceSquared(at, u.Position) < 4f * Simulation.HullRadius * Simulation.HullRadius)
                        { free = false; break; }
                    }
                if (!free) continue;
                caster.Position = at;
                return;
            }
        }
    }
}
