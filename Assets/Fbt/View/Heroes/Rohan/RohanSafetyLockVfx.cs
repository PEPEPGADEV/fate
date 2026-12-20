using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Fbt.View
{
    /// <summary>
    /// Kishibe Rohan R («Safety Lock») bespoke BIG 3D Padlock VFX rendered directly on the locked enemy:
    ///   - Giant solid manga-inked 3D golden/emerald padlock (~1.05 m tall) riding on the enemy's torso,
    ///     orbiting subtly to face the camera so it is always unmistakable from the isometric view.
    ///   - Thick curved 3D golden U-shackle arch that visibly slams shut into the lock body on apply.
    ///   - Deep recessed keyhole + pulsing HDR emerald-gold keyhole energy emblem + lock-shut flash ring.
    ///   - Two crossed glowing emerald-gold calligraphic seal bands wrapping tightly around the enemy's torso.
    /// Uses built-in Fbt/RohanMangaPage (solid lit FoW-aware geometry) &amp; Fbt/RohanSketchAura (additive HDR glow).
    /// </summary>
    internal sealed class RohanSafetyLockVfx : IDisposable
    {
        static readonly int MainTexId = Shader.PropertyToID("_MainTex");
        static readonly int PaperTintId = Shader.PropertyToID("_PaperTint");
        static readonly int BackTintId = Shader.PropertyToID("_BackTint");
        static readonly int InkTintId = Shader.PropertyToID("_InkTint");
        static readonly int SpineAOId = Shader.PropertyToID("_SpineAO");
        static readonly int BorderInkId = Shader.PropertyToID("_BorderInk");
        static readonly int PageMarginId = Shader.PropertyToID("_PageMargin");
        static readonly int CornerRoundId = Shader.PropertyToID("_CornerRound");
        static readonly int UvRectId = Shader.PropertyToID("_UvRect");
        static readonly int TearMaskId = Shader.PropertyToID("_TearMask");
        static readonly int GlowColorId = Shader.PropertyToID("_GlowColor");
        static readonly int GoldGlowId = Shader.PropertyToID("_GoldGlow");
        static readonly int WriteProgressId = Shader.PropertyToID("_WriteProgress");
        static readonly int GlowStrengthId = Shader.PropertyToID("_GlowStrength");
        static readonly int PhaseId = Shader.PropertyToID("_Phase");
        static readonly int AlphaId = Shader.PropertyToID("_Alpha");
        static readonly int IgnoreFowId = Shader.PropertyToID("_IgnoreFow");

        static readonly int ColorId = Shader.PropertyToID("_Color");
        static readonly int SecondaryColorId = Shader.PropertyToID("_SecondaryColor");
        static readonly int RevealId = Shader.PropertyToID("_Reveal");
        static readonly int RadialFadeId = Shader.PropertyToID("_RadialFade");

        static readonly Color BodyEmeraldSlate = new Color(0.14f, 0.34f, 0.26f, 1f);
        static readonly Color BodyGoldTrim = new Color(0.95f, 0.78f, 0.28f, 1f);
        static readonly Color ShackleGold = new Color(0.98f, 0.84f, 0.34f, 1f);
        static readonly Color KeyholeDark = new Color(0.04f, 0.07f, 0.06f, 1f);
        static readonly Color EmeraldHdr = new Color(0.35f, 2.35f, 1.32f, 1f);
        static readonly Color GoldHdr = new Color(2.45f, 1.92f, 0.38f, 1f);

        readonly Transform parent;
        readonly Material solidMat;
        readonly Material glowMat;
        readonly Texture2D trailTex;
        readonly Texture2D particleTex;

        readonly Mesh bodyMesh;
        readonly Mesh trimMesh;
        readonly Mesh shackleMesh;
        readonly Mesh keyholeMesh;
        readonly Mesh chainBandMesh;
        readonly Mesh flashRingMesh;
        readonly Mesh quadMesh;

        readonly Dictionary<int, LockInstance> locks = new Dictionary<int, LockInstance>(4);
        readonly List<int> dropIds = new List<int>(4);

        sealed class LockInstance
        {
            public int UnitId;
            public GameObject Root;
            public Transform Follow;
            public float TorsoHeight;
            public float Elapsed;
            public bool Seen;

            public Transform PadlockPivot;
            public Transform ShackleTr;
            public Transform KeyholeGlowTr;
            public Transform FlashRingTr;
            public Transform ChainATr;
            public Transform ChainBTr;

            public MeshRenderer BodyMr;
            public MeshRenderer TrimMr;
            public MeshRenderer ShackleMr;
            public MeshRenderer KeyholeRecessMr;
            public MeshRenderer KeyholeGlowMr;
            public MeshRenderer FlashRingMr;
            public MeshRenderer ChainAMr;
            public MeshRenderer ChainBMr;

            public MaterialPropertyBlock BodyMpb = new MaterialPropertyBlock();
            public MaterialPropertyBlock TrimMpb = new MaterialPropertyBlock();
            public MaterialPropertyBlock ShackleMpb = new MaterialPropertyBlock();
            public MaterialPropertyBlock KeyholeRecessMpb = new MaterialPropertyBlock();
            public MaterialPropertyBlock KeyholeGlowMpb = new MaterialPropertyBlock();
            public MaterialPropertyBlock FlashRingMpb = new MaterialPropertyBlock();
            public MaterialPropertyBlock ChainAMpb = new MaterialPropertyBlock();
            public MaterialPropertyBlock ChainBMpb = new MaterialPropertyBlock();
        }

        public RohanSafetyLockVfx(Transform parent, Texture2D trail, Texture2D particle)
        {
            this.parent = parent;
            trailTex = trail != null ? trail : Texture2D.whiteTexture;
            particleTex = particle != null ? particle : Texture2D.whiteTexture;

            var pageRef = Resources.Load<Material>("Vfx/RohanMangaPageRef");
            var solidSh = pageRef != null ? pageRef.shader : Shader.Find("Fbt/RohanMangaPage");
            solidMat = solidSh != null
                ? new Material(solidSh) { name = "RohanSafetyLockSolidRuntime", hideFlags = HideFlags.DontSave }
                : new Material(Shader.Find("Universal Render Pipeline/Lit")) { hideFlags = HideFlags.DontSave };

            var sketchRef = Resources.Load<Material>("Vfx/RohanSketchAuraRef");
            var glowSh = sketchRef != null ? sketchRef.shader : Shader.Find("Fbt/RohanSketchAura");
            glowMat = glowSh != null
                ? new Material(glowSh) { name = "RohanSafetyLockGlowRuntime", hideFlags = HideFlags.DontSave }
                : new Material(Shader.Find("Universal Render Pipeline/Unlit")) { hideFlags = HideFlags.DontSave };

            // BIG readable padlock (~0.84 m total height with shackle — huge on torso without hiding the hero's head!)
            bodyMesh = BuildBeveledBoxMesh(0.58f, 0.46f, 0.14f);
            trimMesh = BuildBeveledBoxMesh(0.64f, 0.52f, 0.10f);
            shackleMesh = BuildShackleArchMesh(halfSpan: 0.19f, archRise: 0.27f, legHeight: 0.13f, tubeRadius: 0.052f, arcSteps: 22, radialSteps: 10);
            keyholeMesh = BuildKeyholeMesh(headR: 0.078f, slotTopW: 0.044f, slotBotW: 0.086f, slotLen: 0.145f);
            chainBandMesh = BuildBeltRingMesh(segments: 40, radius: 0.54f, bandWidth: 0.16f);
            flashRingMesh = BuildFlatRingMesh(segments: 40, innerR: 0.78f, outerR: 1.0f);
            quadMesh = BuildQuad();
        }

        public void Dispose()
        {
            Clear();
            DestroyObj(solidMat);
            DestroyObj(glowMat);
            DestroyObj(bodyMesh);
            DestroyObj(trimMesh);
            DestroyObj(shackleMesh);
            DestroyObj(keyholeMesh);
            DestroyObj(chainBandMesh);
            DestroyObj(flashRingMesh);
            DestroyObj(quadMesh);
        }

        public void Clear()
        {
            foreach (var kv in locks) DestroyObj(kv.Value.Root);
            locks.Clear();
        }

        public void BeginSync()
        {
            foreach (var kv in locks) kv.Value.Seen = false;
        }

        public void TriggerOrRefresh(int unitId, Transform targetTr, float torsoHeight)
        {
            if (targetTr == null) return;
            if (locks.TryGetValue(unitId, out var existing))
            {
                existing.Follow = targetTr;
                existing.TorsoHeight = torsoHeight;
                existing.Elapsed = 0f;
                existing.Seen = true;
                return;
            }
            locks[unitId] = CreateInstance(unitId, targetTr, torsoHeight);
        }

        public void SyncLock(int unitId, Transform targetTr, float torsoHeight, bool hidden, float dt, Camera cam)
        {
            if (!locks.TryGetValue(unitId, out var inst))
            {
                if (targetTr == null) return;
                inst = CreateInstance(unitId, targetTr, torsoHeight);
                locks[unitId] = inst;
            }

            inst.Seen = true;
            inst.Follow = targetTr;
            inst.TorsoHeight = torsoHeight;

            if (hidden || targetTr == null)
            {
                if (inst.Root != null && inst.Root.activeSelf) inst.Root.SetActive(false);
                return;
            }
            if (inst.Root != null && !inst.Root.activeSelf) inst.Root.SetActive(true);

            inst.Elapsed += dt;
            UpdateInstance(inst, cam);
        }

        public void EndSync()
        {
            if (locks.Count == 0) return;
            dropIds.Clear();
            foreach (var kv in locks)
                if (!kv.Value.Seen) dropIds.Add(kv.Key);
            for (int i = 0; i < dropIds.Count; i++)
            {
                int id = dropIds[i];
                if (locks.TryGetValue(id, out var inst))
                {
                    DestroyObj(inst.Root);
                    locks.Remove(id);
                }
            }
        }

        LockInstance CreateInstance(int unitId, Transform targetTr, float torsoHeight)
        {
            var root = new GameObject($"RohanSafetyLockPadlock_{unitId}");
            root.transform.SetParent(parent, false);
            root.transform.position = targetTr.position + Vector3.up * torsoHeight;

            // Crossed glowing seal chains wrapping around the enemy's torso
            var chainAGo = new GameObject("SealChainA");
            chainAGo.transform.SetParent(root.transform, false);
            chainAGo.transform.localRotation = Quaternion.Euler(26f, 0f, 18f);
            var chainAMr = AddMesh(chainAGo, chainBandMesh, glowMat);

            var chainBGo = new GameObject("SealChainB");
            chainBGo.transform.SetParent(root.transform, false);
            chainBGo.transform.localRotation = Quaternion.Euler(-24f, 45f, -20f);
            var chainBMr = AddMesh(chainBGo, chainBandMesh, glowMat);

            // Camera-facing padlock assembly riding proudly on the front of the enemy's chest!
            var pivotGo = new GameObject("PadlockPivot");
            pivotGo.transform.SetParent(root.transform, false);

            var trimGo = new GameObject("PadlockGoldTrim");
            trimGo.transform.SetParent(pivotGo.transform, false);
            var trimMr = AddMesh(trimGo, trimMesh, solidMat);

            var bodyGo = new GameObject("PadlockBody");
            bodyGo.transform.SetParent(pivotGo.transform, false);
            var bodyMr = AddMesh(bodyGo, bodyMesh, solidMat);

            var shackleGo = new GameObject("PadlockShackle");
            shackleGo.transform.SetParent(pivotGo.transform, false);
            shackleGo.transform.localPosition = new Vector3(0f, 0.21f, 0f);
            var shackleMr = AddMesh(shackleGo, shackleMesh, solidMat);

            // Bold dark recessed keyhole + glowing emerald-gold keyhole core right on the front face
            var recessGo = new GameObject("KeyholeRecess");
            recessGo.transform.SetParent(pivotGo.transform, false);
            recessGo.transform.localPosition = new Vector3(0f, 0.03f, 0.080f);
            recessGo.transform.localScale = Vector3.one * 1.18f;
            var recessMr = AddMesh(recessGo, keyholeMesh, solidMat);

            var glowKeyGo = new GameObject("KeyholeGlow");
            glowKeyGo.transform.SetParent(pivotGo.transform, false);
            glowKeyGo.transform.localPosition = new Vector3(0f, 0.03f, 0.088f);
            var glowKeyMr = AddMesh(glowKeyGo, keyholeMesh, glowMat);

            // Expanding slam-lock shock ring when shackle snaps shut!
            var flashGo = new GameObject("LockSlamRing");
            flashGo.transform.SetParent(pivotGo.transform, false);
            flashGo.transform.localPosition = new Vector3(0f, 0.03f, 0.10f);
            flashGo.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            var flashMr = AddMesh(flashGo, flashRingMesh, glowMat);

            return new LockInstance
            {
                UnitId = unitId,
                Root = root,
                Follow = targetTr,
                TorsoHeight = torsoHeight,
                Seen = true,
                PadlockPivot = pivotGo.transform,
                ShackleTr = shackleGo.transform,
                KeyholeGlowTr = glowKeyGo.transform,
                FlashRingTr = flashGo.transform,
                ChainATr = chainAGo.transform,
                ChainBTr = chainBGo.transform,
                BodyMr = bodyMr,
                TrimMr = trimMr,
                ShackleMr = shackleMr,
                KeyholeRecessMr = recessMr,
                KeyholeGlowMr = glowKeyMr,
                FlashRingMr = flashMr,
                ChainAMr = chainAMr,
                ChainBMr = chainBMr,
            };
        }

        void UpdateInstance(LockInstance inst, Camera cam)
        {
            if (inst.Follow == null) return;
            float t = inst.Elapsed;
            float bob = Mathf.Sin(t * 3.2f) * 0.035f;
            Vector3 torsoPos = inst.Follow.position + Vector3.up * (inst.TorsoHeight + bob);
            inst.Root.transform.position = torsoPos;

            // Keep the BIG padlock facing the isometric camera right on the camera-facing side of the enemy's torso!
            Vector3 toCam = cam != null ? (cam.transform.position - torsoPos) : Vector3.back;
            Vector3 flatToCam = new Vector3(toCam.x, 0f, toCam.z);
            if (flatToCam.sqrMagnitude < 1e-4f) flatToCam = Vector3.back;
            flatToCam.Normalize();

            // Snappy scale pop-in + heavy shackle slam-shut bounce at t = 0.18 s!
            float popIn = t < 0.12f
                ? Mathf.SmoothStep(0.35f, 1.12f, t / 0.12f)
                : (t < 0.24f ? Mathf.Lerp(1.12f, 1.0f, (t - 0.12f) / 0.12f) : 1.0f);
            float slamBounce = (t >= 0.18f && t < 0.34f)
                ? -Mathf.Sin(((t - 0.18f) / 0.16f) * Mathf.PI) * 0.06f
                : 0f;

            inst.PadlockPivot.position = torsoPos + flatToCam * 0.44f + Vector3.up * slamBounce;
            inst.PadlockPivot.rotation = Quaternion.LookRotation(flatToCam, Vector3.up) * Quaternion.Euler(-12f, 0f, Mathf.Sin(t * 2.4f) * 2.5f);
            inst.PadlockPivot.localScale = Vector3.one * popIn;

            // Thick golden shackle starts raised open (+0.22 m), then SLAMS SHUT downward at t = 0.04..0.19 s!
            float shackleT = Mathf.Clamp01((t - 0.04f) / 0.15f);
            float shackleEase = shackleT * shackleT * shackleT; // accelerating heavy slam
            float shackleY = Mathf.Lerp(0.43f, 0.21f, shackleEase);
            inst.ShackleTr.localPosition = new Vector3(0f, shackleY, 0f);

            float pulse = 0.85f + 0.15f * Mathf.Sin(t * 4.8f);
            float slamFlash = t >= 0.17f ? Mathf.Exp(-(t - 0.17f) * 9.5f) : 0f;

            // 1. Solid emerald-obsidian padlock body with crisp manga ink edge
            ConfigureSolidMpb(inst.BodyMpb, BodyEmeraldSlate, borderInk: 0.035f, glowStrength: 0.35f + slamFlash * 0.9f, t);
            inst.BodyMr.SetPropertyBlock(inst.BodyMpb);

            // 2. Solid gilded gold outer frame
            ConfigureSolidMpb(inst.TrimMpb, BodyGoldTrim, borderInk: 0.028f, glowStrength: 0.45f + slamFlash * 1.1f, t);
            inst.TrimMr.SetPropertyBlock(inst.TrimMpb);

            // 3. Thick golden U-shackle arch
            ConfigureSolidMpb(inst.ShackleMpb, ShackleGold, borderInk: 0.022f, glowStrength: 0.40f + slamFlash * 1.2f, t);
            inst.ShackleMr.SetPropertyBlock(inst.ShackleMpb);

            // 4. Deep dark recessed keyhole silhouette
            ConfigureSolidMpb(inst.KeyholeRecessMpb, KeyholeDark, borderInk: 0.01f, glowStrength: 0f, t);
            inst.KeyholeRecessMr.SetPropertyBlock(inst.KeyholeRecessMpb);

            // 5. Pulsing HDR emerald-gold keyhole energy core
            inst.KeyholeGlowMpb.SetTexture(MainTexId, Texture2D.whiteTexture);
            inst.KeyholeGlowMpb.SetColor(ColorId, EmeraldHdr);
            inst.KeyholeGlowMpb.SetColor(SecondaryColorId, GoldHdr);
            inst.KeyholeGlowMpb.SetFloat(RevealId, 1.2f);
            inst.KeyholeGlowMpb.SetFloat(RadialFadeId, 0f);
            inst.KeyholeGlowMpb.SetFloat(PhaseId, t);
            inst.KeyholeGlowMpb.SetFloat(AlphaId, (0.85f + slamFlash * 0.8f) * pulse);
            inst.KeyholeGlowMpb.SetFloat(IgnoreFowId, 0f);
            inst.KeyholeGlowMr.SetPropertyBlock(inst.KeyholeGlowMpb);

            // 6. Lock-slam expanding shockwave ring (fires at t = 0.18..0.58 s)
            float ringT = (t - 0.17f) / 0.40f;
            bool ringActive = ringT >= 0f && ringT <= 1f;
            inst.FlashRingMr.enabled = ringActive;
            if (ringActive)
            {
                float rEase = 1f - Mathf.Pow(1f - ringT, 2.4f);
                float rScale = Mathf.Lerp(0.32f, 1.42f, rEase);
                inst.FlashRingTr.localScale = new Vector3(rScale, 1f, rScale);
                inst.FlashRingMpb.SetTexture(MainTexId, trailTex);
                inst.FlashRingMpb.SetColor(ColorId, GoldHdr);
                inst.FlashRingMpb.SetColor(SecondaryColorId, EmeraldHdr);
                inst.FlashRingMpb.SetFloat(RevealId, 1.2f);
                inst.FlashRingMpb.SetFloat(RadialFadeId, 0f);
                inst.FlashRingMpb.SetFloat(PhaseId, t);
                inst.FlashRingMpb.SetFloat(AlphaId, (1f - ringT) * 1.45f);
                inst.FlashRingMpb.SetFloat(IgnoreFowId, 0f);
                inst.FlashRingMr.SetPropertyBlock(inst.FlashRingMpb);
            }

            // 7. Crossed glowing seal chains wrapping tightly around the enemy's torso
            inst.ChainATr.localRotation = Quaternion.Euler(30f, t * 32f, 22f);
            ConfigureGlowBandMpb(inst.ChainAMpb, EmeraldHdr, GoldHdr, 1.05f * pulse, t);
            inst.ChainAMr.SetPropertyBlock(inst.ChainAMpb);

            inst.ChainBTr.localRotation = Quaternion.Euler(-28f, -t * 28f + 45f, -24f);
            ConfigureGlowBandMpb(inst.ChainBMpb, GoldHdr, EmeraldHdr, 0.92f * pulse, t);
            inst.ChainBMr.SetPropertyBlock(inst.ChainBMpb);
        }

        void ConfigureSolidMpb(MaterialPropertyBlock mpb, Color tint, float borderInk, float glowStrength, float t)
        {
            mpb.SetTexture(MainTexId, Texture2D.whiteTexture);
            mpb.SetVector(UvRectId, new Vector4(0f, 0f, 1f, 1f));
            mpb.SetColor(PaperTintId, tint);
            mpb.SetColor(BackTintId, tint * 0.85f);
            mpb.SetFloat(InkTintId, 0f);
            mpb.SetFloat(SpineAOId, 0f);
            mpb.SetFloat(PageMarginId, 0f);
            mpb.SetFloat(CornerRoundId, 0f);
            mpb.SetFloat(BorderInkId, borderInk);
            mpb.SetVector(TearMaskId, Vector4.zero);
            mpb.SetColor(GlowColorId, EmeraldHdr);
            mpb.SetColor(GoldGlowId, GoldHdr);
            mpb.SetFloat(WriteProgressId, 1.5f);
            mpb.SetFloat(GlowStrengthId, glowStrength);
            mpb.SetFloat(PhaseId, t);
            mpb.SetFloat(AlphaId, 1f);
            mpb.SetFloat(IgnoreFowId, 0f);
        }

        void ConfigureGlowBandMpb(MaterialPropertyBlock mpb, Color c1, Color c2, float alpha, float t)
        {
            mpb.SetTexture(MainTexId, trailTex);
            mpb.SetColor(ColorId, c1);
            mpb.SetColor(SecondaryColorId, c2);
            mpb.SetFloat(RevealId, 1.2f);
            mpb.SetFloat(RadialFadeId, 0f);
            mpb.SetFloat(PhaseId, t);
            mpb.SetFloat(AlphaId, alpha);
            mpb.SetFloat(IgnoreFowId, 0f);
        }

        static MeshRenderer AddMesh(GameObject go, Mesh mesh, Material mat)
        {
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            return mr;
        }

        // =====================================================================
        // PROCEDURAL 3D PADLOCK MESH BUILDERS
        // =====================================================================

        static Mesh BuildBeveledBoxMesh(float w, float h, float d)
        {
            float hx = w * 0.5f, hy = h * 0.5f, hz = d * 0.5f;
            var verts = new List<Vector3>(24);
            var uvs = new List<Vector2>(24);
            var cols = new List<Color>(24);
            var tris = new List<int>(36);

            void AddFace(Vector3 a, Vector3 b, Vector3 c, Vector3 dPt, Color shade)
            {
                int i = verts.Count;
                verts.Add(a); verts.Add(b); verts.Add(c); verts.Add(dPt);
                uvs.Add(new Vector2(0, 0)); uvs.Add(new Vector2(1, 0)); uvs.Add(new Vector2(1, 1)); uvs.Add(new Vector2(0, 1));
                cols.Add(shade); cols.Add(shade); cols.Add(shade); cols.Add(shade);
                tris.Add(i); tris.Add(i + 2); tris.Add(i + 1);
                tris.Add(i); tris.Add(i + 3); tris.Add(i + 2);
            }

            // Front (+Z) & Back (-Z)
            AddFace(new Vector3(-hx, -hy, hz), new Vector3(hx, -hy, hz), new Vector3(hx, hy, hz), new Vector3(-hx, hy, hz), Color.white);
            AddFace(new Vector3(hx, -hy, -hz), new Vector3(-hx, -hy, -hz), new Vector3(-hx, hy, -hz), new Vector3(hx, hy, -hz), new Color(0.82f, 0.82f, 0.82f, 1f));
            // Top (+Y) & Bottom (-Y)
            AddFace(new Vector3(-hx, hy, hz), new Vector3(hx, hy, hz), new Vector3(hx, hy, -hz), new Vector3(-hx, hy, -hz), new Color(1.06f, 1.06f, 1.02f, 1f));
            AddFace(new Vector3(-hx, -hy, -hz), new Vector3(hx, -hy, -hz), new Vector3(hx, -hy, hz), new Vector3(-hx, -hy, hz), new Color(0.72f, 0.72f, 0.72f, 1f));
            // Left (-X) & Right (+X)
            AddFace(new Vector3(-hx, -hy, -hz), new Vector3(-hx, -hy, hz), new Vector3(-hx, hy, hz), new Vector3(-hx, hy, -hz), new Color(0.86f, 0.86f, 0.86f, 1f));
            AddFace(new Vector3(hx, -hy, hz), new Vector3(hx, -hy, -hz), new Vector3(hx, hy, -hz), new Vector3(hx, hy, hz), new Color(0.86f, 0.86f, 0.86f, 1f));

            var m = new Mesh { name = "RohanPadlockBox" };
            m.SetVertices(verts);
            m.SetUVs(0, uvs);
            m.SetColors(cols);
            m.SetTriangles(tris, 0);
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }

        /// <summary>Extruded 3D tubular U-shaped padlock shackle arch.</summary>
        static Mesh BuildShackleArchMesh(float halfSpan, float archRise, float legHeight, float tubeRadius, int arcSteps, int radialSteps)
        {
            var spine = new List<Vector3>(arcSteps + 6);
            // Left straight leg going up
            spine.Add(new Vector3(-halfSpan, -0.06f, 0f));
            spine.Add(new Vector3(-halfSpan, legHeight * 0.5f, 0f));
            // Semicircular arch from PI to 0
            for (int i = 0; i <= arcSteps; i++)
            {
                float a = Mathf.Lerp(Mathf.PI, 0f, i / (float)arcSteps);
                spine.Add(new Vector3(Mathf.Cos(a) * halfSpan, legHeight + Mathf.Sin(a) * archRise, 0f));
            }
            // Right straight leg going down
            spine.Add(new Vector3(halfSpan, legHeight * 0.5f, 0f));
            spine.Add(new Vector3(halfSpan, -0.06f, 0f));

            int ringVerts = radialSteps + 1;
            var verts = new Vector3[spine.Count * ringVerts];
            var uvs = new Vector2[verts.Length];
            var cols = new Color[verts.Length];
            var tris = new List<int>((spine.Count - 1) * radialSteps * 6);

            for (int s = 0; s < spine.Count; s++)
            {
                Vector3 tangent = s == 0 ? (spine[1] - spine[0]).normalized
                    : (s == spine.Count - 1 ? (spine[s] - spine[s - 1]).normalized : (spine[s + 1] - spine[s - 1]).normalized);
                Vector3 nrm = Vector3.Cross(Vector3.forward, tangent).normalized;
                if (nrm.sqrMagnitude < 1e-4f) nrm = Vector3.right;
                Vector3 binrm = Vector3.forward;
                float vCoord = s / (float)(spine.Count - 1);

                for (int r = 0; r <= radialSteps; r++)
                {
                    float u = r / (float)radialSteps;
                    float ang = u * Mathf.PI * 2f;
                    Vector3 off = (nrm * Mathf.Cos(ang) + binrm * Mathf.Sin(ang)) * tubeRadius;
                    int idx = s * ringVerts + r;
                    verts[idx] = spine[s] + off;
                    uvs[idx] = new Vector2(u, vCoord);
                    float highlight = 0.84f + 0.22f * Mathf.Max(0f, Mathf.Sin(ang));
                    cols[idx] = new Color(highlight, highlight, highlight, 1f);
                }

                if (s < spine.Count - 1)
                {
                    for (int r = 0; r < radialSteps; r++)
                    {
                        int a = s * ringVerts + r;
                        int b = a + 1;
                        int c = (s + 1) * ringVerts + r;
                        int d = c + 1;
                        tris.Add(a); tris.Add(c); tris.Add(b);
                        tris.Add(b); tris.Add(c); tris.Add(d);
                    }
                }
            }

            var m = new Mesh { name = "RohanPadlockShackle" };
            m.vertices = verts;
            m.uv = uvs;
            m.colors = cols;
            m.SetTriangles(tris, 0);
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }

        /// <summary>Classic iconic padlock keyhole (circular upper bore + flared lower trapezoid slot).</summary>
        static Mesh BuildKeyholeMesh(float headR, float slotTopW, float slotBotW, float slotLen)
        {
            const int circleSegs = 16;
            var verts = new List<Vector3>(circleSegs + 6);
            var uvs = new List<Vector2>(circleSegs + 6);
            var cols = new List<Color>(circleSegs + 6);
            var tris = new List<int>(circleSegs * 3 + 6);

            // Upper circular bore centered at (0, +0.06, 0)
            float cy = 0.065f;
            verts.Add(new Vector3(0f, cy, 0f));
            uvs.Add(new Vector2(0.5f, 0.7f));
            cols.Add(Color.white);
            for (int i = 0; i < circleSegs; i++)
            {
                float a = (i / (float)circleSegs) * Mathf.PI * 2f;
                verts.Add(new Vector3(Mathf.Cos(a) * headR, cy + Mathf.Sin(a) * headR, 0f));
                uvs.Add(new Vector2(0.5f + Mathf.Cos(a) * 0.35f, 0.7f + Mathf.Sin(a) * 0.25f));
                cols.Add(Color.white);
            }
            for (int i = 0; i < circleSegs; i++)
            {
                int next = (i + 1) % circleSegs;
                tris.Add(0); tris.Add(1 + next); tris.Add(1 + i);
            }

            // Lower flared trapezoid slot
            int baseIdx = verts.Count;
            float topY = cy - headR * 0.45f;
            float botY = topY - slotLen;
            verts.Add(new Vector3(-slotTopW * 0.5f, topY, 0f));
            verts.Add(new Vector3(slotTopW * 0.5f, topY, 0f));
            verts.Add(new Vector3(slotBotW * 0.5f, botY, 0f));
            verts.Add(new Vector3(-slotBotW * 0.5f, botY, 0f));
            uvs.Add(new Vector2(0.35f, 0.55f));
            uvs.Add(new Vector2(0.65f, 0.55f));
            uvs.Add(new Vector2(0.75f, 0.15f));
            uvs.Add(new Vector2(0.25f, 0.15f));
            for (int k = 0; k < 4; k++) cols.Add(Color.white);
            tris.Add(baseIdx); tris.Add(baseIdx + 1); tris.Add(baseIdx + 2);
            tris.Add(baseIdx); tris.Add(baseIdx + 2); tris.Add(baseIdx + 3);

            var m = new Mesh { name = "RohanPadlockKeyhole" };
            m.SetVertices(verts);
            m.SetUVs(0, uvs);
            m.SetColors(cols);
            m.SetTriangles(tris, 0);
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }

        static Mesh BuildBeltRingMesh(int segments, float radius, float bandWidth)
        {
            var m = new Mesh { name = "RohanSafetyLockChainBand" };
            int vc = (segments + 1) * 2;
            var verts = new Vector3[vc];
            var uvs = new Vector2[vc];
            var cols = new Color[vc];
            var tris = new int[segments * 6];
            float hw = bandWidth * 0.5f;

            for (int i = 0; i <= segments; i++)
            {
                float u = i / (float)segments;
                float a = u * Mathf.PI * 2f;
                float c = Mathf.Cos(a), s = Mathf.Sin(a);
                verts[i * 2 + 0] = new Vector3(c * radius, -hw, s * radius);
                verts[i * 2 + 1] = new Vector3(c * radius, hw, s * radius);
                uvs[i * 2 + 0] = new Vector2(0.10f, u * 2f);
                uvs[i * 2 + 1] = new Vector2(0.90f, u * 2f);
                cols[i * 2 + 0] = Color.white;
                cols[i * 2 + 1] = Color.white;
                if (i < segments)
                {
                    int b = i * 2, t = i * 6;
                    tris[t + 0] = b; tris[t + 1] = b + 2; tris[t + 2] = b + 1;
                    tris[t + 3] = b + 1; tris[t + 4] = b + 2; tris[t + 5] = b + 3;
                }
            }
            m.vertices = verts;
            m.uv = uvs;
            m.colors = cols;
            m.triangles = tris;
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }

        static Mesh BuildFlatRingMesh(int segments, float innerR, float outerR)
        {
            var m = new Mesh { name = "RohanSafetyLockFlashRing" };
            int vc = (segments + 1) * 2;
            var verts = new Vector3[vc];
            var uvs = new Vector2[vc];
            var cols = new Color[vc];
            var tris = new int[segments * 6];
            for (int i = 0; i <= segments; i++)
            {
                float u = i / (float)segments;
                float a = u * Mathf.PI * 2f;
                float c = Mathf.Cos(a), s = Mathf.Sin(a);
                verts[i * 2 + 0] = new Vector3(c * innerR, 0f, s * innerR);
                verts[i * 2 + 1] = new Vector3(c * outerR, 0f, s * outerR);
                uvs[i * 2 + 0] = new Vector2(0.1f, u);
                uvs[i * 2 + 1] = new Vector2(0.9f, u);
                cols[i * 2 + 0] = Color.white;
                cols[i * 2 + 1] = Color.white;
                if (i < segments)
                {
                    int b = i * 2, t = i * 6;
                    tris[t + 0] = b; tris[t + 1] = b + 2; tris[t + 2] = b + 1;
                    tris[t + 3] = b + 1; tris[t + 4] = b + 2; tris[t + 5] = b + 3;
                }
            }
            m.vertices = verts;
            m.uv = uvs;
            m.colors = cols;
            m.triangles = tris;
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }

        static Mesh BuildQuad()
        {
            var m = new Mesh { name = "RohanLockQuad" };
            m.vertices = new[] { new Vector3(-0.5f, -0.5f, 0f), new Vector3(0.5f, -0.5f, 0f), new Vector3(0.5f, 0.5f, 0f), new Vector3(-0.5f, 0.5f, 0f) };
            m.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) };
            m.colors = new[] { Color.white, Color.white, Color.white, Color.white };
            m.triangles = new[] { 0, 2, 1, 0, 3, 2 };
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }

        static void DestroyObj(UnityEngine.Object obj)
        {
            if (obj == null) return;
            if (Application.isPlaying) UnityEngine.Object.Destroy(obj);
            else UnityEngine.Object.DestroyImmediate(obj);
        }
    }
}
