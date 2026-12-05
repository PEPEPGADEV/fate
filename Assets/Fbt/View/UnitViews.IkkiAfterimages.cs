using System.Collections.Generic;
using UnityEngine;

namespace Fbt.View
{
    public sealed partial class UnitViews
    {
        sealed class IkkiAfterimageClone
        {
            public GameObject Prefab;
            public GameObject Root;
            public Animation Animation;
            public Bodygroups Bodygroups;
            public Renderer[] Renderers;
            public Renderer HarpoonRenderer;
            public string Clip;
            public float AnimTime;
            public float AnimRate;
            public float FreezeRemaining;
            public float FadeDelay;
            public float FadePerSecond;
            public float Alpha;
            public Color Tint;
            public Color Glow;
            public float TimeScale = 1f;
            public int OwnerEntryIndex = -1;
            public bool HideWithOwner = true;
            public bool Active;
        }

        static readonly Color DefaultAfterimageTint = new Color(1.15f, 1.18f, 1.25f, 1f);
        static readonly int AfterimageTintId = Shader.PropertyToID("_Tint");
        static readonly int AfterimageGlowId = Shader.PropertyToID("_GlowColor");
        static readonly int AfterimageAlphaId = Shader.PropertyToID("_Alpha");
        readonly List<IkkiAfterimageClone> ikkiAfterimagePool = new List<IkkiAfterimageClone>();
        readonly Dictionary<Material, Material> ikkiAfterimageMaterials = new Dictionary<Material, Material>();
        Shader ikkiAfterimageShader;
        int lastAfterimageStepFrame = -1;

        internal void SpawnIkkiAfterimage(GameObject prefab, Vector3 position, Quaternion rotation, string clipName, float clipTime,
            int ownerEntryIndex = -1, float timeScale = 1f, float animRate = -1f, float freezeDuration = 0.10f,
            float startAlpha = 0.72f, float fadeDelay = 0f, float fadeDuration = 0.95f,
            Color? tint = null, bool hideHarpoon = false, Color? glow = null, System.Action<Transform> postSamplePose = null,
            bool hideWithOwner = true)
        {
            if (prefab == null) return;
            if (ikkiAfterimageShader == null) ikkiAfterimageShader = Shader.Find("Fbt/ParticleModel");
            if (ikkiAfterimageShader == null) return;

            IkkiAfterimageClone clone = null;
            for (int i = 0; i < ikkiAfterimagePool.Count; i++)
            {
                var c = ikkiAfterimagePool[i];
                if (!c.Active && c.Prefab == prefab && c.Root != null) { clone = c; break; }
            }
            if (clone == null)
            {
                var root = Instantiate(prefab, transform);
                root.name = "Hero Afterimage";
                var anim = root.GetComponent<Animation>();
                if (anim != null) { anim.playAutomatically = false; anim.Stop(); anim.cullingType = AnimationCullingType.AlwaysAnimate; }
                var bg = root.GetComponent<Bodygroups>();
                if (bg == null) bg = root.AddComponent<Bodygroups>();
                var renderers = root.GetComponentsInChildren<Renderer>(true);
                bg.Init(renderers);
                Renderer harpoon = null;
                for (int r = 0; r < renderers.Length; r++)
                {
                    var rend = renderers[r];
                    var mats = rend.sharedMaterials;
                    for (int m = 0; m < mats.Length; m++) mats[m] = GetOrCreateAfterimageMaterial(mats[m]);
                    rend.sharedMaterials = mats;
                    rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    if (harpoon == null && (rend.name == "Mesh_harpoon" || (rend is SkinnedMeshRenderer smr && smr.sharedMesh != null && smr.sharedMesh.name == "Mesh_harpoon")))
                        harpoon = rend;
                }
                clone = new IkkiAfterimageClone { Prefab = prefab, Root = root, Animation = anim, Bodygroups = bg, Renderers = renderers, HarpoonRenderer = harpoon };
                ikkiAfterimagePool.Add(clone);
            }

            clone.Active = true;
            clone.OwnerEntryIndex = ownerEntryIndex;
            clone.HideWithOwner = hideWithOwner;
            clone.Clip = clipName ?? "walk";
            clone.AnimTime = clipTime;
            clone.AnimRate = animRate >= 0f ? animRate : Random.Range(1.1f, 2.0f);
            clone.FreezeRemaining = freezeDuration;
            clone.FadeDelay = fadeDelay;
            clone.Alpha = startAlpha;
            clone.Tint = tint ?? DefaultAfterimageTint;
            clone.Glow = glow ?? Color.clear;
            clone.FadePerSecond = startAlpha / Mathf.Max(fadeDuration, 0.01f);
            clone.TimeScale = timeScale;
            clone.Root.transform.SetPositionAndRotation(position, rotation);
            clone.Root.SetActive(true);
            SampleAfterimagePose(clone);
            postSamplePose?.Invoke(clone.Root.transform);
            if (clone.HarpoonRenderer != null)
                clone.HarpoonRenderer.enabled = !hideHarpoon;
            ApplyAfterimageAlpha(clone);
        }

        internal void StepIkkiAfterimages(bool worldPaused = false, float dtOverride = -1f)
        {
            if (dtOverride < 0f && lastAfterimageStepFrame == Time.frameCount) return;
            lastAfterimageStepFrame = Time.frameCount;
            float baseDt = dtOverride >= 0f ? dtOverride : Time.deltaTime;
            for (int i = 0; i < ikkiAfterimagePool.Count; i++)
            {
                var c = ikkiAfterimagePool[i];
                if (!c.Active || c.Root == null) continue;

                if (c.HideWithOwner)
                {
                    if ((uint)c.OwnerEntryIndex < (uint)entries.Count)
                    {
                        var ownerEntry = entries[c.OwnerEntryIndex];
                        if (ownerEntry.HiddenByFog || ownerEntry.Transform == null || !ownerEntry.Transform.gameObject.activeSelf)
                        {
                            c.Active = false;
                            c.Root.SetActive(false);
                            continue;
                        }
                    }
                }
                else
                {
                    bool ownerAlly = c.OwnerEntryIndex == boundUnitId
                        || ((uint)c.OwnerEntryIndex < (uint)entries.Count && (uint)boundUnitId < (uint)entries.Count
                            && entries[c.OwnerEntryIndex].CurrentUnit is Core.Unit ou && entries[boundUnitId].CurrentUnit is Core.Unit bu
                            && ou.Team == bu.Team);
                    if (!ownerAlly && !IsPointVisible(WorldScale.ToSim(c.Root.transform.position)))
                    {
                        c.Active = false;
                        c.Root.SetActive(false);
                        continue;
                    }
                }
                if (worldPaused) continue;

                float scale = c.OwnerEntryIndex >= 0 ? ResolveUnitClock(c.OwnerEntryIndex) : c.TimeScale * ViewClock.GlobalTimeScale;
                float dt = baseDt * scale;
                if (c.FreezeRemaining > 0f)
                {
                    float animStep = float.IsPositiveInfinity(c.FreezeRemaining) ? dt : Mathf.Min(dt, c.FreezeRemaining);
                    c.AnimTime += animStep * c.AnimRate;
                    if (!float.IsPositiveInfinity(c.FreezeRemaining)) c.FreezeRemaining -= dt;
                    SampleAfterimagePose(c);
                }
                if (c.FadeDelay > 0f)
                {
                    c.FadeDelay -= dt;
                    if (c.FadeDelay > 0f) continue;
                    dt = -c.FadeDelay;
                    c.FadeDelay = 0f;
                }
                c.Alpha -= c.FadePerSecond * dt;
                if (c.Alpha <= 0.005f)
                {
                    c.Active = false;
                    c.Root.SetActive(false);
                    continue;
                }
                ApplyAfterimageAlpha(c);
            }
        }

        static void SampleAfterimagePose(IkkiAfterimageClone c)
        {
            if (c.Animation == null || string.IsNullOrEmpty(c.Clip)) return;
            var state = c.Animation[c.Clip];
            if (state == null) state = c.Animation["walk"];
            if (state == null) return;
            float sampleTime = state.length > 0f
                ? (state.wrapMode == WrapMode.Loop ? Mathf.Repeat(c.AnimTime, state.length) : Mathf.Clamp(c.AnimTime, 0f, state.length))
                : c.AnimTime;
            if (c.Bodygroups != null) c.Bodygroups.ApplyAt(state.clip, sampleTime);
            state.enabled = true;
            state.weight = 1f;
            state.time = sampleTime;
            c.Animation.Sample();
            state.enabled = false;
        }

        void ApplyAfterimageAlpha(IkkiAfterimageClone c)
        {
            if (block == null) block = new MaterialPropertyBlock();
            block.Clear();
            block.SetColor(AfterimageTintId, c.Tint);
            block.SetColor(AfterimageGlowId, c.Glow);
            block.SetFloat(AfterimageAlphaId, c.Alpha);
            for (int r = 0; r < c.Renderers.Length; r++)
                if (c.Renderers[r] != null) c.Renderers[r].SetPropertyBlock(block);
        }

        Material GetOrCreateAfterimageMaterial(Material source)
        {
            if (source == null) return null;
            if (ikkiAfterimageMaterials.TryGetValue(source, out var hit) && hit != null) return hit;
            return ikkiAfterimageMaterials[source] = VfxModelDrawer.CreateParticleModelMaterial(
                ikkiAfterimageShader, source, "Ikki afterimage ");
        }

        void HideIkkiAfterimagesFor(int entryIndex)
        {
            for (int i = 0; i < ikkiAfterimagePool.Count; i++)
            {
                var c = ikkiAfterimagePool[i];
                if (c.Active && c.OwnerEntryIndex == entryIndex && c.Root != null)
                {
                    c.Active = false;
                    c.Root.SetActive(false);
                }
            }
        }

        void HideAllIkkiAfterimages()
        {
            for (int i = 0; i < ikkiAfterimagePool.Count; i++)
            {
                var c = ikkiAfterimagePool[i];
                c.Active = false;
                if (c.Root != null && c.Root.activeSelf) c.Root.SetActive(false);
            }
        }

        void DisposeIkkiAfterimages()
        {
            for (int i = 0; i < ikkiAfterimagePool.Count; i++)
                if (ikkiAfterimagePool[i].Root != null)
                {
                    if (Application.isPlaying) Destroy(ikkiAfterimagePool[i].Root);
                    else DestroyImmediate(ikkiAfterimagePool[i].Root);
                }
            ikkiAfterimagePool.Clear();
            foreach (var m in ikkiAfterimageMaterials.Values)
                if (m != null)
                {
                    if (Application.isPlaying) Destroy(m);
                    else DestroyImmediate(m);
                }
            ikkiAfterimageMaterials.Clear();
        }
    }
}
