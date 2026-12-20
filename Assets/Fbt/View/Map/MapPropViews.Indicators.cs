using System;
using System.Collections.Generic;
using Fbt.Core;
using UnityEngine;
using Num = System.Numerics;

namespace Fbt.View
{
    internal sealed partial class MapPropViews
    {
        const float AwarenessExtraUnits = 260f;
        const float PropFlightZoneRimNorm = 0.90f;

        // Cold silver-chrome palette for Metal Bat prop indicators (zero yellow bleed!).
        static readonly Color PropAwareRingColor = new Color(0.72f, 0.84f, 0.96f, 0.42f);
        static readonly Color PropReadyRingBase = new Color(0.84f, 0.93f, 1.00f, 0.82f);
        static readonly Color PropReadyRingGlow = new Color(0.88f, 0.96f, 1.00f, 0.65f);
        static readonly Color PropArrowGlow = new Color(0.92f, 0.97f, 1.00f, 0.85f);
        static readonly Color PropAirborneRingColor = new Color(0.76f, 0.90f, 1.00f, 0.72f);
        static readonly Color PropFlightShadowColor = new Color(0.05f, 0.07f, 0.11f, 0.46f);
        static readonly Color PropFlightAllyColor = new Color(0.84f, 0.93f, 1.00f, 0.74f);
        static readonly Color PropFlightEnemyColor = new Color(0.98f, 0.36f, 0.38f, 0.78f);

        static readonly Color PropReadyFill = new Color(0.56f, 0.74f, 0.96f, 0.04f);
        static readonly Color PropReadyRim = new Color(0.76f, 0.89f, 1.00f, 0.78f);
        static readonly Color PropAimedFill = new Color(0.68f, 0.84f, 1.00f, 0.07f);
        static readonly Color PropAimedRim = new Color(0.90f, 0.96f, 1.00f, 0.92f);

        static Texture2D propAwareRingTex;
        static Texture2D propReadyRingTex;
        static Texture2D propChevronTex;
        static Texture2D propFlightZoneTex;
        static Texture2D propFlightShadowTex;

        static void EnsurePropIndicatorTextures()
        {
            if (propAwareRingTex == null) propAwareRingTex = BuildPropRingTexture(128, dashed: true);
            if (propReadyRingTex == null) propReadyRingTex = BuildPropRingTexture(128, dashed: false);
            if (propChevronTex == null) propChevronTex = BuildPropChevronTexture(128);
            if (propFlightZoneTex == null) propFlightZoneTex = BuildPropFlightZoneTexture(128);
            if (propFlightShadowTex == null) propFlightShadowTex = BuildPropFlightShadowTexture(64);
        }

        static void DisposePropIndicatorTextures()
        {
            SafeDestroy(propAwareRingTex); propAwareRingTex = null;
            SafeDestroy(propReadyRingTex); propReadyRingTex = null;
            SafeDestroy(propChevronTex); propChevronTex = null;
            SafeDestroy(propFlightZoneTex); propFlightZoneTex = null;
            SafeDestroy(propFlightShadowTex); propFlightShadowTex = null;
        }

        void AppendProximityIndicators(
            MapWorld map,
            Simulation world,
            Unit viewer,
            float batReachUnits,
            string activeZone,
            bool clutterVisible,
            List<HoverOutlineRenderFeature.StatusDrawEntry> statusOut,
            List<HoverOutlineRenderFeature.GroundDecalEntry> decalOut)
        {
            if (world == null || decalOut == null) return;
            EnsurePropIndicatorTextures();

            bool showBatIndicators = viewer != null && viewer.IsAlive && batReachUnits > 1f;
            Num.Vector2 heroPos = showBatIndicators ? viewer.Position : default;
            Num.Vector2 heroFwd = showBatIndicators ? Simulation.SafeForward(viewer) : Num.Vector2.UnitX;
            float fwdYawDeg = Mathf.Atan2(heroFwd.X, heroFwd.Y) * Mathf.Rad2Deg;
            float awarenessMax = batReachUnits + AwarenessExtraUnits;
            float pulse = 0.88f + 0.12f * Mathf.Sin(Time.unscaledTime * 7.5f);
            float minAimDot = Mathf.Cos(195f * Mathf.Deg2Rad * 0.5f); // Q's 195 deg arc
            int ownTeam = viewer?.Team ?? -1;

            // 1. Static & moved/resting map props.
            var dyn = world.DynamicProps;
            if (showBatIndicators)
            {
                bool hasSlotLookup = slotStamp.Length == slots.Length && syncStamp > 0;
                for (int i = 0; i < slots.Length; i++)
                {
                    var slot = slots[i];
                    if (slot == null) continue;
                    if (!string.Equals(slot.ZoneName, activeZone, StringComparison.Ordinal)) continue;
                    if (slot.IsProceduralClutter && !clutterVisible) continue;

                    DynamicMapProp dp = null;
                    if (hasSlotLookup)
                    {
                        if (slotStamp[i] == syncStamp)
                        {
                            int dynIdx = slotDynIdx[i];
                            if ((uint)dynIdx < (uint)dyn.Count) dp = dyn[dynIdx];
                        }
                    }
                    else
                    {
                        dp = world.FindDynamicProp(i);
                    }
                    if (dp != null && (dp.State == DynamicPropState.InFlight || dp.State == DynamicPropState.Broken)) continue;

                    Num.Vector2 simPos = dp != null ? dp.Position : slot.Def.Position;
                    float propRadius = dp != null ? dp.Radius : slot.Def.Radius;
                    var offset = simPos - heroPos;
                    float distSq = offset.LengthSquared();
                    float maxDist = awarenessMax + propRadius;
                    if (distSq > maxDist * maxDist) continue;
                    if (!IsPointVisible(world, simPos, ownTeam)) continue;

                    float dist = Mathf.Sqrt(distSq);
                    bool inBatRange = dist <= batReachUnits + propRadius;
                    bool inAimArc = inBatRange && (dist <= propRadius + MetalBatD.PointBlankPropGraceExtra || Num.Vector2.Dot(heroFwd, offset) >= dist * minAimDot);

                    float groundY = SamplePropGroundY(simPos.X * WorldScale.MetersPerUnit, simPos.Y * WorldScale.MetersPerUnit);
                    var groundCenter = new Vector3(simPos.X * WorldScale.MetersPerUnit, groundY, simPos.Y * WorldScale.MetersPerUnit);
                    float ringDiam = Mathf.Max(1.05f, propRadius * WorldScale.MetersPerUnit * 2.35f);

                    if (inAimArc)
                    {
                        var baseCol = PropReadyRingBase;
                        baseCol.a *= pulse;
                        decalOut.Add(new HoverOutlineRenderFeature.GroundDecalEntry
                        {
                            Center = groundCenter,
                            Diameter = ringDiam,
                            Height = 3.0f,
                            YawDeg = fwdYawDeg,
                            Texture = propReadyRingTex,
                            Tint = baseCol,
                            Additive = false,
                        });
                        var glowCol = PropReadyRingGlow;
                        glowCol.a *= pulse;
                        decalOut.Add(new HoverOutlineRenderFeature.GroundDecalEntry
                        {
                            Center = groundCenter,
                            Diameter = ringDiam * 1.04f,
                            Height = 3.0f,
                            YawDeg = fwdYawDeg,
                            Texture = propReadyRingTex,
                            Tint = glowCol,
                            Additive = true,
                        });

                        float arrowOffset = Mathf.Max(0.75f, propRadius * WorldScale.MetersPerUnit * 1.25f);
                        var arrowCenter = groundCenter + new Vector3(heroFwd.X, 0f, heroFwd.Y) * arrowOffset;
                        arrowCenter.y = SamplePropGroundY(arrowCenter.x, arrowCenter.z);
                        var arrCol = PropArrowGlow;
                        arrCol.a *= pulse;
                        decalOut.Add(new HoverOutlineRenderFeature.GroundDecalEntry
                        {
                            Center = arrowCenter,
                            Diameter = Mathf.Clamp(ringDiam * 0.72f, 0.85f, 1.75f),
                            Length = Mathf.Clamp(ringDiam * 0.90f, 1.05f, 2.10f),
                            Height = 3.0f,
                            YawDeg = fwdYawDeg,
                            Texture = propChevronTex,
                            Tint = arrCol,
                            Additive = true,
                        });

                        if (statusOut != null)
                        {
                            // For intact trees inside bat reach, unlock their chunk so the trunk gets crisp 3D silver rim highlight.
                            if (dp == null && slot.Def.Kind == MapPropKind.Tree && slot.TreeChunk != null && !slot.TreeChunk.Unlocked)
                                UnlockTreeChunk(slot.TreeChunk);

                            var activeRenderer = GetActiveSlotRenderer(slot, dp != null);
                            if (activeRenderer != null && activeRenderer.enabled && activeRenderer.gameObject.activeInHierarchy)
                            {
                                slot.SingleRendererCache ??= new Renderer[1];
                                slot.SingleRendererCache[0] = activeRenderer;
                                statusOut.Add(new HoverOutlineRenderFeature.StatusDrawEntry
                                {
                                    Renderers = slot.SingleRendererCache,
                                    Fill = PropAimedFill,
                                    Rim = PropAimedRim,
                                    RimPower = 2.6f,
                                    SubmeshLimit = slot.Def.Kind == MapPropKind.Tree ? 1 : 0, // Trunk only for trees (skip alpha leaf cards!)
                                });
                            }
                        }
                    }
                    else
                    {
                        float fade = inBatRange ? 0.82f : Mathf.Clamp01(1f - (dist - (batReachUnits + propRadius)) / AwarenessExtraUnits);
                        var col = PropAwareRingColor;
                        col.a *= fade * fade;
                        if (col.a > 0.02f)
                        {
                            decalOut.Add(new HoverOutlineRenderFeature.GroundDecalEntry
                            {
                                Center = groundCenter,
                                Diameter = ringDiam,
                                Height = 3.0f,
                                YawDeg = 0f,
                                Texture = propAwareRingTex,
                                Tint = col,
                                Additive = true,
                            });
                        }
                    }
                }
            }

            // 2. Temporary W / R airborne & resting objects (airborne ground shadow ring for everyone + Metal Bat bat-ready indicators).
            for (int i = 0; i < dyn.Count; i++)
            {
                var dp = dyn[i];
                if (!dp.IsTemporary || dp.State == DynamicPropState.InFlight || dp.State == DynamicPropState.Broken) continue;
                if (!IsInShownZone(map, dp.Position, activeZone)) continue;
                if (!IsPointVisible(world, dp.Position, ownTeam)) continue;

                float gx = dp.Position.X * WorldScale.MetersPerUnit;
                float gz = dp.Position.Y * WorldScale.MetersPerUnit;
                var groundCenter = new Vector3(gx, SamplePropGroundY(gx, gz), gz);
                float ringDiam = Mathf.Max(1.05f, dp.Radius * WorldScale.MetersPerUnit * 2.45f);

                bool isAirborne = dp.State == DynamicPropState.Airborne;
                bool inBatRange = false;
                bool inAimArc = false;
                if (showBatIndicators)
                {
                    var offset = dp.Position - heroPos;
                    float dist = offset.Length();
                    inBatRange = dist <= batReachUnits + dp.Radius;
                    inAimArc = inBatRange && (dist <= dp.Radius + MetalBatD.PointBlankPropGraceExtra || Num.Vector2.Dot(heroFwd, offset) >= dist * minAimDot);
                }

                if (isAirborne || inBatRange)
                {
                    var col = inBatRange ? PropReadyRingBase : PropAirborneRingColor;
                    if (inAimArc) col.a *= pulse;
                    decalOut.Add(new HoverOutlineRenderFeature.GroundDecalEntry
                    {
                        Center = groundCenter,
                        Diameter = ringDiam,
                        Height = 3.0f,
                        YawDeg = fwdYawDeg,
                        Texture = propReadyRingTex,
                        Tint = col,
                        Additive = true,
                    });

                    if (inAimArc)
                    {
                        float arrowOffset = Mathf.Max(0.75f, dp.Radius * WorldScale.MetersPerUnit * 1.30f);
                        var arrowCenter = groundCenter + new Vector3(heroFwd.X, 0f, heroFwd.Y) * arrowOffset;
                        arrowCenter.y = SamplePropGroundY(arrowCenter.x, arrowCenter.z);
                        var arrCol = PropArrowGlow;
                        arrCol.a *= pulse;
                        decalOut.Add(new HoverOutlineRenderFeature.GroundDecalEntry
                        {
                            Center = arrowCenter,
                            Diameter = 1.05f,
                            Length = 1.30f,
                            Height = 3.0f,
                            YawDeg = fwdYawDeg,
                            Texture = propChevronTex,
                            Tint = arrCol,
                            Additive = true,
                        });
                    }

                    if (statusOut != null && inBatRange && tempViews.TryGetValue(dp.Id, out var tv)
                        && tv.Renderer != null && tv.Renderer.enabled && tv.Renderer.gameObject.activeInHierarchy)
                    {
                        tv.SingleRendererCache ??= new Renderer[1];
                        tv.SingleRendererCache[0] = tv.Renderer;
                        statusOut.Add(new HoverOutlineRenderFeature.StatusDrawEntry
                        {
                            Renderers = tv.SingleRendererCache,
                            Fill = inAimArc ? PropAimedFill : PropReadyFill,
                            Rim = inAimArc ? PropAimedRim : PropReadyRim,
                            RimPower = inAimArc ? 2.0f : 2.5f,
                        });
                    }
                }
                else if (showBatIndicators)
                {
                    float dist = Num.Vector2.Distance(dp.Position, heroPos);
                    if (dist <= awarenessMax + dp.Radius)
                    {
                        float fade = Mathf.Clamp01(1f - (dist - (batReachUnits + dp.Radius)) / AwarenessExtraUnits);
                        var col = PropAwareRingColor;
                        col.a *= fade * fade;
                        if (col.a > 0.02f)
                        {
                            decalOut.Add(new HoverOutlineRenderFeature.GroundDecalEntry
                            {
                                Center = groundCenter,
                                Diameter = ringDiam,
                                Height = 3.0f,
                                YawDeg = 0f,
                                Texture = propAwareRingTex,
                                Tint = col,
                                Additive = true,
                            });
                        }
                    }
                }
            }
        }

        static Renderer GetActiveSlotRenderer(PropSlot slot, bool isResting)
        {
            if (isResting) return slot.RestingRenderer;
            if (slot.StandingRenderer != null) return slot.StandingRenderer;
            if (slot.LampOriginalRenderer != null) return slot.LampOriginalRenderer;
            if (slot.TreeSourceRenderer != null) return slot.TreeSourceRenderer;
            return null;
        }

        static Texture2D BuildPropRingTexture(int size, bool dashed)
        {
            var px = new Color[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float u = (x + 0.5f) / size * 2f - 1f;
                float v = (y + 0.5f) / size * 2f - 1f;
                float r = Mathf.Sqrt(u * u + v * v);
                if (r >= 0.99f) { px[y * size + x] = Color.clear; continue; }

                float ang = Mathf.Atan2(v, u);
                float rimDist = Mathf.Abs(r - 0.86f);
                float core = 1f - ViewRuntimeUtils.SmoothRange01(0.024f, 0.052f, rimDist);
                float halo = Mathf.Exp(-Mathf.Pow(rimDist / 0.085f, 2f)) * 0.42f;
                float mask = dashed ? ViewRuntimeUtils.SmoothRange01(-0.12f, 0.16f, Mathf.Cos(ang * 12f)) : 1f;
                // Four subtle crisp chrome tick notches on ready ring.
                float notch = !dashed
                    ? (1f - ViewRuntimeUtils.SmoothRange01(0.02f, 0.08f, Mathf.Abs(Mathf.Sin(ang * 2f)))) * ViewRuntimeUtils.SmoothRange01(0.72f, 0.76f, r) * (1f - ViewRuntimeUtils.SmoothRange01(0.86f, 0.90f, r)) * 0.85f
                    : 0f;
                float fill = !dashed ? ViewRuntimeUtils.SmoothRange01(0.64f, 0.86f, r) * (1f - ViewRuntimeUtils.SmoothRange01(0.85f, 0.89f, r)) * 0.22f : 0f;

                float alpha = Mathf.Clamp01(Mathf.Max(Mathf.Max(core * mask, halo * (0.25f + 0.75f * mask)), Mathf.Max(notch, fill)));
                px[y * size + x] = new Color(1f, 1f, 1f, alpha);
            }
            return CreateRuntimeTex(dashed ? "PropAwareRing" : "PropReadyRing", size, px);
        }

        static Texture2D BuildPropChevronTexture(int size)
        {
            var px = new Color[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float ax = Mathf.Abs((x + 0.5f) / size * 2f - 1f);
                float v = (y + 0.5f) / size; // 0 = base, 1 = tip (+Z)
                float sideClip = 1f - ViewRuntimeUtils.SmoothRange01(0.76f, 0.96f, ax);
                float tipClip = ViewRuntimeUtils.SmoothRange01(0.06f, 0.14f, v) * (1f - ViewRuntimeUtils.SmoothRange01(0.92f, 0.99f, v));

                // Double nested silver chevrons pointing toward +v
                float c1 = 1f - ViewRuntimeUtils.SmoothRange01(0.045f, 0.095f, Mathf.Abs(v - (0.86f - ax * 0.62f)));
                float c2 = (1f - ViewRuntimeUtils.SmoothRange01(0.040f, 0.085f, Mathf.Abs(v - (0.54f - ax * 0.56f)))) * 0.72f;
                float centerShaft = (1f - ViewRuntimeUtils.SmoothRange01(0.05f, 0.14f, ax)) * ViewRuntimeUtils.SmoothRange01(0.16f, 0.26f, v) * (1f - ViewRuntimeUtils.SmoothRange01(0.74f, 0.84f, v)) * 0.35f;

                float alpha = Mathf.Clamp01(Mathf.Max(Mathf.Max(c1, c2), centerShaft) * sideClip * tipClip);
                px[y * size + x] = new Color(1f, 1f, 1f, alpha);
            }
            return CreateRuntimeTex("PropLaunchChevron", size, px);
        }

        /// <summary>
        /// Builds an exact 1:1 ground kinetic shockwave footprint for flying map props:
        /// outer rim sits strictly at r = PropFlightZoneRimNorm (0.90) with a bright leading bow-shock arc at +v (+Z).
        /// </summary>
        static Texture2D BuildPropFlightZoneTexture(int size)
        {
            var px = new Color[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float u = (x + 0.5f) / size * 2f - 1f;
                float v = (y + 0.5f) / size * 2f - 1f; // +v = flight forward (+Z)
                float r = Mathf.Sqrt(u * u + v * v);
                if (r >= 0.99f) { px[y * size + x] = Color.clear; continue; }

                float fwdDot = r > 1e-4f ? v / r : 0f;
                float bowBias = ViewRuntimeUtils.SmoothRange01(-0.10f, 0.85f, fwdDot);

                float rimDist = Mathf.Abs(r - PropFlightZoneRimNorm);
                float baseRim = (1f - ViewRuntimeUtils.SmoothRange01(0.016f, 0.040f, rimDist)) * (0.48f + 0.52f * bowBias);
                float bowGlow = Mathf.Exp(-Mathf.Pow(rimDist / 0.068f, 2f)) * (0.20f + 0.65f * bowBias);
                float innerWake = ViewRuntimeUtils.SmoothRange01(0.18f, PropFlightZoneRimNorm - 0.04f, r)
                    * (1f - ViewRuntimeUtils.SmoothRange01(PropFlightZoneRimNorm - 0.02f, PropFlightZoneRimNorm + 0.02f, r))
                    * (0.10f + 0.16f * bowBias);

                float alpha = Mathf.Clamp01(Mathf.Max(Mathf.Max(baseRim, bowGlow), innerWake));
                px[y * size + x] = new Color(1f, 1f, 1f, alpha);
            }
            return CreateRuntimeTex("PropFlightZone", size, px);
        }

        static Texture2D BuildPropFlightShadowTexture(int size)
        {
            var px = new Color[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float u = (x + 0.5f) / size * 2f - 1f;
                float v = (y + 0.5f) / size * 2f - 1f;
                float r = Mathf.Sqrt(u * u + v * v);
                if (r >= 0.98f) { px[y * size + x] = Color.clear; continue; }
                float alpha = (1f - ViewRuntimeUtils.SmoothRange01(0.28f, 0.96f, r)) * 0.85f;
                px[y * size + x] = new Color(1f, 1f, 1f, alpha);
            }
            return CreateRuntimeTex("PropFlightShadow", size, px);
        }

        static Texture2D CreateRuntimeTex(string name, int size, Color[] pixels)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, mipChain: false)
            {
                name = name,
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.HideAndDontSave,
            };
            tex.SetPixels(pixels);
            tex.Apply(updateMipmaps: false, makeNoLongerReadable: true);
            return tex;
        }
    }
}
