using System;
using Fbt.Core;
using UnityEngine;
using Tile = Fbt.View.SkillFxTile;

namespace Fbt.View
{
    /// <summary>
    /// Stylized Kara no Kyoukai VFX for Ryougi Shiki's skills outside R/W/Q:
    /// <c>E</c> (Backhop Knife Throw), <c>D</c> (Vault-Over &amp; Mid-Air Knife Drop),
    /// <c>F</c> (Curved Boomerang Knife), and <c>T</c> (Overhead Falling Knife).
    /// Shares the exact <see cref="SkillFxLayer"/>, HDR palette, and MDX primitives owned by <see cref="RyougiShikiFx"/>.
    /// </summary>
    internal sealed class RyougiShikiKitFx
    {
        struct ProjTrailSlot
        {
            public int Id;
            public float Cooldown;
            public float Ttl;
        }

        // ── Shared Static Meshes & Materials (HideAndDontSave, disposed via RyougiShikiFx.DisposeSharedAssets) ──
        static Mesh eThrowSnapMesh, eWakeUnderMesh, eWakeBodyMesh, eWakeSpineMesh, eBackhopWindMesh, eBackhopThreadMesh;
        static Mesh eHitPierceMesh, eHitCoreMesh, eHitArcMain, eHitArcUnder, eHitArcSheen, eHitArcWhip;
        static Mesh dTakeoffRingMesh, dPlungeUnderMesh, dPlungeCoreMesh, dDropRingMesh, dLandRingMesh;
        static Mesh fThrowSweepMain, fThrowSweepUnder, fThrowSweepSheen, fThrowSweepWhip;
        static Mesh fSpinDiskMesh, fWakeUnderMesh, fWakeBodyMesh, fTurnRingMesh, fArriveRingMesh;
        static Mesh fHitMainMesh, fHitUnderMesh, fHitSheenMesh, fHitWhipMesh;
        static Mesh tTossStreakMesh, tPlungeTrailMesh, tLandCoreMesh, tLandRingMesh;
        static Material dVaultSilverTrailMat, dVaultCrimsonTrailMat;
        static Texture2D dVaultRibbonTex;

        const float EThrowSnapLen = 2.60f;
        const float EWakeLen = 2.85f;
        const float EBackhopLen = 2.65f;
        const float EHitPierceLen = 3.25f;
        const float EHitArcLen = 4.55f;
        const float DTakeoffRingLen = 5.40f;
        const float DPlungeLen = 3.15f;
        const float DDropRingLen = 4.30f;
        const float DLandRingLen = 4.55f;
        const float FThrowSweepLen = 3.70f;
        const float FSpinDiskLen = 4.60f;
        const float FWakeLen = 2.35f;
        const float FTurnRingLen = 3.60f;
        const float FArriveRingLen = 4.60f;
        const float FHitArcLen = 4.85f;
        const float TTossLen = 2.65f;
        const float TPlungeLen = 1.85f;
        const float TLandCoreLen = 1.75f;
        const float TLandRingLen = 5.65f;

        static readonly AnimationCurve FThrowSweepAge   = RyougiShikiFx.Line(0f, 0.04f, 0.08f, 0.14f, 0.18f, 0.56f, 0.28f, 0.96f);
        static readonly AnimationCurve FThrowSweepErode = RyougiShikiFx.Line(0f, 0.06f, 0.08f, 0.14f, 0.19f, 0.54f, 0.28f, 1f);
        static readonly AnimationCurve FThrowSweepAlpha = RyougiShikiFx.Line(0f, 1f, 0.15f, 0.92f, 0.28f, 0f);

        static readonly AnimationCurve LandRingAge   = RyougiShikiFx.Line(0f, 0.04f, 0.12f, 0.28f, 0.32f, 0.92f);
        static readonly AnimationCurve LandRingErode = RyougiShikiFx.Line(0f, 0.05f, 0.16f, 0.18f, 0.32f, 1f);
        static readonly AnimationCurve LandRingAlpha = RyougiShikiFx.Line(0f, 0.96f, 0.16f, 0.82f, 0.32f, 0f);

        readonly RyougiShikiFx host;
        readonly Transform trailParent;
        readonly ProjTrailSlot[] eSlots = new ProjTrailSlot[6];
        readonly ProjTrailSlot[] fSlots = new ProjTrailSlot[8];
        readonly ProjTrailSlot[] tSlots = new ProjTrailSlot[6];
        TrailRenderer dVaultSilverTrail, dVaultCrimsonTrail;
        bool dVaultTrailActive;
        float dVaultTrailCooldown;
        float spinAngleDeg;

        public RyougiShikiKitFx(RyougiShikiFx host, Transform parent)
        {
            this.host = host;
            trailParent = parent;
        }

        SkillFxLayer Layer => host.layer;

        public static void DisposeSharedAssets()
        {
            ViewRuntimeUtils.DestroySafe(ref eThrowSnapMesh);
            ViewRuntimeUtils.DestroySafe(ref eWakeUnderMesh);
            ViewRuntimeUtils.DestroySafe(ref eWakeBodyMesh);
            ViewRuntimeUtils.DestroySafe(ref eWakeSpineMesh);
            ViewRuntimeUtils.DestroySafe(ref eBackhopWindMesh);
            ViewRuntimeUtils.DestroySafe(ref eBackhopThreadMesh);
            ViewRuntimeUtils.DestroySafe(ref eHitPierceMesh);
            ViewRuntimeUtils.DestroySafe(ref eHitCoreMesh);
            ViewRuntimeUtils.DestroySafe(ref eHitArcMain);
            ViewRuntimeUtils.DestroySafe(ref eHitArcUnder);
            ViewRuntimeUtils.DestroySafe(ref eHitArcSheen);
            ViewRuntimeUtils.DestroySafe(ref eHitArcWhip);
            ViewRuntimeUtils.DestroySafe(ref dTakeoffRingMesh);
            ViewRuntimeUtils.DestroySafe(ref dPlungeUnderMesh);
            ViewRuntimeUtils.DestroySafe(ref dPlungeCoreMesh);
            ViewRuntimeUtils.DestroySafe(ref dDropRingMesh);
            ViewRuntimeUtils.DestroySafe(ref dLandRingMesh);
            ViewRuntimeUtils.DestroySafe(ref fThrowSweepMain);
            ViewRuntimeUtils.DestroySafe(ref fThrowSweepUnder);
            ViewRuntimeUtils.DestroySafe(ref fThrowSweepSheen);
            ViewRuntimeUtils.DestroySafe(ref fThrowSweepWhip);
            ViewRuntimeUtils.DestroySafe(ref fSpinDiskMesh);
            ViewRuntimeUtils.DestroySafe(ref fWakeUnderMesh);
            ViewRuntimeUtils.DestroySafe(ref fWakeBodyMesh);
            ViewRuntimeUtils.DestroySafe(ref fTurnRingMesh);
            ViewRuntimeUtils.DestroySafe(ref fArriveRingMesh);
            ViewRuntimeUtils.DestroySafe(ref fHitMainMesh);
            ViewRuntimeUtils.DestroySafe(ref fHitUnderMesh);
            ViewRuntimeUtils.DestroySafe(ref fHitSheenMesh);
            ViewRuntimeUtils.DestroySafe(ref fHitWhipMesh);
            ViewRuntimeUtils.DestroySafe(ref tTossStreakMesh);
            ViewRuntimeUtils.DestroySafe(ref tPlungeTrailMesh);
            ViewRuntimeUtils.DestroySafe(ref tLandCoreMesh);
            ViewRuntimeUtils.DestroySafe(ref tLandRingMesh);
            ViewRuntimeUtils.DestroySafe(ref dVaultSilverTrailMat);
            ViewRuntimeUtils.DestroySafe(ref dVaultCrimsonTrailMat);
            ViewRuntimeUtils.DestroySafe(ref dVaultRibbonTex);
        }

        public void Clear()
        {
            Array.Clear(eSlots, 0, eSlots.Length);
            Array.Clear(fSlots, 0, fSlots.Length);
            Array.Clear(tSlots, 0, tSlots.Length);
            StopDVaultTrails(clear: true);
            dVaultTrailCooldown = 0f;
            spinAngleDeg = 0f;
        }

        public void Dispose()
        {
            if (dVaultSilverTrail != null) { ViewRuntimeUtils.DestroySafe(dVaultSilverTrail.gameObject); dVaultSilverTrail = null; }
            if (dVaultCrimsonTrail != null) { ViewRuntimeUtils.DestroySafe(dVaultCrimsonTrail.gameObject); dVaultCrimsonTrail = null; }
            dVaultTrailActive = false;
        }

        public void Tick(float dt)
        {
            if (dVaultTrailCooldown > 0f) dVaultTrailCooldown = Mathf.Max(0f, dVaultTrailCooldown - dt);
            spinAngleDeg = (spinAngleDeg + dt * 1080f) % 360f;
            TickSlots(eSlots, dt);
            TickSlots(fSlots, dt);
            TickSlots(tSlots, dt);
        }

        static void TickSlots(ProjTrailSlot[] slots, float dt)
        {
            for (int i = 0; i < slots.Length; i++)
            {
                if (slots[i].Id == 0) continue;
                slots[i].Cooldown = Mathf.Max(0f, slots[i].Cooldown - dt);
                slots[i].Ttl -= dt;
                if (slots[i].Ttl <= 0f) slots[i] = default;
            }
        }

        static int FindOrAlloc(ProjTrailSlot[] slots, int id)
        {
            int free = 0;
            float lowestTtl = float.PositiveInfinity;
            for (int i = 0; i < slots.Length; i++)
            {
                if (slots[i].Id == id) return i;
                if (slots[i].Id == 0) { free = i; lowestTtl = -1f; }
                else if (slots[i].Ttl < lowestTtl) { free = i; lowestTtl = slots[i].Ttl; }
            }
            slots[free] = new ProjTrailSlot { Id = id, Cooldown = 0f, Ttl = 0.16f };
            return free;
        }

        // ── E: Backhop Knife Throw ──────────────────────────────────────────

        public void PlayECastGlint(Vector3 heroPos, Quaternion heroRot)
        {
            Vector3 fwd = heroRot * Vector3.forward;
            Vector3 right = heroRot * Vector3.right;
            Vector3 at = heroPos + Vector3.up * 1.16f + right * 0.30f - fwd * 0.08f;
            host.EmitStar(at, fwd * 0.45f, 0.54f, 0.15f, RyougiShikiFx.SeverWhite, RyougiShikiFx.CrimsonFlash, roll: 16f);
            host.EmitGlow(at, 1.05f, 0.14f, RyougiShikiFx.HaloCrimson, RyougiShikiFx.HaloCrimsonEnd);
            host.EmitStepScuff(heroPos + Vector3.up * 0.035f, Quaternion.LookRotation(RyougiShikiFx.FlatDir(fwd), Vector3.up));
        }

        public void PlayEBackhopTakeoff(UnitViews owner, Unit unit, Vector3 takeoffPos, Vector3 throwDir, float floorY)
        {
            throwDir = RyougiShikiFx.FlatDir(throwDir);
            Vector3 backDir = -throwDir;
            Quaternion fwdRot = Quaternion.LookRotation(throwDir, Vector3.up);
            Quaternion backRot = Quaternion.LookRotation(backDir, Vector3.up);
            Vector3 basePos = new Vector3(takeoffPos.x, floorY, takeoffPos.z);

            host.EmitAnimeSonicBurst(basePos + Vector3.up * 0.62f + backDir * 0.24f, backRot * Quaternion.Euler(-12f, 0f, 0f), radius: 0.78f, isCrimson: false);

            var streams = host.AnimeRibbon(
                eBackhopWindMesh ??= RyougiShikiFxMeshes.BuildBackhopWindStreams(EBackhopLen),
                SkillFxLayer.Anchor.World, 0.34f);
            streams.Position = basePos;
            streams.Rotation = backRot;
            streams.PathLength = streams.TrailLength = EBackhopLen;
            streams.HeadSpeed = EBackhopLen / 0.055f;
            streams.HeadStops = true;
            streams.GrowTo = 0.20f;
            streams.Shape = SkillFxLayer.Texture("LeiHeng/Fx_T_Shape_Slash_01_hw");
            streams.ShapeRect = new Vector4(0.04f, 0.92f, 0.14f, 0.88f);
            streams.Noise = SkillFxLayer.Texture("Valencina/fx_t_noise_08");
            streams.NoiseScale = new Vector4(0.32f, 0.90f, 0f, 0f);
            streams.Chev = new Vector4(3f, 0.62f, 0.40f, 0.34f);
            streams.Colors = RyougiShikiFx.AirSilkRamp;
            streams.HotTint = RyougiShikiFx.IceLipWhite;
            streams.AgeCurve = RyougiShikiFx.Line(0f, 0.02f, 0.16f, 0.26f, 0.34f, 0.88f);
            streams.ErodeCurve = RyougiShikiFx.Line(0f, 0.04f, 0.18f, 0.18f, 0.34f, 1f);
            streams.AlphaCurve = RyougiShikiFx.Line(0f, 0f, 0.04f, 0.94f, 0.20f, 0.74f, 0.34f, 0f);
            streams.Intensity = 1.28f;
            streams.Cover = 0.78f;

            var thread = host.AnimeRibbon(
                eBackhopThreadMesh ??= RyougiShikiFxMeshes.BuildTaperedKnifeWake("RyougiEBackhopThread", EBackhopLen * 0.85f, 0.14f),
                SkillFxLayer.Anchor.World, 0.30f);
            thread.Position = basePos + Vector3.up * 0.86f;
            thread.Rotation = backRot;
            thread.PathLength = thread.TrailLength = EBackhopLen * 0.85f;
            thread.HeadSpeed = (EBackhopLen * 0.85f) / 0.055f;
            thread.HeadStops = true;
            thread.Shape = SkillFxLayer.Texture("LeiHeng/Fx_T_Shape_Slash_01_hw");
            thread.ShapeRect = new Vector4(0.04f, 0.92f, 0.14f, 0.88f);
            thread.Noise = SkillFxLayer.Texture("Valencina/fx_t_noise_08");
            thread.NoiseScale = new Vector4(0.30f, 0.95f, 0f, 0f);
            thread.Chev = new Vector4(3f, 0.82f, 0.45f, 0.26f);
            thread.Colors = RyougiShikiFx.CrimsonBladeRamp;
            thread.HotTint = RyougiShikiFx.PureLipWhite;
            thread.AgeCurve = RyougiShikiFx.Line(0f, 0.04f, 0.15f, 0.30f, 0.30f, 0.88f);
            thread.ErodeCurve = RyougiShikiFx.Line(0f, 0.06f, 0.17f, 0.24f, 0.30f, 1f);
            thread.AlphaCurve = RyougiShikiFx.Line(0f, 0.95f, 0.17f, 0.74f, 0.30f, 0f);
            thread.Intensity = 1.32f;
            thread.Cover = 0.86f;

            for (int i = 0; i < 8; i++)
            {
                Vector3 vel = throwDir * UnityEngine.Random.Range(0.8f, 2.2f) + Vector3.up * UnityEngine.Random.Range(0.8f, 2.2f) + UnityEngine.Random.insideUnitSphere * 0.6f;
                host.EmitInkFlake(basePos + backDir * UnityEngine.Random.Range(0.15f, 0.95f) + Vector3.up * 0.65f, vel, isCrimson: i < 4, lifeMax: 0.30f);
            }

            host.EmitStepScuff(basePos + Vector3.up * 0.035f, fwdRot);
        }

        public void PlayEThrow(UnitViews owner, Unit unit, Vector3 throwPos, Vector3 throwDir, float floorY, bool airborne)
        {
            throwDir = RyougiShikiFx.FlatDir(throwDir);
            Quaternion fwdRot = Quaternion.LookRotation(throwDir, Vector3.up);
            Vector3 basePos = new Vector3(throwPos.x, floorY, throwPos.z);
            Vector3 launchPos = basePos + Vector3.up * 1.22f + throwDir * 0.44f;

            // Punchy forward knife launch burst (razor anime throw snap + crisp 2D-anime release crescent)
            host.EmitAnimeSonicBurst(launchPos + throwDir * 0.12f, fwdRot, radius: 0.64f, isCrimson: true);

            var snap = host.AnimeRibbon(
                eThrowSnapMesh ??= RyougiShikiFxMeshes.BuildTaperedKnifeWake("RyougiEThrowSnap", EThrowSnapLen, 0.32f),
                SkillFxLayer.Anchor.World, 0.21f);
            snap.Position = launchPos;
            snap.Rotation = fwdRot;
            snap.PathLength = snap.TrailLength = EThrowSnapLen;
            snap.HeadSpeed = EThrowSnapLen / 0.032f;
            snap.HeadStops = true;
            snap.Shape = SkillFxLayer.Texture("LeiHeng/Fx_T_Shape_Slash_16");
            snap.ShapeRect = new Vector4(0.08f, 0.94f, 0.10f, 0.90f);
            snap.Noise = SkillFxLayer.Texture("Valencina/fx_t_noise_08");
            snap.NoiseScale = new Vector4(0.32f, 1.25f, 0f, 0f);
            snap.Chev = new Vector4(3f, 0.84f, 0.62f, 0.26f);
            snap.Colors = RyougiShikiFx.CrimsonBladeRamp;
            snap.HotTint = RyougiShikiFx.PureLipWhite;
            snap.AgeCurve = RyougiShikiFx.Line(0f, 0.02f, 0.08f, 0.14f, 0.21f, 0.72f);
            snap.ErodeCurve = RyougiShikiFx.Line(0f, 0.04f, 0.11f, 0.18f, 0.21f, 1f);
            snap.AlphaCurve = RyougiShikiFx.Line(0f, 1f, 0.12f, 0.90f, 0.21f, 0f);
            snap.Intensity = 1.40f;
            snap.Cover = 0.88f;

            host.EmitStar(launchPos, throwDir * 1.8f, 0.72f, 0.17f, RyougiShikiFx.SeverWhite, RyougiShikiFx.CrimsonFlash, roll: 0f);
            host.EmitGlow(launchPos, 1.45f, 0.16f, RyougiShikiFx.HaloCrimson, RyougiShikiFx.HaloCrimsonEnd);
            Layer.Flash(launchPos, new Color(1.0f, 0.22f, 0.30f), 4.0f, 4.6f, 0.16f);

            for (int i = 0; i < 11; i++)
            {
                Vector3 dir = (throwDir * 1.45f + UnityEngine.Random.insideUnitSphere * 0.32f).normalized;
                host.EmitShard(launchPos + throwDir * UnityEngine.Random.Range(0.05f, 0.44f),
                    dir * UnityEngine.Random.Range(7.2f, 12.2f),
                    i % 2 == 0 ? RyougiShikiFx.SeverWhite : RyougiShikiFx.BladeWhite,
                    i % 2 == 0 ? RyougiShikiFx.CrimsonFlash : RyougiShikiFx.SilverEdge,
                    lifeMin: 0.12f, lifeMax: 0.22f);
            }

            if (!airborne)
                host.EmitStepScuff(basePos + Vector3.up * 0.035f, fwdRot);
        }

        /// <summary>Live per-frame crimson-ruby wake behind E's flying tanto (clamped cleanly to <paramref name="traveledMeters"/>).</summary>
        public void EmitEKnifeTrail(int projectileId, Vector3 knifePos, Quaternion knifeRot, float traveledMeters)
        {
            if (projectileId == 0) return;
            int slot = FindOrAlloc(eSlots, projectileId);
            eSlots[slot].Ttl = 0.16f;

            Vector3 fwd = knifeRot * Vector3.forward;
            Vector3 back = -fwd;
            Quaternion backRot = Quaternion.LookRotation(back, Vector3.up);

            if (eSlots[slot].Cooldown <= 0f)
            {
                eSlots[slot].Cooldown = 0.018f;
                Vector3 wakeStart = knifePos + back * 0.16f;
                float maxDist = Mathf.Max(0.32f, traveledMeters - 0.10f);
                float underLen = Mathf.Min(EWakeLen, maxDist);
                float bodyLen = Mathf.Min(EWakeLen * 0.94f, maxDist);
                float spineLen = Mathf.Min(EWakeLen * 0.86f, maxDist);

                var under = host.AnimeRibbon(
                    eWakeUnderMesh ??= RyougiShikiFxMeshes.BuildTaperedKnifeWake("RyougiEWakeUnder", EWakeLen, 0.56f),
                    SkillFxLayer.Anchor.World, 0.19f);
                under.Position = wakeStart;
                under.Rotation = backRot;
                under.PathLength = under.TrailLength = underLen;
                under.HeadSpeed = 0f;
                under.Shape = SkillFxLayer.Texture("LeiHeng/Fx_T_Shape_Slash_09_hw");
                under.ShapeRect = new Vector4(0.05f, 0.94f, 0.06f, 0.94f);
                under.Noise = SkillFxLayer.Texture("LeiHeng/fx_t_noise_15_hw");
                under.NoiseScale = new Vector4(0.50f, 1.55f, 0f, 0f);
                under.Chev = new Vector4(1f, 0.90f, 0.78f, 0.0f);
                under.Colors = RyougiShikiFx.ObsidianUnderRamp;
                under.HotTint = RyougiShikiFx.PureLipWhite;
                under.AgeCurve = RyougiShikiFx.Line(0f, 0.10f, 0.19f, 0.72f);
                under.ErodeCurve = RyougiShikiFx.Line(0f, 0.06f, 0.19f, 1f);
                under.AlphaCurve = RyougiShikiFx.Line(0f, 0.88f, 0.10f, 0.76f, 0.19f, 0f);
                under.Intensity = 1.08f;
                under.Cover = 0.88f;

                var body = host.AnimeRibbon(
                    eWakeBodyMesh ??= RyougiShikiFxMeshes.BuildTaperedKnifeWake("RyougiEWakeBody", EWakeLen * 0.94f, 0.38f),
                    SkillFxLayer.Anchor.World, 0.18f);
                body.Position = wakeStart;
                body.Rotation = backRot;
                body.PathLength = body.TrailLength = bodyLen;
                body.HeadSpeed = 0f;
                body.Shape = SkillFxLayer.Texture("LeiHeng/Fx_T_Shape_Slash_16");
                body.ShapeRect = new Vector4(0.08f, 0.94f, 0.10f, 0.90f);
                body.Noise = SkillFxLayer.Texture("LeiHeng/fx_t_noise_15_hw");
                body.NoiseScale = new Vector4(0.42f, 1.45f, 0f, 0f);
                body.Chev = new Vector4(3f, 0.86f, 0.70f, 0.24f);
                body.Colors = RyougiShikiFx.CrimsonBladeRamp;
                body.HotTint = RyougiShikiFx.PureLipWhite;
                body.AgeCurve = RyougiShikiFx.Line(0f, 0.03f, 0.18f, 0.56f);
                body.ErodeCurve = RyougiShikiFx.Line(0f, 0.05f, 0.18f, 1f);
                body.AlphaCurve = RyougiShikiFx.Line(0f, 1f, 0.10f, 0.88f, 0.18f, 0f);
                body.Intensity = 1.40f;
                body.Cover = 0.90f;

                var spine = host.AnimeRibbon(
                    eWakeSpineMesh ??= RyougiShikiFxMeshes.BuildTaperedKnifeWake("RyougiEWakeSpine", EWakeLen * 0.86f, 0.16f),
                    SkillFxLayer.Anchor.World, 0.16f);
                spine.Position = wakeStart;
                spine.Rotation = backRot;
                spine.PathLength = spine.TrailLength = spineLen;
                spine.HeadSpeed = 0f;
                spine.Shape = SkillFxLayer.Texture("LeiHeng/Fx_T_Shape_Slash_01_hw");
                spine.ShapeRect = new Vector4(0.04f, 0.94f, 0.14f, 0.88f);
                spine.Noise = SkillFxLayer.Texture("Valencina/fx_t_noise_08");
                spine.NoiseScale = new Vector4(0.26f, 1.20f, 0f, 0f);
                spine.Chev = new Vector4(3f, 0.45f, 0.40f, 0.38f);
                spine.Colors = RyougiShikiFx.RazorRimRamp;
                spine.HotTint = RyougiShikiFx.PureLipWhite;
                spine.AgeCurve = RyougiShikiFx.Line(0f, 0.01f, 0.16f, 0.52f);
                spine.ErodeCurve = RyougiShikiFx.Line(0f, 0.05f, 0.16f, 1f);
                spine.AlphaCurve = RyougiShikiFx.Line(0f, 1f, 0.09f, 0.88f, 0.16f, 0f);
                spine.Intensity = 1.48f;
                spine.Cover = 0.76f;

                host.EmitShard(wakeStart + UnityEngine.Random.insideUnitSphere * 0.10f,
                    back * UnityEngine.Random.Range(4.0f, 7.4f) + UnityEngine.Random.insideUnitSphere * 1.3f,
                    RyougiShikiFx.SeverWhite, RyougiShikiFx.CrimsonFlash, lifeMin: 0.11f, lifeMax: 0.19f);
            }

            Layer.EmitOnce(new SkillFxLayer.Sprite
            {
                Tile = Tile.Star,
                Position = knifePos + fwd * 0.16f,
                SizeFrom = Vector2.one * 0.36f,
                SizeTo = Vector2.one * 0.36f,
                From = RyougiShikiFx.SeverWhite,
                To = RyougiShikiFx.CrimsonFlash,
                Cover = 0.22f,
            });
        }

        public void PlayEHit(UnitViews owner, Unit unit, Vector3 victimPos, Vector3 flyDir, float floorY)
        {
            flyDir = RyougiShikiFx.FlatDir(flyDir);
            Quaternion flyRot = Quaternion.LookRotation(flyDir, Vector3.up);
            Vector3 right = flyRot * Vector3.right;
            Vector3 impactPoint = new Vector3(victimPos.x, floorY + 1.12f, victimPos.z);
            Quaternion arcRot = flyRot * Quaternion.Euler(+16f, -12f, -24f);

            // 1. Bold calligraphic diagonal sever crescent across the target (readable at 15 m!) + through-pierce spear!
            var arcMain  = eHitArcMain  ??= RyougiShikiFxMeshes.BuildCalligraphicSlash("RyougiEHitArcMain",  -76f, +98f, 1.18f, 1.78f, 0.62f, EHitArcLen);
            var arcUnder = eHitArcUnder ??= RyougiShikiFxMeshes.BuildCalligraphicSlash("RyougiEHitArcUnder", -86f, +106f, 1.20f, 1.88f, 0.88f, EHitArcLen);
            var arcSheen = eHitArcSheen ??= RyougiShikiFxMeshes.BuildCalligraphicSlash("RyougiEHitArcSheen", -58f, +100f, 1.24f, 1.80f, 0.17f, EHitArcLen);
            var arcWhip  = eHitArcWhip  ??= RyougiShikiFxMeshes.BuildTightEdgeWhip("RyougiEHitArcWhip",      -60f, +104f, 1.82f, EHitArcLen);

            host.EmitCalligraphicBladeLayers(
                impactPoint - flyDir * 0.30f, arcRot, EHitArcLen,
                arcMain, arcUnder, arcSheen, arcWhip,
                mainRamp: RyougiShikiFx.CrimsonBladeRamp,
                life: 0.32f, headTime: 0.038f,
                ageCurve: RyougiShikiFx.SlashAge, erodeCurve: RyougiShikiFx.SlashErode, alphaCurve: RyougiShikiFx.SlashAlpha,
                intensity: 1.44f);

            var pierceUnder = host.AnimeRibbon(
                eHitPierceMesh ??= RyougiShikiFxMeshes.BuildCenteredSlash("RyougiEHitPierce", EHitPierceLen, 0.56f),
                SkillFxLayer.Anchor.World, 0.30f);
            pierceUnder.Position = impactPoint - flyDir * 0.62f;
            pierceUnder.Rotation = flyRot;
            pierceUnder.PathLength = pierceUnder.TrailLength = EHitPierceLen;
            pierceUnder.HeadSpeed = EHitPierceLen / 0.030f;
            pierceUnder.HeadStops = true;
            pierceUnder.Shape = SkillFxLayer.Texture("LeiHeng/Fx_T_Shape_Slash_09_hw");
            pierceUnder.ShapeRect = new Vector4(0.05f, 0.94f, 0.06f, 0.94f);
            pierceUnder.Noise = SkillFxLayer.Texture("LeiHeng/fx_t_noise_15_hw");
            pierceUnder.NoiseScale = new Vector4(0.55f, 1.55f, 0f, 0f);
            pierceUnder.Chev = new Vector4(1f, 0.90f, 0.78f, 0.0f);
            pierceUnder.Colors = RyougiShikiFx.ObsidianUnderRamp;
            pierceUnder.HotTint = RyougiShikiFx.PureLipWhite;
            pierceUnder.AgeCurve = RyougiShikiFx.SlashAge;
            pierceUnder.ErodeCurve = RyougiShikiFx.SlashErode;
            pierceUnder.AlphaCurve = RyougiShikiFx.SlashAlpha;
            pierceUnder.Intensity = 1.10f;
            pierceUnder.Cover = 0.88f;

            var pierceCore = host.AnimeRibbon(
                eHitCoreMesh ??= RyougiShikiFxMeshes.BuildCenteredSlash("RyougiEHitCore", EHitPierceLen, 0.30f),
                SkillFxLayer.Anchor.World, 0.28f);
            pierceCore.Position = impactPoint - flyDir * 0.62f;
            pierceCore.Rotation = flyRot;
            pierceCore.PathLength = pierceCore.TrailLength = EHitPierceLen;
            pierceCore.HeadSpeed = EHitPierceLen / 0.026f;
            pierceCore.HeadStops = true;
            pierceCore.Shape = SkillFxLayer.Texture("LeiHeng/Fx_T_Shape_Slash_16");
            pierceCore.ShapeRect = new Vector4(0.08f, 0.93f, 0.10f, 0.90f);
            pierceCore.Noise = SkillFxLayer.Texture("Valencina/fx_t_noise_08");
            pierceCore.NoiseScale = new Vector4(0.32f, 1.25f, 0f, 0f);
            pierceCore.Chev = new Vector4(3f, 0.86f, 0.65f, 0.24f);
            pierceCore.Colors = RyougiShikiFx.CrimsonBladeRamp;
            pierceCore.HotTint = RyougiShikiFx.PureLipWhite;
            pierceCore.AgeCurve = RyougiShikiFx.SlashAge;
            pierceCore.ErodeCurve = RyougiShikiFx.SlashErode;
            pierceCore.AlphaCurve = RyougiShikiFx.SlashAlpha;
            pierceCore.Intensity = 1.44f;
            pierceCore.Cover = 0.90f;

            // 2. Clean razor anime X-sever + Death-Line flash beam (zero blood-droplet scatter or broken smears!)
            RyougiShikiFx.SpawnMdx(owner, unit, RyougiShikiFx.MdxFlashLine,
                impactPoint + flyDir * 0.20f,
                flyRot * Quaternion.Euler(90f, 0f, 0f),
                scale: 0.145f, duration: 0.24f, speedMult: 1.35f, hueShift: RyougiShikiFx.CrimsonHueShiftFromBlue, destroyImmediate: true);

            RyougiShikiFx.SpawnMdx(owner, unit, RyougiShikiFx.MdxCutSilver,
                impactPoint,
                flyRot * Quaternion.Euler(0f, 0f, -28f),
                scale: 1.72f, duration: 0.24f, speedMult: 3.35f, hueShift: RyougiShikiFx.CrimsonHueShiftFromBlue, destroyImmediate: true);

            host.EmitImpactCross(impactPoint, 2.25f, 3.55f, 0.28f, 0.28f, RyougiShikiFx.HotScarlet, RyougiShikiFx.DeepCrimson, -28f, cover: 0.96f);
            host.EmitCut(impactPoint, 1.72f, 2.65f, 0.11f, 0.24f, RyougiShikiFx.ObsidianInk, RyougiShikiFx.ObsidianInk, -28f, cover: 0.98f);
            host.EmitStar(impactPoint, flyDir * 1.4f, 0.86f, 0.19f, RyougiShikiFx.SeverWhite, RyougiShikiFx.CrimsonFlash, roll: -28f);
            host.EmitGlow(impactPoint, 1.85f, 0.18f, RyougiShikiFx.HaloCrimson, RyougiShikiFx.HaloCrimsonEnd);
            Layer.Flash(impactPoint + Vector3.up * 0.20f, new Color(1.0f, 0.16f, 0.26f), 5.8f, 5.8f, 0.20f);

            for (int i = 0; i < 14; i++)
            {
                bool bright = i % 3 == 0;
                Vector3 dir = (flyDir * 1.45f + right * UnityEngine.Random.Range(-0.55f, 0.55f) + Vector3.up * UnityEngine.Random.Range(-0.22f, 0.50f)).normalized;
                host.EmitShard(impactPoint + flyDir * 0.14f, dir * UnityEngine.Random.Range(6.8f, 12.0f),
                    bright ? RyougiShikiFx.SeverWhite : RyougiShikiFx.HotScarlet,
                    bright ? RyougiShikiFx.CrimsonFlash : RyougiShikiFx.DeepCrimson, lifeMin: 0.14f, lifeMax: 0.26f);
                if (i < 10)
                    host.EmitInkFlake(impactPoint + flyDir * 0.12f, dir * UnityEngine.Random.Range(2.8f, 5.8f), isCrimson: i % 3 != 0, lifeMax: 0.32f);
            }

            host.EmitGroundCutScar(new Vector3(victimPos.x, floorY, victimPos.z), flyRot * Quaternion.Euler(0f, -20f, 0f));
        }

        // ── D: Forward Vault-Over, Mid-Air Plunge Drop & Touchdown ──────────

        public void PlayDVaultTakeoff(UnitViews owner, Unit unit, Vector3 takeoffPos, Vector3 vaultDir, float floorY)
        {
            vaultDir = RyougiShikiFx.FlatDir(vaultDir);
            Quaternion fwdRot = Quaternion.LookRotation(vaultDir, Vector3.up);
            Vector3 basePos = new Vector3(takeoffPos.x, floorY, takeoffPos.z);

            // Reset live bone-tracked vault ribbons so the next jump starts cleanly from her real body position.
            StopDVaultTrails(clear: true);

            // 1. Snappy 2D-anime takeoff burst + crimson-ink launch shock-ring at her boots!
            host.EmitAnimeSonicBurst(basePos + Vector3.up * 0.42f + vaultDir * 0.18f, fwdRot * Quaternion.Euler(-38f, 0f, 0f), radius: 0.78f, isCrimson: false);

            var takeRing = host.AnimeRibbon(
                dTakeoffRingMesh ??= RyougiShikiFxMeshes.BuildHorizontalCircleRing("RyougiDTakeoffRing", 0.86f, 0.24f, DTakeoffRingLen),
                SkillFxLayer.Anchor.World, 0.30f);
            takeRing.Position = basePos + Vector3.up * 0.10f;
            takeRing.Rotation = fwdRot;
            takeRing.PathLength = takeRing.TrailLength = DTakeoffRingLen;
            takeRing.HeadSpeed = DTakeoffRingLen / 0.042f;
            takeRing.HeadStops = true;
            takeRing.GrowTo = 0.56f;
            takeRing.Shape = SkillFxLayer.Texture("LeiHeng/Fx_T_Shape_Slash_16");
            takeRing.ShapeRect = new Vector4(0.06f, 0.94f, 0.10f, 0.90f);
            takeRing.Noise = SkillFxLayer.Texture("Valencina/fx_t_noise_08");
            takeRing.NoiseScale = new Vector4(0.42f, 0.85f, 0f, 0f);
            takeRing.Chev = new Vector4(3f, 0.84f, 0.55f, 0.24f);
            takeRing.Colors = RyougiShikiFx.KickInkRamp;
            takeRing.HotTint = RyougiShikiFx.PureLipWhite;
            takeRing.AgeCurve = LandRingAge;
            takeRing.ErodeCurve = LandRingErode;
            takeRing.AlphaCurve = LandRingAlpha;
            takeRing.Intensity = 1.36f;
            takeRing.Cover = 0.88f;

            host.EmitStepScuff(basePos + Vector3.up * 0.035f, fwdRot);
            host.EmitStar(basePos + Vector3.up * 0.48f, vaultDir * 1.6f + Vector3.up * 2.0f, 0.68f, 0.17f, RyougiShikiFx.SeverWhite, RyougiShikiFx.CrimsonFlash, roll: 0f);
            host.EmitGlow(basePos + Vector3.up * 0.35f, 1.35f, 0.16f, RyougiShikiFx.HaloCrimson, RyougiShikiFx.HaloCrimsonEnd);
            Layer.Flash(basePos + Vector3.up * 0.45f, new Color(1.0f, 0.22f, 0.30f), 3.8f, 4.5f, 0.16f);

            for (int i = 0; i < 10; i++)
            {
                Vector3 vel = -vaultDir * UnityEngine.Random.Range(0.8f, 2.4f) + Vector3.up * UnityEngine.Random.Range(1.6f, 3.4f) + UnityEngine.Random.insideUnitSphere * 0.65f;
                host.EmitInkFlake(basePos + Vector3.up * 0.25f, vel, isCrimson: i < 5, lifeMax: 0.30f);
                if (i < 6)
                    host.EmitShard(basePos + Vector3.up * 0.30f, vel * 2.0f, RyougiShikiFx.SeverWhite, RyougiShikiFx.CrimsonFlash, lifeMin: 0.12f, lifeMax: 0.20f);
            }
        }

        /// <summary>
        /// Drives live bone-tracked pearl-silver &amp; arterial-crimson silk trails locked 1:1 to Ryougi's real airborne body
        /// across any vault distance/duration (zero pre-baked detached arcs slicing ahead of her!).
        /// </summary>
        public void UpdateDVaultAir(bool vaulting, Vector3 bodyPos, Vector3 vaultDir)
        {
            if (!vaulting)
            {
                StopDVaultTrails(clear: false);
                return;
            }

            EnsureDVaultTrails();
            vaultDir = RyougiShikiFx.FlatDir(vaultDir);
            Vector3 right = Vector3.Cross(Vector3.up, vaultDir);
            if (right.sqrMagnitude < 1e-4f) right = Vector3.right;
            else right.Normalize();

            Vector3 pSilver = bodyPos + right * 0.16f - Vector3.up * 0.05f;
            Vector3 pCrimson = bodyPos - right * 0.14f + Vector3.up * 0.07f;

            if (!dVaultTrailActive)
            {
                dVaultTrailActive = true;
                if (dVaultSilverTrail != null)
                {
                    dVaultSilverTrail.emitting = false;
                    dVaultSilverTrail.transform.position = pSilver;
                    dVaultSilverTrail.Clear();
                    dVaultSilverTrail.emitting = true;
                    if (!Application.isPlaying) dVaultSilverTrail.AddPosition(pSilver);
                }
                if (dVaultCrimsonTrail != null)
                {
                    dVaultCrimsonTrail.emitting = false;
                    dVaultCrimsonTrail.transform.position = pCrimson;
                    dVaultCrimsonTrail.Clear();
                    dVaultCrimsonTrail.emitting = true;
                    if (!Application.isPlaying) dVaultCrimsonTrail.AddPosition(pCrimson);
                }
            }
            else
            {
                if (dVaultSilverTrail != null)
                {
                    dVaultSilverTrail.transform.position = pSilver;
                    if (!Application.isPlaying) dVaultSilverTrail.AddPosition(pSilver);
                }
                if (dVaultCrimsonTrail != null)
                {
                    dVaultCrimsonTrail.transform.position = pCrimson;
                    if (!Application.isPlaying) dVaultCrimsonTrail.AddPosition(pCrimson);
                }
            }

            if (dVaultTrailCooldown <= 0f)
            {
                dVaultTrailCooldown = 0.022f;
                Vector3 at = bodyPos - vaultDir * 0.16f;
                host.EmitShard(at, -vaultDir * UnityEngine.Random.Range(2.8f, 5.2f) + UnityEngine.Random.insideUnitSphere * 0.85f,
                    RyougiShikiFx.SeverWhite, RyougiShikiFx.CrimsonFlash, lifeMin: 0.11f, lifeMax: 0.20f);
                host.EmitInkFlake(at, -vaultDir * 1.6f + Vector3.up * 0.45f + UnityEngine.Random.insideUnitSphere * 0.50f, isCrimson: UnityEngine.Random.value < 0.65f, lifeMax: 0.24f);
            }
        }

        void StopDVaultTrails(bool clear)
        {
            dVaultTrailActive = false;
            if (dVaultSilverTrail != null)
            {
                dVaultSilverTrail.emitting = false;
                if (clear) dVaultSilverTrail.Clear();
            }
            if (dVaultCrimsonTrail != null)
            {
                dVaultCrimsonTrail.emitting = false;
                if (clear) dVaultCrimsonTrail.Clear();
            }
        }

        void EnsureDVaultTrails()
        {
            if (dVaultSilverTrail != null && dVaultCrimsonTrail != null) return;
            var tex = GetVaultRibbonTex();
            if (dVaultSilverTrailMat == null)
                dVaultSilverTrailMat = CreateVaultTrailMaterial("RyougiDVaultSilverTrailMat", tex, additive: false, new Color(0.98f, 0.99f, 1.00f, 0.94f));
            if (dVaultCrimsonTrailMat == null)
                dVaultCrimsonTrailMat = CreateVaultTrailMaterial("RyougiDVaultCrimsonTrailMat", tex, additive: true, new Color(1.65f, 0.20f, 0.32f, 1.00f));

            if (dVaultSilverTrail == null)
            {
                var g = new Gradient();
                g.SetKeys(
                    new[] { new GradientColorKey(new Color(0.95f, 0.98f, 1.00f), 0f), new GradientColorKey(new Color(0.68f, 0.82f, 0.98f), 0.55f), new GradientColorKey(new Color(0.24f, 0.36f, 0.62f), 1f) },
                    new[] { new GradientAlphaKey(0.90f, 0f), new GradientAlphaKey(0.60f, 0.55f), new GradientAlphaKey(0f, 1f) });
                var w = new AnimationCurve(new Keyframe(0f, 0.24f), new Keyframe(0.32f, 0.18f), new Keyframe(1f, 0f));
                dVaultSilverTrail = CreateVaultTrail("RyougiDVaultSilverTrail", trailParent, dVaultSilverTrailMat, 0.24f, w, g);
            }
            if (dVaultCrimsonTrail == null)
            {
                var g = new Gradient();
                g.SetKeys(
                    new[] { new GradientColorKey(new Color(1.00f, 0.36f, 0.44f), 0f), new GradientColorKey(new Color(0.96f, 0.08f, 0.20f), 0.48f), new GradientColorKey(new Color(0.36f, 0.03f, 0.12f), 1f) },
                    new[] { new GradientAlphaKey(1.00f, 0f), new GradientAlphaKey(0.74f, 0.55f), new GradientAlphaKey(0f, 1f) });
                var w = new AnimationCurve(new Keyframe(0f, 0.15f), new Keyframe(0.30f, 0.11f), new Keyframe(1f, 0f));
                dVaultCrimsonTrail = CreateVaultTrail("RyougiDVaultCrimsonTrail", trailParent, dVaultCrimsonTrailMat, 0.26f, w, g);
            }
        }

        static Texture2D GetVaultRibbonTex()
        {
            if (dVaultRibbonTex != null) return dVaultRibbonTex;
            const int w = 8, h = 32;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                name = "RyougiVaultRibbonTex",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.HideAndDontSave,
            };
            var px = new Color[w * h];
            for (int y = 0; y < h; y++)
            {
                float v = (y + 0.5f) / h;
                float edge = Mathf.Pow(Mathf.Sin(v * Mathf.PI), 1.30f);
                var c = new Color(1f, 1f, 1f, edge);
                for (int x = 0; x < w; x++) px[y * w + x] = c;
            }
            tex.SetPixels(px);
            tex.Apply(false, true);
            dVaultRibbonTex = tex;
            return tex;
        }

        static TrailRenderer CreateVaultTrail(string name, Transform parent, Material mat, float time, AnimationCurve width, Gradient grad)
        {
            var go = new GameObject(name) { hideFlags = HideFlags.HideAndDontSave };
            if (parent != null) go.transform.SetParent(parent, false);
            var tr = go.AddComponent<TrailRenderer>();
            tr.time = time;
            tr.minVertexDistance = 0.05f;
            tr.numCapVertices = 0;
            tr.numCornerVertices = 2;
            tr.alignment = LineAlignment.View;
            tr.textureMode = LineTextureMode.Stretch;
            tr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            tr.receiveShadows = false;
            tr.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            tr.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
            tr.sharedMaterial = mat;
            tr.widthCurve = width;
            tr.colorGradient = grad;
            tr.emitting = false;
            return tr;
        }

        static Material CreateVaultTrailMaterial(string name, Texture2D tex, bool additive, Color color)
        {
            var sh = ViewRuntimeUtils.ResolveShader(null, "Universal Render Pipeline/Particles/Unlit", "Sprites/Default");
            var mat = new Material(sh) { name = name, hideFlags = HideFlags.HideAndDontSave };
            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
            if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", tex);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", color);
            if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
            if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", additive ? 2f : 0f);
            if (mat.HasProperty("_SrcBlend")) mat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            if (mat.HasProperty("_DstBlend"))
                mat.SetFloat("_DstBlend", (float)(additive ? UnityEngine.Rendering.BlendMode.One : UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha));
            if (mat.HasProperty("_ZWrite")) mat.SetFloat("_ZWrite", 0f);
            mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            return mat;
        }

        public void PlayDKnifeDrop(UnitViews owner, Unit unit, Vector3 airPos, Vector3 groundPos, Vector3 forward)
        {
            forward = RyougiShikiFx.FlatDir(forward);
            Quaternion fwdRot = Quaternion.LookRotation(forward, Vector3.up);
            Vector3 dropVec = groundPos - airPos;
            float dropLen = Mathf.Clamp(dropVec.magnitude, 1.25f, DPlungeLen);
            Vector3 dir = dropVec.sqrMagnitude > 1e-4f ? dropVec.normalized : Vector3.down;
            Quaternion plungeRot = Quaternion.FromToRotation(Vector3.up, dir);

            // 1. Unmistakable vertical crimson-obsidian cel plunge spear + bold ground embed shock-ring readable at 15 m!
            var under = host.AnimeRibbon(
                dPlungeUnderMesh ??= RyougiShikiFxMeshes.BuildVerticalStreak("RyougiDPlungeUnder", DPlungeLen, 0.72f),
                SkillFxLayer.Anchor.World, 0.32f);
            under.Position = airPos;
            under.Rotation = plungeRot;
            under.PathLength = under.TrailLength = Mathf.Min(DPlungeLen, dropLen);
            under.HeadSpeed = DPlungeLen / 0.028f;
            under.HeadStops = true;
            under.Shape = SkillFxLayer.Texture("LeiHeng/Fx_T_Shape_Slash_09_hw");
            under.ShapeRect = new Vector4(0.05f, 0.94f, 0.06f, 0.94f);
            under.Noise = SkillFxLayer.Texture("LeiHeng/fx_t_noise_15_hw");
            under.NoiseScale = new Vector4(0.45f, 1.40f, 0f, 0f);
            under.Chev = new Vector4(1f, 0.90f, 0.78f, 0.0f);
            under.Colors = RyougiShikiFx.ObsidianUnderRamp;
            under.HotTint = RyougiShikiFx.PureLipWhite;
            under.AgeCurve = RyougiShikiFx.SlashAge;
            under.ErodeCurve = RyougiShikiFx.SlashErode;
            under.AlphaCurve = RyougiShikiFx.SlashAlpha;
            under.Intensity = 1.12f;
            under.Cover = 0.88f;

            var core = host.AnimeRibbon(
                dPlungeCoreMesh ??= RyougiShikiFxMeshes.BuildVerticalStreak("RyougiDPlungeCore", DPlungeLen, 0.36f),
                SkillFxLayer.Anchor.World, 0.30f);
            core.Position = airPos;
            core.Rotation = plungeRot;
            core.PathLength = core.TrailLength = Mathf.Min(DPlungeLen, dropLen);
            core.HeadSpeed = DPlungeLen / 0.024f;
            core.HeadStops = true;
            core.Shape = SkillFxLayer.Texture("LeiHeng/Fx_T_Shape_Slash_16");
            core.ShapeRect = new Vector4(0.06f, 0.94f, 0.10f, 0.90f);
            core.Noise = SkillFxLayer.Texture("Valencina/fx_t_noise_08");
            core.NoiseScale = new Vector4(0.28f, 1.15f, 0f, 0f);
            core.Chev = new Vector4(3f, 0.86f, 0.62f, 0.28f);
            core.Colors = RyougiShikiFx.CrimsonBladeRamp;
            core.HotTint = RyougiShikiFx.PureLipWhite;
            core.AgeCurve = RyougiShikiFx.SlashAge;
            core.ErodeCurve = RyougiShikiFx.SlashErode;
            core.AlphaCurve = RyougiShikiFx.SlashAlpha;
            core.Intensity = 1.46f;
            core.Cover = 0.90f;

            // Compact crimson ground embed ring staying cleanly INSIDE the 2.10 m blue W-ready knife perimeter!
            var dropRing = host.AnimeRibbon(
                dDropRingMesh ??= RyougiShikiFxMeshes.BuildHorizontalCircleRing("RyougiDDropRing", 0.68f, 0.24f, DDropRingLen),
                SkillFxLayer.Anchor.World, 0.30f);
            dropRing.Position = groundPos + Vector3.up * 0.09f;
            dropRing.Rotation = fwdRot;
            dropRing.PathLength = dropRing.TrailLength = DDropRingLen;
            dropRing.HeadSpeed = DDropRingLen / 0.042f;
            dropRing.HeadStops = true;
            dropRing.GrowTo = 0.40f;
            dropRing.Shape = SkillFxLayer.Texture("LeiHeng/Fx_T_Shape_Slash_16");
            dropRing.ShapeRect = new Vector4(0.06f, 0.94f, 0.10f, 0.90f);
            dropRing.Noise = SkillFxLayer.Texture("Valencina/fx_t_noise_08");
            dropRing.NoiseScale = new Vector4(0.38f, 0.90f, 0f, 0f);
            dropRing.Chev = new Vector4(3f, 0.86f, 0.55f, 0.24f);
            dropRing.Colors = RyougiShikiFx.CrimsonBladeRamp;
            dropRing.HotTint = RyougiShikiFx.PureLipWhite;
            dropRing.AgeCurve = LandRingAge;
            dropRing.ErodeCurve = LandRingErode;
            dropRing.AlphaCurve = LandRingAlpha;
            dropRing.Intensity = 1.40f;
            dropRing.Cover = 0.90f;

            // 2. Crisp vertical impale flash + apex Mystic glint + concrete/steel spark burst
            RyougiShikiFx.SpawnMdx(owner, unit, RyougiShikiFx.MdxCutSilver,
                groundPos + Vector3.up * 0.32f,
                fwdRot * Quaternion.Euler(0f, 0f, 88f),
                scale: 1.55f, duration: 0.22f, speedMult: 3.55f, hueShift: RyougiShikiFx.CrimsonHueShiftFromBlue, destroyImmediate: true);

            host.EmitStar(airPos + Vector3.up * 0.28f, forward * 0.35f, 0.56f, 0.16f, RyougiShikiFx.MysticCore, RyougiShikiFx.MysticGlint, roll: 0f);
            host.EmitImpactCross(groundPos + Vector3.up * 0.20f, 1.50f, 2.40f, 0.22f, 0.24f, RyougiShikiFx.HotScarlet, RyougiShikiFx.DeepCrimson, 45f, cover: 0.94f);
            host.EmitStar(groundPos + Vector3.up * 0.16f, Vector3.up * 0.5f, 0.78f, 0.19f, RyougiShikiFx.SeverWhite, RyougiShikiFx.CrimsonFlash, roll: 45f, delay: 0.02f);
            host.EmitGlow(groundPos + Vector3.up * 0.14f, 1.65f, 0.18f, RyougiShikiFx.HaloCrimson, RyougiShikiFx.HaloCrimsonEnd, delay: 0.02f);
            Layer.Flash(groundPos + Vector3.up * 0.30f, new Color(1.0f, 0.18f, 0.26f), 5.2f, 5.2f, 0.18f);

            for (int i = 0; i < 12; i++)
            {
                float ang = (i / 12f) * Mathf.PI * 2f;
                Vector3 v = new Vector3(Mathf.Cos(ang) * 4.8f, UnityEngine.Random.Range(2.8f, 6.2f), Mathf.Sin(ang) * 4.8f);
                host.EmitShard(groundPos + Vector3.up * 0.10f, v,
                    i % 2 == 0 ? RyougiShikiFx.SeverWhite : RyougiShikiFx.BladeWhite,
                    i % 2 == 0 ? RyougiShikiFx.CrimsonFlash : RyougiShikiFx.SilverEdge, lifeMin: 0.13f, lifeMax: 0.24f, delay: 0.02f);
                if (i < 8)
                    host.EmitInkFlake(groundPos + Vector3.up * 0.12f, v * 0.55f, isCrimson: i % 2 == 0, lifeMax: 0.28f);
            }
            host.EmitGroundCutScar(groundPos, fwdRot);
        }

        public void PlayDLand(UnitViews owner, Unit unit, Vector3 groundPos, Vector3 forward)
        {
            forward = RyougiShikiFx.FlatDir(forward);
            Quaternion rot = Quaternion.LookRotation(forward, Vector3.up);

            var ring = host.AnimeRibbon(
                dLandRingMesh ??= RyougiShikiFxMeshes.BuildHorizontalCircleRing("RyougiDLandRing", 0.72f, 0.22f, DLandRingLen),
                SkillFxLayer.Anchor.World, 0.28f);
            ring.Position = groundPos + Vector3.up * 0.08f;
            ring.Rotation = rot;
            ring.PathLength = ring.TrailLength = DLandRingLen;
            ring.HeadSpeed = DLandRingLen / 0.038f;
            ring.HeadStops = true;
            ring.GrowTo = 0.36f;
            ring.Shape = SkillFxLayer.Texture("LeiHeng/Fx_T_Shape_Slash_16");
            ring.ShapeRect = new Vector4(0.06f, 0.94f, 0.10f, 0.90f);
            ring.Noise = SkillFxLayer.Texture("Valencina/fx_t_noise_08");
            ring.NoiseScale = new Vector4(0.45f, 0.85f, 0f, 0f);
            ring.Chev = new Vector4(3f, 0.84f, 0.55f, 0.24f);
            ring.Colors = RyougiShikiFx.KickInkRamp;
            ring.HotTint = RyougiShikiFx.PureLipWhite;
            ring.AgeCurve = LandRingAge;
            ring.ErodeCurve = LandRingErode;
            ring.AlphaCurve = LandRingAlpha;
            ring.Intensity = 1.36f;
            ring.Cover = 0.88f;

            host.EmitStepScuff(groundPos + Vector3.up * 0.035f, rot);
            host.EmitGlow(groundPos + Vector3.up * 0.14f, 1.35f, 0.16f, RyougiShikiFx.HaloCrimson, RyougiShikiFx.HaloCrimsonEnd);
            for (int i = 0; i < 12; i++)
            {
                float a = (i / 12f) * Mathf.PI * 2f;
                Vector3 v = new Vector3(Mathf.Cos(a) * 3.8f, UnityEngine.Random.Range(0.9f, 2.4f), Mathf.Sin(a) * 3.8f);
                host.EmitInkFlake(groundPos + Vector3.up * 0.10f, v, isCrimson: i % 2 == 0, lifeMax: 0.28f);
                if (i < 6)
                    host.EmitShard(groundPos + Vector3.up * 0.12f, v * 1.45f, RyougiShikiFx.SeverWhite, RyougiShikiFx.CrimsonFlash, lifeMin: 0.11f, lifeMax: 0.19f);
            }
        }

        // ── F: Curved Boomerang Knife ───────────────────────────────────────

        public void PlayFCastGlint(Vector3 heroPos, Quaternion heroRot)
        {
            Vector3 fwd = heroRot * Vector3.forward;
            Vector3 right = heroRot * Vector3.right;
            Vector3 at = heroPos + Vector3.up * 1.12f + right * 0.42f - fwd * 0.06f;
            host.EmitStar(at, right * 0.4f, 0.56f, 0.16f, RyougiShikiFx.MysticCore, RyougiShikiFx.MysticGlint, roll: 30f);
            host.EmitGlow(at, 1.12f, 0.15f, RyougiShikiFx.HaloMystic, RyougiShikiFx.HaloMysticEnd);
        }

        public void PlayFThrow(UnitViews owner, Unit unit, Vector3 castPos, Vector3 launchDir, float floorY)
        {
            launchDir = RyougiShikiFx.FlatDir(launchDir);
            Quaternion rot = Quaternion.LookRotation(launchDir, Vector3.up);
            Vector3 origin = new Vector3(castPos.x, floorY + 1.10f, castPos.z);

            // Wide right-flank forehand sling sweep launching the spinning boomerang!
            var main  = fThrowSweepMain  ??= RyougiShikiFxMeshes.BuildCalligraphicSlash("RyougiFThrowMain",  +106f, -28f, 1.06f, 1.60f, 0.56f, FThrowSweepLen);
            var under = fThrowSweepUnder ??= RyougiShikiFxMeshes.BuildCalligraphicSlash("RyougiFThrowUnder", +116f, -36f, 1.08f, 1.70f, 0.80f, FThrowSweepLen);
            var sheen = fThrowSweepSheen ??= RyougiShikiFxMeshes.BuildCalligraphicSlash("RyougiFThrowSheen", +92f, -26f, 1.12f, 1.63f, 0.16f, FThrowSweepLen);
            var whip  = fThrowSweepWhip  ??= RyougiShikiFxMeshes.BuildTightEdgeWhip("RyougiFThrowWhip",      +94f, -30f, 1.64f, FThrowSweepLen);

            host.EmitCalligraphicBladeLayers(
                origin, rot * Quaternion.Euler(8f, 0f, -10f), FThrowSweepLen,
                main, under, sheen, whip,
                mainRamp: RyougiShikiFx.MysticRefreshRamp,
                life: 0.28f, headTime: 0.040f,
                ageCurve: FThrowSweepAge, erodeCurve: FThrowSweepErode, alphaCurve: FThrowSweepAlpha,
                intensity: 1.38f);

            host.EmitAnimeSonicBurst(origin + launchDir * 0.36f, rot, radius: 0.68f, isCrimson: false);

            host.EmitStar(origin + launchDir * 0.45f, launchDir * 1.8f, 0.68f, 0.16f, RyougiShikiFx.MysticCore, RyougiShikiFx.MysticGlint, roll: 0f);
            host.EmitGlow(origin + launchDir * 0.40f, 1.35f, 0.15f, RyougiShikiFx.HaloMystic, RyougiShikiFx.HaloMysticEnd);
            Layer.Flash(origin + launchDir * 0.45f, new Color(0.28f, 0.76f, 1.00f), 3.6f, 4.4f, 0.15f);
            host.EmitStepScuff(new Vector3(castPos.x, floorY + 0.035f, castPos.z), rot);
        }

        /// <summary>Live spinning vortex crescent + curved wake on F's boomerang knife (steel-mystic outbound -> blazing crimson on return hook-in).</summary>
        public void EmitFBoomerangTrail(int projectileId, Vector3 knifePos, Quaternion knifeRot, bool returning, float traveledMeters)
        {
            if (projectileId == 0) return;
            int slot = FindOrAlloc(fSlots, projectileId);
            fSlots[slot].Ttl = 0.16f;

            Vector3 fwd = knifeRot * Vector3.forward;
            Vector3 back = -fwd;
            Quaternion backRot = Quaternion.LookRotation(back, Vector3.up);

            if (fSlots[slot].Cooldown <= 0f)
            {
                fSlots[slot].Cooldown = 0.020f;

                // 1. Bold spinning MBAACC cel vortex crescent orbiting the whirling tanto (clearly readable from 15 m!)
                var disk = host.AnimeRibbon(
                    fSpinDiskMesh ??= RyougiShikiFxMeshes.BuildSpinDiskMesh("RyougiFSpinDisk", 0.86f, 0.34f, FSpinDiskLen),
                    SkillFxLayer.Anchor.World, 0.13f);
                disk.Position = knifePos;
                disk.Rotation = Quaternion.Euler(8f, spinAngleDeg, 6f);
                disk.PathLength = disk.TrailLength = FSpinDiskLen;
                disk.HeadSpeed = 0f;
                disk.Shape = SkillFxLayer.Texture("LeiHeng/Fx_T_Shape_Slash_16");
                disk.ShapeRect = new Vector4(0.08f, 0.94f, 0.10f, 0.90f);
                disk.Noise = SkillFxLayer.Texture("Valencina/fx_t_noise_08");
                disk.NoiseScale = new Vector4(0.32f, 1.15f, 0f, 0f);
                disk.Chev = new Vector4(0f, 0.90f, 0.65f, 0.24f);
                disk.Colors = returning ? RyougiShikiFx.CrimsonBladeRamp : RyougiShikiFx.MysticRefreshRamp;
                disk.HotTint = returning ? RyougiShikiFx.PureLipWhite : RyougiShikiFx.IceLipWhite;
                disk.AgeCurve = RyougiShikiFx.Line(0f, 0.03f, 0.13f, 0.62f);
                disk.ErodeCurve = RyougiShikiFx.Line(0f, 0.06f, 0.13f, 1f);
                disk.AlphaCurve = RyougiShikiFx.Line(0f, 0.96f, 0.07f, 0.82f, 0.13f, 0f);
                disk.Intensity = returning ? 1.44f : 1.34f;
                disk.Cover = returning ? 0.90f : 0.86f;

                // 2. Curved tangential slipstream trailing cleanly behind the spinning blade
                float maxDist = Mathf.Max(0.32f, traveledMeters - 0.12f);
                float wakeLen = Mathf.Min(FWakeLen, maxDist);
                Vector3 wakeStart = knifePos + back * 0.16f;

                var under = host.AnimeRibbon(
                    fWakeUnderMesh ??= RyougiShikiFxMeshes.BuildTaperedKnifeWake("RyougiFWakeUnder", FWakeLen, 0.52f),
                    SkillFxLayer.Anchor.World, 0.18f);
                under.Position = wakeStart;
                under.Rotation = backRot;
                under.PathLength = under.TrailLength = wakeLen;
                under.HeadSpeed = 0f;
                under.Shape = SkillFxLayer.Texture("LeiHeng/Fx_T_Shape_Slash_09_hw");
                under.ShapeRect = new Vector4(0.05f, 0.94f, 0.06f, 0.94f);
                under.Noise = SkillFxLayer.Texture("LeiHeng/fx_t_noise_15_hw");
                under.NoiseScale = new Vector4(0.50f, 1.55f, 0f, 0f);
                under.Chev = new Vector4(1f, 0.90f, 0.75f, 0.0f);
                under.Colors = returning ? RyougiShikiFx.ObsidianUnderRamp : RyougiShikiFx.MysticUnderRamp;
                under.HotTint = returning ? RyougiShikiFx.PureLipWhite : RyougiShikiFx.IceLipWhite;
                under.AgeCurve = RyougiShikiFx.Line(0f, 0.10f, 0.18f, 0.72f);
                under.ErodeCurve = RyougiShikiFx.Line(0f, 0.08f, 0.18f, 1f);
                under.AlphaCurve = RyougiShikiFx.Line(0f, 0.86f, 0.09f, 0.72f, 0.18f, 0f);
                under.Intensity = 1.08f;
                under.Cover = 0.88f;

                var body = host.AnimeRibbon(
                    fWakeBodyMesh ??= RyougiShikiFxMeshes.BuildTaperedKnifeWake("RyougiFWakeBody", FWakeLen * 0.94f, 0.34f),
                    SkillFxLayer.Anchor.World, 0.17f);
                body.Position = wakeStart;
                body.Rotation = backRot;
                body.PathLength = body.TrailLength = Mathf.Min(FWakeLen * 0.94f, maxDist);
                body.HeadSpeed = 0f;
                body.Shape = SkillFxLayer.Texture("LeiHeng/Fx_T_Shape_Slash_16");
                body.ShapeRect = new Vector4(0.08f, 0.94f, 0.10f, 0.90f);
                body.Noise = SkillFxLayer.Texture("LeiHeng/fx_t_noise_15_hw");
                body.NoiseScale = new Vector4(0.45f, 1.45f, 0f, 0f);
                body.Chev = new Vector4(3f, 0.86f, 0.65f, 0.24f);
                body.Colors = returning ? RyougiShikiFx.CrimsonBladeRamp : RyougiShikiFx.MysticRefreshRamp;
                body.HotTint = returning ? RyougiShikiFx.PureLipWhite : RyougiShikiFx.IceLipWhite;
                body.AgeCurve = RyougiShikiFx.Line(0f, 0.03f, 0.17f, 0.56f);
                body.ErodeCurve = RyougiShikiFx.Line(0f, 0.06f, 0.17f, 1f);
                body.AlphaCurve = RyougiShikiFx.Line(0f, 0.98f, 0.09f, 0.84f, 0.17f, 0f);
                body.Intensity = returning ? 1.42f : 1.34f;
                body.Cover = 0.90f;

                Vector3 sparkVel = back * UnityEngine.Random.Range(4.0f, 7.6f) + UnityEngine.Random.insideUnitSphere * 1.6f;
                host.EmitShard(knifePos + UnityEngine.Random.insideUnitSphere * 0.22f, sparkVel,
                    returning ? RyougiShikiFx.SeverWhite : RyougiShikiFx.MysticCore,
                    returning ? RyougiShikiFx.CrimsonFlash : RyougiShikiFx.MysticGlint,
                    lifeMin: 0.10f, lifeMax: 0.19f);
                if (returning)
                    host.EmitInkFlake(wakeStart, sparkVel * 0.55f, isCrimson: true, lifeMax: 0.24f);
            }

            Layer.EmitOnce(new SkillFxLayer.Sprite
            {
                Tile = Tile.Star,
                Position = knifePos,
                SizeFrom = Vector2.one * (returning ? 0.44f : 0.36f),
                SizeTo = Vector2.one * (returning ? 0.44f : 0.36f),
                From = returning ? RyougiShikiFx.SeverWhite : RyougiShikiFx.MysticCore,
                To = returning ? RyougiShikiFx.CrimsonFlash : RyougiShikiFx.MysticGlint,
                Cover = 0.26f,
            });
        }

        public void PlayFTurn(UnitViews owner, Unit unit, Vector3 apexGroundPos, Vector3 newDir, float floorY)
        {
            newDir = RyougiShikiFx.FlatDir(newDir);
            Quaternion rot = Quaternion.LookRotation(newDir, Vector3.up);
            Vector3 at = new Vector3(apexGroundPos.x, floorY + 1.10f, apexGroundPos.z);

            // Sculpted 210-deg directional turnaround crescent curving cleanly toward newDir (zero nested circle clutter!)
            var turnArc = host.AnimeRibbon(
                fTurnRingMesh ??= RyougiShikiFxMeshes.BuildAnimeTurnArc("RyougiFTurnArc", 0.96f, 0.36f, FTurnRingLen),
                SkillFxLayer.Anchor.World, 0.28f);
            turnArc.Position = at;
            turnArc.Rotation = rot * Quaternion.Euler(6f, 0f, -8f);
            turnArc.PathLength = turnArc.TrailLength = FTurnRingLen;
            turnArc.HeadSpeed = FTurnRingLen / 0.040f;
            turnArc.HeadStops = true;
            turnArc.GrowTo = 0.28f;
            turnArc.Shape = SkillFxLayer.Texture("LeiHeng/Fx_T_Shape_Slash_16");
            turnArc.ShapeRect = new Vector4(0.06f, 0.94f, 0.10f, 0.90f);
            turnArc.Noise = SkillFxLayer.Texture("Valencina/fx_t_noise_08");
            turnArc.NoiseScale = new Vector4(0.35f, 0.85f, 0f, 0f);
            turnArc.Chev = new Vector4(0f, 0.92f, 0.72f, 0.14f);
            turnArc.Colors = RyougiShikiFx.CrimsonBladeRamp;
            turnArc.HotTint = RyougiShikiFx.PureLipWhite;
            turnArc.AgeCurve = RyougiShikiFx.RefreshRingAge;
            turnArc.ErodeCurve = RyougiShikiFx.RefreshRingErode;
            turnArc.AlphaCurve = RyougiShikiFx.RefreshRingAlpha;
            turnArc.Intensity = 1.44f;
            turnArc.Cover = 0.92f;

            RyougiShikiFx.SpawnMdx(owner, unit, RyougiShikiFx.MdxCutSilver,
                at, rot * Quaternion.Euler(0f, 0f, -20f),
                scale: 1.50f, duration: 0.22f, speedMult: 3.55f, hueShift: RyougiShikiFx.CrimsonHueShiftFromBlue, destroyImmediate: true);

            host.EmitImpactCross(at, 1.55f, 2.55f, 0.22f, 0.24f, RyougiShikiFx.HotScarlet, RyougiShikiFx.DeepCrimson, -20f, cover: 0.92f);
            host.EmitStar(at, newDir * 1.4f, 0.92f, 0.20f, RyougiShikiFx.SeverWhite, RyougiShikiFx.CrimsonFlash, roll: 0f);
            host.EmitGlow(at, 1.80f, 0.18f, RyougiShikiFx.HaloCrimson, RyougiShikiFx.HaloCrimsonEnd);
            Layer.Flash(at, new Color(1.0f, 0.20f, 0.30f), 5.2f, 5.2f, 0.18f);

            for (int i = 0; i < 14; i++)
            {
                float a = (i / 14f) * Mathf.PI * 2f;
                Vector3 tang = new Vector3(Mathf.Cos(a), UnityEngine.Random.Range(-0.15f, 0.35f), Mathf.Sin(a)).normalized;
                bool mystic = i % 3 == 0;
                host.EmitShard(at + tang * 0.28f, (tang * 0.7f + newDir * 0.8f).normalized * UnityEngine.Random.Range(6.2f, 10.8f),
                    mystic ? RyougiShikiFx.MysticCore : RyougiShikiFx.SeverWhite,
                    mystic ? RyougiShikiFx.MysticGlint : RyougiShikiFx.CrimsonFlash, lifeMin: 0.12f, lifeMax: 0.22f);
            }
        }

        public void PlayFHit(UnitViews owner, Unit unit, Vector3 victimPos, Vector3 flyDir, bool returning, float floorY)
        {
            flyDir = RyougiShikiFx.FlatDir(flyDir);
            Quaternion flyRot = Quaternion.LookRotation(flyDir, Vector3.up);
            Vector3 right = flyRot * Vector3.right;
            Vector3 impactPoint = new Vector3(victimPos.x, floorY + 1.08f, victimPos.z);

            // Wide curved spinning cleave across the target: cool Mystic Ice-Blue on outbound pass -> blazing Arterial Crimson on return backstab!
            var main  = fHitMainMesh  ??= RyougiShikiFxMeshes.BuildCalligraphicSlash("RyougiFHitMain",  -76f, +104f, 1.18f, 1.86f, 0.64f, FHitArcLen);
            var under = fHitUnderMesh ??= RyougiShikiFxMeshes.BuildCalligraphicSlash("RyougiFHitUnder", -86f, +112f, 1.20f, 1.96f, 0.90f, FHitArcLen);
            var sheen = fHitSheenMesh ??= RyougiShikiFxMeshes.BuildCalligraphicSlash("RyougiFHitSheen", -58f, +106f, 1.24f, 1.88f, 0.18f, FHitArcLen);
            var whip  = fHitWhipMesh  ??= RyougiShikiFxMeshes.BuildTightEdgeWhip("RyougiFHitWhip",      -60f, +110f, 1.90f, FHitArcLen);

            Quaternion arcRot = flyRot * Quaternion.Euler(returning ? +12f : +18f, -10f, returning ? -18f : +22f);
            host.EmitCalligraphicBladeLayers(
                impactPoint - flyDir * 0.28f, arcRot, FHitArcLen,
                main, under, sheen, whip,
                mainRamp: returning ? RyougiShikiFx.CrimsonBladeRamp : RyougiShikiFx.MysticRefreshRamp,
                life: returning ? 0.34f : 0.29f,
                headTime: 0.036f,
                ageCurve: RyougiShikiFx.SlashAge, erodeCurve: RyougiShikiFx.SlashErode, alphaCurve: RyougiShikiFx.SlashAlpha,
                intensity: returning ? 1.48f : 1.36f);

            RyougiShikiFx.SpawnMdx(owner, unit, RyougiShikiFx.MdxCutSilver,
                impactPoint, flyRot * Quaternion.Euler(0f, 0f, returning ? -24f : +28f),
                scale: returning ? 1.82f : 1.48f, duration: 0.24f, speedMult: 3.35f,
                hueShift: returning ? RyougiShikiFx.CrimsonHueShiftFromBlue : 0f, destroyImmediate: true);

            if (returning)
            {
                RyougiShikiFx.SpawnMdx(owner, unit, RyougiShikiFx.MdxFlashLine,
                    impactPoint + flyDir * 0.25f,
                    flyRot * Quaternion.Euler(90f, 0f, 0f),
                    scale: 0.155f, duration: 0.24f, speedMult: 1.35f, hueShift: RyougiShikiFx.CrimsonHueShiftFromBlue, destroyImmediate: true);
            }

            host.EmitImpactCross(impactPoint, returning ? 2.35f : 1.78f, returning ? 3.70f : 2.75f,
                returning ? 0.29f : 0.22f, returning ? 0.30f : 0.24f,
                returning ? RyougiShikiFx.HotScarlet : RyougiShikiFx.MysticGlint,
                returning ? RyougiShikiFx.DeepCrimson : RyougiShikiFx.MysticCobalt, returning ? -24f : +28f, cover: 0.96f);
            host.EmitCut(impactPoint, returning ? 1.80f : 1.34f, returning ? 2.75f : 2.05f,
                returning ? 0.11f : 0.088f, 0.24f, RyougiShikiFx.ObsidianInk, RyougiShikiFx.ObsidianInk, returning ? -24f : +28f, cover: 0.98f);
            host.EmitStar(impactPoint, flyDir * 1.4f, returning ? 0.94f : 0.68f, 0.20f,
                returning ? RyougiShikiFx.SeverWhite : RyougiShikiFx.MysticCore,
                returning ? RyougiShikiFx.CrimsonFlash : RyougiShikiFx.MysticGlint, roll: -24f);
            host.EmitGlow(impactPoint, returning ? 2.05f : 1.45f, 0.19f,
                returning ? RyougiShikiFx.HaloCrimson : RyougiShikiFx.HaloMystic,
                returning ? RyougiShikiFx.HaloCrimsonEnd : RyougiShikiFx.HaloMysticEnd);
            Layer.Flash(impactPoint + Vector3.up * 0.18f,
                returning ? new Color(1.0f, 0.16f, 0.26f) : new Color(0.28f, 0.76f, 1.00f),
                returning ? 6.2f : 4.0f, returning ? 6.2f : 4.6f, 0.20f);

            int shards = returning ? 15 : 10;
            for (int i = 0; i < shards; i++)
            {
                bool crimsonSpark = returning || (i % 4 == 0);
                bool bright = i % 3 == 0;
                Vector3 dir = (flyDir * 1.35f + right * UnityEngine.Random.Range(-0.65f, 0.65f) + Vector3.up * UnityEngine.Random.Range(-0.22f, 0.50f)).normalized;
                host.EmitShard(impactPoint + dir * 0.10f, dir * UnityEngine.Random.Range(6.8f, 12.2f),
                    crimsonSpark ? (bright ? RyougiShikiFx.SeverWhite : RyougiShikiFx.HotScarlet) : RyougiShikiFx.MysticCore,
                    crimsonSpark ? (bright ? RyougiShikiFx.CrimsonFlash : RyougiShikiFx.DeepCrimson) : RyougiShikiFx.MysticGlint,
                    lifeMin: 0.14f, lifeMax: 0.26f);
                if (i < (returning ? 11 : 6))
                    host.EmitInkFlake(impactPoint, dir * UnityEngine.Random.Range(2.8f, 5.8f), isCrimson: returning || i % 3 == 0, lifeMax: 0.32f);
            }

            if (returning)
                host.EmitGroundCutScar(new Vector3(victimPos.x, floorY, victimPos.z), flyRot * Quaternion.Euler(0f, -20f, 0f));
        }

        public void PlayFArrive(Vector3 targetGroundPos, float floorY)
        {
            Vector3 at = new Vector3(targetGroundPos.x, floorY + 1.05f, targetGroundPos.z);

            var ring = host.AnimeRibbon(
                fArriveRingMesh ??= RyougiShikiFxMeshes.BuildHorizontalCircleRing("RyougiFArriveRing", 0.72f, 0.20f, FArriveRingLen),
                SkillFxLayer.Anchor.World, 0.26f);
            ring.Position = new Vector3(targetGroundPos.x, floorY + 0.16f, targetGroundPos.z);
            ring.Rotation = Quaternion.identity;
            ring.PathLength = ring.TrailLength = FArriveRingLen;
            ring.HeadSpeed = FArriveRingLen / 0.040f;
            ring.HeadStops = true;
            ring.GrowTo = 0.45f;
            ring.Shape = SkillFxLayer.Texture("LeiHeng/Fx_T_Shape_Slash_16");
            ring.ShapeRect = new Vector4(0.06f, 0.94f, 0.10f, 0.90f);
            ring.Noise = SkillFxLayer.Texture("Valencina/fx_t_noise_08");
            ring.NoiseScale = new Vector4(0.36f, 0.85f, 0f, 0f);
            ring.Chev = new Vector4(3f, 0.84f, 0.55f, 0.24f);
            ring.Colors = RyougiShikiFx.CrimsonBladeRamp;
            ring.HotTint = RyougiShikiFx.PureLipWhite;
            ring.AgeCurve = LandRingAge;
            ring.ErodeCurve = LandRingErode;
            ring.AlphaCurve = LandRingAlpha;
            ring.Intensity = 1.36f;
            ring.Cover = 0.88f;

            host.EmitStar(at, Vector3.up * 0.4f, 0.68f, 0.18f, RyougiShikiFx.SeverWhite, RyougiShikiFx.CrimsonFlash, roll: 45f);
            host.EmitGlow(at, 1.35f, 0.17f, RyougiShikiFx.HaloCrimson, RyougiShikiFx.HaloCrimsonEnd);
            for (int i = 0; i < 10; i++)
            {
                float a = (i / 10f) * Mathf.PI * 2f;
                Vector3 v = new Vector3(Mathf.Cos(a) * 4.2f, UnityEngine.Random.Range(0.5f, 2.2f), Mathf.Sin(a) * 4.2f);
                host.EmitShard(at, v, i % 2 == 0 ? RyougiShikiFx.SeverWhite : RyougiShikiFx.BladeWhite,
                    i % 2 == 0 ? RyougiShikiFx.CrimsonFlash : RyougiShikiFx.SilverEdge, lifeMin: 0.11f, lifeMax: 0.20f);
            }
        }

        // ── T: Overhead Falling Knife ───────────────────────────────────────

        public void PlayTToss(Vector3 heroPos, Quaternion heroRot, float floorY)
        {
            Vector3 handPos = new Vector3(heroPos.x, floorY + 1.32f, heroPos.z) + (heroRot * Vector3.right) * 0.18f;

            // Clearly readable vertical Mystic Ice-Blue toss pillar + sparkling wrist release!
            var streak = host.AnimeRibbon(
                tTossStreakMesh ??= RyougiShikiFxMeshes.BuildVerticalStreak("RyougiTTossStreak", TTossLen, 0.30f),
                SkillFxLayer.Anchor.World, 0.28f);
            streak.Position = handPos;
            streak.Rotation = Quaternion.identity;
            streak.PathLength = streak.TrailLength = TTossLen;
            streak.HeadSpeed = TTossLen / 0.040f;
            streak.HeadStops = true;
            streak.Shape = SkillFxLayer.Texture("LeiHeng/Fx_T_Shape_Slash_16");
            streak.ShapeRect = new Vector4(0.06f, 0.94f, 0.10f, 0.90f);
            streak.Noise = SkillFxLayer.Texture("Valencina/fx_t_noise_08");
            streak.NoiseScale = new Vector4(0.30f, 1.15f, 0f, 0f);
            streak.Chev = new Vector4(3f, 0.84f, 0.55f, 0.28f);
            streak.Colors = RyougiShikiFx.MysticRefreshRamp;
            streak.HotTint = RyougiShikiFx.IceLipWhite;
            streak.AgeCurve = RyougiShikiFx.Line(0f, 0.02f, 0.12f, 0.22f, 0.28f, 0.78f);
            streak.ErodeCurve = RyougiShikiFx.Line(0f, 0.04f, 0.14f, 0.18f, 0.28f, 1f);
            streak.AlphaCurve = RyougiShikiFx.Line(0f, 1f, 0.15f, 0.86f, 0.28f, 0f);
            streak.Intensity = 1.40f;
            streak.Cover = 0.88f;

            host.EmitStar(handPos, Vector3.up * 2.6f, 0.72f, 0.20f, RyougiShikiFx.MysticCore, RyougiShikiFx.MysticGlint, roll: 0f);
            host.EmitGlow(handPos, 1.28f, 0.18f, RyougiShikiFx.HaloMystic, RyougiShikiFx.HaloMysticEnd);
            Layer.Flash(handPos + Vector3.up * 0.4f, new Color(0.28f, 0.76f, 1.00f), 3.2f, 4.0f, 0.14f);
            for (int i = 0; i < 10; i++)
            {
                Vector3 v = Vector3.up * UnityEngine.Random.Range(5.4f, 9.6f) + new Vector3(UnityEngine.Random.Range(-1.4f, 1.4f), 0f, UnityEngine.Random.Range(-1.4f, 1.4f));
                host.EmitShard(handPos, v,
                    i % 2 == 0 ? RyougiShikiFx.MysticCore : RyougiShikiFx.BladeWhite,
                    i % 2 == 0 ? RyougiShikiFx.MysticGlint : RyougiShikiFx.SilverEdge, lifeMin: 0.13f, lifeMax: 0.23f);
            }
        }

        /// <summary>Readable vertical plunging spear trailing T's diving tanto (silver-mystic pre-lock, blazing crimson once locked).</summary>
        public void EmitTFallingPlungeTrail(int fallingId, Vector3 knifeAirPos, bool locked)
        {
            if (fallingId == 0) return;
            int slot = FindOrAlloc(tSlots, fallingId);
            tSlots[slot].Ttl = 0.15f;

            if (tSlots[slot].Cooldown <= 0f)
            {
                tSlots[slot].Cooldown = locked ? 0.024f : 0.036f;

                var streak = host.AnimeRibbon(
                    tPlungeTrailMesh ??= RyougiShikiFxMeshes.BuildVerticalStreak("RyougiTPlungeTrail", TPlungeLen, 0.16f),
                    SkillFxLayer.Anchor.World, locked ? 0.15f : 0.11f);
                streak.Position = knifeAirPos + Vector3.up * 0.06f;
                streak.Rotation = Quaternion.identity;
                streak.PathLength = streak.TrailLength = locked ? TPlungeLen : TPlungeLen * 0.65f;
                streak.HeadSpeed = 0f;
                streak.Shape = SkillFxLayer.Texture("LeiHeng/Fx_T_Shape_Slash_16");
                streak.ShapeRect = new Vector4(0.06f, 0.94f, 0.10f, 0.90f);
                streak.Noise = SkillFxLayer.Texture("Valencina/fx_t_noise_08");
                streak.NoiseScale = new Vector4(0.28f, 1.15f, 0f, 0f);
                streak.Chev = new Vector4(3f, 0.80f, 0.50f, 0.28f);
                streak.Colors = locked ? RyougiShikiFx.CrimsonBladeRamp : RyougiShikiFx.MysticRefreshRamp;
                streak.HotTint = locked ? RyougiShikiFx.PureLipWhite : RyougiShikiFx.IceLipWhite;
                streak.AgeCurve = RyougiShikiFx.Line(0f, 0.04f, locked ? 0.15f : 0.11f, 0.78f);
                streak.ErodeCurve = RyougiShikiFx.Line(0f, 0.10f, locked ? 0.15f : 0.11f, 1f);
                streak.AlphaCurve = RyougiShikiFx.Line(0f, locked ? 0.94f : 0.76f, locked ? 0.15f : 0.11f, 0f);
                streak.Intensity = locked ? 1.44f : 1.18f;
                streak.Cover = locked ? 0.86f : 0.68f;

                host.EmitShard(knifeAirPos + Vector3.up * 0.24f, Vector3.up * UnityEngine.Random.Range(2.4f, 4.8f) + UnityEngine.Random.insideUnitSphere * 0.65f,
                    locked ? RyougiShikiFx.SeverWhite : RyougiShikiFx.MysticCore,
                    locked ? RyougiShikiFx.CrimsonFlash : RyougiShikiFx.MysticGlint, lifeMin: 0.09f, lifeMax: 0.16f);
            }

            Layer.EmitOnce(new SkillFxLayer.Sprite
            {
                Tile = Tile.Star,
                Position = knifeAirPos,
                SizeFrom = Vector2.one * (locked ? 0.42f : 0.30f),
                SizeTo = Vector2.one * (locked ? 0.42f : 0.30f),
                From = locked ? RyougiShikiFx.SeverWhite : RyougiShikiFx.MysticCore,
                To = locked ? RyougiShikiFx.CrimsonFlash : RyougiShikiFx.MysticGlint,
                Cover = 0.24f,
            });
        }

        public void PlayTLand(UnitViews owner, Unit unit, Vector3 groundPos, Vector3 forward)
        {
            forward = RyougiShikiFx.FlatDir(forward);
            Quaternion fwdRot = Quaternion.LookRotation(forward, Vector3.up);
            Vector3 topPos = groundPos + Vector3.up * TLandCoreLen;

            // Crisp vertical plunge spear into the floor + crimson ground impact ring!
            var core = host.AnimeRibbon(
                tLandCoreMesh ??= RyougiShikiFxMeshes.BuildVerticalStreak("RyougiTLandCore", TLandCoreLen, 0.34f),
                SkillFxLayer.Anchor.World, 0.24f);
            core.Position = topPos;
            core.Rotation = Quaternion.Euler(180f, 0f, 0f);
            core.PathLength = core.TrailLength = TLandCoreLen;
            core.HeadSpeed = TLandCoreLen / 0.022f;
            core.HeadStops = true;
            core.Shape = SkillFxLayer.Texture("LeiHeng/Fx_T_Shape_Slash_16");
            core.ShapeRect = new Vector4(0.06f, 0.94f, 0.10f, 0.90f);
            core.Noise = SkillFxLayer.Texture("Valencina/fx_t_noise_08");
            core.NoiseScale = new Vector4(0.28f, 1.15f, 0f, 0f);
            core.Chev = new Vector4(3f, 0.86f, 0.58f, 0.28f);
            core.Colors = RyougiShikiFx.CrimsonBladeRamp;
            core.HotTint = RyougiShikiFx.PureLipWhite;
            core.AgeCurve = RyougiShikiFx.Line(0f, 0.02f, 0.10f, 0.22f, 0.24f, 0.88f);
            core.ErodeCurve = RyougiShikiFx.Line(0f, 0.04f, 0.12f, 0.20f, 0.24f, 1f);
            core.AlphaCurve = RyougiShikiFx.Line(0f, 1f, 0.12f, 0.88f, 0.24f, 0f);
            core.Intensity = 1.46f;
            core.Cover = 0.90f;

            var ring = host.AnimeRibbon(
                tLandRingMesh ??= RyougiShikiFxMeshes.BuildHorizontalCircleRing("RyougiTLandRing", 0.90f, 0.24f, TLandRingLen),
                SkillFxLayer.Anchor.World, 0.30f);
            ring.Position = groundPos + Vector3.up * 0.09f;
            ring.Rotation = fwdRot;
            ring.PathLength = ring.TrailLength = TLandRingLen;
            ring.HeadSpeed = TLandRingLen / 0.040f;
            ring.HeadStops = true;
            ring.GrowTo = 0.50f;
            ring.Shape = SkillFxLayer.Texture("LeiHeng/Fx_T_Shape_Slash_16");
            ring.ShapeRect = new Vector4(0.06f, 0.94f, 0.10f, 0.90f);
            ring.Noise = SkillFxLayer.Texture("Valencina/fx_t_noise_08");
            ring.NoiseScale = new Vector4(0.38f, 0.90f, 0f, 0f);
            ring.Chev = new Vector4(3f, 0.86f, 0.55f, 0.24f);
            ring.Colors = RyougiShikiFx.CrimsonBladeRamp;
            ring.HotTint = RyougiShikiFx.PureLipWhite;
            ring.AgeCurve = LandRingAge;
            ring.ErodeCurve = LandRingErode;
            ring.AlphaCurve = LandRingAlpha;
            ring.Intensity = 1.40f;
            ring.Cover = 0.90f;

            RyougiShikiFx.SpawnMdx(owner, unit, RyougiShikiFx.MdxCutSilver,
                groundPos + Vector3.up * 0.28f,
                fwdRot * Quaternion.Euler(0f, 0f, 88f),
                scale: 1.42f, duration: 0.22f, speedMult: 3.55f, hueShift: RyougiShikiFx.CrimsonHueShiftFromBlue, destroyImmediate: true);

            host.EmitStar(groundPos + Vector3.up * 0.16f, Vector3.up * 0.6f, 0.74f, 0.19f, RyougiShikiFx.SeverWhite, RyougiShikiFx.CrimsonFlash, roll: 45f);
            host.EmitGlow(groundPos + Vector3.up * 0.14f, 1.50f, 0.18f, RyougiShikiFx.HaloCrimson, RyougiShikiFx.HaloCrimsonEnd);
            Layer.Flash(groundPos + Vector3.up * 0.25f, new Color(1.0f, 0.18f, 0.26f), 4.4f, 4.8f, 0.16f);
            host.EmitGroundCutScar(groundPos, fwdRot);

            for (int i = 0; i < 12; i++)
            {
                float a = (i / 12f) * Mathf.PI * 2f;
                Vector3 v = new Vector3(Mathf.Cos(a) * 4.4f, UnityEngine.Random.Range(2.4f, 5.6f), Mathf.Sin(a) * 4.4f);
                host.EmitShard(groundPos + Vector3.up * 0.08f, v,
                    i % 2 == 0 ? RyougiShikiFx.SeverWhite : RyougiShikiFx.BladeWhite,
                    i % 2 == 0 ? RyougiShikiFx.CrimsonFlash : RyougiShikiFx.SilverEdge, lifeMin: 0.12f, lifeMax: 0.22f);
            }
        }
    }
}
