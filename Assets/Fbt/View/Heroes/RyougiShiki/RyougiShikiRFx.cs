using Fbt.Core;
using UnityEngine;
using Tile = Fbt.View.SkillFxTile;

namespace Fbt.View
{
    /// <summary>
    /// Stylized Kara no Kyoukai × MBAACC VFX for Ryougi Shiki's <c>R</c> ("Четыре шага к разрыву"):
    /// escalating 1→2→3 full-width cel-anime slashes, towering skyward uppercut, moonlight-silver &amp; crimson air-vault,
    /// distance-clamped mid-air knife throw wake, and Mystic Eyes cross-flare + 3D Death-Line fracture finisher.
    /// Shares the exact <see cref="SkillFxLayer"/>, <c>Fbt/RyougiAnimeRibbon</c> material, and palette owned by <see cref="RyougiShikiFx"/>.
    /// </summary>
    internal sealed class RyougiShikiRFx
    {
        static readonly AnimationCurve LaunchAge        = RyougiShikiFx.Line(0f, 0.04f, 0.12f, 0.16f, 0.26f, 0.56f, 0.40f, 0.96f);
        static readonly AnimationCurve LaunchErode      = RyougiShikiFx.Line(0f, 0.06f, 0.12f, 0.16f, 0.27f, 0.54f, 0.40f, 1f);
        static readonly AnimationCurve LaunchAlpha      = RyougiShikiFx.Line(0f, 1f, 0.22f, 0.94f, 0.40f, 0f);

        static readonly AnimationCurve VaultAge         = RyougiShikiFx.Line(0f, 0.02f, 0.16f, 0.22f, 0.40f, 0.88f);
        static readonly AnimationCurve VaultErode       = RyougiShikiFx.Line(0f, 0.04f, 0.20f, 0.16f, 0.40f, 1f);
        static readonly AnimationCurve VaultAlpha       = RyougiShikiFx.Line(0f, 0f, 0.045f, 0.96f, 0.26f, 0.78f, 0.40f, 0f);

        static readonly AnimationCurve KickRingAge      = RyougiShikiFx.Line(0f, 0.04f, 0.16f, 0.30f, 0.32f, 0.90f);
        static readonly AnimationCurve KickRingErode    = RyougiShikiFx.Line(0f, 0.05f, 0.16f, 0.18f, 0.32f, 1f);
        static readonly AnimationCurve KickRingAlpha    = RyougiShikiFx.Line(0f, 0.98f, 0.18f, 0.82f, 0.32f, 0f);

        static readonly AnimationCurve SeverRiftAge     = RyougiShikiFx.Line(0f, 0.04f, 0.10f, 0.16f, 0.28f, 0.54f, 0.42f, 0.92f);
        static readonly AnimationCurve SeverRiftErode   = RyougiShikiFx.Line(0f, 0.03f, 0.20f, 0.10f, 0.34f, 0.54f, 0.42f, 1f);
        static readonly AnimationCurve SeverRiftAlpha   = RyougiShikiFx.Line(0f, 1f, 0.22f, 0.94f, 0.34f, 0.50f, 0.42f, 0f);

        static readonly AnimationCurve SeverCoreAge     = RyougiShikiFx.Line(0f, 0.00f, 0.09f, 0.08f, 0.24f, 0.46f, 0.36f, 0.85f);
        static readonly AnimationCurve SeverCoreErode   = RyougiShikiFx.Line(0f, 0f, 0.18f, 0.08f, 0.36f, 1f);
        static readonly AnimationCurve SeverCoreAlpha   = RyougiShikiFx.Line(0f, 1f, 0.17f, 0.92f, 0.29f, 0.46f, 0.36f, 0f);

        static readonly AnimationCurve CounterRiftAge   = RyougiShikiFx.Line(0f, 0.02f, 0.12f, 0.20f, 0.26f, 0.60f, 0.36f, 0.90f);
        static readonly AnimationCurve CounterRiftErode = RyougiShikiFx.Line(0f, 0.04f, 0.16f, 0.14f, 0.36f, 1f);
        static readonly AnimationCurve CounterRiftAlpha = RyougiShikiFx.Line(0f, 1f, 0.17f, 0.88f, 0.28f, 0.42f, 0.36f, 0f);

        static Mesh slashMain1, slashUnder1, slashSheen1, slashWhip1;
        static Mesh slashMain2, slashUnder2, slashSheen2, slashWhip2;
        static Mesh slashMain3, slashUnder3, slashSheen3, slashWhip3;
        static Mesh launchArcMain, launchArcUnder, launchArcSheen, launchArcWhip;
        static Mesh vaultKickRingMesh, vaultStreamMesh, vaultCrimsonThreadMesh;
        static Mesh knifeWakeUnderMesh, knifeGlowWakeMesh, knifeSpineWakeMesh;
        static Mesh severMainMesh, severCoreMesh, severCounterMesh;

        const float SlashLen1 = 4.35f;
        const float SlashLen2 = 4.75f;
        const float SlashLen3 = 5.45f;
        const float LaunchArcLen = 5.35f;
        const float VaultKickLen = 2.85f;
        const float VaultStreamLen = 3.50f;
        const float KnifeWakeLen = 2.45f;
        const float SeverMainLen = 3.65f;
        const float SeverCounterLen = 2.15f;

        readonly RyougiShikiFx host;
        float knifeWakeCooldown;

        public RyougiShikiRFx(RyougiShikiFx host) => this.host = host;

        SkillFxLayer Layer => host.layer;

        public void Clear() => knifeWakeCooldown = 0f;

        public void Tick(float dt)
        {
            if (knifeWakeCooldown > 0f) knifeWakeCooldown = Mathf.Max(0f, knifeWakeCooldown - dt);
        }

        public static void DisposeSharedAssets()
        {
            ViewRuntimeUtils.DestroySafe(ref slashMain1);
            ViewRuntimeUtils.DestroySafe(ref slashUnder1);
            ViewRuntimeUtils.DestroySafe(ref slashSheen1);
            ViewRuntimeUtils.DestroySafe(ref slashWhip1);
            ViewRuntimeUtils.DestroySafe(ref slashMain2);
            ViewRuntimeUtils.DestroySafe(ref slashUnder2);
            ViewRuntimeUtils.DestroySafe(ref slashSheen2);
            ViewRuntimeUtils.DestroySafe(ref slashWhip2);
            ViewRuntimeUtils.DestroySafe(ref slashMain3);
            ViewRuntimeUtils.DestroySafe(ref slashUnder3);
            ViewRuntimeUtils.DestroySafe(ref slashSheen3);
            ViewRuntimeUtils.DestroySafe(ref slashWhip3);
            ViewRuntimeUtils.DestroySafe(ref launchArcMain);
            ViewRuntimeUtils.DestroySafe(ref launchArcUnder);
            ViewRuntimeUtils.DestroySafe(ref launchArcSheen);
            ViewRuntimeUtils.DestroySafe(ref launchArcWhip);
            ViewRuntimeUtils.DestroySafe(ref vaultKickRingMesh);
            ViewRuntimeUtils.DestroySafe(ref vaultStreamMesh);
            ViewRuntimeUtils.DestroySafe(ref vaultCrimsonThreadMesh);
            ViewRuntimeUtils.DestroySafe(ref knifeWakeUnderMesh);
            ViewRuntimeUtils.DestroySafe(ref knifeGlowWakeMesh);
            ViewRuntimeUtils.DestroySafe(ref knifeSpineWakeMesh);
            ViewRuntimeUtils.DestroySafe(ref severMainMesh);
            ViewRuntimeUtils.DestroySafe(ref severCoreMesh);
            ViewRuntimeUtils.DestroySafe(ref severCounterMesh);
        }

        // ── R Cast Windup: Restrained Mystic Eyes Awakening Glint ───────────

        public void PlayRCastGlint(Vector3 heroPos, Quaternion heroRot)
        {
            Vector3 fwd = heroRot * Vector3.forward;
            Vector3 right = heroRot * Vector3.right;
            Vector3 eyePos = heroPos + Vector3.up * 1.46f + fwd * 0.14f;
            Vector3 bladeCoil = heroPos + Vector3.up * 0.88f + right * 0.38f - fwd * 0.14f;

            host.EmitStar(eyePos, fwd * 0.25f, 0.62f, 0.17f, RyougiShikiFx.MysticCore, RyougiShikiFx.MysticGlint, roll: 0f);
            host.EmitGlow(eyePos, 1.18f, 0.16f, RyougiShikiFx.HaloMystic, RyougiShikiFx.HaloMysticEnd);
            host.EmitStar(bladeCoil, fwd * 0.45f, 0.42f, 0.16f, RyougiShikiFx.BladeWhite, RyougiShikiFx.SilverEdge, roll: 18f);
        }

        // ── R Beats 1–3: Escalating Full-Width MBAACC Cel Slashes ("Ichi! / Ni no! / San!") ──

        public void PlayRThrust(UnitViews owner, Unit unit, int index, Vector3 casterPos, Vector3 forward, Vector3 hitPos, float groundY)
        {
            forward = RyougiShikiFx.FlatDir(forward);
            Quaternion fwdRot = Quaternion.LookRotation(forward, Vector3.up);
            Vector3 right = fwdRot * Vector3.right;
            float hitH = index == 0 ? 0.96f : (index == 1 ? 0.84f : 0.92f);
            Vector3 impactPoint = new Vector3(hitPos.x, groundY + hitH, hitPos.z);
            Vector3 slashOrigin = casterPos + Vector3.up * hitH + forward * (index == 2 ? 0.08f : 0.04f);

            Mesh mainMesh, underMesh, sheenMesh, whipMesh;
            float arcLen, fromDeg, toDeg, debrisR;
            Quaternion arcRot;

            if (index == 0)
            {
                fromDeg = -74f; toDeg = +116f; debrisR = 1.62f; arcLen = SlashLen1;
                mainMesh  = slashMain1  ??= RyougiShikiFxMeshes.BuildCalligraphicSlash("RyougiS1Main",  fromDeg, toDeg, 1.18f, 1.68f, 0.72f, arcLen);
                underMesh = slashUnder1 ??= RyougiShikiFxMeshes.BuildCalligraphicSlash("RyougiS1Under", fromDeg - 10f, toDeg + 8f, 1.20f, 1.78f, 0.96f, arcLen);
                sheenMesh = slashSheen1 ??= RyougiShikiFxMeshes.BuildCalligraphicSlash("RyougiS1Sheen", fromDeg + 18f, toDeg + 4f, 1.24f, 1.71f, 0.17f, arcLen);
                whipMesh  = slashWhip1  ??= RyougiShikiFxMeshes.BuildTightEdgeWhip("RyougiS1Whip",      fromDeg + 16f, toDeg + 10f, 1.72f, arcLen);
                arcRot = fwdRot * Quaternion.Euler(+18f, -12f, -20f);
            }
            else if (index == 1)
            {
                fromDeg = +130f; toDeg = -72f; debrisR = 1.76f; arcLen = SlashLen2;
                mainMesh  = slashMain2  ??= RyougiShikiFxMeshes.BuildCalligraphicSlash("RyougiS2Main",  fromDeg, toDeg, 1.28f, 1.82f, 0.78f, arcLen);
                underMesh = slashUnder2 ??= RyougiShikiFxMeshes.BuildCalligraphicSlash("RyougiS2Under", fromDeg + 10f, toDeg - 8f, 1.30f, 1.94f, 1.04f, arcLen);
                sheenMesh = slashSheen2 ??= RyougiShikiFxMeshes.BuildCalligraphicSlash("RyougiS2Sheen", fromDeg - 18f, toDeg - 4f, 1.34f, 1.86f, 0.19f, arcLen);
                whipMesh  = slashWhip2  ??= RyougiShikiFxMeshes.BuildTightEdgeWhip("RyougiS2Whip",      fromDeg - 16f, toDeg - 10f, 1.87f, arcLen);
                arcRot = fwdRot * Quaternion.Euler(-18f, +16f, +14f);
            }
            else
            {
                fromDeg = -120f; toDeg = +114f; debrisR = 1.94f; arcLen = SlashLen3;
                mainMesh  = slashMain3  ??= RyougiShikiFxMeshes.BuildCalligraphicSlash("RyougiS3Main",  fromDeg, toDeg, 1.38f, 2.02f, 0.86f, arcLen);
                underMesh = slashUnder3 ??= RyougiShikiFxMeshes.BuildCalligraphicSlash("RyougiS3Under", fromDeg - 10f, toDeg + 8f, 1.40f, 2.14f, 1.12f, arcLen);
                sheenMesh = slashSheen3 ??= RyougiShikiFxMeshes.BuildCalligraphicSlash("RyougiS3Sheen", fromDeg + 18f, toDeg + 4f, 1.44f, 2.05f, 0.21f, arcLen);
                whipMesh  = slashWhip3  ??= RyougiShikiFxMeshes.BuildTightEdgeWhip("RyougiS3Whip",      fromDeg + 16f, toDeg + 10f, 2.06f, arcLen);
                arcRot = fwdRot * Quaternion.Euler(+8f, 0f, +10f);
            }

            host.EmitCalligraphicBladeLayers(
                slashOrigin, arcRot, arcLen,
                mainMesh, underMesh, sheenMesh, whipMesh,
                mainRamp: index == 0 ? RyougiShikiFx.DarkRubyBladeRamp : RyougiShikiFx.CrimsonBladeRamp,
                life: index == 0 ? 0.30f : (index == 1 ? 0.32f : 0.36f),
                headTime: 0.040f,
                ageCurve: index == 0 ? RyougiShikiFx.Slash1Age : RyougiShikiFx.SlashAge,
                erodeCurve: RyougiShikiFx.SlashErode,
                alphaCurve: RyougiShikiFx.SlashAlpha,
                intensity: index == 0 ? 1.36f : (index == 1 ? 1.44f : 1.54f));

            if (index == 0)
            {
                RyougiShikiFx.SpawnMdx(owner, unit, RyougiShikiFx.MdxCutSilver,
                    impactPoint - forward * 0.04f,
                    fwdRot * Quaternion.Euler(0f, 0f, -34f),
                    scale: 1.65f, duration: 0.24f, speedMult: 3.40f, hueShift: RyougiShikiFx.CrimsonHueShiftFromBlue, destroyImmediate: true);

                host.EmitImpactCross(impactPoint, 2.15f, 3.35f, 0.26f, 0.27f, RyougiShikiFx.HotScarlet, RyougiShikiFx.DeepCrimson, -34f, cover: 0.96f);
                host.EmitCut(impactPoint, 1.65f, 2.60f, 0.10f, 0.22f, RyougiShikiFx.ObsidianInk, RyougiShikiFx.ObsidianInk, -34f, cover: 0.98f);
                host.EmitStar(impactPoint, forward * 0.9f, 0.80f, 0.18f, RyougiShikiFx.SeverWhite, RyougiShikiFx.CrimsonFlash, roll: -34f);
                host.EmitGlow(impactPoint, 1.75f, 0.17f, RyougiShikiFx.HaloCrimson, RyougiShikiFx.HaloCrimsonEnd);
                Layer.Flash(impactPoint + Vector3.up * 0.22f, new Color(1.0f, 0.20f, 0.28f), 4.6f, 5.2f, 0.18f);

                host.EmitArcDebris(slashOrigin, arcRot, fromDeg, toDeg, debrisR, shards: 13, flakes: 14);
                host.EmitGroundCutScar(new Vector3(hitPos.x, groundY, hitPos.z), fwdRot * Quaternion.Euler(0f, -34f, 0f));
            }
            else if (index == 1)
            {
                RyougiShikiFx.SpawnMdx(owner, unit, RyougiShikiFx.MdxCutSilver,
                    impactPoint - forward * 0.04f,
                    fwdRot * Quaternion.Euler(0f, 0f, +38f),
                    scale: 1.78f, duration: 0.24f, speedMult: 3.35f, hueShift: RyougiShikiFx.CrimsonHueShiftFromBlue, destroyImmediate: true);

                RyougiShikiFx.SpawnMdx(owner, unit, RyougiShikiFx.MdxFlashLine,
                    impactPoint,
                    fwdRot * Quaternion.Euler(0f, -52f, +34f),
                    scale: 0.140f, duration: 0.24f, speedMult: 1.40f, hueShift: RyougiShikiFx.CrimsonHueShiftFromBlue, destroyImmediate: true);

                host.EmitImpactCross(impactPoint, 2.45f, 3.80f, 0.30f, 0.29f, RyougiShikiFx.HotScarlet, RyougiShikiFx.DeepCrimson, +38f, cover: 0.97f);
                host.EmitCut(impactPoint, 1.88f, 2.95f, 0.115f, 0.24f, RyougiShikiFx.ObsidianInk, RyougiShikiFx.ObsidianInk, +38f, cover: 0.98f);
                host.EmitStar(impactPoint, forward * 1.0f, 0.92f, 0.20f, RyougiShikiFx.SeverWhite, RyougiShikiFx.CrimsonFlash, roll: +38f);
                host.EmitGlow(impactPoint, 2.05f, 0.19f, RyougiShikiFx.HaloCrimson, RyougiShikiFx.HaloCrimsonEnd);
                Layer.Flash(impactPoint + Vector3.up * 0.22f, new Color(1.0f, 0.16f, 0.26f), 5.6f, 5.8f, 0.20f);

                host.EmitArcDebris(slashOrigin, arcRot, fromDeg, toDeg, debrisR, shards: 15, flakes: 16);
                host.EmitGroundCutScar(new Vector3(hitPos.x, groundY, hitPos.z), fwdRot * Quaternion.Euler(0f, +38f, 0f));
            }
            else
            {
                RyougiShikiFx.SpawnMdx(owner, unit, RyougiShikiFx.MdxCutSilver,
                    impactPoint - forward * 0.04f,
                    fwdRot * Quaternion.Euler(0f, 0f, -24f),
                    scale: 1.90f, duration: 0.26f, speedMult: 3.30f, hueShift: RyougiShikiFx.CrimsonHueShiftFromBlue, destroyImmediate: true);

                RyougiShikiFx.SpawnMdx(owner, unit, RyougiShikiFx.MdxFlashLine,
                    impactPoint,
                    fwdRot * Quaternion.Euler(0f, 62f, -22f),
                    scale: 0.165f, duration: 0.26f, speedMult: 1.30f, hueShift: RyougiShikiFx.CrimsonHueShiftFromBlue, destroyImmediate: true);

                host.EmitImpactCross(impactPoint, 2.75f, 4.20f, 0.34f, 0.32f, RyougiShikiFx.HotScarlet, RyougiShikiFx.DeepCrimson, -24f, cover: 0.97f);
                host.EmitCut(impactPoint, 2.15f, 3.30f, 0.125f, 0.26f, RyougiShikiFx.ObsidianInk, RyougiShikiFx.ObsidianInk, -24f, cover: 0.98f);
                host.EmitStar(impactPoint, forward * 1.1f, 1.05f, 0.22f, RyougiShikiFx.SeverWhite, RyougiShikiFx.CrimsonFlash, roll: -24f);
                host.EmitGlow(impactPoint, 2.35f, 0.21f, RyougiShikiFx.HaloCrimson, RyougiShikiFx.HaloCrimsonEnd);
                Layer.Flash(impactPoint + Vector3.up * 0.25f, new Color(1.0f, 0.14f, 0.24f), 6.8f, 6.6f, 0.22f);

                host.EmitArcDebris(slashOrigin, arcRot, fromDeg, toDeg, debrisR, shards: 18, flakes: 18);
                host.EmitGroundCutScar(new Vector3(hitPos.x, groundY, hitPos.z), fwdRot * Quaternion.Euler(0f, -22f, 0f));
                host.EmitGroundCutScar(new Vector3(hitPos.x, groundY + 0.005f, hitPos.z), fwdRot * Quaternion.Euler(0f, +46f, 0f));
            }

            int shardCount = index == 0 ? 10 : (index == 1 ? 12 : 15);
            for (int i = 0; i < shardCount; i++)
            {
                bool crimsonShard = i % 3 != 0;
                Vector3 dir = (forward * 1.10f + right * (index == 1 ? -0.45f : 0.45f) + UnityEngine.Random.insideUnitSphere * 0.45f).normalized;
                host.EmitShard(
                    impactPoint + dir * UnityEngine.Random.Range(0.05f, 0.20f),
                    dir * UnityEngine.Random.Range(6.2f, 11.2f),
                    crimsonShard ? RyougiShikiFx.SeverWhite : RyougiShikiFx.BladeWhite,
                    crimsonShard ? RyougiShikiFx.CrimsonFlash : RyougiShikiFx.SilverEdge,
                    lifeMin: 0.14f, lifeMax: 0.26f);
            }

            host.EmitStepScuff(new Vector3(casterPos.x, groundY + 0.035f, casterPos.z), fwdRot);
        }

        // ── R Beat 4: Towering Skyward Arterial-Crimson & Midnight-Indigo Uppercut ("Hanero! / Tobe!") ──

        public void PlayRLaunch(UnitViews owner, Unit unit, Vector3 casterPos, Vector3 forward, Vector3 hitPos, float groundY)
        {
            forward = RyougiShikiFx.FlatDir(forward);
            Quaternion fwdRot = Quaternion.LookRotation(forward, Vector3.up);
            Vector3 impactBase = new Vector3(hitPos.x, groundY, hitPos.z);
            Vector3 impactMid = impactBase + Vector3.up * 1.25f;

            var mainMesh  = launchArcMain  ??= RyougiShikiFxMeshes.BuildToweringLaunchArc("RyougiLaunchMain",  rMul: 1.08f, wMul: 1.14f, singlePlane: false, LaunchArcLen);
            var underMesh = launchArcUnder ??= RyougiShikiFxMeshes.BuildToweringLaunchArc("RyougiLaunchUnder", rMul: 1.14f, wMul: 1.48f, singlePlane: false, LaunchArcLen);
            var sheenMesh = launchArcSheen ??= RyougiShikiFxMeshes.BuildToweringLaunchArc("RyougiLaunchSheen", rMul: 1.10f, wMul: 0.22f, singlePlane: true, LaunchArcLen);
            var whipMesh  = launchArcWhip  ??= RyougiShikiFxMeshes.BuildToweringLaunchSingleWhip(LaunchArcLen);

            host.EmitCalligraphicBladeLayers(
                casterPos + Vector3.up * 0.06f, fwdRot, LaunchArcLen,
                mainMesh, underMesh, sheenMesh, whipMesh,
                mainRamp: RyougiShikiFx.CrimsonBladeRamp,
                life: 0.40f,
                headTime: 0.044f,
                ageCurve: LaunchAge,
                erodeCurve: LaunchErode,
                alphaCurve: LaunchAlpha,
                intensity: 1.44f);

            host.EmitAnimeSonicBurst(impactBase + Vector3.up * 0.22f, fwdRot * Quaternion.Euler(+75f, 0f, 0f), radius: 1.05f, isCrimson: true);

            RyougiShikiFx.SpawnMdx(owner, unit, RyougiShikiFx.MdxFlashLine,
                impactMid + Vector3.up * 0.55f,
                fwdRot * Quaternion.Euler(-68f, 0f, 0f),
                scale: 0.180f, duration: 0.28f, speedMult: 1.30f, hueShift: RyougiShikiFx.CrimsonHueShiftFromBlue, destroyImmediate: true);

            RyougiShikiFx.SpawnMdx(owner, unit, RyougiShikiFx.MdxCutSilver,
                impactMid + Vector3.up * 0.20f,
                fwdRot * Quaternion.Euler(0f, 0f, +76f),
                scale: 1.85f, duration: 0.24f, speedMult: 3.35f, hueShift: RyougiShikiFx.CrimsonHueShiftFromBlue, destroyImmediate: true);

            host.EmitImpactCross(impactMid + Vector3.up * 0.24f, 2.75f, 4.30f, 0.32f, 0.34f, RyougiShikiFx.HotScarlet, RyougiShikiFx.DeepCrimson, +76f, cover: 0.96f);
            host.EmitCut(impactMid + Vector3.up * 0.24f, 2.15f, 3.40f, 0.12f, 0.26f, RyougiShikiFx.ObsidianInk, RyougiShikiFx.ObsidianInk, +76f, cover: 0.98f);
            host.EmitStar(impactMid, Vector3.up * 2.4f, 1.08f, 0.22f, RyougiShikiFx.SeverWhite, RyougiShikiFx.CrimsonFlash, roll: 0f);
            host.EmitGlow(impactMid, 2.45f, 0.22f, RyougiShikiFx.HaloCrimson, RyougiShikiFx.HaloCrimsonEnd);
            Layer.Flash(impactMid, new Color(1.0f, 0.16f, 0.24f), 7.6f, 7.0f, 0.24f);

            Vector3 launchOrigin = casterPos + Vector3.up * 0.06f + fwdRot * new Vector3(0f, 0.62f, 0.24f);
            Quaternion launchTilt = fwdRot * Quaternion.Euler(0f, -10f, +16f);
            for (int i = 0; i < 18; i++)
            {
                float f = UnityEngine.Random.Range(0.16f, 0.96f);
                float ang = Mathf.Lerp(-36f, +116f, f) * Mathf.Deg2Rad;
                Vector3 localDir = new Vector3(0f, Mathf.Sin(ang) * 1.18f, Mathf.Cos(ang) * 1.02f);
                Vector3 worldPos = launchOrigin + launchTilt * (localDir * Mathf.Lerp(1.34f, 1.78f, Mathf.Sin(f * Mathf.PI)));
                Vector3 upTang = (launchTilt * new Vector3(0f, Mathf.Cos(ang), -Mathf.Sin(ang))).normalized;
                Vector3 outward = (launchTilt * localDir).normalized;
                bool brightRim = (i % 4 == 0);
                host.EmitShard(worldPos, upTang * UnityEngine.Random.Range(6.8f, 10.6f) + outward * UnityEngine.Random.Range(0.65f, 1.35f),
                    brightRim ? RyougiShikiFx.SeverWhite : RyougiShikiFx.HotScarlet,
                    brightRim ? RyougiShikiFx.CrimsonFlash : RyougiShikiFx.DeepCrimson,
                    delay: f * 0.036f, lifeMin: 0.16f, lifeMax: 0.28f);
                if (i < 14)
                    host.EmitInkFlake(worldPos - outward * 0.14f, upTang * 3.4f + outward * 1.2f + Vector3.up * 1.4f, isCrimson: i % 3 != 0, delay: f * 0.038f + 0.012f, lifeMax: 0.32f);
            }

            for (int c = 0; c < 3; c++)
                host.EmitGroundCutScar(impactBase + Vector3.up * (c * 0.004f), fwdRot * Quaternion.Euler(0f, -45f + c * 58f, 0f));

            host.EmitStepScuff(impactBase + Vector3.up * 0.035f, fwdRot);
        }

        // ── R Beat 5: Weightless Backward Air-Vault (Moonlight-Silver Wind Silk + Razor Crimson Thread) ──

        public void PlayRVault(UnitViews owner, Unit unit, Vector3 takeoffPos, Vector3 lookForward, Vector3 vaultBackDir, float groundY)
        {
            lookForward = RyougiShikiFx.FlatDir(lookForward);
            vaultBackDir = RyougiShikiFx.FlatDir(vaultBackDir);
            Quaternion backRot = Quaternion.LookRotation(vaultBackDir, Vector3.up);
            Vector3 takeoffBase = new Vector3(takeoffPos.x, groundY, takeoffPos.z);
            Vector3 kickSpot = takeoffBase + Vector3.up * 0.68f + lookForward * 0.18f;

            // 1. Crisp 2D-anime takeoff shock crescent (replaces grey WC3 wind cone & white-qiquan ring!)
            host.EmitAnimeSonicBurst(kickSpot + vaultBackDir * 0.25f, backRot * Quaternion.Euler(-16f, 0f, 0f), radius: 0.92f, isCrimson: false);

            // 2. High-contrast obsidian-crimson push-off ring angled so it opens as a dynamic 3D ellipse
            var kickRing = host.AnimeRibbon(
                vaultKickRingMesh ??= RyougiShikiFxMeshes.BuildVaultPushOffRing(VaultKickLen),
                SkillFxLayer.Anchor.World, 0.32f);
            kickRing.Position = kickSpot + vaultBackDir * 0.25f;
            kickRing.Rotation = backRot * Quaternion.Euler(-28f, +24f, 0f);
            kickRing.PathLength = kickRing.TrailLength = VaultKickLen;
            kickRing.HeadSpeed = VaultKickLen / 0.048f;
            kickRing.HeadStops = true;
            kickRing.GrowTo = 0.34f;
            kickRing.Shape = SkillFxLayer.Texture("LeiHeng/Fx_T_Shape_Slash_16");
            kickRing.ShapeRect = new Vector4(0.08f, 0.93f, 0.10f, 0.88f);
            kickRing.Noise = SkillFxLayer.Texture("Valencina/fx_t_noise_08");
            kickRing.NoiseScale = new Vector4(0.35f, 0.75f, 0f, 0f);
            kickRing.Chev = new Vector4(3f, 0.84f, 0.55f, 0.22f);
            kickRing.Colors = RyougiShikiFx.KickInkRamp;
            kickRing.HotTint = RyougiShikiFx.PureLipWhite;
            kickRing.AgeCurve = KickRingAge;
            kickRing.ErodeCurve = KickRingErode;
            kickRing.AlphaCurve = KickRingAlpha;
            kickRing.Intensity = 1.32f;
            kickRing.Cover = 0.88f;

            // 3. Sleek moonlight-silver wind streams + bold razor crimson thread echoing her red jacket
            var streams = host.AnimeRibbon(
                vaultStreamMesh ??= RyougiShikiFxMeshes.BuildElevatedVaultStreams(VaultStreamLen),
                SkillFxLayer.Anchor.World, 0.40f);
            streams.Position = takeoffBase;
            streams.Rotation = backRot;
            streams.PathLength = VaultStreamLen;
            streams.TrailLength = VaultStreamLen;
            streams.HeadSpeed = VaultStreamLen / 0.055f;
            streams.HeadStops = true;
            streams.GrowTo = 0.22f;
            streams.Shape = SkillFxLayer.Texture("LeiHeng/Fx_T_Shape_Slash_01_hw");
            streams.ShapeRect = new Vector4(0.04f, 0.92f, 0.14f, 0.88f);
            streams.Noise = SkillFxLayer.Texture("Valencina/fx_t_noise_08");
            streams.NoiseScale = new Vector4(0.32f, 0.85f, 0f, 0f);
            streams.Chev = new Vector4(3f, 0.65f, 0.38f, 0.32f);
            streams.Colors = RyougiShikiFx.AirSilkRamp;
            streams.HotTint = RyougiShikiFx.IceLipWhite;
            streams.AgeCurve = VaultAge;
            streams.ErodeCurve = VaultErode;
            streams.AlphaCurve = VaultAlpha;
            streams.Intensity = 1.28f;
            streams.Cover = 0.80f;

            var crimsonThread = host.AnimeRibbon(
                vaultCrimsonThreadMesh ??= RyougiShikiFxMeshes.BuildVaultCrimsonThread(VaultStreamLen),
                SkillFxLayer.Anchor.World, 0.38f);
            crimsonThread.Position = takeoffBase;
            crimsonThread.Rotation = backRot;
            crimsonThread.PathLength = VaultStreamLen;
            crimsonThread.TrailLength = VaultStreamLen;
            crimsonThread.HeadSpeed = VaultStreamLen / 0.055f;
            crimsonThread.HeadStops = true;
            crimsonThread.GrowTo = 0.24f;
            crimsonThread.Shape = SkillFxLayer.Texture("LeiHeng/Fx_T_Shape_Slash_01_hw");
            crimsonThread.ShapeRect = new Vector4(0.04f, 0.92f, 0.14f, 0.88f);
            crimsonThread.Noise = SkillFxLayer.Texture("Valencina/fx_t_noise_08");
            crimsonThread.NoiseScale = new Vector4(0.28f, 0.80f, 0f, 0f);
            crimsonThread.Chev = new Vector4(3f, 0.84f, 0.45f, 0.24f);
            crimsonThread.Colors = RyougiShikiFx.CrimsonBladeRamp;
            crimsonThread.HotTint = RyougiShikiFx.PureLipWhite;
            crimsonThread.AgeCurve = VaultAge;
            crimsonThread.ErodeCurve = VaultErode;
            crimsonThread.AlphaCurve = VaultAlpha;
            crimsonThread.Intensity = 1.40f;
            crimsonThread.Cover = 0.90f;

            for (int i = 0; i < 9; i++)
            {
                Vector3 vel = lookForward * UnityEngine.Random.Range(0.5f, 1.8f)
                    + Vector3.up * UnityEngine.Random.Range(1.2f, 2.6f)
                    + UnityEngine.Random.insideUnitSphere * 0.60f;
                host.EmitInkFlake(takeoffBase + vaultBackDir * UnityEngine.Random.Range(0.20f, 1.15f) + Vector3.up * 0.95f, vel, isCrimson: i < 5, lifeMax: 0.30f);
            }
        }

        public void PlayRVaultApexGlint(Vector3 heroPos, Quaternion heroRot)
        {
            Vector3 fwd = heroRot * Vector3.forward;
            Vector3 eyePos = heroPos + Vector3.up * 1.40f + fwd * 0.16f;
            host.EmitStar(eyePos, fwd * 0.35f, 0.72f, 0.18f, RyougiShikiFx.MysticCore, RyougiShikiFx.MysticGlint, roll: 0f);
            host.EmitGlow(eyePos, 1.32f, 0.17f, RyougiShikiFx.HaloMystic, RyougiShikiFx.HaloMysticEnd);
        }

        // ── R Beat 6: Mid-Air Knife Throw ("Kushizasu! / Jaa na!") ──────────

        public void PlayRKnifeThrow(UnitViews owner, Unit unit, Vector3 casterAirPos, Vector3 aimDir, float knifePlaneY, float targetDistMeters)
        {
            Vector3 flatDir = RyougiShikiFx.FlatDir(aimDir);
            Quaternion flatRot = Quaternion.LookRotation(flatDir, Vector3.up);
            Vector3 launchPos = new Vector3(casterAirPos.x, knifePlaneY, casterAirPos.z) + flatDir * 0.55f;
            Vector3 eyePos = casterAirPos + Vector3.up * 1.02f + flatDir * 0.24f;

            host.EmitStar(eyePos, flatDir * 0.45f, 0.66f, 0.17f, RyougiShikiFx.MysticCore, RyougiShikiFx.MysticGlint, roll: 0f);
            host.EmitStar(launchPos, flatDir * 1.6f, 0.80f, 0.17f, RyougiShikiFx.SeverWhite, RyougiShikiFx.CrimsonFlash, roll: 0f);
            host.EmitGlow(launchPos, 1.55f, 0.16f, RyougiShikiFx.HaloCrimson, RyougiShikiFx.HaloCrimsonEnd);
            Layer.Flash(launchPos, new Color(1.0f, 0.20f, 0.28f), 4.6f, 5.2f, 0.16f);

            host.EmitAnimeSonicBurst(launchPos + flatDir * 0.18f, flatRot, radius: 0.76f, isCrimson: true);

            float snapLen = Mathf.Min(KnifeWakeLen * 0.92f, Mathf.Max(0.85f, targetDistMeters - 0.35f));
            var throwSnap = host.AnimeRibbon(
                knifeSpineWakeMesh ??= RyougiShikiFxMeshes.BuildTaperedKnifeWake("RyougiKnifeSpineWake", KnifeWakeLen * 0.92f, 0.22f),
                SkillFxLayer.Anchor.World, 0.20f);
            throwSnap.Position = launchPos;
            throwSnap.Rotation = flatRot;
            throwSnap.PathLength = throwSnap.TrailLength = snapLen;
            throwSnap.HeadSpeed = snapLen / 0.028f;
            throwSnap.HeadStops = true;
            throwSnap.Shape = SkillFxLayer.Texture("LeiHeng/Fx_T_Shape_Slash_16");
            throwSnap.ShapeRect = new Vector4(0.06f, 0.94f, 0.10f, 0.90f);
            throwSnap.Noise = SkillFxLayer.Texture("Valencina/fx_t_noise_08");
            throwSnap.NoiseScale = new Vector4(0.24f, 1.10f, 0f, 0f);
            throwSnap.Chev = new Vector4(3f, 0.84f, 0.50f, 0.28f);
            throwSnap.Colors = RyougiShikiFx.CrimsonBladeRamp;
            throwSnap.HotTint = RyougiShikiFx.PureLipWhite;
            throwSnap.AgeCurve = RyougiShikiFx.Line(0f, 0.02f, 0.09f, 0.16f, 0.20f, 0.68f);
            throwSnap.ErodeCurve = RyougiShikiFx.Line(0f, 0.04f, 0.11f, 0.18f, 0.20f, 1f);
            throwSnap.AlphaCurve = RyougiShikiFx.Line(0f, 1f, 0.11f, 0.88f, 0.20f, 0f);
            throwSnap.Intensity = 1.46f;
            throwSnap.Cover = 0.90f;

            for (int i = 0; i < 11; i++)
            {
                Vector3 dir = (flatDir * 1.45f + UnityEngine.Random.insideUnitSphere * 0.30f).normalized;
                host.EmitShard(launchPos + flatDir * UnityEngine.Random.Range(0.05f, 0.45f),
                    dir * UnityEngine.Random.Range(7.2f, 12.2f),
                    i % 2 == 0 ? RyougiShikiFx.SeverWhite : RyougiShikiFx.BladeWhite,
                    i % 2 == 0 ? RyougiShikiFx.CrimsonFlash : RyougiShikiFx.SilverEdge,
                    lifeMin: 0.12f, lifeMax: 0.21f);
            }
        }

        /// <summary>
        /// Live per-frame crimson-obsidian slipstream trailing cleanly BEHIND the flying 3D tanto, clamped to
        /// <paramref name="traveledMeters"/> so the wake never pokes behind Ryougi's back right after throw!
        /// </summary>
        public void EmitAirKnifeWake(Vector3 knifePos, Quaternion knifeRot, float traveledMeters = 99f)
        {
            Vector3 fwd = knifeRot * Vector3.forward;
            Vector3 back = -fwd;
            if (knifeWakeCooldown <= 0f)
            {
                knifeWakeCooldown = 0.020f;
                Vector3 wakeStart = knifePos + back * 0.18f;
                Quaternion backRot = Quaternion.LookRotation(back, Vector3.up);
                float maxDist = Mathf.Max(0.28f, traveledMeters - 0.14f);
                float underLen = Mathf.Min(KnifeWakeLen, maxDist);
                float glowLen = Mathf.Min(KnifeWakeLen * 0.96f, maxDist);
                float spineLen = Mathf.Min(KnifeWakeLen * 0.90f, maxDist);

                var underWake = host.AnimeRibbon(
                    knifeWakeUnderMesh ??= RyougiShikiFxMeshes.BuildTaperedKnifeWake("RyougiKnifeUnderWake", KnifeWakeLen, 0.58f),
                    SkillFxLayer.Anchor.World, 0.17f);
                underWake.Position = wakeStart;
                underWake.Rotation = backRot;
                underWake.PathLength = underWake.TrailLength = underLen;
                underWake.HeadSpeed = 0f;
                underWake.Shape = SkillFxLayer.Texture("LeiHeng/Fx_T_Shape_Slash_09_hw");
                underWake.ShapeRect = new Vector4(0.05f, 0.94f, 0.06f, 0.94f);
                underWake.Noise = SkillFxLayer.Texture("LeiHeng/fx_t_noise_15_hw");
                underWake.NoiseScale = new Vector4(0.45f, 1.45f, 0f, 0f);
                underWake.Chev = new Vector4(1f, 0.92f, 0.78f, 0.0f);
                underWake.Colors = RyougiShikiFx.ObsidianUnderRamp;
                underWake.HotTint = RyougiShikiFx.PureLipWhite;
                underWake.AgeCurve = RyougiShikiFx.Line(0f, 0.10f, 0.17f, 0.70f);
                underWake.ErodeCurve = RyougiShikiFx.Line(0f, 0.06f, 0.17f, 1f);
                underWake.AlphaCurve = RyougiShikiFx.Line(0f, 0.88f, 0.09f, 0.74f, 0.17f, 0f);
                underWake.Intensity = 1.08f;
                underWake.Cover = 0.88f;

                var glowWake = host.AnimeRibbon(
                    knifeGlowWakeMesh ??= RyougiShikiFxMeshes.BuildTaperedKnifeWake("RyougiKnifeGlowWake", KnifeWakeLen * 0.96f, 0.42f),
                    SkillFxLayer.Anchor.World, 0.16f);
                glowWake.Position = wakeStart;
                glowWake.Rotation = backRot;
                glowWake.PathLength = glowWake.TrailLength = glowLen;
                glowWake.HeadSpeed = 0f;
                glowWake.Shape = SkillFxLayer.Texture("LeiHeng/Fx_T_Shape_Slash_16");
                glowWake.ShapeRect = new Vector4(0.08f, 0.94f, 0.10f, 0.90f);
                glowWake.Noise = SkillFxLayer.Texture("LeiHeng/fx_t_noise_15_hw");
                glowWake.NoiseScale = new Vector4(0.35f, 1.35f, 0f, 0f);
                glowWake.Chev = new Vector4(3f, 0.88f, 0.68f, 0.22f);
                glowWake.Colors = RyougiShikiFx.CrimsonBladeRamp;
                glowWake.HotTint = RyougiShikiFx.PureLipWhite;
                glowWake.AgeCurve = RyougiShikiFx.Line(0f, 0.03f, 0.16f, 0.56f);
                glowWake.ErodeCurve = RyougiShikiFx.Line(0f, 0.05f, 0.16f, 1f);
                glowWake.AlphaCurve = RyougiShikiFx.Line(0f, 1f, 0.09f, 0.88f, 0.16f, 0f);
                glowWake.Intensity = 1.44f;
                glowWake.Cover = 0.90f;

                var spine = host.AnimeRibbon(
                    knifeSpineWakeMesh ??= RyougiShikiFxMeshes.BuildTaperedKnifeWake("RyougiKnifeSpineWake", KnifeWakeLen * 0.90f, 0.16f),
                    SkillFxLayer.Anchor.World, 0.15f);
                spine.Position = wakeStart;
                spine.Rotation = backRot;
                spine.PathLength = spine.TrailLength = spineLen;
                spine.HeadSpeed = 0f;
                spine.Shape = SkillFxLayer.Texture("LeiHeng/Fx_T_Shape_Slash_01_hw");
                spine.ShapeRect = new Vector4(0.04f, 0.94f, 0.14f, 0.88f);
                spine.Noise = SkillFxLayer.Texture("Valencina/fx_t_noise_08");
                spine.NoiseScale = new Vector4(0.24f, 1.10f, 0f, 0f);
                spine.Chev = new Vector4(3f, 0.45f, 0.40f, 0.36f);
                spine.Colors = RyougiShikiFx.RazorRimRamp;
                spine.HotTint = RyougiShikiFx.PureLipWhite;
                spine.AgeCurve = RyougiShikiFx.Line(0f, 0.01f, 0.15f, 0.54f);
                spine.ErodeCurve = RyougiShikiFx.Line(0f, 0.05f, 0.15f, 1f);
                spine.AlphaCurve = RyougiShikiFx.Line(0f, 1f, 0.08f, 0.88f, 0.15f, 0f);
                spine.Intensity = 1.50f;
                spine.Cover = 0.78f;

                host.EmitShard(wakeStart, back * UnityEngine.Random.Range(4.2f, 7.6f) + UnityEngine.Random.insideUnitSphere * 1.2f,
                    RyougiShikiFx.SeverWhite, RyougiShikiFx.CrimsonFlash, lifeMin: 0.10f, lifeMax: 0.18f);
            }

            Layer.EmitOnce(new SkillFxLayer.Sprite
            {
                Tile = Tile.Star,
                Position = knifePos + fwd * 0.16f,
                SizeFrom = Vector2.one * 0.38f,
                SizeTo = Vector2.one * 0.38f,
                From = RyougiShikiFx.SeverWhite,
                To = RyougiShikiFx.CrimsonFlash,
                Cover = 0.22f,
            });
        }

        // ── R Beat 7: Climax — Mystic Eyes Cross-Flare + 3D Broadside Point-of-Death Sever ("—Mieta!") ──

        public void PlayRKnifeFinisher(UnitViews owner, Unit unit, Vector3 hitAirPos, Vector3 knifeDir, Vector3 knifeDropGroundPos)
        {
            Vector3 flatDir = RyougiShikiFx.FlatDir(knifeDir);
            Quaternion flatRot = Quaternion.LookRotation(flatDir, Vector3.up);
            Vector3 right = flatRot * Vector3.right;
            Vector3 severCenter = hitAirPos + Vector3.up * 0.12f;

            // Orient single-plane 3D Death-Line ribbons broadside toward Fuyuki's 55-deg isometric camera!
            Vector3 camBroadUp = new Vector3(0f, 0.84f, -0.54f).normalized;
            Vector3 mainAxis = (flatDir * 0.86f - right * 0.44f + Vector3.up * 0.25f).normalized;
            Vector3 mainUp = Vector3.ProjectOnPlane(camBroadUp, mainAxis);
            mainUp = mainUp.sqrMagnitude > 1e-4f ? mainUp.normalized : Vector3.up;

            Vector3 counterAxis = (-flatDir * 0.36f + right * 0.54f + Vector3.up * 0.76f).normalized;
            Vector3 counterUp = Vector3.ProjectOnPlane(camBroadUp, counterAxis);
            counterUp = counterUp.sqrMagnitude > 1e-4f ? counterUp.normalized : Vector3.right;

            // 1. Authentic Ryougi Shiki Mystic Eyes anime cross-flare burst (.mdx — zero gore blood dots!)
            RyougiShikiFx.SpawnMdx(owner, unit, RyougiShikiFx.MdxMysticSever,
                severCenter,
                flatRot,
                scale: 1.22f, duration: 0.34f, speedMult: 3.65f, destroyImmediate: true);

            // 2. Blazing crimson + white-core Death-Line flash-cuts intersecting cleanly across both axes
            RyougiShikiFx.SpawnMdx(owner, unit, RyougiShikiFx.MdxFlashLine,
                severCenter,
                Quaternion.LookRotation(mainAxis, mainUp),
                scale: 0.170f, duration: 0.30f, speedMult: 1.20f, hueShift: RyougiShikiFx.CrimsonHueShiftFromBlue, destroyImmediate: true);

            RyougiShikiFx.SpawnMdx(owner, unit, RyougiShikiFx.MdxCutSilver,
                severCenter,
                Quaternion.LookRotation(counterAxis, counterUp),
                scale: 1.72f, duration: 0.26f, speedMult: 3.25f, hueShift: RyougiShikiFx.CrimsonHueShiftFromBlue, destroyImmediate: true);

            // 3. Obsidian-cored Death-Line fracture slits
            host.EmitCut(severCenter, 3.15f, 4.65f, 0.34f, 0.40f, RyougiShikiFx.HotScarlet, RyougiShikiFx.DeepCrimson, -24f, cover: 0.98f);
            host.EmitCut(severCenter, 2.55f, 3.90f, 0.13f, 0.32f, RyougiShikiFx.ObsidianInk, RyougiShikiFx.ObsidianInk, -24f, cover: 0.98f);
            host.EmitCut(severCenter, 1.75f, 2.65f, 0.20f, 0.34f, RyougiShikiFx.BladeWhite, RyougiShikiFx.GunmetalInk, +62f, delay: 0.01f, cover: 0.92f);

            // 4. World-space broadside 3D Death-Line Rift ribbons (zero dual-quad seam splitting!)
            var mainRift = host.AnimeRibbon(
                severMainMesh ??= RyougiShikiFxMeshes.BuildCenteredSlash("RyougiSeverMain3D", SeverMainLen, 0.32f),
                SkillFxLayer.Anchor.World, 0.42f);
            mainRift.Position = severCenter - mainAxis * (SeverMainLen * 0.5f);
            mainRift.Rotation = Quaternion.LookRotation(mainAxis, mainUp);
            mainRift.PathLength = mainRift.TrailLength = SeverMainLen;
            mainRift.HeadSpeed = SeverMainLen / 0.032f;
            mainRift.HeadStops = true;
            mainRift.GrowTo = 0.08f;
            mainRift.Shape = SkillFxLayer.Texture("LeiHeng/Fx_T_Shape_Slash_01_hw");
            mainRift.ShapeRect = new Vector4(0.04f, 0.94f, 0.12f, 0.90f);
            mainRift.Noise = SkillFxLayer.Texture("LeiHeng/fx_t_noise_15_hw");
            mainRift.NoiseScale = new Vector4(0.18f, 2.40f, 0f, 0f);
            mainRift.Chev = new Vector4(3f, 0.88f, 0.55f, 0.20f);
            mainRift.Colors = RyougiShikiFx.CrimsonBladeRamp;
            mainRift.HotTint = RyougiShikiFx.PureLipWhite;
            mainRift.AgeCurve = SeverRiftAge;
            mainRift.ErodeCurve = SeverRiftErode;
            mainRift.AlphaCurve = SeverRiftAlpha;
            mainRift.Intensity = 1.48f;
            mainRift.Cover = 0.92f;

            var coreFilament = host.AnimeRibbon(
                severCoreMesh ??= RyougiShikiFxMeshes.BuildCenteredSlash("RyougiSeverCore3D", SeverMainLen * 0.92f, 0.10f),
                SkillFxLayer.Anchor.World, 0.36f);
            coreFilament.Position = severCenter - mainAxis * (SeverMainLen * 0.46f);
            coreFilament.Rotation = Quaternion.LookRotation(mainAxis, mainUp);
            coreFilament.PathLength = coreFilament.TrailLength = SeverMainLen * 0.92f;
            coreFilament.HeadSpeed = SeverMainLen / 0.028f;
            coreFilament.HeadStops = true;
            coreFilament.Shape = SkillFxLayer.Texture("LeiHeng/Fx_T_Shape_Slash_01_hw");
            coreFilament.ShapeRect = new Vector4(0.03f, 0.94f, 0.16f, 0.88f);
            coreFilament.Noise = SkillFxLayer.Texture("Valencina/fx_t_noise_08");
            coreFilament.NoiseScale = new Vector4(0.18f, 1.80f, 0f, 0f);
            coreFilament.Chev = new Vector4(3f, 0.45f, 0.35f, 0.38f);
            coreFilament.Colors = RyougiShikiFx.RazorRimRamp;
            coreFilament.HotTint = RyougiShikiFx.PureLipWhite;
            coreFilament.AgeCurve = SeverCoreAge;
            coreFilament.ErodeCurve = SeverCoreErode;
            coreFilament.AlphaCurve = SeverCoreAlpha;
            coreFilament.Intensity = 1.54f;
            coreFilament.Cover = 0.78f;

            var counterRift = host.AnimeRibbon(
                severCounterMesh ??= RyougiShikiFxMeshes.BuildCenteredSlash("RyougiSeverCounter3D", SeverCounterLen, 0.20f),
                SkillFxLayer.Anchor.World, 0.36f);
            counterRift.Position = severCenter - counterAxis * (SeverCounterLen * 0.5f);
            counterRift.Rotation = Quaternion.LookRotation(counterAxis, counterUp);
            counterRift.PathLength = counterRift.TrailLength = SeverCounterLen;
            counterRift.HeadSpeed = SeverCounterLen / 0.030f;
            counterRift.HeadStops = true;
            counterRift.Shape = SkillFxLayer.Texture("LeiHeng/Fx_T_Shape_Slash_01_hw");
            counterRift.ShapeRect = new Vector4(0.03f, 0.92f, 0.14f, 0.88f);
            counterRift.Noise = SkillFxLayer.Texture("Valencina/fx_t_noise_08");
            counterRift.NoiseScale = new Vector4(0.20f, 2.00f, 0f, 0f);
            counterRift.Chev = new Vector4(3f, 0.82f, 0.45f, 0.28f);
            counterRift.Colors = RyougiShikiFx.SteelCounterRamp;
            counterRift.HotTint = RyougiShikiFx.IceLipWhite;
            counterRift.AgeCurve = CounterRiftAge;
            counterRift.ErodeCurve = CounterRiftErode;
            counterRift.AlphaCurve = CounterRiftAlpha;
            counterRift.Intensity = 1.36f;
            counterRift.Cover = 0.88f;

            // 5. Point-of-Death core glint + razor radial needles
            host.EmitStar(severCenter, Vector3.zero, 1.05f, 0.22f, RyougiShikiFx.SeverWhite, RyougiShikiFx.CrimsonFlash, roll: 0f);
            host.EmitGlow(severCenter, 2.65f, 0.22f, RyougiShikiFx.HaloCrimson, RyougiShikiFx.HaloCrimsonEnd);
            Layer.Flash(hitAirPos, new Color(1.0f, 0.14f, 0.24f), 8.6f, 7.2f, 0.25f);

            for (int i = 0; i < 20; i++)
            {
                bool alongCut = i < 12;
                float sign = (i & 1) == 0 ? 1f : -1f;
                bool isCrimson = (i % 3 != 0);
                Vector3 burstDir = alongCut
                    ? (mainAxis * (sign * UnityEngine.Random.Range(0.85f, 1.40f))
                        + counterAxis * UnityEngine.Random.Range(-0.35f, 0.35f)
                        + flatDir * UnityEngine.Random.Range(-0.20f, 0.45f)).normalized
                    : (flatDir * UnityEngine.Random.Range(-0.5f, 1.0f)
                        + right * UnityEngine.Random.Range(-1f, 1f)
                        + Vector3.up * UnityEngine.Random.Range(-0.6f, 0.9f)).normalized;

                EmitSeverNeedle(
                    hitAirPos + burstDir * UnityEngine.Random.Range(0.06f, 0.22f),
                    burstDir * UnityEngine.Random.Range(7.8f, 14.8f),
                    isCrimson ? RyougiShikiFx.SeverWhite : RyougiShikiFx.BladeWhite,
                    isCrimson ? RyougiShikiFx.CrimsonFlash : RyougiShikiFx.SilverEdge,
                    lifeMin: 0.16f, lifeMax: 0.30f);
            }

            host.EmitStar(knifeDropGroundPos + Vector3.up * 0.14f, Vector3.zero, 0.56f, 0.20f, RyougiShikiFx.BladeWhite, RyougiShikiFx.CrimsonFlash, roll: 45f, delay: 0.02f);
            host.EmitGlow(knifeDropGroundPos + Vector3.up * 0.12f, 1.05f, 0.19f, RyougiShikiFx.HaloCrimson, RyougiShikiFx.HaloCrimsonEnd, delay: 0.02f);
        }

        void EmitSeverNeedle(Vector3 at, Vector3 velocity, Color from, Color to, float lifeMin, float lifeMax)
        {
            float len = UnityEngine.Random.Range(0.38f, 0.80f);
            Layer.Emit(new SkillFxLayer.Sprite
            {
                Tile = Tile.Dot,
                Stretch = true,
                Position = at,
                Velocity = velocity,
                Drag = 6.2f,
                Gravity = 0.9f,
                Life = UnityEngine.Random.Range(lifeMin, lifeMax),
                SizeFrom = new Vector2(0.044f, len),
                SizeTo = new Vector2(0.020f, len * 0.28f),
                From = from,
                To = to,
                Cover = 0.38f,
            });
        }
    }
}
