using Fbt.Core;
using UnityEngine;

namespace Fbt.View
{
    public sealed partial class UnitViews
    {
        static readonly string[] LhFireSprites =
        {
            "Fx_T_Shape_Fire_01_2x2_0",
            "Fx_T_Shape_Fire_01_2x2_1",
            "Fx_T_Shape_Fire_01_2x2_2",
            "Fx_T_Shape_Fire_01_2x2_3",
        };

        static readonly string[] LhHitSprites =
        {
            "Fx_T_Shape_Hit_02_0",
            "Fx_T_Shape_Hit_02_1",
            "Fx_T_Shape_Hit_02_2",
        };

        static string PickLhFireSprite() => LhFireSprites[Random.Range(0, LhFireSprites.Length)];
        static string PickLhHitSprite() => LhHitSprites[Random.Range(0, LhHitSprites.Length)];

        /// <summary>
        /// Spawns a layered 3D Limbus-style slash crescent (Trail_Base / Trail_Spin):
        /// dark crimson soot + calligraphy backing paired with an HDR white-gold -> flame -> crimson razor arc + sparks.
        /// </summary>
        internal void SpawnLeiHengSlashArc(
            int clockUnitId,
            Vector3 origin,
            Quaternion orient,
            float radiusMeters,
            float sweepDeg,
            bool flipDir,
            LeiHengAmmoKind ammo,
            float duration = 0.28f,
            float rollDeg = 0f,
            float pitchDeg = 0f,
            bool withGlyphs = true,
            float intensity = 1.45f,
            float yawOffsetDeg = 0f)
        {
            EnsureSharedLeiHengVfxAssets();
            GetLeiHengPalette(ammo, out var core, out var mid, out var edge, out var dark);

            Mesh arcMesh = sweepDeg >= 300f ? lhSlash360Mesh : sweepDeg >= 185f ? lhSlash210Mesh : lhSlash160Mesh;
            float leadYaw = yawOffsetDeg != 0f ? yawOffsetDeg : (sweepDeg < 300f ? (flipDir ? 10f : -10f) : 0f);
            Quaternion slashRot = orient * Quaternion.Euler(pitchDeg, 0f, rollDeg) * Quaternion.Euler(0f, leadYaw, 0f);
            var shapeTex = LoadLeiHengTex(sweepDeg >= 300f ? "Fx_T_Shape_Slash_01_hw" : "Fx_T_Shape_Slash_16");
            var noiseTex = LoadLeiHengTex("fx_t_noise_18");
            var dissTex = LoadLeiHengTex("fx_t_noise_15_hw");
            var glyphTex = withGlyphs && ammo != LeiHengAmmoKind.None
                ? LoadLeiHengTex("Fx_T_Shape_BlacHand_Mao_Text")
                : Texture2D.blackTexture;

            float xSign = flipDir ? -1f : 1f;
            var startSc = new Vector3(radiusMeters * 0.90f * xSign, radiusMeters * 0.90f, radiusMeters * 0.90f);
            var endSc   = new Vector3(radiusMeters * 1.12f * xSign, radiusMeters * 1.08f, radiusMeters * 1.12f);
            float baseYawRate = sweepDeg >= 300f ? 85f : 55f;
            float yawRate = flipDir ? -baseYawRate : baseYawRate;

            // Layer 0: Dark crimson soot silhouette backing (critical contrast on bright Fuyuki streets!)
            var darkArc = RentLeiHengElem(arcMesh, lhSlashDarkMat);
            darkArc.Kind = LeiHengElemKind.SlashArc;
            darkArc.ClockUnitId = clockUnitId;
            darkArc.Duration = duration * 1.12f;
            darkArc.Position = origin;
            darkArc.Rotation = slashRot;
            darkArc.StartScale = startSc * 1.03f;
            darkArc.EndScale = endSc * 1.06f;
            darkArc.YawSpeedDeg = yawRate * 0.85f;
            darkArc.CoreColor = core;
            darkArc.MidColor = mid;
            darkArc.EdgeColor = edge;
            darkArc.DarkColor = dark;
            darkArc.BaseIntensity = 1f;
            darkArc.GlyphIntensity = withGlyphs && ammo != LeiHengAmmoKind.None ? 0.9f : 0f;
            darkArc.MainTex = shapeTex;
            darkArc.NoiseTex = noiseTex;
            darkArc.DissolveTex = dissTex;
            darkArc.GlyphTex = glyphTex;
            darkArc.IsDarkPass = true;

            // Layer 1: Blazing additive HDR cutting crescent + subtle crimson-gold calligraphy glints
            var glowArc = RentLeiHengElem(arcMesh, lhSlashAddMat);
            glowArc.Kind = LeiHengElemKind.SlashArc;
            glowArc.ClockUnitId = clockUnitId;
            glowArc.Duration = duration;
            glowArc.Position = origin + Vector3.up * 0.015f;
            glowArc.Rotation = slashRot;
            glowArc.StartScale = startSc;
            glowArc.EndScale = endSc;
            glowArc.YawSpeedDeg = yawRate;
            glowArc.CoreColor = core;
            glowArc.MidColor = mid;
            glowArc.EdgeColor = edge;
            glowArc.DarkColor = dark;
            glowArc.BaseIntensity = intensity * (ammo == LeiHengAmmoKind.Savage ? 1.35f : ammo == LeiHengAmmoKind.Tigermark ? 1.18f : 0.92f);
            glowArc.GlyphIntensity = withGlyphs
                ? (ammo == LeiHengAmmoKind.Savage ? 0.65f : ammo == LeiHengAmmoKind.Tigermark ? 0.40f : 0f)
                : 0f;
            glowArc.MainTex = shapeTex;
            glowArc.NoiseTex = noiseTex;
            glowArc.DissolveTex = dissTex;
            glowArc.GlyphTex = glyphTex;

            // Layer 2: Trailing hot embers radiating outward along the slash arc
            int sparkCount = ammo == LeiHengAmmoKind.Savage ? 10 : ammo == LeiHengAmmoKind.Tigermark ? 7 : 4;
            float halfRad = Mathf.Min(180f, sweepDeg * 0.5f) * Mathf.Deg2Rad;
            for (int i = 0; i < sparkCount; i++)
            {
                float ang = Mathf.Lerp(-halfRad, halfRad, (i + 0.5f) / sparkCount) + Random.Range(-0.14f, 0.14f);
                Vector3 localDir = new Vector3(Mathf.Sin(ang) * xSign, Random.Range(-0.15f, 0.25f), Mathf.Cos(ang)).normalized;
                Vector3 worldDir = slashRot * localDir;
                Vector3 spawnPos = origin + worldDir * (radiusMeters * Random.Range(0.55f, 0.98f));

                var sp = RentLeiHengElem(lhQuadMesh, lhSpriteAddMat);
                sp.Kind = LeiHengElemKind.Spark;
                sp.ClockUnitId = clockUnitId;
                sp.Duration = Random.Range(0.22f, 0.42f);
                sp.Position = spawnPos;
                sp.Velocity = worldDir * Random.Range(3.2f, 7.2f) + Vector3.up * Random.Range(0.8f, 2.6f);
                sp.Drag = 4.2f;
                sp.Gravity = 3.5f;
                sp.StartScale = new Vector3(0.06f, Random.Range(0.28f, 0.52f), 1f);
                sp.EndScale = new Vector3(0.02f, 0.06f, 1f);
                sp.CoreColor = core;
                sp.MidColor = mid;
                sp.EdgeColor = edge;
                sp.BaseIntensity = 1.6f;
                sp.MainTex = LoadLeiHengTex("Fx_T_Shape_Dot_01_hw");
            }
        }

        /// <summary>
        /// Authentic Limbus FX_Mon_Cp8_NH_GunBurstMain / SKL5_StartBurst propellant cannon discharge:
        /// 3D directional flame plume + dark soot cloud + expanding perpendicular crimson sonic shock-ring + molten sparks + flash light!
        /// </summary>
        static Quaternion SafeLookRot(Vector3 dir)
        {
            Vector3 d = dir.sqrMagnitude > 1e-5f ? dir.normalized : Vector3.forward;
            Vector3 up = Mathf.Abs(Vector3.Dot(d, Vector3.up)) > 0.98f ? Vector3.forward : Vector3.up;
            return Quaternion.LookRotation(d, up);
        }

        internal void SpawnLeiHengGunBurst(
            int clockUnitId,
            Vector3 origin,
            Vector3 blastDir,
            LeiHengAmmoKind ammo,
            float scale = 1.0f,
            bool heavy = false)
        {
            EnsureSharedLeiHengVfxAssets();
            Vector3 dir = blastDir.sqrMagnitude > 1e-5f ? blastDir.normalized : Vector3.forward;
            Quaternion look = SafeLookRot(dir);
            GetLeiHengPalette(ammo, out var core, out var mid, out var edge, out var dark);

            // 1. Directional 3D propellant fire jet cone
            var cone = RentLeiHengElem(lhConePlumeMesh, lhFireAddMat);
            cone.Kind = LeiHengElemKind.AlignedQuad;
            cone.ClockUnitId = clockUnitId;
            cone.Duration = heavy ? 0.34f : 0.24f;
            cone.Position = origin;
            cone.Rotation = look;
            cone.StartScale = new Vector3(0.75f, 0.75f, 0.45f) * scale;
            cone.EndScale = new Vector3(1.45f, 1.45f, heavy ? 2.65f : 1.95f) * scale;
            cone.PeakScaleT = 0.25f;
            cone.PeakScaleMult = 1.18f;
            cone.CoreColor = core;
            cone.MidColor = mid;
            cone.EdgeColor = edge;
            cone.BaseIntensity = heavy ? 1.85f : 1.45f;
            cone.MainTex = LoadLeiHengTex(PickLhHitSprite());
            cone.NoiseTex = LoadLeiHengTex("fx_t_noise_20_hw");
            cone.DissolveTex = LoadLeiHengTex("fx_t_noise_31_hw");
            cone.NoiseParams = new Vector4(1.8f, 1.4f, -2.4f, 0.4f);

            // 2. Blazing muzzle fireball billows (Fx_T_Shape_Fire_01_2x2_*)
            int firePuffs = heavy ? 4 : 2;
            for (int i = 0; i < firePuffs; i++)
            {
                var fb = RentLeiHengElem(lhQuadMesh, lhFireAddMat);
                fb.Kind = LeiHengElemKind.FireBillboard;
                fb.ClockUnitId = clockUnitId;
                fb.Billboard = true;
                fb.Duration = Random.Range(0.22f, 0.38f) * (heavy ? 1.25f : 1f);
                fb.Position = origin + dir * (0.18f + i * 0.28f) * scale + Random.insideUnitSphere * (0.15f * scale);
                fb.Velocity = dir * Random.Range(2.4f, 5.2f) * scale + Vector3.up * Random.Range(0.4f, 1.4f);
                fb.Drag = 5.5f;
                fb.SpinEuler = new Vector3(0f, 0f, Random.Range(-180f, 180f));
                float sz = Random.Range(0.65f, 1.15f) * scale * (heavy ? 1.28f : 1f);
                fb.StartScale = Vector3.one * (sz * 0.45f);
                fb.EndScale = Vector3.one * (sz * 1.45f);
                fb.CoreColor = core;
                fb.MidColor = mid;
                fb.EdgeColor = edge;
                fb.BaseIntensity = 1.55f;
                fb.MainTex = LoadLeiHengTex(PickLhFireSprite());
                fb.NoiseTex = LoadLeiHengTex("fx_t_noise_20_hw");
                fb.DissolveTex = LoadLeiHengTex("fx_t_noise_31_hw");
            }

            // 3. Expanding perpendicular crimson sonic shock-ring (signature GunBurstMain_2 vertical ring!)
            int ringCount = heavy ? 2 : 1;
            for (int r = 0; r < ringCount; r++)
            {
                float rSize = (heavy ? 2.25f : 1.55f) * scale * (1f + r * 0.22f);
                for (int pass = 0; pass < 2; pass++)
                {
                    var ring = RentLeiHengElem(lhQuadMesh, pass == 0 ? lhRingAlphaMat : lhRingAddMat);
                    ring.Kind = LeiHengElemKind.SonicRing;
                    ring.ClockUnitId = clockUnitId;
                    ring.Duration = (heavy ? 0.42f : 0.32f) + r * 0.08f;
                    ring.Position = origin + dir * ((0.35f + r * 0.42f) * scale);
                    ring.Velocity = dir * (1.8f + r * 1.4f) * scale;
                    ring.Drag = 3.2f;
                    ring.Rotation = look;
                    ring.StartScale = Vector3.one * (rSize * 0.42f);
                    ring.EndScale = Vector3.one * rSize;
                    ring.RingStart = new Vector4(0.55f, 0.12f, 0.0f, 0.22f);
                    ring.RingEnd   = new Vector4(0.90f, 0.032f, 0.85f, 0.0f);
                    ring.CoreColor = ammo == LeiHengAmmoKind.Savage ? new Color(4.2f, 0.75f, 1.15f, 1f) : core;
                    ring.MidColor = mid;
                    ring.EdgeColor = edge;
                    ring.BaseIntensity = pass == 0 ? 1.15f : (heavy ? 2.05f : 1.65f);
                    ring.NoiseTex = LoadLeiHengTex("fx_t_noise_12");
                    ring.DissolveTex = LoadLeiHengTex("fx_t_noise_15_hw");
                }
            }

            // 4. Dark gunpowder soot cloud (gives massive contrast behind the red shock-ring!)
            int smokeCount = heavy ? 3 : 2;
            for (int s = 0; s < smokeCount; s++)
            {
                var sm = RentLeiHengElem(lhQuadMesh, lhSmokeAlphaMat);
                sm.Kind = LeiHengElemKind.FireBillboard;
                sm.ClockUnitId = clockUnitId;
                sm.Billboard = true;
                sm.Duration = Random.Range(0.42f, 0.68f);
                sm.Position = origin + dir * (0.35f + s * 0.32f) * scale + Random.insideUnitSphere * (0.20f * scale);
                sm.Velocity = dir * Random.Range(1.4f, 3.2f) * scale + Vector3.up * Random.Range(0.5f, 1.3f);
                sm.Drag = 3.6f;
                sm.SpinEuler = new Vector3(0f, 0f, Random.Range(-70f, 70f));
                float sz = Random.Range(0.85f, 1.40f) * scale * (heavy ? 1.25f : 1f);
                sm.StartScale = Vector3.one * (sz * 0.5f);
                sm.EndScale = Vector3.one * (sz * 1.65f);
                sm.CoreColor = new Color(0.28f, 0.07f, 0.06f, 0.85f);
                sm.MidColor = new Color(0.14f, 0.04f, 0.04f, 0.85f);
                sm.EdgeColor = dark;
                sm.BaseIntensity = 0.85f;
                sm.BaseAlpha = 0.78f;
                sm.MainTex = LoadLeiHengTex(s % 2 == 0 ? "Fx_T_Shape_Smoke_01_hw" : "Fx_T_Shape_Smoke1");
                sm.NoiseTex = LoadLeiHengTex("fx_t_noise_20_hw");
                sm.DissolveTex = LoadLeiHengTex("fx_t_noise_31_hw");
            }

            // 5. Molten propellant spark spray
            int sparks = heavy ? 12 : 6;
            for (int k = 0; k < sparks; k++)
            {
                Vector3 spread = (dir + Random.insideUnitSphere * 0.55f).normalized;
                var sp = RentLeiHengElem(lhQuadMesh, lhSpriteAddMat);
                sp.Kind = LeiHengElemKind.Spark;
                sp.ClockUnitId = clockUnitId;
                sp.Duration = Random.Range(0.20f, 0.45f);
                sp.Position = origin + spread * (0.12f * scale);
                sp.Velocity = spread * Random.Range(5.5f, 12.0f) * scale + Vector3.up * Random.Range(0.4f, 2.2f);
                sp.Drag = 3.8f;
                sp.Gravity = 6.5f;
                sp.StartScale = new Vector3(0.055f, Random.Range(0.25f, 0.50f) * scale, 1f);
                sp.EndScale = new Vector3(0.015f, 0.05f, 1f);
                sp.CoreColor = core;
                sp.MidColor = mid;
                sp.EdgeColor = edge;
                sp.BaseIntensity = 1.75f;
                sp.MainTex = LoadLeiHengTex("Fx_T_Shape_Dot_01_hw");
            }

            // 6. Dynamic URP point-light flash
            Color lightCol = ammo == LeiHengAmmoKind.Savage ? new Color(1.0f, 0.22f, 0.28f) : new Color(1.0f, 0.58f, 0.16f);
            SpawnLeiHengFlashLight(clockUnitId, origin + dir * 0.3f, lightCol, heavy ? 7.5f : 4.2f, (heavy ? 7.5f : 5.0f) * scale, heavy ? 0.28f : 0.18f);
        }

        /// <summary>
        /// Authentic Limbus FX_Mon_Cp8_NH_ChargeEnd1 / SKL5_Charge pulsing crimson-magenta plasma ring!
        /// </summary>
        internal void SpawnLeiHengChargeRing(
            int clockUnitId,
            Transform follow,
            Vector3 localOffset,
            Vector3 worldPos,
            bool savage,
            float radius = 1.15f,
            float duration = 0.34f,
            bool contract = false)
        {
            EnsureSharedLeiHengVfxAssets();
            float sz = radius * 2f;
            var startSc = Vector3.one * (contract ? sz * 1.25f : sz * 0.55f);
            var endSc   = Vector3.one * (contract ? sz * 0.32f : sz * 1.35f);
            var rStart = contract ? new Vector4(0.84f, 0.085f, 0.0f, 0.28f) : new Vector4(0.46f, 0.11f, 0.0f, 0.68f);
            var rEnd   = contract ? new Vector4(0.28f, 0.13f, 0.12f, 0.88f) : new Vector4(0.92f, 0.038f, 0.92f, 0.0f);
            var cCore = savage ? new Color(4.6f, 1.2f, 2.2f, 1f) : new Color(4.6f, 3.7f, 1.8f, 1f);
            var cMid  = savage ? new Color(3.8f, 0.08f, 0.52f, 1f) : new Color(3.6f, 1.05f, 0.10f, 1f);
            var cEdge = savage ? new Color(2.2f, 0.02f, 0.30f, 1f) : new Color(2.1f, 0.18f, 0.06f, 1f);

            // Alpha-blended crimson/gold silhouette ring backing so ChargeEnd1 pops boldly in daylight!
            for (int pass = 0; pass < 2; pass++)
            {
                var ring = RentLeiHengElem(lhQuadMesh, pass == 0 ? lhRingAlphaMat : lhRingAddMat);
                ring.Kind = LeiHengElemKind.ChargeRing;
                ring.ClockUnitId = clockUnitId;
                ring.Billboard = true;
                ring.Follow = follow;
                ring.FollowLocalOffset = localOffset;
                ring.Position = follow != null ? follow.TransformPoint(localOffset) : worldPos;
                ring.Duration = duration;
                ring.StartScale = startSc * (pass == 0 ? 1.04f : 1.0f);
                ring.EndScale   = endSc * (pass == 0 ? 1.04f : 1.0f);
                ring.RingStart = rStart;
                ring.RingEnd   = rEnd;
                ring.CoreColor = cCore;
                ring.MidColor  = cMid;
                ring.EdgeColor = cEdge;
                ring.BaseIntensity = pass == 0 ? 1.2f : 2.1f;
                ring.NoiseTex = LoadLeiHengTex("fx_t_noise_18");
                ring.DissolveTex = LoadLeiHengTex("fx_t_noise_31_hw");
                ring.WarpStrength = 0.08f;
                ring.NoiseParams = new Vector4(1.4f, 1.8f, 1.2f, -1.6f);
            }
        }

        /// <summary>
        /// Authentic Limbus SKL1_1_Ground1 / SKL4_Ground1 crimson-magenta cracked earth crater + 3D skyward flame-petal crown + shockwave!
        /// </summary>
        internal void SpawnLeiHengGroundEruption(
            int clockUnitId,
            Vector3 worldPos,
            float radiusMeters,
            LeiHengAmmoKind ammo,
            bool heavy = false,
            float outerWaveRadiusMeters = 0f)
        {
            EnsureSharedLeiHengVfxAssets();
            GetLeiHengPalette(ammo, out var core, out var mid, out var edge, out var dark);
            // Push crater magenta-crimson on Savage/heavy just like SKL4_Ground1!
            Color craterCore = ammo == LeiHengAmmoKind.Savage || heavy ? new Color(4.6f, 1.55f, 2.3f, 1f) : core;
            Color craterMid  = ammo == LeiHengAmmoKind.Savage || heavy ? new Color(3.5f, 0.10f, 0.48f, 1f) : mid;
            Color craterEdge = ammo == LeiHengAmmoKind.Savage || heavy ? new Color(2.1f, 0.03f, 0.30f, 1f) : edge;

            float groundY = WorldScale.GroundY(worldPos.x, worldPos.z);
            Vector3 gPos = new Vector3(worldPos.x, groundY, worldPos.z);
            Quaternion randYaw = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
            float craterDur = heavy ? 2.15f : 1.45f;
            float craterDiam = radiusMeters * 2.05f;

            // 1. Charred black ground crater + fracture lines (alpha pass)
            var cDark = RentLeiHengElem(lhGroundQuadMesh, lhCraterDarkMat);
            cDark.Kind = LeiHengElemKind.GroundCrater;
            cDark.ClockUnitId = clockUnitId;
            cDark.Duration = craterDur;
            cDark.Position = gPos;
            cDark.Rotation = randYaw;
            cDark.StartScale = Vector3.one * (craterDiam * 0.72f);
            cDark.EndScale = Vector3.one * craterDiam;
            cDark.PeakScaleT = 0.08f;
            cDark.PeakScaleMult = 1.02f;
            cDark.EdgeColor = craterEdge;
            cDark.BaseIntensity = 1f;
            cDark.BaseAlpha = 0.92f;
            cDark.MainTex = LoadLeiHengTex("Fx_T_Shape_Crack_03");
            cDark.SecondaryTex = LoadLeiHengTex("Fx_T_Shape_Crack_03_Color");
            cDark.NoiseTex = LoadLeiHengTex("fx_t_noise_18");

            // 2. Molten glowing crimson-magenta fissures (additive pass)
            var cGlow = RentLeiHengElem(lhGroundQuadMesh, lhCraterGlowMat);
            cGlow.Kind = LeiHengElemKind.GroundCrater;
            cGlow.ClockUnitId = clockUnitId;
            cGlow.Duration = craterDur * 0.95f;
            cGlow.Position = gPos + Vector3.up * 0.015f;
            cGlow.Rotation = randYaw;
            cGlow.StartScale = Vector3.one * (craterDiam * 0.72f);
            cGlow.EndScale = Vector3.one * craterDiam;
            cGlow.CoreColor = craterCore;
            cGlow.MidColor = craterMid;
            cGlow.EdgeColor = craterEdge;
            cGlow.BaseIntensity = heavy ? 2.1f : 1.65f;
            cGlow.MainTex = LoadLeiHengTex("Fx_T_Shape_Crack_03");
            cGlow.SecondaryTex = LoadLeiHengTex("Fx_T_Shape_Crack_03_Color");
            cGlow.NoiseTex = LoadLeiHengTex("fx_t_noise_20_hw");

            // 3. 3D Jagged Skyward Flame-Petal Eruption Crown (2 layered crowns!)
            int crowns = heavy ? 2 : 1;
            for (int c = 0; c < crowns; c++)
            {
                var crown = RentLeiHengElem(lhFlameCrownMesh, lhFireAddMat);
                crown.Kind = LeiHengElemKind.FlameCrown;
                crown.ClockUnitId = clockUnitId;
                crown.Duration = (heavy ? 0.52f : 0.38f) + c * 0.12f;
                crown.Position = gPos + Vector3.up * 0.04f;
                crown.Rotation = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
                float crR = radiusMeters * (c == 0 ? 0.95f : 0.65f);
                float crH = radiusMeters * (heavy ? (c == 0 ? 1.15f : 1.65f) : 0.85f);
                crown.StartScale = new Vector3(crR * 0.45f, crH * 0.25f, crR * 0.45f);
                crown.EndScale   = new Vector3(crR * 1.18f, crH * 1.12f, crR * 1.18f);
                crown.PeakScaleT = 0.22f;
                crown.PeakScaleMult = 1.15f;
                crown.CoreColor = craterCore;
                crown.MidColor = craterMid;
                crown.EdgeColor = craterEdge;
                crown.BaseIntensity = heavy ? 1.95f : 1.55f;
                crown.MainTex = LoadLeiHengTex(PickLhFireSprite());
                crown.NoiseTex = LoadLeiHengTex("fx_t_noise_20_hw");
                crown.DissolveTex = LoadLeiHengTex("fx_t_noise_31_hw");
                crown.NoiseParams = new Vector4(2.2f, 1.5f, 0.2f, -2.6f);
            }

            // 4. Expanding ground shockwave ring (and outer BlastOuterRadius wave if > 0!)
            float waveRadius = outerWaveRadiusMeters > 0.1f ? outerWaveRadiusMeters : radiusMeters * 1.18f;
            var wave = RentLeiHengElem(lhGroundQuadMesh, lhRingAddMat);
            wave.Kind = LeiHengElemKind.SonicRing;
            wave.ClockUnitId = clockUnitId;
            wave.Duration = outerWaveRadiusMeters > 0.1f ? 0.46f : 0.34f;
            wave.Position = gPos + Vector3.up * 0.06f;
            wave.Rotation = Quaternion.identity;
            wave.StartScale = Vector3.one * (radiusMeters * 0.6f);
            wave.EndScale = Vector3.one * (waveRadius * 2.1f);
            wave.RingStart = new Vector4(0.42f, 0.12f, 0.0f, 0.32f);
            wave.RingEnd   = new Vector4(0.94f, 0.028f, 0.88f, 0.0f);
            wave.CoreColor = craterCore;
            wave.MidColor = craterMid;
            wave.EdgeColor = craterEdge;
            wave.BaseIntensity = heavy ? 2.0f : 1.55f;
            wave.NoiseTex = LoadLeiHengTex("fx_t_noise_12");
            wave.DissolveTex = LoadLeiHengTex("fx_t_noise_15_hw");

            // 5. Billowing crimson-charcoal ground dust & embers
            int puffs = heavy ? 6 : 4;
            for (int i = 0; i < puffs; i++)
            {
                float a = (i / (float)puffs) * Mathf.PI * 2f + Random.Range(-0.25f, 0.25f);
                Vector3 outDir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                var sm = RentLeiHengElem(lhQuadMesh, lhSmokeAlphaMat);
                sm.Kind = LeiHengElemKind.FireBillboard;
                sm.ClockUnitId = clockUnitId;
                sm.Billboard = true;
                sm.Duration = Random.Range(0.55f, 0.95f);
                sm.Position = gPos + outDir * (radiusMeters * 0.38f) + Vector3.up * 0.35f;
                sm.Velocity = outDir * Random.Range(2.2f, 4.8f) + Vector3.up * Random.Range(1.2f, 3.0f);
                sm.Drag = 3.2f;
                sm.SpinEuler = new Vector3(0f, 0f, Random.Range(-65f, 65f));
                float sz = radiusMeters * Random.Range(0.45f, 0.78f);
                sm.StartScale = Vector3.one * (sz * 0.5f);
                sm.EndScale = Vector3.one * (sz * 1.55f);
                sm.CoreColor = new Color(0.55f, 0.08f, 0.18f, 0.82f);
                sm.MidColor = new Color(0.24f, 0.03f, 0.08f, 0.80f);
                sm.EdgeColor = dark;
                sm.BaseIntensity = 0.9f;
                sm.BaseAlpha = 0.72f;
                sm.MainTex = LoadLeiHengTex(i % 2 == 0 ? "Fx_T_Shape_Smoke_01_hw" : "Fx_T_Shape_Smoke1");
                sm.NoiseTex = LoadLeiHengTex("fx_t_noise_20_hw");
                sm.DissolveTex = LoadLeiHengTex("fx_t_noise_31_hw");
            }

            // 6. Skyward molten sparks
            int sparks = heavy ? 16 : 9;
            for (int i = 0; i < sparks; i++)
            {
                float a = Random.Range(0f, Mathf.PI * 2f);
                Vector3 dir = new Vector3(Mathf.Cos(a) * Random.Range(0.35f, 1f), Random.Range(0.75f, 1.85f), Mathf.Sin(a) * Random.Range(0.35f, 1f)).normalized;
                var sp = RentLeiHengElem(lhQuadMesh, lhSpriteAddMat);
                sp.Kind = LeiHengElemKind.Spark;
                sp.ClockUnitId = clockUnitId;
                sp.Duration = Random.Range(0.35f, 0.72f);
                sp.Position = gPos + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * (radiusMeters * Random.Range(0.1f, 0.55f)) + Vector3.up * 0.25f;
                sp.Velocity = dir * Random.Range(4.8f, 11.5f);
                sp.Drag = 2.4f;
                sp.Gravity = 11.5f;
                sp.StartScale = new Vector3(0.065f, Random.Range(0.32f, 0.65f), 1f);
                sp.EndScale = new Vector3(0.02f, 0.06f, 1f);
                sp.CoreColor = core;
                sp.MidColor = craterMid;
                sp.EdgeColor = craterEdge;
                sp.BaseIntensity = 1.85f;
                sp.MainTex = LoadLeiHengTex("Fx_T_Shape_Dot_01_hw");
            }

            Color lCol = ammo == LeiHengAmmoKind.Savage || heavy ? new Color(1.0f, 0.16f, 0.36f) : new Color(1.0f, 0.52f, 0.14f);
            SpawnLeiHengFlashLight(clockUnitId, gPos + Vector3.up * 1.1f, lCol, heavy ? 11.5f : 6.8f, radiusMeters * 3.4f, heavy ? 0.38f : 0.24f);
        }

        /// <summary>
        /// Authentic Limbus FX_Mon_Cp8_NH_UnAttack1 (starburst) & UnAttack2 (directional lance flash) + WeaponDropWave sparks!
        /// </summary>
        internal void SpawnLeiHengImpactSparks(
            int clockUnitId,
            Vector3 hitPos,
            Vector3 hitDir,
            LeiHengAmmoKind ammo,
            float scale = 1.0f,
            bool lanceFlash = false)
        {
            EnsureSharedLeiHengVfxAssets();
            GetLeiHengPalette(ammo, out var core, out var mid, out var edge, out _);

            // 1. Central golden-white starburst flash (UnAttack1)
            var star = RentLeiHengElem(lhQuadMesh, lhFireAddMat);
            star.Kind = LeiHengElemKind.FireBillboard;
            star.ClockUnitId = clockUnitId;
            star.Billboard = true;
            star.Duration = 0.22f;
            star.Position = hitPos;
            star.StartScale = Vector3.one * (0.45f * scale);
            star.EndScale = Vector3.one * (1.55f * scale);
            star.CoreColor = new Color(4.6f, 4.1f, 2.5f, 1f);
            star.MidColor = mid;
            star.EdgeColor = edge;
            star.BaseIntensity = 1.75f;
            star.MainTex = LoadLeiHengTex("Fx_T_Shape_Impact_02");
            star.NoiseTex = LoadLeiHengTex("fx_t_noise_18");
            star.DissolveTex = LoadLeiHengTex("fx_t_noise_31_hw");

            // 2. Optional directional UnAttack2 slash-lance streak (razor-pointed tips!)
            if (lanceFlash)
            {
                Vector3 dir = hitDir.sqrMagnitude > 1e-4f ? hitDir.normalized : Vector3.forward;
                var lance = RentLeiHengElem(lhQuadMesh, lhFireAddMat);
                lance.Kind = LeiHengElemKind.AlignedQuad;
                lance.ClockUnitId = clockUnitId;
                lance.Duration = 0.20f;
                lance.Position = hitPos;
                lance.Rotation = SafeLookRot(dir) * Quaternion.Euler(Random.Range(-22f, 22f), 90f, Random.Range(-18f, 18f));
                lance.StartScale = new Vector3(1.55f * scale, 0.55f * scale, 1f);
                lance.EndScale   = new Vector3(3.15f * scale, 0.22f * scale, 1f);
                lance.CoreColor = new Color(4.8f, 4.2f, 2.2f, 1f);
                lance.MidColor = mid;
                lance.EdgeColor = edge;
                lance.BaseIntensity = 1.95f;
                lance.MainTex = LoadLeiHengTex("Fx_T_Shape_Slash_09_hw");
                lance.NoiseTex = LoadLeiHengTex("fx_t_noise_16_hw");
                lance.DissolveTex = LoadLeiHengTex("fx_t_noise_15_hw");
            }

            // 3. Diagonal WeaponDropWave spark spray
            Vector3 fwd = hitDir.sqrMagnitude > 1e-4f ? hitDir.normalized : Vector3.forward;
            int cnt = ammo == LeiHengAmmoKind.Savage ? 9 : 6;
            for (int i = 0; i < cnt; i++)
            {
                Vector3 vDir = (fwd * 0.65f + Random.insideUnitSphere * 0.85f).normalized;
                var sp = RentLeiHengElem(lhQuadMesh, lhSpriteAddMat);
                sp.Kind = LeiHengElemKind.Spark;
                sp.ClockUnitId = clockUnitId;
                sp.Duration = Random.Range(0.18f, 0.36f);
                sp.Position = hitPos;
                sp.Velocity = vDir * Random.Range(4.5f, 10.5f) * scale;
                sp.Drag = 4.5f;
                sp.Gravity = 5.0f;
                sp.StartScale = new Vector3(0.055f, Random.Range(0.28f, 0.56f) * scale, 1f);
                sp.EndScale = new Vector3(0.015f, 0.05f, 1f);
                sp.CoreColor = new Color(4.6f, 3.8f, 1.8f, 1f);
                sp.MidColor = mid;
                sp.EdgeColor = edge;
                sp.BaseIntensity = 1.85f;
                sp.MainTex = LoadLeiHengTex("Fx_T_Shape_Dot_01_hw");
            }
        }

        /// <summary>
        /// Authentic Limbus Move / MoveBack / Wind dash launch burst: vertical crimson sonic ring + ground wind ribbons!
        /// </summary>
        internal void SpawnLeiHengDashLaunch(
            int clockUnitId,
            Vector3 origin,
            Vector3 dashDir,
            LeiHengAmmoKind ammo,
            float scale = 1.0f,
            bool evadeBack = false)
        {
            EnsureSharedLeiHengVfxAssets();
            Vector3 dir = dashDir.sqrMagnitude > 1e-5f ? dashDir.normalized : Vector3.forward;
            Quaternion look = Quaternion.LookRotation(dir, Vector3.up);
            GetLeiHengPalette(ammo == LeiHengAmmoKind.None ? LeiHengAmmoKind.Tigermark : ammo, out var core, out var mid, out var edge, out _);

            // Vertical crimson launch shock-ring left behind at takeoff point (exact Move f11..f15!)
            var ring = RentLeiHengElem(lhQuadMesh, lhRingAddMat);
            ring.Kind = LeiHengElemKind.SonicRing;
            ring.ClockUnitId = clockUnitId;
            ring.Duration = 0.32f;
            ring.Position = origin + Vector3.up * 0.95f - dir * 0.15f;
            ring.Rotation = look;
            ring.StartScale = Vector3.one * (0.75f * scale);
            ring.EndScale = Vector3.one * (2.15f * scale);
            ring.RingStart = new Vector4(0.48f, 0.10f, 0.0f, 0.12f);
            ring.RingEnd   = new Vector4(0.92f, 0.025f, 0.85f, 0.0f);
            ring.CoreColor = evadeBack ? new Color(3.2f, 0.65f, 0.85f, 1f) : core;
            ring.MidColor = mid;
            ring.EdgeColor = edge;
            ring.BaseIntensity = 1.45f;
            ring.NoiseTex = LoadLeiHengTex("fx_t_noise_12");
            ring.DissolveTex = LoadLeiHengTex("fx_t_noise_15_hw");

            SpawnLeiHengWindStreaks(clockUnitId, origin, dir, ammo == LeiHengAmmoKind.None ? LeiHengAmmoKind.Tigermark : ammo, count: 4, scale: scale);
        }

        /// <summary>
        /// Authentic Limbus Wind ground-skimming crimson speed ribbons!
        /// </summary>
        internal void SpawnLeiHengWindStreaks(int clockUnitId, Vector3 origin, Vector3 dir, LeiHengAmmoKind ammo, int count = 4, float scale = 1f)
        {
            EnsureSharedLeiHengVfxAssets();
            Vector3 fwd = dir.sqrMagnitude > 1e-5f ? new Vector3(dir.x, 0f, dir.z).normalized : Vector3.forward;
            Vector3 right = new Vector3(-fwd.z, 0f, fwd.x);
            GetLeiHengPalette(ammo, out var core, out var mid, out var edge, out _);

            for (int i = 0; i < count; i++)
            {
                float sideOff = Random.Range(-0.85f, 0.85f) * scale;
                float hOff = Random.Range(0.10f, 0.65f) * scale;
                var w = RentLeiHengElem(lhQuadMesh, lhFireAddMat);
                w.Kind = LeiHengElemKind.AlignedQuad;
                w.ClockUnitId = clockUnitId;
                w.Duration = Random.Range(0.22f, 0.36f);
                w.Position = origin + right * sideOff + Vector3.up * hOff;
                w.Velocity = fwd * Random.Range(2.5f, 6.0f) * scale;
                w.Drag = 4.0f;
                w.Rotation = Quaternion.LookRotation(Vector3.up, fwd) * Quaternion.Euler(0f, 0f, Random.Range(-14f, 14f));
                w.StartScale = new Vector3(0.42f * scale, 1.15f * scale, 1f);
                w.EndScale   = new Vector3(0.22f * scale, 2.65f * scale, 1f);
                w.CoreColor = core;
                w.MidColor = mid;
                w.EdgeColor = edge;
                w.BaseIntensity = 1.25f;
                w.MainTex = LoadLeiHengTex(i % 2 == 0 ? "Fx_T_Shape_Ground_Wind_01" : "Fx_T_Shape_Slash_09_hw");
                w.NoiseTex = LoadLeiHengTex("fx_t_noise_16_hw");
                w.DissolveTex = LoadLeiHengTex("fx_t_noise_15_hw");
            }
        }

        /// <summary>
        /// Authentic Limbus FX_Mon_Cp8_NH_BCase: ballistic tumbling red-gold Tigermark shell casings (eff.png) + chamber sparks!
        /// </summary>
        internal void SpawnLeiHengShellEject(int clockUnitId, Vector3 origin, Vector3 ejectDir, Vector3 upHint, int count = 5, bool savage = false)
        {
            EnsureSharedLeiHengVfxAssets();
            Vector3 side = ejectDir.sqrMagnitude > 1e-5f ? ejectDir.normalized : Vector3.right;
            var shellTex = LoadLeiHengTex("eff");
            for (int i = 0; i < count; i++)
            {
                var sh = RentLeiHengElem(lhQuadMesh, lhSpriteAlphaMat);
                sh.Kind = LeiHengElemKind.ShellCasing;
                sh.ClockUnitId = clockUnitId;
                sh.GroundBounce = true;
                sh.Duration = Random.Range(0.95f, 1.35f);
                sh.Position = origin + Random.insideUnitSphere * 0.06f;
                sh.Velocity = side * Random.Range(1.2f, 2.6f) + upHint * Random.Range(1.8f, 3.2f) + Random.insideUnitSphere * 0.55f;
                sh.Gravity = 13.5f;
                sh.Drag = 0.6f;
                sh.Rotation = Quaternion.Euler(Random.Range(0f, 360f), Random.Range(0f, 360f), Random.Range(0f, 360f));
                sh.SpinEuler = new Vector3(Random.Range(-540f, 540f), Random.Range(-540f, 540f), Random.Range(-720f, 720f));
                sh.StartScale = new Vector3(0.16f, 0.085f, 1f);
                sh.EndScale   = new Vector3(0.16f, 0.085f, 1f);
                sh.CoreColor = savage ? new Color(1.75f, 0.82f, 0.82f, 1f) : new Color(1.55f, 1.38f, 1.05f, 1f);
                sh.BaseIntensity = 1.35f;
                sh.UseLumaAlpha = false;
                sh.MainTex = shellTex;
            }
            // Tiny golden chamber ejection sparks
            for (int k = 0; k < count + 2; k++)
            {
                var sp = RentLeiHengElem(lhQuadMesh, lhSpriteAddMat);
                sp.Kind = LeiHengElemKind.Spark;
                sp.ClockUnitId = clockUnitId;
                sp.Duration = Random.Range(0.18f, 0.34f);
                sp.Position = origin;
                sp.Velocity = side * Random.Range(1.8f, 4.2f) + Vector3.up * Random.Range(1.0f, 2.8f) + Random.insideUnitSphere * 0.8f;
                sp.Drag = 3.5f;
                sp.Gravity = 8.0f;
                sp.StartScale = new Vector3(0.035f, 0.16f, 1f);
                sp.EndScale = new Vector3(0.01f, 0.03f, 1f);
                sp.CoreColor = savage ? new Color(4.5f, 0.9f, 1.2f, 1f) : new Color(4.5f, 3.4f, 1.3f, 1f);
                sp.EdgeColor = new Color(2.8f, 0.25f, 0.12f, 1f);
                sp.BaseIntensity = 1.6f;
                sp.MainTex = LoadLeiHengTex("Fx_T_Shape_Dot_01_hw");
            }
        }

        /// <summary>
        /// Floating burning oracle-bone calligraphy glyphs (Fx_T_Shape_BlacHand_Mao_Text) rising out of Savage/G-Combo impacts!
        /// </summary>
        internal void SpawnLeiHengGlyphBurst(int clockUnitId, Vector3 center, LeiHengAmmoKind ammo, int count = 3, float radius = 1.2f)
        {
            EnsureSharedLeiHengVfxAssets();
            GetLeiHengPalette(ammo == LeiHengAmmoKind.None ? LeiHengAmmoKind.Savage : ammo, out var core, out var mid, out var edge, out _);
            var glyphTex = LoadLeiHengTex("Fx_T_Shape_BlacHand_Mao_Text");
            for (int i = 0; i < count; i++)
            {
                float a = (i / (float)count) * Mathf.PI * 2f + Random.Range(-0.4f, 0.4f);
                var g = RentLeiHengElem(lhQuadMesh, lhSpriteAddMat);
                g.Kind = LeiHengElemKind.GlyphFloat;
                g.ClockUnitId = clockUnitId;
                g.Billboard = true;
                g.Duration = Random.Range(0.45f, 0.72f);
                g.Position = center + new Vector3(Mathf.Cos(a) * radius * 0.55f, Random.Range(0.45f, 1.25f), Mathf.Sin(a) * radius * 0.55f);
                g.Velocity = new Vector3(Mathf.Cos(a) * 0.8f, Random.Range(1.2f, 2.2f), Mathf.Sin(a) * 0.8f);
                g.Drag = 2.0f;
                g.StartScale = new Vector3(0.65f, 0.44f, 1f);
                g.EndScale   = new Vector3(0.95f, 0.64f, 1f);
                g.CoreColor = core;
                g.EdgeColor = edge;
                g.BaseIntensity = 1.45f;
                g.MainTex = glyphTex;
            }
        }
    }
}
