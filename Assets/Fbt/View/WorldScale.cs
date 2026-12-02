using UnityEngine;
using Vec2 = System.Numerics.Vector2;

namespace Fbt.View
{
    // Core works in game units (100 = 1 meter); the sim plane XY maps to Unity XZ.
    public static class WorldScale
    {
        public const float MetersPerUnit = 0.01f;

        public static float GroundY(float worldX, float worldZ) =>
            MapWorld.Current != null ? MapWorld.Current.GroundHeightWorld(worldX, worldZ) : 0f;

        public static Vector3 ToWorldFlat(Vec2 p) => new Vector3(p.X * MetersPerUnit, 0f, p.Y * MetersPerUnit);

        public static Vector3 ToWorld(Vec2 p) =>
            new Vector3(p.X * MetersPerUnit, GroundY(p.X * MetersPerUnit, p.Y * MetersPerUnit), p.Y * MetersPerUnit);

        public static Vector3 ToWorld(Vec2 p, float simHeight) =>
            new Vector3(p.X * MetersPerUnit, simHeight * MetersPerUnit, p.Y * MetersPerUnit);

        public static Vec2 ToSim(Vector3 p) => new Vec2(p.x / MetersPerUnit, p.z / MetersPerUnit);

        public static Quaternion ToRotation(Vec2 dir, Quaternion fallback)
        {
            var v = new Vector3(dir.X, 0f, dir.Y);
            return v.sqrMagnitude > 1e-6f ? Quaternion.LookRotation(v) : fallback;
        }
    }
}
