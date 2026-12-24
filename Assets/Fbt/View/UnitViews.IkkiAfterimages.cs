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

        const int MaxActiveAfterimages = 32;
        const int MaxTotalPooledAfterimages = 64;
        static readonly Color DefaultAfterimageTint = new Color(1.15f, 1.18f, 1.25f, 1f);
        static readonly int AfterimageTintId = Shader.PropertyToID("_Tint");
        static readonly int AfterimageGlowId = Shader.PropertyToID("_GlowColor");
        static readonly int AfterimageAlphaId = Shader.PropertyToID("_Alpha");
        readonly List<IkkiAfterimageClone> ikkiAfterimagePool = new List<IkkiAfterimageClone>(MaxActiveAfterimages);
        readonly Dictionary<Material, Material> ikkiAfterimageMaterials = new Dictionary<Material, Material>();
        Shader ikkiAfterimageShader;
        int lastAfterimageStepFrame = -1;

        static float RemainingAfterimageLifetime(IkkiAfterimageClone c) =>
            Mathf.Max(0f, c.FadeDelay) + (c.FadePerSecond > 1e-5f ? Mathf.Max(0f, c.Alpha - 0.005f) / c.FadePerSecond : 0f);

        static void DeactivateAfterimage(IkkiAfterimageClone c)
        {
            c.Active = false;
            if (c.Animation != null && c.Animation.enabled) c.Animation.enabled = false;
            if (c.Root != null && c.Root.activeSelf) c.Root.SetActive(false);
        }

        static void DestroyAfterimageRoot(IkkiAfterimageClone c)
        {
            if (c.Root == null) return;
            if (Application.isPlaying) Destroy(c.Root);
            else DestroyImmediate(c.Root);
            c.Root = null;
        }

        int FindMostPopulousInactiveOther(GameObject excludePrefab)
        {
            int bestIdx = -1;
            int bestCount = 0;
            int n = ikkiAfterimagePool.Count;
            for (int i = 0; i < n; i++)
            {
                var c = ikkiAfterimagePool[i];
                if (c.Active || c.Prefab == excludePrefab) continue;
                int count = 0;
                var p = c.Prefab;
                for (int j = i; j < n; j++)
                {
                    var other = ikkiAfterimagePool[j];
                    if (!other.Active && other.Prefab == p) count++;
                }
                if (count > bestCount)
                {
                    bestCount = count;
                    bestIdx = i;
                }
            }
            return bestIdx;
        }

        IkkiAfterimageClone CreateAfterimageClone(GameObject prefab)
        {
            var root = Instantiate(prefab, transform);
            root.name = "Hero Afterimage";
            var anim = root.GetComponent<Animation>();
            if (anim != null)
            {
                anim.playAutomatically = false;
                anim.Stop();
                anim.cullingType = AnimationCullingType.AlwaysAnimate;
                anim.enabled = false;
            }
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
            return new IkkiAfterimageClone { Prefab = prefab, Root = root, Animation = anim, Bodygroups = bg, Renderers = renderers, HarpoonRenderer = harpoon };
        }

        internal int PrewarmAfterimageSlots(GameObject prefab, int count, int maxPerStep = int.MaxValue)
        {
            if (prefab == null || count <= 0 || maxPerStep <= 0) return 0;
            if (ikkiAfterimageShader == null) ikkiAfterimageShader = Shader.Find("Fbt/ParticleModel");
            if (ikkiAfterimageShader == null) return 0;

            var prefabRenderers = prefab.GetComponentsInChildren<Renderer>(true);
            for (int r = 0; r < prefabRenderers.Length; r++)
            {
                var rend = prefabRenderers[r];
                if (rend == null) continue;
                var mats = rend.sharedMaterials;
                if (mats == null) continue;
                for (int m = 0; m < mats.Length; m++)
                {
                    var aiMat = GetOrCreateAfterimageMaterial(mats[m]);
                    if (aiMat != null) VfxPlayer.EnqueueMaterialWarmup(aiMat);
                }
            }

            for (int i = ikkiAfterimagePool.Count - 1; i >= 0; i--)
            {
                if (ikkiAfterimagePool[i].Root == null)
                    ikkiAfterimagePool.RemoveAt(i);
            }

            int existingForPrefab = 0;
            for (int i = 0; i < ikkiAfterimagePool.Count; i++)
            {
                if (ikkiAfterimagePool[i].Prefab == prefab)
                    existingForPrefab++;
            }

            int created = 0;
            while (existingForPrefab < count && ikkiAfterimagePool.Count < MaxTotalPooledAfterimages && created < maxPerStep)
            {
                var clone = CreateAfterimageClone(prefab);
                DeactivateAfterimage(clone);
                ikkiAfterimagePool.Add(clone);
                existingForPrefab++;
                created++;
            }
            return created;
        }

        internal void SpawnIkkiAfterimage(GameObject prefab, Vector3 position, Quaternion rotation, string clipName, float clipTime,
            int ownerEntryIndex = -1, float timeScale = 1f, float animRate = -1f, float freezeDuration = 0.10f,
            float startAlpha = 0.72f, float fadeDelay = 0f, float fadeDuration = 0.95f,
            Color? tint = null, bool hideHarpoon = false, Color? glow = null, System.Action<Transform> postSamplePose = null,
            bool hideWithOwner = true)
        {
            if (prefab == null) return;
            if (ikkiAfterimageShader == null) ikkiAfterimageShader = Shader.Find("Fbt/ParticleModel");
            if (ikkiAfterimageShader == null) return;

            for (int i = ikkiAfterimagePool.Count - 1; i >= 0; i--)
            {
                if (ikkiAfterimagePool[i].Root == null)
                    ikkiAfterimagePool.RemoveAt(i);
            }

            int activeCount = 0;
            int activeMatchCount = 0;
            int inactiveMatchIdx = -1;
            int inactiveOtherIdx = -1;
            int oldestActiveMatchIdx = -1;
            float oldestMatchRem = float.MaxValue;
            int oldestActiveAnyIdx = -1;
            float oldestAnyRem = float.MaxValue;

            for (int i = 0; i < ikkiAfterimagePool.Count; i++)
            {
                var c = ikkiAfterimagePool[i];
                bool samePrefab = c.Prefab == prefab;
                if (c.Active)
                {
                    activeCount++;
                    float rem = RemainingAfterimageLifetime(c);
                    if (rem < oldestAnyRem) { oldestAnyRem = rem; oldestActiveAnyIdx = i; }
                    if (samePrefab)
                    {
                        activeMatchCount++;
                        if (rem < oldestMatchRem) { oldestMatchRem = rem; oldestActiveMatchIdx = i; }
                    }
                }
                else
                {
                    if (samePrefab) { if (inactiveMatchIdx < 0) inactiveMatchIdx = i; }
                    else if (inactiveOtherIdx < 0) inactiveOtherIdx = i;
                }
            }

            IkkiAfterimageClone clone;
            if (activeCount >= MaxActiveAfterimages)
            {
                if (oldestActiveMatchIdx >= 0 && (oldestActiveMatchIdx == oldestActiveAnyIdx || activeMatchCount >= 2))
                {
                    clone = ikkiAfterimagePool[oldestActiveMatchIdx];
                }
                else if (inactiveMatchIdx >= 0)
                {
                    if (oldestActiveAnyIdx >= 0) DeactivateAfterimage(ikkiAfterimagePool[oldestActiveAnyIdx]);
                    clone = ikkiAfterimagePool[inactiveMatchIdx];
                }
                else if (oldestActiveAnyIdx >= 0)
                {
                    DeactivateAfterimage(ikkiAfterimagePool[oldestActiveAnyIdx]);
                    if (ikkiAfterimagePool.Count < MaxTotalPooledAfterimages)
                    {
                        clone = CreateAfterimageClone(prefab);
                        ikkiAfterimagePool.Add(clone);
                    }
                    else
                    {
                        int evictIdx = FindMostPopulousInactiveOther(prefab);
                        if (evictIdx < 0) evictIdx = oldestActiveAnyIdx;
                        DestroyAfterimageRoot(ikkiAfterimagePool[evictIdx]);
                        clone = CreateAfterimageClone(prefab);
                        ikkiAfterimagePool[evictIdx] = clone;
                    }
                }
                else
                {
                    return;
                }
            }
            else if (inactiveMatchIdx >= 0)
            {
                clone = ikkiAfterimagePool[inactiveMatchIdx];
            }
            else if (ikkiAfterimagePool.Count < MaxTotalPooledAfterimages)
            {
                clone = CreateAfterimageClone(prefab);
                ikkiAfterimagePool.Add(clone);
            }
            else if (inactiveOtherIdx >= 0)
            {
                int evictIdx = FindMostPopulousInactiveOther(prefab);
                if (evictIdx < 0) evictIdx = inactiveOtherIdx;
                DestroyAfterimageRoot(ikkiAfterimagePool[evictIdx]);
                clone = CreateAfterimageClone(prefab);
                ikkiAfterimagePool[evictIdx] = clone;
            }
            else
            {
                return;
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
            if (!clone.Root.activeSelf) clone.Root.SetActive(true);
            SampleAfterimagePose(clone, keepAnimationEnabled: clone.FreezeRemaining > 0f);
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
                            DeactivateAfterimage(c);
                            continue;
                        }
                    }
                }
                else
                {
                    bool ownerAlly = c.OwnerEntryIndex == boundUnitId
                        || ((uint)c.OwnerEntryIndex < (uint)entries.Count && (uint)boundUnitId < (uint)entries.Count
                            && entries[c.OwnerEntryIndex].CurrentUnit is Core.Unit ou && entries[boundUnitId].CurrentUnit is Core.Unit bu
                            && Core.Perception.IsAlly(ou, bu));
                    if (!ownerAlly && !IsPointVisible(WorldScale.ToSim(c.Root.transform.position)))
                    {
                        DeactivateAfterimage(c);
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
                    SampleAfterimagePose(c, keepAnimationEnabled: c.FreezeRemaining > 0f);
                }
                else if (c.Animation != null && c.Animation.enabled)
                {
                    c.Animation.enabled = false;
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
                    DeactivateAfterimage(c);
                    continue;
                }
                ApplyAfterimageAlpha(c);
            }
        }

        static void SampleAfterimagePose(IkkiAfterimageClone c, bool keepAnimationEnabled)
        {
            if (c.Animation == null) return;
            if (string.IsNullOrEmpty(c.Clip))
            {
                if (!keepAnimationEnabled && c.Animation.enabled) c.Animation.enabled = false;
                return;
            }
            var state = c.Animation[c.Clip];
            if (state == null) state = c.Animation["walk"];
            if (state == null)
            {
                if (!keepAnimationEnabled && c.Animation.enabled) c.Animation.enabled = false;
                return;
            }
            if (!c.Animation.enabled) c.Animation.enabled = true;
            float sampleTime = state.length > 0f
                ? (state.wrapMode == WrapMode.Loop ? Mathf.Repeat(c.AnimTime, state.length) : Mathf.Clamp(c.AnimTime, 0f, state.length))
                : c.AnimTime;
            if (c.Bodygroups != null) c.Bodygroups.ApplyAt(state.clip, sampleTime);
            state.enabled = true;
            state.weight = 1f;
            state.time = sampleTime;
            c.Animation.Sample();
            state.enabled = false;
            if (!keepAnimationEnabled) c.Animation.enabled = false;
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

        internal void HideIkkiAfterimagesFor(int entryIndex)
        {
            for (int i = 0; i < ikkiAfterimagePool.Count; i++)
            {
                var c = ikkiAfterimagePool[i];
                if (c.Active && c.OwnerEntryIndex == entryIndex && c.Root != null)
                    DeactivateAfterimage(c);
            }
        }

        void HideAllIkkiAfterimages()
        {
            for (int i = 0; i < ikkiAfterimagePool.Count; i++)
                DeactivateAfterimage(ikkiAfterimagePool[i]);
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
