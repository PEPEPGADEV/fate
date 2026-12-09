using System.Collections.Generic;
using Fbt.Vfx;
using UnityEngine;
using Num = System.Numerics;

namespace Fbt.View
{
    /// <summary>
    /// An imported model (FBX through VmdlModelImporter: legacy Animation clips in vmdl order) as
    /// C_OP_RenderModels sees it. Model space is converted to Source: Unity local (x right, y up,
    /// z forward, meters) = Source local (-y, z, x) * <see cref="WorldScale.MetersPerUnit"/>.
    /// </summary>
    public sealed partial class UnityParticleModel : IParticleModel
    {
        public readonly GameObject Prefab;
        readonly List<AnimationClip> clips = new List<AnimationClip>();
        readonly string[] names;
        readonly ParticleModelSkins skins;
        readonly string[] materialGroups;
        readonly int meshGroupCount;
        readonly int[][] bodyGroups;
        static readonly string[] DefaultGroups = { "default" };
        static readonly int[][] NoBodyGroups = new int[0][];

        public UnityParticleModel(GameObject prefab)
        {
            Prefab = prefab;
            skins = prefab.GetComponent<ParticleModelSkins>();
            materialGroups = skins != null && skins.Materials != null ? new string[skins.Materials.Length] : DefaultGroups;
            if (skins != null && skins.Materials != null)
                for (int i = 0; i < materialGroups.Length; i++) materialGroups[i] = i.ToString();
            int rendererCount = skins != null && skins.RenderersAsBodyGroup
                ? prefab.GetComponentsInChildren<UnityEngine.Renderer>(true).Length
                : 1;
            meshGroupCount = rendererCount > 1 ? rendererCount : 1;
            if (meshGroupCount > 1)
            {
                var choices = new int[meshGroupCount];
                for (int i = 0; i < meshGroupCount; i++) choices[i] = i;
                bodyGroups = new[] { choices };
            }
            else
            {
                bodyGroups = NoBodyGroups;
            }
            // Animation states exist only on an instance: read them from a copy under an inactive parent.
            var holder = new GameObject("VFX model probe");
            holder.SetActive(false);
            var anim = Object.Instantiate(prefab, holder.transform).GetComponent<Animation>();
            if (anim != null) foreach (AnimationState state in anim) clips.Add(state.clip);
            Object.DestroyImmediate(holder);
            names = new string[clips.Count];
            for (int i = 0; i < clips.Count; i++) names[i] = clips[i].name;
            CanAnimate = clips.Count > 0 && prefab.GetComponentInChildren<SkinnedMeshRenderer>(true) != null;
            BoundsCenter = ToSourceLocal(LocalBoundsCenter(prefab));
        }

        public AnimationClip Clip(int sequence) => clips[sequence];

        public IReadOnlyList<string> Sequences => names;
        public bool IsLooping(int sequence) => clips[sequence].isLooping || clips[sequence].wrapMode == WrapMode.Loop;
        public float CycleFrames(int sequence) => clips[sequence].length * clips[sequence].frameRate;
        public float CycleDuration(int sequence) => clips[sequence].length;
        public bool CanAnimate { get; }
        // The importer makes every hero material opaque URP Lit.
        public bool IsTranslucent => false;
        public Num.Vector3 BoundsCenter { get; }
        // shortcut: hero mesh/body groups stay as imported; map them when a particle selects another group.
        public IReadOnlyList<string> MaterialGroups => materialGroups;
        public string MaterialForSkin(int index) => skins != null && skins.Materials != null && (uint)index < skins.Materials.Length ? skins.Materials[index] : null;
        public int RendererMaterialCount => skins?.RendererMaterials?.Length ?? 0;
        public string RendererMaterial(int index)
        {
            var list = skins?.RendererMaterials;
            if (list == null || (uint)index >= (uint)list.Length) return null;
            return string.IsNullOrEmpty(list[index]) ? null : list[index];
        }
        public int MeshGroupCount => meshGroupCount;
        public ulong DefaultMeshGroupMask => 1;
        public IReadOnlyList<int[]> BodyGroups => bodyGroups;

        public static Num.Vector3 ToSourceLocal(Vector3 u) => new Num.Vector3(u.z, -u.x, u.y) / WorldScale.MetersPerUnit;

        static Num.Vector3 ToSourceDirection(Vector3 u) => new Num.Vector3(u.z, -u.x, u.y);

        // A hidden copy posed for attachment queries; HideAndDontSave keeps editor scenes clean.
        static readonly List<UnityParticleModel> activeSamplers = new List<UnityParticleModel>();
        static bool cleanupHooked;
        GameObject sampler;
        Animation samplerAnimation;
        AnimationState[] samplerStates;
        int lastSamplerSeq = -2;
        float lastSamplerTime = float.NaN;
        readonly Dictionary<(Transform, string), Transform> attachments = new Dictionary<(Transform, string), Transform>();

        static void EnsureCleanupHooks()
        {
            if (cleanupHooked) return;
            cleanupHooked = true;
            Application.quitting += DisposeAllSamplers;
#if UNITY_EDITOR
            UnityEditor.AssemblyReloadEvents.beforeAssemblyReload += DisposeAllSamplers;
            UnityEditor.EditorApplication.playModeStateChanged += state =>
            {
                if (state == UnityEditor.PlayModeStateChange.ExitingPlayMode
                    || state == UnityEditor.PlayModeStateChange.ExitingEditMode)
                    DisposeAllSamplers();
            };
#endif
        }

        internal static void DisposeAllSamplers()
        {
            for (int i = activeSamplers.Count - 1; i >= 0; i--)
                activeSamplers[i]?.DisposeSampler();
            activeSamplers.Clear();
        }

        public void DisposeSampler()
        {
            attachments.Clear();
            samplerAnimation = null;
            samplerStates = null;
            lastSamplerSeq = -2;
            lastSamplerTime = float.NaN;
            if (sampler != null)
            {
                Object.DestroyImmediate(sampler);
                sampler = null;
            }
        }

        public void PrewarmSampler()
        {
            if (sampler != null || clips.Count == 0) return;
            EnsureSampler();
        }

        void EnsureSampler()
        {
            if (sampler != null) return;
            EnsureCleanupHooks();
            attachments.Clear();
            sampler = Object.Instantiate(Prefab);
            sampler.name = "VFX attachment probe " + Prefab.name;
            sampler.hideFlags = HideFlags.HideAndDontSave;
            if (!activeSamplers.Contains(this)) activeSamplers.Add(this);
            // Bodygroups toggles renderer.enabled, so hide through forceRenderingOff (shadows too).
            foreach (var r in sampler.GetComponentsInChildren<UnityEngine.Renderer>(true)) r.forceRenderingOff = true;
            samplerAnimation = sampler.GetComponent<Animation>();
            if (samplerAnimation != null)
            {
                samplerAnimation.playAutomatically = false;
                samplerAnimation.Stop();
                if (clips.Count > 0)
                {
                    samplerStates = new AnimationState[clips.Count];
                    for (int i = 0; i < clips.Count; i++) samplerStates[i] = samplerAnimation[clips[i].name];
                }
            }
            // Clips carry bodygroup events; sampling fires none, but a receiver keeps a stray one quiet.
            if (sampler.GetComponent<Bodygroups>() == null) sampler.AddComponent<Bodygroups>();
            lastSamplerSeq = -2;
            lastSamplerTime = float.NaN;
        }

        public bool TryAttachment(string name, int sequence, float time, out Num.Matrix4x4 modelSpace)
        {
            modelSpace = Num.Matrix4x4.Identity;
            Transform root = Prefab.transform;
            if ((uint)sequence < (uint)clips.Count)
            {
                EnsureSampler();
                var state = samplerStates != null ? samplerStates[sequence] : null;
                if (state != null)
                {
                    if (lastSamplerSeq != sequence || lastSamplerTime != time)
                    {
                        state.enabled = true;
                        state.weight = 1f;
                        state.time = time;
                        samplerAnimation.Sample();
                        state.enabled = false;
                        lastSamplerSeq = sequence;
                        lastSamplerTime = time;
                    }
                    root = sampler.transform;
                }
            }
            if (!attachments.TryGetValue((root, name), out var at))
            {
                foreach (var t in root.GetComponentsInChildren<Transform>(true)) if (t.name == name) { at = t; break; }
                attachments[(root, name)] = at;
            }
            if (at == null) return false;
            // Source attachment axes in the imported bone space (VmdlModelImporter.AddAttachments): x is -right.
            var m = root.worldToLocalMatrix * at.localToWorldMatrix;
            var f = ToSourceDirection(m.MultiplyVector(Vector3.left));
            var l = ToSourceDirection(m.MultiplyVector(Vector3.up));
            var u = ToSourceDirection(m.MultiplyVector(Vector3.forward));
            var p = ToSourceLocal(m.MultiplyPoint3x4(Vector3.zero));
            modelSpace = new Num.Matrix4x4(f.X, f.Y, f.Z, 0f, l.X, l.Y, l.Z, 0f, u.X, u.Y, u.Z, 0f, p.X, p.Y, p.Z, 1f);
            return true;
        }

        /// <summary>Centre of the meshes' bounds in the prefab's space (bind pose).</summary>
        static Vector3 LocalBoundsCenter(GameObject prefab)
        {
            var root = prefab.transform.worldToLocalMatrix;
            bool any = false;
            var b = new Bounds();
            void Add(Bounds mesh, Transform t)
            {
                var m = root * t.localToWorldMatrix;
                var c = m.MultiplyPoint3x4(mesh.center);
                if (!any) { b = new Bounds(c, Vector3.zero); any = true; }
                b.Encapsulate(m.MultiplyPoint3x4(mesh.min));
                b.Encapsulate(m.MultiplyPoint3x4(mesh.max));
            }
            foreach (var r in prefab.GetComponentsInChildren<SkinnedMeshRenderer>(true)) if (r.sharedMesh != null) Add(r.sharedMesh.bounds, r.transform);
            foreach (var f in prefab.GetComponentsInChildren<MeshFilter>(true)) if (f.sharedMesh != null) Add(f.sharedMesh.bounds, f.transform);
            return any ? b.center : Vector3.zero;
        }
    }
}
