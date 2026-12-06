using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Fbt.View
{
    /// <summary>
    /// Renders the 3D end-of-match Olympic/Fate championship podium ceremony on the iconic Fuyuki Great Bridge
    /// (with flat fallback when <see cref="MapWorld.Current"/> is absent): spawns 3 tiered pedestals
    /// (Center: Cock diff / Best KDA, Left: Hands diff / Highest Damage, Right: aura diff / Zone Contest),
    /// places the 3 winning hero models with proper <see cref="Bodygroups"/> &amp; looping animations,
    /// drives hydraulic rise-in + cinematic camera dolly + LMB orbit, 3-point hero spotlights,
    /// volumetric shafts, and rising golden celebration embers.
    /// </summary>
    internal sealed class MatchPodiumStage
    {
        public const int SlotCenterCock = 0;
        public const int SlotLeftHands = 1;
        public const int SlotRightAura = 2;
        const int SlotCount = 3;
        const int EmberCount = 72;

        // Fuyuki Great Bridge center roadway (centered dead-on the double centerline facing West toward Einzbern Castle)
        static readonly Vector3 FuyukiBridgeOrigin = new Vector3(9.4f, 0f, 21.12f);
        const float FuyukiStageYaw = -90f; // local +Z = West (-X), local -Z = East (+X, camera), local -X = Left, +X = Right

        const float DaisTopY = 0.22f;
        const float EntranceCameraDuration = 1.15f;
        const float PedestalRiseDuration = 0.78f;

        static readonly Vector3[] SlotLocalPos =
        {
            new Vector3( 0.00f, DaisTopY,  0.22f), // 0: Center (Cock diff - Gold)
            new Vector3(-2.06f, DaisTopY, -0.14f), // 1: Left   (Hands diff - Crimson)
            new Vector3( 2.06f, DaisTopY, -0.14f), // 2: Right  (aura diff - Cyan)
        };

        static readonly float[] SlotPedestalHeight = { 1.16f, 0.80f, 0.64f };
        static readonly float[] SlotPedestalWidth = { 1.84f, 1.62f, 1.62f };
        static readonly float[] SlotPedestalDepth = { 1.50f, 1.38f, 1.38f };
        static readonly float[] SlotHeroYaw = { 180f, 166f, 194f }; // Facing camera (-Z), side heroes angled subtly inward
        static readonly float[] SlotRiseDelay = { 0.24f, 0.12f, 0.04f };
        static readonly float[] SlotRingSpeed = { 16f, -20f, 22f };

        static readonly Color GoldTrim = new Color(0.96f, 0.78f, 0.30f);
        static readonly Color GoldGlow = new Color(1.65f, 1.24f, 0.36f);
        static readonly Color CrimsonTrim = new Color(0.94f, 0.32f, 0.36f);
        static readonly Color CrimsonGlow = new Color(1.65f, 0.28f, 0.36f);
        static readonly Color CyanTrim = new Color(0.32f, 0.84f, 1.00f);
        static readonly Color CyanGlow = new Color(0.32f, 1.38f, 1.80f);

        sealed class PedestalSlot
        {
            public Transform Mover;
            public Transform TopRing;
            public Transform HeroAnchor;
            public GameObject HeroInstance;
            public Bodygroups HeroBodygroups;
            public Animation HeroAnim;
            public AnimationClip HeroClip;
            public string ShownLoadout;
            public float BaseHeight;
        }

        GameObject stageRoot;
        readonly PedestalSlot[] slots = new PedestalSlot[SlotCount];
        readonly Transform[] beaconCrystals = new Transform[2];
        readonly List<Mesh> ownedMeshes = new List<Mesh>(32);
        readonly List<Material> ownedMaterials = new List<Material>(16);
        Texture2D emberTex;

        Mesh emberMesh;
        MatchPodiumMeshes.EmberSpec[] emberSpecs;
        Vector3[] emberVerts;
        Vector2[] emberUvs;
        Color[] emberColors;
        int[] emberTris;

        bool cameraOverridden;
        float savedCamFov = 60f;
        Vector3 savedCamPos;
        Quaternion savedCamRot = Quaternion.identity;

        float activeElapsed;
        float orbitYaw;
        float orbitPitch;

        public bool IsActive => stageRoot != null && stageRoot.activeSelf;

        public void AddOrbit(float deltaYaw, float deltaPitch)
        {
            orbitYaw = Mathf.Clamp(orbitYaw + deltaYaw, -30f, 30f);
            orbitPitch = Mathf.Clamp(orbitPitch + deltaPitch, -6f, 12f);
        }

        public void ResetOrbit()
        {
            orbitYaw = 0f;
            orbitPitch = 0f;
        }

        /// <summary>World-space anchor on the lower-front face of a pedestal for locking UI nomination plaques.</summary>
        public Vector3 GetPlaqueWorldAnchor(int slotIndex)
        {
            if (stageRoot == null || slotIndex < 0 || slotIndex >= SlotCount) return Vector3.zero;
            var p = SlotLocalPos[slotIndex];
            float h = SlotPedestalHeight[slotIndex];
            float d = SlotPedestalDepth[slotIndex];
            float localY = DaisTopY + h * 0.44f;
            var localAnchor = new Vector3(p.x, localY, p.z - d * 0.56f);
            return stageRoot.transform.TransformPoint(localAnchor);
        }

        public void UpdateStage(
            Camera cam,
            UnitViews views,
            bool active,
            string centerHeroLoadout,
            string leftHeroLoadout,
            string rightHeroLoadout,
            HudVisualStyle style,
            float dtOverride = -1f)
        {
            if (cam == null || views == null || !active)
            {
                SetVisible(false, cam);
                return;
            }

            float dt = dtOverride >= 0f ? dtOverride : Mathf.Clamp(Time.unscaledDeltaTime, 0f, 0.1f);
            EnsureStageBuilt();
            bool justActivated = !stageRoot.activeSelf;
            if (justActivated)
            {
                stageRoot.SetActive(true);
                activeElapsed = 0f;
                ResetOrbit();
            }

            if (!cameraOverridden)
            {
                savedCamFov = cam.TryGetComponent<FollowCamera>(out var fc) ? fc.NormalFov : cam.fieldOfView;
                savedCamPos = cam.transform.position;
                savedCamRot = cam.transform.rotation;
                cameraOverridden = true;
                justActivated = true;
            }

            activeElapsed += dt;
            PositionStageInWorld();

            // Sync 3 hero models on their pedestals
            SyncSlotActor(SlotCenterCock, centerHeroLoadout, views);
            SyncSlotActor(SlotLeftHands, leftHeroLoadout, views);
            SyncSlotActor(SlotRightAura, rightHeroLoadout, views);

            // Hydraulic rise-in animation + rotating top seals + hero animations
            for (int i = 0; i < SlotCount; i++)
            {
                var s = slots[i];
                float riseT = Mathf.Clamp01((activeElapsed - SlotRiseDelay[i]) / PedestalRiseDuration);
                float eased = 1f - Mathf.Pow(1f - riseT, 3f);
                float dropY = -(1f - eased) * (s.BaseHeight * 0.72f);
                var basePos = SlotLocalPos[i];
                s.Mover.localPosition = new Vector3(basePos.x, basePos.y + dropY, basePos.z);

                if (s.TopRing != null)
                    s.TopRing.Rotate(Vector3.up, dt * SlotRingSpeed[i], Space.Self);

                StepHeroAnim(s, dt);
            }

            // Rotating beacon crystals
            for (int b = 0; b < beaconCrystals.Length; b++)
            {
                var c = beaconCrystals[b];
                if (c == null) continue;
                c.Rotate(Vector3.up, dt * (b == 0 ? 38f : -38f), Space.Self);
                var lp = c.localPosition;
                c.localPosition = new Vector3(lp.x, 3.55f + Mathf.Sin(activeElapsed * 2.1f + b * Mathf.PI) * 0.08f, lp.z);
            }

            // Cinematic camera dolly-in + user LMB orbit
            float camEase = 1f - Mathf.Pow(1f - Mathf.Clamp01(activeElapsed / EntranceCameraDuration), 3f);
            float camDist = Mathf.Lerp(12.2f, 9.5f, camEase);
            float camHeight = Mathf.Lerp(3.05f, 2.38f, camEase);
            Vector3 pivotLocal = new Vector3(0f, 1.98f, 0.05f);

            Quaternion orbitRot = Quaternion.Euler(orbitPitch, orbitYaw, 0f);
            Vector3 offsetLocal = orbitRot * new Vector3(0f, camHeight - pivotLocal.y, -camDist);
            Vector3 camLocal = pivotLocal + offsetLocal;
            if (camLocal.y < 1.15f) camLocal.y = 1.15f;

            Vector3 camWorld = stageRoot.transform.TransformPoint(camLocal);
            Vector3 lookWorld = stageRoot.transform.TransformPoint(pivotLocal);
            cam.transform.position = camWorld;
            cam.transform.rotation = Quaternion.LookRotation((lookWorld - camWorld).normalized, Vector3.up);
            cam.fieldOfView = Mathf.Lerp(37f, 34f, camEase);

            if (MapWorld.Current != null)
                MapWorld.Current.UpdateView(camWorld, lookWorld, false, dt);

            UpdateEmbers(cam.transform);
            _ = style;
        }

        void PositionStageInWorld()
        {
            bool hasFuyuki = MapWorld.Current != null && MapWorld.Current.Nav != null && MapWorld.Current.Nav.IsLoaded;
            if (hasFuyuki)
            {
                float gy = WorldScale.GroundY(FuyukiBridgeOrigin.x, FuyukiBridgeOrigin.z);
                stageRoot.transform.SetPositionAndRotation(
                    new Vector3(FuyukiBridgeOrigin.x, gy, FuyukiBridgeOrigin.z),
                    Quaternion.Euler(0f, FuyukiStageYaw, 0f));
            }
            else
            {
                stageRoot.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            }
        }

        void SetVisible(bool visible, Camera cam, bool forceRestoreTransform = false)
        {
            if (visible) return;
            if (stageRoot != null && stageRoot.activeSelf)
                stageRoot.SetActive(false);
            if (cameraOverridden && cam != null)
            {
                FollowCamera fc = null;
                bool followOwnsCamera = !forceRestoreTransform
                    && cam.TryGetComponent(out fc)
                    && fc.isActiveAndEnabled;
                cam.fieldOfView = followOwnsCamera ? fc.NormalFov : savedCamFov;
                if (!followOwnsCamera)
                {
                    cam.transform.position = savedCamPos;
                    cam.transform.rotation = savedCamRot;
                }
            }
            cameraOverridden = false;
        }

        public void Dispose(Camera cam)
        {
            SetVisible(false, cam, forceRestoreTransform: true);
            if (stageRoot != null) DestroyObj(stageRoot);
            for (int i = 0; i < ownedMeshes.Count; i++)
                if (ownedMeshes[i] != null) DestroyObj(ownedMeshes[i]);
            for (int i = 0; i < ownedMaterials.Count; i++)
                if (ownedMaterials[i] != null) DestroyObj(ownedMaterials[i]);
            if (emberTex != null) DestroyObj(emberTex);
            ownedMeshes.Clear();
            ownedMaterials.Clear();
            stageRoot = null;
            emberTex = null;
            emberMesh = null;
            for (int i = 0; i < slots.Length; i++) slots[i] = null;
        }

        static void DestroyObj(Object o)
        {
            if (o == null) return;
            if (Application.isPlaying) Object.Destroy(o);
            else Object.DestroyImmediate(o);
        }

        void EnsureStageBuilt()
        {
            if (stageRoot != null) return;

            stageRoot = new GameObject("MatchPodiumStage") { hideFlags = HideFlags.HideAndDontSave };
            PositionStageInWorld();

            var obsidianMat = Track(MatchPodiumMeshes.CreateLitMaterial(new Color(0.08f, 0.10f, 0.15f), 0.25f, 0.62f));
            var slateTopMat = Track(MatchPodiumMeshes.CreateLitMaterial(new Color(0.11f, 0.14f, 0.21f), 0.30f, 0.72f));
            var marbleBodyMat = Track(MatchPodiumMeshes.CreateLitMaterial(new Color(0.09f, 0.11f, 0.17f), 0.22f, 0.68f));
            var carpetMat = Track(MatchPodiumMeshes.CreateLitMaterial(new Color(0.42f, 0.07f, 0.12f), 0.05f, 0.28f));
            var goldMetalMat = Track(MatchPodiumMeshes.CreateLitMaterial(GoldTrim, 0.86f, 0.80f, GoldGlow * 0.16f));
            var crimsonMetalMat = Track(MatchPodiumMeshes.CreateLitMaterial(new Color(0.86f, 0.42f, 0.36f), 0.80f, 0.76f, CrimsonGlow * 0.14f));
            var silverMetalMat = Track(MatchPodiumMeshes.CreateLitMaterial(new Color(0.76f, 0.86f, 0.96f), 0.84f, 0.82f, CyanGlow * 0.12f));

            var goldGlowMat = Track(MatchPodiumMeshes.CreateLitMaterial(GoldTrim, 0.4f, 0.85f, GoldGlow));
            var crimsonGlowMat = Track(MatchPodiumMeshes.CreateLitMaterial(CrimsonTrim, 0.4f, 0.85f, CrimsonGlow));
            var cyanGlowMat = Track(MatchPodiumMeshes.CreateLitMaterial(CyanTrim, 0.4f, 0.85f, CyanGlow));

            // 1. Grand Two-Tier Stepped Ceremonial Dais + Front Approach Stairs + Royal Runner
            // Sized cleanly inside the Fuyuki Great Bridge roadway with clear margin before guardrails.
            CreateMeshChild(stageRoot.transform, "DaisLower",
                Track(MatchPodiumMeshes.BuildChamferPrism("DaisLower", 7.42f, 3.88f, 0.10f, 0.64f, 0.04f)),
                obsidianMat, new Vector3(0f, 0f, 0.06f));
            CreateMeshChild(stageRoot.transform, "DaisLowerGoldTrim",
                Track(MatchPodiumMeshes.BuildChamferPrism("DaisLowerGoldTrim", 7.36f, 3.82f, 0.022f, 0.62f)),
                goldMetalMat, new Vector3(0f, 0.088f, 0.06f));
            CreateMeshChild(stageRoot.transform, "DaisLowerCap",
                Track(MatchPodiumMeshes.BuildChamferPrism("DaisLowerCap", 7.22f, 3.68f, 0.018f, 0.59f)),
                obsidianMat, new Vector3(0f, 0.098f, 0.06f));

            CreateMeshChild(stageRoot.transform, "DaisUpper",
                Track(MatchPodiumMeshes.BuildChamferPrism("DaisUpper", 6.66f, 3.16f, 0.11f, 0.52f, 0.03f)),
                slateTopMat, new Vector3(0f, 0.11f, 0.08f));
            CreateMeshChild(stageRoot.transform, "DaisUpperGoldTrim",
                Track(MatchPodiumMeshes.BuildChamferPrism("DaisUpperGoldTrim", 6.64f, 3.14f, 0.024f, 0.51f)),
                goldMetalMat, new Vector3(0f, 0.198f, 0.08f));
            CreateMeshChild(stageRoot.transform, "DaisUpperDeck",
                Track(MatchPodiumMeshes.BuildChamferPrism("DaisUpperDeck", 6.50f, 3.00f, 0.018f, 0.48f)),
                slateTopMat, new Vector3(0f, 0.210f, 0.08f));

            // Approach stairs on camera side (-Z): dark slate treads with crisp gold nosing lip
            CreateMeshChild(stageRoot.transform, "StepBottom",
                Track(MatchPodiumMeshes.BuildChamferPrism("StepBottom", 3.45f, 0.54f, 0.068f, 0.16f)),
                obsidianMat, new Vector3(0f, 0f, -2.06f));
            CreateMeshChild(stageRoot.transform, "StepBottomTrim",
                Track(MatchPodiumMeshes.BuildChamferPrism("StepBottomTrim", 3.47f, 0.55f, 0.014f, 0.16f)),
                goldMetalMat, new Vector3(0f, 0.060f, -2.06f));
            CreateMeshChild(stageRoot.transform, "StepBottomTread",
                Track(MatchPodiumMeshes.BuildChamferPrism("StepBottomTread", 3.35f, 0.45f, 0.012f, 0.13f)),
                obsidianMat, new Vector3(0f, 0.066f, -2.04f));
            CreateMeshChild(stageRoot.transform, "StepTop",
                Track(MatchPodiumMeshes.BuildChamferPrism("StepTop", 3.05f, 0.44f, 0.138f, 0.14f)),
                slateTopMat, new Vector3(0f, 0f, -1.68f));
            CreateMeshChild(stageRoot.transform, "StepTopTrim",
                Track(MatchPodiumMeshes.BuildChamferPrism("StepTopTrim", 3.07f, 0.45f, 0.014f, 0.14f)),
                goldMetalMat, new Vector3(0f, 0.130f, -1.68f));
            CreateMeshChild(stageRoot.transform, "StepTopTread",
                Track(MatchPodiumMeshes.BuildChamferPrism("StepTopTread", 2.95f, 0.36f, 0.012f, 0.11f)),
                slateTopMat, new Vector3(0f, 0.136f, -1.66f));

            // Crimson Ceremonial Carpet Runner with twin gold piping
            CreateMeshChild(stageRoot.transform, "CarpetMain",
                Track(MatchPodiumMeshes.BuildChamferPrism("CarpetMain", 2.26f, 3.42f, 0.014f, 0.06f)),
                carpetMat, new Vector3(0f, 0.228f, -0.02f));
            CreateMeshChild(stageRoot.transform, "CarpetTrimL",
                Track(MatchPodiumMeshes.BuildChamferPrism("CarpetTrimL", 0.065f, 3.40f, 0.017f, 0.01f)),
                goldMetalMat, new Vector3(-1.06f, 0.228f, -0.02f));
            CreateMeshChild(stageRoot.transform, "CarpetTrimR",
                Track(MatchPodiumMeshes.BuildChamferPrism("CarpetTrimR", 0.065f, 3.40f, 0.017f, 0.01f)),
                goldMetalMat, new Vector3( 1.06f, 0.228f, -0.02f));

            // 2. Three Sculpted Olympic Tiered Pedestals
            var trimMats = new[] { goldMetalMat, crimsonMetalMat, silverMetalMat };
            var glowMats = new[] { goldGlowMat, crimsonGlowMat, cyanGlowMat };
            var ringColors = new[]
            {
                new Color(1.00f, 0.84f, 0.34f, 0.78f),
                new Color(1.00f, 0.32f, 0.40f, 0.72f),
                new Color(0.28f, 0.86f, 1.00f, 0.74f),
            };
            var shaftColors = new[]
            {
                new Color(1.00f, 0.86f, 0.44f, 0.11f),
                new Color(1.00f, 0.32f, 0.38f, 0.09f),
                new Color(0.28f, 0.84f, 1.00f, 0.10f),
            };
            var ringSpokes = new[] { 12, 8, 8 };

            for (int i = 0; i < SlotCount; i++)
            {
                BuildPedestal(i, marbleBodyMat, slateTopMat, trimMats[i], glowMats[i], ringColors[i], shaftColors[i], ringSpokes[i]);
            }

            // 3. Flanking Ceremonial Beacon Pylons (frame the Crimson Fuyuki Bridge cleanly inside roadway)
            BuildBeaconPylon(0, new Vector3(-3.36f, 0.11f, 1.04f), obsidianMat, goldMetalMat, crimsonGlowMat,
                new Color(1f, 0.38f, 0.42f, 0.11f));
            BuildBeaconPylon(1, new Vector3( 3.36f, 0.11f, 1.04f), obsidianMat, goldMetalMat, cyanGlowMat,
                new Color(0.32f, 0.84f, 1f, 0.11f));

            // 4. Dedicated 3-Point Stadium & Nomination Rim Lighting Rig (5 URP Point Lights, Shadows None)
            CreateStageLight("KeyCenterLight", new Vector3( 0.0f, 4.4f, -3.6f), new Color(1.00f, 0.94f, 0.84f), 14f, 11.5f);
            CreateStageLight("GoldTopLight",   new Vector3( 0.0f, 4.2f,  0.9f), new Color(1.00f, 0.82f, 0.38f),  9f,  8.5f);
            CreateStageLight("LeftCrimsonRim", new Vector3(-3.4f, 3.3f,  0.8f), new Color(1.00f, 0.34f, 0.38f),  9f,  8.0f);
            CreateStageLight("RightCyanRim",   new Vector3( 3.4f, 3.3f,  0.8f), new Color(0.30f, 0.86f, 1.00f),  9f,  8.0f);
            CreateStageLight("FrontFillLight", new Vector3( 0.0f, 2.2f, -4.8f), new Color(0.86f, 0.91f, 1.00f), 13f,  5.5f);

            // 5. Rising Celebration Embers Mesh
            BuildEmberSystem();
        }

        void BuildPedestal(
            int index,
            Material bodyMat,
            Material topMat,
            Material trimMat,
            Material glowMat,
            Color ringColor,
            Color shaftColor,
            int spokes)
        {
            float w = SlotPedestalWidth[index];
            float d = SlotPedestalDepth[index];
            float h = SlotPedestalHeight[index];
            float cut = 0.28f;

            var moverGo = new GameObject($"Pedestal_{index}") { hideFlags = HideFlags.HideAndDontSave };
            moverGo.transform.SetParent(stageRoot.transform, false);
            moverGo.transform.localPosition = SlotLocalPos[index];
            float yawOffset = index == SlotLeftHands ? 11f : index == SlotRightAura ? -11f : 0f;
            moverGo.transform.localRotation = Quaternion.Euler(0f, yawOffset, 0f);

            // Stepped Plinth Footing
            CreateMeshChild(moverGo.transform, "Foot",
                Track(MatchPodiumMeshes.BuildChamferPrism($"PedFoot_{index}", w + 0.24f, d + 0.24f, 0.13f, cut + 0.05f, 0.04f)),
                bodyMat, Vector3.zero);
            CreateMeshChild(moverGo.transform, "FootTrim",
                Track(MatchPodiumMeshes.BuildChamferPrism($"PedFootTrim_{index}", w + 0.18f, d + 0.18f, 0.03f, cut + 0.03f)),
                trimMat, new Vector3(0f, 0.12f, 0f));

            // Main Fluted Column Shaft
            float shaftH = Mathf.Max(0.24f, h - 0.25f);
            CreateMeshChild(moverGo.transform, "Shaft",
                Track(MatchPodiumMeshes.BuildChamferPrism($"PedShaft_{index}", w, d, shaftH, cut, 0.02f)),
                bodyMat, new Vector3(0f, 0.13f, 0f));

            // Corner Metallic Pilaster Ribs (4 chamfered corner accents)
            float ribX = w * 0.5f - cut * 0.48f;
            float ribZ = d * 0.5f - cut * 0.48f;
            var ribMesh = Track(MatchPodiumMeshes.BuildChamferPrism($"PedRib_{index}", 0.11f, 0.11f, shaftH, 0.025f));
            CreateMeshChild(moverGo.transform, "RibFL", ribMesh, trimMat, new Vector3(-ribX, 0.13f, -ribZ));
            CreateMeshChild(moverGo.transform, "RibFR", ribMesh, trimMat, new Vector3( ribX, 0.13f, -ribZ));
            CreateMeshChild(moverGo.transform, "RibBL", ribMesh, trimMat, new Vector3(-ribX, 0.13f,  ribZ));
            CreateMeshChild(moverGo.transform, "RibBR", ribMesh, trimMat, new Vector3( ribX, 0.13f,  ribZ));

            // Luminous Energy Collar Band just below the Crown
            CreateMeshChild(moverGo.transform, "GlowBand",
                Track(MatchPodiumMeshes.BuildChamferPrism($"PedGlow_{index}", w + 0.05f, d + 0.05f, 0.048f, cut)),
                glowMat, new Vector3(0f, h - 0.165f, 0f));

            // Front Sculpted Crest Trim Strip (frames the floating nomination plaque)
            CreateMeshChild(moverGo.transform, "FrontBarTop",
                Track(MatchPodiumMeshes.BuildChamferPrism($"PedFrontBar_{index}", w * 0.58f, 0.05f, 0.032f, 0.01f)),
                glowMat, new Vector3(0f, h - 0.25f, -d * 0.5f - 0.01f));

            // Crown Cornice & Reflective Top Surface
            CreateMeshChild(moverGo.transform, "CrownMetal",
                Track(MatchPodiumMeshes.BuildChamferPrism($"PedCrown_{index}", w + 0.16f, d + 0.16f, 0.085f, cut + 0.03f, 0.03f)),
                trimMat, new Vector3(0f, h - 0.115f, 0f));
            CreateMeshChild(moverGo.transform, "TopDeck",
                Track(MatchPodiumMeshes.BuildChamferPrism($"PedTop_{index}", w + 0.02f, d + 0.02f, 0.038f, cut)),
                topMat, new Vector3(0f, h - 0.038f, 0f));

            // Rotating Ceremonial Summoning/Laurel Ring on top deck
            var ringMat = Track(MatchPodiumMeshes.CreateUnlitTintMaterial(Color.white));
            float outerR = Mathf.Min(w, d) * 0.45f;
            var ringMesh = Track(MatchPodiumMeshes.BuildCeremonyRing($"PedRing_{index}", outerR, outerR - 0.065f, spokes, ringColor));
            var ringObj = CreateMeshChild(moverGo.transform, "TopRing", ringMesh, ringMat, new Vector3(0f, h + 0.018f, 0f), castShadows: false);

            // Volumetric Hero Spotlight Shaft descending from above
            var shaftMat = Track(MatchPodiumMeshes.CreateUnlitTintMaterial(Color.white));
            var shaftMesh = Track(MatchPodiumMeshes.BuildLightShaftCone($"PedShaftCone_{index}", outerR * 1.38f, outerR * 0.62f, 4.9f, shaftColor));
            CreateMeshChild(moverGo.transform, "LightShaft", shaftMesh, shaftMat, new Vector3(0f, h - 0.04f, 0f), castShadows: false);

            // Hero Anchor sitting flush on top surface
            var heroAnchor = new GameObject("HeroAnchor") { hideFlags = HideFlags.HideAndDontSave };
            heroAnchor.transform.SetParent(moverGo.transform, false);
            heroAnchor.transform.localPosition = new Vector3(0f, h, 0f);
            heroAnchor.transform.localRotation = Quaternion.Euler(0f, SlotHeroYaw[index] - yawOffset, 0f);

            slots[index] = new PedestalSlot
            {
                Mover = moverGo.transform,
                TopRing = ringObj.transform,
                HeroAnchor = heroAnchor.transform,
                BaseHeight = h,
            };
        }

        void BuildBeaconPylon(int idx, Vector3 localPos, Material bodyMat, Material metalMat, Material glowMat, Color beamColor)
        {
            var root = new GameObject($"BeaconPylon_{idx}") { hideFlags = HideFlags.HideAndDontSave };
            root.transform.SetParent(stageRoot.transform, false);
            root.transform.localPosition = localPos;

            CreateMeshChild(root.transform, "Base",
                Track(MatchPodiumMeshes.BuildChamferPrism($"PylonBase_{idx}", 0.72f, 0.72f, 0.24f, 0.16f, 0.08f)),
                bodyMat, Vector3.zero);
            CreateMeshChild(root.transform, "Collar",
                Track(MatchPodiumMeshes.BuildChamferPrism($"PylonCollar_{idx}", 0.56f, 0.56f, 0.05f, 0.12f)),
                metalMat, new Vector3(0f, 0.22f, 0f));
            CreateMeshChild(root.transform, "Shaft",
                Track(MatchPodiumMeshes.BuildChamferPrism($"PylonShaft_{idx}", 0.34f, 0.34f, 2.85f, 0.08f, 0.06f)),
                bodyMat, new Vector3(0f, 0.25f, 0f));
            CreateMeshChild(root.transform, "AccentStrip",
                Track(MatchPodiumMeshes.BuildChamferPrism($"PylonStrip_{idx}", 0.37f, 0.37f, 0.07f, 0.08f)),
                glowMat, new Vector3(0f, 2.86f, 0f));
            CreateMeshChild(root.transform, "Cap",
                Track(MatchPodiumMeshes.BuildChamferPrism($"PylonCap_{idx}", 0.48f, 0.48f, 0.12f, 0.11f, 0.05f)),
                metalMat, new Vector3(0f, 3.04f, 0f));

            var crystalMesh = Track(MatchPodiumMeshes.BuildCrystalOctahedron($"PylonCrystal_{idx}", 0.18f, 0.34f));
            var crystalObj = CreateMeshChild(root.transform, "Crystal", crystalMesh, glowMat, new Vector3(0f, 3.55f, 0f), castShadows: false);
            beaconCrystals[idx] = crystalObj.transform;

            var beamMat = Track(MatchPodiumMeshes.CreateUnlitTintMaterial(Color.white));
            var beamMesh = Track(MatchPodiumMeshes.BuildLightShaftCone($"PylonBeam_{idx}", 0.24f, 0.85f, 3.6f, beamColor));
            CreateMeshChild(root.transform, "Beam", beamMesh, beamMat, new Vector3(0f, 3.25f, 0f), castShadows: false);
        }

        void BuildEmberSystem()
        {
            emberSpecs = MatchPodiumMeshes.CreateEmbers(EmberCount);
            emberTex = MatchPodiumMeshes.BuildEmberSpriteTexture(32);
            var emberMat = Track(MatchPodiumMeshes.CreateUnlitTintMaterial(Color.white, emberTex));

            emberVerts = new Vector3[EmberCount * 4];
            emberUvs = new Vector2[EmberCount * 4];
            emberColors = new Color[EmberCount * 4];
            emberTris = new int[EmberCount * 6];

            for (int i = 0; i < EmberCount; i++)
            {
                int v = i * 4;
                emberUvs[v + 0] = new Vector2(0f, 0f);
                emberUvs[v + 1] = new Vector2(1f, 0f);
                emberUvs[v + 2] = new Vector2(1f, 1f);
                emberUvs[v + 3] = new Vector2(0f, 1f);

                int t = i * 6;
                emberTris[t + 0] = v + 0; emberTris[t + 1] = v + 2; emberTris[t + 2] = v + 1;
                emberTris[t + 3] = v + 0; emberTris[t + 4] = v + 3; emberTris[t + 5] = v + 2;
            }

            emberMesh = Track(new Mesh { name = "PodiumEmbers", hideFlags = HideFlags.HideAndDontSave });
            emberMesh.MarkDynamic();
            emberMesh.vertices = emberVerts;
            emberMesh.uv = emberUvs;
            emberMesh.colors = emberColors;
            emberMesh.triangles = emberTris;
            emberMesh.bounds = new Bounds(new Vector3(0f, 2.5f, 0f), new Vector3(12f, 7f, 8f));

            CreateMeshChild(stageRoot.transform, "CelebrationEmbers", emberMesh, emberMat, Vector3.zero, castShadows: false);
        }

        void UpdateEmbers(Transform camTransform)
        {
            if (emberMesh == null || emberSpecs == null || camTransform == null) return;
            var invStage = stageRoot.transform.worldToLocalMatrix;
            Vector3 right = invStage.MultiplyVector(camTransform.right).normalized;
            Vector3 up = invStage.MultiplyVector(camTransform.up).normalized;

            for (int i = 0; i < emberSpecs.Length; i++)
            {
                ref readonly var e = ref emberSpecs[i];
                float life = Mathf.Repeat(e.Phase + activeElapsed * e.Speed, 1f);
                float fade = Mathf.Sin(life * Mathf.PI);
                float twinkle = 0.65f + 0.35f * Mathf.Sin(activeElapsed * (3.5f + e.SwayFreq) + e.Phase * 20f);
                float alpha = e.Color.a * fade * twinkle;

                float swayX = Mathf.Sin(activeElapsed * e.SwayFreq + e.Phase * 12f) * e.SwayAmp;
                float swayZ = Mathf.Cos(activeElapsed * e.SwayFreq * 0.8f + e.Phase * 9f) * e.SwayAmp;
                Vector3 center = new Vector3(
                    e.BasePos.x + swayX,
                    e.BasePos.y + life * e.RiseHeight,
                    e.BasePos.z + swayZ);

                float sz = e.Size * (0.7f + 0.5f * fade);
                Vector3 rx = right * sz;
                Vector3 uy = up * sz;
                Color col = new Color(e.Color.r, e.Color.g, e.Color.b, alpha);

                int v = i * 4;
                emberVerts[v + 0] = center - rx - uy;
                emberVerts[v + 1] = center + rx - uy;
                emberVerts[v + 2] = center + rx + uy;
                emberVerts[v + 3] = center - rx + uy;
                emberColors[v + 0] = col;
                emberColors[v + 1] = col;
                emberColors[v + 2] = col;
                emberColors[v + 3] = col;
            }

            emberMesh.vertices = emberVerts;
            emberMesh.colors = emberColors;
        }

        void SyncSlotActor(int slotIndex, string loadout, UnitViews views)
        {
            var slot = slots[slotIndex];
            string clean = string.IsNullOrEmpty(loadout) ? null : loadout;
            if (slot.ShownLoadout == clean && (clean == null || slot.HeroInstance != null))
                return;

            slot.ShownLoadout = clean;
            if (slot.HeroInstance != null)
            {
                DestroyObj(slot.HeroInstance);
                slot.HeroInstance = null;
                slot.HeroBodygroups = null;
                slot.HeroAnim = null;
                slot.HeroClip = null;
            }
            if (clean == null) return;

            var prefab = views.GetPreviewPrefab(clean);
            if (prefab == null) return;

            var go = Object.Instantiate(prefab, slot.HeroAnchor);
            go.name = $"PodiumHero_{slotIndex}_{clean}";
            go.hideFlags = HideFlags.HideAndDontSave;
            go.transform.localPosition = Vector3.zero;
            go.transform.localRotation = Quaternion.identity;

            var bg = go.AddComponent<Bodygroups>();
            var anim = go.GetComponent<Animation>();
            var renderers = go.GetComponentsInChildren<Renderer>(true);
            bg.Init(renderers);

            AnimationClip chosenClip = null;
            if (anim != null)
            {
                anim.cullingType = AnimationCullingType.AlwaysAnimate;
                chosenClip = PickHeroShowcaseClip(anim);
                if (chosenClip != null)
                {
                    chosenClip.wrapMode = WrapMode.Loop;
                    anim.wrapMode = WrapMode.Loop;
                    chosenClip.SampleAnimation(go, 0f);
                    bg.ApplyAt(chosenClip, 0f);
                    if (Application.isPlaying)
                    {
                        anim.Play(chosenClip.name);
                        var st = anim[chosenClip.name];
                        if (st != null)
                            st.time = slotIndex * 0.47f % Mathf.Max(0.1f, chosenClip.length);
                    }
                }
            }

            for (int r = 0; r < renderers.Length; r++)
            {
                if (renderers[r] is SkinnedMeshRenderer smr)
                    smr.updateWhenOffscreen = true;
            }

            slot.HeroInstance = go;
            slot.HeroBodygroups = bg;
            slot.HeroAnim = anim;
            slot.HeroClip = chosenClip;
        }

        static AnimationClip PickHeroShowcaseClip(Animation anim)
        {
            AnimationClip fallback = anim.clip;
            AnimationClip best = null;
            int bestScore = -1;
            foreach (AnimationState st in anim)
            {
                if (st == null || st.clip == null) continue;
                string n = st.name.ToLowerInvariant();
                int score = n == "wield_idle" || n == "lancer2_idle_true" || n == "stand_alternate" ? 5
                    : n == "stand" || n == "idle" || n == "lancer2_idle" ? 4
                    : n.Contains("idle") || n.Contains("stand") ? 3
                    : 0;
                if (score > bestScore)
                {
                    bestScore = score;
                    best = st.clip;
                }
            }
            return best ?? fallback;
        }

        static void StepHeroAnim(PedestalSlot slot, float dt)
        {
            if (slot.HeroInstance == null || slot.HeroClip == null) return;
            float t;
            if (Application.isPlaying && slot.HeroAnim != null)
            {
                var st = slot.HeroAnim[slot.HeroClip.name];
                t = st != null ? st.time : 0f;
            }
            else
            {
                t = Mathf.Repeat(dt > 0f ? Time.realtimeSinceStartup : 0f, Mathf.Max(0.1f, slot.HeroClip.length));
                slot.HeroClip.SampleAnimation(slot.HeroInstance, t);
            }
            slot.HeroBodygroups?.ApplyAt(slot.HeroClip, t);
        }

        GameObject CreateMeshChild(Transform parent, string name, Mesh mesh, Material mat, Vector3 localPos, bool castShadows = true)
        {
            var go = new GameObject(name) { hideFlags = HideFlags.HideAndDontSave };
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = castShadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            mr.receiveShadows = castShadows;
            return go;
        }

        void CreateStageLight(string name, Vector3 localPos, Color color, float range, float intensity)
        {
            var go = new GameObject(name) { hideFlags = HideFlags.HideAndDontSave };
            go.transform.SetParent(stageRoot.transform, false);
            go.transform.localPosition = localPos;
            var l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = color;
            l.range = range;
            l.intensity = intensity;
            l.shadows = LightShadows.None;
        }

        Mesh Track(Mesh m) { if (m != null) ownedMeshes.Add(m); return m; }
        Material Track(Material m) { if (m != null) ownedMaterials.Add(m); return m; }
    }
}
