using Fbt.Core;
using UnityEngine;

namespace Fbt.View
{
    public sealed partial class UnitViews
    {
        sealed partial class HeiLoadoutView
        {
            public int AirRCastAfterimagesSpawned;

            public bool TryGetDissolveVisual(Unit unit, out float alphaScale, out Color tint)
            {
                if (unit != null && unit.Casting is HeiR r && r.CastFromW)
                {
                    float castTotal = Mathf.Max(0.05f, r.CastTimeFor(unit));
                    float p = 1f - Mathf.Clamp01(unit.CastRemaining / castTotal);
                    float fadeT = SmoothStep01((p - 0.10f) / 0.90f);
                    float tintT = SmoothStep01(p / 0.65f);
                    alphaScale = Mathf.Lerp(1f, r.IsShadowEntering(unit) ? 0.08f : 0.14f, fadeT);
                    tint = Color.Lerp(Color.white, new Color(0.10f, 0.24f, 0.44f, 1f), tintT);
                    return true;
                }
                alphaScale = 1f;
                tint = Color.white;
                return false;
            }
        }

        static void SyncHeiShadowEnterClip(Entry e, Unit unit, HeiR hrEnter)
        {
            if (e?.Animation == null || hrEnter == null) return;
            if (hrEnter.CastFromW)
            {
                string clip = e.Animation["spell_2"] != null ? "spell_2" : "spell_4";
                if (e.Animation[clip] is AnimationState stAir)
                {
                    if (e.Clip != clip)
                    {
                        if (!stAir.enabled) stAir.weight = 0f;
                        e.Animation.CrossFade(clip, ViewClock.ScaledCrossFade(0.06f, unit.TimeScale));
                        stAir.time = 0.12f;
                        e.Bodygroups?.ApplyAt(stAir.clip, 0.12f);
                        e.Clip = clip;
                    }
                    if (stAir.time < 0.10f) stAir.time = 0.10f;
                    else if (stAir.time > 0.24f) stAir.time = 0.24f;
                    stAir.speed = 0.28f * unit.TimeScale;
                    e.ActionRemaining = Mathf.Max(e.ActionRemaining, 0.12f);
                }
                return;
            }

            if (e.Animation["spell_4"] is AnimationState stEnter)
            {
                if (e.Clip != "spell_4")
                {
                    if (!stEnter.enabled) stEnter.weight = 0f;
                    e.Animation.CrossFade("spell_4", ViewClock.ScaledCrossFade(0.05f, unit.TimeScale));
                    stEnter.time = 0.16f;
                    e.Bodygroups?.ApplyAt(stEnter.clip, 0.16f);
                    e.Clip = "spell_4";
                }
                if (stEnter.time < 0.16f) stEnter.time = 0.16f;
                else if (stEnter.time > HeiWLandCrouchHold) stEnter.time = HeiWLandCrouchHold;
                stEnter.speed = stEnter.time < HeiWLandCrouchHold ? 0.90f * unit.TimeScale : 0f;
                e.ActionRemaining = Mathf.Max(e.ActionRemaining, 0.12f);
            }
        }

        static void ApplyHeiShadowEnterPose(HeiPoseRig rig, Unit unit, Vector3 rRight, Vector3 rUp)
        {
            if (unit == null || !(unit.Casting is HeiR hr) || rig?.Bip01 == null)
                return;
            bool airCast = hr.CastFromW;
            bool groundShadowSink = !airCast && hr.IsShadowEntering(unit);
            if (!airCast && !groundShadowSink)
                return;

            float castTotal = Mathf.Max(0.05f, hr.CastTimeFor(unit));
            float p = 1f - Mathf.Clamp01(unit.CastRemaining / castTotal);

            if (airCast)
            {
                // Mid-air W dissolve: weightless suspended silhouette — arched back, tucked knees, coat flaring in shadow updraft.
                float liftT = SmoothStep01(p / 0.42f);
                float dissolveT = SmoothStep01(p);
                RotateBoneInWorldAxis(rig.Bip01, rRight, -9f * liftT);
                RotateBoneInWorldAxis(rig.Spine1, rRight, -11f * liftT);
                RotateBoneInWorldAxis(rig.Head, rRight, 14f * liftT);
                RotateBoneInWorldAxis(rig.LThigh, rRight, -24f * liftT);
                RotateBoneInWorldAxis(rig.LCalf, rRight, 34f * liftT);
                RotateBoneInWorldAxis(rig.RThigh, rRight, -14f * liftT);
                RotateBoneInWorldAxis(rig.RCalf, rRight, 24f * liftT);
                if (rig.CoatBackRoot != null)
                    RotateBoneInWorldAxis(rig.CoatBackRoot, rRight, -32f * dissolveT);
                ApplyCoatWave(rig.CoatBackL, rRight, rUp, 0.55f + 0.65f * dissolveT, rig.CoatPhase, 0.0f, -24f, 11f, 6f, 0f, -1f);
                ApplyCoatWave(rig.CoatBackR, rRight, rUp, 0.55f + 0.65f * dissolveT, rig.CoatPhase, 1.2f, -24f, 11f, 6f, 0f, 1f);
                ApplyCoatWave(rig.CoatSideL, rRight, rUp, 0.50f + 0.60f * dissolveT, rig.CoatPhase, 2.0f, -18f, 9f, 5f, 0f, -1f);
                ApplyCoatWave(rig.CoatSideR, rRight, rUp, 0.50f + 0.60f * dissolveT, rig.CoatPhase, 3.2f, -18f, 9f, 5f, 0f, 1f);
                return;
            }

            // Ground 4+ shadow infiltration: crouch and sink cleanly straight into the shadow on the ground.
            float crouchT = SmoothStep01(p / 0.34f);
            float sinkT = SmoothStep01((p - 0.22f) / 0.78f);
            float sinkMeters = 1.55f * sinkT * sinkT;

            RotateBoneInWorldAxis(rig.Spine1, rRight, 14f * crouchT);
            RotateBoneInWorldAxis(rig.Head, rRight, 10f * crouchT);
            rig.Bip01.position -= rUp * sinkMeters;

            if (sinkT > 0.01f)
            {
                if (rig.CoatBackRoot != null)
                    RotateBoneInWorldAxis(rig.CoatBackRoot, rRight, -24f * sinkT);
                ApplyCoatWave(rig.CoatBackL, rRight, rUp, sinkT, rig.CoatPhase, 0.0f, -18f, 8f, 4f, 0f, -1f);
                ApplyCoatWave(rig.CoatBackR, rRight, rUp, sinkT, rig.CoatPhase, 1.2f, -18f, 8f, 4f, 0f, 1f);
                ApplyCoatWave(rig.CoatSideL, rRight, rUp, sinkT, rig.CoatPhase, 2.0f, -14f, 6f, 4f, 0f, -1f);
                ApplyCoatWave(rig.CoatSideR, rRight, rUp, sinkT, rig.CoatPhase, 3.2f, -14f, 6f, 4f, 0f, 1f);
            }
        }

        void StepHeiShadowEnterFx(Entry e, HeiLoadoutView hv, Unit unit, HeiR r)
        {
            float dtEnter = frameDt * Mathf.Max(0.05f, unit.TimeScale);
            float castTotal = Mathf.Max(0.05f, r.CastTimeFor(unit));
            float p = 1f - Mathf.Clamp01(unit.CastRemaining / castTotal);

            if (r.CastFromW)
            {
                Vector3 center = e.Transform.position + Vector3.up * 0.98f;
                int wantGhosts = p >= 0.62f ? 2 : (p >= 0.28f ? 1 : 0);
                if (wantGhosts > hv.AirRCastAfterimagesSpawned && e.ModelPrefab != null)
                {
                    hv.AirRCastAfterimagesSpawned = wantGhosts;
                    string clip = !string.IsNullOrEmpty(e.Clip) ? e.Clip : "spell_2";
                    float clipTime = e.Animation != null && e.Animation[clip] is AnimationState st ? st.time : 0.14f;
                    SpawnIkkiAfterimage(
                        e.ModelPrefab,
                        e.Transform.position + Vector3.up * (0.06f * wantGhosts),
                        e.Transform.rotation,
                        clip,
                        clipTime,
                        ownerEntryIndex: entries.IndexOf(e),
                        timeScale: unit.TimeScale,
                        animRate: 0f,
                        freezeDuration: 0f,
                        startAlpha: Mathf.Lerp(0.62f, 0.36f, p),
                        fadeDelay: 0f,
                        fadeDuration: 0.28f,
                        tint: HeiShadowAfterimageTint,
                        glow: new Color(0.18f, 0.78f, 1.00f, 0.82f));
                }

                hv.NextShadowEnterFxIn -= dtEnter;
                if (hv.NextShadowEnterFxIn <= 0f)
                {
                    hv.NextShadowEnterFxIn = 0.045f;
                    float ang = p * 9.5f + Random.Range(-0.45f, 0.45f);
                    Vector3 rad = new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang));
                    Vector3 tang = new Vector3(-rad.z, 0f, rad.x);
                    float orbitR = Mathf.Lerp(1.35f, 0.24f, p);
                    float yOff = Random.Range(-0.55f, 0.62f) * Mathf.Lerp(1.0f, 0.45f, p);
                    Vector3 wispPos = center + rad * orbitR + Vector3.up * yOff;
                    Vector3 wispVel = -rad * Random.Range(2.2f, 3.6f) + tang * Random.Range(1.4f, 2.6f) + Vector3.up * Random.Range(0.4f, 1.5f);
                    SpawnHeiShadowWisp(wispPos, wispVel, scale: Random.Range(0.48f, 0.84f),
                        duration: Random.Range(0.22f, 0.34f), intensity: 0.84f + 0.34f * p);

                    Vector3 shardFrom = center + rad * (orbitR + 0.42f) + Vector3.up * Random.Range(-0.45f, 0.55f);
                    Vector3 shardDir = (center - shardFrom).normalized;
                    SpawnHeiShadowShard(shardFrom, shardDir * Random.Range(5.2f, 8.2f),
                        length: Random.Range(0.45f, 0.75f), width: Random.Range(0.07f, 0.12f),
                        duration: Random.Range(0.14f, 0.22f), intensity: 0.88f + 0.25f * p);

                    if (p > 0.16f)
                        SpawnHeiBlinkTrace(shardFrom, center + Random.insideUnitSphere * 0.25f, duration: 0.11f);
                }
                return;
            }

            hv.NextShadowEnterFxIn -= dtEnter;
            if (hv.NextShadowEnterFxIn <= 0f)
            {
                hv.NextShadowEnterFxIn = 0.055f;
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

        void HandleHeiShadowEnterStartCue(HeiLoadoutView hv, Entry e, Unit unit, HeiR r, in SimEvent ev, bool spotVisible, bool hidden)
        {
            hv.NextShadowEnterFxIn = 0.03f;
            hv.AirRCastAfterimagesSpawned = 0;

            bool inAir = r != null && r.CastFromW;
            float castDur = r != null ? r.CastTimeFor(unit) : HeiTalents.RedRCastTime;
            if (!hidden && e?.Animation != null)
            {
                string clip = inAir && e.Animation["spell_2"] != null ? "spell_2" : "spell_4";
                if (e.Animation[clip] is AnimationState stEnter)
                {
                    if (!stEnter.enabled) stEnter.weight = 0f;
                    e.Animation.CrossFade(clip, ViewClock.ScaledCrossFade(0.05f, unit.TimeScale));
                    float startTime = inAir ? 0.12f : 0.16f;
                    stEnter.time = startTime;
                    stEnter.speed = (inAir ? 0.28f : 0.85f) * unit.TimeScale;
                    e.Bodygroups?.ApplyAt(stEnter.clip, startTime);
                    e.Clip = clip;
                    e.ActionBaseRate = inAir ? 0.28f : 0.85f;
                    e.ActionRemaining = castDur + 0.12f;
                    e.PlayOutRate = -1f;
                }
            }

            if (!spotVisible) return;

            Vector3 ground = WorldScale.ToWorld(ev.Position);
            if (inAir)
            {
                float hMeters = r.CastAirHeight * WorldScale.MetersPerUnit;
                Vector3 airCenter = ground + Vector3.up * (hMeters + 0.98f);
                SpawnHeiQElectricSnap(airCenter, scale: 1.05f, duration: 0.24f);
                if (EnsureHeiShadowAssets())
                {
                    for (int i = 0; i < 8; i++)
                    {
                        float a = (i / 8f) * Mathf.PI * 2f + Random.Range(-0.22f, 0.22f);
                        Vector3 rad = new Vector3(Mathf.Cos(a), Random.Range(-0.35f, 0.35f), Mathf.Sin(a)).normalized;
                        SpawnHeiShadowWisp(airCenter + rad * 1.15f, -rad * 2.6f + Vector3.up * 0.65f,
                            scale: 0.66f, duration: 0.34f, intensity: 0.94f);
                        if (i < 6)
                        {
                            SpawnHeiShadowShard(airCenter + rad * 1.35f, -rad * 6.4f,
                                length: 0.62f, width: 0.095f, duration: 0.22f, intensity: 0.96f);
                        }
                    }
                }
                var airRing = SpawnTimed(AbilityVisual.HeiQDischargeRingFx, unit, -1, null, 0.36f,
                    airCenter, Quaternion.Euler(Random.Range(-18f, 18f), Random.Range(0f, 360f), Random.Range(-18f, 18f)), destroyImmediate: true);
                if (airRing != null) { airRing.SetUniformScale(0.44f); airRing.BindClock(unit.Id, 1.45f); airRing.Mdx?.Step(0.05f); }
                PlayHeiCueSfx(e, hv, unit, hidden, airCenter, HeiSfxChannel.BladeSlash, "Billy/Knives/karambit_draw", 0.56f, allowPositionalWhenHidden: spotVisible);
                PlayHeiCueSfx(e, hv, unit, hidden, airCenter, HeiSfxChannel.BlinkStep, "MetalBat/Sfx/mb_sfx_subbass", 0.48f, allowPositionalWhenHidden: spotVisible);
                return;
            }

            if (EnsureHeiShadowAssets())
            {
                SpawnHeiShadowGroundBurst(ground + Vector3.up * 0.05f, radius: 1.95f,
                    duration: castDur + 0.14f, intensity: 1.05f);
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
            PlayHeiCueSfx(e, hv, unit, hidden, ground, HeiSfxChannel.BladeSlash, "Billy/Knives/karambit_draw", 0.56f, allowPositionalWhenHidden: spotVisible);
            PlayHeiCueSfx(e, hv, unit, hidden, ground, HeiSfxChannel.BlinkStep, "MetalBat/Sfx/mb_sfx_subbass", 0.44f, allowPositionalWhenHidden: spotVisible);
        }

        void HandleHeiShadowEnterCompleteCue(HeiLoadoutView hv, Entry e, Unit unit, HeiR r, in SimEvent ev, bool spotVisible)
        {
            if (!spotVisible) return;

            Vector3 ground = WorldScale.ToWorld(ev.Position);
            bool inAir = r != null && r.ShadowEnteredFromW;
            if (inAir)
            {
                float hMeters = r.ShadowEnterHeight * WorldScale.MetersPerUnit;
                Vector3 airBase = ground + Vector3.up * hMeters;
                Vector3 airCenter = airBase + Vector3.up * 0.95f;
                SpawnHeiQElectricSnap(airCenter, scale: 1.25f, duration: 0.26f);
                if (EnsureHeiShadowAssets())
                {
                    for (int i = 0; i < 8; i++)
                    {
                        float a = (i / 8f) * Mathf.PI * 2f + Random.Range(-0.2f, 0.2f);
                        Vector3 dir = new Vector3(Mathf.Cos(a), Random.Range(-0.45f, 0.55f), Mathf.Sin(a)).normalized;
                        SpawnHeiShadowWisp(airCenter + dir * 0.25f, dir * Random.Range(2.4f, 4.2f) + Vector3.up * 0.8f,
                            scale: Random.Range(0.55f, 0.88f), duration: Random.Range(0.24f, 0.38f), intensity: 1.05f);
                    }
                }
                if (e?.ModelPrefab != null)
                {
                    Quaternion rot = e.Transform != null
                        ? e.Transform.rotation
                        : Quaternion.LookRotation(new Vector3(unit.Facing.X, 0f, unit.Facing.Y), Vector3.up);
                    SpawnIkkiAfterimage(
                        e.ModelPrefab, airBase, rot,
                        "spell_2", 0.16f, ownerEntryIndex: entries.IndexOf(e),
                        timeScale: unit.TimeScale, animRate: 0f, freezeDuration: 0f,
                        startAlpha: 0.58f, fadeDelay: 0f, fadeDuration: 0.30f,
                        tint: HeiShadowAfterimageTint,
                        glow: new Color(0.18f, 0.78f, 1.00f, 0.86f));
                }
                var blinkFx = SpawnTimed(AbilityVisual.HeiEShadowBlinkFx, unit, -1, null, 0.40f,
                    airCenter, Quaternion.identity, destroyImmediate: true);
                if (blinkFx != null)
                {
                    blinkFx.SetUniformScale(1.12f);
                    blinkFx.BindClock(unit.Id, 1.50f);
                }
                if (r.ShadowHostId >= 0 && FindUnitEntryById(r.ShadowHostId) is Entry hostEntry
                    && hostEntry.Transform != null && !hostEntry.HiddenByFog && !hostEntry.MeshHidden)
                {
                    Vector3 hostChest = hostEntry.Transform.position + Vector3.up * 0.95f;
                    Vector3 streakEnd = Vector3.Lerp(airCenter, hostChest, Mathf.Clamp01(4.2f / Mathf.Max(0.5f, Vector3.Distance(airCenter, hostChest))));
                    SpawnHeiBlinkTrace(airCenter, streakEnd, duration: 0.18f);
                }
                PlayHeiPosSfx(hv, unit, airCenter, HeiSfxChannel.BlinkStep, "MetalBat/Sfx/mb_sfx_blink", 0.66f);
                return;
            }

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
            var groundBlinkFx = SpawnTimed(AbilityVisual.HeiEShadowBlinkFx, unit, -1, null, 0.38f,
                ground, Quaternion.identity, destroyImmediate: true);
            if (groundBlinkFx != null)
            {
                groundBlinkFx.SetUniformScale(1.02f);
                groundBlinkFx.BindClock(unit.Id, 1.45f);
            }
            PlayHeiPosSfx(hv, unit, ground, HeiSfxChannel.BlinkStep, "MetalBat/Sfx/mb_sfx_blink", 0.64f);
        }
    }
}
