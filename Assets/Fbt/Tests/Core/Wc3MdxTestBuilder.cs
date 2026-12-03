using System.IO;
using System.Numerics;
using Fbt.Vfx;

namespace Fbt.Core.Tests
{
    internal sealed partial class MdxBuilder
    {
        public void AddTxanRotScale(Quaternion? rot = null, Vector3? scale = null)
        {
            using var sub = new MemoryStream();
            if (rot.HasValue)
            {
                WriteAscii(sub, "KTAR"); WriteInt(sub, 1); WriteInt(sub, 0); WriteInt(sub, -1);
                WriteInt(sub, 0);
                var q = rot.Value;
                WriteFloat(sub, q.X); WriteFloat(sub, q.Y); WriteFloat(sub, q.Z); WriteFloat(sub, q.W);
            }
            if (scale.HasValue)
            {
                WriteAscii(sub, "KTAS"); WriteInt(sub, 1); WriteInt(sub, 0); WriteInt(sub, -1);
                WriteInt(sub, 0); WriteVec3(sub, scale.Value);
            }
            AddSizedChunk("TXAN", sub.ToArray());
        }

        public void AddBoneFull(
            int objectId, int parentId, string name, uint flags,
            (int frame, Vector3 val)[] transKeys = null,
            (int frame, Quaternion val)[] rotKeys = null,
            (int frame, Vector3 val)[] scaleKeys = null,
            int rotGlobalSeqId = -1)
        {
            using var n = new MemoryStream();
            WriteFixedStr(n, name, 80); WriteInt(n, objectId); WriteInt(n, parentId); WriteInt(n, (int)flags);
            if (transKeys != null)
            {
                WriteAscii(n, "KGTR"); WriteInt(n, transKeys.Length); WriteInt(n, 1); WriteInt(n, -1);
                foreach (var k in transKeys) { WriteInt(n, k.frame); WriteVec3(n, k.val); }
            }
            if (rotKeys != null)
            {
                WriteAscii(n, "KGRT"); WriteInt(n, rotKeys.Length); WriteInt(n, 1); WriteInt(n, rotGlobalSeqId);
                foreach (var k in rotKeys) { WriteInt(n, k.frame); WriteFloat(n, k.val.X); WriteFloat(n, k.val.Y); WriteFloat(n, k.val.Z); WriteFloat(n, k.val.W); }
            }
            if (scaleKeys != null)
            {
                WriteAscii(n, "KGSC"); WriteInt(n, scaleKeys.Length); WriteInt(n, 1); WriteInt(n, -1);
                foreach (var k in scaleKeys) { WriteInt(n, k.frame); WriteVec3(n, k.val); }
            }
            byte[] nodeBody = n.ToArray();
            using var b = new MemoryStream();
            WriteInt(b, nodeBody.Length + 4); b.Write(nodeBody, 0, nodeBody.Length);
            WriteInt(b, -1); WriteInt(b, -1);
            AddRawChunk("BONE", b.ToArray());
        }

        public void AddBoneHermiteRot(
            int objectId, int parentId, string name, uint flags,
            params (int frame, Quaternion val, Quaternion inTan, Quaternion outTan)[] rotKeys)
        {
            using var n = new MemoryStream();
            WriteFixedStr(n, name, 80); WriteInt(n, objectId); WriteInt(n, parentId); WriteInt(n, (int)flags);
            WriteAscii(n, "KGRT"); WriteInt(n, rotKeys.Length); WriteInt(n, 2); WriteInt(n, -1);
            foreach (var k in rotKeys)
            {
                WriteInt(n, k.frame);
                WriteFloat(n, k.val.X); WriteFloat(n, k.val.Y); WriteFloat(n, k.val.Z); WriteFloat(n, k.val.W);
                WriteFloat(n, k.inTan.X); WriteFloat(n, k.inTan.Y); WriteFloat(n, k.inTan.Z); WriteFloat(n, k.inTan.W);
                WriteFloat(n, k.outTan.X); WriteFloat(n, k.outTan.Y); WriteFloat(n, k.outTan.Z); WriteFloat(n, k.outTan.W);
            }
            byte[] nodeBody = n.ToArray();
            using var b = new MemoryStream();
            WriteInt(b, nodeBody.Length + 4); b.Write(nodeBody, 0, nodeBody.Length);
            WriteInt(b, -1); WriteInt(b, -1);
            AddRawChunk("BONE", b.ToArray());
        }

        public void AddPre2Full(
            int objectId, int parentId, uint flags, float lifeSpan, bool squirt, int filterMode, int textureId,
            float speed, float time, int rows, int cols, (byte a0, byte a1, byte a2) alphas,
            (float s0, float s1, float s2) scales, (int s, int e, int r) lifeUvAnim,
            (int frame, float val)[] rateKeys, int rateGlobalSeqId = -1, int headOrTail = 0, float tailLength = 1f,
            (int frame, float val)[] visKeys = null, int visLineType = 0, float emissionRate = 0f, float gravity = 0f)
        {
            using var e = new MemoryStream();
            WriteNode(e, objectId, parentId, "pre2", flags, null, 1, null);
            WriteFloat(e, speed); WriteFloat(e, 0f); WriteFloat(e, 0f); WriteFloat(e, gravity);
            WriteFloat(e, lifeSpan); WriteFloat(e, emissionRate); WriteFloat(e, 0f); WriteFloat(e, 0f);
            WriteInt(e, filterMode); WriteInt(e, rows); WriteInt(e, cols); WriteInt(e, headOrTail);
            WriteFloat(e, tailLength); WriteFloat(e, time);
            WriteVec3(e, Vector3.One); WriteVec3(e, Vector3.One); WriteVec3(e, Vector3.One);
            e.WriteByte(alphas.a0); e.WriteByte(alphas.a1); e.WriteByte(alphas.a2);
            WriteFloat(e, scales.s0); WriteFloat(e, scales.s1); WriteFloat(e, scales.s2);
            WriteUvAnim(e, lifeUvAnim); WriteUvAnim(e, lifeUvAnim);
            WriteUvAnim(e, (0, 0, 1)); WriteUvAnim(e, (0, 0, 1));
            WriteInt(e, textureId); WriteInt(e, squirt ? 1 : 0); WriteInt(e, 0); WriteInt(e, 0);
            if (visKeys != null)
            {
                WriteAscii(e, "KP2V"); WriteInt(e, visKeys.Length); WriteInt(e, visLineType); WriteInt(e, -1);
                foreach (var k in visKeys) { WriteInt(e, k.frame); WriteFloat(e, k.val); }
            }
            if (rateKeys != null)
            {
                WriteAscii(e, "KP2E"); WriteInt(e, rateKeys.Length); WriteInt(e, 0); WriteInt(e, rateGlobalSeqId);
                foreach (var k in rateKeys) { WriteInt(e, k.frame); WriteFloat(e, k.val); }
            }
            AddSizedChunk("PRE2", e.ToArray());
        }

        public void AddXzQuadGeoset(int materialId, int boneId, float halfLenX, float halfHeightZ)
        {
            using var g = new MemoryStream();
            WriteAscii(g, "VRTX"); WriteInt(g, 4);
            WriteVec3(g, new Vector3(-halfLenX, 0f, halfHeightZ)); WriteVec3(g, new Vector3(-halfLenX, 0f, -halfHeightZ));
            WriteVec3(g, new Vector3(halfLenX, 0f, halfHeightZ)); WriteVec3(g, new Vector3(halfLenX, 0f, -halfHeightZ));
            WriteAscii(g, "NRMS"); WriteInt(g, 4);
            for (int i = 0; i < 4; i++) WriteVec3(g, Vector3.UnitY);
            WriteAscii(g, "PTYP"); WriteInt(g, 1); WriteInt(g, 4);
            WriteAscii(g, "PCNT"); WriteInt(g, 1); WriteInt(g, 6);
            WriteAscii(g, "PVTX"); WriteInt(g, 6);
            foreach (ushort idx in new ushort[] { 0, 1, 2, 3, 2, 1 }) { g.WriteByte((byte)(idx & 0xFF)); g.WriteByte((byte)(idx >> 8)); }
            WriteAscii(g, "GNDX"); WriteInt(g, 4);
            for (int i = 0; i < 4; i++) g.WriteByte(0);
            WriteAscii(g, "MTGC"); WriteInt(g, 1); WriteInt(g, 1);
            WriteAscii(g, "MATS"); WriteInt(g, 1); WriteInt(g, boneId);
            WriteInt(g, materialId); WriteInt(g, 0); WriteInt(g, 0);
            WriteExtent(g, halfLenX * 2f, new Vector3(-halfLenX, -1f, -halfHeightZ), new Vector3(halfLenX, 1f, halfHeightZ));
            WriteInt(g, 0);
            WriteAscii(g, "UVAS"); WriteInt(g, 1); WriteAscii(g, "UVBS"); WriteInt(g, 4);
            WriteFloat(g, 0f); WriteFloat(g, 0f); WriteFloat(g, 0f); WriteFloat(g, 1f);
            WriteFloat(g, 1f); WriteFloat(g, 0f); WriteFloat(g, 1f); WriteFloat(g, 1f);
            AddSizedChunk("GEOS", g.ToArray());
        }

        public void AddRibbColor(int objectId, float heightAbove, float heightBelow, float lifeSpan, int emissionRate, int materialId, Vector3 animColor)
        {
            using var e = new MemoryStream();
            WriteNode(e, objectId, -1, "ribb", 16384u, null, 1, null);
            WriteFloat(e, heightAbove); WriteFloat(e, heightBelow); WriteFloat(e, 1f); WriteVec3(e, Vector3.One);
            WriteFloat(e, lifeSpan); WriteInt(e, 0); WriteInt(e, emissionRate);
            WriteInt(e, 1); WriteInt(e, 1); WriteInt(e, materialId); WriteFloat(e, 0f);
            WriteAscii(e, "KRCO"); WriteInt(e, 1); WriteInt(e, 0); WriteInt(e, -1);
            WriteInt(e, 0); WriteVec3(e, animColor);
            AddSizedChunk("RIBB", e.ToArray());
        }

        public void AddModl80And260(string name80, string animFile260)
        {
            using var ms = new MemoryStream();
            WriteFixedStr(ms, name80, 80); WriteFixedStr(ms, animFile260, 260);
            WriteExtent(ms, 0f, Vector3.Zero, Vector3.Zero); WriteInt(ms, 150);
            AddRawChunk("MODL", ms.ToArray());
        }

        public void AddV1100LayerWithKmtf(int fallbackTexId, int kmtfLineType, params (int frame, int tid)[] kmtfKeys)
        {
            using var layer = new MemoryStream();
            WriteInt(layer, (int)MdxFilterMode.Additive); WriteInt(layer, (int)MdxShadingFlags.Unshaded);
            WriteInt(layer, 0); WriteInt(layer, -1); WriteInt(layer, 0); WriteFloat(layer, 1f);
            WriteFloat(layer, 1f); // v900 fresnel/emissive
            layer.Write(new byte[20], 0, 20); // v1000
            WriteInt(layer, 0); WriteInt(layer, 1); // v1100 shaderId + texCount=1
            WriteInt(layer, fallbackTexId); WriteInt(layer, 0);
            WriteAscii(layer, "KMTF"); WriteInt(layer, kmtfKeys.Length); WriteInt(layer, kmtfLineType); WriteInt(layer, -1);
            foreach (var k in kmtfKeys) { WriteInt(layer, k.frame); WriteInt(layer, k.tid); }
            byte[] layerBytes = layer.ToArray();

            using var mat = new MemoryStream();
            WriteInt(mat, 0); WriteInt(mat, 0); WriteAscii(mat, "LAYS"); WriteInt(mat, 1);
            WriteInt(mat, layerBytes.Length + 4); mat.Write(layerBytes, 0, layerBytes.Length);
            AddSizedChunk("MTLS", mat.ToArray());
        }

        public void AddEvtsWithoutKevt(params (int objectId, string name)[] events)
        {
            using var ms = new MemoryStream();
            foreach (var ev in events) WriteNode(ms, ev.objectId, -1, ev.name, 1024u, null, 1, null);
            AddRawChunk("EVTS", ms.ToArray());
        }

        public void AddQuadGeosetV1100(int materialId, int boneId, float size)
        {
            using var g = new MemoryStream();
            WriteAscii(g, "VRTX"); WriteInt(g, 4);
            WriteVec3(g, new Vector3(0f, -size, size)); WriteVec3(g, new Vector3(0f, -size, -size));
            WriteVec3(g, new Vector3(0f, size, size)); WriteVec3(g, new Vector3(0f, size, -size));
            WriteAscii(g, "NRMS"); WriteInt(g, 4);
            for (int i = 0; i < 4; i++) WriteVec3(g, Vector3.UnitX);
            WriteAscii(g, "PTYP"); WriteInt(g, 1); WriteInt(g, 4);
            WriteAscii(g, "PCNT"); WriteInt(g, 1); WriteInt(g, 6);
            WriteAscii(g, "PVTX"); WriteInt(g, 6);
            foreach (ushort idx in new ushort[] { 0, 1, 2, 3, 2, 1 }) { g.WriteByte((byte)(idx & 0xFF)); g.WriteByte((byte)(idx >> 8)); }
            WriteAscii(g, "GNDX"); WriteInt(g, 4);
            for (int i = 0; i < 4; i++) g.WriteByte(0);
            WriteAscii(g, "MTGC"); WriteInt(g, 1); WriteInt(g, 1);
            WriteAscii(g, "MATS"); WriteInt(g, 1); WriteInt(g, boneId);
            WriteInt(g, materialId); WriteInt(g, 0); WriteInt(g, 0);
            WriteInt(g, 0); WriteFixedStr(g, "lod0", 80);
            WriteExtent(g, 0f, Vector3.Zero, Vector3.Zero);
            WriteInt(g, 0);
            WriteAscii(g, "UVAS"); WriteInt(g, 1); WriteAscii(g, "UVBS"); WriteInt(g, 4);
            WriteFloat(g, 0f); WriteFloat(g, 0f); WriteFloat(g, 0f); WriteFloat(g, 1f);
            WriteFloat(g, 1f); WriteFloat(g, 0f); WriteFloat(g, 1f); WriteFloat(g, 1f);
            AddSizedChunk("GEOS", g.ToArray());
        }
    }
}
