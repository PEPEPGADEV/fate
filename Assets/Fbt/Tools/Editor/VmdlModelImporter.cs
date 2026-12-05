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
        const string HeroLitTwoSidedShaderPath = "Assets/Fbt/View/Resources/HeroLitTwoSided.shader";

        [System.Serializable]
        sealed class UnityManifestDto
        {
            public string primaryMeshSource;
            public float scale = 1f;
            public UnityMaterialDto[] materials;
            public string[] hiddenNodes;
            public UnityClipDto[] clips;
        }

        [System.Serializable]
        sealed class UnityMaterialDto
        {
            public string from;
            public string texture;
            public bool twoSided;
            public bool alphaClip;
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
            public float fadeIn = 0.2f;
            public float fadeOut = 0.2f;
            public UnityBodygroupDto[] bodygroups;
        }

        [System.Serializable]
        sealed class UnityBodygroupDto
        {
            public int frame;
            public string node;
            public bool visible;
        }

        public override uint GetVersion() => 3;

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
                Scale = dto.scale > 0f ? dto.scale : 1f,
            };

            if (dto.materials != null)
            {
                foreach (var mat in dto.materials)
                {
                    if (mat == null || string.IsNullOrWhiteSpace(mat.from) || string.IsNullOrWhiteSpace(mat.texture)) continue;
                    string key = mat.from.Trim().ToLowerInvariant();
                    model.Materials[key] = mat.texture.Trim();
                    if (mat.twoSided) model.TwoSidedMaterials.Add(key);
                    if (mat.alphaClip) model.AlphaClipMaterials.Add(key);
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
                        FadeIn = c.fadeIn >= 0f ? c.fadeIn : 0.2f,
                        FadeOut = c.fadeOut >= 0f ? c.fadeOut : 0.2f,
                    };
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

        // HUD icons/portraits import crisp without mipmaps or NPOT rescaling.
        void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith("Assets/Fbt/View/Resources/Hud/", System.StringComparison.OrdinalIgnoreCase)) return;
            var ti = (TextureImporter)assetImporter;
            ti.mipmapEnabled = false;
            ti.npotScale = TextureImporterNPOTScale.None;
            ti.alphaIsTransparency = true;
            ti.textureCompression = TextureImporterCompression.Uncompressed;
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
            // 60 fps FBX takes authored with vmdl framerate = 30 stretch to ModelDoc's timing.
            if (c.Framerate > 0f && Mathf.Abs(clip.frameRate - c.Framerate) > 0.01f)
            {
                float timeScale = clip.frameRate / c.Framerate;
                foreach (var binding in AnimationUtility.GetCurveBindings(clip))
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
                    AnimationUtility.SetEditorCurve(clip, binding, curve);
                }
                clip.frameRate = c.Framerate;
            }
            if (c.HasAnimOffset) ApplyAnimOffset(root, clip, c, ((ModelImporter)assetImporter).globalScale);
            if (c.Looping) MakePerfectLoop(clip, c.SmoothLoop);
            if (c.Looping || c.StartFrame > 0 || c.EndFrame >= 0) FixBoundaryTangents(clip, c.Looping);
            float eventFps = c.Framerate > 0f ? c.Framerate : clip.frameRate > 0f ? clip.frameRate : SourceFps;
            AnimationUtility.SetAnimationEvents(clip, c.Bodygroups.SelectMany(b => b.Nodes.Select(n => new AnimationEvent
            {
                time = Mathf.Min(b.Frame / eventFps, clip.length),
                functionName = "Bodygroup",
                stringParameter = n,
                intParameter = b.Visible ? 1 : 0,
            })).ToArray());
        }

        static void ApplyAnimOffset(GameObject root, AnimationClip clip, VmdlModel.Clip c, float scale)
        {
            var bindings = AnimationUtility.GetCurveBindings(clip);
            string rootBone = bindings
                .Where(b => b.type == typeof(Transform) && !string.IsNullOrEmpty(b.path) && !b.path.Contains('/'))
                .Select(b => b.path)
                .FirstOrDefault();
            if (string.IsNullOrEmpty(rootBone)) return;
            var rot = c.OffsetRotationXyz;
            var qOffset = Quaternion.AngleAxis(-rot.Z, Vector3.up)
                * Quaternion.AngleAxis(rot.Y, Vector3.right)
                * Quaternion.AngleAxis(-rot.X, Vector3.forward);
            var tOffset = new Vector3(-c.OffsetTranslation.Y, c.OffsetTranslation.Z, c.OffsetTranslation.X) * scale;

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
            var rotPaths = bindings
                .Where(b => b.type == typeof(Transform) && b.propertyName.StartsWith("m_LocalRotation.", System.StringComparison.Ordinal))
                .Select(b => b.path)
                .Distinct()
                .ToArray();

            foreach (var path in rotPaths)
            {
                EditorCurveBinding B(string prop) => EditorCurveBinding.FloatCurve(path, typeof(Transform), prop);
                var rx = AnimationUtility.GetEditorCurve(clip, B("m_LocalRotation.x"));
                var ry = AnimationUtility.GetEditorCurve(clip, B("m_LocalRotation.y"));
                var rz = AnimationUtility.GetEditorCurve(clip, B("m_LocalRotation.z"));
                var rw = AnimationUtility.GetEditorCurve(clip, B("m_LocalRotation.w"));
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
                AnimationUtility.SetEditorCurve(clip, B("m_LocalRotation.x"), cx);
                AnimationUtility.SetEditorCurve(clip, B("m_LocalRotation.y"), cy);
                AnimationUtility.SetEditorCurve(clip, B("m_LocalRotation.z"), cz);
                AnimationUtility.SetEditorCurve(clip, B("m_LocalRotation.w"), cw);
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
                AnimationUtility.SetEditorCurve(clip, b, next);
            }
        }

        // Slicing a clip out of a multi-animation FBX take inherits Hermite tangents from adjacent
        // animations outside [StartFrame, EndFrame], causing violent overshoot twitches on frames 0 and N-1.
        // For looping clips, compute monotone C1 periodic tangents across the wrap seam; for one-shot clips,
        // clamp leaked boundary tangents back to the clip's own interior secant.
        static void FixBoundaryTangents(AnimationClip clip, bool looping)
        {
            float dur = clip.length;
            if (dur <= 1e-4f) return;
            foreach (var b in AnimationUtility.GetCurveBindings(clip))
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
                    AnimationUtility.SetEditorCurve(clip, b, curve);
                }
            }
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
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            {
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
                foreach (var mat in r.sharedMaterials)
                    if (mat != null && mat.GetTexture("_EmissionMap") == null)
                        ClearEmission(mat);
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

            Shader shader;
            if (twoSided)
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
            if (twoSided) material.SetFloat("_Cull", 0f);
            if (alphaClip)
            {
                material.SetFloat("_AlphaClip", 1f);
                material.SetFloat("_Cutoff", 0.5f);
                material.SetFloat("_Cull", 0f);
                material.EnableKeyword("_ALPHATEST_ON");
                material.renderQueue = (int)UnityEngine.Rendering.RenderQueue.AlphaTest;
            }
            if (texPath == null) return;

            context.DependsOnArtifact(texPath);
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
            if (tex == null) { Debug.LogWarning($"{assetPath}: missing texture {texPath}"); return; }
            material.SetTexture("_BaseMap", tex);
            material.SetColor("_BaseColor", Color.white);
            material.SetFloat("_Smoothness", 0f);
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
