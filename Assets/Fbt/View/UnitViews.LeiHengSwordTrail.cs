using System.Collections.Generic;
using Fbt.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace Fbt.View
{
    public sealed partial class UnitViews
    {
        enum LeiHengTrailMode : byte
        {
            Off = 0,
            Dash = 1,
        }

        struct LeiHengTrailNode
        {
            public Vector3 Pos;
            public float Age;
            public float LifeSpan;
            public float ArcDist;
            public float HalfWidth;
            public float SavageMix;
            public float HeatBoost;
            public float SteelMix;
            public int StripId;
        }

        struct LeiHengTrailSpine
        {
            public Vector3 Pos;
            public float NormAge;
            public float ArcDist;
            public float HalfWidth;
            public float SavageMix;
            public float HeatBoost;
            public float SteelMix;
        }

        sealed class LeiHengSwordTrailRig
        {
            public GameObject Root;
            public Mesh Mesh;
            public MeshRenderer BackMr;
            public MeshRenderer AddMr;
            public readonly List<LeiHengTrailNode> Nodes = new List<LeiHengTrailNode>(96);
            public int ActiveStripId = -1;
            public int NextStripId = 1;
            public Vector3 PrevWorldPos;
            public bool HasPrevPos;
            public bool WasEmitting;
            public int LastStripKey = -1;
            public float PrevDashElapsed = -1f;
            public bool Visible;
        }

        const float LhTrailHeightOffset = 0.96f;
        const float LhTrailTeleportDistSq = 36f; // 6.0 m single-frame jump = teleport break
        const float LhTrailMinStepDist = 0.08f;

        static readonly float[] LhComboPassDashEnds = { 0.28f, 0.32f, 0.33f, 0.33f, 0.42f };

        static Material lhSwordTrailBackMat;
        static Material lhSwordTrailAddMat;

        // Shared main-thread scratch buffers for zero-GC LateUpdate mesh generation
        static readonly List<LeiHengTrailSpine> lhTrailSpineBuf = new List<LeiHengTrailSpine>(128);
        static readonly List<Vector3> lhTrailVerts = new List<Vector3>(256);
        static readonly List<Vector2> lhTrailUv0 = new List<Vector2>(256);
        static readonly List<Vector2> lhTrailUv1 = new List<Vector2>(256);
        static readonly List<Color> lhTrailCols = new List<Color>(256);
        static readonly List<int> lhTrailTris = new List<int>(768);

        static void EnsureLeiHengSwordTrailAssets()
        {
            EnsureSharedLeiHengVfxAssets();
            if (lhSwordTrailBackMat != null) return;

            var sh = ResolveLeiHengShader("Fbt/LeiHengVfx", "Vfx/LeiHengVfxRef");
            var mainTex = LoadLeiHengTex("FX_Tex_Line2");
            var noiseTex = LoadLeiHengTex("fx_t_noise_16_hw");
            var dissTex = LoadLeiHengTex("fx_t_noise_20_hw");

            lhSwordTrailBackMat = MakeLeiHengMat(sh, "LeiHengSwordTrailBack", 3051);
            ConfigureLeiHengSwordTrailMat(lhSwordTrailBackMat, mainTex, noiseTex, dissTex, additive: false);

            lhSwordTrailAddMat = MakeLeiHengMat(sh, "LeiHengSwordTrailAdd", 3055);
            ConfigureLeiHengSwordTrailMat(lhSwordTrailAddMat, mainTex, noiseTex, dissTex, additive: true);
        }

        static void ConfigureLeiHengSwordTrailMat(Material mat, Texture2D mainTex, Texture2D noiseTex, Texture2D dissTex, bool additive)
        {
            mat.SetFloat("_Mode", 5f);
            mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            mat.SetFloat("_DstBlend", (float)(additive ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
            mat.SetTexture(LhMainTexId, mainTex);
            mat.SetTexture(LhNoiseTexId, noiseTex);
            mat.SetTexture(LhDissolveTexId, dissTex);
            // Stretched longitudinal fire noise along arcDist (0.48 cycles/m) x sharper radial streaks (2.35)
            mat.SetVector(LhNoiseParamsId, new Vector4(0.48f, 2.35f, 5.4f, 0f));
            mat.SetFloat(LhWarpStrengthId, 0.0f);
            mat.SetFloat(LhIntensityId, additive ? 1.22f : 1.0f);
            mat.SetFloat(LhAlphaId, additive ? 1.0f : 0.94f);
        }

        static void DisposeLeiHengSwordTrailAssets()
        {
            DestroyRuntimeObj(ref lhSwordTrailBackMat);
            DestroyRuntimeObj(ref lhSwordTrailAddMat);
        }

        LeiHengSwordTrailRig CreateLeiHengSwordTrailRig()
        {
            EnsureLeiHengSwordTrailAssets();
            var root = new GameObject("LeiHengSwordJetTrail");
            root.transform.SetParent(EnsureLeiHengFxRoot(), false);
            root.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            root.transform.localScale = Vector3.one;

            var mesh = new Mesh { name = "LeiHengSwordJetTrailMesh", hideFlags = HideFlags.HideAndDontSave };
            mesh.MarkDynamic();

            var backMr = CreateLeiHengRigRenderer(root.transform, "TrailBack", mesh, lhSwordTrailBackMat, Vector3.zero);
            var addMr = CreateLeiHengRigRenderer(root.transform, "TrailAdd", mesh, lhSwordTrailAddMat, Vector3.zero);
            root.SetActive(false);

            return new LeiHengSwordTrailRig
            {
                Root = root,
                Mesh = mesh,
                BackMr = backMr,
                AddMr = addMr,
            };
        }

        static void HideLeiHengSwordTrailRig(LeiHengSwordTrailRig rig)
        {
            if (rig == null) return;
            rig.Visible = false;
            rig.Nodes.Clear();
            rig.ActiveStripId = -1;
            rig.HasPrevPos = false;
            rig.WasEmitting = false;
            rig.LastStripKey = -1;
            rig.PrevDashElapsed = -1f;
            if (rig.Mesh != null) rig.Mesh.Clear(false);
            if (rig.Root != null && rig.Root.activeSelf) rig.Root.SetActive(false);
        }

        static void DestroyLeiHengSwordTrailRig(ref LeiHengSwordTrailRig rig)
        {
            if (rig == null) return;
            if (rig.Mesh != null)
            {
                if (Application.isPlaying) Destroy(rig.Mesh);
                else DestroyImmediate(rig.Mesh);
                rig.Mesh = null;
            }
            if (rig.Root != null) Destroy(rig.Root);
            rig = null;
        }

        static LeiHengTrailMode ResolveLeiHengSwordTrailState(
            Unit unit,
            out LeiHengAmmoKind trailAmmo, out bool comboOverdrive, out int stripKey, out float dashElapsed)
        {
            trailAmmo = LeiHengAmmoKind.None;
            comboOverdrive = false;
            stripKey = -1;
            dashElapsed = -1f;
            if (unit == null || !unit.IsAlive || Simulation.IsEffectivelyStunned(unit)) return LeiHengTrailMode.Off;
            if (unit.Casting is LeiHengD or LeiHengF) return LeiHengTrailMode.Off;

            var gc = LeiHengCombo.Of(unit);
            if (unit.Casting is LeiHengCombo) return LeiHengTrailMode.Off;
            if (gc != null && gc.Active)
            {
                if (gc.Stage == LeiHengComboStage.Rush)
                {
                    trailAmmo = LeiHengAmmoKind.Savage;
                    comboOverdrive = true;
                    stripKey = 100;
                    dashElapsed = unit.Dash?.Elapsed ?? -1f;
                    return LeiHengTrailMode.Dash;
                }
                if (gc.Stage == LeiHengComboStage.FlurryPass && gc.PassIndex >= 1)
                {
                    int passIdx = Mathf.Clamp(gc.PassIndex, 0, LhComboPassDashEnds.Length - 1);
                    if (gc.StageProgress <= LhComboPassDashEnds[passIdx] + 0.04f)
                    {
                        trailAmmo = LeiHengAmmoKind.Savage;
                        comboOverdrive = true;
                        stripKey = 110 + gc.PassIndex;
                        return LeiHengTrailMode.Dash;
                    }
                    return LeiHengTrailMode.Off;
                }
                if (gc.Stage == LeiHengComboStage.AerialBlitz)
                {
                    trailAmmo = LeiHengAmmoKind.Savage;
                    comboOverdrive = true;
                    stripKey = 120;
                    return LeiHengTrailMode.Dash;
                }
                return LeiHengTrailMode.Off;
            }

            Ability dashAb = unit.Dash != null && (uint)unit.Dash.AbilityIndex < (uint)unit.Abilities.Count
                ? unit.Abilities[unit.Dash.AbilityIndex]
                : null;
            if (dashAb is LeiHengSlashDashBase sdDash)
            {
                trailAmmo = sdDash.ActiveDashAmmo;
                stripKey = 10 + unit.Dash.AbilityIndex;
                dashElapsed = unit.Dash.Elapsed;
                return LeiHengTrailMode.Dash;
            }
            if (dashAb is LeiHengT tDash)
            {
                trailAmmo = tDash.ActiveDashAmmo;
                stripKey = 20 + tDash.UsesRemaining;
                dashElapsed = unit.Dash.Elapsed;
                return LeiHengTrailMode.Dash;
            }
            if (dashAb is LeiHengR rDash)
            {
                trailAmmo = rDash.LeapAmmo;
                stripKey = 30;
                dashElapsed = unit.Dash.Elapsed;
                return LeiHengTrailMode.Dash;
            }

            var lr = LeiHengR.Of(unit);
            if (lr != null && lr.Leaping)
            {
                trailAmmo = lr.LeapAmmo;
                stripKey = 30;
                return LeiHengTrailMode.Dash;
            }

            return LeiHengTrailMode.Off;
        }

        void UpdateLeiHengSwordTrailRig(
            Entry e, LeiHengFxState fx,
            LeiHengTrailMode mode, LeiHengAmmoKind ammo, bool comboOverdrive, int stripKey, float dashElapsed,
            float clock, Camera cam)
        {
            if (e == null || e.Transform == null) return;
            var rig = fx.SwordTrail;
            if (mode == LeiHengTrailMode.Off && rig == null) return;

            if (rig == null || rig.Root == null)
                fx.SwordTrail = rig = CreateLeiHengSwordTrailRig();

            float dt = wasWorldPaused ? 0f : frameDt * clock;
            if (dt > 0f) AgeLeiHengTrailNodes(rig.Nodes, dt, rig.WasEmitting ? rig.ActiveStripId : -1);

            bool isDash = mode == LeiHengTrailMode.Dash;
            bool dashRestarted = isDash && dashElapsed >= 0f && rig.PrevDashElapsed >= 0f && dashElapsed < rig.PrevDashElapsed - 1e-4f;
            bool forceNewStrip = isDash && (stripKey != rig.LastStripKey || dashRestarted);

            // Anchor strictly to the unit's clean dash trajectory (waist/blade centerline) so dash lines stay razor-straight!
            Vector3 worldPos = e.Transform.position + Vector3.up * LhTrailHeightOffset;
            bool jumped = rig.HasPrevPos && (worldPos - rig.PrevWorldPos).sqrMagnitude > LhTrailTeleportDistSq;
            float moveDist = rig.HasPrevPos && !jumped ? Vector3.Distance(worldPos, rig.PrevWorldPos) : 0f;
            bool emitNow = !wasWorldPaused && isDash;

            if (emitNow)
            {
                bool isSav = ammo == LeiHengAmmoKind.Savage || comboOverdrive;
                bool isSteel = ammo == LeiHengAmmoKind.None && !comboOverdrive;

                float hw   = comboOverdrive ? 0.62f : (isSav ? 0.54f : (isSteel ? 0.30f : 0.48f));
                float life = comboOverdrive ? 0.72f : (isSav ? 0.64f : (isSteel ? 0.40f : 0.56f));
                float heat = comboOverdrive ? 1.18f : (isSav ? 1.06f : (isSteel ? 0.72f : 1.00f));
                float savageMix = isSav ? 1f : 0f;
                float steelMix = isSteel ? 1f : 0f;

                bool startFresh = !rig.WasEmitting || rig.ActiveStripId < 0 || jumped || forceNewStrip;
                if (startFresh)
                {
                    rig.ActiveStripId = rig.NextStripId++;
                    if (!jumped && rig.HasPrevPos && moveDist >= 0.03f)
                    {
                        rig.Nodes.Add(MakeTrailNode(rig.PrevWorldPos, Mathf.Min(dt, life * 0.25f), life, 0f, hw, savageMix, heat, steelMix, rig.ActiveStripId));
                        rig.Nodes.Add(MakeTrailNode(worldPos, 0f, life, moveDist, hw, savageMix, heat, steelMix, rig.ActiveStripId));
                    }
                    else
                    {
                        rig.Nodes.Add(MakeTrailNode(worldPos, 0f, life, 0f, hw, savageMix, heat, steelMix, rig.ActiveStripId));
                    }
                }
                else
                {
                    int lastIdx = rig.Nodes.Count - 1;
                    if (lastIdx >= 0 && rig.Nodes[lastIdx].StripId == rig.ActiveStripId)
                    {
                        var last = rig.Nodes[lastIdx];
                        float step = Vector3.Distance(last.Pos, worldPos);
                        if (step >= LhTrailMinStepDist)
                            rig.Nodes.Add(MakeTrailNode(worldPos, 0f, life, last.ArcDist + step, hw, savageMix, heat, steelMix, rig.ActiveStripId));
                        else if (step > 1e-4f)
                            rig.Nodes[lastIdx] = MakeTrailNode(worldPos, 0f, life, last.ArcDist + step, hw, savageMix, heat, steelMix, rig.ActiveStripId);
                    }
                    else
                    {
                        rig.Nodes.Add(MakeTrailNode(worldPos, 0f, life, 0f, hw, savageMix, heat, steelMix, rig.ActiveStripId));
                    }
                }
            }
            else if (rig.WasEmitting)
            {
                rig.ActiveStripId = -1;
            }

            rig.PrevWorldPos = worldPos;
            rig.HasPrevPos = true;
            rig.WasEmitting = emitNow;
            rig.LastStripKey = stripKey;
            rig.PrevDashElapsed = isDash ? dashElapsed : -1f;

            if (rig.Nodes.Count < 2)
            {
                if (rig.Visible)
                {
                    rig.Visible = false;
                    rig.Mesh.Clear(false);
                    if (rig.Root.activeSelf) rig.Root.SetActive(false);
                }
                return;
            }

            Vector3 camPos = cam != null ? cam.transform.position : (worldPos + new Vector3(0f, 16f, -10f));
            Vector3 camUp = cam != null ? cam.transform.up : Vector3.up;

            RebuildLeiHengSwordTrailMesh(rig, camPos, camUp);
            if (lhTrailVerts.Count < 4 || lhTrailTris.Count < 6)
            {
                if (rig.Visible)
                {
                    rig.Visible = false;
                    if (rig.Root.activeSelf) rig.Root.SetActive(false);
                }
                return;
            }

            if (!rig.Root.activeSelf) rig.Root.SetActive(true);
            rig.Visible = true;

            block.Clear();
            block.SetFloat(LhPhaseId, fx.Phase);
            block.SetFloat(LhIntensityId, 1.0f);
            block.SetFloat(LhAlphaId, 0.94f);
            rig.BackMr.SetPropertyBlock(block);

            block.SetFloat(LhIntensityId, 1.22f);
            block.SetFloat(LhAlphaId, 1.0f);
            rig.AddMr.SetPropertyBlock(block);
        }

        static void AgeLeiHengTrailNodes(List<LeiHengTrailNode> nodes, float dt, int activeStripId)
        {
            int count = nodes.Count;
            if (count == 0) return;

            for (int i = 0; i < count; i++)
            {
                var n = nodes[i];
                n.Age += dt;
                nodes[i] = n;
            }

            int write = 0;
            for (int i = 0; i < count; i++)
            {
                var cur = nodes[i];
                if (cur.Age < cur.LifeSpan)
                {
                    nodes[write++] = cur;
                    continue;
                }
                // Slide expired tail edge smoothly toward the next live node in the same strip (no chunk popping!).
                if (i + 1 < count && nodes[i + 1].StripId == cur.StripId && nodes[i + 1].Age < nodes[i + 1].LifeSpan)
                {
                    var next = nodes[i + 1];
                    float span = cur.Age - next.Age;
                    float frac = span > 1e-5f ? Mathf.Clamp01((cur.Age - cur.LifeSpan) / span) : 1f;
                    cur.Pos = Vector3.Lerp(cur.Pos, next.Pos, frac);
                    cur.ArcDist = Mathf.Lerp(cur.ArcDist, next.ArcDist, frac);
                    cur.HalfWidth = Mathf.Lerp(cur.HalfWidth, next.HalfWidth, frac);
                    cur.SavageMix = Mathf.Lerp(cur.SavageMix, next.SavageMix, frac);
                    cur.HeatBoost = Mathf.Lerp(cur.HeatBoost, next.HeatBoost, frac);
                    cur.SteelMix = Mathf.Lerp(cur.SteelMix, next.SteelMix, frac);
                    cur.Age = cur.LifeSpan;
                    nodes[write++] = cur;
                }
            }
            if (write < count) nodes.RemoveRange(write, count - write);

            // Drop orphaned single-node CLOSED strips while keeping an active strip's first node alive.
            count = nodes.Count;
            if (count == 0) return;
            write = 0;
            for (int i = 0; i < count; i++)
            {
                int id = nodes[i].StripId;
                bool keep = id == activeStripId
                    || (i > 0 && nodes[i - 1].StripId == id)
                    || (i + 1 < count && nodes[i + 1].StripId == id);
                if (keep) nodes[write++] = nodes[i];
            }
            if (write < count) nodes.RemoveRange(write, count - write);
        }

        static void RebuildLeiHengSwordTrailMesh(LeiHengSwordTrailRig rig, Vector3 camPos, Vector3 camUp)
        {
            lhTrailVerts.Clear();
            lhTrailUv0.Clear();
            lhTrailUv1.Clear();
            lhTrailCols.Clear();
            lhTrailTris.Clear();

            var nodes = rig.Nodes;
            int nCount = nodes.Count;
            if (nCount < 2)
            {
                rig.Mesh.Clear(false);
                return;
            }

            Vector3 bMin = new Vector3(float.MaxValue, float.MaxValue, float.MaxValue);
            Vector3 bMax = new Vector3(float.MinValue, float.MinValue, float.MinValue);

            int start = 0;
            while (start < nCount)
            {
                int stripId = nodes[start].StripId;
                int end = start + 1;
                while (end < nCount && nodes[end].StripId == stripId) end++;
                if (end - start >= 2)
                {
                    bool isClosed = !rig.WasEmitting || rig.ActiveStripId != stripId;
                    float seed = (stripId * 0.271f) % 1f;
                    EmitLeiHengTrailStrip(nodes, start, end, seed, isClosed, camPos, camUp, ref bMin, ref bMax);
                }
                start = end;
            }

            var mesh = rig.Mesh;
            mesh.Clear(false);
            if (lhTrailVerts.Count < 4 || lhTrailTris.Count < 6) return;

            mesh.SetVertices(lhTrailVerts);
            mesh.SetUVs(0, lhTrailUv0);
            mesh.SetUVs(1, lhTrailUv1);
            mesh.SetColors(lhTrailCols);
            mesh.SetTriangles(lhTrailTris, 0, calculateBounds: false);
            Vector3 pad = new Vector3(0.5f, 0.5f, 0.5f);
            mesh.bounds = new Bounds((bMin + bMax) * 0.5f, Vector3.Max(bMax - bMin, Vector3.zero) + pad * 2f);
        }

        static void EmitLeiHengTrailStrip(
            List<LeiHengTrailNode> nodes, int start, int end, float seed, bool isClosed,
            Vector3 camPos, Vector3 camUp, ref Vector3 bMin, ref Vector3 bMax)
        {
            lhTrailSpineBuf.Clear();
            lhTrailSpineBuf.Add(ToSpine(nodes[start]));

            for (int i = start; i + 1 < end; i++)
            {
                var a = nodes[i];
                var b = nodes[i + 1];
                float dist = Vector3.Distance(a.Pos, b.Pos);
                if (dist <= 1e-4f) continue;

                // Keep straight dash segments purely linear; smoothly subdivide only curved vertical arcs (R leap / G AerialBlitz).
                Vector3 pPrev = i > start ? nodes[i - 1].Pos : a.Pos;
                Vector3 pNext = i + 2 < end ? nodes[i + 2].Pos : b.Pos;
                Vector3 chordDir = (b.Pos - a.Pos) / dist;
                bool curved = false;
                if (i > start)
                {
                    Vector3 prevSeg = a.Pos - pPrev;
                    if (prevSeg.sqrMagnitude > 1e-6f && Vector3.Dot(prevSeg.normalized, chordDir) < 0.992f)
                        curved = true;
                }
                if (!curved && i + 2 < end)
                {
                    Vector3 nextSeg = pNext - b.Pos;
                    if (nextSeg.sqrMagnitude > 1e-6f && Vector3.Dot(chordDir, nextSeg.normalized) < 0.992f)
                        curved = true;
                }

                int steps = !curved ? (dist > 1.2f ? 2 : 1) : (dist <= 0.45f ? 2 : dist <= 1.1f ? 3 : 4);
                if (steps == 1)
                {
                    lhTrailSpineBuf.Add(ToSpine(b));
                    continue;
                }

                Vector3 m1 = curved ? ClampedTrailTangent(pPrev, a.Pos, b.Pos) : Vector3.zero;
                Vector3 m2 = curved ? ClampedTrailTangent(a.Pos, b.Pos, pNext) : Vector3.zero;
                float normA = a.LifeSpan > 1e-4f ? Mathf.Clamp01(a.Age / a.LifeSpan) : 1f;
                float normB = b.LifeSpan > 1e-4f ? Mathf.Clamp01(b.Age / b.LifeSpan) : 1f;
                float invSteps = 1f / steps;
                for (int k = 1; k <= steps; k++)
                {
                    float t = k * invSteps;
                    Vector3 pos = k == steps ? b.Pos : (curved ? EvalHermite(a.Pos, m1, m2, b.Pos, t) : Vector3.Lerp(a.Pos, b.Pos, t));
                    lhTrailSpineBuf.Add(new LeiHengTrailSpine
                    {
                        Pos = pos,
                        NormAge = Mathf.Lerp(normA, normB, t),
                        ArcDist = Mathf.Lerp(a.ArcDist, b.ArcDist, t),
                        HalfWidth = Mathf.Lerp(a.HalfWidth, b.HalfWidth, t),
                        SavageMix = Mathf.Lerp(a.SavageMix, b.SavageMix, t),
                        HeatBoost = Mathf.Lerp(a.HeatBoost, b.HeatBoost, t),
                        SteelMix = Mathf.Lerp(a.SteelMix, b.SteelMix, t),
                    });
                }
            }

            int spCount = lhTrailSpineBuf.Count;
            if (spCount < 2) return;

            float minArc = lhTrailSpineBuf[0].ArcDist;
            float maxArc = lhTrailSpineBuf[spCount - 1].ArcDist;
            float totalLen = Mathf.Max(0.01f, maxArc - minArc);
            float originFadeSpan = Mathf.Min(0.85f, totalLen * 0.35f);
            float headFadeSpan = Mathf.Min(isClosed ? 0.55f : 0.25f, totalLen * 0.35f);

            int baseVert = lhTrailVerts.Count;
            Vector3 prevSide = Vector3.right;
            bool hasPrevSide = false;

            for (int k = 0; k < spCount; k++)
            {
                var sp = lhTrailSpineBuf[k];
                Vector3 tan;
                if (k == 0) tan = lhTrailSpineBuf[1].Pos - sp.Pos;
                else if (k == spCount - 1) tan = sp.Pos - lhTrailSpineBuf[k - 1].Pos;
                else tan = lhTrailSpineBuf[k + 1].Pos - lhTrailSpineBuf[k - 1].Pos;

                if (tan.sqrMagnitude < 1e-8f) tan = Vector3.forward;
                else tan.Normalize();

                Vector3 toCam = camPos - sp.Pos;
                if (toCam.sqrMagnitude < 1e-6f) toCam = Vector3.up;
                else toCam.Normalize();

                Vector3 side = Vector3.Cross(tan, toCam);
                if (side.sqrMagnitude < 1e-4f) side = Vector3.Cross(tan, camUp);
                if (side.sqrMagnitude < 1e-4f) side = Vector3.right;
                side.Normalize();
                if (hasPrevSide && Vector3.Dot(side, prevSide) < 0f) side = -side;
                prevSide = side;
                hasPrevSide = true;

                // Crisp aerodynamic spear-line profile: sharp point at launch -> full supersonic beam -> sleek point at head
                float age = sp.NormAge;
                float ageProfile = Mathf.Lerp(1.00f, 0.38f, Mathf.Pow(age, 1.10f));

                float distFromTail = Mathf.Max(0f, sp.ArcDist - minArc);
                float originT = originFadeSpan > 1e-4f ? Mathf.Clamp01(distFromTail / originFadeSpan) : 1f;
                float originSmooth = originT * originT * (3f - 2f * originT);
                float originWidth = Mathf.Lerp(0.06f, 1.0f, originSmooth);
                float originAlpha = originSmooth;

                float distToHead = Mathf.Max(0f, maxArc - sp.ArcDist);
                float headT = headFadeSpan > 1e-4f ? Mathf.Clamp01(distToHead / headFadeSpan) : 1f;
                float headSmooth = headT * headT * (3f - 2f * headT);
                float headWidth = isClosed ? Mathf.Lerp(0.08f, 1.0f, headSmooth) : Mathf.Lerp(0.45f, 1.0f, headSmooth);
                float headAlpha = isClosed ? headSmooth : Mathf.Lerp(0.45f, 1.0f, headSmooth);

                float w = sp.HalfWidth * ageProfile * originWidth * headWidth;
                Vector3 v0 = sp.Pos - side * w;
                Vector3 v1 = sp.Pos + side * w;

                bMin = Vector3.Min(bMin, Vector3.Min(v0, v1));
                bMax = Vector3.Max(bMax, Vector3.Max(v0, v1));

                var col = new Color(sp.SavageMix, sp.HeatBoost, sp.SteelMix, originAlpha * headAlpha);
                lhTrailVerts.Add(v0);
                lhTrailVerts.Add(v1);
                lhTrailUv0.Add(new Vector2(age, 0f));
                lhTrailUv0.Add(new Vector2(age, 1f));
                lhTrailUv1.Add(new Vector2(sp.ArcDist, seed));
                lhTrailUv1.Add(new Vector2(sp.ArcDist, seed));
                lhTrailCols.Add(col);
                lhTrailCols.Add(col);

                if (k > 0)
                {
                    int prevIdx = baseVert + (k - 1) * 2;
                    int curIdx = baseVert + k * 2;
                    lhTrailTris.Add(prevIdx);
                    lhTrailTris.Add(curIdx);
                    lhTrailTris.Add(curIdx + 1);
                    lhTrailTris.Add(prevIdx);
                    lhTrailTris.Add(curIdx + 1);
                    lhTrailTris.Add(prevIdx + 1);
                }
            }
        }

        static LeiHengTrailNode MakeTrailNode(
            Vector3 pos, float age, float life, float arcDist, float hw,
            float savageMix, float heat, float steelMix, int stripId) => new LeiHengTrailNode
        {
            Pos = pos, Age = age, LifeSpan = life, ArcDist = arcDist, HalfWidth = hw,
            SavageMix = savageMix, HeatBoost = heat, SteelMix = steelMix, StripId = stripId,
        };

        static LeiHengTrailSpine ToSpine(in LeiHengTrailNode n) => new LeiHengTrailSpine
        {
            Pos = n.Pos,
            NormAge = n.LifeSpan > 1e-4f ? Mathf.Clamp01(n.Age / n.LifeSpan) : 1f,
            ArcDist = n.ArcDist,
            HalfWidth = n.HalfWidth,
            SavageMix = n.SavageMix,
            HeatBoost = n.HeatBoost,
            SteelMix = n.SteelMix,
        };

        static Vector3 ClampedTrailTangent(Vector3 prev, Vector3 curr, Vector3 next)
        {
            float dPrev = (curr - prev).sqrMagnitude;
            float dNext = (next - curr).sqrMagnitude;
            if (dPrev <= 1e-6f && dNext <= 1e-6f) return Vector3.zero;
            Vector3 tan = dPrev <= 1e-6f ? (next - curr) * 0.5f
                : dNext <= 1e-6f ? (curr - prev) * 0.5f
                : (next - prev) * 0.5f;
            float minChordSq = dPrev <= 1e-6f ? dNext : dNext <= 1e-6f ? dPrev : Mathf.Min(dPrev, dNext);
            float tanLenSq = tan.sqrMagnitude;
            if (tanLenSq > minChordSq && tanLenSq > 1e-12f)
                tan *= Mathf.Sqrt(minChordSq / tanLenSq);
            return tan;
        }

        static Vector3 EvalHermite(Vector3 p0, Vector3 m0, Vector3 m1, Vector3 p1, float t)
        {
            float t2 = t * t;
            float t3 = t2 * t;
            return (2f * t3 - 3f * t2 + 1f) * p0
                + (t3 - 2f * t2 + t) * m0
                + (-2f * t3 + 3f * t2) * p1
                + (t3 - t2) * m1;
        }
    }
}
