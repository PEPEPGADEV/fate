using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Fbt.Core;
using UnityEditor;
using UnityEditor.AssetImporters;
using UnityEngine;

namespace Fbt.Tools
{
    /// <summary>
    /// An FBX with a same-named .vmdl beside it is imported the way Dota used it: game units
    /// (1 unit = 1 cm), legacy clips cut from the vmdl frame ranges with bodygroup events,
    /// and URP Lit materials whose base map is the vmat's TextureColor from the same folder.
    /// </summary>
    sealed class VmdlModelImporter : AssetPostprocessor
    {
        const float MetersPerGameUnit = 0.01f; // same scale as Fbt.View.WorldScale
        const float SourceFps = 30f; // vmdl framerate -1 means the FBX take rate; all hero FBX are 30
        const string UrpLitShaderPath = "Packages/com.unity.render-pipelines.universal/Shaders/Lit.shader";

        public override uint GetVersion() => 1;

        // After URP's own FBX material preprocessor, so ours wins.
        public override int GetPostprocessOrder() => 100;

        // The same-named vmdl, or for an animation-only FBX the vmdl in its folder that takes clips from it.
        static VmdlModel Load(string fbxPath, AssetImportContext context)
        {
            string own = Path.ChangeExtension(fbxPath, ".vmdl");
            var candidates = File.Exists(own)
                ? new[] { own }
                : Directory.GetFiles(Path.GetDirectoryName(fbxPath), "*.vmdl");
            foreach (var vmdl in candidates)
            {
                context.DependsOnSourceAsset(vmdl.Replace('\\', '/'));
                var model = VmdlModel.Parse(File.ReadAllText(vmdl));
                if (vmdl == own || ClipsFrom(model, fbxPath).Any()) return model;
            }
            return null;
        }

        static System.Collections.Generic.IEnumerable<VmdlModel.Clip> ClipsFrom(VmdlModel model, string fbxPath) =>
            model.Clips.Where(c => string.Equals(c.Source, Path.GetFileName(fbxPath), System.StringComparison.OrdinalIgnoreCase));

        void OnPreprocessModel()
        {
            var model = Load(assetPath, context);
            if (model == null) return;
            var importer = (ModelImporter)assetImporter;
            // The FBX carry Dota's portrait camera; instantiated per unit it would render over the game.
            importer.importCameras = false;
            importer.importLights = false;
            importer.useFileScale = false;
            importer.globalScale = MetersPerGameUnit * model.Scale;
            // Created by ChatGPT/Codex: model-surface particle placement reads the original mesh/skin data in builds.
            importer.isReadable = true;
            importer.animationType = ModelImporterAnimationType.Legacy;
            importer.importAnimation = true;
        }

        // Created by ChatGPT/Codex: take metadata is available after the model has been preprocessed.
        void OnPreprocessAnimation()
        {
            var model = Load(assetPath, context);
            if (model == null) return;
            var importer = (ModelImporter)assetImporter;
            var clips = ClipsFrom(model, assetPath).Where(c => c.EndFrame >= 0).ToArray();
            if (clips.Length == 0 || importer.defaultClipAnimations.Length == 0) return;
            var take = importer.defaultClipAnimations[0];
            // shortcut: a clip running to the end of the take (end_frame -1) is skipped; none in use has one.
            importer.clipAnimations = clips.Select(c => new ModelImporterClipAnimation
            {
                name = c.Name,
                takeName = take.takeName,
                firstFrame = take.firstFrame + System.Math.Max(c.StartFrame, 0),
                lastFrame = take.firstFrame + c.EndFrame,
                loopTime = c.Looping,
                wrapMode = c.Looping ? WrapMode.Loop : WrapMode.ClampForever,
            }).ToArray();
        }

        // Events set on ModelImporterClipAnimation in preprocess are dropped, so they go on the clip here.
        void OnPostprocessAnimation(GameObject root, AnimationClip clip)
        {
            var model = Load(assetPath, context);
            var c = model?.Clips.Find(x => x.Name == clip.name);
            if (c == null) return;
            AnimationUtility.SetAnimationEvents(clip, c.Bodygroups.SelectMany(b => b.Nodes.Select(n => new AnimationEvent
            {
                time = Mathf.Min(b.Frame / SourceFps, clip.length),
                functionName = "Bodygroup",
                stringParameter = n,
                intParameter = b.Visible ? 1 : 0,
            })).ToArray());
        }

        void OnPostprocessModel(GameObject root)
        {
            var model = Load(assetPath, context);
            if (model == null) return;
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
                if (model.HiddenNodes.Contains(r.name)) r.enabled = false;

            if (File.Exists(Path.ChangeExtension(assetPath, ".vmdl")))
            {
                AddAttachments(root, model, ((ModelImporter)assetImporter).globalScale);
                // Created by ChatGPT/Codex: keep ModelDoc's original boxes, rather than substituting bone bounds.
                var hitboxes = root.AddComponent<Fbt.View.ParticleModelHitboxes>();
                hitboxes.BoneUnitScale = ((ModelImporter)assetImporter).globalScale;
                hitboxes.Boxes = model.Hitboxes.Select(b => new Fbt.View.ParticleModelHitboxes.Box { Set = b.Set, Bone = b.Bone,
                    Min = new Vector3(b.Min.X, b.Min.Y, b.Min.Z), Max = new Vector3(b.Max.X, b.Max.Y, b.Max.Z) }).ToArray();
                var fades = root.AddComponent<Fbt.View.ClipFades>();
                fades.clips = model.Clips.Select(c => c.Name).ToArray();
                fades.fadeIn = model.Clips.Select(c => c.FadeIn).ToArray();
                fades.fadeOut = model.Clips.Select(c => c.FadeOut).ToArray();
            }

            // Clips the vmdl takes from animation-only FBX in the same folder join this model's Animation.
            var anim = root.GetComponent<Animation>();
            if (anim == null || !File.Exists(Path.ChangeExtension(assetPath, ".vmdl"))) return;
            var clips = AnimationUtility.GetAnimationClips(root).ToList();
            foreach (var source in model.Clips.Select(c => c.Source).Distinct())
            {
                string path = Path.Combine(Path.GetDirectoryName(assetPath), source).Replace('\\', '/');
                if (path == assetPath) continue;
                if (!File.Exists(path)) { Debug.LogWarning($"{assetPath}: missing clip source {path}"); continue; }
                context.DependsOnArtifact(path);
                clips.AddRange(AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>()
                    .Where(c => !c.name.StartsWith("__preview__") && model.Clips.Any(x => x.Name == c.name && x.Source == source)));
            }
            AnimationUtility.SetAnimationClips(anim, clips.ToArray());
        }

        /// <summary>
        /// Each vmdl attachment becomes an empty child of its bone, named as in the vmdl, so effects can find
        /// it on any instance (C_OP_SetControlPointsToModelParticles). The FBX import keeps bone axes but
        /// flips handedness (x negated): a Source bone-space point (x, y, z) is (-x, y, z) here, scaled like
        /// the bones, and a rotation q becomes (q.x, -q.y, -q.z, q.w).
        /// </summary>
        // shortcut: ignore_rotation attachments still turn with their bone; none an effect reads sets it.
        static void AddAttachments(GameObject root, VmdlModel model, float scale)
        {
            var bones = root.GetComponentsInChildren<Transform>(true);
            foreach (var a in model.Attachments)
            {
                var bone = bones.FirstOrDefault(t => t.name == a.ParentBone);
                // Created by ChatGPT/Codex: Source 2 sanitizes FBX bone-name spaces/punctuation as underscores.
                if (bone == null && !string.IsNullOrEmpty(a.ParentBone))
                    bone = bones.FirstOrDefault(t => SanitizeBoneName(t.name) == a.ParentBone);
                if (bone == null || string.IsNullOrEmpty(a.Name)) continue;
                var r = a.Angles * (Mathf.PI / 180f);
                var m = System.Numerics.Matrix4x4.CreateRotationX(r.Z) * System.Numerics.Matrix4x4.CreateRotationY(r.X) * System.Numerics.Matrix4x4.CreateRotationZ(r.Y);
                var q = System.Numerics.Quaternion.CreateFromRotationMatrix(m);
                var attachment = new GameObject(a.Name).transform;
                attachment.SetParent(bone, false);
                attachment.localPosition = new Vector3(-a.Origin.X, a.Origin.Y, a.Origin.Z) * scale;
                attachment.localRotation = new Quaternion(q.X, -q.Y, -q.Z, q.W);
            }
        }

        static string SanitizeBoneName(string name)
        {
            if (string.IsNullOrEmpty(name)) return name;
            var chars = name.ToCharArray();
            for (int i = 0; i < chars.Length; i++)
                if (!char.IsLetterOrDigit(chars[i])) chars[i] = '_';
            return new string(chars);
        }

        void OnPreprocessMaterialDescription(MaterialDescription description, Material material, AnimationClip[] clips)
        {
            var model = Load(assetPath, context);
            if (model == null) return;
            context.DependsOnArtifact(UrpLitShaderPath);
            var lit = AssetDatabase.LoadAssetAtPath<Shader>(UrpLitShaderPath) ?? Shader.Find("Universal Render Pipeline/Lit");
            if (lit == null) return;
            material.shader = lit;
            if (!model.Materials.TryGetValue(description.materialName.ToLowerInvariant(), out var vmat)) return;

            string dir = Path.GetDirectoryName(assetPath);
            string vmatPath = Path.Combine(dir, vmat + ".vmat").Replace('\\', '/');
            if (!File.Exists(vmatPath)) { Debug.LogWarning($"{assetPath}: missing {vmatPath}"); return; }
            context.DependsOnSourceAsset(vmatPath);
            // F_ALPHA_TEST in the addon's vmats was set by mistake (docs/DECISIONS.md): ignored.
            var m = Regex.Match(File.ReadAllText(vmatPath), "TextureColor\\s+\"([^\"]+)\"");
            if (!m.Success) return;
            string texPath = Path.Combine(dir, Path.GetFileName(m.Groups[1].Value)).Replace('\\', '/');
            context.DependsOnArtifact(texPath);
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
            if (tex == null) { Debug.LogWarning($"{assetPath}: missing texture {texPath}"); return; }
            material.SetTexture("_BaseMap", tex);
            material.SetColor("_BaseColor", Color.white);
            material.SetFloat("_Smoothness", 0f);
        }
    }
}
