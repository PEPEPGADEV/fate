using System;
using System.Collections.Generic;
using Fbt.Core;
using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace Fbt.View
{
    internal enum RasterEmblemPartMode : byte
    {
        Idle = 0,
        Available = 1,
        Hovered = 2,
        Unlocked = 3,
        UnlockedHovered = 4,
        Excluded = 5,
        ExcludedHovered = 6,
        Rejected = 7,
    }

    /// <summary>
    /// Reusable CPU pixel compositor for raster Stand/hero talent emblems (shared by Bruno, Rohan, and Kira)
    /// with zero per-hover array allocations and automatic domain-reload texture disposal.
    /// </summary>
    internal sealed class RasterEmblemCompositor
    {
        public delegate void AuraColorFunc(int partId, RasterEmblemPartMode mode, out float r, out float g, out float b, out float strength);
        public delegate void PartGradingFunc(int partId, RasterEmblemPartMode mode, float rim, float accent, ref float r, ref float g, ref float b);

        readonly string loadoutName;
        readonly string baseResourcePath;
        readonly string partsResourcePath;
        readonly string textureName;
        readonly float aspect;
        readonly float centerY;
        readonly float unitScaleH;
        readonly float unitScaleW;
        readonly float refUnit;
        readonly AuraColorFunc computeAura;
        readonly PartGradingFunc applyGrading;
        readonly RasterEmblemPartMode[] partModes = new RasterEmblemPartMode[TalentCatalog.TotalCount];

        bool assetsLoaded;
        int texW, texH;
        Color32[] basePixels;
        Color32[] partPixels;
        Color32[] workPixels;
        Texture2D compositeTex;
        bool compositeValid;
        ushort lastMask, lastAvail;
        int lastHover = -2, lastReject = -2;

        public RasterEmblemCompositor(
            string loadoutName,
            string baseResourcePath,
            string partsResourcePath,
            string textureName,
            float aspect,
            float centerY,
            AuraColorFunc computeAura,
            PartGradingFunc applyGrading,
            float unitScaleH = 0.96f,
            float unitScaleW = 0.94f,
            float refUnit = 432f)
        {
            this.loadoutName = loadoutName;
            this.baseResourcePath = baseResourcePath;
            this.partsResourcePath = partsResourcePath;
            this.textureName = textureName;
            this.aspect = aspect;
            this.centerY = centerY;
            this.computeAura = computeAura;
            this.applyGrading = applyGrading;
            this.unitScaleH = unitScaleH;
            this.unitScaleW = unitScaleW;
            this.refUnit = refUnit;
#if UNITY_EDITOR
            AssemblyReloadEvents.beforeAssemblyReload += Dispose;
#endif
        }

        public static int DecodePartId(byte r) => r >= 8 ? ((r + 8) >> 4) - 1 : -1;

        public void ComputeBounds(float stageW, float stageH, out float width, out float height, out float left, out float top, out float unit)
        {
            unit = Mathf.Min(stageH * unitScaleH, (stageW * unitScaleW) / aspect);
            width = unit * aspect;
            height = unit;
            left = stageW * 0.5f - width * 0.5f;
            top = stageH * centerY - height * 0.5f;
        }

        public bool EnsureAssets()
        {
            if (assetsLoaded && basePixels != null && partPixels != null && compositeTex != null)
                return true;

            var baseTex = Resources.Load<Texture2D>(baseResourcePath);
            var partTex = Resources.Load<Texture2D>(partsResourcePath);
            if (baseTex == null || partTex == null || !baseTex.isReadable || !partTex.isReadable)
                return false;
            if (baseTex.width != partTex.width || baseTex.height != partTex.height)
                return false;

            texW = baseTex.width;
            texH = baseTex.height;
            basePixels = baseTex.GetPixels32();
            partPixels = partTex.GetPixels32();
            workPixels = new Color32[basePixels.Length];

            ViewRuntimeUtils.DestroySafe(ref compositeTex);
            compositeTex = new Texture2D(texW, texH, TextureFormat.RGBA32, mipChain: false, linear: false)
            {
                name = textureName,
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.HideAndDontSave,
            };
            assetsLoaded = true;
            compositeValid = false;
            return true;
        }

        public int HitTestPixel(Vector2 normalizedPos, byte rimAuraMin = 180)
        {
            if (normalizedPos.x < 0f || normalizedPos.x > 1f || normalizedPos.y < 0f || normalizedPos.y > 1f)
                return -1;
            if (!EnsureAssets()) return -1;

            int px = Mathf.Clamp(Mathf.RoundToInt(normalizedPos.x * (texW - 1)), 0, texW - 1);
            int py = Mathf.Clamp(Mathf.RoundToInt((1f - normalizedPos.y) * (texH - 1)), 0, texH - 1);
            int idx = py * texW + px;
            var bPix = basePixels[idx];
            var pPix = partPixels[idx];
            int pid = DecodePartId(pPix.r);

            if (bPix.a > 24 && (uint)pid < TalentCatalog.TotalCount)
                return pid;
            if (bPix.a <= 24 && pPix.g >= rimAuraMin && (uint)pid < TalentCatalog.TotalCount)
                return pid;
            return -1;
        }

        public bool TryBuildBackdrop(
            Rect rect, ushort mask, ushort availMask, int hoveredNodeIndex, int rejectedNodeIndex,
            out Texture2D texture, out Rect bounds)
        {
            texture = null;
            bounds = default;
            if (rect.width <= 4f || rect.height <= 4f || !EnsureAssets())
                return false;

            if (!compositeValid || mask != lastMask || availMask != lastAvail
                || hoveredNodeIndex != lastHover || rejectedNodeIndex != lastReject)
            {
                RebuildComposite(mask, availMask, hoveredNodeIndex, rejectedNodeIndex);
                lastMask = mask;
                lastAvail = availMask;
                lastHover = hoveredNodeIndex;
                lastReject = rejectedNodeIndex;
                compositeValid = true;
            }

            ComputeBounds(rect.width, rect.height, out float w, out float h, out float left, out float top, out _);
            bounds = new Rect(left, top, w, h);
            texture = compositeTex;
            return true;
        }

        void RebuildComposite(ushort mask, ushort availMask, int hoveredNodeIndex, int rejectedNodeIndex)
        {
            for (int i = 0; i < partModes.Length; i++)
            {
                bool unlocked = (mask & (1 << i)) != 0;
                bool excluded = !unlocked && (TalentCatalog.IsExcluded(loadoutName, mask, i) || TalentCatalog.IsDisabled(loadoutName, i));
                bool available = !unlocked && !excluded && (availMask & (1 << i)) != 0;
                bool hovered = i == hoveredNodeIndex;
                bool rejected = i == rejectedNodeIndex;
                partModes[i] = rejected ? RasterEmblemPartMode.Rejected
                    : excluded ? (hovered ? RasterEmblemPartMode.ExcludedHovered : RasterEmblemPartMode.Excluded)
                    : unlocked ? (hovered ? RasterEmblemPartMode.UnlockedHovered : RasterEmblemPartMode.Unlocked)
                    : hovered ? RasterEmblemPartMode.Hovered
                    : available ? RasterEmblemPartMode.Available
                    : RasterEmblemPartMode.Idle;
            }

            var src = basePixels;
            var map = partPixels;
            var dst = workPixels;
            int count = src.Length;
            const float Inv255 = 1f / 255f;

            for (int i = 0; i < count; i++)
            {
                var sp = src[i];
                var mp = map[i];
                byte aByte = sp.a;
                byte auraByte = mp.g;

                if (aByte == 0 && auraByte == 0)
                {
                    dst[i] = default;
                    continue;
                }

                int pid = DecodePartId(mp.r);
                var mode = (uint)pid < TalentCatalog.TotalCount ? partModes[pid] : RasterEmblemPartMode.Idle;

                if (aByte <= 20)
                {
                    if (auraByte == 0)
                    {
                        dst[i] = default;
                        continue;
                    }
                    computeAura(pid, mode, out float ar, out float ag, out float ab, out float aStrength);
                    float af = (auraByte * Inv255) * aStrength;
                    dst[i] = new Color32(
                        (byte)Mathf.Clamp(Mathf.RoundToInt(ar * 255f), 0, 255),
                        (byte)Mathf.Clamp(Mathf.RoundToInt(ag * 255f), 0, 255),
                        (byte)Mathf.Clamp(Mathf.RoundToInt(ab * 255f), 0, 255),
                        (byte)Mathf.Clamp(Mathf.RoundToInt(af * 255f), 0, 255));
                    continue;
                }

                float r = sp.r * Inv255;
                float g = sp.g * Inv255;
                float b = sp.b * Inv255;

                if ((uint)pid < TalentCatalog.TotalCount)
                {
                    float rim = mp.b * Inv255;
                    float accent = mp.a > 128 ? (mp.a - 128) / 127f : 0f;
                    applyGrading(pid, mode, rim, accent, ref r, ref g, ref b);
                }

                if (aByte < 240 && auraByte > 0)
                {
                    computeAura(pid, mode, out float ar, out float ag, out float ab, out float aStrength);
                    float fgAlpha = aByte * Inv255;
                    float bgAlpha = (auraByte * Inv255) * aStrength * (1f - fgAlpha);
                    float outAlpha = fgAlpha + bgAlpha;
                    if (outAlpha > 1e-4f)
                    {
                        r = (r * fgAlpha + ar * bgAlpha) / outAlpha;
                        g = (g * fgAlpha + ag * bgAlpha) / outAlpha;
                        b = (b * fgAlpha + ab * bgAlpha) / outAlpha;
                        aByte = (byte)Mathf.Clamp(Mathf.RoundToInt(outAlpha * 255f), 0, 255);
                    }
                }

                dst[i] = new Color32(
                    (byte)Mathf.Clamp(Mathf.RoundToInt(r * 255f), 0, 255),
                    (byte)Mathf.Clamp(Mathf.RoundToInt(g * 255f), 0, 255),
                    (byte)Mathf.Clamp(Mathf.RoundToInt(b * 255f), 0, 255),
                    aByte);
            }

            compositeTex.SetPixels32(dst);
            compositeTex.Apply(updateMipmaps: false, makeNoLongerReadable: false);
        }

        public void Dispose()
        {
            ViewRuntimeUtils.DestroySafe(ref compositeTex);
            assetsLoaded = false;
            compositeValid = false;
        }
    }
}
