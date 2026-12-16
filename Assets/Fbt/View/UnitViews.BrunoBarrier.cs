using Fbt.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace Fbt.View
{
    public sealed partial class UnitViews
    {
        const string BrunoStandGuardSfx = "Bruno/Sfx/S_guard_std";
        const string BrunoGuardSfx = "Bruno/Sfx/S_guard";
        const string BrunoGuardVoice1 = "Bruno/Voice/Combat/S_PL_guard_01";
        const string BrunoGuardVoice2 = "Bruno/Voice/Combat/S_PL_guard_02";
        const string BrunoGuardCrashVoice1 = "Bruno/Voice/Combat/S_PL_gdcrash_01";
        const string BrunoGuardCrashVoice2 = "Bruno/Voice/Combat/S_PL_gdcrash_02";
        const string BrunoStyleOnVoice1 = "Bruno/Voice/Combat/S_PL_styleOn_01";
        const string BrunoStyleOnVoice2 = "Bruno/Voice/Combat/S_PL_styleOn_02";
        const string BrunoBarrierShatterSfx = "Bruno/Sfx/arrivederci_shatter";

        static readonly int IdBarrierCharge = Shader.PropertyToID("_Charge");
        static readonly int IdBarrierHitFlash = Shader.PropertyToID("_HitFlash");
        static readonly int IdBarrierPhase = Shader.PropertyToID("_Phase");
        static readonly int IdBarrierAlpha = Shader.PropertyToID("_Alpha");
        static readonly int IdBarrierIgnoreFow = Shader.PropertyToID("_IgnoreFow");

        static readonly Color BarrierGroundSapphire = new Color(0.28f, 0.74f, 1.00f, 0.86f);
        static readonly Color BarrierGroundGold = new Color(1.00f, 0.84f, 0.28f, 0.92f);
        static readonly Color BarrierGroundLowRed = new Color(1.00f, 0.36f, 0.26f, 0.92f);

        static Mesh sharedBrunoBarrierMesh;
        static Material sharedBrunoBarrierMat;

        static Mesh GetBrunoBarrierMesh()
        {
            if (sharedBrunoBarrierMesh != null) return sharedBrunoBarrierMesh;

            const int segsU = 32;
            const int segsV = 10;
            const float radius = 1.48f;
            const float minY = 0.12f;
            const float maxY = 2.18f;

            int vCount = (segsU + 1) * (segsV + 1);
            var verts = new Vector3[vCount];
            var norms = new Vector3[vCount];
            var uvs = new Vector2[vCount];
            var tris = new int[segsU * segsV * 6];

            int vi = 0;
            for (int iv = 0; iv <= segsV; iv++)
            {
                float v = iv / (float)segsV;
                float y = Mathf.Lerp(minY, maxY, v);
                // Slight dome bow outward at chest height and taper cleanly near top/bottom.
                float bow = 1f + 0.08f * Mathf.Sin(v * Mathf.PI);
                float r = radius * bow;
                for (int iu = 0; iu <= segsU; iu++)
                {
                    float u = iu / (float)segsU;
                    // Exact 180-degree arc spanning -90 deg .. +90 deg around +Z forward.
                    float ang = (u - 0.5f) * Mathf.PI;
                    float sx = Mathf.Sin(ang);
                    float sz = Mathf.Cos(ang);
                    verts[vi] = new Vector3(sx * r, y, sz * r);
                    norms[vi] = new Vector3(sx, (v - 0.5f) * 0.22f, sz).normalized;
                    uvs[vi] = new Vector2(u, v);
                    vi++;
                }
            }

            int ti = 0;
            int stride = segsU + 1;
            for (int iv = 0; iv < segsV; iv++)
            {
                for (int iu = 0; iu < segsU; iu++)
                {
                    int a = iv * stride + iu;
                    int b = a + 1;
                    int c = a + stride;
                    int d = c + 1;
                    tris[ti++] = a; tris[ti++] = c; tris[ti++] = b;
                    tris[ti++] = b; tris[ti++] = c; tris[ti++] = d;
                }
            }

            sharedBrunoBarrierMesh = new Mesh { name = "BrunoStandBarrierDome180" };
            sharedBrunoBarrierMesh.vertices = verts;
            sharedBrunoBarrierMesh.normals = norms;
            sharedBrunoBarrierMesh.uv = uvs;
            sharedBrunoBarrierMesh.triangles = tris;
            sharedBrunoBarrierMesh.RecalculateBounds();
            return sharedBrunoBarrierMesh;
        }

        static Material GetBrunoBarrierMaterial()
        {
            if (sharedBrunoBarrierMat != null) return sharedBrunoBarrierMat;
            var resMat = Resources.Load<Material>("Vfx/BrunoStandBarrierRef");
            if (resMat != null && resMat.shader != null && resMat.shader.isSupported)
            {
                sharedBrunoBarrierMat = new Material(resMat) { name = "BrunoStandBarrierMat", hideFlags = HideFlags.DontSave };
                return sharedBrunoBarrierMat;
            }
            var sh = Shader.Find("Fbt/BrunoStandBarrier")
                ?? Shader.Find("Universal Render Pipeline/Particles/Unlit")
                ?? Shader.Find("Sprites/Default");
            sharedBrunoBarrierMat = new Material(sh) { name = "BrunoStandBarrierMat", hideFlags = HideFlags.DontSave };
            if (sh != null && sh.name != "Fbt/BrunoStandBarrier")
            {
                sharedBrunoBarrierMat.SetColor("_BaseColor", new Color(0.24f, 0.68f, 1.0f, 0.36f));
                if (sharedBrunoBarrierMat.HasProperty("_Surface")) sharedBrunoBarrierMat.SetFloat("_Surface", 1f);
                if (sharedBrunoBarrierMat.HasProperty("_ZWrite")) sharedBrunoBarrierMat.SetFloat("_ZWrite", 0f);
                sharedBrunoBarrierMat.renderQueue = 3026;
            }
            return sharedBrunoBarrierMat;
        }

        static void DisposeSharedBrunoBarrierAssets()
        {
            DestroyRuntimeObj(ref sharedBrunoBarrierMat);
            DestroyRuntimeObj(ref sharedBrunoBarrierMesh);
        }

        sealed partial class BrunoLoadoutView
        {
            public GameObject BarrierRoot;
            public MeshRenderer BarrierRenderer;
            public MaterialPropertyBlock BarrierBlock;
            public LineRenderer BarrierGroundArc;
            public LineRenderer BarrierLeftTick;
            public LineRenderer BarrierRightTick;
            public bool LastBarrierActive;
            public float BarrierDeployAlpha;
            public float BarrierHitFlash;
            public float BarrierGuardIntroRem;
            bool barrierArcGeomValid;
            Vector3 lastBarrierArcOrigin;
            Vector3 lastBarrierArcFwd;
            Vector3 lastBarrierUnitPos;
            readonly BrunoGroundRingCache barrierGroundCache = new BrunoGroundRingCache();

            void EnsureBrunoBarrierOverlays()
            {
                if (OverlayRoot == null) return;
                if (BarrierGroundArc == null)
                    BarrierGroundArc = CreateBrunoLine(OverlayRoot.transform, "BarrierGroundArc180", 0.085f, loop: false);
                if (BarrierLeftTick == null)
                    BarrierLeftTick = CreateBrunoLine(OverlayRoot.transform, "BarrierLeftTick", 0.070f, loop: false);
                if (BarrierRightTick == null)
                    BarrierRightTick = CreateBrunoLine(OverlayRoot.transform, "BarrierRightTick", 0.070f, loop: false);
                if (BarrierRoot == null)
                {
                    BarrierRoot = new GameObject("BrunoStandBarrierShell") { hideFlags = HideFlags.DontSave };
                    BarrierRoot.transform.SetParent(OverlayRoot.transform, false);
                    var mf = BarrierRoot.AddComponent<MeshFilter>();
                    mf.sharedMesh = GetBrunoBarrierMesh();
                    BarrierRenderer = BarrierRoot.AddComponent<MeshRenderer>();
                    BarrierRenderer.sharedMaterial = GetBrunoBarrierMaterial();
                    BarrierRenderer.shadowCastingMode = ShadowCastingMode.Off;
                    BarrierRenderer.receiveShadows = false;
                    BarrierBlock = new MaterialPropertyBlock();
                    BarrierRoot.SetActive(false);
                }
            }

            void HideBrunoBarrierOverlays()
            {
                SetLineActive(BarrierGroundArc, false);
                SetLineActive(BarrierLeftTick, false);
                SetLineActive(BarrierRightTick, false);
                if (BarrierRoot != null && BarrierRoot.activeSelf)
                    BarrierRoot.SetActive(false);
                barrierArcGeomValid = false;
                barrierGroundCache.Invalidate();
            }

            void MarkBrunoBarrierSeen(bool resetActive)
            {
                if (!resetActive) return;
                LastBarrierActive = false;
                BarrierDeployAlpha = 0f;
                BarrierHitFlash = 0f;
                BarrierGuardIntroRem = 0f;
                HideBrunoBarrierOverlays();
            }

            void CleanupBrunoBarrier()
            {
                LastBarrierActive = false;
                BarrierDeployAlpha = 0f;
                BarrierHitFlash = 0f;
                BarrierGuardIntroRem = 0f;
                barrierArcGeomValid = false;
                barrierGroundCache.Invalidate();
                BarrierRoot = null;
                BarrierRenderer = null;
                BarrierBlock = null;
                BarrierGroundArc = null;
                BarrierLeftTick = null;
                BarrierRightTick = null;
            }

            bool OnBrunoBarrierAbilityCue(UnitViews owner, Entry e, Unit unit, in SimEvent ev, bool own, bool hidden)
            {
                var barrier = BrunoStandBarrier.Of(unit);
                int bIdx = barrier != null ? IndexOfAbility(unit, barrier) : -1;
                if (bIdx < 0 || ev.AbilityIndex != bIdx) return false;

                Vector3 worldPos = WorldScale.ToWorld(ev.Position);
                bool posVisible = !hidden || owner.IsPointVisible(ev.Position);
                EnsureVfx();

                switch (ev.SecondaryId)
                {
                    case BrunoStandBarrier.CueBarrierRaise:
                        BarrierGuardIntroRem = 0.24f;
                        BarrierHitFlash = 0.55f;
                        if (posVisible)
                        {
                            owner.PlayPositionalSound(BrunoStandGuardSfx, worldPos + Vector3.up * 0.9f, unit.TimeScale, unit.Id, volumeScale: 0.96f);
                            owner.PlayPositionalSound((ev.Id & 1u) == 0u ? BrunoStyleOnVoice1 : BrunoStyleOnVoice2, worldPos, unit.TimeScale, unit.Id, volumeScale: 0.72f);
                            ZipperVfx.SpawnBurstSparks(worldPos + Vector3.up * 1.0f, Vector3.up, Vector3.forward, 12, 0.95f);
                            KatakanaVfx.SpawnMenacingAura(worldPos + Vector3.up * 0.7f, radius: 0.95f, count: 2, scale: 0.78f);
                        }
                        break;

                    case BrunoStandBarrier.CueBarrierLower:
                        if (posVisible)
                            owner.PlayPositionalSound(BrunoZipperExitSfx, worldPos + Vector3.up * 0.8f, unit.TimeScale, unit.Id, volumeScale: 0.62f);
                        break;

                    case BrunoStandBarrier.CueBarrierHit:
                        BarrierHitFlash = 1.25f;
                        if (posVisible)
                        {
                            owner.PlayPositionalSound(BrunoGuardSfx, worldPos + Vector3.up * 1.0f, unit.TimeScale, unit.Id, volumeScale: 1.05f);
                            owner.PlayPositionalSound((ev.Id & 1u) == 0u ? BrunoGuardVoice1 : BrunoGuardVoice2, worldPos, unit.TimeScale, unit.Id, volumeScale: 0.68f);
                            ZipperVfx.SpawnBurstSparks(worldPos + Vector3.up * 1.05f, Vector3.up, Vector3.forward, 16, 1.12f);
                            if (own) FollowCamera.Shake(1.7f, 0.08f);
                        }
                        break;

                    case BrunoStandBarrier.CueBarrierBreak:
                        BarrierHitFlash = 1.5f;
                        if (posVisible)
                        {
                            owner.PlayPositionalSound(BrunoBarrierShatterSfx, worldPos + Vector3.up * 1.0f, unit.TimeScale, unit.Id, volumeScale: 1.05f);
                            owner.PlayPositionalSound((ev.Id & 1u) == 0u ? BrunoGuardCrashVoice1 : BrunoGuardCrashVoice2, worldPos, unit.TimeScale, unit.Id, volumeScale: 0.88f);
                            ZipperVfx.SpawnBurstSparks(worldPos + Vector3.up * 1.05f, Vector3.up, Vector3.forward, 28, 1.38f);
                            KatakanaVfx.SpawnZipperCue(worldPos + Vector3.up * 1.20f, Vector3.forward, count: 3, scale: 1.08f);
                            if (own) FollowCamera.Shake(3.4f, 0.16f);
                        }
                        break;

                    case BrunoStandBarrier.CueBarrierPierced:
                        BarrierHitFlash = 1.2f;
                        if (posVisible)
                        {
                            owner.PlayPositionalSound(BrunoGuardSfx, worldPos + Vector3.up * 1.0f, unit.TimeScale, unit.Id, volumeScale: 0.92f);
                            ZipperVfx.SpawnBurstSparks(worldPos + Vector3.up * 1.0f, Vector3.up, Vector3.forward, 18, 1.15f);
                            if (own) FollowCamera.Shake(2.4f, 0.11f);
                        }
                        break;
                }
                return true;
            }

            public bool SyncBrunoBarrier(UnitViews owner, Entry e, Unit unit, bool hidden, bool sameTeam, float dt)
            {
                var barrier = BrunoStandBarrier.Of(unit);
                bool active = barrier != null && unit != null && unit.IsAlive && barrier.BarrierActive;

                if (BarrierHitFlash > 0f)
                    BarrierHitFlash = Mathf.Max(0f, BarrierHitFlash - dt * 4.5f);
                if (BarrierGuardIntroRem > 0f)
                    BarrierGuardIntroRem = Mathf.Max(0f, BarrierGuardIntroRem - dt);

                if (active && !hidden)
                {
                    EnsureOverlays();
                    EnsureBrunoBarrierOverlays();

                    BarrierDeployAlpha = Mathf.MoveTowards(BarrierDeployAlpha, 1f, dt * 8.5f);
                    float charge = Mathf.Clamp01(barrier.ChargeFraction);

                    Vector3 unitPos = e.Transform != null ? e.Transform.position : WorldScale.ToWorld(unit.Position);
                    Vector3 fwd = new Vector3(barrier.BarrierFacing.X, 0f, barrier.BarrierFacing.Y);
                    if (fwd.sqrMagnitude < 1e-5f) fwd = new Vector3(unit.Facing.X, 0f, unit.Facing.Y);
                    if (fwd.sqrMagnitude < 1e-5f) fwd = Vector3.forward;
                    fwd.Normalize();
                    Vector3 right = Vector3.Cross(Vector3.up, fwd).normalized;

                    // Position curved 180-degree barrier dome centered just ahead of Bruno, wrapping cleanly around Sticky Fingers!
                    Vector3 domeOrigin = unitPos + fwd * 0.24f;
                    if (BarrierRoot != null && BarrierRenderer != null)
                    {
                        if (!BarrierRoot.activeSelf) BarrierRoot.SetActive(true);
                        BarrierRoot.transform.position = domeOrigin;
                        BarrierRoot.transform.rotation = Quaternion.LookRotation(fwd, Vector3.up);
                        float popScale = Mathf.Lerp(0.84f, 1.0f, BarrierDeployAlpha);
                        BarrierRoot.transform.localScale = Vector3.one * popScale;

                        BarrierBlock.SetFloat(IdBarrierCharge, charge);
                        BarrierBlock.SetFloat(IdBarrierHitFlash, BarrierHitFlash);
                        BarrierBlock.SetFloat(IdBarrierPhase, OverlayPhase);
                        BarrierBlock.SetFloat(IdBarrierAlpha, BarrierDeployAlpha);
                        BarrierBlock.SetFloat(IdBarrierIgnoreFow, sameTeam ? 1f : 0f);
                        BarrierRenderer.SetPropertyBlock(BarrierBlock);
                    }

                    // Crisp 180-degree ground coverage arc + flanking edge ticks so the exact front/back split is unmistakable!
                    const int arcPts = 25;
                    const float groundRadius = 1.48f;
                    const float moveEpsSq = 0.02f * 0.02f;
                    Color arcStart = charge < 0.28f ? BarrierGroundLowRed : BarrierGroundGold;
                    Color arcMid = charge < 0.28f ? BarrierGroundLowRed : BarrierGroundSapphire;
                    if (BarrierGroundArc != null)
                    {
                        SetLineActive(BarrierGroundArc, true);
                        SetLineColor(BarrierGroundArc, arcStart, arcMid);
                    }
                    if (BarrierLeftTick != null)
                    {
                        SetLineActive(BarrierLeftTick, true);
                        SetLineColor(BarrierLeftTick, new Color(arcStart.r, arcStart.g, arcStart.b, 0.35f), arcStart);
                    }
                    if (BarrierRightTick != null)
                    {
                        SetLineActive(BarrierRightTick, true);
                        SetLineColor(BarrierRightTick, new Color(arcStart.r, arcStart.g, arcStart.b, 0.35f), arcStart);
                    }

                    bool geomChanged = !barrierArcGeomValid
                        || (domeOrigin - lastBarrierArcOrigin).sqrMagnitude > moveEpsSq
                        || Vector3.Dot(fwd, lastBarrierArcFwd) < 0.9999f;
                    if (geomChanged)
                    {
                        bool rotatingInPlace = barrierArcGeomValid && (unitPos - lastBarrierUnitPos).sqrMagnitude <= moveEpsSq;
                        BrunoGroundRingCache activeCache = null;
                        if (rotatingInPlace)
                        {
                            barrierGroundCache.EnsureSampled(unitPos, band0R: 0.67f, band1R: 1.60f, moveEpsilon: 0.02f);
                            activeCache = barrierGroundCache;
                        }
                        else
                        {
                            barrierGroundCache.Invalidate();
                        }

                        if (BarrierGroundArc != null)
                        {
                            if (BarrierGroundArc.positionCount != arcPts) BarrierGroundArc.positionCount = arcPts;
                            for (int i = 0; i < arcPts; i++)
                            {
                                float t = i / (float)(arcPts - 1);
                                float ang = (t - 0.5f) * Mathf.PI;
                                Vector3 pt = domeOrigin + (right * Mathf.Sin(ang) + fwd * Mathf.Cos(ang)) * groundRadius;
                                pt.y = (activeCache != null
                                    ? activeCache.SampleWorldXZ(pt.x, pt.z)
                                    : BrunoZipperVfx.SampleGroundConformed(pt.x, pt.z)) + 0.08f;
                                BarrierGroundArc.SetPosition(i, pt);
                            }
                        }

                        // Short radial boundary ticks at -90 deg and +90 deg to mark the 180-degree edge cleanly.
                        DrawBarrierSideTick(BarrierLeftTick, domeOrigin, -right, groundRadius, activeCache);
                        DrawBarrierSideTick(BarrierRightTick, domeOrigin, right, groundRadius, activeCache);

                        lastBarrierArcOrigin = domeOrigin;
                        lastBarrierArcFwd = fwd;
                        lastBarrierUnitPos = unitPos;
                        barrierArcGeomValid = true;
                    }

                    // Bruno guard stance animation: brief "guard" transition then smooth "guard_loop" hold!
                    if (e.Animation != null)
                    {
                        if (!LastBarrierActive)
                        {
                            BarrierGuardIntroRem = 0.24f;
                            string intro = ResolveClip(e.Animation, "guard");
                            if (intro != null)
                            {
                                e.ActionBaseRate = 1.45f;
                                e.ActionRemaining = 0.26f;
                                e.PlayOutRate = -1f;
                                PlayFromStart(e, intro, 1.45f * unit.TimeScale, unit.TimeScale);
                            }
                        }
                        else if (BarrierGuardIntroRem <= 0f)
                        {
                            string loop = ResolveClip(e.Animation, "guard_loop") ?? ResolveClip(e.Animation, "guard");
                            if (loop != null && e.Clip != loop)
                            {
                                e.ActionBaseRate = 1.0f;
                                e.ActionRemaining = 0.25f;
                                e.PlayOutRate = -1f;
                                PlayFromStart(e, loop, unit.TimeScale, unit.TimeScale);
                            }
                            else if (loop != null)
                            {
                                e.ActionRemaining = Mathf.Max(e.ActionRemaining, 0.15f);
                            }
                        }
                    }

                    LastBarrierActive = true;
                    return true;
                }

                if (LastBarrierActive || BarrierDeployAlpha > 0f)
                {
                    BarrierDeployAlpha = 0f;
                    LastBarrierActive = false;
                    HideBrunoBarrierOverlays();
                }
                return false;
            }

            static void DrawBarrierSideTick(LineRenderer lr, Vector3 origin, Vector3 sideDir, float radius, BrunoGroundRingCache groundCache)
            {
                if (lr == null) return;
                if (lr.positionCount != 2) lr.positionCount = 2;
                Vector3 inner = origin + sideDir * (radius * 0.42f);
                Vector3 outer = origin + sideDir * radius;
                inner.y = (groundCache != null ? groundCache.SampleWorldXZ(inner.x, inner.z) : BrunoZipperVfx.SampleGroundConformed(inner.x, inner.z)) + 0.08f;
                outer.y = (groundCache != null ? groundCache.SampleWorldXZ(outer.x, outer.z) : BrunoZipperVfx.SampleGroundConformed(outer.x, outer.z)) + 0.08f;
                lr.SetPosition(0, inner);
                lr.SetPosition(1, outer);
            }
        }

        bool ShowBrunoBarrierStandAction(Entry e, BrunoStandLoadoutView sv, Unit unit, BrunoStandCore core, bool actionChanged)
        {
            string guardClip = ResolveClip(e.Animation, "guard");
            if (guardClip != null)
            {
                var st = e.Animation[guardClip];
                if (actionChanged && e.Clip != guardClip)
                    PlayBrunoStandClip(e, unit, guardClip, 1.55f, Mathf.Max(0.35f, core.ActionRemaining));
                // Hold Sticky Fingers' crossed-arm guard peak pose cleanly while projecting the barrier!
                if (st != null && st.length > 0.01f && st.time >= st.length * 0.80f)
                {
                    st.time = st.length * 0.80f;
                    st.speed = 0f;
                    e.ActionBaseRate = 0f;
                }
                e.ActionRemaining = Mathf.Max(e.ActionRemaining, 0.16f);
            }
            return true;
        }
    }
}
