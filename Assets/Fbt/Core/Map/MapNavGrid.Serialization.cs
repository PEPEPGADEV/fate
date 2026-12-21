using System;
using System.Buffers.Binary;
using System.IO;
using System.Numerics;
using System.Text;

namespace Fbt.Core
{
    public sealed partial class MapNavGrid
    {
        public static MapNavGrid Create(
            int width, int height, float cell, float originX, float originY,
            int heightWidth, int heightHeight, float heightCell,
            byte[] flags, byte[] zones, float[] heights)
        {
            if (width <= 0 || height <= 0 || cell <= 0f)
                throw new ArgumentOutOfRangeException(nameof(width));
            if (heightWidth < 1 || heightHeight < 1 || heightCell <= 0f)
                throw new ArgumentOutOfRangeException(nameof(heightWidth));
            int ncells = width * height;
            int hcells = heightWidth * heightHeight;
            if (flags == null || flags.Length != ncells) throw new ArgumentException("flags length mismatch", nameof(flags));
            if (zones == null || zones.Length != ncells) throw new ArgumentException("zones length mismatch", nameof(zones));
            if (heights == null || heights.Length != hcells) throw new ArgumentException("heights length mismatch", nameof(heights));

            var grid = new MapNavGrid
            {
                IsLoaded = true,
                Width = width,
                Height = height,
                Cell = cell,
                OriginX = originX,
                OriginY = originY,
                HeightWidth = heightWidth,
                HeightHeight = heightHeight,
                HeightCell = heightCell,
                flags = (byte[])flags.Clone(),
                zones = (byte[])zones.Clone(),
                heights = (float[])heights.Clone(),
            };
            grid.BuildNavigationCaches();
            return grid;
        }

        public bool TryLoadBytes(ReadOnlySpan<byte> data, out string error)
        {
            error = null;
            if (data.Length < HeaderSize)
            {
                error = $"Truncated FNAV header ({data.Length} < {HeaderSize}).";
                return false;
            }
            string magic = Encoding.ASCII.GetString(data.Slice(0, 4));
            uint version = BinaryPrimitives.ReadUInt32LittleEndian(data.Slice(4, 4));
            if (magic != "FNAV" || version != 1)
            {
                error = $"Invalid FNAV magic/version ({magic} v{version}).";
                return false;
            }

            int width = BinaryPrimitives.ReadInt32LittleEndian(data.Slice(8, 4));
            int height = BinaryPrimitives.ReadInt32LittleEndian(data.Slice(12, 4));
            float cell = ReadSingleLE(data.Slice(16, 4));
            float originX = ReadSingleLE(data.Slice(20, 4));
            float originY = ReadSingleLE(data.Slice(24, 4));
            int heightWidth = BinaryPrimitives.ReadInt32LittleEndian(data.Slice(28, 4));
            int heightHeight = BinaryPrimitives.ReadInt32LittleEndian(data.Slice(32, 4));
            float heightCell = ReadSingleLE(data.Slice(36, 4));

            if (width <= 0 || height <= 0 || heightWidth <= 0 || heightHeight <= 0 || cell <= 0f || heightCell <= 0f)
            {
                error = "Invalid FNAV grid dimensions.";
                return false;
            }

            long cellsLong = (long)width * height;
            long heightCellsLong = (long)heightWidth * heightHeight;
            long need = HeaderSize + cellsLong * 2 + heightCellsLong * 4;
            if (data.Length < need)
            {
                error = $"Truncated FNAV payload ({data.Length} < {need}).";
                return false;
            }

            int cells = (int)cellsLong;
            int heightCells = (int)heightCellsLong;

            Width = width;
            Height = height;
            Cell = cell;
            OriginX = originX;
            OriginY = originY;
            HeightWidth = heightWidth;
            HeightHeight = heightHeight;
            HeightCell = heightCell;

            flags = data.Slice(HeaderSize, cells).ToArray();
            zones = data.Slice(HeaderSize + cells, cells).ToArray();
            heights = new float[heightCells];
            int hOff = HeaderSize + cells * 2;
            for (int i = 0; i < heightCells; i++)
                heights[i] = ReadSingleLE(data.Slice(hOff + i * 4, 4));
            props = Array.Empty<MapPropDef>();
            int trailerOff = (int)need;
            jumpObstacleTops = Array.Empty<float>();
            if (data.Length >= trailerOff + 6
                && data[trailerOff] == (byte)'P' && data[trailerOff + 1] == (byte)'R'
                && data[trailerOff + 2] == (byte)'O' && data[trailerOff + 3] == (byte)'P')
            {
                int pCount = BinaryPrimitives.ReadUInt16LittleEndian(data.Slice(trailerOff + 4, 2));
                const int propStride = 31; // ushort id (2) + byte kind (1) + 7 floats (28)
                int pPos = trailerOff + 6;
                if (pCount > 0 && pCount <= MaxProps && data.Length >= pPos + pCount * propStride)
                {
                    var loadedProps = new MapPropDef[pCount];
                    for (int i = 0; i < pCount; i++)
                    {
                        int o = pPos + i * propStride;
                        ushort pid = BinaryPrimitives.ReadUInt16LittleEndian(data.Slice(o, 2));
                        var kind = (MapPropKind)Math.Min((byte)MapPropKind.Manhole, data[o + 2]);
                        float px = ReadSingleLE(data.Slice(o + 3, 4));
                        float py = ReadSingleLE(data.Slice(o + 7, 4));
                        float pz = ReadSingleLE(data.Slice(o + 11, 4));
                        float yaw = ReadSingleLE(data.Slice(o + 15, 4));
                        float rad = ReadSingleLE(data.Slice(o + 19, 4));
                        float hl = ReadSingleLE(data.Slice(o + 23, 4));
                        float hw = ReadSingleLE(data.Slice(o + 27, 4));
                        loadedProps[i] = new MapPropDef(pid, kind, new Vector2(px, py), pz, yaw, rad, hl, hw, MapPropDef.DefaultHeight(kind));
                    }
                    props = loadedProps;
                    trailerOff = pPos + pCount * propStride;
                }
            }
            if (data.Length >= trailerOff + 4
                && BinaryPrimitives.ReadUInt32LittleEndian(data.Slice(trailerOff, 4)) == JumpTrailer)
            {
                if (data.Length - trailerOff - 4 < cellsLong * 4)
                {
                    error = "Truncated FNAV jump heights.";
                    return false;
                }
                jumpObstacleTops = new float[cells];
                for (int i = 0; i < cells; i++)
                    jumpObstacleTops[i] = ReadSingleLE(data.Slice(trailerOff + 4 + i * 4, 4));
            }
            IsLoaded = true;
            EnsureDefaultSnowZone();
            EnsureDefaultDuelZone();
            EnsureDefaultVoidZone();
            EnsureDefaultMansionZone();
            BuildNavigationCaches();
            return true;
        }

        // Stamps the deterministic Round 8 Duel Arena (ZoneDuel) and flanking Team 0 / Team 1 waiting rooms
        // (ZoneDuelLobby0 / ZoneDuelLobby1) into the empty north strip when loading a Fuyuki nav binary that
        // was baked before ZoneDuel existed.
        void EnsureDefaultDuelZone()
        {
            for (int i = 0; i < zones.Length; i++)
                if (zones[i] == ZoneDuel) return;

            float pad = Cell * 2f;
            float minX = DuelLobby0Center.X - DuelLobbyHalfSize - pad;
            float maxX = DuelLobby1Center.X + DuelLobbyHalfSize + pad;
            float minY = DuelArenaCenter.Y - DuelArenaWalkRadiusY - pad;
            float maxY = DuelArenaCenter.Y + DuelArenaWalkRadiusY + pad;
            if (minX < OriginX || minY < OriginY
                || maxX > OriginX + Width * Cell || maxY > OriginY + Height * Cell)
                return;

            // Abort only if any target region overlaps an existing baked zone.
            int c0 = Math.Max(0, (int)MathF.Floor((minX - OriginX) / Cell));
            int c1 = Math.Min(Width - 1, (int)MathF.Ceiling((maxX - OriginX) / Cell));
            int r0 = Math.Max(0, (int)MathF.Floor((minY - OriginY) / Cell));
            int r1 = Math.Min(Height - 1, (int)MathF.Ceiling((maxY - OriginY) / Cell));

            float checkLobbyHalf = DuelLobbyHalfSize + Cell;
            for (int r = r0; r <= r1; r++)
            {
                float cy = OriginY + (r + 0.5f) * Cell;
                int rowOff = r * Width;
                for (int c = c0; c <= c1; c++)
                {
                    float cx = OriginX + (c + 0.5f) * Cell;
                    bool inRegion = IsInsideDuelArena(cx, cy, Cell)
                        || (MathF.Abs(cx - DuelLobby0Center.X) <= checkLobbyHalf && MathF.Abs(cy - DuelLobby0Center.Y) <= checkLobbyHalf)
                        || (MathF.Abs(cx - DuelLobby1Center.X) <= checkLobbyHalf && MathF.Abs(cy - DuelLobby1Center.Y) <= checkLobbyHalf);
                    if (!inRegion) continue;
                    int idx = rowOff + c;
                    if (zones[idx] != ZoneOutside || (flags[idx] & NavWalkable) != 0)
                        return;
                }
            }

            float wallHalf = DuelLobbyHalfSize + Cell * 1.5f;
            for (int r = r0; r <= r1; r++)
            {
                float cy = OriginY + (r + 0.5f) * Cell;
                int rowOff = r * Width;
                for (int c = c0; c <= c1; c++)
                {
                    float cx = OriginX + (c + 0.5f) * Cell;
                    int idx = rowOff + c;
                    if (IsInsideDuelArena(cx, cy))
                    {
                        zones[idx] = ZoneDuel;
                        flags[idx] = IsInsideDuelArenaPillar(cx, cy) ? NavSightBlocked : NavWalkable;
                        continue;
                    }
                    if (MathF.Abs(cx - DuelLobby0Center.X) <= DuelLobbyHalfSize
                        && MathF.Abs(cy - DuelLobby0Center.Y) <= DuelLobbyHalfSize)
                    {
                        zones[idx] = ZoneDuelLobby0;
                        flags[idx] = IsInsideDuelMerchantStall(0, cx, cy) ? (byte)0 : NavWalkable;
                        continue;
                    }
                    if (MathF.Abs(cx - DuelLobby1Center.X) <= DuelLobbyHalfSize
                        && MathF.Abs(cy - DuelLobby1Center.Y) <= DuelLobbyHalfSize)
                    {
                        zones[idx] = ZoneDuelLobby1;
                        flags[idx] = IsInsideDuelMerchantStall(1, cx, cy) ? (byte)0 : NavWalkable;
                        continue;
                    }
                    if ((MathF.Abs(cx - DuelLobby0Center.X) <= wallHalf && MathF.Abs(cy - DuelLobby0Center.Y) <= wallHalf)
                        || (MathF.Abs(cx - DuelLobby1Center.X) <= wallHalf && MathF.Abs(cy - DuelLobby1Center.Y) <= wallHalf))
                    {
                        flags[idx] |= NavSightBlocked;
                    }
                }
            }

            float hPad = 512f;
            int hc0 = Math.Max(0, (int)MathF.Floor((DuelLobby0Center.X - DuelLobbyHalfSize - hPad - OriginX) / HeightCell));
            int hc1 = Math.Min(HeightWidth - 1, (int)MathF.Ceiling((DuelLobby1Center.X + DuelLobbyHalfSize + hPad - OriginX) / HeightCell));
            int hr0 = Math.Max(0, (int)MathF.Floor((DuelArenaCenter.Y - DuelArenaWalkRadiusY - hPad - OriginY) / HeightCell));
            int hr1 = Math.Min(HeightHeight - 1, (int)MathF.Ceiling((DuelArenaCenter.Y + DuelArenaWalkRadiusY + hPad - OriginY) / HeightCell));
            for (int r = hr0; r <= hr1; r++)
            {
                int rowOff = r * HeightWidth;
                for (int c = hc0; c <= hc1; c++)
                    heights[rowOff + c] = DuelZoneGroundHeight;
            }
        }

        // Stamps the deterministic off-map Len Snowstorm duel arena into the empty SW quadrant when
        // loading a Fuyuki nav binary that was baked before ZoneSnow existed.
        void EnsureDefaultSnowZone()
        {
            for (int i = 0; i < zones.Length; i++)
                if (zones[i] == ZoneSnow) return;

            float pad = Cell * 2f;
            float minX = SnowArenaCenter.X - SnowArenaWalkRadius - pad;
            float maxX = SnowArenaCenter.X + SnowArenaWalkRadius + pad;
            float minY = SnowArenaCenter.Y - SnowArenaWalkRadius - pad;
            float maxY = SnowArenaCenter.Y + SnowArenaWalkRadius + pad;
            if (minX < OriginX || minY < OriginY
                || maxX > OriginX + Width * Cell || maxY > OriginY + Height * Cell)
                return;

            float checkR = SnowArenaWalkRadius + Cell;
            float checkRSq = checkR * checkR;
            int c0 = Math.Max(0, (int)MathF.Floor((SnowArenaCenter.X - checkR - OriginX) / Cell));
            int c1 = Math.Min(Width - 1, (int)MathF.Ceiling((SnowArenaCenter.X + checkR - OriginX) / Cell));
            int r0 = Math.Max(0, (int)MathF.Floor((SnowArenaCenter.Y - checkR - OriginY) / Cell));
            int r1 = Math.Min(Height - 1, (int)MathF.Ceiling((SnowArenaCenter.Y + checkR - OriginY) / Cell));

            for (int r = r0; r <= r1; r++)
            {
                float cy = OriginY + (r + 0.5f) * Cell;
                float dy = cy - SnowArenaCenter.Y;
                int rowOff = r * Width;
                for (int c = c0; c <= c1; c++)
                {
                    float cx = OriginX + (c + 0.5f) * Cell;
                    float dx = cx - SnowArenaCenter.X;
                    if (dx * dx + dy * dy > checkRSq) continue;
                    int idx = rowOff + c;
                    if (zones[idx] != ZoneOutside || (flags[idx] & NavWalkable) != 0)
                        return;
                }
            }

            float walkRSq = SnowArenaWalkRadius * SnowArenaWalkRadius;
            for (int r = r0; r <= r1; r++)
            {
                float cy = OriginY + (r + 0.5f) * Cell;
                float dy = cy - SnowArenaCenter.Y;
                int rowOff = r * Width;
                for (int c = c0; c <= c1; c++)
                {
                    float cx = OriginX + (c + 0.5f) * Cell;
                    float dx = cx - SnowArenaCenter.X;
                    if (dx * dx + dy * dy > walkRSq) continue;
                    int idx = rowOff + c;
                    zones[idx] = ZoneSnow;
                    flags[idx] = NavWalkable;
                }
            }

            float heightR = SnowArenaWalkRadius + 512f;
            float heightRSq = heightR * heightR;
            int hc0 = Math.Max(0, (int)MathF.Floor((SnowArenaCenter.X - heightR - OriginX) / HeightCell));
            int hc1 = Math.Min(HeightWidth - 1, (int)MathF.Ceiling((SnowArenaCenter.X + heightR - OriginX) / HeightCell));
            int hr0 = Math.Max(0, (int)MathF.Floor((SnowArenaCenter.Y - heightR - OriginY) / HeightCell));
            int hr1 = Math.Min(HeightHeight - 1, (int)MathF.Ceiling((SnowArenaCenter.Y + heightR - OriginY) / HeightCell));
            for (int r = hr0; r <= hr1; r++)
            {
                float hy = OriginY + (r + 0.5f) * HeightCell;
                float dy = hy - SnowArenaCenter.Y;
                int rowOff = r * HeightWidth;
                for (int c = hc0; c <= hc1; c++)
                {
                    float hx = OriginX + (c + 0.5f) * HeightCell;
                    float dx = hx - SnowArenaCenter.X;
                    if (dx * dx + dy * dy <= heightRSq)
                        heights[rowOff + c] = SnowArenaGroundHeight;
                }
            }
        }

        // Stamps an isolated flat circular black-void arena (ZoneVoid) into the unused south-central pocket
        // when loading a Fuyuki nav binary that predates ZoneVoid.
        void EnsureDefaultVoidZone()
        {
            for (int i = 0; i < zones.Length; i++)
                if (zones[i] == ZoneVoid) return;

            float pad = Cell * 2f;
            float minX = VoidArenaCenter.X - VoidArenaWalkRadius - pad;
            float maxX = VoidArenaCenter.X + VoidArenaWalkRadius + pad;
            float minY = VoidArenaCenter.Y - VoidArenaWalkRadius - pad;
            float maxY = VoidArenaCenter.Y + VoidArenaWalkRadius + pad;
            if (minX < OriginX || minY < OriginY
                || maxX > OriginX + Width * Cell || maxY > OriginY + Height * Cell)
                return;

            float checkR = VoidArenaWalkRadius + Cell;
            float checkRSq = checkR * checkR;
            int c0 = Math.Max(0, (int)MathF.Floor((VoidArenaCenter.X - checkR - OriginX) / Cell));
            int c1 = Math.Min(Width - 1, (int)MathF.Ceiling((VoidArenaCenter.X + checkR - OriginX) / Cell));
            int r0 = Math.Max(0, (int)MathF.Floor((VoidArenaCenter.Y - checkR - OriginY) / Cell));
            int r1 = Math.Min(Height - 1, (int)MathF.Ceiling((VoidArenaCenter.Y + checkR - OriginY) / Cell));

            for (int r = r0; r <= r1; r++)
            {
                float cy = OriginY + (r + 0.5f) * Cell;
                float dy = cy - VoidArenaCenter.Y;
                int rowOff = r * Width;
                for (int c = c0; c <= c1; c++)
                {
                    float cx = OriginX + (c + 0.5f) * Cell;
                    float dx = cx - VoidArenaCenter.X;
                    if (dx * dx + dy * dy > checkRSq) continue;
                    int idx = rowOff + c;
                    if (zones[idx] != ZoneOutside || (flags[idx] & NavWalkable) != 0)
                        return;
                }
            }

            float walkRSq = VoidArenaWalkRadius * VoidArenaWalkRadius;
            for (int r = r0; r <= r1; r++)
            {
                float cy = OriginY + (r + 0.5f) * Cell;
                float dy = cy - VoidArenaCenter.Y;
                int rowOff = r * Width;
                for (int c = c0; c <= c1; c++)
                {
                    float cx = OriginX + (c + 0.5f) * Cell;
                    float dx = cx - VoidArenaCenter.X;
                    if (dx * dx + dy * dy > walkRSq) continue;
                    int idx = rowOff + c;
                    zones[idx] = ZoneVoid;
                    flags[idx] = NavWalkable;
                }
            }

            float heightR = VoidArenaWalkRadius + 512f;
            float heightRSq = heightR * heightR;
            int hc0 = Math.Max(0, (int)MathF.Floor((VoidArenaCenter.X - heightR - OriginX) / HeightCell));
            int hc1 = Math.Min(HeightWidth - 1, (int)MathF.Ceiling((VoidArenaCenter.X + heightR - OriginX) / HeightCell));
            int hr0 = Math.Max(0, (int)MathF.Floor((VoidArenaCenter.Y - heightR - OriginY) / HeightCell));
            int hr1 = Math.Min(HeightHeight - 1, (int)MathF.Ceiling((VoidArenaCenter.Y + heightR - OriginY) / HeightCell));
            for (int r = hr0; r <= hr1; r++)
            {
                float hy = OriginY + (r + 0.5f) * HeightCell;
                float dy = hy - VoidArenaCenter.Y;
                int rowOff = r * HeightWidth;
                for (int c = hc0; c <= hc1; c++)
                {
                    float hx = OriginX + (c + 0.5f) * HeightCell;
                    float dx = hx - VoidArenaCenter.X;
                    if (dx * dx + dy * dy <= heightRSq)
                        heights[rowOff + c] = VoidArenaGroundHeight;
                }
            }
        }

        // Precompute O(1) neighbor step bitmasks, connected components, and bounding boxes.
        void BuildNavigationCaches()
        {
            int count = Width * Height;
            cellHeights = new float[count];
            for (int r = 0; r < Height; r++)
            {
                int rowOff = r * Width;
                float cy = OriginY + (r + 0.5f) * Cell;
                for (int c = 0; c < Width; c++)
                    cellHeights[rowOff + c] = GroundHeight(OriginX + (c + 0.5f) * Cell, cy);
            }
            stepMask = new byte[count];
            exteriorMask = new ushort[count];
            componentIds = new ushort[count];
            allWalkBounds = default;
            for (int z = 0; z < zoneBounds.Length; z++) zoneBounds[z] = default;

            for (int r = 0; r < Height; r++)
            {
                int rowOff = r * Width;
                for (int c = 0; c < Width; c++)
                {
                    int idx = rowOff + c;
                    if (!IsCellFlagTraversable(idx)) continue;
                    byte z = zones[idx];
                    if (z == ZoneOutside || z >= zoneBounds.Length) continue;
                    allWalkBounds.Include(c, r, OriginX, OriginY, Cell);
                    zoneBounds[z].Include(c, r, OriginX, OriginY, Cell);

                    byte mask = 0;
                    for (int d = 0; d < StepDirs.Length; d++)
                    {
                        if (ComputeCanStepCells(c, r, c + StepDirs[d].Dx, r + StepDirs[d].Dy))
                            mask |= (byte)(1 << d);
                    }
                    stepMask[idx] = mask;
                }
            }

            var boundsList = new System.Collections.Generic.List<CellBounds> { default };
            var queue = new int[count];
            for (int i = 0; i < count; i++)
            {
                if (!IsCellFlagTraversable(i) || componentIds[i] != 0) continue;
                byte z = zones[i];
                if (z == ZoneOutside) continue;

                ushort cid = boundsList.Count < ushort.MaxValue ? (ushort)boundsList.Count : ushort.MaxValue;
                if (cid == boundsList.Count) boundsList.Add(default);
                var bounds = boundsList[cid];

                int qh = 0, qt = 0;
                componentIds[i] = cid;
                queue[qt++] = i;
                while (qh < qt)
                {
                    int node = queue[qh++];
                    int col = node % Width;
                    int row = node / Width;
                    bounds.Include(col, row, OriginX, OriginY, Cell);
                    byte mask = stepMask[node];
                    for (int d = 0; d < StepDirs.Length; d++)
                    {
                        if ((mask & (1 << d)) == 0) continue;
                        int nc = col + StepDirs[d].Dx;
                        int nr = row + StepDirs[d].Dy;
                        int nIdx = nr * Width + nc;
                        if (componentIds[nIdx] != 0) continue;
                        componentIds[nIdx] = cid;
                        queue[qt++] = nIdx;
                    }
                }
                boundsList[cid] = bounds;
            }
            compBounds = boundsList.ToArray();

            for (byte z = 1; z < zoneBounds.Length; z++)
            {
                if (!zoneBounds[z].Valid) continue;
                ushort bit = (ushort)(1 << z);
                int qh = 0, qt = 0;

                for (int r = 0; r < Height; r++)
                {
                    int cStep = (r == 0 || r == Height - 1) ? 1 : Math.Max(1, Width - 1);
                    for (int c = 0; c < Width; c += cStep)
                    {
                        int idx = r * Width + c;
                        if (zones[idx] == z && IsCellFlagTraversable(idx)) continue;
                        if ((exteriorMask[idx] & bit) != 0) continue;
                        exteriorMask[idx] |= bit;
                        queue[qt++] = idx;
                    }
                }

                while (qh < qt)
                {
                    int node = queue[qh++];
                    int col = node % Width;
                    int row = node / Width;
                    for (int d = 0; d < 4; d++)
                    {
                        int nc = col + StepDirs[d].Dx;
                        int nr = row + StepDirs[d].Dy;
                        if (nc < 0 || nr < 0 || nc >= Width || nr >= Height) continue;
                        int nIdx = nr * Width + nc;
                        if ((exteriorMask[nIdx] & bit) != 0) continue;
                        if (zones[nIdx] == z && IsCellFlagTraversable(nIdx)) continue;
                        exteriorMask[nIdx] |= bit;
                        queue[qt++] = nIdx;
                    }
                }
            }

            BuildDashNavigationCaches();
            BuildBuildingCache();
        }


        static float ReadSingleLE(ReadOnlySpan<byte> src) =>
            BitConverter.Int32BitsToSingle(BinaryPrimitives.ReadInt32LittleEndian(src));

        const uint JumpTrailer = 0x504d554a; // JUMP, little endian

        public void WriteBytes(BinaryWriter writer)
        {
            if (writer == null) throw new ArgumentNullException(nameof(writer));
            if (!IsLoaded) throw new InvalidOperationException("Cannot write an unloaded MapNavGrid.");
            writer.Write((byte)'F');
            writer.Write((byte)'N');
            writer.Write((byte)'A');
            writer.Write((byte)'V');
            writer.Write(1u);
            writer.Write(Width);
            writer.Write(Height);
            writer.Write(Cell);
            writer.Write(OriginX);
            writer.Write(OriginY);
            writer.Write(HeightWidth);
            writer.Write(HeightHeight);
            writer.Write(HeightCell);
            writer.Write(flags);
            writer.Write(zones);
            for (int i = 0; i < heights.Length; i++)
                writer.Write(heights[i]);
            if (props != null && props.Length > 0)
            {
                writer.Write((byte)'P');
                writer.Write((byte)'R');
                writer.Write((byte)'O');
                writer.Write((byte)'P');
                writer.Write((ushort)props.Length);
                for (int i = 0; i < props.Length; i++)
                {
                    var pr = props[i];
                    writer.Write(pr.Id);
                    writer.Write((byte)pr.Kind);
                    writer.Write(pr.Position.X);
                    writer.Write(pr.Position.Y);
                    writer.Write(pr.GroundZ);
                    writer.Write(pr.YawRad);
                    writer.Write(pr.Radius);
                    writer.Write(pr.HalfLength);
                    writer.Write(pr.HalfWidth);
                }
            }
            if (jumpObstacleTops.Length > 0)
            {
                writer.Write(JumpTrailer);
                foreach (float top in jumpObstacleTops) writer.Write(top);
            }
        }

    }
}
