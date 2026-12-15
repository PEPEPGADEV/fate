using System;
using System.Collections.Generic;
using Fbt.Core;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Fbt.View
{
    /// <summary>
    /// Purely cosmetic Round 8 &amp; 16 Duel spectator tomato throws from the cavern stands:
    /// arcs a tumbling 3D ripe red tomato (glossy body + green star calyx) from the thrower's
    /// team stands onto the clicked arena spot, bursting into flying juice droplets and a
    /// glossy crimson tomato-with-seeds floor splat decal. Zero gameplay/collision/clash effect.
    /// </summary>
    internal static class DuelTomatoView
    {
        const int MaxActiveTomatoes = 32;
        const int MaxActiveSplats = 48;
        const int MaxActiveDroplets = 128;
        const int DropletsPerImpact = 12;
        const float SplatHoldDuration = 5.0f;
        const float SplatFadeDuration = 2.0f;
        const float SplatTotalDuration = SplatHoldDuration + SplatFadeDuration;
        const float DropletLifetime = 0.42f;
        const float DirectHitVisualRadiusSq = 1.15f * 1.15f;

        sealed class FlyingTomato
        {
            public GameObject Root;
            public Vector3 Start;
            public Vector3 End;
            public float ArcHeight;
            public float Elapsed;
            public float Duration;
            public Vector3 SpinAxis;
            public float SpinSpeed;
            public uint Seed;
            public int ThrowerUnitId;
            public UnitViews Views;
        }

        sealed class GroundSplat
        {
            public GameObject Go;
            public Material Mat;
            public float TargetScale;
            public float Elapsed;
        }

        sealed class JuiceDroplet
        {
            public GameObject Go;
            public Vector3 Vel;
            public float BaseScale;
            public float Elapsed;
            public float Duration;
        }

        static readonly List<FlyingTomato> flying = new List<FlyingTomato>(16);
        static readonly List<GroundSplat> splats = new List<GroundSplat>(24);
        static readonly List<JuiceDroplet> droplets = new List<JuiceDroplet>(48);

        static Material sharedTomatoMat;
        static Material sharedStemMat;
        static Material sharedDropletMat;
        static Texture2D sharedSplatTex;
        static Shader sharedSpriteShader;

        internal static void SpawnThrow(UnitViews views, Unit thrower, SimEvent ev)
        {
            EnsureSharedAssets();

            while (flying.Count >= MaxActiveTomatoes)
                RemoveFlyingAt(0);

            Vector3 endPos = WorldScale.ToWorld(ev.Position);
            endPos.y = WorldScale.GroundY(endPos.x, endPos.z) + 0.18f;

            uint seed = unchecked(ev.Id * 2654435761u ^ (uint)(ev.UnitId + 17) * 1013904223u);
            int team = thrower != null ? thrower.Team : (int)(seed & 1u);
            float randA = Hash01(seed ^ 0x13579BDFu);
            float randB = Hash01(seed ^ 0x2468ACE1u);
            float randC = Hash01(seed ^ 0x9E3779B9u);

            // Launch from the elevated cavern stands on the thrower's team side (Team 0 = West, Team 1 = East).
            float baseAngle = team == 1 ? 0f : Mathf.PI;
            float spread = (randA * 2f - 1f) * (50f * Mathf.Deg2Rad);
            float angle = baseAngle + spread;
            float dist = Mathf.Lerp(18.5f, 24.5f, randB);
            Vector3 startPos = new Vector3(
                endPos.x + Mathf.Cos(angle) * dist,
                endPos.y + Mathf.Lerp(7.2f, 9.0f, randC),
                endPos.z + Mathf.Sin(angle) * dist);

            var root = BuildTomatoVisual();
            root.transform.position = startPos;
            root.transform.rotation = Quaternion.Euler(randA * 360f, randB * 360f, randC * 360f);

            Vector3 spinAxis = new Vector3(randA - 0.5f, randB - 0.5f, randC - 0.5f);
            if (spinAxis.sqrMagnitude < 1e-4f) spinAxis = Vector3.right;
            spinAxis.Normalize();

            flying.Add(new FlyingTomato
            {
                Root = root,
                Start = startPos,
                End = endPos,
                ArcHeight = Mathf.Lerp(4.4f, 5.8f, randC),
                Elapsed = 0f,
                Duration = Mathf.Lerp(0.56f, 0.68f, randB),
                SpinAxis = spinAxis,
                SpinSpeed = Mathf.Lerp(460f, 680f, randA),
                Seed = seed,
                ThrowerUnitId = thrower != null ? thrower.Id : -1,
                Views = views,
            });
        }

        internal static void Update(Simulation world, float dt)
        {
            if (dt <= 0f) return;

            for (int i = flying.Count - 1; i >= 0; i--)
            {
                var f = flying[i];
                f.Elapsed += dt;
                float u = Mathf.Clamp01(f.Elapsed / Mathf.Max(0.01f, f.Duration));
                if (f.Root != null)
                {
                    Vector3 pos = Vector3.Lerp(f.Start, f.End, u);
                    pos.y += 4f * f.ArcHeight * u * (1f - u);
                    f.Root.transform.position = pos;
                    f.Root.transform.Rotate(f.SpinAxis, f.SpinSpeed * dt, Space.World);
                }

                if (u >= 1f)
                {
                    TriggerImpact(world, f);
                    RemoveFlyingAt(i);
                }
            }

            for (int i = droplets.Count - 1; i >= 0; i--)
            {
                var d = droplets[i];
                d.Elapsed += dt;
                if (d.Elapsed >= d.Duration || d.Go == null)
                {
                    if (d.Go != null) Object.Destroy(d.Go);
                    droplets.RemoveAt(i);
                    continue;
                }
                d.Vel.y -= 15.5f * dt;
                Vector3 nextPos = d.Go.transform.position + d.Vel * dt;
                float floorY = WorldScale.GroundY(nextPos.x, nextPos.z) + 0.04f;
                if (nextPos.y < floorY)
                {
                    nextPos.y = floorY;
                    d.Vel.x *= 0.45f;
                    d.Vel.z *= 0.45f;
                    d.Vel.y = 0f;
                }
                d.Go.transform.position = nextPos;
                float remain = 1f - Mathf.Clamp01(d.Elapsed / d.Duration);
                float sc = d.BaseScale * Mathf.Sqrt(remain);
                d.Go.transform.localScale = new Vector3(sc, sc, sc);
            }

            for (int i = splats.Count - 1; i >= 0; i--)
            {
                var s = splats[i];
                s.Elapsed += dt;
                if (s.Elapsed >= SplatTotalDuration || s.Go == null)
                {
                    DestroySplatAt(i);
                    continue;
                }
                float pop;
                if (s.Elapsed < 0.07f)
                    pop = Mathf.Lerp(0.32f, 1.12f, s.Elapsed / 0.07f);
                else if (s.Elapsed < 0.14f)
                    pop = Mathf.Lerp(1.12f, 1.00f, (s.Elapsed - 0.07f) / 0.07f);
                else
                    pop = 1.00f;
                float sc = s.TargetScale * pop;
                s.Go.transform.localScale = new Vector3(sc, sc, 1f);

                if (s.Elapsed > SplatHoldDuration && s.Mat != null)
                {
                    float alpha = 1f - Mathf.Clamp01((s.Elapsed - SplatHoldDuration) / SplatFadeDuration);
                    s.Mat.color = new Color(1f, 1f, 1f, alpha);
                }
            }
        }

        static void TriggerImpact(Simulation world, FlyingTomato f)
        {
            Vector3 groundPos = f.End;
            groundPos.y = WorldScale.GroundY(groundPos.x, groundPos.z);

            // Purely visual direct-hit check: if a duelist happens to stand right under impact,
            // burst juice droplets at chest/face height in addition to the floor splat.
            Vector3 burstOrigin = groundPos + Vector3.up * 0.22f;
            if (world != null && f.Views != null && world.Rounds.Duel.IsActive)
            {
                int d0 = world.Rounds.Duel.Duelist0Id;
                int d1 = world.Rounds.Duel.Duelist1Id;
                if (TryMatchDuelistHit(f.Views, d0, groundPos, out Vector3 hitPos)
                    || TryMatchDuelistHit(f.Views, d1, groundPos, out hitPos))
                {
                    burstOrigin = hitPos + Vector3.up * 1.05f;
                }
            }

            string clip = (f.Seed & 1u) == 0u ? "Items/Squash/plant" : "Items/Squash/plant2";
            f.Views?.PlayPositionalSound(clip, groundPos, 1f, f.ThrowerUnitId, volumeScale: 0.78f, minDist: 28f, maxDist: 120f);

            SpawnSplatDecal(groundPos, f.Seed);
            SpawnJuiceDroplets(burstOrigin, f.Seed);
        }

        static bool TryMatchDuelistHit(UnitViews views, int unitId, Vector3 impactGround, out Vector3 duelistWorldPos)
        {
            duelistWorldPos = default;
            if (unitId < 0) return false;
            var tr = views.Drawn(unitId, out _);
            if (tr == null) return false;
            Vector3 p = tr.position;
            float dx = p.x - impactGround.x;
            float dz = p.z - impactGround.z;
            if (dx * dx + dz * dz <= DirectHitVisualRadiusSq)
            {
                duelistWorldPos = p;
                return true;
            }
            return false;
        }

        static void SpawnSplatDecal(Vector3 groundPos, uint seed)
        {
            if (sharedSpriteShader == null || sharedSplatTex == null) return;
            while (splats.Count >= MaxActiveSplats)
                DestroySplatAt(0);

            var mat = new Material(sharedSpriteShader)
            {
                name = "DuelTomatoSplatMat",
                hideFlags = HideFlags.DontSave,
                mainTexture = sharedSplatTex,
                color = Color.white,
                renderQueue = 2990,
            };

            var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quad.name = "DuelTomatoSplat";
            quad.hideFlags = HideFlags.DontSave;
            if (quad.TryGetComponent<Collider>(out var col)) Object.Destroy(col);
            if (quad.TryGetComponent<MeshRenderer>(out var mr))
            {
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                mr.receiveShadows = false;
                mr.sharedMaterial = mat;
            }

            float yaw = Hash01(seed ^ 0x517CC1B7u) * 360f;
            float size = Mathf.Lerp(1.45f, 1.85f, Hash01(seed ^ 0xA24BAED5u));
            quad.transform.position = new Vector3(groundPos.x, groundPos.y + 0.045f + (splats.Count % 5) * 0.002f, groundPos.z);
            quad.transform.rotation = Quaternion.Euler(90f, yaw, 0f);
            quad.transform.localScale = new Vector3(size * 0.35f, size * 0.35f, 1f);

            splats.Add(new GroundSplat
            {
                Go = quad,
                Mat = mat,
                TargetScale = size,
                Elapsed = 0f,
            });
        }

        static void SpawnJuiceDroplets(Vector3 origin, uint seed)
        {
            if (sharedDropletMat == null) return;
            for (int i = 0; i < DropletsPerImpact; i++)
            {
                while (droplets.Count >= MaxActiveDroplets)
                {
                    if (droplets[0].Go != null) Object.Destroy(droplets[0].Go);
                    droplets.RemoveAt(0);
                }

                uint s = unchecked(seed ^ (uint)(i + 1) * 0x9E3779B1u);
                float ang = (i / (float)DropletsPerImpact) * (Mathf.PI * 2f) + (Hash01(s) - 0.5f) * 0.45f;
                float spd = Mathf.Lerp(1.8f, 4.6f, Hash01(s ^ 0x7F4A7C15u));
                float up = Mathf.Lerp(2.4f, 5.4f, Hash01(s ^ 0xD1B54A35u));
                float sc = Mathf.Lerp(0.065f, 0.125f, Hash01(s ^ 0xBF58476Du));

                var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                go.name = "DuelTomatoDroplet";
                go.hideFlags = HideFlags.DontSave;
                if (go.TryGetComponent<Collider>(out var col)) Object.Destroy(col);
                if (go.TryGetComponent<MeshRenderer>(out var mr))
                {
                    mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    mr.receiveShadows = false;
                    mr.sharedMaterial = sharedDropletMat;
                }
                go.transform.position = origin;
                go.transform.localScale = new Vector3(sc, sc, sc);

                droplets.Add(new JuiceDroplet
                {
                    Go = go,
                    Vel = new Vector3(Mathf.Cos(ang) * spd, up, Mathf.Sin(ang) * spd),
                    BaseScale = sc,
                    Elapsed = 0f,
                    Duration = DropletLifetime * Mathf.Lerp(0.75f, 1.15f, Hash01(s ^ 0x94D049BBu)),
                });
            }
        }

        static GameObject BuildTomatoVisual()
        {
            var root = new GameObject("DuelTomato");
            root.hideFlags = HideFlags.DontSave;

            var body = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            body.name = "Body";
            body.hideFlags = HideFlags.DontSave;
            if (body.TryGetComponent<Collider>(out var bCol)) Object.Destroy(bCol);
            body.transform.SetParent(root.transform, false);
            body.transform.localScale = new Vector3(0.48f, 0.38f, 0.48f);
            if (body.TryGetComponent<MeshRenderer>(out var bMr))
            {
                bMr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                bMr.receiveShadows = false;
                bMr.sharedMaterial = sharedTomatoMat;
            }

            // Three crossed green calyx sepals + tiny stem on top so the tumbling tomato reads unmistakably.
            for (int i = 0; i < 3; i++)
            {
                var leaf = GameObject.CreatePrimitive(PrimitiveType.Cube);
                leaf.name = "Calyx";
                leaf.hideFlags = HideFlags.DontSave;
                if (leaf.TryGetComponent<Collider>(out var lCol)) Object.Destroy(lCol);
                leaf.transform.SetParent(root.transform, false);
                leaf.transform.localPosition = new Vector3(0f, 0.185f, 0f);
                leaf.transform.localRotation = Quaternion.Euler(0f, i * 60f, 0f);
                leaf.transform.localScale = new Vector3(0.32f, 0.04f, 0.085f);
                if (leaf.TryGetComponent<MeshRenderer>(out var lMr))
                {
                    lMr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    lMr.receiveShadows = false;
                    lMr.sharedMaterial = sharedStemMat;
                }
            }

            var stem = GameObject.CreatePrimitive(PrimitiveType.Cube);
            stem.name = "Stem";
            stem.hideFlags = HideFlags.DontSave;
            if (stem.TryGetComponent<Collider>(out var sCol)) Object.Destroy(sCol);
            stem.transform.SetParent(root.transform, false);
            stem.transform.localPosition = new Vector3(0f, 0.23f, 0f);
            stem.transform.localRotation = Quaternion.Euler(14f, 0f, -10f);
            stem.transform.localScale = new Vector3(0.055f, 0.13f, 0.055f);
            if (stem.TryGetComponent<MeshRenderer>(out var sMr))
            {
                sMr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                sMr.receiveShadows = false;
                sMr.sharedMaterial = sharedStemMat;
            }

            return root;
        }

        static void EnsureSharedAssets()
        {
            if (sharedSpriteShader == null)
                sharedSpriteShader = Shader.Find("Sprites/Default") ?? Shader.Find("Universal Render Pipeline/Unlit");

            if (sharedTomatoMat == null)
            {
                var sh = Shader.Find("Universal Render Pipeline/Lit") ?? sharedSpriteShader;
                sharedTomatoMat = new Material(sh) { name = "DuelTomatoBodyMat", hideFlags = HideFlags.DontSave };
                SetLitColor(sharedTomatoMat, new Color(0.92f, 0.12f, 0.08f, 1f), new Color(0.38f, 0.04f, 0.02f, 1f), 0.86f);
            }

            if (sharedStemMat == null)
            {
                var sh = Shader.Find("Universal Render Pipeline/Lit") ?? sharedSpriteShader;
                sharedStemMat = new Material(sh) { name = "DuelTomatoStemMat", hideFlags = HideFlags.DontSave };
                SetLitColor(sharedStemMat, new Color(0.24f, 0.66f, 0.16f, 1f), new Color(0.07f, 0.18f, 0.04f, 1f), 0.42f);
            }

            if (sharedDropletMat == null)
            {
                var sh = Shader.Find("Universal Render Pipeline/Unlit") ?? sharedSpriteShader;
                sharedDropletMat = new Material(sh) { name = "DuelTomatoDropletMat", hideFlags = HideFlags.DontSave };
                var c = new Color(0.96f, 0.16f, 0.11f, 1f);
                sharedDropletMat.color = c;
                if (sharedDropletMat.HasProperty("_BaseColor")) sharedDropletMat.SetColor("_BaseColor", c);
            }

            if (sharedSplatTex == null)
                sharedSplatTex = BuildSplatTexture();
        }

        static void SetLitColor(Material mat, Color baseCol, Color emission, float smoothness)
        {
            mat.color = baseCol;
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", baseCol);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", 0.04f);
            if (mat.HasProperty("_EmissionColor"))
            {
                mat.SetColor("_EmissionColor", emission);
                mat.EnableKeyword("_EMISSION");
            }
        }

        static Texture2D BuildSplatTexture()
        {
            const int N = 128;
            var tex = new Texture2D(N, N, TextureFormat.RGBA32, mipChain: false)
            {
                name = "DuelTomatoSplatTex",
                hideFlags = HideFlags.DontSave,
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
            };

            var pixels = new Color32[N * N];
            // Small outer satellite droplets (normalized -1..1 coords + radius).
            var satellites = new (float x, float y, float r)[]
            {
                ( 0.68f,  0.34f, 0.105f),
                (-0.66f,  0.40f, 0.095f),
                ( 0.44f, -0.68f, 0.110f),
                (-0.56f, -0.58f, 0.088f),
                ( 0.12f,  0.76f, 0.082f),
                (-0.78f, -0.06f, 0.075f),
                ( 0.78f, -0.18f, 0.072f),
                (-0.18f, -0.78f, 0.078f),
            };
            // Pale-yellow tomato seeds nestled in the pulp.
            var seeds = new (float x, float y, float ang)[]
            {
                ( 0.18f,  0.14f,  0.5f),
                (-0.22f,  0.18f, -0.7f),
                ( 0.24f, -0.16f,  1.2f),
                (-0.14f, -0.24f, -0.3f),
                ( 0.02f,  0.29f,  0.1f),
                (-0.30f, -0.02f,  1.8f),
                ( 0.06f, -0.08f, -1.1f),
            };

            for (int py = 0; py < N; py++)
            {
                float y = ((py + 0.5f) / N) * 2f - 1f;
                for (int px = 0; px < N; px++)
                {
                    float x = ((px + 0.5f) / N) * 2f - 1f;
                    float r = Mathf.Sqrt(x * x + y * y);
                    float ang = Mathf.Atan2(y, x);

                    // Ragged organic multi-lobe tomato splat silhouette.
                    float edge = 0.50f
                        + 0.11f * Mathf.Sin(ang * 5f + 0.4f)
                        + 0.07f * Mathf.Cos(ang * 8f - 0.9f)
                        + 0.045f * Mathf.Sin(ang * 13f + 1.7f);
                    float alpha = Mathf.Clamp01((edge - r) / 0.055f);

                    for (int s = 0; s < satellites.Length; s++)
                    {
                        float dx = x - satellites[s].x;
                        float dy = y - satellites[s].y;
                        float sr = Mathf.Sqrt(dx * dx + dy * dy);
                        float sa = Mathf.Clamp01((satellites[s].r - sr) / 0.032f);
                        if (sa > alpha) alpha = sa;
                    }

                    if (alpha <= 0.004f)
                    {
                        pixels[py * N + px] = new Color32(0, 0, 0, 0);
                        continue;
                    }

                    // Rich deep-crimson core, glossy wet highlight offset top-left, darker pulp edge.
                    float rim = Mathf.Clamp01(r / Mathf.Max(0.15f, edge));
                    float cr = Mathf.Lerp(0.88f, 0.62f, rim * rim);
                    float cg = Mathf.Lerp(0.11f, 0.04f, rim);
                    float cb = Mathf.Lerp(0.08f, 0.03f, rim);

                    float hx = x + 0.16f;
                    float hy = y - 0.14f;
                    float hl = Mathf.Exp(-(hx * hx + hy * hy) * 16f) * 0.32f;
                    cr = Mathf.Clamp01(cr + hl);
                    cg = Mathf.Clamp01(cg + hl * 0.55f);
                    cb = Mathf.Clamp01(cb + hl * 0.45f);

                    for (int k = 0; k < seeds.Length; k++)
                    {
                        float dx = x - seeds[k].x;
                        float dy = y - seeds[k].y;
                        float ca = Mathf.Cos(seeds[k].ang);
                        float sa = Mathf.Sin(seeds[k].ang);
                        float lx = (dx * ca + dy * sa) / 0.048f;
                        float ly = (-dx * sa + dy * ca) / 0.024f;
                        float sd = lx * lx + ly * ly;
                        if (sd < 1f)
                        {
                            float w = Mathf.Clamp01((1f - sd) * 2.5f);
                            cr = Mathf.Lerp(cr, 0.98f, w);
                            cg = Mathf.Lerp(cg, 0.86f, w);
                            cb = Mathf.Lerp(cb, 0.46f, w);
                        }
                    }

                    pixels[py * N + px] = new Color32(
                        (byte)Mathf.RoundToInt(cr * 255f),
                        (byte)Mathf.RoundToInt(cg * 255f),
                        (byte)Mathf.RoundToInt(cb * 255f),
                        (byte)Mathf.RoundToInt(alpha * 240f));
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(updateMipmaps: false, makeNoLongerReadable: true);
            return tex;
        }

        static float Hash01(uint x)
        {
            x ^= x >> 16;
            x *= 0x7FEB352Du;
            x ^= x >> 15;
            x *= 0x846CA68Bu;
            x ^= x >> 16;
            return (x & 0x00FFFFFFu) / 16777215f;
        }

        static void RemoveFlyingAt(int index)
        {
            if (flying[index].Root != null) Object.Destroy(flying[index].Root);
            flying.RemoveAt(index);
        }

        static void DestroySplatAt(int index)
        {
            var s = splats[index];
            if (s.Go != null) Object.Destroy(s.Go);
            if (s.Mat != null) Object.Destroy(s.Mat);
            splats.RemoveAt(index);
        }

        internal static void CleanupAll()
        {
            for (int i = 0; i < flying.Count; i++)
                if (flying[i].Root != null) Object.Destroy(flying[i].Root);
            flying.Clear();

            for (int i = 0; i < droplets.Count; i++)
                if (droplets[i].Go != null) Object.Destroy(droplets[i].Go);
            droplets.Clear();

            for (int i = 0; i < splats.Count; i++)
            {
                if (splats[i].Go != null) Object.Destroy(splats[i].Go);
                if (splats[i].Mat != null) Object.Destroy(splats[i].Mat);
            }
            splats.Clear();
        }
    }
}
