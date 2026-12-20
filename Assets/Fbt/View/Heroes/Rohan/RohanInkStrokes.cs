using UnityEngine;
using UnityEngine.Rendering;

namespace Fbt.View
{
    // Reuse the manga shader's fog mask and reveal for brush strokes. The same cached
    // meshes serve every cast, including projectiles that outlive their caster.
    internal sealed class RohanInkStrokes
    {
        static readonly int MainTex = Shader.PropertyToID("_MainTex");
        static readonly int Primary = Shader.PropertyToID("_Color");
        static readonly int Accent = Shader.PropertyToID("_SecondaryColor");
        static readonly int Reveal = Shader.PropertyToID("_Reveal");
        static readonly int Alpha = Shader.PropertyToID("_Alpha");
        static readonly Color Jade = new Color(0.18f, 1.65f, 0.88f);
        static readonly Color Gold = new Color(2.4f, 1.48f, 0.29f);
        static Material material;
        static MaterialPropertyBlock ink;
        static Mesh slash, trail, burst, orbit;
        static bool reloadHooked;
        enum Brush { Slash, Trail, Burst, Orbit }

        static void HookReload()
        {
            if (reloadHooked) return;
            reloadHooked = true;
#if UNITY_EDITOR
            UnityEditor.AssemblyReloadEvents.beforeAssemblyReload += DisposeSharedAssets;
#endif
        }

        internal static void DisposeSharedAssets()
        {
            ViewRuntimeUtils.DestroySafe(ref slash);
            ViewRuntimeUtils.DestroySafe(ref trail);
            ViewRuntimeUtils.DestroySafe(ref burst);
            ViewRuntimeUtils.DestroySafe(ref orbit);
            material = null; // Resources asset — never destroy.
            ink = null;
        }

        Vector3 position;
        Quaternion orientation;
        float age, duration, sweepScale;
        bool heavy, goldSweep, crossed;

        // A strip with pointed ends, a bright spine and a softer outer edge.
        static Mesh Build(string name, Brush brush)
        {
            bool radial = brush == Brush.Burst;
            bool curved = brush == Brush.Slash;
            int count = radial ? 12 : 3;
            const int segments = 20;
            const int stride = (segments + 1) * 3;
            var vertices = new Vector3[count * stride];
            var colors = new Color[vertices.Length];
            var uv = new Vector2[vertices.Length];
            var indices = new int[segments * 12 * count];
            int k = 0;
            for (int line = 0; line < count; line++)
            {
                float offset = (line - 1) * 0.19f;
                var rotation = radial ? Quaternion.Euler(0f, line * 360f / count + 6f * Mathf.Sin(line), 0f)
                    : Quaternion.identity;
                float weight = radial ? 0.06f : (line == 1 ? 0.11f : 0.028f);
                for (int i = 0; i <= segments; i++)
                {
                    float t = i / (float)segments;
                    float taper = Mathf.Sin(t * Mathf.PI);
                    float bend = (t - 0.5f) * 2f;
                    Vector3 center = radial
                        ? rotation * new Vector3(0f, 0.2f * Mathf.Cos(line) * t, 0.16f + t * (line % 2 == 0 ? 1f : 0.68f))
                        : curved ? new Vector3(bend, 0f, offset - 0.48f * bend * bend)
                        : new Vector3(offset * 1.6f, offset * 0.44f, (t - 1f) * (line == 1 ? 1f : 0.74f));
                    Vector3 width = curved ? Vector3.forward : rotation * Vector3.right;
                    if (brush == Brush.Orbit)
                    {
                        // Three trailing crescents. Their tips follow the three marked sheets.
                        float angle = (line * 120f - (1f - t) * 112f) * Mathf.Deg2Rad;
                        width = new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle));
                        center = width * (0.87f + 0.13f * t) + Vector3.up * (t - 1f) * 0.22f;
                        weight = 0.045f + 0.12f * t;
                    }
                    int v = line * stride + i * 3;
                    for (int side = 0; side < 3; side++)
                    {
                        vertices[v + side] = center + width * ((side - 1) * weight * taper);
                        uv[v + side] = new Vector2(0.1f + side * 0.4f, t);
                        colors[v + side] = new Color(1f, 1f, 1f, side == 1 ? 1f : 0f);
                    }
                    if (i == segments) continue;
                    for (int j = v; j < v + 2; j++)
                    {
                        indices[k++] = j;
                        indices[k++] = j + 3;
                        indices[k++] = j + 1;
                        indices[k++] = j + 1;
                        indices[k++] = j + 3;
                        indices[k++] = j + 4;
                    }
                }
            }
            HookReload();
            var mesh = new Mesh { name = name, hideFlags = HideFlags.HideAndDontSave };
            mesh.vertices = vertices;
            mesh.colors = colors;
            mesh.uv = uv;
            mesh.triangles = indices;
            mesh.UploadMeshData(true);
            return mesh;
        }

        static void Draw(Mesh mesh, Vector3 pos, Quaternion rotation, Vector3 scale, float reveal, float alpha, bool gold)
        {
            if (material == null) material = Resources.Load<Material>("Vfx/RohanSketchAuraRef");
            if (material == null || alpha <= 0f) return;
            ink ??= new MaterialPropertyBlock();
            ink.SetTexture(MainTex, Texture2D.whiteTexture);
            ink.SetColor(Primary, gold ? Gold : Jade);
            ink.SetColor(Accent, gold ? Color.white : Gold);
            ink.SetFloat(Reveal, reveal);
            ink.SetFloat(Alpha, alpha);
            var settings = new RenderParams(material)
            {
                matProps = ink,
                shadowCastingMode = ShadowCastingMode.Off,
                receiveShadows = false,
            };
            Graphics.RenderMesh(settings, mesh, 0, Matrix4x4.TRS(pos, rotation, scale));
        }

        internal static void DrawTrail(Vector3 pos, Quaternion facing, float length, bool gold)
        {
            if (length <= 0f) return;
            if (trail == null) trail = Build("Rohan speed lines", Brush.Trail);
            Draw(trail, pos, facing, new Vector3(1f, 1f, length), 1.15f, 0.85f, gold);
        }

        internal static void DrawOrbit(Vector3 center, Quaternion rotation, float radius, float alpha, bool gold)
        {
            if (orbit == null) orbit = Build("Rohan ink crescents", Brush.Orbit);
            Draw(orbit, center, rotation, new Vector3(radius, 1f, radius), 1.12f, alpha, gold);
        }

        internal static void DrawBurst(Vector3 center, Quaternion rotation, float size, float alpha, bool gold)
        {
            if (burst == null) burst = Build("Rohan fist impact", Brush.Burst);
            Draw(burst, center, rotation, Vector3.one * size, 1.15f, alpha, gold);
        }

        internal static void DrawCut(Vector3 center, Quaternion rotation, float size, float reveal, float alpha, bool gold)
        {
            if (slash == null) slash = Build("Rohan pen stroke", Brush.Slash);
            Draw(slash, center, rotation, Vector3.one * size, reveal, alpha, gold);
        }

        internal void Strike(Vector3 at, Vector3 forward, int stroke, bool punch)
        {
            if (!punch)
            {
                float roll = (stroke % 3) switch { 0 => -28f, 1 => 205f, _ => 58f };
                Sweep(at, forward, roll, 1f, 0.135f, gold: false);
                return;
            }
            position = at;
            orientation = Quaternion.LookRotation(forward);
            heavy = true;
            age = 0f;
            duration = 0.23f;
        }

        internal void Sweep(Vector3 at, Vector3 forward, float roll, float scale, float seconds, bool gold, bool cross = false)
        {
            position = at;
            orientation = Quaternion.LookRotation(forward) * Quaternion.Euler(0f, 0f, roll);
            heavy = false;
            goldSweep = gold;
            crossed = cross;
            sweepScale = scale;
            age = 0f;
            duration = seconds;
        }

        internal void Clear() => duration = 0f;

        internal void Step(float dt)
        {
            if (age >= duration) return;
            float t = age / duration;
            age += dt;
            if (heavy)
            {
                float size = 0.7f + 1.7f * (1f - (1f - t) * (1f - t));
                DrawBurst(position, orientation, size, 1f - t, true);
                DrawBurst(position, orientation * Quaternion.Euler(55f, 15f, 0f), size * 0.82f, 1f - t, false);
            }
            else
            {
                float size = sweepScale * (1.1f + t * 0.35f);
                float reveal = Mathf.Min(1.2f, 0.53f + t * 2.4f);
                DrawCut(position, orientation, size, reveal, 1f - t * t, goldSweep);
                if (crossed)
                    DrawCut(position, orientation * Quaternion.Euler(0f, 0f, 90f), size * 0.9f,
                        reveal - 0.15f, 1f - t * t, !goldSweep);
            }
        }
    }
}
