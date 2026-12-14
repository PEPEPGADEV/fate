using System.Collections.Generic;
using Fbt.Core;
using UnityEngine;

namespace Fbt.View
{
    public sealed partial class UnitViews
    {
        const int HeiDaggerHoverHaloPoints = 32;
        const int HeiDaggerHoverOrbitPoints = 24;
        const int HeiDaggerHoverReticlePoints = 32;
        const int HeiDaggerHoverCountdownPoints = 32;
        const float HeiDaggerHoverHaloRadius = 0.58f;
        const float HeiDaggerHoverOrbitRadius = 0.42f;
        const float HeiDaggerHoverReticleRadius = 0.85f;
        const float HeiDaggerHoverCountdownRadius = 0.62f;

        static readonly Color HeiHoverHaloCyan = new Color(0.45f, 0.96f, 1.00f, 0.95f);
        static readonly Color HeiHoverHaloWhite = new Color(0.85f, 0.98f, 1.00f, 1.00f);
        static readonly Color HeiHoverOrbitHead = new Color(0.92f, 0.99f, 1.00f, 1.00f);
        static readonly Color HeiHoverOrbitTail = new Color(0.28f, 0.86f, 1.00f, 0.16f);
        static readonly Color HeiHoverBeamTop = new Color(0.78f, 0.98f, 1.00f, 0.92f);
        static readonly Color HeiHoverBeamBot = new Color(0.26f, 0.84f, 1.00f, 0.52f);
        static readonly Color HeiHoverReticleCol = new Color(0.32f, 0.94f, 1.00f, 0.86f);
        static readonly Color HeiHoverCountdownCyan = new Color(0.76f, 0.98f, 1.00f, 0.96f);
        static readonly Color HeiHoverCountdownLow = new Color(1.00f, 0.84f, 0.36f, 0.98f);

        sealed class HeiDaggerHoverSlot
        {
            public LineRenderer HaloRing;
            public Gradient HaloGradient;
            public GradientColorKey[] HaloColorKeys;
            public GradientAlphaKey[] HaloAlphaKeys;
            public LineRenderer OrbitRing;
            public LineRenderer AnchorBeam;
            public ElectricQuadSlot AnchorBolt;
            public LineRenderer GroundReticle;
            public LineRenderer CountdownArc;
            public ElectricQuadSlot LaunchTrail;
        }

        sealed class HeiDaggerHoverRig
        {
            public GameObject Root;
            public readonly HeiDaggerHoverSlot[] Slots = new HeiDaggerHoverSlot[HeiDaggerNetMaxNodes];
        }

        readonly Dictionary<int, HeiDaggerHoverRig> heiDaggerHoverRigs = new Dictionary<int, HeiDaggerHoverRig>(4);

        static bool IsDaggerAirborneVisual(in HeiDaggerNetwork.PlantedDagger d) =>
            d.Height > 4f || d.HoverRemaining > 1e-4f || d.LaunchDuration > 1e-4f;

        void ClearHeiDaggerHoverRigs()
        {
            foreach (var kv in heiDaggerHoverRigs)
                if (kv.Value?.Root != null) Destroy(kv.Value.Root);
            heiDaggerHoverRigs.Clear();
        }

        void DestroyHeiDaggerHoverRig(int unitId)
        {
            if (heiDaggerHoverRigs.TryGetValue(unitId, out var rig))
            {
                if (rig?.Root != null) Destroy(rig.Root);
                heiDaggerHoverRigs.Remove(unitId);
            }
        }

        void HideHeiDaggerHoverRig(int unitId)
        {
            if (heiDaggerHoverRigs.TryGetValue(unitId, out var rig))
                HideHeiDaggerHoverRigInstance(rig);
        }

        static void HideHeiDaggerHoverSlot(HeiDaggerHoverSlot slot)
        {
            if (slot == null) return;
            if (slot.HaloRing != null) slot.HaloRing.enabled = false;
            if (slot.OrbitRing != null) slot.OrbitRing.enabled = false;
            if (slot.AnchorBeam != null) slot.AnchorBeam.enabled = false;
            if (slot.AnchorBolt?.Renderer != null) slot.AnchorBolt.Renderer.enabled = false;
            if (slot.GroundReticle != null) slot.GroundReticle.enabled = false;
            if (slot.CountdownArc != null) slot.CountdownArc.enabled = false;
            if (slot.LaunchTrail?.Renderer != null) slot.LaunchTrail.Renderer.enabled = false;
        }

        static void HideHeiDaggerHoverRigInstance(HeiDaggerHoverRig rig)
        {
            if (rig == null) return;
            for (int i = 0; i < HeiDaggerNetMaxNodes; i++)
                HideHeiDaggerHoverSlot(rig.Slots[i]);
            if (rig.Root != null && rig.Root.activeSelf)
                rig.Root.SetActive(false);
        }

        HeiDaggerHoverRig GetOrCreateHeiDaggerHoverRig(int unitId)
        {
            if (heiDaggerHoverRigs.TryGetValue(unitId, out var existing) && existing?.Root != null)
                return existing;
            var root = new GameObject($"HeiDaggerHover_{unitId}");
            root.transform.SetParent(transform, false);
            var rig = new HeiDaggerHoverRig { Root = root };
            heiDaggerHoverRigs[unitId] = rig;
            return rig;
        }

        static HeiDaggerHoverSlot CreateHeiDaggerHoverSlot(Transform parent, int index)
        {
            EnsureHeiComboElectricAssets();

            var halo = CreateHeiArcLine(parent, $"HoverHalo_{index}", HeiDaggerHoverHaloPoints, 0.044f, 0.044f, additive: true);
            halo.loop = true;
            halo.numCornerVertices = 2;
            halo.enabled = false;

            var haloGrad = new Gradient();
            var colorKeys = new[]
            {
                new GradientColorKey(HeiHoverHaloCyan, 0f),
                new GradientColorKey(HeiHoverHaloWhite, 0.5f),
                new GradientColorKey(HeiHoverHaloCyan, 1f),
            };
            var alphaKeys = new[]
            {
                new GradientAlphaKey(0.95f, 0f),
                new GradientAlphaKey(1.00f, 0.5f),
                new GradientAlphaKey(0.95f, 1f),
            };
            haloGrad.SetKeys(colorKeys, alphaKeys);
            halo.colorGradient = haloGrad;

            var orbit = CreateHeiArcLine(parent, $"HoverOrbit_{index}", HeiDaggerHoverOrbitPoints, 0.042f, 0.012f, additive: true);
            orbit.loop = false;
            orbit.numCornerVertices = 2;
            orbit.numCapVertices = 2;
            orbit.enabled = false;

            var beam = CreateHeiArcLine(parent, $"HoverAnchorBeam_{index}", 2, 0.040f, 0.022f, additive: true);
            beam.numCapVertices = 2;
            beam.enabled = false;

            var reticle = CreateHeiArcLine(parent, $"HoverGroundReticle_{index}", HeiDaggerHoverReticlePoints, 0.042f, 0.042f, additive: true);
            reticle.loop = true;
            reticle.numCornerVertices = 2;
            reticle.enabled = false;

            var countdown = CreateHeiArcLine(parent, $"HoverCountdownArc_{index}", HeiDaggerHoverCountdownPoints, 0.056f, 0.042f, additive: true);
            countdown.loop = false;
            countdown.numCornerVertices = 2;
            countdown.numCapVertices = 2;
            countdown.enabled = false;

            var anchorBolt = heiElectricBoltMat != null ? CreateElectricQuadSlot(parent, $"HoverAnchorBolt_{index}", heiElectricBoltMat) : null;
            var launchTrail = heiElectricBoltMat != null ? CreateElectricQuadSlot(parent, $"HoverLaunchTrail_{index}", heiElectricBoltMat) : null;

            return new HeiDaggerHoverSlot
            {
                HaloRing = halo,
                HaloGradient = haloGrad,
                HaloColorKeys = colorKeys,
                HaloAlphaKeys = alphaKeys,
                OrbitRing = orbit,
                AnchorBeam = beam,
                AnchorBolt = anchorBolt,
                GroundReticle = reticle,
                CountdownArc = countdown,
                LaunchTrail = launchTrail,
            };
        }

        static void ApplyHeiDaggerNodePose(
            HeiDaggerNetRig rig, int i, in HeiDaggerNetwork.PlantedDagger d,
            Vector3 groundW, float fadeOut, bool vis, out Vector3 hiltW, out Vector3 sparkBot)
        {
            if ((rig.NodeGroundWorld[i] - groundW).sqrMagnitude > 1e-4f)
            {
                rig.CachedRingSeqs[i] = 0;
                rig.LinkCacheValid = false;
            }
            rig.NodeGroundWorld[i] = groundW;

            float tiltDeg = 4f + ((d.Seq * 37) & 3) + (((d.Seq * 13) & 1) * 1.2f);
            float yawRad = d.Seq * 2.3999632f;
            Vector3 tiltXZ = new Vector3(Mathf.Cos(yawRad), 0f, Mathf.Sin(yawRad));
            float tiltRad = tiltDeg * Mathf.Deg2Rad;
            Vector3 tipDir = (tiltXZ * Mathf.Sin(tiltRad) - Vector3.up * Mathf.Cos(tiltRad)).normalized;
            Vector3 groundedHilt = groundW - tipDir * HeiDaggerNetHiltHeight;

            if (!IsDaggerAirborneVisual(in d))
            {
                hiltW = groundedHilt;
                rig.NodeHiltWorld[i] = hiltW;
                sparkBot = groundW + Vector3.up * 0.08f;

                var dTr = rig.NodeTransforms[i];
                if (vis && dTr != null)
                {
                    if (!dTr.gameObject.activeSelf) dTr.gameObject.SetActive(true);
                    float embedScale = (rig.UsingBakedMesh ? 1.32f : 1.55f) * Mathf.Lerp(0.70f, 1.0f, fadeOut);
                    dTr.localScale = Vector3.one * embedScale;
                    dTr.SetPositionAndRotation(groundW - tipDir * 0.14f, Quaternion.LookRotation(tipDir, tiltXZ));
                }
                return;
            }

            float heightM = Mathf.Max(0f, d.Height) * WorldScale.MetersPerUnit;
            bool launching = d.LaunchDuration > 1e-4f;
            bool hovering = !launching && (d.HoverRemaining > 1e-4f || d.IsAirborneAnchor);
            float bobM = hovering ? 0.12f * Mathf.Sin(rig.Phase * 4.5f + d.Seq) : 0f;
            Vector3 floatCenter = groundW + Vector3.up * (heightM + bobM);
            float liftBlend = Mathf.Clamp01(heightM / 0.55f);

            hiltW = Vector3.Lerp(groundedHilt, floatCenter, liftBlend);
            rig.NodeHiltWorld[i] = hiltW;
            sparkBot = Vector3.Lerp(groundW + Vector3.up * 0.08f, floatCenter - Vector3.up * 0.36f, liftBlend);

            var tr = rig.NodeTransforms[i];
            if (!vis || tr == null) return;
            if (!tr.gameObject.activeSelf) tr.gameObject.SetActive(true);

            float baseScale = (rig.UsingBakedMesh ? 1.32f : 1.55f) * Mathf.Lerp(0.70f, 1.0f, fadeOut);
            float airScaleBoost = hovering ? 1.18f : (launching ? 1.12f : Mathf.Lerp(1.0f, 1.12f, liftBlend));
            tr.localScale = Vector3.one * (baseScale * airScaleBoost);

            Quaternion airRot;
            if (launching)
            {
                var deltaSim = d.LaunchEnd - d.LaunchStart;
                Vector3 climbDir = new Vector3(
                    deltaSim.X * WorldScale.MetersPerUnit,
                    Mathf.Max(1.2f, d.LaunchTargetHeight * WorldScale.MetersPerUnit),
                    deltaSim.Y * WorldScale.MetersPerUnit).normalized;
                Vector3 upHint = Mathf.Abs(Vector3.Dot(climbDir, Vector3.up)) > 0.96f ? Vector3.forward : Vector3.up;
                airRot = Quaternion.LookRotation(climbDir, upHint) * Quaternion.Euler(0f, 0f, rig.Phase * 1080f + d.Seq * 67f);
            }
            else if (hovering)
            {
                float orbitAng = rig.Phase * 2.6f + d.Seq * 2.1f;
                Vector3 orbitXZ = new Vector3(Mathf.Cos(orbitAng), 0f, Mathf.Sin(orbitAng));
                Vector3 hoverTip = (orbitXZ * 0.34f - Vector3.up * 0.94f).normalized;
                airRot = Quaternion.LookRotation(hoverTip, orbitXZ) * Quaternion.Euler(0f, 0f, rig.Phase * 300f + d.Seq * 41f);
            }
            else
            {
                airRot = Quaternion.LookRotation(tipDir, tiltXZ) * Quaternion.Euler(0f, 0f, rig.Phase * 680f * liftBlend);
            }

            Vector3 bladePos = Vector3.Lerp(groundW - tipDir * 0.14f, floatCenter, liftBlend);
            tr.SetPositionAndRotation(bladePos, airRot);
        }

        void UpdateHeiDaggerHoverVisuals(
            int unitId, HeiDaggerNetRig rig, Unit ownerUnit,
            IReadOnlyList<HeiDaggerNetwork.PlantedDagger> daggers, int count, bool hidden)
        {
            if (rig == null || daggers == null) return;

            bool anyAirborne = false;
            for (int i = 0; i < count; i++)
            {
                var d = daggers[i];
                if (IsDaggerAirborneVisual(in d)) { anyAirborne = true; break; }
            }

            if (!anyAirborne)
            {
                HideHeiDaggerHoverRig(unitId);
                return;
            }

            var hoverRig = GetOrCreateHeiDaggerHoverRig(unitId);
            if (!hoverRig.Root.activeSelf) hoverRig.Root.SetActive(true);

            var cam = Camera.main;
            Vector3 camPos = cam != null
                ? cam.transform.position
                : (ownerUnit != null ? WorldScale.ToWorld(ownerUnit.Position) : Vector3.zero) + new Vector3(0f, 12f, -10f);
            float phase = rig.Phase;

            for (int i = 0; i < HeiDaggerNetMaxNodes; i++)
            {
                if (i >= count || !rig.NodeVisible[i])
                {
                    HideHeiDaggerHoverSlot(hoverRig.Slots[i]);
                    continue;
                }

                var d = daggers[i];
                if (!IsDaggerAirborneVisual(in d))
                {
                    HideHeiDaggerHoverSlot(hoverRig.Slots[i]);
                    continue;
                }

                var slot = hoverRig.Slots[i] ?? (hoverRig.Slots[i] = CreateHeiDaggerHoverSlot(hoverRig.Root.transform, i));
                UpdateHeiDaggerHoverSlot(slot, in d, rig.NodeGroundWorld[i], rig.NodeHiltWorld[i], rig.NodeFades[i], phase, i, camPos);
            }
        }

        void UpdateHeiDaggerHoverSlot(
            HeiDaggerHoverSlot slot, in HeiDaggerNetwork.PlantedDagger d,
            Vector3 groundW, Vector3 floatCenter, float fadeOut, float phase, int idx, Vector3 camPos)
        {
            float heightM = Mathf.Max(0f, d.Height) * WorldScale.MetersPerUnit;
            bool launching = d.LaunchDuration > 1e-4f;
            bool hovering = !launching && (d.HoverRemaining > 1e-4f || d.IsAirborneAnchor);
            float heightFrac = Mathf.Clamp01(heightM / Mathf.Max(0.5f, HeiTalents.DaggerAirHoverHeight * WorldScale.MetersPerUnit));
            float fieldAlpha = (hovering ? 1f : (launching ? Mathf.Lerp(0.45f, 1f, heightFrac) : Mathf.Clamp01(heightM / 2.0f))) * fadeOut;

            float hoverFrac = HeiTalents.DaggerAirHoverDuration > 1e-4f
                ? Mathf.Clamp01(d.HoverRemaining / HeiTalents.DaggerAirHoverDuration) : 0f;
            float lowPulse = hovering && hoverFrac < 0.28f
                ? 0.72f + 0.28f * Mathf.Sin(phase * 24f + d.Seq)
                : 0.90f + 0.10f * Mathf.Sin(phase * 7.5f + d.Seq * 1.7f);

            // 1. Spinning Electromagnetic Halo Ring (32-point loop, radius 0.58 m, tilted dynamically).
            if (slot.HaloRing != null)
            {
                if (fieldAlpha > 0.02f)
                {
                    slot.HaloRing.enabled = true;
                    float haloRad = HeiDaggerHoverHaloRadius * (hovering ? (0.97f + 0.05f * lowPulse) : Mathf.Lerp(0.55f, 1f, heightFrac));
                    float tiltYaw = phase * 1.65f + d.Seq * 1.3f;
                    Quaternion tiltRot = Quaternion.AngleAxis(tiltYaw * Mathf.Rad2Deg, Vector3.up)
                        * Quaternion.Euler(24f, 0f, 10f * Mathf.Sin(phase * 2.2f + d.Seq));
                    Vector3 axisX = tiltRot * Vector3.right;
                    Vector3 axisZ = tiltRot * Vector3.forward;
                    float spin = phase * 3.4f + d.Seq * 0.9f;
                    float step = Mathf.PI * 2f / HeiDaggerHoverHaloPoints;
                    for (int p = 0; p < HeiDaggerHoverHaloPoints; p++)
                    {
                        float a = spin + p * step;
                        slot.HaloRing.SetPosition(p, floatCenter + (axisX * Mathf.Cos(a) + axisZ * Mathf.Sin(a)) * haloRad);
                    }

                    float alphaScale = fieldAlpha * lowPulse;
                    slot.HaloAlphaKeys[0].alpha = 0.95f * alphaScale;
                    slot.HaloAlphaKeys[1].alpha = 1.00f * alphaScale;
                    slot.HaloAlphaKeys[2].alpha = 0.95f * alphaScale;
                    slot.HaloGradient.SetKeys(slot.HaloColorKeys, slot.HaloAlphaKeys);
                    slot.HaloRing.colorGradient = slot.HaloGradient;
                    slot.HaloRing.startWidth = slot.HaloRing.endWidth = (0.042f + 0.010f * lowPulse) * Mathf.Lerp(0.7f, 1f, fieldAlpha);
                }
                else slot.HaloRing.enabled = false;
            }

            // 2. Secondary Orbiting Arc Ring (radius 0.42 m, opposite tilt, spinning faster in reverse).
            if (slot.OrbitRing != null)
            {
                if (fieldAlpha > 0.03f)
                {
                    slot.OrbitRing.enabled = true;
                    float orbitRad = HeiDaggerHoverOrbitRadius * Mathf.Lerp(0.60f, 1.0f, heightFrac);
                    float oppYaw = -phase * 2.3f - d.Seq * 1.9f;
                    Quaternion oppRot = Quaternion.AngleAxis(oppYaw * Mathf.Rad2Deg, Vector3.up)
                        * Quaternion.Euler(-38f, 0f, -14f * Mathf.Cos(phase * 2.7f + d.Seq));
                    Vector3 oX = oppRot * Vector3.right;
                    Vector3 oZ = oppRot * Vector3.forward;
                    float revSpin = -phase * 6.4f - d.Seq * 1.4f;
                    const float arcSweep = Mathf.PI * 1.42f;
                    for (int p = 0; p < HeiDaggerHoverOrbitPoints; p++)
                    {
                        float f = (float)p / (HeiDaggerHoverOrbitPoints - 1);
                        float a = revSpin + f * arcSweep;
                        slot.OrbitRing.SetPosition(p, floatCenter + (oX * Mathf.Cos(a) + oZ * Mathf.Sin(a)) * orbitRad);
                    }
                    slot.OrbitRing.startColor = ScaleAlpha(HeiHoverOrbitHead, fieldAlpha * lowPulse);
                    slot.OrbitRing.endColor = ScaleAlpha(HeiHoverOrbitTail, fieldAlpha * lowPulse);
                    slot.OrbitRing.startWidth = 0.042f * fieldAlpha;
                    slot.OrbitRing.endWidth = 0.012f * fieldAlpha;
                }
                else slot.OrbitRing.enabled = false;
            }

            // 3. Vertical 3D Anchor Tether Beam + crackling vertical electric bolt to the ground directly beneath.
            float beamVis = Mathf.Clamp01((heightM - 0.16f) / 0.55f) * fadeOut;
            Vector3 groundAnchor = groundW + Vector3.up * 0.08f;
            Vector3 topAnchor = floatCenter - Vector3.up * 0.10f;
            if (slot.AnchorBeam != null)
            {
                if (beamVis > 0.02f && topAnchor.y > groundAnchor.y + 0.12f)
                {
                    slot.AnchorBeam.enabled = true;
                    slot.AnchorBeam.SetPosition(0, topAnchor);
                    slot.AnchorBeam.SetPosition(1, groundAnchor);
                    float wMul = (hovering ? 1.0f : 0.85f) * (0.90f + 0.15f * lowPulse);
                    slot.AnchorBeam.startWidth = 0.040f * wMul * beamVis;
                    slot.AnchorBeam.endWidth = 0.022f * wMul * beamVis;
                    slot.AnchorBeam.startColor = ScaleAlpha(HeiHoverBeamTop, beamVis * lowPulse);
                    slot.AnchorBeam.endColor = ScaleAlpha(HeiHoverBeamBot, beamVis * lowPulse);
                }
                else slot.AnchorBeam.enabled = false;
            }

            if (slot.AnchorBolt != null)
            {
                if (beamVis > 0.05f && topAnchor.y > groundAnchor.y + 0.20f)
                {
                    int tick = Mathf.FloorToInt(phase * 24f) + d.Seq * 11 + idx * 5;
                    float boltWidth = (launching ? 0.44f : 0.34f) * beamVis;
                    float boltInt = (launching ? 1.55f : 1.15f) * (0.78f + 0.22f * lowPulse) * beamVis;
                    PlaceElectricRibbon(slot.AnchorBolt, groundAnchor, floatCenter, boltWidth, camPos, pullTowardCam: 0.12f, lengthPad: 1.08f);
                    ApplyElectricBlock(slot.AnchorBolt, 2f, 4f, (tick * 3) & 7, (tick & 1) != 0, boltInt, HeiElecArcOuter, HeiElecArcCore);
                }
                else slot.AnchorBolt.Renderer.enabled = false;
            }

            // 4. Pulsing Ground Anchor Reticle (0.85 m) + inner radial W-grapple countdown arc (0.62 m).
            float reticleAlpha = (hovering ? 1f : (launching ? 0.82f : Mathf.Clamp01(heightM / 1.8f))) * fadeOut;
            if (slot.GroundReticle != null)
            {
                if (reticleAlpha > 0.02f)
                {
                    slot.GroundReticle.enabled = true;
                    float r = HeiDaggerHoverReticleRadius + 0.032f * Mathf.Sin(phase * 6.5f + d.Seq);
                    FillTerrainRing(slot.GroundReticle, groundW, r, HeiDaggerHoverReticlePoints);
                    slot.GroundReticle.startWidth = slot.GroundReticle.endWidth = (0.042f + 0.010f * lowPulse) * reticleAlpha;
                    slot.GroundReticle.startColor = slot.GroundReticle.endColor = ScaleAlpha(HeiHoverReticleCol, reticleAlpha * lowPulse);
                    EnqueueHeiDaggerDecal(groundW, 2.25f, 2.40f, 0f, heiComboGroundGlowTex,
                        new Color(0.24f, 0.90f, 1.45f, 0.32f * reticleAlpha * lowPulse), additive: true);
                }
                else slot.GroundReticle.enabled = false;
            }

            if (slot.CountdownArc != null)
            {
                float arcFrac = hovering
                    ? hoverFrac
                    : (launching ? Mathf.Clamp01(d.LaunchElapsed / Mathf.Max(1e-4f, d.LaunchDuration)) : 0f);
                if (arcFrac > 0.012f && reticleAlpha > 0.02f)
                {
                    slot.CountdownArc.enabled = true;
                    float sweep = arcFrac * Mathf.PI * 2f;
                    const float startAng = Mathf.PI * 0.5f; // 12 o'clock (+Z north)
                    for (int p = 0; p < HeiDaggerHoverCountdownPoints; p++)
                    {
                        float f = (float)p / (HeiDaggerHoverCountdownPoints - 1);
                        float a = startAng - f * sweep;
                        float wx = groundW.x + Mathf.Cos(a) * HeiDaggerHoverCountdownRadius;
                        float wz = groundW.z + Mathf.Sin(a) * HeiDaggerHoverCountdownRadius;
                        float wy = WorldScale.GroundY(wx, wz) + 0.075f;
                        slot.CountdownArc.SetPosition(p, new Vector3(wx, wy, wz));
                    }

                    Color arcCol = hovering && hoverFrac < 0.32f
                        ? Color.Lerp(HeiHoverCountdownLow, HeiHoverCountdownCyan, hoverFrac / 0.32f)
                        : HeiHoverCountdownCyan;
                    slot.CountdownArc.startColor = ScaleAlpha(arcCol, reticleAlpha * lowPulse);
                    slot.CountdownArc.endColor = ScaleAlpha(arcCol, reticleAlpha * 0.65f * lowPulse);
                    slot.CountdownArc.startWidth = 0.056f * reticleAlpha;
                    slot.CountdownArc.endWidth = 0.040f * reticleAlpha;
                }
                else slot.CountdownArc.enabled = false;
            }

            // 5. Rising Trail Arc bolt trailing behind the dagger along its upward ballistic launch path.
            if (slot.LaunchTrail != null)
            {
                if (launching && fadeOut > 0.02f)
                {
                    float u = Mathf.Clamp01(d.LaunchElapsed / Mathf.Max(1e-4f, d.LaunchDuration));
                    float tailU = Mathf.Max(0f, u - 0.44f);
                    var tailSim = System.Numerics.Vector2.Lerp(d.LaunchStart, d.LaunchEnd, tailU);
                    float tailArc = 1f - (1f - tailU) * (1f - tailU);
                    float tailH = Mathf.Min(heightM, Mathf.Max(0.10f, d.LaunchTargetHeight * WorldScale.MetersPerUnit * tailArc));
                    Vector3 tailW = WorldScale.ToWorld(tailSim) + Vector3.up * tailH;
                    if ((floatCenter - tailW).sqrMagnitude < 0.04f)
                        tailW = groundAnchor;

                    int tick = Mathf.FloorToInt(phase * 34f) + d.Seq * 7 + idx * 3;
                    PlaceElectricRibbon(slot.LaunchTrail, tailW, floatCenter, 0.58f * fadeOut, camPos, pullTowardCam: 0.14f, lengthPad: 1.18f);
                    ApplyElectricBlock(slot.LaunchTrail, 2f, 4f, (tick * 3) & 7, (tick & 1) != 0, 2.15f * fadeOut, HeiElecBoltOuter, HeiElecBoltCore);
                }
                else slot.LaunchTrail.Renderer.enabled = false;
            }
        }

        bool TryResolveHeiQDaggerAnchor(Unit ownerUnit, HeiQ q, out System.Numerics.Vector2 simPos, out Vector3 anchorWorld)
        {
            simPos = default;
            anchorWorld = default;
            if (ownerUnit == null || q == null || !q.HasActiveDaggerTether) return false;
            var net = HeiDaggerNetwork.Of(ownerUnit);
            if (net == null || !net.TryGetDaggerBySeq(q.TetheredDaggerSeq, out var hookedDagger)) return false;
            simPos = hookedDagger.Position;
            anchorWorld = WorldScale.ToWorld(hookedDagger.Position)
                + Vector3.up * (hookedDagger.Height * WorldScale.MetersPerUnit + 0.45f);
            return true;
        }

        bool TryResolveHeiQNonUnitAnchor(
            Simulation drawnWorld, Unit ownerUnit, HeiQ q, bool daggerTether, int tetheredPropId, Vector3 startPos,
            out System.Numerics.Vector2 simPos, out Vector3 anchorWorld)
        {
            return daggerTether
                ? TryResolveHeiQDaggerAnchor(ownerUnit, q, out simPos, out anchorWorld)
                : TryResolveHeiQPropAnchor(drawnWorld, ownerUnit, q, tetheredPropId, startPos, out simPos, out anchorWorld);
        }

        void HandleHeiDaggerHoverCue(Entry e, Unit unit, in SimEvent ev, bool own, bool hidden)
        {
            if (unit == null) return;
            var hv = e?.LoadoutView as HeiLoadoutView;

            if (ev.SecondaryId == HeiDaggerNetwork.CueDaggerSelfSurge)
            {
                Vector3 fromW = WorldScale.ToWorld(ev.Position) + Vector3.up * 0.55f;
                Vector3 toW = e?.Transform != null ? e.Transform.position + Vector3.up * 1.15f : fromW + Vector3.up * 0.8f;
                if (own || !hidden || IsPointVisible(ev.Position))
                {
                    SpawnHeiComboPropBolt(fromW, -1, toW);
                    SpawnHeiQElectricSnap(toW, scale: 0.92f, duration: 0.20f);
                    PlayHeiCueSfxVariant(e, hv, unit, hidden, toW, HeiSfxChannel.SelfSurge, PickHeiElectricClip, 0.36f, allowPositionalWhenHidden: true);
                }
                if (own && !hidden) FollowCamera.Shake(0.65f, 0.06f);
                return;
            }

            if (ev.SecondaryId == HeiDaggerNetwork.CueDaggerAirHover)
            {
                Vector3 hoverPos = WorldScale.ToWorld(ev.Position)
                    + Vector3.up * (HeiTalents.DaggerAirHoverHeight * WorldScale.MetersPerUnit);
                if (own || !hidden || IsPointVisible(ev.Position))
                {
                    SpawnHeiQElectricSnap(hoverPos, scale: 1.15f, duration: 0.26f);
                    var ring = SpawnTimed(AbilityVisual.HeiQDischargeRingFx, unit, -1, null, 0.28f,
                        hoverPos, Quaternion.Euler(0f, Random.Range(0f, 360f), 0f), destroyImmediate: true);
                    if (ring != null)
                    {
                        ring.SetUniformScale(0.36f);
                        ring.BindClock(unit.Id, 1.8f);
                        ring.Mdx?.Step(0.05f);
                    }
                    PlayHeiPosSfx(hv, unit, hoverPos, HeiSfxChannel.WireLink, "Billy/Knives/bknife_spin01", 0.44f);
                }
                return;
            }

            if (ev.SecondaryId == HeiDaggerNetwork.CueDaggerPropElectrify)
            {
                HandleHeiEElectrifyPropCue(hv, e, unit, in ev, hidden);
                return;
            }

            if (ev.SecondaryId == HeiDaggerNetwork.CueDaggerConsume)
            {
                if (hv != null && unit.Dash != null && unit.Dash.AbilityIndex >= 0
                    && unit.Dash.AbilityIndex < unit.Abilities.Count && unit.Abilities[unit.Dash.AbilityIndex] is HeiT)
                    hv.DashAfterimageRemaining = Mathf.Max(hv.DashAfterimageRemaining, 0.24f);
                if (own || !hidden || IsPointVisible(ev.Position))
                {
                    Vector3 eatPos = WorldScale.ToWorld(ev.Position) + Vector3.up * 0.65f;
                    SpawnHeiQElectricSnap(eatPos, scale: 1.32f, duration: 0.24f, steelRicochet: true);
                    SpawnHeiComboPropBolt(eatPos, -1, eatPos + Vector3.up * 2.1f);
                    var ring = SpawnTimed(AbilityVisual.HeiQDischargeRingFx, unit, -1, null, 0.24f,
                        eatPos, Quaternion.Euler(0f, Random.Range(0f, 360f), 0f), destroyImmediate: true);
                    if (ring != null)
                    {
                        ring.SetUniformScale(0.34f);
                        ring.BindClock(unit.Id, 1.9f);
                        ring.Mdx?.Step(0.05f);
                    }
                    PlayHeiPosSfx(hv, unit, eatPos, HeiSfxChannel.ElectricShock, "Zenitsu/zenitsu_d_mark", 0.58f);
                    PlayHeiPosSfx(hv, unit, eatPos, HeiSfxChannel.BladePlant, "Billy/Knives/bknife_spin01", 0.48f);
                }
                if (own && !hidden) FollowCamera.Shake(1.1f, 0.06f);
            }
        }

        void HandleHeiQDaggerLaunchCue(Entry e, Unit unit, in SimEvent ev, bool own, bool hidden)
        {
            if (unit == null) return;
            var hv = e?.LoadoutView as HeiLoadoutView;

            if (!hidden && e?.Transform != null && HeiQ.Of(unit)?.HasActiveDaggerTether != true)
            {
                var w = HeiW.Of(unit);
                if (w != null && w.IsAirborne && !w.IsAirComboActive && !w.TowSpinActive)
                {
                    Vector3 aimHint = WorldScale.ToWorld(ev.Position) - e.Transform.position;
                    TriggerHeiAirQCastAnim(e, hv, unit, w, HeiQ.Of(unit), aimHint);
                }
                else if (w?.IsAirborne != true && PlayFromStart(e, "spell_1", 2.4f * unit.TimeScale, unit.TimeScale, fadeOverride: 0.03f))
                {
                    e.ActionRemaining = 0.24f;
                    e.PlayOutRate = 1.6f;
                }
            }

            if (own || !hidden || IsPointVisible(ev.Position))
            {
                Vector3 launchPos = WorldScale.ToWorld(ev.Position) + Vector3.up * 0.55f;
                SpawnHeiQElectricSnap(launchPos, scale: 1.18f, duration: 0.24f, steelRicochet: true);
                SpawnHeiComboPropBolt(launchPos, -1, launchPos + Vector3.up * 2.6f);
                PlayHeiCueSfx(e, hv, unit, hidden, launchPos, HeiSfxChannel.CableMotion, "MetalBat/Sfx/mb_sfx_toss_flick", 0.58f, allowPositionalWhenHidden: true);
                PlayHeiCueSfxVariant(e, hv, unit, hidden, launchPos, HeiSfxChannel.ElectricShock, PickHeiElectricClip, 0.38f, allowPositionalWhenHidden: true);
            }

            if (own && !hidden) FollowCamera.Shake(1.4f, 0.07f);
        }
    }
}
