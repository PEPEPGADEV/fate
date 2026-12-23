using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Fbt.View
{
    /// <summary>
    /// JoJo Part 5 manga katakana VFX pool (ゴゴゴ / ドゴォ / アリアリ / ジッ / ズ / バ):
    /// renders crisp hand-inked katakana billboards with 24 FPS JoJo rumble tremor, elastic pop-in,
    /// two-tone anime gradients, thick black ink borders, and optional bright comic sticker rims.
    /// </summary>
    public sealed class BrunoKatakanaVfx : IDisposable
    {
        public enum Glyph : byte
        {
            Go = 0,  // ゴ — Menacing rumble (ゴゴゴ)
            Do = 1,  // ド — Heavy impact / Stand summon (ドゴォ)
            A = 2,   // ア — ARI ARI ARI barrage
            Ri = 3,  // リ — ARI ARI ARI barrage
            Ji = 4,  // ジ — Zipper rip sound (ジッ!)
            Zu = 5,  // ズ — Sharp tear / dash slash (ズバァ!)
            Ba = 6,  // バ — Heavy blow / Arrivederci finisher
            Tsu = 7, // ッ — Crisp emphatic snap
        }

        public enum Palette : byte
        {
            BrunoDeepBlue,  // Signature Bruno deep royal-sapphire blue (default!)
            BrunoIndigo,    // Deep nocturnal ultramarine-indigo (ゴゴゴ menacing!)
            StickyCobalt,   // Rich electric Sticky Fingers sapphire-cobalt (アリアリ!)
            ZipperGold,     // Metallic golden zipper accent (ジッ!)
            MenacingPurple, // Classic JoJo purple-indigo variant
        }

        sealed class ActiveGlyph
        {
            public GameObject Obj;
            public MeshRenderer Renderer;
            public MaterialPropertyBlock Block = new MaterialPropertyBlock();
            public Vector3 Pos, Vel;
            public float Gravity, Drag, BaseScale, TiltDeg, SpinDegPerSec;
            public float TremorAmp, OuterRimAlpha, Seed, Elapsed, Duration, Phase;
            public Color ColorTop, ColorBottom, OuterRimColor;
            public Glyph GlyphKind;
            public int OwnerUnitId = -1;
            public bool Active;
        }

        static readonly int IdColorTop = Shader.PropertyToID("_ColorTop");
        static readonly int IdColorBottom = Shader.PropertyToID("_ColorBottom");
        static readonly int IdOuterRimColor = Shader.PropertyToID("_OuterRimColor");
        static readonly int IdOuterRimAlpha = Shader.PropertyToID("_OuterRimAlpha");
        static readonly int IdGlyphRect = Shader.PropertyToID("_GlyphRect");
        static readonly int IdTremorAmp = Shader.PropertyToID("_TremorAmp");
        static readonly int IdPhase = Shader.PropertyToID("_Phase");
        static readonly int IdSeed = Shader.PropertyToID("_Seed");
        static readonly int IdAlpha = Shader.PropertyToID("_Alpha");
        static readonly int IdProgress = Shader.PropertyToID("_Progress");

        static Material sharedMat;
        static Mesh sharedQuad;
        static bool reloadHooked;

        static void HookReload()
        {
            if (reloadHooked) return;
            reloadHooked = true;
#if UNITY_EDITOR
            UnityEditor.AssemblyReloadEvents.beforeAssemblyReload += DisposeSharedAssets;
#endif
        }

        internal static void DisposeSharedAssets()
        {
            ViewRuntimeUtils.DestroySafe(ref sharedMat);
            ViewRuntimeUtils.DestroySafe(ref sharedQuad);
        }

        readonly Transform parentRoot;
        readonly List<ActiveGlyph> pool = new List<ActiveGlyph>(48);
        uint rngState = 0x9090B0B0u;

        public BrunoKatakanaVfx(Transform parent = null)
        {
            parentRoot = parent;
        }

        public int ActiveCount
        {
            get
            {
                int n = 0;
                for (int i = 0; i < pool.Count; i++)
                    if (pool[i].Active) n++;
                return n;
            }
        }

        internal static void PrewarmAssets()
        {
            if (EnsureAssets()) VfxPlayer.EnqueueMaterialWarmup(sharedMat);
        }

        static bool EnsureAssets()
        {
            HookReload();
            if (sharedQuad == null)
            {
                sharedQuad = new Mesh { name = "BrunoKatakanaQuad", hideFlags = HideFlags.HideAndDontSave };
                sharedQuad.vertices = new[]
                {
                    new Vector3(-0.5f, -0.5f, 0f),
                    new Vector3( 0.5f, -0.5f, 0f),
                    new Vector3( 0.5f,  0.5f, 0f),
                    new Vector3(-0.5f,  0.5f, 0f),
                };
                sharedQuad.normals = new[] { Vector3.back, Vector3.back, Vector3.back, Vector3.back };
                sharedQuad.uv = new[]
                {
                    new Vector2(0f, 0f),
                    new Vector2(1f, 0f),
                    new Vector2(1f, 1f),
                    new Vector2(0f, 1f),
                };
                sharedQuad.colors = new[] { Color.white, Color.white, Color.white, Color.white };
                sharedQuad.triangles = new[] { 0, 2, 1, 0, 3, 2 };
                sharedQuad.RecalculateBounds();
            }

            if (sharedMat != null) return true;
            var sh = ViewRuntimeUtils.ResolveShader("Vfx/BrunoKatakanaRef", "Fbt/BrunoKatakana", fallbackShaderName: null);
            if (sh == null) return false;

            var tex = Resources.Load<Texture2D>("Vfx/BrunoJojoKatakana");
            sharedMat = new Material(sh) { name = "BrunoKatakanaMat", hideFlags = HideFlags.HideAndDontSave };
            if (tex != null) sharedMat.SetTexture("_MainTex", tex);
            sharedMat.renderQueue = 3045;
            return true;
        }

        static void ResolvePalette(Palette palette, out Color top, out Color bot, out Color rim)
        {
            switch (palette)
            {
                case Palette.BrunoIndigo:
                    // Deep nocturnal ultramarine-indigo (menacing Stand pressure!)
                    top = new Color(0.14f, 0.16f, 0.78f, 1f);
                    bot = new Color(0.025f, 0.025f, 0.22f, 1f);
                    rim = new Color(0.84f, 0.90f, 1.08f, 1f);
                    break;
                case Palette.StickyCobalt:
                    // Rich electric Sticky Fingers sapphire-cobalt (punch barrage & impacts!)
                    top = new Color(0.11f, 0.34f, 0.94f, 1f);
                    bot = new Color(0.02f, 0.08f, 0.36f, 1f);
                    rim = new Color(0.88f, 0.95f, 1.10f, 1f);
                    break;
                case Palette.ZipperGold:
                    top = new Color(1.26f, 1.02f, 0.32f, 1f);
                    bot = new Color(0.82f, 0.38f, 0.04f, 1f);
                    rim = new Color(1.06f, 1.02f, 0.90f, 1f);
                    break;
                case Palette.MenacingPurple:
                    top = new Color(0.56f, 0.28f, 1.24f, 1f);
                    bot = new Color(0.14f, 0.04f, 0.54f, 1f);
                    rim = new Color(0.96f, 0.92f, 1.14f, 1f);
                    break;
                default: // BrunoDeepBlue — signature deep royal sapphire blue!
                    top = new Color(0.08f, 0.22f, 0.82f, 1f);
                    bot = new Color(0.015f, 0.04f, 0.24f, 1f);
                    rim = new Color(0.86f, 0.92f, 1.08f, 1f);
                    break;
            }
        }

        static Vector4 GlyphUvRect(Glyph g)
        {
            int idx = (int)g;
            int col = idx & 3;
            int rowFromTop = idx >> 2;
            return new Vector4(col * 0.25f, (1 - rowFromTop) * 0.5f, 0.25f, 0.5f);
        }

        /// <summary>Spawns one customized JoJo manga katakana billboard.</summary>
        public void SpawnGlyph(
            Glyph glyph,
            Vector3 worldPos,
            Vector3 velocity,
            Palette palette = Palette.BrunoDeepBlue,
            float size = 0.72f,
            float duration = 1.05f,
            float tiltDeg = -8f,
            float tremorAmp = 0.024f,
            float outerRimAlpha = 0.95f,
            float gravity = 0f,
            float drag = 1.4f,
            float startProgress = 0f,
            int ownerUnitId = -1)
        {
            if (!EnsureAssets()) return;
            var item = Acquire();
            ResolvePalette(palette, out item.ColorTop, out item.ColorBottom, out item.OuterRimColor);
            item.GlyphKind = glyph;
            item.Pos = worldPos;
            item.Vel = velocity;
            item.Gravity = gravity;
            item.Drag = drag;
            item.BaseScale = Mathf.Max(0.15f, size);
            item.TiltDeg = tiltDeg;
            item.SpinDegPerSec = (NextRand01() - 0.5f) * 14f;
            item.TremorAmp = tremorAmp;
            item.OuterRimAlpha = outerRimAlpha;
            item.Seed = NextRand01() * 100f;
            item.Duration = Mathf.Max(0.12f, duration);
            item.Elapsed = Mathf.Clamp01(startProgress) * item.Duration;
            item.Phase = item.Elapsed;
            item.OwnerUnitId = ownerUnitId;
            item.Active = true;
            item.Obj.SetActive(true);
        }

        /// <summary>Iconic floating deep royal-blue &amp; indigo ゴゴゴ menacing aura rising around Bruno / Stand (or custom palette).</summary>
        public void SpawnMenacingAura(Vector3 center, float radius = 0.85f, int count = 4, float scale = 1f, Palette? paletteOverride = null, int ownerUnitId = -1)
        {
            for (int i = 0; i < count; i++)
            {
                float ang = (i / (float)Mathf.Max(1, count)) * Mathf.PI * 2f + NextRand01() * 0.8f;
                float r = radius * (0.55f + 0.45f * NextRand01());
                Vector3 pos = center + new Vector3(Mathf.Cos(ang) * r, 0.45f + NextRand01() * 1.45f, Mathf.Sin(ang) * r);
                Vector3 vel = new Vector3(Mathf.Cos(ang) * 0.18f, 0.55f + NextRand01() * 0.35f, Mathf.Sin(ang) * 0.18f);
                float sz = (0.56f + NextRand01() * 0.34f) * scale;
                float tilt = -14f + NextRand01() * 24f;
                Palette pal = paletteOverride ?? ((i & 1) == 0 ? Palette.BrunoDeepBlue : Palette.BrunoIndigo);
                SpawnGlyph(Glyph.Go, pos, vel,
                    palette: pal,
                    size: sz, duration: 1.25f + NextRand01() * 0.45f, tiltDeg: tilt,
                    tremorAmp: 0.026f * scale, outerRimAlpha: (i % 3) == 0 ? 0f : 0.95f,
                    gravity: 0f, drag: 0.8f, ownerUnitId: ownerUnitId);
            }
        }

        /// <summary>Rapid-fire ア・リ (ARI ARI ARI!) deep sapphire-blue katakana bursting off Sticky Fingers' punch flurry.</summary>
        public void SpawnAriBarrage(Vector3 origin, Vector3 forward, int count = 4, float scale = 1f)
        {
            Vector3 fwd = forward.sqrMagnitude > 1e-5f ? forward.normalized : Vector3.forward;
            Vector3 right = Vector3.Cross(Vector3.up, fwd).normalized;
            for (int i = 0; i < count; i++)
            {
                Glyph g = (i & 1) == 0 ? Glyph.A : Glyph.Ri;
                float side = (i & 1) == 0 ? -1f : 1f;
                Vector3 pos = origin + fwd * (0.35f + NextRand01() * 0.75f)
                    + right * (side * (0.35f + NextRand01() * 0.55f))
                    + Vector3.up * (0.75f + NextRand01() * 0.95f);
                Vector3 vel = (fwd * 1.25f + right * (side * 1.45f) + Vector3.up * (0.85f + NextRand01() * 0.75f)) * scale;
                Palette pal = (i % 3) == 0 ? Palette.BrunoIndigo : ((i & 1) == 0 ? Palette.BrunoDeepBlue : Palette.StickyCobalt);
                SpawnGlyph(g, pos, vel, pal,
                    size: (0.58f + NextRand01() * 0.28f) * scale,
                    duration: 0.58f + NextRand01() * 0.22f,
                    tiltDeg: -side * (8f + NextRand01() * 14f),
                    tremorAmp: 0.032f * scale, outerRimAlpha: 0.98f,
                    gravity: 0.6f, drag: 3.0f);
            }
        }

        /// <summary>Snappy deep-blue/gold ジ・ズ・ッ katakana popping along an opening zipper or dash.</summary>
        public void SpawnZipperCue(Vector3 worldPos, Vector3 seamDirection, int count = 2, float scale = 1f)
        {
            Vector3 dir = seamDirection.sqrMagnitude > 1e-5f ? seamDirection.normalized : Vector3.forward;
            Vector3 right = Vector3.Cross(Vector3.up, dir);
            if (right.sqrMagnitude < 1e-5f) right = Vector3.right;
            right.Normalize();
            Glyph[] seq = { Glyph.Ji, Glyph.Zu, Glyph.Tsu };
            for (int i = 0; i < count; i++)
            {
                float side = (i & 1) == 0 ? 1f : -1f;
                Glyph g = seq[i % seq.Length];
                Vector3 pos = worldPos + right * (side * 0.32f * scale) + Vector3.up * (0.32f + i * 0.26f) * scale;
                Vector3 vel = (right * (side * 0.95f) + Vector3.up * (1.15f + NextRand01() * 0.45f) - dir * 0.35f) * scale;
                Palette pal = g == Glyph.Tsu ? Palette.StickyCobalt : Palette.BrunoDeepBlue;
                SpawnGlyph(g, pos, vel, pal,
                    size: (g == Glyph.Tsu ? 0.46f : 0.64f) * scale,
                    duration: 0.72f + NextRand01() * 0.20f,
                    tiltDeg: -side * 12f, tremorAmp: 0.024f * scale,
                    outerRimAlpha: 0.96f, gravity: 0.35f, drag: 2.2f);
            }
        }

        /// <summary>Bold deep royal-blue ド・ゴ・バ impact burst on heavy hits, slams, Stand summon, or Arrivederci!</summary>
        public void SpawnImpactBurst(Vector3 worldPos, bool heavy = true, float scale = 1f)
        {
            Glyph[] seq = heavy ? new[] { Glyph.Do, Glyph.Go, Glyph.Ba } : new[] { Glyph.Do, Glyph.Tsu };
            for (int i = 0; i < seq.Length; i++)
            {
                float ang = (i / (float)seq.Length) * Mathf.PI * 2f + 0.45f;
                Vector3 radial = new Vector3(Mathf.Cos(ang), 0.55f + i * 0.22f, Mathf.Sin(ang));
                Vector3 pos = worldPos + radial * (0.48f * scale);
                Vector3 vel = radial * ((heavy ? 1.85f : 1.25f) * scale);
                Palette pal = i == 0 ? Palette.BrunoDeepBlue : (i == 1 ? Palette.BrunoIndigo : Palette.StickyCobalt);
                SpawnGlyph(seq[i], pos, vel, pal,
                    size: (heavy ? 0.88f - i * 0.10f : 0.65f) * scale,
                    duration: heavy ? 0.92f : 0.62f,
                    tiltDeg: (i == 0 ? -12f : 10f), tremorAmp: (heavy ? 0.036f : 0.022f) * scale,
                    outerRimAlpha: 1.0f, gravity: 0.4f, drag: 2.6f);
            }
        }

        public void Step(float dt, Camera cameraForBillboards = null)
        {
            if (dt < 0f) dt = 0f;
            var cam = cameraForBillboards != null ? cameraForBillboards : Camera.main;
            Quaternion camRot = cam != null ? cam.transform.rotation : Quaternion.identity;

            for (int i = 0; i < pool.Count; i++)
            {
                var item = pool[i];
                if (!item.Active) continue;
                item.Elapsed += dt;
                item.Phase += dt;
                if (item.Elapsed >= item.Duration)
                {
                    item.Active = false;
                    item.OwnerUnitId = -1;
                    item.Obj.SetActive(false);
                    continue;
                }

                float p = Mathf.Clamp01(item.Elapsed / item.Duration);
                item.Pos += item.Vel * dt;
                item.Vel *= Mathf.Exp(-item.Drag * dt);
                item.Vel.y -= item.Gravity * dt;
                item.TiltDeg += item.SpinDegPerSec * dt;

                // Snappy manga pop-in overshoot (0 -> 1.24 -> 1.0) + gentle swell at fade-out!
                float popScale;
                if (p < 0.14f)
                {
                    float u = p / 0.14f;
                    popScale = Mathf.Lerp(0.18f, 1.24f, 1f - (1f - u) * (1f - u));
                }
                else if (p < 0.28f)
                {
                    float u = (p - 0.14f) / 0.14f;
                    popScale = Mathf.Lerp(1.24f, 1.0f, u * u * (3f - 2f * u));
                }
                else
                {
                    popScale = 1.0f + (p - 0.28f) * 0.16f;
                }

                float alpha = p < 0.07f ? (p / 0.07f) : (p > 0.72f ? Mathf.Clamp01(1f - (p - 0.72f) / 0.28f) : 1f);
                float sz = item.BaseScale * popScale;

                item.Obj.transform.SetPositionAndRotation(item.Pos, camRot * Quaternion.Euler(0f, 0f, item.TiltDeg));
                item.Obj.transform.localScale = new Vector3(sz, sz, 1f);

                item.Block.SetColor(IdColorTop, item.ColorTop);
                item.Block.SetColor(IdColorBottom, item.ColorBottom);
                item.Block.SetColor(IdOuterRimColor, item.OuterRimColor);
                item.Block.SetFloat(IdOuterRimAlpha, item.OuterRimAlpha);
                item.Block.SetVector(IdGlyphRect, GlyphUvRect(item.GlyphKind));
                item.Block.SetFloat(IdTremorAmp, item.TremorAmp / Mathf.Max(0.25f, sz));
                item.Block.SetFloat(IdPhase, item.Phase);
                item.Block.SetFloat(IdSeed, item.Seed);
                item.Block.SetFloat(IdAlpha, alpha);
                item.Block.SetFloat(IdProgress, p);
                item.Renderer.SetPropertyBlock(item.Block);
            }
        }

        public void HideOwner(int ownerUnitId)
        {
            if (ownerUnitId < 0) return;
            for (int i = 0; i < pool.Count; i++)
            {
                var item = pool[i];
                if (!item.Active || item.OwnerUnitId != ownerUnitId) continue;
                item.Active = false;
                item.OwnerUnitId = -1;
                if (item.Obj != null) item.Obj.SetActive(false);
            }
        }

        public void HideAll()
        {
            for (int i = 0; i < pool.Count; i++)
            {
                var item = pool[i];
                if (!item.Active) continue;
                item.Active = false;
                item.OwnerUnitId = -1;
                if (item.Obj != null) item.Obj.SetActive(false);
            }
        }

        public void Clear()
        {
            for (int i = 0; i < pool.Count; i++)
                ViewRuntimeUtils.DestroySafe(pool[i].Obj);
            pool.Clear();
        }

        public void Dispose() => Clear();

        ActiveGlyph Acquire()
        {
            for (int i = 0; i < pool.Count; i++)
                if (!pool[i].Active) return pool[i];
            var go = new GameObject("BrunoKatakanaGlyph");
            if (parentRoot != null) go.transform.SetParent(parentRoot, false);
            go.AddComponent<MeshFilter>().sharedMesh = sharedQuad;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = sharedMat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            var g = new ActiveGlyph { Obj = go, Renderer = mr };
            pool.Add(g);
            return g;
        }

        float NextRand01()
        {
            rngState ^= rngState << 13;
            rngState ^= rngState >> 17;
            rngState ^= rngState << 5;
            return (rngState & 0x00FFFFFFu) / 16777216f;
        }
    }
}
