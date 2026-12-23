using System.Collections.Generic;
using Fbt.Core;
using UnityEngine;

namespace Fbt.View
{
    /// <summary>
    /// World-space Melty Blood: Type Lumina Arc Drive presentation controller for
    /// <see cref="TrueTohnoT"/> (<c>true_tohno_t</c>, Death-Line Severance) on
    /// <c>toono_shiki2.fbx</c> (True Tohno) and <c>tohno_saju.fbx</c> (Satsujinki).
    /// Built on dual-blend HDR additive + cel-ink alpha passes (<see cref="TrueTohnoTVfxAssets"/>):
    /// 3D Fresnel activation dome &amp; anamorphic star glint, long offset 3D asymmetric zig-zag slash blades
    /// with swept crescent trajectory arcs, dendritic branching Death-Line web with
    /// deep-indigo contour and volumetric curtains, ragged breakthrough torrent with foreground shatter cracks,
    /// monumental unclipped Crimson X + horizontal blue sever blade, painted crimson-and-black cel blood burst,
    /// rest-pose-safe animations, and pure SFX (no voice lines).
    /// </summary>
    internal sealed class TrueTohnoTView
    {
        readonly struct ClipProfile
        {
            public readonly string WindupClip;
            public readonly float WindupStart, WindupRate;
            public readonly string ApproachClip;
            public readonly float ApproachStart, ApproachRate, ApproachGhostFallback;
            public readonly string ZigZagOddClip;
            public readonly float ZigZagOddStart, ZigZagOddRate, ZigZagOddGhostFallback;
            public readonly string ZigZagEvenClip;
            public readonly float ZigZagEvenStart, ZigZagEvenRate, ZigZagEvenGhostFallback;
            public readonly string CoilClip;
            public readonly float CoilStart, CoilRate;
            public readonly string FinalLungeClip;
            public readonly float FinalLungeStart, FinalLungeRate, FinalLungeGhostFallback;
            public readonly float ImpactHoldMinTime, ImpactHoldRate;
            public readonly string RecoveryClip;
            public readonly float RecoveryStart, RecoveryRate, RecoveryFadeIn;

            public ClipProfile(
                string windupClip, float windupStart, float windupRate,
                string approachClip, float approachStart, float approachRate, float approachGhostFallback,
                string zzOddClip, float zzOddStart, float zzOddRate, float zzOddGhostFallback,
                string zzEvenClip, float zzEvenStart, float zzEvenRate, float zzEvenGhostFallback,
                string coilClip, float coilStart, float coilRate,
                string finalClip, float finalStart, float finalRate, float finalGhostFallback,
                float holdMinTime, float holdRate,
                string recClip, float recStart, float recRate, float recFadeIn)
            {
                WindupClip = windupClip; WindupStart = windupStart; WindupRate = windupRate;
                ApproachClip = approachClip; ApproachStart = approachStart; ApproachRate = approachRate; ApproachGhostFallback = approachGhostFallback;
                ZigZagOddClip = zzOddClip; ZigZagOddStart = zzOddStart; ZigZagOddRate = zzOddRate; ZigZagOddGhostFallback = zzOddGhostFallback;
                ZigZagEvenClip = zzEvenClip; ZigZagEvenStart = zzEvenStart; ZigZagEvenRate = zzEvenRate; ZigZagEvenGhostFallback = zzEvenGhostFallback;
                CoilClip = coilClip; CoilStart = coilStart; CoilRate = coilRate;
                FinalLungeClip = finalClip; FinalLungeStart = finalStart; FinalLungeRate = finalRate; FinalLungeGhostFallback = finalGhostFallback;
                ImpactHoldMinTime = holdMinTime; ImpactHoldRate = holdRate;
                RecoveryClip = recClip; RecoveryStart = recStart; RecoveryRate = recRate; RecoveryFadeIn = recFadeIn;
            }
        }

        // Visually audited on toono_shiki2.fbx (True Tohno):
        // "2" crouch windup -> spell_three horizontal blade-forward dart (0.50..0.96 s) -> active alternating
        // attack (0.33 s+) / attack_1 (0.30 s+) zig-zag slashes (zero upright windup frames) -> deep assassin
        // floor-hand coil ("birth") -> iconic straight-arm horizontal Death-Line pierce (spell_one_alternate
        // 1.48..1.91 s) -> spell_four_alternate silky rise into stand.
        static readonly ClipProfile TrueTohnoProfile = new ClipProfile(
            windupClip: "2", windupStart: 0.00f, windupRate: 0.70f,
            approachClip: "spell_three", approachStart: 0.50f, approachRate: 1.15f, approachGhostFallback: 0.72f,
            zzOddClip: "attack", zzOddStart: 0.33f, zzOddRate: 1.75f, zzOddGhostFallback: 0.43f,
            zzEvenClip: "attack_1", zzEvenStart: 0.30f, zzEvenRate: 1.80f, zzEvenGhostFallback: 0.40f,
            coilClip: "birth", coilStart: 0.22f, coilRate: 0.70f,
            finalClip: "spell_one_alternate", finalStart: 1.48f, finalRate: 1.15f, finalGhostFallback: 1.56f,
            holdMinTime: 1.64f, holdRate: 0.75f,
            recClip: "spell_four_alternate", recStart: 0.36f, recRate: 1.25f, recFadeIn: 0.12f);

        // Visually audited across all 39 clips of tohno_saju.fbx (Satsujinki):
        // spell_throw_five deep coiled sprint windup (0.36 s+) -> spell_slam_two horizontal aerodynamic sprint
        // (0.26..0.50 s) -> active alternating attack_1 (0.27 s+) / attack_2 (0.28 s+) lunging slashes (zero
        // upright windup frames) -> grounded deep predator coil (spell_throw_three 0.72..1.20 s) -> unbroken
        // spell_zhanji ("Severing Slash") horizontal javelin dash-slash (0.68..0.91 s high-speed lunge into
        // forward blade slash -> 0.91..1.05 s crisp impact beat -> 1.05..1.50 s deep wide braking lunge
        // follow-through & seamless play-out into stand_ready, zero backward spin or upright pop).
        static readonly ClipProfile SatsujinkiProfile = new ClipProfile(
            windupClip: "spell_throw_five", windupStart: 0.36f, windupRate: 1.30f,
            approachClip: "spell_slam_two", approachStart: 0.26f, approachRate: 0.80f, approachGhostFallback: 0.38f,
            zzOddClip: "attack_1", zzOddStart: 0.27f, zzOddRate: 1.65f, zzOddGhostFallback: 0.36f,
            zzEvenClip: "attack_2", zzEvenStart: 0.28f, zzEvenRate: 1.75f, zzEvenGhostFallback: 0.38f,
            coilClip: "spell_throw_three", coilStart: 0.72f, coilRate: 0.85f,
            finalClip: "spell_zhanji", finalStart: 0.68f, finalRate: 1.64f, finalGhostFallback: 0.80f,
            holdMinTime: 0.91f, holdRate: 0.98f,
            recClip: "spell_zhanji", recStart: 1.05f, recRate: 0.98f, recFadeIn: 0.06f);

        static bool IsSatsujinkiForm(Animation anim, Unit unit) =>
            (anim != null && anim["spell_zhaiyanzhao"] != null) || TohnoShikiD.IsSatsujinki(unit);

        // Pure SFX palette (zero voice lines):
        const string SfxStartupFlash = "TohnoShiki/YY-EXG";
        const string SfxDashZip = "TohnoShiki/4D-Q";
        const string SfxDashWhip = "TohnoShiki/LTL-SC";
        const string SfxZigZagHit = "TohnoShiki/YY-D1";
        const string SfxCoilClick = "TohnoShiki/QY-T3";
        const string SfxFinalSlice = "TohnoShiki/QY-FKJ";
        const string SfxFinalSlash = "TohnoShiki/YY-F4";
        const string SfxBloodSever = "TohnoShiki/YUEYE-F22PX";

        static readonly Color Hit7FlashStart = new Color(1.00f, 0.24f, 0.20f, 0.20f);
        static readonly Color Hit7FlashEnd = new Color(0.55f, 0.02f, 0.04f, 0.00f);

        static readonly string[] ZigZagSlashSfx =
        {
            "TohnoShiki/214-KJ",
            "TohnoShiki/YY-W2",
            "TohnoShiki/QY-W2",
        };

        // 6 distinct asymmetric slash angle pairs (degrees) matching MBTL Hits 1..6 (0:06.2..0:07.4).
        static readonly Vector2[] ZigZagSlashAnglesDeg =
        {
            new Vector2( 31f, -48f),
            new Vector2(  4f,  68f),
            new Vector2( 63f, -54f),
            new Vector2( 46f, -34f),
            new Vector2( 74f, -58f),
            new Vector2( 49f, -64f),
        };

        static readonly Color CyanGhostTint = new Color(0.24f, 0.74f, 1.00f, 1f);
        static readonly Color CyanGhostGlow = new Color(0.05f, 0.40f, 1.00f, 1f);
        static readonly Color DeepBlueGhostTint = new Color(0.14f, 0.42f, 1.00f, 1f);
        static readonly Color DeepBlueGhostGlow = new Color(0.04f, 0.22f, 0.96f, 1f);
        static readonly Color SajuCrimsonGhostTint = new Color(1.00f, 0.22f, 0.24f, 1f);
        static readonly Color SajuCrimsonGhostGlow = new Color(0.95f, 0.06f, 0.10f, 1f);
        static readonly Color SajuDeepRedGhostTint = new Color(0.86f, 0.12f, 0.16f, 1f);
        static readonly Color SajuDeepRedGhostGlow = new Color(0.78f, 0.03f, 0.08f, 1f);

        static readonly int ModeId = Shader.PropertyToID("_Mode");
        static readonly int ParamsId = Shader.PropertyToID("_Params");
        static readonly int ExtraId = Shader.PropertyToID("_Extra");

        const int ModeStartupDome = 0;
        const int ModeStarGlint = 1;
        const int ModeSlashBlade = 2;
        const int ModeTrajectoryArc = 3;
        const int ModeArenaBackdrop = 4;
        const int ModeDeathLineWeb = 5;
        const int ModeFinalBreakthrough = 6;
        const int ModeGroundBloodSplatter = 7;
        const int ModeCrimsonFinisherBlade = 8;
        const int ModeBloodSpraySheet = 9;
        const int ModeBloodDroplet = 11;
        const int ModeBloodMist = 12;
        const int ModeImpactShockwave = 13;

        enum OrientMode : byte
        {
            Fixed = 0,
            Billboard = 1,
            AxialBeam = 2,
            SpinningArc = 3,
            BallisticDrop = 4,
        }

        sealed class ActiveElem
        {
            public GameObject Go;
            public MeshRenderer Mr;
            public MaterialPropertyBlock Mpb;
            public int Mode;
            public float Elapsed;
            public float Duration;
            public float Seed;
            public float Alpha;
            public float AuxA;
            public float AuxB;
            public float PaletteVariant;
            public OrientMode Orient;
            public float BillboardRollDeg;
            public Vector3 BeamAxis;
            public float CameraPull;
            public Vector3 WorldPos;
            public Quaternion FixedRot;
            public Vector3 ScaleFrom;
            public Vector3 ScaleTo;
            public float ScalePow;
            public float SpinDegPerSec;
            public Vector2 ScreenOffset;
            public Vector3 Velocity;
            public float Gravity;
            public float FloorY;
            public float BaseDropLength;
            public float BaseDropWidth;
        }

        readonly List<ActiveElem> activeElems = new List<ActiveElem>(64);
        int slashCounter;
        float ghostTimer;
        bool wasCastingT;
        bool wasDashingT;
        TrueTohnoTPhase lastPhase;
        sbyte lastZigZagSide;
        int trackedVictimId = -1;
        int lastKnownTargetId = -1;
        float victimLaunchLandTimer;
        float victimLaunchBloodTick;
        int launchTrailSeq;
        Vector3 victimLaunchLandingPos;
        Vector3 victimLaunchDir = Vector3.right;
        bool victimLaunchParticipant;
        float delayedBloodSfxTimer;
        Vector3 delayedBloodSfxPos;

        // Cached clean rest-pose transforms per live model root so switching WC3 clips never leaves bones/head detached.
        Transform cachedBoneRoot;
        Transform[] cachedBones;
        Vector3[] cachedRestPos;
        Quaternion[] cachedRestRot;
        Vector3[] cachedRestScale;

        public bool ForcesGlassesOff { get; private set; }

        internal static void DisposeSharedAssets() => TrueTohnoTVfxAssets.Dispose();

        public void Reset(bool destroyImmediate)
        {
            ForcesGlassesOff = false;
            wasCastingT = false;
            wasDashingT = false;
            lastPhase = TrueTohnoTPhase.None;
            lastZigZagSide = 0;
            slashCounter = 0;
            ghostTimer = 0f;
            trackedVictimId = -1;
            lastKnownTargetId = -1;
            victimLaunchLandTimer = 0f;
            victimLaunchBloodTick = 0f;
            launchTrailSeq = 0;
            victimLaunchParticipant = false;
            delayedBloodSfxTimer = 0f;
            cachedBoneRoot = null;
            cachedBones = null;
            ClearElems(destroyImmediate);
        }

        void ClearElems(bool destroyImmediate)
        {
            for (int i = 0; i < activeElems.Count; i++)
            {
                var q = activeElems[i];
                if (q.Go != null)
                {
                    if (destroyImmediate) ViewRuntimeUtils.DestroySafe(q.Go);
                    else Object.Destroy(q.Go);
                }
            }
            activeElems.Clear();
        }

        void EnsureRestPoseCached(UnitViews.Entry e)
        {
            if (e?.Transform == null || cachedBoneRoot == e.Transform) return;
            cachedBoneRoot = e.Transform;

            foreach (var smr in e.Transform.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (smr == null) continue;
                smr.updateWhenOffscreen = true;
                smr.forceMatrixRecalculationPerRender = true;
            }

            Dictionary<string, Transform> prefabByPath = null;
            if (e.ModelPrefab != null)
            {
                prefabByPath = new Dictionary<string, Transform>(64, System.StringComparer.Ordinal);
                CollectPaths(e.ModelPrefab.transform, e.ModelPrefab.transform, prefabByPath);
            }

            var liveAll = e.Transform.GetComponentsInChildren<Transform>(true);
            int count = liveAll.Length > 1 ? liveAll.Length - 1 : 0;
            cachedBones = new Transform[count];
            cachedRestPos = new Vector3[count];
            cachedRestRot = new Quaternion[count];
            cachedRestScale = new Vector3[count];
            for (int i = 0; i < count; i++)
            {
                var tr = liveAll[i + 1];
                cachedBones[i] = tr;
                Transform src = tr;
                if (prefabByPath != null && prefabByPath.TryGetValue(GetRelativePath(e.Transform, tr), out var pfTr))
                    src = pfTr;
                cachedRestPos[i] = src.localPosition;
                cachedRestRot[i] = src.localRotation;
                cachedRestScale[i] = src.localScale;
            }
        }

        void RestoreRestPose()
        {
            if (cachedBones == null) return;
            for (int i = 0; i < cachedBones.Length; i++)
            {
                var b = cachedBones[i];
                if (b == null) continue;
                b.localPosition = cachedRestPos[i];
                b.localRotation = cachedRestRot[i];
                b.localScale = cachedRestScale[i];
            }
        }

        static void CollectPaths(Transform root, Transform node, Dictionary<string, Transform> map)
        {
            for (int i = 0; i < node.childCount; i++)
            {
                var ch = node.GetChild(i);
                string path = GetRelativePath(root, ch);
                if (!map.ContainsKey(path)) map[path] = ch;
                CollectPaths(root, ch, map);
            }
        }

        static string GetRelativePath(Transform root, Transform target)
        {
            if (target == root || target == null) return string.Empty;
            var stack = new Stack<string>(8);
            var cur = target;
            while (cur != null && cur != root)
            {
                stack.Push(cur.name);
                cur = cur.parent;
            }
            return string.Join("/", stack);
        }

        public bool Step(
            UnitViews owner,
            UnitViews.Entry e,
            int entryIndex,
            Simulation drawnWorld,
            Unit unit,
            bool hidden,
            float unitDt)
        {
            ForcesGlassesOff = false;

            var casterPos = e != null && e.Transform != null
                ? e.Transform.position
                : (unit != null ? WorldScale.ToWorld(unit.Position) : Vector3.zero);
            StepActiveElems(unitDt, hidden);

            // Finisher blood-sever SFX (+0.06s after Crimson X) synced with the arterial eruption before launch.
            if (delayedBloodSfxTimer > 0f && unit != null)
            {
                delayedBloodSfxTimer -= unitDt;
                if (delayedBloodSfxTimer <= 0f)
                {
                    delayedBloodSfxTimer = 0f;
                    if (!hidden)
                        owner.PlayPositionalSound(SfxBloodSever, delayedBloodSfxPos, unit.TimeScale, unit.Id, 0.82f);
                }
            }

            // Victim high-arc knockback bleeding trail + crash-landing dust & blood spatter.
            if (victimLaunchLandTimer > 0f && unit != null)
            {
                victimLaunchLandTimer -= unitDt;
                if (!hidden && drawnWorld != null && victimLaunchLandTimer > 0.10f && TrueTohnoTVfxAssets.EnsureReady())
                {
                    victimLaunchBloodTick -= unitDt;
                    if (victimLaunchBloodTick <= 0f)
                    {
                        victimLaunchBloodTick = 0.055f;
                        if (trackedVictimId >= 0 && drawnWorld.GetUnit(trackedVictimId) is Unit vAir && vAir.IsAlive)
                        {
                            Vector3 airPos = WorldScale.ToWorld(vAir.Position);
                            float airFloorY = airPos.y;
                            airPos.y += drawnWorld.UnitHeight(vAir) * WorldScale.MetersPerUnit + 0.95f;
                            SpawnAirborneBloodDrops(airPos, victimLaunchDir, airFloorY, launchTrailSeq++);
                        }
                    }
                }
                if (victimLaunchLandTimer <= 0f)
                {
                    victimLaunchLandTimer = 0f;
                    if (!hidden && drawnWorld != null && TrueTohnoTVfxAssets.EnsureReady())
                    {
                        Vector3 landPos = victimLaunchLandingPos;
                        if (trackedVictimId >= 0 && drawnWorld.GetUnit(trackedVictimId) is Unit v && v.IsAlive)
                        {
                            landPos = WorldScale.ToWorld(v.Position);
                            landPos.y = Mathf.Max(landPos.y, casterPos.y);
                        }
                        SpawnLandingBloodSpatter(landPos, victimLaunchDir);
                    }
                    if (victimLaunchParticipant)
                        FollowCamera.Shake(0.65f, 0.07f);
                    victimLaunchParticipant = false;
                    trackedVictimId = -1;
                }
            }

            if (unit == null || !unit.IsAlive)
            {
                wasCastingT = false;
                wasDashingT = false;
                lastPhase = TrueTohnoTPhase.None;
                lastZigZagSide = 0;
                return false;
            }

            var tAb = TrueTohnoT.Of(unit);
            if (tAb == null) return false;

            if (ghostTimer > 0f) ghostTimer = Mathf.Max(0f, ghostTimer - unitDt);

            bool castingT = unit.Casting == tAb;
            bool dashingT = unit.Dash != null
                && unit.Dash.AbilityIndex >= 0
                && unit.Dash.AbilityIndex < unit.Abilities.Count
                && unit.Abilities[unit.Dash.AbilityIndex] == tAb;
            var phase = tAb.Phase;
            if (tAb.TargetId >= 0)
                lastKnownTargetId = tAb.TargetId;

            var fwd = FacingRot(unit.Facing);

            if (castingT || dashingT || phase != TrueTohnoTPhase.None)
                EnsureRestPoseCached(e);

            bool isSaju = IsSatsujinkiForm(e?.Animation, unit);
            var profile = isSaju ? SatsujinkiProfile : TrueTohnoProfile;
            Color brightGhostTint = isSaju ? SajuCrimsonGhostTint : CyanGhostTint;
            Color brightGhostGlow = isSaju ? SajuCrimsonGhostGlow : CyanGhostGlow;
            Color deepGhostTint = isSaju ? SajuDeepRedGhostTint : DeepBlueGhostTint;
            Color deepGhostGlow = isSaju ? SajuDeepRedGhostGlow : DeepBlueGhostGlow;

            // 1. Cast Windup (0:05.0-0:05.4): braced wide upright ready stance inside 3D Arc Drive dome.
            if (castingT)
            {
                if (!hidden)
                {
                    if (!wasCastingT)
                        PlayClipAt(e, unit, profile.WindupClip, profile.WindupStart, profile.WindupRate, tAb.CastTime + 0.06f, -1f, 0.04f, loop: false);
                    else
                        SyncActiveClipSpeed(e, unit);
                }
                wasCastingT = true;
                wasDashingT = false;
                lastPhase = phase;
                return true;
            }
            wasCastingT = false;

            // 2. Approach Lunge Dash (0:05.5-0:06.1): streamlined horizontal assassin dive.
            if (dashingT)
            {
                if (!hidden)
                {
                    if (!wasDashingT)
                        PlayClipAt(e, unit, profile.ApproachClip, profile.ApproachStart, profile.ApproachRate, float.PositiveInfinity, -1f, 0.03f, loop: false);
                    else
                        SyncActiveClipSpeed(e, unit, holdEnd: true);

                    if (ghostTimer <= 0f && e.ModelPrefab != null)
                    {
                        ghostTimer = 0.040f;
                        float ghostSample = e.Animation != null && e.Animation[profile.ApproachClip] != null
                            ? e.Animation[profile.ApproachClip].time
                            : profile.ApproachGhostFallback;
                        owner.SpawnIkkiAfterimage(e.ModelPrefab, casterPos, fwd, profile.ApproachClip, ghostSample,
                            ownerEntryIndex: -1, timeScale: unit.TimeScale, animRate: 0f,
                            freezeDuration: 0.01f, startAlpha: 0.46f, fadeDelay: 0.02f, fadeDuration: 0.16f,
                            tint: brightGhostTint, glow: brightGhostGlow, hideWithOwner: false);
                    }
                }
                wasDashingT = true;
                lastPhase = phase;
                return true;
            }
            wasDashingT = false;

            if (phase == TrueTohnoTPhase.None)
            {
                if (lastPhase != TrueTohnoTPhase.None && float.IsPositiveInfinity(e.ActionRemaining))
                {
                    e.ActionRemaining = 0.06f;
                    e.PlayOutRate = -1f;
                }
                lastPhase = TrueTohnoTPhase.None;
                lastZigZagSide = 0;
                return false;
            }

            if (phase == TrueTohnoTPhase.DeathLineCoil
                || phase == TrueTohnoTPhase.FinalLunge
                || phase == TrueTohnoTPhase.FinalImpactHold)
            {
                ForcesGlassesOff = true;
            }

            if (!hidden)
            {
                bool holdEnd = phase != TrueTohnoTPhase.Recovery;
                SyncActiveClipSpeed(e, unit, holdEnd);
                switch (phase)
                {
                    case TrueTohnoTPhase.ZigZag:
                    {
                        bool oddPass = tAb.ZigZagSide > 0;
                        string clip = oddPass ? profile.ZigZagOddClip : profile.ZigZagEvenClip;
                        if (lastPhase != TrueTohnoTPhase.ZigZag || lastZigZagSide != tAb.ZigZagSide)
                        {
                            lastZigZagSide = tAb.ZigZagSide;
                            float startT = oddPass ? profile.ZigZagOddStart : profile.ZigZagEvenStart;
                            float rate = oddPass ? profile.ZigZagOddRate : profile.ZigZagEvenRate;
                            PlayClipAt(e, unit, clip, startT, rate, float.PositiveInfinity, -1f, 0.02f, loop: false);
                        }

                        if (ghostTimer <= 0f && e.ModelPrefab != null)
                        {
                            ghostTimer = 0.038f;
                            float fallbackSample = oddPass ? profile.ZigZagOddGhostFallback : profile.ZigZagEvenGhostFallback;
                            float sample = e.Animation != null && e.Animation[clip] != null ? e.Animation[clip].time : fallbackSample;
                            owner.SpawnIkkiAfterimage(e.ModelPrefab, casterPos, fwd, clip, sample,
                                ownerEntryIndex: -1, timeScale: unit.TimeScale, animRate: 0f,
                                freezeDuration: 0.01f, startAlpha: 0.44f, fadeDelay: 0.02f, fadeDuration: 0.15f,
                                tint: deepGhostTint, glow: deepGhostGlow, hideWithOwner: false);
                        }
                        break;
                    }

                    case TrueTohnoTPhase.DeathLineCoil:
                        if (lastPhase != TrueTohnoTPhase.DeathLineCoil)
                            PlayClipAt(e, unit, profile.CoilClip, profile.CoilStart, profile.CoilRate, float.PositiveInfinity, -1f, 0.05f, loop: false);
                        break;

                    case TrueTohnoTPhase.FinalLunge:
                        if (lastPhase != TrueTohnoTPhase.FinalLunge)
                            PlayClipAt(e, unit, profile.FinalLungeClip, profile.FinalLungeStart, profile.FinalLungeRate, float.PositiveInfinity, -1f, 0.02f, loop: false);
                        if (ghostTimer <= 0f && e.ModelPrefab != null)
                        {
                            ghostTimer = 0.028f;
                            float sample = e.Animation != null && e.Animation[profile.FinalLungeClip] != null
                                ? e.Animation[profile.FinalLungeClip].time
                                : profile.FinalLungeGhostFallback;
                            owner.SpawnIkkiAfterimage(e.ModelPrefab, casterPos, fwd, profile.FinalLungeClip, sample,
                                ownerEntryIndex: -1, timeScale: unit.TimeScale, animRate: 0f,
                                freezeDuration: 0.01f, startAlpha: 0.52f, fadeDelay: 0.02f, fadeDuration: 0.14f,
                                tint: brightGhostTint, glow: brightGhostGlow, hideWithOwner: false);
                        }
                        break;

                    case TrueTohnoTPhase.FinalImpactHold:
                        if (lastPhase != TrueTohnoTPhase.FinalImpactHold)
                        {
                            if (e.Clip == profile.FinalLungeClip && e.Animation != null && e.Animation[profile.FinalLungeClip] is AnimationState st)
                            {
                                st.time = Mathf.Max(st.time, profile.ImpactHoldMinTime);
                                e.ActionBaseRate = profile.ImpactHoldRate;
                                st.speed = e.ActionBaseRate * EffectiveAnimScale(unit);
                                e.ActionRemaining = float.PositiveInfinity;
                                e.PlayOutRate = -1f;
                            }
                            else
                            {
                                PlayClipAt(e, unit, profile.FinalLungeClip, profile.ImpactHoldMinTime, profile.ImpactHoldRate, float.PositiveInfinity, -1f, 0.04f, loop: false);
                            }
                        }
                        break;

                    case TrueTohnoTPhase.Recovery:
                        if (lastPhase != TrueTohnoTPhase.Recovery)
                        {
                            // Continue seamlessly when Recovery shares the finisher clip (Satsujinki spell_zhanji),
                            // otherwise crossfade cleanly into the rise-to-stand clip and finish via UnitViews.PlayOut.
                            if (e.Clip == profile.RecoveryClip && e.Animation != null
                                && e.Animation[profile.RecoveryClip] is AnimationState recSt
                                && e.Animation.IsPlaying(profile.RecoveryClip))
                            {
                                recSt.wrapMode = WrapMode.Once;
                                recSt.speed = profile.RecoveryRate * EffectiveAnimScale(unit);
                                e.ActionBaseRate = profile.RecoveryRate;
                                e.ActionRemaining = tAb.RecoveryDuration;
                                e.PlayOutRate = profile.RecoveryRate;
                            }
                            else
                            {
                                PlayClipAt(e, unit, profile.RecoveryClip, profile.RecoveryStart, profile.RecoveryRate,
                                    tAb.RecoveryDuration, profile.RecoveryRate, profile.RecoveryFadeIn, loop: false);
                            }
                        }
                        break;
                }
            }

            lastPhase = phase;
            return true;
        }

        public void OnAbilityCue(
            UnitViews owner,
            UnitViews.Entry e,
            Simulation drawnWorld,
            Unit unit,
            in SimEvent ev,
            bool own,
            bool hidden)
        {
            if (unit == null) return;
            var tAb = TrueTohnoT.Of(unit);
            if (tAb == null) return;

            var casterWorld = e != null && e.Transform != null ? e.Transform.position : WorldScale.ToWorld(unit.Position);
            var cueWorld = WorldScale.ToWorld(ev.Position);
            float floorY = Mathf.Max(casterWorld.y, cueWorld.y);
            cueWorld.y = floorY;

            var fwd = FacingRot(unit.Facing);
            Vector3 fwdDir = fwd * Vector3.forward;
            fwdDir.y = 0f;
            if (fwdDir.sqrMagnitude > 1e-4f) fwdDir.Normalize();
            else fwdDir = Vector3.right;

            int activeTargetId = tAb.TargetId >= 0 ? tAb.TargetId : lastKnownTargetId;
            int viewerId = owner.ActiveOwnUnit != null ? owner.ActiveOwnUnit.Id : -1;
            bool isParticipant = own || (viewerId >= 0 && viewerId == activeTargetId);
            bool isSaju = IsSatsujinkiForm(e?.Animation, unit);
            float palette = isSaju ? 1f : 0f;

            switch (ev.SecondaryId)
            {
                case TrueTohnoT.CueStartupFlash:
                    slashCounter = 0;
                    lastKnownTargetId = -1;
                    delayedBloodSfxTimer = 0f;
                    if (!hidden && TrueTohnoTVfxAssets.EnsureReady())
                    {
                        Vector3 center = new Vector3(casterWorld.x, floorY + 0.96f, casterWorld.z);

                        // 1. Volumetric 3D Fresnel Arc Drive Energy Dome (Cull Back + ZTest Always: zero floor clip!)
                        SpawnElem(TrueTohnoTVfxAssets.SphereMesh, TrueTohnoTVfxAssets.DomeOverlayMat,
                            ModeStartupDome, center, Quaternion.identity,
                            scaleFrom: Vector3.one * 0.72f, scaleTo: Vector3.one * 2.15f, scalePow: 0.42f,
                            duration: 0.30f, delay: 0f, seed: 0.1f, alpha: 0.90f, auxA: 0f,
                            orient: OrientMode.Fixed, paletteVariant: palette);

                        // 2. Wide anamorphic 4-point HDR star glint right at Shiki's chest (Shiki stays readable inside!)
                        SpawnElem(TrueTohnoTVfxAssets.QuadMesh, TrueTohnoTVfxAssets.AdditiveOverlayMat,
                            ModeStarGlint, center, Quaternion.identity,
                            scaleFrom: new Vector3(6.80f, 3.10f, 1f), scaleTo: new Vector3(7.60f, 3.30f, 1f), scalePow: 0.6f,
                            duration: 0.26f, delay: 0f, seed: 0.2f, alpha: 0.94f, auxA: 0f,
                            orient: OrientMode.Billboard, cameraPull: 0.20f, paletteVariant: palette);

                        UnitViews.PlaySound(e, SfxStartupFlash, 0.88f);
                    }
                    if (own) FollowCamera.Shake(0.45f, 0.06f);
                    break;

                case TrueTohnoT.CueLungeStart:
                    if (!hidden)
                    {
                        owner.PlayPositionalSound(SfxDashWhip, casterWorld, unit.TimeScale, unit.Id, 0.62f, pitchScale: 1.06f);
                        owner.PlayPositionalSound(SfxDashZip, casterWorld, unit.TimeScale, unit.Id, 0.78f, pitchScale: 1.04f);
                    }
                    break;

                case TrueTohnoT.CueZigZagSlash:
                {
                    int idx = slashCounter++;
                    if (!hidden && TrueTohnoTVfxAssets.EnsureReady())
                    {
                        // 1. Light midnight-cobalt (TrueTohno) / obsidian-crimson (Satsujinki) ground contrast pool spanning the 6 passes
                        if (idx == 0)
                        {
                            float blitzDur = tAb.ZigZagPassDuration * tAb.ZigZagSlashCount;
                            SpawnElem(TrueTohnoTVfxAssets.QuadMesh, TrueTohnoTVfxAssets.BackdropAlphaMat,
                                ModeArenaBackdrop, new Vector3(cueWorld.x, floorY + 0.035f, cueWorld.z),
                                Quaternion.Euler(90f, 0f, 0f),
                                scaleFrom: new Vector3(12.2f, 12.2f, 1f), scaleTo: new Vector3(13.0f, 13.0f, 1f), scalePow: 1f,
                                duration: blitzDur, delay: 0f, seed: 0.33f, alpha: 0.68f, auxA: 0f,
                                orient: OrientMode.Fixed, paletteVariant: palette);
                        }

                        Vector3 hitPos = new Vector3(cueWorld.x, floorY + 1.02f, cueWorld.z);
                        var pairDeg = ZigZagSlashAnglesDeg[idx % ZigZagSlashAnglesDeg.Length];
                        bool heroBeat = (idx == 0 || idx == 5);
                        float lenA = heroBeat ? 7.60f : 6.40f;
                        float lenB = heroBeat ? 6.40f : 5.30f;
                        float widA = heroBeat ? 1.15f : 0.92f;
                        float widB = heroBeat ? 0.92f : 0.74f;
                        float slashDur = idx == 5 ? 0.30f : 0.23f;

                        // Slight asymmetric screen-space offset so the 2 cuts slice across the victim organically (ref_extra_03 / 04!)
                        float sign = (idx & 1) == 0 ? 1f : -1f;
                        var offA = new Vector2(sign * 0.16f, 0.12f);
                        var offB = new Vector2(-sign * 0.18f, -0.10f);

                        // 2a. Primary long asymmetric HDR razor slash blade (electric-blue on TrueTohno, backed crimson on Satsujinki)
                        if (isSaju)
                        {
                            SpawnElem(TrueTohnoTVfxAssets.SlashBladeMesh, TrueTohnoTVfxAssets.OverlayBackingAlphaMat,
                                ModeSlashBlade, hitPos, Quaternion.identity,
                                scaleFrom: new Vector3(lenA, widA * 1.08f, 1f), scaleTo: new Vector3(lenA * 1.12f, widA * 1.00f, 1f), scalePow: 0.5f,
                                duration: slashDur, delay: 0f, seed: idx * 0.73f, alpha: 0.86f, auxA: 0f,
                                orient: OrientMode.Billboard, billboardRollDeg: pairDeg.x, cameraPull: 0.22f, screenOffset: offA, paletteVariant: palette);
                        }
                        SpawnElem(TrueTohnoTVfxAssets.SlashBladeMesh, TrueTohnoTVfxAssets.AdditiveOverlayMat,
                            ModeSlashBlade, hitPos, Quaternion.identity,
                            scaleFrom: new Vector3(lenA, widA, 1f), scaleTo: new Vector3(lenA * 1.12f, widA * 0.92f, 1f), scalePow: 0.5f,
                            duration: slashDur, delay: 0f, seed: idx * 0.73f, alpha: 0.96f, auxA: 0f,
                            orient: OrientMode.Billboard, billboardRollDeg: pairDeg.x, cameraPull: 0.22f, screenOffset: offA, paletteVariant: palette);

                        // 2b. Secondary staggered asymmetric cross-blade
                        if (isSaju)
                        {
                            SpawnElem(TrueTohnoTVfxAssets.SlashBladeMesh, TrueTohnoTVfxAssets.OverlayBackingAlphaMat,
                                ModeSlashBlade, hitPos, Quaternion.identity,
                                scaleFrom: new Vector3(lenB, widB * 1.08f, 1f), scaleTo: new Vector3(lenB * 1.10f, widB * 0.98f, 1f), scalePow: 0.5f,
                                duration: slashDur * 0.92f, delay: 0.022f, seed: idx * 1.31f + 0.5f, alpha: 0.82f, auxA: 0f,
                                orient: OrientMode.Billboard, billboardRollDeg: pairDeg.y, cameraPull: 0.24f, screenOffset: offB, paletteVariant: palette);
                        }
                        SpawnElem(TrueTohnoTVfxAssets.SlashBladeMesh, TrueTohnoTVfxAssets.AdditiveOverlayMat,
                            ModeSlashBlade, hitPos, Quaternion.identity,
                            scaleFrom: new Vector3(lenB, widB, 1f), scaleTo: new Vector3(lenB * 1.10f, widB * 0.90f, 1f), scalePow: 0.5f,
                            duration: slashDur * 0.92f, delay: 0.022f, seed: idx * 1.31f + 0.5f, alpha: 0.92f, auxA: 0f,
                            orient: OrientMode.Billboard, billboardRollDeg: pairDeg.y, cameraPull: 0.24f, screenOffset: offB, paletteVariant: palette);

                        // 2c. Crisp axial pass-lightning needle tracing Shiki's physical dash path straight through the victim!
                        float passLen = Mathf.Max(5.8f, tAb.ZigZagOffset * WorldScale.MetersPerUnit * 2.45f);
                        if (isSaju)
                        {
                            SpawnElem(TrueTohnoTVfxAssets.SlashBladeMesh, TrueTohnoTVfxAssets.OverlayBackingAlphaMat,
                                ModeSlashBlade, new Vector3(cueWorld.x, floorY + 0.92f, cueWorld.z), Quaternion.identity,
                                scaleFrom: new Vector3(passLen, 0.64f, 1f), scaleTo: new Vector3(passLen * 1.08f, 0.56f, 1f), scalePow: 0.5f,
                                duration: 0.19f, delay: 0f, seed: idx * 1.71f, alpha: 0.78f, auxA: 1f,
                                orient: OrientMode.AxialBeam, beamAxis: fwdDir, cameraPull: 0.18f, paletteVariant: palette);
                        }
                        SpawnElem(TrueTohnoTVfxAssets.SlashBladeMesh, TrueTohnoTVfxAssets.AdditiveOverlayMat,
                            ModeSlashBlade, new Vector3(cueWorld.x, floorY + 0.92f, cueWorld.z), Quaternion.identity,
                            scaleFrom: new Vector3(passLen, 0.58f, 1f), scaleTo: new Vector3(passLen * 1.08f, 0.50f, 1f), scalePow: 0.5f,
                            duration: 0.19f, delay: 0f, seed: idx * 1.71f, alpha: 0.88f, auxA: 1f,
                            orient: OrientMode.AxialBeam, beamAxis: fwdDir, cameraPull: 0.18f, paletteVariant: palette);

                        // 3. Wide 3D sweeping knife-trajectory crescent arc (tilted in 3D space — ZERO flat floor circle!)
                        float baseYaw = Mathf.Atan2(fwdDir.x, fwdDir.z) * Mathf.Rad2Deg + (sign > 0f ? -35f : 145f);
                        float tiltX = sign * (18f + (idx % 3) * 4f);
                        float tiltZ = -sign * 14f;
                        float arcRadius = 2.45f + (idx % 2) * 0.35f;
                        if (isSaju)
                        {
                            SpawnElem(TrueTohnoTVfxAssets.ArcRibbonMesh, TrueTohnoTVfxAssets.WebBackingAlphaMat,
                                ModeTrajectoryArc, new Vector3(cueWorld.x, floorY + 0.62f, cueWorld.z),
                                Quaternion.Euler(tiltX, baseYaw, tiltZ),
                                scaleFrom: Vector3.one * (arcRadius * 0.88f), scaleTo: Vector3.one * (arcRadius * 1.12f), scalePow: 0.5f,
                                duration: 0.19f, delay: 0f, seed: idx * 1.13f, alpha: 0.72f, auxA: 0f,
                                orient: OrientMode.SpinningArc, spinDegPerSec: sign * 170f, paletteVariant: palette);
                        }
                        SpawnElem(TrueTohnoTVfxAssets.ArcRibbonMesh, TrueTohnoTVfxAssets.AdditiveWorldMat,
                            ModeTrajectoryArc, new Vector3(cueWorld.x, floorY + 0.62f, cueWorld.z),
                            Quaternion.Euler(tiltX, baseYaw, tiltZ),
                            scaleFrom: Vector3.one * (arcRadius * 0.88f), scaleTo: Vector3.one * (arcRadius * 1.12f), scalePow: 0.5f,
                            duration: 0.19f, delay: 0f, seed: idx * 1.13f, alpha: 0.86f, auxA: 0f,
                            orient: OrientMode.SpinningArc, spinDegPerSec: sign * 170f, paletteVariant: palette);

                        // 4. Compact slash blood spray shedding off every pass (builds from 2 -> 4 crisp drops across hits 1..6)
                        int dropCount = 2 + idx / 2;
                        for (int d = 0; d < dropCount; d++)
                        {
                            int hIdx = idx * 17 + d * 5 + 3;
                            float h0 = DetHash(hIdx);
                            float h1 = DetHash(hIdx + 1);
                            float h2 = DetHash(hIdx + 2);
                            Vector3 horiz = Quaternion.AngleAxis(Mathf.Lerp(-40f, 40f, h0), Vector3.up) * fwdDir;
                            Vector3 vel = horiz * Mathf.Lerp(3.8f, 8.6f, h1) + Vector3.up * Mathf.Lerp(1.4f, 3.6f, h2);
                            SpawnBloodDroplet(hitPos + fwdDir * 0.14f, vel, floorY,
                                length: Mathf.Lerp(0.16f, 0.34f, h1), width: Mathf.Lerp(0.056f, 0.105f, h2),
                                duration: Mathf.Lerp(0.20f, 0.30f, h0), delay: 0f, alpha: 0.88f, seed: hIdx * 0.37f);
                        }

                        if (activeTargetId >= 0)
                            owner.TriggerHitFlash(activeTargetId, heroBeat ? 0.11f : 0.075f);

                        string sfx = ZigZagSlashSfx[idx % ZigZagSlashSfx.Length];
                        float slashVol = 0.74f + idx * 0.028f;
                        float meatVol = 0.34f + idx * 0.032f;
                        owner.PlayPositionalSound(sfx, cueWorld, unit.TimeScale, unit.Id, slashVol);
                        owner.PlayPositionalSound(SfxZigZagHit, cueWorld, unit.TimeScale, unit.Id, meatVol);
                    }
                    if (isParticipant)
                    {
                        float shakeMag = idx == 0 ? 1.00f : (idx >= 5 ? 1.15f : 0.65f + idx * 0.06f);
                        FollowCamera.Shake(shakeMag, idx == 0 || idx >= 5 ? 0.065f : 0.05f);
                    }
                    break;
                }

                case TrueTohnoT.CueDeathLineCoil:
                    if (!hidden && TrueTohnoTVfxAssets.EnsureReady())
                    {
                        Vector3 duelMid = Vector3.Lerp(casterWorld, cueWorld, 0.45f);
                        duelMid.y = floorY;

                        Vector3 dir = cueWorld - casterWorld;
                        dir.y = 0f;
                        float yaw = dir.sqrMagnitude > 1e-4f
                            ? Mathf.Atan2(-dir.z, dir.x) * Mathf.Rad2Deg
                            : 0f;

                        // Light shadow pool under the Death-Line web; fades back to daylight cleanly as impact launches (zero strobe!)
                        float stageDur = tAb.CoilDuration + tAb.FinalLungeDuration + tAb.ImpactHoldDuration + 0.12f;
                        // Death-Line veins dissolve cleanly as Final Lunge fires so Hit 7 stays crisp and uncluttered!
                        float webDur = tAb.CoilDuration + tAb.FinalLungeDuration * 0.42f;

                        // 1. Light ground shadow pool grounding the crimson Death-Line web without turning the street pitch black
                        SpawnElem(TrueTohnoTVfxAssets.QuadMesh, TrueTohnoTVfxAssets.BackdropAlphaMat,
                            ModeArenaBackdrop, new Vector3(duelMid.x, floorY + 0.035f, duelMid.z),
                            Quaternion.Euler(90f, yaw, 0f),
                            scaleFrom: new Vector3(10.6f, 10.6f, 1f), scaleTo: new Vector3(11.2f, 11.2f, 1f), scalePow: 1f,
                            duration: stageDur, delay: 0f, seed: 1.37f, alpha: 0.68f, auxA: 1f,
                            orient: OrientMode.Fixed, paletteVariant: palette);

                        // 2. Branching Death-Line floor web creeping from Shiki's crouch out under the victim
                        Vector3 webCenter = Vector3.Lerp(casterWorld, cueWorld, 0.24f);
                        Quaternion webRot = Quaternion.Euler(90f, yaw, 0f);
                        Vector3 webScale = new Vector3(8.8f, 8.8f, 1f);

                        // 2a. Deep navy-indigo (TrueTohno) / obsidian-crimson (Satsujinki) contour backing
                        SpawnElem(TrueTohnoTVfxAssets.QuadMesh, TrueTohnoTVfxAssets.WebBackingAlphaMat,
                            ModeDeathLineWeb, new Vector3(webCenter.x, floorY + 0.065f, webCenter.z), webRot,
                            scaleFrom: webScale, scaleTo: webScale, scalePow: 1f,
                            duration: webDur, delay: 0f, seed: 1.37f, alpha: 0.94f, auxA: 0f,
                            orient: OrientMode.Fixed, paletteVariant: palette);

                        // 2b. Pure blood-red HDR dendritic veins + crisp tight Death Point beads
                        SpawnElem(TrueTohnoTVfxAssets.QuadMesh, TrueTohnoTVfxAssets.AdditiveWorldMat,
                            ModeDeathLineWeb, new Vector3(webCenter.x, floorY + 0.085f, webCenter.z), webRot,
                            scaleFrom: webScale, scaleTo: webScale, scalePow: 1f,
                            duration: webDur, delay: 0f, seed: 1.37f, alpha: 0.96f, auxA: 0f,
                            orient: OrientMode.Fixed, paletteVariant: palette);

                        // 3. Subtle perimeter 3D Death-Line curtains framing the coil
                        Vector3 sideAxis = Vector3.Cross(Vector3.up, dir.sqrMagnitude > 1e-4f ? dir.normalized : fwdDir);
                        Quaternion wallRotA = Quaternion.LookRotation(sideAxis, Vector3.up) * Quaternion.Euler(-20f, 14f, 8f);
                        Quaternion wallRotB = Quaternion.LookRotation(-sideAxis, Vector3.up) * Quaternion.Euler(-20f, -16f, -10f);
                        SpawnElem(TrueTohnoTVfxAssets.QuadMesh, TrueTohnoTVfxAssets.AdditiveWorldMat,
                            ModeDeathLineWeb, duelMid + sideAxis * 3.1f + Vector3.up * 1.55f, wallRotA,
                            scaleFrom: new Vector3(7.2f, 3.8f, 1f), scaleTo: new Vector3(7.6f, 4.0f, 1f), scalePow: 1f,
                            duration: webDur, delay: 0.06f, seed: 3.11f, alpha: 0.24f, auxA: 1f,
                            orient: OrientMode.Fixed);
                        SpawnElem(TrueTohnoTVfxAssets.QuadMesh, TrueTohnoTVfxAssets.AdditiveWorldMat,
                            ModeDeathLineWeb, duelMid - sideAxis * 3.1f + Vector3.up * 1.55f, wallRotB,
                            scaleFrom: new Vector3(7.2f, 3.8f, 1f), scaleTo: new Vector3(7.6f, 4.0f, 1f), scalePow: 1f,
                            duration: webDur, delay: 0.08f, seed: 5.23f, alpha: 0.24f, auxA: 1f,
                            orient: OrientMode.Fixed);

                        // 4. Compact crimson Death-Point lock-on glint right on the victim's chest before FinalLunge
                        float lockDelay = Mathf.Max(0.06f, tAb.CoilDuration * 0.42f);
                        float lockDur = Mathf.Max(0.14f, tAb.CoilDuration - lockDelay + 0.06f);
                        SpawnElem(TrueTohnoTVfxAssets.QuadMesh, TrueTohnoTVfxAssets.AdditiveOverlayMat,
                            ModeStarGlint, new Vector3(cueWorld.x, floorY + 1.02f, cueWorld.z), Quaternion.identity,
                            scaleFrom: new Vector3(0.70f, 0.38f, 1f), scaleTo: new Vector3(1.95f, 0.98f, 1f), scalePow: 0.45f,
                            duration: lockDur, delay: lockDelay, seed: 6.7f, alpha: 0.80f, auxA: 1f,
                            orient: OrientMode.Billboard, cameraPull: 0.24f);

                        owner.PlayPositionalSound(SfxCoilClick, casterWorld, unit.TimeScale, unit.Id, 0.78f);
                    }
                    break;

                case TrueTohnoT.CueFinalLunge:
                    if (!hidden && TrueTohnoTVfxAssets.EnsureReady())
                    {
                        Vector3 startW = new Vector3(casterWorld.x, floorY, casterWorld.z);
                        Vector3 targetW = tAb.TargetId >= 0 && drawnWorld != null && drawnWorld.GetUnit(tAb.TargetId) is Unit tgt
                            ? WorldScale.ToWorld(tgt.Position)
                            : startW + fwdDir * 2.65f;
                        targetW.y = floorY;
                        Vector3 delta = targetW - startW;
                        delta.y = 0f;
                        float dist = Mathf.Max(2.2f, delta.magnitude + 0.55f);
                        Vector3 beamDir = delta.sqrMagnitude > 1e-4f ? delta.normalized : fwdDir;
                        Vector3 beamMid = startW + beamDir * (dist * 0.50f) + Vector3.up * 0.96f;

                        // Tight thrust spear strictly along Shiki's lunge path (electric-white/cyan on TrueTohno, backed crimson on Satsujinki)
                        if (isSaju)
                        {
                            SpawnElem(TrueTohnoTVfxAssets.SlashBladeMesh, TrueTohnoTVfxAssets.OverlayBackingAlphaMat,
                                ModeFinalBreakthrough, beamMid + beamDir * 0.15f, Quaternion.identity,
                                scaleFrom: new Vector3(dist + 0.90f, 1.50f, 1f), scaleTo: new Vector3(dist + 1.25f, 1.72f, 1f), scalePow: 0.45f,
                                duration: tAb.FinalLungeDuration, delay: 0f, seed: 2.1f, alpha: 0.80f, auxA: 0f,
                                orient: OrientMode.AxialBeam, beamAxis: beamDir, cameraPull: 0.18f, paletteVariant: palette);
                        }
                        SpawnElem(TrueTohnoTVfxAssets.SlashBladeMesh, TrueTohnoTVfxAssets.AdditiveOverlayMat,
                            ModeFinalBreakthrough, beamMid + beamDir * 0.15f, Quaternion.identity,
                            scaleFrom: new Vector3(dist + 0.90f, 1.40f, 1f), scaleTo: new Vector3(dist + 1.25f, 1.60f, 1f), scalePow: 0.45f,
                            duration: tAb.FinalLungeDuration, delay: 0f, seed: 2.1f, alpha: 0.88f, auxA: 0f,
                            orient: OrientMode.AxialBeam, beamAxis: beamDir, cameraPull: 0.18f, paletteVariant: palette);

                        owner.PlayPositionalSound(SfxDashWhip, startW, unit.TimeScale, unit.Id, 0.86f, pitchScale: 1.16f);
                        owner.PlayPositionalSound(SfxDashZip, startW, unit.TimeScale, unit.Id, 0.72f, pitchScale: 1.28f);
                    }
                    break;

                case TrueTohnoT.CueFinalImpact:
                    if (!hidden && TrueTohnoTVfxAssets.EnsureReady())
                    {
                        Vector3 hitCenter = new Vector3(cueWorld.x, floorY + 1.02f, cueWorld.z);
                        Quaternion thrustRot = Quaternion.LookRotation(fwdDir, Vector3.up);

                        // 1. Tight Crimson-White Sever Star Glint right at the heart of the X
                        SpawnElem(TrueTohnoTVfxAssets.QuadMesh, TrueTohnoTVfxAssets.AdditiveOverlayMat,
                            ModeStarGlint, hitCenter, Quaternion.identity,
                            scaleFrom: new Vector3(3.10f, 1.40f, 1f), scaleTo: new Vector3(3.75f, 1.60f, 1f), scalePow: 0.45f,
                            duration: 0.10f, delay: 0f, seed: 4.1f, alpha: 0.82f, auxA: 1f,
                            orient: OrientMode.Billboard, cameraPull: 0.24f);

                        // 2. Compact Ground Death-Line Sever Shockwave Ring igniting jagged web cracks tightly around the strike
                        Quaternion floorRingRot = Quaternion.Euler(90f, Mathf.Atan2(fwdDir.x, fwdDir.z) * Mathf.Rad2Deg, 0f);
                        SpawnElem(TrueTohnoTVfxAssets.QuadMesh, TrueTohnoTVfxAssets.WebBackingAlphaMat,
                            ModeImpactShockwave, new Vector3(cueWorld.x, floorY + 0.055f, cueWorld.z), floorRingRot,
                            scaleFrom: new Vector3(0.95f, 0.95f, 1f), scaleTo: new Vector3(4.00f, 4.00f, 1f), scalePow: 0.36f,
                            duration: 0.19f, delay: 0f, seed: 1.9f, alpha: 0.78f, auxA: 0f,
                            orient: OrientMode.Fixed);
                        SpawnElem(TrueTohnoTVfxAssets.QuadMesh, TrueTohnoTVfxAssets.AdditiveWorldMat,
                            ModeImpactShockwave, new Vector3(cueWorld.x, floorY + 0.070f, cueWorld.z), floorRingRot,
                            scaleFrom: new Vector3(0.95f, 0.95f, 1f), scaleTo: new Vector3(4.00f, 4.00f, 1f), scalePow: 0.36f,
                            duration: 0.19f, delay: 0f, seed: 1.9f, alpha: 0.86f, auxA: 0f,
                            orient: OrientMode.Fixed);

                        // 3. Compact 3D Directional Air Blast Ring punching forward along the strike axis
                        SpawnElem(TrueTohnoTVfxAssets.QuadMesh, TrueTohnoTVfxAssets.OverlayBackingAlphaMat,
                            ModeImpactShockwave, hitCenter + fwdDir * 0.35f, thrustRot,
                            scaleFrom: new Vector3(0.70f, 0.70f, 1f), scaleTo: new Vector3(2.35f, 2.35f, 1f), scalePow: 0.36f,
                            duration: 0.15f, delay: 0.01f, seed: 3.4f, alpha: 0.70f, auxA: 1f,
                            orient: OrientMode.Fixed);
                        SpawnElem(TrueTohnoTVfxAssets.QuadMesh, TrueTohnoTVfxAssets.AdditiveOverlayMat,
                            ModeImpactShockwave, hitCenter + fwdDir * 0.35f, thrustRot,
                            scaleFrom: new Vector3(0.70f, 0.70f, 1f), scaleTo: new Vector3(2.35f, 2.35f, 1f), scalePow: 0.36f,
                            duration: 0.15f, delay: 0.01f, seed: 3.4f, alpha: 0.78f, auxA: 1f,
                            orient: OrientMode.Fixed);

                        // 4. Duel-scale Deep-Crimson X (dark-arterial alpha backing + additive HDR core) + Electric-Blue Sever Line
                        SpawnElem(TrueTohnoTVfxAssets.SlashBladeMesh, TrueTohnoTVfxAssets.OverlayBackingAlphaMat,
                            ModeCrimsonFinisherBlade, hitCenter, Quaternion.identity,
                            scaleFrom: new Vector3(5.80f, 0.96f, 1f), scaleTo: new Vector3(6.45f, 0.72f, 1f), scalePow: 0.5f,
                            duration: 0.22f, delay: 0f, seed: 3.17f, alpha: 0.88f, auxA: 0f,
                            orient: OrientMode.Billboard, billboardRollDeg: 46f, cameraPull: 0.20f);
                        SpawnElem(TrueTohnoTVfxAssets.SlashBladeMesh, TrueTohnoTVfxAssets.AdditiveOverlayMat,
                            ModeCrimsonFinisherBlade, hitCenter, Quaternion.identity,
                            scaleFrom: new Vector3(5.80f, 0.88f, 1f), scaleTo: new Vector3(6.45f, 0.66f, 1f), scalePow: 0.5f,
                            duration: 0.22f, delay: 0f, seed: 3.17f, alpha: 0.96f, auxA: 0f,
                            orient: OrientMode.Billboard, billboardRollDeg: 46f, cameraPull: 0.20f);

                        SpawnElem(TrueTohnoTVfxAssets.SlashBladeMesh, TrueTohnoTVfxAssets.OverlayBackingAlphaMat,
                            ModeCrimsonFinisherBlade, hitCenter, Quaternion.identity,
                            scaleFrom: new Vector3(5.80f, 0.96f, 1f), scaleTo: new Vector3(6.45f, 0.72f, 1f), scalePow: 0.5f,
                            duration: 0.22f, delay: 0f, seed: 3.89f, alpha: 0.88f, auxA: 0f,
                            orient: OrientMode.Billboard, billboardRollDeg: -46f, cameraPull: 0.20f);
                        SpawnElem(TrueTohnoTVfxAssets.SlashBladeMesh, TrueTohnoTVfxAssets.AdditiveOverlayMat,
                            ModeCrimsonFinisherBlade, hitCenter, Quaternion.identity,
                            scaleFrom: new Vector3(5.80f, 0.88f, 1f), scaleTo: new Vector3(6.45f, 0.66f, 1f), scalePow: 0.5f,
                            duration: 0.22f, delay: 0f, seed: 3.89f, alpha: 0.96f, auxA: 0f,
                            orient: OrientMode.Billboard, billboardRollDeg: -46f, cameraPull: 0.20f);

                        Vector3 severAxis = (fwdDir + Vector3.up * 0.06f).normalized;
                        if (isSaju)
                        {
                            SpawnElem(TrueTohnoTVfxAssets.SlashBladeMesh, TrueTohnoTVfxAssets.OverlayBackingAlphaMat,
                                ModeCrimsonFinisherBlade, hitCenter, Quaternion.identity,
                                scaleFrom: new Vector3(6.75f, 0.64f, 1f), scaleTo: new Vector3(7.35f, 0.48f, 1f), scalePow: 0.5f,
                                duration: 0.22f, delay: 0f, seed: 4.17f, alpha: 0.82f, auxA: 1f,
                                orient: OrientMode.AxialBeam, beamAxis: severAxis, cameraPull: 0.22f, paletteVariant: palette);
                        }
                        SpawnElem(TrueTohnoTVfxAssets.SlashBladeMesh, TrueTohnoTVfxAssets.AdditiveOverlayMat,
                            ModeCrimsonFinisherBlade, hitCenter, Quaternion.identity,
                            scaleFrom: new Vector3(6.75f, 0.56f, 1f), scaleTo: new Vector3(7.35f, 0.42f, 1f), scalePow: 0.5f,
                            duration: 0.22f, delay: 0f, seed: 4.17f, alpha: 0.92f, auxA: 1f,
                            orient: OrientMode.AxialBeam, beamAxis: severAxis, cameraPull: 0.22f, paletteVariant: palette);

                        // 5. Visceral 3D enemy blood eruption peaking through the brief impact beat into launch!
                        SpawnEnemyWoundBloodEruption(cueWorld, fwdDir, floorY);

                        if (activeTargetId >= 0)
                            owner.TriggerHitFlash(activeTargetId, 0.20f);

                        delayedBloodSfxTimer = 0.05f;
                        delayedBloodSfxPos = hitCenter;

                        // Layered fighting-game finisher crunch: blade sever + Death-Line pierce.
                        owner.PlayPositionalSound(SfxFinalSlice, hitCenter, unit.TimeScale, unit.Id, 0.92f, pitchScale: 0.94f);
                        owner.PlayPositionalSound(SfxFinalSlash, hitCenter, unit.TimeScale, unit.Id, 0.85f);
                    }
                    if (isParticipant)
                    {
                        FollowCamera.Shake(2.85f, 0.14f);
                        GameHud.TriggerScreenFlash(Hit7FlashStart, Hit7FlashEnd, 0.10f);
                    }
                    break;

                case TrueTohnoT.CueFinalLaunch:
                    trackedVictimId = activeTargetId;
                    victimLaunchParticipant = isParticipant;
                    victimLaunchLandTimer = Mathf.Max(0.10f, tAb.LaunchDuration);
                    victimLaunchBloodTick = 0.042f;
                    launchTrailSeq = 0;
                    victimLaunchDir = fwdDir;
                    victimLaunchLandingPos = cueWorld + fwdDir * (tAb.LaunchDistance * WorldScale.MetersPerUnit);
                    victimLaunchLandingPos.y = floorY;
                    if (!hidden && TrueTohnoTVfxAssets.EnsureReady())
                    {
                        Vector3 takeoffCenter = new Vector3(cueWorld.x, floorY + 1.05f, cueWorld.z);
                        Quaternion thrustRot = Quaternion.LookRotation(fwdDir, Vector3.up);

                        // Compact torso-scale blast-off shock ring + clean airborne blood burst (no ground smoke cluttering the bloodstain)
                        SpawnElem(TrueTohnoTVfxAssets.QuadMesh, TrueTohnoTVfxAssets.OverlayBackingAlphaMat,
                            ModeImpactShockwave, takeoffCenter + fwdDir * 0.25f, thrustRot,
                            scaleFrom: new Vector3(0.80f, 0.80f, 1f), scaleTo: new Vector3(2.60f, 2.60f, 1f), scalePow: 0.36f,
                            duration: 0.16f, delay: 0f, seed: 5.7f, alpha: 0.70f, auxA: 1f,
                            orient: OrientMode.Fixed);
                        SpawnElem(TrueTohnoTVfxAssets.QuadMesh, TrueTohnoTVfxAssets.AdditiveOverlayMat,
                            ModeImpactShockwave, takeoffCenter + fwdDir * 0.25f, thrustRot,
                            scaleFrom: new Vector3(0.80f, 0.80f, 1f), scaleTo: new Vector3(2.60f, 2.60f, 1f), scalePow: 0.36f,
                            duration: 0.16f, delay: 0f, seed: 5.7f, alpha: 0.78f, auxA: 1f,
                            orient: OrientMode.Fixed);

                        SpawnAirborneBloodDrops(takeoffCenter, fwdDir, floorY, 99);
                        if (activeTargetId >= 0)
                            owner.TriggerHitFlash(activeTargetId, 0.12f);
                    }
                    if (isParticipant && tAb.ImpactHoldDuration >= 0.10f)
                        FollowCamera.Shake(1.45f, 0.10f);
                    break;
            }
        }

        void SpawnEnemyWoundBloodEruption(Vector3 victimFloorPos, Vector3 thrustDir, float floorY)
        {
            Vector3 dir = new Vector3(thrustDir.x, 0f, thrustDir.z);
            if (dir.sqrMagnitude < 1e-4f) dir = Vector3.right;
            else dir.Normalize();

            Vector3 woundPos = new Vector3(victimFloorPos.x, floorY + 1.02f, victimFloorPos.z);
            Quaternion thrustRot = Quaternion.LookRotation(dir, Vector3.up);
            Vector3 right = Vector3.Cross(Vector3.up, dir).normalized;

            // =========================================================================
            // WAVE A (+0.00..0.24s): Immediate pierce-through arterial whip-jets driving straight along fwdDir
            // =========================================================================
            SpawnElem(TrueTohnoTVfxAssets.BloodSpraySheetMesh, TrueTohnoTVfxAssets.WorldBloodAlphaMat,
                ModeBloodSpraySheet, woundPos + dir * 0.10f + Vector3.up * 0.04f, thrustRot * Quaternion.Euler(-4f, 10f, 16f),
                scaleFrom: new Vector3(1.35f, 1.45f, 3.10f), scaleTo: new Vector3(1.95f, 1.85f, 4.55f), scalePow: 0.38f,
                duration: 0.24f, delay: 0.00f, seed: 1.07f, alpha: 0.94f, auxA: 1f,
                orient: OrientMode.Fixed);
            SpawnElem(TrueTohnoTVfxAssets.BloodSpraySheetMesh, TrueTohnoTVfxAssets.WorldBloodAlphaMat,
                ModeBloodSpraySheet, woundPos + dir * 0.10f - Vector3.up * 0.04f, thrustRot * Quaternion.Euler(-3f, -12f, -22f),
                scaleFrom: new Vector3(1.30f, 1.35f, 2.95f), scaleTo: new Vector3(1.85f, 1.75f, 4.30f), scalePow: 0.38f,
                duration: 0.23f, delay: 0.01f, seed: 2.13f, alpha: 0.92f, auxA: 1f,
                orient: OrientMode.Fixed);

            // =========================================================================
            // WAVE B (+0.05..0.40s): MAIN 3D ARTERIAL ERUPTION — peaks right across the 0.15s impact beat
            // as the victim lifts off, driving cleanly along fwdDir with natural arc!
            // =========================================================================
            // 1. Primary directional 3D exit-wound arterial burst
            SpawnElem(TrueTohnoTVfxAssets.BloodSpraySheetMesh, TrueTohnoTVfxAssets.WorldBloodAlphaMat,
                ModeBloodSpraySheet, woundPos + dir * 0.08f, thrustRot * Quaternion.Euler(-4f, 0f, 0f),
                scaleFrom: new Vector3(2.45f, 2.25f, 3.65f), scaleTo: new Vector3(3.55f, 2.95f, 5.10f), scalePow: 0.42f,
                duration: 0.35f, delay: 0.05f, seed: 3.17f, alpha: 0.95f, auxA: 0f,
                orient: OrientMode.Fixed);

            // 2. Cross-plane tilted 3D exit-wound burst (full 3D volume from all 4 compass angles!)
            SpawnElem(TrueTohnoTVfxAssets.BloodSpraySheetMesh, TrueTohnoTVfxAssets.WorldBloodAlphaMat,
                ModeBloodSpraySheet, woundPos + dir * 0.12f, thrustRot * Quaternion.Euler(-6f, 8f, 52f),
                scaleFrom: new Vector3(2.20f, 2.10f, 3.30f), scaleTo: new Vector3(3.15f, 2.75f, 4.65f), scalePow: 0.44f,
                duration: 0.34f, delay: 0.06f, seed: 4.41f, alpha: 0.90f, auxA: 0f,
                orient: OrientMode.Fixed);

            // 3. High-velocity exit-wound arterial whip-jets shooting straight out the back
            SpawnElem(TrueTohnoTVfxAssets.BloodSpraySheetMesh, TrueTohnoTVfxAssets.WorldBloodAlphaMat,
                ModeBloodSpraySheet, woundPos + dir * 0.10f, thrustRot * Quaternion.Euler(-5f, -13f, -38f),
                scaleFrom: new Vector3(1.65f, 1.85f, 3.70f), scaleTo: new Vector3(2.40f, 2.40f, 5.45f), scalePow: 0.38f,
                duration: 0.33f, delay: 0.05f, seed: 5.29f, alpha: 0.94f, auxA: 1f,
                orient: OrientMode.Fixed);

            // 4. Two oblique X-slash arterial bursts tearing out from the victim's left & right flanks
            SpawnElem(TrueTohnoTVfxAssets.BloodSpraySheetMesh, TrueTohnoTVfxAssets.WorldBloodAlphaMat,
                ModeBloodSpraySheet, woundPos + Vector3.up * 0.06f, thrustRot * Quaternion.Euler(-10f, 48f, 32f),
                scaleFrom: new Vector3(1.65f, 1.75f, 2.55f), scaleTo: new Vector3(2.45f, 2.30f, 3.70f), scalePow: 0.42f,
                duration: 0.32f, delay: 0.06f, seed: 6.51f, alpha: 0.86f, auxA: 0f,
                orient: OrientMode.Fixed);
            SpawnElem(TrueTohnoTVfxAssets.BloodSpraySheetMesh, TrueTohnoTVfxAssets.WorldBloodAlphaMat,
                ModeBloodSpraySheet, woundPos - Vector3.up * 0.02f, thrustRot * Quaternion.Euler(-8f, -50f, -34f),
                scaleFrom: new Vector3(1.55f, 1.70f, 2.45f), scaleTo: new Vector3(2.35f, 2.20f, 3.55f), scalePow: 0.42f,
                duration: 0.32f, delay: 0.07f, seed: 7.17f, alpha: 0.84f, auxA: 0f,
                orient: OrientMode.Fixed);

            // 5. Translucent billowing arterial blood mist behind the victim (real alpha tear, ZTest LEqual!)
            SpawnElem(TrueTohnoTVfxAssets.QuadMesh, TrueTohnoTVfxAssets.WorldBloodAlphaMat,
                ModeBloodMist, woundPos + dir * 0.70f + Vector3.up * 0.12f, Quaternion.identity,
                scaleFrom: new Vector3(2.15f, 2.00f, 1f), scaleTo: new Vector3(4.35f, 4.00f, 1f), scalePow: 0.52f,
                duration: 0.36f, delay: 0.05f, seed: 0f, alpha: 0.80f, auxA: 0f,
                orient: OrientMode.Billboard, billboardRollDeg: 18f, cameraPull: -0.22f);
            SpawnElem(TrueTohnoTVfxAssets.QuadMesh, TrueTohnoTVfxAssets.WorldBloodAlphaMat,
                ModeBloodMist, woundPos + dir * 1.65f, Quaternion.identity,
                scaleFrom: new Vector3(1.75f, 1.65f, 1f), scaleTo: new Vector3(3.75f, 3.45f, 1f), scalePow: 0.52f,
                duration: 0.35f, delay: 0.08f, seed: 3f, alpha: 0.66f, auxA: 0f,
                orient: OrientMode.Billboard, billboardRollDeg: -26f, cameraPull: -0.18f);

            // 6. 26 fast, readable 3D ballistic blood droplets erupting PAST the leading edge of the spray!
            for (int k = 0; k < 26; k++)
            {
                bool waveA = k < 8;
                bool exitCone = k < 18;
                float h0 = DetHash(k * 3 + 1);
                float h1 = DetHash(k * 3 + 2);
                float h2 = DetHash(k * 3 + 3);

                float yawDeg = exitCone
                    ? Mathf.Lerp(-34f, 34f, h0)
                    : ((k & 1) == 0 ? Mathf.Lerp(40f, 84f, h0) : Mathf.Lerp(-84f, -40f, h0));
                float speed = exitCone ? Mathf.Lerp(7.8f, 16.0f, h1) : Mathf.Lerp(5.0f, 10.5f, h1);
                float upVel = exitCone ? Mathf.Lerp(2.4f, 5.4f, h2) : Mathf.Lerp(2.6f, 5.2f, h2);

                Vector3 horiz = Quaternion.AngleAxis(yawDeg, Vector3.up) * dir;
                Vector3 vel = horiz * speed + Vector3.up * upVel;
                Vector3 origin = woundPos + dir * Mathf.Lerp(0.15f, 0.55f, h0)
                    + right * Mathf.Lerp(-0.24f, 0.24f, h1)
                    + Vector3.up * Mathf.Lerp(-0.10f, 0.28f, h2);

                float dropLen = Mathf.Lerp(0.28f, 0.64f, h1);
                float dropWid = Mathf.Lerp(0.085f, 0.175f, h2);
                float dur = waveA ? Mathf.Lerp(0.26f, 0.36f, h0) : Mathf.Lerp(0.32f, 0.44f, h0);
                float delay = waveA ? Mathf.Lerp(0.00f, 0.02f, h2) : Mathf.Lerp(0.03f, 0.06f, h2);
                SpawnBloodDroplet(origin, vel, floorY, dropLen, dropWid, dur, delay, alpha: Mathf.Lerp(0.88f, 0.98f, h1), seed: k * 0.71f);
            }

            // 7. Grounded directional arterial splatter staining the pavement behind the victim (4.0 x 5.4 m!)
            SpawnElem(TrueTohnoTVfxAssets.GroundSplatterMesh, TrueTohnoTVfxAssets.GroundBloodAlphaMat,
                ModeGroundBloodSplatter, new Vector3(victimFloorPos.x, floorY + 0.045f, victimFloorPos.z), thrustRot,
                scaleFrom: new Vector3(2.95f, 1f, 4.05f), scaleTo: new Vector3(4.00f, 1f, 5.40f), scalePow: 0.35f,
                duration: 2.60f, delay: 0.02f, seed: 1.7f, alpha: 0.92f, auxA: 0f,
                orient: OrientMode.Fixed);

            float yawDegFloor = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;
            SpawnElem(TrueTohnoTVfxAssets.QuadMesh, TrueTohnoTVfxAssets.GroundBloodAlphaMat,
                ModeGroundBloodSplatter, new Vector3(victimFloorPos.x, floorY + 0.050f, victimFloorPos.z) + dir * 2.35f,
                Quaternion.Euler(90f, yawDegFloor - 40f, 0f),
                scaleFrom: new Vector3(3.10f, 3.10f, 1f), scaleTo: new Vector3(3.65f, 3.65f, 1f), scalePow: 0.4f,
                duration: 2.45f, delay: 0.08f, seed: 5f, alpha: 0.78f, auxA: 1f,
                orient: OrientMode.Fixed);
        }

        void SpawnAirborneBloodDrops(Vector3 victimTorsoPos, Vector3 launchDir, float floorY, int seq)
        {
            Vector3 dir = new Vector3(launchDir.x, 0f, launchDir.z);
            if (dir.sqrMagnitude < 1e-4f) dir = Vector3.right;
            else dir.Normalize();

            // Subtle trailing arterial mist puff off the launched victim's wound at takeoff and every 2nd air tick
            if (seq == 99 || (seq & 1) == 0)
            {
                bool takeoff = seq == 99;
                SpawnElem(TrueTohnoTVfxAssets.QuadMesh, TrueTohnoTVfxAssets.WorldBloodAlphaMat,
                    ModeBloodMist, victimTorsoPos, Quaternion.identity,
                    scaleFrom: takeoff ? new Vector3(1.50f, 1.40f, 1f) : new Vector3(1.10f, 1.05f, 1f),
                    scaleTo: takeoff ? new Vector3(2.95f, 2.70f, 1f) : new Vector3(2.30f, 2.10f, 1f),
                    scalePow: 0.55f, duration: takeoff ? 0.28f : 0.25f, delay: 0f,
                    seed: (seq % 7) + 1f, alpha: takeoff ? 0.68f : 0.54f, auxA: 0f,
                    orient: OrientMode.Billboard, billboardRollDeg: seq * 37f, cameraPull: -0.10f);
            }

            // Compact natural blood droplets shedding off the flying victim (ZERO long stiff red sticks!)
            int count = seq == 99 ? 7 : 3;
            for (int k = 0; k < count; k++)
            {
                int idx = seq * 7 + k;
                float h0 = DetHash(idx * 3 + 11);
                float h1 = DetHash(idx * 3 + 12);
                float h2 = DetHash(idx * 3 + 13);

                float yawDeg = Mathf.Lerp(-70f, 70f, h0);
                Vector3 horiz = Quaternion.AngleAxis(yawDeg, Vector3.up) * dir;
                Vector3 vel = horiz * Mathf.Lerp(1.6f, 4.2f, h1) + Vector3.up * Mathf.Lerp(0.7f, 2.3f, h2);
                SpawnBloodDroplet(victimTorsoPos, vel, floorY,
                    length: Mathf.Lerp(0.18f, 0.36f, h1),
                    width: Mathf.Lerp(0.068f, 0.125f, h2),
                    duration: Mathf.Lerp(0.24f, 0.34f, h0),
                    delay: 0f, alpha: 0.90f, seed: idx * 0.53f);
            }
        }

        void SpawnLandingBloodSpatter(Vector3 landPos, Vector3 launchDir)
        {
            Vector3 dir = new Vector3(launchDir.x, 0f, launchDir.z);
            if (dir.sqrMagnitude < 1e-4f) dir = Vector3.right;
            else dir.Normalize();
            float yaw = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;

            SpawnElem(TrueTohnoTVfxAssets.QuadMesh, TrueTohnoTVfxAssets.GroundBloodAlphaMat,
                ModeGroundBloodSplatter, new Vector3(landPos.x, landPos.y + 0.046f, landPos.z) + dir * 0.15f,
                Quaternion.Euler(90f, yaw + 25f, 0f),
                scaleFrom: new Vector3(2.15f, 2.15f, 1f), scaleTo: new Vector3(2.80f, 2.80f, 1f), scalePow: 0.4f,
                duration: 2.35f, delay: 0f, seed: 7f, alpha: 0.90f, auxA: 1f,
                orient: OrientMode.Fixed);

            for (int k = 0; k < 8; k++)
            {
                float h0 = DetHash(k * 5 + 41);
                float h1 = DetHash(k * 5 + 42);
                Vector3 horiz = Quaternion.AngleAxis(Mathf.Lerp(-135f, 135f, h0), Vector3.up) * dir;
                Vector3 vel = horiz * Mathf.Lerp(2.0f, 4.5f, h1) + Vector3.up * Mathf.Lerp(1.6f, 3.2f, h0);
                SpawnBloodDroplet(landPos + Vector3.up * 0.20f, vel, landPos.y,
                    length: Mathf.Lerp(0.18f, 0.38f, h1), width: Mathf.Lerp(0.068f, 0.125f, h0),
                    duration: 0.26f, delay: 0f, alpha: 0.88f, seed: k * 0.91f);
            }
        }

        void SpawnBloodDroplet(
            Vector3 origin,
            Vector3 velocity,
            float floorY,
            float length,
            float width,
            float duration,
            float delay,
            float alpha,
            float seed)
        {
            if (TrueTohnoTVfxAssets.QuadMesh == null || TrueTohnoTVfxAssets.WorldBloodAlphaMat == null) return;

            var go = new GameObject("TrueTohnoTVfx_11");
            go.hideFlags = HideFlags.DontSave;
            go.transform.position = origin;
            go.transform.localScale = new Vector3(length, width, 1f);

            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = TrueTohnoTVfxAssets.QuadMesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = TrueTohnoTVfxAssets.WorldBloodAlphaMat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            mr.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            mr.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;

            var elem = new ActiveElem
            {
                Go = go,
                Mr = mr,
                Mpb = new MaterialPropertyBlock(),
                Mode = ModeBloodDroplet,
                Elapsed = -Mathf.Max(0f, delay),
                Duration = Mathf.Max(0.08f, duration),
                Seed = seed,
                Alpha = alpha,
                AuxA = 0f,
                AuxB = 1f,
                Orient = OrientMode.BallisticDrop,
                BeamAxis = velocity.sqrMagnitude > 1e-4f ? velocity.normalized : Vector3.right,
                WorldPos = origin,
                Velocity = velocity,
                Gravity = 13.5f,
                FloorY = floorY,
                BaseDropLength = length,
                BaseDropWidth = width,
            };
            UpdateElemVisual(elem, hidden: false, cam: null);
            activeElems.Add(elem);
        }

        static float DetHash(int n)
        {
            uint x = (uint)(n * 747796405 + 2891336453);
            x = ((x >> (int)((x >> 28) + 4)) ^ x) * 277803737u;
            x = (x >> 22) ^ x;
            return (x & 0x00FFFFFFu) / (float)0x01000000u;
        }

        void SpawnElem(
            Mesh mesh,
            Material mat,
            int mode,
            Vector3 worldPos,
            Quaternion fixedRot,
            Vector3 scaleFrom,
            Vector3 scaleTo,
            float scalePow,
            float duration,
            float delay,
            float seed,
            float alpha,
            float auxA,
            OrientMode orient,
            float billboardRollDeg = 0f,
            Vector3 beamAxis = default,
            float cameraPull = 0.28f,
            float spinDegPerSec = 0f,
            Vector2 screenOffset = default,
            float paletteVariant = 0f)
        {
            if (mesh == null || mat == null) return;

            var go = new GameObject($"TrueTohnoTVfx_{mode}");
            go.hideFlags = HideFlags.DontSave;
            go.transform.position = worldPos;
            go.transform.rotation = fixedRot;
            go.transform.localScale = scaleFrom;

            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            mr.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            mr.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;

            var elem = new ActiveElem
            {
                Go = go,
                Mr = mr,
                Mpb = new MaterialPropertyBlock(),
                Mode = mode,
                Elapsed = -Mathf.Max(0f, delay),
                Duration = Mathf.Max(0.05f, duration),
                Seed = seed,
                Alpha = alpha,
                AuxA = auxA,
                AuxB = 1f,
                PaletteVariant = paletteVariant,
                Orient = orient,
                BillboardRollDeg = billboardRollDeg,
                BeamAxis = beamAxis.sqrMagnitude > 1e-4f ? beamAxis.normalized : Vector3.right,
                CameraPull = cameraPull,
                WorldPos = worldPos,
                FixedRot = fixedRot,
                ScaleFrom = scaleFrom,
                ScaleTo = scaleTo,
                ScalePow = Mathf.Max(0.1f, scalePow),
                SpinDegPerSec = spinDegPerSec,
                ScreenOffset = screenOffset,
            };
            UpdateElemVisual(elem, hidden: false, cam: null);
            activeElems.Add(elem);
        }

        void StepActiveElems(float dt, bool hidden)
        {
            if (activeElems.Count == 0) return;
            var cam = Camera.main;

            for (int i = activeElems.Count - 1; i >= 0; i--)
            {
                var elem = activeElems[i];
                elem.Elapsed += dt;
                if (elem.Orient == OrientMode.BallisticDrop && elem.Elapsed >= 0f && dt > 0f)
                {
                    elem.Velocity.y -= elem.Gravity * dt;
                    elem.WorldPos += elem.Velocity * dt;
                    if (elem.WorldPos.y <= elem.FloorY + 0.035f)
                    {
                        elem.WorldPos.y = elem.FloorY + 0.035f;
                        elem.Velocity.x *= 0.25f;
                        elem.Velocity.z *= 0.25f;
                        elem.Velocity.y = 0f;
                        elem.Elapsed += dt * 1.6f;
                    }
                }
                if (elem.Elapsed >= elem.Duration || elem.Go == null)
                {
                    if (elem.Go != null) ViewRuntimeUtils.DestroySafe(elem.Go);
                    activeElems.RemoveAt(i);
                    continue;
                }
                UpdateElemVisual(elem, hidden, cam);
            }
        }

        internal static Quaternion ComputeAxialBeamRotation(Vector3 beamAxis, Vector3 worldPos, Camera cam)
        {
            Vector3 right = beamAxis.sqrMagnitude > 1e-4f ? beamAxis.normalized : Vector3.right;
            Vector3 toCam = cam != null ? (cam.transform.position - worldPos) : new Vector3(0f, 1f, -0.65f);
            if (toCam.sqrMagnitude < 1e-4f) toCam = Vector3.up;
            else toCam.Normalize();

            Vector3 up = Vector3.Cross(toCam, right);
            if (up.sqrMagnitude < 1e-4f) up = Vector3.Cross(Vector3.up, right);
            if (up.sqrMagnitude < 1e-4f) up = Vector3.forward;
            else up.Normalize();
            Vector3 fwd = Vector3.Cross(right, up).normalized;
            return Quaternion.LookRotation(fwd, up);
        }

        static void UpdateElemVisual(ActiveElem elem, bool hidden, Camera cam)
        {
            if (elem.Mr == null) return;
            bool visible = !hidden && elem.Elapsed >= 0f;
            if (elem.Mr.enabled != visible) elem.Mr.enabled = visible;
            if (!visible) return;

            float prog = Mathf.Clamp01(elem.Elapsed / elem.Duration);
            var c = cam != null ? cam : Camera.main;

            if (elem.Orient == OrientMode.BallisticDrop)
            {
                float speed = elem.Velocity.magnitude;
                Vector3 velDir = speed > 0.20f ? (elem.Velocity / speed) : elem.BeamAxis;
                elem.BeamAxis = velDir;
                float len = elem.BaseDropLength * Mathf.Lerp(0.60f, 1.12f, Mathf.Clamp01(speed / 10.0f));
                elem.Go.transform.position = elem.WorldPos;
                elem.Go.transform.rotation = ComputeAxialBeamRotation(velDir, elem.WorldPos, c);
                elem.Go.transform.localScale = new Vector3(len, elem.BaseDropWidth, 1f);
            }
            else
            {
                float scaleT = Mathf.Pow(prog, elem.ScalePow);
                elem.Go.transform.localScale = Vector3.LerpUnclamped(elem.ScaleFrom, elem.ScaleTo, scaleT);

                switch (elem.Orient)
                {
                    case OrientMode.Billboard:
                        if (c != null)
                        {
                            elem.Go.transform.rotation = c.transform.rotation * Quaternion.Euler(0f, 0f, elem.BillboardRollDeg);
                            Vector3 pos = elem.WorldPos - c.transform.forward * elem.CameraPull;
                            if (elem.ScreenOffset.sqrMagnitude > 1e-6f)
                                pos += c.transform.right * elem.ScreenOffset.x + c.transform.up * elem.ScreenOffset.y;
                            elem.Go.transform.position = pos;
                        }
                        break;

                    case OrientMode.AxialBeam:
                        elem.Go.transform.rotation = ComputeAxialBeamRotation(elem.BeamAxis, elem.WorldPos, c);
                        if (c != null)
                            elem.Go.transform.position = elem.WorldPos - c.transform.forward * elem.CameraPull;
                        break;

                    case OrientMode.SpinningArc:
                        elem.Go.transform.rotation = elem.FixedRot * Quaternion.Euler(0f, elem.Elapsed * elem.SpinDegPerSec, 0f);
                        break;
                }
            }

            elem.Mpb.SetFloat(ModeId, elem.Mode);
            elem.Mpb.SetVector(ParamsId, new Vector4(prog, elem.Seed, elem.Alpha, elem.AuxA));
            elem.Mpb.SetVector(ExtraId, new Vector4(elem.AuxB, 1f, elem.PaletteVariant, 0f));
            elem.Mr.SetPropertyBlock(elem.Mpb);
        }

        static Quaternion FacingRot(System.Numerics.Vector2 facing)
        {
            var d = new Vector3(facing.X, 0f, facing.Y);
            return d.sqrMagnitude > 1e-6f ? Quaternion.LookRotation(d, Vector3.up) : Quaternion.identity;
        }

        static float EffectiveAnimScale(Unit unit) =>
            Mathf.Max(0f, unit != null ? unit.TimeScale : 1f);

        static void SyncActiveClipSpeed(UnitViews.Entry e, Unit unit, bool holdEnd = false)
        {
            if (e?.Animation == null || string.IsNullOrEmpty(e.Clip)) return;
            if (e.Animation[e.Clip] is AnimationState st)
            {
                if (holdEnd && st.length > 0.02f && st.time >= st.length - 0.015f)
                {
                    st.time = st.length - 0.015f;
                    st.speed = 0f;
                    return;
                }
                st.speed = e.ActionBaseRate * EffectiveAnimScale(unit);
            }
        }

        void PlayClipAt(
            UnitViews.Entry e,
            Unit unit,
            string clip,
            float startTime,
            float rate,
            float holdDuration,
            float playOutRate,
            float fadeIn,
            bool loop)
        {
            var anim = e.Animation;
            if (anim == null || string.IsNullOrEmpty(clip)) return;
            var state = anim[clip];
            if (state == null) return;
            float animScale = EffectiveAnimScale(unit);
            bool smoothCrossFade = fadeIn > 0.001f && !string.IsNullOrEmpty(e.Clip) && e.Clip != clip && anim.IsPlaying(e.Clip);
            if (!smoothCrossFade && e.Clip != clip)
                RestoreRestPose();
            // Never mutate shared clips to ClampForever (causes lasting wrap pollution on attack_1 / spell_four / etc.),
            // and preserve native WrapMode.Loop on clips like spell_two (used by TohnoShikiW).
            state.wrapMode = loop || (state.clip != null && state.clip.wrapMode == WrapMode.Loop)
                ? WrapMode.Loop
                : WrapMode.Once;
            state.speed = rate * animScale;
            float clampedTime = Mathf.Clamp(startTime, 0f, Mathf.Max(0f, state.length - 0.001f));
            if (smoothCrossFade)
            {
                anim.CrossFade(clip, ViewClock.ScaledCrossFade(fadeIn, animScale), PlayMode.StopAll);
                state.time = clampedTime;
            }
            else
            {
                state.time = clampedTime;
                anim.Play(clip, PlayMode.StopAll);
                state.time = clampedTime;
                anim.Sample();
            }
            e.Bodygroups?.ApplyAt(state.clip, clampedTime);
            e.Clip = clip;
            e.ActionBaseRate = rate;
            e.ActionRemaining = holdDuration;
            e.PlayOutRate = playOutRate;
        }
    }
}
