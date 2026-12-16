using System.Collections.Generic;
using Fbt.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace Fbt.View
{
    public sealed partial class UnitViews
    {
        static readonly int IdHeiShadowIntensity = Shader.PropertyToID("_Intensity");
        static readonly int IdHeiShadowProgress = Shader.PropertyToID("_Progress");
        static readonly int IdHeiShadowPhase = Shader.PropertyToID("_Phase");
        static readonly int IdHeiShadowSeed = Shader.PropertyToID("_Seed");
        static readonly int IdHeiShadowHeroOrigin = Shader.PropertyToID("_HeroOrigin");
        static readonly int IdHeiShadowHeroRight = Shader.PropertyToID("_HeroRight");
        static readonly int IdHeiShadowHeroForward = Shader.PropertyToID("_HeroForward");

        static readonly Color HeiShadowAfterimageTint = new Color(0.012f, 0.016f, 0.032f, 1f);
        static readonly Color HeiShadowAfterimageGlow = new Color(0.07f, 0.28f, 0.48f, 0.46f);

        static Material heiShadowBodyMat;
        static Material heiShadowGroundMat;
        static Material heiShadowSlashMat;
        static Material heiShadowWispMat;
        static Mesh heiShadowGroundMesh;
        static Mesh heiShadowQuadMesh;
        static Mesh heiShadowSlashMesh;

        sealed class HeiShadowStanceRig
        {
            public GameObject Root;
            public readonly List<SkinnedMeshRenderer> BodyOverlays = new List<SkinnedMeshRenderer>(2);
            public GameObject GroundObj;
            public MeshRenderer GroundRenderer;
            public MaterialPropertyBlock BodyBlock = new MaterialPropertyBlock();
            public MaterialPropertyBlock GroundBlock = new MaterialPropertyBlock();
            public float Weight;
            public float Phase;
            public float NextWispIn;
            public bool Visible;
        }

        sealed class HeiShadowPiece
        {
            public GameObject Root;
            public MeshFilter Filter;
            public MeshRenderer Renderer;
            public MaterialPropertyBlock Block;
            public Vector3 Velocity;
            public Vector3 BaseScale;
            public float EndScaleMult;
            public float Drag;
            public float RiseAccel;
            public float SpinSpeed;
            public float SpinAngle;
            public float Seed;
            public float Intensity;
            public float Elapsed;
            public float Duration;
            public bool Billboard;
            public bool VelocityAligned;
        }

        const int MaxPooledHeiShadowPieces = 64;
        readonly List<HeiShadowPiece> heiShadowPieces = new List<HeiShadowPiece>(48);
        readonly List<HeiShadowPiece> heiShadowPiecePool = new List<HeiShadowPiece>(MaxPooledHeiShadowPieces);
        float heiShadowClock;

        static Shader ResolveHeiShadowShader()
        {
            var refMat = Resources.Load<Material>("Vfx/HeiShadowFxRef");
            return refMat != null && refMat.shader != null
                ? refMat.shader
                : Shader.Find("Fbt/HeiShadowFx");
        }

        static bool EnsureHeiShadowAssets()
        {
            if (heiShadowBodyMat != null && heiShadowGroundMat != null && heiShadowSlashMat != null && heiShadowWispMat != null)
                return true;

            var sh = ResolveHeiShadowShader();
            if (sh == null) return false;

            if (heiShadowGroundMesh == null) heiShadowGroundMesh = BuildHeiShadowQuadMesh(xzGround: true);
            if (heiShadowQuadMesh == null) heiShadowQuadMesh = BuildHeiShadowQuadMesh(xzGround: false);
            if (heiShadowSlashMesh == null) heiShadowSlashMesh = BuildHeiShadowSlashMesh(160f, 32, innerRatio: 0.62f, outerRadius: 1.0f);

            if (heiShadowBodyMat == null)
            {
                heiShadowBodyMat = new Material(sh) { name = "HeiShadowBodyMat", hideFlags = HideFlags.DontSave };
                heiShadowBodyMat.SetFloat("_Mode", 0f);
                heiShadowBodyMat.SetFloat("_OuterCull", (float)CullMode.Front);
                heiShadowBodyMat.SetFloat("_InnerCull", (float)CullMode.Back);
                heiShadowBodyMat.SetFloat("_Extrude", 0.014f);
                heiShadowBodyMat.SetFloat("_NoiseAmp", 0.024f);
                heiShadowBodyMat.renderQueue = 3045;
            }
            if (heiShadowGroundMat == null)
            {
                heiShadowGroundMat = new Material(sh) { name = "HeiShadowGroundMat", hideFlags = HideFlags.DontSave };
                heiShadowGroundMat.SetFloat("_Mode", 1f);
                heiShadowGroundMat.SetFloat("_OuterCull", (float)CullMode.Off);
                heiShadowGroundMat.SetFloat("_InnerCull", (float)CullMode.Off);
                heiShadowGroundMat.renderQueue = 3040;
            }
            if (heiShadowSlashMat == null)
            {
                heiShadowSlashMat = new Material(sh) { name = "HeiShadowSlashMat", hideFlags = HideFlags.DontSave };
                heiShadowSlashMat.SetFloat("_Mode", 2f);
                heiShadowSlashMat.SetFloat("_OuterCull", (float)CullMode.Off);
                heiShadowSlashMat.SetFloat("_InnerCull", (float)CullMode.Off);
                var shapeTex = Resources.Load<Texture2D>("Vfx/LeiHeng/Fx_T_Shape_Slash_16");
                var noiseTex = Resources.Load<Texture2D>("Vfx/LeiHeng/fx_t_noise_15_hw");
                if (shapeTex != null) heiShadowSlashMat.SetTexture("_ShapeTex", shapeTex);
                if (noiseTex != null) heiShadowSlashMat.SetTexture("_NoiseTex", noiseTex);
                heiShadowSlashMat.renderQueue = 3055;
            }
            if (heiShadowWispMat == null)
            {
                heiShadowWispMat = new Material(sh) { name = "HeiShadowWispMat", hideFlags = HideFlags.DontSave };
                heiShadowWispMat.SetFloat("_Mode", 3f);
                heiShadowWispMat.SetFloat("_OuterCull", (float)CullMode.Off);
                heiShadowWispMat.SetFloat("_InnerCull", (float)CullMode.Off);
                heiShadowWispMat.renderQueue = 3050;
            }
            return true;
        }

        static void DisposeSharedHeiShadowAssets()
        {
            DestroyRuntimeObj(ref heiShadowBodyMat);
            DestroyRuntimeObj(ref heiShadowGroundMat);
            DestroyRuntimeObj(ref heiShadowSlashMat);
            DestroyRuntimeObj(ref heiShadowWispMat);
            DestroyRuntimeObj(ref heiShadowGroundMesh);
            DestroyRuntimeObj(ref heiShadowQuadMesh);
            DestroyRuntimeObj(ref heiShadowSlashMesh);
            DestroyRuntimeObj(ref heiShadowHostMarkMat);
            DestroyRuntimeObj(ref heiShadowHostHaloMat);
            DestroyRuntimeObj(ref heiShadowHostMarkTex);
            DestroyRuntimeObj(ref heiShadowHostHaloTex);
            DestroyRuntimeObj(ref heiShadowElectrifyRingTex);
            DestroyRuntimeObj(ref heiShadowPullRingTex);
        }

        void ClearHeiShadowPieces()
        {
            for (int i = 0; i < heiShadowPieces.Count; i++)
                ReleaseHeiShadowPiece(heiShadowPieces[i]);
            heiShadowPieces.Clear();
        }

        void DisposeHeiShadowPiecePool()
        {
            for (int i = 0; i < heiShadowPieces.Count; i++)
                DestroyHeiShadowPieceRoot(heiShadowPieces[i]);
            heiShadowPieces.Clear();
            for (int i = 0; i < heiShadowPiecePool.Count; i++)
                DestroyHeiShadowPieceRoot(heiShadowPiecePool[i]);
            heiShadowPiecePool.Clear();
        }

        static void DestroyHeiShadowPieceRoot(HeiShadowPiece p)
        {
            if (p == null || p.Root == null) return;
            if (Application.isPlaying) Destroy(p.Root);
            else DestroyImmediate(p.Root);
            p.Root = null;
        }

        void ReleaseHeiShadowPiece(HeiShadowPiece p)
        {
            if (p == null || p.Root == null) return;
            if (p.Filter != null && p.Renderer != null && heiShadowPiecePool.Count < MaxPooledHeiShadowPieces)
            {
                p.Renderer.enabled = false;
                if (p.Root.activeSelf) p.Root.SetActive(false);
                heiShadowPiecePool.Add(p);
            }
            else
            {
                DestroyHeiShadowPieceRoot(p);
            }
        }

        HeiShadowPiece AcquireHeiShadowPiece(string pieceName, Mesh mesh, Material mat, Vector3 pos, Quaternion rot, Vector3 scale, bool rendererEnabled = true)
        {
            HeiShadowPiece p = null;
            while (heiShadowPiecePool.Count > 0)
            {
                int last = heiShadowPiecePool.Count - 1;
                var candidate = heiShadowPiecePool[last];
                heiShadowPiecePool.RemoveAt(last);
                if (candidate != null && candidate.Root != null && candidate.Filter != null && candidate.Renderer != null)
                {
                    p = candidate;
                    break;
                }
                DestroyHeiShadowPieceRoot(candidate);
            }

            if (p == null)
            {
                var go = new GameObject(pieceName);
                go.transform.SetParent(transform, false);
                var mf = go.AddComponent<MeshFilter>();
                var mr = go.AddComponent<MeshRenderer>();
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = false;
                p = new HeiShadowPiece
                {
                    Root = go,
                    Filter = mf,
                    Renderer = mr,
                    Block = new MaterialPropertyBlock(),
                };
            }

            p.Root.transform.SetPositionAndRotation(pos, rot);
            p.Root.transform.localScale = scale;
            p.Filter.sharedMesh = mesh;
            p.Renderer.sharedMaterial = mat;
            p.Renderer.shadowCastingMode = ShadowCastingMode.Off;
            p.Renderer.receiveShadows = false;
            p.Renderer.enabled = rendererEnabled;
            p.Block.Clear();

            p.Velocity = Vector3.zero;
            p.BaseScale = scale;
            p.EndScaleMult = 1f;
            p.Drag = 0f;
            p.RiseAccel = 0f;
            p.SpinSpeed = 0f;
            p.SpinAngle = 0f;
            p.Seed = 0f;
            p.Intensity = 1f;
            p.Elapsed = 0f;
            p.Duration = 0.25f;
            p.Billboard = false;
            p.VelocityAligned = false;

            if (!p.Root.activeSelf) p.Root.SetActive(true);
            return p;
        }

        void ApplyInitialHeiShadowPieceBlock(HeiShadowPiece p)
        {
            p.Block.SetFloat(IdHeiShadowProgress, 0.002f);
            p.Block.SetFloat(IdHeiShadowPhase, heiShadowClock);
            p.Block.SetFloat(IdHeiShadowSeed, p.Seed);
            p.Block.SetFloat(IdHeiShadowIntensity, p.Intensity);
            p.Renderer.SetPropertyBlock(p.Block);
        }

        static Mesh BuildHeiShadowQuadMesh(bool xzGround)
        {
            var m = new Mesh { name = xzGround ? "HeiShadowGroundQuad" : "HeiShadowBillboardQuad" };
            m.vertices = xzGround
                ? new[] { new Vector3(-0.5f, 0f, -0.5f), new Vector3(0.5f, 0f, -0.5f), new Vector3(0.5f, 0f, 0.5f), new Vector3(-0.5f, 0f, 0.5f) }
                : new[] { new Vector3(-0.5f, -0.5f, 0f), new Vector3(0.5f, -0.5f, 0f), new Vector3(0.5f, 0.5f, 0f), new Vector3(-0.5f, 0.5f, 0f) };
            m.normals = xzGround
                ? new[] { Vector3.up, Vector3.up, Vector3.up, Vector3.up }
                : new[] { Vector3.back, Vector3.back, Vector3.back, Vector3.back };
            m.uv = new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f) };
            m.colors = new[] { Color.white, Color.white, Color.white, Color.white };
            m.triangles = new[] { 0, 2, 1, 0, 3, 2 };
            m.RecalculateBounds();
            return m;
        }

        // Sculpted curved blade-arc mesh in XZ (local +Z = strike forward, sweeps right->left across the victim).
        static Mesh BuildHeiShadowSlashMesh(float arcDeg, int segments, float innerRatio, float outerRadius)
        {
            int vertCount = (segments + 1) * 2;
            var verts = new Vector3[vertCount];
            var norms = new Vector3[vertCount];
            var uvs = new Vector2[vertCount];
            var cols = new Color[vertCount];
            var tris = new int[segments * 6];

            float halfRad = arcDeg * 0.5f * Mathf.Deg2Rad;
            for (int i = 0; i <= segments; i++)
            {
                float u = (float)i / segments;
                // Sweep from right (+halfRad) across forward (0) to left (-halfRad).
                float ang = Mathf.Lerp(halfRad, -halfRad, u);
                float sx = Mathf.Sin(ang);
                float cz = Mathf.Cos(ang);
                // Taper inner radius sharply at both tips for a scythe-like crescent profile.
                float tipTaper = Mathf.Sin(u * Mathf.PI);
                float rOuter = outerRadius * (0.86f + 0.14f * tipTaper);
                float rInner = outerRadius * Mathf.Lerp(0.84f, innerRatio, Mathf.Pow(tipTaper, 0.65f));
                // Subtle vertical dish gives depth from top-down camera.
                float yLift = (0.5f - u) * 0.14f;

                int vi = i * 2;
                verts[vi] = new Vector3(sx * rInner, yLift - 0.04f, cz * rInner);
                verts[vi + 1] = new Vector3(sx * rOuter, yLift + 0.03f, cz * rOuter);
                norms[vi] = Vector3.up;
                norms[vi + 1] = Vector3.up;
                uvs[vi] = new Vector2(u, 0f);
                uvs[vi + 1] = new Vector2(u, 1f);
                cols[vi] = Color.white;
                cols[vi + 1] = Color.white;

                if (i < segments)
                {
                    int ti = i * 6;
                    tris[ti] = vi;
                    tris[ti + 1] = vi + 1;
                    tris[ti + 2] = vi + 3;
                    tris[ti + 3] = vi;
                    tris[ti + 4] = vi + 3;
                    tris[ti + 5] = vi + 2;
                }
            }

            var mesh = new Mesh { name = "HeiShadowSlashCrescent" };
            mesh.vertices = verts;
            mesh.normals = norms;
            mesh.uv = uvs;
            mesh.colors = cols;
            mesh.triangles = tris;
            mesh.RecalculateBounds();
            return mesh;
        }

        static HeiShadowStanceRig EnsureHeiShadowStanceRig(HeiLoadoutView hv, Entry e)
        {
            if (hv.ShadowRig != null) return hv.ShadowRig;
            if (e?.Transform == null || !EnsureHeiShadowAssets()) return null;

            var rig = new HeiShadowStanceRig();
            rig.Root = new GameObject("HeiShadowStanceRig");
            rig.Root.transform.SetParent(e.Transform, false);

            var smrs = e.Transform.GetComponentsInChildren<SkinnedMeshRenderer>(includeInactive: true);
            for (int i = 0; i < smrs.Length; i++)
            {
                var src = smrs[i];
                if (src == null || src.sharedMesh == null) continue;
                if (src == hv.DaggerRenderer || src == hv.AmbushDaggerOverlay) continue;
                if (src.gameObject.name.IndexOf("Overlay", System.StringComparison.OrdinalIgnoreCase) >= 0) continue;

                var go = new GameObject("HeiShadowBody_" + src.gameObject.name);
                go.transform.SetParent(src.transform.parent, false);
                go.transform.localPosition = src.transform.localPosition;
                go.transform.localRotation = src.transform.localRotation;
                go.transform.localScale = src.transform.localScale;
                var dst = go.AddComponent<SkinnedMeshRenderer>();
                dst.sharedMesh = src.sharedMesh;
                dst.bones = src.bones;
                dst.rootBone = src.rootBone;
                dst.localBounds = src.localBounds;
                dst.updateWhenOffscreen = true;
                dst.shadowCastingMode = ShadowCastingMode.Off;
                dst.receiveShadows = false;
                dst.sharedMaterial = heiShadowBodyMat;
                dst.enabled = false;
                rig.BodyOverlays.Add(dst);
            }

            var groundGo = new GameObject("HeiShadowPool");
            groundGo.transform.SetParent(rig.Root.transform, false);
            groundGo.transform.localPosition = new Vector3(0f, 0.035f, 0f);
            groundGo.transform.localScale = new Vector3(2.45f, 1f, 2.45f);
            groundGo.AddComponent<MeshFilter>().sharedMesh = heiShadowGroundMesh;
            var gmr = groundGo.AddComponent<MeshRenderer>();
            gmr.sharedMaterial = heiShadowGroundMat;
            gmr.shadowCastingMode = ShadowCastingMode.Off;
            gmr.receiveShadows = false;
            gmr.enabled = false;
            rig.GroundObj = groundGo;
            rig.GroundRenderer = gmr;

            hv.ShadowRig = rig;
            return rig;
        }

        static void HideHeiShadowStanceRig(HeiLoadoutView hv)
        {
            var rig = hv?.ShadowRig;
            if (rig == null) return;
            rig.Weight = 0f;
            rig.Visible = false;
            for (int i = 0; i < rig.BodyOverlays.Count; i++)
                if (rig.BodyOverlays[i] != null && rig.BodyOverlays[i].enabled) rig.BodyOverlays[i].enabled = false;
            if (rig.GroundRenderer != null && rig.GroundRenderer.enabled) rig.GroundRenderer.enabled = false;
        }

        static void DestroyHeiShadowStanceRig(HeiLoadoutView hv)
        {
            var rig = hv?.ShadowRig;
            if (rig == null) return;
            for (int i = 0; i < rig.BodyOverlays.Count; i++)
                if (rig.BodyOverlays[i] != null) Destroy(rig.BodyOverlays[i].gameObject);
            rig.BodyOverlays.Clear();
            if (rig.Root != null) Destroy(rig.Root);
            hv.ShadowRig = null;
        }

        void UpdateHeiShadowStanceFx(HeiLoadoutView hv, Entry e, Unit unit, bool hidden)
        {
            bool inShadow = !hidden && unit != null && unit.IsAlive
                && (HeiAmbushModifier.Of(unit) != null
                    || hv.DashAfterimageRemaining > 0f
                    || unit.Casting is HeiR);

            var rig = inShadow ? EnsureHeiShadowStanceRig(hv, e) : hv.ShadowRig;
            if (rig == null) return;

            float dt = wasWorldPaused ? 0f : frameDt * Mathf.Max(0.05f, unit != null ? unit.TimeScale : 1f);
            float target = inShadow ? 1f : 0f;
            float rate = inShadow ? 10f : 4.2f;
            rig.Weight = Mathf.MoveTowards(rig.Weight, target, dt * rate);
            rig.Phase += dt;

            bool show = rig.Weight > 0.01f && !hidden && e?.Transform != null && !e.MeshHidden;
            bool showBody = show && !e.UsingTranslucentMaterials;

            if (rig.Visible != show) rig.Visible = show;
            for (int i = 0; i < rig.BodyOverlays.Count; i++)
            {
                var b = rig.BodyOverlays[i];
                if (b != null && b.enabled != showBody) b.enabled = showBody;
            }
            if (rig.GroundRenderer != null)
            {
                bool showGround = show && inShadow && !e.UsingTranslucentMaterials;
                if (rig.GroundRenderer.enabled != showGround)
                    rig.GroundRenderer.enabled = showGround;
            }
            if (!show) return;

            var tr = e.Transform;
            Vector3 origin = tr.position;
            rig.BodyBlock.SetFloat(IdHeiShadowIntensity, rig.Weight * 0.96f);
            rig.BodyBlock.SetFloat(IdHeiShadowPhase, rig.Phase);
            rig.BodyBlock.SetVector(IdHeiShadowHeroOrigin, new Vector4(origin.x, origin.y, origin.z, 0f));
            rig.BodyBlock.SetVector(IdHeiShadowHeroRight, new Vector4(tr.right.x, tr.right.y, tr.right.z, 0f));
            rig.BodyBlock.SetVector(IdHeiShadowHeroForward, new Vector4(tr.forward.x, tr.forward.y, tr.forward.z, 0f));
            for (int i = 0; i < rig.BodyOverlays.Count; i++)
                if (rig.BodyOverlays[i] != null) rig.BodyOverlays[i].SetPropertyBlock(rig.BodyBlock);

            rig.GroundBlock.SetFloat(IdHeiShadowIntensity, rig.Weight * 0.86f);
            rig.GroundBlock.SetFloat(IdHeiShadowProgress, 0f);
            rig.GroundBlock.SetFloat(IdHeiShadowPhase, rig.Phase * 1.15f);
            rig.GroundBlock.SetFloat(IdHeiShadowSeed, 1.3f);
            rig.GroundRenderer.SetPropertyBlock(rig.GroundBlock);

            // Drift restrained dark shadow wisps up from Hei's cloak while steeped in shadow (never while invisible).
            if (!wasWorldPaused && showBody && rig.Weight > 0.25f)
            {
                rig.NextWispIn -= dt;
                if (rig.NextWispIn <= 0f)
                {
                    rig.NextWispIn = hv.DashAfterimageRemaining > 0f ? 0.075f : 0.19f;
                    float ang = Random.Range(0f, Mathf.PI * 2f);
                    float rad = Random.Range(0.12f, 0.44f);
                    float wScale = Random.Range(0.34f, 0.54f);
                    Vector3 spawn = origin + new Vector3(Mathf.Cos(ang) * rad, Mathf.Max(wScale * 0.48f, Random.Range(0.32f, 0.85f)), Mathf.Sin(ang) * rad);
                    Vector3 vel = new Vector3(Mathf.Cos(ang) * 0.30f, Random.Range(0.75f, 1.35f), Mathf.Sin(ang) * 0.30f);
                    SpawnHeiShadowWisp(spawn, vel, scale: wScale, duration: Random.Range(0.26f, 0.38f), intensity: 0.54f);
                }
            }
        }

        void TriggerHeiShadowEntry(HeiLoadoutView hv, Entry e, Unit unit, Vector3 startWorld, Quaternion facingRot)
        {
            if (!EnsureHeiShadowAssets()) return;

            // Clean obsidian ink plunge ring at dash start + ground-anchored shadow dissolve (blackblink.mdx).
            SpawnHeiShadowGroundBurst(startWorld + Vector3.up * 0.04f, radius: 1.72f, duration: 0.30f, intensity: 0.88f);
            var blinkFx = SpawnTimed(AbilityVisual.HeiEShadowBlinkFx, unit, -1, null, 0.38f, startWorld, facingRot, destroyImmediate: true);
            if (blinkFx != null)
            {
                blinkFx.SetUniformScale(0.82f);
                blinkFx.BindClock(unit.Id, 1.50f);
            }

            // Pitch-black shadow silhouette dissolving at launch spot.
            if (e?.ModelPrefab != null)
            {
                SpawnIkkiAfterimage(
                    e.ModelPrefab, startWorld, facingRot,
                    "spell_4", 0f, ownerEntryIndex: entries.IndexOf(e),
                    timeScale: unit.TimeScale, animRate: 0f, freezeDuration: 0f,
                    startAlpha: 0.64f, fadeDelay: 0.02f, fadeDuration: 0.28f,
                    tint: HeiShadowAfterimageTint,
                    glow: HeiShadowAfterimageGlow);
            }

            // Minimal shadow wisps (3 crisp wisps so the dash ring & shadow dissolve stay clean).
            Vector3 fwd = facingRot * Vector3.forward;
            for (int i = 0; i < 3; i++)
            {
                float a = (i / 3f) * Mathf.PI * 2f + Random.Range(-0.4f, 0.4f);
                Vector3 radial = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                float wScale = Random.Range(0.38f, 0.56f);
                Vector3 pos = startWorld + radial * Random.Range(0.28f, 0.52f) + Vector3.up * Mathf.Max(wScale * 0.48f, Random.Range(0.42f, 0.82f));
                Vector3 vel = radial * Random.Range(1.1f, 2.0f) - fwd * Random.Range(0.8f, 1.5f) + Vector3.up * Random.Range(0.35f, 0.85f);
                SpawnHeiShadowWisp(pos, vel, scale: wScale, duration: Random.Range(0.20f, 0.30f), intensity: 0.55f);
            }

            // Pre-fill shadow stance immediately so Hei visibly shifts into shadow from frame 0 of E.
            var rig = EnsureHeiShadowStanceRig(hv, e);
            if (rig != null) rig.Weight = Mathf.Max(rig.Weight, 0.85f);
        }

        void TriggerHeiShadowDeparture(Entry e, Unit unit, Vector3 fromWorld)
        {
            if (!EnsureHeiShadowAssets()) return;

            SpawnHeiShadowGroundBurst(fromWorld + Vector3.up * 0.04f, radius: 1.65f, duration: 0.30f, intensity: 0.88f);
            var blinkFx = SpawnTimed(AbilityVisual.HeiEShadowBlinkFx, unit, -1, null, 0.38f, fromWorld, Quaternion.identity, destroyImmediate: true);
            if (blinkFx != null)
            {
                blinkFx.SetUniformScale(0.85f);
                blinkFx.BindClock(unit.Id, 1.50f);
            }

            if (e?.ModelPrefab != null && e.Transform != null)
            {
                SpawnIkkiAfterimage(
                    e.ModelPrefab, fromWorld, e.Transform.rotation,
                    "stand", 0f, ownerEntryIndex: entries.IndexOf(e),
                    timeScale: unit.TimeScale, animRate: 0f, freezeDuration: 0f,
                    startAlpha: 0.68f, fadeDelay: 0.02f, fadeDuration: 0.30f,
                    tint: HeiShadowAfterimageTint,
                    glow: HeiShadowAfterimageGlow);
            }

            for (int i = 0; i < 4; i++)
            {
                float a = (i / 4f) * Mathf.PI * 2f + Random.Range(-0.3f, 0.3f);
                Vector3 radial = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                float wScale = Random.Range(0.46f, 0.72f);
                Vector3 pos = fromWorld + radial * Random.Range(0.14f, 0.42f) + Vector3.up * Mathf.Max(wScale * 0.48f, Random.Range(0.45f, 1.05f));
                Vector3 vel = radial * Random.Range(0.7f, 1.6f) + Vector3.up * Random.Range(0.6f, 1.4f);
                SpawnHeiShadowWisp(pos, vel, scale: wScale, duration: Random.Range(0.24f, 0.36f), intensity: 0.72f);
            }
        }

        void TriggerHeiShadowEmerge(Unit unit, Vector3 fromWorld, Vector3 arriveWorld, bool hasFrom)
        {
            if (!EnsureHeiShadowAssets()) return;

            Vector3 arriveGround = arriveWorld;
            arriveGround.y = Mathf.Max(0f, arriveWorld.y - 1.05f);

            // Ground-anchored black shadow dissolve as Hei steps out of shadow behind the victim (no ground teleport circle).
            var emergeFx = SpawnTimed(AbilityVisual.HeiEShadowBlinkFx, unit, -1, null, 0.34f, arriveGround, Quaternion.identity, destroyImmediate: true);
            if (emergeFx != null)
            {
                emergeFx.SetUniformScale(0.85f);
                emergeFx.BindClock(unit.Id, 1.70f);
            }

            for (int i = 0; i < 4; i++)
            {
                float a = (i / 4f) * Mathf.PI * 2f + Random.Range(-0.3f, 0.3f);
                Vector3 radial = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                float wScale = Random.Range(0.46f, 0.72f);
                Vector3 pos = arriveGround + radial * Random.Range(0.18f, 0.48f) + Vector3.up * Mathf.Max(wScale * 0.48f, Random.Range(0.42f, 0.90f));
                Vector3 vel = radial * Random.Range(0.5f, 1.3f) + Vector3.up * Random.Range(1.2f, 2.2f);
                SpawnHeiShadowWisp(pos, vel, scale: wScale, duration: Random.Range(0.22f, 0.34f), intensity: 0.76f);
            }

            if (hasFrom)
            {
                Vector3 seg = arriveWorld - fromWorld;
                float dist = seg.magnitude;
                if (dist > 0.5f)
                {
                    Vector3 dir = seg / dist;
                    int steps = Mathf.Clamp(Mathf.RoundToInt(dist * 0.9f), 3, 6);
                    for (int s = 0; s < steps; s++)
                    {
                        float t = (s + 0.5f) / steps;
                        Vector3 pt = Vector3.Lerp(fromWorld, arriveWorld, t);
                        pt.y = Mathf.Lerp(pt.y, arriveGround.y + 0.50f, 0.50f);
                        SpawnHeiShadowWisp(pt, dir * 2.2f + Vector3.up * 0.45f,
                            scale: Mathf.Lerp(0.45f, 0.72f, t),
                            duration: 0.20f + t * 0.10f,
                            intensity: 0.68f);
                    }
                    SpawnHeiBlinkTrace(fromWorld, arriveWorld, duration: 0.14f);
                }
            }
        }

        void TriggerHeiShadowCloneEmerge(Entry e, Unit unit, Vector3 cloneGround, Vector3 targetGround)
        {
            if (!EnsureHeiShadowAssets()) return;

            Vector3 toTarget = targetGround - cloneGround;
            toTarget.y = 0f;
            Quaternion cloneRot = toTarget.sqrMagnitude > 1e-4f
                ? Quaternion.LookRotation(toTarget.normalized, Vector3.up)
                : (e?.Transform != null ? e.Transform.rotation * Quaternion.Euler(0f, 180f, 0f) : Quaternion.identity);

            var emergeFx = SpawnTimed(AbilityVisual.HeiEShadowBlinkFx, unit, -1, null, 0.34f, cloneGround, cloneRot, destroyImmediate: true);
            if (emergeFx != null)
            {
                emergeFx.SetUniformScale(0.82f);
                emergeFx.BindClock(unit.Id, 1.70f);
            }

            if (e?.ModelPrefab != null)
            {
                SpawnIkkiAfterimage(
                    e.ModelPrefab,
                    cloneGround,
                    cloneRot,
                    "attack_2",
                    0f,
                    ownerEntryIndex: entries.IndexOf(e),
                    timeScale: unit.TimeScale,
                    animRate: 1.15f,
                    freezeDuration: float.PositiveInfinity,
                    startAlpha: 0.88f,
                    fadeDelay: 0.34f,
                    fadeDuration: 0.24f,
                    tint: HeiShadowAfterimageTint,
                    glow: new Color(0.10f, 0.44f, 0.78f, 0.68f));
            }

            for (int i = 0; i < 4; i++)
            {
                float a = (i / 4f) * Mathf.PI * 2f + Random.Range(-0.3f, 0.3f);
                Vector3 radial = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                float wScale = Random.Range(0.42f, 0.66f);
                Vector3 pos = cloneGround + radial * Random.Range(0.16f, 0.44f) + Vector3.up * Mathf.Max(wScale * 0.48f, Random.Range(0.40f, 0.88f));
                Vector3 vel = radial * Random.Range(0.5f, 1.2f) + Vector3.up * Random.Range(1.1f, 2.0f);
                SpawnHeiShadowWisp(pos, vel, scale: wScale, duration: Random.Range(0.22f, 0.34f), intensity: 0.74f);
            }
        }

        void TriggerHeiShadowStrike(Unit unit, Vector3 targetGround, Vector3 strikeDir)
        {
            if (!EnsureHeiShadowAssets()) return;

            Vector3 flatDir = new Vector3(strikeDir.x, 0f, strikeDir.z);
            if (flatDir.sqrMagnitude < 1e-4f) flatDir = Vector3.forward;
            else flatDir.Normalize();
            Quaternion strikeRot = Quaternion.LookRotation(flatDir, Vector3.up);
            Vector3 side = Vector3.Cross(Vector3.up, flatDir).normalized;
            Vector3 targetChest = targetGround + Vector3.up * 1.08f;
            // Offset wound effects slightly toward the back surface so the enemy torso never occludes the cut flash.
            Vector3 woundPos = targetChest - flatDir * 0.24f + Vector3.up * 0.08f;
            // Pivot sleek dagger arc from Hei's torso (~1.12 m behind target) so the razor edge sweeps cleanly around the victim's back.
            Vector3 slashPivot = targetChest - flatDir * 1.12f;

            // 1) Primary sleek jagged ink-brush dagger arc sweeping through the target's back.
            Quaternion slashRot1 = strikeRot * Quaternion.Euler(10f, 0f, -24f);
            SpawnHeiShadowSlash(slashPivot, slashRot1, radius: 1.56f, duration: 0.28f, delay: 0f, intensity: 1.18f, flipX: false);

            // 2) Fast tight reverse counter-arc across the wound for a lethal shadow cross-cut.
            Quaternion slashRot2 = strikeRot * Quaternion.Euler(-8f, 0f, 26f);
            SpawnHeiShadowSlash(slashPivot + flatDir * 0.08f, slashRot2, radius: 1.38f, duration: 0.23f, delay: 0.028f, intensity: 1.02f, flipX: true);

            // 3) Pitch-black anime reality-cut rift slicing diagonally across the back (akiha claw c2_hei.mdx).
            Quaternion crossBackRot = Quaternion.LookRotation(side, Vector3.up) * Quaternion.Euler(0f, 0f, -24f);
            var darkCutFx = SpawnTimed(AbilityVisual.HeiEShadowCutFx, unit, -1, null, 0.34f, woundPos, crossBackRot, destroyImmediate: true);
            if (darkCutFx != null)
            {
                darkCutFx.SetUniformScale(0.42f);
                darkCutFx.BindClock(unit.Id, 1.35f);
            }

            // 4) Razor-thin cold ice-cyan blade glint right inside the black cut line (zhanji-blue-shu.mdx).
            var cutFx = SpawnTimed(AbilityVisual.HeiERazorCutFx, unit, -1, null, 0.18f, woundPos, crossBackRot, destroyImmediate: true);
            if (cutFx != null)
            {
                cutFx.SetUniformScale(0.20f);
                cutFx.BindClock(unit.Id, 1.75f);
            }

            // 5) Shadow + electricity pinpoint impact burst (az_zeusking_impact-black.mdx: flash -> needle sparks -> black smoke + lightning).
            var impactFx = SpawnTimed(AbilityVisual.HeiEImpactFx, unit, -1, null, 0.44f, woundPos, strikeRot, destroyImmediate: true);
            if (impactFx != null)
            {
                impactFx.SetUniformScale(0.62f);
                impactFx.BindClock(unit.Id, 1.50f);
            }

            // 6) Tight directional obsidian ink shards ripping out the exit side along strikeDir.
            for (int i = 0; i < 6; i++)
            {
                float spread = Random.Range(-0.55f, 0.55f);
                float lift = Random.Range(-0.14f, 0.48f);
                Vector3 dir = (flatDir * Random.Range(0.95f, 1.35f) + side * spread + Vector3.up * lift).normalized;
                Vector3 pos = targetChest + side * Random.Range(-0.20f, 0.20f) + Vector3.up * Random.Range(-0.18f, 0.22f);
                SpawnHeiShadowShard(pos, dir * Random.Range(4.8f, 8.0f),
                    length: Random.Range(0.55f, 0.98f), width: Random.Range(0.11f, 0.19f),
                    duration: Random.Range(0.18f, 0.28f), intensity: 1.00f);
            }
        }

        void SpawnHeiShadowGroundBurst(Vector3 pos, float radius, float duration, float intensity)
        {
            var baseScale = new Vector3(radius * 2f, 1f, radius * 2f);
            var p = AcquireHeiShadowPiece("HeiShadowGroundBurst", heiShadowGroundMesh, heiShadowGroundMat,
                pos, Quaternion.Euler(0f, Random.Range(0f, 360f), 0f), baseScale);
            p.EndScaleMult = 1.18f;
            p.Seed = Random.Range(0f, 10f);
            p.Intensity = intensity;
            p.Elapsed = 0f;
            p.Duration = duration;
            ApplyInitialHeiShadowPieceBlock(p);
            heiShadowPieces.Add(p);
        }

        void SpawnHeiShadowSlash(Vector3 pos, Quaternion rot, float radius, float duration, float delay, float intensity, bool flipX = false)
        {
            var baseScale = new Vector3(flipX ? -radius : radius, radius, radius);
            var p = AcquireHeiShadowPiece("HeiShadowSlash", heiShadowSlashMesh, heiShadowSlashMat,
                pos, rot, baseScale, rendererEnabled: delay <= 0f);
            p.EndScaleMult = 1.08f;
            p.Seed = Random.Range(0f, 10f);
            p.Intensity = intensity;
            p.Elapsed = -delay;
            p.Duration = duration;
            ApplyInitialHeiShadowPieceBlock(p);
            heiShadowPieces.Add(p);
        }

        void SpawnHeiShadowWisp(Vector3 pos, Vector3 vel, float scale, float duration, float intensity)
        {
            var baseScale = Vector3.one * scale;
            var p = AcquireHeiShadowPiece("HeiShadowWisp", heiShadowQuadMesh, heiShadowWispMat,
                pos, Quaternion.identity, baseScale);
            p.Velocity = vel;
            p.EndScaleMult = 1.65f;
            p.Drag = 3.6f;
            p.RiseAccel = 0.8f;
            p.SpinSpeed = Random.Range(-110f, 110f);
            p.SpinAngle = Random.Range(0f, 360f);
            p.Seed = Random.Range(0f, 10f);
            p.Intensity = intensity;
            p.Elapsed = 0f;
            p.Duration = duration;
            p.Billboard = true;
            ApplyInitialHeiShadowPieceBlock(p);
            heiShadowPieces.Add(p);
        }

        void SpawnHeiShadowShard(Vector3 pos, Vector3 vel, float length, float width, float duration, float intensity)
        {
            var baseScale = new Vector3(width, length, 1f);
            var p = AcquireHeiShadowPiece("HeiShadowShard", heiShadowQuadMesh, heiShadowWispMat,
                pos, Quaternion.identity, baseScale);
            p.Velocity = vel;
            p.EndScaleMult = 1.25f;
            p.Drag = 4.2f;
            p.RiseAccel = -0.3f;
            p.Seed = Random.Range(0f, 10f);
            p.Intensity = intensity;
            p.Elapsed = 0f;
            p.Duration = duration;
            p.VelocityAligned = true;
            ApplyInitialHeiShadowPieceBlock(p);
            heiShadowPieces.Add(p);
        }

        void StepHeiShadowPieces(bool worldPaused)
        {
            if (heiShadowPieces.Count == 0) return;
            float dt = worldPaused ? 0f : frameDt * ViewClock.GlobalTimeScale;
            heiShadowClock += dt;

            Camera cam = HudChrome.MainCamera;
            Quaternion camRot = cam != null ? cam.transform.rotation : Quaternion.identity;
            Vector3 camFwd = cam != null ? cam.transform.forward : Vector3.forward;

            for (int i = heiShadowPieces.Count - 1; i >= 0; i--)
            {
                var p = heiShadowPieces[i];
                if (p.Root == null || p.Renderer == null)
                {
                    heiShadowPieces.RemoveAt(i);
                    continue;
                }
                p.Elapsed += dt;
                if (p.Elapsed < 0f)
                {
                    if (p.Renderer.enabled) p.Renderer.enabled = false;
                    continue;
                }
                if (!p.Renderer.enabled) p.Renderer.enabled = true;
                if (p.Elapsed >= p.Duration)
                {
                    ReleaseHeiShadowPiece(p);
                    int last = heiShadowPieces.Count - 1;
                    heiShadowPieces[i] = heiShadowPieces[last];
                    heiShadowPieces.RemoveAt(last);
                    continue;
                }

                float u = Mathf.Clamp01(p.Elapsed / Mathf.Max(0.001f, p.Duration));
                if (dt > 0f)
                {
                    if (p.Drag > 0f) p.Velocity *= Mathf.Exp(-p.Drag * dt);
                    if (p.RiseAccel != 0f) p.Velocity.y += p.RiseAccel * dt;
                    if (p.Velocity.sqrMagnitude > 1e-6f)
                        p.Root.transform.position += p.Velocity * dt;
                    p.SpinAngle += p.SpinSpeed * dt;
                }

                float scaleMult = Mathf.Lerp(1f, p.EndScaleMult, u);
                p.Root.transform.localScale = p.BaseScale * scaleMult;

                if (p.Billboard)
                {
                    p.Root.transform.rotation = camRot * Quaternion.Euler(0f, 0f, p.SpinAngle);
                }
                else if (p.VelocityAligned && p.Velocity.sqrMagnitude > 1e-4f)
                {
                    Vector3 upAxis = p.Velocity.normalized;
                    Vector3 toCam = -camFwd;
                    Vector3 sideAxis = Vector3.Cross(upAxis, toCam);
                    if (sideAxis.sqrMagnitude < 1e-4f) sideAxis = Vector3.right;
                    else sideAxis.Normalize();
                    Vector3 faceNorm = Vector3.Cross(sideAxis, upAxis).normalized;
                    p.Root.transform.rotation = Quaternion.LookRotation(faceNorm, upAxis);
                }

                p.Block.SetFloat(IdHeiShadowProgress, Mathf.Max(0.002f, u));
                p.Block.SetFloat(IdHeiShadowPhase, heiShadowClock);
                p.Block.SetFloat(IdHeiShadowSeed, p.Seed);
                p.Block.SetFloat(IdHeiShadowIntensity, p.Intensity);
                p.Renderer.SetPropertyBlock(p.Block);
            }
        }

        sealed class HeiShadowHostMarkRig
        {
            public GameObject Root;
            public Transform BadgeTransform;
            public Transform HaloTransform;
            public Transform GroundTransform;
            public MeshRenderer GroundRenderer;
            public MaterialPropertyBlock GroundBlock = new MaterialPropertyBlock();
            public float Phase;
            public float PopElapsed;
        }

        static Texture2D heiShadowHostMarkTex;
        static Material heiShadowHostMarkMat;
        static Texture2D heiShadowHostHaloTex;
        static Material heiShadowHostHaloMat;
        static Texture2D heiShadowElectrifyRingTex;
        static Texture2D heiShadowPullRingTex;

        const float HeiShadowRangeRingDecalHeight = 4.6f;

        static bool EnsureHeiShadowRangeRingTextures()
        {
            if (heiShadowElectrifyRingTex == null)
                heiShadowElectrifyRingTex = BuildHeiShadowElectrifyRingTexture(512);
            if (heiShadowPullRingTex == null)
                heiShadowPullRingTex = BuildHeiShadowPullRingTexture(512);
            return heiShadowElectrifyRingTex != null && heiShadowPullRingTex != null;
        }

        // Crisp 512x512 solid electric ring for 5-bolt Shadow R conductive prop electrify radius (750 u).
        static Texture2D BuildHeiShadowElectrifyRingTexture(int size)
        {
            var px = new Color[size * size];
            const float sectorStep = Mathf.PI * 0.25f; // 8 directional ticks
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float u = (x + 0.5f) / size * 2f - 1f;
                float v = (y + 0.5f) / size * 2f - 1f;
                float r = Mathf.Sqrt(u * u + v * v);
                if (r >= 0.996f) { px[y * size + x] = Color.clear; continue; }

                float ang = Mathf.Atan2(v, u);
                float edgeClip = 1f - SmoothRange(0.968f, 0.996f, r);
                float rimDist = Mathf.Abs(r - GroundIndicatorRimNorm);
                float rimCore = 1f - SmoothRange(0.0055f, 0.0115f, rimDist);
                float rimHalo = Mathf.Exp(-Mathf.Pow(rimDist / 0.022f, 2f)) * 0.44f;
                float innerEcho = Mathf.Exp(-Mathf.Pow((r - 0.896f) / 0.0065f, 2f)) * 0.30f;

                float wrapped = Mathf.Repeat(ang + sectorStep * 0.5f, sectorStep) - sectorStep * 0.5f;
                float tickAng = 1f - SmoothRange(0.0055f, 0.0115f, Mathf.Abs(wrapped) * r);
                float tickRad = SmoothRange(0.880f, 0.890f, r) * (1f - SmoothRange(GroundIndicatorRimNorm, GroundIndicatorRimNorm + 0.008f, r));
                float ticks = tickAng * tickRad * 0.88f;

                float insideMask = 1f - SmoothRange(GroundIndicatorRimNorm - 0.006f, GroundIndicatorRimNorm + 0.005f, r);
                float edgeWash = SmoothRange(0.810f, GroundIndicatorRimNorm, r) * insideMask * 0.13f;

                float alpha = Mathf.Clamp01(Mathf.Max(edgeWash, Mathf.Max(rimCore, Mathf.Max(rimHalo, Mathf.Max(innerEcho, ticks)))) * edgeClip);
                px[y * size + x] = new Color(1f, 1f, 1f, alpha);
            }
            return CreateDecalTexture("HeiShadowElectrifyRing", size, px);
        }

        // Crisp 512x512 48-dash magnetic pull ring with 8 inward chevrons for 5-bolt Shadow R prop pull radius (1500 u).
        static Texture2D BuildHeiShadowPullRingTexture(int size)
        {
            const float dashCount = 48f;
            const float chevronStep = Mathf.PI * 0.25f; // 8 inward chevrons
            var px = new Color[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float u = (x + 0.5f) / size * 2f - 1f;
                float v = (y + 0.5f) / size * 2f - 1f;
                float r = Mathf.Sqrt(u * u + v * v);
                if (r >= 0.996f) { px[y * size + x] = Color.clear; continue; }

                float ang = Mathf.Atan2(v, u);
                float edgeClip = 1f - SmoothRange(0.968f, 0.996f, r);
                float dashMask = SmoothRange(-0.18f, 0.12f, Mathf.Cos(ang * dashCount));

                float rimDist = Mathf.Abs(r - GroundIndicatorRimNorm);
                float rimCore = (1f - SmoothRange(0.0042f, 0.0088f, rimDist)) * dashMask;
                float rimHalo = Mathf.Exp(-Mathf.Pow(rimDist / 0.015f, 2f)) * (0.07f + 0.34f * dashMask);

                // Inward-pointing V chevrons anchored just inside the perimeter to communicate pull direction.
                float localAng = Mathf.Repeat(ang + chevronStep * 0.5f, chevronStep) - chevronStep * 0.5f;
                float chevDist = Mathf.Abs(Mathf.Abs(localAng) * r - (r - 0.878f) * 0.85f);
                float chevLine = 1f - SmoothRange(0.0038f, 0.0080f, chevDist);
                float chevRad = SmoothRange(0.874f, 0.882f, r) * (1f - SmoothRange(0.908f, 0.916f, r));
                float chevrons = chevLine * chevRad * 0.90f;

                float alpha = Mathf.Clamp01(Mathf.Max(rimCore, Mathf.Max(rimHalo, chevrons)) * edgeClip);
                px[y * size + x] = new Color(1f, 1f, 1f, alpha);
            }
            return CreateDecalTexture("HeiShadowPullRing", size, px);
        }

        void PushHeiShadowRangeRingDecal(Vector3 groundCenter, float simRadius, Texture2D tex,
            Color baseTint, Color glowTint, float yawDeg, float height = HeiShadowRangeRingDecalHeight)
        {
            if (tex == null || simRadius <= 1e-3f) return;
            float diameter = SimRadiusToDecalDiameter(simRadius);
            if (baseTint.a > 0.002f)
            {
                groundDecalDrawList.Add(new HoverOutlineRenderFeature.GroundDecalEntry
                {
                    Center = groundCenter,
                    Diameter = diameter,
                    Height = height,
                    YawDeg = yawDeg,
                    Texture = tex,
                    Tint = baseTint,
                    Additive = false,
                });
            }
            if (glowTint.a > 0.002f)
            {
                groundDecalDrawList.Add(new HoverOutlineRenderFeature.GroundDecalEntry
                {
                    Center = groundCenter,
                    Diameter = diameter,
                    Height = height,
                    YawDeg = yawDeg,
                    Texture = tex,
                    Tint = glowTint,
                    Additive = true,
                });
            }
        }

        static Texture2D GetHeiShadowHostMarkTexture()
        {
            if (heiShadowHostMarkTex != null) return heiShadowHostMarkTex;
            const int S = 192;
            var tex = new Texture2D(S, S, TextureFormat.RGBA32, mipChain: false, linear: false)
            {
                name = "HeiShadowHostMarkTex",
                hideFlags = HideFlags.DontSave,
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
            };
            var px = new Color32[S * S];
            for (int y = 0; y < S; y++)
            {
                float ny = (y + 0.5f) / S * 2f - 1f;
                for (int x = 0; x < S; x++)
                {
                    float nx = (x + 0.5f) / S * 2f - 1f;
                    float ax = Mathf.Abs(nx);
                    float r = Mathf.Sqrt(nx * nx + ny * ny);

                    float chinT = Mathf.Clamp01(-ny / 0.80f);
                    float maskW = Mathf.Lerp(0.60f, 0.24f, chinT * chinT * (3f - 2f * chinT));
                    float mx = nx / maskW;
                    float my = (ny - 0.04f) / 0.78f;
                    float maskD = Mathf.Sqrt(mx * mx + my * my) - 1f;

                    float maskFill = Mathf.Clamp01((-maskD) * 28f);
                    float maskRim = Mathf.Clamp01((0.11f - Mathf.Abs(maskD)) * 22f);

                    float eyeY = ny - (0.09f + ax * 0.22f);
                    float eyeX = (ax - 0.24f) / 0.19f;
                    float eyeD = Mathf.Sqrt(eyeX * eyeX + (eyeY / 0.042f) * (eyeY / 0.042f)) - 1f;
                    float eyeMask = Mathf.Clamp01((-eyeD) * 20f);

                    float boltDx = ny > 0.42f ? Mathf.Abs(nx - (ny - 0.54f) * 0.42f)
                        : (ny > 0.22f ? Mathf.Abs(nx + (ny - 0.34f) * 0.52f) : 1f);
                    float bolt = ny > 0.21f && ny < 0.72f ? Mathf.Clamp01((0.052f - boltDx) * 32f) * maskFill : 0f;

                    float ring = Mathf.Clamp01((0.055f - Mathf.Abs(r - 0.87f)) * 28f);
                    float notch = Mathf.Clamp01((ax - 0.16f) * 14f);
                    ring *= Mathf.Lerp(0.25f, 1f, notch);

                    float darkBacking = Mathf.Clamp01(maskRim + ring * 0.7f);
                    Color col = new Color(0.02f, 0.04f, 0.09f, darkBacking * 0.94f);

                    if (maskFill > 0.01f)
                    {
                        float shade = Mathf.Lerp(0.78f, 1.0f, Mathf.Clamp01((ny + 0.6f) * 0.7f));
                        col = Color.Lerp(col, new Color(0.86f * shade, 0.95f * shade, 1.00f, 0.96f), maskFill);
                    }
                    float edgeInk = Mathf.Clamp01((0.05f - Mathf.Abs(maskD)) * 34f);
                    col = Color.Lerp(col, new Color(0.02f, 0.03f, 0.07f, 0.98f), edgeInk);
                    if (eyeMask > 0.01f)
                    {
                        float pupil = Mathf.Clamp01((-eyeD - 0.35f) * 12f);
                        col = Color.Lerp(col, Color.Lerp(new Color(0.01f, 0.02f, 0.06f, 1f), new Color(0.25f, 0.92f, 1.0f, 1f), pupil * 0.75f), eyeMask);
                    }
                    if (bolt > 0.01f)
                        col = Color.Lerp(col, new Color(0.22f, 0.94f, 1.0f, 1f), bolt);
                    if (ring > 0.01f)
                        col = Color.Lerp(col, new Color(0.26f, 0.90f, 1.0f, 0.92f), ring * (1f - maskFill * 0.8f));

                    px[y * S + x] = col;
                }
            }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            heiShadowHostMarkTex = tex;
            return tex;
        }

        static Texture2D GetHeiShadowHostHaloTexture()
        {
            if (heiShadowHostHaloTex != null) return heiShadowHostHaloTex;
            const int S = 128;
            var tex = new Texture2D(S, S, TextureFormat.RGBA32, mipChain: false, linear: false)
            {
                name = "HeiShadowHostHaloTex",
                hideFlags = HideFlags.DontSave,
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
            };
            var px = new Color32[S * S];
            for (int y = 0; y < S; y++)
            {
                float ny = (y + 0.5f) / S * 2f - 1f;
                for (int x = 0; x < S; x++)
                {
                    float nx = (x + 0.5f) / S * 2f - 1f;
                    float r = Mathf.Sqrt(nx * nx + ny * ny);
                    float ang = Mathf.Atan2(ny, nx);
                    float arcBand = Mathf.Clamp01((0.065f - Mathf.Abs(r - 0.82f)) * 22f);
                    float cut = Mathf.Sin(ang * 2f);
                    float a = arcBand * Mathf.Clamp01((Mathf.Abs(cut) - 0.25f) * 3.5f);
                    float glow = Mathf.Exp(-Mathf.Pow((r - 0.82f) * 8f, 2f)) * 0.35f * Mathf.Clamp01(Mathf.Abs(cut));
                    px[y * S + x] = new Color(0.24f, 0.88f, 1.0f, Mathf.Clamp01(a + glow));
                }
            }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            heiShadowHostHaloTex = tex;
            return tex;
        }

        static bool EnsureHeiShadowHostMarkAssets()
        {
            if (!EnsureHeiShadowAssets()) return false;
            if (heiShadowHostMarkMat != null && heiShadowHostHaloMat != null) return true;
            var shader = Shader.Find("Sprites/Default") ?? Shader.Find("Universal Render Pipeline/Unlit");
            if (shader == null) return false;
            if (heiShadowHostMarkMat == null)
            {
                heiShadowHostMarkMat = new Material(shader) { name = "HeiShadowHostMarkMat", hideFlags = HideFlags.DontSave };
                heiShadowHostMarkMat.mainTexture = GetHeiShadowHostMarkTexture();
                heiShadowHostMarkMat.renderQueue = 3200;
            }
            if (heiShadowHostHaloMat == null)
            {
                heiShadowHostHaloMat = new Material(shader) { name = "HeiShadowHostHaloMat", hideFlags = HideFlags.DontSave };
                heiShadowHostHaloMat.mainTexture = GetHeiShadowHostHaloTexture();
                heiShadowHostHaloMat.renderQueue = 3190;
            }
            return true;
        }

        static HeiShadowHostMarkRig EnsureHeiShadowHostMarkRig(UnitViews owner, HeiLoadoutView hv)
        {
            if (hv.HostMarkRig != null) return hv.HostMarkRig;
            if (!EnsureHeiShadowHostMarkAssets()) return null;

            var rig = new HeiShadowHostMarkRig();
            rig.Root = new GameObject("HeiShadowHostMark");
            rig.Root.transform.SetParent(owner.transform, false);

            var badgeGo = new GameObject("MarkBadge");
            badgeGo.transform.SetParent(rig.Root.transform, false);
            badgeGo.AddComponent<MeshFilter>().sharedMesh = heiShadowQuadMesh;
            var bmr = badgeGo.AddComponent<MeshRenderer>();
            bmr.sharedMaterial = heiShadowHostMarkMat;
            bmr.shadowCastingMode = ShadowCastingMode.Off;
            bmr.receiveShadows = false;
            rig.BadgeTransform = badgeGo.transform;

            var haloGo = new GameObject("MarkHalo");
            haloGo.transform.SetParent(rig.Root.transform, false);
            haloGo.AddComponent<MeshFilter>().sharedMesh = heiShadowQuadMesh;
            var hmr = haloGo.AddComponent<MeshRenderer>();
            hmr.sharedMaterial = heiShadowHostHaloMat;
            hmr.shadowCastingMode = ShadowCastingMode.Off;
            hmr.receiveShadows = false;
            rig.HaloTransform = haloGo.transform;

            var groundGo = new GameObject("HostShadowAura");
            groundGo.transform.SetParent(rig.Root.transform, false);
            groundGo.AddComponent<MeshFilter>().sharedMesh = heiShadowGroundMesh;
            var gmr = groundGo.AddComponent<MeshRenderer>();
            gmr.sharedMaterial = heiShadowGroundMat;
            gmr.shadowCastingMode = ShadowCastingMode.Off;
            gmr.receiveShadows = false;
            rig.GroundTransform = groundGo.transform;
            rig.GroundRenderer = gmr;

            rig.Root.SetActive(false);
            hv.HostMarkRig = rig;
            return rig;
        }

        static void HideHeiShadowHostMarkRig(HeiLoadoutView hv)
        {
            var rig = hv?.HostMarkRig;
            if (rig?.Root != null && rig.Root.activeSelf)
                rig.Root.SetActive(false);
        }

        static void DestroyHeiShadowHostMarkRig(HeiLoadoutView hv)
        {
            var rig = hv?.HostMarkRig;
            if (rig == null) return;
            if (rig.Root != null) Destroy(rig.Root);
            hv.HostMarkRig = null;
        }

        void SyncHeiShadowHostMark(HeiLoadoutView hv, Unit heiUnit, HeiR r, bool ownHeroUnit)
        {
            if (heiUnit == null || !heiUnit.IsAlive || r == null || !r.ShadowActive || r.ShadowHostId < 0)
            {
                HideHeiShadowHostMarkRig(hv);
                return;
            }

            Entry hostEntry = null;
            for (int i = 0; i < entries.Count; i++)
            {
                var cand = entries[i];
                if (cand.CurrentUnit != null && cand.CurrentUnit.Id == r.ShadowHostId && cand.CurrentUnit.IsAlive)
                {
                    hostEntry = cand;
                    break;
                }
            }

            var ownUnit = boundClient?.World?.GetUnit(boundClient.OwnUnitId);
            bool sameTeam = ownHeroUnit || ownUnit == null || ownUnit.Team == heiUnit.Team;
            if (!sameTeam || hostEntry?.Transform == null)
            {
                HideHeiShadowHostMarkRig(hv);
                return;
            }

            var rig = EnsureHeiShadowHostMarkRig(this, hv);
            if (rig == null) return;
            if (!rig.Root.activeSelf)
            {
                rig.Root.SetActive(true);
                rig.PopElapsed = 0f;
            }

            float dt = wasWorldPaused ? 0f : frameDt * Mathf.Max(0.05f, heiUnit.TimeScale);
            rig.Phase += dt;
            rig.PopElapsed += dt;
            float popT = SmoothStep01(rig.PopElapsed / 0.22f);
            float popScale = popT < 0.72f
                ? Mathf.Lerp(0.32f, 1.12f, popT / 0.72f)
                : Mathf.Lerp(1.12f, 1.00f, (popT - 0.72f) / 0.28f);

            Vector3 hostPos = hostEntry.Transform.position;
            float bob = Mathf.Sin(rig.Phase * 3.6f) * 0.08f;
            float pulse = (0.94f + 0.08f * Mathf.Sin(rig.Phase * 5.2f)) * popScale;
            Vector3 markPos = hostPos + Vector3.up * (2.55f + bob);

            var cam = Camera.main;
            Quaternion billRot = cam != null
                ? Quaternion.LookRotation(cam.transform.forward, cam.transform.up)
                : Quaternion.Euler(45f, 0f, 0f);

            if (rig.BadgeTransform != null)
            {
                rig.BadgeTransform.position = markPos;
                rig.BadgeTransform.rotation = billRot;
                rig.BadgeTransform.localScale = Vector3.one * (0.94f * pulse);
            }
            if (rig.HaloTransform != null)
            {
                rig.HaloTransform.position = markPos + (cam != null ? cam.transform.forward * 0.03f : Vector3.zero);
                rig.HaloTransform.rotation = billRot * Quaternion.Euler(0f, 0f, rig.Phase * 78f);
                rig.HaloTransform.localScale = Vector3.one * (1.30f * popScale * (1.04f - 0.05f * Mathf.Sin(rig.Phase * 5.2f)));
            }
            float gy = WorldScale.GroundY(hostPos.x, hostPos.z);
            if (rig.GroundTransform != null && rig.GroundRenderer != null)
            {
                rig.GroundTransform.position = new Vector3(hostPos.x, gy + 0.045f, hostPos.z);
                rig.GroundTransform.rotation = Quaternion.identity;
                rig.GroundTransform.localScale = Vector3.one * (2.15f * popScale);
                rig.GroundBlock.SetFloat(IdHeiShadowProgress, 0.42f);
                rig.GroundBlock.SetFloat(IdHeiShadowIntensity, (0.56f + 0.14f * Mathf.Sin(rig.Phase * 4.0f)) * popT);
                rig.GroundBlock.SetFloat(IdHeiShadowPhase, rig.Phase);
                rig.GroundBlock.SetFloat(IdHeiShadowSeed, 1.37f);
                rig.GroundRenderer.SetPropertyBlock(rig.GroundBlock);
            }

            // On 5-bolt Shadow R, show Hei's owner both release radii around the host:
            // inner 750 u conductive prop electrify zone (solid electric cyan) and outer 1500 u electrified prop pull zone (dashed 5-bolt gold).
            if (ownHeroUnit && r.ShadowLightningStacks >= 5 && EnsureHeiShadowRangeRingTextures())
            {
                Vector3 hostGround = new Vector3(hostPos.x, gy, hostPos.z);
                float ringPulse = 0.88f + 0.12f * Mathf.Sin(rig.Phase * 4.4f);
                float alphaFade = popT;

                PushHeiShadowRangeRingDecal(
                    hostGround,
                    HeiTalents.RedR5ElectrifyRadius,
                    heiShadowElectrifyRingTex,
                    baseTint: new Color(0.03f, 0.16f, 0.24f, 0.44f * alphaFade),
                    glowTint: new Color(0.26f, 0.92f, 1.00f, 0.90f * ringPulse * alphaFade),
                    yawDeg: (rig.Phase * 7.5f) % 360f);

                PushHeiShadowRangeRingDecal(
                    hostGround,
                    HeiTalents.RedR5PullRadius,
                    heiShadowPullRingTex,
                    baseTint: new Color(0.20f, 0.13f, 0.03f, 0.40f * alphaFade),
                    glowTint: new Color(1.00f, 0.84f, 0.30f, 0.84f * ringPulse * alphaFade),
                    yawDeg: (-rig.Phase * 5.0f) % 360f);
            }
        }
    }
}
