using System.Collections.Generic;
using Fbt.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace Fbt.View
{
    public sealed partial class UnitViews
    {
        const int HeiRPerimeterSegments = 64;

        struct HeiShadowHasteGhostState
        {
            public float NextAfterimageIn;
            public Vector3 LastPos;
            public bool HasLastPos;
        }

        readonly Dictionary<int, HeiShadowHasteGhostState> heiShadowHasteGhosts = new Dictionary<int, HeiShadowHasteGhostState>(4);

        sealed class HeiRDomainRig
        {
            public GameObject Root;
            public MeshRenderer GroundRenderer;
            public MaterialPropertyBlock GroundBlock = new MaterialPropertyBlock();
            public LineRenderer OuterRing;
            public LineRenderer ElectricRing;
            public ElectricQuadSlot TargetTether;
            public float Intensity;
            public float Phase;
            public float NextAmbientFxIn;
            public float LastRadiusMeters = 3.5f;
            public Vector3 LastCenterWorld;
            public bool Visible;
        }

        static HeiRDomainRig EnsureHeiRDomainRig(UnitViews owner, HeiLoadoutView hv)
        {
            if (hv.StormRig != null) return hv.StormRig;
            if (!EnsureHeiShadowAssets()) return null;

            var rig = new HeiRDomainRig();
            rig.Root = new GameObject("HeiRStormDomain");
            rig.Root.transform.SetParent(owner.transform, false);

            var groundGo = new GameObject("StormGroundVortex");
            groundGo.transform.SetParent(rig.Root.transform, false);
            groundGo.transform.localPosition = new Vector3(0f, 0.045f, 0f);
            groundGo.AddComponent<MeshFilter>().sharedMesh = heiShadowGroundMesh;
            var gmr = groundGo.AddComponent<MeshRenderer>();
            gmr.sharedMaterial = heiShadowGroundMat;
            gmr.shadowCastingMode = ShadowCastingMode.Off;
            gmr.receiveShadows = false;
            rig.GroundRenderer = gmr;

            rig.OuterRing = CreateHeiArcLine(rig.Root.transform, "StormOuterRing", HeiRPerimeterSegments, 0.075f, 0.075f, additive: false);
            rig.OuterRing.loop = true;

            rig.ElectricRing = CreateHeiArcLine(rig.Root.transform, "StormElectricRing", HeiRPerimeterSegments, 0.028f, 0.028f, additive: true);
            rig.ElectricRing.loop = true;

            EnsureHeiComboElectricAssets();
            rig.TargetTether = heiElectricBoltMat != null ? CreateElectricQuadSlot(rig.Root.transform, "StormTargetTether", heiElectricBoltMat) : null;

            rig.Root.SetActive(false);
            hv.StormRig = rig;
            return rig;
        }

        static void HideHeiRDomainRig(HeiLoadoutView hv)
        {
            var rig = hv?.StormRig;
            if (rig == null) return;
            rig.Intensity = 0f;
            rig.Visible = false;
            if (rig.TargetTether?.Renderer != null && rig.TargetTether.Renderer.enabled)
                rig.TargetTether.Renderer.enabled = false;
            if (rig.Root != null && rig.Root.activeSelf)
                rig.Root.SetActive(false);
        }

        static void DestroyHeiRDomainRig(HeiLoadoutView hv)
        {
            var rig = hv?.StormRig;
            if (rig == null) return;
            if (rig.Root != null) Destroy(rig.Root);
            hv.StormRig = null;
        }

        void StepHeiShadowExitHasteAfterimages(Entry e, Unit unit)
        {
            if (unit == null) return;
            bool hasteActive = unit.IsAlive && HeiShadowExitHasteModifier.Of(unit) != null;
            if (!hasteActive)
            {
                heiShadowHasteGhosts.Remove(unit.Id);
                return;
            }
            bool hidden = e == null || e.Transform == null || e.HiddenByFog || e.MeshHidden;
            if (hidden || wasWorldPaused || e.ModelPrefab == null) return;

            heiShadowHasteGhosts.TryGetValue(unit.Id, out var st);
            Vector3 curPos = e.Transform.position;
            bool moving = unit.MoveTarget.HasValue || unit.Dash != null
                || (st.HasLastPos && (curPos - st.LastPos).sqrMagnitude > 0.0004f);
            st.LastPos = curPos;
            st.HasLastPos = true;

            float dt = frameDt * Mathf.Max(0.05f, unit.TimeScale);
            st.NextAfterimageIn = Mathf.Max(0f, st.NextAfterimageIn - dt);
            if (moving && st.NextAfterimageIn <= 0f)
            {
                st.NextAfterimageIn = 0.075f;
                string clip = !string.IsNullOrEmpty(e.Clip) ? e.Clip : "walk";
                float clipTime = e.Animation != null && e.Animation[clip] is AnimationState animSt ? animSt.time : 0f;
                SpawnIkkiAfterimage(
                    e.ModelPrefab,
                    curPos,
                    e.Transform.rotation,
                    clip,
                    clipTime,
                    ownerEntryIndex: entries.IndexOf(e),
                    timeScale: unit.TimeScale,
                    animRate: 0f,
                    freezeDuration: 0f,
                    startAlpha: 0.56f,
                    fadeDelay: 0f,
                    fadeDuration: 0.28f,
                    tint: HeiShadowAfterimageTint,
                    glow: new Color(0.14f, 0.72f, 1.00f, 0.72f));
            }
            heiShadowHasteGhosts[unit.Id] = st;
        }

        void SyncHeiRMarkedEnemyHighlights(Unit heiUnit)
        {
            if (heiUnit == null) return;
            for (int i = 0; i < entries.Count; i++)
            {
                var targetEntry = entries[i];
                var u = targetEntry.CurrentUnit;
                if (u == null || !u.IsAlive || u.Team == heiUnit.Team
                    || targetEntry.HiddenByFog || targetEntry.MeshHidden || targetEntry.Renderers == null)
                    continue;
                var mark = HeiRMarkModifier.Of(u, heiUnit);
                if (mark == null) continue;
                float pulse = 0.68f + 0.32f * Mathf.Sin(heiComboAmbientTime * 5.2f + u.Id * 1.1f);
                float intensity = Mathf.Lerp(0.48f, 0.85f, mark.Stacks / 5f) * pulse;
                statusDrawList.Add(new HoverOutlineRenderFeature.StatusDrawEntry
                {
                    Renderers = targetEntry.Renderers,
                    Skip = targetEntry.Ring,
                    Fill = new Color(0.08f, 0.46f, 1.00f, 0.045f * intensity),
                    Rim = new Color(0.32f, 0.92f, 1.00f, 0.76f * intensity),
                    RimPower = 2.8f,
                });
            }
        }

        void SyncHeiRDomain(Entry e, HeiLoadoutView hv, Unit unit, bool ownHeroUnit)
        {
            StepHeiShadowExitHasteAfterimages(e, unit);
            SyncHeiRMarkedEnemyHighlights(unit);

            var r = HeiR.Of(unit);
            SyncHeiShadowHostMark(hv, unit, r, ownHeroUnit);

            bool shadowEntering = unit != null && unit.IsAlive && r != null && r.IsShadowEntering(unit);
            bool castingR = unit != null && unit.IsAlive && r != null && unit.Casting == r && !shadowEntering;
            bool stormActive = unit != null && unit.IsAlive && r != null && r.Vanished;
            bool active = castingR || stormActive;

            if (unit != null && unit.IsAlive && r != null && unit.Casting == r && (r.CastFromW || shadowEntering))
            {
                bool visibleEnter = e?.Transform != null && (ownHeroUnit || (!e.HiddenByFog && !e.MeshHidden));
                if (visibleEnter && !wasWorldPaused && EnsureHeiShadowAssets())
                    StepHeiShadowEnterFx(e, hv, unit, r);
            }

            Vector3 centerWorld = hv.StormRig != null ? hv.StormRig.LastCenterWorld : Vector3.zero;
            bool castTargetLocked = castingR && r.CastIsTargeted
                && unit.CastTarget.Unit is Unit lockTarget && lockTarget.IsAlive;
            bool singleLock = (stormActive && r.IsSingleTargetLock) || castTargetLocked;
            float radiusM = singleLock
                ? (stormActive ? 1.85f : 1.55f)
                : (r != null ? r.Radius * WorldScale.MetersPerUnit : 3.5f);
            bool spotVisible = false;
            if (active)
            {
                var simCenter = stormActive
                    ? r.StormCenter
                    : (castTargetLocked ? unit.CastTarget.Unit.Position : unit.Position);
                spotVisible = ownHeroUnit || IsPointVisible(simCenter);
                centerWorld = WorldScale.ToWorld(simCenter);
            }

            if (!active && (hv.StormRig == null || hv.StormRig.Intensity <= 0.005f))
            {
                HideHeiRDomainRig(hv);
                return;
            }
            if (active && !spotVisible)
            {
                HideHeiRDomainRig(hv);
                return;
            }

            var rig = active ? EnsureHeiRDomainRig(this, hv) : hv.StormRig;
            if (rig == null || rig.Root == null) return;

            float dt = wasWorldPaused ? 0f : frameDt * Mathf.Max(0.05f, unit != null ? unit.TimeScale : 1f);
            float speedMult = HeiR.EffectiveStormSpeed(unit);
            float castFrac = 1f;
            float targetIntensity = 0f;
            float ringScale = 1f;

            if (castingR)
            {
                float castTotal = Mathf.Max(0.05f, r.CastTimeFor(unit));
                castFrac = Mathf.Clamp01(1f - unit.CastRemaining / castTotal);
                targetIntensity = Mathf.Lerp(0.32f, 0.92f, castFrac);
                ringScale = Mathf.Lerp(0.42f, 1.00f, SmoothStep01(castFrac));
                rig.LastCenterWorld = centerWorld;
                rig.LastRadiusMeters = radiusM;
            }
            else if (stormActive)
            {
                targetIntensity = 1.08f;
                ringScale = 1.00f;
                rig.LastCenterWorld = centerWorld;
                rig.LastRadiusMeters = radiusM;
            }
            else
            {
                centerWorld = rig.LastCenterWorld;
                radiusM = rig.LastRadiusMeters;
            }

            float fadeRate = active ? 8.5f : 4.2f;
            rig.Intensity = Mathf.MoveTowards(rig.Intensity, targetIntensity, dt * fadeRate);
            float spinRate = stormActive ? 2.15f * speedMult : 1.10f;
            rig.Phase += dt * spinRate;

            if (rig.Intensity <= 0.005f)
            {
                HideHeiRDomainRig(hv);
                return;
            }

            if (!rig.Root.activeSelf) rig.Root.SetActive(true);
            rig.Visible = true;
            rig.Root.transform.position = centerWorld;

            float drawRadius = radiusM * ringScale;
            if (rig.GroundRenderer != null)
            {
                float discDiam = drawRadius * 2.16f;
                rig.GroundRenderer.transform.localScale = new Vector3(discDiam, 1f, discDiam);
                rig.GroundBlock.SetFloat(IdHeiShadowIntensity, rig.Intensity * (stormActive ? 0.96f : 0.72f));
                rig.GroundBlock.SetFloat(IdHeiShadowProgress, 0f);
                rig.GroundBlock.SetFloat(IdHeiShadowPhase, rig.Phase);
                rig.GroundBlock.SetFloat(IdHeiShadowSeed, 2.7f);
                rig.GroundRenderer.SetPropertyBlock(rig.GroundBlock);
            }

            UpdateHeiRPerimeterRings(rig, centerWorld, drawRadius, stormActive, castFrac);

            if (rig.TargetTether != null)
            {
                bool drawTether = false;
                if (castTargetLocked && e?.Transform != null && !e.HiddenByFog && !e.MeshHidden)
                {
                    Vector3 from = e.Transform.position + Vector3.up * 1.10f;
                    Vector3 to = centerWorld + Vector3.up * 1.02f;
                    // Skip tether ribbon on long cross-map 4/5-stack global casts so it never stretches across buildings.
                    if ((to - from).sqrMagnitude <= 9.0f * 9.0f)
                    {
                        drawTether = true;
                        var cam = Camera.main;
                        Vector3 camPos = cam != null ? cam.transform.position : to + new Vector3(0f, 12f, -10f);
                        int tick = Mathf.FloorToInt(rig.Phase * 28f) + unit.Id * 7;
                        PlaceElectricRibbon(rig.TargetTether, from, to, Mathf.Lerp(0.38f, 0.68f, castFrac), camPos, pullTowardCam: 0.14f, lengthPad: 1.20f);
                        ApplyElectricBlock(rig.TargetTether, 2f, 4f, (tick * 3) & 7, (tick & 1) != 0, 1.10f + 0.95f * castFrac, HeiElecArcOuter, HeiElecArcCore);
                    }
                }
                if (!drawTether && rig.TargetTether.Renderer != null && rig.TargetTether.Renderer.enabled)
                    rig.TargetTether.Renderer.enabled = false;
            }

            if (!wasWorldPaused && active)
            {
                rig.NextAmbientFxIn -= dt;
                if (rig.NextAmbientFxIn <= 0f)
                {
                    if (stormActive)
                    {
                        rig.NextAmbientFxIn = 0.065f / speedMult;
                        SpawnHeiRStormAmbientFx(centerWorld, radiusM);
                    }
                    else
                    {
                        rig.NextAmbientFxIn = Mathf.Lerp(0.14f, 0.06f, castFrac);
                        SpawnHeiRCastAmbientFx(centerWorld, drawRadius, castFrac);
                    }
                }
            }
        }

        static void UpdateHeiRPerimeterRings(HeiRDomainRig rig, Vector3 centerWorld, float radius, bool stormActive, float castFrac)
        {
            float intensity = Mathf.Clamp01(rig.Intensity);
            float pulse = stormActive
                ? 0.82f + 0.18f * Mathf.Sin(rig.Phase * 7.5f)
                : 0.55f + 0.45f * castFrac;
            float tick = Mathf.Floor(rig.Phase * 28f);

            if (rig.OuterRing != null)
            {
                rig.OuterRing.startWidth = stormActive ? 0.085f : 0.060f;
                rig.OuterRing.endWidth = rig.OuterRing.startWidth;
                var col = new Color(0.015f, 0.025f, 0.055f, intensity * (stormActive ? 0.86f : 0.70f));
                rig.OuterRing.startColor = col;
                rig.OuterRing.endColor = col;
            }
            if (rig.ElectricRing != null)
            {
                rig.ElectricRing.startWidth = stormActive ? 0.032f : 0.022f;
                rig.ElectricRing.endWidth = rig.ElectricRing.startWidth;
                var eCol = new Color(0.24f, 0.86f, 1.00f, intensity * pulse * (stormActive ? 0.88f : 0.72f));
                rig.ElectricRing.startColor = eCol;
                rig.ElectricRing.endColor = eCol;
            }

            float jitterAmp = stormActive ? 0.095f : 0.040f * castFrac;
            for (int i = 0; i < HeiRPerimeterSegments; i++)
            {
                float ang = (float)i / HeiRPerimeterSegments * Mathf.PI * 2f;
                float cx = Mathf.Cos(ang);
                float sz = Mathf.Sin(ang);
                float wx = centerWorld.x + cx * radius;
                float wz = centerWorld.z + sz * radius;
                float gy = WorldScale.GroundY(wx, wz);

                if (rig.OuterRing != null)
                    rig.OuterRing.SetPosition(i, new Vector3(wx, gy + 0.06f, wz));

                if (rig.ElectricRing != null)
                {
                    float h = i * 19.3f + tick * 13.7f;
                    float rJit = Mathf.Sin(h * 12.9898f) * jitterAmp;
                    float yJit = Mathf.Abs(Mathf.Cos(h * 78.233f)) * (stormActive ? 0.14f : 0.06f);
                    float ex = centerWorld.x + cx * (radius + rJit);
                    float ez = centerWorld.z + sz * (radius + rJit);
                    rig.ElectricRing.SetPosition(i, new Vector3(ex, gy + 0.09f + yJit, ez));
                }
            }
        }

        void SpawnHeiRCastAmbientFx(Vector3 centerWorld, float drawRadius, float castFrac)
        {
            if (!EnsureHeiShadowAssets()) return;
            float ang = Random.Range(0f, Mathf.PI * 2f);
            Vector3 radial = new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang));
            float dist = drawRadius * Random.Range(0.45f, 0.98f);
            Vector3 spawn = centerWorld + radial * dist + Vector3.up * Random.Range(0.25f, 0.65f);
            Vector3 vel = -radial * Random.Range(2.4f, 4.4f) + Vector3.up * Random.Range(0.7f, 1.4f);
            SpawnHeiShadowWisp(spawn, vel, scale: Random.Range(0.38f, 0.62f), duration: Random.Range(0.26f, 0.38f), intensity: 0.48f + 0.35f * castFrac);

            if (castFrac > 0.35f)
            {
                Vector3 arcFrom = centerWorld + radial * drawRadius + Vector3.up * 0.18f;
                Vector3 arcTo = centerWorld + Vector3.up * Random.Range(0.85f, 1.35f);
                SpawnHeiBlinkTrace(arcFrom, arcTo, duration: 0.11f);
            }
        }

        void SpawnHeiRStormAmbientFx(Vector3 centerWorld, float radiusM)
        {
            if (!EnsureHeiShadowAssets()) return;
            float ang = Random.Range(0f, Mathf.PI * 2f);
            float dist = radiusM * Mathf.Sqrt(Random.Range(0.04f, 0.92f));
            Vector3 pos = centerWorld + new Vector3(Mathf.Cos(ang) * dist, Random.Range(0.32f, 1.10f), Mathf.Sin(ang) * dist);
            Vector3 vel = new Vector3(Mathf.Cos(ang + 1.3f) * 1.1f, Random.Range(1.0f, 2.0f), Mathf.Sin(ang + 1.3f) * 1.1f);
            SpawnHeiShadowWisp(pos, vel, scale: Random.Range(0.48f, 0.82f), duration: Random.Range(0.26f, 0.40f), intensity: 0.72f);
        }

        void HandleHeiRCue(HeiLoadoutView hv, Entry e, Unit unit, HeiR r, in SimEvent ev, bool own, bool hidden)
        {
            bool casterVisible = own || !hidden;
            bool spotVisible = casterVisible || IsPointVisible(ev.Position) || (r.Vanished && IsPointVisible(r.StormCenter));
            float speedScale = HeiR.EffectiveStormSpeed(unit);

            if (ev.SecondaryId == HeiR.CueCastStart)
            {
                hv.NextShadowEnterFxIn = 0.03f;
                hv.AirRCastAfterimagesSpawned = 0;
                if (casterVisible)
                {
                    Vector3 ground = WorldScale.ToWorld(ev.Position);
                    Vector3 fxPos = r.CastFromW
                        ? ground + Vector3.up * (r.CastAirHeight * WorldScale.MetersPerUnit)
                        : ground;
                    if (EnsureHeiShadowAssets() && !r.CastFromW)
                        SpawnHeiShadowGroundBurst(ground + Vector3.up * 0.04f, radius: 2.15f, duration: 0.42f, intensity: 0.72f);
                    var ring = SpawnTimed(AbilityVisual.HeiQDischargeRingFx, unit, -1, null, 0.32f,
                        fxPos + Vector3.up * 0.08f, Quaternion.Euler(0f, Random.Range(0f, 360f), 0f), destroyImmediate: true);
                    if (ring != null)
                    {
                        ring.SetUniformScale(0.46f);
                        ring.BindClock(unit.Id, 1.45f);
                        ring.Mdx?.Step(0.05f);
                    }
                    PlayHeiCueSfx(e, hv, unit, hidden, fxPos, HeiSfxChannel.ElectricShock, "Zenitsu/zenitsu_d_mark2", 0.62f, allowPositionalWhenHidden: casterVisible);
                    PlayHeiCueSfx(e, hv, unit, hidden, fxPos, HeiSfxChannel.BladeSlash, "Billy/Knives/karambit_draw", 0.58f, allowPositionalWhenHidden: casterVisible);
                }
                return;
            }

            if (ev.SecondaryId == HeiR.CueVanish)
            {
                Vector3 centerGround = WorldScale.ToWorld(ev.Position);
                if (spotVisible)
                {
                    float vanishRadiusM = r.IsSingleTargetLock ? 2.15f : r.Radius * WorldScale.MetersPerUnit;
                    SpawnHeiRVanishFx(e, unit, centerGround, vanishRadiusM, isShadowBurst: false, speedScale);
                    if (r.IsSingleTargetLock && r.StormLightningStacks >= 5 && EnsureHeiShadowRangeRingTextures())
                    {
                        SpawnTimedAoeRingFlash(
                            unit.Id,
                            centerGround,
                            HeiTalents.RedR5ElectrifyRadius,
                            duration: 0.40f,
                            baseTint: new Color(0.04f, 0.22f, 0.34f, 0.48f),
                            glowTint: new Color(0.32f, 0.96f, 1.00f, 0.96f),
                            dashed: false,
                            endScale: 1.05f,
                            height: HeiShadowRangeRingDecalHeight,
                            customTexture: heiShadowElectrifyRingTex);
                    }
                    PlayHeiCueSfx(e, hv, unit, hidden, centerGround, HeiSfxChannel.BlinkStep, "MetalBat/Sfx/mb_sfx_blink", 0.72f, allowPositionalWhenHidden: spotVisible);
                    PlayHeiCueSfx(e, hv, unit, hidden, centerGround, HeiSfxChannel.CableMotion, "Vespa/vespa_e2_dash", 0.54f, allowPositionalWhenHidden: spotVisible);
                }
                if (own) FollowCamera.Shake(2.2f, 0.09f);
                return;
            }

            if (ev.SecondaryId == HeiR.CueStrike)
            {
                Vector3 strikeGround = WorldScale.ToWorld(ev.Position);
                Vector3 centerGround = WorldScale.ToWorld(r.StormCenter);
                if (spotVisible)
                {
                    float fxRadiusM = r.IsSingleTargetLock ? 2.05f : r.Radius * WorldScale.MetersPerUnit;
                    SpawnHeiRStrikeFx(e, unit, centerGround, strikeGround, fxRadiusM, r.StrikesFired, speedScale);
                    PlayHeiCueSfxVariant(e, hv, unit, hidden, strikeGround, HeiSfxChannel.BladeSlash, PickHeiStormSlashClip, 0.72f, allowPositionalWhenHidden: spotVisible);
                }
                if (own) FollowCamera.Shake(1.35f, 0.06f);
                return;
            }

            if (ev.SecondaryId == HeiR.CueStrikeHit)
            {
                if (spotVisible)
                {
                    Vector3 hitGround = WorldScale.ToWorld(ev.Position);
                    Vector3 chest = hitGround + Vector3.up * 1.08f;
                    SpawnHeiQElectricSnap(chest, scale: 0.92f, duration: 0.22f);
                    const float burstScale = 0.42f;
                    var burst = SpawnTimed(AbilityVisual.HeiQHitBurstFx, unit, -1, null, 0.22f,
                        chest - Vector3.up * (HeiQHitBurstNativeY * burstScale),
                        Quaternion.Euler(0f, Random.Range(0f, 360f), 0f), destroyImmediate: true);
                    if (burst != null)
                    {
                        burst.SetUniformScale(burstScale);
                        burst.BindClock(unit.Id, 1.65f);
                        burst.Mdx?.Step(0.07f);
                    }
                    PlayHeiCueSfxVariant(e, hv, unit, hidden, chest, HeiSfxChannel.BladePlant, PickHeiBladeHitClip, 0.68f, cooldownSec: 0.055f, allowPositionalWhenHidden: spotVisible);
                    PlayHeiCueSfxVariant(e, hv, unit, hidden, chest, HeiSfxChannel.ElectricShock, PickHeiElectricClip, 0.44f, cooldownSec: 0.095f, allowPositionalWhenHidden: spotVisible);
                }
                return;
            }

            if (ev.SecondaryId == HeiR.CueFinisher)
            {
                Vector3 centerGround = WorldScale.ToWorld(ev.Position);
                bool pureBurst = r.IsSingleTargetLock && r.StormLightningStacks >= 2;
                if (spotVisible)
                {
                    float fxRadiusM = r.IsSingleTargetLock ? (pureBurst ? 2.65f : 2.35f) : r.Radius * WorldScale.MetersPerUnit;
                    SpawnHeiRFinisherFx(e, unit, centerGround, fxRadiusM, speedScale);
                    if (pureBurst)
                        SpawnHeiQElectricSnap(centerGround + Vector3.up * 1.18f, scale: 1.85f, duration: 0.34f);
                    PlayHeiCueSfx(e, hv, unit, hidden, centerGround, HeiSfxChannel.HeavyImpact, "Vespa/vespa_r_hit", pureBurst ? 0.88f : 0.78f, allowPositionalWhenHidden: spotVisible);
                    PlayHeiCueSfx(e, hv, unit, hidden, centerGround, HeiSfxChannel.ElectricShock, "Zenitsu/zenitsu_F_vfx", pureBurst ? 0.80f : 0.68f, allowPositionalWhenHidden: spotVisible);
                }
                if (own) FollowCamera.Shake(pureBurst ? 4.4f : 3.6f, pureBurst ? 0.17f : 0.14f);
                return;
            }

            if (ev.SecondaryId == HeiR.CueReappear)
            {
                Vector3 emergeGround = WorldScale.ToWorld(ev.Position);
                if (spotVisible)
                {
                    SpawnHeiRReappearFx(unit, emergeGround);
                    PlayHeiCueSfx(e, hv, unit, hidden, emergeGround, HeiSfxChannel.BlinkStep, "MetalBat/Sfx/mb_sfx_blink", 0.58f, allowPositionalWhenHidden: spotVisible);
                }
                float reappearRate = 1.35f * speedScale;
                if (!hidden && PlayFromStart(e, "attack_2", reappearRate * unit.TimeScale, unit.TimeScale, fadeOverride: 0.04f))
                {
                    e.ActionRemaining = 0.28f / speedScale;
                    e.PlayOutRate = reappearRate;
                }
                return;
            }

            if (ev.SecondaryId == HeiR.CuePropsLaunch)
            {
                if (spotVisible)
                {
                    Vector3 centerGround = WorldScale.ToWorld(ev.Position);
                    var discharge = SpawnTimed(AbilityVisual.HeiQDischargeRingFx, unit, -1, null, 0.44f,
                        centerGround + Vector3.up * 0.12f, Quaternion.Euler(0f, Random.Range(0f, 360f), 0f), destroyImmediate: true);
                    if (discharge != null)
                    {
                        discharge.SetUniformScale(1.10f);
                        discharge.BindClock(unit.Id, 1.30f);
                        discharge.Mdx?.Step(0.04f);
                    }
                    if (EnsureHeiShadowRangeRingTextures())
                    {
                        SpawnTimedAoeRingFlash(
                            unit.Id,
                            centerGround,
                            HeiTalents.RedR5PullRadius,
                            duration: 0.46f,
                            baseTint: new Color(0.24f, 0.16f, 0.04f, 0.44f),
                            glowTint: new Color(1.00f, 0.88f, 0.36f, 0.94f),
                            dashed: true,
                            endScale: 0.93f,
                            height: HeiShadowRangeRingDecalHeight,
                            customTexture: heiShadowPullRingTex);
                    }
                    PlayHeiCueSfx(e, hv, unit, hidden, centerGround, HeiSfxChannel.HeavyImpact, "Vespa/vespa_f_thunder_tail", 0.76f, allowPositionalWhenHidden: spotVisible);
                    PlayHeiCueSfx(e, hv, unit, hidden, centerGround, HeiSfxChannel.ElectricShock, "Zenitsu/zenitsu_e_drop", 0.66f, allowPositionalWhenHidden: spotVisible);
                }
                if (own) FollowCamera.Shake(2.8f, 0.13f);
                return;
            }

            if (ev.SecondaryId == HeiR.CuePropImpact)
            {
                if (spotVisible)
                {
                    Vector3 hitGround = WorldScale.ToWorld(ev.Position);
                    Vector3 chest = hitGround + Vector3.up * 1.05f;
                    SpawnHeiQElectricSnap(chest, scale: 1.05f, duration: 0.24f);
                    const float burstScale = 0.48f;
                    var burst = SpawnTimed(AbilityVisual.HeiQHitBurstFx, unit, -1, null, 0.24f,
                        chest - Vector3.up * (HeiQHitBurstNativeY * burstScale),
                        Quaternion.Euler(0f, Random.Range(0f, 360f), 0f), destroyImmediate: true);
                    if (burst != null)
                    {
                        burst.SetUniformScale(burstScale);
                        burst.BindClock(unit.Id, 1.55f);
                        burst.Mdx?.Step(0.06f);
                    }
                    PlayHeiCueSfx(e, hv, unit, hidden, chest, HeiSfxChannel.HeavyImpact, "MetalBat/Sfx/mb_sfx_prop_shatter", 0.62f, cooldownSec: 0.085f, allowPositionalWhenHidden: spotVisible);
                    PlayHeiCueSfxVariant(e, hv, unit, hidden, chest, HeiSfxChannel.ElectricShock, PickHeiElectricClip, 0.48f, cooldownSec: 0.085f, allowPositionalWhenHidden: spotVisible);
                }
                return;
            }

            if (ev.SecondaryId == HeiR.CueShadowEnterStart)
            {
                HandleHeiShadowEnterStartCue(hv, e, unit, r, in ev, casterVisible, hidden);
                return;
            }

            if (ev.SecondaryId == HeiR.CueShadowEnter)
            {
                HandleHeiShadowEnterCompleteCue(hv, e, unit, r, in ev, spotVisible);
                return;
            }

            if (ev.SecondaryId == HeiR.CueDispelBroken || ev.SecondaryId == HeiR.CueShadowBroken)
            {
                if (spotVisible)
                {
                    Vector3 ground = WorldScale.ToWorld(ev.Position);
                    if (EnsureHeiShadowAssets())
                        SpawnHeiShadowGroundBurst(ground + Vector3.up * 0.04f, radius: 1.35f, duration: 0.28f, intensity: 0.68f);
                    var blinkFx = SpawnTimed(AbilityVisual.HeiEShadowBlinkFx, unit, -1, null, 0.30f,
                        ground, Quaternion.identity, destroyImmediate: true);
                    if (blinkFx != null)
                    {
                        blinkFx.SetUniformScale(0.75f);
                        blinkFx.BindClock(unit.Id, 1.55f);
                    }
                    PlayHeiCueSfx(e, hv, unit, hidden, ground, HeiSfxChannel.BlinkStep, "MetalBat/Sfx/mb_sfx_blink", 0.52f, allowPositionalWhenHidden: spotVisible);
                }
            }
        }

        void SpawnHeiRVanishFx(Entry e, Unit unit, Vector3 centerGround, float radiusM, bool isShadowBurst, float speedScale)
        {
            if (!EnsureHeiShadowAssets()) return;
            float durScale = 1f / Mathf.Max(0.5f, speedScale);

            Quaternion facingRot = e?.Transform != null
                ? e.Transform.rotation
                : Quaternion.LookRotation(new Vector3(unit.Facing.X, 0f, unit.Facing.Y), Vector3.up);

            if (!isShadowBurst && e?.ModelPrefab != null)
            {
                SpawnIkkiAfterimage(
                    e.ModelPrefab, centerGround, facingRot,
                    "spell_4", 0.45f, ownerEntryIndex: entries.IndexOf(e),
                    timeScale: unit.TimeScale, animRate: 0f, freezeDuration: 0f,
                    startAlpha: 0.78f, fadeDelay: 0.04f, fadeDuration: 0.34f * durScale,
                    tint: HeiShadowAfterimageTint,
                    glow: new Color(0.12f, 0.52f, 0.88f, 0.72f));
            }

            SpawnHeiShadowGroundBurst(centerGround + Vector3.up * 0.05f, radius: radiusM * 1.06f, duration: 0.40f * durScale, intensity: isShadowBurst ? 1.22f : 1.05f);

            var blinkFx = SpawnTimed(AbilityVisual.HeiEShadowBlinkFx, unit, -1, null, 0.44f * durScale,
                centerGround, facingRot, destroyImmediate: true);
            if (blinkFx != null)
            {
                blinkFx.SetUniformScale(isShadowBurst ? 1.10f : 1.32f);
                blinkFx.BindClock(unit.Id, 1.35f * speedScale);
            }

            Quaternion randYaw = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
            var ring = SpawnTimed(AbilityVisual.HeiWSlamRingFx, unit, -1, null, 0.42f * durScale,
                centerGround + Vector3.up * 0.16f, randYaw, destroyImmediate: true);
            if (ring != null)
            {
                ring.SetUniformScale(isShadowBurst ? 0.40f : 0.48f);
                ring.BindClock(unit.Id, 1.50f * speedScale);
            }

            var discharge = SpawnTimed(AbilityVisual.HeiQDischargeRingFx, unit, -1, null, 0.34f * durScale,
                centerGround + Vector3.up * 0.10f, randYaw, destroyImmediate: true);
            if (discharge != null)
            {
                discharge.SetUniformScale(isShadowBurst ? 0.48f : 0.58f);
                discharge.BindClock(unit.Id, 1.55f * speedScale);
                discharge.Mdx?.Step(0.05f);
            }

            SpawnHeiQElectricSnap(centerGround + Vector3.up * 1.12f, scale: 1.25f, duration: 0.26f * durScale);

            for (int i = 0; i < 8; i++)
            {
                float a = (i / 8f) * Mathf.PI * 2f + Random.Range(-0.25f, 0.25f);
                Vector3 radial = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                Vector3 pos = centerGround + radial * Random.Range(0.25f, 0.75f) + Vector3.up * Random.Range(0.45f, 1.25f);
                Vector3 vel = radial * Random.Range(2.4f, 4.6f) + Vector3.up * Random.Range(0.9f, 2.0f);
                SpawnHeiShadowWisp(pos, vel, scale: Random.Range(0.52f, 0.84f), duration: Random.Range(0.28f, 0.42f) * durScale, intensity: 0.84f);
            }
        }

        void SpawnHeiRStrikeFx(Entry e, Unit unit, Vector3 centerGround, Vector3 strikeGround, float radiusM, int strikeIndex, float fxSpeed)
        {
            if (!EnsureHeiShadowAssets()) return;
            float durScale = 1f / Mathf.Max(0.5f, fxSpeed);
            float radScale = Mathf.Clamp(radiusM / 3.2f, 0.80f, 1.0f);

            float yawDeg = (strikeIndex * 137.5f + Random.Range(-22f, 22f)) % 360f;
            float yawRad = yawDeg * Mathf.Deg2Rad;
            Vector3 slashDir = new Vector3(Mathf.Cos(yawRad), 0f, Mathf.Sin(yawRad));
            Vector3 side = Vector3.Cross(Vector3.up, slashDir).normalized;
            Quaternion strikeRot = Quaternion.LookRotation(slashDir, Vector3.up);

            float strikeHeight = Random.Range(0.92f, 1.38f);
            Vector3 strikeMid = strikeGround + Vector3.up * strikeHeight;

            // 1) High-speed shadow-electric chord zipping straight across the storm dome through strikeMid.
            float halfChord = radiusM * Random.Range(0.58f, 0.90f);
            Vector3 chordFrom = strikeMid - slashDir * halfChord + Vector3.up * Random.Range(-0.22f, 0.28f);
            Vector3 chordTo = strikeMid + slashDir * halfChord + Vector3.up * Random.Range(-0.22f, 0.28f);
            SpawnHeiBlinkTrace(chordFrom, chordTo, duration: 0.16f * durScale);

            // 2) Dual sculpted obsidian-ink crescent slashes with dynamic 3D roll/pitch variation.
            bool flip = (strikeIndex & 1) != 0;
            float roll = (flip ? 1f : -1f) * Random.Range(16f, 34f);
            float pitch = Random.Range(-14f, 14f);
            Vector3 slashPivot = strikeMid - slashDir * (0.95f * radScale);
            SpawnHeiShadowSlash(slashPivot, strikeRot * Quaternion.Euler(pitch, 0f, roll),
                radius: Random.Range(1.95f, 2.38f) * radScale, duration: 0.27f * durScale, delay: 0f, intensity: 1.18f, flipX: flip);
            SpawnHeiShadowSlash(slashPivot + slashDir * 0.14f, strikeRot * Quaternion.Euler(-pitch * 0.7f, 0f, -roll * 0.85f),
                radius: Random.Range(1.48f, 1.78f) * radScale, duration: 0.22f * durScale, delay: 0.028f * durScale, intensity: 0.96f, flipX: !flip);

            // 3) Pitch-black anime reality-cut rift + cold ice-cyan blade glint slicing right through strikeMid.
            Quaternion crossRot = Quaternion.LookRotation(side, Vector3.up) * Quaternion.Euler(0f, 0f, roll);
            var darkCut = SpawnTimed(AbilityVisual.HeiEShadowCutFx, unit, -1, null, 0.32f * durScale, strikeMid, crossRot, destroyImmediate: true);
            if (darkCut != null)
            {
                darkCut.SetUniformScale(0.52f * radScale);
                darkCut.BindClock(unit.Id, 1.40f * fxSpeed);
            }
            var razor = SpawnTimed(AbilityVisual.HeiERazorCutFx, unit, -1, null, 0.19f * durScale, strikeMid, crossRot, destroyImmediate: true);
            if (razor != null)
            {
                razor.SetUniformScale(0.28f * radScale);
                razor.BindClock(unit.Id, 1.75f * fxSpeed);
            }

            // 4) Pinpoint shadow-lightning burst + electric starburst at slash intersection.
            var impact = SpawnTimed(AbilityVisual.HeiEImpactFx, unit, -1, null, 0.36f * durScale, strikeMid, strikeRot, destroyImmediate: true);
            if (impact != null)
            {
                impact.SetUniformScale(0.56f * radScale);
                impact.BindClock(unit.Id, 1.60f * fxSpeed);
            }
            const float burstScale = 0.48f;
            var burst = SpawnTimed(AbilityVisual.HeiQHitBurstFx, unit, -1, null, 0.22f * durScale,
                strikeMid - Vector3.up * (HeiQHitBurstNativeY * burstScale),
                Quaternion.Euler(0f, Random.Range(0f, 360f), 0f), destroyImmediate: true);
            if (burst != null)
            {
                burst.SetUniformScale(burstScale);
                burst.BindClock(unit.Id, 1.65f * fxSpeed);
                burst.Mdx?.Step(0.07f);
            }

            // 5) Fleeting pitch-black phantom silhouette of Hei flashing through the cut pose!
            if (e?.ModelPrefab != null)
            {
                Vector3 ghostGround = strikeGround - slashDir * (1.15f * radScale);
                Vector2 flatFromCenter = new Vector2(ghostGround.x - centerGround.x, ghostGround.z - centerGround.z);
                float maxR = radiusM * 0.94f;
                if (flatFromCenter.sqrMagnitude > maxR * maxR)
                {
                    flatFromCenter = flatFromCenter.normalized * maxR;
                    ghostGround.x = centerGround.x + flatFromCenter.x;
                    ghostGround.z = centerGround.z + flatFromCenter.y;
                }
                ghostGround.y = WorldScale.GroundY(ghostGround.x, ghostGround.z);
                SpawnIkkiAfterimage(
                    e.ModelPrefab,
                    ghostGround,
                    strikeRot,
                    flip ? "attack_2" : "attack_1",
                    0.06f,
                    ownerEntryIndex: entries.IndexOf(e),
                    timeScale: unit.TimeScale,
                    animRate: 1.75f * fxSpeed,
                    freezeDuration: 0.16f * durScale,
                    startAlpha: 0.64f,
                    fadeDelay: 0.04f * durScale,
                    fadeDuration: 0.20f * durScale,
                    tint: HeiShadowAfterimageTint,
                    glow: new Color(0.10f, 0.48f, 0.85f, 0.68f));
            }

            // 6) Directional obsidian ink shards ripping outward along the slash vector.
            for (int i = 0; i < 5; i++)
            {
                Vector3 dir = (slashDir * Random.Range(0.95f, 1.45f) + side * Random.Range(-0.55f, 0.55f) + Vector3.up * Random.Range(-0.12f, 0.45f)).normalized;
                Vector3 pos = strikeMid + side * Random.Range(-0.25f, 0.25f) + Vector3.up * Random.Range(-0.20f, 0.20f);
                SpawnHeiShadowShard(pos, dir * Random.Range(5.2f, 8.6f),
                    length: Random.Range(0.58f, 1.05f), width: Random.Range(0.11f, 0.19f),
                    duration: Random.Range(0.16f, 0.26f) * durScale, intensity: 1.00f);
            }
        }

        void SpawnHeiRFinisherFx(Entry e, Unit unit, Vector3 centerGround, float radiusM, float speedScale)
        {
            if (!EnsureHeiShadowAssets()) return;
            float durScale = 1f / Mathf.Max(0.5f, speedScale);

            Vector3 mid = centerGround + Vector3.up * 1.12f;
            float baseYaw = Random.Range(0f, 360f);

            // 1) Triple wide obsidian crescent slashes carving a full-350u dome X-pattern.
            for (int i = 0; i < 3; i++)
            {
                float yaw = baseYaw + i * 120f;
                Quaternion rot = Quaternion.Euler(0f, yaw, 0f) * Quaternion.Euler(i == 1 ? -12f : 10f, 0f, i % 2 == 0 ? -24f : 26f);
                Vector3 fwd = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
                SpawnHeiShadowSlash(mid - fwd * 0.55f, rot, radius: radiusM * 0.92f, duration: 0.36f * durScale, delay: i * 0.022f * durScale, intensity: 1.28f, flipX: (i & 1) != 0);
            }

            // 2) Crossed twin anime reality-cut rifts + razor cyan blade flashes across the storm center.
            for (int i = 0; i < 2; i++)
            {
                float tilt = i == 0 ? -34f : 34f;
                Quaternion crossRot = Quaternion.Euler(0f, baseYaw + i * 90f, tilt);
                var darkCut = SpawnTimed(AbilityVisual.HeiEShadowCutFx, unit, -1, null, 0.40f * durScale, mid, crossRot, destroyImmediate: true);
                if (darkCut != null)
                {
                    darkCut.SetUniformScale(0.78f);
                    darkCut.BindClock(unit.Id, 1.25f * speedScale);
                }
                var razor = SpawnTimed(AbilityVisual.HeiERazorCutFx, unit, -1, null, 0.24f * durScale, mid, crossRot, destroyImmediate: true);
                if (razor != null)
                {
                    razor.SetUniformScale(0.42f);
                    razor.BindClock(unit.Id, 1.55f * speedScale);
                }
                Vector3 chordDir = Quaternion.Euler(0f, baseYaw + i * 90f, 0f) * Vector3.forward;
                SpawnHeiBlinkTrace(mid - chordDir * radiusM, mid + chordDir * radiusM, duration: 0.22f * durScale);
            }

            // 3) Full-dome shadow-electric shockwave & ground discharge.
            Quaternion randYaw = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
            SpawnHeiShadowGroundBurst(centerGround + Vector3.up * 0.05f, radius: radiusM * 1.12f, duration: 0.44f * durScale, intensity: 1.18f);

            var impact = SpawnTimed(AbilityVisual.HeiEImpactFx, unit, -1, null, 0.52f * durScale, mid, randYaw, destroyImmediate: true);
            if (impact != null)
            {
                impact.SetUniformScale(0.95f);
                impact.BindClock(unit.Id, 1.35f * speedScale);
            }
            var discharge = SpawnTimed(AbilityVisual.HeiQDischargeRingFx, unit, -1, null, 0.36f * durScale,
                centerGround + Vector3.up * 0.10f, randYaw, destroyImmediate: true);
            if (discharge != null)
            {
                discharge.SetUniformScale(0.72f);
                discharge.BindClock(unit.Id, 1.45f * speedScale);
                discharge.Mdx?.Step(0.05f);
            }
            var wave = SpawnTimed(AbilityVisual.HeiWSlamRingFx, unit, -1, null, 0.48f * durScale,
                centerGround + Vector3.up * 0.18f, randYaw, destroyImmediate: true);
            if (wave != null)
            {
                wave.SetUniformScale(0.62f);
                wave.BindClock(unit.Id, 1.40f * speedScale);
            }

            SpawnHeiQElectricSnap(mid, scale: 1.45f, duration: 0.30f * durScale);

            // 4) Opposite-side phantom silhouettes crossing through the storm center.
            if (e?.ModelPrefab != null)
            {
                Vector3 axis = Quaternion.Euler(0f, baseYaw, 0f) * Vector3.forward;
                for (int s = -1; s <= 1; s += 2)
                {
                    Vector3 gPos = centerGround + axis * (s * 1.75f);
                    gPos.y = WorldScale.GroundY(gPos.x, gPos.z);
                    Quaternion gRot = Quaternion.LookRotation(-axis * s, Vector3.up);
                    SpawnIkkiAfterimage(
                        e.ModelPrefab, gPos, gRot,
                        "attack_2", 0.08f, ownerEntryIndex: entries.IndexOf(e),
                        timeScale: unit.TimeScale, animRate: 1.45f * speedScale, freezeDuration: 0.22f * durScale,
                        startAlpha: 0.76f, fadeDelay: 0.08f * durScale, fadeDuration: 0.26f * durScale,
                        tint: HeiShadowAfterimageTint,
                        glow: new Color(0.16f, 0.62f, 1.00f, 0.80f));
                }
            }

            // 5) Radial obsidian ink shards exploding outward.
            for (int i = 0; i < 10; i++)
            {
                float a = (i / 10f) * Mathf.PI * 2f + Random.Range(-0.18f, 0.18f);
                Vector3 dir = new Vector3(Mathf.Cos(a), Random.Range(0.08f, 0.42f), Mathf.Sin(a)).normalized;
                SpawnHeiShadowShard(mid, dir * Random.Range(5.8f, 9.5f),
                    length: Random.Range(0.70f, 1.20f), width: Random.Range(0.12f, 0.21f),
                    duration: Random.Range(0.20f, 0.32f) * durScale, intensity: 1.10f);
            }
        }

        void SpawnHeiRReappearFx(Unit unit, Vector3 emergeGround)
        {
            if (!EnsureHeiShadowAssets()) return;

            SpawnHeiShadowGroundBurst(emergeGround + Vector3.up * 0.04f, radius: 2.05f, duration: 0.34f, intensity: 0.90f);
            var emerge = SpawnTimed(AbilityVisual.HeiEShadowBlinkFx, unit, -1, null, 0.38f,
                emergeGround, Quaternion.identity, destroyImmediate: true);
            if (emerge != null)
            {
                emerge.SetUniformScale(1.05f);
                emerge.BindClock(unit.Id, 1.55f);
            }

            for (int i = 0; i < 5; i++)
            {
                float a = (i / 5f) * Mathf.PI * 2f + Random.Range(-0.25f, 0.25f);
                Vector3 radial = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                Vector3 pos = emergeGround + radial * Random.Range(0.18f, 0.50f) + Vector3.up * Random.Range(0.42f, 0.95f);
                Vector3 vel = radial * Random.Range(0.7f, 1.6f) + Vector3.up * Random.Range(1.2f, 2.2f);
                SpawnHeiShadowWisp(pos, vel, scale: Random.Range(0.46f, 0.72f), duration: Random.Range(0.24f, 0.36f), intensity: 0.78f);
            }
        }

        const int MaxPooledFakeCorpses = 4;
        static readonly int IdHeiCorpseBaseColor = Shader.PropertyToID("_BaseColor");
        static readonly int IdHeiCorpseColor = Shader.PropertyToID("_Color");
        static readonly Color HeiFakeCorpseFriendlyTint = new Color(0.55f, 0.78f, 0.95f, 1f);

        sealed class HeiFakeCorpse
        {
            public GameObject ModelPrefab;
            public GameObject Root;
            public Animation Anim;
            public Bodygroups Bodygroups;
            public Renderer[] Renderers;
            public bool[] DefaultRendererEnabled;
            public ShadowCastingMode[] DefaultShadowModes;
            public bool[] DefaultReceiveShadows;
            public MaterialPropertyBlock TintBlock;
            public string DeathClip;
            public Vector3 DefaultLocalScale;
            public int OwnerUnitId;
            public Vector3 Position;
            public float Elapsed;
            public float MaxDuration;
            public bool FriendlyViewer;
        }

        readonly List<HeiFakeCorpse> heiFakeCorpses = new List<HeiFakeCorpse>(4);
        readonly List<HeiFakeCorpse> heiFakeCorpsePool = new List<HeiFakeCorpse>(MaxPooledFakeCorpses);

        HeiFakeCorpse AcquireHeiFakeCorpse(GameObject modelPrefab, Vector3 pos, Quaternion rot)
        {
            for (int i = heiFakeCorpsePool.Count - 1; i >= 0; i--)
            {
                var c = heiFakeCorpsePool[i];
                if (c == null || c.Root == null)
                {
                    heiFakeCorpsePool.RemoveAt(i);
                    continue;
                }
                if (c.ModelPrefab != modelPrefab) continue;
                heiFakeCorpsePool.RemoveAt(i);
                return c;
            }

            var clone = Instantiate(modelPrefab, pos, rot, transform);
            clone.name = "HeiFakeCorpse";

            var colliders = clone.GetComponentsInChildren<Collider>(includeInactive: true);
            for (int i = 0; i < colliders.Length; i++) colliders[i].enabled = false;
            var audios = clone.GetComponentsInChildren<AudioSource>(includeInactive: true);
            for (int i = 0; i < audios.Length; i++) audios[i].enabled = false;

            var rends = clone.GetComponentsInChildren<Renderer>(includeInactive: true);
            var defaultEnabled = new bool[rends.Length];
            var defaultShadows = new ShadowCastingMode[rends.Length];
            var defaultReceive = new bool[rends.Length];
            for (int i = 0; i < rends.Length; i++)
            {
                if (rends[i] == null) continue;
                defaultEnabled[i] = rends[i].enabled;
                defaultShadows[i] = rends[i].shadowCastingMode;
                defaultReceive[i] = rends[i].receiveShadows;
            }

            var anim = clone.GetComponentInChildren<Animation>();
            Bodygroups bg = null;
            string deathClip = null;
            if (anim != null)
            {
                bg = anim.gameObject.GetComponent<Bodygroups>() ?? anim.gameObject.AddComponent<Bodygroups>();
                bg.Init(rends);
                deathClip = ResolveClip(anim, "death");
            }

            return new HeiFakeCorpse
            {
                ModelPrefab = modelPrefab,
                Root = clone,
                Anim = anim,
                Bodygroups = bg,
                Renderers = rends,
                DefaultRendererEnabled = defaultEnabled,
                DefaultShadowModes = defaultShadows,
                DefaultReceiveShadows = defaultReceive,
                TintBlock = new MaterialPropertyBlock(),
                DeathClip = deathClip,
                DefaultLocalScale = clone.transform.localScale,
            };
        }

        void ReleaseHeiFakeCorpse(HeiFakeCorpse c)
        {
            if (c == null || c.Root == null) return;
            if (c.Anim != null) c.Anim.Stop();
            if (heiFakeCorpsePool.Count < MaxPooledFakeCorpses)
            {
                c.Root.SetActive(false);
                heiFakeCorpsePool.Add(c);
            }
            else
            {
                Destroy(c.Root);
            }
        }

        void ClearHeiFakeCorpses()
        {
            heiShadowHasteGhosts.Clear();
            for (int i = 0; i < heiFakeCorpses.Count; i++)
                ReleaseHeiFakeCorpse(heiFakeCorpses[i]);
            heiFakeCorpses.Clear();
            for (int i = heiFakeCorpsePool.Count - 1; i >= 0; i--)
                if (heiFakeCorpsePool[i]?.Root == null) heiFakeCorpsePool.RemoveAt(i);
        }

        void HandleHeiDCue(HeiLoadoutView hv, Entry e, Unit unit, HeiD d, in SimEvent ev, bool own, bool hidden)
        {
            var ownUnit = boundClient?.World?.GetUnit(boundClient.OwnUnitId);
            bool sameTeam = own || ownUnit == null || ownUnit.Team == unit.Team;

            if (ev.SecondaryId == HeiD.CueArm)
            {
                // Private visual cue for Hei & allies only (silent per design).
                if (sameTeam && !hidden && EnsureHeiShadowAssets() && e?.Transform != null)
                    SpawnHeiShadowGroundBurst(e.Transform.position + Vector3.up * 0.04f, radius: 1.25f, duration: 0.26f, intensity: 0.58f);
                return;
            }

            if (ev.SecondaryId == HeiD.CueFakeDeath)
            {
                bool spotVisible = sameTeam || IsPointVisible(ev.Position);
                if (!spotVisible) return;

                Vector3 deathGround = WorldScale.ToWorld(ev.Position);
                Quaternion deathRot = e?.Transform != null
                    ? e.Transform.rotation
                    : Quaternion.LookRotation(new Vector3(unit.Facing.X, 0f, unit.Facing.Y), Vector3.up);
                SpawnHeiFakeCorpse(e, unit, deathGround, deathRot, sameTeam, d.InvisDuration + 1.0f);

                if (sameTeam && EnsureHeiShadowAssets())
                    SpawnHeiShadowGroundBurst(deathGround + Vector3.up * 0.04f, radius: 1.50f, duration: 0.30f, intensity: 0.65f);
            }
        }

        void SpawnHeiFakeCorpse(Entry e, Unit unit, Vector3 pos, Quaternion rot, bool friendlyViewer, float maxDuration)
        {
            if (e?.ModelPrefab == null) return;
            var c = AcquireHeiFakeCorpse(e.ModelPrefab, pos, rot);
            c.Root.transform.SetPositionAndRotation(pos, rot);
            c.Root.transform.localScale = c.DefaultLocalScale;
            if (!c.Root.activeSelf) c.Root.SetActive(true);

            if (c.Bodygroups != null)
            {
                c.Bodygroups.ResetToDefaults(c.Renderers);
            }
            else if (c.Renderers != null)
            {
                for (int i = 0; i < c.Renderers.Length; i++)
                    if (c.Renderers[i] != null) c.Renderers[i].enabled = c.DefaultRendererEnabled[i];
            }

            if (c.Renderers != null)
            {
                if (friendlyViewer)
                {
                    // Subtle cool tint for Hei & allies so their team can distinguish the decoy corpse from a real death.
                    c.TintBlock.Clear();
                    c.TintBlock.SetColor(IdHeiCorpseBaseColor, HeiFakeCorpseFriendlyTint);
                    c.TintBlock.SetColor(IdHeiCorpseColor, HeiFakeCorpseFriendlyTint);
                }
                for (int i = 0; i < c.Renderers.Length; i++)
                {
                    var r = c.Renderers[i];
                    if (r == null) continue;
                    r.shadowCastingMode = c.DefaultShadowModes[i];
                    r.receiveShadows = c.DefaultReceiveShadows[i];
                    r.SetPropertyBlock(friendlyViewer ? c.TintBlock : null);
                }
            }

            if (c.Anim != null)
            {
                c.Anim.Stop();
                c.Anim.enabled = true;
                if (c.DeathClip != null && c.Anim[c.DeathClip] is AnimationState st)
                {
                    st.wrapMode = WrapMode.ClampForever;
                    st.time = 0f;
                    st.speed = Mathf.Max(0.1f, unit.TimeScale);
                    st.weight = 1f;
                    st.enabled = true;
                    c.Bodygroups?.ApplyAt(st.clip, 0f);
                    c.Anim.Play(c.DeathClip, PlayMode.StopAll);
                    c.Anim.Sample();
                }
            }

            c.OwnerUnitId = unit.Id;
            c.Position = pos;
            c.Elapsed = 0f;
            c.MaxDuration = Mathf.Max(1.2f, maxDuration);
            c.FriendlyViewer = friendlyViewer;
            heiFakeCorpses.Add(c);
        }

        void StepHeiFakeCorpses(bool worldPaused)
        {
            if (heiFakeCorpses.Count == 0) return;
            float dt = worldPaused ? 0f : frameDt * ViewClock.GlobalTimeScale;
            var world = boundClient?.World;

            for (int i = heiFakeCorpses.Count - 1; i >= 0; i--)
            {
                var c = heiFakeCorpses[i];
                if (c.Root == null)
                {
                    heiFakeCorpses.RemoveAt(i);
                    continue;
                }
                c.Elapsed += dt;
                var ownerUnit = world != null ? world.GetUnit(c.OwnerUnitId) : null;
                bool stillDisguised = ownerUnit != null && ownerUnit.IsAlive && HeiFakeDeathModifier.Of(ownerUnit) != null;
                bool expired = c.Elapsed >= c.MaxDuration || (!stillDisguised && c.Elapsed >= 0.95f);

                if (expired)
                {
                    if (EnsureHeiShadowAssets())
                    {
                        for (int k = 0; k < 4; k++)
                        {
                            float a = (k / 4f) * Mathf.PI * 2f + Random.Range(-0.3f, 0.3f);
                            Vector3 radial = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                            SpawnHeiShadowWisp(
                                c.Position + radial * Random.Range(0.15f, 0.45f) + Vector3.up * Random.Range(0.25f, 0.65f),
                                radial * Random.Range(0.6f, 1.3f) + Vector3.up * Random.Range(0.9f, 1.8f),
                                scale: Random.Range(0.42f, 0.68f),
                                duration: Random.Range(0.22f, 0.34f),
                                intensity: 0.68f);
                        }
                    }
                    ReleaseHeiFakeCorpse(c);
                    heiFakeCorpses.RemoveAt(i);
                }
            }
        }
    }
}
