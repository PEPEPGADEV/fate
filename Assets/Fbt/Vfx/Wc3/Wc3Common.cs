using System.Numerics;

namespace Fbt.Vfx
{
    /// <summary>Shared WC3 MDX vertex/UV emission helpers used by geosets, PRE2 particles, and ribbons.</summary>
    internal static class Wc3Common
    {
        public static Vector2 TransformUv(Vector2 uv, in Matrix4x4 uvMat) =>
            new Vector2(uvMat.M11 * uv.X + uvMat.M21 * uv.Y + uvMat.M41, uvMat.M12 * uv.X + uvMat.M22 * uv.Y + uvMat.M42);

        public static void EmitQuad(
            ref Wc3Vertex[] vertices, ref int dst, Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3,
            Vector3 normal, float u0, float v0, float u1, float v1, Vector4 color, bool indexedQuads) =>
            EmitQuadUv(ref vertices, ref dst, p0, p1, p2, p3, normal,
                new Vector2(u0, v0), new Vector2(u0, v1), new Vector2(u1, v0), new Vector2(u1, v1), color, indexedQuads);

        public static void EmitQuadUv(
            ref Wc3Vertex[] vertices, ref int dst, Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3,
            Vector3 normal, Vector2 uvTL, Vector2 uvBL, Vector2 uvTR, Vector2 uvBR, Vector4 color, bool indexedQuads)
        {
            var vTL = new Wc3Vertex { Position = p0, Normal = normal, Uv = uvTL, Color = color };
            var vBL = new Wc3Vertex { Position = p1, Normal = normal, Uv = uvBL, Color = color };
            var vTR = new Wc3Vertex { Position = p2, Normal = normal, Uv = uvTR, Color = color };
            var vBR = new Wc3Vertex { Position = p3, Normal = normal, Uv = uvBR, Color = color };
            if (indexedQuads)
            {
                // Indexed quad order [TL, TR, BL, BR] pairs with quadIndexBuffer (0,1,2, 2,1,3).
                vertices[dst++] = vTL; vertices[dst++] = vTR; vertices[dst++] = vBL; vertices[dst++] = vBR;
                return;
            }
            // Reversed winding (0, 2, 1) and (2, 3, 1) for Unity reflection (x, z, y).
            vertices[dst++] = vTL; vertices[dst++] = vTR; vertices[dst++] = vBL;
            vertices[dst++] = vTR; vertices[dst++] = vBR; vertices[dst++] = vBL;
        }
    }
}
