using System;
using System.Numerics;

namespace Fbt.Core
{
    public readonly struct MansionDoorDef
    {
        public readonly float LocalX;
        public readonly float LocalY;
        public readonly float Width;
        public readonly float ElevationY;
        /// <summary>True when wall runs North-South (passage goes West &lt;-&gt; East); false when wall runs East-West (passage goes North &lt;-&gt; South).</summary>
        public readonly bool AxisIsX;
        public readonly bool IsGrandMahogany;

        public MansionDoorDef(float localX, float localY, float width, float elevationY, bool axisIsX, bool isGrandMahogany = false)
        {
            LocalX = localX;
            LocalY = localY;
            Width = width;
            ElevationY = elevationY;
            AxisIsX = axisIsX;
            IsGrandMahogany = isGrandMahogany;
        }
    }

    public sealed partial class MapNavGrid
    {
        /// <summary>
        /// Single source of truth for the full-scale playable 2-story Tohno Mansion interior (<see cref="ZoneMansion"/>):
        /// 115.20 × 79.36 m (180 × 124 nav cells) hosted on a dedicated <see cref="MansionSubGrid"/> far south of Fuyuki
        /// so <c>fuyuki.nav.bytes</c> stays compact while supporting 14+ rooms, 5 staircases, and 24 enterable swinging doors.
        /// </summary>
        public static readonly Vector2 MansionCenter = new Vector2(0f, -24000f);
        public const float MansionHalfWidth = 5760f;    // 57.60 m half-width (115.20 m total, 180 nav cells)
        public const float MansionHalfDepth = 3968f;    // 39.68 m half-depth (79.36 m total, 124 nav cells)
        public const float MansionInnerHalfW = 5696f;   // 56.96 m (0.64 m outer walls at ±56.96..±57.60 m)
        public const float MansionInnerHalfD = 3904f;   // 39.04 m (0.64 m outer walls at ±39.04..±39.68 m)
        public const float MansionGroundHeight = 256f;  // 1st floor: 2.56 m
        public const float MansionUpperHeight = 576f;   // 2nd floor: 5.76 m (+3.20 m rise)

        // Grand Hall & Mezzanine layout (local Source units, exact multiples of 64 u).
        public const float MansionFoyerSouthY = -2112f;     // South Foyer wall at -2176..-2112 (South Forecourt below -2176)
        public const float MansionFoyerHalfW = 1216f;       // 24.32 m wide open Grand Entrance Foyer
        public const float MansionBalconyInnerX = 1280f;    // 0.64 m balustrade strip at ±1216..±1280
        public const float MansionBalconyOuterX = 1600f;    // 3.20 m wide mezzanine galleries (±1280..±1600)
        public const float MansionWingInnerX = 1664f;       // 0.64 m Grand Hall/Wing wall at ±1600..±1664

        public const float MansionMainStairHalfW = 320f;    // 6.40 m wide central grand staircase
        public const float MansionMainStairRailOuterX = 384f;
        public const float MansionMainStairSouthY = 192f;   // +1.92 m
        public const float MansionMainStairNorthY = 960f;   // +9.60 m (7.68 m run = 12 cells, 26.7 u/cell rise)
        public const float MansionBayNorthY = 896f;         // +8.96 m (0.64 m north balcony rail at 896..960)
        public const float MansionNorthLandingTopY = 1600f; // +16.00 m (North Grand Backdrop wall at 1600..1664)

        public const float MansionArchSouthY = -1408f;      // -14.08 m
        public const float MansionArchNorthY = -768f;       // -7.68 m (6.40 m wide monumental ground archways to West/East wings)
        public const float MansionBalconySouthY = -576f;    // -5.76 m (1.92 m solid arch pier at -768..-576)

        // Wing & Courtyard divisions (local Source units, exact multiples of 64 u).
        public const float MansionSouthWingWallY = -1664f;  // -1664..-1600 divides SW Ballroom / SE Wing from Mid Wings
        public const float MansionMidSplitX = 3904f;        // ±3904..±3968 divides Parlor/Conservatory, Dining/Library, Akiha/Shiki suites
        public const float MansionTatamiWallX = 3648f;      // +3648..+3712 divides SE Servants' Hall from Kohaku's Tatami Room
        public const float MansionNorthWingWallY = 832f;    // +832..+896 divides Mid Wings from NW/NE Stairwell Hallways
        public const float MansionUpperSuiteWallY = 1664f;  // +1664..+1728 separates 1F NW/NE Hallway from 2F Akiha/Shiki Suites
        public const float MansionGardenHalfW = 1856f;      // ±1856..±1920 walls flanking North Rear Rose Garden (37.12 × 22.40 m)
        public const float MansionGardenTerraceOuterX = 2432f; // ±2432..±2496 separates Garden Terrace Stairs from 2F Suites

        // Secondary staircases (all 12 cells = 7.68 m run, 26.7 u/cell smooth slope!).
        public const float MansionWingStairTopX = 2432f;    // ±2432..±3200 (2F Vestibule -> 1F NW/NE Ground Hallway)
        public const float MansionWingStairBotX = 3200f;
        public const float MansionWingStairSouthY = 1024f;  // +1024..+1472 (4.48 m wide wing stairs)
        public const float MansionWingStairNorthY = 1472f;
        public const float MansionGardenStairSouthY = 2112f;// +2112..+2880 (2F Vestibule -> 1F North Rose Garden Terrace)
        public const float MansionGardenStairNorthY = 2880f;

        /// <summary>All 24 enterable swinging double doors across both floors (shared by nav, wall cutouts &amp; door animator).</summary>
        public static readonly MansionDoorDef[] MansionDoors =
        {
            // 1. Main Grand Entrance Double Doors (South Forecourt <-> Grand Foyer)
            new MansionDoorDef(0f, -2144f, 384f, MansionGroundHeight, axisIsX: false, isGrandMahogany: true),
            // 2-3. South Forecourt <-> SW Ballroom & SE Servants' Hall
            new MansionDoorDef(-1632f, -2944f, 320f, MansionGroundHeight, axisIsX: true),
            new MansionDoorDef(1632f, -2944f, 320f, MansionGroundHeight, axisIsX: true),
            // 4-7. Mid Wings <-> South Wings (Ballroom / Servants / Tatami)
            new MansionDoorDef(-2816f, -1632f, 256f, MansionGroundHeight, axisIsX: false),
            new MansionDoorDef(-4864f, -1632f, 256f, MansionGroundHeight, axisIsX: false),
            new MansionDoorDef(2816f, -1632f, 256f, MansionGroundHeight, axisIsX: false),
            new MansionDoorDef(4864f, -1632f, 256f, MansionGroundHeight, axisIsX: false),
            // 8. SE Servants' Hall <-> Kohaku's Tatami Tea Pavilion
            new MansionDoorDef(3680f, -2816f, 256f, MansionGroundHeight, axisIsX: true),
            // 9-12. West Parlor <-> Conservatory & East Dining <-> Great Library (2 doors each)
            new MansionDoorDef(-3936f, -1088f, 256f, MansionGroundHeight, axisIsX: true),
            new MansionDoorDef(-3936f, 320f, 256f, MansionGroundHeight, axisIsX: true),
            new MansionDoorDef(3936f, -1088f, 256f, MansionGroundHeight, axisIsX: true),
            new MansionDoorDef(3936f, 320f, 256f, MansionGroundHeight, axisIsX: true),
            // 13-16. Mid Wings <-> NW/NE Ground Stairwell Hallways
            new MansionDoorDef(-3520f, 864f, 256f, MansionGroundHeight, axisIsX: false),
            new MansionDoorDef(-4864f, 864f, 256f, MansionGroundHeight, axisIsX: false),
            new MansionDoorDef(3520f, 864f, 256f, MansionGroundHeight, axisIsX: false),
            new MansionDoorDef(4864f, 864f, 256f, MansionGroundHeight, axisIsX: false),
            // 17-18. Grand Hall 2F North Landing <-> NW/NE 2F Upper Vestibules
            new MansionDoorDef(-1632f, 1280f, 256f, MansionUpperHeight, axisIsX: true),
            new MansionDoorDef(1632f, 1280f, 256f, MansionUpperHeight, axisIsX: true),
            // 19-20. NW/NE 2F Upper Vestibules <-> Akiha's Salon & East Guest Suite
            new MansionDoorDef(-2464f, 1920f, 256f, MansionUpperHeight, axisIsX: true),
            new MansionDoorDef(2464f, 1920f, 256f, MansionUpperHeight, axisIsX: true),
            // 21-22. Akiha's Salon <-> Akiha's Study & East Guest Suite <-> Shiki's Bedroom
            new MansionDoorDef(-3936f, 2816f, 256f, MansionUpperHeight, axisIsX: true),
            new MansionDoorDef(3936f, 2816f, 256f, MansionUpperHeight, axisIsX: true),
            // 23-24. NW/NE Garden Terrace Landings <-> North Rear Rose Garden
            new MansionDoorDef(-1888f, 3296f, 320f, MansionGroundHeight, axisIsX: true),
            new MansionDoorDef(1888f, 3296f, 320f, MansionGroundHeight, axisIsX: true),
        };

        // Default Grand Foyer spawn (facing North toward the grand staircase) & competitive wing team spawns.
        public static Vector2 MansionFoyerSpawn => new Vector2(MansionCenter.X, MansionCenter.Y - 1024f);
        public static Vector2 MansionTeamSpawn(int team) => new Vector2(
            MansionCenter.X + (team == 1 ? 640f : -640f),
            MansionCenter.Y - 1024f);

        internal MapNavGrid mansionSubGrid;
        public MapNavGrid MansionSubGrid => mansionSubGrid;

        public static bool IsInsideMansionBounds(float x, float y, float pad = 0f) =>
            MathF.Abs(x - MansionCenter.X) <= MansionHalfWidth + pad
            && MathF.Abs(y - MansionCenter.Y) <= MansionHalfDepth + pad;

        internal bool TryGetMansionSubGrid(float x, float y, out MapNavGrid sub)
        {
            if (mansionSubGrid != null && IsInsideMansionBounds(x, y, 512f))
            {
                sub = mansionSubGrid;
                return true;
            }
            sub = null;
            return false;
        }

        static bool IsInsideAnyMansionDoor(float lx, float ly)
        {
            for (int i = 0; i < MansionDoors.Length; i++)
            {
                var d = MansionDoors[i];
                float half = d.Width * 0.5f;
                if (d.AxisIsX)
                {
                    if (MathF.Abs(lx - d.LocalX) <= 34f && MathF.Abs(ly - d.LocalY) < half)
                        return true;
                }
                else
                {
                    if (MathF.Abs(ly - d.LocalY) <= 34f && MathF.Abs(lx - d.LocalX) < half)
                        return true;
                }
            }
            return false;
        }

        /// <summary>
        /// Evaluates nav cell flags (<see cref="NavWalkable"/> / <see cref="NavSightBlocked"/>) for a point in
        /// the expanded 115.20 × 79.36 m Tohno Mansion interior (<see cref="ZoneMansion"/>).
        /// </summary>
        public static bool TrySampleMansionNavCell(float x, float y, out byte cellFlags)
        {
            float lx = x - MansionCenter.X;
            float ly = y - MansionCenter.Y;
            float ax = MathF.Abs(lx);

            if (ax > MansionHalfWidth || MathF.Abs(ly) > MansionHalfDepth)
            {
                cellFlags = 0;
                return false;
            }

            // Outer perimeter masonry walls (sight-blocking).
            if (ax >= MansionInnerHalfW || MathF.Abs(ly) >= MansionInnerHalfD)
            {
                cellFlags = NavSightBlocked;
                return true;
            }

            // Any of the 24 enterable swinging double doorways is always cleanly walkable!
            if (IsInsideAnyMansionDoor(lx, ly))
            {
                cellFlags = NavWalkable;
                return true;
            }

            // =====================================================================
            // 1. HORIZONTAL & VERTICAL STRUCTURAL WALLS (SIGHT-BLOCKED)
            // =====================================================================

            // South Foyer Wall separating South Forecourt from Grand Foyer (door #1 punches through at lx=0).
            if (ax < MansionBalconyOuterX && ly >= MansionFoyerSouthY - 64f && ly < MansionFoyerSouthY)
            {
                cellFlags = NavSightBlocked;
                return true;
            }

            // North Grand Hall Exterior Backdrop Wall (towering arched window wall separating 2F North Landing from Rose Garden).
            if (ax < MansionGardenHalfW + 64f && ly >= MansionNorthLandingTopY && ly < MansionNorthLandingTopY + 64f)
            {
                cellFlags = NavSightBlocked;
                return true;
            }

            // Grand Hall <-> Wing Main Vertical Walls (|lx| ∈ [1600, 1664], ly ∈ [-3904, +1664]).
            if (ax >= MansionBalconyOuterX && ax < MansionWingInnerX && ly < MansionNorthLandingTopY + 64f)
            {
                // Monumental 6.40 m Grand Side Archways (open ground passage Foyer <-> West Parlor / East Dining).
                if (ly >= MansionArchSouthY && ly < MansionArchNorthY)
                {
                    cellFlags = NavWalkable;
                    return true;
                }
                cellFlags = NavSightBlocked;
                return true;
            }

            // South Wing Cross Wall separating SW Ballroom / SE Wing from Mid Wings (ly ∈ [-1664, -1600]).
            if (ax >= MansionWingInnerX && ly >= MansionSouthWingWallY && ly < MansionSouthWingWallY + 64f)
            {
                cellFlags = NavSightBlocked;
                return true;
            }

            // Wing North Cross Wall separating Mid Wings from NW/NE Stairwell Hallways (ly ∈ [+832, +896]).
            if (ax >= MansionWingInnerX && ly >= MansionNorthWingWallY && ly < MansionNorthWingWallY + 64f)
            {
                cellFlags = NavSightBlocked;
                return true;
            }

            // Upper Wing Suite South Wall separating 1F NW/NE Hallway & Wing Stairs from 2F Akiha/Shiki Suites (ly ∈ [+1664, +1728]).
            if (ax >= MansionGardenTerraceOuterX && ly >= MansionUpperSuiteWallY && ly < MansionUpperSuiteWallY + 64f)
            {
                cellFlags = NavSightBlocked;
                return true;
            }

            // Rose Garden Flanking Walls (|lx| ∈ [1856, 1920], ly ∈ [+1664, +3904]).
            if (ax >= MansionGardenHalfW && ax < MansionGardenHalfW + 64f && ly >= MansionNorthLandingTopY + 64f)
            {
                cellFlags = NavSightBlocked;
                return true;
            }

            // Garden Terrace / Upper Suite Dividing Wall (|lx| ∈ [2432, 2496], ly ∈ [+1664, +3904]).
            if (ax >= MansionGardenTerraceOuterX && ax < MansionGardenTerraceOuterX + 64f && ly >= MansionNorthLandingTopY + 64f)
            {
                cellFlags = NavSightBlocked;
                return true;
            }

            // Mid-Wing Dividing Walls (Parlor/Conservatory, Dining/Library on 1F; Akiha Salon/Study & Guest/Shiki Bedroom on 2F).
            if (ax >= MansionMidSplitX && ax < MansionMidSplitX + 64f)
            {
                if ((ly >= MansionSouthWingWallY + 64f && ly < MansionNorthWingWallY)
                    || ly >= MansionUpperSuiteWallY + 64f)
                {
                    cellFlags = NavSightBlocked;
                    return true;
                }
            }

            // SE Wing Dividing Wall (Servants' Hall <-> Kohaku's Tatami Tea Pavilion).
            if (lx >= MansionTatamiWallX && lx < MansionTatamiWallX + 64f && ly < MansionSouthWingWallY)
            {
                cellFlags = NavSightBlocked;
                return true;
            }

            // =====================================================================
            // 2. GRAND HALL, STAIRCASE, MEZZANINE BALCONIES & ARCHWAY PIERS
            // =====================================================================

            if (ax < MansionBalconyOuterX && ly >= MansionFoyerSouthY && ly < MansionNorthLandingTopY)
            {
                // North 2nd-floor central landing.
                if (ly >= MansionMainStairNorthY)
                {
                    cellFlags = NavWalkable;
                    return true;
                }

                // Central grand staircase & flanking wooden balustrade rails (non-sight-blocking).
                if (ly >= MansionMainStairSouthY && ax < MansionMainStairRailOuterX)
                {
                    cellFlags = ax < MansionMainStairHalfW ? NavWalkable : (byte)0;
                    return true;
                }

                // North balcony edge balustrade above ground-floor flanking bays.
                if (ly >= MansionBayNorthY && ax >= MansionMainStairRailOuterX && ax < MansionBalconyInnerX)
                {
                    cellFlags = 0;
                    return true;
                }

                // West & East Mezzanine Balconies (2F) + inner balustrades (1216..1280).
                if (ax >= MansionFoyerHalfW && ly >= MansionBalconySouthY)
                {
                    cellFlags = ax >= MansionBalconyInnerX ? NavWalkable : (byte)0;
                    return true;
                }

                // Solid archway piers between balcony south ends (-576) and ground archways (-768),
                // plus lower wing-wall strip south of archways (-2112..-1408).
                if (ax >= MansionFoyerHalfW && ly < MansionBalconySouthY)
                {
                    if (ly >= MansionArchSouthY && ly < MansionArchNorthY)
                    {
                        cellFlags = NavWalkable;
                        return true;
                    }
                    cellFlags = NavSightBlocked;
                    return true;
                }

                // Right-bay alcove sofa & table nook (iconic Image 3 corner).
                if (lx >= 960f && ly >= 640f && ly < MansionBayNorthY)
                {
                    cellFlags = 0;
                    return true;
                }

                cellFlags = NavWalkable;
                return true;
            }

            // =====================================================================
            // 3. NW/NE STAIRWELL HALLWAYS, WING STAIRS & GARDEN TERRACE STAIRS
            // =====================================================================

            // 2F Upper Vestibules & NW/NE Interior Wing Staircases (|lx| >= 1664, ly ∈ [+896, +1664]).
            if (ax >= MansionWingInnerX && ly >= MansionNorthWingWallY + 64f && ly < MansionUpperSuiteWallY)
            {
                // Solid strip under 2F vestibule south edge (896..960) & stair balustrades (896..1024 and 1472..1664).
                if (ax < MansionWingStairTopX)
                {
                    cellFlags = ly >= MansionMainStairNorthY ? NavWalkable : (byte)0;
                    return true;
                }
                if (ax < MansionWingStairBotX)
                {
                    cellFlags = (ly >= MansionWingStairSouthY && ly < MansionWingStairNorthY) ? NavWalkable : (byte)0;
                    return true;
                }
                // 1F NW/NE Ground Hallway (|lx| >= 3200, ly ∈ [+896, +1664]).
                cellFlags = NavWalkable;
                return true;
            }

            // NW/NE Garden Terrace Stairways & Landings (|lx| ∈ [1920, 2432], ly ∈ [+1664, +3904]).
            if (ax >= MansionGardenHalfW + 64f && ax < MansionGardenTerraceOuterX && ly >= MansionNorthLandingTopY + 64f)
            {
                cellFlags = NavWalkable;
                return true;
            }

            // =====================================================================
            // 4. INTERIOR LANDMARK FURNITURE & TACTICAL COVER (WIDE AISLES EVERYWHERE)
            // =====================================================================

            // North Rear Rose Garden central marble fountain (lx ∈ [-320, +320], ly ∈ [+2496, +3136], circular).
            if (ax < MansionGardenHalfW && ly >= MansionNorthLandingTopY + 64f)
            {
                float fx = lx;
                float fy = ly - 2816f;
                if (fx * fx + fy * fy <= 320f * 320f)
                {
                    cellFlags = 0; // Low ornate fountain basin: walkable around, preserves sight across the rose garden!
                    return true;
                }
                cellFlags = NavWalkable;
                return true;
            }

            // West Parlor fireplace hearth (against lx = -3904 wall) & central Victorian tea table.
            if (lx <= -3712f && lx > -3904f && ly >= -576f && ly < -192f)
            {
                cellFlags = NavSightBlocked;
                return true;
            }
            if (lx >= -2944f && lx < -2688f && ly >= -512f && ly < -256f)
            {
                cellFlags = 0;
                return true;
            }

            // West Conservatory central botanical palm planter island.
            if (lx >= -4992f && lx < -4672f && ly >= -576f && ly < -192f)
            {
                cellFlags = 0;
                return true;
            }

            // SW Ballroom concert piano dais (west end) & 2 decorative ballroom colonnade pillars.
            if (lx <= -5120f && ly >= -3008f && ly < -2560f)
            {
                cellFlags = 0;
                return true;
            }
            if (lx >= -3776f && lx < -3584f && ((ly >= -2432f && ly < -2240f) || (ly >= -3328f && ly < -3136f)))
            {
                cellFlags = NavSightBlocked;
                return true;
            }

            // East Grand Dining Hall monumental banquet table (2.56 × 8.96 m, leaving > 6 m aisles all around!).
            if (lx >= 2688f && lx < 2944f && ly >= -832f && ly < 64f)
            {
                cellFlags = 0;
                return true;
            }

            // East Great Library tactical freestanding tall bookshelf stacks (sight-blocking cover with wide 3.8 m aisles!).
            if (lx >= 4672f && lx < 4992f && ((ly >= -1088f && ly < -512f) || (ly >= -64f && ly < 448f)))
            {
                cellFlags = NavSightBlocked;
                return true;
            }

            // SE Servants' Kitchen central island counter.
            if (lx >= 2496f && lx < 2880f && ly >= -2944f && ly < -2624f)
            {
                cellFlags = 0;
                return true;
            }

            // SE Kohaku's Tatami Tea Room low chabudai tea table.
            if (lx >= 4608f && lx < 4864f && ly >= -2944f && ly < -2688f)
            {
                cellFlags = 0;
                return true;
            }

            // NW Akiha's Salon tea table & Akiha's Study grand desk.
            if (lx >= -3328f && lx < -3072f && ly >= 2688f && ly < 2944f)
            {
                cellFlags = 0;
                return true;
            }
            if (lx >= -5056f && lx < -4672f && ly >= 2880f && ly < 3136f)
            {
                cellFlags = 0;
                return true;
            }

            // NE Shiki's Bedroom canopy bed (against north-east wall).
            if (lx >= 5184f && ly >= 2880f && ly < 3328f)
            {
                cellFlags = 0;
                return true;
            }

            cellFlags = NavWalkable;
            return true;
        }

        /// <summary>
        /// Continuous height evaluation (Source units) for the 115.20 × 79.36 m Tohno Mansion.
        /// Guarantees dead-flat 256 u (1F) and 576 u (2F) floors and 5 smooth monotonic stair ramps (26.7 u/cell).
        /// </summary>
        public static float SampleMansionHeight(float x, float y)
        {
            float lx = x - MansionCenter.X;
            float ly = y - MansionCenter.Y;
            float ax = MathF.Abs(lx);

            // 1. Central Grand Staircase ramp (lx ∈ [-384, +384], ly ∈ [+192, +960]).
            if (ax <= MansionMainStairRailOuterX && ly >= MansionMainStairSouthY && ly <= MansionMainStairNorthY)
            {
                float t = Math.Clamp((ly - MansionMainStairSouthY) / (MansionMainStairNorthY - MansionMainStairSouthY), 0f, 1f);
                return MansionGroundHeight + (MansionUpperHeight - MansionGroundHeight) * t;
            }

            // 2. Grand Hall 2F North Landing (lx ∈ [-1632, +1632], ly ∈ [+928, +1632]).
            if (ax <= MansionBalconyOuterX + 32f && ly >= MansionMainStairNorthY - 32f && ly <= MansionNorthLandingTopY + 32f)
                return MansionUpperHeight;

            // 3. Grand Hall 2F West & East Mezzanine Balconies (|lx| ∈ [1248, 1632], ly ∈ [-608, +960]).
            if (ax >= MansionFoyerHalfW + 32f && ax <= MansionBalconyOuterX + 32f && ly >= MansionBalconySouthY - 32f && ly <= MansionMainStairNorthY)
                return MansionUpperHeight;

            // 4. NW & NE 2F Upper Vestibules (|lx| ∈ [1632, 2432] along wing stairs, extending to 2464 through Doors #19/#20 at ly ∈ [1664, 2112]).
            float vestMaxX = ly >= MansionUpperSuiteWallY ? MansionGardenTerraceOuterX + 32f : MansionWingStairTopX;
            if (ax >= MansionBalconyOuterX + 32f && ax <= vestMaxX && ly >= MansionMainStairNorthY - 32f && ly <= MansionGardenStairSouthY)
            {
                // Keep North Rose Garden side (|lx| < 1888, ly > 1632) cleanly at 1F height!
                if (!(ax < MansionGardenHalfW + 32f && ly > MansionNorthLandingTopY + 32f))
                    return MansionUpperHeight;
            }

            // 5. NW & NE 2F Akiha & Shiki Upper Suites (|lx| >= 2464, ly >= +1696).
            if (ax >= MansionGardenTerraceOuterX + 32f && ly >= MansionUpperSuiteWallY + 32f)
                return MansionUpperHeight;

            // 6. NW & NE Interior Wing Staircases (|lx| ∈ [2432, 3200], ly ∈ [+992, +1504]).
            if (ax >= MansionWingStairTopX && ax <= MansionWingStairBotX && ly >= MansionWingStairSouthY - 32f && ly <= MansionWingStairNorthY + 32f)
            {
                float t = Math.Clamp((MansionWingStairBotX - ax) / (MansionWingStairBotX - MansionWingStairTopX), 0f, 1f);
                return MansionGroundHeight + (MansionUpperHeight - MansionGroundHeight) * t;
            }

            // 7. NW & NE Garden Terrace Staircases (|lx| ∈ [1888, 2464], ly ∈ [+2112, +2880]).
            if (ax >= MansionGardenHalfW + 32f && ax <= MansionGardenTerraceOuterX + 32f && ly >= MansionGardenStairSouthY && ly <= MansionGardenStairNorthY)
            {
                float t = Math.Clamp((MansionGardenStairNorthY - ly) / (MansionGardenStairNorthY - MansionGardenStairSouthY), 0f, 1f);
                return MansionGroundHeight + (MansionUpperHeight - MansionGroundHeight) * t;
            }

            return MansionGroundHeight;
        }

        /// <summary>Builds the dedicated 180 × 124 (360 × 248 height) <see cref="MapNavGrid"/> for the expanded Tohno Mansion.</summary>
        public static MapNavGrid BuildMansionSubGrid()
        {
            const float cell = 64f;
            const float hcell = 32f;
            int navW = (int)MathF.Round((MansionHalfWidth * 2f) / cell);   // 180
            int navH = (int)MathF.Round((MansionHalfDepth * 2f) / cell);   // 124
            int hw = navW * 2;                                             // 360
            int hh = navH * 2;                                             // 248
            float ox = MansionCenter.X - MansionHalfWidth;                 // -5760
            float oy = MansionCenter.Y - MansionHalfDepth;                 // -27968

            var flags = new byte[navW * navH];
            var zones = new byte[navW * navH];
            var hgrid = new float[hw * hh];

            for (int r = 0; r < navH; r++)
            {
                float cy = oy + (r + 0.5f) * cell;
                int rowOff = r * navW;
                for (int c = 0; c < navW; c++)
                {
                    float cx = ox + (c + 0.5f) * cell;
                    if (!TrySampleMansionNavCell(cx, cy, out byte cf)) continue;
                    zones[rowOff + c] = ZoneMansion;
                    flags[rowOff + c] = cf;
                }
            }

            for (int r = 0; r < hh; r++)
            {
                float hy = oy + (r + 0.5f) * hcell;
                int rowOff = r * hw;
                for (int c = 0; c < hw; c++)
                {
                    float hx = ox + (c + 0.5f) * hcell;
                    hgrid[rowOff + c] = SampleMansionHeight(hx, hy);
                }
            }

            return Create(navW, navH, cell, ox, oy, hw, hh, hcell, flags, zones, hgrid);
        }

        // Attaches the dedicated 115.20 × 79.36 m Tohno Mansion sub-grid whenever a Fuyuki map nav grid is loaded.
        void EnsureDefaultMansionZone()
        {
            if (mansionSubGrid != null) return;
            // Only attach onto full map grids (avoid recursive self-attach or tiny unit-test grids).
            if (Width < 100 || Height < 100 || ZoneIdSelf(MansionCenter.X, MansionCenter.Y) == ZoneMansion)
                return;
            mansionSubGrid = BuildMansionSubGrid();
        }

        byte ZoneIdSelf(float x, float y)
        {
            if (!IsLoaded) return ZoneOutside;
            int idx = CellIndex(x, y);
            return idx >= 0 ? zones[idx] : ZoneOutside;
        }
    }
}
