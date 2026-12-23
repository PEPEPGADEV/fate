using System;
using System.Buffers.Binary;
using System.IO;
using System.Numerics;
using System.Text;
using System.Threading;

namespace Fbt.Core
{
    /// <summary>
    /// Navigation and ground-height grid read from FNAV v1 binary assets (nav.bin / fuyuki.nav.bytes).
    /// Coordinates are in game units (Source units, 100 = 1 m in Unity view).
    /// </summary>
    public sealed partial class MapNavGrid
    {
        public const int HeaderSize = 40;
        public const byte NavWalkable = 1;
        public const byte NavTree = 2;
        public const byte NavSightBlocked = 4;
        public const byte NavDashPassable = 8;
        public const byte NavRoad = 16;
        public const int SmallObstacleMaxCells = 8;
        public const int SmallObstacleMaxSpan = 4;
        public const byte ZoneOutside = 0;
        public const byte ZoneArena = 1;
        public const byte ZoneAotk = 2;
        public const byte ZoneUbw = 3;
        public const byte ZoneSnow = 4;
        public const byte ZoneDuel = 5;
        public const byte ZoneDuelLobby0 = 6;
        public const byte ZoneDuelLobby1 = 7;
        public const byte ZoneVoid = 8;
        public const byte ZoneMansion = 9;
        public const byte MaxZoneId = ZoneMansion;

        public static readonly Vector2 VoidArenaCenter = new Vector2(3136f, -6400f);
        public const float VoidArenaWalkRadius = 1536f;
        public const float VoidArenaGroundHeight = 256f;

        public static readonly Vector2 SnowArenaCenter = new Vector2(-5888f, -5120f);
        public const float SnowArenaWalkRadius = 1536f;
        public const float SnowArenaGroundHeight = 256f;
        public const int MaxSnowArenaSlots = 6;
        // Exact integer multiple of Cell (64) and HeightCell (32); slots 1..5 sit west of OriginX (-9792) with zero overlap.
        public const float SnowArenaSlotSpacing = 8192f;
        public const float SnowArenaRegionHalfExtent = 2304f;

        public static Vector2 SnowArenaCenterOf(int slot) =>
            slot > 0 && slot < MaxSnowArenaSlots
                ? new Vector2(SnowArenaCenter.X - slot * SnowArenaSlotSpacing, SnowArenaCenter.Y)
                : SnowArenaCenter;

        public static float SnowSlotOffsetX(int slot) =>
            slot > 0 && slot < MaxSnowArenaSlots ? slot * SnowArenaSlotSpacing : 0f;

        /// <summary>
        /// Returns the snowstorm arena slot (0..MaxSnowArenaSlots-1) whose region contains (<paramref name="x"/>, <paramref name="y"/>),
        /// or -1 when the point lies outside all snowstorm arena regions.
        /// </summary>
        public static int SnowArenaSlotOf(float x, float y)
        {
            if (MathF.Abs(y - SnowArenaCenter.Y) > SnowArenaRegionHalfExtent) return -1;
            float rel = SnowArenaCenter.X - x;
            if (rel < -SnowArenaRegionHalfExtent) return -1;
            int slot = (int)MathF.Floor((rel + SnowArenaRegionHalfExtent) / SnowArenaSlotSpacing);
            if (slot < 0 || slot >= MaxSnowArenaSlots) return -1;
            float cx = SnowArenaCenter.X - slot * SnowArenaSlotSpacing;
            return MathF.Abs(x - cx) <= SnowArenaRegionHalfExtent ? slot : -1;
        }

        public static bool TryGetShiftedSnowOffsetX(float x, float y, out float offsetX)
        {
            int slot = SnowArenaSlotOf(x, y);
            if (slot > 0)
            {
                offsetX = slot * SnowArenaSlotSpacing;
                return true;
            }
            offsetX = 0f;
            return false;
        }

        public static readonly Vector2 DuelArenaCenter = new Vector2(0f, 10880f);
        public const float DuelArenaWalkRadiusX = 3968f;
        public const float DuelArenaWalkRadiusY = 2688f;
        public const float DuelArenaWalkRadius = DuelArenaWalkRadiusY;
        public const float DuelArenaPillarRadius = 112f;
        public static readonly Vector2[] DuelArenaPillarCenters =
        {
            new Vector2(DuelArenaCenter.X - 1300f, DuelArenaCenter.Y + 960f),
            new Vector2(DuelArenaCenter.X + 1300f, DuelArenaCenter.Y + 960f),
            new Vector2(DuelArenaCenter.X - 1300f, DuelArenaCenter.Y - 960f),
            new Vector2(DuelArenaCenter.X + 1300f, DuelArenaCenter.Y - 960f),
        };
        public static readonly Vector2 DuelLobby0Center = new Vector2(-7296f, 10880f);
        public static readonly Vector2 DuelLobby1Center = new Vector2(7296f, 10880f);
        public const float DuelLobbyHalfSize = 960f;
        public static readonly Vector2 DuelLobby0SealCenter = new Vector2(-6784f, 10880f);
        public static readonly Vector2 DuelLobby1SealCenter = new Vector2(6784f, 10880f);
        public static readonly Vector2 DuelLobby0MerchantCenter = new Vector2(-7296f, 11520f);
        public static readonly Vector2 DuelLobby1MerchantCenter = new Vector2(7296f, 11520f);
        public static readonly Vector2 DuelLobby0VoidMirrorCenter = new Vector2(-7880f, 11470f);
        public static readonly Vector2 DuelLobby1VoidMirrorCenter = new Vector2(7880f, 11470f);
        public const float DuelVoidMirrorStandOffset = 175f;
        public const float DuelMerchantStallHalfWidth = 256f;
        public const float DuelMerchantStallFrontOffset = 96f;
        public const float DuelZoneGroundHeight = 256f;

        public static Vector2 DuelLobbyCenter(int team) => team == 1 ? DuelLobby1Center : DuelLobby0Center;
        public static Vector2 DuelLobbySealCenter(int team) => team == 1 ? DuelLobby1SealCenter : DuelLobby0SealCenter;
        public static Vector2 DuelLobbyMerchantCenter(int team) => team == 1 ? DuelLobby1MerchantCenter : DuelLobby0MerchantCenter;
        public static Vector2 DuelLobbyVoidMirrorCenter(int team) => team == 1 ? DuelLobby1VoidMirrorCenter : DuelLobby0VoidMirrorCenter;
        public static Vector2 DuelLobbyVoidMirrorForward(int team) => team == 1
            ? new Vector2(-0.406737f, -0.913545f)
            : new Vector2(0.406737f, -0.913545f);
        public static Vector2 DuelLobbyVoidMirrorStandCenter(int team) =>
            DuelLobbyVoidMirrorCenter(team) + DuelLobbyVoidMirrorForward(team) * DuelVoidMirrorStandOffset;
        public static byte DuelLobbyZone(int team) => team == 1 ? ZoneDuelLobby1 : ZoneDuelLobby0;
        public static bool IsDuelZone(byte zoneId) =>
            zoneId == ZoneDuel || zoneId == ZoneDuelLobby0 || zoneId == ZoneDuelLobby1;

        public static bool IsInsideDuelArena(float x, float y, float pad = 0f)
        {
            float rx = Math.Max(1f, DuelArenaWalkRadiusX + pad);
            float ry = Math.Max(1f, DuelArenaWalkRadiusY + pad);
            float nx = (x - DuelArenaCenter.X) / rx;
            float ny = (y - DuelArenaCenter.Y) / ry;
            return nx * nx + ny * ny <= 1f;
        }

        public static bool IsInsideDuelArenaPillar(float x, float y, float extraPad = 0f)
        {
            float r = DuelArenaPillarRadius + extraPad;
            float rSq = r * r;
            for (int i = 0; i < DuelArenaPillarCenters.Length; i++)
            {
                float dx = x - DuelArenaPillarCenters[i].X;
                float dy = y - DuelArenaPillarCenters[i].Y;
                if (dx * dx + dy * dy <= rSq) return true;
            }
            return false;
        }

        public static bool IsInsideDuelMerchantStall(int team, float x, float y)
        {
            var m = DuelLobbyMerchantCenter(team);
            var c = DuelLobbyCenter(team);
            return MathF.Abs(x - m.X) <= DuelMerchantStallHalfWidth
                && y >= m.Y - DuelMerchantStallFrontOffset
                && y <= c.Y + DuelLobbyHalfSize + 64f;
        }
        // Maximum height delta between neighboring cell centers (stairs <= 48, cliffs >= 72).
        public const float MaxStepHeight = 48f;
        public const int MaxMoveWaypoints = 64;
        public const int MaxProps = 512;
        public const float PropSpatialCellSize = 512f;
        const int MaxPropSpatialGridDim = 64;
        const float PropSpatialExtentPad = 1f;

        // Direction bit order matches NavPathfinder.Steps: E, W, N, S, NE, SE, NW, SW.
        internal static readonly (int Dx, int Dy)[] StepDirs =
        {
            (1, 0), (-1, 0), (0, 1), (0, -1),
            (1, 1), (1, -1), (-1, 1), (-1, -1),
        };

        static readonly byte[] DirBitByOffset =
        {
            1 << 7, // (-1, -1)
            1 << 1, // (-1,  0)
            1 << 6, // (-1, +1)
            1 << 3, // ( 0, -1)
            0,      // ( 0,  0)
            1 << 2, // ( 0, +1)
            1 << 5, // (+1, -1)
            1 << 0, // (+1,  0)
            1 << 4, // (+1, +1)
        };

        struct CellBounds
        {
            public bool Valid;
            public int MinCol, MaxCol, MinRow, MaxRow;
            public Vector2 WorldMin, WorldMax;

            public void Include(int col, int row, float originX, float originY, float cell)
            {
                float x0 = originX + col * cell, y0 = originY + row * cell;
                float x1 = x0 + cell, y1 = y0 + cell;
                if (!Valid)
                {
                    Valid = true;
                    MinCol = MaxCol = col;
                    MinRow = MaxRow = row;
                    WorldMin = new Vector2(x0, y0);
                    WorldMax = new Vector2(x1, y1);
                }
                else
                {
                    if (col < MinCol) MinCol = col;
                    if (col > MaxCol) MaxCol = col;
                    if (row < MinRow) MinRow = row;
                    if (row > MaxRow) MaxRow = row;
                    WorldMin = Vector2.Min(WorldMin, new Vector2(x0, y0));
                    WorldMax = Vector2.Max(WorldMax, new Vector2(x1, y1));
                }
            }
        }

        public bool IsLoaded { get; private set; }
        public int Width { get; private set; }
        public int Height { get; private set; }
        public float Cell { get; private set; } = 64f;
        public float OriginX { get; private set; }
        public float OriginY { get; private set; }
        public int HeightWidth { get; private set; }
        public int HeightHeight { get; private set; }
        public float HeightCell { get; private set; } = 32f;
        public float WallMargin => Cell * 0.25f;

        byte[] flags = Array.Empty<byte>();
        byte[] zones = Array.Empty<byte>();
        float[] heights = Array.Empty<float>();
        float[] cellHeights = Array.Empty<float>();
        byte[] stepMask = Array.Empty<byte>();
        ushort[] exteriorMask = Array.Empty<ushort>();
        ushort[] componentIds = Array.Empty<ushort>();
        readonly CellBounds[] zoneBounds = new CellBounds[MaxZoneId + 1];
        CellBounds allWalkBounds;
        CellBounds[] compBounds = Array.Empty<CellBounds>();
        MapPropDef[] props = Array.Empty<MapPropDef>();
        PropSpatialGrid propSpatialGrid;

        public ReadOnlySpan<byte> Flags => flags;
        public ReadOnlySpan<byte> Zones => zones;
        public ReadOnlySpan<float> Heights => heights;
        public ReadOnlySpan<MapPropDef> Props => props;
        public int PropCount => props.Length;
        public int PropGridCols => EnsurePropSpatialGrid().Cols;
        public int PropGridRows => EnsurePropSpatialGrid().Rows;
        public ReadOnlySpan<int> PropGridIndices => EnsurePropSpatialGrid().CellIndices;

        public void SetProps(MapPropDef[] propDefs)
        {
            if (propDefs == null || propDefs.Length == 0)
            {
                props = Array.Empty<MapPropDef>();
                BuildPropSpatialGridLocked();
                return;
            }
            int count = Math.Min(MaxProps, propDefs.Length);
            props = new MapPropDef[count];
            for (int i = 0; i < count; i++)
            {
                var p = propDefs[i];
                props[i] = new MapPropDef((ushort)i, p.Kind, p.Position, p.GroundZ, p.YawRad,
                    Math.Max(16f, p.Radius), Math.Max(8f, p.HalfLength), Math.Max(8f, p.HalfWidth), Math.Max(16f, p.Height));
            }
            BuildPropSpatialGridLocked();
        }

        /// <summary>
        /// Computes the inclusive static prop spatial-grid cell range overlapping the world-space AABB
        /// [<paramref name="minX"/>..<paramref name="maxX"/>] x [<paramref name="minY"/>..<paramref name="maxY"/>].
        /// Returns false when no static props can overlap the box.
        /// </summary>
        public bool TryGetPropCellBounds(float minX, float minY, float maxX, float maxY,
            out int c0, out int r0, out int c1, out int r1) =>
            EnsurePropSpatialGrid().TryGetCellBounds(minX, minY, maxX, maxY, out c0, out r0, out c1, out r1);

        /// <summary>
        /// Computes the inclusive static prop spatial-grid cell range overlapping the world-space square
        /// [<paramref name="center"/> - <paramref name="radius"/> .. <paramref name="center"/> + <paramref name="radius"/>].
        /// Because each prop is inserted with its own <see cref="MapPropDef.SpatialExtent"/>, any prop within
        /// <c>prop.SpatialExtent + radius</c> of <paramref name="center"/> is guaranteed to be included.
        /// </summary>
        public bool TryGetPropCellBounds(Vector2 center, float radius,
            out int c0, out int r0, out int c1, out int r1) =>
            EnsurePropSpatialGrid().TryGetCellBounds(
                center.X - radius, center.Y - radius, center.X + radius, center.Y + radius,
                out c0, out r0, out c1, out r1);

        /// <summary>Returns the half-open slice [<paramref name="start"/>, <paramref name="end"/>) into <see cref="PropGridIndices"/> for cell (<paramref name="col"/>, <paramref name="row"/>).</summary>
        public void PropGridCellRange(int col, int row, out int start, out int end)
        {
            var grid = EnsurePropSpatialGrid();
            if ((uint)col >= (uint)grid.Cols || (uint)row >= (uint)grid.Rows)
            {
                start = end = 0;
                return;
            }
            int cell = row * grid.Cols + col;
            start = grid.CellOffsets[cell];
            end = grid.CellOffsets[cell + 1];
        }

        /// <summary>Zero-allocation deduplicated enumerator over static prop indices whose spatial footprints overlap the world-space AABB.</summary>
        public PropIndexEnumerator QueryPropsInBounds(float minX, float minY, float maxX, float maxY)
        {
            var grid = EnsurePropSpatialGrid();
            return grid.TryGetCellBounds(minX, minY, maxX, maxY, out int c0, out int r0, out int c1, out int r1)
                ? new PropIndexEnumerator(grid, c0, r0, c1, r1)
                : default;
        }

        /// <summary>Zero-allocation deduplicated enumerator over static prop indices within <c>prop.SpatialExtent + radius</c> of <paramref name="center"/>.</summary>
        public PropIndexEnumerator QueryPropsInRadius(Vector2 center, float radius) =>
            QueryPropsInBounds(center.X - radius, center.Y - radius, center.X + radius, center.Y + radius);

        internal PropSpatialGrid EnsurePropSpatialGrid()
        {
            var p = props;
            var current = Volatile.Read(ref propSpatialGrid);
            if (current != null && ReferenceEquals(current.SourceProps, p))
                return current;
            return BuildPropSpatialGridLocked();
        }

        PropSpatialGrid BuildPropSpatialGridLocked()
        {
            var src = BaseGrid;
            lock (src.overlayPoolLock)
            {
                var current = Volatile.Read(ref src.propSpatialGrid);
                if (current != null && ReferenceEquals(current.SourceProps, src.props))
                {
                    if (!ReferenceEquals(this, src))
                        Volatile.Write(ref propSpatialGrid, current);
                    return current;
                }
                var built = PropSpatialGrid.Build(src.props);
                Volatile.Write(ref src.propSpatialGrid, built);
                if (!ReferenceEquals(this, src))
                    Volatile.Write(ref propSpatialGrid, built);
                return built;
            }
        }

        internal sealed class PropSpatialGrid
        {
            public static readonly PropSpatialGrid Empty = new PropSpatialGrid(
                Array.Empty<MapPropDef>(), 0f, 0f, 0f, 0f, 0f, 0, 0, Array.Empty<int>(), Array.Empty<int>());

            public readonly MapPropDef[] SourceProps;
            public readonly float MinX;
            public readonly float MinY;
            public readonly float MaxX;
            public readonly float MaxY;
            public readonly float InvCellSize;
            public readonly int Cols;
            public readonly int Rows;
            public readonly int[] CellOffsets;
            public readonly int[] CellIndices;

            PropSpatialGrid(
                MapPropDef[] sourceProps,
                float minX,
                float minY,
                float maxX,
                float maxY,
                float invCellSize,
                int cols,
                int rows,
                int[] cellOffsets,
                int[] cellIndices)
            {
                SourceProps = sourceProps;
                MinX = minX;
                MinY = minY;
                MaxX = maxX;
                MaxY = maxY;
                InvCellSize = invCellSize;
                Cols = cols;
                Rows = rows;
                CellOffsets = cellOffsets;
                CellIndices = cellIndices;
            }

            public static PropSpatialGrid Build(MapPropDef[] sourceProps)
            {
                if (sourceProps == null || sourceProps.Length == 0)
                    return ReferenceEquals(sourceProps, Empty.SourceProps)
                        ? Empty
                        : new PropSpatialGrid(sourceProps ?? Array.Empty<MapPropDef>(), 0f, 0f, 0f, 0f, 0f, 0, 0, Array.Empty<int>(), Array.Empty<int>());

                float minX = float.PositiveInfinity, minY = float.PositiveInfinity;
                float maxX = float.NegativeInfinity, maxY = float.NegativeInfinity;
                bool anyFinite = false;
                for (int i = 0; i < sourceProps.Length; i++)
                {
                    var p = sourceProps[i];
                    if (!Simulation.IsFinite(p.Position)) continue;
                    float ext = MathF.Max(0f, p.SpatialExtent) + PropSpatialExtentPad;
                    float px0 = p.Position.X - ext, px1 = p.Position.X + ext;
                    float py0 = p.Position.Y - ext, py1 = p.Position.Y + ext;
                    if (px0 < minX) minX = px0;
                    if (px1 > maxX) maxX = px1;
                    if (py0 < minY) minY = py0;
                    if (py1 > maxY) maxY = py1;
                    anyFinite = true;
                }
                if (!anyFinite)
                    return new PropSpatialGrid(sourceProps, 0f, 0f, 0f, 0f, 0f, 0, 0, Array.Empty<int>(), Array.Empty<int>());

                float spanX = MathF.Max(1f, maxX - minX);
                float spanY = MathF.Max(1f, maxY - minY);
                float maxSpan = MathF.Max(spanX, spanY);
                float cellSize = PropSpatialCellSize;
                if (maxSpan >= cellSize * (MaxPropSpatialGridDim - 1))
                    cellSize = maxSpan / (MaxPropSpatialGridDim - 1) + 1f;
                float invCellSize = 1f / cellSize;
                int cols = Math.Clamp((int)MathF.Floor(spanX * invCellSize) + 1, 1, MaxPropSpatialGridDim);
                int rows = Math.Clamp((int)MathF.Floor(spanY * invCellSize) + 1, 1, MaxPropSpatialGridDim);
                int cellCount = cols * rows;

                var counts = new int[cellCount];
                for (int i = 0; i < sourceProps.Length; i++)
                {
                    var p = sourceProps[i];
                    if (!Simulation.IsFinite(p.Position)) continue;
                    float ext = MathF.Max(0f, p.SpatialExtent) + PropSpatialExtentPad;
                    int c0 = Math.Clamp((int)MathF.Floor((p.Position.X - ext - minX) * invCellSize), 0, cols - 1);
                    int c1 = Math.Clamp((int)MathF.Floor((p.Position.X + ext - minX) * invCellSize), 0, cols - 1);
                    int r0 = Math.Clamp((int)MathF.Floor((p.Position.Y - ext - minY) * invCellSize), 0, rows - 1);
                    int r1 = Math.Clamp((int)MathF.Floor((p.Position.Y + ext - minY) * invCellSize), 0, rows - 1);
                    for (int r = r0; r <= r1; r++)
                    {
                        int rowBase = r * cols;
                        for (int c = c0; c <= c1; c++)
                            counts[rowBase + c]++;
                    }
                }

                var offsets = new int[cellCount + 1];
                int total = 0;
                for (int k = 0; k < cellCount; k++)
                {
                    int n = counts[k];
                    offsets[k] = total;
                    counts[k] = total;
                    total += n;
                }
                offsets[cellCount] = total;

                var indices = total > 0 ? new int[total] : Array.Empty<int>();
                for (int i = 0; i < sourceProps.Length; i++)
                {
                    var p = sourceProps[i];
                    if (!Simulation.IsFinite(p.Position)) continue;
                    float ext = MathF.Max(0f, p.SpatialExtent) + PropSpatialExtentPad;
                    int c0 = Math.Clamp((int)MathF.Floor((p.Position.X - ext - minX) * invCellSize), 0, cols - 1);
                    int c1 = Math.Clamp((int)MathF.Floor((p.Position.X + ext - minX) * invCellSize), 0, cols - 1);
                    int r0 = Math.Clamp((int)MathF.Floor((p.Position.Y - ext - minY) * invCellSize), 0, rows - 1);
                    int r1 = Math.Clamp((int)MathF.Floor((p.Position.Y + ext - minY) * invCellSize), 0, rows - 1);
                    for (int r = r0; r <= r1; r++)
                    {
                        int rowBase = r * cols;
                        for (int c = c0; c <= c1; c++)
                            indices[counts[rowBase + c]++] = i;
                    }
                }

                return new PropSpatialGrid(sourceProps, minX, minY, maxX, maxY, invCellSize, cols, rows, offsets, indices);
            }

            public bool TryGetCellBounds(float minX, float minY, float maxX, float maxY,
                out int c0, out int r0, out int c1, out int r1)
            {
                if (Cols == 0 || !(minX <= maxX) || !(minY <= maxY)
                    || maxX < MinX || minX > MaxX || maxY < MinY || minY > MaxY)
                {
                    c0 = r0 = 0;
                    c1 = r1 = -1;
                    return false;
                }
                float x0 = MathF.Max(minX, MinX);
                float x1 = MathF.Min(maxX, MaxX);
                float y0 = MathF.Max(minY, MinY);
                float y1 = MathF.Min(maxY, MaxY);
                c0 = Math.Clamp((int)MathF.Floor((x0 - MinX) * InvCellSize), 0, Cols - 1);
                c1 = Math.Clamp((int)MathF.Floor((x1 - MinX) * InvCellSize), 0, Cols - 1);
                r0 = Math.Clamp((int)MathF.Floor((y0 - MinY) * InvCellSize), 0, Rows - 1);
                r1 = Math.Clamp((int)MathF.Floor((y1 - MinY) * InvCellSize), 0, Rows - 1);
                return c0 <= c1 && r0 <= r1;
            }
        }

        /// <summary>Stack-only deduplicating enumerator over static prop indices from the CSR spatial grid.</summary>
        public ref struct PropIndexEnumerator
        {
            readonly int[] cellOffsets;
            readonly int[] cellIndices;
            readonly int cols;
            readonly int c0;
            readonly int c1;
            readonly int r1;
            readonly bool multiCell;
            int row;
            int idx;
            int end;
            int current;
            ulong seen0, seen1, seen2, seen3, seen4, seen5, seen6, seen7;

            internal PropIndexEnumerator(PropSpatialGrid grid, int c0, int r0, int c1, int r1)
            {
                cellOffsets = grid.CellOffsets;
                cellIndices = grid.CellIndices;
                cols = grid.Cols;
                this.c0 = c0;
                this.c1 = c1;
                this.r1 = r1;
                multiCell = c0 != c1 || r0 != r1;
                row = r0;
                int rowBase = r0 * cols;
                idx = cellOffsets[rowBase + c0];
                end = cellOffsets[rowBase + c1 + 1];
                current = -1;
                seen0 = seen1 = seen2 = seen3 = seen4 = seen5 = seen6 = seen7 = 0UL;
            }

            public readonly PropIndexEnumerator GetEnumerator() => this;

            public readonly int Current => current;

            public bool MoveNext()
            {
                if (!multiCell)
                {
                    if (idx < end)
                    {
                        current = cellIndices[idx++];
                        return true;
                    }
                    return false;
                }
                return MoveNextMultiCell();
            }

            bool MoveNextMultiCell()
            {
                while (true)
                {
                    while (idx < end)
                    {
                        int propIdx = cellIndices[idx++];
                        if (MarkSeen(propIdx))
                        {
                            current = propIdx;
                            return true;
                        }
                    }
                    row++;
                    if (row > r1) return false;
                    int rowBase = row * cols;
                    idx = cellOffsets[rowBase + c0];
                    end = cellOffsets[rowBase + c1 + 1];
                }
            }

            bool MarkSeen(int propIdx)
            {
                ulong bit = 1UL << (propIdx & 63);
                switch (propIdx >> 6)
                {
                    case 0: if ((seen0 & bit) != 0UL) return false; seen0 |= bit; return true;
                    case 1: if ((seen1 & bit) != 0UL) return false; seen1 |= bit; return true;
                    case 2: if ((seen2 & bit) != 0UL) return false; seen2 |= bit; return true;
                    case 3: if ((seen3 & bit) != 0UL) return false; seen3 |= bit; return true;
                    case 4: if ((seen4 & bit) != 0UL) return false; seen4 |= bit; return true;
                    case 5: if ((seen5 & bit) != 0UL) return false; seen5 |= bit; return true;
                    case 6: if ((seen6 & bit) != 0UL) return false; seen6 |= bit; return true;
                    case 7: if ((seen7 & bit) != 0UL) return false; seen7 |= bit; return true;
                    default: return true;
                }
            }
        }


        public bool HasSnowZone => IsLoaded && ZoneSnow < zoneBounds.Length && zoneBounds[ZoneSnow].Valid;

        public bool TryGetZoneWalkBounds(byte zoneId, out Vector2 min, out Vector2 max)
        {
            if (zoneId == ZoneMansion && mansionSubGrid != null)
                return mansionSubGrid.TryGetZoneWalkBounds(zoneId, out min, out max);
            if (IsLoaded && zoneId < zoneBounds.Length && zoneBounds[zoneId].Valid)
            {
                min = zoneBounds[zoneId].WorldMin;
                max = zoneBounds[zoneId].WorldMax;
                return true;
            }
            min = default;
            max = default;
            return false;
        }

        public ushort ComponentId(float x, float y)
        {
            if (!IsLoaded) return 1;
            if (TryGetMansionSubGrid(x, y, out var mSub)) return mSub.ComponentId(x, y);
            if (HasSnowZone && TryGetShiftedSnowOffsetX(x, y, out float dx)) x += dx;
            int idx = CellIndex(x, y);
            return idx >= 0 ? componentIds[idx] : (ushort)0;
        }

        internal byte CellStepMask(int cellIndex) => stepMask[cellIndex];


        public int CellIndex(float x, float y)
        {
            if (!IsLoaded) return -1;
            int col = (int)MathF.Floor((x - OriginX) / Cell);
            int row = (int)MathF.Floor((y - OriginY) / Cell);
            if (col < 0 || row < 0 || col >= Width || row >= Height) return -1;
            return row * Width + col;
        }

        public void CellOf(float x, float y, out int col, out int row)
        {
            if (!IsLoaded) { col = 0; row = 0; return; }
            col = (int)MathF.Floor((x - OriginX) / Cell);
            row = (int)MathF.Floor((y - OriginY) / Cell);
        }

        public Vector2 CellCenter(int col, int row) =>
            new Vector2(OriginX + (col + 0.5f) * Cell, OriginY + (row + 0.5f) * Cell);

        bool IsCellFlagTraversable(int idx) =>
            (flags[idx] & NavWalkable) != 0 && (flags[idx] & NavTree) == 0;

        public bool IsCellTraversable(int col, int row) =>
            IsLoaded && col >= 0 && row >= 0 && col < Width && row < Height && IsCellFlagTraversable(row * Width + col);

        public float CellCenterHeight(int col, int row) =>
            (uint)col < (uint)Width && (uint)row < (uint)Height && cellHeights.Length == Width * Height
                ? cellHeights[row * Width + col]
                : GroundHeight(OriginX + (col + 0.5f) * Cell, OriginY + (row + 0.5f) * Cell);

        // O(1) lookup against precomputed neighbor step bitmasks.
        public bool CanStepCells(int fromCol, int fromRow, int toCol, int toRow)
        {
            if (!IsLoaded) return true;
            if (fromCol < 0 || fromRow < 0 || fromCol >= Width || fromRow >= Height) return false;
            int dc = toCol - fromCol;
            int dr = toRow - fromRow;
            if (Math.Abs(dc) > 1 || Math.Abs(dr) > 1) return false;
            int idx = fromRow * Width + fromCol;
            if (dc == 0 && dr == 0) return IsCellFlagTraversable(idx) && zones[idx] != ZoneOutside;
            byte bit = DirBitByOffset[(dc + 1) * 3 + (dr + 1)];
            return (stepMask[idx] & bit) != 0;
        }

        bool ComputeCanStepCells(int fromCol, int fromRow, int toCol, int toRow)
        {
            if (!IsCellTraversable(fromCol, fromRow) || !IsCellTraversable(toCol, toRow)) return false;
            int dc = toCol - fromCol;
            int dr = toRow - fromRow;
            if (Math.Abs(dc) > 1 || Math.Abs(dr) > 1) return false;

            byte fromZone = zones[fromRow * Width + fromCol];
            byte toZone = zones[toRow * Width + toCol];
            if (fromZone == ZoneOutside || fromZone != toZone) return false;
            if (dc == 0 && dr == 0) return true;

            float hFrom = CellCenterHeight(fromCol, fromRow);
            if (dc == 0 || dr == 0)
                return MathF.Abs(CellCenterHeight(toCol, toRow) - hFrom) <= MaxStepHeight;

            if (!IsCellTraversable(fromCol + dc, fromRow) || !IsCellTraversable(fromCol, fromRow + dr)) return false;
            if (zones[fromRow * Width + (fromCol + dc)] != fromZone || zones[(fromRow + dr) * Width + fromCol] != fromZone) return false;

            float hSideX = CellCenterHeight(fromCol + dc, fromRow);
            float hSideY = CellCenterHeight(fromCol, fromRow + dr);
            float hTo = CellCenterHeight(toCol, toRow);
            return MathF.Abs(hSideX - hFrom) <= MaxStepHeight
                && MathF.Abs(hSideY - hFrom) <= MaxStepHeight
                && MathF.Abs(hTo - hSideX) <= MaxStepHeight
                && MathF.Abs(hTo - hSideY) <= MaxStepHeight;
        }

        public bool IsTraversable(float x, float y)
        {
            if (!IsLoaded) return true;
            if (TryGetMansionSubGrid(x, y, out var mSub)) return mSub.IsTraversable(x, y);
            if (HasSnowZone && TryGetShiftedSnowOffsetX(x, y, out float dx)) x += dx;
            int idx = CellIndex(x, y);
            return idx >= 0 && IsCellFlagTraversable(idx);
        }

        public bool IsWalkablePoint(float x, float y) => IsTraversableInZone(x, y, ZoneOutside);

        public bool IsRoadPoint(float x, float y)
        {
            if (!IsLoaded) return false;
            if (TryGetMansionSubGrid(x, y, out var mSub)) return mSub.IsRoadPoint(x, y);
            if (HasSnowZone && TryGetShiftedSnowOffsetX(x, y, out float dx)) x += dx;
            int idx = CellIndex(x, y);
            return idx >= 0 && (flags[idx] & NavRoad) != 0;
        }

        public bool IsTraversableInZone(float x, float y, byte requiredZone) =>
            IsPointTraversableInMode(x, y, requiredZone, forDash: false);

        public Vector2 ClampPointInCell(int col, int row, Vector2 pos) =>
            ClampPointInCellMode(col, row, pos, forDash: false);

        Vector2 ClampPointInCellMode(int col, int row, Vector2 pos, bool forDash)
        {
            if (!IsLoaded) return pos;
            const float EdgeEps = 1e-3f;
            float cx0 = OriginX + col * Cell;
            float cy0 = OriginY + row * Cell;
            float cx1 = cx0 + Cell;
            float cy1 = cy0 + Cell;
            float m = WallMargin;
            byte mask = (forDash ? dashStepMask : stepMask)[row * Width + col];

            float xMin = (mask & (1 << 1)) != 0 ? cx0 + EdgeEps : cx0 + m;
            float xMax = (mask & (1 << 0)) != 0 ? cx1 - EdgeEps : cx1 - m;
            float yMin = (mask & (1 << 3)) != 0 ? cy0 + EdgeEps : cy0 + m;
            float yMax = (mask & (1 << 2)) != 0 ? cy1 - EdgeEps : cy1 - m;

            float x = Math.Clamp(pos.X, xMin, xMax);
            float y = Math.Clamp(pos.Y, yMin, yMax);
            float pushRadius = m + 0.02f;
            float pushRadiusSq = pushRadius * pushRadius;
            var center = CellCenter(col, row);

            if ((mask & (1 << 7)) == 0) PushCorner(ref x, ref y, cx0, cy0, center, pushRadius, pushRadiusSq);
            if ((mask & (1 << 5)) == 0) PushCorner(ref x, ref y, cx1, cy0, center, pushRadius, pushRadiusSq);
            if ((mask & (1 << 6)) == 0) PushCorner(ref x, ref y, cx0, cy1, center, pushRadius, pushRadiusSq);
            if ((mask & (1 << 4)) == 0) PushCorner(ref x, ref y, cx1, cy1, center, pushRadius, pushRadiusSq);

            return new Vector2(Math.Clamp(x, xMin, xMax), Math.Clamp(y, yMin, yMax));
        }

        static void PushCorner(ref float x, ref float y, float vx, float vy, Vector2 center, float pushRadius, float pushRadiusSq)
        {
            float dx = x - vx, dy = y - vy;
            float d2 = dx * dx + dy * dy;
            if (d2 >= pushRadiusSq) return;
            if (d2 < 1e-6f) { dx = center.X - vx; dy = center.Y - vy; d2 = dx * dx + dy * dy; }
            float inv = pushRadius / MathF.Sqrt(d2);
            x = vx + dx * inv;
            y = vy + dy * inv;
        }

        public Vector2 NearestFree(Vector2 pos, byte requiredZone = ZoneOutside, ushort requiredComponent = 0)
        {
            if (mansionSubGrid != null && (requiredZone == ZoneMansion || (requiredZone == ZoneOutside && IsInsideMansionBounds(pos.X, pos.Y, 512f))))
                return mansionSubGrid.NearestFree(pos, requiredZone, requiredComponent);
            return FindNearestCell(pos, requiredComponent: requiredComponent, requiredZone: requiredZone);
        }

        internal void ResolveZoneAndComponent(Vector2 pos, out byte zone, out ushort component)
        {
            if (!IsLoaded || !Simulation.IsFinite(pos)) { zone = ZoneOutside; component = 0; return; }
            zone = ZoneId(pos.X, pos.Y);
            if (zone == ZoneOutside) { pos = NearestFree(pos, ZoneOutside); zone = ZoneId(pos.X, pos.Y); }
            component = ComponentId(pos.X, pos.Y);
            if (component == 0 && zone != ZoneOutside)
            {
                pos = NearestFree(pos, zone);
                component = ComponentId(pos.X, pos.Y);
            }
        }

        public Vector2 NearestFreeInComponent(Vector2 pos, ushort requiredComponent, byte fallbackZone = ZoneOutside)
        {
            if (!IsLoaded) return pos;
            if (mansionSubGrid != null && (fallbackZone == ZoneMansion || IsInsideMansionBounds(pos.X, pos.Y, 512f)))
                return mansionSubGrid.NearestFreeInComponent(pos, requiredComponent, fallbackZone);
            if (requiredComponent > 0 && requiredComponent < compBounds.Length && compBounds[requiredComponent].Valid)
                return FindNearestCell(pos, requiredComponent: requiredComponent, requiredZone: fallbackZone);
            return NearestFree(pos, fallbackZone);
        }

        public bool IsExterior(float x, float y, byte zone)
        {
            if (zone == ZoneMansion && mansionSubGrid != null)
                return mansionSubGrid.IsExterior(x, y, zone);
            if (!IsLoaded || zone == ZoneOutside || zone >= zoneBounds.Length || !zoneBounds[zone].Valid)
                return false;
            if (zone == ZoneSnow && TryGetShiftedSnowOffsetX(x, y, out float dx)) x += dx;
            int idx = CellIndex(x, y);
            if (idx < 0) return true;
            return (exteriorMask[idx] & (1 << zone)) != 0;
        }

        public Vector2 ResolveMoveGoal(Vector2 start, Vector2 desired, ushort requiredComponent, byte zone, out bool isExterior)
        {
            isExterior = false;
            if (!IsLoaded) return desired;
            if (mansionSubGrid != null && (zone == ZoneMansion || IsInsideMansionBounds(start.X, start.Y, 512f)))
                return mansionSubGrid.ResolveMoveGoal(start, desired, requiredComponent, zone, out isExterior);
            if (HasSnowZone && TryGetShiftedSnowOffsetX(start.X, start.Y, out float dx))
            {
                var shifted = ResolveMoveGoal(
                    new Vector2(start.X + dx, start.Y),
                    new Vector2(desired.X + dx, desired.Y),
                    requiredComponent, zone, out isExterior);
                return new Vector2(shifted.X - dx, shifted.Y);
            }
            if (IsTraversableInZone(desired.X, desired.Y, zone)
                && (requiredComponent == 0 || ComponentId(desired.X, desired.Y) == requiredComponent))
                return desired;
            if (zone != ZoneOutside && IsExterior(desired.X, desired.Y, zone))
            {
                isExterior = true;
                return RayToBoundary(start, desired, requiredComponent, zone);
            }
            return requiredComponent != 0
                ? NearestFreeInComponent(desired, requiredComponent, zone)
                : NearestFree(desired, zone);
        }

        Vector2 RayToBoundary(Vector2 start, Vector2 goal, ushort requiredComponent, byte zone)
        {
            double ddx = (double)goal.X - start.X;
            double ddy = (double)goal.Y - start.Y;
            double totalDistD = Math.Sqrt(ddx * ddx + ddy * ddy);
            if (!double.IsFinite(totalDistD) || totalDistD <= 1e-4) return start;

            float dirX = (float)(ddx / totalDistD);
            float dirY = (float)(ddy / totalDistD);

            CellBounds bounds = requiredComponent > 0 && requiredComponent < compBounds.Length && compBounds[requiredComponent].Valid
                ? compBounds[requiredComponent]
                : zoneBounds[zone];
            if (!bounds.Valid) return start;

            float tx = dirX > 1e-6f ? (bounds.WorldMax.X + Cell - start.X) / dirX
                : (dirX < -1e-6f ? (bounds.WorldMin.X - Cell - start.X) / dirX : float.PositiveInfinity);
            float ty = dirY > 1e-6f ? (bounds.WorldMax.Y + Cell - start.Y) / dirY
                : (dirY < -1e-6f ? (bounds.WorldMin.Y - Cell - start.Y) / dirY : float.PositiveInfinity);
            float maxDist = MathF.Min((float)Math.Min(totalDistD, (double)float.MaxValue), MathF.Max(0f, MathF.Min(tx, ty)));

            CellOf(start.X, start.Y, out int col, out int row);
            if (col < 0 || row < 0 || col >= Width || row >= Height) return start;

            int stepX = dirX > 1e-6f ? 1 : (dirX < -1e-6f ? -1 : 0);
            int stepY = dirY > 1e-6f ? 1 : (dirY < -1e-6f ? -1 : 0);

            float tMaxX = stepX > 0 ? MathF.Max(0f, (OriginX + (col + 1) * Cell - start.X) / dirX)
                : (stepX < 0 ? MathF.Max(0f, (OriginX + col * Cell - start.X) / dirX) : float.PositiveInfinity);
            float tDeltaX = stepX != 0 ? MathF.Abs(Cell / dirX) : float.PositiveInfinity;

            float tMaxY = stepY > 0 ? MathF.Max(0f, (OriginY + (row + 1) * Cell - start.Y) / dirY)
                : (stepY < 0 ? MathF.Max(0f, (OriginY + row * Cell - start.Y) / dirY) : float.PositiveInfinity);
            float tDeltaY = stepY != 0 ? MathF.Abs(Cell / dirY) : float.PositiveInfinity;

            ushort extBit = (ushort)(1 << zone);
            int lastCol = col, lastRow = row;
            float lastTExit = 0f;

            for (int iter = 0; iter < Width + Height + 4; iter++)
            {
                float tNext = MathF.Min(tMaxX, tMaxY);
                float tCellExit = MathF.Min(tNext, maxDist);
                int idx = row * Width + col;
                if (requiredComponent != 0 ? componentIds[idx] == requiredComponent : (IsCellFlagTraversable(idx) && zones[idx] == zone))
                {
                    lastCol = col;
                    lastRow = row;
                    lastTExit = tCellExit;
                }
                if (tNext >= maxDist) break;

                if (tMaxX <= tMaxY)
                {
                    tMaxX += tDeltaX;
                    col += stepX;
                }
                else
                {
                    tMaxY += tDeltaY;
                    row += stepY;
                }

                if (col < 0 || row < 0 || col >= Width || row >= Height) break;
                if ((exteriorMask[row * Width + col] & extBit) != 0) break;
            }

            return ClampPointInCell(lastCol, lastRow, new Vector2(start.X + dirX * lastTExit, start.Y + dirY * lastTExit));
        }

        // AABB-projected O(R) perimeter search so far/unreachable clicks never scan O(R^3) grids.
        Vector2 FindNearestCell(Vector2 pos, ushort requiredComponent, byte requiredZone)
        {
            if (!IsLoaded || !Simulation.IsFinite(pos)) return pos;
            if (HasSnowZone && TryGetShiftedSnowOffsetX(pos.X, pos.Y, out float dx))
            {
                var shifted = FindNearestCell(new Vector2(pos.X + dx, pos.Y), requiredComponent, requiredZone);
                return new Vector2(shifted.X - dx, shifted.Y);
            }
            if (IsTraversableInZone(pos.X, pos.Y, requiredZone))
            {
                if (requiredComponent == 0 || ComponentId(pos.X, pos.Y) == requiredComponent)
                    return pos;
            }
            if (requiredComponent != 0 && (requiredComponent >= compBounds.Length || !compBounds[requiredComponent].Valid))
                return FindNearestCell(pos, 0, requiredZone);

            CellOf(pos.X, pos.Y, out int rawCol, out int rawRow);
            if (rawCol >= 0 && rawRow >= 0 && rawCol < Width && rawRow < Height && CellMatches(rawCol, rawRow))
                return ClampPointInCell(rawCol, rawRow, pos);

            CellBounds bounds;
            if (requiredComponent > 0 && requiredComponent < compBounds.Length && compBounds[requiredComponent].Valid)
                bounds = compBounds[requiredComponent];
            else if (requiredZone != ZoneOutside && requiredZone < zoneBounds.Length && zoneBounds[requiredZone].Valid)
                bounds = zoneBounds[requiredZone];
            else
                bounds = allWalkBounds;

            if (!bounds.Valid)
            {
                if (requiredComponent != 0) return FindNearestCell(pos, 0, requiredZone);
                return requiredZone != ZoneOutside ? FindNearestCell(pos, 0, ZoneOutside) : pos;
            }

            Vector2 q = Vector2.Clamp(pos, bounds.WorldMin, bounds.WorldMax);
            float baseDistSq = Vector2.DistanceSquared(pos, q);
            CellOf(q.X, q.Y, out int qCol, out int qRow);
            int centerCol = Math.Clamp(qCol, bounds.MinCol, bounds.MaxCol);
            int centerRow = Math.Clamp(qRow, bounds.MinRow, bounds.MaxRow);

            int maxRing = Math.Max(
                Math.Max(centerCol - bounds.MinCol, bounds.MaxCol - centerCol),
                Math.Max(centerRow - bounds.MinRow, bounds.MaxRow - centerRow));

            bool found = false;
            float bestDistSq = float.MaxValue;
            Vector2 best = pos;

            for (int ring = 0; ring <= maxRing; ring++)
            {
                if (found && ring >= 2)
                {
                    float minOffset = (ring - 1) * Cell;
                    if (baseDistSq + minOffset * minOffset >= bestDistSq) break;
                }

                if (ring == 0)
                {
                    ConsiderCell(centerCol, centerRow);
                    continue;
                }

                int cMin = Math.Max(bounds.MinCol, centerCol - ring);
                int cMax = Math.Min(bounds.MaxCol, centerCol + ring);
                int rowTop = centerRow - ring;
                int rowBot = centerRow + ring;
                if (rowTop >= bounds.MinRow && rowTop <= bounds.MaxRow)
                    for (int c = cMin; c <= cMax; c++) ConsiderCell(c, rowTop);
                if (rowBot >= bounds.MinRow && rowBot <= bounds.MaxRow)
                    for (int c = cMin; c <= cMax; c++) ConsiderCell(c, rowBot);

                int rMidMin = Math.Max(bounds.MinRow, centerRow - ring + 1);
                int rMidMax = Math.Min(bounds.MaxRow, centerRow + ring - 1);
                int colLeft = centerCol - ring;
                int colRight = centerCol + ring;
                if (colLeft >= bounds.MinCol && colLeft <= bounds.MaxCol)
                    for (int r = rMidMin; r <= rMidMax; r++) ConsiderCell(colLeft, r);
                if (colRight >= bounds.MinCol && colRight <= bounds.MaxCol)
                    for (int r = rMidMin; r <= rMidMax; r++) ConsiderCell(colRight, r);
            }

            if (found) return best;
            if (requiredComponent != 0) return FindNearestCell(pos, 0, requiredZone);
            return requiredZone != ZoneOutside ? FindNearestCell(pos, 0, ZoneOutside) : pos;

            bool CellMatches(int c, int r)
            {
                int idx = r * Width + c;
                if (!IsCellFlagTraversable(idx)) return false;
                byte z = zones[idx];
                if (z == ZoneOutside) return false;
                if (requiredZone != ZoneOutside && z != requiredZone) return false;
                return requiredComponent == 0 || componentIds[idx] == requiredComponent;
            }

            void ConsiderCell(int c, int r)
            {
                if (!CellMatches(c, r)) return;
                float cx0 = OriginX + c * Cell, cy0 = OriginY + r * Cell;
                float dx = pos.X < cx0 ? cx0 - pos.X : (pos.X > cx0 + Cell ? pos.X - (cx0 + Cell) : 0f);
                float dy = pos.Y < cy0 ? cy0 - pos.Y : (pos.Y > cy0 + Cell ? pos.Y - (cy0 + Cell) : 0f);
                if (dx * dx + dy * dy >= bestDistSq) return;
                var cand = ClampPointInCell(c, r, pos);
                float gap = Vector2.DistanceSquared(cand, pos);
                if (gap < bestDistSq)
                {
                    found = true;
                    bestDistSq = gap;
                    best = cand;
                }
            }
        }

        public bool TraceSegment(Vector2 from, Vector2 to, out Vector2 lastFree) =>
            TraceSegmentCore(from, to, WallMargin - 0.02f, 0f, forDash: false, out lastFree);

        internal bool LineFreeForPath(Vector2 from, Vector2 to) =>
            TraceSegmentCore(from, to, WallMargin - 1e-3f, 0.35f, forDash: false, out _);

        public bool LineFree(Vector2 from, Vector2 to) => TraceSegment(from, to, out _);

        bool TraceSegmentCore(Vector2 from, Vector2 to, float wallMargin, float cornerBuffer, bool forDash, out Vector2 lastFree) =>
            TraceSegmentCore(from, to, wallMargin, cornerBuffer, forDash, computeNormal: false, out lastFree, out _);

        bool TraceSegmentCore(Vector2 from, Vector2 to, float wallMargin, float cornerBuffer, bool forDash, bool computeNormal, out Vector2 lastFree, out Vector2 hitNormal)
        {
            hitNormal = default;
            if (!Simulation.IsFinite(from) || !Simulation.IsFinite(to)) { lastFree = from; return false; }
            if (!IsLoaded) { lastFree = to; return true; }
            if (TryGetMansionSubGrid(from.X, from.Y, out var mSub))
                return mSub.TraceSegmentCore(from, to, wallMargin, cornerBuffer, forDash, computeNormal, out lastFree, out hitNormal);
            if (HasSnowZone && TryGetShiftedSnowOffsetX(from.X, from.Y, out float dx))
            {
                bool okShifted = TraceSegmentCore(
                    new Vector2(from.X + dx, from.Y),
                    new Vector2(to.X + dx, to.Y),
                    wallMargin, cornerBuffer, forDash, computeNormal, out var shiftedLast, out hitNormal);
                lastFree = new Vector2(shiftedLast.X - dx, shiftedLast.Y);
                return okShifted;
            }
            Vector2 fallbackNormal = default;
            if (computeNormal)
            {
                var rawDelta = to - from;
                fallbackNormal = rawDelta.LengthSquared() > 1e-8f ? -Vector2.Normalize(rawDelta) : Vector2.UnitX;
            }
            if (!IsPointTraversableInMode(from.X, from.Y, ZoneOutside, forDash))
            {
                CellOf(from.X, from.Y, out int fc, out int fr);
                if (IsCellTraversableInMode(fc, fr, forDash))
                {
                    from = ClampPointInCellMode(fc, fr, from, forDash);
                    if (!IsPointTraversableInMode(from.X, from.Y, ZoneOutside, forDash))
                    {
                        lastFree = from;
                        hitNormal = fallbackNormal;
                        return false;
                    }
                }
                else
                {
                    lastFree = from;
                    hitNormal = fallbackNormal;
                    return false;
                }
            }
            if (!TryClipSegmentToBox(from, to, OriginX - Cell, OriginY - Cell,
                OriginX + (Width + 1) * Cell, OriginY + (Height + 1) * Cell, out _, out to))
            {
                lastFree = from;
                hitNormal = fallbackNormal;
                return false;
            }

            CellOf(from.X, from.Y, out int col, out int row);
            CellOf(to.X, to.Y, out int endCol, out int endRow);
            Vector2 delta = to - from;
            float distSq = delta.LengthSquared();
            if (distSq <= 1e-8f)
            {
                bool ok = ((col == endCol && row == endRow) || CanStepCellsInMode(col, row, endCol, endRow, forDash))
                    && IsPointTraversableInMode(to.X, to.Y, ZoneOutside, forDash);
                lastFree = ok ? to : from;
                if (!ok) hitNormal = fallbackNormal;
                return ok;
            }

            float backoffT = MathF.Min(0.5f, 0.005f / MathF.Sqrt(distSq));
            int stepX = delta.X > 1e-7f ? 1 : (delta.X < -1e-7f ? -1 : 0);
            int stepY = delta.Y > 1e-7f ? 1 : (delta.Y < -1e-7f ? -1 : 0);

            float tMaxX = stepX > 0 ? MathF.Max(0f, (OriginX + (col + 1) * Cell - from.X) / delta.X)
                : (stepX < 0 ? MathF.Max(0f, (OriginX + col * Cell - from.X) / delta.X) : float.PositiveInfinity);
            float tDeltaX = stepX != 0 ? MathF.Abs(Cell / delta.X) : float.PositiveInfinity;
            float tMaxY = stepY > 0 ? MathF.Max(0f, (OriginY + (row + 1) * Cell - from.Y) / delta.Y)
                : (stepY < 0 ? MathF.Max(0f, (OriginY + row * Cell - from.Y) / delta.Y) : float.PositiveInfinity);
            float tDeltaY = stepY != 0 ? MathF.Abs(Cell / delta.Y) : float.PositiveInfinity;

            byte[] activeMask = forDash ? dashStepMask : stepMask;
            float tEnter = 0f;
            int maxIters = Math.Abs(endCol - col) + Math.Abs(endRow - row) + 8;
            for (int iter = 0; iter < maxIters; iter++)
            {
                bool inEndCell = col == endCol && row == endRow;
                float tNext = MathF.Min(tMaxX, tMaxY);
                float tExit = inEndCell ? 1f : MathF.Min(1f, tNext);
                byte mask = activeMask[row * Width + col];

                if (mask != 0xFF && TryClipSegmentInCell(
                    col, row, mask, from, to, delta, distSq, tEnter, tExit, inEndCell, wallMargin, cornerBuffer, computeNormal, out float hitT, out var cellNormal))
                {
                    lastFree = SafePointAlong(from, delta, tEnter, hitT, backoffT, forDash);
                    if (computeNormal)
                        hitNormal = cellNormal.LengthSquared() > 1e-6f ? Vector2.Normalize(cellNormal) : fallbackNormal;
                    return false;
                }
                if (inEndCell)
                {
                    if (IsPointTraversableInMode(to.X, to.Y, ZoneOutside, forDash)) { lastFree = to; return true; }
                    lastFree = SafePointAlong(from, delta, tEnter, 1f, backoffT, forDash);
                    hitNormal = fallbackNormal;
                    return false;
                }
                if (tNext >= 1f)
                {
                    if (CanStepCellsInMode(col, row, endCol, endRow, forDash) && IsPointTraversableInMode(to.X, to.Y, ZoneOutside, forDash))
                    { lastFree = to; return true; }
                    lastFree = SafePointAlong(from, delta, tEnter, 1f, backoffT, forDash);
                    hitNormal = fallbackNormal;
                    return false;
                }

                int nextCol = col, nextRow = row;
                if (stepX != 0 && stepY != 0 && MathF.Abs(tMaxX - tMaxY) <= 1e-6f)
                {
                    nextCol += stepX; nextRow += stepY; tMaxX += tDeltaX; tMaxY += tDeltaY;
                }
                else if (stepX != 0 && (stepY == 0 || tMaxX <= tMaxY))
                {
                    nextCol += stepX; tMaxX += tDeltaX;
                }
                else
                {
                    nextRow += stepY; tMaxY += tDeltaY;
                }

                if (!CanStepCellsInMode(col, row, nextCol, nextRow, forDash))
                {
                    lastFree = SafePointAlong(from, delta, tEnter, tNext, backoffT, forDash);
                    if (computeNormal)
                    {
                        var stepNorm = new Vector2(col - nextCol, row - nextRow);
                        hitNormal = stepNorm.LengthSquared() > 1e-6f ? Vector2.Normalize(stepNorm) : fallbackNormal;
                    }
                    return false;
                }
                col = nextCol; row = nextRow; tEnter = tNext;
            }

            lastFree = SafePointAlong(from, delta, tEnter, tEnter, backoffT, forDash);
            hitNormal = fallbackNormal;
            return false;
        }

        bool TryClipSegmentInCell(
            int col, int row, byte mask, Vector2 from, Vector2 to, Vector2 delta, float distSq,
            float tEnter, float tExit, bool inEndCell, float wallMargin, float cornerBuffer, bool computeNormal, out float hitT, out Vector2 normal)
        {
            float cx0 = OriginX + col * Cell, cy0 = OriginY + row * Cell;
            float cx1 = cx0 + Cell, cy1 = cy0 + Cell;
            float xEnter = from.X + delta.X * tEnter, yEnter = from.Y + delta.Y * tEnter;
            float xExit = from.X + delta.X * tExit, yExit = from.Y + delta.Y * tExit;
            bool clipped = false;
            float bestT = float.PositiveInfinity;
            Vector2 bestNormal = default;

            if ((mask & (1 << 1)) == 0)
                ClipSlab(from.X, delta.X, xEnter, xExit, cx0 + SlabMargin(wallMargin, cornerBuffer, xEnter - cx0, inEndCell, to.X - cx0), true, tEnter, tExit, computeNormal, Vector2.UnitX, ref clipped, ref bestT, ref bestNormal);
            if ((mask & (1 << 0)) == 0)
                ClipSlab(from.X, delta.X, xEnter, xExit, cx1 - SlabMargin(wallMargin, cornerBuffer, cx1 - xEnter, inEndCell, cx1 - to.X), false, tEnter, tExit, computeNormal, -Vector2.UnitX, ref clipped, ref bestT, ref bestNormal);
            if ((mask & (1 << 3)) == 0)
                ClipSlab(from.Y, delta.Y, yEnter, yExit, cy0 + SlabMargin(wallMargin, cornerBuffer, yEnter - cy0, inEndCell, to.Y - cy0), true, tEnter, tExit, computeNormal, Vector2.UnitY, ref clipped, ref bestT, ref bestNormal);
            if ((mask & (1 << 2)) == 0)
                ClipSlab(from.Y, delta.Y, yEnter, yExit, cy1 - SlabMargin(wallMargin, cornerBuffer, cy1 - yEnter, inEndCell, cy1 - to.Y), false, tEnter, tExit, computeNormal, -Vector2.UnitY, ref clipped, ref bestT, ref bestNormal);

            if ((mask & 0x8A) == 0x0A)
                ClipCorner(cx0, cy0, wallMargin, cornerBuffer, from, to, delta, distSq, tEnter, tExit, computeNormal, ref clipped, ref bestT, ref bestNormal);
            if ((mask & 0x29) == 0x09)
                ClipCorner(cx1, cy0, wallMargin, cornerBuffer, from, to, delta, distSq, tEnter, tExit, computeNormal, ref clipped, ref bestT, ref bestNormal);
            if ((mask & 0x46) == 0x06)
                ClipCorner(cx0, cy1, wallMargin, cornerBuffer, from, to, delta, distSq, tEnter, tExit, computeNormal, ref clipped, ref bestT, ref bestNormal);
            if ((mask & 0x15) == 0x05)
                ClipCorner(cx1, cy1, wallMargin, cornerBuffer, from, to, delta, distSq, tEnter, tExit, computeNormal, ref clipped, ref bestT, ref bestNormal);

            hitT = bestT;
            normal = bestNormal;
            return clipped;
        }

        float SlabMargin(float wallMargin, float cornerBuffer, float enterClearance, bool inEndCell, float endClearance)
        {
            if (cornerBuffer <= 0f) return wallMargin;
            float minBase = WallMargin - 0.02f;
            float m = wallMargin;
            if (enterClearance >= minBase && enterClearance < m) m = MathF.Max(minBase, enterClearance - 1e-4f);
            if (inEndCell && endClearance >= minBase && endClearance < m) m = MathF.Max(minBase, endClearance - 1e-4f);
            return m;
        }

        static void RecordClipHit(float t, Vector2 n, bool computeNormal, ref bool clipped, ref float bestT, ref Vector2 bestNormal)
        {
            if (!computeNormal)
            {
                clipped = true;
                if (t < bestT) bestT = t;
                return;
            }
            if (!clipped || t < bestT - 1e-5f)
            {
                clipped = true;
                bestT = t;
                bestNormal = n;
            }
            else if (MathF.Abs(t - bestT) <= 1e-5f)
            {
                bestNormal += n;
            }
        }

        static void ClipSlab(float fromCoord, float deltaCoord, float enterCoord, float exitCoord,
            float bound, bool isMin, float tEnter, float tExit, bool computeNormal, Vector2 n,
            ref bool clipped, ref float bestT, ref Vector2 bestNormal)
        {
            if (isMin ? enterCoord < bound : enterCoord > bound)
            {
                RecordClipHit(tEnter, n, computeNormal, ref clipped, ref bestT, ref bestNormal);
                return;
            }
            bool crosses = isMin ? (deltaCoord < -1e-9f && exitCoord < bound) : (deltaCoord > 1e-9f && exitCoord > bound);
            if (crosses)
            {
                float t = Math.Clamp((bound - fromCoord) / deltaCoord, tEnter, tExit);
                RecordClipHit(t, n, computeNormal, ref clipped, ref bestT, ref bestNormal);
            }
        }

        void ClipCorner(float vx, float vy, float wallMargin, float cornerBuffer,
            Vector2 from, Vector2 to, Vector2 delta, float distSq, float tEnter, float tExit, bool computeNormal,
            ref bool clipped, ref float bestT, ref Vector2 bestNormal)
        {
            float r = wallMargin;
            if (cornerBuffer > 0f)
            {
                float minBase = WallMargin - 0.02f;
                float dMin = MathF.Min(MathF.Sqrt(DistSq(from.X, from.Y, vx, vy)), MathF.Sqrt(DistSq(to.X, to.Y, vx, vy)));
                r = MathF.Min(wallMargin + cornerBuffer, MathF.Max(minBase, dMin - 0.01f));
            }
            float rSq = r * r, fx = from.X - vx, fy = from.Y - vy;
            float ex = fx + delta.X * tEnter, ey = fy + delta.Y * tEnter;
            if (ex * ex + ey * ey < rSq)
            {
                var n = computeNormal ? (ex * ex + ey * ey > 1e-6f ? Vector2.Normalize(new Vector2(ex, ey)) : Vector2.UnitX) : default;
                RecordClipHit(tEnter, n, computeNormal, ref clipped, ref bestT, ref bestNormal);
                return;
            }
            float b = fx * delta.X + fy * delta.Y, c = fx * fx + fy * fy;
            float disc = b * b - distSq * (c - rSq);
            if (disc <= 0f) return;
            float sqrtDisc = MathF.Sqrt(disc);
            float lo = MathF.Max(tEnter, (-b - sqrtDisc) / distSq);
            float hi = MathF.Min(tExit, (-b + sqrtDisc) / distSq);
            if (lo < hi)
            {
                float mid = 0.5f * (lo + hi);
                float mx = fx + delta.X * mid, my = fy + delta.Y * mid;
                if (mx * mx + my * my < rSq)
                {
                    Vector2 n = default;
                    if (computeNormal)
                    {
                        var vn = new Vector2(fx + delta.X * lo, fy + delta.Y * lo);
                        n = vn.LengthSquared() > 1e-6f ? Vector2.Normalize(vn) : Vector2.UnitX;
                    }
                    RecordClipHit(lo, n, computeNormal, ref clipped, ref bestT, ref bestNormal);
                }
            }
        }

        Vector2 SafePointAlong(Vector2 from, Vector2 delta, float tEnter, float hitT, float backoffT, bool forDash)
        {
            var pt = from + delta * MathF.Max(0f, hitT - backoffT);
            if (IsPointTraversableInMode(pt.X, pt.Y, ZoneOutside, forDash)) return pt;
            var prev = from + delta * MathF.Max(0f, tEnter - backoffT);
            return IsPointTraversableInMode(prev.X, prev.Y, ZoneOutside, forDash) ? prev : from;
        }

        static bool TryClipSegmentToBox(Vector2 from, Vector2 to, float minX, float minY, float maxX, float maxY,
            out Vector2 clippedFrom, out Vector2 clippedTo)
        {
            double dx = (double)to.X - from.X, dy = (double)to.Y - from.Y;
            double tMin = 0.0, tMax = 1.0;
            if (!ClipAxis(from.X, dx, minX, maxX, ref tMin, ref tMax) || !ClipAxis(from.Y, dy, minY, maxY, ref tMin, ref tMax))
            {
                clippedFrom = from; clippedTo = to; return false;
            }
            clippedFrom = tMin <= 0.0 ? from : new Vector2(Math.Clamp((float)(from.X + dx * tMin), minX, maxX), Math.Clamp((float)(from.Y + dy * tMin), minY, maxY));
            clippedTo = tMax >= 1.0 ? to : new Vector2(Math.Clamp((float)(from.X + dx * tMax), minX, maxX), Math.Clamp((float)(from.Y + dy * tMax), minY, maxY));
            return true;

            static bool ClipAxis(double o, double d, double min, double max, ref double t0, ref double t1)
            {
                if (Math.Abs(d) < 1e-12) return o >= min && o <= max;
                double a = (min - o) / d, b = (max - o) / d;
                if (a > b) (a, b) = (b, a);
                if (a > t0) t0 = a;
                if (b < t1) t1 = b;
                return t0 <= t1;
            }
        }

        public Vector2 ClampBlink(Vector2 from, Vector2 desired)
        {
            if (!Simulation.IsFinite(from) || !Simulation.IsFinite(desired)) return from;
            if (!IsLoaded) return desired;
            if (TryGetMansionSubGrid(from.X, from.Y, out var mSub))
                return mSub.ClampBlink(from, desired);
            if (HasSnowZone && TryGetShiftedSnowOffsetX(from.X, from.Y, out float dx))
            {
                var shifted = ClampBlink(new Vector2(from.X + dx, from.Y), new Vector2(desired.X + dx, desired.Y));
                return new Vector2(shifted.X - dx, shifted.Y);
            }
            byte zone = ZoneId(from.X, from.Y);
            if (zone == ZoneOutside)
            {
                var startFree = NearestFree(from, ZoneOutside);
                zone = ZoneId(startFree.X, startFree.Y);
            }
            if (IsTraversableInZone(desired.X, desired.Y, zone)) return desired;

            if (TryClipSegmentToBox(from, desired, OriginX, OriginY, OriginX + Width * Cell, OriginY + Height * Cell, out var start, out var end))
            {
                if (IsTraversableInZone(end.X, end.Y, zone)) return end;
                Vector2 delta = start - end;
                float dist = delta.Length();
                if (dist > 1e-4f)
                {
                    float stepSize = Cell * 0.125f;
                    int steps = Math.Min((Width + Height) * 16 + 16, Math.Max(1, (int)MathF.Ceiling(dist / stepSize)));
                    Vector2 dir = delta / dist;
                    for (int i = 1; i <= steps; i++)
                    {
                        Vector2 pt = end + dir * MathF.Min(dist, i * stepSize);
                        if (IsTraversableInZone(pt.X, pt.Y, zone)) return pt;
                    }
                }
            }
            return NearestFree(from, zone);
        }

        public bool IsBlocked(float x, float y) => !IsTraversable(x, y);

        public byte ZoneId(float x, float y)
        {
            if (!IsLoaded) return ZoneArena;
            if (TryGetMansionSubGrid(x, y, out var mSub)) return mSub.ZoneId(x, y);
            if (HasSnowZone && TryGetShiftedSnowOffsetX(x, y, out float dx)) x += dx;
            int idx = CellIndex(x, y);
            return idx >= 0 ? zones[idx] : ZoneOutside;
        }

        public float GroundHeight(float x, float y)
        {
            if (!IsLoaded || HeightWidth < 1 || HeightHeight < 1 || heights.Length != HeightWidth * HeightHeight)
                return 0f;
            if (TryGetMansionSubGrid(x, y, out var mSub)) return mSub.GroundHeight(x, y);
            if (HasSnowZone && TryGetShiftedSnowOffsetX(x, y, out float dx)) x += dx;

            float fx = (x - OriginX) / HeightCell - 0.5f;
            float fy = (y - OriginY) / HeightCell - 0.5f;
            int col = Math.Clamp((int)MathF.Floor(fx), 0, Math.Max(0, HeightWidth - 2));
            int row = Math.Clamp((int)MathF.Floor(fy), 0, Math.Max(0, HeightHeight - 2));
            if (HeightWidth == 1 || HeightHeight == 1)
                return heights[row * HeightWidth + col];

            float tx = Math.Clamp(fx - col, 0f, 1f);
            float ty = Math.Clamp(fy - row, 0f, 1f);
            int at = row * HeightWidth + col;
            float low = heights[at] * (1f - tx) + heights[at + 1] * tx;
            float high = heights[at + HeightWidth] * (1f - tx) + heights[at + HeightWidth + 1] * tx;
            return low * (1f - ty) + high * ty;
        }
    }
}
