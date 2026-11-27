using UnityEngine;

namespace Fbt.View
{
    public enum MapSurfaceKind
    {
        Auto = 0,
        WalkableGround = 1,
        Obstacle = 2,
        Water = 3,
        Tree = 4,
        Ignored = 5,
    }

    /// <summary>
    /// Optional designer override on any map object to explicitly classify its nav-bake role and occluder behavior.
    /// </summary>
    public sealed class MapSurfaceRole : MonoBehaviour
    {
        public MapSurfaceKind Role = MapSurfaceKind.Auto;
        public bool IsOccluder;
    }
}
