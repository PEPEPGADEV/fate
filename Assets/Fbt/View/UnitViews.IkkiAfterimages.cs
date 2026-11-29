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
            public string Clip;
            public float AnimTime;
            public float AnimRate;
            public float FreezeRemaining;
            public float FadeDelay;
            public float FadePerSecond;
            public float Alpha;
            public float TimeScale = 1f;
            public int OwnerEntryIndex = -1;
            public bool Active;
        }

        static readonly int AfterimageTintId = Shader.PropertyToID("_Tint");
        static readonly int AfterimageAlphaId = Shader.PropertyToID("_Alpha");
        readonly List<IkkiAfterimageClone> ikkiAfterimagePool = new List<IkkiAfterimageClone>();
        readonly Dictionary<Material, Material> ikkiAfterimageMaterials = new Dictionary<Material, Material>();
        Shader ikkiAfterimageShader;
        int lastAfterimageStepFrame = -1;

        internal void SpawnIkkiAfterimage(GameObject prefab, Vector3 position, Quaternion rotation, string clipName, float clipTime,
            int ownerEntryIndex = -1, float timeScale = 1f, float animRate = -1f, float freezeDuration = 0.10f,
            float startAlpha = 0.72f, float fadeDelay = 0f, float fadeDuration = 0.95f)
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
                root.name = "Ikki Afterimage";
                var anim = root.GetComponent<Animation>();
                if (anim != null) { anim.playAutomatically = false; anim.Stop(); anim.cullingType = AnimationCullingType.AlwaysAnimate; }
                var bg = root.GetComponent<Bodygroups>() ?? root.AddComponent<Bodygroups>();
                var renderers = root.GetComponentsInChildren<Renderer>(true);
                bg.Init(renderers);
                for (int r = 0; r < renderers.Length; r++)
                {
                    var mats = renderers[r].sharedMaterials;
                    for (int m = 0; m < mats.Length; m++) mats[m] = GetOrCreateAfterimageMaterial(mats[m]);
                    renderers[r].sharedMaterials = mats;
                    renderers[r].shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                }
                clone = new IkkiAfterimageClone { Prefab = prefab, Root = root, Animation = anim, Bodygroups = bg, Renderers = renderers };
                ikkiAfterimagePool.Add(clone);
            }

            clone.Active = true;
            clone.OwnerEntryIndex = ownerEntryIndex;
            clone.Clip = clipName ?? "walk";
            clone.AnimTime = clipTime;
            clone.AnimRate = animRate >= 0f ? animRate : Random.Range(1.1f, 2.0f);
            clone.FreezeRemaining = freezeDuration;
            clone.FadeDelay = fadeDelay;
            clone.Alpha = startAlpha;
            clone.FadePerSecond = startAlpha / Mathf.Max(fadeDuration, 0.01f);
            clone.TimeScale = timeScale;
            clone.Root.transform.SetPositionAndRotation(position, rotation);
            clone.Root.SetActive(true);
            SampleAfterimagePose(clone);
            ApplyAfterimageAlpha(clone);
        }

        void StepIkkiAfterimages()
        {
            if (lastAfterimageStepFrame == Time.frameCount) return;
            lastAfterimageStepFrame = Time.frameCount;
            for (int i = 0; i < ikkiAfterimagePool.Count; i++)
            {
                var c = ikkiAfterimagePool[i];
                if (!c.Active || c.Root == null) continue;

                if ((uint)c.OwnerEntryIndex < (uint)entries.Count)
                {
                    var ownerEntry = entries[c.OwnerEntryIndex];
                    if (!ownerEntry.Transform.gameObject.activeSelf)
                    {
                        c.Active = false;
                        c.Root.SetActive(false);
                        continue;
                    }
                }

                float scale = c.OwnerEntryIndex >= 0 ? ResolveUnitClock(c.OwnerEntryIndex) : c.TimeScale * ViewClock.GlobalTimeScale;
                float dt = Time.deltaTime * scale;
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
                    continue;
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
            var state = c.Animation[c.Clip] ?? c.Animation["walk"];
            if (state == null) return;
            float sampleTime = state.length > 0f
                ? (state.wrapMode == WrapMode.Loop ? Mathf.Repeat(c.AnimTime, state.length) : Mathf.Clamp(c.AnimTime, 0f, state.length))
                : c.AnimTime;
            c.Bodygroups?.ApplyAt(state.clip, sampleTime);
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
            block.SetColor(AfterimageTintId, new Color(1.15f, 1.18f, 1.25f, 1f));
            block.SetFloat(AfterimageAlphaId, c.Alpha);
            for (int r = 0; r < c.Renderers.Length; r++)
                if (c.Renderers[r] != null) c.Renderers[r].SetPropertyBlock(block);
        }

        Material GetOrCreateAfterimageMaterial(Material source)
        {
            if (source == null) return null;
            if (ikkiAfterimageMaterials.TryGetValue(source, out var hit) && hit != null) return hit;
            var m = new Material(ikkiAfterimageShader) { name = "Ikki afterimage " + source.name };
            m.EnableKeyword("_MODE_TEXTURED");
            if (source.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", source.GetTexture("_BaseMap"));
            if (source.HasProperty("_BaseColor")) m.SetColor("_ColorTint", source.GetColor("_BaseColor"));
            m.SetFloat("_TexAlpha", 0f);
            m.SetShaderPassEnabled("SRPDefaultUnlit", true);
            m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.One);
            m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f);
            m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            return ikkiAfterimageMaterials[source] = m;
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
                if (ikkiAfterimagePool[i].Root != null) Destroy(ikkiAfterimagePool[i].Root);
            ikkiAfterimagePool.Clear();
            foreach (var m in ikkiAfterimageMaterials.Values) if (m != null) Destroy(m);
            ikkiAfterimageMaterials.Clear();
        }
    }
}
