using System.Collections.Generic;
using Fbt.Core;
using UnityEngine;

namespace Fbt.View
{
    public sealed partial class UnitViews
    {
        static readonly Color HeiTBlastCyanTint = new Color(0.28f, 0.86f, 1.00f, 1.00f);
        static readonly Color HeiTConductiveOuter = new Color(0.22f, 0.90f, 3.25f, 1f);
        static readonly Color HeiTConductiveCore = new Color(3.40f, 4.10f, 4.80f, 1f);

        // Measured on hei.fbx: spell_1 f=6..18.5 winds Hei's bare right hand back & sideways to gather charge,
        // f=20 (0.667 s) drives the palm directly into the victim's solar plexus (~1.14 m at 1.30 m spacing),
        // and f=22..45 recovers smoothly into a low follow-through lunge back to stand as the victim is blasted away.
        const float HeiTSpellCloseCastStart = 0.06f; // f=1.8 of spell_1 (close-range cast windup)
        const float HeiTSpellHoldStart = 0.200f;   // f=6.0 of spell_1
        const float HeiTSpellHoldEnd = 0.617f;     // f=18.5 of spell_1 (right before f=20 strike impact)
        const float HeiTDetonationBurstDuration = 0.34f;
        const float HeiTDefaultImpactY = 1.14f;

        sealed class HeiTContactRig
        {
            public GameObject Root;
            public VfxPlayer.Effect PalmCoreFx;
            public ElectricQuadSlot PalmSpark;
            public ElectricQuadSlot PalmCoronaA;
            public ElectricQuadSlot PalmCoronaB;
            public ElectricQuadSlot ArcA;
            public ElectricQuadSlot ArcB;
            public ElectricQuadSlot GroundArc;
            public float Phase;
            public float BarePalmRecoverRemaining;
            public float AirDropSlamPoseRemaining;
            public float AirDropHandGlowRemaining;
        }

        sealed class HeiTDetonationBurst
        {
            public GameObject Root;
            public ElectricQuadSlot MainBeam;
            public ElectricQuadSlot ForkLeft;
            public ElectricQuadSlot ForkRight;
            public ElectricQuadSlot SkyColumn;
            public ElectricQuadSlot CoreStar;
            public ElectricQuadSlot CoronaFront;
            public ElectricQuadSlot CoronaExit;
            public Vector3 Chest;
            public Vector3 Ground;
            public Vector3 BlastDir;
            public float Power;
            public float Elapsed;
            public float Duration;
            public int Seed;
            public bool Amplified;
            public bool Active;
        }

        readonly List<HeiTDetonationBurst> heiTDetonationBursts = new List<HeiTDetonationBurst>(4);
        int heiTDetonationSeed;

        static HeiTContactRig EnsureHeiTContactRig(UnitViews owner, HeiLoadoutView hv)
        {
            if (hv.TouchRig != null) return hv.TouchRig;
            var rig = new HeiTContactRig();
            if (owner != null && EnsureHeiComboElectricAssets())
            {
                var root = new GameObject("HeiTContactRig");
                root.transform.SetParent(owner.transform, false);
                rig.Root = root;
                rig.PalmSpark = CreateElectricQuadSlot(root.transform, "PalmSpark", heiElectricSparkMat);
                rig.PalmCoronaA = CreateElectricQuadSlot(root.transform, "PalmCoronaA", heiElectricCoronaMat);
                rig.PalmCoronaB = CreateElectricQuadSlot(root.transform, "VictimCorona", heiElectricCoronaMat);
                rig.ArcA = CreateElectricQuadSlot(root.transform, "ArmChargeArc", heiElectricBoltMat);
                rig.ArcB = CreateElectricQuadSlot(root.transform, "VictimTorsoArc", heiElectricBoltMat);
                rig.GroundArc = CreateElectricQuadSlot(root.transform, "VictimGroundArc", heiElectricBoltMat);
                root.SetActive(false);
            }
            hv.TouchRig = rig;
            return rig;
        }

        static void DisableHeiTContactSlots(HeiTContactRig rig)
        {
            if (rig == null) return;
            if (rig.PalmSpark?.Renderer != null) rig.PalmSpark.Renderer.enabled = false;
            if (rig.PalmCoronaA?.Renderer != null) rig.PalmCoronaA.Renderer.enabled = false;
            if (rig.PalmCoronaB?.Renderer != null) rig.PalmCoronaB.Renderer.enabled = false;
            if (rig.ArcA?.Renderer != null) rig.ArcA.Renderer.enabled = false;
            if (rig.ArcB?.Renderer != null) rig.ArcB.Renderer.enabled = false;
            if (rig.GroundArc?.Renderer != null) rig.GroundArc.Renderer.enabled = false;
            if (rig.Root != null && rig.Root.activeSelf) rig.Root.SetActive(false);
        }

        static void HideHeiTContactRig(HeiLoadoutView hv)
        {
            var rig = hv?.TouchRig;
            if (rig == null) return;
            StopHeiTContactLoopFx(rig);
            DisableHeiTContactSlots(rig);
            rig.BarePalmRecoverRemaining = 0f;
            rig.AirDropSlamPoseRemaining = 0f;
            rig.AirDropHandGlowRemaining = 0f;
        }

        static void StopHeiTContactLoopFx(HeiTContactRig rig)
        {
            if (rig == null) return;
            if (rig.PalmCoreFx != null)
            {
                rig.PalmCoreFx.Destroy();
                rig.PalmCoreFx = null;
            }
        }

        static void DestroyHeiTContactRig(HeiLoadoutView hv)
        {
            var rig = hv?.TouchRig;
            if (rig == null) return;
            HideHeiTContactRig(hv);
            if (rig.Root != null) Destroy(rig.Root);
            rig.Root = null;
            hv.TouchRig = null;
        }

        void ClearHeiTFx()
        {
            for (int i = 0; i < heiTDetonationBursts.Count; i++)
                if (heiTDetonationBursts[i].Root != null) Destroy(heiTDetonationBursts[i].Root);
            heiTDetonationBursts.Clear();
        }

        void StepHeiTFx(bool worldPaused)
        {
            if (heiTDetonationBursts.Count == 0) return;
            float dt = worldPaused ? 0f : frameDt * ViewClock.GlobalTimeScale;
            Camera cam = Camera.main;
            for (int i = 0; i < heiTDetonationBursts.Count; i++)
            {
                var b = heiTDetonationBursts[i];
                if (!b.Active) continue;
                b.Elapsed += dt;
                if (b.Elapsed >= b.Duration || b.Root == null)
                {
                    b.Active = false;
                    if (b.Root != null) b.Root.SetActive(false);
                    continue;
                }
                float u = Mathf.Clamp01(b.Elapsed / b.Duration);
                WriteHeiTDetonationBurst(b, u, cam);
            }
        }

        static bool IsHeiTUsingBarePalm(HeiLoadoutView hv, Unit unit)
        {
            if (unit == null || !unit.IsAlive) return false;
            if (HeiW.Of(unit) is HeiW w && w.AirTDropActive) return true;
            if (hv?.TouchRig != null && (hv.TouchRig.AirDropHandGlowRemaining > 0f || hv.TouchRig.BarePalmRecoverRemaining > 0f))
                return true;
            var t = HeiT.Of(unit);
            if (t == null) return false;
            if (t.Holding || unit.Casting == t) return true;
            if (unit.Dash != null && unit.Dash.AbilityIndex >= 0
                && unit.Dash.AbilityIndex < unit.Abilities.Count
                && unit.Abilities[unit.Dash.AbilityIndex] == t)
                return true;
            return false;
        }

        void StartHeiTCloseCastClip(Entry e, Unit unit, HeiT t)
        {
            if (e == null || e.HiddenByFog || e.MeshHidden || e.Animation == null || unit == null || t == null) return;
            if (!(e.Animation["spell_1"] is AnimationState st)) return;
            float castDur = Mathf.Max(0.04f, t.CastTime);
            float rate = (HeiTSpellHoldStart - HeiTSpellCloseCastStart) / castDur;
            e.ActionIgnoresStun = false;
            e.ActionIgnoresInterrupt = false;
            e.ActionBaseRate = rate;
            e.ActionRemaining = t.CastTime + 0.06f;
            e.PlayOutRate = -1f;
            if (!st.enabled) st.weight = 0f;
            e.Animation.CrossFade("spell_1", ViewClock.ScaledCrossFade(0.03f, unit.TimeScale));
            st.time = HeiTSpellCloseCastStart;
            st.speed = rate * unit.TimeScale;
            e.Bodygroups?.ApplyAt(st.clip, HeiTSpellCloseCastStart);
            e.Clip = "spell_1";
        }

        bool SyncHeiTContactState(Entry e, HeiLoadoutView hv, Simulation drawnWorld, Unit unit, bool hidden)
        {
            var t = HeiT.Of(unit);
            if (t == null || !unit.IsAlive) return false;

            float scaledDt = wasWorldPaused ? 0f : frameDt * Mathf.Max(0.05f, unit.TimeScale);

            if (hv.TouchRig != null && hv.TouchRig.BarePalmRecoverRemaining > 0f)
            {
                bool interrupted = unit.Casting != null || unit.Dash != null || unit.IsStunned
                    || unit.MoveTarget.HasValue || e.Clip != "spell_1";
                if (interrupted)
                {
                    hv.TouchRig.BarePalmRecoverRemaining = 0f;
                    if (unit.MoveTarget.HasValue && e.Clip == "spell_1")
                        e.ActionRemaining = 0f;
                }
                else
                {
                    hv.TouchRig.BarePalmRecoverRemaining = Mathf.Max(0f, hv.TouchRig.BarePalmRecoverRemaining - scaledDt);
                }
            }

            if (hv.TouchRig != null && hv.TouchRig.AirDropSlamPoseRemaining > 0f)
            {
                bool movedOrActed = unit.Casting != null || unit.Dash != null || unit.IsStunned
                    || (unit.MoveTarget.HasValue && unit.LockRemaining <= 0.01f);
                if (movedOrActed)
                    hv.TouchRig.AirDropSlamPoseRemaining = 0f;
                else
                    hv.TouchRig.AirDropSlamPoseRemaining = Mathf.Max(0f, hv.TouchRig.AirDropSlamPoseRemaining - scaledDt);
            }
            if (hv.TouchRig != null && hv.TouchRig.AirDropHandGlowRemaining > 0f)
                hv.TouchRig.AirDropHandGlowRemaining = Mathf.Max(0f, hv.TouchRig.AirDropHandGlowRemaining - scaledDt);

            // Charged contractor Fresnel rim on Hei's coat & shoulders during airborne W+T windup, plunge, and palm-slam impact!
            var airW = HeiW.Of(unit);
            bool airDropCharging = !hidden && airW != null && airW.AirTDropActive;
            float postGlowFrac = hv.TouchRig != null ? Mathf.Clamp01(hv.TouchRig.AirDropHandGlowRemaining / 0.42f) : 0f;
            if (!hidden && (airDropCharging || postGlowFrac > 0.02f) && e.Renderers != null && e.Renderers.Length > 0)
            {
                float chargeAlpha = airDropCharging
                    ? (airW.IsAirTDropWindup
                        ? Mathf.Lerp(0.45f, 0.96f, 1f - Mathf.Clamp01(airW.AirTDropWindupRemaining / HeiTalents.AirTDropWindupDuration))
                        : 1.00f)
                    : postGlowFrac * 0.85f;
                statusDrawList.Add(new HoverOutlineRenderFeature.StatusDrawEntry
                {
                    Renderers = e.Renderers,
                    Skip = e.Ring,
                    Fill = new Color(0.14f, 0.68f, 1.00f, chargeAlpha * 0.16f),
                    Rim = new Color(0.44f, 0.94f, 1.00f, chargeAlpha),
                    RimPower = 2.15f,
                });
            }

            if (unit.Casting == t && t.CastIsCloseRange)
            {
                float castDur = Mathf.Max(0.04f, t.CastTime);
                float castProgress = Mathf.Clamp01(1f - unit.CastRemaining / castDur);
                float baseRate = (HeiTSpellHoldStart - HeiTSpellCloseCastStart) / castDur;
                float desiredTime = Mathf.Lerp(HeiTSpellCloseCastStart, HeiTSpellHoldStart, castProgress);

                if (!hidden && e.Animation != null && e.Animation["spell_1"] is AnimationState st)
                {
                    if (e.Clip != "spell_1" || !st.enabled)
                    {
                        e.ActionBaseRate = baseRate;
                        e.ActionRemaining = Mathf.Max(0.06f, unit.CastRemaining + 0.06f);
                        e.PlayOutRate = -1f;
                        if (!st.enabled) st.weight = 0f;
                        e.Animation.CrossFade("spell_1", ViewClock.ScaledCrossFade(0.03f, unit.TimeScale));
                        st.time = desiredTime;
                        st.speed = baseRate * unit.TimeScale;
                        e.Bodygroups?.ApplyAt(st.clip, desiredTime);
                        e.Clip = "spell_1";
                    }
                    else
                    {
                        if (st.time < HeiTSpellCloseCastStart) st.time = HeiTSpellCloseCastStart;
                        if (st.time >= HeiTSpellHoldStart)
                        {
                            st.time = HeiTSpellHoldStart;
                            st.speed = 0f;
                        }
                        else
                        {
                            float drift = desiredTime - st.time;
                            float steeredRate = Mathf.Clamp(baseRate + drift * 3.5f, baseRate * 0.65f, baseRate * 1.50f);
                            st.speed = steeredRate * unit.TimeScale;
                        }
                    }
                }

                hv.BankAngle = 0f;
                hv.PitchAngle = 0f;
                return true;
            }

            if (t.Holding)
            {
                // Smoothly drive Hei's authored windup & strike (spell_1 f=6 -> f=18.5) across the hold
                // so f=20 impact lands right on detonation and f=22..45 plays its own seamless recovery to stand.
                float holdDur = Mathf.Max(0.10f, t.HoldTotalDuration);
                float baseRate = (HeiTSpellHoldEnd - HeiTSpellHoldStart) / holdDur;
                float desiredTime = Mathf.Lerp(HeiTSpellHoldStart, HeiTSpellHoldEnd, t.HoldProgress);

                if (!hidden && e.Animation != null && e.Animation["spell_1"] is AnimationState st)
                {
                    if (e.Clip != "spell_1" || !st.enabled)
                    {
                        e.ActionRemaining = 0f;
                        e.PlayOutRate = -1f;
                        if (!st.enabled) st.weight = 0f;
                        e.Animation.CrossFade("spell_1", ViewClock.ScaledCrossFade(0.04f, unit.TimeScale));
                        st.time = desiredTime;
                        st.speed = baseRate * unit.TimeScale;
                        e.Bodygroups?.ApplyAt(st.clip, desiredTime);
                        e.Clip = "spell_1";
                    }
                    else
                    {
                        if (st.time < HeiTSpellHoldStart) st.time = HeiTSpellHoldStart;
                        if (st.time >= HeiTSpellHoldEnd)
                        {
                            st.time = HeiTSpellHoldEnd;
                            st.speed = 0f;
                        }
                        else
                        {
                            float drift = desiredTime - st.time;
                            float steeredRate = Mathf.Clamp(baseRate + drift * 3.5f, baseRate * 0.65f, baseRate * 1.50f);
                            st.speed = steeredRate * unit.TimeScale;
                        }
                    }
                }

                // Enqueue victim Fresnel overcharge rim and FoW-masked asphalt glow before CommitStatusFxFrame.
                if (!hidden && EnsureHeiComboElectricAssets())
                {
                    float progress = t.HoldProgress;
                    bool conductive = t.Conductive;
                    Entry victimEntry = FindUnitEntryById(t.TargetId);
                    float phaseClock = hv.TouchRig != null ? hv.TouchRig.Phase : 0f;
                    if (victimEntry != null && victimEntry.Renderers != null && victimEntry.Renderers.Length > 0
                        && !victimEntry.HiddenByFog && !victimEntry.MeshHidden)
                    {
                        float strobe = 0.84f + 0.16f * Mathf.Sin(phaseClock * (conductive ? 38f : 26f));
                        float rimAlpha = Mathf.Lerp(conductive ? 0.58f : 0.42f, 0.98f, progress) * strobe;
                        float fillAlpha = Mathf.Lerp(0.05f, conductive ? 0.22f : 0.15f, progress * progress) * strobe;
                        Color rimCol = conductive
                            ? Color.Lerp(new Color(0.32f, 0.94f, 1.00f, 1f), new Color(0.86f, 0.98f, 1.00f, 1f), progress)
                            : Color.Lerp(new Color(0.20f, 0.84f, 1.00f, 1f), new Color(0.68f, 0.95f, 1.00f, 1f), progress);
                        rimCol.a = rimAlpha;
                        statusDrawList.Add(new HoverOutlineRenderFeature.StatusDrawEntry
                        {
                            Renderers = victimEntry.Renderers,
                            Skip = victimEntry.Ring,
                            Fill = new Color(0.10f, 0.56f, 1.00f, fillAlpha),
                            Rim = rimCol,
                            RimPower = Mathf.Lerp(3.2f, 2.2f, progress),
                        });
                    }

                    if (heiComboGroundGlowTex != null && e?.Transform != null)
                    {
                        Vector3 victimGround = victimEntry?.Transform != null
                            ? victimEntry.Transform.position
                            : ResolveHeiTTargetGround(drawnWorld, t.TargetId, e.Transform.position + e.Transform.forward * 1.30f);
                        Vector3 glowCenter = Vector3.Lerp(e.Transform.position, victimGround, 0.65f);
                        float pulse = 0.86f + 0.14f * Mathf.Sin(phaseClock * 30f);
                        groundDecalDrawList.Add(new HoverOutlineRenderFeature.GroundDecalEntry
                        {
                            Center = glowCenter,
                            Diameter = Mathf.Lerp(conductive ? 2.30f : 1.90f, conductive ? 3.55f : 2.95f, progress),
                            Height = 2.40f,
                            YawDeg = 0f,
                            Texture = heiComboGroundGlowTex,
                            Tint = new Color(conductive ? 0.34f : 0.18f, 0.88f, 1.00f,
                                Mathf.Lerp(0.32f, conductive ? 0.72f : 0.58f, progress) * pulse),
                            Additive = true,
                        });
                    }
                }

                hv.BankAngle = 0f;
                hv.PitchAngle = 0f;
                return true;
            }

            bool lunging = unit.Dash != null && unit.Dash.AbilityIndex >= 0
                && unit.Dash.AbilityIndex < unit.Abilities.Count
                && unit.Abilities[unit.Dash.AbilityIndex] == t;
            if (lunging)
            {
                float targetPitch = t.LaunchHeight > 12f
                    ? Mathf.Clamp(t.LaunchHeight * 0.08f, 14f, 32f)
                    : 10f;
                hv.PitchAngle = Mathf.Lerp(hv.PitchAngle, targetPitch, 1f - Mathf.Exp(-18f * scaledDt));
            }
            return false;
        }

        Vector3 ResolveHeiTTargetGround(Simulation drawnWorld, int targetId, Vector3 fallback, out float impactY)
        {
            impactY = HeiTDefaultImpactY;
            if (targetId >= 0)
            {
                var cand = FindUnitEntryById(targetId);
                if (cand?.Transform != null)
                {
                    if (cand.HeadHeight > 0.5f)
                        impactY = Mathf.Clamp((cand.HeadHeight - 0.35f) * 0.54f, 0.96f, 1.28f);
                    return cand.Transform.position;
                }
                var u = drawnWorld?.GetUnit(targetId);
                if (u != null)
                    return WorldScale.ToWorld(u.Position);
            }
            return fallback;
        }

        Vector3 ResolveHeiTTargetGround(Simulation drawnWorld, int targetId, Vector3 fallback) =>
            ResolveHeiTTargetGround(drawnWorld, targetId, fallback, out _);

        void UpdateHeiTContactFx(HeiLoadoutView hv, Entry e, Unit unit, bool hidden)
        {
            var t = HeiT.Of(unit);
            var w = HeiW.Of(unit);
            bool holding = !hidden && unit != null && unit.IsAlive && t != null && t.Holding;
            bool lunging = !hidden && unit != null && unit.IsAlive && t != null
                && (unit.Casting == t || (unit.Dash != null && unit.Dash.AbilityIndex >= 0
                    && unit.Dash.AbilityIndex < unit.Abilities.Count && unit.Abilities[unit.Dash.AbilityIndex] == t));
            bool airDropActive = !hidden && unit != null && unit.IsAlive && w != null && w.AirTDropActive;
            float airDropPostGlow = !hidden && unit != null && unit.IsAlive && hv?.TouchRig != null
                ? Mathf.Clamp01(hv.TouchRig.AirDropHandGlowRemaining / 0.42f)
                : 0f;
            bool airDropPalm = !holding && !lunging && (airDropActive || airDropPostGlow > 0.02f);

            if (!holding && !lunging && !airDropPalm)
            {
                var curRig = hv?.TouchRig;
                if (curRig != null)
                {
                    StopHeiTContactLoopFx(curRig);
                    DisableHeiTContactSlots(curRig);
                }
                return;
            }

            var rig = EnsureHeiTContactRig(this, hv);
            if (rig == null || e?.Transform == null) return;
            if (!wasWorldPaused)
                rig.Phase += frameDt * Mathf.Max(0.05f, unit.TimeScale);

            Vector3 handPos = hv.HandBone != null ? hv.HandBone.position : HitPos(e, 1.25f);
            Vector3 armOrigin = hv.PoseRig?.RUpperArm != null
                ? hv.PoseRig.RUpperArm.position
                : (hv.PoseRig?.RForearm != null ? hv.PoseRig.RForearm.position : Vector3.Lerp(e.Transform.position + Vector3.up * 1.35f, handPos, 0.35f));
            Vector3 fwd = e.Transform.forward;
            float progress = holding ? t.HoldProgress : 0.22f;
            bool conductive = holding && t.Conductive;

            if (airDropPalm)
            {
                float power;
                bool plunging = airDropActive && w.IsAirTDropPlunging;
                if (airDropActive && w.IsAirTDropWindup)
                {
                    float u = 1f - Mathf.Clamp01(w.AirTDropWindupRemaining / Mathf.Max(0.02f, HeiTalents.AirTDropWindupDuration));
                    power = Mathf.Lerp(0.55f, 1.15f, u);
                }
                else if (plunging)
                {
                    power = 1.30f;
                }
                else
                {
                    power = airDropPostGlow * 1.15f;
                }

                float orbScale = Mathf.Lerp(0.14f, 0.38f, Mathf.Clamp01(power / 1.30f));
                if (rig.PalmCoreFx == null || !rig.PalmCoreFx.IsAlive)
                {
                    var fx = VfxPlayer.Play(AbilityVisual.HeiTPalmOrbFx, handPos, e.Transform.rotation);
                    if (fx != null)
                    {
                        fx.SetSequence(0);
                        fx.SetUniformScale(orbScale);
                        fx.BindClock(unit.Id, 2.05f);
                    }
                    rig.PalmCoreFx = fx;
                }
                else
                {
                    rig.PalmCoreFx.SetControlPoint(0, handPos, e.Transform.rotation);
                    rig.PalmCoreFx.SetUniformScale(orbScale);
                }

                if (rig.Root == null) return;
                if (!rig.Root.activeSelf) rig.Root.SetActive(true);

                Camera camAir = Camera.main;
                Vector3 camPosAir = camAir != null ? camAir.transform.position : handPos + new Vector3(0f, 12f, -10f);
                Quaternion camRotAir = camAir != null ? camAir.transform.rotation : Quaternion.Euler(50f, 0f, 0f);
                int airStep = Mathf.FloorToInt(rig.Phase * 30f);
                float airFlicker = 0.84f + 0.16f * Mathf.Abs(Mathf.Sin(rig.Phase * 48f));
                float spinAir = (airStep * 83) % 360;

                // Blazing bare-palm starburst & corona + forearm surge arc!
                PlaceElectricCard(rig.PalmSpark, handPos, 0.92f * power, camPosAir, camRotAir, spinAir, pullTowardCam: 0.24f);
                ApplyElectricBlock(rig.PalmSpark, 2f, 2f, airStep & 3, (airStep & 1) != 0, 2.35f * power * airFlicker, HeiTConductiveOuter, HeiTConductiveCore);

                PlaceElectricCard(rig.PalmCoronaA, handPos, 1.24f * power, camPosAir, camRotAir, -spinAir * 0.7f, pullTowardCam: 0.20f);
                ApplyElectricBlock(rig.PalmCoronaA, 4f, 4f, (airStep * 3) & 15, (airStep & 2) != 0, 1.75f * power, HeiTConductiveOuter, HeiTConductiveCore);

                PlaceElectricRibbon(rig.ArcA, armOrigin, handPos, 0.42f * power, camPosAir, pullTowardCam: 0.20f, lengthPad: 1.22f);
                ApplyElectricBlock(rig.ArcA, 2f, 4f, (airStep * 5) & 7, (airStep & 1) != 0, 2.05f * power, HeiTConductiveOuter, HeiTConductiveCore);

                if (plunging)
                {
                    // Vertical skyward lightning wake streaming up behind Hei's plummeting charged fist!
                    Vector3 skyWake = handPos + Vector3.up * 4.4f + new Vector3(Mathf.Sin(airStep * 2.7f) * 0.35f, 0f, Mathf.Cos(airStep * 3.1f) * 0.35f);
                    PlaceElectricRibbon(rig.GroundArc, handPos, skyWake, 0.62f, camPosAir, pullTowardCam: 0.22f, lengthPad: 1.10f);
                    ApplyElectricBlock(rig.GroundArc, 2f, 4f, (airStep * 3 + 2) & 7, (airStep & 1) == 0, 2.20f * airFlicker, HeiTConductiveOuter, HeiTConductiveCore);
                    if (rig.ArcB?.Renderer != null) rig.ArcB.Renderer.enabled = false;
                }
                else if (!airDropActive && airDropPostGlow > 0.05f)
                {
                    // Residual ground discharge arcs crackling outward from Hei's planted palm!
                    float ang = (airStep * 57) * Mathf.Deg2Rad;
                    Vector3 dirA = new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang));
                    Vector3 dirB = new Vector3(-dirA.z, 0f, dirA.x);
                    Vector3 groundPalm = new Vector3(handPos.x, e.Transform.position.y + 0.14f, handPos.z);
                    PlaceElectricRibbon(rig.GroundArc, groundPalm, groundPalm + dirA * (2.6f * (1.2f - airDropPostGlow * 0.4f)), 0.38f * airDropPostGlow, camPosAir, pullTowardCam: 0.18f, lengthPad: 1.15f);
                    ApplyElectricBlock(rig.GroundArc, 2f, 4f, (airStep * 3 + 1) & 7, (airStep & 1) != 0, 1.95f * airDropPostGlow, HeiTConductiveOuter, HeiTConductiveCore);
                    PlaceElectricRibbon(rig.ArcB, groundPalm, groundPalm - dirB * (2.2f * (1.2f - airDropPostGlow * 0.4f)), 0.34f * airDropPostGlow, camPosAir, pullTowardCam: 0.18f, lengthPad: 1.15f);
                    ApplyElectricBlock(rig.ArcB, 2f, 4f, (airStep * 5 + 4) & 7, (airStep & 1) == 0, 1.75f * airDropPostGlow, HeiElecBoltOuter, HeiTConductiveCore);
                }
                else
                {
                    if (rig.ArcB?.Renderer != null) rig.ArcB.Renderer.enabled = false;
                    if (rig.GroundArc?.Renderer != null) rig.GroundArc.Renderer.enabled = false;
                }
                if (rig.PalmCoronaB?.Renderer != null) rig.PalmCoronaB.Renderer.enabled = false;
                return;
            }

            // Anchor the palm core orb directly on Hei's cocked right bare hand throughout spell_1 windup.
            float coreScale = holding
                ? Mathf.Lerp(conductive ? 0.18f : 0.14f, conductive ? 0.34f : 0.27f, progress)
                : 0.13f;
            if (rig.PalmCoreFx == null || !rig.PalmCoreFx.IsAlive)
            {
                var fx = VfxPlayer.Play(AbilityVisual.HeiTPalmOrbFx, handPos, e.Transform.rotation);
                if (fx != null)
                {
                    fx.SetSequence(0);
                    fx.SetUniformScale(coreScale);
                    fx.BindClock(unit.Id, holding ? (conductive ? 1.95f : 1.50f) : 1.30f);
                }
                rig.PalmCoreFx = fx;
            }
            else
            {
                rig.PalmCoreFx.SetControlPoint(0, handPos, e.Transform.rotation);
                rig.PalmCoreFx.SetUniformScale(coreScale);
            }

            if (rig.Root == null) return;
            if (!rig.Root.activeSelf) rig.Root.SetActive(true);

            Camera cam = Camera.main;
            Vector3 camPos = cam != null ? cam.transform.position : handPos + new Vector3(0f, 12f, -10f);
            Quaternion camRot = cam != null ? cam.transform.rotation : Quaternion.Euler(50f, 0f, 0f);
            Color outer = conductive ? HeiTConductiveOuter : HeiElecBoltOuter;
            Color core = conductive ? HeiTConductiveCore : HeiElecBoltCore;
            int step = Mathf.FloorToInt(rig.Phase * (conductive ? 26f : 19f));

            if (!holding)
            {
                // Sleek bare-palm charge spark & forearm arc during crouch + lunge.
                float spinA = (step * 73) % 360;
                PlaceElectricCard(rig.PalmSpark, handPos, 0.44f, camPos, camRot, spinA, pullTowardCam: 0.16f);
                ApplyElectricBlock(rig.PalmSpark, 2f, 2f, step & 3, (step & 1) != 0, 1.55f, outer, core);

                PlaceElectricCard(rig.PalmCoronaA, handPos, 0.62f, camPos, camRot, -spinA * 0.65f, pullTowardCam: 0.14f);
                ApplyElectricBlock(rig.PalmCoronaA, 4f, 4f, (step * 3) & 15, (step & 2) != 0, 1.18f, HeiElecCoronaOuter, HeiElecCoronaCore);

                PlaceElectricRibbon(rig.ArcA, armOrigin, handPos, 0.26f, camPos, pullTowardCam: 0.15f, lengthPad: 1.18f);
                ApplyElectricBlock(rig.ArcA, 2f, 4f, (step * 5) & 7, (step & 1) != 0, 1.35f, outer, core);

                if (rig.PalmCoronaB?.Renderer != null) rig.PalmCoronaB.Renderer.enabled = false;
                if (rig.ArcB?.Renderer != null) rig.ArcB.Renderer.enabled = false;
                if (rig.GroundArc?.Renderer != null) rig.GroundArc.Renderer.enabled = false;
                return;
            }

            // Two-node spell_1 windup staging (zero arcs clipping through Hei's head/back!):
            // Node A: escalating charge concentrated along Hei's cocked right arm & bare palm as it coils for f=20.
            // Node B: pinned victim ahead crackling with torso shock arcs & grounding bolt at f=20 impact height.
            Vector3 victimGround = ResolveHeiTTargetGround(boundClient?.World, t.TargetId, e.Transform.position + fwd * 1.30f, out float impactY);
            Vector3 victimTorso = victimGround + Vector3.up * impactY;

            float ramp = 0.65f + 0.85f * progress + (conductive ? 0.32f : 0f);
            float flicker = 0.82f + 0.18f * Mathf.Abs(Mathf.Sin(rig.Phase * (conductive ? 46f : 34f)));
            Vector3 right = Vector3.Cross(Vector3.up, fwd);
            if (right.sqrMagnitude < 1e-4f) right = Vector3.right;
            else right.Normalize();

            // Node A1: high-voltage starburst & halo tightly concentrated on Hei's winding bare right palm.
            float palmSparkSize = Mathf.Lerp(0.52f, conductive ? 1.24f : 1.04f, progress);
            PlaceElectricCard(rig.PalmSpark, handPos, palmSparkSize, camPos, camRot, (step * 89) % 360, pullTowardCam: 0.22f);
            ApplyElectricBlock(rig.PalmSpark, 2f, 2f, step & 3, (step & 1) != 0, 1.85f * ramp * flicker, outer, core);

            float palmCorSize = Mathf.Lerp(0.74f, conductive ? 1.38f : 1.18f, progress);
            PlaceElectricCard(rig.PalmCoronaA, handPos, palmCorSize, camPos, camRot, (step * 53) % 360, pullTowardCam: 0.18f);
            ApplyElectricBlock(rig.PalmCoronaA, 4f, 4f, (step * 3) & 15, (step & 1) != 0, 1.40f * ramp, outer, core);

            // Node A2: lightning surging strictly down Hei's right upper arm/forearm into his bare palm.
            PlaceElectricRibbon(rig.ArcA, armOrigin, handPos, Mathf.Lerp(0.28f, 0.48f, progress), camPos, pullTowardCam: 0.19f, lengthPad: 1.20f);
            ApplyElectricBlock(rig.ArcA, 2f, 4f, (step * 3) & 7, (step & 1) != 0, 1.70f * ramp, outer, core);

            // Node B1: crackling static corona & cross-torso lightning binding the stunned victim at f=20 impact height.
            float vicCorSize = Mathf.Lerp(0.84f, conductive ? 1.54f : 1.32f, progress);
            PlaceElectricCard(rig.PalmCoronaB, victimTorso, vicCorSize, camPos, camRot, -((step * 71 + 40) % 360), pullTowardCam: 0.18f);
            ApplyElectricBlock(rig.PalmCoronaB, 4f, 4f, (step * 5 + 7) & 15, (step & 1) == 0, 1.28f * ramp * flicker, HeiElecCoronaOuter, core);

            float jA = Mathf.Sin(step * 4.3f);
            float jB = Mathf.Cos(step * 6.1f);
            float sideSign = jA >= 0f ? 1f : -1f;
            Vector3 torsoFrom = victimTorso - right * (0.44f * sideSign) + Vector3.up * (0.34f * jB) - fwd * 0.12f;
            Vector3 torsoTo = victimTorso + right * (0.44f * sideSign) - Vector3.up * (0.28f * jB) - fwd * 0.12f;
            PlaceElectricRibbon(rig.ArcB, torsoFrom, torsoTo, Mathf.Lerp(0.36f, 0.56f, progress), camPos, pullTowardCam: 0.21f, lengthPad: 1.24f);
            ApplyElectricBlock(rig.ArcB, 2f, 4f, (step * 5 + 3) & 7, (step & 1) == 0, 1.60f * ramp * flicker, outer, core);

            // Node B2: grounding lightning bolt slamming from victim torso into the asphalt (always live when conductive).
            float groundGate = conductive ? 1f : Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((progress - 0.18f) / 0.34f));
            if (groundGate > 0.04f)
            {
                float gSign = ((step >> 1) & 1) == 0 ? 1f : -1f;
                Vector3 groundStart = victimTorso + right * (gSign * 0.24f) - Vector3.up * 0.10f;
                Vector3 footStrike = victimGround + right * (gSign * 0.58f) + fwd * (0.22f * Mathf.Sin(step * 1.97f)) + Vector3.up * 0.06f;
                PlaceElectricRibbon(rig.GroundArc, groundStart, footStrike, Mathf.Lerp(0.32f, 0.52f, progress), camPos, pullTowardCam: 0.20f, lengthPad: 1.18f);
                ApplyElectricBlock(rig.GroundArc, 2f, 4f, (step * 7 + 1) & 7, (step & 2) != 0, 1.55f * ramp * groundGate, outer, core);
            }
            else if (rig.GroundArc?.Renderer != null)
            {
                rig.GroundArc.Renderer.enabled = false;
            }
        }

        void HandleHeiTCue(HeiLoadoutView hv, Entry e, Unit unit, HeiT t, in SimEvent ev, bool own, bool hidden)
        {
            bool spotVisible = own || !hidden || IsPointVisible(ev.Position);

            if (ev.SecondaryId == HeiT.CueLunge)
            {
                hv.DashAfterimageRemaining = 0.20f;
                hv.NextDashAfterimageIn = 0.02f;
                if (!hidden && e.Transform != null)
                {
                    Vector3 startGround = e.Transform.position;
                    Vector3 startW = startGround + Vector3.up * 1.05f;
                    Vector3 fwd = e.Transform.forward;
                    SpawnHeiQElectricSnap(startW, scale: 0.72f, duration: 0.16f);
                    if (t.LaunchHeight <= 15f)
                        SpawnHeiDustPuff(startGround, fwd, isTakeoff: true);
                    if (EnsureHeiShadowAssets())
                    {
                        Vector3 side = Vector3.Cross(Vector3.up, fwd).normalized;
                        for (int i = 0; i < 4; i++)
                        {
                            Vector3 dir = (-fwd * Random.Range(0.9f, 1.4f) + side * Random.Range(-0.45f, 0.45f) + Vector3.up * Random.Range(0.05f, 0.35f)).normalized;
                            SpawnHeiShadowShard(startW, dir * Random.Range(4.8f, 7.6f),
                                length: Random.Range(0.45f, 0.78f), width: Random.Range(0.08f, 0.14f),
                                duration: Random.Range(0.14f, 0.20f), intensity: 0.90f);
                        }
                    }
                    PlayHeiCueSfx(e, hv, unit, hidden: false, startW, HeiSfxChannel.CableMotion, "Vespa/vespa_w_dash", 0.58f);
                }
                return;
            }

            if (ev.SecondaryId == HeiT.CueGrabStart || ev.SecondaryId == HeiT.CueGrabStartConductive)
            {
                bool conductive = ev.SecondaryId == HeiT.CueGrabStartConductive;
                hv.DashAfterimageRemaining = 0f;
                if (spotVisible)
                {
                    Vector3 targetGround = ResolveHeiTTargetGround(boundClient?.World, t.TargetId, WorldScale.ToWorld(ev.Position), out float impactY);
                    Vector3 chest = targetGround + Vector3.up * impactY;
                    if (EnsureHeiShadowAssets())
                        SpawnHeiShadowGroundBurst(targetGround + Vector3.up * 0.04f, radius: conductive ? 1.85f : 1.42f, duration: 0.26f, intensity: conductive ? 0.90f : 0.70f);

                    SpawnHeiQElectricSnap(chest, scale: conductive ? 1.16f : 0.92f, duration: 0.22f);
                    var blueBurst = SpawnTimed(AbilityVisual.HeiTBlueBurstFx, unit, -1, null, 0.28f,
                        chest, Quaternion.Euler(0f, Random.Range(0f, 360f), 0f), destroyImmediate: true);
                    if (blueBurst != null)
                    {
                        blueBurst.SetUniformScale(conductive ? 0.36f : 0.26f);
                        blueBurst.BindClock(unit.Id, 1.85f);
                    }
                    PlayHeiCueSfx(e, hv, unit, hidden, chest, HeiSfxChannel.BladePlant, "Billy/Knives/knife_backstab_metal", 0.54f, allowPositionalWhenHidden: spotVisible);
                    PlayHeiCueSfx(e, hv, unit, hidden, chest, HeiSfxChannel.ElectricShock, "Zenitsu/zenitsu_d_mark2", 0.62f, allowPositionalWhenHidden: spotVisible);
                }
                if (own && !hidden) FollowCamera.Shake(conductive ? 2.1f : 1.5f, 0.08f);
                return;
            }

            if (ev.SecondaryId == HeiT.CueHoldPulse)
            {
                if (spotVisible)
                {
                    Vector3 targetGround = ResolveHeiTTargetGround(boundClient?.World, t.TargetId, WorldScale.ToWorld(ev.Position), out float impactY);
                    Vector3 chest = targetGround + Vector3.up * impactY;
                    SpawnHeiQElectricSnap(chest, scale: t.Conductive ? 1.02f : 0.88f, duration: 0.18f);
                    var jolt = SpawnTimed(AbilityVisual.HeiQShockJoltFx, unit, -1, null, 0.24f,
                        chest, Quaternion.Euler(0f, Random.Range(0f, 360f), 0f), destroyImmediate: true);
                    if (jolt != null)
                    {
                        jolt.SetUniformScale(0.92f);
                        jolt.SetHueShift(0.38f);
                        jolt.BindClock(unit.Id, 1.55f);
                    }
                    PlayHeiCueSfxVariant(e, hv, unit, hidden, chest, HeiSfxChannel.ElectricShock, PickHeiElectricClip, 0.44f, cooldownSec: 0.11f, allowPositionalWhenHidden: spotVisible);
                }
                return;
            }

            if (ev.SecondaryId == HeiT.CueBarrierBreak)
            {
                if (spotVisible)
                {
                    Vector3 targetGround = WorldScale.ToWorld(ev.Position);
                    Vector3 chest = targetGround + Vector3.up * HeiTDefaultImpactY;
                    var shatter = SpawnTimed(AbilityVisual.HeiTBarrierShatterFx, unit, -1, null, 0.52f,
                        chest, Quaternion.Euler(0f, Random.Range(0f, 360f), 0f), destroyImmediate: true);
                    if (shatter != null)
                    {
                        shatter.SetUniformScale(0.62f);
                        shatter.BindClock(unit.Id, 1.55f);
                    }
                    SpawnHeiQElectricSnap(chest, scale: 1.26f, duration: 0.24f, steelRicochet: true);
                    PlayHeiCueSfx(e, hv, unit, hidden, chest, HeiSfxChannel.WebCue, "MetalBat/Sfx/mb_sfx_prop_shatter", 0.66f, allowPositionalWhenHidden: spotVisible);
                }
                return;
            }

            if (ev.SecondaryId == HeiT.CueWebRip)
            {
                bool posVisible = IsPointVisible(ev.Position);
                Vector3 ripGround = ResolveHeiTTargetGround(boundClient?.World, t.TargetId, WorldScale.ToWorld(ev.Position), out float impactY);
                Vector3 ripChest = ripGround + Vector3.up * impactY;
                if (posVisible)
                {
                    Quaternion randYaw = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
                    var jolt = SpawnTimed(AbilityVisual.HeiQShockJoltFx, unit, -1, null, 0.30f, ripChest, randYaw, destroyImmediate: true);
                    if (jolt != null) { jolt.SetUniformScale(1.12f); jolt.SetHueShift(0.38f); jolt.BindClock(unit.Id, 1.40f); }
                    var ring = SpawnTimed(AbilityVisual.HeiQDischargeRingFx, unit, -1, null, 0.26f, ripGround + Vector3.up * 0.08f, randYaw, destroyImmediate: true);
                    if (ring != null) { ring.SetUniformScale(0.38f); ring.BindClock(unit.Id, 1.85f); ring.Mdx?.Step(0.06f); }
                    SpawnHeiQElectricSnap(ripChest, scale: 1.25f, duration: 0.28f, steelRicochet: true);
                }
                PlayHeiCueSfx(e, hv, unit, hidden, ripChest, HeiSfxChannel.WebCue, "Vespa/vespa_r_rip", 0.62f, allowPositionalWhenHidden: posVisible);
                return;
            }

            if (ev.SecondaryId == HeiT.CueDetonate
                || ev.SecondaryId == HeiT.CueDetonateConductive
                || ev.SecondaryId == HeiT.CueDetonateExecute)
            {
                bool execute = ev.SecondaryId == HeiT.CueDetonateExecute;
                bool conductive = ev.SecondaryId == HeiT.CueDetonateConductive;
                float power = execute ? 1.34f : (conductive ? 1.18f : 1.00f);

                Vector3 targetGround = WorldScale.ToWorld(ev.Position);
                if (spotVisible)
                {
                    Vector3 blastDir = e?.Transform != null
                        ? e.Transform.forward
                        : new Vector3(unit.Facing.X, 0f, unit.Facing.Y);
                    if (blastDir.sqrMagnitude < 1e-4f) blastDir = Vector3.forward;
                    else blastDir.Normalize();

                    Vector3 casterGround = e?.Transform != null ? e.Transform.position : targetGround - blastDir * 1.30f;
                    SpawnHeiTDetonationFx(unit, casterGround, targetGround, blastDir, power, execute || conductive);
                    PlayHeiCueSfx(e, hv, unit, hidden, targetGround, HeiSfxChannel.HeavyImpact, "MetalBat/Sfx/mb_sfx_slam_r", execute ? 0.78f : 0.68f, allowPositionalWhenHidden: spotVisible);
                    PlayHeiCueSfx(e, hv, unit, hidden, targetGround, HeiSfxChannel.ElectricShock, "Zenitsu/zenitsu_F_vfx", execute ? 0.74f : 0.62f, allowPositionalWhenHidden: spotVisible);
                }

                // Seamless single-clip strike impact + recovery: continue spell_1 straight through f=18.5 -> f=20 impact -> f=45 stand.
                if (!hidden && e.Animation != null && e.Animation["spell_1"] is AnimationState recSt)
                {
                    if (e.Clip != "spell_1" || !recSt.enabled)
                    {
                        if (!recSt.enabled) recSt.weight = 0f;
                        e.Animation.CrossFade("spell_1", ViewClock.ScaledCrossFade(0.03f, unit.TimeScale));
                        recSt.time = HeiTSpellHoldEnd;
                        e.Clip = "spell_1";
                    }
                    else if (recSt.time < HeiTSpellHoldEnd)
                    {
                        recSt.time = HeiTSpellHoldEnd;
                    }
                    const float strikeFollowRate = 2.15f;
                    recSt.speed = strikeFollowRate * unit.TimeScale;
                    e.ActionBaseRate = strikeFollowRate;
                    e.PlayOutRate = strikeFollowRate;
                    e.ActionRemaining = 0.40f;
                    var rig = EnsureHeiTContactRig(this, hv);
                    if (rig != null) rig.BarePalmRecoverRemaining = 0.36f;
                }

                if (own && !hidden)
                    FollowCamera.Shake(execute ? 4.2f : (conductive ? 3.4f : 2.8f), execute ? 0.16f : 0.12f);
            }
        }

        void SpawnHeiTDetonationBurst(Vector3 targetGround, Vector3 chest, Vector3 blastDir, float power, bool amplified)
        {
            if (!EnsureHeiComboElectricAssets()) return;

            HeiTDetonationBurst burst = null;
            for (int i = 0; i < heiTDetonationBursts.Count; i++)
            {
                if (!heiTDetonationBursts[i].Active && heiTDetonationBursts[i].Root != null)
                {
                    burst = heiTDetonationBursts[i];
                    break;
                }
            }
            if (burst == null)
            {
                var root = new GameObject($"HeiTDetonationBurst_{heiTDetonationBursts.Count}");
                root.transform.SetParent(transform, false);
                burst = new HeiTDetonationBurst
                {
                    Root = root,
                    MainBeam = CreateElectricQuadSlot(root.transform, "MainBeam", heiElectricBoltMat),
                    ForkLeft = CreateElectricQuadSlot(root.transform, "ForkLeft", heiElectricBoltMat),
                    ForkRight = CreateElectricQuadSlot(root.transform, "ForkRight", heiElectricBoltMat),
                    SkyColumn = CreateElectricQuadSlot(root.transform, "SkyColumn", heiElectricBoltMat),
                    CoreStar = CreateElectricQuadSlot(root.transform, "CoreStar", heiElectricSparkMat),
                    CoronaFront = CreateElectricQuadSlot(root.transform, "CoronaFront", heiElectricCoronaMat),
                    CoronaExit = CreateElectricQuadSlot(root.transform, "CoronaExit", heiElectricCoronaMat),
                };
                heiTDetonationBursts.Add(burst);
            }

            burst.Ground = targetGround;
            burst.Chest = chest;
            burst.BlastDir = blastDir;
            burst.Power = power;
            burst.Elapsed = 0f;
            burst.Duration = amplified ? HeiTDetonationBurstDuration * 1.18f : HeiTDetonationBurstDuration;
            burst.Seed = ++heiTDetonationSeed * 43 + 11;
            burst.Amplified = amplified;
            burst.Active = true;
            if (!burst.Root.activeSelf) burst.Root.SetActive(true);
            WriteHeiTDetonationBurst(burst, 0f, Camera.main);
        }

        void WriteHeiTDetonationBurst(HeiTDetonationBurst b, float u, Camera cam)
        {
            Vector3 camPos = cam != null ? cam.transform.position : b.Chest + new Vector3(0f, 12f, -10f);
            Quaternion camRot = cam != null ? cam.transform.rotation : Quaternion.Euler(50f, 0f, 0f);
            Vector3 fwd = b.BlastDir;
            Vector3 side = Vector3.Cross(Vector3.up, fwd);
            if (side.sqrMagnitude < 1e-4f) side = Vector3.right;
            else side.Normalize();

            float attack = Mathf.Clamp01(u / 0.08f);
            float fade = Mathf.Pow(1f - u, 1.30f);
            float env = (0.35f + 0.65f * attack) * fade;
            int step = Mathf.FloorToInt(u * 12f);
            float flicker = 0.84f + 0.16f * Mathf.Abs(Mathf.Sin((step + b.Seed) * 19.3f));
            float reach = Mathf.Lerp(0.55f, 1.08f, Mathf.Sqrt(u));
            Color outer = b.Amplified ? HeiTConductiveOuter : HeiElecBoltOuter;
            Color core = b.Amplified ? HeiTConductiveCore : HeiElecBoltCore;

            // 1) Central directional high-voltage beam blasting straight from the f=20 palm impact through the victim's back.
            Vector3 beamStart = b.Chest - fwd * 0.06f;
            Vector3 beamEnd = b.Chest + fwd * (3.25f * b.Power * reach);
            PlaceElectricRibbon(b.MainBeam, beamStart, beamEnd, Mathf.Lerp(1.24f, 0.50f, u) * b.Power, camPos, pullTowardCam: 0.22f, lengthPad: 1.14f);
            ApplyElectricBlock(b.MainBeam, 2f, 4f, (b.Seed + step * 3) & 7, (step & 1) != 0, 2.85f * env * flicker, outer, core);

            // 2) Two splayed exit lightning forks fanning out behind the victim.
            Vector3 leftDir = (fwd * 0.88f + side * 0.44f + Vector3.up * 0.18f).normalized;
            Vector3 rightDir = (fwd * 0.88f - side * 0.44f - Vector3.up * 0.10f).normalized;
            PlaceElectricRibbon(b.ForkLeft, b.Chest + fwd * 0.14f, b.Chest + leftDir * (2.40f * b.Power * reach),
                Mathf.Lerp(0.86f, 0.34f, u) * b.Power, camPos, pullTowardCam: 0.20f, lengthPad: 1.18f);
            ApplyElectricBlock(b.ForkLeft, 2f, 4f, (b.Seed * 3 + step * 5 + 2) & 7, (step & 1) == 0, 2.20f * env * flicker, outer, core);

            PlaceElectricRibbon(b.ForkRight, b.Chest + fwd * 0.14f, b.Chest + rightDir * (2.30f * b.Power * reach),
                Mathf.Lerp(0.82f, 0.32f, u) * b.Power, camPos, pullTowardCam: 0.20f, lengthPad: 1.18f);
            ApplyElectricBlock(b.ForkRight, 2f, 4f, (b.Seed * 5 + step * 3 + 5) & 7, (step & 2) != 0, 2.05f * env * flicker, outer, core);

            // 3) Razor-sharp skyward thunderbolt on Conductive LVL 3 / Lethal Execute discharges.
            if (b.Amplified && u < 0.82f)
            {
                float skyFade = Mathf.Pow(1f - Mathf.Clamp01(u / 0.82f), 1.35f);
                Vector3 skyBase = b.Chest + fwd * 0.12f - Vector3.up * 0.18f;
                Vector3 skyTop = b.Ground + fwd * 0.38f + Vector3.up * (5.20f * b.Power) + side * (Mathf.Sin(step * 2.1f) * 0.32f);
                PlaceElectricRibbon(b.SkyColumn, skyBase, skyTop,
                    Mathf.Lerp(0.66f, 0.24f, u) * b.Power, camPos, pullTowardCam: 0.22f, lengthPad: 1.08f);
                ApplyElectricBlock(b.SkyColumn, 2f, 4f, (b.Seed * 7 + step * 3 + 1) & 7, (step & 1) != 0, 2.55f * skyFade * flicker, outer, core);
            }
            else if (b.SkyColumn?.Renderer != null)
            {
                b.SkyColumn.Renderer.enabled = false;
            }

            // 4) Blinding white-cyan palm flash starburst at impact point.
            float starFade = Mathf.Clamp01(1f - u * 1.75f);
            if (starFade > 0.02f)
            {
                float starSize = Mathf.Lerp(1.55f, 2.25f, u) * b.Power;
                PlaceElectricCard(b.CoreStar, b.Chest, starSize, camPos, camRot, (b.Seed * 53 + step * 97) % 360, pullTowardCam: 0.25f);
                ApplyElectricBlock(b.CoreStar, 2f, 2f, (b.Seed + step) & 3, false, 2.75f * starFade, outer, core);
            }
            else if (b.CoreStar?.Renderer != null)
            {
                b.CoreStar.Renderer.enabled = false;
            }

            // 5) Paired anime electric coronas at impact torso & exit plume behind victim.
            float corSizeA = Mathf.Lerp(1.35f, 2.35f, Mathf.Sqrt(u)) * b.Power;
            PlaceElectricCard(b.CoronaFront, b.Chest, corSizeA, camPos, camRot, (b.Seed * 31 + step * 67) % 360, pullTowardCam: 0.21f);
            ApplyElectricBlock(b.CoronaFront, 4f, 4f, (b.Seed + step * 3) & 15, (step & 1) != 0, 2.10f * env, outer, core);

            Vector3 exitPos = b.Chest + fwd * (1.25f * b.Power * reach);
            float corSizeB = Mathf.Lerp(1.05f, 1.85f, Mathf.Sqrt(u)) * b.Power;
            PlaceElectricCard(b.CoronaExit, exitPos, corSizeB, camPos, camRot, -((b.Seed * 41 + step * 83) % 360), pullTowardCam: 0.19f);
            ApplyElectricBlock(b.CoronaExit, 4f, 4f, (b.Seed * 3 + step * 5 + 6) & 15, (step & 1) == 0, 1.75f * env * flicker, HeiElecCoronaOuter, core);

            // 6) FoW-masked asphalt electric discharge flash under the victim.
            if (heiComboGroundGlowTex != null && u < 0.72f)
            {
                float groundAlpha = Mathf.Pow(1f - u / 0.72f, 1.4f) * (b.Amplified ? 0.85f : 0.68f);
                groundDecalDrawList.Add(new HoverOutlineRenderFeature.GroundDecalEntry
                {
                    Center = b.Ground + fwd * (0.45f * b.Power),
                    Diameter = Mathf.Lerp(2.40f, 4.20f, Mathf.Sqrt(u)) * b.Power,
                    Height = 2.60f,
                    YawDeg = 0f,
                    Texture = heiComboGroundGlowTex,
                    Tint = new Color(b.Amplified ? 0.38f : 0.22f, 0.90f, 1.00f, groundAlpha),
                    Additive = true,
                });
            }
        }

        void SpawnHeiTDetonationFx(Unit unit, Vector3 casterGround, Vector3 targetGround, Vector3 blastDir, float power, bool amplified)
        {
            Vector3 chest = targetGround + Vector3.up * HeiTDefaultImpactY;
            Quaternion blastRot = Quaternion.LookRotation(blastDir, Vector3.up);
            Quaternion randYaw = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);

            if (EnsureHeiShadowAssets())
            {
                SpawnHeiShadowGroundBurst(targetGround + Vector3.up * 0.05f, radius: 2.15f * power, duration: 0.34f, intensity: 1.02f * power);
                // Crisp obsidian-cyan palm-whip arc matching spell_1's right-to-left-forward f=18.5 -> f=20 strike swing.
                Vector3 swingPivot = casterGround + Vector3.up * (HeiTDefaultImpactY + 0.08f) + blastDir * 0.22f;
                SpawnHeiShadowSlash(swingPivot, blastRot * Quaternion.Euler(14f, 0f, -18f),
                    radius: 1.85f * power, duration: 0.24f, delay: 0f, intensity: 1.25f, flipX: false);
            }

            // 1) Cohesive directional HeiElectricArc burst (piercing exit beams, starburst, coronas, sky bolt on Execute/LVL 3).
            SpawnHeiTDetonationBurst(targetGround, chest, blastDir, power, amplified);

            // 2) Crisp blue electric plasma pop at impact point (file00002634.mdx).
            var blueBurst = SpawnTimed(AbilityVisual.HeiTBlueBurstFx, unit, -1, null, 0.38f,
                chest, randYaw, destroyImmediate: true);
            if (blueBurst != null)
            {
                blueBurst.SetUniformScale(0.62f * power);
                blueBurst.BindClock(unit.Id, 1.50f);
            }

            // 3) Razor-sharp anime lightning arcs wrapping the blast site.
            var jolt = SpawnTimed(AbilityVisual.HeiQShockJoltFx, unit, -1, null, 0.36f,
                chest, randYaw, destroyImmediate: true);
            if (jolt != null)
            {
                jolt.SetUniformScale(1.22f * power);
                jolt.SetHueShift(0.38f);
                jolt.BindClock(unit.Id, 1.35f);
            }

            // 4) Ground-level electric shockwave rings on the asphalt.
            var discharge = SpawnTimed(AbilityVisual.HeiQDischargeRingFx, unit, -1, null, 0.34f,
                targetGround + Vector3.up * 0.09f, randYaw, destroyImmediate: true);
            if (discharge != null)
            {
                discharge.SetUniformScale(0.54f * power);
                discharge.BindClock(unit.Id, 1.50f);
                discharge.Mdx?.Step(0.05f);
            }

            var slamRing = SpawnTimed(AbilityVisual.HeiWSlamRingFx, unit, -1, null, 0.34f,
                targetGround + Vector3.up * 0.14f, randYaw, destroyImmediate: true);
            if (slamRing != null)
            {
                slamRing.SetUniformScale(0.48f * power);
                slamRing.SetTint(HeiTBlastCyanTint);
                slamRing.BindClock(unit.Id, 1.55f);
            }

            // 5) Directional obsidian-cyan shadow shards blowing out the victim's back.
            if (EnsureHeiShadowAssets())
            {
                int shards = amplified ? 11 : 7;
                Vector3 side = Vector3.Cross(Vector3.up, blastDir).normalized;
                for (int i = 0; i < shards; i++)
                {
                    Vector3 dir = (blastDir * Random.Range(0.95f, 1.65f) + side * Random.Range(-0.72f, 0.72f) + Vector3.up * Random.Range(0.06f, 0.48f)).normalized;
                    SpawnHeiShadowShard(chest, dir * Random.Range(6.4f, 10.6f) * power,
                        length: Random.Range(0.58f, 1.08f), width: Random.Range(0.10f, 0.18f),
                        duration: Random.Range(0.18f, 0.28f), intensity: 1.05f);
                }
            }
        }
    }
}
