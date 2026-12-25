using System;
using System.Collections.Generic;
using System.Linq;

namespace Fbt.Core
{
    /// <summary>
    /// What a Dota .vmdl says about its source FBX: clips as frame ranges of one take, which
    /// FBX nodes bodygroups toggle, and material remaps of the default group.
    /// </summary>
    public sealed class VmdlModel
    {
        public sealed class Clip
        {
            public string Name;
            /// <summary>FBX file name the clip is cut from, without folder.</summary>
            public string Source;
            /// <summary>-1 in the vmdl: start of the take / whole take.</summary>
            public int StartFrame, EndFrame;
            /// <summary>Explicit playback rate from the vmdl, or -1 to keep the FBX take's rate.</summary>
            public float Framerate = -1f;
            public bool Looping;
            public bool SmoothLoop;
            /// <summary>When true, writes constant pose curves from the source FBX rest hierarchy for any bone lacking rotation/position curves.</summary>
            public bool BakeStaticBones;
            /// <summary>Seconds of blend into and out of the clip (vmdl fade_in_time, fade_out_time; default 0.2).</summary>
            public float FadeIn, FadeOut;
            // Active AnimOffset turns/shifts clips authored in a different root orientation.
            public bool HasAnimOffset;
            public System.Numerics.Vector3 OffsetTranslation, OffsetRotationXyz;
            public List<BodygroupSet> Bodygroups = new List<BodygroupSet>();
            public List<TimeKey> TimeMap = new List<TimeKey>();
        }

        /// <summary>Piecewise retiming knot mapping a source take frame to an output clip timestamp in seconds.</summary>
        public readonly struct TimeKey
        {
            public readonly float Frame;
            public readonly float Time;

            public TimeKey(float frame, float time)
            {
                Frame = frame;
                Time = time;
            }
        }

        // Non-disabled AE_CL_CREATE_PARTICLE_EFFECT events referenced inside the vmdl.
        public sealed class ParticleEvent
        {
            public string Clip, Particle, Attachment0, AttachmentType0, Attachment1, AttachmentType1;
            public int Frame;
        }

        /// <summary>At <see cref="Frame"/> of the clip, show or hide FBX nodes <see cref="Nodes"/>.</summary>
        public sealed class BodygroupSet
        {
            public int Frame;
            public string[] Nodes;
            public bool Visible;
        }

        /// <summary>A named point on a bone (vmdl Attachment), in the bone's space: Source axes and units.</summary>
        public sealed class Attachment
        {
            public string Name, ParentBone;
            public System.Numerics.Vector3 Origin;
            /// <summary>relative_angles: pitch, yaw, roll in degrees.</summary>
            public System.Numerics.Vector3 Angles;
            public bool IgnoreRotation;
        }

        /// <summary>File name of the first RenderMeshFile (e.g. "rin2.fbx" for "rin.vmdl").</summary>
        public string PrimaryMeshSource;
        /// <summary>Optional armature node prefix prepended to external animation FBX curve paths when Unity strips their single root.</summary>
        public string AnimRootPrefix;
        public readonly List<Clip> Clips = new List<Clip>();
        public readonly List<ParticleEvent> ParticleEvents = new List<ParticleEvent>();
        // Model-space hitboxes retain their source bone coordinates for VFX.
        public sealed class Hitbox
        {
            public string Set, Bone;
            public System.Numerics.Vector3 Min, Max;
        }
        public readonly List<Hitbox> Hitboxes = new List<Hitbox>();
        // shortcut: weighted attachments (several influences) take their first bone only; no hero model has one.
        public readonly List<Attachment> Attachments = new List<Attachment>();
        /// <summary>Uniform scale from ModelModifier_ScaleAndMirror, on top of the FBX units.</summary>
        // shortcut: mirror flags are ignored; no hero model sets them.
        public float Scale = 1f;
        /// <summary>FBX nodes not drawn by default (excluded from the base mesh; some belong to a bodygroup, others are permanently excluded).</summary>
        public readonly List<string> HiddenNodes = new List<string>();
        /// <summary>Optional allowlist of FBX renderer/mesh names to keep (when non-empty, all other renderers are stripped at import).</summary>
        public readonly HashSet<string> KeepNodes = new HashSet<string>();
        /// <summary>FBX nodes imported as selectable bodygroup meshes (exclude_by_default = true).</summary>
        public readonly HashSet<string> BodygroupNodes = new HashSet<string>();
        /// <summary>Optional PBR / stylized hero overrides from a Unity .fbtmodel.json manifest.</summary>
        public sealed class PbrMaterial
        {
            public string NormalMap;
            public string MetallicGlossMap;
            public string MaskMap;
            public string SurfaceProfile;
            public float Metallic = -1f;
            public float Smoothness = -1f;
            public float RimScale = -1f;
            public float ShadowWarmth = 0f;
            public float[] BaseColor;
        }

        /// <summary>Lowercase FBX material name ("imported material 1") → vmat file name or direct texture file.</summary>
        public readonly Dictionary<string, string> Materials = new Dictionary<string, string>();
        /// <summary>Lowercase FBX material names with optional PBR properties in a Unity .fbtmodel.json manifest.</summary>
        public readonly Dictionary<string, PbrMaterial> PbrMaterials = new Dictionary<string, PbrMaterial>();
        /// <summary>Lowercase FBX material names marked two-sided in a Unity .fbtmodel.json manifest.</summary>
        public readonly HashSet<string> TwoSidedMaterials = new HashSet<string>();
        /// <summary>Lowercase FBX material names marked alpha-clipped (cutout) in a Unity .fbtmodel.json manifest.</summary>
        public readonly HashSet<string> AlphaClipMaterials = new HashSet<string>();

        /// <summary>ModelDoc names Blender multi-mesh nodes "&lt;node&gt;_mesh0003" while Unity imports "&lt;node&gt;".</summary>
        public static string StripMeshSuffix(string name)
        {
            if (string.IsNullOrEmpty(name)) return name;
            int idx = name.LastIndexOf("_mesh", StringComparison.OrdinalIgnoreCase);
            if (idx <= 0) return name;
            for (int i = idx + 5; i < name.Length; i++)
                if (!char.IsDigit(name[i])) return name;
            return name.Substring(0, idx);
        }

        public static VmdlModel Parse(string text)
        {
            var root = Kv3.Parse(text);
            var model = new VmdlModel();

            // Render mesh name → FBX nodes it imports alone (exclude_by_default + exception_list).
            var meshNodes = new Dictionary<string, string[]>();
            foreach (var mesh in Kv3.FindClass(root, "RenderMeshFile"))
            {
                bool isPrimaryMesh = string.IsNullOrEmpty(model.PrimaryMeshSource);
                if (isPrimaryMesh)
                    model.PrimaryMeshSource = FileName(Str(mesh, "filename") ?? "");
                if (!(mesh.TryGetValue("import_filter", out var f) && f is Dictionary<string, object> filter)) continue;
                var nodes = Strings(filter, "exception_list");
                if (filter.TryGetValue("exclude_by_default", out var ex) && ex is true)
                {
                    meshNodes[Str(mesh, "name")] = nodes;
                    foreach (var n in nodes) model.BodygroupNodes.Add(n);
                }
                else if (isPrimaryMesh)
                    model.HiddenNodes.AddRange(nodes);
            }

            // Bodygroup → FBX nodes of its "visible" choice.
            var groupNodes = new Dictionary<string, string[]>();
            foreach (var group in Kv3.FindClass(root, "BodyGroup"))
                groupNodes[Str(group, "name")] = Kv3.FindClass(group, "BodyGroupChoice")
                    .SelectMany(c => Strings(c, "meshes"))
                    .SelectMany(m => meshNodes.TryGetValue(m, out var n) ? n : Array.Empty<string>())
                    .ToArray();

            foreach (var anim in Kv3.FindClass(root, "AnimFile"))
            {
                var clip = new Clip
                {
                    Name = Str(anim, "name"),
                    Source = FileName(Str(anim, "source_filename") ?? ""),
                    StartFrame = Int(anim, "start_frame", -1),
                    EndFrame = Int(anim, "end_frame", -1),
                    Framerate = Float(anim, "framerate", -1f),
                    Looping = anim.TryGetValue("looping", out var loop) && loop is true,
                    FadeIn = Float(anim, "fade_in_time", 0.2f),
                    FadeOut = Float(anim, "fade_out_time", 0.2f),
                };
                foreach (var sl in Kv3.FindClass(anim, "AnimSmoothLoop"))
                {
                    if (sl.TryGetValue("disabled", out var dis) && dis is true) continue;
                    clip.SmoothLoop = true;
                    break;
                }
                foreach (var ao in Kv3.FindClass(anim, "AnimOffset"))
                {
                    if (ao.TryGetValue("disabled", out var dis) && dis is true) continue;
                    var tr = Vector(ao, "translation");
                    var rot = Vector(ao, "rotation_xyz");
                    if (tr == default && rot == default) continue;
                    clip.HasAnimOffset = true;
                    clip.OffsetTranslation = tr;
                    clip.OffsetRotationXyz = rot;
                }
                foreach (var ev in Kv3.FindClass(anim, "AnimEvent"))
                {
                    if (ev.TryGetValue("disabled", out var dis) && dis is true) continue;
                    string evClass = Str(ev, "event_class");
                    if (!(ev.TryGetValue("event_keys", out var k) && k is Dictionary<string, object> keys)) continue;
                    if (evClass == "AE_BODYGROUP_SET_VALUE")
                    {
                        if (!groupNodes.TryGetValue(Str(keys, "bodygroup"), out var nodes)) continue;
                        clip.Bodygroups.Add(new BodygroupSet { Frame = Int(ev, "event_frame"), Nodes = nodes, Visible = Int(keys, "value") != 0 });
                    }
                    else if (evClass == "AE_CL_CREATE_PARTICLE_EFFECT")
                    {
                        string pfx = Str(keys, "name");
                        if (!string.IsNullOrEmpty(pfx))
                            model.ParticleEvents.Add(new ParticleEvent
                            {
                                Clip = clip.Name,
                                Frame = Int(ev, "event_frame"),
                                Particle = pfx,
                                Attachment0 = Str(keys, "attachment_point"),
                                AttachmentType0 = Str(keys, "attachment_type"),
                                Attachment1 = Str(keys, "attachment_point_cp1"),
                                AttachmentType1 = Str(keys, "attachment_type_cp1"),
                            });
                    }
                }
                model.Clips.Add(clip);
            }

            foreach (var a in Kv3.FindClass(root, "Attachment"))
                model.Attachments.Add(new Attachment
                {
                    Name = Str(a, "name"),
                    ParentBone = Str(a, "parent_bone"),
                    Origin = Vector(a, "relative_origin"),
                    Angles = Vector(a, "relative_angles"),
                    IgnoreRotation = a.TryGetValue("ignore_rotation", out var ignore) && ignore is true,
                });

            foreach (var mod in Kv3.FindClass(root, "ModelModifier_ScaleAndMirror"))
                if (mod.TryGetValue("scale", out var s) && s is double scale) model.Scale *= (float)scale;

            foreach (var set in Kv3.FindClass(root, "HitboxSet"))
                foreach (var box in Kv3.FindClass(set, "Hitbox"))
                    model.Hitboxes.Add(new Hitbox { Set = Str(set, "name") ?? "default", Bone = Str(box, "parent_bone"),
                        Min = Vector(box, "hitbox_mins"), Max = Vector(box, "hitbox_maxs") });

            foreach (var group in Kv3.FindClass(root, "DefaultMaterialGroup"))
                if (group.TryGetValue("remaps", out var r) && r is List<object> remaps)
                    foreach (var o in remaps.OfType<Dictionary<string, object>>())
                        model.Materials[Path(Str(o, "from")).ToLowerInvariant()] = Path(Str(o, "to"));

            return model;
        }

        static string FileName(string p) => p.Substring(p.LastIndexOf('/') + 1);

        // "a/b/imported material 1.vmat" → "imported material 1"
        static string Path(string p)
        {
            var name = FileName(p);
            return name.EndsWith(".vmat", StringComparison.OrdinalIgnoreCase) ? name.Substring(0, name.Length - 5) : name;
        }

        static string Str(Dictionary<string, object> d, string key) => d.TryGetValue(key, out var v) ? v as string : null;
        static int Int(Dictionary<string, object> d, string key, int def = 0) => d.TryGetValue(key, out var v) && v is double n ? (int)n : def;
        static float Float(Dictionary<string, object> d, string key, float def) => d.TryGetValue(key, out var v) && v is double n ? (float)n : def;
        static System.Numerics.Vector3 Vector(Dictionary<string, object> d, string key) =>
            d.TryGetValue(key, out var v) && v is List<object> l && l.Count >= 3 && l[0] is double x && l[1] is double y && l[2] is double z
                ? new System.Numerics.Vector3((float)x, (float)y, (float)z) : default;
        static string[] Strings(Dictionary<string, object> d, string key) =>
            d.TryGetValue(key, out var v) && v is List<object> l ? l.OfType<string>().ToArray() : Array.Empty<string>();
    }
}
