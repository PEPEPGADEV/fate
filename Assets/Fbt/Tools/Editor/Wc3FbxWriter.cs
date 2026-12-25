using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace Fbt.Tools
{
    /// <summary>
    /// Minimal ASCII FBX 7.4 writer for a baked WC3 hero (Z up, X forward like 3ds Max, 1 unit = 1 game unit):
    /// skinned meshes, a LimbNode hierarchy with one bind pose, named materials (textures come from
    /// `.fbtmodel.json`), and one take of linear per-axis TRS curves at 30 fps.
    /// </summary>
    sealed class Wc3FbxWriter
    {
        public const long TicksPerFrame = 1539538600L; // FBX KTime: 46186158000 per second / 30 fps

        public sealed class Curve
        {
            public int[] Frames;
            public float[] Values;
        }

        public sealed class Node
        {
            public string Name;
            public int Parent = -1;
            public float[] Translation = new float[3];
            public float[] RotationDeg = new float[3];
            public float[] Scale = { 1f, 1f, 1f };
            public float[] BindPosition = new float[3]; // global translation at bind (rotation identity, scale 1)
            public Curve[] T, R, S; // per axis, null when static
        }

        public sealed class Cluster
        {
            public int Node;
            public readonly List<int> Indexes = new List<int>();
            public readonly List<float> Weights = new List<float>();
        }

        public sealed class Mesh
        {
            public string Name;
            public int Material;
            public float[] Positions, Normals, Uvs;
            public int[] Triangles;
            public readonly List<Cluster> Clusters = new List<Cluster>();
        }

        public readonly List<Node> Nodes = new List<Node>();
        public readonly List<Mesh> Meshes = new List<Mesh>();
        public readonly List<string> Materials = new List<string>();
        public int TakeFrames;
        public string TakeName = "Take 001";

        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        StreamWriter w;
        long nextId = 1000000;
        long Id() => nextId++;

        public void Write(string path)
        {
            using (w = new StreamWriter(path, false, new UTF8Encoding(false)))
            {
                w.NewLine = "\n";
                long stop = TakeFrames * TicksPerFrame;
                int curveNodes = 0, curves = 0, clusters = 0;
                foreach (var n in Nodes)
                    foreach (var c in new[] { n.T, n.R, n.S })
                        if (c != null) { curveNodes++; curves += 3; }
                foreach (var m in Meshes) clusters += m.Clusters.Count;

                w.WriteLine("; FBX 7.4.0 project file");
                w.WriteLine("; Fbt Wc3HeroModelConverter");
                w.WriteLine("FBXHeaderExtension:  {");
                w.WriteLine("\tFBXHeaderVersion: 1003");
                w.WriteLine("\tFBXVersion: 7400");
                w.WriteLine("\tCreator: \"Fbt Wc3HeroModelConverter\"");
                w.WriteLine("}");
                w.WriteLine("GlobalSettings:  {");
                w.WriteLine("\tVersion: 1000");
                w.WriteLine("\tProperties70:  {");
                P("UpAxis", "int", "Integer", "", "2");
                P("UpAxisSign", "int", "Integer", "", "1");
                P("FrontAxis", "int", "Integer", "", "1");
                P("FrontAxisSign", "int", "Integer", "", "-1");
                P("CoordAxis", "int", "Integer", "", "0");
                P("CoordAxisSign", "int", "Integer", "", "1");
                P("OriginalUpAxis", "int", "Integer", "", "2");
                P("OriginalUpAxisSign", "int", "Integer", "", "1");
                P("UnitScaleFactor", "double", "Number", "", "1");
                P("OriginalUnitScaleFactor", "double", "Number", "", "1");
                P("TimeMode", "enum", "", "", "6");
                P("TimeSpanStart", "KTime", "Time", "", "0");
                P("TimeSpanStop", "KTime", "Time", "", stop.ToString(Inv));
                P("CustomFrameRate", "double", "Number", "", "-1");
                w.WriteLine("\t}");
                w.WriteLine("}");

                w.WriteLine("Definitions:  {");
                w.WriteLine("\tVersion: 100");
                Def("GlobalSettings", 1);
                Def("Model", Nodes.Count + Meshes.Count);
                Def("NodeAttribute", Nodes.Count);
                Def("Geometry", Meshes.Count);
                Def("Material", Materials.Count);
                Def("Deformer", Meshes.Count + clusters);
                Def("Pose", 1);
                Def("AnimationStack", 1);
                Def("AnimationLayer", 1);
                Def("AnimationCurveNode", curveNodes);
                Def("AnimationCurve", curves);
                w.WriteLine("}");

                var conn = new StringBuilder();
                var nodeIds = new long[Nodes.Count];
                var materialIds = new long[Materials.Count];
                w.WriteLine("Objects:  {");

                for (int i = 0; i < Nodes.Count; i++)
                {
                    var n = Nodes[i];
                    long attr = Id();
                    nodeIds[i] = Id();
                    w.WriteLine($"\tNodeAttribute: {attr}, \"NodeAttribute::{Esc(n.Name)}\", \"LimbNode\" {{");
                    w.WriteLine("\t\tTypeFlags: \"Skeleton\"");
                    w.WriteLine("\t}");
                    w.WriteLine($"\tModel: {nodeIds[i]}, \"Model::{Esc(n.Name)}\", \"LimbNode\" {{");
                    w.WriteLine("\t\tVersion: 232");
                    w.WriteLine("\t\tProperties70:  {");
                    P("InheritType", "enum", "", "", "1", 3);
                    P("Lcl Translation", "Lcl Translation", "", "A", V(n.Translation), 3);
                    P("Lcl Rotation", "Lcl Rotation", "", "A", V(n.RotationDeg), 3);
                    P("Lcl Scaling", "Lcl Scaling", "", "A", V(n.Scale), 3);
                    w.WriteLine("\t\t}");
                    w.WriteLine("\t\tShading: Y");
                    w.WriteLine("\t\tCulling: \"CullingOff\"");
                    w.WriteLine("\t}");
                    conn.Append($"\tC: \"OO\",{attr},{nodeIds[i]}\n");
                }
                for (int i = 0; i < Nodes.Count; i++)
                    conn.Append($"\tC: \"OO\",{nodeIds[i]},{(Nodes[i].Parent >= 0 ? nodeIds[Nodes[i].Parent] : 0)}\n");

                for (int i = 0; i < Materials.Count; i++)
                {
                    materialIds[i] = Id();
                    w.WriteLine($"\tMaterial: {materialIds[i]}, \"Material::{Esc(Materials[i])}\", \"\" {{");
                    w.WriteLine("\t\tVersion: 102");
                    w.WriteLine("\t\tShadingModel: \"lambert\"");
                    w.WriteLine("\t\tMultiLayer: 0");
                    w.WriteLine("\t\tProperties70:  {");
                    P("DiffuseColor", "Color", "", "A", "1,1,1", 3);
                    w.WriteLine("\t\t}");
                    w.WriteLine("\t}");
                }

                var meshModelIds = new long[Meshes.Count];
                foreach (var (m, mi) in Indexed(Meshes))
                {
                    long geo = Id();
                    meshModelIds[mi] = Id();
                    w.WriteLine($"\tGeometry: {geo}, \"Geometry::{Esc(m.Name)}\", \"Mesh\" {{");
                    FloatArray("Vertices", m.Positions, 2);
                    var poly = new int[m.Triangles.Length];
                    for (int t = 0; t < poly.Length; t++) poly[t] = t % 3 == 2 ? -m.Triangles[t] - 1 : m.Triangles[t];
                    IntArray("PolygonVertexIndex", poly, 2);
                    w.WriteLine("\t\tGeometryVersion: 124");
                    w.WriteLine("\t\tLayerElementNormal: 0 {");
                    w.WriteLine("\t\t\tVersion: 101");
                    w.WriteLine("\t\t\tName: \"\"");
                    w.WriteLine("\t\t\tMappingInformationType: \"ByVertice\"");
                    w.WriteLine("\t\t\tReferenceInformationType: \"Direct\"");
                    FloatArray("Normals", m.Normals, 3);
                    w.WriteLine("\t\t}");
                    w.WriteLine("\t\tLayerElementUV: 0 {");
                    w.WriteLine("\t\t\tVersion: 101");
                    w.WriteLine("\t\t\tName: \"UVMap\"");
                    w.WriteLine("\t\t\tMappingInformationType: \"ByVertice\"");
                    w.WriteLine("\t\t\tReferenceInformationType: \"Direct\"");
                    FloatArray("UV", m.Uvs, 3);
                    w.WriteLine("\t\t}");
                    w.WriteLine("\t\tLayerElementMaterial: 0 {");
                    w.WriteLine("\t\t\tVersion: 101");
                    w.WriteLine("\t\t\tName: \"\"");
                    w.WriteLine("\t\t\tMappingInformationType: \"AllSame\"");
                    w.WriteLine("\t\t\tReferenceInformationType: \"IndexToDirect\"");
                    IntArray("Materials", new[] { 0 }, 3);
                    w.WriteLine("\t\t}");
                    w.WriteLine("\t\tLayer: 0 {");
                    w.WriteLine("\t\t\tVersion: 100");
                    foreach (var el in new[] { "LayerElementNormal", "LayerElementMaterial", "LayerElementUV" })
                    {
                        w.WriteLine("\t\t\tLayerElement:  {");
                        w.WriteLine($"\t\t\t\tType: \"{el}\"");
                        w.WriteLine("\t\t\t\tTypedIndex: 0");
                        w.WriteLine("\t\t\t}");
                    }
                    w.WriteLine("\t\t}");
                    w.WriteLine("\t}");

                    w.WriteLine($"\tModel: {meshModelIds[mi]}, \"Model::{Esc(m.Name)}\", \"Mesh\" {{");
                    w.WriteLine("\t\tVersion: 232");
                    w.WriteLine("\t\tProperties70:  {");
                    P("InheritType", "enum", "", "", "1", 3);
                    w.WriteLine("\t\t}");
                    w.WriteLine("\t\tShading: T");
                    w.WriteLine("\t\tCulling: \"CullingOff\"");
                    w.WriteLine("\t}");
                    conn.Append($"\tC: \"OO\",{meshModelIds[mi]},0\n");
                    conn.Append($"\tC: \"OO\",{geo},{meshModelIds[mi]}\n");
                    conn.Append($"\tC: \"OO\",{materialIds[m.Material]},{meshModelIds[mi]}\n");

                    if (m.Clusters.Count == 0) continue;
                    long skin = Id();
                    w.WriteLine($"\tDeformer: {skin}, \"Deformer::Skin_{Esc(m.Name)}\", \"Skin\" {{");
                    w.WriteLine("\t\tVersion: 101");
                    w.WriteLine("\t\tLink_DeformAcuracy: 50");
                    w.WriteLine("\t}");
                    conn.Append($"\tC: \"OO\",{skin},{geo}\n");
                    foreach (var c in m.Clusters)
                    {
                        long cl = Id();
                        var bp = Nodes[c.Node].BindPosition;
                        w.WriteLine($"\tDeformer: {cl}, \"SubDeformer::{Esc(Nodes[c.Node].Name)}\", \"Cluster\" {{");
                        w.WriteLine("\t\tVersion: 100");
                        w.WriteLine("\t\tUserData: \"\", \"\"");
                        IntArray("Indexes", c.Indexes.ToArray(), 2);
                        FloatArray("Weights", c.Weights.ToArray(), 2);
                        // Stored in bone space (inverse link * mesh), link in global space; mesh sits at identity.
                        FloatArray("Transform", Translation(-bp[0], -bp[1], -bp[2]), 2);
                        FloatArray("TransformLink", Translation(bp[0], bp[1], bp[2]), 2);
                        w.WriteLine("\t}");
                        conn.Append($"\tC: \"OO\",{cl},{skin}\n");
                        conn.Append($"\tC: \"OO\",{nodeIds[c.Node]},{cl}\n");
                    }
                }

                long pose = Id();
                w.WriteLine($"\tPose: {pose}, \"Pose::BIND_POSES\", \"BindPose\" {{");
                w.WriteLine("\t\tType: \"BindPose\"");
                w.WriteLine("\t\tVersion: 100");
                w.WriteLine($"\t\tNbPoseNodes: {Nodes.Count + Meshes.Count}");
                for (int i = 0; i < Meshes.Count; i++) PoseNode(meshModelIds[i], Translation(0f, 0f, 0f));
                for (int i = 0; i < Nodes.Count; i++)
                {
                    var bp = Nodes[i].BindPosition;
                    PoseNode(nodeIds[i], Translation(bp[0], bp[1], bp[2]));
                }
                w.WriteLine("\t}");

                long stack = Id(), layer = Id();
                w.WriteLine($"\tAnimationStack: {stack}, \"AnimStack::{Esc(TakeName)}\", \"\" {{");
                w.WriteLine("\t\tProperties70:  {");
                P("LocalStop", "KTime", "Time", "", stop.ToString(Inv), 3);
                P("ReferenceStop", "KTime", "Time", "", stop.ToString(Inv), 3);
                w.WriteLine("\t\t}");
                w.WriteLine("\t}");
                w.WriteLine($"\tAnimationLayer: {layer}, \"AnimLayer::BaseLayer\", \"\" {{");
                w.WriteLine("\t}");
                conn.Append($"\tC: \"OO\",{layer},{stack}\n");

                string[] axes = { "d|X", "d|Y", "d|Z" };
                for (int i = 0; i < Nodes.Count; i++)
                {
                    var n = Nodes[i];
                    var channels = new[] { (n.T, "T", "Lcl Translation", n.Translation), (n.R, "R", "Lcl Rotation", n.RotationDeg), (n.S, "S", "Lcl Scaling", n.Scale) };
                    foreach (var (curvesOf, tag, prop, defaults) in channels)
                    {
                        if (curvesOf == null) continue;
                        long cn = Id();
                        w.WriteLine($"\tAnimationCurveNode: {cn}, \"AnimCurveNode::{tag}\", \"\" {{");
                        w.WriteLine("\t\tProperties70:  {");
                        for (int a = 0; a < 3; a++) P(axes[a], "Number", "", "A", F(defaults[a]), 3);
                        w.WriteLine("\t\t}");
                        w.WriteLine("\t}");
                        conn.Append($"\tC: \"OO\",{cn},{layer}\n");
                        conn.Append($"\tC: \"OP\",{cn},{nodeIds[i]}, \"{prop}\"\n");
                        for (int a = 0; a < 3; a++)
                        {
                            var c = curvesOf[a];
                            long cv = Id();
                            var times = new long[c.Frames.Length];
                            for (int k = 0; k < times.Length; k++) times[k] = c.Frames[k] * TicksPerFrame;
                            w.WriteLine($"\tAnimationCurve: {cv}, \"AnimCurve::\", \"\" {{");
                            w.WriteLine($"\t\tDefault: {F(defaults[a])}");
                            w.WriteLine("\t\tKeyVer: 4009");
                            LongArray("KeyTime", times, 2);
                            FloatArray("KeyValueFloat", c.Values, 2);
                            IntArray("KeyAttrFlags", new[] { 24836 }, 2); // linear interpolation
                            IntArray("KeyAttrDataFloat", new[] { 0, 0, 255790911, 0 }, 2);
                            IntArray("KeyAttrRefCount", new[] { times.Length }, 2);
                            w.WriteLine("\t}");
                            conn.Append($"\tC: \"OP\",{cv},{cn}, \"{axes[a]}\"\n");
                        }
                    }
                }
                w.WriteLine("}");

                w.WriteLine("Connections:  {");
                w.Write(conn.ToString());
                w.WriteLine("}");
                w.WriteLine("Takes:  {");
                w.WriteLine($"\tCurrent: \"{Esc(TakeName)}\"");
                w.WriteLine($"\tTake: \"{Esc(TakeName)}\" {{");
                w.WriteLine($"\t\tFileName: \"{Esc(TakeName.Replace(' ', '_'))}.tak\"");
                w.WriteLine($"\t\tLocalTime: 0,{stop}");
                w.WriteLine($"\t\tReferenceTime: 0,{stop}");
                w.WriteLine("\t}");
                w.WriteLine("}");
            }
            w = null;
        }

        static IEnumerable<(T, int)> Indexed<T>(List<T> list)
        {
            for (int i = 0; i < list.Count; i++) yield return (list[i], i);
        }

        static string Esc(string s) => (s ?? "").Replace("\"", "'");
        static string F(float v) => float.IsFinite(v) ? v.ToString("G7", Inv) : "0";
        static string V(float[] v) => $"{F(v[0])},{F(v[1])},{F(v[2])}";

        static float[] Translation(float x, float y, float z) => new[] { 1f, 0f, 0f, 0f, 0f, 1f, 0f, 0f, 0f, 0f, 1f, 0f, x, y, z, 1f };

        void P(string name, string type, string label, string flags, string value, int indent = 2)
        {
            w.Write(new string('\t', indent));
            w.WriteLine($"P: \"{name}\", \"{type}\", \"{label}\", \"{flags}\",{value}");
        }

        void Def(string type, int count)
        {
            if (count <= 0) return;
            w.WriteLine($"\tObjectType: \"{type}\" {{");
            w.WriteLine($"\t\tCount: {count}");
            w.WriteLine("\t}");
        }

        void PoseNode(long node, float[] matrix)
        {
            w.WriteLine("\t\tPoseNode:  {");
            w.WriteLine($"\t\t\tNode: {node}");
            FloatArray("Matrix", matrix, 3);
            w.WriteLine("\t\t}");
        }

        void FloatArray(string name, float[] values, int indent) => Array(name, values.Length, indent, i => F(values[i]));
        void IntArray(string name, int[] values, int indent) => Array(name, values.Length, indent, i => values[i].ToString(Inv));
        void LongArray(string name, long[] values, int indent) => Array(name, values.Length, indent, i => values[i].ToString(Inv));

        void Array(string name, int count, int indent, System.Func<int, string> item)
        {
            string tabs = new string('\t', indent);
            w.WriteLine($"{tabs}{name}: *{count} {{");
            w.Write(tabs);
            w.Write("\ta: ");
            for (int i = 0; i < count; i++)
            {
                if (i > 0)
                {
                    w.Write(',');
                    if (i % 64 == 0) { w.WriteLine(); w.Write(tabs); w.Write('\t'); }
                }
                w.Write(item(i));
            }
            w.WriteLine();
            w.WriteLine($"{tabs}}}");
        }
    }
}
