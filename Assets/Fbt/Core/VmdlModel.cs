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
            public bool Looping;
            /// <summary>Seconds of blend into and out of the clip (vmdl fade_in_time, fade_out_time; default 0.2).</summary>
            public float FadeIn, FadeOut;
            public List<BodygroupSet> Bodygroups = new List<BodygroupSet>();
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

        public readonly List<Clip> Clips = new List<Clip>();
        // Created by ChatGPT/Codex: model-space hitboxes retain their source bone coordinates for VFX.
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
        /// <summary>FBX nodes not drawn by default (they belong to a bodygroup).</summary>
        public readonly List<string> HiddenNodes = new List<string>();
        /// <summary>Lowercase FBX material name ("imported material 1") → vmat file name without folder.</summary>
        public readonly Dictionary<string, string> Materials = new Dictionary<string, string>();

        public static VmdlModel Parse(string text)
        {
            var root = Kv3.Parse(text);
            var model = new VmdlModel();

            // Render mesh name → FBX nodes it imports alone (exclude_by_default + exception_list).
            var meshNodes = new Dictionary<string, string[]>();
            foreach (var mesh in Kv3.FindClass(root, "RenderMeshFile"))
            {
                if (!(mesh.TryGetValue("import_filter", out var f) && f is Dictionary<string, object> filter)) continue;
                var nodes = Strings(filter, "exception_list");
                if (filter.TryGetValue("exclude_by_default", out var ex) && ex is true)
                    meshNodes[Str(mesh, "name")] = nodes;
                else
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
                    StartFrame = Int(anim, "start_frame"),
                    EndFrame = Int(anim, "end_frame"),
                    Looping = anim.TryGetValue("looping", out var loop) && loop is true,
                    FadeIn = Float(anim, "fade_in_time", 0.2f),
                    FadeOut = Float(anim, "fade_out_time", 0.2f),
                };
                foreach (var ev in Kv3.FindClass(anim, "AnimEvent"))
                {
                    if (Str(ev, "event_class") != "AE_BODYGROUP_SET_VALUE") continue;
                    if (!(ev.TryGetValue("event_keys", out var k) && k is Dictionary<string, object> keys)) continue;
                    if (!groupNodes.TryGetValue(Str(keys, "bodygroup"), out var nodes)) continue;
                    clip.Bodygroups.Add(new BodygroupSet { Frame = Int(ev, "event_frame"), Nodes = nodes, Visible = Int(keys, "value") != 0 });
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

            // Created by ChatGPT/Codex.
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
        static int Int(Dictionary<string, object> d, string key) => d.TryGetValue(key, out var v) && v is double n ? (int)n : 0;
        static float Float(Dictionary<string, object> d, string key, float def) => d.TryGetValue(key, out var v) && v is double n ? (float)n : def;
        static System.Numerics.Vector3 Vector(Dictionary<string, object> d, string key) =>
            d.TryGetValue(key, out var v) && v is List<object> l && l.Count >= 3 && l[0] is double x && l[1] is double y && l[2] is double z
                ? new System.Numerics.Vector3((float)x, (float)y, (float)z) : default;
        static string[] Strings(Dictionary<string, object> d, string key) =>
            d.TryGetValue(key, out var v) && v is List<object> l ? l.OfType<string>().ToArray() : Array.Empty<string>();
    }
}
