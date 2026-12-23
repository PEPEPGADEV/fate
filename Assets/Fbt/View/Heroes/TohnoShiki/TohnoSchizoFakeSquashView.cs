using System.Collections.Generic;
using Fbt.Core;
using UnityEngine;

namespace Fbt.View
{
    /// <summary>
    /// Strictly local-only close-range glasses-ON silhouettes for Tohno Shiki's Fuyuki Schizophrenia fake squashes
    /// (<see cref="SquashAbility.IsPrivateHallucination"/> with <c>!IsBigBob</c>):
    /// reuses <see cref="TohnoVoidSquashView"/>'s pitch-black Void gourd silhouette, sunken angry brow-eye glints,
    /// and obsidian contact shadow strictly within tight proximity so an attentive player can barely spot a brooding
    /// gourd right in front of them even with glasses ON (Invisible Big Bob remains hidden until Mystic Eyes open).
    /// </summary>
    internal sealed class TohnoSchizoFakeSquashView
    {
        // Very tight Fuyuki proximity (100 u = 1 m; SquashDetectionRadius = 3.20 m):
        // 100% invisible past 3.85 m; starts bleeding in just 0.65 m outside the trigger edge.
        internal const float IdleMaxRangeMeters = 3.85f;
        internal const float IdleFullRangeMeters = 1.90f;
        internal const float StrikeMaxRangeMeters = 4.50f;
        internal const float StrikeFullRangeMeters = 2.40f;
        internal const float IdleEyeMaxRangeMeters = 3.40f;
        const float MaxFloorDeltaMeters = 2.20f;
        const float SquashJumpPeakMeters = 4.8f;

        static readonly int ColorId = Shader.PropertyToID("_Color");
        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        // Pitch-black gourd core + cold slate rim (idle) / blood-crimson rim (striking) calibrated for 56 deg Fuyuki
        // streets so the brooding silhouette reads on BOTH dark night asphalt and sunlit concrete without X-ray glow.
        static readonly Color FuyukiRimIdle = new Color(0.26f, 0.30f, 0.38f, 0.86f);
        static readonly Color FuyukiRimStrike = new Color(0.48f, 0.07f, 0.08f, 0.94f);

        sealed class SilhouetteSlot
        {
            public int UnitId = -1;
            public int LastTouchFrame = -1;
            public GameObject RootGo;
            public Transform VisualPivot;
            public GameObject OutlineRoot;
            public Renderer[] OutlineRenderers;
            public GameObject EyesPairGo;
            public MeshRenderer LeftEyeMr;
            public MeshRenderer RightEyeMr;
            public MeshRenderer ShadowMr;
            public MaterialPropertyBlock OutlineMpb;
            public MaterialPropertyBlock EyeMpb;
            public MaterialPropertyBlock ShadowMpb;
        }

        readonly List<SilhouetteSlot> slots = new List<SilhouetteSlot>(6);
        int frameSeq;

        public void StepLateUpdate(
            UnitViews owner,
            UnitViews.Entry heroEntry,
            Simulation drawnWorld,
            Unit heroUnit,
            float pulseClock)
        {
            if (drawnWorld == null || heroUnit == null || !heroUnit.IsAlive
                || heroEntry == null || heroEntry.Transform == null || heroEntry.HiddenByFog
                || Simulation.RevealsInvisibleStalkers(heroUnit))
            {
                HideAll();
                return;
            }

            frameSeq++;
            Vector3 heroWorld = heroEntry.Transform.position;
            float heroGroundY = WorldScale.GroundY(heroWorld.x, heroWorld.z);
            Transform parent = owner != null ? owner.transform : null;
            var units = drawnWorld.Units;
            var nav = drawnWorld.Nav;
            bool hasNav = nav != null && nav.IsLoaded;

            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (u == null || !u.IsAlive || u.Loadout != Loadouts.Squash) continue;
                var sq = SquashAbility.Of(u);
                if (sq == null || !sq.IsPrivateHallucination || sq.IsBigBob
                    || sq.PrivateTargetUnitId != heroUnit.Id || sq.Stage == SquashStage.Idle)
                    continue;

                bool striking = sq.Stage == SquashStage.Looking
                    || sq.Stage == SquashStage.PreLaunch
                    || sq.Stage == SquashStage.Rising
                    || sq.Stage == SquashStage.Falling;
                float maxRange = striking ? StrikeMaxRangeMeters : IdleMaxRangeMeters;
                float fullRange = striking ? StrikeFullRangeMeters : IdleFullRangeMeters;

                Transform sqTr = owner != null ? owner.Drawn(u.Id, out _) : null;
                Vector3 sqPos;
                Quaternion sqRot;
                Vector3 sqScale;
                if (sqTr != null)
                {
                    sqPos = sqTr.position;
                    sqRot = sqTr.rotation;
                    sqScale = sqTr.localScale;
                }
                else
                {
                    sqPos = WorldScale.ToWorld(u.Position);
                    sqRot = u.Facing.LengthSquared() > 1e-4f
                        ? Quaternion.LookRotation(new Vector3(u.Facing.X, 0f, u.Facing.Y), Vector3.up)
                        : Quaternion.identity;
                    sqScale = Vector3.one;
                }

                float groundY = WorldScale.GroundY(sqPos.x, sqPos.z);
                if (Mathf.Abs(groundY - heroGroundY) > MaxFloorDeltaMeters)
                    continue;

                float dx = sqPos.x - heroWorld.x;
                float dz = sqPos.z - heroWorld.z;
                float distSq = dx * dx + dz * dz;
                if (distSq > maxRange * maxRange)
                    continue;

                if (hasNav && !nav.HasLineOfSight(heroUnit.Position, u.Position))
                    continue;

                float dist = Mathf.Sqrt(distSq);
                float distVis = 1f - ViewRuntimeUtils.SmoothRange01(fullRange, maxRange, dist);
                if (distVis <= 0.015f)
                    continue;

                float vanishFade = sq.Stage == SquashStage.Slammed
                    ? Mathf.Clamp01(sqScale.x / 0.45f)
                    : 1f;
                if (vanishFade <= 0.01f)
                    continue;

                var slot = AcquireSlot(u.Id, parent);
                if (slot == null) continue;
                slot.LastTouchFrame = frameSeq;
                UpdateSlot(slot, sq, sqPos, groundY, sqRot, sqScale, dist, distVis, vanishFade, striking, pulseClock, parent);
            }

            for (int i = 0; i < slots.Count; i++)
            {
                if (slots[i].LastTouchFrame != frameSeq)
                    HideSlot(slots[i]);
            }
        }

        internal static void ApplyPoseAndAppearance(
            GameObject rootGo,
            Transform visualPivot,
            GameObject outlineRoot,
            Renderer[] outlineRenderers,
            GameObject eyesPairGo,
            MeshRenderer leftEyeMr,
            MeshRenderer rightEyeMr,
            MeshRenderer shadowMr,
            ref MaterialPropertyBlock outlineMpb,
            ref MaterialPropertyBlock eyeMpb,
            ref MaterialPropertyBlock shadowMpb,
            SquashStage stage,
            Vector3 sqPos,
            float groundY,
            Quaternion sqRot,
            Vector3 sqScale,
            float distMeters,
            float distVis,
            float vanishFade,
            bool striking,
            float pulseClock)
        {
            if (rootGo == null) return;
            if (!rootGo.activeSelf) rootGo.SetActive(true);

            float hopHeight = Mathf.Max(0f, sqPos.y - groundY);
            float hop01 = Mathf.Clamp01(hopHeight / SquashJumpPeakMeters);
            float slamPulse = stage == SquashStage.Slammed ? 0.85f * vanishFade : 0f;
            float breathWave = 0.90f + 0.10f * Mathf.Sin(pulseClock * 2.4f);

            float baseAlpha = Mathf.Lerp(0.36f, striking ? 0.72f : 0.60f, Mathf.Clamp01(distVis * 0.85f + slamPulse * 0.15f));
            float distCurve = Mathf.Pow(Mathf.Clamp01(distVis), 0.75f);
            float outlineAlpha = Mathf.Clamp01(baseAlpha * distCurve * breathWave * vanishFade);
            bool showOutline = outlineAlpha > 0.015f;

            if (visualPivot != null)
            {
                visualPivot.SetPositionAndRotation(sqPos, sqRot);
                visualPivot.localScale = sqScale;
            }

            if (outlineRoot != null)
            {
                if (outlineRoot.activeSelf != showOutline)
                    outlineRoot.SetActive(showOutline);
                if (showOutline && outlineRenderers != null)
                {
                    outlineMpb ??= new MaterialPropertyBlock();
                    TohnoVoidSquashView.ApplyOutlineProperties(
                        outlineMpb, outlineRenderers, striking, outlineAlpha, pulseClock, slamPulse,
                        rimIdleOverride: FuyukiRimIdle,
                        rimStrikeOverride: FuyukiRimStrike);
                }
            }

            // Angry sunken brow-eye slits: whisper-faint only right under the nose when idle; snap sharply open on Looking/PreLaunch/Leap.
            float eyeAlpha;
            if (striking)
            {
                eyeAlpha = Mathf.Clamp01(distVis * 0.94f * vanishFade);
            }
            else if (stage == SquashStage.Armed)
            {
                float eyeDistVis = 1f - ViewRuntimeUtils.SmoothRange01(IdleFullRangeMeters, IdleEyeMaxRangeMeters, distMeters);
                eyeAlpha = Mathf.Clamp01(eyeDistVis * 0.24f * vanishFade);
            }
            else
            {
                eyeAlpha = 0f;
            }
            bool showEyes = eyeAlpha > 0.03f;
            if (eyesPairGo != null)
            {
                if (eyesPairGo.activeSelf != showEyes)
                    eyesPairGo.SetActive(showEyes);
                if (showEyes)
                {
                    Vector3 localEyeAnchor = new Vector3(0f, 0.96f * sqScale.y, 0.57f * sqScale.z);
                    // Slight upward tilt (-20 deg X) keeps brow-eye slits readable from the 56 deg MOBA camera without detaching from the brow.
                    eyesPairGo.transform.SetPositionAndRotation(sqPos + sqRot * localEyeAnchor, sqRot * Quaternion.Euler(-20f, 0f, 0f));
                    float eyeScale = striking ? 1.32f : 0.92f;
                    var sc = new Vector3(0.098f * eyeScale, 0.046f * eyeScale, 1f);
                    if (leftEyeMr != null) leftEyeMr.transform.localScale = sc;
                    if (rightEyeMr != null) rightEyeMr.transform.localScale = sc;

                    Color eyeCol = striking
                        ? new Color(1.00f, stage == SquashStage.Looking ? 0.78f : 0.24f, 0.10f, eyeAlpha)
                        : new Color(0.84f, 0.74f, 0.28f, eyeAlpha);
                    eyeMpb ??= new MaterialPropertyBlock();
                    eyeMpb.Clear();
                    eyeMpb.SetColor(ColorId, eyeCol);
                    eyeMpb.SetColor(BaseColorId, eyeCol);
                    leftEyeMr?.SetPropertyBlock(eyeMpb);
                    rightEyeMr?.SetPropertyBlock(eyeMpb);
                }
            }

            if (shadowMr != null)
            {
                float shadowVis = distVis * vanishFade;
                bool showShadow = shadowVis > 0.02f;
                if (shadowMr.gameObject.activeSelf != showShadow)
                    shadowMr.gameObject.SetActive(showShadow);
                if (showShadow)
                {
                    float hopScale = Mathf.Lerp(1.0f, 0.58f, hop01);
                    float squishBoost = Mathf.Clamp(sqScale.x, 0.35f, 1.56f);
                    float diam = 1.52f * hopScale * squishBoost;
                    shadowMr.transform.position = new Vector3(sqPos.x, groundY + 0.035f, sqPos.z);
                    shadowMr.transform.localScale = new Vector3(diam, 1f, diam * 0.92f);

                    float weightAlpha = Mathf.Lerp(0.28f, 0.52f, Mathf.Clamp01(1f - hop01 * 0.55f));
                    shadowMpb ??= new MaterialPropertyBlock();
                    shadowMpb.Clear();
                    var shadowCol = new Color(0.008f, 0.010f, 0.014f, Mathf.Clamp01(weightAlpha * shadowVis));
                    shadowMpb.SetColor(ColorId, shadowCol);
                    shadowMpb.SetColor(BaseColorId, shadowCol);
                    shadowMr.SetPropertyBlock(shadowMpb);
                }
            }
        }

        void UpdateSlot(
            SilhouetteSlot slot,
            SquashAbility sq,
            Vector3 sqPos,
            float groundY,
            Quaternion sqRot,
            Vector3 sqScale,
            float distMeters,
            float distVis,
            float vanishFade,
            bool striking,
            float pulseClock,
            Transform parent)
        {
            if (slot.RootGo == null) return;
            if (parent != null && slot.RootGo.transform.parent != parent)
                slot.RootGo.transform.SetParent(parent, false);

            ApplyPoseAndAppearance(
                slot.RootGo, slot.VisualPivot, slot.OutlineRoot, slot.OutlineRenderers,
                slot.EyesPairGo, slot.LeftEyeMr, slot.RightEyeMr, slot.ShadowMr,
                ref slot.OutlineMpb, ref slot.EyeMpb, ref slot.ShadowMpb,
                sq.Stage, sqPos, groundY, sqRot, sqScale,
                distMeters, distVis, vanishFade, striking, pulseClock);
        }

        SilhouetteSlot AcquireSlot(int unitId, Transform parent)
        {
            SilhouetteSlot freeSlot = null;
            for (int i = 0; i < slots.Count; i++)
            {
                var s = slots[i];
                if (s.UnitId == unitId) return s;
                if (freeSlot == null && s.LastTouchFrame != frameSeq && (s.RootGo == null || !s.RootGo.activeSelf))
                    freeSlot = s;
            }
            if (freeSlot != null)
            {
                freeSlot.UnitId = unitId;
                return freeSlot;
            }

            var prefab = TohnoVoidSquashView.ResolveSquashPrefab();
            if (prefab == null) return null;
            TohnoVoidSquashView.EnsureSharedAssets();

            var rootGo = new GameObject($"TohnoSchizoFakeSquash_{slots.Count}") { hideFlags = HideFlags.DontSave };
            if (parent != null) rootGo.transform.SetParent(parent, false);

            var pivotGo = new GameObject("VisualPivot") { hideFlags = HideFlags.DontSave };
            pivotGo.transform.SetParent(rootGo.transform, false);

            var outlineRoot = TohnoVoidSquashView.BuildOutlineClone(prefab, pivotGo.transform, "SquashOutline", out var outlineRenderers);
            var eyesPairGo = TohnoVoidSquashView.BuildBrowEyesRig(rootGo.transform, "SquashBrowEyes", 0.114f, out var leftEyeMr, out var rightEyeMr);
            var shadowMr = TohnoVoidSquashView.BuildContactShadowQuad(rootGo.transform, "SquashContactShadow");
            rootGo.SetActive(false);

            var slot = new SilhouetteSlot
            {
                UnitId = unitId,
                RootGo = rootGo,
                VisualPivot = pivotGo.transform,
                OutlineRoot = outlineRoot,
                OutlineRenderers = outlineRenderers,
                EyesPairGo = eyesPairGo,
                LeftEyeMr = leftEyeMr,
                RightEyeMr = rightEyeMr,
                ShadowMr = shadowMr,
            };
            slots.Add(slot);
            return slot;
        }

        static void HideSlot(SilhouetteSlot slot)
        {
            if (slot == null) return;
            slot.UnitId = -1;
            if (slot.OutlineRoot != null && slot.OutlineRoot.activeSelf) slot.OutlineRoot.SetActive(false);
            if (slot.EyesPairGo != null && slot.EyesPairGo.activeSelf) slot.EyesPairGo.SetActive(false);
            if (slot.ShadowMr != null && slot.ShadowMr.gameObject.activeSelf) slot.ShadowMr.gameObject.SetActive(false);
            if (slot.RootGo != null && slot.RootGo.activeSelf) slot.RootGo.SetActive(false);
        }

        public void HideAll()
        {
            for (int i = 0; i < slots.Count; i++)
                HideSlot(slots[i]);
        }

        public void Reset(bool destroyImmediate)
        {
            HideAll();
            if (!destroyImmediate) return;
            for (int i = 0; i < slots.Count; i++)
                ViewRuntimeUtils.DestroySafe(ref slots[i].RootGo);
            slots.Clear();
        }
    }
}
