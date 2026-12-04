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

        static Quaternion SafeLookRot(Vector3 dir)
        {
            Vector3 d = dir.sqrMagnitude > 1e-5f ? dir.normalized : Vector3.forward;
            Vector3 up = Mathf.Abs(Vector3.Dot(d, Vector3.up)) > 0.98f ? Vector3.forward : Vector3.up;
            return Quaternion.LookRotation(d, up);
        }

        void SpawnLhSpark(int clockUnitId, Vector3 pos, Vector3 vel, float duration, float drag, float gravity,
            Vector3 startScale, Vector3 endScale, Color core, Color mid, Color edge, float intensity)
        {
            var sp = RentLeiHengElem(lhQuadMesh, lhSpriteAddMat);
            sp.Kind = LeiHengElemKind.Spark;
            sp.ClockUnitId = clockUnitId;
            sp.Duration = duration;
            sp.Position = pos;
            sp.Velocity = vel;
            sp.Drag = drag;
            sp.Gravity = gravity;
            sp.StartScale = startScale;
            sp.EndScale = endScale;
            sp.CoreColor = core;
            sp.MidColor = mid;
            sp.EdgeColor = edge;
            sp.BaseIntensity = intensity;
            sp.MainTex = LoadLeiHengTex("Fx_T_Shape_Dot_01_hw");
        }

        void SpawnLhSmokePuff(int clockUnitId, Vector3 pos, Vector3 vel, float duration, float drag, float spinDeg,
            float startSize, float endSize, Color core, Color mid, Color edge, float intensity, float alpha, bool altTex)
        {
            var sm = RentLeiHengElem(lhQuadMesh, lhSmokeAlphaMat);
            sm.Kind = LeiHengElemKind.FireBillboard;
            sm.ClockUnitId = clockUnitId;
            sm.Billboard = true;
            sm.Duration = duration;
            sm.Position = pos;
            sm.Velocity = vel;
            sm.Drag = drag;
            sm.SpinEuler = new Vector3(0f, 0f, spinDeg);
            sm.StartScale = Vector3.one * startSize;
            sm.EndScale = Vector3.one * endSize;
            sm.CoreColor = core;
            sm.MidColor = mid;
            sm.EdgeColor = edge;
            sm.BaseIntensity = intensity;
            sm.BaseAlpha = alpha;
            sm.MainTex = LoadLeiHengTex(altTex ? "Fx_T_Shape_Smoke1" : "Fx_T_Shape_Smoke_01_hw");
            sm.NoiseTex = LoadLeiHengTex("fx_t_noise_20_hw");
            sm.DissolveTex = LoadLeiHengTex("fx_t_noise_31_hw");
        }

        LeiHengWorldElem SpawnLhRing(Mesh mesh, Material mat, LeiHengElemKind kind, int clockUnitId, float duration,
            Vector3 pos, Quaternion rot, Vector3 startScale, Vector3 endScale, Vector4 ringStart, Vector4 ringEnd,
            Color core, Color mid, Color edge, float intensity, string noiseTex = "fx_t_noise_12", string dissTex = "fx_t_noise_15_hw")
        {
            var r = RentLeiHengElem(mesh, mat);
            r.Kind = kind; r.ClockUnitId = clockUnitId; r.Duration = duration;
            r.Position = pos; r.Rotation = rot; r.StartScale = startScale; r.EndScale = endScale;
            r.RingStart = ringStart; r.RingEnd = ringEnd;
            r.CoreColor = core; r.MidColor = mid; r.EdgeColor = edge; r.BaseIntensity = intensity;
            r.NoiseTex = LoadLeiHengTex(noiseTex); r.DissolveTex = LoadLeiHengTex(dissTex);
            return r;
        }

        LeiHengWorldElem SpawnLhSlashLayer(Mesh mesh, Material mat, int clockUnitId, float duration, Vector3 pos, Quaternion rot,
            Vector3 startScale, Vector3 endScale, float yawRate, Color core, Color mid, Color edge, Color dark,
            float intensity, float glyphIntensity, Texture2D shapeTex, Texture2D noiseTex, Texture2D dissTex, Texture2D glyphTex)
        {
            var el = RentLeiHengElem(mesh, mat);
            el.Kind = LeiHengElemKind.SlashArc; el.ClockUnitId = clockUnitId; el.Duration = duration;
            el.Position = pos; el.Rotation = rot; el.StartScale = startScale; el.EndScale = endScale;
            el.YawSpeedDeg = yawRate; el.CoreColor = core; el.MidColor = mid; el.EdgeColor = edge; el.DarkColor = dark;
            el.BaseIntensity = intensity; el.GlyphIntensity = glyphIntensity;
            el.MainTex = shapeTex; el.NoiseTex = noiseTex; el.DissolveTex = dissTex; el.GlyphTex = glyphTex;
            return el;
        }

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

            Mesh arcMesh = sweepDeg >= 185f ? lhSlash210Mesh : lhSlash160Mesh;
            float leadYaw = yawOffsetDeg != 0f ? yawOffsetDeg : (flipDir ? 10f : -10f);
            Quaternion slashRot = orient * Quaternion.Euler(pitchDeg, 0f, rollDeg) * Quaternion.Euler(0f, leadYaw, 0f);
            var shapeTex = LoadLeiHengTex("Fx_T_Shape_Slash_16");
            var noiseTex = LoadLeiHengTex("fx_t_noise_18");
            var dissTex = LoadLeiHengTex("fx_t_noise_15_hw");
            var glyphTex = withGlyphs && ammo != LeiHengAmmoKind.None
                ? LoadLeiHengTex("Fx_T_Shape_BlacHand_Mao_Text")
                : Texture2D.blackTexture;

            float xSign = flipDir ? -1f : 1f;
            var startSc = new Vector3(radiusMeters * 0.90f * xSign, radiusMeters * 0.90f, radiusMeters * 0.90f);
            var endSc = new Vector3(radiusMeters * 1.12f * xSign, radiusMeters * 1.08f, radiusMeters * 1.12f);
            float yawRate = flipDir ? -55f : 55f;

            // Layer 0: Dark crimson soot silhouette backing (contrast on bright Fuyuki streets).
            SpawnLhSlashLayer(arcMesh, lhSlashDarkMat, clockUnitId, duration * 1.12f, origin, slashRot,
                startSc * 1.03f, endSc * 1.06f, yawRate * 0.85f, core, mid, edge, dark, 1f,
                withGlyphs && ammo != LeiHengAmmoKind.None ? 0.9f : 0f, shapeTex, noiseTex, dissTex, glyphTex);

            // Layer 1: Blazing additive HDR cutting crescent + subtle crimson-gold calligraphy glints.
            float glowIntensity = intensity * (ammo == LeiHengAmmoKind.Savage ? 1.35f : ammo == LeiHengAmmoKind.Tigermark ? 1.18f : 0.92f);
            float glowGlyph = withGlyphs ? (ammo == LeiHengAmmoKind.Savage ? 0.65f : ammo == LeiHengAmmoKind.Tigermark ? 0.40f : 0f) : 0f;
            SpawnLhSlashLayer(arcMesh, lhSlashAddMat, clockUnitId, duration, origin + Vector3.up * 0.015f, slashRot,
                startSc, endSc, yawRate, core, mid, edge, dark, glowIntensity, glowGlyph, shapeTex, noiseTex, dissTex, glyphTex);

            // Layer 2: Trailing hot embers radiating outward along the slash arc.
            int sparkCount = ammo == LeiHengAmmoKind.Savage ? 10 : ammo == LeiHengAmmoKind.Tigermark ? 7 : 4;
            float halfRad = Mathf.Min(180f, sweepDeg * 0.5f) * Mathf.Deg2Rad;
            for (int i = 0; i < sparkCount; i++)
            {
                float ang = Mathf.Lerp(-halfRad, halfRad, (i + 0.5f) / sparkCount) + Random.Range(-0.14f, 0.14f);
                Vector3 localDir = new Vector3(Mathf.Sin(ang) * xSign, Random.Range(-0.15f, 0.25f), Mathf.Cos(ang)).normalized;
                Vector3 worldDir = slashRot * localDir;
                SpawnLhSpark(clockUnitId,
                    origin + worldDir * (radiusMeters * Random.Range(0.55f, 0.98f)),
                    worldDir * Random.Range(3.2f, 7.2f) + Vector3.up * Random.Range(0.8f, 2.6f),
                    Random.Range(0.22f, 0.42f), 4.2f, 3.5f,
                    new Vector3(0.06f, Random.Range(0.28f, 0.52f), 1f), new Vector3(0.02f, 0.06f, 1f),
                    core, mid, edge, 1.6f);
            }
        }

        /// <summary>
        /// Authentic Limbus FX_Mon_Cp8_NH_GunBurstMain / SKL5_StartBurst propellant cannon discharge:
        /// 3D directional flame plume + dark soot cloud + expanding perpendicular crimson sonic shock-ring + molten sparks + flash light!
        /// </summary>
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

            // 1. Directional 3D propellant fire jet cone.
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

            // 2. Blazing muzzle fireball billows.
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

            // 3. Expanding perpendicular crimson sonic shock-ring.
            int ringCount = heavy ? 2 : 1;
            Color ringCore = ammo == LeiHengAmmoKind.Savage ? new Color(4.2f, 0.75f, 1.15f, 1f) : core;
            for (int r = 0; r < ringCount; r++)
            {
                float rSize = (heavy ? 2.25f : 1.55f) * scale * (1f + r * 0.22f);
                for (int pass = 0; pass < 2; pass++)
                {
                    var ring = SpawnLhRing(lhQuadMesh, pass == 0 ? lhRingAlphaMat : lhRingAddMat, LeiHengElemKind.SonicRing,
                        clockUnitId, (heavy ? 0.42f : 0.32f) + r * 0.08f, origin + dir * ((0.35f + r * 0.42f) * scale),
                        look, Vector3.one * (rSize * 0.42f), Vector3.one * rSize,
                        new Vector4(0.55f, 0.12f, 0.0f, 0.22f), new Vector4(0.90f, 0.032f, 0.85f, 0.0f),
                        ringCore, mid, edge, pass == 0 ? 1.15f : (heavy ? 2.05f : 1.65f));
                    ring.Velocity = dir * (1.8f + r * 1.4f) * scale;
                    ring.Drag = 3.2f;
                }
            }

            // 4. Dark gunpowder soot cloud.
            int smokeCount = heavy ? 3 : 2;
            var smokeCore = new Color(0.28f, 0.07f, 0.06f, 0.85f);
            var smokeMid = new Color(0.14f, 0.04f, 0.04f, 0.85f);
            for (int s = 0; s < smokeCount; s++)
            {
                float sz = Random.Range(0.85f, 1.40f) * scale * (heavy ? 1.25f : 1f);
                SpawnLhSmokePuff(clockUnitId,
                    origin + dir * (0.35f + s * 0.32f) * scale + Random.insideUnitSphere * (0.20f * scale),
                    dir * Random.Range(1.4f, 3.2f) * scale + Vector3.up * Random.Range(0.5f, 1.3f),
                    Random.Range(0.42f, 0.68f), 3.6f, Random.Range(-70f, 70f),
                    sz * 0.5f, sz * 1.65f, smokeCore, smokeMid, dark, 0.85f, 0.78f, altTex: s % 2 != 0);
            }

            // 5. Molten propellant spark spray.
            int sparks = heavy ? 12 : 6;
            for (int k = 0; k < sparks; k++)
            {
                Vector3 spread = (dir + Random.insideUnitSphere * 0.55f).normalized;
                SpawnLhSpark(clockUnitId,
                    origin + spread * (0.12f * scale),
                    spread * Random.Range(5.5f, 12.0f) * scale + Vector3.up * Random.Range(0.4f, 2.2f),
                    Random.Range(0.20f, 0.45f), 3.8f, 6.5f,
                    new Vector3(0.055f, Random.Range(0.25f, 0.50f) * scale, 1f), new Vector3(0.015f, 0.05f, 1f),
                    core, mid, edge, 1.75f);
            }

            // 6. Dynamic URP point-light flash.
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
            var endSc = Vector3.one * (contract ? sz * 0.32f : sz * 1.35f);
            var rStart = contract ? new Vector4(0.84f, 0.085f, 0.0f, 0.28f) : new Vector4(0.46f, 0.11f, 0.0f, 0.68f);
            var rEnd = contract ? new Vector4(0.28f, 0.13f, 0.12f, 0.88f) : new Vector4(0.92f, 0.038f, 0.92f, 0.0f);
            var cCore = savage ? new Color(4.6f, 1.2f, 2.2f, 1f) : new Color(4.6f, 3.7f, 1.8f, 1f);
            var cMid = savage ? new Color(3.8f, 0.08f, 0.52f, 1f) : new Color(3.6f, 1.05f, 0.10f, 1f);
            var cEdge = savage ? new Color(2.2f, 0.02f, 0.30f, 1f) : new Color(2.1f, 0.18f, 0.06f, 1f);

            for (int pass = 0; pass < 2; pass++)
            {
                float pm = pass == 0 ? 1.04f : 1.0f;
                var ring = SpawnLhRing(lhQuadMesh, pass == 0 ? lhRingAlphaMat : lhRingAddMat, LeiHengElemKind.ChargeRing,
                    clockUnitId, duration, follow != null ? follow.TransformPoint(localOffset) : worldPos, Quaternion.identity,
                    startSc * pm, endSc * pm, rStart, rEnd, cCore, cMid, cEdge, pass == 0 ? 1.2f : 2.1f,
                    "fx_t_noise_18", "fx_t_noise_31_hw");
                ring.Billboard = true;
                ring.Follow = follow;
                ring.FollowLocalOffset = localOffset;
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
            bool crimsonCrater = ammo == LeiHengAmmoKind.Savage || heavy;
            Color craterCore = crimsonCrater ? new Color(4.6f, 1.55f, 2.3f, 1f) : core;
            Color craterMid = crimsonCrater ? new Color(3.5f, 0.10f, 0.48f, 1f) : mid;
            Color craterEdge = crimsonCrater ? new Color(2.1f, 0.03f, 0.30f, 1f) : edge;

            // Callers pass grounded worldPos (WorldScale.ToWorld already sampled GroundY).
            Vector3 gPos = worldPos;
            Quaternion randYaw = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
            float craterDur = heavy ? 2.15f : 1.45f;
            float craterDiam = radiusMeters * 2.05f;
            var crackTex = LoadLeiHengTex("Fx_T_Shape_Crack_03");
            var crackColorTex = LoadLeiHengTex("Fx_T_Shape_Crack_03_Color");

            // 1. Charred black ground crater + fracture lines (alpha pass).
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
            cDark.MainTex = crackTex;
            cDark.SecondaryTex = crackColorTex;
            cDark.NoiseTex = LoadLeiHengTex("fx_t_noise_18");

            // 2. Molten glowing crimson-magenta fissures (additive pass).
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
            cGlow.MainTex = crackTex;
            cGlow.SecondaryTex = crackColorTex;
            cGlow.NoiseTex = LoadLeiHengTex("fx_t_noise_20_hw");

            // 3. 3D jagged skyward flame-petal eruption crown.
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
                crown.EndScale = new Vector3(crR * 1.18f, crH * 1.12f, crR * 1.18f);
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

            // 4. Expanding ground shockwave ring.
            float waveRadius = outerWaveRadiusMeters > 0.1f ? outerWaveRadiusMeters : radiusMeters * 1.18f;
            SpawnLhRing(lhGroundQuadMesh, lhRingAddMat, LeiHengElemKind.SonicRing, clockUnitId,
                outerWaveRadiusMeters > 0.1f ? 0.46f : 0.34f, gPos + Vector3.up * 0.06f, Quaternion.identity,
                Vector3.one * (radiusMeters * 0.6f), Vector3.one * (waveRadius * 2.1f),
                new Vector4(0.42f, 0.12f, 0.0f, 0.32f), new Vector4(0.94f, 0.028f, 0.88f, 0.0f),
                craterCore, craterMid, craterEdge, heavy ? 2.0f : 1.55f);

            // 5. Billowing crimson-charcoal ground dust & embers.
            int puffs = heavy ? 6 : 4;
            var dustCore = new Color(0.55f, 0.08f, 0.18f, 0.82f);
            var dustMid = new Color(0.24f, 0.03f, 0.08f, 0.80f);
            for (int i = 0; i < puffs; i++)
            {
                float a = (i / (float)puffs) * Mathf.PI * 2f + Random.Range(-0.25f, 0.25f);
                Vector3 outDir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                float sz = radiusMeters * Random.Range(0.45f, 0.78f);
                SpawnLhSmokePuff(clockUnitId,
                    gPos + outDir * (radiusMeters * 0.38f) + Vector3.up * 0.35f,
                    outDir * Random.Range(2.2f, 4.8f) + Vector3.up * Random.Range(1.2f, 3.0f),
                    Random.Range(0.55f, 0.95f), 3.2f, Random.Range(-65f, 65f),
                    sz * 0.5f, sz * 1.55f, dustCore, dustMid, dark, 0.9f, 0.72f, altTex: i % 2 != 0);
            }

            // 6. Skyward molten sparks.
            int sparks = heavy ? 16 : 9;
            for (int i = 0; i < sparks; i++)
            {
                float a = Random.Range(0f, Mathf.PI * 2f);
                Vector3 dir = new Vector3(Mathf.Cos(a) * Random.Range(0.35f, 1f), Random.Range(0.75f, 1.85f), Mathf.Sin(a) * Random.Range(0.35f, 1f)).normalized;
                SpawnLhSpark(clockUnitId,
                    gPos + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * (radiusMeters * Random.Range(0.1f, 0.55f)) + Vector3.up * 0.25f,
                    dir * Random.Range(4.8f, 11.5f),
                    Random.Range(0.35f, 0.72f), 2.4f, 11.5f,
                    new Vector3(0.065f, Random.Range(0.32f, 0.65f), 1f), new Vector3(0.02f, 0.06f, 1f),
                    core, craterMid, craterEdge, 1.85f);
            }

            Color lCol = crimsonCrater ? new Color(1.0f, 0.16f, 0.36f) : new Color(1.0f, 0.52f, 0.14f);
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
            bool savage = ammo == LeiHengAmmoKind.Savage;
            Vector3 fwd = hitDir.sqrMagnitude > 1e-4f ? hitDir.normalized : Vector3.forward;

            // 1. Central golden-white starburst flash (UnAttack1).
            var star = RentLeiHengElem(lhQuadMesh, lhFireAddMat);
            star.Kind = LeiHengElemKind.FireBillboard;
            star.ClockUnitId = clockUnitId;
            star.Billboard = true;
            star.Duration = 0.22f;
            star.Position = hitPos;
            star.StartScale = Vector3.one * (0.45f * scale);
            star.EndScale = Vector3.one * (1.55f * scale);
            star.CoreColor = savage ? core : new Color(4.6f, 4.1f, 2.5f, 1f);
            star.MidColor = mid;
            star.EdgeColor = edge;
            star.BaseIntensity = 1.75f;
            star.MainTex = LoadLeiHengTex("Fx_T_Shape_Impact_02");
            star.NoiseTex = LoadLeiHengTex("fx_t_noise_18");
            star.DissolveTex = LoadLeiHengTex("fx_t_noise_31_hw");

            // 2. Optional directional UnAttack2 slash-lance streak.
            if (lanceFlash)
            {
                var lance = RentLeiHengElem(lhQuadMesh, lhFireAddMat);
                lance.Kind = LeiHengElemKind.AlignedQuad;
                lance.ClockUnitId = clockUnitId;
                lance.Duration = 0.20f;
                lance.Position = hitPos;
                lance.Rotation = SafeLookRot(fwd) * Quaternion.Euler(Random.Range(-22f, 22f), 90f, Random.Range(-18f, 18f));
                lance.StartScale = new Vector3(1.55f * scale, 0.55f * scale, 1f);
                lance.EndScale = new Vector3(3.15f * scale, 0.22f * scale, 1f);
                lance.CoreColor = savage ? core : new Color(4.8f, 4.2f, 2.2f, 1f);
                lance.MidColor = mid;
                lance.EdgeColor = edge;
                lance.BaseIntensity = 1.95f;
                lance.MainTex = LoadLeiHengTex("Fx_T_Shape_Slash_09_hw");
                lance.NoiseTex = LoadLeiHengTex("fx_t_noise_16_hw");
                lance.DissolveTex = LoadLeiHengTex("fx_t_noise_15_hw");
            }

            // 3. Diagonal WeaponDropWave spark spray.
            int cnt = savage ? 9 : 6;
            Color sparkCore = savage ? core : new Color(4.6f, 3.8f, 1.8f, 1f);
            for (int i = 0; i < cnt; i++)
            {
                Vector3 vDir = (fwd * 0.65f + Random.insideUnitSphere * 0.85f).normalized;
                SpawnLhSpark(clockUnitId, hitPos, vDir * Random.Range(4.5f, 10.5f) * scale,
                    Random.Range(0.18f, 0.36f), 4.5f, 5.0f,
                    new Vector3(0.055f, Random.Range(0.28f, 0.56f) * scale, 1f), new Vector3(0.015f, 0.05f, 1f),
                    sparkCore, mid, edge, 1.85f);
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
            float scale = 1.0f)
        {
            EnsureSharedLeiHengVfxAssets();
            Vector3 dir = dashDir.sqrMagnitude > 1e-5f ? dashDir.normalized : Vector3.forward;
            var resolvedAmmo = ammo == LeiHengAmmoKind.None ? LeiHengAmmoKind.Tigermark : ammo;
            GetLeiHengPalette(resolvedAmmo, out var core, out var mid, out var edge, out _);

            SpawnLhRing(lhQuadMesh, lhRingAddMat, LeiHengElemKind.SonicRing, clockUnitId, 0.32f,
                origin + Vector3.up * 0.95f - dir * 0.15f, Quaternion.LookRotation(dir, Vector3.up),
                Vector3.one * (0.75f * scale), Vector3.one * (2.15f * scale),
                new Vector4(0.48f, 0.10f, 0.0f, 0.12f), new Vector4(0.92f, 0.025f, 0.85f, 0.0f),
                core, mid, edge, 1.45f);

            SpawnLeiHengWindStreaks(clockUnitId, origin, dir, resolvedAmmo, count: 4, scale: scale);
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
                var w = RentLeiHengElem(lhQuadMesh, lhFireAddMat);
                w.Kind = LeiHengElemKind.AlignedQuad;
                w.ClockUnitId = clockUnitId;
                w.Duration = Random.Range(0.22f, 0.36f);
                w.Position = origin + right * (Random.Range(-0.85f, 0.85f) * scale) + Vector3.up * (Random.Range(0.10f, 0.65f) * scale);
                w.Velocity = fwd * Random.Range(2.5f, 6.0f) * scale;
                w.Drag = 4.0f;
                w.Rotation = Quaternion.LookRotation(Vector3.up, fwd) * Quaternion.Euler(0f, 0f, Random.Range(-14f, 14f));
                w.StartScale = new Vector3(0.42f * scale, 1.15f * scale, 1f);
                w.EndScale = new Vector3(0.22f * scale, 2.65f * scale, 1f);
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
            Color shellCol = savage ? new Color(1.75f, 0.82f, 0.82f, 1f) : new Color(1.55f, 1.38f, 1.05f, 1f);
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
                sh.StartScale = sh.EndScale = new Vector3(0.16f, 0.085f, 1f);
                sh.CoreColor = shellCol;
                sh.BaseIntensity = 1.35f;
                sh.UseLumaAlpha = false;
                sh.MainTex = shellTex;
            }
            Color sparkCore = savage ? new Color(4.5f, 0.9f, 1.2f, 1f) : new Color(4.5f, 3.4f, 1.3f, 1f);
            Color sparkEdge = new Color(2.8f, 0.25f, 0.12f, 1f);
            for (int k = 0; k < count + 2; k++)
            {
                SpawnLhSpark(clockUnitId, origin,
                    side * Random.Range(1.8f, 4.2f) + Vector3.up * Random.Range(1.0f, 2.8f) + Random.insideUnitSphere * 0.8f,
                    Random.Range(0.18f, 0.34f), 3.5f, 8.0f,
                    new Vector3(0.035f, 0.16f, 1f), new Vector3(0.01f, 0.03f, 1f),
                    sparkCore, sparkCore, sparkEdge, 1.6f);
            }
        }

        /// <summary>
        /// Floating burning oracle-bone calligraphy glyphs (Fx_T_Shape_BlacHand_Mao_Text) rising out of Savage/G-Combo impacts!
        /// </summary>
        internal void SpawnLeiHengGlyphBurst(int clockUnitId, Vector3 center, LeiHengAmmoKind ammo, int count = 3, float radius = 1.2f)
        {
            EnsureSharedLeiHengVfxAssets();
            GetLeiHengPalette(ammo == LeiHengAmmoKind.None ? LeiHengAmmoKind.Savage : ammo, out var core, out _, out var edge, out _);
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
                g.EndScale = new Vector3(0.95f, 0.64f, 1f);
                g.CoreColor = core;
                g.EdgeColor = edge;
                g.BaseIntensity = 1.45f;
                g.MainTex = glyphTex;
            }
        }
    }
}
