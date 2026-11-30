using System;
using UnityEngine;

namespace Fbt.Tools
{
    public static partial class FuyukiStairsBuilder
    {
        public static readonly StairFlightSpec[] Flights =
        {
            new StairFlightSpec
            {
                Name = "Stair_01_ChurchWest",
                BottomXZ = new Vector2(63.40f, -1.40f),
                TopXZ = new Vector2(67.44f, -1.40f),
                LowY = 2.56f, HighY = 3.84f, Width = 4.2f, PavingStyle = 5,
            },
            new StairFlightSpec
            {
                Name = "Stair_02_ChurchSouth",
                BottomXZ = new Vector2(70.30f, -8.20f),
                TopXZ = new Vector2(70.30f, -5.00f),
                LowY = 2.56f, HighY = 3.84f, Width = 3.4f, PavingStyle = 5,
            },
            new StairFlightSpec
            {
                Name = "Stair_03_ChurchNorth",
                BottomXZ = new Vector2(73.80f, 10.28f),
                TopXZ = new Vector2(73.80f, 7.28f),
                LowY = 2.56f, HighY = 3.84f, Width = 3.0f, PavingStyle = 5,
            },
            new StairFlightSpec
            {
                Name = "Stair_04_NEBridgeEast",
                BottomXZ = new Vector2(21.60f, 49.20f),
                TopXZ = new Vector2(24.40f, 49.20f),
                LowY = 1.28f, HighY = 2.56f, Width = 3.40f, PavingStyle = 0,
            },
            new StairFlightSpec
            {
                Name = "Stair_05_NEHarbor",
                BottomXZ = new Vector2(28.00f, 66.80f),
                TopXZ = new Vector2(28.00f, 64.00f),
                LowY = 1.28f, HighY = 2.56f, Width = 3.40f, PavingStyle = 0,
            },
            new StairFlightSpec
            {
                Name = "Stair_18_NEPortApproach",
                BottomXZ = new Vector2(65.00f, 68.40f),
                TopXZ = new Vector2(65.00f, 65.20f),
                LowY = 2.56f, HighY = 3.84f, Width = 3.40f, PavingStyle = 0,
            },
            new StairFlightSpec
            {
                Name = "Stair_19_NEHarborQuay",
                BottomXZ = new Vector2(43.40f, 69.50f),
                TopXZ = new Vector2(46.20f, 69.50f),
                LowY = 1.28f, HighY = 2.56f, Width = 3.20f, PavingStyle = 0,
            },
            new StairFlightSpec
            {
                Name = "Stair_20_ParkBridgeWest",
                BottomXZ = new Vector2(0.40f, 49.30f),
                TopXZ = new Vector2(-2.60f, 49.30f),
                LowY = 1.28f, HighY = 2.56f, Width = 3.30f, PavingStyle = 3,
            },
            new StairFlightSpec
            {
                Name = "Stair_21_ParkNorthWaterfront",
                BottomXZ = new Vector2(0.40f, 69.80f),
                TopXZ = new Vector2(-2.60f, 69.80f),
                LowY = 1.28f, HighY = 2.56f, Width = 2.90f, PavingStyle = 3,
            },
            new StairFlightSpec
            {
                Name = "Stair_22_NEHousesTerrace",
                BottomXZ = new Vector2(66.80f, 40.20f),
                TopXZ = new Vector2(69.60f, 40.20f),
                LowY = 2.56f, HighY = 3.84f, Width = 3.40f, PavingStyle = 3,
            },
            new StairFlightSpec
            {
                Name = "Stair_08a_SouthRiverWestSouth",
                BottomXZ = new Vector2(-4.56f, -5.68f),
                TopXZ = new Vector2(-7.44f, -5.68f),
                LowY = 1.28f, HighY = 2.56f, Width = 3.52f, PavingStyle = 3,
            },
            new StairFlightSpec
            {
                Name = "Stair_08b_SouthRiverWestNorth",
                BottomXZ = new Vector2(-4.56f, 10.64f),
                TopXZ = new Vector2(-7.44f, 10.64f),
                LowY = 1.28f, HighY = 2.56f, Width = 3.52f, PavingStyle = 3,
            },
            new StairFlightSpec
            {
                Name = "Stair_09_SouthRiverEastSouth",
                BottomXZ = new Vector2(17.52f, -5.68f),
                TopXZ = new Vector2(20.40f, -5.68f),
                LowY = 1.28f, HighY = 2.56f, Width = 3.52f, PavingStyle = 3,
            },
            new StairFlightSpec
            {
                Name = "Stair_09b_SouthRiverEastNorth",
                BottomXZ = new Vector2(17.52f, 10.64f),
                TopXZ = new Vector2(20.40f, 10.64f),
                LowY = 1.28f, HighY = 2.56f, Width = 3.52f, PavingStyle = 3,
            },
            new StairFlightSpec
            {
                Name = "Stair_12a_SouthRiverWaterWS",
                BottomXZ = new Vector2(-0.08f, -5.68f),
                TopXZ = new Vector2(-2.64f, -5.68f),
                LowY = 0.00f, HighY = 1.28f, Width = 3.52f, PavingStyle = 1,
            },
            new StairFlightSpec
            {
                Name = "Stair_12b_SouthRiverWaterWN",
                BottomXZ = new Vector2(-0.08f, 10.64f),
                TopXZ = new Vector2(-2.64f, 10.64f),
                LowY = 0.00f, HighY = 1.28f, Width = 3.52f, PavingStyle = 1,
            },
            new StairFlightSpec
            {
                Name = "Stair_12c_SouthRiverWaterES",
                BottomXZ = new Vector2(13.04f, -5.68f),
                TopXZ = new Vector2(15.60f, -5.68f),
                LowY = 0.00f, HighY = 1.28f, Width = 3.52f, PavingStyle = 1,
            },
            new StairFlightSpec
            {
                Name = "Stair_12d_SouthRiverWaterEN",
                BottomXZ = new Vector2(13.04f, 10.64f),
                TopXZ = new Vector2(15.60f, 10.64f),
                LowY = 0.00f, HighY = 1.28f, Width = 3.52f, PavingStyle = 1,
            },
            new StairFlightSpec
            {
                Name = "Stair_10_SchoolBack",
                BottomXZ = new Vector2(-60.40f, 22.48f),
                TopXZ = new Vector2(-60.40f, 19.60f),
                LowY = 2.56f, HighY = 3.84f, Width = 2.88f, PavingStyle = 0,
            },
            new StairFlightSpec
            {
                Name = "Stair_13_SchoolWestPark",
                BottomXZ = new Vector2(-68.72f, 9.84f),
                TopXZ = new Vector2(-65.84f, 9.84f),
                LowY = 2.56f, HighY = 3.84f, Width = 2.88f, PavingStyle = 0,
            },
            new StairFlightSpec
            {
                Name = "Stair_14a_RyuudouEastLower",
                BottomXZ = new Vector2(-63.28f, 24.08f), TopXZ = new Vector2(-67.76f, 24.08f),
                LowY = 2.56f, HighY = 5.12f, Width = 4.48f, PavingStyle = 5,
            },
            new StairFlightSpec
            {
                Name = "Stair_14b_RyuudouEastUpper",
                BottomXZ = new Vector2(-69.04f, 24.08f), TopXZ = new Vector2(-73.20f, 24.08f),
                LowY = 5.12f, HighY = 7.68f, Width = 4.48f, PavingStyle = 5,
            },
            new StairFlightSpec
            {
                Name = "Stair_15a_RyuudouNorthUpper",
                BottomXZ = new Vector2(-77.36f, 38.16f), TopXZ = new Vector2(-77.36f, 34.00f),
                LowY = 5.12f, HighY = 7.68f, Width = 3.52f, PavingStyle = 5,
            },
            new StairFlightSpec
            {
                Name = "Stair_15b_RyuudouNorthLower",
                BottomXZ = new Vector2(-77.36f, 43.92f), TopXZ = new Vector2(-77.36f, 39.76f),
                LowY = 2.56f, HighY = 5.12f, Width = 3.52f, PavingStyle = 5,
            },
            new StairFlightSpec
            {
                Name = "Stair_17a_RyuudouSouthUpper",
                BottomXZ = new Vector2(-77.36f, 11.28f), TopXZ = new Vector2(-77.36f, 15.44f),
                LowY = 5.12f, HighY = 7.68f, Width = 3.52f, PavingStyle = 5,
            },
            new StairFlightSpec
            {
                Name = "Stair_17b_RyuudouSouthLower",
                BottomXZ = new Vector2(-77.36f, 5.52f), TopXZ = new Vector2(-77.36f, 9.68f),
                LowY = 2.56f, HighY = 5.12f, Width = 3.52f, PavingStyle = 5,
            },
            new StairFlightSpec
            {
                Name = "Stair_16_NWEmiyaGrove",
                BottomXZ = new Vector2(-73.20f, 45.52f), TopXZ = new Vector2(-73.20f, 49.68f),
                LowY = 2.56f, HighY = 5.12f, Width = 1.92f, PavingStyle = 5,
            },
            new StairFlightSpec
            {
                Name = "Stair_11_NWMidTerrace",
                BottomXZ = new Vector2(-42.30f, 48.70f),
                TopXZ = new Vector2(-39.30f, 48.70f),
                LowY = 2.56f, HighY = 3.84f, Width = 3.0f, PavingStyle = 3,
            },
        };

        static bool IsFlushTopFlight(string name) =>
            name.StartsWith("Stair_01", StringComparison.Ordinal)
            || name.StartsWith("Stair_02", StringComparison.Ordinal)
            || name.StartsWith("Stair_03", StringComparison.Ordinal)
            || name.StartsWith("Stair_04", StringComparison.Ordinal)
            || name.StartsWith("Stair_05", StringComparison.Ordinal)
            || name.StartsWith("Stair_08", StringComparison.Ordinal)
            || name.StartsWith("Stair_09", StringComparison.Ordinal)
            || name.StartsWith("Stair_10", StringComparison.Ordinal)
            || name.StartsWith("Stair_11", StringComparison.Ordinal)
            || name.StartsWith("Stair_12", StringComparison.Ordinal)
            || name.StartsWith("Stair_13", StringComparison.Ordinal)
            || name.StartsWith("Stair_14", StringComparison.Ordinal)
            || name.StartsWith("Stair_15", StringComparison.Ordinal)
            || name.StartsWith("Stair_16", StringComparison.Ordinal)
            || name.StartsWith("Stair_17", StringComparison.Ordinal)
            || name.StartsWith("Stair_18", StringComparison.Ordinal)
            || name.StartsWith("Stair_19", StringComparison.Ordinal)
            || name.StartsWith("Stair_20", StringComparison.Ordinal)
            || name.StartsWith("Stair_21", StringComparison.Ordinal)
            || name.StartsWith("Stair_22", StringComparison.Ordinal);
    }
}
