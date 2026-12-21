using System.Collections.Generic;
using Fbt.Vfx;
using UnityEngine;
using UnityEngine.Rendering;

namespace Fbt.View
{
    /// <summary>
    /// Reusable live <see cref="MdxInstance"/> renderer for WC3 <c>war3mapimported/nanaya shiki.mdx</c> (<c>e01N</c>)
    /// <c>SEQ[0]</c> (backstep-spin-overhead-knife opener) sharing <c>qiye1.fbx</c>'s exact PBR material and smooth
    /// <c>Fbt/ParticleModel</c> alpha fade. Shared between <see cref="PureNanayaGComboView"/> and
    /// <see cref="TohnoLastArcMovieChoreography"/>.
    /// </summary>
    internal sealed class TohnoNanayaOpenerRig
    {
        const float OpenerMdxUnitScale = 0.74f; // Verified millimeter match to qiye1.fbx standing height (1.905 m)
        const string MdxOpenerModel = AbilityVisual.PureNanayaOpenerModelMdx;

        static readonly int TintId = Shader.PropertyToID("_Tint");
        static readonly int GlowColorId = Shader.PropertyToID("_GlowColor");
        static readonly int AlphaId = Shader.PropertyToID("_Alpha");

        static MdxDefinition cachedOpenerDef;
        static bool openerDefAttempted;
        static MaterialPropertyBlock openerFadeBlock;

        public GameObject Root;
        Mesh mesh;
        MeshRenderer renderer;
        Material opaqueMat;
        Material fadeMat;
        MdxInstance instance;
        readonly List<Wc3DrawCommand> draws = new List<Wc3DrawCommand>(4);
        Wc3Vertex[] vertBuf = new Wc3Vertex[16384];
        Vector3[] meshVerts;
        Vector3[] meshNormals;
        Vector2[] meshUvs;
        int[] meshTris;
        float lastSampleTime = -1f;
        bool usingFade;
        float appliedAlpha = 1f;

        public static TohnoNanayaOpenerRig Spawn(GameObject qiyePrefab, string name = "PureNanayaG_OpenerE01N", bool castShadows = true)
        {
            var def = LoadOpenerDef();
            if (def == null) return null;

            Material srcMat = null;
            if (qiyePrefab != null)
            {
                var smr = qiyePrefab.GetComponentInChildren<SkinnedMeshRenderer>(true);
                if (smr != null) srcMat = smr.sharedMaterial;
            }
            if (srcMat == null) return null;

            var go = new GameObject(name) { hideFlags = HideFlags.DontSave };
            var mf = go.AddComponent<MeshFilter>();
            var mr = go.AddComponent<MeshRenderer>();
            var m = new Mesh { name = name + "_Mesh", hideFlags = HideFlags.DontSave };
            m.MarkDynamic();
            mf.sharedMesh = m;
            mr.sharedMaterial = srcMat;
            mr.shadowCastingMode = castShadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            mr.receiveShadows = castShadows;

            var inst = new MdxInstance(def, 1) { UnitScale = OpenerMdxUnitScale };
            inst.SetSequence(0);

            return new TohnoNanayaOpenerRig
            {
                Root = go,
                mesh = m,
                renderer = mr,
                opaqueMat = srcMat,
                instance = inst,
                defaultShadows = castShadows,
            };
        }

        bool defaultShadows = true;

        static MdxDefinition LoadOpenerDef()
        {
            if (!openerDefAttempted)
            {
                openerDefAttempted = true;
                string stem = MdxPath.StripExtension(MdxOpenerModel);
                var ta = Resources.Load<TextAsset>($"wc3/{stem}.mdx") ?? Resources.Load<TextAsset>($"wc3/{stem}");
                if (ta != null && ta.bytes != null && ta.bytes.Length > 0)
                    cachedOpenerDef = MdxDefinition.Parse(MdxOpenerModel, ta.bytes);
            }
            return cachedOpenerDef;
        }

        public void Sample(float sampleTime)
        {
            if (instance == null || mesh == null) return;
            sampleTime = Mathf.Clamp(sampleTime, 0f, 0.30f);
            if (Mathf.Abs(sampleTime - lastSampleTime) < 1e-4f)
                return;

            if (lastSampleTime < 0f || sampleTime < lastSampleTime - 1e-4f)
            {
                instance.Reset(1);
                instance.UnitScale = OpenerMdxUnitScale;
                instance.SetSequence(0);
                if (sampleTime > 1e-5f) instance.Step(sampleTime);
            }
            else
            {
                float delta = sampleTime - lastSampleTime;
                if (delta > 1e-5f) instance.Step(delta);
            }
            lastSampleTime = sampleTime;

            draws.Clear();
            int vcount = 0;
            var rv = default(RenderView);
            instance.Fill(in rv, 1f, ref vertBuf, ref vcount, draws, false, false, false);

            int totalVerts = 0;
            for (int i = 0; i < draws.Count; i++)
            {
                if (!draws[i].IsEmitter && draws[i].VertexCount >= 3)
                    totalVerts += draws[i].VertexCount;
            }
            if (totalVerts < 3) return;

            if (meshVerts == null || meshVerts.Length != totalVerts)
            {
                meshVerts = new Vector3[totalVerts];
                meshNormals = new Vector3[totalVerts];
                meshUvs = new Vector2[totalVerts];
                meshTris = new int[totalVerts];
                for (int k = 0; k + 2 < totalVerts; k += 3)
                {
                    meshTris[k] = k;
                    meshTris[k + 1] = k + 2;
                    meshTris[k + 2] = k + 1;
                }
            }

            int dst = 0;
            for (int i = 0; i < draws.Count; i++)
            {
                var d = draws[i];
                if (d.IsEmitter || d.VertexCount < 3) continue;
                for (int k = 0; k < d.VertexCount; k++)
                {
                    var sv = vertBuf[d.VertexStart + k];
                    meshVerts[dst] = new Vector3(-sv.Position.Y * 0.01f, sv.Position.Z * 0.01f, sv.Position.X * 0.01f);
                    var n = new Vector3(-sv.Normal.Y, sv.Normal.Z, sv.Normal.X);
                    meshNormals[dst] = n.sqrMagnitude > 1e-6f ? n.normalized : Vector3.up;
                    meshUvs[dst] = new Vector2(sv.Uv.X, 1f - sv.Uv.Y);
                    dst++;
                }
            }

            mesh.Clear();
            mesh.vertices = meshVerts;
            mesh.normals = meshNormals;
            mesh.uv = meshUvs;
            mesh.triangles = meshTris;
            mesh.RecalculateBounds();
        }

        public void SetAlpha(float alpha)
        {
            alpha = Mathf.Clamp01(alpha);
            if (Root == null || renderer == null) return;
            if (Mathf.Abs(alpha - appliedAlpha) < 0.004f) return;
            appliedAlpha = alpha;

            bool show = alpha > 0.01f;
            if (Root.activeSelf != show) Root.SetActive(show);
            if (!show) return;

            if (alpha < 0.985f)
            {
                if (fadeMat == null)
                {
                    var shader = ViewRuntimeUtils.ResolveShader(null, "Fbt/ParticleModel");
                    if (shader != null)
                    {
                        fadeMat = VfxModelDrawer.CreateParticleModelMaterial(shader, opaqueMat, "PureNanayaOpenerFade ");
                        if (fadeMat != null) fadeMat.hideFlags = HideFlags.DontSave;
                    }
                }
                if (fadeMat == null) return;
                if (!usingFade)
                {
                    usingFade = true;
                    renderer.sharedMaterial = fadeMat;
                    renderer.shadowCastingMode = ShadowCastingMode.Off;
                }
                if (openerFadeBlock == null) openerFadeBlock = new MaterialPropertyBlock();
                openerFadeBlock.Clear();
                openerFadeBlock.SetColor(TintId, Color.white);
                openerFadeBlock.SetColor(GlowColorId, Color.clear);
                openerFadeBlock.SetFloat(AlphaId, alpha);
                renderer.SetPropertyBlock(openerFadeBlock);
            }
            else if (usingFade)
            {
                usingFade = false;
                renderer.SetPropertyBlock(null);
                renderer.sharedMaterial = opaqueMat;
                renderer.shadowCastingMode = defaultShadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            }
        }

        public void DestroyRig()
        {
            ViewRuntimeUtils.DestroySafe(ref fadeMat);
            ViewRuntimeUtils.DestroySafe(ref mesh);
            ViewRuntimeUtils.DestroySafe(ref Root);
            renderer = null;
            opaqueMat = null;
            instance = null;
            lastSampleTime = -1f;
            usingFade = false;
            appliedAlpha = 1f;
        }
    }
}
