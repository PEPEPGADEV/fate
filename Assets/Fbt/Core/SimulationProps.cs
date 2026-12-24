using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    public sealed partial class Simulation
    {
        public const int MaxTemporaryDynamicProps = 96;

        readonly List<DynamicMapProp> dynamicProps = new List<DynamicMapProp>(16);
        internal readonly ulong[] appliedDisplacedStaticProps = new ulong[MapNavGrid.StaticPropMaskWords];
        readonly ulong[] scratchDisplacedStaticProps = new ulong[MapNavGrid.StaticPropMaskWords];
        int nextTempPropId = DynamicMapProp.TempIdBase;

        void ResetAppliedStaticPropNavMask() =>
            Array.Clear(appliedDisplacedStaticProps, 0, appliedDisplacedStaticProps.Length);

        static int TrailingZeroCount64(ulong v)
        {
            int count = 0;
            while ((v & 1UL) == 0UL) { v >>= 1; count++; }
            return count;
        }

        internal void SyncDynamicPropNav()
        {
            if (baseNav == null || !baseNav.IsLoaded || baseNav.PropCount == 0)
            {
                dynamicNavActive = false;
                return;
            }

            int staticCount = Math.Min(baseNav.PropCount, MapNavGrid.MaxProps);
            Array.Clear(scratchDisplacedStaticProps, 0, scratchDisplacedStaticProps.Length);
            bool anyDisplaced = false;
            for (int i = 0; i < dynamicProps.Count; i++)
            {
                int id = dynamicProps[i].Id;
                if ((uint)id < (uint)staticCount)
                {
                    scratchDisplacedStaticProps[id >> 6] |= 1UL << (id & 63);
                    anyDisplaced = true;
                }
            }

            bool anyRemoved = false;
            bool anyAdded = false;
            for (int w = 0; w < appliedDisplacedStaticProps.Length; w++)
            {
                ulong oldBits = appliedDisplacedStaticProps[w];
                ulong newBits = scratchDisplacedStaticProps[w];
                if ((oldBits & ~newBits) != 0UL) anyRemoved = true;
                if ((newBits & ~oldBits) != 0UL) anyAdded = true;
            }
            if (!anyRemoved && !anyAdded) return;

            if (!anyDisplaced)
            {
                dynamicNav?.ResetDynamicOverlay();
                dynamicNavActive = false;
                Array.Clear(appliedDisplacedStaticProps, 0, appliedDisplacedStaticProps.Length);
                return;
            }

            if (dynamicNav == null)
                dynamicNav = baseNav.RentDynamicOverlay();

            if (anyRemoved)
            {
                dynamicNav.ResetDynamicOverlay();
                Array.Clear(appliedDisplacedStaticProps, 0, appliedDisplacedStaticProps.Length);
            }

            for (int w = 0; w < scratchDisplacedStaticProps.Length; w++)
            {
                ulong toApply = anyRemoved
                    ? scratchDisplacedStaticProps[w]
                    : (scratchDisplacedStaticProps[w] & ~appliedDisplacedStaticProps[w]);
                while (toApply != 0UL)
                {
                    int bit = TrailingZeroCount64(toApply);
                    toApply &= toApply - 1UL;
                    int propId = (w << 6) | bit;
                    if (propId < staticCount)
                        dynamicNav.UnblockStaticPropFootprint(propId, scratchDisplacedStaticProps);
                }
                appliedDisplacedStaticProps[w] = scratchDisplacedStaticProps[w];
            }
            dynamicNavActive = true;
        }

        /// <summary>
        /// Pre-allocates A* pathfinder scratch buffers (on authority simulations), builds the static prop
        /// spatial grid, and prewarms a reusable dynamic prop nav overlay on <see cref="Nav"/> so mid-combat
        /// pathing and prop displacement avoid LOH allocations.
        /// </summary>
        public void WarmupNavigation()
        {
            if (baseNav == null || !baseNav.IsLoaded) return;
            if (baseNav.PropCount > 0)
            {
                if (dynamicNav == null) baseNav.PrewarmDynamicOverlay(1);
                else baseNav.EnsurePropSpatialGrid();
            }
            if (IsAuthority)
                pathfinder.Warmup(baseNav);
        }

        /// <summary>
        /// Resets and returns this simulation's rented dynamic prop nav overlay (if any) back to
        /// <see cref="MapNavGrid"/>'s reusable pool so subsequent matches reuse it without reallocating.
        /// </summary>
        public void ReleaseDynamicOverlay()
        {
            if (dynamicNav == null) return;
            var toReturn = dynamicNav;
            dynamicNav = null;
            dynamicNavActive = false;
            ResetAppliedStaticPropNavMask();
            baseNav?.ReturnDynamicOverlay(toReturn);
        }

        public IReadOnlyList<DynamicMapProp> DynamicProps => dynamicProps;

        public DynamicMapProp FindDynamicProp(int propId)
        {
            if (dynamicProps.Count == 0) return null;
            if (baseNav != null && baseNav.IsLoaded
                && (uint)propId < (uint)Math.Min(baseNav.PropCount, MapNavGrid.MaxProps)
                && (appliedDisplacedStaticProps[propId >> 6] & (1UL << (propId & 63))) == 0UL)
                return null;
            for (int i = 0; i < dynamicProps.Count; i++)
                if (dynamicProps[i].Id == propId) return dynamicProps[i];
            return null;
        }

        /// <summary>True when <paramref name="unit"/> is a hero whose kit interacts with map/procedural props (e.g. Metal Bat, Hei).</summary>
        public static bool UsesInteractiveMapProps(Unit unit)
        {
            if (unit == null || unit.Kind != UnitKind.Hero) return false;
            var abs = unit.abilities;
            for (int a = 0; a < abs.Count; a++)
                if (abs[a].EnablesProceduralMapClutter(unit)) return true;
            return false;
        }

        /// <summary>True when at least one hero in the match can bat interactive street props (enables extra non-blocking street clutter).</summary>
        public bool HasInteractivePropBatter()
        {
            EnsureAbilityCapabilities();
            if (!anyInteractivePropBatter) return false;
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (u == null || !u.hasPropClutterAbility || u.Kind != UnitKind.Hero) continue;
                for (int a = 0; a < u.abilities.Count; a++)
                    if (u.abilities[a].EnablesProceduralMapClutter(u)) return true;
            }
            return false;
        }

        /// <summary>True when a static or dynamic prop is currently resting or airborne (available to bat/collide with).</summary>
        public bool IsMapPropAvailable(int propId)
        {
            var dp = FindDynamicProp(propId);
            if (dp != null) return dp.State != DynamicPropState.InFlight && dp.State != DynamicPropState.Broken;
            if (Nav == null || propId < 0 || propId >= Nav.PropCount) return false;
            var def = Nav.Props[propId];
            return !MapPropDef.IsProceduralClutterKind(def.Kind) || HasInteractivePropBatter();
        }

        /// <summary>True when a static or dynamic map prop exists and is not broken (Resting, Airborne, or InFlight).</summary>
        public bool IsMapPropIntact(int propId)
        {
            if (propId < 0) return false;
            var dp = FindDynamicProp(propId);
            if (dp != null) return dp.State != DynamicPropState.Broken;
            if (Nav == null || propId >= Nav.PropCount) return false;
            var def = Nav.Props[propId];
            return !MapPropDef.IsProceduralClutterKind(def.Kind) || HasInteractivePropBatter();
        }

        /// <summary>Reads the live 2D position and state of any intact map prop (static, resting, carried/airborne, or in-flight projectile).</summary>
        public bool TryGetLiveMapPropPosition(int propId, out Vector2 position, out DynamicPropState state)
        {
            if (propId >= 0)
            {
                var dp = FindDynamicProp(propId);
                if (dp != null)
                {
                    if (dp.State == DynamicPropState.Broken)
                    {
                        position = default;
                        state = DynamicPropState.Broken;
                        return false;
                    }
                    if (dp.State == DynamicPropState.InFlight)
                    {
                        for (int i = 0; i < projectiles.Count; i++)
                        {
                            var p = projectiles[i];
                            if (p.MapPropId == propId && p.PendingEnd == null)
                            {
                                position = p.Position;
                                state = DynamicPropState.InFlight;
                                return true;
                            }
                        }
                    }
                    position = dp.Position;
                    state = dp.State;
                    return true;
                }
                if (Nav != null && propId < Nav.PropCount)
                {
                    var def = Nav.Props[propId];
                    if (!MapPropDef.IsProceduralClutterKind(def.Kind) || HasInteractivePropBatter())
                    {
                        position = def.Position;
                        state = DynamicPropState.Resting;
                        return true;
                    }
                }
            }
            position = default;
            state = DynamicPropState.Broken;
            return false;
        }

        internal void NotifyMapPropUnitImpact(int propId, Unit hitTarget, Vector2 impactPos, Vector2 travelDir)
        {
            if (propId < 0 || hitTarget == null) return;
            EnsureAbilityCapabilities();
            if (!anyMapPropImpactListener) return;

            bool prevProjDmg = activeDamageIsProjectile;
            var prevProjTravel = activeDamageTravelDir;
            var prevSource = activeDamageSource;
            activeDamageIsProjectile = false;
            activeDamageTravelDir = travelDir;
            activeDamageSource = DamageSourceKind.Ability;
            try
            {
                for (int i = 0; i < units.Count; i++)
                {
                    var u = units[i];
                    if (u == null || !u.IsAlive || !u.hasMapPropImpactListener) continue;
                    for (int a = 0; a < u.abilities.Count; a++)
                    {
                        if (u.abilities[a] is IMapPropImpactListener listener)
                        {
                            using (Acting(u, a))
                                listener.OnMapPropUnitImpact(this, u, propId, hitTarget, impactPos, travelDir);
                        }
                    }
                }
            }
            finally
            {
                activeDamageIsProjectile = prevProjDmg;
                activeDamageTravelDir = prevProjTravel;
                activeDamageSource = prevSource;
            }
        }

        /// <summary>True when a static map prop is still untouched at its original baked location.</summary>
        public bool IsMapPropAtOrigin(int propId) =>
            Nav != null && propId >= 0 && propId < Nav.PropCount && FindDynamicProp(propId) == null;

        /// <summary>Reads current live kind, position, radius, and airborne state for any valid static or dynamic prop.</summary>
        public bool TryGetMapPropInfo(int propId, out MapPropKind kind, out Vector2 position, out float radius, out bool isAirborne)
        {
            var dp = FindDynamicProp(propId);
            if (dp != null)
            {
                kind = dp.Kind;
                position = dp.Position;
                radius = dp.Radius;
                isAirborne = dp.State == DynamicPropState.Airborne;
                return dp.State != DynamicPropState.InFlight && dp.State != DynamicPropState.Broken;
            }
            if (Nav != null && propId >= 0 && propId < Nav.PropCount)
            {
                var def = Nav.Props[propId];
                if (MapPropDef.IsProceduralClutterKind(def.Kind) && !HasInteractivePropBatter())
                {
                    kind = default; position = default; radius = 0f; isAirborne = false;
                    return false;
                }
                kind = def.Kind;
                position = def.Position;
                radius = def.Radius;
                isAirborne = false;
                return true;
            }
            kind = default;
            position = default;
            radius = 0f;
            isAirborne = false;
            return false;
        }

        /// <summary>Gets the prop kind for any static or dynamic prop id (even while currently in flight).</summary>
        public MapPropKind GetMapPropKind(int propId)
        {
            var dp = FindDynamicProp(propId);
            if (dp != null) return dp.Kind;
            if (Nav != null && propId >= 0 && propId < Nav.PropCount)
                return Nav.Props[propId].Kind;
            return MapPropKind.TrashBin;
        }

        /// <summary>Begins continuous ability-driven airborne carry of a static or resting map prop (AirDuration = 0).</summary>
        public DynamicMapProp BeginPropCarry(int propId, Unit owner)
        {
            if (propId < 0) return null;
            var dp = FindDynamicProp(propId);
            if (dp != null)
            {
                if (dp.State == DynamicPropState.InFlight || dp.State == DynamicPropState.Broken) return null;
                dp.State = DynamicPropState.Airborne;
                dp.Flags &= ~DynamicPropFlags.Upright;
                dp.AirElapsed = 0f;
                dp.AirDuration = 0f;
                dp.PeakHeight = 0f;
                dp.ShieldLevel = 0;
                dp.OwnerId = owner?.Id ?? -1;
                dp.Team = owner?.Team ?? -1;
                return dp;
            }
            if (Nav == null || propId >= Nav.PropCount) return null;
            var def = Nav.Props[propId];
            dp = new DynamicMapProp
            {
                Id = def.Id,
                Kind = def.Kind,
                State = DynamicPropState.Airborne,
                Position = def.Position,
                YawRad = def.YawRad,
                Radius = def.Radius,
                AirElapsed = 0f,
                AirDuration = 0f,
                PeakHeight = 0f,
                ShieldLevel = 0,
                OwnerId = owner?.Id ?? -1,
                Team = owner?.Team ?? -1,
            };
            dynamicProps.Add(dp);
            SyncDynamicPropNav();
            return dp;
        }

        /// <summary>Updates live position, height above ground, and yaw of a carried airborne map prop.</summary>
        public void UpdateCarriedProp(int propId, Vector2 pos, float aboveGround, float yawRad)
        {
            var dp = FindDynamicProp(propId);
            if (dp == null || dp.State != DynamicPropState.Airborne) return;
            if (IsFinite(pos)) dp.Position = pos;
            if (float.IsFinite(aboveGround)) dp.PeakHeight = Math.Clamp(aboveGround, 0f, 2500f);
            if (float.IsFinite(yawRad)) dp.YawRad = yawRad;
            dp.AirDuration = 0f;
            dp.AirElapsed = 0f;
        }

        /// <summary>Marks a static or dynamic prop as currently in flight, returning its live record (or null if unavailable).</summary>
        public DynamicMapProp TakeMapPropForLaunch(int propId, out bool wasAirborne)
        {
            wasAirborne = false;
            var dp = FindDynamicProp(propId);
            if (dp != null)
            {
                if (dp.State == DynamicPropState.InFlight || dp.State == DynamicPropState.Broken) return null;
                wasAirborne = dp.State == DynamicPropState.Airborne;
                float launchHeight = wasAirborne ? Math.Clamp(dp.CurrentHeight, 0f, 2500f) : 0f;
                dp.State = DynamicPropState.InFlight;
                dp.Flags &= ~DynamicPropFlags.Upright;
                dp.PeakHeight = launchHeight;
                dp.ShieldLevel = 0;
                dp.AirElapsed = dp.AirDuration;
                return dp;
            }
            if (Nav == null || propId < 0 || propId >= Nav.PropCount) return null;
            var def = Nav.Props[propId];
            dp = new DynamicMapProp
            {
                Id = def.Id,
                Kind = def.Kind,
                State = DynamicPropState.InFlight,
                Position = def.Position,
                YawRad = def.YawRad,
                Radius = def.Radius,
            };
            dynamicProps.Add(dp);
            SyncDynamicPropNav();
            return dp;
        }

        byte ResolvePropZone(Vector2 pos, Vector2 fallbackPos)
        {
            if (Nav == null || !Nav.IsLoaded) return MapNavGrid.ZoneArena;
            byte z = Nav.ZoneId(pos.X, pos.Y);
            if (z != MapNavGrid.ZoneOutside) return z;
            z = Nav.ZoneId(fallbackPos.X, fallbackPos.Y);
            if (z != MapNavGrid.ZoneOutside) return z;
            return Rounds.Duel.IsActive ? MapNavGrid.ZoneDuel : MapNavGrid.ZoneArena;
        }

        /// <summary>Lands a launched prop permanently at its impact/stop position so it stays on the map and can be batted again.</summary>
        public void LandMapProp(int propId, Vector2 landingPos, float yawRad)
        {
            if (propId < 0) return;
            var dp = FindDynamicProp(propId);
            if (dp != null && dp.State == DynamicPropState.Broken) return;
            if (dp == null)
            {
                if (Nav != null && propId < Nav.PropCount)
                {
                    var def = Nav.Props[propId];
                    dp = new DynamicMapProp
                    {
                        Id = def.Id,
                        Kind = def.Kind,
                        Radius = def.Radius,
                    };
                    dynamicProps.Add(dp);
                    SyncDynamicPropNav();
                }
                else
                {
                    return;
                }
            }
            if (!IsFinite(landingPos)) landingPos = dp.Position;
            if (Nav != null && Nav.IsLoaded)
            {
                byte zone = ResolvePropZone(landingPos, dp.Position);
                if (Nav.IsExterior(landingPos.X, landingPos.Y, zone)
                    || (zone == MapNavGrid.ZoneDuel && !Nav.IsWalkablePoint(landingPos.X, landingPos.Y)))
                    landingPos = SettleOnNav(landingPos, zone);
            }
            dp.Position = landingPos;
            dp.YawRad = float.IsFinite(yawRad) ? yawRad : dp.YawRad;
            dp.State = DynamicPropState.Resting;
            dp.Flags &= ~DynamicPropFlags.Upright;
            dp.ShieldLevel = 0;
            dp.AirElapsed = dp.AirDuration;
        }

        /// <summary>Shatters a map prop (removes temporary props; marks static props Broken until round reset; cancels active flight &amp; electrification).</summary>
        public void BreakMapProp(int propId)
        {
            if (propId < 0) return;
            for (int e = electrifiedProps.Count - 1; e >= 0; e--)
                if (electrifiedProps[e].PropId == propId)
                    electrifiedProps.RemoveAt(e);
            var dp = FindDynamicProp(propId);
            if (dp != null)
            {
                if (dp.IsTemporary)
                {
                    dynamicProps.Remove(dp);
                }
                else
                {
                    dp.State = DynamicPropState.Broken;
                    dp.ShieldLevel = 0;
                    dp.AirElapsed = dp.AirDuration;
                }
            }
            else if (Nav != null && propId < Nav.PropCount)
            {
                var def = Nav.Props[propId];
                dynamicProps.Add(new DynamicMapProp
                {
                    Id = def.Id,
                    Kind = def.Kind,
                    State = DynamicPropState.Broken,
                    Position = def.Position,
                    YawRad = def.YawRad,
                    Radius = def.Radius,
                });
                SyncDynamicPropNav();
            }

            for (int pi = projectiles.Count - 1; pi >= 0; pi--)
            {
                if (projectiles[pi].MapPropId == propId)
                    DestroyProjectile(projectiles[pi], silent: false, reason: ProjectileEnd.Manual);
            }
        }

        /// <summary>Spawns a temporary airborne street prop (e.g. tossed by an ability) that floats for <paramref name="airDuration"/> as a combat-level shield.</summary>
        public DynamicMapProp SpawnAirborneProp(Unit owner, MapPropKind kind, Vector2 position, float yawRad,
            float airDuration, float peakHeight, byte shieldLevel)
        {
            if (!IsFinite(position)) position = owner?.Position ?? Vector2.Zero;
            if (Nav != null && Nav.IsLoaded)
            {
                byte zone = ResolvePropZone(position, owner?.Position ?? position);
                if (Nav.IsExterior(position.X, position.Y, zone)
                    || (zone == MapNavGrid.ZoneDuel && !Nav.IsWalkablePoint(position.X, position.Y)))
                    position = SettleOnNav(position, zone);
            }

            // Evict the oldest resting temporary prop if we hit the per-round cap (preserving active airborne/in-flight
            // and snow-arena upright props ahead of ordinary resting clutter).
            EvictTemporaryPropIfFull();

            var dp = new DynamicMapProp
            {
                Id = nextTempPropId++,
                Kind = kind,
                State = DynamicPropState.Airborne,
                Position = position,
                YawRad = float.IsFinite(yawRad) ? yawRad : 0f,
                Radius = MapPropDef.DefaultRadius(kind),
                AirElapsed = 0f,
                AirDuration = Math.Max(0.1f, airDuration),
                PeakHeight = Math.Max(0f, peakHeight),
                ShieldLevel = shieldLevel,
                OwnerId = owner?.Id ?? -1,
                Team = owner?.Team ?? -1,
            };
            dynamicProps.Add(dp);
            return dp;
        }

        /// <summary>Spawns a temporary resting interactive prop (e.g. snow-arena trees, lamp pillars, crates, benches).</summary>
        public DynamicMapProp SpawnRestingProp(MapPropKind kind, Vector2 position, float yawRad,
            DynamicPropFlags flags = DynamicPropFlags.None)
        {
            if (!IsFinite(position)) position = Vector2.Zero;
            if (Nav != null && Nav.IsLoaded)
            {
                byte zone = ResolvePropZone(position, position);
                if (Nav.IsExterior(position.X, position.Y, zone)
                    || (zone == MapNavGrid.ZoneDuel && !Nav.IsWalkablePoint(position.X, position.Y)))
                    position = SettleOnNav(position, zone);
            }

            EvictTemporaryPropIfFull();

            var dp = new DynamicMapProp
            {
                Id = nextTempPropId++,
                Kind = kind,
                State = DynamicPropState.Resting,
                Flags = flags,
                Position = position,
                YawRad = float.IsFinite(yawRad) ? yawRad : 0f,
                Radius = MapPropDef.DefaultRadius(kind),
                OwnerId = -1,
                Team = -1,
            };
            dynamicProps.Add(dp);
            return dp;
        }

        /// <summary>Removes all temporary dynamic props (and their electrification state) inside snow-arena <paramref name="slot"/>.</summary>
        public void RemoveTemporaryPropsInSnowSlot(int slot)
        {
            if (slot < 0 || slot >= MapNavGrid.MaxSnowArenaSlots) return;
            for (int i = dynamicProps.Count - 1; i >= 0; i--)
            {
                var dp = dynamicProps[i];
                if (!dp.IsTemporary) continue;
                if (MapNavGrid.SnowArenaSlotOf(dp.Position.X, dp.Position.Y) != slot) continue;
                int propId = dp.Id;
                dynamicProps.RemoveAt(i);
                for (int e = electrifiedProps.Count - 1; e >= 0; e--)
                    if (electrifiedProps[e].PropId == propId)
                        electrifiedProps.RemoveAt(e);
            }
            for (int u = 0; u < units.Count; u++)
            {
                var unit = units[u];
                for (int a = 0; a < unit.abilities.Count; a++)
                    unit.abilities[a].ClearInSnowSlot(this, unit, slot);
            }
        }

        void EvictTemporaryPropIfFull()
        {
            int tempCount = 0;
            int oldestNonSnowResting = -1;
            int oldestAnyResting = -1;
            int oldestNonSnow = -1;
            int oldestTemp = -1;
            for (int i = 0; i < dynamicProps.Count; i++)
            {
                var cur = dynamicProps[i];
                if (!cur.IsTemporary) continue;
                tempCount++;
                if (oldestTemp < 0) oldestTemp = i;
                if (!cur.IsSnowThemed && oldestNonSnow < 0) oldestNonSnow = i;
                if (cur.State == DynamicPropState.Resting)
                {
                    if (oldestAnyResting < 0) oldestAnyResting = i;
                    if (!cur.IsSnowThemed && oldestNonSnowResting < 0) oldestNonSnowResting = i;
                }
            }
            if (tempCount >= MaxTemporaryDynamicProps)
            {
                int evict = oldestNonSnowResting >= 0 ? oldestNonSnowResting
                    : oldestAnyResting >= 0 ? oldestAnyResting
                    : oldestNonSnow >= 0 ? oldestNonSnow
                    : oldestTemp;
                if (evict >= 0) dynamicProps.RemoveAt(evict);
            }
        }

        internal void ResetMapProps()
        {
            dynamicProps.Clear();
            nextTempPropId = DynamicMapProp.TempIdBase;
            SyncDynamicPropNav();
            ResetElectrifiedProps();
            ClearDustTrueSightZones();
        }

        void StepDynamicProps()
        {
            if (dynamicProps.Count == 0) return;
            for (int i = 0; i < dynamicProps.Count; i++)
            {
                var dp = dynamicProps[i];
                if (dp.State != DynamicPropState.Airborne || dp.AirDuration <= 1e-4f) continue;
                var owner = dp.OwnerId >= 0 ? GetUnit(dp.OwnerId) : null;
                float dt = TickDt * (owner != null ? owner.TimeScale : GlobalTimeScale);
                dp.AirElapsed += dt;
                if (dp.AirElapsed >= dp.AirDuration - Epsilon)
                {
                    dp.AirElapsed = dp.AirDuration;
                    dp.State = DynamicPropState.Resting;
                    dp.ShieldLevel = 0;
                }
            }
        }

        /// <summary>
        /// Resolves airborne shield-prop interception against enemy projectiles and enemy dashes:
        /// attacks with effective combat LVL &lt;= ShieldLevel are blocked/stopped at the prop;
        /// attacks with effective LVL &gt; ShieldLevel pierce and knock the prop down to Resting.
        /// </summary>
        void ResolveAirbornePropShields()
        {
            if (dynamicProps.Count == 0) return;

            for (int i = 0; i < dynamicProps.Count; i++)
            {
                var prop = dynamicProps[i];
                if (prop.State != DynamicPropState.Airborne || prop.ShieldLevel == 0) continue;

                var owner = prop.OwnerId >= 0 ? GetUnit(prop.OwnerId) : null;
                int cueUnitId = owner != null ? owner.Id : 0;

                // 1. Intercept enemy projectiles.
                for (int pi = 0; pi < projectiles.Count && prop.State == DynamicPropState.Airborne; pi++)
                {
                    var p = projectiles[pi];
                    if (p.PendingEnd != null || !p.Params.HitUnits
                        || (owner != null ? !IsProjectileHostileTo(p, owner) : p.Team == prop.Team)) continue;
                    float hitDist = p.Params.Radius + prop.Radius + 18f;
                    if (DistanceToSegment(prop.Position, p.From, p.Position) > hitDist) continue;

                    var attacker = EffectiveProjectileAttacker(p, GetUnit(p.SourceId));
                    int effAtkLvl = BoostLevelAgainst(attacker, owner, p.Params.Level,
                        minLevel: p.Params.CollideWithAttacks ? 0 : 1, isItem: p.SourceItem != ItemId.None);
                    int effDefLvl = BoostLevelAgainst(owner, attacker, prop.ShieldLevel);

                    if (effAtkLvl <= effDefLvl)
                    {
                        p.Position = ClosestPointOnSegment(prop.Position, p.From, p.Position);
                        p.PendingEnd = ProjectileEnd.Blocked;
                        EmitEvent(cueUnitId, SimEventKind.DefenseBlocked, position: prop.Position);
                    }
                    else
                    {
                        prop.State = DynamicPropState.Resting;
                        prop.ShieldLevel = 0;
                        prop.AirElapsed = prop.AirDuration;
                        EmitEvent(cueUnitId, SimEventKind.DefensePierced, position: prop.Position);
                    }
                }

                if (prop.State != DynamicPropState.Airborne) continue;

                // 2. Intercept enemy dashes.
                for (int ui = 0; ui < units.Count && prop.State == DynamicPropState.Airborne; ui++)
                {
                    var u = units[ui];
                    if (!u.IsAlive || (owner != null ? !AreHostile(u, owner) : u.Team == prop.Team) || u.Dash is not DashState dash) continue;
                    if (!dash.Moved || dash.PendingEnd != null) continue;
                    if (dash.Params.Level <= 0 && !dash.Params.ClashesAtZeroLevel) continue;

                    float hitDist = dash.Params.HitRadius + prop.Radius + 10f;
                    if (DistanceToSegment(prop.Position, dash.From, u.Position) > hitDist) continue;

                    int effAtkLvl = BoostLevelAgainst(u, owner, dash.Params.Level, dash.Params.LevelClampDelta,
                        minLevel: dash.Params.ClashesAtZeroLevel ? 0 : 1);
                    int effDefLvl = BoostLevelAgainst(owner, u, prop.ShieldLevel);

                    if (effAtkLvl <= effDefLvl)
                    {
                        u.Position = ClosestPointOnSegment(prop.Position, dash.From, u.Position);
                        dash.PendingEnd = DashEnd.Blocked;
                        EmitEvent(cueUnitId, SimEventKind.DefenseBlocked, position: prop.Position);
                    }
                    else
                    {
                        prop.State = DynamicPropState.Resting;
                        prop.ShieldLevel = 0;
                        prop.AirElapsed = prop.AirDuration;
                        EmitEvent(cueUnitId, SimEventKind.DefensePierced, position: prop.Position);
                    }
                }
            }
        }

        /// <summary>
        /// Checks whether an allied airborne shield prop sits between <paramref name="attackPosition"/> and
        /// <paramref name="target"/> to block or be pierced by non-projectile melee/AoE skills.
        /// </summary>
        internal DefenseResult TryResolveAirbornePropShield(Unit target, int effectiveAttack, Unit attacker, Vector2 attackPosition, Vector2? targetPosition)
        {
            if (target == null || dynamicProps.Count == 0) return DefenseResult.NoDefense;
            var targetPos = targetPosition ?? target.Position;
            var seg = targetPos - attackPosition;
            float segLenSq = seg.LengthSquared();

            for (int i = 0; i < dynamicProps.Count; i++)
            {
                var prop = dynamicProps[i];
                if (prop.State != DynamicPropState.Airborne || prop.ShieldLevel == 0)
                    continue;
                var propOwner = prop.OwnerId >= 0 ? GetUnit(prop.OwnerId) : null;
                bool shieldsTarget = propOwner != null ? AreAllies(propOwner, target) : (!IsFreeForAll && prop.Team == target.Team);
                if (!shieldsTarget)
                    continue;

                float hitR = prop.Radius + HullRadius + 35f;
                bool shields;
                if (segLenSq > 1e-4f)
                {
                    float segLen = MathF.Sqrt(segLenSq);
                    shields = DistanceToSegment(prop.Position, attackPosition, targetPos) <= hitR
                        && Vector2.Dot(prop.Position - attackPosition, seg) >= -prop.Radius * segLen;
                }
                else
                {
                    shields = Vector2.DistanceSquared(prop.Position, targetPos) <= hitR * hitR;
                }
                if (!shields) continue;

                var owner = prop.OwnerId >= 0 ? GetUnit(prop.OwnerId) : target;
                int cueUnitId = owner != null ? owner.Id : target.Id;
                int effDefLvl = BoostLevelAgainst(owner, attacker, prop.ShieldLevel);
                if (effectiveAttack <= effDefLvl)
                {
                    EmitEvent(cueUnitId, SimEventKind.DefenseBlocked, position: prop.Position);
                    return DefenseResult.Blocked;
                }

                prop.State = DynamicPropState.Resting;
                prop.ShieldLevel = 0;
                prop.AirElapsed = prop.AirDuration;
                EmitEvent(cueUnitId, SimEventKind.DefensePierced, position: prop.Position);
                return DefenseResult.Pierced;
            }
            return DefenseResult.NoDefense;
        }

        static Vector2 ClosestPointOnSegment(Vector2 point, Vector2 a, Vector2 b)
        {
            var ab = b - a;
            float ls = ab.LengthSquared();
            if (ls <= 1e-6f) return a;
            float t = Math.Clamp(Vector2.Dot(point - a, ab) / ls, 0f, 1f);
            return a + ab * t;
        }

        static bool BlocksHeroKnockbackProp(MapPropKind kind, DynamicPropState state) =>
            state == DynamicPropState.Airborne
            || kind == MapPropKind.Car
            || kind == MapPropKind.Tree
            || kind == MapPropKind.VendingMachine
            || kind == MapPropKind.Bench
            || kind == MapPropKind.StreetLamp;

        /// <summary>
        /// Traces segment [<paramref name="from"/>, <paramref name="to"/>] against intact static and resting/airborne dynamic map props,
        /// returning the earliest intersection point and outward normal.
        /// </summary>
        public bool TryFindPropSegmentHit(Vector2 from, Vector2 to, float radius, out int hitPropId, out Vector2 hitPoint, out Vector2 hitNormal) =>
            TryFindPropSegmentHitCore(from, to, radius, filter: null, projAbility: null, projSource: null, proj: null, out hitPropId, out hitPoint, out hitNormal);

        public bool TryFindPropSegmentHit(
            Vector2 from,
            Vector2 to,
            float radius,
            Func<int, MapPropKind, bool> filter,
            out int hitPropId,
            out Vector2 hitPoint,
            out Vector2 hitNormal) =>
            TryFindPropSegmentHitCore(from, to, radius, filter, projAbility: null, projSource: null, proj: null, out hitPropId, out hitPoint, out hitNormal);

        bool TryFindPropSegmentHitCore(
            Vector2 from,
            Vector2 to,
            float radius,
            Func<int, MapPropKind, bool> filter,
            Ability projAbility,
            Unit projSource,
            Projectile proj,
            out int hitPropId,
            out Vector2 hitPoint,
            out Vector2 hitNormal)
        {
            hitPropId = -1;
            hitPoint = to;
            hitNormal = default;
            var seg = to - from;
            float segLenSq = seg.LengthSquared();
            if (segLenSq <= 1e-6f) return false;
            float segLen = MathF.Sqrt(segLenSq);
            var dir = seg / segLen;
            float bestT = float.MaxValue;
            int bestStaticIndex = int.MaxValue;
            int bestPropId = -1;
            Vector2 bestPoint = to;
            Vector2 bestNormal = default;
            float extraR = MathF.Max(0f, radius);
            float segMinX = MathF.Min(from.X, to.X) - extraR;
            float segMaxX = MathF.Max(from.X, to.X) + extraR;
            float segMinY = MathF.Min(from.Y, to.Y) - extraR;
            float segMaxY = MathF.Max(from.Y, to.Y) + extraR;

            void TestCircle(int id, int staticIndex, MapPropKind kind, Vector2 center, float propRadius)
            {
                if (projAbility != null)
                {
                    if (!projAbility.ShouldStopProjectileOnProp(this, projSource, proj, id, kind)) return;
                }
                else if (filter != null)
                {
                    if (!filter(id, kind)) return;
                }
                else if (kind == MapPropKind.Manhole)
                {
                    return;
                }
                float r = propRadius + extraR;
                var oc = from - center;
                float b = Vector2.Dot(oc, dir);
                float c = oc.LengthSquared() - r * r;
                if (c <= 0f)
                {
                    if (Vector2.Dot(center - from, dir) <= 0f) return;
                    if (0f < bestT || (0f == bestT && staticIndex < bestStaticIndex))
                    {
                        bestT = 0f;
                        bestStaticIndex = staticIndex;
                        bestPropId = id;
                        bestPoint = from;
                        bestNormal = oc.LengthSquared() > 1e-6f ? Vector2.Normalize(oc) : -dir;
                    }
                    return;
                }
                if (b > 0f) return;
                float disc = b * b - c;
                if (disc < 0f) return;
                float t = -b - MathF.Sqrt(disc);
                if (t < 0f || t > segLen || t > bestT || (t == bestT && staticIndex >= bestStaticIndex)) return;
                bestT = t;
                bestStaticIndex = staticIndex;
                bestPropId = id;
                bestPoint = from + dir * t;
                var n = bestPoint - center;
                bestNormal = n.LengthSquared() > 1e-6f ? Vector2.Normalize(n) : -dir;
            }

            for (int i = 0; i < dynamicProps.Count; i++)
            {
                var dp = dynamicProps[i];
                if (dp.State == DynamicPropState.InFlight || dp.State == DynamicPropState.Broken) continue;
                float prR = dp.Radius;
                if (prR < 18f) continue;
                var pos = dp.Position;
                if (pos.X + prR < segMinX || pos.X - prR > segMaxX || pos.Y + prR < segMinY || pos.Y - prR > segMaxY)
                    continue;
                TestCircle(dp.Id, -1, dp.Kind, pos, prR);
            }
            if (Nav != null && Nav.PropCount > 0)
            {
                bool allowClutter = HasInteractivePropBatter();
                var props = Nav.Props;
                foreach (int i in Nav.QueryPropsInBounds(segMinX, segMinY, segMaxX, segMaxY))
                {
                    var pr = props[i];
                    float prR = pr.Radius;
                    if (prR < 18f) continue;
                    var pos = pr.Position;
                    if (pos.X + prR < segMinX || pos.X - prR > segMaxX || pos.Y + prR < segMinY || pos.Y - prR > segMaxY)
                        continue;
                    if (MapPropDef.IsProceduralClutterKind(pr.Kind) && !allowClutter) continue;
                    if (FindDynamicProp(pr.Id) != null) continue;
                    TestCircle(pr.Id, i, pr.Kind, pos, prR);
                }
            }
            hitPropId = bestPropId;
            hitPoint = bestPoint;
            hitNormal = bestNormal;
            return bestPropId >= 0;
        }

        /// <summary>Finds the first heavy or airborne prop along a knockback step that the knocked unit is actively moving TOWARD.</summary>
        internal bool TryFindKnockbackPropHit(Vector2 prevPos, Vector2 desired, out int hitPropId, out Vector2 hitPos)
        {
            hitPropId = -1;
            hitPos = default;
            var move = desired - prevPos;
            if (move.LengthSquared() <= 1e-6f) return false;

            float bestDistSq = float.MaxValue;
            int bestStaticIndex = int.MaxValue;
            float pad = HullRadius + 8f;
            float segMinX = MathF.Min(prevPos.X, desired.X) - pad;
            float segMaxX = MathF.Max(prevPos.X, desired.X) + pad;
            float segMinY = MathF.Min(prevPos.Y, desired.Y) - pad;
            float segMaxY = MathF.Max(prevPos.Y, desired.Y) + pad;

            // Check dynamic resting/airborne props first (skip tiny ground clutter like flat manholes/tires/cones).
            for (int i = 0; i < dynamicProps.Count; i++)
            {
                var dp = dynamicProps[i];
                if (dp.State == DynamicPropState.InFlight || dp.State == DynamicPropState.Broken) continue;
                if (!BlocksHeroKnockbackProp(dp.Kind, dp.State)) continue;
                var pos = dp.Position;
                float prR = dp.Radius;
                if (pos.X + prR < segMinX || pos.X - prR > segMaxX || pos.Y + prR < segMinY || pos.Y - prR > segMaxY)
                    continue;
                var toProp = pos - prevPos;
                if (Vector2.Dot(toProp, move) <= 0f) continue;
                float d2 = toProp.LengthSquared();
                if (d2 >= bestDistSq) continue;
                float hitR = prR + pad;
                if (DistanceToSegment(pos, prevPos, desired) <= hitR)
                {
                    bestDistSq = d2;
                    bestStaticIndex = -1;
                    hitPropId = dp.Id;
                    hitPos = pos;
                }
            }

            // Check untouched static heavy map props via the static spatial grid.
            if (Nav != null && Nav.PropCount > 0)
            {
                var props = Nav.Props;
                foreach (int i in Nav.QueryPropsInBounds(segMinX, segMinY, segMaxX, segMaxY))
                {
                    var pr = props[i];
                    if (!BlocksHeroKnockbackProp(pr.Kind, DynamicPropState.Resting)) continue;
                    var pos = pr.Position;
                    float prR = pr.Radius;
                    if (pos.X + prR < segMinX || pos.X - prR > segMaxX || pos.Y + prR < segMinY || pos.Y - prR > segMaxY)
                        continue;
                    var toProp = pos - prevPos;
                    if (Vector2.Dot(toProp, move) <= 0f) continue;
                    float d2 = toProp.LengthSquared();
                    if (d2 > bestDistSq || (d2 == bestDistSq && i >= bestStaticIndex)) continue;
                    if (FindDynamicProp(pr.Id) != null) continue;
                    float hitR = prR + pad;
                    if (DistanceToSegment(pos, prevPos, desired) <= hitR)
                    {
                        bestDistSq = d2;
                        bestStaticIndex = i;
                        hitPropId = pr.Id;
                        hitPos = pos;
                    }
                }
            }

            return hitPropId >= 0;
        }

        internal void WriteDynamicProps(BinaryWriter w)
        {
            w.Write(nextTempPropId);
            w.Write((ushort)dynamicProps.Count);
            for (int i = 0; i < dynamicProps.Count; i++)
            {
                var dp = dynamicProps[i];
                w.Write(dp.Id);
                w.Write((byte)dp.Kind);
                w.Write((byte)dp.State);
                w.Write((byte)dp.Flags);
                Write(w, dp.Position);
                w.Write(dp.YawRad);
                w.Write(dp.Radius);
                if (dp.State == DynamicPropState.Airborne)
                {
                    w.Write(dp.AirElapsed);
                    w.Write(dp.AirDuration);
                    w.Write(dp.PeakHeight);
                    w.Write(dp.ShieldLevel);
                    w.Write(dp.OwnerId);
                    w.Write((sbyte)dp.Team);
                }
                else if (dp.State == DynamicPropState.InFlight)
                {
                    w.Write(dp.PeakHeight);
                }
            }
            WriteElectrifiedProps(w);
        }

        internal void ReadDynamicProps(BinaryReader r)
        {
            int nextTemp = r.ReadInt32();
            if (nextTemp < DynamicMapProp.TempIdBase)
                throw new InvalidDataException("Bad temp prop sequence.");
            nextTempPropId = nextTemp;

            int count = r.ReadUInt16();
            if (count > MapNavGrid.MaxProps + MaxTemporaryDynamicProps + 16)
                throw new InvalidDataException("Bad dynamic prop count.");

            for (int i = 0; i < count; i++)
            {
                int id = r.ReadInt32();
                byte kindRaw = r.ReadByte();
                byte stateRaw = r.ReadByte();
                byte flagsRaw = r.ReadByte();
                var pos = ReadFiniteVector(r, "dynamic prop position");
                float yaw = r.ReadSingle();
                float radius = ReadFiniteNonNegative(r, "dynamic prop radius");
                if (id < 0 || kindRaw > (byte)MapPropKind.Manhole || stateRaw > (byte)DynamicPropState.Broken
                    || (flagsRaw & ~0x03) != 0 || !float.IsFinite(yaw))
                    throw new InvalidDataException("Bad dynamic prop header.");

                var state = (DynamicPropState)stateRaw;
                float airElapsed = 0f;
                float airDuration = 0f;
                float peakHeight = 0f;
                byte shieldLevel = 0;
                int ownerId = -1;
                int team = -1;
                if (state == DynamicPropState.Airborne)
                {
                    airElapsed = ReadFiniteNonNegative(r, "prop air elapsed");
                    airDuration = ReadFiniteNonNegative(r, "prop air duration");
                    peakHeight = ReadFiniteNonNegative(r, "prop peak height");
                    shieldLevel = r.ReadByte();
                    ownerId = r.ReadInt32();
                    team = r.ReadSByte();
                    if (airDuration > 30f || shieldLevel > 6 || (ownerId != -1 && GetUnit(ownerId) == null))
                        throw new InvalidDataException("Bad airborne prop state.");
                }
                else if (state == DynamicPropState.InFlight)
                {
                    peakHeight = ReadFiniteNonNegative(r, "in-flight prop start height");
                    if (peakHeight > 3000f)
                        throw new InvalidDataException("Bad in-flight prop start height.");
                }

                DynamicMapProp dp;
                if (i < dynamicProps.Count)
                {
                    dp = dynamicProps[i];
                }
                else
                {
                    dp = new DynamicMapProp();
                    dynamicProps.Add(dp);
                }
                dp.Id = id;
                dp.Kind = (MapPropKind)kindRaw;
                dp.State = state;
                dp.Flags = (DynamicPropFlags)flagsRaw;
                dp.Position = pos;
                dp.YawRad = yaw;
                dp.Radius = radius;
                dp.AirElapsed = airElapsed;
                dp.AirDuration = airDuration;
                dp.PeakHeight = peakHeight;
                dp.ShieldLevel = shieldLevel;
                dp.OwnerId = ownerId;
                dp.Team = team;
            }
            if (dynamicProps.Count > count)
                dynamicProps.RemoveRange(count, dynamicProps.Count - count);
            SyncDynamicPropNav();
            ReadElectrifiedProps(r);
        }
    }
}
