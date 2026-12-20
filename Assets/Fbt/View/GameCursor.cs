using UnityEngine;

namespace Fbt.View
{
    internal enum CursorState : byte
    {
        Default = 0,
        HoverEnemy = 1,
        HoverAlly = 2,
        AttackMove = 3,
        CastTarget = 4,
        CastTargetEnemy = 5,
    }

    /// <summary>
    /// Hardware OS cursor manager with 4x-supersampled procedural 32x32 MOBA cursors.
    /// Zero input lag (<see cref="CursorMode.Auto"/>), crisp obsidian outlines for readability
    /// over both bright VFX and dark Fuyuki shadows, and automatic restore on disable.
    /// </summary>
    internal static class GameCursor
    {
        internal const int Size = 32;
        const int Supersample = 4;
        const int StateCount = 6;

        static readonly Vector2 PointerHotspot = new Vector2(2f, 2f);
        static readonly Vector2 ReticleHotspot = new Vector2(16f, 16f);

        // Strictly symmetric MOBA spear-pointer along the 45-degree diagonal (y = x):
        // every right vertex (x, y) mirrors to (y, x), stem edges run parallel to 45 deg,
        // and the bevel ridge splits dead-center along y = x with zero pixel wobble.
        static readonly Vector2 PointerTip = new Vector2(2.5f, 2.5f);
        static readonly Vector2 PointerAxis = new Vector2(0.70710678f, 0.70710678f);
        static readonly Vector2 PointerPerp = new Vector2(-0.70710678f, 0.70710678f);

        static Vector2 LocalToPointer(float along, float across) =>
            PointerTip + PointerAxis * along + PointerPerp * across;

        static readonly Vector2[] PointerPoly =
        {
            LocalToPointer( 0.0f,  0.0f),  // Tip
            LocalToPointer(22.0f, -9.0f),  // Upper-right blade wing
            LocalToPointer(17.8f, -2.35f), // Upper-right swept notch
            LocalToPointer(28.2f, -2.35f), // Stem right end (parallel to axis)
            LocalToPointer(28.2f,  2.35f), // Stem left end (perpendicular cap)
            LocalToPointer(17.8f,  2.35f), // Lower-left swept notch
            LocalToPointer(22.0f,  9.0f),  // Lower-left blade wing
        };

        static Texture2D[] textures;
        internal const int CopySpacing = Size * 2;
        const int CopySide = CopySpacing + Size;
        static readonly Color[][] sourcePixels = new Color[StateCount][];
        static Color[] copyPixels;
        static Texture2D composite;
        static int compositeKey = -1;
        static int appliedState = -1;
#if UNITY_EDITOR
        static bool reloadHooked;
        static void DisposeEditorTextures()
        {
            appliedState = -1;
            compositeKey = -1;
            if (composite != null) Object.DestroyImmediate(composite);
            System.Array.Clear(sourcePixels, 0, sourcePixels.Length);
            if (textures == null) return;
            for (int i = 0; i < textures.Length; i++)
                if (textures[i] != null) Object.DestroyImmediate(textures[i]);
            textures = null;
        }
#endif

        internal static CursorState ResolveState(
            bool overWorld,
            bool lobbyBlocking,
            bool attackArmed,
            bool abilityOrItemArmed,
            bool hasHoveredUnit,
            bool hoveredIsEnemy)
        {
            if (lobbyBlocking || !overWorld) return CursorState.Default;
            if (attackArmed) return CursorState.AttackMove;
            if (abilityOrItemArmed)
                return hasHoveredUnit && hoveredIsEnemy ? CursorState.CastTargetEnemy : CursorState.CastTarget;
            if (hasHoveredUnit)
                return hoveredIsEnemy ? CursorState.HoverEnemy : CursorState.HoverAlly;
            return CursorState.Default;
        }

        internal static void Apply(CursorState state)
        {
            int idx = (int)state;
            if (idx < 0 || idx >= StateCount) idx = 0;
            if (appliedState == idx && textures != null && textures[idx] != null) return;
            EnsureTextures();
            appliedState = idx;
            compositeKey = -1;
            Cursor.SetCursor(textures[idx], Hotspot(idx), CursorMode.Auto);
        }

        static Vector2 Hotspot(int state) => state >= (int)CursorState.AttackMove ? ReticleHotspot : PointerHotspot;

        internal static void ApplyCopies(CursorIllusions layout)
        {
            int key = layout.LiveIndex;
            for (int i = 0; i < CursorIllusions.Count; i++)
                key = key * StateCount + (int)layout.States[i];
            if (key == compositeKey && composite != null) return;

            // Reuse a single four-pointer texture. Only the live hotspot participates in input.
            EnsureTextures();
            copyPixels ??= new Color[CopySide * CopySide];
            for (int i = 0; i < CursorIllusions.Count; i++)
            {
                int state = (int)layout.States[i];
                var original = sourcePixels[state] ??= textures[state].GetPixels();
                var corner = CursorIllusions.Corner(i);
                int start = (CopySpacing - (int)corner.y) * CopySide + (int)corner.x;
                for (int row = 0; row < Size; row++)
                    System.Array.Copy(original, row * Size, copyPixels, start + row * CopySide, Size);
            }
            if (composite == null)
                composite = CreateCursorTexture(copyPixels, CopySide);
            else
            {
                composite.SetPixels(copyPixels);
                composite.Apply(false, false);
            }
            appliedState = -1;
            compositeKey = key;
            var hotspot = Hotspot((int)layout.States[layout.LiveIndex]) + CursorIllusions.Corner(layout.LiveIndex);
            Cursor.SetCursor(composite, hotspot, CursorMode.ForceSoftware);
        }

        internal static void Reset()
        {
            appliedState = -1;
            compositeKey = -1;
            Cursor.SetCursor(null, Vector2.zero, CursorMode.Auto);
        }

        internal static Texture2D GetTexture(CursorState state)
        {
            EnsureTextures();
            int idx = Mathf.Clamp((int)state, 0, StateCount - 1);
            return textures[idx];
        }

        static void EnsureTextures()
        {
            if (textures != null && textures[0] != null) return;
#if UNITY_EDITOR
            if (!reloadHooked)
            {
                reloadHooked = true;
                UnityEditor.AssemblyReloadEvents.beforeAssemblyReload += DisposeEditorTextures;
            }
#endif
            textures = new Texture2D[StateCount];

            // Default: Fate ivory-gold metallic gauntlet pointer.
            textures[(int)CursorState.Default] = BuildPointer(
                lightFace: new Color(0.99f, 0.94f, 0.76f, 1f),
                darkFace: new Color(0.82f, 0.64f, 0.28f, 1f),
                rimHighlight: new Color(1.00f, 0.99f, 0.90f, 1f),
                border: new Color(0.04f, 0.05f, 0.08f, 1f));

            // HoverEnemy: crimson combat pointer.
            textures[(int)CursorState.HoverEnemy] = BuildPointer(
                lightFace: new Color(1.00f, 0.42f, 0.36f, 1f),
                darkFace: new Color(0.76f, 0.13f, 0.15f, 1f),
                rimHighlight: new Color(1.00f, 0.82f, 0.76f, 1f),
                border: new Color(0.08f, 0.02f, 0.03f, 1f));

            // HoverAlly: emerald friendly pointer.
            textures[(int)CursorState.HoverAlly] = BuildPointer(
                lightFace: new Color(0.44f, 0.98f, 0.56f, 1f),
                darkFace: new Color(0.13f, 0.62f, 0.27f, 1f),
                rimHighlight: new Color(0.84f, 1.00f, 0.88f, 1f),
                border: new Color(0.02f, 0.08f, 0.04f, 1f));

            // AttackMove: crisp crimson tactical crosshair.
            textures[(int)CursorState.AttackMove] = BuildReticle(
                primary: new Color(1.00f, 0.26f, 0.22f, 1f),
                centerDot: new Color(1.00f, 0.86f, 0.80f, 1f),
                border: new Color(0.06f, 0.03f, 0.04f, 1f),
                diagonalAccent: false);

            // CastTarget: crisp cyan-gold targeting reticle.
            textures[(int)CursorState.CastTarget] = BuildReticle(
                primary: new Color(0.36f, 0.86f, 1.00f, 1f),
                centerDot: new Color(0.98f, 0.86f, 0.44f, 1f),
                border: new Color(0.04f, 0.06f, 0.10f, 1f),
                diagonalAccent: false);

            // CastTargetEnemy: locked-on crimson-gold reticle.
            textures[(int)CursorState.CastTargetEnemy] = BuildReticle(
                primary: new Color(1.00f, 0.28f, 0.22f, 1f),
                centerDot: new Color(1.00f, 0.90f, 0.45f, 1f),
                border: new Color(0.08f, 0.02f, 0.03f, 1f),
                diagonalAccent: true);
        }

        static Texture2D BuildPointer(Color lightFace, Color darkFace, Color rimHighlight, Color border)
        {
            var pixels = new Color[Size * Size];

            for (int y = 0; y < Size; y++)
            {
                int row = (Size - 1 - y) * Size;
                for (int x = 0; x < Size; x++)
                {
                    Color acc = Color.clear;
                    for (int sy = 0; sy < Supersample; sy++)
                    {
                        float py = y + (sy + 0.5f) / Supersample;
                        for (int sx = 0; sx < Supersample; sx++)
                        {
                            float px = x + (sx + 0.5f) / Supersample;
                            var pt = new Vector2(px, py);
                            float d = SignedDistancePolygon(pt, PointerPoly);
                            Color sample = Color.clear;

                            // Crisp obsidian outline with no muddy halo.
                            if (d <= 1.25f)
                            {
                                float oa = Mathf.Clamp01((1.25f - d) * 3.0f);
                                sample = BlendOver(sample, new Color(border.r, border.g, border.b, oa));
                            }

                            // Strictly symmetric two-tone beveled interior along the center axis.
                            if (d <= 0.0f)
                            {
                                var rel = pt - PointerTip;
                                float along = Vector2.Dot(rel, PointerAxis);
                                float across = Vector2.Dot(rel, PointerPerp);
                                float grad = Mathf.Clamp01(along / 28f);
                                Color face = across >= 0f ? darkFace : lightFace;
                                face = Color.Lerp(face, darkFace * 0.85f, grad * 0.24f);
                                if (d > -0.95f)
                                    face = Color.Lerp(face, rimHighlight, across < 0f ? 0.50f : 0.18f);
                                face.a = Mathf.Clamp01(-d * 3.0f);
                                sample = BlendOver(sample, face);
                            }

                            acc += sample;
                        }
                    }
                    pixels[row + x] = acc / (Supersample * Supersample);
                }
            }

            return CreateCursorTexture(pixels);
        }

        static Texture2D BuildReticle(Color primary, Color centerDot, Color border, bool diagonalAccent)
        {
            var pixels = new Color[Size * Size];
            var center = new Vector2(16f, 16f);

            for (int y = 0; y < Size; y++)
            {
                int row = (Size - 1 - y) * Size;
                for (int x = 0; x < Size; x++)
                {
                    Color acc = Color.clear;
                    for (int sy = 0; sy < Supersample; sy++)
                    {
                        float py = y + (sy + 0.5f) / Supersample;
                        for (int sx = 0; sx < Supersample; sx++)
                        {
                            float px = x + (sx + 0.5f) / Supersample;
                            var rel = new Vector2(px, py) - center;
                            float r = rel.magnitude;
                            float ax = Mathf.Abs(rel.x);
                            float ay = Mathf.Abs(rel.y);

                            // Ring + 4 cardinal ticks + optional diagonal brackets.
                            float dRing = Mathf.Abs(r - 10.2f) - 1.05f;
                            float dTickH = BoxSdf(new Vector2(ax - 9.8f, ay), new Vector2(4.2f, 1.05f));
                            float dTickV = BoxSdf(new Vector2(ax, ay - 9.8f), new Vector2(1.05f, 4.2f));
                            float dShape = Mathf.Min(dRing, Mathf.Min(dTickH, dTickV));

                            if (diagonalAccent)
                            {
                                float rotX = Mathf.Abs(rel.x * 0.70710678f + rel.y * 0.70710678f);
                                float rotY = Mathf.Abs(-rel.x * 0.70710678f + rel.y * 0.70710678f);
                                float dDiagA = BoxSdf(new Vector2(rotX - 11.4f, rotY), new Vector2(2.6f, 0.95f));
                                float dDiagB = BoxSdf(new Vector2(rotX, rotY - 11.4f), new Vector2(0.95f, 2.6f));
                                dShape = Mathf.Min(dShape, Mathf.Min(dDiagA, dDiagB));
                            }

                            float dDot = r - 2.15f;
                            float dAll = Mathf.Min(dShape, dDot);

                            Color sample = Color.clear;
                            if (dAll <= 1.35f)
                            {
                                float oa = Mathf.Clamp01((1.35f - dAll) * 2.2f);
                                sample = BlendOver(sample, new Color(border.r, border.g, border.b, oa));
                            }
                            if (dShape <= 0f)
                            {
                                float fa = Mathf.Clamp01(-dShape * 2.6f);
                                sample = BlendOver(sample, new Color(primary.r, primary.g, primary.b, fa));
                            }
                            if (dDot <= 0f)
                            {
                                float da = Mathf.Clamp01(-dDot * 2.6f);
                                sample = BlendOver(sample, new Color(centerDot.r, centerDot.g, centerDot.b, da));
                            }

                            acc += sample;
                        }
                    }
                    pixels[row + x] = acc / (Supersample * Supersample);
                }
            }

            return CreateCursorTexture(pixels);
        }

        static Texture2D CreateCursorTexture(Color[] pixels, int side = Size)
        {
            var tex = new Texture2D(side, side, TextureFormat.RGBA32, mipChain: false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.HideAndDontSave,
            };
            tex.SetPixels(pixels);
            tex.Apply(updateMipmaps: false, makeNoLongerReadable: false);
            return tex;
        }

        static Color BlendOver(Color dst, Color src)
        {
            float outA = src.a + dst.a * (1f - src.a);
            if (outA <= 0.0001f) return Color.clear;
            float inv = 1f / outA;
            return new Color(
                (src.r * src.a + dst.r * dst.a * (1f - src.a)) * inv,
                (src.g * src.a + dst.g * dst.a * (1f - src.a)) * inv,
                (src.b * src.a + dst.b * dst.a * (1f - src.a)) * inv,
                outA);
        }

        static float BoxSdf(Vector2 p, Vector2 halfSize)
        {
            var q = new Vector2(Mathf.Abs(p.x) - halfSize.x, Mathf.Abs(p.y) - halfSize.y);
            var outside = new Vector2(Mathf.Max(q.x, 0f), Mathf.Max(q.y, 0f));
            return outside.magnitude + Mathf.Min(Mathf.Max(q.x, q.y), 0f);
        }

        static float SignedDistancePolygon(Vector2 p, Vector2[] poly)
        {
            float minDistSq = float.MaxValue;
            bool inside = false;
            int n = poly.Length;
            for (int i = 0, j = n - 1; i < n; j = i++)
            {
                var a = poly[j];
                var b = poly[i];
                var ab = b - a;
                float lenSq = ab.sqrMagnitude;
                float t = lenSq > 1e-6f ? Mathf.Clamp01(Vector2.Dot(p - a, ab) / lenSq) : 0f;
                float distSq = (p - (a + ab * t)).sqrMagnitude;
                if (distSq < minDistSq) minDistSq = distSq;

                bool cond = (a.y > p.y) != (b.y > p.y)
                    && p.x < (b.x - a.x) * (p.y - a.y) / (b.y - a.y + 1e-9f) + a.x;
                if (cond) inside = !inside;
            }
            float dist = Mathf.Sqrt(minDistSq);
            return inside ? -dist : dist;
        }
    }
}
