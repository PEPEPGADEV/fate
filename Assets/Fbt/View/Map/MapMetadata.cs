using System;
using UnityEngine;

namespace Fbt.View
{
    /// <summary>Editable map zone, walk bounds, spawn points, and nav-grid header for a Fbt map.</summary>
    [CreateAssetMenu(menuName = "Fbt/Map/Map Metadata", fileName = "MapMetadata")]
    public sealed class MapMetadata : ScriptableObject
    {
        [Serializable]
        public struct ZoneEntry
        {
            public string Name;
            public int Id;
            public Rect Bounds;
            public Rect WalkBounds;
        }

        [Serializable]
        public struct NavHeaderData
        {
            public int Width;
            public int Height;
            public float Cell;
            public Vector2 Origin;
            public int HeightWidth;
            public int HeightHeight;
            public float HeightCell;
        }

        [Tooltip("Arena walk bounds in Source units (xMin, yMin, width, height).")]
        public Rect WalkBounds = new Rect(-8192f, -1600f, 16192f, 8832f);

        public ZoneEntry[] Zones = Array.Empty<ZoneEntry>();
        public Vector3[] LeftSpawns = Array.Empty<Vector3>();
        public Vector3[] RightSpawns = Array.Empty<Vector3>();
        [Tooltip("Optional Secret Shop location in Source units (fallback: midpoint + offset if disabled).")]
        public bool HasSecretShop = true;
        public Vector2 SecretShop = new Vector2(1800f, 1600f);
        [Tooltip("Optional custom capture zone center in Source units; default is midpoint between team spawns.")]
        public bool OverrideCaptureZone;
        public Vector2 CaptureZoneCenter;

        public NavHeaderData NavHeader = new NavHeaderData
        {
            Width = 305,
            Height = 308,
            Cell = 64f,
            Origin = new Vector2(-9792f, -8192f),
            HeightWidth = 610,
            HeightHeight = 616,
            HeightCell = 32f,
        };
    }
}
