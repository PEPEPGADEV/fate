using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using Fbt.Core;
using UnityEditor;
using UnityEditor.AssetImporters;
using UnityEngine;

[assembly: InternalsVisibleTo("Fbt.View.Tests")]

namespace Fbt.Tools
{
    /// <summary>
    /// An FBX with a same-named .fbtmodel.json or .vmdl beside it is imported in game units
    /// (1 unit = 1 cm), legacy clips cut from the manifest frame ranges with bodygroup events,
    /// and URP Lit materials mapped to textures from the same folder.
    /// </summary>
    sealed class VmdlModelImporter : AssetPostprocessor
    {
        const float MetersPerGameUnit = 0.01f; // same scale as Fbt.View.WorldScale
        const float SourceFps = 30f; // vmdl framerate -1 means the FBX take rate; all hero FBX are 30
        const string UnityManifestExt = ".fbtmodel.json";
        const string UrpLitShaderPath = "Packages/com.unity.render-pipelines.universal/Shaders/Lit.shader";
        const string HeroLitShaderPath = "Assets/Fbt/View/Resources/HeroLit.shader";
        const string HeroLitTwoSidedShaderPath = "Assets/Fbt/View/Resources/HeroLitTwoSided.shader";

        [System.Serializable]
        sealed class UnityManifestDto
        {
            public string primaryMeshSource;
            public string animRootPrefix;
            public float scale = 1f;
            public UnityMaterialDto[] materials;
            public string[] hiddenNodes;
            public string[] keepNodes;
            public UnityAttachmentDto[] attachments;
            public UnityClipDto[] clips;
        }

        [System.Serializable]
        sealed class UnityAttachmentDto
        {
            public string name;
            public string parentBone;
            public float[] origin;
            public float[] angles;
        }

        [System.Serializable]
        sealed class UnityMaterialDto
        {
            public string from;
            public string texture;
            public bool twoSided;
            public bool alphaClip;
            public string normalMap;
            public string metallicGlossMap;
            public string maskMap;
            public string surfaceProfile;
            public float metallic = -1f;
            public float smoothness = -1f;
            public float rimScale = -1f;
            public float shadowWarmth = 0f;
            public float[] baseColor;
        }

        [System.Serializable]
        sealed class UnityClipDto
        {
            public string name;
            public string source;
            public int startFrame = -1;
            public int endFrame = -1;
            public float framerate = -1f;
            public bool looping;
            public bool smoothLoop;
            public bool bakeStaticBones;
            public float fadeIn = 0.2f;
            public float fadeOut = 0.2f;
            public float[] offsetRotation;
            public float[] offsetTranslation;
            public UnityBodygroupDto[] bodygroups;
            public UnityTimeKeyDto[] timeMap;
        }

        [System.Serializable]
        sealed class UnityTimeKeyDto
        {
            public float frame;
            public float time;
        }

        [System.Serializable]
        sealed class UnityBodygroupDto
        {
            public int frame;
            public string node;
            public bool visible;
        }

        public override uint GetVersion() => 5;

        // After URP's own FBX material preprocessor, so ours wins.
        public override int GetPostprocessOrder() => 100;

        // Same-named .fbtmodel.json or .vmdl, or one in the folder whose primary mesh or clips come from this FBX.
        static VmdlModel Load(string fbxPath, AssetImportContext context)
        {
            string dir = Path.GetDirectoryName(fbxPath);
            if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir)) return null;

            string ownJson = Path.ChangeExtension(fbxPath, UnityManifestExt);
            var jsonCandidates = File.Exists(ownJson)
                ? new[] { ownJson }
                : Directory.GetFiles(dir, "*" + UnityManifestExt);
            foreach (var manifest in jsonCandidates)
            {
                context.DependsOnSourceAsset(manifest.Replace('\\', '/'));
                var model = ParseUnityManifest(File.ReadAllText(manifest));
                if (model != null && (manifest == ownJson || IsPrimaryMesh(model, fbxPath) || ClipsFrom(model, fbxPath).Any()))
                    return model;
            }

            string own = Path.ChangeExtension(fbxPath, ".vmdl");
            var candidates = File.Exists(own)
                ? new[] { own }
                : Directory.GetFiles(dir, "*.vmdl");
            foreach (var vmdl in candidates)
            {
                context.DependsOnSourceAsset(vmdl.Replace('\\', '/'));
                var model = VmdlModel.Parse(File.ReadAllText(vmdl));
                if (vmdl == own || IsPrimaryMesh(model, fbxPath) || ClipsFrom(model, fbxPath).Any()) return model;
            }
            return null;
        }

        internal static VmdlModel ParseUnityManifest(string json)
        {
            if (string.IsNullOrWhiteSpace(json)) return null;
            var dto = JsonUtility.FromJson<UnityManifestDto>(json);
            if (dto == null) return null;

            var model = new VmdlModel
            {
                PrimaryMeshSource = string.IsNullOrEmpty(dto.primaryMeshSource) ? null : Path.GetFileName(dto.primaryMeshSource),
                AnimRootPrefix = string.IsNullOrWhiteSpace(dto.animRootPrefix) ? null : dto.animRootPrefix.Trim().Trim('/'),
                Scale = dto.scale > 0f ? dto.scale : 1f,
            };

            if (dto.materials != null)
            {
                foreach (var mat in dto.materials)
                {
                    if (mat == null || string.IsNullOrWhiteSpace(mat.from)) continue;
                    bool hasTex = !string.IsNullOrWhiteSpace(mat.texture);
                    bool hasPbr = !string.IsNullOrWhiteSpace(mat.normalMap)
                        || !string.IsNullOrWhiteSpace(mat.metallicGlossMap)
                        || !string.IsNullOrWhiteSpace(mat.maskMap)
                        || !string.IsNullOrWhiteSpace(mat.surfaceProfile)
                        || mat.metallic >= 0f
                        || mat.smoothness >= 0f
                        || mat.rimScale >= 0f
                        || Mathf.Abs(mat.shadowWarmth) > 0.001f
                        || (mat.baseColor != null && mat.baseColor.Length >= 3);
                    if (!hasTex && !hasPbr) continue;
                    string key = mat.from.Trim().ToLowerInvariant();
                    if (hasTex) model.Materials[key] = mat.texture.Trim();
                    if (mat.twoSided) model.TwoSidedMaterials.Add(key);
                    if (mat.alphaClip) model.AlphaClipMaterials.Add(key);
                    if (hasPbr)
                    {
                        model.PbrMaterials[key] = new VmdlModel.PbrMaterial
                        {
                            NormalMap = string.IsNullOrWhiteSpace(mat.normalMap) ? null : mat.normalMap.Trim(),
                            MetallicGlossMap = string.IsNullOrWhiteSpace(mat.metallicGlossMap) ? null : mat.metallicGlossMap.Trim(),
                            MaskMap = string.IsNullOrWhiteSpace(mat.maskMap) ? null : mat.maskMap.Trim(),
                            SurfaceProfile = string.IsNullOrWhiteSpace(mat.surfaceProfile) ? null : mat.surfaceProfile.Trim(),
                            Metallic = mat.metallic,
                            Smoothness = mat.smoothness,
                            RimScale = mat.rimScale,
                            ShadowWarmth = mat.shadowWarmth,
                            BaseColor = mat.baseColor,
                        };
                    }
                }
            }

            if (dto.hiddenNodes != null)
            {
                foreach (var node in dto.hiddenNodes)
                {
                    if (string.IsNullOrWhiteSpace(node)) continue;
                    string trimmed = node.Trim();
                    model.HiddenNodes.Add(trimmed);
                    model.BodygroupNodes.Add(trimmed);
                }
            }

            if (dto.keepNodes != null)
            {
                foreach (var node in dto.keepNodes)
                {
                    if (!string.IsNullOrWhiteSpace(node))
                        model.KeepNodes.Add(node.Trim());
                }
            }

            if (dto.attachments != null)
            {
                foreach (var att in dto.attachments)
                {
                    if (att == null || string.IsNullOrWhiteSpace(att.name) || string.IsNullOrWhiteSpace(att.parentBone)) continue;
                    var orig = att.origin != null && att.origin.Length >= 3
                        ? new System.Numerics.Vector3(att.origin[0], att.origin[1], att.origin[2])
                        : default;
                    var ang = att.angles != null && att.angles.Length >= 3
                        ? new System.Numerics.Vector3(att.angles[0], att.angles[1], att.angles[2])
                        : default;
                    model.Attachments.Add(new VmdlModel.Attachment
                    {
                        Name = att.name.Trim(),
                        ParentBone = att.parentBone.Trim(),
                        Origin = orig,
                        Angles = ang,
                    });
                }
            }

            if (dto.clips != null)
            {
                foreach (var c in dto.clips)
                {
                    if (c == null || string.IsNullOrWhiteSpace(c.name)) continue;
                    var clip = new VmdlModel.Clip
                    {
                        Name = c.name.Trim(),
                        Source = string.IsNullOrWhiteSpace(c.source) ? model.PrimaryMeshSource : Path.GetFileName(c.source.Trim()),
                        StartFrame = c.startFrame,
                        EndFrame = c.endFrame,
                        Framerate = c.framerate > 0f ? c.framerate : -1f,
                        Looping = c.looping,
                        SmoothLoop = c.smoothLoop,
                        BakeStaticBones = c.bakeStaticBones,
                        FadeIn = c.fadeIn >= 0f ? c.fadeIn : 0.2f,
                        FadeOut = c.fadeOut >= 0f ? c.fadeOut : 0.2f,
                    };
                    if ((c.offsetRotation != null && c.offsetRotation.Length >= 3)
                        || (c.offsetTranslation != null && c.offsetTranslation.Length >= 3))
                    {
                        clip.HasAnimOffset = true;
                        if (c.offsetRotation != null && c.offsetRotation.Length >= 3)
                            clip.OffsetRotationXyz = new System.Numerics.Vector3(c.offsetRotation[0], c.offsetRotation[1], c.offsetRotation[2]);
                        if (c.offsetTranslation != null && c.offsetTranslation.Length >= 3)
                            clip.OffsetTranslation = new System.Numerics.Vector3(c.offsetTranslation[0], c.offsetTranslation[1], c.offsetTranslation[2]);
                    }
                    if (c.bodygroups != null)
                    {
                        foreach (var bg in c.bodygroups)
                        {
                            if (bg == null || string.IsNullOrWhiteSpace(bg.node)) continue;
                            string nodeName = bg.node.Trim();
                            model.BodygroupNodes.Add(nodeName);
                            clip.Bodygroups.Add(new VmdlModel.BodygroupSet
                            {
                                Frame = bg.frame,
                                Nodes = new[] { nodeName },
                                Visible = bg.visible,
                            });
                        }
                    }
                    if (c.timeMap != null)
                    {
                        foreach (var tk in c.timeMap)
                        {
                            if (tk == null || !float.IsFinite(tk.frame) || !float.IsFinite(tk.time) || tk.time < 0f) continue;
                            if (clip.TimeMap.Count > 0 && tk.time < clip.TimeMap[clip.TimeMap.Count - 1].Time) continue;
                            clip.TimeMap.Add(new VmdlModel.TimeKey(tk.frame, tk.time));
                        }
                    }
                    model.Clips.Add(clip);
                }
            }

            return model;
        }

        internal static bool IsDirectTextureTarget(string target)
        {
            if (string.IsNullOrEmpty(target)) return false;
            string ext = Path.GetExtension(target);
            return string.Equals(ext, ".png", System.StringComparison.OrdinalIgnoreCase)
                || string.Equals(ext, ".tga", System.StringComparison.OrdinalIgnoreCase)
                || string.Equals(ext, ".jpg", System.StringComparison.OrdinalIgnoreCase)
                || string.Equals(ext, ".jpeg", System.StringComparison.OrdinalIgnoreCase)
                || string.Equals(ext, ".psd", System.StringComparison.OrdinalIgnoreCase);
        }

        internal static bool IsPrimaryMesh(VmdlModel model, string fbxPath) =>
            File.Exists(Path.ChangeExtension(fbxPath, UnityManifestExt))
            || File.Exists(Path.ChangeExtension(fbxPath, ".vmdl"))
            || (!string.IsNullOrEmpty(model?.PrimaryMeshSource)
                && string.Equals(model.PrimaryMeshSource, Path.GetFileName(fbxPath), System.StringComparison.OrdinalIgnoreCase));

        static System.Collections.Generic.IEnumerable<VmdlModel.Clip> ClipsFrom(VmdlModel model, string fbxPath) =>
            model.Clips.Where(c => string.Equals(c.Source, Path.GetFileName(fbxPath), System.StringComparison.OrdinalIgnoreCase));

        // HUD icons/portraits import crisp without mipmaps or NPOT rescaling; event PBR maps get proper type/color space.
        void OnPreprocessTexture()
        {
            var ti = (TextureImporter)assetImporter;
            if (assetPath.StartsWith("Assets/Fbt/View/Resources/Hud/", System.StringComparison.OrdinalIgnoreCase))
            {
                ti.mipmapEnabled = false;
                ti.npotScale = TextureImporterNPOTScale.None;
                ti.alphaIsTransparency = true;
                ti.textureCompression = TextureImporterCompression.Uncompressed;
                return;
            }
            if (assetPath.StartsWith("Assets/Art/Events/", System.StringComparison.OrdinalIgnoreCase)
                || assetPath.StartsWith("Assets/Art/Heroes/", System.StringComparison.OrdinalIgnoreCase)
                || assetPath.StartsWith("Assets/Art/Masters/", System.StringComparison.OrdinalIgnoreCase))
            {
                if (assetPath.EndsWith("_Normal.png", System.StringComparison.OrdinalIgnoreCase))
                {
                    ti.textureType = TextureImporterType.NormalMap;
                }
                else if (assetPath.EndsWith("_MetallicSmoothness.png", System.StringComparison.OrdinalIgnoreCase)
                    || assetPath.EndsWith("_Mask.png", System.StringComparison.OrdinalIgnoreCase)
                    || assetPath.EndsWith("_HeroMask.png", System.StringComparison.OrdinalIgnoreCase))
                {
                    ti.sRGBTexture = false;
                }

                bool isHeroOrMasterTex = (assetPath.StartsWith("Assets/Art/Heroes/", System.StringComparison.OrdinalIgnoreCase)
                        || assetPath.StartsWith("Assets/Art/Masters/", System.StringComparison.OrdinalIgnoreCase))
                    && assetPath.IndexOf("/Resources/BillyFps/", System.StringComparison.OrdinalIgnoreCase) < 0
                    && assetPath.IndexOf("/vfx/", System.StringComparison.OrdinalIgnoreCase) < 0;
                if (isHeroOrMasterTex)
                {
                    ti.anisoLevel = 4;
                    ti.filterMode = FilterMode.Trilinear;
                    ti.mipMapBias = -0.35f;
                    ti.textureCompression = TextureImporterCompression.CompressedHQ;
                }
            }
        }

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
            // Model-surface particle placement reads the original mesh/skin data in builds.
            importer.isReadable = true;
            importer.animationType = ModelImporterAnimationType.Legacy;
            importer.importAnimation = true;
        }

        // Take metadata is available after the model has been preprocessed.
        void OnPreprocessAnimation()
        {
            var model = Load(assetPath, context);
            if (model == null) return;
            var importer = (ModelImporter)assetImporter;
            var clips = ClipsFrom(model, assetPath).ToArray();
            if (clips.Length == 0 || importer.defaultClipAnimations.Length == 0) return;
            var take = importer.defaultClipAnimations[0];
            importer.clipAnimations = clips.Select(c =>
            {
                float first = c.StartFrame < 0 ? take.firstFrame : take.firstFrame + c.StartFrame;
                float last = c.EndFrame < 0 ? take.lastFrame : Mathf.Min(take.lastFrame, take.firstFrame + c.EndFrame);
                if (last <= first) last = first + 0.1f;
                return new ModelImporterClipAnimation
                {
                    name = c.Name,
                    takeName = take.takeName,
                    firstFrame = first,
                    lastFrame = last,
                    loopTime = c.Looping,
                    wrapMode = c.Looping ? WrapMode.Loop : WrapMode.ClampForever,
                };
            }).ToArray();
        }

        // Events set on ModelImporterClipAnimation in preprocess are dropped, so they go on the clip here.
        void OnPostprocessAnimation(GameObject root, AnimationClip clip)
        {
            var model = Load(assetPath, context);
            var c = model?.Clips.Find(x => x.Name == clip.name && string.Equals(x.Source, Path.GetFileName(assetPath), System.StringComparison.OrdinalIgnoreCase))
                ?? model?.Clips.Find(x => x.Name == clip.name);
            if (c == null) return;
            // WC3-derived FBXs bake Renderer.m_Enabled curves that fight AE_BODYGROUP_SET_VALUE and SetMeshHidden.
            foreach (var binding in AnimationUtility.GetCurveBindings(clip))
                if (typeof(Renderer).IsAssignableFrom(binding.type) && binding.propertyName == "m_Enabled")
                    AnimationUtility.SetEditorCurve(clip, binding, null);
            if (!string.IsNullOrEmpty(model.AnimRootPrefix) && !IsPrimaryMesh(model, assetPath))
                RemapAnimRootPrefix(clip, model.AnimRootPrefix);
            if (c.BakeStaticBones)
                BakeStaticBonePoses(root, clip, IsPrimaryMesh(model, assetPath) ? null : model.AnimRootPrefix);
            // Piecewise non-linear retiming (timeMap) or uniform framerate stretch to ModelDoc timing.
            bool hasTimeMap = c.TimeMap.Count >= 2 && c.TimeMap[c.TimeMap.Count - 1].Time > 1e-4f;
            if (hasTimeMap)
            {
                if (c.StartFrame > 0 || c.EndFrame >= 0) FixBoundaryTangents(clip, looping: false);
                ApplyTimeMap(clip, c);
            }
            else if (c.Framerate > 0f && Mathf.Abs(clip.frameRate - c.Framerate) > 0.01f)
            {
                float timeScale = clip.frameRate / c.Framerate;
                var bindings = AnimationUtility.GetCurveBindings(clip);
                var outB = new System.Collections.Generic.List<EditorCurveBinding>(bindings.Length);
                var outC = new System.Collections.Generic.List<AnimationCurve>(bindings.Length);
                foreach (var binding in bindings)
                {
                    var curve = AnimationUtility.GetEditorCurve(clip, binding);
                    if (curve == null) continue;
                    var keys = curve.keys;
                    for (int i = 0; i < keys.Length; i++)
                    {
                        keys[i].time *= timeScale;
                        if (float.IsFinite(keys[i].inTangent)) keys[i].inTangent /= timeScale;
                        if (float.IsFinite(keys[i].outTangent)) keys[i].outTangent /= timeScale;
                    }
                    curve.keys = keys;
                    outB.Add(binding);
                    outC.Add(curve);
                }
                if (outB.Count > 0)
                    AnimationUtility.SetEditorCurves(clip, outB.ToArray(), outC.ToArray());
                clip.frameRate = c.Framerate;
            }
            if (c.HasAnimOffset) ApplyAnimOffset(root, clip, c, ((ModelImporter)assetImporter).globalScale);
            if (c.Looping) MakePerfectLoop(clip, c.SmoothLoop);
            if (!hasTimeMap && (c.Looping || c.StartFrame > 0 || c.EndFrame >= 0)) FixBoundaryTangents(clip, c.Looping);
            float eventFps = c.Framerate > 0f ? c.Framerate : clip.frameRate > 0f ? clip.frameRate : SourceFps;
            AnimationUtility.SetAnimationEvents(clip, c.Bodygroups.SelectMany(b => b.Nodes.Select(n => new AnimationEvent
            {
                time = Mathf.Min(hasTimeMap ? MapFrameToTime(c.TimeMap, b.Frame) : b.Frame / eventFps, clip.length),
                functionName = "Bodygroup",
                stringParameter = n,
                intParameter = b.Visible ? 1 : 0,
            })).ToArray());
        }

        static float EvaluateTimeMapFrame(System.Collections.Generic.List<VmdlModel.TimeKey> map, float tOut)
        {
            if (tOut <= map[0].Time) return map[0].Frame;
            int last = map.Count - 1;
            if (tOut >= map[last].Time) return map[last].Frame;
            for (int i = 0; i < last; i++)
            {
                float t0 = map[i].Time, t1 = map[i + 1].Time;
                if (tOut <= t1)
                {
                    float span = t1 - t0;
                    float u = span > 1e-6f ? (tOut - t0) / span : 1f;
                    return Mathf.Lerp(map[i].Frame, map[i + 1].Frame, u);
                }
            }
            return map[last].Frame;
        }

        static float MapFrameToTime(System.Collections.Generic.List<VmdlModel.TimeKey> map, float frame)
        {
            if (map == null || map.Count < 2) return 0f;
            if (frame <= map[0].Frame) return map[0].Time;
            int last = map.Count - 1;
            if (frame >= map[last].Frame) return map[last].Time;
            for (int i = 0; i < last; i++)
            {
                float f0 = map[i].Frame, f1 = map[i + 1].Frame;
                if ((f1 >= f0 && frame <= f1) || (f1 < f0 && frame >= f1))
                {
                    float span = f1 - f0;
                    float u = Mathf.Abs(span) > 1e-6f ? (frame - f0) / span : 1f;
                    return Mathf.Lerp(map[i].Time, map[i + 1].Time, Mathf.Clamp01(u));
                }
            }
            return map[last].Time;
        }

        static void ApplyMonotoneTangents(Keyframe[] keys)
        {
            int n = keys.Length;
            if (n < 2) return;
            if (n == 2)
            {
                float dt = keys[1].time - keys[0].time;
                float s = dt > 1e-6f ? (keys[1].value - keys[0].value) / dt : 0f;
                keys[0].inTangent = keys[0].outTangent = s;
                keys[1].inTangent = keys[1].outTangent = s;
                keys[0].weightedMode = keys[1].weightedMode = WeightedMode.None;
                return;
            }
            var d = new float[n - 1];
            var h = new float[n - 1];
            for (int i = 0; i < n - 1; i++)
            {
                h[i] = keys[i + 1].time - keys[i].time;
                d[i] = h[i] > 1e-6f ? (keys[i + 1].value - keys[i].value) / h[i] : 0f;
            }
            keys[0].inTangent = keys[0].outTangent = d[0];
            keys[0].weightedMode = WeightedMode.None;
            for (int i = 1; i < n - 1; i++)
            {
                float slope;
                if (d[i - 1] * d[i] <= 0f)
                {
                    slope = 0f;
                }
                else
                {
                    float w1 = 2f * h[i] + h[i - 1];
                    float w2 = h[i] + 2f * h[i - 1];
                    slope = (w1 + w2) / (w1 / d[i - 1] + w2 / d[i]);
                }
                keys[i].inTangent = keys[i].outTangent = slope;
                keys[i].weightedMode = WeightedMode.None;
            }
            keys[n - 1].inTangent = keys[n - 1].outTangent = d[n - 2];
            keys[n - 1].weightedMode = WeightedMode.None;
        }

        static AnimationCurve BuildRetimedCurve(Keyframe[] keys, float outDur)
        {
            float v0 = keys[0].value;
            bool constant = true;
            for (int i = 1; i < keys.Length; i++)
            {
                if (Mathf.Abs(keys[i].value - v0) > 1e-5f) { constant = false; break; }
            }
            if (constant)
            {
                return new AnimationCurve(
                    new Keyframe(0f, v0, 0f, 0f),
                    new Keyframe(outDur, v0, 0f, 0f));
            }
            ApplyMonotoneTangents(keys);
            return new AnimationCurve(keys);
        }

        static void ApplyTimeMap(AnimationClip clip, VmdlModel.Clip c)
        {
            var map = c.TimeMap;
            float outDur = map[map.Count - 1].Time;
            float srcDur = clip.length;
            if (outDur <= 1e-4f || srcDur <= 1e-4f) return;

            float srcFps = clip.frameRate > 0f ? clip.frameRate : SourceFps;
            float firstFrame = c.StartFrame >= 0 ? c.StartFrame : 0f;
            const float outFps = 60f;

            var rawTimes = new System.Collections.Generic.List<float>(Mathf.CeilToInt(outDur * outFps) + map.Count + 2);
            int steps = Mathf.Max(2, Mathf.CeilToInt(outDur * outFps));
            for (int i = 0; i <= steps; i++)
                rawTimes.Add(Mathf.Min(outDur, i / outFps));
            for (int i = 0; i < map.Count; i++)
                rawTimes.Add(Mathf.Clamp(map[i].Time, 0f, outDur));
            rawTimes.Sort();

            var sampleTimes = new System.Collections.Generic.List<float>(rawTimes.Count);
            for (int i = 0; i < rawTimes.Count; i++)
                if (sampleTimes.Count == 0 || rawTimes[i] - sampleTimes[sampleTimes.Count - 1] > 1e-4f)
                    sampleTimes.Add(rawTimes[i]);
            if (sampleTimes.Count < 2) return;
            sampleTimes[sampleTimes.Count - 1] = outDur;

            int n = sampleTimes.Count;
            var srcTimes = new float[n];
            for (int i = 0; i < n; i++)
            {
                float srcFrame = EvaluateTimeMapFrame(map, sampleTimes[i]);
                srcTimes[i] = Mathf.Clamp((srcFrame - firstFrame) / srcFps, 0f, srcDur);
            }

            var bindings = AnimationUtility.GetCurveBindings(clip);
            var outBindings = new System.Collections.Generic.List<EditorCurveBinding>(bindings.Length);
            var outCurves = new System.Collections.Generic.List<AnimationCurve>(bindings.Length);
            var rotPaths = bindings
                .Where(b => b.type == typeof(Transform) && b.propertyName.StartsWith("m_LocalRotation.", System.StringComparison.Ordinal))
                .Select(b => b.path)
                .Distinct()
                .ToArray();

            foreach (var path in rotPaths)
            {
                EditorCurveBinding B(string prop) => EditorCurveBinding.FloatCurve(path, typeof(Transform), prop);
                var bx = B("m_LocalRotation.x");
                var by = B("m_LocalRotation.y");
                var bz = B("m_LocalRotation.z");
                var bw = B("m_LocalRotation.w");
                var rx = AnimationUtility.GetEditorCurve(clip, bx);
                var ry = AnimationUtility.GetEditorCurve(clip, by);
                var rz = AnimationUtility.GetEditorCurve(clip, bz);
                var rw = AnimationUtility.GetEditorCurve(clip, bw);
                if (rx == null || ry == null || rz == null || rw == null) continue;

                var kx = new Keyframe[n];
                var ky = new Keyframe[n];
                var kz = new Keyframe[n];
                var kw = new Keyframe[n];
                Quaternion prev = Quaternion.identity;
                for (int i = 0; i < n; i++)
                {
                    float st = srcTimes[i];
                    var q = new Quaternion(rx.Evaluate(st), ry.Evaluate(st), rz.Evaluate(st), rw.Evaluate(st));
                    float magSq = q.x * q.x + q.y * q.y + q.z * q.z + q.w * q.w;
                    q = magSq > 1e-8f ? Quaternion.Normalize(q) : Quaternion.identity;
                    if (i > 0 && Quaternion.Dot(prev, q) < 0f)
                        q = new Quaternion(-q.x, -q.y, -q.z, -q.w);
                    prev = q;
                    float ot = sampleTimes[i];
                    kx[i] = new Keyframe(ot, q.x);
                    ky[i] = new Keyframe(ot, q.y);
                    kz[i] = new Keyframe(ot, q.z);
                    kw[i] = new Keyframe(ot, q.w);
                }
                outBindings.Add(bx); outCurves.Add(BuildRetimedCurve(kx, outDur));
                outBindings.Add(by); outCurves.Add(BuildRetimedCurve(ky, outDur));
                outBindings.Add(bz); outCurves.Add(BuildRetimedCurve(kz, outDur));
                outBindings.Add(bw); outCurves.Add(BuildRetimedCurve(kw, outDur));
            }

            foreach (var b in bindings)
            {
                if (b.type == typeof(Transform) && b.propertyName.StartsWith("m_LocalRotation.", System.StringComparison.Ordinal))
                    continue;
                var curve = AnimationUtility.GetEditorCurve(clip, b);
                if (curve == null) continue;
                var keys = new Keyframe[n];
                for (int i = 0; i < n; i++)
                    keys[i] = new Keyframe(sampleTimes[i], curve.Evaluate(srcTimes[i]));
                outBindings.Add(b);
                outCurves.Add(BuildRetimedCurve(keys, outDur));
            }

            AnimationUtility.SetEditorCurves(clip, outBindings.ToArray(), outCurves.ToArray());
            clip.frameRate = outFps;
        }

        static void RemapAnimRootPrefix(AnimationClip clip, string prefix)
        {
            var bindings = AnimationUtility.GetCurveBindings(clip);
            string prefixSlash = prefix + "/";
            var toRemap = new System.Collections.Generic.List<(EditorCurveBinding oldB, EditorCurveBinding newB, AnimationCurve curve)>(bindings.Length);
            for (int i = 0; i < bindings.Length; i++)
            {
                var b = bindings[i];
                if (b.type != typeof(Transform)) continue;
                string newPath;
                if (string.IsNullOrEmpty(b.path))
                    newPath = prefix;
                else if (b.path == prefix || b.path.StartsWith(prefixSlash, System.StringComparison.Ordinal))
                    continue;
                else
                    newPath = prefixSlash + b.path;
                var curve = AnimationUtility.GetEditorCurve(clip, b);
                if (curve == null) continue;
                var nb = b;
                nb.path = newPath;
                toRemap.Add((b, nb, curve));
            }
            if (toRemap.Count == 0) return;
            var oldBindings = new EditorCurveBinding[toRemap.Count];
            var nulls = new AnimationCurve[toRemap.Count];
            var newBindings = new EditorCurveBinding[toRemap.Count];
            var newCurves = new AnimationCurve[toRemap.Count];
            for (int i = 0; i < toRemap.Count; i++)
            {
                oldBindings[i] = toRemap[i].oldB;
                newBindings[i] = toRemap[i].newB;
                newCurves[i] = toRemap[i].curve;
            }
            AnimationUtility.SetEditorCurves(clip, oldBindings, nulls);
            AnimationUtility.SetEditorCurves(clip, newBindings, newCurves);
        }

        // Animation-only FBXs exported without "Force Start/End Keying" omit curves on static posed bones
        // (e.g. gun-grip wrist/fingers or unmoved torso/head), leaving Unity Legacy Animation stuck in the
        // previous clip's pose. Bake constant rest curves from the FBX's own bone hierarchy (never root scale).
        static void BakeStaticBonePoses(GameObject root, AnimationClip clip, string animRootPrefix)
        {
            if (root == null || clip == null) return;
            float dur = Mathf.Max(clip.length, 1f / 60f);
            var bindings = AnimationUtility.GetCurveBindings(clip);
            var hasPos = new System.Collections.Generic.HashSet<string>(System.StringComparer.Ordinal);
            var hasRot = new System.Collections.Generic.HashSet<string>(System.StringComparer.Ordinal);
            for (int i = 0; i < bindings.Length; i++)
            {
                var b = bindings[i];
                if (b.type != typeof(Transform)) continue;
                if (b.propertyName.StartsWith("m_LocalPosition.", System.StringComparison.Ordinal))
                    hasPos.Add(b.path);
                else if (b.propertyName.StartsWith("m_LocalRotation.", System.StringComparison.Ordinal))
                    hasRot.Add(b.path);
            }

            string prefix = string.IsNullOrEmpty(animRootPrefix) ? null : animRootPrefix;
            string prefixSlash = prefix != null ? prefix + "/" : null;
            var outB = new System.Collections.Generic.List<EditorCurveBinding>(128);
            var outC = new System.Collections.Generic.List<AnimationCurve>(128);
            static AnimationCurve ConstCurve(float v, float len) =>
                new AnimationCurve(new Keyframe(0f, v, 0f, 0f), new Keyframe(len, v, 0f, 0f));

            foreach (var tr in root.GetComponentsInChildren<Transform>(true))
            {
                if (tr == null || tr == root.transform) continue;
                string rel = AnimationUtility.CalculateTransformPath(tr, root.transform);
                if (string.IsNullOrEmpty(rel)) continue;
                if (prefix != null && rel == prefix) continue;
                string path = prefix != null && !rel.StartsWith(prefixSlash, System.StringComparison.Ordinal)
                    ? prefixSlash + rel : rel;

                if (!hasRot.Contains(path))
                {
                    var q = tr.localRotation;
                    outB.Add(EditorCurveBinding.FloatCurve(path, typeof(Transform), "m_LocalRotation.x")); outC.Add(ConstCurve(q.x, dur));
                    outB.Add(EditorCurveBinding.FloatCurve(path, typeof(Transform), "m_LocalRotation.y")); outC.Add(ConstCurve(q.y, dur));
                    outB.Add(EditorCurveBinding.FloatCurve(path, typeof(Transform), "m_LocalRotation.z")); outC.Add(ConstCurve(q.z, dur));
                    outB.Add(EditorCurveBinding.FloatCurve(path, typeof(Transform), "m_LocalRotation.w")); outC.Add(ConstCurve(q.w, dur));
                }
                if (!hasPos.Contains(path))
                {
                    var p = tr.localPosition;
                    outB.Add(EditorCurveBinding.FloatCurve(path, typeof(Transform), "m_LocalPosition.x")); outC.Add(ConstCurve(p.x, dur));
                    outB.Add(EditorCurveBinding.FloatCurve(path, typeof(Transform), "m_LocalPosition.y")); outC.Add(ConstCurve(p.y, dur));
                    outB.Add(EditorCurveBinding.FloatCurve(path, typeof(Transform), "m_LocalPosition.z")); outC.Add(ConstCurve(p.z, dur));
                }
            }

            if (outB.Count > 0)
                AnimationUtility.SetEditorCurves(clip, outB.ToArray(), outC.ToArray());
        }

        static void ApplyAnimOffset(GameObject root, AnimationClip clip, VmdlModel.Clip c, float scale)
        {
            var bindings = AnimationUtility.GetCurveBindings(clip);
            string rootBone = bindings
                .Where(b => b.type == typeof(Transform) && !string.IsNullOrEmpty(b.path)
                    && b.propertyName == "m_LocalRotation.x")
                .Select(b => b.path)
                .Distinct()
                .OrderBy(p => p.Count(ch => ch == '/'))
                .FirstOrDefault();
            if (string.IsNullOrEmpty(rootBone)) return;
            var rot = c.OffsetRotationXyz;
            var qWorld = Quaternion.AngleAxis(-rot.Z, Vector3.up)
                * Quaternion.AngleAxis(rot.Y, Vector3.right)
                * Quaternion.AngleAxis(-rot.X, Vector3.forward);
            var tWorld = new Vector3(-c.OffsetTranslation.Y, c.OffsetTranslation.Z, c.OffsetTranslation.X) * scale;

            var boneTr = root != null ? root.transform.Find(rootBone) : null;
            var parentRot = boneTr != null && boneTr.parent != null
                ? Quaternion.Inverse(root.transform.rotation) * boneTr.parent.rotation
                : Quaternion.identity;
            var invParent = Quaternion.Inverse(parentRot);
            var qOffset = invParent * qWorld * parentRot;
            var tOffset = invParent * tWorld;

            EditorCurveBinding RotB(string prop) => EditorCurveBinding.FloatCurve(rootBone, typeof(Transform), prop);
            var rx = AnimationUtility.GetEditorCurve(clip, RotB("m_LocalRotation.x"));
            var ry = AnimationUtility.GetEditorCurve(clip, RotB("m_LocalRotation.y"));
            var rz = AnimationUtility.GetEditorCurve(clip, RotB("m_LocalRotation.z"));
            var rw = AnimationUtility.GetEditorCurve(clip, RotB("m_LocalRotation.w"));
            if (rx != null && ry != null && rz != null && rw != null && rx.length > 0)
            {
                int n = rx.length;
                var kx = rx.keys; var ky = ry.keys; var kz = rz.keys; var kw = rw.keys;
                Quaternion prev = default;
                for (int i = 0; i < n; i++)
                {
                    float t = kx[i].time;
                    var q = Quaternion.Normalize(qOffset * new Quaternion(rx.Evaluate(t), ry.Evaluate(t), rz.Evaluate(t), rw.Evaluate(t)));
                    if (i > 0 && Quaternion.Dot(prev, q) < 0f) q = new Quaternion(-q.x, -q.y, -q.z, -q.w);
                    prev = q;
                    kx[i] = new Keyframe(t, q.x); ky[i] = new Keyframe(t, q.y); kz[i] = new Keyframe(t, q.z); kw[i] = new Keyframe(t, q.w);
                }
                var cx = new AnimationCurve(kx); var cy = new AnimationCurve(ky); var cz = new AnimationCurve(kz); var cw = new AnimationCurve(kw);
                for (int i = 0; i < n; i++) { cx.SmoothTangents(i, 0f); cy.SmoothTangents(i, 0f); cz.SmoothTangents(i, 0f); cw.SmoothTangents(i, 0f); }
                AnimationUtility.SetEditorCurve(clip, RotB("m_LocalRotation.x"), cx);
                AnimationUtility.SetEditorCurve(clip, RotB("m_LocalRotation.y"), cy);
                AnimationUtility.SetEditorCurve(clip, RotB("m_LocalRotation.z"), cz);
                AnimationUtility.SetEditorCurve(clip, RotB("m_LocalRotation.w"), cw);
            }

            var px = AnimationUtility.GetEditorCurve(clip, RotB("m_LocalPosition.x"));
            var py = AnimationUtility.GetEditorCurve(clip, RotB("m_LocalPosition.y"));
            var pz = AnimationUtility.GetEditorCurve(clip, RotB("m_LocalPosition.z"));
            if (px != null && py != null && pz != null && px.length > 0)
            {
                int n = px.length;
                var kx = px.keys; var ky = py.keys; var kz = pz.keys;
                for (int i = 0; i < n; i++)
                {
                    float t = kx[i].time;
                    var p = qOffset * new Vector3(px.Evaluate(t), py.Evaluate(t), pz.Evaluate(t)) + tOffset;
                    kx[i] = new Keyframe(t, p.x); ky[i] = new Keyframe(t, p.y); kz[i] = new Keyframe(t, p.z);
                }
                var cx = new AnimationCurve(kx); var cy = new AnimationCurve(ky); var cz = new AnimationCurve(kz);
                for (int i = 0; i < n; i++) { cx.SmoothTangents(i, 0f); cy.SmoothTangents(i, 0f); cz.SmoothTangents(i, 0f); }
                AnimationUtility.SetEditorCurve(clip, RotB("m_LocalPosition.x"), cx);
                AnimationUtility.SetEditorCurve(clip, RotB("m_LocalPosition.y"), cy);
                AnimationUtility.SetEditorCurve(clip, RotB("m_LocalPosition.z"), cz);
            }
        }

        // Closes loop-seam pose gaps via smooth delta blending (zero distortion when start/end already match).
        static void MakePerfectLoop(AnimationClip clip, bool forceBlend)
        {
            float dur = clip.length;
            if (dur <= 0.05f) return;
            float blendDur = Mathf.Min(dur * 0.18f, 0.14f);
            float blendStart = dur - blendDur;
            var bindings = AnimationUtility.GetCurveBindings(clip);
            var outB = new System.Collections.Generic.List<EditorCurveBinding>(bindings.Length);
            var outC = new System.Collections.Generic.List<AnimationCurve>(bindings.Length);
            var rotPaths = bindings
                .Where(b => b.type == typeof(Transform) && b.propertyName.StartsWith("m_LocalRotation.", System.StringComparison.Ordinal))
                .Select(b => b.path)
                .Distinct()
                .ToArray();

            foreach (var path in rotPaths)
            {
                EditorCurveBinding B(string prop) => EditorCurveBinding.FloatCurve(path, typeof(Transform), prop);
                var bx = B("m_LocalRotation.x");
                var by = B("m_LocalRotation.y");
                var bz = B("m_LocalRotation.z");
                var bw = B("m_LocalRotation.w");
                var rx = AnimationUtility.GetEditorCurve(clip, bx);
                var ry = AnimationUtility.GetEditorCurve(clip, by);
                var rz = AnimationUtility.GetEditorCurve(clip, bz);
                var rw = AnimationUtility.GetEditorCurve(clip, bw);
                if (rx == null || ry == null || rz == null || rw == null || rx.length < 2) continue;

                var q0 = Quaternion.Normalize(new Quaternion(rx.Evaluate(0f), ry.Evaluate(0f), rz.Evaluate(0f), rw.Evaluate(0f)));
                var qEndRaw = Quaternion.Normalize(new Quaternion(rx.Evaluate(dur), ry.Evaluate(dur), rz.Evaluate(dur), rw.Evaluate(dur)));
                var qTarget = Quaternion.Dot(q0, qEndRaw) < 0f ? new Quaternion(-q0.x, -q0.y, -q0.z, -q0.w) : q0;
                if (!forceBlend && Quaternion.Angle(qTarget, qEndRaw) <= 0.05f) continue;
                var qErr = qTarget * Quaternion.Inverse(qEndRaw);

                int n = rx.length;
                bool hasEnd = Mathf.Abs(rx.keys[n - 1].time - dur) <= 1e-4f;
                int outCount = hasEnd ? n : n + 1;
                var kx = new Keyframe[outCount];
                var ky = new Keyframe[outCount];
                var kz = new Keyframe[outCount];
                var kw = new Keyframe[outCount];
                Quaternion prevQ = q0;

                for (int i = 0; i < n; i++)
                {
                    float t = rx.keys[i].time;
                    if (t >= blendStart)
                    {
                        float u = Mathf.Clamp01((t - blendStart) / Mathf.Max(1e-4f, blendDur));
                        float s = u * u * (3f - 2f * u);
                        var qCur = Quaternion.Normalize(new Quaternion(rx.Evaluate(t), ry.Evaluate(t), rz.Evaluate(t), rw.Evaluate(t)));
                        var qBlended = Quaternion.Normalize(Quaternion.Slerp(Quaternion.identity, qErr, s) * qCur);
                        if (Quaternion.Dot(qBlended, prevQ) < 0f)
                            qBlended = new Quaternion(-qBlended.x, -qBlended.y, -qBlended.z, -qBlended.w);
                        prevQ = qBlended;
                        kx[i] = new Keyframe(t, qBlended.x);
                        ky[i] = new Keyframe(t, qBlended.y);
                        kz[i] = new Keyframe(t, qBlended.z);
                        kw[i] = new Keyframe(t, qBlended.w);
                    }
                    else
                    {
                        kx[i] = rx.keys[i];
                        ky[i] = ry.keys[i];
                        kz[i] = rz.keys[i];
                        kw[i] = rw.keys[i];
                        prevQ = Quaternion.Normalize(new Quaternion(rx.Evaluate(t), ry.Evaluate(t), rz.Evaluate(t), rw.Evaluate(t)));
                    }
                }
                var qFinal = Quaternion.Dot(qTarget, prevQ) < 0f
                    ? new Quaternion(-qTarget.x, -qTarget.y, -qTarget.z, -qTarget.w) : qTarget;
                kx[outCount - 1] = new Keyframe(dur, qFinal.x);
                ky[outCount - 1] = new Keyframe(dur, qFinal.y);
                kz[outCount - 1] = new Keyframe(dur, qFinal.z);
                kw[outCount - 1] = new Keyframe(dur, qFinal.w);

                var cx = new AnimationCurve(kx);
                var cy = new AnimationCurve(ky);
                var cz = new AnimationCurve(kz);
                var cw = new AnimationCurve(kw);
                for (int i = 0; i < outCount; i++)
                {
                    if (cx.keys[i].time < blendStart) continue;
                    cx.SmoothTangents(i, 0f);
                    cy.SmoothTangents(i, 0f);
                    cz.SmoothTangents(i, 0f);
                    cw.SmoothTangents(i, 0f);
                }
                outB.Add(bx); outC.Add(cx);
                outB.Add(by); outC.Add(cy);
                outB.Add(bz); outC.Add(cz);
                outB.Add(bw); outC.Add(cw);
            }

            foreach (var b in bindings)
            {
                if (b.type != typeof(Transform)) continue;
                if (!b.propertyName.StartsWith("m_LocalPosition.", System.StringComparison.Ordinal)
                    && !b.propertyName.StartsWith("m_LocalScale.", System.StringComparison.Ordinal))
                    continue;
                var curve = AnimationUtility.GetEditorCurve(clip, b);
                if (curve == null || curve.length < 2) continue;

                float v0 = curve.Evaluate(0f);
                float err = v0 - curve.Evaluate(dur);
                if (!forceBlend && Mathf.Abs(err) <= 1e-4f) continue;

                int n = curve.length;
                bool hasEnd = Mathf.Abs(curve.keys[n - 1].time - dur) <= 1e-4f;
                int outCount = hasEnd ? n : n + 1;
                var keys = new Keyframe[outCount];
                for (int i = 0; i < n; i++)
                {
                    float t = curve.keys[i].time;
                    if (t >= blendStart)
                    {
                        float u = Mathf.Clamp01((t - blendStart) / Mathf.Max(1e-4f, blendDur));
                        float s = u * u * (3f - 2f * u);
                        keys[i] = new Keyframe(t, curve.Evaluate(t) + err * s);
                    }
                    else
                    {
                        keys[i] = curve.keys[i];
                    }
                }
                keys[outCount - 1] = new Keyframe(dur, v0);
                var next = new AnimationCurve(keys);
                for (int i = 0; i < outCount; i++)
                    if (next.keys[i].time >= blendStart) next.SmoothTangents(i, 0f);
                outB.Add(b);
                outC.Add(next);
            }
            if (outB.Count > 0)
                AnimationUtility.SetEditorCurves(clip, outB.ToArray(), outC.ToArray());
        }

        // Slicing a clip out of a multi-animation FBX take inherits Hermite tangents from adjacent
        // animations outside [StartFrame, EndFrame], causing violent overshoot twitches on frames 0 and N-1.
        // For looping clips, compute monotone C1 periodic tangents across the wrap seam; for one-shot clips,
        // clamp leaked boundary tangents back to the clip's own interior secant.
        static void FixBoundaryTangents(AnimationClip clip, bool looping)
        {
            float dur = clip.length;
            if (dur <= 1e-4f) return;
            var bindings = AnimationUtility.GetCurveBindings(clip);
            var outB = new System.Collections.Generic.List<EditorCurveBinding>(bindings.Length);
            var outC = new System.Collections.Generic.List<AnimationCurve>(bindings.Length);
            foreach (var b in bindings)
            {
                if (b.type != typeof(Transform)) continue;
                var curve = AnimationUtility.GetEditorCurve(clip, b);
                if (curve == null || curve.length < 2) continue;

                var keys = curve.keys;
                int n = keys.Length;
                float dt0 = keys[1].time - keys[0].time;
                float sec0 = dt0 > 1e-5f ? (keys[1].value - keys[0].value) / dt0 : 0f;
                float dtEnd = keys[n - 1].time - keys[n - 2].time;
                float secEnd = dtEnd > 1e-5f ? (keys[n - 1].value - keys[n - 2].value) / dtEnd : 0f;

                bool changed = false;
                if (looping && keys[0].time <= 1e-4f && Mathf.Abs(keys[n - 1].time - dur) <= 1e-4f)
                {
                    bool isRot = b.propertyName.StartsWith("m_LocalRotation.", System.StringComparison.Ordinal);
                    float sign = isRot && Mathf.Abs(keys[0].value) > 0.05f
                        && Mathf.Abs(keys[n - 1].value + keys[0].value) < Mathf.Abs(keys[n - 1].value - keys[0].value)
                        ? -1f : 1f;
                    float sEndAligned = secEnd * sign;
                    float seamSlope;
                    if (sEndAligned * sec0 <= 0f)
                    {
                        seamSlope = 0f;
                    }
                    else
                    {
                        float w1 = 2f * dt0 + dtEnd;
                        float w2 = dt0 + 2f * dtEnd;
                        seamSlope = (w1 + w2) / (w1 / sEndAligned + w2 / sec0);
                    }
                    keys[0].inTangent = seamSlope;
                    keys[0].outTangent = seamSlope;
                    keys[0].weightedMode = WeightedMode.None;
                    keys[n - 1].inTangent = seamSlope * sign;
                    keys[n - 1].outTangent = seamSlope * sign;
                    keys[n - 1].weightedMode = WeightedMode.None;
                    changed = true;
                }
                else
                {
                    if (Mathf.Abs(keys[0].outTangent - sec0) > Mathf.Max(Mathf.Abs(sec0) * 1.5f, 0.25f))
                    {
                        keys[0].inTangent = sec0;
                        keys[0].outTangent = sec0;
                        keys[0].weightedMode = WeightedMode.None;
                        changed = true;
                    }
                    if (Mathf.Abs(keys[n - 1].inTangent - secEnd) > Mathf.Max(Mathf.Abs(secEnd) * 1.5f, 0.25f))
                    {
                        keys[n - 1].inTangent = secEnd;
                        keys[n - 1].outTangent = secEnd;
                        keys[n - 1].weightedMode = WeightedMode.None;
                        changed = true;
                    }
                }

                if (changed)
                {
                    curve.keys = keys;
                    outB.Add(b);
                    outC.Add(curve);
                }
            }
            if (outB.Count > 0)
                AnimationUtility.SetEditorCurves(clip, outB.ToArray(), outC.ToArray());
        }

        static string MeshName(Renderer r) =>
            r is SkinnedMeshRenderer smr && smr.sharedMesh != null ? smr.sharedMesh.name
            : r.TryGetComponent<MeshFilter>(out var mf) && mf.sharedMesh != null ? mf.sharedMesh.name : null;

        static bool MatchesNode(System.Collections.Generic.ICollection<string> nodes, Renderer r)
        {
            string rn = r.name;
            string mn = MeshName(r);
            foreach (var n in nodes)
            {
                if (n == rn || (mn != null && n == mn)) return true;
                string stripped = VmdlModel.StripMeshSuffix(n);
                if (stripped != n && (stripped == rn || (mn != null && stripped == mn))) return true;
            }
            return false;
        }

        void OnPostprocessModel(GameObject root)
        {
            var model = Load(assetPath, context);
            if (model == null) return;
            var deduplicatedMeshes = new HashSet<Mesh>();
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            {
                if (model.KeepNodes.Count > 0 && !MatchesNode(model.KeepNodes, r))
                {
                    if (r.TryGetComponent<MeshFilter>(out var mf)) Object.DestroyImmediate(mf);
                    Object.DestroyImmediate(r);
                    continue;
                }
                if (MatchesNode(model.HiddenNodes, r))
                {
                    if (!MatchesNode(model.BodygroupNodes, r))
                    {
                        if (r.TryGetComponent<MeshFilter>(out var mf)) Object.DestroyImmediate(mf);
                        Object.DestroyImmediate(r);
                        continue;
                    }
                    r.enabled = false;
                }
                bool hasTwoSided = false;
                foreach (var mat in r.sharedMaterials)
                {
                    if (mat == null) continue;
                    if (mat.GetTexture("_EmissionMap") == null)
                        ClearEmission(mat);
                    if (mat.HasProperty("_Cull") && mat.GetFloat("_Cull") < 0.5f)
                        hasTwoSided = true;
                }
                if (hasTwoSided)
                {
                    Mesh mesh = r is SkinnedMeshRenderer smr ? smr.sharedMesh
                        : r.TryGetComponent<MeshFilter>(out var mf) ? mf.sharedMesh : null;
                    if (mesh != null && deduplicatedMeshes.Add(mesh))
                        StripDuplicateOppositeWindingTriangles(mesh, r.sharedMaterials);
                }
            }

            bool primary = IsPrimaryMesh(model, assetPath);
            if (primary)
            {
                AddAttachments(root, model, ((ModelImporter)assetImporter).globalScale);
                // Keep ModelDoc's original boxes, rather than substituting bone bounds.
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
            if (anim == null || !primary) return;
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
        /// Some WC3 hero meshes (e.g. Toono shiki2 / qiye1 hands) bake duplicate opposite-winding triangles on
        /// the exact same 3D positions. Invisible under WC3's Unshaded lighting, they Z-fight with flipped normals
        /// under two-sided URP Lit. Keep the winding aligned with vertex normals and drop the inverted twin.
        /// </summary>
        static void StripDuplicateOppositeWindingTriangles(Mesh mesh, Material[] materials)
        {
            var verts = mesh.vertices;
            var norms = mesh.normals;
            if (verts == null || verts.Length == 0 || norms == null || norms.Length != verts.Length)
                return;

            var qPos = new Vector3Int[verts.Length];
            for (int i = 0; i < verts.Length; i++)
            {
                var v = verts[i];
                qPos[i] = new Vector3Int(
                    Mathf.RoundToInt(v.x * 10000f),
                    Mathf.RoundToInt(v.y * 10000f),
                    Mathf.RoundToInt(v.z * 10000f));
            }

            var seen = new Dictionary<TriPosKey, (int triIdx, Vector3 fn, float align)>();
            for (int s = 0; s < mesh.subMeshCount; s++)
            {
                var mat = materials != null && s < materials.Length ? materials[s] : null;
                if (mat == null || !mat.HasProperty("_Cull") || mat.GetFloat("_Cull") >= 0.5f)
                    continue;
                var tris = mesh.GetTriangles(s);
                int triCount = tris.Length / 3;
                if (triCount == 0) continue;

                seen.Clear();
                bool[] drop = null;
                int dropped = 0;

                for (int t = 0; t < triCount; t++)
                {
                    int i0 = tris[t * 3], i1 = tris[t * 3 + 1], i2 = tris[t * 3 + 2];
                    Vector3 v0 = verts[i0], v1 = verts[i1], v2 = verts[i2];
                    Vector3 fn = Vector3.Cross(v1 - v0, v2 - v0);
                    if (fn.sqrMagnitude <= 1e-12f) continue;

                    float align = Vector3.Dot(fn, norms[i0] + norms[i1] + norms[i2]);
                    var key = TriPosKey.Create(qPos[i0], qPos[i1], qPos[i2]);
                    if (seen.TryGetValue(key, out var prev))
                    {
                        if (Vector3.Dot(prev.fn, fn) < 0f)
                        {
                            drop ??= new bool[triCount];
                            if (align > prev.align)
                            {
                                if (!drop[prev.triIdx]) { drop[prev.triIdx] = true; dropped++; }
                                seen[key] = (t, fn, align);
                            }
                            else
                            {
                                drop[t] = true;
                                dropped++;
                            }
                        }
                    }
                    else
                    {
                        seen[key] = (t, fn, align);
                    }
                }

                if (dropped == 0) continue;

                var kept = new int[(triCount - dropped) * 3];
                int dst = 0;
                for (int t = 0; t < triCount; t++)
                {
                    if (drop[t]) continue;
                    kept[dst++] = tris[t * 3];
                    kept[dst++] = tris[t * 3 + 1];
                    kept[dst++] = tris[t * 3 + 2];
                }
                mesh.SetTriangles(kept, s);
            }
        }

        readonly struct TriPosKey : System.IEquatable<TriPosKey>
        {
            public readonly Vector3Int A, B, C;
            TriPosKey(Vector3Int a, Vector3Int b, Vector3Int c) { A = a; B = b; C = c; }

            public static TriPosKey Create(Vector3Int p0, Vector3Int p1, Vector3Int p2)
            {
                if (Compare(p0, p1) > 0) (p0, p1) = (p1, p0);
                if (Compare(p1, p2) > 0) (p1, p2) = (p2, p1);
                if (Compare(p0, p1) > 0) (p0, p1) = (p1, p0);
                return new TriPosKey(p0, p1, p2);
            }

            static int Compare(Vector3Int a, Vector3Int b)
            {
                int c = a.x.CompareTo(b.x);
                if (c != 0) return c;
                c = a.y.CompareTo(b.y);
                return c != 0 ? c : a.z.CompareTo(b.z);
            }

            public bool Equals(TriPosKey other) => A == other.A && B == other.B && C == other.C;
            public override bool Equals(object obj) => obj is TriPosKey other && Equals(other);
            public override int GetHashCode() => System.HashCode.Combine(A, B, C);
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
                // Source 2 sanitizes FBX bone-name spaces/punctuation as underscores.
                if (bone == null && !string.IsNullOrEmpty(a.ParentBone))
                    bone = bones.FirstOrDefault(t => SanitizeBoneName(t.name) == a.ParentBone);
                if (bone == null || string.IsNullOrEmpty(a.Name)) continue;
                var r = a.Angles * (Mathf.PI / 180f);
                var m = System.Numerics.Matrix4x4.CreateRotationX(r.Z) * System.Numerics.Matrix4x4.CreateRotationY(r.X) * System.Numerics.Matrix4x4.CreateRotationZ(r.Y);
                var q = System.Numerics.Quaternion.CreateFromRotationMatrix(m);
                var attachment = new GameObject(a.Name).transform;
                attachment.SetParent(bone, false);
                var ls = bone.lossyScale;
                var invBoneScale = new Vector3(
                    Mathf.Abs(ls.x) > 1e-5f ? 1f / ls.x : 1f,
                    Mathf.Abs(ls.y) > 1e-5f ? 1f / ls.y : 1f,
                    Mathf.Abs(ls.z) > 1e-5f ? 1f / ls.z : 1f);
                attachment.localPosition = Vector3.Scale(new Vector3(-a.Origin.X, a.Origin.Y, a.Origin.Z) * scale, invBoneScale);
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

        static bool IsHeroLitAsset(string fbxPath)
        {
            if (string.IsNullOrEmpty(fbxPath)) return false;
            string p = fbxPath.Replace('\\', '/');
            if (p.IndexOf("/Resources/BillyFps/", System.StringComparison.OrdinalIgnoreCase) >= 0) return false;
            if (p.IndexOf("/vfx/", System.StringComparison.OrdinalIgnoreCase) >= 0) return false;
            return p.StartsWith("Assets/Art/Heroes/", System.StringComparison.OrdinalIgnoreCase)
                || p.StartsWith("Assets/Art/Masters/", System.StringComparison.OrdinalIgnoreCase)
                || p.StartsWith("Assets/Art/Items/Strashilka/", System.StringComparison.OrdinalIgnoreCase)
                || p.EndsWith("/pepsiman.fbx", System.StringComparison.OrdinalIgnoreCase);
        }

        internal static float ResolveSurfaceProfile(string explicitProfile, string matName, string texPath)
        {
            if (!string.IsNullOrWhiteSpace(explicitProfile))
            {
                switch (explicitProfile.Trim().ToLowerInvariant())
                {
                    case "skin":
                    case "face": return 1f;
                    case "hair": return 2f;
                    case "leather":
                    case "dark": return 3f;
                    case "metal":
                    case "weapon":
                    case "armor":
                    case "gold": return 4f;
                    case "eye":
                    case "iris":
                    case "glow": return 5f;
                    case "cloth":
                    case "default": return 0f;
                }
            }

            string matLower = (matName ?? string.Empty).ToLowerInvariant();
            string texBase = string.IsNullOrEmpty(texPath) ? string.Empty : Path.GetFileNameWithoutExtension(texPath).ToLowerInvariant();
            // Strip "metal_bat" hero name so Metal Bat's full-body atlas is never misclassified as chrome metal!
            string cleanMat = matLower.Replace("metal_bat", string.Empty);
            string cleanTex = texBase.Replace("metal_bat", string.Empty);

            static bool HasAny(string s, params string[] tokens)
            {
                if (string.IsNullOrEmpty(s)) return false;
                for (int i = 0; i < tokens.Length; i++)
                    if (s.Contains(tokens[i])) return true;
                return false;
            }

            // Texture name takes priority when it clearly identifies an anatomical layer (fixes FUC swapped slot names like Illya).
            if (cleanTex == "eye00" || cleanTex == "eye" || cleanTex == "el"
                || (!cleanTex.Contains("eyepatch") && !cleanTex.Contains("eyelash")
                    && HasAny(cleanTex, "eye_left", "eye_right", "eye_glow", "iris", "eyeball", "pupil")))
                return 5f;
            if (cleanTex == "face_base" || cleanTex == "f" || HasAny(cleanTex, "face", "skin", "yitietoubu", "faceheng"))
                return 1f;
            if (cleanTex == "h" || HasAny(cleanTex, "hair", "bangs", "ponytail"))
                return 2f;
            if (cleanTex == "tex01" || cleanTex == "tex02" || cleanTex == "tex_01" || cleanTex == "tex_02")
                return 0f;

            string tag = cleanMat + " " + cleanTex;
            if (string.IsNullOrWhiteSpace(tag)) return 0f;

            if (!tag.Contains("eyepatch") && !tag.Contains("eyelash")
                && HasAny(tag, "eye_left", "eye_right", "eye_glow", "mat_eye", "eye00", "iris", "eyeball", "pupil", "瞳", "目影"))
                return 5f;
            if (HasAny(tag, "weapon", "sword", "katana", "knife", "blade", "gun", "revolver", "metal", "armor", "badge",
                "zippo", "flask", "harpoon", "buckle", "glasses", "sheer_heart_attack", "steel", "iron", "gold",
                "caliburn", "azot", "buki", "金具", "金属"))
                return 4f;
            if (HasAny(tag, "face", "skin", "head", "neck", "yitietoubu", "faceheng", "顔", "手", "爪", "二重", "眉毛", "歯", "口内", "舌", "表情"))
                return 1f;
            if (HasAny(tag, "hair", "bangs", "ponytail", "髪"))
                return 2f;
            if (HasAny(tag, "leather", "coat", "jacket", "boots", "shoes", "gloves", "belt", "kasa", "vespa_body", "okada_bottom", "革", "ブーツ", "帽子"))
                return 3f;
            return 0f;
        }

        void OnPreprocessMaterialDescription(MaterialDescription description, Material material, AnimationClip[] clips)
        {
            var model = Load(assetPath, context);
            if (model == null) return;
            string matKey = description.materialName.ToLowerInvariant();
            bool twoSided = model.TwoSidedMaterials.Contains(matKey);
            bool alphaClip = model.AlphaClipMaterials.Contains(matKey);
            string texPath = null;

            if (model.Materials.TryGetValue(matKey, out var target))
            {
                string dir = Path.GetDirectoryName(assetPath);
                if (IsDirectTextureTarget(target))
                {
                    texPath = Path.Combine(dir, Path.GetFileName(target)).Replace('\\', '/');
                }
                else
                {
                    string vmatPath = Path.Combine(dir, target + ".vmat").Replace('\\', '/');
                    if (File.Exists(vmatPath))
                    {
                        context.DependsOnSourceAsset(vmatPath);
                        string vmatText = File.ReadAllText(vmatPath);
                        if (Regex.IsMatch(vmatText, @"F_RENDER_BACKFACES\s+1\b")) twoSided = true;
                        // F_ALPHA_TEST in the addon's vmats was set by mistake (docs/DECISIONS.md): ignored.
                        var m = Regex.Match(vmatText, "TextureColor\\s+\"([^\"]+)\"");
                        if (m.Success)
                            texPath = Path.Combine(dir, Path.GetFileName(m.Groups[1].Value)).Replace('\\', '/');
                    }
                    else
                    {
                        Debug.LogWarning($"{assetPath}: missing {vmatPath}");
                    }
                }
            }

            bool useHeroLit = IsHeroLitAsset(assetPath);
            Shader shader;
            if (useHeroLit)
            {
                shader = AssetDatabase.LoadAssetAtPath<Shader>(HeroLitShaderPath) ?? Shader.Find("Fbt/HeroLit");
                if (shader == null) context.DependsOnArtifact(HeroLitShaderPath);
            }
            else if (twoSided)
            {
                context.DependsOnArtifact(HeroLitTwoSidedShaderPath);
                shader = AssetDatabase.LoadAssetAtPath<Shader>(HeroLitTwoSidedShaderPath) ?? Shader.Find("Fbt/HeroLitTwoSided");
            }
            else
            {
                context.DependsOnArtifact(UrpLitShaderPath);
                shader = AssetDatabase.LoadAssetAtPath<Shader>(UrpLitShaderPath) ?? Shader.Find("Universal Render Pipeline/Lit");
            }
            if (shader == null) return;
            material.shader = shader;
            if (useHeroLit)
                material.SetFloat("_Cull", (twoSided || alphaClip) ? 0f : 2f);
            else if (twoSided)
                material.SetFloat("_Cull", 0f);
            if (alphaClip)
            {
                material.SetFloat("_AlphaClip", 1f);
                material.SetFloat("_Cutoff", 0.5f);
                material.SetFloat("_Cull", 0f);
                material.EnableKeyword("_ALPHATEST_ON");
                material.renderQueue = (int)UnityEngine.Rendering.RenderQueue.AlphaTest;
            }
            bool hasPbr = model.PbrMaterials.TryGetValue(matKey, out var pbr);
            if (texPath == null && !hasPbr)
            {
                if (useHeroLit)
                {
                    material.SetFloat("_Metallic", -1f);
                    material.SetFloat("_Smoothness", -1f);
                    material.SetFloat("_SurfaceProfile", ResolveSurfaceProfile(null, description.materialName, null));
                    material.SetFloat("_RimScale", 1f);
                    material.SetFloat("_ShadowWarmth", 0f);
                }
                return;
            }

            string dirPath = Path.GetDirectoryName(assetPath);
            if (texPath != null)
            {
                context.DependsOnArtifact(texPath);
                var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
                if (tex == null) { Debug.LogWarning($"{assetPath}: missing texture {texPath}"); if (!hasPbr) return; }
                else material.SetTexture("_BaseMap", tex);
            }

            Color baseCol = Color.white;
            if (hasPbr && pbr.BaseColor != null && pbr.BaseColor.Length >= 3)
            {
                float a = pbr.BaseColor.Length >= 4 ? pbr.BaseColor[3] : 1f;
                baseCol = new Color(pbr.BaseColor[0], pbr.BaseColor[1], pbr.BaseColor[2], a);
            }
            material.SetColor("_BaseColor", baseCol);
            if (useHeroLit)
            {
                material.SetFloat("_Metallic", hasPbr && pbr.Metallic >= 0f ? pbr.Metallic : -1f);
                material.SetFloat("_Smoothness", hasPbr && pbr.Smoothness >= 0f ? pbr.Smoothness : -1f);
                material.SetFloat("_SurfaceProfile", ResolveSurfaceProfile(hasPbr ? pbr.SurfaceProfile : null, description.materialName, texPath));
                material.SetFloat("_RimScale", hasPbr && pbr.RimScale >= 0f ? pbr.RimScale : 1f);
                material.SetFloat("_ShadowWarmth", hasPbr ? pbr.ShadowWarmth : 0f);
            }
            else
            {
                material.SetFloat("_Smoothness", hasPbr && pbr.Smoothness >= 0f ? pbr.Smoothness : 0f);
                if (hasPbr && pbr.Metallic >= 0f)
                    material.SetFloat("_Metallic", pbr.Metallic);
            }

            if (hasPbr)
            {
                if (!string.IsNullOrEmpty(pbr.NormalMap))
                {
                    string nrmPath = Path.Combine(dirPath, Path.GetFileName(pbr.NormalMap)).Replace('\\', '/');
                    context.DependsOnArtifact(nrmPath);
                    var nrmTex = AssetDatabase.LoadAssetAtPath<Texture2D>(nrmPath);
                    if (nrmTex != null)
                    {
                        material.SetTexture("_BumpMap", nrmTex);
                        material.SetFloat("_BumpScale", 1f);
                        material.EnableKeyword("_NORMALMAP");
                    }
                    else
                    {
                        Debug.LogWarning($"{assetPath}: missing normal map {nrmPath}");
                    }
                }
                if (useHeroLit && !string.IsNullOrEmpty(pbr.MaskMap))
                {
                    string maskPath = Path.Combine(dirPath, Path.GetFileName(pbr.MaskMap)).Replace('\\', '/');
                    context.DependsOnArtifact(maskPath);
                    var maskTex = AssetDatabase.LoadAssetAtPath<Texture2D>(maskPath);
                    if (maskTex != null)
                    {
                        material.SetTexture("_MaskMap", maskTex);
                        material.EnableKeyword("_HERO_MASKMAP");
                    }
                    else
                    {
                        Debug.LogWarning($"{assetPath}: missing hero mask map {maskPath}");
                    }
                }
                if (!string.IsNullOrEmpty(pbr.MetallicGlossMap))
                {
                    string metPath = Path.Combine(dirPath, Path.GetFileName(pbr.MetallicGlossMap)).Replace('\\', '/');
                    context.DependsOnArtifact(metPath);
                    var metTex = AssetDatabase.LoadAssetAtPath<Texture2D>(metPath);
                    if (metTex != null)
                    {
                        material.SetTexture("_MetallicGlossMap", metTex);
                        material.EnableKeyword("_METALLICSPECGLOSSMAP");
                    }
                    else
                    {
                        Debug.LogWarning($"{assetPath}: missing metallic map {metPath}");
                    }
                }
            }
            ClearEmission(material);
        }

        static void ClearEmission(Material material)
        {
            material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.EmissiveIsBlack;
            material.DisableKeyword("_EMISSION");
            material.SetColor("_EmissionColor", Color.black);
            material.SetTexture("_EmissionMap", null);
        }
    }
}
