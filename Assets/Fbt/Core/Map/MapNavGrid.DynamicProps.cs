using System;
using System.Collections.Generic;
using System.Numerics;

namespace Fbt.Core
{
    public sealed partial class MapNavGrid
    {
        internal const int StaticPropMaskWords = (MaxProps + 63) / 64;
        const int MaxPooledOverlays = 4;

        readonly object overlayPoolLock = new object();
        Stack<MapNavGrid> dynamicOverlayPool;
        byte[] overlaySourceFlagsRef;
        MapNavGrid overlaySource;
        List<int> dirtyWalkCells;
        List<int> dirtyStepCells;
        List<int> unblockedScratch;
        List<int> neighborScratch;
        HashSet<int> neighborSetScratch;
        Queue<int> compQueueScratch;

        internal MapNavGrid BaseGrid => overlaySource ?? this;

        internal int PooledDynamicOverlayCount
        {
            get
            {
                var src = BaseGrid;
                lock (src.overlayPoolLock)
                    return src.dynamicOverlayPool?.Count ?? 0;
            }
        }

        /// <summary>
        /// Pre-allocates up to <paramref name="count"/> reusable dynamic prop nav overlays (and builds the
        /// static prop spatial grid) on the immutable base grid so mid-combat prop destruction avoids LOH spikes.
        /// </summary>
        public void PrewarmDynamicOverlay(int count = 1)
        {
            var src = BaseGrid;
            if (!src.IsLoaded || count <= 0) return;
            src.EnsurePropSpatialGrid();

            int target = Math.Min(count, MaxPooledOverlays);
            int need;
            lock (src.overlayPoolLock)
            {
                if (src.dynamicOverlayPool != null)
                {
                    while (src.dynamicOverlayPool.Count > 0
                        && !ReferenceEquals(src.dynamicOverlayPool.Peek().overlaySourceFlagsRef, src.flags))
                        src.dynamicOverlayPool.Pop();
                }
                int existing = src.dynamicOverlayPool?.Count ?? 0;
                need = target - existing;
            }
            if (need <= 0) return;

            for (int i = 0; i < need; i++)
            {
                var overlay = src.CreateDynamicOverlay();
                lock (src.overlayPoolLock)
                {
                    src.dynamicOverlayPool ??= new Stack<MapNavGrid>(MaxPooledOverlays);
                    if (src.dynamicOverlayPool.Count >= MaxPooledOverlays) break;
                    src.dynamicOverlayPool.Push(overlay);
                }
            }
        }

        /// <summary>
        /// Rents a clean dynamic prop nav overlay from the base grid's thread-safe pool, falling back to
        /// <see cref="CreateDynamicOverlay"/> when the pool is empty.
        /// </summary>
        public MapNavGrid RentDynamicOverlay()
        {
            var src = BaseGrid;
            MapNavGrid overlay = null;
            lock (src.overlayPoolLock)
            {
                if (src.dynamicOverlayPool != null)
                {
                    while (src.dynamicOverlayPool.Count > 0)
                    {
                        var cand = src.dynamicOverlayPool.Pop();
                        if (ReferenceEquals(cand.overlaySourceFlagsRef, src.flags))
                        {
                            overlay = cand;
                            break;
                        }
                    }
                }
            }
            if (overlay != null)
            {
                overlay.props = src.props;
                overlay.propSpatialGrid = src.EnsurePropSpatialGrid();
                return overlay;
            }
            return src.CreateDynamicOverlay();
        }

        /// <summary>
        /// Resets any mutated cells on <paramref name="overlay"/> and returns it to the base grid's reusable pool.
        /// </summary>
        public void ReturnDynamicOverlay(MapNavGrid overlay)
        {
            if (overlay == null) return;
            var src = BaseGrid;
            if (!ReferenceEquals(overlay.overlaySource, src) || !ReferenceEquals(overlay.overlaySourceFlagsRef, src.flags))
                return;
            overlay.ResetDynamicOverlay();
            lock (src.overlayPoolLock)
            {
                src.dynamicOverlayPool ??= new Stack<MapNavGrid>(MaxPooledOverlays);
                if (src.dynamicOverlayPool.Count >= MaxPooledOverlays || src.dynamicOverlayPool.Contains(overlay))
                    return;
                src.dynamicOverlayPool.Push(overlay);
            }
        }

        /// <summary>
        /// Creates a lightweight per-simulation mutable overlay sharing immutable height/dash/prop/jump arrays
        /// from this grid while cloning only walkability and step caches for displaced static map props.
        /// </summary>
        internal MapNavGrid CreateDynamicOverlay()
        {
            var src = BaseGrid;
            var spatial = src.EnsurePropSpatialGrid();
            var clone = new MapNavGrid
            {
                IsLoaded = src.IsLoaded,
                Width = src.Width,
                Height = src.Height,
                Cell = src.Cell,
                OriginX = src.OriginX,
                OriginY = src.OriginY,
                HeightWidth = src.HeightWidth,
                HeightHeight = src.HeightHeight,
                HeightCell = src.HeightCell,
                flags = (byte[])src.flags.Clone(),
                zones = (byte[])src.zones.Clone(),
                heights = src.heights,
                cellHeights = src.cellHeights,
                stepMask = (byte[])src.stepMask.Clone(),
                exteriorMask = (ushort[])src.exteriorMask.Clone(),
                componentIds = (ushort[])src.componentIds.Clone(),
                allWalkBounds = src.allWalkBounds,
                compBounds = src.compBounds,
                props = src.props,
                propSpatialGrid = spatial,
                buildings = src.buildings,
                buildingIdByCell = src.buildingIdByCell,
                dashZones = src.dashZones,
                dashStepMask = src.dashStepMask,
                jumpObstacleTops = src.jumpObstacleTops,
                mansionSubGrid = src.mansionSubGrid,
                overlaySource = src,
                overlaySourceFlagsRef = src.flags,
                dirtyWalkCells = new List<int>(64),
                dirtyStepCells = new List<int>(128),
                unblockedScratch = new List<int>(32),
                neighborScratch = new List<int>(96),
                neighborSetScratch = new HashSet<int>(),
                compQueueScratch = new Queue<int>(32),
            };
            Array.Copy(src.zoneBounds, clone.zoneBounds, src.zoneBounds.Length);
            return clone;
        }

        /// <summary>Restores every cell mutated by displaced static map props back to the base nav grid.</summary>
        internal void ResetDynamicOverlay()
        {
            if (overlaySource == null) return;
            if (dirtyWalkCells != null)
            {
                for (int i = 0; i < dirtyWalkCells.Count; i++)
                {
                    int idx = dirtyWalkCells[i];
                    flags[idx] = overlaySource.flags[idx];
                    zones[idx] = overlaySource.zones[idx];
                    componentIds[idx] = overlaySource.componentIds[idx];
                    exteriorMask[idx] = overlaySource.exteriorMask[idx];
                }
                dirtyWalkCells.Clear();
            }
            if (dirtyStepCells != null)
            {
                for (int i = 0; i < dirtyStepCells.Count; i++)
                {
                    int idx = dirtyStepCells[i];
                    stepMask[idx] = overlaySource.stepMask[idx];
                }
                dirtyStepCells.Clear();
            }
        }

        /// <summary>
        /// Clears the baked static-obstacle nav cells under displaced prop <paramref name="propId"/>
        /// (cars, vending machines, benches, street lamps/signs, and trees) while strictly preserving
        /// solid buildings, cliffs, water, map borders, and cells still covered by another untouched prop.
        /// </summary>
        internal void UnblockStaticPropFootprint(int propId, ulong[] displacedPropMask)
        {
            if (overlaySource == null || !IsLoaded || (uint)propId >= (uint)props.Length) return;
            var prop = props[propId];
            if (MapPropDef.IsProceduralClutterKind(prop.Kind) || prop.Kind == MapPropKind.Manhole) return;

            unblockedScratch.Clear();

            if (prop.Kind == MapPropKind.Tree)
            {
                int centerCol = (int)MathF.Round((prop.Position.X - OriginX) / Cell);
                int centerRow = (int)MathF.Round((prop.Position.Y - OriginY) / Cell);
                for (int dr = -1; dr <= 0; dr++)
                for (int dc = -1; dc <= 0; dc++)
                {
                    int c = centerCol + dc;
                    int r = centerRow + dr;
                    if ((uint)c >= (uint)Width || (uint)r >= (uint)Height) continue;
                    int idx = r * Width + c;
                    if ((flags[idx] & NavTree) == 0) continue;
                    if (IsCellCoveredByUntouchedTree(c, r, propId, displacedPropMask)) continue;

                    bool wasTraversable = IsCellFlagTraversable(idx) && zones[idx] != ZoneOutside;
                    RecordWalkDirty(idx);
                    flags[idx] = (byte)(flags[idx] & ~NavTree);
                    if (!wasTraversable && IsCellFlagTraversable(idx) && zones[idx] != ZoneOutside)
                    {
                        exteriorMask[idx] = (ushort)(exteriorMask[idx] & ~(1 << zones[idx]));
                        unblockedScratch.Add(idx);
                    }
                }
            }
            else
            {
                float cos = MathF.Cos(prop.YawRad);
                float sin = MathF.Sin(prop.YawRad);
                float pad = Cell * 0.5f;
                float ext = MathF.Max(prop.HalfLength, prop.HalfWidth) + Cell;
                CellOf(prop.Position.X - ext, prop.Position.Y - ext, out int c0, out int r0);
                CellOf(prop.Position.X + ext, prop.Position.Y + ext, out int c1, out int r1);
                c0 = Math.Max(0, c0);
                r0 = Math.Max(0, r0);
                c1 = Math.Min(Width - 1, c1);
                r1 = Math.Min(Height - 1, r1);

                for (int r = r0; r <= r1; r++)
                for (int c = c0; c <= c1; c++)
                {
                    int idx = r * Width + c;
                    if (IsCellFlagTraversable(idx)) continue;
                    byte dz = dashZones[idx];
                    if (dz == ZoneOutside) continue;
                    if ((flags[idx] & (NavSightBlocked | NavTree)) != 0) continue;

                    var pt = CellCenter(c, r);
                    float dx = pt.X - prop.Position.X;
                    float dy = pt.Y - prop.Position.Y;
                    float lx = MathF.Abs(dx * cos + dy * sin);
                    float ly = MathF.Abs(-dx * sin + dy * cos);
                    if (lx > prop.HalfLength + pad || ly > prop.HalfWidth + pad) continue;
                    if (IsCellCoveredByUntouchedSolidProp(c, r, propId, displacedPropMask)) continue;

                    RecordWalkDirty(idx);
                    flags[idx] = (byte)(flags[idx] | NavWalkable);
                    zones[idx] = dz;
                    exteriorMask[idx] = (ushort)(exteriorMask[idx] & ~(1 << dz));
                    unblockedScratch.Add(idx);
                }
            }

            if (unblockedScratch.Count == 0) return;

            RecomputeNeighborhoodStepMasks(unblockedScratch);
            AssignComponentsAndRevertDisconnected(unblockedScratch);
        }

        static bool IsPropDisplaced(ulong[] mask, int propId)
        {
            if (mask == null) return false;
            int word = propId >> 6;
            return (uint)word < (uint)mask.Length && (mask[word] & (1UL << (propId & 63))) != 0UL;
        }

        bool IsCellCoveredByUntouchedTree(int col, int row, int excludePropId, ulong[] displacedPropMask)
        {
            var pt = CellCenter(col, row);
            float maxDelta = Cell * 1.6f;
            foreach (int i in QueryPropsInRadius(pt, maxDelta))
            {
                if (i == excludePropId || IsPropDisplaced(displacedPropMask, i)) continue;
                var other = props[i];
                if (other.Kind != MapPropKind.Tree) continue;
                if (MathF.Abs(other.Position.X - pt.X) > maxDelta || MathF.Abs(other.Position.Y - pt.Y) > maxDelta)
                    continue;
                int oc = (int)MathF.Round((other.Position.X - OriginX) / Cell);
                int orow = (int)MathF.Round((other.Position.Y - OriginY) / Cell);
                if (col >= oc - 1 && col <= oc && row >= orow - 1 && row <= orow)
                    return true;
            }
            return false;
        }

        bool IsCellCoveredByUntouchedSolidProp(int col, int row, int excludePropId, ulong[] displacedPropMask)
        {
            var pt = CellCenter(col, row);
            float pad = Cell * 0.5f;
            foreach (int i in QueryPropsInRadius(pt, pad))
            {
                if (i == excludePropId || IsPropDisplaced(displacedPropMask, i)) continue;
                var other = props[i];
                // Only ground-footprint solid props (cars, vending machines, benches) reserve shared cells;
                // street lamps/signs have wide overhead arms/crossbars that overhang parked cars and benches.
                if (other.Kind != MapPropKind.Car && other.Kind != MapPropKind.VendingMachine
                    && other.Kind != MapPropKind.Bench)
                    continue;
                float bound = MathF.Max(other.HalfLength, other.HalfWidth) + pad;
                float dx = pt.X - other.Position.X;
                float dy = pt.Y - other.Position.Y;
                if (MathF.Abs(dx) > bound || MathF.Abs(dy) > bound) continue;
                float cos = MathF.Cos(other.YawRad);
                float sin = MathF.Sin(other.YawRad);
                float lx = MathF.Abs(dx * cos + dy * sin);
                float ly = MathF.Abs(-dx * sin + dy * cos);
                if (lx <= other.HalfLength + pad && ly <= other.HalfWidth + pad)
                    return true;
            }
            return false;
        }

        void RecordWalkDirty(int idx)
        {
            if (flags[idx] == overlaySource.flags[idx]
                && zones[idx] == overlaySource.zones[idx]
                && componentIds[idx] == overlaySource.componentIds[idx]
                && exteriorMask[idx] == overlaySource.exteriorMask[idx])
            {
                dirtyWalkCells.Add(idx);
            }
        }

        void RecordStepDirty(int idx)
        {
            if (stepMask[idx] == overlaySource.stepMask[idx])
                dirtyStepCells.Add(idx);
        }

        void RecomputeNeighborhoodStepMasks(List<int> seedCells)
        {
            neighborScratch.Clear();
            neighborSetScratch.Clear();
            for (int i = 0; i < seedCells.Count; i++)
            {
                int idx = seedCells[i];
                int col = idx % Width;
                int row = idx / Width;
                for (int dr = -1; dr <= 1; dr++)
                for (int dc = -1; dc <= 1; dc++)
                {
                    int nc = col + dc;
                    int nr = row + dr;
                    if ((uint)nc >= (uint)Width || (uint)nr >= (uint)Height) continue;
                    int nIdx = nr * Width + nc;
                    if (neighborSetScratch.Add(nIdx))
                        neighborScratch.Add(nIdx);
                }
            }

            for (int i = 0; i < neighborScratch.Count; i++)
            {
                int nIdx = neighborScratch[i];
                int nc = nIdx % Width;
                int nr = nIdx / Width;
                byte newMask = 0;
                if (IsCellFlagTraversable(nIdx) && zones[nIdx] != ZoneOutside)
                {
                    for (int d = 0; d < StepDirs.Length; d++)
                    {
                        if (ComputeCanStepCells(nc, nr, nc + StepDirs[d].Dx, nr + StepDirs[d].Dy))
                            newMask |= (byte)(1 << d);
                    }
                }
                if (newMask != stepMask[nIdx])
                {
                    RecordStepDirty(nIdx);
                    stepMask[nIdx] = newMask;
                }
            }
        }

        void AssignComponentsAndRevertDisconnected(List<int> newlyWalkable)
        {
            compQueueScratch.Clear();
            for (int i = 0; i < newlyWalkable.Count; i++)
            {
                int idx = newlyWalkable[i];
                if (componentIds[idx] != 0) continue;
                int col = idx % Width;
                int row = idx / Width;
                byte mask = stepMask[idx];
                ushort foundComp = 0;
                for (int d = 0; d < StepDirs.Length; d++)
                {
                    if ((mask & (1 << d)) == 0) continue;
                    int nIdx = (row + StepDirs[d].Dy) * Width + (col + StepDirs[d].Dx);
                    if (componentIds[nIdx] != 0)
                    {
                        foundComp = componentIds[nIdx];
                        break;
                    }
                }
                if (foundComp != 0)
                {
                    componentIds[idx] = foundComp;
                    compQueueScratch.Enqueue(idx);
                }
            }

            while (compQueueScratch.Count > 0)
            {
                int cur = compQueueScratch.Dequeue();
                ushort cid = componentIds[cur];
                int col = cur % Width;
                int row = cur / Width;
                byte mask = stepMask[cur];
                for (int d = 0; d < StepDirs.Length; d++)
                {
                    if ((mask & (1 << d)) == 0) continue;
                    int nIdx = (row + StepDirs[d].Dy) * Width + (col + StepDirs[d].Dx);
                    if (componentIds[nIdx] != 0) continue;
                    componentIds[nIdx] = cid;
                    compQueueScratch.Enqueue(nIdx);
                }
            }

            // Safety guard: never leave an isolated component-0 walkable pocket (e.g. a prop perched on a high plinth).
            bool anyReverted = false;
            for (int i = 0; i < newlyWalkable.Count; i++)
            {
                int idx = newlyWalkable[i];
                if (componentIds[idx] != 0) continue;
                flags[idx] = overlaySource.flags[idx];
                zones[idx] = overlaySource.zones[idx];
                exteriorMask[idx] = overlaySource.exteriorMask[idx];
                anyReverted = true;
            }
            if (anyReverted)
                RecomputeNeighborhoodStepMasks(newlyWalkable);
        }
    }
}
