using System.Collections.Generic;
using UnityEngine;

namespace Fbt.View
{
    /// <summary>
    /// Sculpted tapered calligraphic 3D slash, dash-corridor, knife-wake, and ring mesh builders
    /// shared by <see cref="RyougiShikiFx"/>. Every built mesh uses <see cref="HideFlags.HideAndDontSave"/>
    /// inside <see cref="SkillFxLayer.BuildMesh"/> and is owned &amp; disposed by <see cref="RyougiShikiFx.DisposeSharedAssets"/>.
    /// </summary>
    internal static class RyougiShikiFxMeshes
    {
        public static Mesh BuildCalligraphicSlash(string name, float fromDeg, float toDeg, float rStart, float rEnd, float bandW, float len)
        {
            const int n = 42;
            Begin(out var v, out var uv, out var uv1, out var tris);
            var inner = new Vector3[n];
            var outer = new Vector3[n];
            for (int i = 0; i < n; i++)
            {
                float f = i / (n - 1f);
                float a = Mathf.Lerp(fromDeg, toDeg, f) * Mathf.Deg2Rad;
                var dir = new Vector3(Mathf.Sin(a) * 0.96f, 0f, Mathf.Cos(a) * 1.12f);
                var unitDir = dir.normalized;
                float scytheEnv = Mathf.Clamp01(Mathf.Pow(f, 0.55f) * Mathf.Pow(1f - f, 0.85f) * 2.55f);
                float rOuter = Mathf.Lerp(rStart, rEnd, f) + 0.12f * scytheEnv;
                float w = Mathf.Max(0.018f, bandW * Mathf.Pow(scytheEnv, 0.72f));
                outer[i] = dir * rOuter;
                inner[i] = dir * rOuter - unitDir * Mathf.Min(w, rOuter - 0.34f);
            }
            SkillFxLayer.AddBand(v, uv, uv1, tris, inner, outer, len);
            return SkillFxLayer.BuildMesh(name, v, uv, uv1, tris);
        }

        public static Mesh BuildTightEdgeWhip(string name, float fromDeg, float toDeg, float rBase, float len)
        {
            const int n = 36;
            Begin(out var v, out var uv, out var uv1, out var tris);
            var inner = new Vector3[n];
            var outer = new Vector3[n];
            var tilt = Quaternion.Euler(2f, 0f, -2f);
            for (int i = 0; i < n; i++)
            {
                float f = i / (n - 1f);
                float a = Mathf.Lerp(fromDeg, toDeg, f) * Mathf.Deg2Rad;
                var dir = tilt * new Vector3(Mathf.Sin(a) * 0.97f, 0f, Mathf.Cos(a) * 1.13f);
                var unitDir = dir.normalized;
                float env = Mathf.Clamp01(Mathf.Pow(f, 0.58f) * Mathf.Pow(1f - f, 0.78f) * 2.65f);
                float r = rBase * 1.045f * (0.97f + 0.06f * f);
                float halfW = Mathf.Max(0.008f, 0.025f * env);
                Vector3 p = dir * r;
                outer[i] = p + unitDir * halfW;
                inner[i] = p - unitDir * halfW;
            }
            SkillFxLayer.AddBand(v, uv, uv1, tris, inner, outer, len, lag: 0.12f, lengthMul: 0.88f);
            return SkillFxLayer.BuildMesh(name, v, uv, uv1, tris);
        }

        public static Mesh BuildToweringLaunchArc(string name, float rMul, float wMul, bool singlePlane, float launchArcLen)
        {
            const int n = 44;
            Begin(out var v, out var uv, out var uv1, out var tris);
            var center = new Vector3(0.00f, 0.62f, 0.24f);

            int planes = singlePlane ? 1 : 2;
            for (int p = 0; p < planes; p++)
            {
                var planeRot = p == 0 ? Quaternion.Euler(0f, -10f, +16f) : Quaternion.Euler(0f, +14f, +8f);
                float planeRMul = (p == 0 ? 1.00f : 0.96f) * rMul;
                float wPeak = (p == 0 ? 0.62f : 0.34f) * wMul;
                float bowX = p == 0 ? +0.09f : -0.09f;
                var inner = new Vector3[n];
                var outer = new Vector3[n];
                for (int i = 0; i < n; i++)
                {
                    float f = i / (n - 1f);
                    float ang = Mathf.Lerp(-38f, +118f, f) * Mathf.Deg2Rad;
                    var dir = planeRot * new Vector3(0f, Mathf.Sin(ang) * 1.16f, Mathf.Cos(ang) * 1.02f);
                    var unitDir = dir.normalized;
                    float scytheEnv = Mathf.Clamp01(Mathf.Pow(f, 0.52f) * Mathf.Pow(1f - f, 0.84f) * 2.55f);
                    float rOuter = Mathf.Lerp(1.24f, 1.66f, scytheEnv) * planeRMul;
                    float bandW = Mathf.Max(0.018f, wPeak * Mathf.Pow(scytheEnv, 0.72f));
                    Vector3 helical = Vector3.right * (bowX * scytheEnv);
                    outer[i] = center + helical + dir * rOuter;
                    inner[i] = center + helical + dir * rOuter - unitDir * Mathf.Min(bandW, rOuter - 0.30f);
                }
                SkillFxLayer.AddBand(v, uv, uv1, tris, inner, outer, launchArcLen, lag: p * 0.08f, lengthMul: p == 0 ? 1f : 0.95f);
            }
            return SkillFxLayer.BuildMesh(name, v, uv, uv1, tris);
        }

        public static Mesh BuildToweringLaunchSingleWhip(float launchArcLen)
        {
            const int n = 36;
            Begin(out var v, out var uv, out var uv1, out var tris);
            var center = new Vector3(0.00f, 0.62f, 0.24f);
            var inner = new Vector3[n];
            var outer = new Vector3[n];
            var planeRot = Quaternion.Euler(0f, -8f, +15f);
            for (int i = 0; i < n; i++)
            {
                float f = i / (n - 1f);
                float ang = Mathf.Lerp(-22f, +118f, f) * Mathf.Deg2Rad;
                var dir = planeRot * new Vector3(0f, Mathf.Sin(ang) * 1.16f, Mathf.Cos(ang) * 1.02f);
                var unitDir = dir.normalized;
                float env = Mathf.Clamp01(Mathf.Pow(f, 0.62f) * Mathf.Pow(1f - f, 0.80f) * 2.60f);
                float r = 1.66f * (0.97f + 0.05f * f);
                float w = Mathf.Max(0.010f, 0.056f * env);
                outer[i] = center + dir * r;
                inner[i] = center + dir * r - unitDir * w;
            }
            SkillFxLayer.AddBand(v, uv, uv1, tris, inner, outer, launchArcLen, lag: 0.10f, lengthMul: 0.88f);
            return SkillFxLayer.BuildMesh("RyougiLaunchSingleWhip", v, uv, uv1, tris);
        }

        public static Mesh BuildVaultPushOffRing(float vaultKickLen)
        {
            const int n = 36;
            Begin(out var v, out var uv, out var uv1, out var tris);
            var inner = new Vector3[n];
            var outer = new Vector3[n];
            for (int i = 0; i < n; i++)
            {
                float f = i / (n - 1f);
                float a = Mathf.Lerp(-165f, 165f, f) * Mathf.Deg2Rad;
                var radial = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f);
                float env = 0.35f + 0.65f * Mathf.Max(0f, Mathf.Sin(f * Mathf.PI));
                float r = 0.70f;
                float w = 0.14f * env;
                var p = radial * r + Vector3.forward * (0.06f * (1f - env));
                var across = (radial * 0.78f + Vector3.forward * 0.62f) * w;
                outer[i] = p + across * 0.5f;
                inner[i] = p - across * 0.5f;
            }
            SkillFxLayer.AddBand(v, uv, uv1, tris, inner, outer, vaultKickLen);
            return SkillFxLayer.BuildMesh("RyougiVaultPushRing", v, uv, uv1, tris);
        }

        public static Mesh BuildElevatedVaultStreams(float vaultStreamLen)
        {
            Begin(out var v, out var uv, out var uv1, out var tris);
            AddCurve(v, uv, uv1, tris,
                new Vector3(+0.26f, 0.66f, 0.02f),
                new Vector3(+0.46f, 1.94f, 0.98f),
                new Vector3(+0.28f, 2.20f, 2.08f),
                new Vector3(+0.14f, 1.38f, 3.12f),
                width: 0.30f, length: vaultStreamLen, lag: 0f);
            AddCurve(v, uv, uv1, tris,
                new Vector3(-0.24f, 0.60f, 0.06f),
                new Vector3(-0.44f, 1.78f, 1.02f),
                new Vector3(-0.26f, 2.06f, 2.12f),
                new Vector3(-0.12f, 1.28f, 3.08f),
                width: 0.24f, length: vaultStreamLen, lag: 0.14f);
            return SkillFxLayer.BuildMesh("RyougiVaultStreams", v, uv, uv1, tris);
        }

        public static Mesh BuildVaultCrimsonThread(float vaultStreamLen)
        {
            Begin(out var v, out var uv, out var uv1, out var tris);
            AddCurve(v, uv, uv1, tris,
                new Vector3(+0.08f, 0.72f, 0.04f),
                new Vector3(+0.22f, 2.04f, 1.04f),
                new Vector3(-0.14f, 2.24f, 2.10f),
                new Vector3(-0.06f, 1.44f, 3.06f),
                width: 0.15f, length: vaultStreamLen, lag: 0.06f);
            return SkillFxLayer.BuildMesh("RyougiVaultCrimsonThread", v, uv, uv1, tris);
        }

        /// <summary>
        /// Single-plane horizontal tapered knife wake along +Z (consistent 0.82 camera projection in all compass
        /// directions without dual-quad seam splitting).
        /// </summary>
        public static Mesh BuildTaperedKnifeWake(string name, float length, float width)
        {
            const int n = 24;
            Begin(out var v, out var uv, out var uv1, out var tris);
            var across = Vector3.right * (width * 0.56f);
            var inner = new Vector3[n];
            var outer = new Vector3[n];
            for (int i = 0; i < n; i++)
            {
                float f = i / (n - 1f);
                float lead = Mathf.Clamp01(f / 0.14f);
                float tail = Mathf.Clamp01((1f - f) / 0.86f);
                float w = Mathf.Max(0.016f, Mathf.Sqrt(lead) * tail);
                var p = Vector3.forward * (length * f);
                inner[i] = p - across * w;
                outer[i] = p + across * w;
            }
            SkillFxLayer.AddBand(v, uv, uv1, tris, inner, outer, length);
            return SkillFxLayer.BuildMesh(name, v, uv, uv1, tris);
        }

        /// <summary>
        /// Single-plane broadside centered pierce/fracture slash along +Z (zero crossed-quad double-bar seam!).
        /// </summary>
        public static Mesh BuildCenteredSlash(string name, float length, float width)
        {
            const int n = 29;
            Begin(out var v, out var uv, out var uv1, out var tris);
            var across = Vector3.right * (width * 0.58f);
            var inner = new Vector3[n];
            var outer = new Vector3[n];
            for (int i = 0; i < n; i++)
            {
                float f = i / (n - 1f);
                float env = Mathf.Max(0f, Mathf.Sin(f * Mathf.PI));
                float w = Mathf.Max(0.010f, Mathf.Pow(env, 0.85f));
                var p = Vector3.forward * (length * f);
                inner[i] = p - across * w;
                outer[i] = p + across * w;
            }
            SkillFxLayer.AddBand(v, uv, uv1, tris, inner, outer, length);
            return SkillFxLayer.BuildMesh(name, v, uv, uv1, tris);
        }

        public static Mesh BuildGroundStrip(string name, float length, float width)
        {
            const int n = 12;
            Begin(out var v, out var uv, out var uv1, out var tris);
            var inner = new Vector3[n];
            var outer = new Vector3[n];
            for (int i = 0; i < n; i++)
            {
                float f = i / (n - 1f);
                float env = Mathf.Max(0.08f, Mathf.Sin(f * Mathf.PI));
                float halfW = width * 0.5f * env;
                float z = length * f;
                inner[i] = new Vector3(-halfW, 0f, z);
                outer[i] = new Vector3(+halfW, 0f, z);
            }
            SkillFxLayer.AddBand(v, uv, uv1, tris, inner, outer, length);
            return SkillFxLayer.BuildMesh(name, v, uv, uv1, tris);
        }

        /// <summary>
        /// Single-plane world-space +Z strip used with <c>HeadAtHero</c> for W's high-speed dash corridor &amp; floor gouge
        /// (cleanly tapered tail, zero dual-plane seam splitting).
        /// </summary>
        public static Mesh BuildDashCorridorStrip(string name, float length, float width, bool crossed)
        {
            const int n = 36;
            Begin(out var v, out var uv, out var uv1, out var tris);
            var across = Vector3.right * (width * (crossed ? 0.56f : 0.52f));
            var inner = new Vector3[n];
            var outer = new Vector3[n];
            for (int i = 0; i < n; i++)
            {
                float f = i / (n - 1f);
                float tailTap = Mathf.Clamp01(f / 0.12f);
                float w = Mathf.Max(0.05f, Mathf.Pow(tailTap, 0.72f));
                var pos = Vector3.forward * (length * f);
                inner[i] = pos - across * w;
                outer[i] = pos + across * w;
            }
            SkillFxLayer.AddBand(v, uv, uv1, tris, inner, outer, length);
            return SkillFxLayer.BuildMesh(name, v, uv, uv1, tris);
        }

        /// <summary>
        /// Sculpted 2D-anime forward-swept takeoff / throw air-break crescent (replaces murky grey WC3 wind cones with a
        /// razor-crisp cel-anime shock arc curving back from the launch point along +Z).
        /// </summary>
        public static Mesh BuildAnimeSonicCrescent(string name, float radius, float bandW, float len)
        {
            const int n = 34;
            Begin(out var v, out var uv, out var uv1, out var tris);
            var inner = new Vector3[n];
            var outer = new Vector3[n];
            for (int i = 0; i < n; i++)
            {
                float f = i / (n - 1f);
                float a = Mathf.Lerp(-86f, +86f, f) * Mathf.Deg2Rad;
                // Swept aerodynamic bow curving forward (+Z) at center and trailing back along +/-X flanks
                var dir = new Vector3(Mathf.Sin(a) * 1.12f, 0f, Mathf.Cos(a) * 0.72f);
                var unitDir = dir.normalized;
                float env = Mathf.Clamp01(Mathf.Sin(f * Mathf.PI) * 1.18f);
                float w = Mathf.Max(0.012f, bandW * Mathf.Pow(env, 0.78f));
                Vector3 p = dir * radius;
                outer[i] = p;
                inner[i] = p - unitDir * w;
            }
            SkillFxLayer.AddBand(v, uv, uv1, tris, inner, outer, len);
            return SkillFxLayer.BuildMesh(name, v, uv, uv1, tris);
        }

        /// <summary>
        /// Sculpted 210-degree directional turnaround crescent for F boomerang apex (replaces full nested circle).
        /// </summary>
        public static Mesh BuildAnimeTurnArc(string name, float radius, float bandW, float len)
        {
            const int n = 36;
            Begin(out var v, out var uv, out var uv1, out var tris);
            var inner = new Vector3[n];
            var outer = new Vector3[n];
            for (int i = 0; i < n; i++)
            {
                float f = i / (n - 1f);
                float a = Mathf.Lerp(-120f, +95f, f) * Mathf.Deg2Rad;
                var dir = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a));
                float env = Mathf.Clamp01(Mathf.Pow(f, 0.42f) * Mathf.Pow(1f - f, 0.78f) * 2.45f);
                float r = radius * (0.92f + 0.14f * f);
                float w = Mathf.Max(0.014f, bandW * Mathf.Pow(env, 0.76f));
                outer[i] = dir * r;
                inner[i] = dir * Mathf.Max(0.20f, r - w);
            }
            SkillFxLayer.AddBand(v, uv, uv1, tris, inner, outer, len);
            return SkillFxLayer.BuildMesh(name, v, uv, uv1, tris);
        }

        /// <summary>Two sleek silver-white flanking air-speed threads tracing the outer slipstream of W dash.</summary>
        public static Mesh BuildDashAirThreads(string name, float length)
        {
            const int n = 36;
            Begin(out var v, out var uv, out var uv1, out var tris);
            for (int side = 0; side < 2; side++)
            {
                float xOff = side == 0 ? -0.50f : +0.50f;
                float yOff = side == 0 ? +0.12f : -0.08f;
                float phase = side == 0 ? 0f : Mathf.PI * 0.7f;
                var across = new Vector3(0.55f, 0.83f, 0f) * 0.072f;
                var inner = new Vector3[n];
                var outer = new Vector3[n];
                for (int i = 0; i < n; i++)
                {
                    float f = i / (n - 1f);
                    float tailTap = Mathf.Clamp01(f / 0.08f);
                    float w = Mathf.Max(0.18f, Mathf.Sqrt(tailTap));
                    float z = length * f;
                    float sway = Mathf.Sin(z * 1.45f + phase) * 0.065f;
                    var pos = new Vector3(xOff + sway, yOff + Mathf.Cos(z * 1.15f + phase) * 0.042f, z);
                    inner[i] = pos - across * w;
                    outer[i] = pos + across * w;
                }
                SkillFxLayer.AddBand(v, uv, uv1, tris, inner, outer, length, lag: side * 0.06f);
            }
            return SkillFxLayer.BuildMesh(name, v, uv, uv1, tris);
        }

        /// <summary>Clean horizontal circular pulse ring (used for WRefresh and QRicochetKnife Mystic Eyes signals).</summary>
        public static Mesh BuildHorizontalCircleRing(string name, float radius, float bandW, float len)
        {
            const int n = 40;
            Begin(out var v, out var uv, out var uv1, out var tris);
            var inner = new Vector3[n];
            var outer = new Vector3[n];
            for (int i = 0; i < n; i++)
            {
                float f = i / (n - 1f);
                float a = f * Mathf.PI * 2f;
                var dir = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a));
                float env = 0.55f + 0.45f * Mathf.Sin(f * Mathf.PI);
                float w = bandW * env;
                outer[i] = dir * (radius + w * 0.5f) + Vector3.up * (w * 0.22f);
                inner[i] = dir * (radius - w * 0.5f) - Vector3.up * (w * 0.22f);
            }
            SkillFxLayer.AddBand(v, uv, uv1, tris, inner, outer, len);
            return SkillFxLayer.BuildMesh(name, v, uv, uv1, tris);
        }

        /// <summary>Crisp low acrobatic backhop wind streams for E.</summary>
        public static Mesh BuildBackhopWindStreams(float len)
        {
            Begin(out var v, out var uv, out var uv1, out var tris);
            AddCurve(v, uv, uv1, tris,
                new Vector3(+0.24f, 0.56f, 0.04f),
                new Vector3(+0.42f, 1.12f, 0.74f),
                new Vector3(+0.28f, 1.06f, 1.54f),
                new Vector3(+0.12f, 0.58f, 2.25f),
                width: 0.28f, length: len, lag: 0f);
            AddCurve(v, uv, uv1, tris,
                new Vector3(-0.24f, 0.50f, 0.08f),
                new Vector3(-0.40f, 0.98f, 0.78f),
                new Vector3(-0.24f, 0.94f, 1.56f),
                new Vector3(-0.10f, 0.52f, 2.20f),
                width: 0.23f, length: len, lag: 0.10f);
            return SkillFxLayer.BuildMesh("RyougiEBackhopStreams", v, uv, uv1, tris);
        }

        /// <summary>Vertical crossed streak along +Y (used for T toss upward and D/T downward plunge).</summary>
        public static Mesh BuildVerticalStreak(string name, float height, float width)
        {
            const int n = 22;
            Begin(out var v, out var uv, out var uv1, out var tris);
            for (int p = 0; p < 2; p++)
            {
                var across = (p == 0 ? Vector3.right : Vector3.forward) * (width * 0.5f);
                var inner = new Vector3[n];
                var outer = new Vector3[n];
                for (int i = 0; i < n; i++)
                {
                    float f = i / (n - 1f);
                    float env = Mathf.Max(0.04f, Mathf.Sin(f * Mathf.PI));
                    float w = Mathf.Pow(env, 0.72f);
                    var pos = Vector3.up * (height * f);
                    inner[i] = pos - across * w;
                    outer[i] = pos + across * w;
                }
                SkillFxLayer.AddBand(v, uv, uv1, tris, inner, outer, height);
            }
            return SkillFxLayer.BuildMesh(name, v, uv, uv1, tris);
        }

        /// <summary>Compact spinning horizontal blade vortex crescent for F's boomerang knife.</summary>
        public static Mesh BuildSpinDiskMesh(string name, float radius, float bandW, float len)
        {
            const int n = 34;
            Begin(out var v, out var uv, out var uv1, out var tris);
            var inner = new Vector3[n];
            var outer = new Vector3[n];
            for (int i = 0; i < n; i++)
            {
                float f = i / (n - 1f);
                float a = Mathf.Lerp(-145f, +165f, f) * Mathf.Deg2Rad;
                var dir = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a));
                float env = Mathf.Clamp01(Mathf.Pow(f, 0.45f) * Mathf.Pow(1f - f, 0.75f) * 2.40f);
                float r = radius * (0.90f + 0.14f * f);
                float w = Mathf.Max(0.014f, bandW * env);
                outer[i] = dir * r;
                inner[i] = dir * Mathf.Max(0.10f, r - w);
            }
            SkillFxLayer.AddBand(v, uv, uv1, tris, inner, outer, len);
            return SkillFxLayer.BuildMesh(name, v, uv, uv1, tris);
        }

        static void AddCurve(List<Vector3> v, List<Vector2> uv, List<Vector2> uv1, List<int> tris,
            Vector3 a, Vector3 b, Vector3 c, Vector3 d, float width, float length, float lag)
        {
            const int n = 28;
            var inner = new Vector3[n];
            var outer = new Vector3[n];
            var across = new Vector3(0.65f, 0.75f, 0f).normalized * (width * 0.5f);
            for (int i = 0; i < n; i++)
            {
                float f = i / (n - 1f);
                float g = 1f - f;
                float env = Mathf.Clamp01(Mathf.Sin(f * Mathf.PI) * 1.15f);
                float w = Mathf.Max(0.08f, env);
                var p = a * (g * g * g) + b * (3f * g * g * f) + c * (3f * g * f * f) + d * (f * f * f);
                inner[i] = p - across * w;
                outer[i] = p + across * w;
            }
            SkillFxLayer.AddBand(v, uv, uv1, tris, inner, outer, length, lag);
        }

        static void Begin(out List<Vector3> v, out List<Vector2> uv, out List<Vector2> uv1, out List<int> tris)
        {
            v = new List<Vector3>();
            uv = new List<Vector2>();
            uv1 = new List<Vector2>();
            tris = new List<int>();
        }
    }
}
