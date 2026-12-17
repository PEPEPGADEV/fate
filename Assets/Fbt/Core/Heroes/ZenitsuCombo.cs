using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    public enum ThunderComboStage : byte { None, Charging, Overcharge, Teleport, Cinematic, Flight, DashPrecast, Blink, Dash, Return }

    public sealed class ZenitsuCombo : Ability, ICaptureZoneExcludedAbility
    {
        public const float LaunchDuration = 1.5f, TeleportDuration = 0.3f, CameraDuration = 3f;
        public const float DashPrecastDuration = 0.25f, BlinkDuration = 0.3f, ReturnDuration = 0.1f, FallDuration = 1f;
        public const float ChargeLightningFirstDelay = 0.55f, ChargeLightningStartInterval = 0.75f;
        public const float DefaultLightningPityInterval = 1.0f;
        // shortcut: the prototype's Ground is a 3000-unit square; replace with map data when arenas exist.
        public const float ArenaHalfSize = Simulation.DefaultArenaHalfSize;
        public const float CameraDistance = ArenaHalfSize * 2f * (16000f / 16384f / 1.35f);
        public const float FlightHeight = CameraDistance * (15200f / 16000f);
        public float FlightDuration { get; }
        public float DashCost { get; }
        public float PulseInterval { get; }
        public float PulseRadius { get; }
        public float PulseDamage { get; }
        public float PulseStun { get; }
        public float BlastRadius { get; }
        public float BlastDamage { get; }
        public float BlastStun { get; }
        public float KnockbackDistance { get; }
        public float KnockbackDuration { get; }
        public float LightningInterval { get; }
        public float LightningPityInterval { get; }
        public float LightningRadius { get; }
        public float LightningDamage { get; }
        public float LightningStun { get; }
        public ThunderComboStage Stage { get; private set; }
        public float StageRemaining { get; private set; }
        public float FlightRemaining { get; private set; }
        public float ChargeRemaining { get; private set; }
        public bool EndAfterDash { get; private set; }
        public bool Active => Stage != ThunderComboStage.None;
        public bool Protected => Stage >= ThunderComboStage.Overcharge;
        public bool InFlight => Stage >= ThunderComboStage.Flight;
        public bool Hidden => Stage >= ThunderComboStage.Teleport;
        public bool Ready => Stage == ThunderComboStage.Flight && !EndAfterDash;
        public float Height => InFlight && Stage != ThunderComboStage.Dash && Stage != ThunderComboStage.Return
            ? FlightHeight * Math.Min(1f, FlightRemaining / FallDuration) : 0f;
        public Vector2 LaunchOrigin { get; private set; }
        public Vector2 RouteStart { get; private set; }
        public Vector2 RouteEnd { get; private set; }
        public Vector2 BlinkPosition { get; private set; }
        public float BlinkHeight { get; private set; }
        public long LastBlastTick { get; private set; } = -1;
        public long LastPulseTick { get; private set; } = -1;
        public long LastDashTick { get; private set; } = -1;
        public long LastLightningTick { get; private set; } = -1;
        public int BlinkEvent { get; private set; }
        public IReadOnlyList<Vector2> LightningPositions => lightning;
        public ZenitsuComboDash DashAbility { get; internal set; }
        readonly List<Vector2> lightning = new List<Vector2>();
        readonly List<Unit> eligibleLightningHeroes = new List<Unit>();
        Vector2 arenaMin = new Vector2(-ArenaHalfSize);
        Vector2 arenaMax = new Vector2(ArenaHalfSize);
        Vector2 arenaCenter = Vector2.Zero;
        float nextPulse;
        internal float nextLightning;
        float timeSinceHeroLightningHit;
        uint random;

        ZenitsuCombo()
        {
            var values = Kv1.Block(HeroData.Ability("zenitsu_combo"), "AbilityValues");
            float V(string key) => Kv1.Float(values, key);
            CastTime = V("custom_cast_time"); Cooldown = V("custom_cooldown");
            FlightDuration = V("flight_duration"); DashCost = V("combo_dash_charge_cost");
            PulseInterval = V("charge_pulse_interval"); PulseRadius = V("charge_pulse_radius");
            PulseDamage = V("charge_pulse_damage_multiplier"); PulseStun = V("charge_pulse_stun_duration");
            BlastRadius = V("overcharge_radius"); BlastDamage = V("overcharge_damage_multiplier"); BlastStun = V("overcharge_stun_duration");
            KnockbackDistance = V("overcharge_knockback_distance"); KnockbackDuration = V("overcharge_knockback_duration");
            LightningInterval = V("zone_lightning_interval");
            LightningPityInterval = Math.Max(0f, Kv1.Float(values, "zone_lightning_pity_interval", DefaultLightningPityInterval));
            LightningRadius = V("zone_lightning_radius");
            LightningDamage = V("zone_lightning_damage_multiplier"); LightningStun = V("zone_lightning_stun_duration");
        }

        public static ZenitsuCombo FromData() => new ZenitsuCombo();
        public static ZenitsuCombo Of(Unit unit) => unit?.FindAbility<ZenitsuCombo>();
        public override bool IsLocked(Simulation sim, Unit caster) =>
            sim != null && sim.Rounds.Enabled && (caster == null || !caster.HasItem(ItemId.ZenitsuRelic));
        protected internal override bool CanCast(Simulation sim, Unit caster) =>
            !Active && (!sim.Rounds.Enabled || caster.HasItem(ItemId.ZenitsuRelic));
        public override bool IsCombo => true;
        internal override bool AffectsUnitHeight => true;
        internal override int VisualSnapCount => BlinkEvent;
        internal override bool BlocksActions(Unit caster) => Active;
        protected internal override Ability OverrideSlotForm(Simulation sim, Unit caster, Ability slot) =>
            InFlight && DashAbility?.CastFrom == slot ? DashAbility : null;
        internal override void StepAbility(Simulation sim, Unit caster, float dt, float cdDt) => Step(sim, caster, dt);
        internal override void OnRoundReset(Simulation sim, Unit caster)
        {
            ForceEndCombo(sim, caster);
            ResetSnapshotState();
        }
        internal override void ForceEndCombo(Simulation sim, Unit caster)
        {
            if (caster.Casting == this) sim.CancelCast(caster, startCooldown: false);
            else End(sim, caster);
        }
        public override DamageKind DamageKind => DamageKind.Magical;
        public override bool HidesOtherSlots(Unit caster, int slotAbilityIndex) => InFlight && slotAbilityIndex != 0;
        public override bool HidesHud(Unit caster) => InFlight;
        public override bool TryGetResourceBar(Unit caster, out ResourceBarState state)
        {
            if (InFlight)
            {
                state = new ResourceBarState(ResourceBarStyle.ComboFlight, ChargeRemaining, ChargeRemaining, FlightDuration, stepTick: DashCost);
                return true;
            }
            if (Stage >= ThunderComboStage.Overcharge)
            {
                float p = Stage == ThunderComboStage.Overcharge ? Math.Clamp(1f - StageRemaining / LaunchDuration, 0f, 1f) : 1f;
                float cap = 10f + p * 20f;
                state = new ResourceBarState(ResourceBarStyle.Overcharge, cap, cap, 30f);
                return true;
            }
            state = default;
            return false;
        }
        internal override bool BlocksOrder(Unit caster, Order order) =>
            Active && (order.Kind != OrderKind.Cast || order.AbilityIndex != 0 && order.AbilityIndex != caster.abilities.IndexOf(DashAbility));
        internal override bool IsComboProtectedActive(Unit caster) => Protected;
        internal override bool PausesDefeatTimer(Unit caster) => Protected && !InFlight;
        public bool IsExcludedFromCaptureZone(Unit caster) => Hidden;
        internal override bool IsComboAnchoredActive(Unit caster) => Active || (caster.IsAlive && caster.Casting == this);
        internal override bool RevealsOwnerToEnemiesActive(Unit caster) => Stage == ThunderComboStage.Dash;
        internal override bool TryModifyVision(Unit owner, float baseRadius, out VisionProfile profile)
        {
            if (Hidden)
            {
                profile = default;
                return true;
            }
            profile = default;
            return false;
        }
        internal override void OnOwnerKilled(Simulation sim, Unit caster) => End(sim, caster);
        internal override float UnitHeight(Simulation sim, Unit owner, Unit unit) => owner == unit && Active ? Height : 0f;

        protected internal override void OnCastStart(Simulation sim, Unit caster)
        {
            Stage = ThunderComboStage.Charging;
            caster.Knockback = null;
            CooldownRemaining = sim.Wtf ? 0f : Cooldown;
            LaunchOrigin = caster.Position;
            UpdateArenaBounds(sim);
            nextPulse = 0f; LastPulseTick = -1;
            nextLightning = ChargeLightningFirstDelay; timeSinceHeroLightningHit = 0f; LastLightningTick = -1; lightning.Clear();
            random = unchecked((uint)sim.Tick * 747796405u + (uint)caster.Id * 2891336453u + 1u);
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
            // The cooldown already started with the charge, including its elapsed three seconds.
            CooldownRemaining = sim.Wtf ? 0f : Math.Max(0f, Cooldown - CastTime);
            caster.Knockback = null;
            Stage = ThunderComboStage.Overcharge; StageRemaining = LaunchDuration;
            LastBlastTick = sim.Tick; LaunchOrigin = caster.Position;
            UpdateArenaBounds(sim);
            nextPulse = 0f;
            AreaHit(sim, caster, LaunchOrigin, BlastRadius, BlastDamage, BlastStun, true);
            nextLightning = LightningInterval;
            StrikeLightning(sim, caster);
        }

        internal bool TryDash(Simulation sim, Unit caster, CastTarget target)
        {
            UpdateArenaBounds(sim);
            if (!Ready || !caster.IsAlive || caster.IsStunned || caster.LockRemaining > 0f
                || ZenitsuD.Of(caster).Finishing || !CalculateRouteForArena(sim, LaunchOrigin, target.Point, target.Angle, out var from, out var to)) return false;
            if (FlightRemaining <= DashCost)
            {
                EndAfterDash = true;
                FlightRemaining = Math.Max(FlightRemaining, DashPrecastDuration + BlinkDuration + DashAbility.Duration + 0.5f);
            }
            else { FlightRemaining -= DashCost; ChargeRemaining = FlightRemaining; }
            RouteStart = from; RouteEnd = to;
            Stage = ThunderComboStage.DashPrecast; StageRemaining = DashPrecastDuration;
            int dashIdx = caster.abilities.IndexOf(DashAbility);
            sim.RecordCastStart(caster, dashIdx);
            sim.RecordCastExecute(caster, dashIdx);
            sim.NotifyCastStarted(caster);
            return true;
        }

        public static bool CalculateRouteForArena(Simulation sim, Vector2 launchOrigin, Vector2 point, float angle, out Vector2 from, out Vector2 to)
        {
            bool inDuel = sim != null && (sim.Rounds.Duel.IsActive
                || (sim.Nav != null && sim.Nav.IsLoaded && sim.Nav.ZoneId(launchOrigin.X, launchOrigin.Y) == MapNavGrid.ZoneDuel));
            if (inDuel)
            {
                return CalculateRouteInEllipse(
                    point, angle,
                    MapNavGrid.DuelArenaCenter,
                    MapNavGrid.DuelArenaWalkRadiusX - 64f,
                    MapNavGrid.DuelArenaWalkRadiusY - 64f,
                    out from, out to);
            }
            if (sim != null)
            {
                sim.GetArenaBounds(launchOrigin, out var min, out var max);
                return CalculateRoute(point, angle, min, max, out from, out to);
            }
            return CalculateRoute(point, angle, out from, out to);
        }

        public static bool CalculateRouteInEllipse(Vector2 point, float angle, Vector2 center, float radiusX, float radiusY, out Vector2 from, out Vector2 to)
        {
            from = to = default;
            if (!Simulation.IsFinite(point) || !float.IsFinite(angle) || radiusX <= 64f || radiusY <= 64f) return false;
            float rx2 = radiusX * radiusX;
            float ry2 = radiusY * radiusY;
            float px = point.X - center.X;
            float py = point.Y - center.Y;
            float c = (px * px) / rx2 + (py * py) / ry2 - 1f;
            if (c >= -1e-4f) return false;
            var dir = new Vector2(MathF.Cos(angle), MathF.Sin(angle));
            float a = (dir.X * dir.X) / rx2 + (dir.Y * dir.Y) / ry2;
            if (a <= 1e-12f) return false;
            float b = 2f * ((px * dir.X) / rx2 + (py * dir.Y) / ry2);
            float disc = b * b - 4f * a * c;
            if (disc <= 0f) return false;
            float sqrtD = MathF.Sqrt(disc);
            float near = (-b - sqrtD) / (2f * a);
            float far = (-b + sqrtD) / (2f * a);
            if (!(near < 0f && far > 0f && far - near >= 128f)) return false;
            from = point + dir * near;
            to = point + dir * far;
            return Vector2.Distance(from, to) >= 128f;
        }

        public static bool CalculateRoute(Vector2 point, float angle, out Vector2 from, out Vector2 to) =>
            CalculateRoute(point, angle, new Vector2(-ArenaHalfSize), new Vector2(ArenaHalfSize), out from, out to);

        public static bool CalculateRoute(Vector2 point, float angle, Vector2 min, Vector2 max, out Vector2 from, out Vector2 to)
        {
            from = to = default;
            if (!Simulation.IsFinite(point) || !float.IsFinite(angle)
                || point.X <= min.X || point.X >= max.X || point.Y <= min.Y || point.Y >= max.Y) return false;
            var direction = new Vector2(MathF.Cos(angle), MathF.Sin(angle));
            float near = float.NegativeInfinity, far = float.PositiveInfinity;
            if (direction.X != 0f)
            {
                float a = (min.X - point.X) / direction.X, b = (max.X - point.X) / direction.X;
                near = Math.Max(near, Math.Min(a, b)); far = Math.Min(far, Math.Max(a, b));
            }
            if (direction.Y != 0f)
            {
                float a = (min.Y - point.Y) / direction.Y, b = (max.Y - point.Y) / direction.Y;
                near = Math.Max(near, Math.Min(a, b)); far = Math.Min(far, Math.Max(a, b));
            }
            if (!(near < 0f && far > 0f && far - near >= 128f)) return false;
            from = Vector2.Clamp(point + direction * near, min, max);
            to = Vector2.Clamp(point + direction * far, min, max);
            return Vector2.Distance(from, to) >= 128f;
        }

        void ResolveLaunchNav(Simulation sim, out byte zone, out ushort component)
        {
            if (sim?.Nav == null || !sim.Nav.IsLoaded) { zone = MapNavGrid.ZoneOutside; component = 0; return; }
            sim.Nav.ResolveZoneAndComponent(LaunchOrigin, out zone, out component);
            if (zone == MapNavGrid.ZoneOutside)
            {
                zone = MapNavGrid.ZoneArena;
                var snapped = sim.Nav.NearestFree(LaunchOrigin, zone);
                component = sim.Nav.ComponentId(snapped.X, snapped.Y);
            }
        }

        void SettleToLaunchNav(Simulation sim, Unit caster)
        {
            if (sim?.Nav == null || !sim.Nav.IsLoaded) return;
            ResolveLaunchNav(sim, out byte zone, out ushort comp);
            caster.Position = sim.SettleOnNav(caster.Position, zone, comp);
        }

        void UpdateArenaBounds(Simulation sim)
        {
            if (sim != null)
            {
                sim.GetArenaBounds(LaunchOrigin, out arenaMin, out arenaMax);
                if (sim.Nav != null && sim.Nav.IsLoaded)
                {
                    ResolveLaunchNav(sim, out byte zone, out ushort comp);
                    arenaCenter = sim.Nav.NearestFree((arenaMin + arenaMax) * 0.5f, zone, comp);
                }
                else
                {
                    arenaCenter = (arenaMin + arenaMax) * 0.5f;
                }
            }
            else
            {
                arenaMin = new Vector2(-ArenaHalfSize);
                arenaMax = new Vector2(ArenaHalfSize);
                arenaCenter = Vector2.Zero;
            }
        }

        internal void Step(Simulation sim, Unit caster, float dt)
        {
            if (!Active) return;
            if (!caster.IsAlive) { End(sim, caster); return; }
            UpdateArenaBounds(sim);
            if (Stage == ThunderComboStage.Charging)
            {
                if (caster.Casting != this) { End(sim, caster); return; }
                AdvanceLightningPity(dt);
                if (caster.CastRemaining > dt + 1e-4f)
                {
                    nextPulse -= dt;
                    while (nextPulse <= 1e-4f)
                    {
                        nextPulse += PulseInterval; LastPulseTick = sim.Tick;
                        AreaHit(sim, caster, caster.Position, PulseRadius, PulseDamage, PulseStun, false);
                    }
                    nextLightning -= dt;
                    if (nextLightning <= 1e-4f)
                    {
                        float progress = CastTime > 1e-4f ? Math.Clamp(1f - caster.CastRemaining / CastTime, 0f, 1f) : 1f;
                        nextLightning = ChargeLightningIntervalFor(progress);
                        StrikeLightning(sim, caster, maxCount: progress < 0.65f ? 1 : 2);
                    }
                }
                else
                {
                    nextPulse = Math.Max(0f, nextPulse - dt);
                    nextLightning = Math.Max(0f, nextLightning - dt);
                }
                return;
            }
            AdvanceLightningPity(dt);
            nextLightning -= dt;
            while (nextLightning <= 1e-4f) { nextLightning += LightningInterval; StrikeLightning(sim, caster); }
            if (InFlight)
            {
                FlightRemaining = Math.Max(0f, FlightRemaining - dt); ChargeRemaining = Math.Max(0f, ChargeRemaining - dt);
                if (FlightRemaining <= 0.001f) { End(sim, caster); return; }
            }
            if (Stage == ThunderComboStage.Flight) return;
            if (Stage == ThunderComboStage.Dash)
            {
                if (caster.Dash == null || caster.Dash.AbilityIndex != caster.abilities.IndexOf(DashAbility))
                    FinishDash(sim, caster, DashEnd.Interrupted);
                return;
            }
            StageRemaining = Math.Max(0f, StageRemaining - dt);
            if (StageRemaining > 1e-4f) return;
            switch (Stage)
            {
                case ThunderComboStage.Overcharge:
                    Blink(caster.Position, 0f);
                    caster.Position = arenaCenter; Simulation.Face(caster, Vector2.UnitY, true);
                    Stage = ThunderComboStage.Teleport; StageRemaining = TeleportDuration;
                    break;
                case ThunderComboStage.Teleport:
                    Stage = ThunderComboStage.Cinematic; StageRemaining = CameraDuration;
                    break;
                case ThunderComboStage.Cinematic:
                    FlightRemaining = ChargeRemaining = FlightDuration; EndAfterDash = false;
                    Stage = ThunderComboStage.Flight; Blink(arenaCenter, FlightHeight);
                    break;
                case ThunderComboStage.DashPrecast:
                    Blink(caster.Position, Height);
                    Stage = ThunderComboStage.Blink; StageRemaining = BlinkDuration;
                    break;
                case ThunderComboStage.Blink:
                    Stage = ThunderComboStage.Dash; LastDashTick = sim.Tick;
                    caster.Knockback = null;
                    caster.Position = RouteStart;
                    caster.LastBlinkTick = sim.Tick;
                    var p = DashParams.Default(DashAbility.Radius);
                    p.Level = DashAbility.EffectiveCombatLevel(caster); p.FrontOnly = true;
                    p.Duration = DashAbility.Duration + Simulation.TickDt;
                    p.TerrainMode = DashTerrainMode.PassThroughAndSettle;
                    sim.StartDash(caster, DashAbility, RouteEnd, Vector2.Distance(RouteStart, RouteEnd) / DashAbility.Duration, p);
                    if (caster.Dash == null || caster.Dash.AbilityIndex != caster.abilities.IndexOf(DashAbility))
                    {
                        if (EndAfterDash) End(sim, caster);
                        else { caster.Position = arenaCenter; Simulation.Face(caster, Vector2.UnitY, true); Stage = ThunderComboStage.Flight; StageRemaining = 0f; }
                    }
                    else if (sim?.Nav != null && sim.Nav.IsLoaded)
                    {
                        ResolveLaunchNav(sim, out byte zone, out ushort comp);
                        caster.Dash.StartZone = zone;
                        caster.Dash.StartComponent = comp;
                    }
                    break;
                case ThunderComboStage.Return:
                    if (EndAfterDash) End(sim, caster);
                    else { caster.Position = arenaCenter; caster.LastBlinkTick = sim.Tick; Simulation.Face(caster, Vector2.UnitY, true); Stage = ThunderComboStage.Flight; }
                    break;
            }
        }

        void Blink(Vector2 position, float height) { BlinkPosition = position; BlinkHeight = height; BlinkEvent++; }

        internal void FinishDash(Simulation sim, Unit caster, DashEnd reason)
        {
            if (Stage != ThunderComboStage.Dash) return;
            SettleToLaunchNav(sim, caster);
            ZenitsuD.Of(caster).FinishDash(sim, caster, reason, suppressStun: true);
            Stage = ThunderComboStage.Return;
            StageRemaining = reason == DashEnd.Completed ? ReturnDuration : 0f;
        }

        internal void End(Simulation sim, Unit caster)
        {
            if (!Active) return;
            Stage = ThunderComboStage.None; StageRemaining = FlightRemaining = ChargeRemaining = 0f;
            nextPulse = 0f; nextLightning = 0f; timeSinceHeroLightningHit = 0f;
            EndAfterDash = false;
            if (caster.Casting == this) caster.Casting = null;
            if (caster.Dash?.AbilityIndex == caster.abilities.IndexOf(DashAbility))
            {
                sim.EndDash(caster, DashEnd.Interrupted);
                ZenitsuD.Of(caster)?.FinishDash(sim, caster, DashEnd.Interrupted);
            }
            SettleToLaunchNav(sim, caster);
            sim?.SettleUnit(caster);
        }

        float ChargeLightningIntervalFor(float progress)
        {
            float t = Math.Clamp(progress, 0f, 1f);
            float start = MathF.Max(LightningInterval, ChargeLightningStartInterval);
            return start + (LightningInterval - start) * (t * t);
        }

        void AdvanceLightningPity(float dt)
        {
            if (LightningPityInterval > 0f)
                timeSinceHeroLightningHit = Math.Min(LightningPityInterval, timeSinceHeroLightningHit + dt);
        }

        bool IsInsideLightningZone(Simulation sim, Vector2 p, bool useRoundZone, bool hasNav) =>
            useRoundZone
                ? Vector2.DistanceSquared(p, sim.Rounds.ZoneCenter) <= sim.Rounds.ZoneRadius * sim.Rounds.ZoneRadius
                : (hasNav ? Inside(p, 0f) : p.LengthSquared() <= ArenaHalfSize * ArenaHalfSize);

        bool IsEligibleLightningHero(Simulation sim, Unit caster, Unit target, bool useRoundZone, bool hasNav) =>
            target != null && target != caster && target.Kind == UnitKind.Hero
            && !target.IsComboProtected && !target.IsProtected
            && !sim.IsBenchedInDuel(target)
            && sim.CanAffect(caster, target, isDirect: false)
            && IsInsideLightningZone(sim, target.Position, useRoundZone, hasNav);

        void StrikeLightning(Simulation sim, Unit caster, int maxCount = 2)
        {
            lightning.Clear(); LastLightningTick = sim.Tick;
            int count = maxCount <= 1 ? 1 : (NextRandom() < 0.5f ? 1 : 2);
            float angle = NextRandom() * MathF.PI * 2f;
            bool useRoundZone = sim != null && sim.Rounds.Enabled && sim.Rounds.HasCaptureZone;
            bool hasNav = sim?.Nav != null && sim.Nav.IsLoaded;
            float halfW = (arenaMax.X - arenaMin.X) * 0.5f;
            float halfH = (arenaMax.Y - arenaMin.Y) * 0.5f;

            bool hasGuaranteed = false;
            Vector2 guaranteedAt = default;
            if (LightningPityInterval > 0f && timeSinceHeroLightningHit >= LightningPityInterval - 1e-4f)
            {
                eligibleLightningHeroes.Clear();
                var units = sim.Units;
                for (int u = 0; u < units.Count; u++)
                    if (IsEligibleLightningHero(sim, caster, units[u], useRoundZone, hasNav))
                        eligibleLightningHeroes.Add(units[u]);
                if (eligibleLightningHeroes.Count > 0)
                {
                    int pick = eligibleLightningHeroes.Count == 1
                        ? 0
                        : Math.Min(eligibleLightningHeroes.Count - 1, (int)(NextRandom() * eligibleLightningHeroes.Count));
                    guaranteedAt = eligibleLightningHeroes[pick].Position;
                    hasGuaranteed = true;
                }
                eligibleLightningHeroes.Clear();
            }

            bool hitHero = false;
            for (int i = 0; i < count; i++)
            {
                Vector2 at;
                if (i == 0 && hasGuaranteed)
                {
                    at = guaranteedAt;
                }
                else
                {
                    float a = angle + (i + (NextRandom() * 0.2f - 0.1f)) * (MathF.PI * 2f / count);
                    float scale = MathF.Sqrt(NextRandom());
                    at = useRoundZone
                        ? sim.Rounds.ZoneCenter + new Vector2(MathF.Cos(a), MathF.Sin(a)) * (sim.Rounds.ZoneRadius * scale)
                        : hasNav
                            ? Vector2.Clamp(arenaCenter + new Vector2(MathF.Cos(a) * halfW, MathF.Sin(a) * halfH) * scale, arenaMin, arenaMax)
                            : new Vector2(MathF.Cos(a), MathF.Sin(a)) * (ArenaHalfSize * scale);
                }
                lightning.Add(at);
                if (AreaHit(sim, caster, at, LightningRadius, LightningDamage, LightningStun, false, rewind: false, includeAllies: true))
                    hitHero = true;
            }
            if (hitHero)
                timeSinceHeroLightningHit = 0f;
        }

        float NextRandom()
        {
            random = unchecked(random * 1664525u + 1013904223u);
            return (random >> 8) * (1f / 16777216f);
        }

        bool AreaHit(Simulation sim, Unit caster, Vector2 at, float radius, float damage, float stun, bool knockback, bool rewind = true, bool includeAllies = false)
        {
            bool hitHero = false;
            var units = sim.Units;
            for (int i = 0; i < units.Count; i++)
            {
                var target = units[i];
                bool canHit = includeAllies
                    ? (target != caster && !target.IsComboProtected && !target.IsProtected && !sim.IsBenchedInDuel(target) && sim.CanAffect(caster, target, isDirect: false))
                    : sim.CanHitEnemy(caster, target, isDirect: false);
                if (!canHit) continue;
                var delta = (rewind ? sim.SeenPosition(caster, target) : target.Position) - at;
                if (delta.LengthSquared() > radius * radius) continue;
                if (target.Kind == UnitKind.Hero) hitHero = true;
                sim.ApplyMagicalDamage(caster, target, caster.Agility * damage, isDirect: false);
                if (stun > 0f) sim.ApplyModifier<StunModifier>(target, caster, stun, isDirect: false);
                if (knockback) sim.ApplyKnockback(target, caster, delta, KnockbackDistance, KnockbackDuration, isDirect: false);
            }
            return hitHero;
        }

        internal override bool HasSnapshotState => Stage != ThunderComboStage.None || StageRemaining != 0f
            || FlightRemaining != 0f || ChargeRemaining != 0f || EndAfterDash || LaunchOrigin != default
            || RouteStart != default || RouteEnd != default || BlinkPosition != default || BlinkHeight != 0f
            || BlinkEvent != 0 || LastBlastTick != -1 || LastPulseTick != -1 || LastDashTick != -1
            || LastLightningTick != -1 || nextPulse != 0f || nextLightning != 0f || timeSinceHeroLightningHit != 0f
            || random != 0u || lightning.Count != 0;
        internal override void WriteState(BinaryWriter w) => Write(w);
        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster) => Read(r, sim);
        internal override void ResetSnapshotState()
        {
            Stage = ThunderComboStage.None; StageRemaining = FlightRemaining = ChargeRemaining = BlinkHeight = nextPulse = nextLightning = timeSinceHeroLightningHit = 0f;
            EndAfterDash = false; LaunchOrigin = RouteStart = RouteEnd = BlinkPosition = default;
            arenaMin = new Vector2(-ArenaHalfSize); arenaMax = new Vector2(ArenaHalfSize); arenaCenter = Vector2.Zero;
            BlinkEvent = 0; LastBlastTick = LastPulseTick = LastDashTick = LastLightningTick = -1; random = 0u; lightning.Clear();
        }
        internal override void ValidateSnapshotState(Unit caster) => ValidateState(caster);

        internal void Write(BinaryWriter w)
        {
            w.Write((byte)Stage); w.Write(StageRemaining); w.Write(FlightRemaining); w.Write(ChargeRemaining); w.Write(EndAfterDash);
            w.Write(LaunchOrigin.X); w.Write(LaunchOrigin.Y);
            w.Write(RouteStart.X); w.Write(RouteStart.Y);
            w.Write(RouteEnd.X); w.Write(RouteEnd.Y);
            w.Write(BlinkPosition.X); w.Write(BlinkPosition.Y);
            w.Write(BlinkHeight); w.Write(BlinkEvent); w.Write(LastBlastTick); w.Write(LastPulseTick); w.Write(LastDashTick); w.Write(LastLightningTick);
            w.Write(nextPulse); w.Write(nextLightning); w.Write(timeSinceHeroLightningHit); w.Write(random);
            w.Write(lightning.Count); foreach (var p in lightning) { w.Write(p.X); w.Write(p.Y); }
        }

        internal void Read(BinaryReader r, Simulation sim)
        {
            Stage = (ThunderComboStage)r.ReadByte(); StageRemaining = r.ReadSingle(); FlightRemaining = r.ReadSingle();
            ChargeRemaining = r.ReadSingle(); EndAfterDash = r.ReadBoolean();
            LaunchOrigin = ReadPoint(r); RouteStart = ReadPoint(r); RouteEnd = ReadPoint(r); BlinkPosition = ReadPoint(r);
            UpdateArenaBounds(sim);
            BlinkHeight = r.ReadSingle(); BlinkEvent = r.ReadInt32(); LastBlastTick = r.ReadInt64(); LastPulseTick = r.ReadInt64();
            LastDashTick = r.ReadInt64(); LastLightningTick = r.ReadInt64(); nextPulse = r.ReadSingle(); nextLightning = r.ReadSingle();
            timeSinceHeroLightningHit = r.ReadSingle(); random = r.ReadUInt32();
            float maxLightningInterval = MathF.Max(LightningInterval, MathF.Max(ChargeLightningStartInterval, ChargeLightningFirstDelay));
            if (Stage > ThunderComboStage.Return || !(StageRemaining >= 0f && StageRemaining <= CameraDuration)
                || !(FlightRemaining >= 0f && FlightRemaining <= FlightDuration) || !(ChargeRemaining >= 0f && ChargeRemaining <= FlightRemaining)
                || !(BlinkHeight >= 0f && BlinkHeight <= FlightHeight) || BlinkEvent < 0
                || !ValidTick(LastBlastTick, sim.Tick) || !ValidTick(LastPulseTick, sim.Tick)
                || !ValidTick(LastDashTick, sim.Tick) || !ValidTick(LastLightningTick, sim.Tick)
                || !(nextPulse >= 0f && nextPulse <= PulseInterval + 1e-4f) || !(nextLightning >= 0f && nextLightning <= maxLightningInterval + 1e-4f)
                || !(timeSinceHeroLightningHit >= 0f && timeSinceHeroLightningHit <= LightningPityInterval + 1e-4f))
                throw new InvalidDataException("Bad Zenitsu combo timing.");
            lightning.Clear(); int count = r.ReadInt32();
            if (count < 0 || count > 4 || count > 0 && LastLightningTick < 0) throw new InvalidDataException("Bad combo lightning count.");
            bool useRoundZone = sim != null && sim.Rounds.Enabled && sim.Rounds.HasCaptureZone;
            bool hasNav = sim?.Nav != null && sim.Nav.IsLoaded;
            for (int i = 0; i < count; i++)
            {
                var p = ReadPoint(r);
                bool valid = useRoundZone
                    ? Vector2.Distance(p, sim.Rounds.ZoneCenter) <= sim.Rounds.ZoneRadius + 1f
                    : (hasNav ? Inside(p, 0.1f) : p.Length() <= ArenaHalfSize + 0.1f);
                if (!valid) throw new InvalidDataException("Bad combo lightning position.");
                lightning.Add(p);
            }
        }

        internal void ValidateState(Unit caster)
        {
            bool dash = caster.Dash?.AbilityIndex == caster.abilities.IndexOf(DashAbility);
            if (Stage == ThunderComboStage.Charging != (caster.Casting == this)
                || Stage == ThunderComboStage.Dash != dash || Active && !caster.IsAlive
                || InFlight != (FlightRemaining > 0f) || EndAfterDash && Stage < ThunderComboStage.DashPrecast
                || Protected && (LastBlastTick < 0 || caster.Casting != null)
                || Stage >= ThunderComboStage.DashPrecast && (!Inside(RouteStart, 0.01f) || !Inside(RouteEnd, 0.01f) || Vector2.Distance(RouteStart, RouteEnd) < 127.9f))
                throw new InvalidDataException("Zenitsu combo stage does not match its unit.");
        }

        bool Inside(Vector2 p, float pad) => p.X >= arenaMin.X - pad && p.X <= arenaMax.X + pad && p.Y >= arenaMin.Y - pad && p.Y <= arenaMax.Y + pad;
        static bool ValidTick(long tick, long now) => tick >= -1 && tick <= now;
        static Vector2 ReadPoint(BinaryReader r)
        {
            var p = new Vector2(r.ReadSingle(), r.ReadSingle());
            return Simulation.IsFinite(p) ? p : throw new InvalidDataException("Bad combo point.");
        }
    }

    public sealed class ZenitsuComboDash : Ability
    {
        public ZenitsuCombo Owner { get; }
        public float Duration { get; }
        public float Radius { get; }
        public float DamageMultiplier { get; }
        public float StunDuration { get; }
        public int Level { get; }

        internal ZenitsuComboDash(ZenitsuCombo owner)
        {
            Owner = owner;
            Duration = HeroData.Value("zenitsu_combo_q", "dash_duration");
            Radius = HeroData.Value("zenitsu_combo_q", "hit_radius");
            DamageMultiplier = HeroData.Value("zenitsu_combo_q", "damage_multiplier");
            StunDuration = HeroData.Value("zenitsu_combo_q", "max_hit_stun_duration");
            Level = (int)Kv1.Float(HeroData.Ability("zenitsu_combo_q"), "CombatLevel");
        }

        public override bool IsCombo => true;
        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target) => Owner.TryDash(sim, caster, target);
        internal override bool AllowsDashWhileComboAnchored => true;
        internal override bool IgnoresLowerLevelClash(Unit caster, DashState dash) => true;
        protected internal override bool TryInterceptCast(Simulation sim, Unit caster, CastTarget target, out bool handled)
        {
            handled = Owner.TryDash(sim, caster, target);
            return true;
        }
        public override int BaseCombatLevel => Level;
        public override int EffectiveCombatLevel(Unit caster) => Simulation.BoostCombatLevel(caster, Level);
        public override DamageKind DamageKind => DamageKind.Magical;
        public override bool AimOnHudClick => true;
        public override bool CanUseInCurrentState(Simulation sim, Unit caster) =>
            Owner.Ready && caster.IsAlive && !caster.IsStunned && caster.LockRemaining <= 0f && ZenitsuD.Of(caster)?.Finishing != true;
        public override float ActiveWindowFraction(Simulation sim, Unit caster, out float remainingSeconds)
        {
            if (Owner.InFlight && Owner.FlightDuration > 0f)
            {
                remainingSeconds = Math.Max(0f, Owner.ChargeRemaining);
                return Math.Clamp(remainingSeconds / Owner.FlightDuration, 0f, 1f);
            }
            remainingSeconds = 0f;
            return -1f;
        }
        internal override bool IsDirectOnlyActive(Unit caster) =>
            caster.Dash is DashState dash && dash.PendingEnd == null && dash.AbilityIndex >= 0 && caster.Abilities[dash.AbilityIndex] == this;
        protected internal override float EstimateDashHitDamage(Simulation sim, Unit caster, DashState dash, Unit target) =>
            sim.EstimateHitDamage(caster, target, caster.Agility * DamageMultiplier, magical: true);

        protected internal override void OnDashHit(Simulation sim, Unit caster, Unit target)
        {
            float raw = caster.Agility * DamageMultiplier;
            float damage = raw * (1f - target.MagicResistance);
            float hpBefore = target.Health;
            sim.ApplyMagicalDamage(caster, target, raw);
            if (!sim.SurvivedHit(caster, target, hpBefore, damage * caster.OutgoingDamageMultiplier)) return;
            if (StunDuration > 0f) sim.ApplyModifier<StunModifier>(target, caster, StunDuration);
            var passive = ZenitsuD.Of(caster);
            passive?.MarkTarget(caster, target, passive.MarkMinCharge);
        }
        protected internal override void OnDashFinish(Simulation sim, Unit caster, DashState dash, DashEnd reason) => Owner.FinishDash(sim, caster, reason);
    }
}
