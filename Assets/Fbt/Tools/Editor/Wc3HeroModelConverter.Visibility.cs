using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Fbt.Vfx;

namespace Fbt.Tools
{
    // GEOA geoset visibility (e.g. a weapon shown only in attacks). A skinned FBX has no per-mesh alpha, so hidden
    // geosets skin to copies of their bone chains under one node whose scale drops to ~0 while hidden.
    public static partial class Wc3HeroModelConverter
    {
        // Per geoset, one flag per sampled frame (GEOA alpha above MdxInstance's 0.001 cut); null = always shown.
        static bool[][] SampleGeosetVisibility(MdxDefinition def, List<MdxSequence> seqs, int[] seqFrames, int samples, List<string> warnings)
        {
            var result = new bool[def.Geosets.Length][];
            int partial = 0, tinted = 0;
            for (int gi = 0; gi < def.Geosets.Length; gi++)
            {
                var ga = gi < def.GeosetAnimsByGeoset.Length ? def.GeosetAnimsByGeoset[gi] : null;
                if (ga == null) continue;
                if (ga.ColorTrack != null || ga.Color != Vector3.One) tinted++;
                if (ga.AlphaTrack == null && ga.Alpha > 0.001f) { if (ga.Alpha < 0.999f) partial++; continue; }
                var vis = new bool[samples];
                var hiddenIn = new List<string>();
                bool anyHidden = false, anyPartial = false;
                int k = 0;
                for (int si = 0; si < seqs.Count; si++)
                {
                    var seq = seqs[si];
                    float dur = seq.EndFrame - seq.StartFrame;
                    bool hiddenHere = false;
                    for (int f = 0; f <= seqFrames[si]; f++, k++)
                    {
                        float a = EvalFloat(def, ga.AlphaTrack, seq, Math.Min(f * 1000f / Fps, dur), ga.Alpha);
                        vis[k] = a > 0.001f;
                        if (!vis[k]) hiddenHere = true;
                        else if (a < 0.999f) anyPartial = true;
                    }
                    if (hiddenHere) hiddenIn.Add(seq.Name.Trim());
                    anyHidden |= hiddenHere;
                }
                if (anyPartial) partial++;
                if (!anyHidden) continue;
                result[gi] = vis;
                warnings.Add($"geoset {gi + 1} hidden (GEOA alpha) in: {string.Join(", ", hiddenIn)}");
            }
            if (partial > 0) warnings.Add($"shortcut: {partial} geosets fade with partial GEOA alpha, imported fully shown while above 0.001");
            if (tinted > 0) warnings.Add($"shortcut: {tinted} geosets have a GEOA color tint, imported untinted");
            return result;
        }

        // One rig per visibility pattern: a node under the parent of the hidden geosets' common ancestor bone, scale 1
        // while shown and MinScale while hidden, carrying copies of every bone chain those geosets skin to (curves
        // shared). One uniform scale collapses them all, so Unity's per-clip skinned bounds stay true; per-bone
        // scale nodes made each bone's neighbours look 10^4 times farther in its space and blew bounds to ~5 km.
        // Returns, per pattern, original node index → copy; geosetSig[gi] is the geoset's pattern or -1.
        static Dictionary<int, int>[] BuildVisibilityRigs(MdxDefinition def, Wc3FbxWriter writer, Dictionary<int, int> fbxIndex,
            bool[][] visible, HashSet<string> usedNames, int[] seqFrames, int[] seqStart, ref int staticNode, out int[] geosetSig)
        {
            var patterns = new List<bool[]>();
            var bonesOf = new List<HashSet<int>>();
            geosetSig = new int[def.Geosets.Length];
            for (int gi = 0; gi < def.Geosets.Length; gi++)
            {
                geosetSig[gi] = -1;
                var vis = visible[gi];
                if (vis == null) continue;
                int sig = patterns.FindIndex(p => p.SequenceEqual(vis));
                if (sig < 0) { sig = patterns.Count; patterns.Add(vis); bonesOf.Add(new HashSet<int>()); }
                geosetSig[gi] = sig;
                var g = def.Geosets[gi];
                for (int v = 0; v < g.Vertices.Length; v++)
                {
                    int gIdx = v < g.VertexGroup.Length ? g.VertexGroup[v] : -1;
                    bool skinned = false;
                    if ((uint)gIdx < (uint)g.Groups.Length)
                        foreach (int b in g.Groups[gIdx])
                            if (fbxIndex.TryGetValue(b, out int node)) { bonesOf[sig].Add(node); skinned = true; }
                    if (skinned) continue;
                    if (staticNode < 0)
                    {
                        staticNode = writer.Nodes.Count;
                        writer.Nodes.Add(new Wc3FbxWriter.Node { Name = Unique("MdxStatic", usedNames) });
                    }
                    bonesOf[sig].Add(staticNode);
                }
            }

            var rigs = new Dictionary<int, int>[patterns.Count];
            for (int sig = 0; sig < patterns.Count; sig++)
            {
                int common = CommonAncestor(writer, bonesOf[sig]);
                int anchor = common >= 0 ? writer.Nodes[common].Parent : -1;
                var rigNode = new Wc3FbxWriter.Node
                {
                    Name = Unique($"MdxVisibility{sig}", usedNames),
                    Parent = anchor,
                    BindPosition = anchor >= 0 ? (float[])writer.Nodes[anchor].BindPosition.Clone() : new float[3],
                };
                var s = patterns[sig].Select(shown => shown ? 1f : MinScale).ToArray();
                rigNode.S = Channel(new[] { s, s, s }, rigNode.Scale, ScaleTol, seqFrames, seqStart);
                int rigIndex = writer.Nodes.Count;
                writer.Nodes.Add(rigNode);

                var map = rigs[sig] = new Dictionary<int, int>();
                int Copy(int n)
                {
                    if (map.TryGetValue(n, out int done)) return done;
                    var src = writer.Nodes[n];
                    int parent = src.Parent == anchor ? rigIndex : Copy(src.Parent); // parents land first
                    writer.Nodes.Add(new Wc3FbxWriter.Node
                    {
                        Name = Unique($"{src.Name} vis{sig}", usedNames),
                        Parent = parent,
                        Translation = (float[])src.Translation.Clone(),
                        RotationDeg = (float[])src.RotationDeg.Clone(),
                        Scale = (float[])src.Scale.Clone(),
                        BindPosition = (float[])src.BindPosition.Clone(),
                        T = src.T, R = src.R, S = src.S,
                    });
                    return map[n] = writer.Nodes.Count - 1;
                }
                foreach (int bone in bonesOf[sig]) Copy(bone);
            }
            return rigs;
        }

        // Deepest node every given node descends from (itself included), or -1 when they share no root.
        static int CommonAncestor(Wc3FbxWriter writer, HashSet<int> nodes)
        {
            List<int> common = null;
            foreach (int n in nodes)
            {
                var path = new List<int>();
                for (int p = n; p >= 0; p = writer.Nodes[p].Parent) path.Insert(0, p);
                if (common == null) { common = path; continue; }
                int k = 0;
                while (k < common.Count && k < path.Count && common[k] == path[k]) k++;
                common.RemoveRange(k, common.Count - k);
            }
            return common != null && common.Count > 0 ? common[common.Count - 1] : -1;
        }

        static float EvalFloat(MdxDefinition def, MdxTrack<float> track, MdxSequence seq, float ms, float fallback)
        {
            if (track == null || track.Keys.Length == 0) return fallback;
            if (IsGlobal(def, track))
            {
                int dur = def.GlobalSequences[track.GlobalSeqId];
                return MdxTrackEvaluator.TryEvalFloatAt(track, dur > 0 ? ms % dur : 0f, 0, dur, out var g, true) ? g : fallback;
            }
            return MdxTrackEvaluator.TryEvalFloatAt(track, seq.StartFrame + ms, seq.StartFrame, seq.EndFrame, out var v) ? v : fallback;
        }
    }
}
