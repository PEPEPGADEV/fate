using System.Collections.Generic;
using Fbt.Core;
using UnityEngine;

namespace Fbt.View
{
    public sealed partial class UnitViews
    {
        readonly HashSet<int> heiElectrifiedIndividualIds = new HashSet<int>();
        readonly List<Renderer[]> heiShadowChargeRimCaches = new List<Renderer[]>(24);
        float nextPropShockSfxIn;

        void SyncHeiShadowChargeVisuals(Unit heiUnit, HeiR r, bool ownHeroUnit)
        {
            if (heiUnit == null || !heiUnit.IsAlive || r == null || !r.ShadowActive || r.ShadowHostId < 0)
                return;
            var world = boundClient?.World;
            if (world == null || world.Rounds.InBuyPhase)
                return;

            var ownUnit = world.GetUnit(boundClient.OwnUnitId);
            bool sameTeam = ownHeroUnit || ownUnit == null || ownUnit.Team == heiUnit.Team;
            if (!sameTeam) return;

            var host = world.GetUnit(r.ShadowHostId);
            if (host == null || !host.IsAlive) return;

            if (!EnsureHeiComboElectricAssets()) return;

            float chargeRadius = r.CurrentShadowChargeRadius;
            float frac = 0.72f + 0.28f * r.ShadowChargeFraction;
            if (chargeRadius <= 1f) return;

            var hostSim = host.Position;
            Vector3 hostWorld = WorldScale.ToWorld(hostSim);
            float t = heiComboAmbientTime;

            if (heiComboHazardRingTex != null)
            {
                float pulse = 0.84f + 0.16f * Mathf.Sin(t * (4.2f + 2.6f * frac));
                float alpha = Mathf.Lerp(0.32f, 0.62f, frac) * pulse;
                Color ringTint = Color.Lerp(
                    new Color(0.18f, 0.76f, 1.25f, alpha),
                    new Color(0.45f, 0.96f, 1.50f, alpha),
                    frac);
                groundDecalDrawList.Add(new HoverOutlineRenderFeature.GroundDecalEntry
                {
                    Center = hostWorld,
                    Diameter = SimRadiusToDecalDiameter(chargeRadius),
                    Height = 8.0f,
                    YawDeg = (t * 6.5f) % 360f,
                    Texture = heiComboHazardRingTex,
                    Tint = ringTint,
                    Additive = true,
                });

                if (chargeRadius > HeiTalents.ShadowAutoElectrifyRadius + 10f)
                {
                    groundDecalDrawList.Add(new HoverOutlineRenderFeature.GroundDecalEntry
                    {
                        Center = hostWorld,
                        Diameter = SimRadiusToDecalDiameter(HeiTalents.ShadowAutoElectrifyRadius),
                        Height = 8.0f,
                        YawDeg = (-t * 11.0f) % 360f,
                        Texture = heiComboHazardRingTex,
                        Tint = new Color(0.58f, 0.98f, 1.45f, alpha * 0.78f),
                        Additive = true,
                    });
                }
            }

            if (mapPropViews == null) return;

            int highlighted = 0;
            const int maxHighlight = 24;

            var dynProps = world.DynamicProps;
            for (int i = 0; i < dynProps.Count && highlighted < maxHighlight; i++)
            {
                var dp = dynProps[i];
                if (dp.State != DynamicPropState.Resting && dp.State != DynamicPropState.Airborne) continue;
                if (!MapPropDef.IsConductiveKind(dp.Kind)) continue;
                if (!HeiR.CanShadowPullProp(world, dp.Id, hostSim, dp.Position, chargeRadius, out _)) continue;
                if (TryAppendShadowChargePropHighlight(dp.Id, dp.Position, dp.Radius, ownUnit, frac, t, highlighted))
                    highlighted++;
            }

            if (world.Nav != null && highlighted < maxHighlight)
            {
                var staticProps = world.Nav.Props;
                for (int i = 0; i < staticProps.Length && highlighted < maxHighlight; i++)
                {
                    var def = staticProps[i];
                    if (!MapPropDef.IsConductiveKind(def.Kind)) continue;
                    if (world.FindDynamicProp(def.Id) != null || !world.IsMapPropAvailable(def.Id)) continue;
                    if (!HeiR.CanShadowPullProp(world, def.Id, hostSim, def.Position, chargeRadius, out _)) continue;
                    if (TryAppendShadowChargePropHighlight(def.Id, def.Position, def.Radius, ownUnit, frac, t, highlighted))
                        highlighted++;
                }
            }
        }

        bool TryAppendShadowChargePropHighlight(
            int propId, System.Numerics.Vector2 propPos, float propRadius,
            Unit viewer, float chargeFrac, float time, int cacheIndex)
        {
            if (!IsConductivePropVisible(propPos, propRadius, viewer)) return false;
            if (!mapPropViews.TryGetPropVisual(propId, out var rend, out _, out _, out _) || rend == null)
                return false;

            while (heiShadowChargeRimCaches.Count <= cacheIndex)
                heiShadowChargeRimCaches.Add(new Renderer[1]);
            var cache = heiShadowChargeRimCaches[cacheIndex];
            cache[0] = rend;

            float pulse = 0.65f + 0.35f * Mathf.Sin(time * 7.5f + propId * 1.13f);
            float strength = Mathf.Lerp(0.45f, 0.92f, chargeFrac) * pulse;
            statusDrawList.Add(new HoverOutlineRenderFeature.StatusDrawEntry
            {
                Renderers = cache,
                Fill = new Color(0.06f, 0.42f, 1.00f, 0.015f * strength),
                Rim = new Color(0.32f, 0.94f, 1.00f, 0.72f * strength),
                RimPower = 3.2f,
            });
            return true;
        }

        void HandleHeiEElectrifyPropCue(HeiLoadoutView hv, Entry e, Unit unit, in SimEvent ev, bool hidden)
        {
            if (unit == null) return;
            bool posVis = IsPointVisible(ev.Position);
            if (!posVis && hidden) return;

            Vector3 propPos = WorldScale.ToWorld(ev.Position);
            if (posVis)
                SpawnHeiQElectricSnap(propPos + Vector3.up * 0.72f, scale: 0.78f, duration: 0.20f);

            PlayHeiCueSfxVariant(e, hv, unit, hidden, propPos + Vector3.up * 0.72f,
                HeiSfxChannel.ElectricShock, PickHeiElectricClip, 0.46f, allowPositionalWhenHidden: posVis);
        }

        void HandlePropShockedEvent(Entry e, Unit caster, in SimEvent ev, bool own)
        {
            int propId = ev.AbilityIndex;
            int victimId = ev.SecondaryId;
            Entry victimEntry = FindUnitEntryById(victimId);
            bool victimVisible = victimEntry != null && victimEntry.Transform != null
                && victimEntry.Transform.gameObject.activeSelf && !victimEntry.HiddenByFog && !victimEntry.MeshHidden;
            if (!IsPointVisible(ev.Position) && !victimVisible) return;

            var world = boundClient?.World;
            Vector3 propWorld = WorldScale.ToWorld(ev.Position) + Vector3.up * 0.95f;
            if (propId >= 0 && mapPropViews != null
                && mapPropViews.TryGetPropVisual(propId, out _, out var propBounds, out _, out var propTop))
            {
                MapPropKind kind = world != null ? world.GetMapPropKind(propId) : MapPropKind.Car;
                propWorld = kind == MapPropKind.StreetLamp ? propTop : propBounds.center;
            }

            Vector3 victimGround = victimEntry?.Transform != null
                ? victimEntry.Transform.position
                : WorldScale.ToWorld(ev.Position);
            Vector3 victimWorld = victimEntry?.Transform != null
                ? victimGround + Vector3.up * 1.05f
                : propWorld;

            int clockId = victimEntry != null ? victimId : (caster != null ? caster.Id : -1);
            SpawnHeiComboPropBolt(propWorld, victimId, victimWorld);

            Quaternion randYaw = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
            var jolt = SpawnTimed(AbilityVisual.HeiQShockJoltFx, caster, -1, null, 0.40f, victimWorld, randYaw, destroyImmediate: true);
            if (jolt != null) { jolt.SetUniformScale(1.18f); jolt.SetHueShift(0.38f); jolt.BindClock(clockId, 1.30f); }

            var dischargeRing = SpawnTimed(AbilityVisual.HeiQDischargeRingFx, caster, -1, null, 0.36f,
                victimGround + Vector3.up * 0.10f, randYaw, destroyImmediate: true);
            if (dischargeRing != null) { dischargeRing.SetUniformScale(0.56f); dischargeRing.BindClock(clockId, 1.45f); dischargeRing.Mdx?.Step(0.04f); }

            const float propBurstScale = 0.50f;
            var propBurst = SpawnTimed(AbilityVisual.HeiQHitBurstFx, caster, -1, null, 0.28f,
                propWorld - Vector3.up * (HeiQHitBurstNativeY * propBurstScale), randYaw, destroyImmediate: true);
            if (propBurst != null) { propBurst.SetUniformScale(propBurstScale); propBurst.BindClock(clockId, 1.55f); propBurst.Mdx?.Step(0.06f); }

            bool selfSurge = victimId == ev.UnitId;
            if (selfSurge)
                PlayHeiPosSfxVariant(null, caster, victimWorld, HeiSfxChannel.SelfSurge, PickHeiElectricClip, 0.36f);
            else
                PlayHeiPosSfxVariant(null, caster, victimWorld, HeiSfxChannel.ElectricShock, PickHeiElectricClip, 0.50f);

            bool localVictim = boundClient != null && victimId == boundClient.OwnUnitId;
            if (selfSurge)
            {
                if (localVictim)
                    FollowCamera.Shake(0.65f, 0.06f);
            }
            else if (localVictim)
                FollowCamera.Shake(2.2f, 0.12f);
            else if (own)
                FollowCamera.Shake(1.4f, 0.08f);
        }

        static bool IsEnemyOfGlobalPropElectrifier(Simulation world, Unit viewer)
        {
            if (world == null || viewer == null) return false;
            var units = world.Units;
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (u == null || u.Kind != UnitKind.Hero || u.Team == viewer.Team) continue;
                for (int a = 0; a < u.Abilities.Count; a++)
                    if (u.Abilities[a].ElectrifiesConductivePropsActive(u))
                        return true;
            }
            return false;
        }

        static Projectile FindLivePropProjectile(Simulation drawnWorld, int propId)
        {
            if (drawnWorld == null || propId < 0) return null;
            var projs = drawnWorld.Projectiles;
            for (int i = 0; i < projs.Count; i++)
                if (projs[i].MapPropId == propId)
                    return projs[i];
            return null;
        }

        bool IsConductivePropVisible(System.Numerics.Vector2 propPos, float propRadius, Unit viewer)
        {
            if (IsPointVisible(propPos)) return true;
            if (viewer == null || propRadius <= 18f) return false;
            var toViewer = viewer.Position - propPos;
            float lenSq = toViewer.LengthSquared();
            if (lenSq <= 1e-4f) return false;
            float len = Mathf.Sqrt(lenSq);
            float step = Mathf.Min(len, propRadius);
            return IsPointVisible(propPos + toViewer * (step / len));
        }

        void UpdateHeiComboPropArcs(Simulation drawnWorld, Unit viewer, Camera cam)
        {
            if (heiComboPropArcFrame == Time.frameCount) return;
            heiComboPropArcFrame = Time.frameCount;

            bool globalBlackout = drawnWorld != null && drawnWorld.AreConductivePropsElectrified;
            var individual = drawnWorld?.ElectrifiedProps;
            bool hasIndividual = individual != null && individual.Count > 0;
            if ((!globalBlackout && !hasIndividual) || !EnsureHeiComboElectricAssets())
            {
                DisableAllHeiComboPropArcs();
                return;
            }

            System.Numerics.Vector2 scanOrigin = ResolveHeiComboPropScanOrigin(viewer);
            const float maxDistSq = HeiComboPropArcScanRadius * HeiComboPropArcScanRadius;
            int count = 0;
            heiElectrifiedIndividualIds.Clear();

            if (hasIndividual)
            {
                for (int i = 0; i < individual.Count; i++)
                {
                    var ep = individual[i];
                    if (ep.Remaining <= 1e-4f || ep.PropId < 0) continue;
                    var dp = drawnWorld.FindDynamicProp(ep.PropId);
                    if (dp != null && dp.State == DynamicPropState.Broken) continue;

                    MapPropKind kind;
                    System.Numerics.Vector2 simPos;
                    float radius;
                    float yawRad = 0f;
                    float extraHeightM = 0f;
                    float shockRange = ep.ShockRange;

                    if (dp != null && dp.State == DynamicPropState.InFlight)
                    {
                        var liveProj = FindLivePropProjectile(drawnWorld, ep.PropId);
                        if (liveProj == null) continue;
                        var projSource = drawnWorld.GetUnit(liveProj.SourceId);
                        bool ownProj = boundClient != null && projSource != null
                            && IsLocalOwned(drawnWorld, projSource, boundClient.OwnUnitId);
                        simPos = SampleTrackedProjectileSimPos(liveProj, drawnWorld, frameInterpT, ownProj, out _, out _);
                        kind = dp.Kind;
                        radius = dp.Radius;
                        yawRad = dp.YawRad;
                        if (liveProj.Variant != 0 && dp.PeakHeight > 1e-2f)
                        {
                            float frac = liveProj.Distance > 1e-3f ? Mathf.Clamp01(liveProj.Traveled / liveProj.Distance) : 0f;
                            extraHeightM = dp.PeakHeight * WorldScale.MetersPerUnit * (1f - frac * frac);
                        }
                        shockRange = 0f;
                    }
                    else
                    {
                        if (!drawnWorld.TryGetMapPropInfo(ep.PropId, out kind, out simPos, out radius, out _))
                            continue;
                        yawRad = dp != null
                            ? dp.YawRad
                            : (drawnWorld.Nav != null && (uint)ep.PropId < (uint)drawnWorld.Nav.PropCount
                                ? drawnWorld.Nav.Props[ep.PropId].YawRad : 0f);
                        if (dp != null)
                            extraHeightM = dp.CurrentHeight * WorldScale.MetersPerUnit;
                    }

                    float d2 = System.Numerics.Vector2.DistanceSquared(scanOrigin, simPos);
                    if (d2 > maxDistSq || !IsConductivePropVisible(simPos, radius, viewer)) continue;

                    heiElectrifiedIndividualIds.Add(ep.PropId);
                    InsertConductivePropCandidate(ref count, new ConductivePropCandidate
                    {
                        PropId = ep.PropId,
                        Kind = kind,
                        SimPos = simPos,
                        Radius = radius,
                        YawRad = yawRad,
                        ExtraHeightMeters = extraHeightM,
                        DistSq = d2,
                        ShockRange = shockRange,
                        EnemyHighlight = viewer != null && ep.Team >= 0 && viewer.Team != ep.Team,
                    });
                }
            }

            if (globalBlackout)
            {
                float globalShockRange = ResolveActivePropShockRange(drawnWorld);
                bool globalEnemyHighlight = IsEnemyOfGlobalPropElectrifier(drawnWorld, viewer);

                var dynProps = drawnWorld.DynamicProps;
                for (int i = 0; i < dynProps.Count; i++)
                {
                    var dp = dynProps[i];
                    if (dp.State != DynamicPropState.Resting && dp.State != DynamicPropState.Airborne) continue;
                    if (!MapPropDef.IsConductiveKind(dp.Kind) || heiElectrifiedIndividualIds.Contains(dp.Id)) continue;
                    float d2 = System.Numerics.Vector2.DistanceSquared(scanOrigin, dp.Position);
                    if (d2 > maxDistSq || !IsConductivePropVisible(dp.Position, dp.Radius, viewer)) continue;
                    InsertConductivePropCandidate(ref count, new ConductivePropCandidate
                    {
                        PropId = dp.Id,
                        Kind = dp.Kind,
                        SimPos = dp.Position,
                        Radius = dp.Radius,
                        YawRad = dp.YawRad,
                        ExtraHeightMeters = dp.CurrentHeight * WorldScale.MetersPerUnit,
                        DistSq = d2,
                        ShockRange = globalShockRange,
                        EnemyHighlight = globalEnemyHighlight,
                    });
                }

                if (drawnWorld.Nav != null)
                {
                    var staticProps = drawnWorld.Nav.Props;
                    for (int i = 0; i < staticProps.Length; i++)
                    {
                        var def = staticProps[i];
                        if (!MapPropDef.IsConductiveKind(def.Kind) || heiElectrifiedIndividualIds.Contains(def.Id)) continue;
                        if (drawnWorld.FindDynamicProp(def.Id) != null || !drawnWorld.IsMapPropAvailable(def.Id)) continue;
                        float d2 = System.Numerics.Vector2.DistanceSquared(scanOrigin, def.Position);
                        if (d2 > maxDistSq || !IsConductivePropVisible(def.Position, def.Radius, viewer)) continue;
                        InsertConductivePropCandidate(ref count, new ConductivePropCandidate
                        {
                            PropId = def.Id,
                            Kind = def.Kind,
                            SimPos = def.Position,
                            Radius = def.Radius,
                            YawRad = def.YawRad,
                            ExtraHeightMeters = 0f,
                            DistSq = d2,
                            ShockRange = globalShockRange,
                            EnemyHighlight = globalEnemyHighlight,
                        });
                    }
                }
            }

            if (count == 0)
            {
                DisableAllHeiComboPropArcs();
                return;
            }

            heiComboAmbientAnyActive = true;
            Vector3 camPos = cam != null ? cam.transform.position : (Own != null ? Own.position + new Vector3(0f, 14f, -11f) : new Vector3(0f, 14f, -11f));
            Quaternion camRot = cam != null ? cam.transform.rotation : Quaternion.Euler(50f, 0f, 0f);

            for (int i = 0; i < count; i++)
            {
                var rig = GetOrCreateHeiAmbientPropRig(i);
                if (!rig.Root.activeSelf) rig.Root.SetActive(true);
                UpdateHeiAmbientPropRig(rig, in heiComboPropCandidates[i], viewer, camPos, camRot);
            }

            for (int i = count; i < heiComboAmbientProps.Count; i++)
            {
                var rig = heiComboAmbientProps[i];
                if (rig?.Root != null && rig.Root.activeSelf)
                    rig.Root.SetActive(false);
            }
        }

        System.Numerics.Vector2 ResolveHeiComboPropScanOrigin(Unit viewer)
        {
            if (viewer != null && boundClient?.World != null && boundClient.World.IsVisionIsolated(viewer))
                return viewer.Position;

            var cam = Camera.main;
            if (cam != null)
            {
                Vector3 fwd = cam.transform.forward;
                if (fwd.y < -0.05f)
                {
                    float groundY = viewer != null ? WorldScale.ToWorld(viewer.Position).y : 0f;
                    float t = Mathf.Clamp((groundY - cam.transform.position.y) / fwd.y, 0f, 80f);
                    return WorldScale.ToSim(cam.transform.position + fwd * t);
                }
            }
            if (viewer != null) return viewer.Position;
            if (Own != null) return WorldScale.ToSim(Own.position);
            return System.Numerics.Vector2.Zero;
        }

        void InsertConductivePropCandidate(ref int count, in ConductivePropCandidate cand)
        {
            if (count == MaxHeiComboPropArcs && cand.DistSq >= heiComboPropCandidates[count - 1].DistSq)
                return;

            int insertAt = count < MaxHeiComboPropArcs ? count++ : count - 1;
            while (insertAt > 0 && cand.DistSq < heiComboPropCandidates[insertAt - 1].DistSq)
            {
                heiComboPropCandidates[insertAt] = heiComboPropCandidates[insertAt - 1];
                insertAt--;
            }
            heiComboPropCandidates[insertAt] = cand;
        }
    }
}
