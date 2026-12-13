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

        void SyncHeiRDomain(Entry e, HeiLoadoutView hv, Unit unit, bool ownHeroUnit)
        {
            StepHeiShadowExitHasteAfterimages(e, unit);

            var r = HeiR.Of(unit);
            SyncHeiShadowHostMark(hv, unit, r, ownHeroUnit);
            if (r != null && r.ShadowEntering)
            {
                HideHeiRDomainRig(hv);
                bool visible = e?.Transform != null && (ownHeroUnit || (!e.HiddenByFog && !e.MeshHidden));
                if (visible && !wasWorldPaused && EnsureHeiShadowAssets())
                {
                    float dtEnter = frameDt * Mathf.Max(0.05f, unit.TimeScale);
                    hv.NextShadowEnterFxIn -= dtEnter;
                    if (hv.NextShadowEnterFxIn <= 0f)
                    {
                        hv.NextShadowEnterFxIn = 0.055f;
                        float p = HeiTalents.ShadowEnterDuration > 1e-4f
                            ? 1f - Mathf.Clamp01(r.ShadowEnterRemaining / HeiTalents.ShadowEnterDuration)
                            : 1f;
                        Vector3 g = e.Transform.position;
                        float ang = Random.Range(0f, Mathf.PI * 2f);
                        Vector3 rad = new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang));
                        float ringR = Mathf.Lerp(1.15f, 0.28f, p);
                        Vector3 wispPos = g + rad * ringR + Vector3.up * Mathf.Lerp(0.18f, 0.55f, p);
                        Vector3 wispVel = -rad * Random.Range(1.2f, 2.4f) + Vector3.up * Random.Range(1.6f, 2.8f);
                        SpawnHeiShadowWisp(wispPos, wispVel, scale: Random.Range(0.45f, 0.78f),
                            duration: Random.Range(0.22f, 0.34f), intensity: 0.78f + 0.32f * p);
                        if (p > 0.20f)
                        {
                            Vector3 arcFrom = g + rad * (ringR + 0.35f) + Vector3.up * 0.14f;
                            Vector3 arcTo = g + Vector3.up * Mathf.Lerp(0.95f, 0.25f, p);
                            SpawnHeiBlinkTrace(arcFrom, arcTo, duration: 0.11f);
                        }
                    }
                }
                return;
            }
            if (r != null && r.ShadowActive)
            {
                HideHeiRDomainRig(hv);
                return;
            }

            bool castingR = unit != null && unit.IsAlive && r != null && unit.Casting == r;
            bool shadowBurstR = unit != null && unit.IsAlive && r != null && r.ShadowBursting;
            bool stormActive = (unit != null && unit.IsAlive && r != null && r.Vanished) || shadowBurstR;
            bool active = castingR || stormActive;

            Vector3 centerWorld = hv.StormRig != null ? hv.StormRig.LastCenterWorld : Vector3.zero;
            bool castTargetLocked = castingR && HeiTalents.HasPhantomStorm(unit)
                && unit.CastTarget.Unit is Unit lockTarget && lockTarget.IsAlive;
            bool singleLock = (!shadowBurstR && stormActive && r.IsSingleTargetLock) || castTargetLocked;
            float radiusM = shadowBurstR
                ? HeiTalents.ShadowExitOriginRadius * WorldScale.MetersPerUnit
                : (singleLock ? (stormActive ? 1.85f : 1.55f) : (r != null ? r.Radius * WorldScale.MetersPerUnit : 3.5f));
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
                targetIntensity = shadowBurstR ? 1.35f : 1.08f;
                ringScale = 1.00f;
                rig.LastCenterWorld = centerWorld;
                rig.LastRadiusMeters = radiusM;
            }
            else
            {
                centerWorld = rig.LastCenterWorld;
                radiusM = rig.LastRadiusMeters;
            }

            float fadeRate = shadowBurstR ? 18.0f : (active ? 8.5f : 4.2f);
            rig.Intensity = Mathf.MoveTowards(rig.Intensity, targetIntensity, dt * fadeRate);
            float spinRate = shadowBurstR ? 2.15f * 1.35f * speedMult : (stormActive ? 2.15f * speedMult : 1.10f);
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
                rig.GroundBlock.SetFloat(IdHeiShadowIntensity, rig.Intensity * (shadowBurstR ? 1.10f : (stormActive ? 0.96f : 0.72f)));
                rig.GroundBlock.SetFloat(IdHeiShadowProgress, 0f);
                rig.GroundBlock.SetFloat(IdHeiShadowPhase, rig.Phase);
                rig.GroundBlock.SetFloat(IdHeiShadowSeed, 2.7f);
                rig.GroundRenderer.SetPropertyBlock(rig.GroundBlock);
            }

            UpdateHeiRPerimeterRings(rig, centerWorld, drawRadius, stormActive, castFrac);

            if (rig.TargetTether != null)
            {
                if (castTargetLocked && e?.Transform != null && !e.HiddenByFog && !e.MeshHidden)
                {
                    Vector3 from = e.Transform.position + Vector3.up * 1.10f;
                    Vector3 to = centerWorld + Vector3.up * 1.02f;
                    var cam = Camera.main;
                    Vector3 camPos = cam != null ? cam.transform.position : to + new Vector3(0f, 12f, -10f);
                    int tick = Mathf.FloorToInt(rig.Phase * 28f) + unit.Id * 7;
                    PlaceElectricRibbon(rig.TargetTether, from, to, Mathf.Lerp(0.38f, 0.68f, castFrac), camPos, pullTowardCam: 0.14f, lengthPad: 1.20f);
                    ApplyElectricBlock(rig.TargetTether, 2f, 4f, (tick * 3) & 7, (tick & 1) != 0, 1.10f + 0.95f * castFrac, HeiElecArcOuter, HeiElecArcCore);
                }
                else if (rig.TargetTether.Renderer != null && rig.TargetTether.Renderer.enabled)
                {
                    rig.TargetTether.Renderer.enabled = false;
                }
            }

            if (!wasWorldPaused && active)
            {
                rig.NextAmbientFxIn -= dt;
                if (rig.NextAmbientFxIn <= 0f)
                {
                    if (stormActive)
                    {
                        rig.NextAmbientFxIn = (shadowBurstR ? 0.042f : 0.065f) / speedMult;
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
            bool spotVisible = own || !hidden || IsPointVisible(ev.Position) || ((r.Vanished || r.ShadowBursting) && IsPointVisible(r.StormCenter));
            float speedScale = HeiR.EffectiveStormSpeed(unit);

            if (ev.SecondaryId == HeiR.CueCastStart)
            {
                if (spotVisible)
                {
                    Vector3 ground = WorldScale.ToWorld(ev.Position);
                    if (EnsureHeiShadowAssets())
                        SpawnHeiShadowGroundBurst(ground + Vector3.up * 0.04f, radius: 2.15f, duration: 0.42f, intensity: 0.72f);
                    var ring = SpawnTimed(AbilityVisual.HeiQDischargeRingFx, unit, -1, null, 0.32f,
                        ground + Vector3.up * 0.08f, Quaternion.Euler(0f, Random.Range(0f, 360f), 0f), destroyImmediate: true);
                    if (ring != null)
                    {
                        ring.SetUniformScale(0.46f);
                        ring.BindClock(unit.Id, 1.45f);
                        ring.Mdx?.Step(0.05f);
                    }
                    PlayHeiCueSfx(e, hv, unit, hidden, ground, HeiSfxChannel.BladeSlash, "Billy/Knives/karambit_draw", 0.40f, allowPositionalWhenHidden: spotVisible);
                }
                return;
            }

            if (ev.SecondaryId == HeiR.CueVanish)
            {
                Vector3 centerGround = WorldScale.ToWorld(ev.Position);
                if (spotVisible)
                {
                    float vanishRadiusM = r.ShadowBursting
                        ? HeiTalents.ShadowExitOriginRadius * WorldScale.MetersPerUnit
                        : r.Radius * WorldScale.MetersPerUnit;
                    SpawnHeiRVanishFx(e, unit, centerGround, vanishRadiusM, r.ShadowBursting, speedScale);
                    PlayHeiCueSfx(e, hv, unit, hidden, centerGround, HeiSfxChannel.BlinkStep, "MetalBat/Sfx/mb_sfx_blink", 0.48f, allowPositionalWhenHidden: spotVisible);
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
                    bool shadowBurst = r.ShadowBursting;
                    float fxRadiusM = shadowBurst
                        ? HeiTalents.ShadowExitOriginRadius * WorldScale.MetersPerUnit
                        : (r.IsSingleTargetLock ? 2.05f : r.Radius * WorldScale.MetersPerUnit);
                    float fxSpeed = shadowBurst ? speedScale / 0.78f : speedScale;
                    SpawnHeiRStrikeFx(e, unit, centerGround, strikeGround, fxRadiusM, r.StrikesFired, fxSpeed);
                    PlayHeiCueSfxVariant(e, hv, unit, hidden, strikeGround, HeiSfxChannel.BladeSlash, PickHeiKnifeSlashClip, 0.44f, allowPositionalWhenHidden: spotVisible);
                }
                if (own) FollowCamera.Shake(r.ShadowBursting ? 1.55f : 1.35f, 0.06f);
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
                    PlayHeiCueSfxVariant(e, hv, unit, hidden, chest, HeiSfxChannel.ElectricShock, PickHeiElectricClip, 0.22f, allowPositionalWhenHidden: spotVisible);
                }
                return;
            }

            if (ev.SecondaryId == HeiR.CueFinisher)
            {
                Vector3 centerGround = WorldScale.ToWorld(ev.Position);
                if (spotVisible)
                {
                    float fxRadiusM = r.IsSingleTargetLock ? 2.35f : r.Radius * WorldScale.MetersPerUnit;
                    SpawnHeiRFinisherFx(e, unit, centerGround, fxRadiusM, speedScale);
                    PlayHeiCueSfx(e, hv, unit, hidden, centerGround, HeiSfxChannel.HeavyImpact, "Billy/Knives/knife_hit_heavy", 0.52f, allowPositionalWhenHidden: spotVisible);
                    PlayHeiCueSfxVariant(e, hv, unit, hidden, centerGround, HeiSfxChannel.ElectricShock, PickHeiElectricClip, 0.32f, allowPositionalWhenHidden: spotVisible);
                }
                if (own) FollowCamera.Shake(3.6f, 0.14f);
                return;
            }

            if (ev.SecondaryId == HeiR.CueReappear)
            {
                Vector3 emergeGround = WorldScale.ToWorld(ev.Position);
                if (spotVisible)
                {
                    SpawnHeiRReappearFx(unit, emergeGround);
                    PlayHeiCueSfx(e, hv, unit, hidden, emergeGround, HeiSfxChannel.BlinkStep, "MetalBat/Sfx/mb_sfx_blink", 0.38f, allowPositionalWhenHidden: spotVisible);
                }
                float reappearRate = 1.35f * speedScale;
                if (!hidden && PlayFromStart(e, "attack_2", reappearRate * unit.TimeScale, unit.TimeScale, fadeOverride: 0.04f))
                {
                    e.ActionRemaining = 0.28f / speedScale;
                    e.PlayOutRate = reappearRate;
                }
                return;
            }

            if (ev.SecondaryId == HeiR.CueShadowEnterStart)
            {
                hv.NextShadowEnterFxIn = 0.03f;
                if (!hidden && e?.Animation != null && e.Animation["spell_4"] is AnimationState stEnter)
                {
                    if (!stEnter.enabled) stEnter.weight = 0f;
                    e.Animation.CrossFade("spell_4", ViewClock.ScaledCrossFade(0.05f, unit.TimeScale));
                    stEnter.time = 0.16f;
                    stEnter.speed = 0.85f * unit.TimeScale;
                    e.Bodygroups?.ApplyAt(stEnter.clip, 0.16f);
                    e.Clip = "spell_4";
                    e.ActionBaseRate = 0.85f;
                    e.ActionRemaining = HeiTalents.ShadowEnterDuration + 0.12f;
                    e.PlayOutRate = -1f;
                }
                if (spotVisible)
                {
                    Vector3 ground = WorldScale.ToWorld(ev.Position);
                    if (EnsureHeiShadowAssets())
                    {
                        SpawnHeiShadowGroundBurst(ground + Vector3.up * 0.05f, radius: 1.95f,
                            duration: HeiTalents.ShadowEnterDuration + 0.14f, intensity: 1.05f);
                        for (int i = 0; i < 5; i++)
                        {
                            float a = (i / 5f) * Mathf.PI * 2f + Random.Range(-0.25f, 0.25f);
                            Vector3 rad = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                            SpawnHeiShadowWisp(ground + rad * 0.95f + Vector3.up * 0.20f,
                                -rad * 1.6f + Vector3.up * 2.1f, scale: 0.62f, duration: 0.34f, intensity: 0.88f);
                        }
                    }
                    var ring = SpawnTimed(AbilityVisual.HeiQDischargeRingFx, unit, -1, null, 0.36f,
                        ground + Vector3.up * 0.08f, Quaternion.Euler(0f, Random.Range(0f, 360f), 0f), destroyImmediate: true);
                    if (ring != null) { ring.SetUniformScale(0.42f); ring.BindClock(unit.Id, 1.35f); ring.Mdx?.Step(0.05f); }
                    PlayHeiCueSfx(e, hv, unit, hidden, ground, HeiSfxChannel.BlinkStep, "Billy/Knives/karambit_draw", 0.36f, allowPositionalWhenHidden: spotVisible);
                }
                return;
            }

            if (ev.SecondaryId == HeiR.CueShadowEnter)
            {
                if (spotVisible)
                {
                    Vector3 ground = WorldScale.ToWorld(ev.Position);
                    if (EnsureHeiShadowAssets())
                        SpawnHeiShadowGroundBurst(ground + Vector3.up * 0.05f, radius: 1.55f, duration: 0.32f, intensity: 0.96f);
                    if (e?.ModelPrefab != null)
                    {
                        Quaternion rot = e.Transform != null
                            ? e.Transform.rotation
                            : Quaternion.LookRotation(new Vector3(unit.Facing.X, 0f, unit.Facing.Y), Vector3.up);
                        SpawnIkkiAfterimage(
                            e.ModelPrefab, ground + Vector3.down * 0.35f, rot,
                            "spell_4", HeiWLandCrouchHold, ownerEntryIndex: entries.IndexOf(e),
                            timeScale: unit.TimeScale, animRate: 0f, freezeDuration: 0f,
                            startAlpha: 0.70f, fadeDelay: 0f, fadeDuration: 0.26f,
                            tint: HeiShadowAfterimageTint,
                            glow: new Color(0.14f, 0.72f, 1.00f, 0.76f));
                    }
                    var blinkFx = SpawnTimed(AbilityVisual.HeiEShadowBlinkFx, unit, -1, null, 0.38f,
                        ground, Quaternion.identity, destroyImmediate: true);
                    if (blinkFx != null)
                    {
                        blinkFx.SetUniformScale(1.02f);
                        blinkFx.BindClock(unit.Id, 1.45f);
                    }
                    PlayHeiPosSfx(hv, unit, ground, HeiSfxChannel.BlinkStep, "MetalBat/Sfx/mb_sfx_blink", 0.38f);
                }
                return;
            }

            if (ev.SecondaryId == HeiR.CueShadowExitSlash)
            {
                Vector3 ground = e?.Transform != null && !hidden ? e.Transform.position : WorldScale.ToWorld(ev.Position);
                hv.DashAfterimageRemaining = 0.28f;
                hv.NextDashAfterimageIn = 0.01f;
                if (e != null && PlayFromStart(e, "attack_2", 2.45f * unit.TimeScale, unit.TimeScale, fadeOverride: 0.02f))
                {
                    e.ActionBaseRate = 2.45f;
                    e.ActionRemaining = unit.Dash != null ? float.PositiveInfinity : 0.32f;
                    e.PlayOutRate = 1.45f;
                }
                if (spotVisible)
                {
                    SpawnHeiShadowExitDashFx(e, unit, ground);
                    PlayHeiCueSfx(e, hv, unit, hidden, ground, HeiSfxChannel.HeavyImpact, "Billy/Knives/knife_heavy_swing", 0.52f, allowPositionalWhenHidden: spotVisible);
                    PlayHeiCueSfx(e, hv, unit, hidden, ground, HeiSfxChannel.CableMotion, "Vespa/vespa_w_dash", 0.32f, allowPositionalWhenHidden: spotVisible);
                }
                if (own) FollowCamera.Shake(3.4f, 0.13f);
                return;
            }

            if (ev.SecondaryId == HeiR.CueShadowBroken)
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
                    PlayHeiCueSfx(e, hv, unit, hidden, ground, HeiSfxChannel.BlinkStep, "MetalBat/Sfx/mb_sfx_blink", 0.34f, allowPositionalWhenHidden: spotVisible);
                }
            }
        }

        void SpawnHeiShadowExitDashFx(Entry e, Unit unit, Vector3 ground)
        {
            Vector3 chest = ground + Vector3.up * 1.08f;
            Vector3 dashDir = new Vector3(unit.Facing.X, 0f, unit.Facing.Y);
            if (dashDir.sqrMagnitude < 1e-4f)
                dashDir = e?.Transform != null ? e.Transform.forward : Vector3.forward;
            else
                dashDir.Normalize();
            Vector3 side = Vector3.Cross(Vector3.up, dashDir).normalized;
            Quaternion dashRot = Quaternion.LookRotation(dashDir, Vector3.up);
            Quaternion randYaw = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);

            if (EnsureHeiShadowAssets())
            {
                // Wide 360-degree AoE obsidian-cyan slash burst around emerge point + sweeping forward dash cleaves.
                SpawnHeiShadowSlash(chest, dashRot * Quaternion.Euler(6f, 0f, -14f),
                    radius: 2.95f, duration: 0.32f, delay: 0f, intensity: 1.32f, flipX: false);
                SpawnHeiShadowSlash(chest + Vector3.up * 0.08f, dashRot * Quaternion.Euler(-8f, 155f, 18f),
                    radius: 2.55f, duration: 0.28f, delay: 0.025f, intensity: 1.15f, flipX: true);
                SpawnHeiShadowSlash(chest + dashDir * 1.15f, dashRot * Quaternion.Euler(8f, 0f, -16f),
                    radius: 2.35f, duration: 0.26f, delay: 0.055f, intensity: 1.18f, flipX: false);
                SpawnHeiShadowGroundBurst(ground + Vector3.up * 0.05f, radius: 2.85f, duration: 0.38f, intensity: 1.15f);

                for (int i = 0; i < 8; i++)
                {
                    float a = (i / 8f) * Mathf.PI * 2f + Random.Range(-0.22f, 0.22f);
                    Vector3 radial = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                    Vector3 dir = (radial * 0.85f + dashDir * 0.75f + Vector3.up * Random.Range(0.06f, 0.34f)).normalized;
                    SpawnHeiShadowShard(chest, dir * Random.Range(6.2f, 9.8f),
                        length: Random.Range(0.70f, 1.15f), width: Random.Range(0.12f, 0.20f),
                        duration: Random.Range(0.18f, 0.28f), intensity: 1.08f);
                }
            }

            float dashLenM = HeiTalents.ShadowExitDashDistance * WorldScale.MetersPerUnit;
            SpawnHeiBlinkTrace(chest - dashDir * 0.35f, chest + dashDir * (dashLenM * 0.90f), duration: 0.26f);
            SpawnHeiQElectricSnap(chest, scale: 1.35f, duration: 0.28f);

            var impact = SpawnTimed(AbilityVisual.HeiEImpactFx, unit, -1, null, 0.44f, chest, randYaw, destroyImmediate: true);
            if (impact != null) { impact.SetUniformScale(0.84f); impact.BindClock(unit.Id, 1.40f); }

            var wave = SpawnTimed(AbilityVisual.HeiWSlamRingFx, unit, -1, null, 0.42f, ground + Vector3.up * 0.16f, randYaw, destroyImmediate: true);
            if (wave != null) { wave.SetUniformScale(0.54f); wave.BindClock(unit.Id, 1.45f); }

            var discharge = SpawnTimed(AbilityVisual.HeiQDischargeRingFx, unit, -1, null, 0.34f, ground + Vector3.up * 0.10f, randYaw, destroyImmediate: true);
            if (discharge != null) { discharge.SetUniformScale(0.68f); discharge.BindClock(unit.Id, 1.50f); discharge.Mdx?.Step(0.05f); }

            var razor = SpawnTimed(AbilityVisual.HeiERazorCutFx, unit, -1, null, 0.24f, chest + dashDir * 0.55f, dashRot * Quaternion.Euler(0f, 0f, -18f), destroyImmediate: true);
            if (razor != null) { razor.SetUniformScale(0.46f); razor.BindClock(unit.Id, 1.55f); }

            var blinkFx = SpawnTimed(AbilityVisual.HeiEShadowBlinkFx, unit, -1, null, 0.36f, ground, dashRot, destroyImmediate: true);
            if (blinkFx != null) { blinkFx.SetUniformScale(1.18f); blinkFx.BindClock(unit.Id, 1.45f); }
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

        sealed class HeiFakeCorpse
        {
            public GameObject Root;
            public Animation Anim;
            public int OwnerUnitId;
            public Vector3 Position;
            public float Elapsed;
            public float MaxDuration;
            public bool FriendlyViewer;
        }

        readonly List<HeiFakeCorpse> heiFakeCorpses = new List<HeiFakeCorpse>(4);

        void ClearHeiFakeCorpses()
        {
            heiShadowHasteGhosts.Clear();
            for (int i = 0; i < heiFakeCorpses.Count; i++)
                if (heiFakeCorpses[i].Root != null) Destroy(heiFakeCorpses[i].Root);
            heiFakeCorpses.Clear();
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
            var clone = Instantiate(e.ModelPrefab, pos, rot, transform);
            clone.name = $"HeiFakeCorpse_{unit.Id}";

            var colliders = clone.GetComponentsInChildren<Collider>(includeInactive: true);
            for (int i = 0; i < colliders.Length; i++) colliders[i].enabled = false;
            var audios = clone.GetComponentsInChildren<AudioSource>(includeInactive: true);
            for (int i = 0; i < audios.Length; i++) audios[i].enabled = false;

            var rends = clone.GetComponentsInChildren<Renderer>(includeInactive: true);
            var anim = clone.GetComponentInChildren<Animation>();
            if (anim != null)
            {
                var bg = anim.gameObject.GetComponent<Bodygroups>() ?? anim.gameObject.AddComponent<Bodygroups>();
                bg.Init(rends);
                anim.enabled = true;
                string deathClip = ResolveClip(anim, "death");
                if (deathClip != null && anim[deathClip] is AnimationState st)
                {
                    st.wrapMode = WrapMode.ClampForever;
                    st.time = 0f;
                    st.speed = Mathf.Max(0.1f, unit.TimeScale);
                    bg.ApplyAt(st.clip, 0f);
                    anim.Play(deathClip, PlayMode.StopAll);
                }
            }

            if (friendlyViewer)
            {
                // Subtle cool tint for Hei & allies so their team can distinguish the decoy corpse from a real death.
                var mpb = new MaterialPropertyBlock();
                mpb.SetColor("_BaseColor", new Color(0.55f, 0.78f, 0.95f, 1f));
                mpb.SetColor("_Color", new Color(0.55f, 0.78f, 0.95f, 1f));
                for (int i = 0; i < rends.Length; i++)
                    if (rends[i] != null) rends[i].SetPropertyBlock(mpb);
            }

            heiFakeCorpses.Add(new HeiFakeCorpse
            {
                Root = clone,
                Anim = anim,
                OwnerUnitId = unit.Id,
                Position = pos,
                Elapsed = 0f,
                MaxDuration = Mathf.Max(1.2f, maxDuration),
                FriendlyViewer = friendlyViewer,
            });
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
                    Destroy(c.Root);
                    heiFakeCorpses.RemoveAt(i);
                }
            }
        }
    }
}
