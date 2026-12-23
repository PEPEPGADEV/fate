using Fbt.Core;
using UnityEngine;
using UnityEngine.Rendering;
using static Fbt.View.MansionCinemaFireBatch;

namespace Fbt.View
{
    /// <summary>
    /// Cinematic fluid-simulated burning-mansion inferno presentation for the Round 10 Tohno Mansion Event:
    /// driven by the same Valve FumeFX/Maya fluid sprite sheets and <c>MansionCinemaFire.shader</c> as
    /// <see cref="TohnoMansionMovieFireRig"/> (via <see cref="MansionCinemaFireBatch"/> with <c>_UseFow = 1</c>),
    /// adapted for whole-mansion progression (final 20 s of Phase 1 → shrinking Phase 2 safe circle),
    /// True Fog of War masking, 4 dynamic flickering firelights, charred floating ash, fine swirling sparks,
    /// and a crisp molten-ember floor seam marking the exact safe-zone boundary.
    /// </summary>
    internal sealed class TohnoMansionFireView
    {
        internal const float PreFireLeadSeconds = 20f;

        const float MaxPocketRenderDistM = 30f;
        const int RingStationSlots = 96;
        const float TargetRingSpacingM = 2.05f;

        // Batched dynamic quad capacities (all 6 layers render in 6 draw calls total!).
        const int SmokeCap = 220;
        const int CoreCap = 280;
        const int BloomCap = 72;
        const int FireCap = 560;
        const int AshCap = 76;
        const int SparkCap = 192;

        readonly struct RoomFireSpot
        {
            public readonly float LocalX;
            public readonly float LocalZ;
            public readonly float FloorY;
            public readonly float BaseScale;
            public readonly float Seed;

            public RoomFireSpot(float lx, float lz, float floorY, float baseScale, float seed)
            {
                LocalX = lx;
                LocalZ = lz;
                FloorY = floorY;
                BaseScale = baseScale;
                Seed = seed;
            }
        }

        // 50 curated architectural fire pockets spanning every wing, hallway, ballroom, library, foyer archway,
        // and 2F mezzanine balcony across 1F (2.56 m) & 2F (5.76 m).
        static readonly RoomFireSpot[] RoomFireSpots =
        {
            // Outer West & East Wings (first to smolder & ignite during Phase 1 pre-burn!)
            new RoomFireSpot(-52.5f, -33.0f, 2.56f, 1.28f, 0.4f),  // SW Ballroom far corner
            new RoomFireSpot(-44.0f, -24.0f, 2.56f, 1.22f, 1.1f),  // SW Ballroom mid-west
            new RoomFireSpot(-30.5f, -34.0f, 2.56f, 1.18f, 1.9f),  // SW Ballroom south windows
            new RoomFireSpot(-22.5f, -21.5f, 2.56f, 1.14f, 2.6f),  // SW Ballroom east wall
            new RoomFireSpot(-52.0f,  -8.5f, 2.56f, 1.26f, 3.2f),  // West Conservatory south
            new RoomFireSpot(-46.5f,   3.5f, 2.56f, 1.22f, 4.0f),  // West Conservatory north
            new RoomFireSpot(-33.5f, -12.5f, 2.56f, 1.16f, 4.7f),  // West Parlor hearth wall
            new RoomFireSpot(-22.0f,  -4.0f, 2.56f, 1.18f, 5.4f),  // West Parlor archway side
            new RoomFireSpot(-29.0f,   5.5f, 2.56f, 1.12f, 6.1f),  // West Parlor north books
            new RoomFireSpot(-51.0f,  13.0f, 2.56f, 1.22f, 6.8f),  // 1F NW Hallway west
            new RoomFireSpot(-38.0f,  12.5f, 2.56f, 1.15f, 7.5f),  // 1F NW Hallway stairwell
            new RoomFireSpot( 52.0f, -33.5f, 2.56f, 1.28f, 8.2f),  // SE Tatami far corner
            new RoomFireSpot( 42.5f, -24.5f, 2.56f, 1.20f, 8.9f),  // SE Tatami screen
            new RoomFireSpot( 29.0f, -34.0f, 2.56f, 1.22f, 9.6f),  // SE Kitchen south
            new RoomFireSpot( 21.0f, -21.5f, 2.56f, 1.14f, 10.3f), // SE Kitchen hearth
            new RoomFireSpot( 52.5f,  -9.0f, 2.56f, 1.28f, 11.0f), // Great Library south shelves
            new RoomFireSpot( 46.0f,   4.0f, 2.56f, 1.26f, 11.7f), // Great Library north shelves
            new RoomFireSpot( 33.0f, -11.5f, 2.56f, 1.16f, 12.4f), // East Dining south
            new RoomFireSpot( 21.5f,  -3.5f, 2.56f, 1.18f, 13.1f), // East Dining archway side
            new RoomFireSpot( 30.0f,   5.5f, 2.56f, 1.14f, 13.8f), // East Dining north sideboard
            new RoomFireSpot( 51.0f,  13.0f, 2.56f, 1.22f, 14.5f), // 1F NE Hallway east
            new RoomFireSpot( 38.0f,  12.5f, 2.56f, 1.15f, 15.2f), // 1F NE Hallway stairwell
            // South Forecourt & Grand Foyer architectural pockets (aligned with Movie 1/2 breaches!)
            new RoomFireSpot(-10.5f, -30.5f, 2.56f, 1.18f, 15.9f), // Forecourt west hedge
            new RoomFireSpot( 10.5f, -30.5f, 2.56f, 1.18f, 16.6f), // Forecourt east hedge
            new RoomFireSpot(-11.2f, -17.8f, 2.56f, 1.16f, 17.3f), // Grand Foyer SW corner
            new RoomFireSpot( 11.2f, -17.8f, 2.56f, 1.16f, 18.0f), // Grand Foyer SE corner
            new RoomFireSpot(-12.2f,  -9.0f, 2.56f, 1.20f, 18.7f), // Grand Foyer West Archway
            new RoomFireSpot( 12.2f,  -9.0f, 2.56f, 1.20f, 19.4f), // Grand Foyer East Archway
            new RoomFireSpot( -9.2f,   1.8f, 2.56f, 1.18f, 20.1f), // Grand Foyer NW curtains
            new RoomFireSpot(  9.2f,   2.2f, 2.56f, 1.18f, 20.8f), // Grand Foyer NE lounge
            new RoomFireSpot(-11.4f,   7.2f, 2.56f, 1.20f, 21.5f), // Grand Foyer far NW nook
            new RoomFireSpot( 11.4f,   7.8f, 2.56f, 1.20f, 22.2f), // Grand Foyer far NE nook
            // North Rose Garden
            new RoomFireSpot(-14.5f,  24.5f, 2.56f, 1.22f, 22.9f), // Rose Garden west trellises
            new RoomFireSpot( 14.5f,  24.5f, 2.56f, 1.22f, 23.6f), // Rose Garden east trellises
            new RoomFireSpot(  0.0f,  35.5f, 2.56f, 1.28f, 24.3f), // Rose Garden north gazebo
            // 2F Suites & Mezzanine Galleries (y = 5.76 m)
            new RoomFireSpot(-51.5f,  29.5f, 5.76f, 1.28f, 25.0f), // 2F Akiha Study NW
            new RoomFireSpot(-43.5f,  20.5f, 5.76f, 1.18f, 25.7f), // 2F Akiha Study south
            new RoomFireSpot(-30.5f,  31.0f, 5.76f, 1.22f, 26.4f), // 2F Akiha Salon north
            new RoomFireSpot(-14.4f,   1.2f, 5.76f, 1.14f, 27.1f), // 2F West Mezzanine Balcony S
            new RoomFireSpot(-14.4f,   7.8f, 5.76f, 1.16f, 27.4f), // 2F West Mezzanine Balcony N
            new RoomFireSpot( -9.4f,  12.2f, 5.76f, 1.18f, 27.8f), // 2F NW Mezzanine curtains
            new RoomFireSpot(  0.0f,  13.8f, 5.76f, 1.12f, 28.1f), // 2F North Grand Landing
            new RoomFireSpot(  9.4f,  12.2f, 5.76f, 1.18f, 28.4f), // 2F NE Mezzanine curtains
            new RoomFireSpot( 14.4f,   1.2f, 5.76f, 1.14f, 28.8f), // 2F East Mezzanine Balcony S
            new RoomFireSpot( 14.4f,   7.8f, 5.76f, 1.16f, 29.1f), // 2F East Mezzanine Balcony N
            new RoomFireSpot( 30.5f,  31.0f, 5.76f, 1.22f, 29.5f), // 2F Guest Suite north
            new RoomFireSpot( 43.5f,  20.5f, 5.76f, 1.18f, 30.0f), // 2F Shiki Bedroom south
            new RoomFireSpot( 51.5f,  29.5f, 5.76f, 1.28f, 30.6f), // 2F Shiki Bedroom NE
        };

        struct AmbientEmberSpec
        {
            public Vector3 BaseOffset;
            public float Size;
            public float RiseSpeed;
            public float SwayAmp;
            public float Phase;
            public float Hotness;
            public int TileIndex;
        }

        struct RingStationMeta
        {
            public float BaseAngle;
            public float Priority; // van der Corput [0..1) for pop-free density scaling as SafeZone shrinks
            public float RadialJitter;
            public float SizeMul;
            public float Seed;
        }

        GameObject fireSectionRoot;
        Transform fireRingTr;
        GameObject burnWarningGo;
        MeshRenderer burnWarningRenderer;

        SpriteLayerMesh smokeLayer;
        SpriteLayerMesh coreLayer;
        SpriteLayerMesh bloomLayer;
        SpriteLayerMesh fireLayer;
        SpriteLayerMesh ashLayer;
        SpriteLayerMesh sparkLayer;

        Light fireLightPerimA;
        Light fireLightPerimB;
        Light fireLightRoomA;
        Light fireLightRoomB;

        Vector3[] roomWorldPositions;
        RingStationMeta[] ringStations;
        AmbientEmberSpec[] ashSpecs;
        AmbientEmberSpec[] sparkSpecs;
        MaterialPropertyBlock propBlock;

        internal void EnsureBuilt(Transform parent)
        {
            if (fireSectionRoot != null) return;
            var mats = EnsureMaterials(respectFow: true);

            fireSectionRoot = new GameObject("MansionGradualFireRoot") { hideFlags = HideFlags.DontSave };
            fireSectionRoot.transform.SetParent(parent, false);

            // Large static world bounds covering the entire 115x80 m two-story Tohno Mansion so Unity never frustum-culls our batched fire meshes.
            float s = WorldScale.MetersPerUnit;
            float cx = MapNavGrid.MansionCenter.X * s;
            float cz = MapNavGrid.MansionCenter.Y * s;
            Bounds mansionBounds = new Bounds(new Vector3(cx, 6.0f, cz), new Vector3(160f, 26f, 120f));

            // 1. Six batched fluid-sim layers (identical pipeline & visual richness to Movie 1 & Movie 2, respecting True FoW!).
            smokeLayer = CreateLayer(fireSectionRoot.transform, "EventInfernoSmoke", mats.SmokeMat, SmokeCap, mansionBounds, dualUv: true);
            coreLayer  = CreateLayer(fireSectionRoot.transform, "EventInfernoCores", mats.CoreMat,  CoreCap,  mansionBounds, dualUv: true);
            bloomLayer = CreateLayer(fireSectionRoot.transform, "EventInfernoBloom", mats.BloomMat, BloomCap, mansionBounds, dualUv: true);
            fireLayer  = CreateLayer(fireSectionRoot.transform, "EventInfernoFire",  mats.FireMat,  FireCap,  mansionBounds, dualUv: true);
            ashLayer   = CreateLayer(fireSectionRoot.transform, "EventInfernoAsh",   mats.AshMat,   AshCap,   mansionBounds, dualUv: true);
            sparkLayer = CreateLayer(fireSectionRoot.transform, "EventInfernoSpark", mats.SparkMat, SparkCap, mansionBounds, dualUv: false);

            // 2. Crisp molten-ember floor seam strictly marking the exact gameplay SafeZone boundary.
            var ringGo = new GameObject("MansionFireSafeRingFloor") { hideFlags = HideFlags.DontSave };
            ringGo.transform.SetParent(fireSectionRoot.transform, false);
            ringGo.AddComponent<MeshFilter>().sharedMesh = TohnoMansionVisualAssets.FireGroundRingMesh;
            var ringMr = ringGo.AddComponent<MeshRenderer>();
            ringMr.sharedMaterial = TohnoMansionVisualAssets.FireGroundRingMat;
            ringMr.shadowCastingMode = ShadowCastingMode.Off;
            ringMr.receiveShadows = false;
            ringGo.SetActive(false);
            fireRingTr = ringGo.transform;

            // 3. Four dynamic flickering PointLights (2 flanking fireline lights + 2 nearest burning room bounce lights).
            fireLightPerimA = BuildFireLight(fireSectionRoot.transform, "MansionFireLightPerimA", new Color(1.00f, 0.36f, 0.06f), range: 19.5f);
            fireLightPerimB = BuildFireLight(fireSectionRoot.transform, "MansionFireLightPerimB", new Color(1.00f, 0.38f, 0.07f), range: 19.5f);
            fireLightRoomA  = BuildFireLight(fireSectionRoot.transform, "MansionFireLightRoomA",  new Color(1.00f, 0.28f, 0.04f), range: 17.5f);
            fireLightRoomB  = BuildFireLight(fireSectionRoot.transform, "MansionFireLightRoomB",  new Color(1.00f, 0.30f, 0.05f), range: 17.5f);

            // 4. Own-hero burning warning ring when standing outside the safe zone.
            burnWarningGo = new GameObject("MansionBurnWarningRing") { hideFlags = HideFlags.DontSave };
            burnWarningGo.transform.SetParent(fireSectionRoot.transform, false);
            burnWarningGo.AddComponent<MeshFilter>().sharedMesh = ViewRuntimeUtils.GetUnitQuadXZ();
            burnWarningRenderer = burnWarningGo.AddComponent<MeshRenderer>();
            burnWarningRenderer.sharedMaterial = TohnoMansionVisualAssets.AdditiveGlowMat;
            burnWarningRenderer.shadowCastingMode = ShadowCastingMode.Off;
            burnWarningRenderer.receiveShadows = false;
            burnWarningGo.SetActive(false);

            BuildPrecomputedTables(cx, cz);
            fireSectionRoot.SetActive(false);
        }

        internal void Hide()
        {
            if (fireSectionRoot != null && fireSectionRoot.activeSelf)
                fireSectionRoot.SetActive(false);
            DisableLights();
        }

        internal void Dispose()
        {
            Hide();
            bool imm = !Application.isPlaying;
            DisposeLayer(ref smokeLayer, imm);
            DisposeLayer(ref coreLayer, imm);
            DisposeLayer(ref bloomLayer, imm);
            DisposeLayer(ref fireLayer, imm);
            DisposeLayer(ref ashLayer, imm);
            DisposeLayer(ref sparkLayer, imm);
            ViewRuntimeUtils.DestroySafe(ref fireSectionRoot);
            fireRingTr = null;
            burnWarningGo = null;
            burnWarningRenderer = null;
            fireLightPerimA = null;
            fireLightPerimB = null;
            fireLightRoomA = null;
            fireLightRoomB = null;
            roomWorldPositions = null;
            ringStations = null;
            ashSpecs = null;
            sparkSpecs = null;
            propBlock = null;
        }

        /// <summary>
        /// Computes gradual fire intensity and moving fire-front radius across both Phase 1 pre-burn (final 20 s)
        /// and Phase 2 shrinking inferno, so shader scorching, audio crackle, material overrides, and fluid flames progress seamlessly.
        /// </summary>
        internal static void EvaluateFireProgression(
            Simulation world,
            TohnoMansionEventState ev,
            out float preFire01,
            out float igniteRamp01,
            out float shaderFire01,
            out float effectiveFrontRadiusM)
        {
            float s = WorldScale.MetersPerUnit;
            if (ev.FireActive)
            {
                preFire01 = 1f;
                igniteRamp01 = ViewRuntimeUtils.SmoothRange01(0f, 4.5f, ev.FireElapsed);
                shaderFire01 = Mathf.Lerp(0.42f, 1.0f, igniteRamp01);
                effectiveFrontRadiusM = Mathf.Max(0f, ev.SafeZoneRadius * s);
            }
            else
            {
                float rem = world != null && world.Rounds.Enabled ? world.Rounds.Remaining : TohnoMansionEventState.Phase1Duration;
                preFire01 = ViewRuntimeUtils.SmoothRange01(PreFireLeadSeconds, 0f, rem);
                igniteRamp01 = 0f;
                shaderFire01 = preFire01 * 0.42f;
                // Visual pre-fire front creeps inward from far outer walls (~68 m) to outer wing edges (~42 m) during 0:40..1:00.
                effectiveFrontRadiusM = Mathf.Lerp(68f, 42f, preFire01);
            }
        }

        internal void Update(
            TohnoMansionEventState ev,
            float preFire01,
            float igniteRamp01,
            float effectiveFrontRadiusM,
            Vector3 ownWorld,
            Vector3 focusWorld,
            bool hasAliveOwn,
            float distToSafeSim,
            float animClock)
        {
            if (fireSectionRoot == null) return;
            bool anyFire = ev.FireActive || preFire01 > 0.01f;
            if (fireSectionRoot.activeSelf != anyFire)
                fireSectionRoot.SetActive(anyFire);

            if (!anyFire)
            {
                DisableLights();
                if (burnWarningGo != null && burnWarningGo.activeSelf) burnWarningGo.SetActive(false);
                return;
            }

            float s = WorldScale.MetersPerUnit;
            float baseGroundY = MapNavGrid.MansionGroundHeight * s;
            float upperGroundY = MapNavGrid.MansionUpperHeight * s;
            Vector3 centerWorld = new Vector3(ev.SafeZoneCenter.X * s, baseGroundY, ev.SafeZoneCenter.Y * s);

            float radiusM = Mathf.Max(0.20f, ev.SafeZoneRadius * s);
            bool showPerimeterRing = ev.FireActive && ev.SafeZoneRadius > 10f;
            float wallGrow = ev.FireActive ? Mathf.Lerp(0.22f, 1.0f, igniteRamp01) : 0f;
            float activeFloorY = focusWorld.y > (baseGroundY + upperGroundY) * 0.5f ? upperGroundY : baseGroundY;

            // Resolve camera billboard basis (works seamlessly for both top-down gameplay cameras & low angles).
            var cam = Application.isPlaying ? HudChrome.MainCamera : Camera.main;
            Vector3 camRight = cam != null ? cam.transform.right : Vector3.right;
            Vector3 camUp = cam != null ? cam.transform.up : Vector3.up;

            // 1. Update subtle molten-ember SafeZone floor seam so the exact safe boundary is always crystal clear.
            UpdateFloorRing(showPerimeterRing, centerWorld, activeFloorY, radiusM, wallGrow, animClock);

            // 2. Populate all 6 batched fluid-sim layers (perimeter fire wall + outer inferno + visible room pockets + ash + sparks).
            int smokeW = 0, coreW = 0, bloomW = 0, fireW = 0, ashW = 0, sparkW = 0;

            if (showPerimeterRing)
            {
                EmitPerimeterInferno(
                    centerWorld, focusWorld, activeFloorY, radiusM, wallGrow, animClock, camRight, camUp,
                    ref smokeW, ref coreW, ref bloomW, ref fireW);
            }

            EmitRoomInfernos(
                ev.FireActive, centerWorld, focusWorld, effectiveFrontRadiusM, preFire01, igniteRamp01, animClock, camRight, camUp,
                ref smokeW, ref coreW, ref bloomW, ref fireW,
                out Vector3 nearRoomPosA, out float nearRoomIntA,
                out Vector3 nearRoomPosB, out float nearRoomIntB);

            float airIntensity = ev.FireActive ? Mathf.Lerp(0.45f, 1.0f, igniteRamp01) : preFire01 * 0.45f;
            EmitAmbientAsh(focusWorld, activeFloorY, airIntensity, animClock, camRight, camUp, ref ashW);

            bool burningOwn = ev.FireActive && hasAliveOwn && (ev.SafeZoneRadius <= 1f || distToSafeSim > ev.SafeZoneRadius);
            EmitAmbientSparks(focusWorld, ownWorld, activeFloorY, airIntensity, burningOwn, animClock, camRight, camUp, ref sparkW);

            smokeLayer.Commit(smokeW, uploadUv01: true, uploadUv2: true);
            coreLayer.Commit(coreW, uploadUv01: true, uploadUv2: true);
            bloomLayer.Commit(bloomW, uploadUv01: false, uploadUv2: true);
            fireLayer.Commit(fireW, uploadUv01: true, uploadUv2: true);
            ashLayer.Commit(ashW, uploadUv01: true, uploadUv2: true);
            sparkLayer.Commit(sparkW, uploadUv01: false, uploadUv2: true);

            // 3. Update 4 dynamic flickering PointLights (2 flanking the visible fireline + 2 nearest burning rooms).
            UpdateFireLights(
                ev.FireActive, preFire01, igniteRamp01, centerWorld, focusWorld, activeFloorY, radiusM,
                nearRoomPosA, nearRoomIntA, nearRoomPosB, nearRoomIntB, animClock);

            // 4. Own-hero burning warning ring when standing outside safe circle.
            UpdateBurnWarningRing(burningOwn, ownWorld, animClock);
        }

        void UpdateFloorRing(bool show, Vector3 centerWorld, float activeFloorY, float radiusM, float wallGrow, float animClock)
        {
            if (fireRingTr == null) return;
            if (fireRingTr.gameObject.activeSelf != show)
                fireRingTr.gameObject.SetActive(show);
            if (!show) return;

            fireRingTr.position = new Vector3(centerWorld.x, activeFloorY + 0.055f, centerWorld.z);
            TohnoMansionVisualAssets.UpdateFireGroundRingVerticesIfNeeded(radiusM);

            var ringMat = TohnoMansionVisualAssets.FireGroundRingMat;
            if (ringMat != null)
            {
                Vector2 off = new Vector2(Mathf.Repeat(animClock * 0.045f, 1f), Mathf.Repeat(-animClock * 0.24f, 1f));
                if (ringMat.HasProperty(TohnoMansionVisualAssets.IdBaseMap)) ringMat.SetTextureOffset(TohnoMansionVisualAssets.IdBaseMap, off);
                else ringMat.mainTextureOffset = off;

                float pulse = 0.84f + 0.16f * Mathf.Sin(animClock * 7.2f);
                Color ringCol = new Color(1.00f, 0.38f * pulse, 0.06f, 0.52f * wallGrow);
                if (ringMat.HasProperty(TohnoMansionVisualAssets.IdBaseColor)) ringMat.SetColor(TohnoMansionVisualAssets.IdBaseColor, ringCol);
                if (ringMat.HasProperty(TohnoMansionVisualAssets.IdColor)) ringMat.SetColor(TohnoMansionVisualAssets.IdColor, ringCol);
            }
        }

        void EmitPerimeterInferno(
            Vector3 centerWorld, Vector3 focusWorld, float floorY, float radiusM, float wallGrow,
            float animClock, Vector3 camRight, Vector3 camUp,
            ref int smokeW, ref int coreW, ref int bloomW, ref int fireW)
        {
            if (ringStations == null || wallGrow <= 0.01f) return;

            float circumference = 2f * Mathf.PI * radiusM;
            float desiredFrac = Mathf.Clamp(circumference / TargetRingSpacingM, 10f, RingStationSlots) / RingStationSlots;
            float maxDistSq = (MaxPocketRenderDistM + 2f) * (MaxPocketRenderDistM + 2f);

            for (int i = 0; i < ringStations.Length; i++)
            {
                var st = ringStations[i];
                float presence = ViewRuntimeUtils.SmoothRange01(st.Priority - 0.045f, st.Priority + 0.045f, desiredFrac);
                if (presence <= 0.03f) continue;

                float r = radiusM + 0.85f + st.RadialJitter;
                float ca = Mathf.Cos(st.BaseAngle);
                float sa = Mathf.Sin(st.BaseAngle);
                Vector3 wp = new Vector3(centerWorld.x + ca * r, floorY, centerWorld.z + sa * r);

                float dx = wp.x - focusWorld.x;
                float dz = wp.z - focusWorld.z;
                if (dx * dx + dz * dz > maxDistSq) continue;

                float intensity = wallGrow * presence;
                float scale = st.SizeMul * Mathf.Lerp(0.68f, 1.02f, wallGrow);
                Vector3 outward = new Vector3(ca, 0f, sa);

                // SafeZone perimeter fire remains ominously visible through dark FoW near the edge (fowFloor = 0.66/0.42),
                // seated slightly outside the floor ember seam so the safe interior stays 100% readable in combat!
                EmitFirePocket(
                    wp, outward, spreadXZ: 1.05f * scale, baseSize: 1.72f * scale, riseHeight: 2.25f * scale,
                    intensity: intensity * 1.02f, seed: st.Seed, animClock: animClock, camRight: camRight, camUp: camUp,
                    coreCount: 3, flameCount: 5, smokeCount: 2, emitBloom: (i & 1) == 0,
                    flameFowFloor: 0.66f, smokeFowFloor: 0.42f,
                    ref smokeW, ref coreW, ref bloomW, ref fireW);

                // Every 3rd perimeter station also seeds a deeper outer-blaze pocket (~3.6 m past the ring)
                // so looking past the safe circle reveals a deep roaring sea of fire instead of a thin 1-meter ring!
                if ((i % 3) == 0 && radiusM > 3.5f)
                {
                    Vector3 outerWp = wp + outward * (2.8f + st.RadialJitter * 1.4f);
                    EmitFirePocket(
                        outerWp, outward, spreadXZ: 1.38f * scale, baseSize: 2.02f * scale, riseHeight: 2.65f * scale,
                        intensity: intensity * 0.88f, seed: st.Seed + 41.3f, animClock: animClock, camRight: camRight, camUp: camUp,
                        coreCount: 2, flameCount: 4, smokeCount: 2, emitBloom: true,
                        flameFowFloor: 0.34f, smokeFowFloor: 0.25f,
                        ref smokeW, ref coreW, ref bloomW, ref fireW);
                }
            }
        }

        void EmitRoomInfernos(
            bool fireActive, Vector3 centerWorld, Vector3 focusWorld, float effectiveFrontRadiusM,
            float preFire01, float igniteRamp01, float animClock, Vector3 camRight, Vector3 camUp,
            ref int smokeW, ref int coreW, ref int bloomW, ref int fireW,
            out Vector3 nearPosA, out float nearIntA,
            out Vector3 nearPosB, out float nearIntB)
        {
            nearPosA = nearPosB = focusWorld;
            nearIntA = nearIntB = 0f;
            float bestDistSqA = float.MaxValue;
            float bestDistSqB = float.MaxValue;
            if (roomWorldPositions == null) return;

            float maxDistSq = MaxPocketRenderDistM * MaxPocketRenderDistM;
            for (int i = 0; i < RoomFireSpots.Length; i++)
            {
                Vector3 wp = roomWorldPositions[i];
                float dxFocus = wp.x - focusWorld.x;
                float dzFocus = wp.z - focusWorld.z;
                float focusDistSq = dxFocus * dxFocus + dzFocus * dzFocus;
                if (focusDistSq > maxDistSq) continue;

                var sp = RoomFireSpots[i];
                float dxSafe = wp.x - centerWorld.x;
                float dzSafe = wp.z - centerWorld.z;
                float distFromSafe = Mathf.Sqrt(dxSafe * dxSafe + dzSafe * dzSafe);

                // Per-room stagger so adjacent wings and furniture catch fire organically one after another.
                float stagger = Mathf.Sin(sp.Seed * 3.7f) * 4.2f;
                float burnDepth = distFromSafe - (effectiveFrontRadiusM - 1.0f + stagger * (fireActive ? 0.35f : 1.0f));
                float intensity;
                if (fireActive)
                {
                    float frontReach = ViewRuntimeUtils.SmoothRange01(-1.2f, 4.0f, burnDepth);
                    intensity = frontReach * Mathf.Lerp(0.38f, 1.0f, igniteRamp01);
                }
                else
                {
                    float outerReach = ViewRuntimeUtils.SmoothRange01(-4.0f, 8.5f, burnDepth);
                    intensity = outerReach * preFire01 * 0.88f;
                }

                // Strictly gate room pockets behind True Fog of War (both CPU culling + GPU fowFloor = 0)
                // so unseen rooms behind closed doors NEVER betray layout!
                float roomFow = FogOfWarView.SampleSmoothVisibility(WorldScale.ToSim(wp));
                float roomVis = ViewRuntimeUtils.SmoothRange01(0.08f, 0.58f, roomFow);
                intensity *= roomVis;
                if (intensity <= 0.03f) continue;

                // Track the 2 closest active burning rooms for dynamic flickering room bounce lights.
                if (focusDistSq < bestDistSqA)
                {
                    bestDistSqB = bestDistSqA; nearPosB = nearPosA; nearIntB = nearIntA;
                    bestDistSqA = focusDistSq; nearPosA = wp; nearIntA = intensity;
                }
                else if (focusDistSq < bestDistSqB)
                {
                    bestDistSqB = focusDistSq; nearPosB = wp; nearIntB = intensity;
                }

                Vector3 driftOut = distFromSafe > 0.1f
                    ? new Vector3(dxSafe / distFromSafe, 0f, dzSafe / distFromSafe)
                    : Vector3.forward;
                float scale = sp.BaseScale * Mathf.Lerp(0.62f, 1.12f, intensity);

                EmitFirePocket(
                    wp, driftOut, spreadXZ: 1.38f * scale, baseSize: 2.02f * scale, riseHeight: 2.75f * scale,
                    intensity: intensity * 1.12f, seed: sp.Seed + 100f, animClock: animClock, camRight: camRight, camUp: camUp,
                    coreCount: 4, flameCount: 7, smokeCount: 2, emitBloom: true,
                    flameFowFloor: 0f, smokeFowFloor: 0f,
                    ref smokeW, ref coreW, ref bloomW, ref fireW);
            }
        }

        void EmitFirePocket(
            Vector3 pocketPos, Vector3 outwardDir, float spreadXZ, float baseSize, float riseHeight,
            float intensity, float seed, float animClock, Vector3 camRight, Vector3 camUp,
            int coreCount, int flameCount, int smokeCount, bool emitBloom,
            float flameFowFloor, float smokeFowFloor,
            ref int smokeW, ref int coreW, ref int bloomW, ref int fireW)
        {
            // 1. Heavy billowing fluid combustion cores (`fire_particle_2` Mode 4 — fireballs wrapped in dark soot shells!)
            var coreSheet = CoreSheet;
            if (coreSheet != null && coreSheet.Sequences.Count > 0)
            {
                var seq = coreSheet.Sequences[0];
                for (int k = 0; k < coreCount && coreW < CoreCap; k++)
                {
                    float h1 = Hash01(seed * 1.93f + k * 4.71f);
                    float h2 = Hash01(seed * 3.11f + k * 6.37f);
                    float h3 = Hash01(seed * 5.41f + k * 2.19f + 13.7f);

                    float ang = h1 * Mathf.PI * 2f;
                    float rad = Mathf.Sqrt(h2) * spreadXZ * 0.85f;
                    float period = Mathf.Lerp(1.15f, 2.05f, h3);
                    float phase = (k / (float)Mathf.Max(1, coreCount)) + h2 * 0.25f;
                    float age = Mathf.Repeat(animClock / period + phase, 1f);
                    float easeUp = 1f - (1f - age) * (1f - age);

                    Vector3 pos = pocketPos + new Vector3(
                        Mathf.Cos(ang) * rad + (h1 - 0.5f) * 0.72f * easeUp + Mathf.Sin(animClock * 2.8f + phase * 9f) * 0.22f * age,
                        0.18f + h3 * 0.30f + riseHeight * Mathf.Lerp(0.55f, 0.92f, h3) * age,
                        Mathf.Sin(ang) * rad + (h2 - 0.5f) * 0.72f * easeUp);

                    float startSz = baseSize * Mathf.Lerp(0.84f, 1.28f, h1);
                    float endSz = baseSize * Mathf.Lerp(1.60f, 2.25f, h2);
                    float halfSz = Mathf.Lerp(startSz, endSz, age) * 0.5f;
                    float rot = h1 * Mathf.PI * 2f + animClock * (h2 - 0.5f) * 0.65f;
                    float cR = Mathf.Cos(rot);
                    float sR = Mathf.Sin(rot);

                    int v = coreW * 4;
                    WriteBillboardQuad(coreLayer.Verts, v, pos + camUp * (halfSz * 0.35f), (camRight * cR + camUp * sR) * halfSz, (-camRight * sR + camUp * cR) * halfSz);
                    SampleSheetFrames(seq, age * 0.94f, h3 > 0.5f, out Vector4 rectA, out Vector4 rectB, out float blend);
                    WriteQuadUvs(coreLayer.Uv0, v, rectA);
                    WriteQuadUvs(coreLayer.Uv1, v, rectB);

                    float heat = Mathf.Clamp01((1f - age * 0.76f) * Mathf.Clamp(intensity, 0.55f, 1.25f));
                    float alpha = ViewRuntimeUtils.SmoothRange01(0f, 0.16f, age) * (1f - ViewRuntimeUtils.SmoothRange01(0.65f, 1.0f, age))
                                * Mathf.Clamp01(intensity * 0.70f);

                    WriteQuadMeta(coreLayer.Uv2, v, blend, heat, flameFowFloor);
                    WriteQuadColor(coreLayer.Colors, v, new Color(1f, 1f, 1f, alpha));
                    coreW++;
                }
            }

            // 2. Tall rising fluid-sim licking flame tongues (`fire_burning_character` Mode 0)
            var fireSheet = FireSheet;
            if (fireSheet != null && fireSheet.Sequences.Count > 0)
            {
                int seqCount = fireSheet.Sequences.Count;
                for (int k = 0; k < flameCount && fireW < FireCap; k++)
                {
                    float h1 = Hash01(seed * 1.37f + k * 7.13f);
                    float h2 = Hash01(seed * 2.91f + k * 3.77f);
                    float h3 = Hash01(seed * 4.13f + k * 5.21f + 11.3f);
                    float h4 = Hash01(seed * 5.67f + k * 2.83f + 23.9f);

                    float ang = h1 * Mathf.PI * 2f;
                    float rad = Mathf.Sqrt(h2) * spreadXZ;
                    int seqIdx = (k % 3 == 0) ? (4 + (k % 3)) : (k % 4);
                    bool isWideBase = seqIdx >= 4;

                    float period = Mathf.Lerp(0.72f, 1.35f, h4);
                    float phase = (k / (float)Mathf.Max(1, flameCount)) + h3 * 0.28f;
                    float age = Mathf.Repeat(animClock / period + phase, 1f);
                    float easeUp = 1f - (1f - age) * (1f - age);
                    float swirl = Mathf.Sin(animClock * 4.2f + phase * 12f + k * 0.7f) * 0.22f * age;

                    float sz = baseSize * Mathf.Lerp(0.74f, 1.30f, h4);
                    float baseW = isWideBase ? sz * 1.28f : sz * Mathf.Lerp(0.76f, 1.12f, h3);
                    float baseH = isWideBase ? sz * 1.22f : sz * Mathf.Lerp(1.38f, 1.95f, h2);
                    float riseH = riseHeight * Mathf.Lerp(0.52f, 1.10f, h3) * (isWideBase ? 0.55f : 1.0f);

                    Vector3 pos = pocketPos + new Vector3(
                        Mathf.Cos(ang) * rad + (h1 - 0.5f) * 0.85f * easeUp + swirl,
                        h3 * 0.26f + riseH * age,
                        Mathf.Sin(ang) * rad + (h2 - 0.5f) * 0.85f * easeUp);

                    float grow = Mathf.Lerp(0.72f, 1.22f, Mathf.Sin(age * Mathf.PI * 0.85f));
                    float taperW = Mathf.Lerp(1.08f, 0.56f, age * age);
                    float hw = baseW * 0.5f * grow * taperW;
                    float hh = baseH * 0.5f * grow * Mathf.Lerp(0.84f, 1.24f, age);

                    float tilt = (h4 - 0.5f) * 0.24f;
                    float cR = Mathf.Cos(tilt);
                    float sR = Mathf.Sin(tilt);

                    int v = fireW * 4;
                    WriteBillboardQuad(fireLayer.Verts, v, pos + camUp * (hh * 0.62f), (camRight * cR + camUp * sR) * hw, (-camRight * sR + camUp * cR) * hh);
                    SampleSheetFrames(fireSheet.Sequences[seqIdx % seqCount], age, h2 > 0.5f, out Vector4 rectA, out Vector4 rectB, out float blend);
                    WriteQuadUvs(fireLayer.Uv0, v, rectA);
                    WriteQuadUvs(fireLayer.Uv1, v, rectB);

                    float flameInt = intensity * Mathf.Lerp(0.86f, 1.16f, h1);
                    float heat = Mathf.Clamp01((1f - age * 0.82f) * Mathf.Clamp(flameInt, 0.55f, 1.25f));
                    float alpha = ViewRuntimeUtils.SmoothRange01(0f, 0.14f, age) * (1f - ViewRuntimeUtils.SmoothRange01(0.58f, 1.0f, age))
                                * Mathf.Clamp01(flameInt * 0.31f);

                    WriteQuadMeta(fireLayer.Uv2, v, blend, heat, flameFowFloor);
                    WriteQuadColor(fireLayer.Colors, v, new Color(1f, 1f, 1f, alpha));
                    fireW++;
                }
            }

            // 3. Rolling charcoal soot smoke plumes warmly underlit amber from below (`smoke_loop` Mode 1)
            var smokeSheet = SmokeSheet;
            if (smokeSheet != null && smokeSheet.Sequences.Count > 0)
            {
                var seq = smokeSheet.Sequences[0];
                for (int k = 0; k < smokeCount && smokeW < SmokeCap; k++)
                {
                    float h1 = Hash01(seed * 1.73f + k * 5.31f);
                    float h2 = Hash01(seed * 3.17f + k * 9.13f);
                    float h3 = Hash01(seed * 5.29f + k * 3.47f + 17.7f);

                    float period = Mathf.Lerp(2.8f, 4.6f, h3);
                    float phase = (k / (float)Mathf.Max(1, smokeCount)) + h1 * 0.35f;
                    float age = Mathf.Repeat(animClock / period + phase, 1f);

                    Vector3 drift = outwardDir * (0.65f + 1.15f * age)
                        + new Vector3((h1 - 0.5f) * spreadXZ * 1.35f + Mathf.Sin(animClock * 0.9f + phase * 6f) * 0.35f,
                                      1.10f + h2 * 0.65f + Mathf.Lerp(2.8f, 4.4f, h3) * age,
                                      (h2 - 0.5f) * spreadXZ * 1.35f);
                    Vector3 pos = pocketPos + drift;

                    float halfSz = baseSize * Mathf.Lerp(Mathf.Lerp(1.25f, 1.75f, h1), Mathf.Lerp(2.50f, 3.55f, h2), age) * 0.5f;
                    float rot = h1 * Mathf.PI * 2f + animClock * (h3 - 0.5f) * 0.40f;
                    float cR = Mathf.Cos(rot);
                    float sR = Mathf.Sin(rot);

                    int v = smokeW * 4;
                    WriteBillboardQuad(smokeLayer.Verts, v, pos, (camRight * cR + camUp * sR) * halfSz, (-camRight * sR + camUp * cR) * halfSz);
                    SampleSheetFrames(seq, Mathf.Repeat(age + phase, 1f), (k & 1) == 0, out Vector4 rectA, out Vector4 rectB, out float blend);
                    WriteQuadUvs(smokeLayer.Uv0, v, rectA);
                    WriteQuadUvs(smokeLayer.Uv1, v, rectB);

                    float env = ViewRuntimeUtils.SmoothRange01(0f, 0.18f, age) * (1f - ViewRuntimeUtils.SmoothRange01(0.65f, 1.0f, age));
                    float alpha = Mathf.Clamp01(env * Mathf.Lerp(0.26f, 0.42f, h2) * intensity);
                    float underGlow = Mathf.Lerp(0.48f, 0.88f, h1) * (1f - age * 0.72f) * intensity;

                    WriteQuadMeta(smokeLayer.Uv2, v, blend, underGlow, smokeFowFloor);
                    WriteQuadColor(smokeLayer.Colors, v, new Color(1f, 1f, 1f, alpha));
                    smokeW++;
                }
            }

            // 4. Soft radial volumetric fire-scatter atmospheric halo (`particle_glow_04` Mode 2 — ZERO hard quad edges!)
            if (emitBloom && bloomW < BloomCap)
            {
                float pulse = 0.82f + 0.13f * Mathf.Sin(animClock * 8.4f + seed * 2.1f)
                            + 0.05f * Mathf.Cos(animClock * 17.3f + seed);
                float halfSz = baseSize * 3.15f * 0.5f * (0.94f + 0.08f * pulse);
                Vector3 pos = pocketPos + Vector3.up * (baseSize * 0.62f);
                int v = bloomW * 4;
                WriteBillboardQuad(bloomLayer.Verts, v, pos, camRight * halfSz, camUp * halfSz);
                WriteQuadMeta(bloomLayer.Uv2, v, 0f, 0f, flameFowFloor * 0.75f);
                float a = Mathf.Clamp01(0.24f * pulse * intensity);
                WriteQuadColor(bloomLayer.Colors, v, new Color(1.00f, 0.30f, 0.04f, a));
                bloomW++;
            }
        }

        void EmitAmbientAsh(Vector3 focusWorld, float floorY, float intensity, float animClock, Vector3 camRight, Vector3 camUp, ref int ashW)
        {
            if (ashSpecs == null || intensity <= 0.01f) return;
            const float SpanXZ = 28f;
            const float SpanY = 6.6f;

            for (int i = 0; i < ashSpecs.Length && ashW < AshCap; i++)
            {
                var sp = ashSpecs[i];
                float cycleY = Mathf.Repeat(sp.BaseOffset.y + animClock * sp.RiseSpeed, SpanY);
                float lifeU = cycleY / SpanY;
                float env = ViewRuntimeUtils.SmoothRange01(0f, 0.10f, lifeU) * (1f - ViewRuntimeUtils.SmoothRange01(0.80f, 1.0f, lifeU));

                float swirl = animClock * (1.1f + sp.Hotness * 0.65f) + sp.Phase;
                float wx = focusWorld.x + Mathf.Repeat(sp.BaseOffset.x + Mathf.Sin(swirl) * sp.SwayAmp - focusWorld.x, SpanXZ) - SpanXZ * 0.5f;
                float wz = focusWorld.z + Mathf.Repeat(sp.BaseOffset.z + Mathf.Cos(swirl * 0.72f) * sp.SwayAmp - focusWorld.z, SpanXZ) - SpanXZ * 0.5f;
                Vector3 pos = new Vector3(wx, floorY + 0.25f + cycleY, wz);

                float rot = animClock * (1.8f + sp.Hotness * 2.4f) + sp.Phase * 3f;
                float cR = Mathf.Cos(rot);
                float sR = Mathf.Sin(rot);
                float halfSz = sp.Size * 0.5f;

                int v = ashW * 4;
                WriteBillboardQuad(ashLayer.Verts, v, pos, (camRight * cR + camUp * sR) * halfSz, (-camRight * sR + camUp * cR) * halfSz);

                int col = sp.TileIndex & 7;
                int row = (sp.TileIndex >> 3) & 7;
                Vector4 rect = new Vector4(
                    col * 0.125f + 0.004f,
                    1f - (row + 1) * 0.125f + 0.004f,
                    (col + 1) * 0.125f - 0.004f,
                    1f - row * 0.125f - 0.004f);
                WriteQuadUvs(ashLayer.Uv0, v, rect);
                WriteQuadUvs(ashLayer.Uv1, v, rect);

                float emberPulse = (0.45f + 0.55f * Mathf.Sin(animClock * 5.0f + sp.Phase * 4f)) * sp.Hotness;
                WriteQuadMeta(ashLayer.Uv2, v, 0f, emberPulse * intensity, fowFloor: 0.10f);
                WriteQuadColor(ashLayer.Colors, v, new Color(0.85f, 0.72f, 0.65f, Mathf.Clamp01(env * intensity * 0.92f)));
                ashW++;
            }
        }

        void EmitAmbientSparks(
            Vector3 focusWorld, Vector3 ownWorld, float floorY, float intensity, bool burningOwn,
            float animClock, Vector3 camRight, Vector3 camUp, ref int sparkW)
        {
            if (sparkSpecs == null || intensity <= 0.01f) return;
            const float SpanXZ = 30f;
            const float SpanY = 7.0f;

            int ambientLimit = burningOwn ? Mathf.Min(sparkSpecs.Length, SparkCap - 16) : Mathf.Min(sparkSpecs.Length, SparkCap);
            for (int i = 0; i < ambientLimit && sparkW < SparkCap; i++)
            {
                var sp = sparkSpecs[i];
                float cycleY = Mathf.Repeat(sp.BaseOffset.y + animClock * sp.RiseSpeed, SpanY);
                float lifeU = cycleY / SpanY;
                float env = ViewRuntimeUtils.SmoothRange01(0f, 0.08f, lifeU) * (1f - ViewRuntimeUtils.SmoothRange01(0.75f, 1.0f, lifeU));

                float swirl = animClock * (1.55f + sp.Hotness * 0.95f) + sp.Phase;
                float dx = Mathf.Cos(swirl) * sp.SwayAmp * 0.25f;
                float wx = focusWorld.x + Mathf.Repeat(sp.BaseOffset.x + Mathf.Sin(swirl) * sp.SwayAmp - focusWorld.x, SpanXZ) - SpanXZ * 0.5f;
                float wz = focusWorld.z + Mathf.Repeat(sp.BaseOffset.z + Mathf.Cos(swirl * 0.80f) * sp.SwayAmp - focusWorld.z, SpanXZ) - SpanXZ * 0.5f;
                Vector3 pos = new Vector3(wx, floorY + 0.15f + cycleY, wz);

                float twinkle = 0.52f + 0.48f * Mathf.Sin(animClock * (6.2f + sp.Hotness * 5.0f) + sp.Phase * 2.3f);
                float alpha = Mathf.Clamp01(env * twinkle * intensity * 0.96f);
                Color c = Color.Lerp(
                    new Color(1.00f, 0.22f, 0.02f, alpha),
                    new Color(1.00f, 0.72f, 0.14f, alpha),
                    sp.Hotness * (1f - lifeU * 0.40f));

                float hw = sp.Size * 0.85f;
                float hh = sp.Size * (1.50f + sp.Hotness * 0.65f);
                Vector3 upTilt = (camUp + camRight * Mathf.Clamp(dx, -0.45f, 0.45f)).normalized;

                int v = sparkW * 4;
                WriteBillboardQuad(sparkLayer.Verts, v, pos, camRight * hw, upTilt * hh);
                WriteQuadMeta(sparkLayer.Uv2, v, 0f, 0f, fowFloor: 0.18f);
                WriteQuadColor(sparkLayer.Colors, v, c);
                sparkW++;
            }

            // Extra tight rising ember sparks around the own hero when burning outside the safe zone.
            if (burningOwn)
            {
                for (int k = 0; k < 16 && sparkW < SparkCap; k++)
                {
                    float age = Mathf.Repeat(animClock * 1.45f + k / 16f, 1f);
                    float ang = k * 2.39996f + animClock * 1.8f;
                    float rad = Mathf.Lerp(0.32f, 1.15f, Hash01(k * 7.3f + 1.1f));
                    Vector3 pos = ownWorld + new Vector3(Mathf.Cos(ang) * rad, 0.12f + age * 2.15f, Mathf.Sin(ang) * rad);
                    float env = ViewRuntimeUtils.SmoothRange01(0f, 0.14f, age) * (1f - ViewRuntimeUtils.SmoothRange01(0.60f, 1.0f, age));
                    float sz = Mathf.Lerp(0.06f, 0.11f, Hash01(k * 3.7f));
                    int v = sparkW * 4;
                    WriteBillboardQuad(sparkLayer.Verts, v, pos, camRight * sz, camUp * (sz * 1.8f));
                    WriteQuadMeta(sparkLayer.Uv2, v, 0f, 0f, fowFloor: 1f);
                    WriteQuadColor(sparkLayer.Colors, v, new Color(1.00f, Mathf.Lerp(0.76f, 0.24f, age), 0.08f, env * 0.98f));
                    sparkW++;
                }
            }
        }

        void UpdateFireLights(
            bool fireActive, float preFire01, float igniteRamp01,
            Vector3 centerWorld, Vector3 focusWorld, float floorY, float radiusM,
            Vector3 nearRoomPosA, float nearRoomIntA,
            Vector3 nearRoomPosB, float nearRoomIntB,
            float animClock)
        {
            float flA = 0.80f + 0.13f * Mathf.Sin(animClock * 13.7f) + 0.07f * Mathf.Cos(animClock * 27.3f);
            float flB = 0.80f + 0.13f * Mathf.Cos(animClock * 12.1f + 1.2f) + 0.07f * Mathf.Sin(animClock * 24.5f);
            float flC = 0.82f + 0.12f * Mathf.Sin(animClock * 10.3f + 2.4f) + 0.06f * Mathf.Cos(animClock * 19.7f);
            float flD = 0.82f + 0.12f * Mathf.Cos(animClock * 11.5f + 0.6f) + 0.06f * Mathf.Sin(animClock * 22.1f);

            // Flanking SafeZone fireline lights (mirroring Movie 1/2 West + East blazing wall firelights!)
            if (fireActive && radiusM > 0.5f)
            {
                Vector3 rel = focusWorld - centerWorld;
                rel.y = 0f;
                float dist = rel.magnitude;
                float baseAng = dist > 0.35f ? Mathf.Atan2(rel.z, rel.x) : 0f;
                float edgeDist = Mathf.Abs(dist - radiusM);
                bool showPerim = edgeDist <= 22f;
                float distFade = 1f - Mathf.Clamp01((edgeDist - 6f) / 16f);
                float baseInt = Mathf.Lerp(0.45f, 1.0f, igniteRamp01) * (0.40f + 0.60f * distFade);
                float spreadAng = radiusM < 10f ? Mathf.PI * 0.52f : Mathf.Clamp(6.5f / radiusM, 0.22f, 1.15f);

                SetLightPosInt(fireLightPerimA, showPerim,
                    new Vector3(centerWorld.x + Mathf.Cos(baseAng - spreadAng) * radiusM, floorY + 2.85f, centerWorld.z + Mathf.Sin(baseAng - spreadAng) * radiusM),
                    15.2f * baseInt * flA);
                SetLightPosInt(fireLightPerimB, showPerim,
                    new Vector3(centerWorld.x + Mathf.Cos(baseAng + spreadAng) * radiusM, floorY + 2.85f, centerWorld.z + Mathf.Sin(baseAng + spreadAng) * radiusM),
                    14.2f * baseInt * flB);
            }
            else
            {
                if (fireLightPerimA != null) fireLightPerimA.enabled = false;
                if (fireLightPerimB != null) fireLightPerimB.enabled = false;
            }

            // Two nearest active burning room pockets cast deep flickering inferno bounce across wings & balconies!
            float roomBoost = fireActive ? 13.0f : (8.5f * preFire01);
            SetLightPosInt(fireLightRoomA, nearRoomIntA > 0.05f, nearRoomPosA + Vector3.up * 2.55f, roomBoost * nearRoomIntA * flC);
            SetLightPosInt(fireLightRoomB, nearRoomIntB > 0.05f, nearRoomPosB + Vector3.up * 2.55f, (roomBoost * 0.88f) * nearRoomIntB * flD);
        }

        void UpdateBurnWarningRing(bool burningOwn, Vector3 ownWorld, float animClock)
        {
            if (burnWarningGo == null) return;
            if (burnWarningGo.activeSelf != burningOwn) burnWarningGo.SetActive(burningOwn);
            if (!burningOwn || burnWarningRenderer == null) return;

            float pulse = 0.5f + 0.5f * Mathf.Sin(animClock * 9.5f);
            burnWarningGo.transform.position = ownWorld + Vector3.up * 0.09f;
            float ringScale = Mathf.Lerp(2.8f, 3.5f, pulse);
            burnWarningGo.transform.localScale = new Vector3(ringScale, 1f, ringScale);

            propBlock ??= new MaterialPropertyBlock();
            propBlock.Clear();
            Color c = new Color(1.00f, 0.30f + 0.16f * pulse, 0.06f, 0.52f + 0.26f * pulse);
            propBlock.SetColor(TohnoMansionVisualAssets.IdColor, c);
            propBlock.SetColor(TohnoMansionVisualAssets.IdBaseColor, c);
            burnWarningRenderer.SetPropertyBlock(propBlock);
        }

        void BuildPrecomputedTables(float cx, float cz)
        {
            roomWorldPositions = new Vector3[RoomFireSpots.Length];
            for (int i = 0; i < RoomFireSpots.Length; i++)
            {
                var sp = RoomFireSpots[i];
                roomWorldPositions[i] = new Vector3(cx + sp.LocalX, sp.FloorY, cz + sp.LocalZ);
            }

            ringStations = new RingStationMeta[RingStationSlots];
            for (int i = 0; i < RingStationSlots; i++)
            {
                float h1 = Hash01(i * 3.17f + 7.3f);
                float h2 = Hash01(i * 5.71f + 19.9f);
                float angStep = (Mathf.PI * 2f) / RingStationSlots;
                ringStations[i] = new RingStationMeta
                {
                    BaseAngle = i * angStep + (h1 - 0.5f) * angStep * 0.42f,
                    Priority = RadicalInverseBase2(i),
                    RadialJitter = h2 * 1.15f,
                    SizeMul = Mathf.Lerp(0.90f, 1.24f, h1),
                    Seed = i * 2.37f + 0.5f,
                };
            }

            ashSpecs = new AmbientEmberSpec[AshCap];
            for (int i = 0; i < AshCap; i++)
            {
                float h1 = Hash01(i * 2.31f + 51.7f);
                float h2 = Hash01(i * 3.97f + 13.3f);
                float h3 = Hash01(i * 5.11f + 31.9f);
                float h4 = Hash01(i * 7.23f + 5.7f);
                ashSpecs[i] = new AmbientEmberSpec
                {
                    BaseOffset = new Vector3(h1 * 28f, h2 * 6.6f, h3 * 28f),
                    Size = Mathf.Lerp(0.065f, 0.155f, h4),
                    RiseSpeed = Mathf.Lerp(0.38f, 1.08f, h2),
                    SwayAmp = Mathf.Lerp(0.45f, 1.35f, h3),
                    Phase = h1 * Mathf.PI * 2f,
                    Hotness = h4,
                    TileIndex = (i * 7) & 63,
                };
            }

            sparkSpecs = new AmbientEmberSpec[SparkCap];
            for (int i = 0; i < SparkCap; i++)
            {
                float h1 = Hash01(i * 1.43f + 3.1f);
                float h2 = Hash01(i * 2.71f + 9.7f);
                float h3 = Hash01(i * 4.19f + 17.3f);
                float h4 = Hash01(i * 5.83f + 29.1f);
                sparkSpecs[i] = new AmbientEmberSpec
                {
                    BaseOffset = new Vector3(h1 * 30f, h2 * 7.0f, h3 * 30f),
                    Size = Mathf.Lerp(0.032f, 0.088f, h4 * h4),
                    RiseSpeed = Mathf.Lerp(0.85f, 2.40f, h2),
                    SwayAmp = Mathf.Lerp(0.35f, 1.25f, h3),
                    Phase = h1 * Mathf.PI * 2f + h4 * 4.0f,
                    Hotness = h4,
                    TileIndex = i & 63,
                };
            }
        }

        void DisableLights()
        {
            if (fireLightPerimA != null) fireLightPerimA.enabled = false;
            if (fireLightPerimB != null) fireLightPerimB.enabled = false;
            if (fireLightRoomA != null) fireLightRoomA.enabled = false;
            if (fireLightRoomB != null) fireLightRoomB.enabled = false;
        }

        static void SetLightPosInt(Light l, bool show, Vector3 pos, float intensity)
        {
            if (l == null) return;
            bool on = show && intensity > 0.04f;
            l.enabled = on;
            if (!on) return;
            l.transform.position = pos;
            l.intensity = intensity;
        }

        static Light BuildFireLight(Transform parent, string name, Color color, float range)
        {
            var go = new GameObject(name) { hideFlags = HideFlags.DontSave };
            go.transform.SetParent(parent, false);
            var l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = color;
            l.range = range;
            l.intensity = 14.0f;
            l.shadows = LightShadows.None;
            l.enabled = false;
            return l;
        }

        static float RadicalInverseBase2(int index)
        {
            uint n = (uint)index;
            float inv = 0.5f;
            float res = 0f;
            while (n > 0u)
            {
                if ((n & 1u) != 0u) res += inv;
                n >>= 1;
                inv *= 0.5f;
            }
            return res;
        }
    }
}
