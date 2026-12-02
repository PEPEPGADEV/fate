using System;
using System.Collections.Generic;
using System.Numerics;
using System.Text;

namespace Fbt.Vfx
{
    internal static class MdxParser
    {
        public static MdxDefinition Parse(string path, byte[] data)
        {
            if (data == null || data.Length < 4)
                throw new FormatException("MDX data is null or too short.");

            var r = new Reader(data);
            if (r.ReadTag() != "MDLX")
                throw new FormatException("Invalid MDX magic header (expected MDLX).");

            int version = 800, blendTime = 150;
            string modelName = string.Empty;
            Vector3 minExtent = Vector3.Zero, maxExtent = Vector3.Zero;
            float boundsRadius = 0f;

            var sequences = new List<MdxSequence>();
            var globalSequences = new List<int>();
            var textures = new List<MdxTexture>();
            var materials = new List<MdxMaterial>();
            var textureAnims = new List<MdxTextureAnim>();
            var geosets = new List<MdxGeoset>();
            var geosetAnims = new List<MdxGeosetAnim>();
            var nodes = new List<MdxNode>();
            var particleEmitters2 = new List<MdxParticleEmitter2>();
            var ribbonEmitters = new List<MdxRibbonEmitter>();
            var unsupported = new List<string>();
            Vector3[] pivotPoints = Array.Empty<Vector3>();

            while (r.Position + 8 <= r.Length)
            {
                string tag = r.ReadTag();
                int size = r.ReadInt32();
                if (size < 0 || r.Position + size > r.Length)
                    throw new FormatException($"Chunk '{tag}' size {size} exceeds MDX buffer bounds.");
                int chunkEnd = r.Position + size;

                switch (tag)
                {
                    case "VERS":
                        if (size >= 4) version = r.ReadInt32();
                        break;
                    case "MODL":
                        modelName = r.ReadFixedString(80);
                        r.Position += 260;
                        r.ReadExtent(out boundsRadius, out minExtent, out maxExtent);
                        blendTime = r.ReadInt32();
                        break;
                    case "SEQS": ParseSequences(ref r, chunkEnd, sequences); break;
                    case "GLBS":
                        while (r.Position + 4 <= chunkEnd) globalSequences.Add(r.ReadInt32());
                        break;
                    case "TEXS": ParseTextures(ref r, chunkEnd, textures); break;
                    case "MTLS": ParseMaterials(ref r, chunkEnd, version, materials); break;
                    case "TXAN": ParseTextureAnims(ref r, chunkEnd, textureAnims); break;
                    case "GEOS": ParseGeosets(ref r, chunkEnd, version, geosets); break;
                    case "GEOA": ParseGeosetAnims(ref r, chunkEnd, geosetAnims); break;
                    case "BONE":
                        while (r.Position < chunkEnd)
                        {
                            var bone = ParseNode(ref r, nodes);
                            bone.GeosetId = r.ReadInt32();
                            bone.GeosetAnimId = r.ReadInt32();
                        }
                        break;
                    case "HELP":
                        while (r.Position < chunkEnd) ParseNode(ref r, nodes);
                        break;
                    case "ATCH": ParseAttachments(ref r, chunkEnd, nodes); break;
                    case "PIVT":
                        pivotPoints = new Vector3[size / 12];
                        for (int i = 0; i < pivotPoints.Length; i++) pivotPoints[i] = r.ReadVector3();
                        break;
                    case "PRE2": ParseParticleEmitters2(ref r, chunkEnd, nodes, particleEmitters2); break;
                    case "RIBB": ParseRibbonEmitters(ref r, chunkEnd, nodes, ribbonEmitters); break;
                    case "PREM":
                    case "CORN":
                        // shortcut: PREM (classic model-spawning emitters) and CORN (Reforged PopcornFX) are recorded in UnsupportedChunks and not simulated; upgrade if an imported classic effect uses PREM.
                        if (size > 0 && !unsupported.Contains(tag)) unsupported.Add(tag);
                        ParseSizedNodeStubs(ref r, chunkEnd, nodes);
                        break;
                    case "LITE":
                        // shortcut: MDX dynamic lights (LITE) are skipped; classic VFX meshes use Unshaded or GeosetAnim vertex colors.
                        ParseSizedNodeStubs(ref r, chunkEnd, nodes);
                        break;
                    case "EVTS": ParseEventNodeStubs(ref r, chunkEnd, nodes); break;
                    case "CAMS":
                    case "CLID":
                    case "BPOS":
                    case "FAFX":
                        break;
                    default:
                        if (size > 0 && !unsupported.Contains(tag)) unsupported.Add(tag);
                        break;
                }
                r.Position = chunkEnd;
            }

            int maxNodeId = -1;
            for (int i = 0; i < nodes.Count; i++)
                if (nodes[i].ObjectId > maxNodeId) maxNodeId = nodes[i].ObjectId;

            var nodesById = maxNodeId >= 0 ? new MdxNode[maxNodeId + 1] : Array.Empty<MdxNode>();
            bool hasBillboarded = false;
            const MdxNodeFlags BillboardMask = MdxNodeFlags.Billboarded | MdxNodeFlags.BillboardedLockX
                | MdxNodeFlags.BillboardedLockY | MdxNodeFlags.BillboardedLockZ;

            for (int i = 0; i < nodes.Count; i++)
            {
                var n = nodes[i];
                if ((uint)n.ObjectId < (uint)pivotPoints.Length) n.PivotPoint = pivotPoints[n.ObjectId];
                if (n.ObjectId >= 0) nodesById[n.ObjectId] = n;
                if ((n.Flags & BillboardMask) != 0) hasBillboarded = true;
            }

            var evalOrder = BuildTopologicalOrder(nodesById);
            var geosetAnimsByGeoset = BuildGeosetAnimMap(geosets.Count, geosetAnims, nodes);
            ClassifySequences(sequences, out int birthSeq, out int standSeq, out int deathSeq);

            return new MdxDefinition(
                path, version, modelName, minExtent, maxExtent, boundsRadius, blendTime,
                sequences.ToArray(), globalSequences.ToArray(), textures.ToArray(), unsupported.ToArray(),
                materials.ToArray(), textureAnims.ToArray(), geosets.ToArray(), geosetAnimsByGeoset,
                nodesById, evalOrder, hasBillboarded, particleEmitters2.ToArray(), ribbonEmitters.ToArray(),
                birthSeq, standSeq, deathSeq);
        }

        static readonly string[] SecondarySeqModifiers = { "alternate", "upgrade", "channel", "hit", "work" };

        static void ClassifySequences(List<MdxSequence> sequences, out int birth, out int stand, out int death)
        {
            birth = stand = death = -1;
            int birthRank = 0, standRank = 0, deathRank = 0;
            for (int i = 0; i < sequences.Count; i++)
            {
                string trimmed = (sequences[i].Name ?? string.Empty).Trim();
                int rBirth = RankSequenceMatch(trimmed, "birth");
                if (rBirth > birthRank) { birthRank = rBirth; birth = i; }
                int rStand = RankSequenceMatch(trimmed, "stand");
                if (rStand > standRank) { standRank = rStand; stand = i; }
                int rDeath = RankSequenceMatch(trimmed, "death");
                if (rDeath > deathRank) { deathRank = rDeath; death = i; }
            }
        }

        static int RankSequenceMatch(string trimmed, string kw)
        {
            if (!trimmed.StartsWith(kw, StringComparison.OrdinalIgnoreCase)) return 0;
            if (trimmed.Length == kw.Length) return 4;
            if (char.IsLetter(trimmed[kw.Length])) return 0;

            for (int m = 0; m < SecondarySeqModifiers.Length; m++)
                if (ContainsWord(trimmed, kw.Length, SecondarySeqModifiers[m])) return 1;

            bool hasDigit = false, hasLetter = false;
            for (int i = kw.Length; i < trimmed.Length; i++)
            {
                char c = trimmed[i];
                if (char.IsLetter(c)) hasLetter = true;
                else if (char.IsDigit(c)) hasDigit = true;
            }
            return !hasLetter && hasDigit ? 3 : 2;
        }

        static bool ContainsWord(string s, int startIndex, string word)
        {
            int idx = s.IndexOf(word, startIndex, StringComparison.OrdinalIgnoreCase);
            while (idx >= 0)
            {
                bool leftOk = idx == 0 || !char.IsLetter(s[idx - 1]);
                int end = idx + word.Length;
                bool rightOk = end >= s.Length || !char.IsLetter(s[end]);
                if (leftOk && rightOk) return true;
                idx = s.IndexOf(word, idx + 1, StringComparison.OrdinalIgnoreCase);
            }
            return false;
        }

        static MdxGeosetAnim[] BuildGeosetAnimMap(int geosetCount, List<MdxGeosetAnim> anims, List<MdxNode> nodes)
        {
            if (geosetCount == 0) return Array.Empty<MdxGeosetAnim>();
            var map = new MdxGeosetAnim[geosetCount];
            for (int i = 0; i < anims.Count; i++)
                if ((uint)anims[i].GeosetId < (uint)geosetCount) map[anims[i].GeosetId] = anims[i];
            for (int i = 0; i < nodes.Count; i++)
            {
                var n = nodes[i];
                if ((uint)n.GeosetId < (uint)geosetCount && map[n.GeosetId] == null && (uint)n.GeosetAnimId < (uint)anims.Count)
                    map[n.GeosetId] = anims[n.GeosetAnimId];
            }
            return map;
        }

        static int[] BuildTopologicalOrder(MdxNode[] nodesById)
        {
            if (nodesById.Length == 0) return Array.Empty<int>();
            var state = new byte[nodesById.Length];
            var order = new List<int>(nodesById.Length);

            void Visit(int id)
            {
                if ((uint)id >= (uint)nodesById.Length) return;
                var node = nodesById[id];
                if (node == null || state[id] != 0) return;
                state[id] = 1;
                if ((uint)node.ParentId < (uint)nodesById.Length && node.ParentId != id) Visit(node.ParentId);
                state[id] = 2;
                order.Add(id);
            }

            for (int i = 0; i < nodesById.Length; i++)
                if (nodesById[i] != null && state[i] == 0) Visit(i);
            return order.ToArray();
        }

        static void ParseSequences(ref Reader r, int chunkEnd, List<MdxSequence> list)
        {
            while (r.Position + 132 <= chunkEnd)
            {
                var seq = new MdxSequence
                {
                    Name = r.ReadFixedString(80),
                    StartFrame = r.ReadInt32(),
                    EndFrame = r.ReadInt32(),
                    MoveSpeed = r.ReadSingle(),
                    NonLooping = r.ReadInt32() > 0,
                    Rarity = (int)r.ReadSingle(),
                };
                r.ReadInt32(); // SyncPoint
                r.ReadExtent(out seq.BoundsRadius, out seq.MinimumExtent, out seq.MaximumExtent);
                list.Add(seq);
            }
        }

        static void ParseTextures(ref Reader r, int chunkEnd, List<MdxTexture> list)
        {
            while (r.Position + 268 <= chunkEnd)
            {
                int repl = r.ReadInt32();
                string img = r.ReadFixedString(260);
                list.Add(new MdxTexture { ReplaceableId = repl, Image = img, NormalizedStem = MdxPath.StripExtension(img), Flags = (MdxTextureFlags)r.ReadUInt32() });
            }
        }

        static void ParseMaterials(ref Reader r, int chunkEnd, int version, List<MdxMaterial> list)
        {
            while (r.Position < chunkEnd)
            {
                int matStart = r.Position, matSize = r.ReadInt32(), matEnd = matStart + matSize;
                if (matSize <= 0 || matEnd > chunkEnd) throw new FormatException("Invalid MDX material size.");

                var mat = new MdxMaterial { PriorityPlane = r.ReadInt32(), RenderMode = r.ReadInt32() };
                if (version >= 900 && version < 1100) r.ReadFixedString(80);
                r.ExpectTag("LAYS");
                int layerCount = r.ReadInt32();
                var layers = new MdxLayer[layerCount];
                for (int i = 0; i < layerCount; i++)
                {
                    int layerStart = r.Position, layerSize = r.ReadInt32(), layerEnd = layerStart + layerSize;
                    if (layerSize < 28 || layerEnd > matEnd) throw new FormatException("Invalid MDX layer size.");

                    var layer = new MdxLayer
                    {
                        FilterMode = (MdxFilterMode)r.ReadInt32(),
                        Shading = (MdxShadingFlags)r.ReadUInt32(),
                        TextureId = r.ReadInt32(),
                        TVertexAnimId = r.ReadInt32(),
                        CoordId = r.ReadInt32(),
                        Alpha = r.ReadSingle(),
                    };

                    if (version >= 900)
                    {
                        r.ReadSingle();
                        if (version >= 1000) r.Position += 20;
                        if (version >= 1100)
                        {
                            r.ReadInt32();
                            int texCount = r.ReadInt32();
                            for (int t = 0; t < texCount; t++)
                            {
                                int tid = r.ReadInt32();
                                r.ReadInt32();
                                if (t == 0) layer.TextureId = tid;
                                if (r.Position + 4 <= layerEnd && r.PeekTag() == "KMTF")
                                {
                                    r.ReadTag();
                                    var tr = r.ReadIntTrack();
                                    if (t == 0) layer.TextureIdTrack = tr;
                                }
                            }
                        }
                    }

                    while (r.Position + 4 <= layerEnd)
                    {
                        string sub = r.ReadTag();
                        if (sub == "KMTA") layer.AlphaTrack = r.ReadFloatTrack();
                        else if (sub == "KMTF") layer.TextureIdTrack = r.ReadIntTrack();
                        else if (sub == "KMTE" || sub == "KFCA" || sub == "KFTC") r.ReadFloatTrack();
                        else if (sub == "KFC3") r.ReadVector3Track();
                        else break;
                    }
                    r.Position = layerEnd;
                    layers[i] = layer;
                }
                r.Position = matEnd;
                mat.Layers = layers;
                list.Add(mat);
            }
        }

        static void ParseTextureAnims(ref Reader r, int chunkEnd, List<MdxTextureAnim> list)
        {
            while (r.Position < chunkEnd)
            {
                int start = r.Position, size = r.ReadInt32(), end = start + size;
                if (size <= 0 || end > chunkEnd) throw new FormatException("Invalid TXAN entry size.");
                var anim = new MdxTextureAnim();
                while (r.Position + 4 <= end)
                {
                    string sub = r.ReadTag();
                    if (sub == "KTAT") anim.Translation = r.ReadVector3Track();
                    else if (sub == "KTAR") anim.Rotation = r.ReadQuaternionTrack();
                    else if (sub == "KTAS") anim.Scaling = r.ReadVector3Track();
                    else break;
                }
                r.Position = end;
                list.Add(anim);
            }
        }

        static void ParseGeosets(ref Reader r, int chunkEnd, int version, List<MdxGeoset> list)
        {
            var uniqueBones = new List<int>(8);
            while (r.Position < chunkEnd)
            {
                int geoStart = r.Position, geoSize = r.ReadInt32(), geoEnd = geoStart + geoSize;
                if (geoSize <= 0 || geoEnd > chunkEnd) throw new FormatException("Invalid GEOS entry size.");

                var g = new MdxGeoset();
                r.ExpectTag("VRTX");
                g.Vertices = new Vector3[r.ReadInt32()];
                for (int i = 0; i < g.Vertices.Length; i++) g.Vertices[i] = r.ReadVector3();
                if (g.Vertices.Length > 0)
                {
                    Vector3 vMin = g.Vertices[0], vMax = g.Vertices[0];
                    for (int i = 1; i < g.Vertices.Length; i++) { vMin = Vector3.Min(vMin, g.Vertices[i]); vMax = Vector3.Max(vMax, g.Vertices[i]); }
                    g.VertexMin = vMin; g.VertexMax = vMax; g.HasVertexBounds = true;
                }

                r.ExpectTag("NRMS");
                g.Normals = new Vector3[r.ReadInt32()];
                for (int i = 0; i < g.Normals.Length; i++) g.Normals[i] = r.ReadVector3();

                r.ExpectTag("PTYP"); int pCount = r.ReadInt32(); r.Position += pCount * 4;
                r.ExpectTag("PCNT"); int fCount = r.ReadInt32(); r.Position += fCount * 4;

                r.ExpectTag("PVTX");
                g.Faces = new ushort[r.ReadInt32()];
                for (int i = 0; i < g.Faces.Length; i++) g.Faces[i] = r.ReadUInt16();

                r.ExpectTag("GNDX");
                g.VertexGroup = new byte[r.ReadInt32()];
                for (int i = 0; i < g.VertexGroup.Length; i++) g.VertexGroup[i] = r.ReadByte();

                r.ExpectTag("MTGC");
                int groupsCount = r.ReadInt32();
                g.Groups = new int[groupsCount][];
                for (int i = 0; i < groupsCount; i++) g.Groups[i] = new int[r.ReadInt32()];

                uniqueBones.Clear();
                r.ExpectTag("MATS");
                int totalMats = r.ReadInt32(), gIdx = 0, mIdx = 0;
                for (int i = 0; i < totalMats; i++)
                {
                    int nodeId = r.ReadInt32();
                    while (gIdx < groupsCount && mIdx >= g.Groups[gIdx].Length) { mIdx = 0; gIdx++; }
                    if (gIdx < groupsCount)
                    {
                        g.Groups[gIdx][mIdx++] = nodeId;
                        if (!uniqueBones.Contains(nodeId)) uniqueBones.Add(nodeId);
                    }
                }
                if (uniqueBones.Count > 0)
                {
                    bool hasUnskinned = g.VertexGroup.Length < g.Vertices.Length;
                    for (int v = 0; !hasUnskinned && v < g.Vertices.Length; v++)
                    {
                        int vg = g.VertexGroup[v];
                        if ((uint)vg >= (uint)groupsCount || g.Groups[vg].Length == 0) hasUnskinned = true;
                    }
                    if (hasUnskinned && !uniqueBones.Contains(-1)) uniqueBones.Add(-1);
                    g.UniqueBones = uniqueBones.ToArray();
                }

                g.MaterialId = r.ReadInt32();
                r.Position += 8; // SelectionGroup + SelectionFlags
                if (version >= 900) { r.ReadInt32(); r.ReadFixedString(80); }
                r.ReadExtent(out g.BoundsRadius, out g.MinimumExtent, out g.MaximumExtent);
                if (g.HasVertexBounds && g.MinimumExtent == Vector3.Zero && g.MaximumExtent == Vector3.Zero)
                    (g.MinimumExtent, g.MaximumExtent) = (g.VertexMin, g.VertexMax);
                int seqAnimCount = r.ReadInt32();
                r.Position += seqAnimCount * 28;

                string nextTag = r.ReadTag();
                while (version >= 900 && nextTag != "UVAS")
                {
                    if (nextTag == "TANG") { int tLen = r.ReadInt32(); r.Position += tLen * 16; }
                    else if (nextTag == "SKIN") { int sLen = r.ReadInt32(); r.Position += sLen; }
                    else throw new FormatException($"Unexpected geoset tag '{nextTag}'.");
                    nextTag = r.ReadTag();
                }
                if (nextTag != "UVAS") throw new FormatException($"Expected UVAS in geoset, got '{nextTag}'.");

                g.UvSets = new Vector2[r.ReadInt32()][];
                for (int u = 0; u < g.UvSets.Length; u++)
                {
                    r.ExpectTag("UVBS");
                    var uvs = new Vector2[r.ReadInt32()];
                    for (int j = 0; j < uvs.Length; j++) uvs[j] = r.ReadVector2();
                    g.UvSets[u] = uvs;
                }
                r.Position = geoEnd;
                list.Add(g);
            }
        }

        static void ParseGeosetAnims(ref Reader r, int chunkEnd, List<MdxGeosetAnim> list)
        {
            while (r.Position < chunkEnd)
            {
                int start = r.Position, size = r.ReadInt32(), end = start + size;
                if (size <= 0 || end > chunkEnd) throw new FormatException("Invalid GEOA entry size.");
                var ga = new MdxGeosetAnim { Alpha = r.ReadSingle(), Flags = r.ReadInt32(), Color = r.ReadVector3(), GeosetId = r.ReadInt32() };
                while (r.Position + 4 <= end)
                {
                    string sub = r.ReadTag();
                    if (sub == "KGAO") ga.AlphaTrack = r.ReadFloatTrack();
                    else if (sub == "KGAC") ga.ColorTrack = r.ReadBgrColorTrack();
                    else break;
                }
                r.Position = end;
                list.Add(ga);
            }
        }

        static MdxNode ParseNode(ref Reader r, List<MdxNode> nodes)
        {
            int start = r.Position, size = r.ReadInt32(), end = start + size;
            if (size < 96 || end > r.Length) throw new FormatException("Invalid MDX node size.");
            var node = new MdxNode
            {
                Name = r.ReadFixedString(80),
                ObjectId = r.ReadInt32(),
                ParentId = r.ReadInt32(),
                Flags = (MdxNodeFlags)r.ReadUInt32(),
            };
            while (r.Position + 4 <= end)
            {
                string sub = r.ReadTag();
                if (sub == "KGTR") node.Translation = r.ReadVector3Track();
                else if (sub == "KGRT") node.Rotation = r.ReadQuaternionTrack();
                else if (sub == "KGSC") node.Scaling = r.ReadVector3Track();
                else break;
            }
            r.Position = end;
            nodes.Add(node);
            return node;
        }

        static void ParseAttachments(ref Reader r, int chunkEnd, List<MdxNode> nodes)
        {
            while (r.Position < chunkEnd)
            {
                int start = r.Position, size = r.ReadInt32(), end = start + size;
                if (size <= 0 || end > chunkEnd) break;
                ParseNode(ref r, nodes);
                r.ReadFixedString(260);
                r.ReadInt32();
                if (r.Position + 4 <= end && r.PeekTag() == "KATV") { r.ReadTag(); r.ReadFloatTrack(); }
                r.Position = end;
            }
        }

        static void ParseSizedNodeStubs(ref Reader r, int chunkEnd, List<MdxNode> nodes)
        {
            while (r.Position + 4 <= chunkEnd)
            {
                int start = r.Position, size = r.ReadInt32(), end = start + size;
                if (size < 100 || end > chunkEnd) break;
                ParseNode(ref r, nodes);
                r.Position = end;
            }
        }

        static void ParseEventNodeStubs(ref Reader r, int chunkEnd, List<MdxNode> nodes)
        {
            while (r.Position + 96 <= chunkEnd)
            {
                ParseNode(ref r, nodes);
                if (r.Position + 4 <= chunkEnd && r.PeekTag() == "KEVT")
                {
                    r.ReadTag();
                    int count = r.ReadInt32();
                    r.ReadInt32();
                    r.Position += count * 4;
                }
            }
        }

        static void ParseParticleEmitters2(ref Reader r, int chunkEnd, List<MdxNode> nodes, List<MdxParticleEmitter2> list)
        {
            while (r.Position < chunkEnd)
            {
                int start = r.Position, size = r.ReadInt32(), end = start + size;
                if (size <= 0 || end > chunkEnd) throw new FormatException("Invalid PRE2 entry size.");

                var node = ParseNode(ref r, nodes);
                var e = new MdxParticleEmitter2
                {
                    Node = node,
                    Speed = r.ReadSingle(), Variation = r.ReadSingle(), Latitude = r.ReadSingle(), Gravity = r.ReadSingle(),
                    LifeSpan = r.ReadSingle(), EmissionRate = r.ReadSingle(), Length = r.ReadSingle(), Width = r.ReadSingle(),
                    FilterMode = r.ReadInt32(), Rows = r.ReadInt32(), Columns = r.ReadInt32(),
                };
                int headOrTail = r.ReadInt32();
                e.EmitsHead = headOrTail == 0 || headOrTail == 2 || (node.Flags & MdxNodeFlags.Head) != 0;
                e.EmitsTail = headOrTail == 1 || headOrTail == 2 || (node.Flags & MdxNodeFlags.Tail) != 0;
                e.TailLength = r.ReadSingle();
                e.Time = r.ReadSingle();
                e.SegColor0 = r.ReadVector3(); e.SegColor1 = r.ReadVector3(); e.SegColor2 = r.ReadVector3();
                e.Alpha0 = r.ReadByte(); e.Alpha1 = r.ReadByte(); e.Alpha2 = r.ReadByte();
                e.Scale0 = r.ReadSingle(); e.Scale1 = r.ReadSingle(); e.Scale2 = r.ReadSingle();
                e.LifeSpanUvAnim = r.ReadUvAnim(); e.DecayUvAnim = r.ReadUvAnim();
                e.TailUvAnim = r.ReadUvAnim(); e.TailDecayUvAnim = r.ReadUvAnim();
                e.TextureId = r.ReadInt32();
                e.Squirt = r.ReadInt32() > 0;
                e.PriorityPlane = r.ReadInt32();
                e.ReplaceableId = r.ReadInt32();

                while (r.Position + 4 <= end)
                {
                    switch (r.ReadTag())
                    {
                        case "KP2V": e.VisibilityTrack = r.ReadFloatTrack(); e.VisibilityTrack.LineType = MdxLineType.DontInterp; break;
                        case "KP2E": e.EmissionRateTrack = r.ReadFloatTrack(); break;
                        case "KP2W": e.WidthTrack = r.ReadFloatTrack(); break;
                        case "KP2N": e.LengthTrack = r.ReadFloatTrack(); break;
                        case "KP2S": e.SpeedTrack = r.ReadFloatTrack(); break;
                        case "KP2L": e.LatitudeTrack = r.ReadFloatTrack(); break;
                        case "KP2G": e.GravityTrack = r.ReadFloatTrack(); break;
                        case "KP2R": e.VariationTrack = r.ReadFloatTrack(); break;
                        default: r.Position = end; break;
                    }
                }
                r.Position = end;
                list.Add(e);
            }
        }

        static void ParseRibbonEmitters(ref Reader r, int chunkEnd, List<MdxNode> nodes, List<MdxRibbonEmitter> list)
        {
            while (r.Position < chunkEnd)
            {
                int start = r.Position, size = r.ReadInt32(), end = start + size;
                if (size <= 0 || end > chunkEnd) throw new FormatException("Invalid RIBB entry size.");

                var node = ParseNode(ref r, nodes);
                var e = new MdxRibbonEmitter
                {
                    Node = node,
                    HeightAbove = r.ReadSingle(), HeightBelow = r.ReadSingle(), Alpha = r.ReadSingle(),
                    Color = r.ReadVector3(), LifeSpan = r.ReadSingle(), TextureSlot = r.ReadInt32(),
                    EmissionRate = r.ReadInt32(), Rows = r.ReadInt32(), Columns = r.ReadInt32(),
                    MaterialId = r.ReadInt32(), Gravity = r.ReadSingle(),
                };
                while (r.Position + 4 <= end)
                {
                    switch (r.ReadTag())
                    {
                        case "KRVS": e.VisibilityTrack = r.ReadFloatTrack(); e.VisibilityTrack.LineType = MdxLineType.DontInterp; break;
                        case "KRHA": e.HeightAboveTrack = r.ReadFloatTrack(); break;
                        case "KRHB": e.HeightBelowTrack = r.ReadFloatTrack(); break;
                        case "KRAL": e.AlphaTrack = r.ReadFloatTrack(); break;
                        case "KRCO": e.ColorTrack = r.ReadVector3Track(); break;
                        case "KRTX": e.TextureSlotTrack = r.ReadIntTrack(); break;
                        default: r.Position = end; break;
                    }
                }
                r.Position = end;
                list.Add(e);
            }
        }

        struct Reader
        {
            delegate T ElemReader<out T>(ref Reader r);
            static readonly ElemReader<int> IntElem = (ref Reader r) => r.ReadInt32();
            static readonly ElemReader<float> FloatElem = (ref Reader r) => r.ReadSingle();
            static readonly ElemReader<Vector3> Vec3Elem = (ref Reader r) => r.ReadVector3();
            static readonly ElemReader<Vector3> BgrElem = (ref Reader r) => { float b = r.ReadSingle(), g = r.ReadSingle(), red = r.ReadSingle(); return new Vector3(red, g, b); };
            static readonly ElemReader<Quaternion> QuatElem = (ref Reader r) => r.ReadQuaternion();

            readonly byte[] data;
            public int Position;
            public int Length => data.Length;

            public Reader(byte[] data) { this.data = data; Position = 0; }

            void Ensure(int bytes)
            {
                if (Position < 0 || Position + bytes > data.Length)
                    throw new FormatException("Unexpected EOF while parsing MDX.");
            }

            public byte ReadByte() { Ensure(1); return data[Position++]; }

            public ushort ReadUInt16()
            {
                Ensure(2);
                ushort v = (ushort)(data[Position] | (data[Position + 1] << 8));
                Position += 2;
                return v;
            }

            public int ReadInt32()
            {
                Ensure(4);
                int v = data[Position] | (data[Position + 1] << 8) | (data[Position + 2] << 16) | (data[Position + 3] << 24);
                Position += 4;
                return v;
            }

            public uint ReadUInt32() => (uint)ReadInt32();
            public float ReadSingle() => BitConverter.Int32BitsToSingle(ReadInt32());
            public Vector2 ReadVector2() => new Vector2(ReadSingle(), ReadSingle());
            public Vector3 ReadVector3() => new Vector3(ReadSingle(), ReadSingle(), ReadSingle());
            public Quaternion ReadQuaternion() => new Quaternion(ReadSingle(), ReadSingle(), ReadSingle(), ReadSingle());
            public MdxUvAnim ReadUvAnim() => new MdxUvAnim { Start = ReadInt32(), End = ReadInt32(), Repeat = ReadInt32() };

            public void ReadExtent(out float radius, out Vector3 min, out Vector3 max)
            {
                radius = ReadSingle(); min = ReadVector3(); max = ReadVector3();
            }

            public string PeekTag() { Ensure(4); return Encoding.ASCII.GetString(data, Position, 4); }
            public string ReadTag() { string t = PeekTag(); Position += 4; return t; }

            public void ExpectTag(string expected)
            {
                string actual = ReadTag();
                if (actual != expected) throw new FormatException($"Expected MDX tag '{expected}', got '{actual}'.");
            }

            public string ReadFixedString(int length)
            {
                Ensure(length);
                int end = 0;
                while (end < length && data[Position + end] != 0) end++;
                string s = end > 0 ? Encoding.UTF8.GetString(data, Position, end) : string.Empty;
                Position += length;
                return s;
            }

            public MdxTrack<int> ReadIntTrack() => ReadTrack(IntElem);
            public MdxTrack<float> ReadFloatTrack() => ReadTrack(FloatElem);
            public MdxTrack<Vector3> ReadVector3Track() => ReadTrack(Vec3Elem);
            public MdxTrack<Vector3> ReadBgrColorTrack() => ReadTrack(BgrElem);
            public MdxTrack<Quaternion> ReadQuaternionTrack() => ReadTrack(QuatElem);

            MdxTrack<T> ReadTrack<T>(ElemReader<T> readElem)
            {
                int count = ReadInt32();
                var lineType = (MdxLineType)ReadInt32();
                int globalSeq = ReadInt32();
                var keys = new MdxKey<T>[Math.Max(0, count)];
                bool hasTan = lineType == MdxLineType.Hermite || lineType == MdxLineType.Bezier;
                bool unsorted = false;
                for (int i = 0; i < keys.Length; i++)
                {
                    keys[i].Frame = ReadInt32();
                    keys[i].Value = readElem(ref this);
                    if (hasTan) { keys[i].InTan = readElem(ref this); keys[i].OutTan = readElem(ref this); }
                    if (i > 0 && keys[i].Frame < keys[i - 1].Frame) unsorted = true;
                }
                if (unsorted)
                {
                    // Stable insertion sort preserves original order of duplicate-frame keyframes (e.g. step transitions).
                    for (int i = 1; i < keys.Length; i++)
                    {
                        var key = keys[i];
                        int j = i - 1;
                        while (j >= 0 && keys[j].Frame > key.Frame) { keys[j + 1] = keys[j]; j--; }
                        keys[j + 1] = key;
                    }
                }
                return new MdxTrack<T> { LineType = lineType, GlobalSeqId = globalSeq, Keys = keys };
            }
        }
    }
}
