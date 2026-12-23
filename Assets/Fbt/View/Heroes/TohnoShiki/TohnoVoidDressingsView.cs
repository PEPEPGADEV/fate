using System;
using System.Collections.Generic;
using Fbt.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace Fbt.View
{
    /// <summary>
    /// Strictly Void-only atmospheric and interactive interior dressings for Tohno Shiki's Round 8
    /// Abandoned Void Mansion:
    /// <list type="bullet">
    /// <item><b>Claustrophobic Hall Clutter</b>: merged static smooth-shaded dust-sheeted furniture silhouettes,
    /// wrought-iron standing candelabras, tattered antique velvet archway drapes, antique folding <i>byōbu</i> screens,
    /// library book stacks with open splayed tomes, and overturned chairs tucked along wide-hall flanks.</item>
    /// <item><b>Barricaded Real Doors</b>: heavy nailed weathered planks, iron bolt heads, and wedged
    /// overturned chairs on both sides of each randomly barricaded <see cref="MapNavGrid.MansionDoors"/> doorway.</item>
    /// <item><b>Non-Euclidean Warped Doors</b>: whisper-subtle drifting indigo-violet threshold mist
    /// curtains spanning paired doorways, visible strictly under Mystic Eyes.</item>
    /// <item><b>Japanese Wall Inscriptions &amp; Horror Markings</b>: 12 flush crimson blood-ink phrases from the
    /// pre-baked <c>TohnoVoid/jp_inscriptions</c> 2×4 atlas plus 4 subtle dried-oxblood handprint/clawed drag-streak
    /// decals on verified solid walls and floors, visible strictly under Mystic Eyes.</item>
    /// <item><b>Cursed Mirrors</b>: 5 tarnished bronze wall mirrors that flash with a flickering crimson
    /// Nanaya knife silhouette and spiderweb glass fracture when gazed upon under Mystic Eyes.</item>
    /// </list>
    /// Zero cost and fully hidden whenever <c>inMansionVoid</c> is false.
    /// </summary>
    internal sealed class TohnoVoidDressingsView
    {
        const string InscriptionsResourcePath = "TohnoVoid/jp_inscriptions";
        const int InscriptionCellCount = 8;
        const float MirrorWidth = 1.05f;
        const float MirrorHeight = 1.95f;
        const float MirrorBottomY = 0.72f;
        const float MirrorTriggerRadius = 5.5f;
        const float MirrorTriggerDot = 0.58f;
        const float MirrorFlashDuration = 0.72f;
        const float MirrorCooldownDuration = 22.0f;
        const float GlobalMirrorCooldownDuration = 13.0f;
        const float MirrorEtchedCrackAlpha = 0.28f;

        static readonly int IdColor = Shader.PropertyToID("_Color");
        static readonly int IdBaseColor = Shader.PropertyToID("_BaseColor");
        static readonly int IdSmoothness = Shader.PropertyToID("_Smoothness");
        static readonly int IdMetallic = Shader.PropertyToID("_Metallic");

        // Shared static procedural assets (all HideAndDontSave, disposed in DisposeSharedAssets).
        static Mesh sharedQuadMesh;
        static Mesh[] sharedInscriptionCellMeshes;
        static Mesh sharedClutterWoodMesh;
        static Mesh sharedClutterLinenMesh;
        static Mesh sharedClutterScreenMesh;
        static Mesh sharedClutterIronMesh;
        static Mesh sharedClutterVelvetMesh;
        static Mesh sharedBarricadePlanksMesh;
        static Mesh sharedBarricadeBoltsMesh;
        static Mesh sharedBarricadeChairMesh;
        static Mesh sharedMirrorFrameMesh;
        static Mesh sharedMirrorGlassMesh;

        static Material sharedClutterWoodMat;
        static Material sharedClutterLinenMat;
        static Material sharedClutterScreenMat;
        static Material sharedClutterIronMat;
        static Material sharedClutterVelvetMat;
        static Material sharedBarricadeWoodMat;
        static Material sharedBarricadeIronMat;
        static Material sharedWarpCurtainMat;
        static Material sharedInscriptionsMat;
        static Material sharedBloodMarkMat;
        static Material sharedMirrorFrameMat;
        static Material sharedMirrorGlassMat;
        static Material sharedMirrorNanayaMat;
        static Material sharedMirrorCrackMat;

        static Texture2D sharedWarpCurtainTex;
        static Texture2D sharedBloodMarkTex;
        static Texture2D sharedMirrorNanayaTex;
        static Texture2D sharedMirrorCrackTex;
        static Texture2D sharedInscriptionsTex; // Asset owned by Resources/HudAssets: never destroy, only clear ref.

#if UNITY_EDITOR
        static bool reloadHooked;
#endif

        readonly struct WallDecalPlacement
        {
            public readonly float LocalX, LocalZ, FloorY, CenterY, Width, Height, AngleDeg;
            public readonly Vector3 InwardNormal;
            public readonly int CellIndex;

            public WallDecalPlacement(float lx, float lz, float floorY, float centerY, Vector3 inwardNormal, float w, float h, int cell = -1, float angleDeg = 0f)
            {
                LocalX = lx; LocalZ = lz; FloorY = floorY; CenterY = centerY;
                InwardNormal = inwardNormal; Width = w; Height = h; CellIndex = cell; AngleDeg = angleDeg;
            }
        }

        readonly struct MirrorPlacement
        {
            public readonly float LocalX, LocalZ, FloorY;
            public readonly Vector3 InwardNormal;

            public MirrorPlacement(float lx, float lz, float floorY, Vector3 inwardNormal)
            {
                LocalX = lx; LocalZ = lz; FloorY = floorY; InwardNormal = inwardNormal;
            }
        }

        struct MirrorRuntime
        {
            public GameObject Root;
            public MeshRenderer NanayaRenderer, CrackRenderer;
            public Vector3 WorldCenter, InwardNormal;
            public float FloorY, FlashRemaining, CooldownRemaining;
            public bool HasCracked;
        }

        struct BarricadeSlot
        {
            public GameObject Root;
            public Transform PlanksTransform, BoltsLeftTransform, BoltsRightTransform;
        }

        struct WarpDoorSlot
        {
            public GameObject Root;
            public MeshRenderer LayerARenderer, LayerBRenderer;
        }

        // 12 verified flush solid interior wall inscriptions (0.045 m proud of plaster face; zero overlap with
        // real doors, windows, FakeDoorSpots, paintings, bookshelves, wainscot rails, or cursed mirrors).
        // Atlas 2x4 cells (verified visually):
        //   0=振り返るな, 1=十七分割, 2=お前の家ではない, 3=七夜,
        //   4=誰の血だ, 5=目を閉じるな, 6=殺せ, 7=ここは夢
        static readonly WallDecalPlacement[] InscriptionPlacements =
        {
            // 1. Grand Foyer South Wall (West bay, clear of corner plaster block -12.28, potted palm -11.75, pilaster -9.50 & armchair)
            new WallDecalPlacement(-10.48f, -21.075f, 2.56f, 2.04f, Vector3.forward, 1.72f, 0.90f, 0),
            // 2. West Parlor South Wall (above low sofa, clear of Door #3 at -28.16 & FakeDoor at -20.80)
            new WallDecalPlacement(-33.40f, -15.975f, 2.56f, 1.65f, Vector3.forward, 2.40f, 1.15f, 2),
            // 3. East Grand Dining Hall South Wall (above wine credenza, clear of Door #5 at +28.16 & FakeDoor at +20.80)
            new WallDecalPlacement( 33.80f, -15.975f, 2.56f, 1.65f, Vector3.forward, 2.40f, 1.15f, 4),
            // 4. SW Grand Ballroom North Wall (clear of Door #4 at -48.64 & FakeDoor/painting at -37.60/-38.40)
            new WallDecalPlacement(-43.40f, -16.665f, 2.56f, 1.65f, Vector3.back,    2.40f, 1.15f, 1),
            // 5. SW Grand Ballroom East Wall (north of Door #1 at -29.44)
            new WallDecalPlacement(-16.665f,-24.20f,  2.56f, 1.65f, Vector3.left,    2.40f, 1.15f, 6),
            // 6. East Great Library South Wall (above sofa, clear of Door #6 at +48.64)
            new WallDecalPlacement( 53.50f, -15.975f, 2.56f, 1.65f, Vector3.forward, 2.40f, 1.15f, 3),
            // 7. West Conservatory North Wall (above marble bench, clear of Door #13 at -48.64)
            new WallDecalPlacement(-43.60f,   8.295f, 2.56f, 1.65f, Vector3.back,    2.40f, 1.15f, 7),
            // 8. SE Servants' Hall West Wall (north of Door #2 at -29.44)
            new WallDecalPlacement( 16.665f,-24.20f,  2.56f, 1.65f, Vector3.right,   2.40f, 1.15f, 5),
            // 9. 2F North Landing East Gallery Wall (between painting +7.80 & Door #17 at +12.80)
            new WallDecalPlacement( 15.975f,  9.92f,  5.76f, 1.65f, Vector3.left,    2.15f, 1.05f, 5),
            // 10. 2F NW Akiha's Salon East Wall (between Door #18 at +19.20 & console/painting at +28.16)
            new WallDecalPlacement(-24.985f, 23.50f,  5.76f, 1.65f, Vector3.left,    2.40f, 1.15f, 0),
            // 11. 2F NE Shiki's Bedroom East Wall (north of bed/nightstand, clear of North wall windows)
            new WallDecalPlacement( 56.915f, 36.50f,  5.76f, 1.65f, Vector3.left,    2.40f, 1.15f, 3),
            // 12. 2F NE Guest Suite West Wall (between Door #19 at +19.20 & armoire at +28.16)
            new WallDecalPlacement( 24.985f, 23.50f,  5.76f, 1.65f, Vector3.right,   2.40f, 1.15f, 1),
        };

        // 5 tarnished tall antique wall mirrors flush on verified solid interior walls.
        static readonly MirrorPlacement[] MirrorPlacements =
        {
            // 1. 2F Shiki's Bedroom East Wall (facing West toward Door #21, between wardrobe +24.80 & nightstand +28.05)
            new MirrorPlacement( 56.96f, 26.40f, 5.76f, Vector3.left),
            // 2. 2F Akiha's Salon West Wall (facing East toward salon center, between Door #20 +29.68 & bookshelf +32.00)
            new MirrorPlacement(-39.06f, 30.85f, 5.76f, Vector3.right),
            // 3. 2F North Landing West Gallery Wall (facing East across landing, between painting +7.80 & Door #16 +12.80)
            new MirrorPlacement(-16.02f,  9.92f, 5.76f, Vector3.right),
            // 4. 1F West Parlor West Wall (facing East toward foyer archway, between Door #8 -9.34 & fireplace -5.64)
            new MirrorPlacement(-39.06f, -7.85f, 2.56f, Vector3.right),
            // 5. 1F East Grand Dining Hall East Wall (facing West toward foyer archway, between Door #10 -9.34 & sconce -6.00)
            new MirrorPlacement( 39.06f, -7.85f, 2.56f, Vector3.left),
        };

        // 4 subtle dried-oxblood horror handprint & clawed drag-streak decals on verified solid walls/floors
        // (strictly revealed under Mystic Eyes; zero overlap with inscriptions, doors, sconces, or furniture).
        static readonly WallDecalPlacement[] BloodMarkPlacements =
        {
            // 1. Grand Foyer East Archway Pier (below sconce, above wainscot — desperate clawed handprint by the arch)
            new WallDecalPlacement( 12.235f, -6.72f,  2.56f, 1.48f, Vector3.left, 0.72f, 0.88f, -1, -10f),
            // 2. Grand Foyer West Archway Floor Threshold (dragged finger streaks pulling West into the darkened parlor)
            new WallDecalPlacement(-10.65f, -10.40f,  2.56f, 0.028f, Vector3.up,  0.96f, 1.16f, -1,  76f),
            // 3. 1F West Parlor North Wall (solid plaster bay between Door #13 at -35.20 & NW corner palm -38.20)
            new WallDecalPlacement(-36.85f,   8.275f, 2.56f, 1.52f, Vector3.back, 0.76f, 0.92f, -1,   8f),
            // 4. 2F North Landing Floor (clawed smear just east of Grand Staircase top landing)
            new WallDecalPlacement(  6.80f,  12.60f,  5.76f, 0.028f, Vector3.up,  0.92f, 1.12f, -1, -24f),
        };

        readonly VoidSequenceDoorViewState[] seqBuf = new VoidSequenceDoorViewState[TohnoVoidTrial.MaxSequenceDoors];

        GameObject rootGo;
        GameObject clutterRoot;
        readonly BarricadeSlot[] barricadeSlots = new BarricadeSlot[TohnoVoidTrial.MaxSequenceDoors];
        readonly WarpDoorSlot[] warpSlots = new WarpDoorSlot[TohnoVoidTrial.MaxSequenceDoors];
        MeshRenderer[] inscriptionRenderers;
        Vector3[] inscriptionWorldPos;
        MeshRenderer[] bloodMarkRenderers;
        Vector3[] bloodMarkWorldPos;
        MirrorRuntime[] mirrors;

        MaterialPropertyBlock mpb;
        bool built;
        float globalMirrorCooldown;

        public void Step(
            Transform parent,
            Unit unit,
            IVoidTrialAbility provider,
            in VoidTrialViewState state,
            Vector3 heroWorld,
            Vector3 lookForward,
            float revealAlpha,
            float baseHorizonMeters,
            float activeHorizonMeters,
            float waveRadius,
            float escapeLift,
            float pulseClock,
            float udt,
            bool inMansionVoid,
            Action<Vector3> onMirrorScare = null)
        {
            if (!inMansionVoid || unit == null || provider == null || !state.Active)
            {
                Hide();
                return;
            }

            EnsureBuilt(parent);
            if (rootGo == null) return;
            if (!rootGo.activeSelf) rootGo.SetActive(true);

            float effHorizon = activeHorizonMeters + escapeLift * 14f;
            float opaqueVisRadius = Mathf.Max(baseHorizonMeters, effHorizon) + 3.5f;

            if (clutterRoot != null && !clutterRoot.activeSelf)
                clutterRoot.SetActive(true);

            StepSequenceDoors(unit, provider, heroWorld, revealAlpha, opaqueVisRadius, effHorizon, waveRadius, pulseClock);
            StepEyeOverlayDecals(inscriptionRenderers, inscriptionWorldPos, heroWorld, revealAlpha, effHorizon, waveRadius, pulseClock,
                new Color(0.96f, 0.14f, 0.20f, 0.94f), wavePad: 2.0f, horNear: 0.38f, horFar: 1.04f, pulseFreq: 1.45f, pulseBase: 0.84f, phaseStep: 1.13f);
            StepEyeOverlayDecals(bloodMarkRenderers, bloodMarkWorldPos, heroWorld, revealAlpha, effHorizon, waveRadius, pulseClock,
                new Color(1.00f, 0.94f, 0.94f, 0.88f), wavePad: 1.8f, horNear: 0.34f, horFar: 0.98f, pulseFreq: 0.92f, pulseBase: 0.86f, phaseStep: 2.17f);
            StepCursedMirrors(heroWorld, lookForward, revealAlpha, opaqueVisRadius, effHorizon, waveRadius, pulseClock, udt, onMirrorScare);
        }

        /// <summary>
        /// Round 10 Tohno Mansion Event mode: activates abandoned hall dressings (dust-sheeted furniture,
        /// overturned chairs, tattered velvet archway drapes, antique byobu screens, fallen books, and 5 weathered
        /// antique wall mirrors) with zero Void-Trial barricades, warp curtains, or mirror jumpscares.
        /// Reveals wall inscriptions &amp; dried-oxblood markings subtly when the local viewer has Mystic Eyes active.
        /// </summary>
        public void StepMansionEvent(
            Transform parent,
            Vector3 heroWorld,
            float visionMeters,
            bool showEyesMarkings,
            float pulseClock,
            bool active)
        {
            if (!active)
            {
                Hide();
                return;
            }

            EnsureBuilt(parent);
            if (rootGo == null) return;
            if (!rootGo.activeSelf) rootGo.SetActive(true);
            if (clutterRoot != null && !clutterRoot.activeSelf)
                clutterRoot.SetActive(true);

            // Never show Void Trial barricades or warp door curtains in Round 10.
            for (int i = 0; i < barricadeSlots.Length; i++)
                if (barricadeSlots[i].Root != null && barricadeSlots[i].Root.activeSelf)
                    barricadeSlots[i].Root.SetActive(false);
            for (int i = 0; i < warpSlots.Length; i++)
                if (warpSlots[i].Root != null && warpSlots[i].Root.activeSelf)
                    warpSlots[i].Root.SetActive(false);

            float visRadius = Mathf.Clamp(visionMeters, 8f, 26f);
            float eyesAlpha = showEyesMarkings ? 0.76f : 0f;
            float waveRad = visRadius + 6f;

            StepEyeOverlayDecals(inscriptionRenderers, inscriptionWorldPos, heroWorld, eyesAlpha, visRadius + 2.5f, waveRad, pulseClock,
                new Color(0.92f, 0.14f, 0.18f, 0.82f), wavePad: 2.0f, horNear: 0.42f, horFar: 1.05f, pulseFreq: 1.35f, pulseBase: 0.84f, phaseStep: 1.13f);
            StepEyeOverlayDecals(bloodMarkRenderers, bloodMarkWorldPos, heroWorld, eyesAlpha, visRadius + 2.0f, waveRad, pulseClock,
                new Color(0.96f, 0.86f, 0.86f, 0.78f), wavePad: 1.8f, horNear: 0.38f, horFar: 1.00f, pulseFreq: 0.90f, pulseBase: 0.86f, phaseStep: 2.17f);

            // Antique tarnished wall mirrors with permanent weathered hairline fractures (no jumpscare flashes).
            if (mirrors != null)
            {
                float mirrorRadius = visRadius + 6.0f;
                for (int i = 0; i < mirrors.Length; i++)
                {
                    ref var m = ref mirrors[i];
                    if (m.Root == null) continue;
                    var rel = m.WorldCenter - heroWorld;
                    float dist3D = Mathf.Sqrt(rel.x * rel.x + rel.y * rel.y * 0.25f + rel.z * rel.z);
                    bool show = dist3D <= mirrorRadius;
                    if (m.Root.activeSelf != show)
                        m.Root.SetActive(show);
                    if (!show) continue;

                    if (m.NanayaRenderer != null && m.NanayaRenderer.gameObject.activeSelf)
                        m.NanayaRenderer.gameObject.SetActive(false);
                    if (m.CrackRenderer != null)
                    {
                        if (!m.CrackRenderer.gameObject.activeSelf)
                            m.CrackRenderer.gameObject.SetActive(true);
                        float fade = 1f - SmoothEdge(mirrorRadius * 0.45f, mirrorRadius, dist3D);
                        var crackCol = showEyesMarkings
                            ? new Color(0.76f, 0.24f, 0.26f, 0.34f * fade)
                            : new Color(0.68f, 0.74f, 0.82f, 0.24f * fade);
                        ApplyColor(m.CrackRenderer, crackCol);
                    }
                }
            }
        }

        public void Hide()
        {
            globalMirrorCooldown = 0f;
            if (rootGo != null && rootGo.activeSelf)
                rootGo.SetActive(false);
        }

        public void Reset(bool destroyImmediate)
        {
            globalMirrorCooldown = 0f;
            if (mirrors != null)
            {
                for (int i = 0; i < mirrors.Length; i++)
                {
                    mirrors[i].FlashRemaining = 0f;
                    mirrors[i].CooldownRemaining = 0f;
                    mirrors[i].HasCracked = false;
                    if (mirrors[i].NanayaRenderer != null && mirrors[i].NanayaRenderer.gameObject.activeSelf)
                        mirrors[i].NanayaRenderer.gameObject.SetActive(false);
                    if (mirrors[i].CrackRenderer != null && mirrors[i].CrackRenderer.gameObject.activeSelf)
                        mirrors[i].CrackRenderer.gameObject.SetActive(false);
                }
            }

            if (destroyImmediate)
            {
                ViewRuntimeUtils.DestroySafe(ref rootGo);
                clutterRoot = null;
                Array.Clear(barricadeSlots, 0, barricadeSlots.Length);
                Array.Clear(warpSlots, 0, warpSlots.Length);
                inscriptionRenderers = null;
                inscriptionWorldPos = null;
                bloodMarkRenderers = null;
                bloodMarkWorldPos = null;
                mirrors = null;
                built = false;
            }
            else
            {
                Hide();
            }
        }

        void StepSequenceDoors(
            Unit unit,
            IVoidTrialAbility provider,
            Vector3 heroWorld,
            float revealAlpha,
            float opaqueVisRadius,
            float effHorizon,
            float waveRadius,
            float pulseClock)
        {
            int seqCount = provider.CopyVoidSequenceDoors(unit, seqBuf);
            float cx = MapNavGrid.MansionCenter.X * WorldScale.MetersPerUnit;
            float cz = MapNavGrid.MansionCenter.Y * WorldScale.MetersPerUnit;

            int activeBarricadeSlot = 0;
            int activeWarpSlot = 0;
            for (int s = 0; s < seqCount; s++)
            {
                ref readonly var entry = ref seqBuf[s];
                if (!entry.IsUnlocked)
                {
                    if (activeBarricadeSlot < barricadeSlots.Length)
                        UpdateBarricadeSlot(activeBarricadeSlot++, entry.DoorIndex, cx, cz, heroWorld, opaqueVisRadius);
                }
                else if (revealAlpha > 0.02f && activeWarpSlot < warpSlots.Length)
                {
                    UpdateUnlockedSequenceCurtainSlot(activeWarpSlot++, in entry, cx, cz, heroWorld, revealAlpha, effHorizon, waveRadius, pulseClock);
                }
            }

            for (int i = activeBarricadeSlot; i < barricadeSlots.Length; i++)
            {
                if (barricadeSlots[i].Root != null && barricadeSlots[i].Root.activeSelf)
                    barricadeSlots[i].Root.SetActive(false);
            }
            for (int i = activeWarpSlot; i < warpSlots.Length; i++)
            {
                if (warpSlots[i].Root != null && warpSlots[i].Root.activeSelf)
                    warpSlots[i].Root.SetActive(false);
            }
        }

        void UpdateBarricadeSlot(int slotIdx, byte doorIdx, float cx, float cz, Vector3 heroWorld, float opaqueVisRadius)
        {
            if (doorIdx >= MapNavGrid.MansionDoors.Length)
            {
                if (barricadeSlots[slotIdx].Root != null && barricadeSlots[slotIdx].Root.activeSelf)
                    barricadeSlots[slotIdx].Root.SetActive(false);
                return;
            }

            var d = MapNavGrid.MansionDoors[doorIdx];
            var worldPos = new Vector3(
                cx + d.LocalX * WorldScale.MetersPerUnit,
                d.ElevationY * WorldScale.MetersPerUnit,
                cz + d.LocalY * WorldScale.MetersPerUnit);

            var rel = worldPos - heroWorld;
            float dist3D = Mathf.Sqrt(rel.x * rel.x + rel.y * rel.y * 0.25f + rel.z * rel.z);
            bool show = dist3D <= opaqueVisRadius;

            EnsureBarricadeSlot(slotIdx);
            var slot = barricadeSlots[slotIdx];
            if (slot.Root == null) return;
            if (slot.Root.activeSelf != show)
                slot.Root.SetActive(show);
            if (!show) return;

            // AxisIsX == true: wall runs along Z, passage along X -> yaw 90 maps local X along Z (plank span) & local Z along X (passage).
            float yaw = d.AxisIsX ? 90f : 0f;
            slot.Root.transform.SetPositionAndRotation(worldPos, Quaternion.Euler(0f, yaw, 0f));

            float plankSpan = d.Width * WorldScale.MetersPerUnit + 0.45f;
            if (slot.PlanksTransform != null)
                slot.PlanksTransform.localScale = new Vector3(plankSpan, 1f, 1f);
            float boltOffset = plankSpan * 0.43f;
            if (slot.BoltsLeftTransform != null)
                slot.BoltsLeftTransform.localPosition = new Vector3(-boltOffset, 0f, 0f);
            if (slot.BoltsRightTransform != null)
                slot.BoltsRightTransform.localPosition = new Vector3(boltOffset, 0f, 0f);
        }

        void UpdateUnlockedSequenceCurtainSlot(
            int slotIdx,
            in VoidSequenceDoorViewState entry,
            float cx,
            float cz,
            Vector3 heroWorld,
            float revealAlpha,
            float effHorizon,
            float waveRadius,
            float pulseClock)
        {
            byte doorIdx = entry.DoorIndex;
            if (doorIdx >= MapNavGrid.MansionDoors.Length)
            {
                if (warpSlots[slotIdx].Root != null && warpSlots[slotIdx].Root.activeSelf)
                    warpSlots[slotIdx].Root.SetActive(false);
                return;
            }

            var d = MapNavGrid.MansionDoors[doorIdx];
            float wx = cx + d.LocalX * WorldScale.MetersPerUnit;
            float wz = cz + d.LocalY * WorldScale.MetersPerUnit;
            float wy = d.ElevationY * WorldScale.MetersPerUnit;
            const float curtainHeight = 2.85f;
            var centerPos = new Vector3(wx, wy + curtainHeight * 0.5f, wz);

            var rel = centerPos - heroWorld;
            float dist3D = Mathf.Sqrt(rel.x * rel.x + rel.y * rel.y * 0.25f + rel.z * rel.z);
            float waveClip = 1f - SmoothEdge(waveRadius - 2.0f, waveRadius + 0.4f, dist3D);
            float horFade = 1f - SmoothEdge(effHorizon * 0.36f, effHorizon * 1.04f, dist3D);
            float vis = revealAlpha * waveClip * horFade;

            bool show = vis > 0.012f;
            if (!show)
            {
                if (warpSlots[slotIdx].Root != null && warpSlots[slotIdx].Root.activeSelf)
                    warpSlots[slotIdx].Root.SetActive(false);
                return;
            }

            EnsureWarpDoorSlot(slotIdx);
            var slot = warpSlots[slotIdx];
            if (slot.Root == null) return;

            if (!slot.Root.activeSelf)
                slot.Root.SetActive(true);

            float yaw = d.AxisIsX ? 90f : 0f;
            float doorWidth = d.Width * WorldScale.MetersPerUnit;
            slot.Root.transform.SetPositionAndRotation(centerPos, Quaternion.Euler(0f, yaw, 0f));

            int seed = entry.StepIndex;
            float driftA = Mathf.Sin(pulseClock * 1.45f + seed * 1.73f);
            float driftB = Mathf.Cos(pulseClock * 1.12f + seed * 2.41f);

            Color colA, colB;
            if (entry.Traversed)
            {
                float alphaA = Mathf.Lerp(0.24f, 0.38f, 0.5f + 0.5f * driftA) * vis;
                float alphaB = Mathf.Lerp(0.20f, 0.32f, 0.5f + 0.5f * driftB) * vis;
                colA = new Color(0.26f, 0.58f, 0.76f, Mathf.Clamp01(alphaA));
                colB = new Color(0.20f, 0.44f, 0.62f, Mathf.Clamp01(alphaB));
            }
            else
            {
                float alphaA = Mathf.Lerp(0.42f, 0.64f, 0.5f + 0.5f * driftA) * vis;
                float alphaB = Mathf.Lerp(0.36f, 0.56f, 0.5f + 0.5f * driftB) * vis;
                colA = new Color(0.44f, 0.20f, 0.90f, Mathf.Clamp01(alphaA));
                colB = new Color(0.34f, 0.16f, 0.80f, Mathf.Clamp01(alphaB));
            }

            // Sit ±0.24 m proud of BOTH sides of the closed mahogany double-door leaves so the non-Euclidean shimmer is clearly visible from either room!
            if (slot.LayerARenderer != null)
            {
                slot.LayerARenderer.transform.localPosition = new Vector3(driftA * 0.04f, 0f, -0.24f);
                slot.LayerARenderer.transform.localScale = new Vector3(doorWidth * 1.04f, curtainHeight, 1f);
                ApplyColor(slot.LayerARenderer, colA);
            }
            if (slot.LayerBRenderer != null)
            {
                slot.LayerBRenderer.transform.localPosition = new Vector3(-driftB * 0.04f, 0.03f * driftA, 0.24f);
                slot.LayerBRenderer.transform.localScale = new Vector3(doorWidth * 1.04f, curtainHeight, 1f);
                ApplyColor(slot.LayerBRenderer, colB);
            }
        }

        void StepEyeOverlayDecals(
            MeshRenderer[] renderers,
            Vector3[] worldPos,
            Vector3 heroWorld,
            float revealAlpha,
            float effHorizon,
            float waveRadius,
            float pulseClock,
            Color tint,
            float wavePad,
            float horNear,
            float horFar,
            float pulseFreq,
            float pulseBase,
            float phaseStep)
        {
            if (renderers == null || worldPos == null) return;
            bool eyesActive = revealAlpha > 0.02f;
            for (int i = 0; i < renderers.Length; i++)
            {
                var mr = renderers[i];
                if (mr == null) continue;
                if (!eyesActive)
                {
                    if (mr.gameObject.activeSelf) mr.gameObject.SetActive(false);
                    continue;
                }

                var rel = worldPos[i] - heroWorld;
                float dist3D = Mathf.Sqrt(rel.x * rel.x + rel.y * rel.y * 0.25f + rel.z * rel.z);
                float waveClip = 1f - SmoothEdge(waveRadius - wavePad, waveRadius + 0.4f, dist3D);
                float horFade = 1f - SmoothEdge(effHorizon * horNear, effHorizon * horFar, dist3D);
                float alpha = revealAlpha * waveClip * horFade;
                bool show = alpha > 0.015f;
                if (mr.gameObject.activeSelf != show)
                    mr.gameObject.SetActive(show);
                if (!show) continue;

                float pulse = pulseBase + (1f - pulseBase) * Mathf.Sin(pulseClock * pulseFreq + i * phaseStep);
                ApplyColor(mr, new Color(tint.r, tint.g, tint.b, Mathf.Clamp01(alpha * tint.a * pulse)));
            }
        }

        void StepCursedMirrors(
            Vector3 heroWorld,
            Vector3 lookForward,
            float revealAlpha,
            float opaqueVisRadius,
            float effHorizon,
            float waveRadius,
            float pulseClock,
            float udt,
            Action<Vector3> onMirrorScare)
        {
            if (mirrors == null) return;
            if (globalMirrorCooldown > 0f)
                globalMirrorCooldown = Mathf.Max(0f, globalMirrorCooldown - udt);

            bool hasLook = lookForward.sqrMagnitude > 1e-4f;
            Vector3 lookDir = hasLook ? lookForward.normalized : Vector3.forward;
            Vector3 eyeWorld = heroWorld + Vector3.up * 1.55f;

            for (int i = 0; i < mirrors.Length; i++)
            {
                ref var m = ref mirrors[i];
                if (m.Root == null) continue;

                if (m.FlashRemaining > 0f)
                    m.FlashRemaining = Mathf.Max(0f, m.FlashRemaining - udt);
                if (m.CooldownRemaining > 0f)
                    m.CooldownRemaining = Mathf.Max(0f, m.CooldownRemaining - udt);

                var relFloor = m.WorldCenter - heroWorld;
                float dist3D = Mathf.Sqrt(relFloor.x * relFloor.x + relFloor.y * relFloor.y * 0.25f + relFloor.z * relFloor.z);
                bool showFrame = dist3D <= opaqueVisRadius;
                if (m.Root.activeSelf != showFrame)
                    m.Root.SetActive(showFrame);
                if (!showFrame) continue;

                // Check cursed reflection scare trigger strictly under Mystic Eyes, same floor, front side, gazing at mirror (paced by global cooldown).
                if (globalMirrorCooldown <= 0f && revealAlpha > 0.35f && m.CooldownRemaining <= 0f && hasLook && Mathf.Abs(heroWorld.y - m.FloorY) < 1.8f)
                {
                    Vector3 toMirror = m.WorldCenter - eyeWorld;
                    float eyeDist = toMirror.magnitude;
                    if (eyeDist <= MirrorTriggerRadius && eyeDist > 0.25f)
                    {
                        Vector3 toMirrorDir = toMirror / eyeDist;
                        // Ensure Shiki is standing in front of the mirror (not behind the wall in an adjacent room).
                        bool inFront = Vector3.Dot(m.InwardNormal, eyeWorld - m.WorldCenter) > 0.15f;
                        if (inFront && Vector3.Dot(lookDir, toMirrorDir) > MirrorTriggerDot)
                        {
                            globalMirrorCooldown = GlobalMirrorCooldownDuration;
                            m.FlashRemaining = MirrorFlashDuration;
                            m.CooldownRemaining = MirrorCooldownDuration;
                            m.HasCracked = true;
                            onMirrorScare?.Invoke(m.WorldCenter);
                        }
                    }
                }

                float waveClip = 1f - SmoothEdge(waveRadius - 1.8f, waveRadius + 0.4f, dist3D);
                float horFade = 1f - SmoothEdge(effHorizon * 0.40f, effHorizon * 1.04f, dist3D);
                float eyesVis = Mathf.Clamp01(revealAlpha * waveClip * horFade);

                // Nanaya knife reflection silhouette: active strictly during the 0.72 s scare flash.
                if (m.NanayaRenderer != null)
                {
                    bool showFlash = m.FlashRemaining > 0.001f;
                    if (m.NanayaRenderer.gameObject.activeSelf != showFlash)
                        m.NanayaRenderer.gameObject.SetActive(showFlash);
                    if (showFlash)
                    {
                        float elapsed = MirrorFlashDuration - m.FlashRemaining;
                        float onset = SmoothEdge(-0.025f, 0.045f, elapsed);
                        float tail = SmoothEdge(0f, 0.22f, m.FlashRemaining);
                        float flicker = 0.78f + 0.22f * Mathf.Sin(pulseClock * 49f + i * 3.7f) * Mathf.Cos(pulseClock * 23f);
                        float flashAlpha = Mathf.Clamp01(onset * tail * flicker);
                        ApplyColor(m.NanayaRenderer, new Color(1.00f, 0.24f, 0.28f, flashAlpha));
                    }
                }

                // Spiderweb glass fracture: vivid blood-crimson during flash, then faintly etched at 0.28 alpha afterward.
                if (m.CrackRenderer != null)
                {
                    bool flashActive = m.FlashRemaining > 0.001f;
                    float crackAlpha = 0f;
                    Color crackCol = Color.clear;
                    if (flashActive)
                    {
                        float elapsed = MirrorFlashDuration - m.FlashRemaining;
                        float onset = SmoothEdge(-0.025f, 0.04f, elapsed);
                        float tail = Mathf.Lerp(MirrorEtchedCrackAlpha, 1.0f, SmoothEdge(0f, 0.28f, m.FlashRemaining));
                        float flicker = 0.84f + 0.16f * Mathf.Sin(pulseClock * 38f + i * 2.1f);
                        crackAlpha = Mathf.Clamp01(onset * tail * flicker);
                        crackCol = new Color(1.00f, 0.16f, 0.22f, crackAlpha);
                    }
                    else if (m.HasCracked)
                    {
                        float etchedVis = Mathf.Max(0.45f * (1f - SmoothEdge(opaqueVisRadius * 0.45f, opaqueVisRadius, dist3D)), eyesVis);
                        crackAlpha = Mathf.Clamp01(MirrorEtchedCrackAlpha * etchedVis);
                        crackCol = new Color(0.76f, 0.22f, 0.26f, crackAlpha);
                    }

                    bool showCracks = crackAlpha > 0.01f;
                    if (m.CrackRenderer.gameObject.activeSelf != showCracks)
                        m.CrackRenderer.gameObject.SetActive(showCracks);
                    if (showCracks)
                        ApplyColor(m.CrackRenderer, crackCol);
                }
            }
        }

        void EnsureBuilt(Transform parent)
        {
            if (built && rootGo != null) return;
            EnsureSharedAssets();

            rootGo = new GameObject("TohnoVoidDressings") { hideFlags = HideFlags.DontSave };
            if (parent != null) rootGo.transform.SetParent(parent, false);

            float cx = MapNavGrid.MansionCenter.X * WorldScale.MetersPerUnit;
            float cz = MapNavGrid.MansionCenter.Y * WorldScale.MetersPerUnit;

            // 1. Merged static Void-only claustrophobic hall clutter (5 draw calls total for the entire mansion).
            if (sharedClutterWoodMesh != null && sharedClutterWoodMat != null)
            {
                clutterRoot = new GameObject("VoidHallClutter") { hideFlags = HideFlags.DontSave };
                clutterRoot.transform.SetParent(rootGo.transform, false);
                clutterRoot.transform.position = new Vector3(cx, 0f, cz);

                AddOpaquePart(clutterRoot.transform, "ClutterWood", sharedClutterWoodMesh, sharedClutterWoodMat);
                if (sharedClutterLinenMesh != null && sharedClutterLinenMat != null)
                    AddOpaquePart(clutterRoot.transform, "ClutterLinen", sharedClutterLinenMesh, sharedClutterLinenMat);
                if (sharedClutterScreenMesh != null && sharedClutterScreenMat != null)
                    AddOpaquePart(clutterRoot.transform, "ClutterScreens", sharedClutterScreenMesh, sharedClutterScreenMat);
                if (sharedClutterIronMesh != null && sharedClutterIronMat != null)
                    AddOpaquePart(clutterRoot.transform, "ClutterIron", sharedClutterIronMesh, sharedClutterIronMat);
                if (sharedClutterVelvetMesh != null && sharedClutterVelvetMat != null)
                    AddOpaquePart(clutterRoot.transform, "ClutterVelvet", sharedClutterVelvetMesh, sharedClutterVelvetMat);
            }

            // 2. Japanese wall inscriptions & subtle dried-oxblood horror markings (strictly under Mystic Eyes).
            if (sharedInscriptionsMat != null && sharedInscriptionCellMeshes != null)
                BuildDecalBatch(rootGo.transform, "VoidInscription", InscriptionPlacements, cx, cz, sharedInscriptionsMat, sharedInscriptionCellMeshes, null, out inscriptionRenderers, out inscriptionWorldPos);
            if (sharedBloodMarkMat != null && sharedQuadMesh != null)
                BuildDecalBatch(rootGo.transform, "VoidBloodMark", BloodMarkPlacements, cx, cz, sharedBloodMarkMat, null, sharedQuadMesh, out bloodMarkRenderers, out bloodMarkWorldPos);

            // 3. Five tarnished antique tall wall mirrors.
            if (sharedMirrorFrameMesh != null && sharedMirrorFrameMat != null && sharedMirrorGlassMesh != null && sharedMirrorGlassMat != null)
            {
                mirrors = new MirrorRuntime[MirrorPlacements.Length];
                float centerHeight = MirrorBottomY + MirrorHeight * 0.5f;
                var overlayScale = new Vector3(MirrorWidth - 0.14f, MirrorHeight - 0.16f, 1f);
                for (int i = 0; i < MirrorPlacements.Length; i++)
                {
                    var mp = MirrorPlacements[i];
                    var basePos = new Vector3(cx + mp.LocalX, mp.FloorY + centerHeight, cz + mp.LocalZ);
                    var mGo = new GameObject($"VoidCursedMirror_{i:00}") { hideFlags = HideFlags.DontSave };
                    mGo.transform.SetParent(rootGo.transform, false);
                    mGo.transform.SetPositionAndRotation(basePos, Quaternion.LookRotation(-mp.InwardNormal, Vector3.up));

                    AddOpaquePart(mGo.transform, "Frame", sharedMirrorFrameMesh, sharedMirrorFrameMat);
                    AddOpaquePart(mGo.transform, "Glass", sharedMirrorGlassMesh, sharedMirrorGlassMat);

                    // Crack & Nanaya overlays sit proud of glass surface (local z = -0.028).
                    MeshRenderer crackMr = sharedMirrorCrackMat != null && sharedQuadMesh != null
                        ? CreateLocalOverlayQuad(mGo.transform, "Cracks", new Vector3(0f, 0f, -0.050f), overlayScale, sharedQuadMesh, sharedMirrorCrackMat) : null;
                    MeshRenderer nanayaMr = sharedMirrorNanayaMat != null && sharedQuadMesh != null
                        ? CreateLocalOverlayQuad(mGo.transform, "NanayaReflection", new Vector3(0f, 0f, -0.055f), overlayScale, sharedQuadMesh, sharedMirrorNanayaMat) : null;

                    mGo.SetActive(false);
                    mirrors[i] = new MirrorRuntime
                    {
                        Root = mGo, NanayaRenderer = nanayaMr, CrackRenderer = crackMr,
                        WorldCenter = basePos + mp.InwardNormal * 0.04f, InwardNormal = mp.InwardNormal, FloorY = mp.FloorY,
                    };
                }
            }

            built = true;
        }

        static void BuildDecalBatch(
            Transform parent,
            string prefix,
            WallDecalPlacement[] placements,
            float cx,
            float cz,
            Material mat,
            Mesh[] cellMeshes,
            Mesh singleMesh,
            out MeshRenderer[] renderers,
            out Vector3[] worldPos)
        {
            renderers = new MeshRenderer[placements.Length];
            worldPos = new Vector3[placements.Length];
            for (int i = 0; i < placements.Length; i++)
            {
                var p = placements[i];
                var wp = new Vector3(cx + p.LocalX, p.FloorY + p.CenterY, cz + p.LocalZ);
                worldPos[i] = wp;

                Quaternion rot;
                if (p.InwardNormal.y > 0.5f)
                {
                    float rad = p.AngleDeg * Mathf.Deg2Rad;
                    rot = Quaternion.LookRotation(Vector3.down, new Vector3(Mathf.Sin(rad), 0f, Mathf.Cos(rad)));
                }
                else
                {
                    // LookRotation(-InwardNormal) puts local -Z along +InwardNormal (facing viewer, unmirrored kanji).
                    rot = Quaternion.LookRotation(-p.InwardNormal, Vector3.up) * Quaternion.Euler(0f, 0f, p.AngleDeg);
                }

                var mesh = cellMeshes != null ? cellMeshes[p.CellIndex] : singleMesh;
                var mr = CreateOverlayQuad(parent, $"{prefix}_{i:00}", mesh, mat);
                mr.transform.SetPositionAndRotation(wp, rot);
                mr.transform.localScale = new Vector3(p.Width, p.Height, 1f);
                mr.gameObject.SetActive(false);
                renderers[i] = mr;
            }
        }

        static MeshRenderer CreateLocalOverlayQuad(Transform parent, string name, Vector3 localPos, Vector3 localScale, Mesh mesh, Material mat)
        {
            var mr = CreateOverlayQuad(parent, name, mesh, mat);
            mr.transform.localPosition = localPos;
            mr.transform.localScale = localScale;
            mr.gameObject.SetActive(false);
            return mr;
        }

        void EnsureBarricadeSlot(int idx)
        {
            if (barricadeSlots[idx].Root != null || rootGo == null || sharedBarricadePlanksMesh == null) return;

            var slotGo = new GameObject($"VoidBarricade_{idx:00}") { hideFlags = HideFlags.DontSave };
            slotGo.transform.SetParent(rootGo.transform, false);

            var planksGo = AddOpaquePart(slotGo.transform, "Planks", sharedBarricadePlanksMesh, sharedBarricadeWoodMat);

            Transform boltsL = null, boltsR = null;
            if (sharedBarricadeBoltsMesh != null && sharedBarricadeIronMat != null)
            {
                boltsL = AddOpaquePart(slotGo.transform, "BoltsL", sharedBarricadeBoltsMesh, sharedBarricadeIronMat).transform;
                boltsR = AddOpaquePart(slotGo.transform, "BoltsR", sharedBarricadeBoltsMesh, sharedBarricadeIronMat).transform;
            }

            if (sharedBarricadeChairMesh != null && sharedBarricadeWoodMat != null)
            {
                // Wedged overturned antique dark-wood chairs braced against BOTH sides of the doorway (±0.42..0.65 m).
                var chairPos = AddOpaquePart(slotGo.transform, "ChairPos", sharedBarricadeChairMesh, sharedBarricadeWoodMat);
                chairPos.transform.localPosition = new Vector3(0.14f, 0f, 0.50f);
                chairPos.transform.localRotation = Quaternion.Euler(0f, 14f, 0f);

                var chairNeg = AddOpaquePart(slotGo.transform, "ChairNeg", sharedBarricadeChairMesh, sharedBarricadeWoodMat);
                chairNeg.transform.localPosition = new Vector3(-0.14f, 0f, -0.50f);
                chairNeg.transform.localRotation = Quaternion.Euler(0f, 194f, 0f);
            }

            slotGo.SetActive(false);
            barricadeSlots[idx] = new BarricadeSlot
            {
                Root = slotGo,
                PlanksTransform = planksGo.transform,
                BoltsLeftTransform = boltsL,
                BoltsRightTransform = boltsR,
            };
        }

        void EnsureWarpDoorSlot(int idx)
        {
            if (warpSlots[idx].Root != null || rootGo == null || sharedQuadMesh == null || sharedWarpCurtainMat == null) return;

            var slotGo = new GameObject($"VoidWarpCurtain_{idx:00}") { hideFlags = HideFlags.DontSave };
            slotGo.transform.SetParent(rootGo.transform, false);

            var layerA = CreateOverlayQuad(slotGo.transform, "VeilA", sharedQuadMesh, sharedWarpCurtainMat);
            var layerB = CreateOverlayQuad(slotGo.transform, "VeilB", sharedQuadMesh, sharedWarpCurtainMat);

            slotGo.SetActive(false);
            warpSlots[idx] = new WarpDoorSlot
            {
                Root = slotGo,
                LayerARenderer = layerA,
                LayerBRenderer = layerB,
            };
        }

        static GameObject AddOpaquePart(Transform parent, string name, Mesh mesh, Material mat)
        {
            var go = new GameObject(name) { hideFlags = HideFlags.DontSave };
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = true;
            return go;
        }

        static MeshRenderer CreateOverlayQuad(Transform parent, string name, Mesh mesh, Material mat)
        {
            var go = new GameObject(name) { hideFlags = HideFlags.DontSave };
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            return mr;
        }

        void ApplyColor(MeshRenderer mr, Color c)
        {
            if (mr == null) return;
            mpb ??= new MaterialPropertyBlock();
            mpb.Clear();
            mpb.SetColor(IdColor, c);
            mpb.SetColor(IdBaseColor, c);
            mr.SetPropertyBlock(mpb);
        }

        static void EnsureSharedAssets()
        {
#if UNITY_EDITOR
            if (!reloadHooked)
            {
                reloadHooked = true;
                UnityEditor.AssemblyReloadEvents.beforeAssemblyReload += DisposeSharedAssets;
            }
#endif
            if (sharedQuadMesh == null)
                sharedQuadMesh = BuildFrontQuadMesh("TohnoVoidDressingQuad", 0f, 0f, 1f, 1f);

            if (sharedInscriptionCellMeshes == null)
            {
                sharedInscriptionCellMeshes = new Mesh[InscriptionCellCount];
                const float padU = 0.004f;
                const float padV = 0.004f;
                // Cell 0..7 map top-to-bottom across the 2x4 jp_inscriptions atlas:
                // row 3 (top) -> cells 0,1; row 2 -> 2,3; row 1 -> 4,5; row 0 (bottom) -> 6,7.
                for (int c = 0; c < InscriptionCellCount; c++)
                {
                    int col = c & 1;
                    int row = 3 - (c >> 1);
                    float u0 = col * 0.5f + padU;
                    float u1 = (col + 1) * 0.5f - padU;
                    float v0 = row * 0.25f + padV;
                    float v1 = (row + 1) * 0.25f - padV;
                    sharedInscriptionCellMeshes[c] = BuildFrontQuadMesh($"TohnoVoidInscriptionCell_{c}", u0, v0, u1, v1);
                }
            }

            if (sharedClutterWoodMesh == null)
                BuildClutterMeshes();

            if (sharedBarricadePlanksMesh == null)
                BuildBarricadeMeshes();

            if (sharedMirrorFrameMesh == null)
                BuildMirrorMeshes();

            if (sharedClutterWoodMat == null)
            {
                var lit = ViewRuntimeUtils.ResolveShader(null, "Universal Render Pipeline/Lit", "Universal Render Pipeline/Simple Lit");
                if (lit != null)
                {
                    sharedClutterWoodMat = CreateLitMat(lit, "TohnoVoidClutterWood", new Color(0.20f, 0.13f, 0.09f, 1f), smoothness: 0.16f, metallic: 0.04f);
                    sharedClutterLinenMat = CreateLitMat(lit, "TohnoVoidClutterLinen", new Color(0.50f, 0.54f, 0.62f, 1f), smoothness: 0.06f, metallic: 0.0f);
                    sharedClutterScreenMat = CreateLitMat(lit, "TohnoVoidClutterScreen", new Color(0.46f, 0.39f, 0.26f, 1f), smoothness: 0.14f, metallic: 0.06f);
                    sharedClutterIronMat = CreateLitMat(lit, "TohnoVoidClutterIron", new Color(0.11f, 0.11f, 0.13f, 1f), smoothness: 0.38f, metallic: 0.78f);
                    sharedClutterVelvetMat = CreateLitMat(lit, "TohnoVoidClutterVelvet", new Color(0.32f, 0.055f, 0.075f, 1f), smoothness: 0.08f, metallic: 0.0f);
                    sharedBarricadeWoodMat = CreateLitMat(lit, "TohnoVoidBarricadeWood", new Color(0.24f, 0.16f, 0.10f, 1f), smoothness: 0.14f, metallic: 0.02f);
                    sharedBarricadeIronMat = CreateLitMat(lit, "TohnoVoidBarricadeIron", new Color(0.18f, 0.14f, 0.12f, 1f), smoothness: 0.28f, metallic: 0.68f);
                    sharedMirrorFrameMat = CreateLitMat(lit, "TohnoVoidMirrorFrame", new Color(0.26f, 0.19f, 0.11f, 1f), smoothness: 0.36f, metallic: 0.58f);
                    sharedMirrorGlassMat = CreateLitMat(lit, "TohnoVoidMirrorGlass", new Color(0.10f, 0.13f, 0.17f, 1f), smoothness: 0.64f, metallic: 0.38f);
                }
            }

            if (sharedWarpCurtainTex == null)
                sharedWarpCurtainTex = BuildWarpCurtainTexture();
            if (sharedWarpCurtainMat == null)
            {
                var unlit = ViewRuntimeUtils.ResolveShader(null, "Universal Render Pipeline/Particles/Unlit", "Sprites/Default");
                if (unlit != null)
                    sharedWarpCurtainMat = CreateAdditiveTransparentMat(unlit, "TohnoVoidWarpCurtainMat", sharedWarpCurtainTex, queue: 3016);
            }

            var spriteShader = ViewRuntimeUtils.ResolveShader(null, "Sprites/Default");
            if (spriteShader != null)
            {
                if (sharedBloodMarkTex == null)
                    sharedBloodMarkTex = BuildBloodMarkTexture();
                if (sharedBloodMarkMat == null && sharedBloodMarkTex != null)
                    sharedBloodMarkMat = CreateSpriteMat(spriteShader, "TohnoVoidBloodMarkMat", sharedBloodMarkTex, queue: 3017);

                if (sharedInscriptionsTex == null)
                    sharedInscriptionsTex = HudAssets.LoadTexture(InscriptionsResourcePath);
                if (sharedInscriptionsMat == null && sharedInscriptionsTex != null)
                    sharedInscriptionsMat = CreateSpriteMat(spriteShader, "TohnoVoidInscriptionsMat", sharedInscriptionsTex, queue: 3018);

                if (sharedMirrorCrackTex == null)
                    sharedMirrorCrackTex = BuildMirrorCrackTexture();
                if (sharedMirrorCrackMat == null && sharedMirrorCrackTex != null)
                    sharedMirrorCrackMat = CreateSpriteMat(spriteShader, "TohnoVoidMirrorCrackMat", sharedMirrorCrackTex, queue: 3020);

                if (sharedMirrorNanayaTex == null)
                    sharedMirrorNanayaTex = BuildMirrorNanayaTexture();
                if (sharedMirrorNanayaMat == null && sharedMirrorNanayaTex != null)
                    sharedMirrorNanayaMat = CreateSpriteMat(spriteShader, "TohnoVoidMirrorNanayaMat", sharedMirrorNanayaTex, queue: 3022);
            }
        }

        static Material CreateLitMat(Shader shader, string name, Color col, float smoothness, float metallic)
        {
            var m = new Material(shader) { name = name, hideFlags = HideFlags.HideAndDontSave };
            if (m.HasProperty(IdBaseColor)) m.SetColor(IdBaseColor, col);
            if (m.HasProperty(IdColor)) m.SetColor(IdColor, col);
            if (m.HasProperty(IdSmoothness)) m.SetFloat(IdSmoothness, smoothness);
            if (m.HasProperty(IdMetallic)) m.SetFloat(IdMetallic, metallic);
            return m;
        }

        static Material CreateSpriteMat(Shader shader, string name, Texture2D tex, int queue)
        {
            var m = new Material(shader) { name = name, hideFlags = HideFlags.HideAndDontSave };
            m.mainTexture = tex;
            m.renderQueue = queue;
            return m;
        }

        static Material CreateAdditiveTransparentMat(Shader shader, string name, Texture2D tex, int queue)
        {
            var m = new Material(shader) { name = name, hideFlags = HideFlags.HideAndDontSave };
            m.SetOverrideTag("RenderType", "Transparent");
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.EnableKeyword("_BLENDMODE_ADD");
            if (tex != null)
            {
                if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", tex);
                if (m.HasProperty("_MainTex")) m.SetTexture("_MainTex", tex);
            }
            if (m.HasProperty("_Surface")) m.SetFloat("_Surface", 1f);
            if (m.HasProperty("_Blend")) m.SetFloat("_Blend", 2f);
            if (m.HasProperty("_SrcBlend")) m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            if (m.HasProperty("_DstBlend")) m.SetFloat("_DstBlend", (float)BlendMode.One);
            if (m.HasProperty("_SrcBlendAlpha")) m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            if (m.HasProperty("_DstBlendAlpha")) m.SetFloat("_DstBlendAlpha", (float)BlendMode.One);
            if (m.HasProperty("_ZWrite")) m.SetFloat("_ZWrite", 0f);
            if (m.HasProperty("_Cull")) m.SetFloat("_Cull", (float)CullMode.Off);
            m.renderQueue = queue;
            return m;
        }

        // Front-facing quad with normal along local -Z so Quaternion.LookRotation(-inwardNormal) faces the viewer
        // with u0 on viewer's left and u1 on viewer's right (zero horizontal mirroring!).
        static Mesh BuildFrontQuadMesh(string name, float u0, float v0, float u1, float v1)
        {
            var mesh = new Mesh { name = name, hideFlags = HideFlags.HideAndDontSave };
            mesh.vertices = new[]
            {
                new Vector3(-0.5f, -0.5f, 0f),
                new Vector3( 0.5f, -0.5f, 0f),
                new Vector3( 0.5f,  0.5f, 0f),
                new Vector3(-0.5f,  0.5f, 0f),
            };
            mesh.uv = new[]
            {
                new Vector2(u0, v0),
                new Vector2(u1, v0),
                new Vector2(u1, v1),
                new Vector2(u0, v1),
            };
            mesh.normals = new[] { Vector3.back, Vector3.back, Vector3.back, Vector3.back };
            mesh.triangles = new[] { 0, 3, 2, 0, 2, 1 };
            mesh.RecalculateBounds();
            return mesh;
        }

        // =========================================================================
        // PROCEDURAL MESH BUILDERS: HALL CLUTTER, BARRICADES & CURSED MIRRORS
        // =========================================================================

        static void BuildClutterMeshes()
        {
            var wood = new MeshCollector();
            var linen = new MeshCollector();
            var screen = new MeshCollector();
            var iron = new MeshCollector();
            var velvet = new MeshCollector();
            const float y0 = MapNavGrid.MansionGroundHeight * WorldScale.MetersPerUnit; // 2.56 m

            // --- 1. Grand Foyer Alcoves (≥ 3.5 m clear of Main Door #0, archways, Inscription #1 & grand staircase) ---
            AddDrapedArmchair(wood, linen, new Vector3(-8.85f, y0, -18.50f), yawDeg: 32f, scale: 1.08f);
            AddDrapedStatuePedestal(wood, linen, new Vector3(9.80f, y0, -19.20f), yawDeg: -22f);
            AddOverturnedChair(wood, new Vector3(-5.60f, y0, 5.40f), yawDeg: 38f);
            AddDrapedArmchair(wood, linen, new Vector3(10.80f, y0, 3.60f), yawDeg: -102f, scale: 1.02f);
            AddStandingCandelabra(iron, linen, new Vector3(4.75f, y0, -20.10f), yawDeg: 18f, scale: 1.04f);
            AddStandingCandelabra(iron, linen, new Vector3(-11.45f, y0, 7.60f), yawDeg: -36f, scale: 1.00f);

            // Tattered antique oxblood velvet archway drapes hugging Grand Foyer East & West Archway jambs (0.56 m wide; >5.0 m clear opening).
            for (int side = -1; side <= 1; side += 2)
            {
                float foyerX = side * 12.18f;
                float wingX = side * 16.64f;
                float yawFoyer = side < 0 ? 90f : -90f;
                float yawWing = side < 0 ? -90f : 90f;
                // North jamb (-7.84) & South jamb (-13.92): tieback pulls toward the jamb side so passage stays wide open.
                AddPleatedVelvetDrape(velvet, new Vector3(foyerX, y0, -8.14f), yawFoyer, width: 0.56f, height: 2.44f, tieDir: side < 0 ? -1f : 1f, seed: side * 3 + 1);
                AddPleatedVelvetDrape(velvet, new Vector3(foyerX, y0, -13.62f), yawFoyer, width: 0.56f, height: 2.44f, tieDir: side < 0 ? 1f : -1f, seed: side * 3 + 2);
                AddPleatedVelvetDrape(velvet, new Vector3(wingX, y0, -8.14f), yawWing, width: 0.56f, height: 2.44f, tieDir: side < 0 ? 1f : -1f, seed: side * 5 + 3);
                AddPleatedVelvetDrape(velvet, new Vector3(wingX, y0, -13.62f), yawWing, width: 0.56f, height: 2.44f, tieDir: side < 0 ? -1f : 1f, seed: side * 5 + 4);
            }

            // --- 2. West Parlor (≥ 3.5 m clear of Doors #3, #8, #9, #12 & West Archway) ---
            AddByobuScreen(wood, screen, new Vector3(-19.40f, y0, 4.20f), yawDeg: -32f);
            AddDrapedArmchair(wood, linen, new Vector3(-36.40f, y0, -14.20f), yawDeg: 40f, scale: 1.05f);
            AddOverturnedChair(wood, new Vector3(-31.80f, y0, -0.40f), yawDeg: 124f);
            AddDrapedTable(wood, linen, iron, new Vector3(-18.40f, y0, 0.20f), yawDeg: 86f);
            AddStandingCandelabra(iron, linen, new Vector3(-38.05f, y0, 5.80f), yawDeg: 52f, scale: 1.02f);

            // --- 3. East Grand Dining Hall (≥ 3.5 m clear of Doors #5, #10, #11, #14 & East Archway) ---
            AddByobuScreen(wood, screen, new Vector3(20.60f, y0, 4.40f), yawDeg: 28f);
            AddOverturnedChair(wood, new Vector3(31.20f, y0, -6.20f), yawDeg: -48f);
            AddOverturnedChair(wood, new Vector3(31.00f, y0, -1.20f), yawDeg: 142f);
            AddDrapedStatuePedestal(wood, linen, new Vector3(36.40f, y0, -14.20f), yawDeg: -35f);
            AddDrapedArmchair(wood, linen, new Vector3(18.60f, y0, -0.20f), yawDeg: 95f, scale: 1.04f);
            AddStandingCandelabra(iron, linen, new Vector3(22.10f, y0, 7.40f), yawDeg: -22f, scale: 1.03f);

            // --- 4. SW Grand Ballroom (≥ 5.5 m clear of Doors #1, #3, #4, pillars & piano dais) ---
            AddByobuScreen(wood, screen, new Vector3(-31.20f, y0, -22.20f), yawDeg: 35f);
            AddByobuScreen(wood, screen, new Vector3(-43.60f, y0, -33.40f), yawDeg: -26f);
            AddDrapedArmchair(wood, linen, new Vector3(-53.60f, y0, -20.20f), yawDeg: 130f, scale: 1.10f);
            AddDrapedStatuePedestal(wood, linen, new Vector3(-53.60f, y0, -35.60f), yawDeg: 45f);
            AddDrapedTable(wood, linen, iron, new Vector3(-20.60f, y0, -36.20f), yawDeg: -30f);
            AddDrapedArmchair(wood, linen, new Vector3(-20.40f, y0, -20.60f), yawDeg: -140f, scale: 1.06f);
            AddOverturnedChair(wood, new Vector3(-33.40f, y0, -34.20f), yawDeg: 64f);
            AddOverturnedChair(wood, new Vector3(-42.20f, y0, -22.40f), yawDeg: -115f);
            AddStandingCandelabra(iron, linen, new Vector3(-17.55f, y0, -34.20f), yawDeg: -84f, scale: 1.06f);
            AddStandingCandelabra(iron, linen, new Vector3(-41.20f, y0, -37.80f), yawDeg: 12f, scale: 1.05f);
            // Flanking tattered velvet drapes hugging outside Door #1 (East Ballroom wall) & Door #3 (North Ballroom wall) jambs.
            AddPleatedVelvetDrape(velvet, new Vector3(-16.74f, y0, -27.56f), yawDeg: -90f, width: 0.54f, height: 2.60f, tieDir:  1f, seed: 11);
            AddPleatedVelvetDrape(velvet, new Vector3(-16.74f, y0, -31.32f), yawDeg: -90f, width: 0.54f, height: 2.60f, tieDir: -1f, seed: 12);
            AddPleatedVelvetDrape(velvet, new Vector3(-29.74f, y0, -16.74f), yawDeg: 180f, width: 0.54f, height: 2.55f, tieDir:  1f, seed: 13);
            AddPleatedVelvetDrape(velvet, new Vector3(-26.58f, y0, -16.74f), yawDeg: 180f, width: 0.54f, height: 2.55f, tieDir: -1f, seed: 14);

            // --- 5. East Great Library (hugging stack ends & reading bays, ≥ 5 m clear of Doors #6, #10, #11, #15) ---
            AddLibraryClutterStack(wood, screen, new Vector3(45.40f, y0, -10.20f), yawDeg: 14f);
            AddLibraryClutterStack(wood, screen, new Vector3(51.10f, y0, -5.60f), yawDeg: -18f);
            AddLibraryClutterStack(wood, screen, new Vector3(51.10f, y0, 4.20f), yawDeg: 24f);
            AddLibraryClutterStack(wood, screen, new Vector3(45.40f, y0, -0.40f), yawDeg: -11f);
            AddOverturnedChair(wood, new Vector3(52.80f, y0, -3.20f), yawDeg: 52f);
            AddDrapedArmchair(wood, linen, new Vector3(54.80f, y0, 5.80f), yawDeg: -135f, scale: 1.02f);

            sharedClutterWoodMesh = wood.ToMesh("TohnoVoidClutterWoodMesh");
            sharedClutterLinenMesh = linen.ToMesh("TohnoVoidClutterLinenMesh");
            sharedClutterScreenMesh = screen.ToMesh("TohnoVoidClutterScreenMesh");
            sharedClutterIronMesh = iron.ToMesh("TohnoVoidClutterIronMesh");
            sharedClutterVelvetMesh = velvet.ToMesh("TohnoVoidClutterVelvetMesh");
        }

        static float SuperNorm(float ca, float sa, float sq) =>
            sq > 2.01f ? Mathf.Pow(Mathf.Pow(Mathf.Abs(ca), sq) + Mathf.Pow(Mathf.Abs(sa), sq), -1f / sq) : 1f;

        static void AddCabrioleLeg(MeshCollector wood, Vector3 pos, Quaternion rot, Vector3 footLocal, float scale)
        {
            (float y, float r)[] legProfile =
            {
                (0.00f * scale, 0.044f * scale), (0.035f * scale, 0.048f * scale),
                (0.085f * scale, 0.028f * scale), (0.165f * scale, 0.042f * scale), (0.245f * scale, 0.036f * scale),
            };
            wood.AddLathedProfile(pos + rot * footLocal, rot, legProfile, segs: 8, squirclePower: 2.2f, capBottom: true, capTop: false);
        }

        static void AddDrapedArmchair(MeshCollector wood, MeshCollector linen, Vector3 pos, float yawDeg, float scale)
        {
            var rot = Quaternion.Euler(0f, yawDeg, 0f);
            for (int sx = -1; sx <= 1; sx += 2)
                for (int sz = -1; sz <= 1; sz += 2)
                    AddCabrioleLeg(wood, pos, rot, new Vector3(sx * 0.43f, 0f, sz * 0.40f) * scale, scale);

            // Smooth-shaded 28-seg × 12-ring sculpted draped wingback silhouette (ZERO stacked box steps!).
            (float y, float cz, float rx, float rzf, float rzb, float sq, float fold, float arm)[] spec =
            {
                (0.09f,  0.03f, 0.58f, 0.56f, 0.51f, 2.8f, 0.046f, 0.00f),
                (0.24f,  0.02f, 0.55f, 0.53f, 0.48f, 2.9f, 0.038f, 0.00f),
                (0.42f,  0.02f, 0.54f, 0.52f, 0.46f, 3.0f, 0.030f, 0.02f),
                (0.56f, -0.02f, 0.55f, 0.46f, 0.44f, 2.8f, 0.024f, 0.07f),
                (0.70f, -0.08f, 0.54f, 0.36f, 0.40f, 2.6f, 0.022f, 0.11f),
                (0.84f, -0.15f, 0.51f, 0.28f, 0.34f, 2.5f, 0.020f, 0.08f),
                (0.98f, -0.21f, 0.47f, 0.23f, 0.27f, 2.4f, 0.018f, 0.03f),
                (1.14f, -0.25f, 0.45f, 0.20f, 0.23f, 2.3f, 0.015f, 0.02f),
                (1.30f, -0.27f, 0.41f, 0.18f, 0.20f, 2.2f, 0.011f, 0.00f),
                (1.42f, -0.28f, 0.33f, 0.14f, 0.15f, 2.1f, 0.006f, 0.00f),
                (1.49f, -0.28f, 0.20f, 0.09f, 0.09f, 2.0f, 0.002f, 0.00f),
                (1.53f, -0.28f, 0.08f, 0.04f, 0.04f, 2.0f, 0.000f, 0.00f),
            };

            const int segs = 28;
            var rings = new Vector3[spec.Length, segs];
            for (int r = 0; r < spec.Length; r++)
            {
                var k = spec[r];
                float hemT = 1f - Mathf.Clamp01((k.y - 0.09f) / 0.36f);
                for (int s = 0; s < segs; s++)
                {
                    float a = s * Mathf.PI * 2f / segs;
                    float ca = Mathf.Cos(a), sa = Mathf.Sin(a);
                    float sn = SuperNorm(ca, sa, k.sq);
                    float flute = Mathf.Sin(a * 12f + 0.35f) * 0.68f + Mathf.Sin(a * 5f - 0.7f) * 0.32f;
                    float cornerPinch = Mathf.Pow(Mathf.Abs(Mathf.Sin(a * 2f)), 1.6f) * 0.025f * hemT;
                    float sideMask = Mathf.Pow(Mathf.Abs(ca), 2.4f) * Mathf.Clamp01(0.65f + 0.35f * sa);
                    float add = flute * k.fold + cornerPinch + k.arm * sideMask;
                    float rz = sa >= 0f ? k.rzf : k.rzb;
                    float yOff = r == 0
                        ? (Mathf.Sin(a * 7f + 0.5f) * 0.020f + Mathf.Cos(a * 11f) * 0.012f)
                        : (r >= 3 && r <= 5 && sa > 0.15f ? -0.055f * Mathf.Clamp01((sa - 0.15f) / 0.85f) * (1f - sideMask) : 0f);
                    rings[r, s] = new Vector3(ca * (k.rx * sn + add), k.y + yOff, k.cz + sa * (rz * sn + add * 0.85f)) * scale;
                }
            }
            linen.AddSmoothLoft(pos, rot, rings, capBottom: true, new Vector3(0f, 0.12f, 0.03f) * scale, capTop: true, new Vector3(0f, 1.55f, -0.28f) * scale);
        }

        static void AddDrapedStatuePedestal(MeshCollector wood, MeshCollector linen, Vector3 pos, float yawDeg)
        {
            var rot = Quaternion.Euler(0f, yawDeg, 0f);
            // Carved stepped octagonal dark-wood plinth base (y = 0..0.32 m; veiled cloth rests cleanly atop cornice!).
            (float y, float r)[] plinth = { (0.00f, 0.49f), (0.06f, 0.48f), (0.09f, 0.41f), (0.24f, 0.39f), (0.27f, 0.46f), (0.32f, 0.45f) };
            wood.AddLathedProfile(pos, rot, plinth, segs: 12, squirclePower: 3.4f, capBottom: true, capTop: true);

            // Tall eerie veiled humanoid silhouette rising organically from plinth top (y = 0.31..1.91 m).
            (float y, float ox, float oz, float rx, float rz, float fold, float tilt)[] spec =
            {
                (0.31f,  0.000f,  0.000f, 0.42f, 0.41f, 0.038f, 0.000f),
                (0.48f,  0.004f, -0.005f, 0.37f, 0.35f, 0.036f, 0.000f),
                (0.70f,  0.008f, -0.008f, 0.33f, 0.31f, 0.034f, 0.000f),
                (0.94f,  0.010f, -0.006f, 0.30f, 0.26f, 0.030f, 0.000f),
                (1.14f,  0.008f,  0.000f, 0.33f, 0.25f, 0.026f, 0.015f),
                (1.28f,  0.002f,  0.005f, 0.38f, 0.23f, 0.022f, 0.035f),
                (1.40f, -0.004f,  0.012f, 0.32f, 0.21f, 0.018f, 0.030f),
                (1.50f, -0.006f,  0.018f, 0.20f, 0.18f, 0.014f, 0.010f),
                (1.60f, -0.005f,  0.026f, 0.18f, 0.18f, 0.010f, 0.000f),
                (1.72f, -0.003f,  0.032f, 0.17f, 0.18f, 0.006f, 0.000f),
                (1.82f, -0.002f,  0.030f, 0.13f, 0.14f, 0.003f, 0.000f),
                (1.88f, -0.002f,  0.026f, 0.07f, 0.07f, 0.000f, 0.000f),
            };

            const int segs = 24;
            var rings = new Vector3[spec.Length, segs];
            for (int r = 0; r < spec.Length; r++)
            {
                var k = spec[r];
                for (int s = 0; s < segs; s++)
                {
                    float a = s * Mathf.PI * 2f / segs;
                    float ca = Mathf.Cos(a), sa = Mathf.Sin(a);
                    float flute = Mathf.Sin(a * 14f + r * 0.08f) * 0.62f + Mathf.Cos(a * 6f - 0.5f) * 0.38f;
                    float yOff = ca * k.tilt + (r == 0 ? Mathf.Sin(a * 9f) * 0.010f : 0f);
                    rings[r, s] = new Vector3(k.ox + ca * (k.rx + flute * k.fold), k.y + yOff, k.oz + sa * (k.rz + flute * k.fold * 0.85f));
                }
            }
            linen.AddSmoothLoft(pos, rot, rings, capBottom: true, new Vector3(0f, 0.315f, 0f), capTop: true, new Vector3(-0.002f, 1.91f, 0.024f));
        }

        static void AddDrapedTable(MeshCollector wood, MeshCollector linen, MeshCollector iron, Vector3 pos, float yawDeg)
        {
            var rot = Quaternion.Euler(0f, yawDeg, 0f);
            for (int sx = -1; sx <= 1; sx += 2)
                for (int sz = -1; sz <= 1; sz += 2)
                    AddCabrioleLeg(wood, pos, rot, new Vector3(sx * 0.63f, 0f, sz * 0.35f), scale: 1.05f);

            // Smooth 32-seg pleated tablecloth with pinched corner drape swells & softly beveled top lip.
            (float y, float rx, float rz, float sq, float fold, float flare)[] spec =
            {
                (0.24f, 0.81f, 0.51f, 3.3f, 0.044f, 0.075f),
                (0.42f, 0.79f, 0.49f, 3.4f, 0.034f, 0.052f),
                (0.64f, 0.77f, 0.47f, 3.6f, 0.022f, 0.030f),
                (0.80f, 0.76f, 0.46f, 3.8f, 0.011f, 0.012f),
                (0.87f, 0.75f, 0.45f, 3.9f, 0.004f, 0.004f),
                (0.90f, 0.71f, 0.41f, 3.8f, 0.000f, 0.000f),
                (0.905f, 0.52f, 0.28f, 3.2f, 0.000f, 0.000f),
                (0.902f, 0.24f, 0.13f, 2.4f, 0.000f, 0.000f),
            };

            const int segs = 32;
            var rings = new Vector3[spec.Length, segs];
            for (int r = 0; r < spec.Length; r++)
            {
                var k = spec[r];
                float hemMask = 1f - Mathf.Clamp01((k.y - 0.24f) / 0.52f);
                for (int s = 0; s < segs; s++)
                {
                    float a = s * Mathf.PI * 2f / segs;
                    float ca = Mathf.Cos(a), sa = Mathf.Sin(a);
                    float sn = SuperNorm(ca, sa, k.sq);
                    float cornerMask = Mathf.Pow(Mathf.Abs(Mathf.Sin(a * 2f)), 1.7f);
                    float flute = Mathf.Sin(a * 16f + 0.2f) * 0.65f + Mathf.Cos(a * 8f) * 0.35f;
                    float extra = flute * k.fold + cornerMask * k.flare;
                    float yDrop = -cornerMask * 0.10f * hemMask + (r == 0 ? flute * 0.015f : 0f);
                    rings[r, s] = new Vector3(ca * (k.rx * sn + extra), k.y + yDrop, sa * (k.rz * sn + extra * 0.85f));
                }
            }
            linen.AddSmoothLoft(pos, rot, rings, capBottom: true, new Vector3(0f, 0.26f, 0f), capTop: true, new Vector3(0f, 0.900f, 0f));

            // Slender wrought-iron tabletop dead candelabra resting off-center on the draped table!
            AddTabletopCandelabra(iron, linen, pos + rot * new Vector3(0.24f, 0.902f, 0.04f), yawDeg + 18f);
        }

        static void AddTabletopCandelabra(MeshCollector iron, MeshCollector wax, Vector3 basePos, float yawDeg)
        {
            var rot = Quaternion.Euler(0f, yawDeg, 0f);
            (float y, float r)[] stem =
            {
                (0.00f, 0.095f), (0.025f, 0.088f), (0.055f, 0.040f), (0.14f, 0.016f),
                (0.21f, 0.032f), (0.27f, 0.015f),  (0.36f, 0.018f),  (0.39f, 0.046f), (0.415f, 0.038f),
            };
            iron.AddLathedProfile(basePos, rot, stem, segs: 10, squirclePower: 2f, capBottom: true, capTop: true);
            AddCandleStub(wax, basePos + Vector3.up * 0.41f, rot, height: 0.12f, radius: 0.017f, tiltDeg: 4f);

            for (int side = -1; side <= 1; side += 2)
            {
                Vector3[] armPts = { new Vector3(0f, 0.25f, 0f), new Vector3(side * 0.06f, 0.22f, 0f), new Vector3(side * 0.125f, 0.26f, 0f), new Vector3(side * 0.155f, 0.34f, 0f) };
                float[] armR = { 0.012f, 0.010f, 0.009f, 0.011f };
                AddCandelabraBranch(iron, wax, basePos, rot, armPts, armR, panRadius: 0.044f, stubH: side < 0 ? 0.085f : 0.105f, stubR: 0.015f, tiltDeg: side * 6f);
            }
        }

        static void AddStandingCandelabra(MeshCollector iron, MeshCollector wax, Vector3 pos, float yawDeg, float scale)
        {
            var rot = Quaternion.Euler(0f, yawDeg, 0f);
            for (int l = 0; l < 3; l++)
            {
                var legRot = rot * Quaternion.Euler(0f, l * 120f, 0f);
                Vector3[] legPts =
                {
                    new Vector3(0.30f, 0.015f, 0f) * scale, new Vector3(0.24f, 0.075f, 0f) * scale,
                    new Vector3(0.14f, 0.11f,  0f) * scale, new Vector3(0.07f, 0.22f,  0f) * scale, new Vector3(0.02f, 0.30f, 0f) * scale,
                };
                float[] legR = { 0.022f * scale, 0.019f * scale, 0.018f * scale, 0.020f * scale, 0.022f * scale };
                iron.AddTubePath(pos, legRot, legPts, legR, segs: 7, capStart: true, capEnd: false);
            }

            (float y, float r)[] stem =
            {
                (0.18f * scale, 0.034f * scale), (0.26f * scale, 0.058f * scale), (0.34f * scale, 0.032f * scale),
                (0.68f * scale, 0.023f * scale), (0.84f * scale, 0.048f * scale), (0.92f * scale, 0.022f * scale),
                (1.30f * scale, 0.020f * scale), (1.40f * scale, 0.044f * scale), (1.48f * scale, 0.020f * scale),
                (1.66f * scale, 0.022f * scale), (1.70f * scale, 0.068f * scale), (1.74f * scale, 0.056f * scale),
            };
            iron.AddLathedProfile(pos, rot, stem, segs: 10, squirclePower: 2f, capBottom: true, capTop: true);
            AddCandleStub(wax, pos + Vector3.up * (1.73f * scale), rot, height: 0.19f * scale, radius: 0.022f * scale, tiltDeg: 3f);

            float[] stubHeights = { 0.14f, 0.10f, 0.16f };
            for (int arm = 0; arm < 3; arm++)
            {
                var armRot = rot * Quaternion.Euler(0f, arm * 120f + 60f, 0f);
                Vector3[] armPts =
                {
                    new Vector3(0.02f, 1.40f, 0f) * scale, new Vector3(0.11f, 1.33f, 0f) * scale,
                    new Vector3(0.21f, 1.38f, 0f) * scale, new Vector3(0.27f, 1.50f, 0f) * scale, new Vector3(0.26f, 1.62f, 0f) * scale,
                };
                float[] armR = { 0.015f * scale, 0.013f * scale, 0.012f * scale, 0.012f * scale, 0.014f * scale };
                AddCandelabraBranch(iron, wax, pos, armRot, armPts, armR, panRadius: 0.062f * scale, stubH: stubHeights[arm] * scale, stubR: 0.019f * scale, tiltDeg: (arm - 1) * 5f);
            }
        }

        static void AddCandelabraBranch(MeshCollector iron, MeshCollector wax, Vector3 pos, Quaternion rot, Vector3[] armPts, float[] armR, float panRadius, float stubH, float stubR, float tiltDeg)
        {
            iron.AddTubePath(pos, rot, armPts, armR, segs: 6, capStart: false, capEnd: true);
            Vector3 tip = armPts[armPts.Length - 1];
            Vector3 panBase = pos + rot * new Vector3(tip.x, tip.y - 0.008f, tip.z);
            float panH = panRadius * 0.72f;
            (float y, float r)[] pan = { (0f, panRadius * 0.30f), (panH * 0.64f, panRadius), (panH, panRadius * 0.84f) };
            iron.AddLathedProfile(panBase, rot, pan, segs: 8, squirclePower: 2f, capBottom: true, capTop: true);
            AddCandleStub(wax, panBase + Vector3.up * (panH * 0.90f), rot, height: stubH, radius: stubR, tiltDeg: tiltDeg);
        }

        static void AddCandleStub(MeshCollector wax, Vector3 basePos, Quaternion rot, float height, float radius, float tiltDeg)
        {
            var stubRot = rot * Quaternion.Euler(tiltDeg, 0f, -tiltDeg * 0.6f);
            (float y, float r)[] profile = { (0f, radius * 1.18f), (height * 0.25f, radius * 1.04f), (height * 0.72f, radius * 0.96f), (height * 0.94f, radius * 0.84f), (height, radius * 0.45f) };
            wax.AddLathedProfile(basePos, stubRot, profile, segs: 7, squirclePower: 2f, capBottom: false, capTop: true);
        }

        static void AddPleatedVelvetDrape(MeshCollector velvet, Vector3 pos, float yawDeg, float width, float height, float tieDir, int seed)
        {
            // Smooth pleated vertical gothic curtain hugging a doorway/archway jamb with cinched waist & ragged tattered hem.
            var rot = Quaternion.Euler(0f, yawDeg, 0f);
            const int rows = 10;
            const int cols = 15;
            var grid = new Vector3[rows, cols];

            for (int r = 0; r < rows; r++)
            {
                float v = r / (float)(rows - 1); // 0 = bottom tattered hem, 1 = top valance rod
                // Waist tieback pull peaking around v = 0.42 (gathers fabric tightly toward the jamb edge `tieDir`).
                float waistPull = Mathf.Exp(-Mathf.Pow((v - 0.42f) / 0.24f, 2f));
                float widthScale = Mathf.Lerp(1.0f, 0.56f, waistPull);
                float shiftX = tieDir * width * 0.5f * (1f - widthScale) * 0.88f;
                float swellZ = 0.035f * Mathf.Sin(v * Mathf.PI) * (1f - waistPull * 0.55f);

                for (int c = 0; c < cols; c++)
                {
                    float u = c / (float)(cols - 1); // 0..1 across curtain width
                    float localX = (u - 0.5f) * width * widthScale + shiftX;

                    // 4.5 deep smooth vertical velvet pleats + subtle billowing drape depth.
                    float pleatPhase = u * Mathf.PI * 9f + seed * 0.73f;
                    float pleatDepth = (0.048f + 0.022f * (1f - v)) * Mathf.Sin(pleatPhase);
                    float localZ = pleatDepth + swellZ + 0.04f;

                    // Ragged asymmetrically tattered bottom hem (strictly at lower edge, relaxing smoothly up the curtain).
                    float tat = Mathf.Pow(1f - v, 2.2f);
                    float raggedLift = (0.09f + 0.14f * (0.5f + 0.5f * Mathf.Sin(u * 19.3f + seed * 2.1f) * Mathf.Cos(u * 11.7f - seed))) * tat;
                    float y = Mathf.Lerp(0.06f, height, v) + raggedLift;

                    grid[r, c] = new Vector3(localX, y, localZ);
                }
            }

            velvet.AddDoubleSidedSmoothGrid(pos, rot, grid, thickness: 0.026f);
        }

        static void AddByobuScreen(MeshCollector wood, MeshCollector screen, Vector3 pos, float yawDeg)
        {
            // 3-panel tall antique folding byōbu screen narrowing sightlines (height 2.08 m, ~2.6 m span).
            var baseRot = Quaternion.Euler(0f, yawDeg, 0f);
            float[] panelYaws = { 24f, -28f, 22f };
            const float panelW = 0.90f;
            const float panelH = 2.06f;
            Vector3 cursor = new Vector3(-1.28f, 0f, 0f);

            for (int p = 0; p < panelYaws.Length; p++)
            {
                var pRot = Quaternion.Euler(0f, panelYaws[p], 0f);
                Vector3 dir = pRot * Vector3.right;
                Vector3 mid = cursor + dir * (panelW * 0.5f);
                var worldRot = baseRot * pRot;
                Vector3 worldMid = pos + baseRot * mid;

                // Inner weathered parchment panel.
                screen.AddBox(worldMid, worldRot, new Vector3(0f, panelH * 0.5f + 0.04f, 0f), new Vector3(panelW - 0.08f, panelH - 0.12f, 0.035f));
                // Dark lacquered perimeter frame + vertical hinge stiles.
                wood.AddBox(worldMid, worldRot, new Vector3(0f, panelH + 0.04f, 0f), new Vector3(panelW, 0.07f, 0.065f));
                wood.AddBox(worldMid, worldRot, new Vector3(0f, 0.055f, 0f), new Vector3(panelW, 0.07f, 0.065f));
                wood.AddBox(worldMid, worldRot, new Vector3(-panelW * 0.5f + 0.03f, panelH * 0.5f + 0.04f, 0f), new Vector3(0.06f, panelH, 0.065f));
                wood.AddBox(worldMid, worldRot, new Vector3( panelW * 0.5f - 0.03f, panelH * 0.5f + 0.04f, 0f), new Vector3(0.06f, panelH, 0.065f));

                cursor += dir * panelW;
            }
        }

        static void AddLibraryClutterStack(MeshCollector wood, MeshCollector parchment, Vector3 pos, float yawDeg)
        {
            var rot = Quaternion.Euler(0f, yawDeg, 0f);
            // Weathered wooden library book-crate base with corner battens & rim ledge.
            wood.AddBox(pos, rot, new Vector3(0f, 0.25f, 0f), new Vector3(0.84f, 0.50f, 0.60f));
            wood.AddBox(pos, rot, new Vector3(0f, 0.485f, 0f), new Vector3(0.89f, 0.05f, 0.65f));
            for (int sx = -1; sx <= 1; sx += 2)
                for (int sz = -1; sz <= 1; sz += 2)
                    wood.AddBox(pos, rot, new Vector3(sx * 0.415f, 0.25f, sz * 0.295f), new Vector3(0.05f, 0.51f, 0.05f));

            // Two precarious organically tilted stacks of antique leather-bound tomes with recessed parchment pages & spine ridges.
            for (int k = 0; k < 6; k++)
            {
                float y = 0.555f + k * 0.106f;
                float twist = (k % 2 == 0 ? 13f : -11f) + k * 3.2f;
                float tiltZ = (k % 2 == 0 ? 2.4f : -2.0f) + k * 0.4f;
                float w = 0.43f - k * 0.022f;
                float d = 0.32f - k * 0.015f;
                AddBoundTome(wood, parchment, pos + rot * new Vector3(-0.18f + k * 0.008f, y, 0.04f), rot * Quaternion.Euler(1.5f * ((k % 3) - 1), twist, tiltZ), w, 0.095f, d);
            }
            for (int k = 0; k < 4; k++)
            {
                float y = 0.555f + k * 0.102f;
                float twist = (k % 2 == 0 ? -18f : 16f) - k * 2.5f;
                float tiltX = (k % 2 == 0 ? -2.2f : 2.6f);
                AddBoundTome(wood, parchment, pos + rot * new Vector3(0.22f - k * 0.006f, y, -0.06f), rot * Quaternion.Euler(tiltX, twist, -1.8f), 0.37f - k * 0.02f, 0.090f, 0.28f - k * 0.012f);
            }

            // Leaning leather folio propped against the crate flank.
            AddBoundTome(wood, parchment, pos + rot * new Vector3(-0.50f, 0.18f, -0.05f), rot * Quaternion.Euler(0f, 8f, -68f), 0.36f, 0.075f, 0.27f);

            // Open splayed double-page antique book resting on the dusty floor beside the crate!
            Vector3 openPos = pos + rot * new Vector3(0.58f, 0.014f, 0.26f);
            var openRot = rot * Quaternion.Euler(0f, 34f, 0f);
            AddOpenSplayedBook(wood, parchment, openPos, openRot);
        }

        static void AddBoundTome(MeshCollector leather, MeshCollector pages, Vector3 center, Quaternion rot, float w, float h, float d)
        {
            // Top & bottom dark leather covers + raised rounded leather spine ridge + recessed pale page block.
            float coverT = 0.016f;
            leather.AddBox(center, rot, new Vector3(0f,  (h - coverT) * 0.5f, 0f), new Vector3(w, coverT, d));
            leather.AddBox(center, rot, new Vector3(0f, -(h - coverT) * 0.5f, 0f), new Vector3(w, coverT, d));
            leather.AddBox(center, rot, new Vector3(-w * 0.5f + 0.016f, 0f, 0f), new Vector3(0.036f, h + 0.006f, d + 0.006f));
            // Decorative raised spine bands (3 subtle ridges along antique binding).
            for (int rb = -1; rb <= 1; rb++)
                leather.AddBox(center, rot, new Vector3(-w * 0.5f - 0.004f, 0f, rb * d * 0.28f), new Vector3(0.016f, h + 0.010f, 0.022f));
            pages.AddBox(center, rot, new Vector3(0.016f, 0f, 0f), new Vector3(w - 0.038f, h - coverT * 1.9f, d - 0.026f));
        }

        static void AddOpenSplayedBook(MeshCollector leather, MeshCollector pages, Vector3 basePos, Quaternion rot)
        {
            // Two flat dark leather covers splayed slightly upward from the central gutter spine (zero floor clipping).
            leather.AddBox(basePos, rot * Quaternion.Euler(0f, 0f, -4f), new Vector3(-0.145f, 0.008f, 0f), new Vector3(0.27f, 0.014f, 0.34f));
            leather.AddBox(basePos, rot * Quaternion.Euler(0f, 0f,  4f), new Vector3( 0.145f, 0.008f, 0f), new Vector3(0.27f, 0.014f, 0.34f));
            leather.AddBox(basePos, rot, new Vector3(0f, 0.006f, 0f), new Vector3(0.045f, 0.016f, 0.345f));

            // Smoothly arched double-page parchment spread fanning gracefully left & right!
            const int rows = 4;
            const int cols = 7;
            for (int side = -1; side <= 1; side += 2)
            {
                var grid = new Vector3[rows, cols];
                for (int r = 0; r < rows; r++)
                {
                    float z = Mathf.Lerp(-0.155f, 0.155f, r / (float)(rows - 1));
                    for (int c = 0; c < cols; c++)
                    {
                        float t = c / (float)(cols - 1);
                        float x = side * Mathf.Lerp(0.012f, 0.255f, t);
                        float arch = Mathf.Sin(t * Mathf.PI) * 0.038f + (1f - t) * 0.010f;
                        grid[r, c] = new Vector3(x, 0.020f + arch, z);
                    }
                }
                pages.AddDoubleSidedSmoothGrid(basePos, rot, grid, thickness: 0.018f);
            }
        }

        static void AddOverturnedChair(MeshCollector wood, Vector3 pos, float yawDeg)
        {
            // Antique dining chair toppled onto its side/front edge (resting cleanly on floor y=0).
            var rot = Quaternion.Euler(0f, yawDeg, 0f) * Quaternion.Euler(76f, 0f, 18f);
            Vector3 pivot = pos + Vector3.up * 0.34f;
            AddChairParts(wood, pivot, rot);
        }

        static void AddChairParts(MeshCollector wood, Vector3 pivot, Quaternion rot)
        {
            // Seat slab
            wood.AddBox(pivot, rot, new Vector3(0f, 0.45f, 0f), new Vector3(0.50f, 0.06f, 0.48f));
            // Four slender tapered legs
            for (int sx = -1; sx <= 1; sx += 2)
                for (int sz = -1; sz <= 1; sz += 2)
                    wood.AddBox(pivot, rot, new Vector3(sx * 0.21f, 0.22f, sz * 0.20f), new Vector3(0.055f, 0.44f, 0.055f));
            // Tall ornate backrest stiles + top rail + 2 vertical slats
            for (int sx = -1; sx <= 1; sx += 2)
                wood.AddBox(pivot, rot, new Vector3(sx * 0.21f, 0.78f, -0.21f), new Vector3(0.055f, 0.66f, 0.055f));
            wood.AddBox(pivot, rot, new Vector3(0f, 1.08f, -0.21f), new Vector3(0.50f, 0.09f, 0.06f));
            wood.AddBox(pivot, rot, new Vector3(-0.08f, 0.76f, -0.21f), new Vector3(0.05f, 0.54f, 0.035f));
            wood.AddBox(pivot, rot, new Vector3( 0.08f, 0.76f, -0.21f), new Vector3(0.05f, 0.54f, 0.035f));
        }

        static void BuildBarricadeMeshes()
        {
            // 1. Planks mesh (unit X span [-0.5..+0.5] scaled cleanly by (doorWidth + 0.45 m) in Step).
            // Mounted on BOTH faces of the doorway jambs (z = ±0.38 m) so whichever wing Shiki approaches from reads unmistakably barricaded.
            var planks = new MeshCollector();
            for (int side = -1; side <= 1; side += 2)
            {
                float z = side * 0.385f;
                // Lower crooked horizontal timber board (y ~ 0.68 m)
                planks.AddSkewedBeamX(new Vector3(-0.50f, 0.62f, z), new Vector3(0.50f, 0.76f, z), height: 0.22f, thicknessZ: 0.065f);
                // Heavy diagonal mid cross-plank (y ~ 1.15..1.72 m)
                planks.AddSkewedBeamX(new Vector3(-0.50f, side > 0 ? 1.18f : 1.66f, z + side * 0.035f), new Vector3(0.50f, side > 0 ? 1.68f : 1.16f, z + side * 0.035f), height: 0.24f, thicknessZ: 0.068f);
                // Upper nailed timber plank (y ~ 2.02..2.28 m)
                planks.AddSkewedBeamX(new Vector3(-0.50f, 2.26f, z), new Vector3(0.50f, 2.00f, z), height: 0.22f, thicknessZ: 0.065f);
            }
            sharedBarricadePlanksMesh = planks.ToMesh("TohnoVoidBarricadePlanks");

            // 2. Un-stretched rusted iron bolt heads (placed at ±0.43 * plankSpan on both sides).
            var bolts = new MeshCollector();
            float[] boltYs = { 0.68f, 1.42f, 2.13f };
            for (int side = -1; side <= 1; side += 2)
            {
                float z = side * 0.435f;
                for (int b = 0; b < boltYs.Length; b++)
                {
                    bolts.AddBox(Vector3.zero, Quaternion.identity, new Vector3(-0.04f, boltYs[b] + 0.03f, z), new Vector3(0.055f, 0.055f, 0.05f));
                    bolts.AddBox(Vector3.zero, Quaternion.identity, new Vector3( 0.04f, boltYs[b] - 0.03f, z), new Vector3(0.055f, 0.055f, 0.05f));
                }
            }
            sharedBarricadeBoltsMesh = bolts.ToMesh("TohnoVoidBarricadeBolts");

            // 3. Wedged overturned antique chair propped angled against the bottom of the doorway.
            var chair = new MeshCollector();
            var wedgeRot = Quaternion.Euler(-48f, 12f, 22f);
            AddChairParts(chair, new Vector3(0f, 0.14f, 0.14f), wedgeRot);
            sharedBarricadeChairMesh = chair.ToMesh("TohnoVoidBarricadeChair");
        }

        static void BuildMirrorMeshes()
        {
            // Local -Z faces outward from the wall into the room (matching LookRotation(-inwardNormal)).
            var frame = new MeshCollector();
            var glass = new MeshCollector();
            float hw = MirrorWidth * 0.5f;
            float hh = MirrorHeight * 0.5f;
            const float rimW = 0.095f;
            const float depth = 0.065f;

            // Left & right antique bronze vertical frame stiles.
            frame.AddBox(Vector3.zero, Quaternion.identity, new Vector3(-hw + rimW * 0.5f, 0f, -depth * 0.5f), new Vector3(rimW, MirrorHeight, depth));
            frame.AddBox(Vector3.zero, Quaternion.identity, new Vector3( hw - rimW * 0.5f, 0f, -depth * 0.5f), new Vector3(rimW, MirrorHeight, depth));
            // Top & bottom ornate bronze rails + stepped crown pediment & bottom sill ledge.
            frame.AddBox(Vector3.zero, Quaternion.identity, new Vector3(0f,  hh - rimW * 0.5f, -depth * 0.5f), new Vector3(MirrorWidth, rimW, depth));
            frame.AddBox(Vector3.zero, Quaternion.identity, new Vector3(0f, -hh + rimW * 0.5f, -depth * 0.5f), new Vector3(MirrorWidth, rimW, depth));
            frame.AddBox(Vector3.zero, Quaternion.identity, new Vector3(0f,  hh + 0.045f, -depth * 0.62f), new Vector3(MirrorWidth + 0.12f, 0.075f, depth + 0.025f));
            frame.AddBox(Vector3.zero, Quaternion.identity, new Vector3(0f,  hh + 0.115f, -depth * 0.55f), new Vector3(MirrorWidth * 0.56f, 0.075f, depth * 0.85f));
            frame.AddBox(Vector3.zero, Quaternion.identity, new Vector3(0f, -hh - 0.035f, -depth * 0.60f), new Vector3(MirrorWidth + 0.08f, 0.055f, depth + 0.02f));
            // Sculpted antique bronze crest finial & 4 corner medallion bosses on the tarnished mirror frame.
            (float y, float r)[] finial = { (0f, 0.055f), (0.04f, 0.030f), (0.085f, 0.046f), (0.135f, 0.016f) };
            frame.AddLathedProfile(new Vector3(0f, hh + 0.15f, -depth * 0.55f), Quaternion.identity, finial, segs: 8, squirclePower: 2f, capBottom: false, capTop: true);
            for (int sx = -1; sx <= 1; sx += 2)
                for (int sy = -1; sy <= 1; sy += 2)
                    frame.AddBox(new Vector3(sx * (hw - rimW * 0.45f), sy * (hh - rimW * 0.45f), -depth - 0.008f), Quaternion.Euler(0f, 0f, 45f), Vector3.zero, new Vector3(0.065f, 0.065f, 0.024f));
            // Backing slab so no wall leaks through.
            frame.AddBox(Vector3.zero, Quaternion.identity, new Vector3(0f, 0f, -0.012f), new Vector3(MirrorWidth - 0.04f, MirrorHeight - 0.04f, 0.024f));

            // Dusty dark-slate mirror glass pane (front face sits at local z = -0.028).
            glass.AddBox(Vector3.zero, Quaternion.identity, new Vector3(0f, 0f, -0.022f), new Vector3(MirrorWidth - rimW * 1.75f, MirrorHeight - rimW * 1.75f, 0.012f));

            sharedMirrorFrameMesh = frame.ToMesh("TohnoVoidMirrorFrameMesh");
            sharedMirrorGlassMesh = glass.ToMesh("TohnoVoidMirrorGlassMesh");
        }

        // =========================================================================
        // PROCEDURAL TEXTURES: WARP CURTAIN, MIRROR NANAYA SILHOUETTE & GLASS CRACKS
        // =========================================================================

        static Texture2D CreateProceduralTex(string name, int w, int h) =>
            new Texture2D(w, h, TextureFormat.RGBA32, mipChain: false)
            {
                name = name, hideFlags = HideFlags.HideAndDontSave, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear,
            };

        static Texture2D BuildWarpCurtainTexture()
        {
            const int w = 64, h = 128;
            var tex = CreateProceduralTex("TohnoVoidWarpCurtainTex", w, h);
            var px = new Color[w * h];
            for (int y = 0; y < h; y++)
            {
                float v = (y + 0.5f) / h;
                float vertFade = SmoothEdge(0.02f, 0.18f, v) * (1f - SmoothEdge(0.78f, 0.99f, v));
                for (int x = 0; x < w; x++)
                {
                    float u = (x + 0.5f) / w;
                    float edge = SmoothEdge(0.02f, 0.20f, u) * (1f - SmoothEdge(0.80f, 0.98f, u));
                    // Soft vertical whispering mist tendrils + subtle non-Euclidean wave ripple.
                    float rib1 = 0.5f + 0.5f * Mathf.Sin(u * Mathf.PI * 7.0f + Mathf.Sin(v * Mathf.PI * 3.0f) * 0.9f);
                    float rib2 = 0.5f + 0.5f * Mathf.Cos(u * Mathf.PI * 13.0f - v * Mathf.PI * 4.0f);
                    float veil = 0.42f + 0.38f * Mathf.Pow(rib1, 1.5f) + 0.20f * rib2;
                    float centerSoft = 1f - 0.25f * Mathf.Abs(u * 2f - 1f);
                    float a = Mathf.Clamp01(veil * vertFade * edge * centerSoft);
                    px[y * w + x] = new Color(1f, 1f, 1f, a);
                }
            }
            tex.SetPixels(px);
            tex.Apply(false, true);
            return tex;
        }

        static Texture2D BuildMirrorCrackTexture()
        {
            const int w = 256, h = 512;
            var tex = CreateProceduralTex("TohnoVoidMirrorCrackTex", w, h);
            var px = new Color[w * h];
            const float cx = 0.58f, cy = 0.62f;
            float[] rayAngles = { 0.12f, 0.64f, 1.18f, 1.76f, 2.34f, 2.86f, 3.42f, 4.04f, 4.62f, 5.20f, 5.76f };
            float[] rayLens =   { 0.52f, 0.66f, 0.58f, 0.72f, 0.64f, 0.54f, 0.76f, 0.88f, 0.74f, 0.62f, 0.48f };

            for (int y = 0; y < h; y++)
            {
                float v = (y + 0.5f) / h;
                for (int x = 0; x < w; x++)
                {
                    float u = (x + 0.5f) / w;
                    // Aspect-corrected distance (mirror is ~1:2 tall).
                    float dx = (u - cx) * 0.54f;
                    float dy = v - cy;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float edge = SmoothEdge(0.015f, 0.055f, Mathf.Min(Mathf.Min(u, 1f - u), Mathf.Min(v, 1f - v)));
                    if (edge <= 0.002f)
                    {
                        px[y * w + x] = Color.clear;
                        continue;
                    }

                    // Primary jagged spiderweb fracture rays bursting from the impact center.
                    float crack = 0f;
                    float core = 0f;
                    for (int i = 0; i < rayAngles.Length; i++)
                    {
                        float a = rayAngles[i];
                        float ca = Mathf.Cos(a), sa = Mathf.Sin(a);
                        float along = dx * ca + dy * sa;
                        if (along < -0.005f || along > rayLens[i]) continue;
                        float perp = -dx * sa + dy * ca;
                        float kink = 0.011f * Mathf.Sin(along * 26f + i * 1.9f) + 0.005f * Mathf.Cos(along * 61f + i * 3.1f);
                        float d = Mathf.Abs(perp + kink);
                        float taper = 1f - SmoothEdge(rayLens[i] * 0.58f, rayLens[i], along);
                        float lw = Mathf.Lerp(0.0068f, 0.0022f, along / rayLens[i]);
                        crack = Mathf.Max(crack, (1f - SmoothEdge(lw * 0.25f, lw, d)) * taper);
                        core = Mathf.Max(core, (1f - SmoothEdge(0f, lw * 0.42f, d)) * taper);
                    }

                    // 3 concentric irregular web-ring fractures around the shatter point.
                    float ang = Mathf.Atan2(dy, dx);
                    float ringWarp = 0.012f * Mathf.Sin(ang * 7f + 0.6f) + 0.006f * Mathf.Cos(ang * 11f);
                    float ring1 = 1f - SmoothEdge(0.0018f, 0.0052f, Mathf.Abs((r + ringWarp) - 0.085f));
                    float ring2 = (1f - SmoothEdge(0.0015f, 0.0046f, Mathf.Abs((r + ringWarp * 1.3f) - 0.195f))) * 0.85f;
                    float ring3 = (1f - SmoothEdge(0.0012f, 0.0040f, Mathf.Abs((r - ringWarp) - 0.330f))) * 0.65f;
                    float impactCore = (1f - SmoothEdge(0.006f, 0.032f, r)) * 0.92f;

                    float alpha = Mathf.Clamp01((Mathf.Max(crack, Mathf.Max(ring1, Mathf.Max(ring2, ring3))) + impactCore) * edge);
                    float bright = Mathf.Clamp01(core + impactCore * 0.8f);
                    px[y * w + x] = new Color(1f, Mathf.Lerp(0.68f, 1f, bright), Mathf.Lerp(0.72f, 1f, bright), alpha);
                }
            }
            tex.SetPixels(px);
            tex.Apply(false, true);
            return tex;
        }

        static Texture2D BuildMirrorNanayaTexture()
        {
            const int w = 256, h = 512;
            var tex = CreateProceduralTex("TohnoVoidMirrorNanayaTex", w, h);
            var px = new Color[w * h];

            // Diagonal Nanaya knife segment from lower-right hilt to upper-left blade tip.
            Vector2 bladeStart = new Vector2(0.72f, 0.34f);
            Vector2 bladeEnd   = new Vector2(0.24f, 0.62f);
            Vector2 bladeVec = bladeEnd - bladeStart;
            float bladeLenSq = bladeVec.sqrMagnitude;
            Vector2 bladeDir = bladeVec.normalized;
            Vector2 bladePerp = new Vector2(-bladeDir.y, bladeDir.x);

            for (int y = 0; y < h; y++)
            {
                float v = (y + 0.5f) / h;
                for (int x = 0; x < w; x++)
                {
                    float u = (x + 0.5f) / w;
                    float edge = SmoothEdge(0.02f, 0.08f, Mathf.Min(Mathf.Min(u, 1f - u), Mathf.Min(v, 1f - v)));
                    if (edge <= 0.002f)
                    {
                        px[y * w + x] = Color.clear;
                        continue;
                    }

                    // 1. Looming shadowy Nanaya head + windswept hair + hunched shoulders silhouette.
                    float hx = (u - 0.50f) / 0.145f;
                    float hy = (v - 0.72f) / 0.105f;
                    float headDist = Mathf.Sqrt(hx * hx + hy * hy);
                    float hairSpikes = 0.09f * Mathf.Sin(Mathf.Atan2(hy, hx) * 9f + 0.4f);
                    float headMask = 1f - SmoothEdge(0.92f + hairSpikes, 1.08f + hairSpikes, headDist);

                    float nx = (u - 0.50f) / 0.068f;
                    float ny = (v - 0.59f) / 0.070f;
                    float neckMask = 1f - SmoothEdge(0.85f, 1.08f, Mathf.Sqrt(nx * nx + ny * ny));

                    float sx = (u - 0.50f) / 0.42f;
                    float sy = (v - 0.28f) / 0.32f;
                    float shoulderCurve = Mathf.Sqrt(sx * sx + Mathf.Max(0f, sy) * Mathf.Max(0f, sy) * 1.45f);
                    float bodyMask = (1f - SmoothEdge(0.86f, 1.06f, shoulderCurve)) * SmoothEdge(0.04f, 0.16f, v);

                    float silhouette = Mathf.Clamp01(Mathf.Max(headMask, Mathf.Max(neckMask, bodyMask)));

                    // 2. Piercing slanted Nanaya eyes gleaming inside the dark face.
                    float eyeL = 1f - SmoothEdge(0.008f, 0.024f, Vector2.Distance(new Vector2((u - 0.445f) * 0.75f, (v - 0.725f) * 2.1f), Vector2.zero));
                    float eyeR = 1f - SmoothEdge(0.008f, 0.024f, Vector2.Distance(new Vector2((u - 0.555f) * 0.75f, (v - 0.725f) * 2.1f), Vector2.zero));
                    float eyesGlow = Mathf.Clamp01(eyeL + eyeR);

                    // 3. Razor-sharp gleaming Nanaya combat knife slashing diagonally across the chest!
                    Vector2 p = new Vector2(u, v) - bladeStart;
                    float t = Mathf.Clamp01(Vector2.Dot(p, bladeVec) / bladeLenSq);
                    float perp = Vector2.Dot(p, bladePerp);
                    float bladeWidth = Mathf.Lerp(0.026f, 0.003f, Mathf.Pow(t, 0.75f));
                    float inBlade = SmoothEdge(-0.01f, 0.02f, t) * (1f - SmoothEdge(0.96f, 1.01f, t));
                    float bladeBody = (1f - SmoothEdge(bladeWidth * 0.45f, bladeWidth, Mathf.Abs(perp))) * inBlade;
                    float bladeEdge = (1f - SmoothEdge(0.001f, 0.006f, Mathf.Abs(perp - bladeWidth * 0.35f))) * inBlade;

                    // Subtle crimson horror vignette fog around silhouette perimeter.
                    float aura = (1f - SmoothEdge(0.15f, 0.52f, Vector2.Distance(new Vector2(u, v * 0.85f), new Vector2(0.50f, 0.48f)))) * 0.28f;

                    float alpha = Mathf.Clamp01((silhouette * 0.88f + bladeBody * 0.96f + eyesGlow + aura) * edge);
                    if (alpha <= 0.004f)
                    {
                        px[y * w + x] = Color.clear;
                        continue;
                    }

                    // Dark blood-crimson shadow silhouette vs white-hot gleaming knife edge & piercing eyes.
                    float hot = Mathf.Clamp01(eyesGlow * 1.15f + bladeEdge * 1.05f + bladeBody * 0.48f);
                    Color baseShadow = new Color(0.36f, 0.05f, 0.07f, alpha);
                    Color glintCol = new Color(1.00f, 0.92f, 0.94f, alpha);
                    px[y * w + x] = Color.Lerp(baseShadow, glintCol, hot);
                }
            }
            tex.SetPixels(px);
            tex.Apply(false, true);
            return tex;
        }

        static Texture2D BuildBloodMarkTexture()
        {
            // Subtle eerie dried-oxblood smeared handprint & 5 downward clawed drag streaks (never bright neon red).
            const int w = 128, h = 128;
            var tex = CreateProceduralTex("TohnoVoidBloodMarkTex", w, h);
            var px = new Color[w * h];
            (float u, float v0, float v1, float rw, float du)[] fingers =
            {
                (0.28f, 0.62f, 0.34f, 0.040f,  0.03f), (0.39f, 0.84f, 0.21f, 0.036f, -0.01f),
                (0.50f, 0.89f, 0.13f, 0.038f,  0.00f), (0.60f, 0.85f, 0.19f, 0.035f,  0.01f),
                (0.70f, 0.77f, 0.29f, 0.031f,  0.02f),
            };
            var colDeep = new Color(0.16f, 0.012f, 0.022f, 1f);
            var colBase = new Color(0.353f, 0.024f, 0.055f, 1f); // #5A060E dried oxblood
            var colSheen = new Color(0.52f, 0.068f, 0.095f, 1f);

            for (int y = 0; y < h; y++)
            {
                float v = (y + 0.5f) / h;
                for (int x = 0; x < w; x++)
                {
                    float u = (x + 0.5f) / w;
                    float edge = SmoothEdge(0.03f, 0.11f, Mathf.Min(Mathf.Min(u, 1f - u), Mathf.Min(v, 1f - v)));
                    if (edge <= 0.002f)
                    {
                        px[y * w + x] = Color.clear;
                        continue;
                    }

                    float grain = 0.5f + 0.28f * Mathf.Sin(u * 47f + Mathf.Cos(v * 31f) * 1.6f) + 0.22f * Mathf.Cos(v * 63f - u * 29f);
                    float bristle = 0.58f + 0.42f * Mathf.Sin(u * 112f + Mathf.Sin(v * 18f) * 1.8f);

                    float px0 = (u - 0.50f) / 0.185f, py0 = (v - 0.58f) / 0.145f;
                    float palmR = Mathf.Sqrt(px0 * px0 + py0 * py0);
                    float palm = (1f - SmoothEdge(0.74f + grain * 0.14f, 1.08f, palmR))
                        * (0.72f + 0.28f * SmoothEdge(0.18f, 0.62f, palmR)) * (0.72f + 0.28f * grain);

                    float claw = 0f, ridge = 0f;
                    for (int f = 0; f < fingers.Length; f++)
                    {
                        var fg = fingers[f];
                        if (v > fg.v0 + 0.05f || v < fg.v1 - 0.04f) continue;
                        float t = Mathf.Clamp01((fg.v0 - v) / Mathf.Max(0.01f, fg.v0 - fg.v1));
                        float uc = fg.u + fg.du * t + 0.008f * Mathf.Sin(v * 34f + f * 2.1f);
                        float halfW = fg.rw * Mathf.Lerp(1.05f, 0.34f, Mathf.Pow(t, 0.75f));
                        float du = Mathf.Abs(u - uc);
                        float span = SmoothEdge(fg.v0 + 0.035f, fg.v0 - 0.01f, v) * SmoothEdge(fg.v1 - 0.02f, fg.v1 + 0.14f, v);
                        float dryBreak = Mathf.Lerp(1.0f, bristle * (0.45f + 0.55f * grain), Mathf.Pow(t, 0.85f));
                        claw = Mathf.Max(claw, (1f - SmoothEdge(halfW * 0.28f, halfW, du)) * span * dryBreak);
                        ridge = Mathf.Max(ridge, (1f - SmoothEdge(0f, halfW * 0.36f, Mathf.Abs(du - halfW * 0.45f))) * span * (1f - t * 0.6f));
                    }

                    float drips = (1f - SmoothEdge(0.010f, 0.022f, Vector2.Distance(new Vector2(u, v), new Vector2(0.49f, 0.09f))))
                        + (1f - SmoothEdge(0.007f, 0.016f, Vector2.Distance(new Vector2(u, v), new Vector2(0.61f, 0.13f))));
                    float density = Mathf.Clamp01((Mathf.Max(palm * 0.88f, claw) + drips * 0.72f) * edge);
                    if (density <= 0.015f)
                    {
                        px[y * w + x] = Color.clear;
                        continue;
                    }

                    Color c = Color.Lerp(colBase, colDeep, SmoothEdge(0.35f, 0.88f, density * (0.65f + 0.35f * grain)));
                    c = Color.Lerp(c, colSheen, Mathf.Clamp01(ridge * 0.42f * grain));
                    c.a = Mathf.Clamp01(density * 0.94f);
                    px[y * w + x] = c;
                }
            }
            tex.SetPixels(px);
            tex.Apply(false, true);
            return tex;
        }

        static float SmoothEdge(float edge0, float edge1, float x)
        {
            float t = Mathf.Clamp01((x - edge0) / Mathf.Max(1e-5f, edge1 - edge0));
            return t * t * (3f - 2f * t);
        }

        sealed class MeshCollector
        {
            readonly List<Vector3> verts = new List<Vector3>(256);
            readonly List<Vector3> norms = new List<Vector3>(256);
            readonly List<int> tris = new List<int>(384);

            static readonly Vector3[] FaceNormals = { Vector3.forward, Vector3.back, Vector3.right, Vector3.left, Vector3.up, Vector3.down };
            static readonly Vector3[,] FaceCorners =
            {
                { new Vector3(-0.5f,-0.5f, 0.5f), new Vector3( 0.5f,-0.5f, 0.5f), new Vector3( 0.5f, 0.5f, 0.5f), new Vector3(-0.5f, 0.5f, 0.5f) },
                { new Vector3( 0.5f,-0.5f,-0.5f), new Vector3(-0.5f,-0.5f,-0.5f), new Vector3(-0.5f, 0.5f,-0.5f), new Vector3( 0.5f, 0.5f,-0.5f) },
                { new Vector3( 0.5f,-0.5f, 0.5f), new Vector3( 0.5f,-0.5f,-0.5f), new Vector3( 0.5f, 0.5f,-0.5f), new Vector3( 0.5f, 0.5f, 0.5f) },
                { new Vector3(-0.5f,-0.5f,-0.5f), new Vector3(-0.5f,-0.5f, 0.5f), new Vector3(-0.5f, 0.5f, 0.5f), new Vector3(-0.5f, 0.5f,-0.5f) },
                { new Vector3(-0.5f, 0.5f, 0.5f), new Vector3( 0.5f, 0.5f, 0.5f), new Vector3( 0.5f, 0.5f,-0.5f), new Vector3(-0.5f, 0.5f,-0.5f) },
                { new Vector3(-0.5f,-0.5f,-0.5f), new Vector3( 0.5f,-0.5f,-0.5f), new Vector3( 0.5f,-0.5f, 0.5f), new Vector3(-0.5f,-0.5f, 0.5f) },
            };

            public void AddBox(Vector3 origin, Quaternion rot, Vector3 localCenter, Vector3 size)
            {
                for (int f = 0; f < 6; f++)
                {
                    int b = verts.Count;
                    Vector3 n = rot * FaceNormals[f];
                    for (int c = 0; c < 4; c++)
                    {
                        var k = FaceCorners[f, c];
                        verts.Add(origin + rot * (localCenter + new Vector3(k.x * size.x, k.y * size.y, k.z * size.z)));
                        norms.Add(n);
                    }
                    tris.Add(b); tris.Add(b + 1); tris.Add(b + 2);
                    tris.Add(b); tris.Add(b + 2); tris.Add(b + 3);
                }
            }

            // Smooth-shaded closed-ring parametric loft with seamless wrap-around area-weighted vertex normals.
            public void AddSmoothLoft(Vector3 origin, Quaternion rot, Vector3[,] rings, bool capBottom, Vector3 bottomCenter, bool capTop, Vector3 topCenter)
            {
                int ringCount = rings.GetLength(0);
                int segs = rings.GetLength(1);
                if (ringCount < 2 || segs < 3) return;

                int baseIdx = verts.Count;
                int ringVerts = ringCount * segs;
                int botIdx = capBottom ? baseIdx + ringVerts : -1;
                int topIdx = capTop ? baseIdx + ringVerts + (capBottom ? 1 : 0) : -1;
                int localCount = ringVerts + (capBottom ? 1 : 0) + (capTop ? 1 : 0);

                for (int r = 0; r < ringCount; r++)
                    for (int s = 0; s < segs; s++)
                    {
                        verts.Add(origin + rot * rings[r, s]);
                        norms.Add(Vector3.zero);
                    }
                if (capBottom)
                {
                    verts.Add(origin + rot * bottomCenter);
                    norms.Add(Vector3.zero);
                }
                if (capTop)
                {
                    verts.Add(origin + rot * topCenter);
                    norms.Add(Vector3.zero);
                }

                void EmitTri(int ia, int ib, int ic)
                {
                    tris.Add(ia);
                    tris.Add(ib);
                    tris.Add(ic);
                    Vector3 fn = Vector3.Cross(verts[ib] - verts[ia], verts[ic] - verts[ia]);
                    norms[ia] += fn;
                    norms[ib] += fn;
                    norms[ic] += fn;
                }

                for (int r = 0; r < ringCount - 1; r++)
                {
                    int row0 = baseIdx + r * segs;
                    int row1 = row0 + segs;
                    for (int s = 0; s < segs; s++)
                    {
                        int sn = (s + 1) % segs;
                        EmitTri(row0 + s, row1 + s, row1 + sn);
                        EmitTri(row0 + s, row1 + sn, row0 + sn);
                    }
                }
                if (capBottom)
                    for (int s = 0; s < segs; s++) EmitTri(baseIdx + s, baseIdx + ((s + 1) % segs), botIdx);
                if (capTop)
                {
                    int rowTop = baseIdx + (ringCount - 1) * segs;
                    for (int s = 0; s < segs; s++) EmitTri(rowTop + s, topIdx, rowTop + ((s + 1) % segs));
                }

                for (int k = baseIdx; k < baseIdx + localCount; k++)
                    norms[k] = norms[k].sqrMagnitude > 1e-10f ? norms[k].normalized : Vector3.up;
            }

            public void AddLathedProfile(Vector3 origin, Quaternion rot, (float y, float r)[] profile, int segs, float squirclePower, bool capBottom, bool capTop)
            {
                int n = profile.Length;
                if (n < 2 || segs < 3) return;
                var rings = new Vector3[n, segs];
                for (int r = 0; r < n; r++)
                    for (int s = 0; s < segs; s++)
                    {
                        float a = s * Mathf.PI * 2f / segs;
                        float ca = Mathf.Cos(a), sa = Mathf.Sin(a);
                        float rad = profile[r].r * SuperNorm(ca, sa, squirclePower);
                        rings[r, s] = new Vector3(ca * rad, profile[r].y, sa * rad);
                    }
                AddSmoothLoft(origin, rot, rings, capBottom, new Vector3(0f, profile[0].y, 0f), capTop, new Vector3(0f, profile[n - 1].y, 0f));
            }

            public void AddTubePath(Vector3 origin, Quaternion rot, Vector3[] pts, float[] radii, int segs, bool capStart, bool capEnd)
            {
                int n = pts.Length;
                if (n < 2 || segs < 3) return;
                var rings = new Vector3[n, segs];
                Vector3 prevT = (pts[1] - pts[0]).normalized;
                Vector3 uAxis = Vector3.Cross(Mathf.Abs(prevT.y) < 0.92f ? Vector3.up : Vector3.right, prevT).normalized;

                for (int i = 0; i < n; i++)
                {
                    Vector3 t = i == 0 ? (pts[1] - pts[0]).normalized : (i == n - 1 ? (pts[n - 1] - pts[n - 2]).normalized : (pts[i + 1] - pts[i - 1]).normalized);
                    if (t.sqrMagnitude < 1e-6f) t = prevT;
                    uAxis -= t * Vector3.Dot(uAxis, t);
                    uAxis = uAxis.sqrMagnitude > 1e-6f ? uAxis.normalized : Vector3.Cross(Mathf.Abs(t.y) < 0.92f ? Vector3.up : Vector3.right, t).normalized;
                    Vector3 vAxis = Vector3.Cross(uAxis, t).normalized;
                    prevT = t;
                    for (int s = 0; s < segs; s++)
                    {
                        float a = s * Mathf.PI * 2f / segs;
                        rings[i, s] = pts[i] + (uAxis * Mathf.Cos(a) + vAxis * Mathf.Sin(a)) * radii[i];
                    }
                }
                AddSmoothLoft(origin, rot, rings, capStart, pts[0], capEnd, pts[n - 1]);
            }

            public void AddDoubleSidedSmoothGrid(Vector3 origin, Quaternion rot, Vector3[,] grid, float thickness)
            {
                int rows = grid.GetLength(0), cols = grid.GetLength(1);
                if (rows < 2 || cols < 2) return;

                var worldPts = new Vector3[rows, cols];
                var smoothN = new Vector3[rows, cols];
                for (int r = 0; r < rows; r++)
                    for (int c = 0; c < cols; c++)
                        worldPts[r, c] = origin + rot * grid[r, c];

                for (int r = 0; r < rows - 1; r++)
                    for (int c = 0; c < cols - 1; c++)
                    {
                        Vector3 fn = Vector3.Cross(worldPts[r + 1, c] - worldPts[r, c], worldPts[r, c + 1] - worldPts[r, c]);
                        smoothN[r, c] += fn; smoothN[r + 1, c] += fn; smoothN[r, c + 1] += fn; smoothN[r + 1, c + 1] += fn;
                    }

                float halfT = thickness * 0.5f;
                int frontBase = verts.Count;
                for (int side = 1; side >= -1; side -= 2)
                {
                    for (int r = 0; r < rows; r++)
                        for (int c = 0; c < cols; c++)
                        {
                            Vector3 n = smoothN[r, c].sqrMagnitude > 1e-10f ? smoothN[r, c].normalized : Vector3.forward;
                            verts.Add(worldPts[r, c] + n * (halfT * side));
                            norms.Add(n * side);
                        }
                }
                int backBase = frontBase + rows * cols;
                for (int r = 0; r < rows - 1; r++)
                    for (int c = 0; c < cols - 1; c++)
                    {
                        int f00 = frontBase + r * cols + c, b00 = backBase + r * cols + c;
                        tris.Add(f00); tris.Add(f00 + cols); tris.Add(f00 + cols + 1);
                        tris.Add(f00); tris.Add(f00 + cols + 1); tris.Add(f00 + 1);
                        tris.Add(b00); tris.Add(b00 + cols + 1); tris.Add(b00 + cols);
                        tris.Add(b00); tris.Add(b00 + 1); tris.Add(b00 + cols + 1);
                    }
            }

            // Adds a timber plank spanning from leftEnd to rightEnd while keeping X endpoints exact (safe under non-uniform X scaling!).
            public void AddSkewedBeamX(Vector3 leftEnd, Vector3 rightEnd, float height, float thicknessZ)
            {
                float hy = height * 0.5f, hz = thicknessZ * 0.5f;
                Vector3 l0 = leftEnd + new Vector3(0f, -hy, -hz), l1 = leftEnd + new Vector3(0f, -hy, hz);
                Vector3 l2 = leftEnd + new Vector3(0f,  hy,  hz), l3 = leftEnd + new Vector3(0f,  hy, -hz);
                Vector3 r0 = rightEnd + new Vector3(0f, -hy, -hz), r1 = rightEnd + new Vector3(0f, -hy, hz);
                Vector3 r2 = rightEnd + new Vector3(0f,  hy,  hz), r3 = rightEnd + new Vector3(0f,  hy, -hz);

                void AddQuad(Vector3 a, Vector3 b, Vector3 c, Vector3 d)
                {
                    int v = verts.Count;
                    Vector3 n = Vector3.Cross(b - a, c - a).normalized;
                    verts.Add(a); verts.Add(b); verts.Add(c); verts.Add(d);
                    norms.Add(n); norms.Add(n); norms.Add(n); norms.Add(n);
                    tris.Add(v); tris.Add(v + 1); tris.Add(v + 2);
                    tris.Add(v); tris.Add(v + 2); tris.Add(v + 3);
                }

                AddQuad(l1, r1, r2, l2); AddQuad(r0, l0, l3, r3); AddQuad(l2, r2, r3, l3);
                AddQuad(l0, r0, r1, l1); AddQuad(l0, l1, l2, l3); AddQuad(r1, r0, r3, r2);
            }

            public Mesh ToMesh(string name)
            {
                var m = new Mesh { name = name, hideFlags = HideFlags.HideAndDontSave };
                if (verts.Count > 65000) m.indexFormat = IndexFormat.UInt32;
                m.SetVertices(verts);
                m.SetNormals(norms);
                m.SetTriangles(tris, 0);
                m.RecalculateBounds();
                return m;
            }
        }

        public static void DisposeSharedAssets()
        {
            ViewRuntimeUtils.DestroySafe(ref sharedQuadMesh);
            if (sharedInscriptionCellMeshes != null)
            {
                for (int i = 0; i < sharedInscriptionCellMeshes.Length; i++)
                    ViewRuntimeUtils.DestroySafe(ref sharedInscriptionCellMeshes[i]);
                sharedInscriptionCellMeshes = null;
            }
            ViewRuntimeUtils.DestroySafe(ref sharedClutterWoodMesh);
            ViewRuntimeUtils.DestroySafe(ref sharedClutterLinenMesh);
            ViewRuntimeUtils.DestroySafe(ref sharedClutterScreenMesh);
            ViewRuntimeUtils.DestroySafe(ref sharedClutterIronMesh);
            ViewRuntimeUtils.DestroySafe(ref sharedClutterVelvetMesh);
            ViewRuntimeUtils.DestroySafe(ref sharedBarricadePlanksMesh);
            ViewRuntimeUtils.DestroySafe(ref sharedBarricadeBoltsMesh);
            ViewRuntimeUtils.DestroySafe(ref sharedBarricadeChairMesh);
            ViewRuntimeUtils.DestroySafe(ref sharedMirrorFrameMesh);
            ViewRuntimeUtils.DestroySafe(ref sharedMirrorGlassMesh);

            ViewRuntimeUtils.DestroySafe(ref sharedClutterWoodMat);
            ViewRuntimeUtils.DestroySafe(ref sharedClutterLinenMat);
            ViewRuntimeUtils.DestroySafe(ref sharedClutterScreenMat);
            ViewRuntimeUtils.DestroySafe(ref sharedClutterIronMat);
            ViewRuntimeUtils.DestroySafe(ref sharedClutterVelvetMat);
            ViewRuntimeUtils.DestroySafe(ref sharedBarricadeWoodMat);
            ViewRuntimeUtils.DestroySafe(ref sharedBarricadeIronMat);
            ViewRuntimeUtils.DestroySafe(ref sharedWarpCurtainMat);
            ViewRuntimeUtils.DestroySafe(ref sharedInscriptionsMat);
            ViewRuntimeUtils.DestroySafe(ref sharedBloodMarkMat);
            ViewRuntimeUtils.DestroySafe(ref sharedMirrorFrameMat);
            ViewRuntimeUtils.DestroySafe(ref sharedMirrorGlassMat);
            ViewRuntimeUtils.DestroySafe(ref sharedMirrorNanayaMat);
            ViewRuntimeUtils.DestroySafe(ref sharedMirrorCrackMat);

            ViewRuntimeUtils.DestroySafe(ref sharedWarpCurtainTex);
            ViewRuntimeUtils.DestroySafe(ref sharedBloodMarkTex);
            ViewRuntimeUtils.DestroySafe(ref sharedMirrorNanayaTex);
            ViewRuntimeUtils.DestroySafe(ref sharedMirrorCrackTex);
            // Loaded asset reference (owned by Resources/HudAssets): clear reference without destroying asset.
            sharedInscriptionsTex = null;
        }
    }
}
