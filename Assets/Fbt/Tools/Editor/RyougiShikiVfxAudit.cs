using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using Fbt.Core;
using Fbt.View;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;
using Vec2 = System.Numerics.Vector2;

namespace Fbt.Tools
{
    /// <summary>
    /// Shared, decoupled EditMode visual audit harness for Ryougi Shiki VFX.
    /// References ONLY stable project types (<see cref="VisualAuditArena"/>, <see cref="VfxPlayer"/>,
    /// <see cref="Simulation"/>, <see cref="UnitViews"/>, <see cref="RyougiShikiLoadoutView"/>,
    /// <see cref="TohnoShikiLoadoutView"/>, <see cref="RyougiShikiVfxEngine"/>, <see cref="HoverOutlineRenderFeature"/>)
    /// so it persists safely across all VFX concepts and hero-file rollbacks.
    /// </summary>
    public static class RyougiShikiVfxAudit
    {
        internal const string RyougiFbxPath = "Assets/Art/Heroes/shiki_ryougi/shiki_ryougi.fbx";
        const string TohnoFbxPath = "Assets/Art/Heroes/tohno_shiki/toono_shiki2.fbx";
        internal const string VictimFbxPath = "Assets/Art/Heroes/bruno/bruno.fbx";

        internal const float CellZStrideMeters = 80f;
        internal const float SimDt = 1f / 60f;
        const int MaxSimTicks = 260;

        static readonly FieldInfo TimedEffectsField =
            typeof(UnitViews).GetField("timedEffects", BindingFlags.Instance | BindingFlags.NonPublic);
        static readonly FieldInfo FollowsField =
            typeof(UnitViews).GetField("follows", BindingFlags.Instance | BindingFlags.NonPublic);
        static readonly MethodInfo StepAfterimagesMethod =
            typeof(UnitViews).GetMethod("StepIkkiAfterimages", BindingFlags.Instance | BindingFlags.NonPublic);
        internal static readonly MethodInfo SpawnKnifeMethod =
            typeof(RyougiShikiD).GetMethod("SpawnKnife", BindingFlags.Instance | BindingFlags.NonPublic);
        static readonly MethodInfo ClearChromaticSeverMethod =
            typeof(UnitViews).Assembly.GetType("Fbt.View.HoverOutlineRenderFeature")
                ?.GetMethod("ClearChromaticSever", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);

        internal static void ClearChromaticSever() => ClearChromaticSeverMethod?.Invoke(null, null);

        enum RBeatKind
        {
            Thrust1,
            Thrust2,
            Thrust3,
            Launch,
            Vault,
            KnifeThrow,
            KnifeHitPeak,
            FollowThrough025,
            Tail050,
        }

        readonly struct BeatSpec
        {
            public readonly RBeatKind Kind;
            public readonly float DelayAfterCue;
            public readonly string Label;

            public BeatSpec(RBeatKind kind, float delayAfterCue, string label)
            {
                Kind = kind;
                DelayAfterCue = delayAfterCue;
                Label = label;
            }
        }

        enum QBeatKind
        {
            DirectThrowAndHit,
            KnifeRicochet,
            RicochetedHit,
            Tail045,
        }

        /// <summary>
        /// Renders the 3-PNG audit package for Ryougi Shiki <c>Q</c> (direct steel throw/hit, knife-off-knife Mystic Eyes ricochet,
        /// empowered crimson ricochet hit, and +0.45s fade/knife-plant tail) into <paramref name="outDir"/>:
        /// <c>strip_q_day.png</c> (2x2 closeup), <c>strip_q_night.png</c> (2x2 closeup night), and <c>hd_q_peak.png</c> (960x540 real gameplay zoom 0.85f).
        /// </summary>
        public static string RenderQ(string outDir)
        {
            Directory.CreateDirectory(outDir);
            VisualAuditArena.EnsureHeroDataLoaded();

            var ryougiPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(RyougiFbxPath);
            if (ryougiPrefab == null) return $"ERR: Prefab not found at {RyougiFbxPath}";
            var victimPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(VictimFbxPath) ?? ryougiPrefab;

            var sb = new StringBuilder();
            int zSlot = 0;
            var beats = new[] { QBeatKind.DirectThrowAndHit, QBeatKind.KnifeRicochet, QBeatKind.RicochetedHit, QBeatKind.Tail045 };

            try
            {
                using (var dayArena = VisualAuditArena.Create(VisualArenaSurface.SplitAsphaltAndTile, nightShare: 0f))
                {
                    CaptureQStrip(dayArena, ryougiPrefab, victimPrefab, beats,
                        Path.Combine(outDir, "strip_q_day.png"), cellW: 640, cellH: 420, columns: 2, zoom: 0.56f, ref zSlot, sb, "Day");

                    CaptureQBeatIntoTarget(dayArena, ryougiPrefab, victimPrefab, QBeatKind.RicochetedHit, zoom: 0.85f, ref zSlot,
                        onRender: cam => RenderCameraToPng(cam, Path.Combine(outDir, "hd_q_peak.png"),
                            VisualAuditArena.DefaultRealHdWidth, VisualAuditArena.DefaultRealHdHeight), sb, "HdPeak");
                }

                using (var nightArena = VisualAuditArena.Create(VisualArenaSurface.DarkAsphalt, nightShare: 1f))
                {
                    CaptureQStrip(nightArena, ryougiPrefab, victimPrefab, beats,
                        Path.Combine(outDir, "strip_q_night.png"), cellW: 640, cellH: 420, columns: 2, zoom: 0.56f, ref zSlot, sb, "Night");
                }
            }
            finally
            {
                ClearChromaticSever();
            }

            sb.AppendLine($"Saved 3 Q PNGs to: {outDir}");
            return sb.ToString();
        }

        static void CaptureQStrip(
            VisualAuditArena arena,
            GameObject ryougiPrefab,
            GameObject victimPrefab,
            QBeatKind[] beats,
            string outPath,
            int cellW,
            int cellH,
            int columns,
            float zoom,
            ref int zSlot,
            StringBuilder sb,
            string prefix)
        {
            int count = beats.Length;
            int rows = (count + columns - 1) / columns;
            const int gap = 2;
            var sheet = CreateDarkSheet(columns * cellW + (columns - 1) * gap, rows * cellH + (rows - 1) * gap);
            try
            {
                for (int i = 0; i < count; i++)
                {
                    CaptureQBeatIntoTarget(arena, ryougiPrefab, victimPrefab, beats[i], zoom, ref zSlot,
                        onRender: cam => RenderCameraIntoSheet(cam, sheet, i, cellW, cellH, columns, rows, gap), sb, prefix);
                }
                sheet.Apply(false);
                File.WriteAllBytes(outPath, sheet.EncodeToPNG());
            }
            finally
            {
                Object.DestroyImmediate(sheet);
            }
        }

        static void CaptureQBeatIntoTarget(
            VisualAuditArena arena,
            GameObject ryougiPrefab,
            GameObject victimPrefab,
            QBeatKind beat,
            float zoom,
            ref int zSlot,
            Action<Camera> onRender,
            StringBuilder sb,
            string prefix)
        {
            float zShift = zSlot++ * CellZStrideMeters;
            var arenaRoot = arena.Camera.transform.parent;
            Vector3 baseWorld = PositionArenaSlot(arena, arenaRoot, zShift);
            Vec2 simBase = new Vec2(arena.SimOrigin.X, arena.SimOrigin.Y + zShift / WorldScale.MetersPerUnit);

            var uvGo = new GameObject("_RyougiQAuditUv") { hideFlags = HideFlags.HideAndDontSave };
            var vfxGo = new GameObject("_RyougiQAuditVfx") { hideFlags = HideFlags.HideAndDontSave };
            var heroGo = InstantiateHero(ryougiPrefab, RyougiFbxPath, baseWorld, Quaternion.LookRotation(Vector3.right, Vector3.up));
            var victimGo = InstantiateHero(victimPrefab, VictimFbxPath, baseWorld, Quaternion.LookRotation(Vector3.left, Vector3.up));

            var uv = uvGo.AddComponent<UnitViews>();
            var player = vfxGo.AddComponent<VfxPlayer>();
            var loadoutView = new RyougiShikiLoadoutView();

            var stepCamGo = CreateCellCamera(arena, baseWorld, zoom, focusHeight: 0.90f, out var stepCam);
            var prevPlayer = VfxPlayer.EditorBeginSession(player, stepCam);
            var prevClock = VfxPlayer.UnitClockResolver;

            try
            {
                var sim = new Simulation();
                bool useKnifeBounce = beat != QBeatKind.DirectThrowAndHit;
                Vec2 cStart = useKnifeBounce ? simBase + new Vec2(-80f, -65f) : simBase + new Vec2(-90f, 0f);
                Vec2 tStart = useKnifeBounce ? simBase + new Vec2(+280f, -45f) : simBase + new Vec2(+240f, 0f);
                Vec2 knifeSpot = simBase + new Vec2(+110f, +95f);

                var caster = sim.Spawn(0, cStart, 2000f, 360f, Loadouts.RyougiShiki);
                var target = sim.Spawn(1, tStart, 50000f, 340f, Loadouts.Bruno);
                VfxPlayer.UnitClockResolver = id => sim.GetUnit(id)?.TimeScale ?? 1f;

                var casterEntry = BuildEntry(heroGo, ryougiPrefab, caster, loadoutView);
                var victimEntry = BuildEntry(victimGo, victimPrefab, target, null);
                uv.entries.Add(casterEntry);
                uv.entries.Add(victimEntry);

                SyncActorTransform(heroGo.transform, sim, caster, baseWorld.y);
                SyncActorTransform(victimGo.transform, sim, target, baseWorld.y);
                loadoutView.MarkSeen(sim, caster, casterEntry, resetActive: true);

                if (useKnifeBounce)
                {
                    var dAb = RyougiShikiD.Of(caster);
                    if (dAb != null && SpawnKnifeMethod != null)
                        SpawnKnifeMethod.Invoke(dAb, new object[] { sim, caster, knifeSpot, 0f, 0f });
                }

                int qIdx = FindAbilityIndex<RyougiShikiQ>(caster);
                sim.Apply(caster, Order.Cast(qIdx, useKnifeBounce ? knifeSpot : tStart));
                DispatchTickEvents(sim, sim.Tick, uv, casterEntry, caster, loadoutView, onCue: null);

                float triggerAt = -1f;
                float delayTarget = beat switch
                {
                    QBeatKind.DirectThrowAndHit => 0.035f,
                    QBeatKind.KnifeRicochet => 0.045f,
                    QBeatKind.RicochetedHit => 0.045f,
                    QBeatKind.Tail045 => 0.45f,
                    _ => 0.04f,
                };
                float elapsed = 0f;

                for (int tick = 0; tick < 180; tick++)
                {
                    Vec2 prevCasterPos = caster.Position;
                    sim.Step();
                    elapsed += SimDt;
                    long tk = sim.Tick;

                    SyncActorTransform(heroGo.transform, sim, caster, baseWorld.y);
                    SyncActorTransform(victimGo.transform, sim, target, baseWorld.y);

                    var events = sim.Events;
                    for (int ei = 0; ei < events.Count; ei++)
                    {
                        var ev = events[ei];
                        if (ev.Tick != tk || ev.UnitId != caster.Id || ev.Kind != SimEventKind.AbilityCue) continue;
                        if (beat == QBeatKind.DirectThrowAndHit && ev.SecondaryId == RyougiShikiCues.QHit && triggerAt < 0f)
                            triggerAt = elapsed;
                        else if (beat == QBeatKind.KnifeRicochet && ev.SecondaryId == RyougiShikiCues.QRicochetKnife && triggerAt < 0f)
                            triggerAt = elapsed;
                        else if ((beat == QBeatKind.RicochetedHit || beat == QBeatKind.Tail045) && ev.SecondaryId == RyougiShikiCues.QHit && triggerAt < 0f)
                            triggerAt = elapsed;
                    }

                    DispatchTickEvents(sim, tk, uv, casterEntry, caster, loadoutView, onCue: null);

                    float speed = Vec2.Distance(caster.Position, prevCasterPos) / SimDt;
                    float unitDt = SimDt * Mathf.Max(0f, caster.TimeScale);
                    casterEntry.CurrentUnit = caster;
                    casterEntry.CurrentTimeScale = caster.TimeScale;
                    victimEntry.CurrentUnit = target;
                    victimEntry.CurrentTimeScale = target.TimeScale;

                    loadoutView.StepHeroView(uv, casterEntry, 0, sim, caster,
                        hidden: false, ownHeroUnit: true, ownUnit: caster, unitSpeed: speed);
                    StepEntryAnimation(casterEntry, unitDt);
                    StepIdleOrStunAnimation(victimEntry, target, SimDt);
                    StepUnitViewsTimedEffects(uv, sim, unitDt);
                    player.EditorStep(unitDt);

                    bool ready = triggerAt >= 0f && (elapsed - triggerAt) + SimDt * 0.5f >= delayTarget;
                    if (!ready)
                    {
                        Vector3 mid = (heroGo.transform.position + victimGo.transform.position) * 0.5f;
                        mid.y = baseWorld.y;
                        FrameCameraDirectly(arena, stepCam, mid, zoom, focusHeight: 0.90f);
                        loadoutView.OnLateUpdate(uv, casterEntry, 0);
                        continue;
                    }

                    Vector3 focusWorld = beat switch
                    {
                        QBeatKind.KnifeRicochet => new Vector3(knifeSpot.X * WorldScale.MetersPerUnit, baseWorld.y, knifeSpot.Y * WorldScale.MetersPerUnit),
                        QBeatKind.RicochetedHit => Vector3.Lerp(new Vector3(knifeSpot.X * WorldScale.MetersPerUnit, baseWorld.y, knifeSpot.Y * WorldScale.MetersPerUnit), victimGo.transform.position, 0.72f),
                        _ => Vector3.Lerp(heroGo.transform.position, victimGo.transform.position, 0.62f),
                    };
                    focusWorld.y = baseWorld.y;

                    RestoreArenaCameraTag(arena, stepCamGo);
                    stepCamGo = null;
                    var cellCamGo = CreateCellCamera(arena, focusWorld, zoom, focusHeight: 0.90f, out var cellCam);
                    player.EditorOverrideCamera = cellCam;
                    try
                    {
                        loadoutView.OnLateUpdate(uv, casterEntry, 0);
                        DrawActiveProjectiles(sim, caster, baseWorld.y, cellCam);
                        onRender(cellCam);
                        sb.AppendLine($"[{prefix}_{beat}] tick={tk} t={elapsed:0.00}s vfx={VfxPlayer.HasActiveEffects} knives={RyougiShikiD.Of(caster)?.Knives.Count ?? 0}");
                    }
                    finally
                    {
                        RestoreArenaCameraTag(arena, cellCamGo);
                    }
                    break;
                }
            }
            finally
            {
                loadoutView.Cleanup(uv, uv.entries.Count > 0 ? uv.entries[0] : null, 0, dropTimed: true);
                player.EditorClearEffects();
                ClearChromaticSever();
                VfxPlayer.UnitClockResolver = prevClock;
                VfxPlayer.EditorEndSession(prevPlayer);
                if (stepCamGo != null) RestoreArenaCameraTag(arena, stepCamGo);
                Object.DestroyImmediate(vfxGo);
                Object.DestroyImmediate(heroGo);
                Object.DestroyImmediate(victimGo);
                Object.DestroyImmediate(uvGo);
            }
        }

        enum WBeatKind
        {
            MidDash,
            DashHit,
            KnifePickupAndRefresh,
            Tail045,
        }

        /// <summary>
        /// Renders the 3-PNG audit package for Ryougi Shiki <c>W</c> (+ <c>KnifePickup</c> &amp; <c>WRefresh</c>) into <paramref name="outDir"/>:
        /// <c>strip_w_day.png</c> (2x2 closeup), <c>strip_w_night.png</c> (2x2 closeup night), and <c>hd_w_peak.png</c> (960x540 real gameplay zoom 0.85f).
        /// </summary>
        public static string RenderW(string outDir)
        {
            Directory.CreateDirectory(outDir);
            VisualAuditArena.EnsureHeroDataLoaded();

            var ryougiPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(RyougiFbxPath);
            if (ryougiPrefab == null) return $"ERR: Prefab not found at {RyougiFbxPath}";
            var victimPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(VictimFbxPath) ?? ryougiPrefab;

            var sb = new StringBuilder();
            int zSlot = 0;
            var beats = new[] { WBeatKind.MidDash, WBeatKind.DashHit, WBeatKind.KnifePickupAndRefresh, WBeatKind.Tail045 };

            try
            {
                using (var dayArena = VisualAuditArena.Create(VisualArenaSurface.SplitAsphaltAndTile, nightShare: 0f))
                {
                    CaptureWStrip(dayArena, ryougiPrefab, victimPrefab, beats,
                        Path.Combine(outDir, "strip_w_day.png"), cellW: 640, cellH: 420, columns: 2, zoom: 0.50f, ref zSlot, sb, "Day");

                    CaptureWBeatIntoTarget(dayArena, ryougiPrefab, victimPrefab, WBeatKind.DashHit, zoom: 0.85f, ref zSlot,
                        onRender: cam => RenderCameraToPng(cam, Path.Combine(outDir, "hd_w_peak.png"),
                            VisualAuditArena.DefaultRealHdWidth, VisualAuditArena.DefaultRealHdHeight), sb, "HdPeak");
                }

                using (var nightArena = VisualAuditArena.Create(VisualArenaSurface.DarkAsphalt, nightShare: 1f))
                {
                    CaptureWStrip(nightArena, ryougiPrefab, victimPrefab, beats,
                        Path.Combine(outDir, "strip_w_night.png"), cellW: 640, cellH: 420, columns: 2, zoom: 0.50f, ref zSlot, sb, "Night");
                }
            }
            finally
            {
                ClearChromaticSever();
            }

            sb.AppendLine($"Saved 3 W PNGs to: {outDir}");
            return sb.ToString();
        }

        static void CaptureWStrip(
            VisualAuditArena arena,
            GameObject ryougiPrefab,
            GameObject victimPrefab,
            WBeatKind[] beats,
            string outPath,
            int cellW,
            int cellH,
            int columns,
            float zoom,
            ref int zSlot,
            StringBuilder sb,
            string prefix)
        {
            int count = beats.Length;
            int rows = (count + columns - 1) / columns;
            const int gap = 2;
            var sheet = CreateDarkSheet(columns * cellW + (columns - 1) * gap, rows * cellH + (rows - 1) * gap);
            try
            {
                for (int i = 0; i < count; i++)
                {
                    CaptureWBeatIntoTarget(arena, ryougiPrefab, victimPrefab, beats[i], zoom, ref zSlot,
                        onRender: cam => RenderCameraIntoSheet(cam, sheet, i, cellW, cellH, columns, rows, gap), sb, prefix);
                }
                sheet.Apply(false);
                File.WriteAllBytes(outPath, sheet.EncodeToPNG());
            }
            finally
            {
                Object.DestroyImmediate(sheet);
            }
        }

        static void CaptureWBeatIntoTarget(
            VisualAuditArena arena,
            GameObject ryougiPrefab,
            GameObject victimPrefab,
            WBeatKind beat,
            float zoom,
            ref int zSlot,
            Action<Camera> onRender,
            StringBuilder sb,
            string prefix)
        {
            float zShift = zSlot++ * CellZStrideMeters;
            var arenaRoot = arena.Camera.transform.parent;
            Vector3 baseWorld = PositionArenaSlot(arena, arenaRoot, zShift);
            Vec2 simBase = new Vec2(arena.SimOrigin.X, arena.SimOrigin.Y + zShift / WorldScale.MetersPerUnit);

            var uvGo = new GameObject("_RyougiWAuditUv") { hideFlags = HideFlags.HideAndDontSave };
            var vfxGo = new GameObject("_RyougiWAuditVfx") { hideFlags = HideFlags.HideAndDontSave };
            var heroGo = InstantiateHero(ryougiPrefab, RyougiFbxPath, baseWorld, Quaternion.LookRotation(Vector3.right, Vector3.up));
            var victimGo = InstantiateHero(victimPrefab, VictimFbxPath, baseWorld, Quaternion.LookRotation(Vector3.left, Vector3.up));

            var uv = uvGo.AddComponent<UnitViews>();
            var player = vfxGo.AddComponent<VfxPlayer>();
            var loadoutView = new RyougiShikiLoadoutView();

            var stepCamGo = CreateCellCamera(arena, baseWorld, zoom, focusHeight: 0.90f, out var stepCam);
            var prevPlayer = VfxPlayer.EditorBeginSession(player, stepCam);
            var prevClock = VfxPlayer.UnitClockResolver;

            try
            {
                var sim = new Simulation();
                Vec2 cStart = simBase + new Vec2(+40f, 0f);
                Vec2 tStart = simBase + new Vec2(+410f, 0f);
                var caster = sim.Spawn(0, cStart, 2000f, 360f, Loadouts.RyougiShiki);
                var target = sim.Spawn(1, tStart, 50000f, 340f, Loadouts.Bruno);
                VfxPlayer.UnitClockResolver = id => sim.GetUnit(id)?.TimeScale ?? 1f;

                var casterEntry = BuildEntry(heroGo, ryougiPrefab, caster, loadoutView);
                var victimEntry = BuildEntry(victimGo, victimPrefab, target, null);
                uv.entries.Add(casterEntry);
                uv.entries.Add(victimEntry);

                SyncActorTransform(heroGo.transform, sim, caster, baseWorld.y);
                SyncActorTransform(victimGo.transform, sim, target, baseWorld.y);
                loadoutView.MarkSeen(sim, caster, casterEntry, resetActive: true);

                // For KnifePickupAndRefresh, plant a ground knife right next to the enemy so W dashes through enemy -> picks up knife -> resets W!
                if (beat == WBeatKind.KnifePickupAndRefresh || beat == WBeatKind.Tail045)
                {
                    var dAb = RyougiShikiD.Of(caster);
                    if (dAb != null && SpawnKnifeMethod != null)
                        SpawnKnifeMethod.Invoke(dAb, new object[] { sim, caster, tStart + new Vec2(-30f, 0f), 0f, 0f });
                }

                int wIdx = FindAbilityIndex<RyougiShikiW>(caster);
                sim.Apply(caster, Order.CastOn(wIdx, target.Id, target.Position));
                DispatchTickEvents(sim, sim.Tick, uv, casterEntry, caster, loadoutView, onCue: null);

                float triggerAt = -1f;
                float delayTarget = beat switch
                {
                    WBeatKind.MidDash => 0.115f,
                    WBeatKind.DashHit => 0.045f,
                    WBeatKind.KnifePickupAndRefresh => 0.055f,
                    WBeatKind.Tail045 => 0.45f,
                    _ => 0.05f,
                };
                float elapsed = 0f;

                for (int tick = 0; tick < 160; tick++)
                {
                    Vec2 prevCasterPos = caster.Position;
                    sim.Step();
                    elapsed += SimDt;
                    long tk = sim.Tick;

                    SyncActorTransform(heroGo.transform, sim, caster, baseWorld.y);
                    SyncActorTransform(victimGo.transform, sim, target, baseWorld.y);

                    var events = sim.Events;
                    for (int ei = 0; ei < events.Count; ei++)
                    {
                        var ev = events[ei];
                        if (ev.Tick != tk || ev.UnitId != caster.Id) continue;
                        if (beat == WBeatKind.MidDash && ev.Kind == SimEventKind.AbilityCue && ev.SecondaryId == RyougiShikiCues.WDash && triggerAt < 0f)
                            triggerAt = elapsed;
                        else if (beat == WBeatKind.DashHit && ev.Kind == SimEventKind.DashHit && triggerAt < 0f)
                            triggerAt = elapsed;
                        else if ((beat == WBeatKind.KnifePickupAndRefresh || beat == WBeatKind.Tail045)
                            && ev.Kind == SimEventKind.AbilityCue && ev.SecondaryId == RyougiShikiCues.KnifePickup && triggerAt < 0f)
                            triggerAt = elapsed;
                    }

                    DispatchTickEvents(sim, tk, uv, casterEntry, caster, loadoutView, onCue: null);

                    float speed = Vec2.Distance(caster.Position, prevCasterPos) / SimDt;
                    float unitDt = SimDt * Mathf.Max(0f, caster.TimeScale);
                    casterEntry.CurrentUnit = caster;
                    casterEntry.CurrentTimeScale = caster.TimeScale;
                    victimEntry.CurrentUnit = target;
                    victimEntry.CurrentTimeScale = target.TimeScale;

                    loadoutView.StepHeroView(uv, casterEntry, 0, sim, caster,
                        hidden: false, ownHeroUnit: true, ownUnit: caster, unitSpeed: speed);
                    StepEntryAnimation(casterEntry, unitDt);
                    StepIdleOrStunAnimation(victimEntry, target, SimDt);
                    StepUnitViewsTimedEffects(uv, sim, unitDt);
                    player.EditorStep(unitDt);

                    bool ready = triggerAt >= 0f && (elapsed - triggerAt) + SimDt * 0.5f >= delayTarget;
                    if (!ready)
                    {
                        Vector3 mid = (heroGo.transform.position + victimGo.transform.position) * 0.5f;
                        mid.y = baseWorld.y;
                        FrameCameraDirectly(arena, stepCam, mid, zoom, focusHeight: 0.90f);
                        loadoutView.OnLateUpdate(uv, casterEntry, 0);
                        continue;
                    }

                    Vector3 focusWorld = beat == WBeatKind.KnifePickupAndRefresh
                        ? heroGo.transform.position
                        : Vector3.Lerp(heroGo.transform.position, victimGo.transform.position, beat == WBeatKind.MidDash ? 0.35f : 0.65f);
                    focusWorld.y = baseWorld.y;

                    RestoreArenaCameraTag(arena, stepCamGo);
                    stepCamGo = null;
                    var cellCamGo = CreateCellCamera(arena, focusWorld, zoom, focusHeight: 0.90f, out var cellCam);
                    player.EditorOverrideCamera = cellCam;
                    try
                    {
                        loadoutView.OnLateUpdate(uv, casterEntry, 0);
                        onRender(cellCam);
                        sb.AppendLine($"[{prefix}_{beat}] tick={tk} t={elapsed:0.00}s vfx={VfxPlayer.HasActiveEffects} wCd={RyougiShikiW.Of(caster)?.CooldownRemaining:0.0}s");
                    }
                    finally
                    {
                        RestoreArenaCameraTag(arena, cellCamGo);
                    }
                    break;
                }
            }
            finally
            {
                loadoutView.Cleanup(uv, uv.entries.Count > 0 ? uv.entries[0] : null, 0, dropTimed: true);
                player.EditorClearEffects();
                ClearChromaticSever();
                VfxPlayer.UnitClockResolver = prevClock;
                VfxPlayer.EditorEndSession(prevPlayer);
                if (stepCamGo != null) RestoreArenaCameraTag(arena, stepCamGo);
                Object.DestroyImmediate(vfxGo);
                Object.DestroyImmediate(heroGo);
                Object.DestroyImmediate(victimGo);
                Object.DestroyImmediate(uvGo);
            }
        }

        /// <summary>Primary entrypoint for the Ryougi Shiki R vertical slice — saves all 5 required PNGs into <paramref name="outDir"/>.</summary>
        public static string RenderSkill(string outDir) => RenderR(outDir);

        /// <summary>
        /// Renders synchronized motion strips (with live Simulation + RyougiShikiLoadoutView + active 3D tanto projectiles)
        /// for EVERY Ryougi Shiki skill (AA, Q, W, E, D, F, T/Pickup, R Thrusts+Launch, R AirVault+KnifeThrow)
        /// in horizontal side view (plus 56-deg gameplay view for E and R air-throw) and logs exact per-frame clip/time/height telemetry.
        /// </summary>
        public static string RenderAnimAudit(string outDir)
        {
            Directory.CreateDirectory(outDir);
            VisualAuditArena.EnsureHeroDataLoaded();

            var ryougiPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(RyougiFbxPath);
            if (ryougiPrefab == null) return $"ERR: Prefab not found at {RyougiFbxPath}";
            var victimPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(VictimFbxPath) ?? ryougiPrefab;

            var sb = new StringBuilder();
            int zSlot = 0;

            try
            {
                using (var arena = VisualAuditArena.Create(VisualArenaSurface.SplitAsphaltAndTile, nightShare: 0f))
                {
                    CaptureAnimTimeline(arena, ryougiPrefab, victimPrefab, outDir, "anim_E_side", sideView: true, camDist: 5.4f,
                        casterOff: new Vec2(-80f, 0f), targetOff: new Vec2(+160f, 0f),
                        startOrder: (s, c, t) => s.Apply(c, Order.Cast(FindAbilityIndex<RyougiShikiE>(c), t.Position)),
                        sampleTimes: new[] { 0.03f, 0.08f, 0.11f, 0.16f, 0.23f, 0.30f, 0.37f, 0.48f },
                        ref zSlot, sb);

                    CaptureAnimTimeline(arena, ryougiPrefab, victimPrefab, outDir, "anim_E_game", sideView: false, camDist: 5.8f,
                        casterOff: new Vec2(-80f, 0f), targetOff: new Vec2(+160f, 0f),
                        startOrder: (s, c, t) => s.Apply(c, Order.Cast(FindAbilityIndex<RyougiShikiE>(c), t.Position)),
                        sampleTimes: new[] { 0.03f, 0.08f, 0.11f, 0.16f, 0.23f, 0.30f, 0.37f, 0.48f },
                        ref zSlot, sb);

                    CaptureAnimTimeline(arena, ryougiPrefab, victimPrefab, outDir, "anim_R_vault_side", sideView: true, camDist: 6.8f,
                        casterOff: new Vec2(0f, 0f), targetOff: new Vec2(+120f, 0f),
                        startOrder: (s, c, t) => s.Apply(c, Order.CastOn(FindAbilityIndex<RyougiShikiR>(c), t.Id, t.Position)),
                        sampleTimes: new[] { 1.28f, 1.40f, 1.52f, 1.60f, 1.68f, 1.78f, 1.88f, 2.04f },
                        ref zSlot, sb);

                    CaptureAnimTimeline(arena, ryougiPrefab, victimPrefab, outDir, "anim_R_vault_game", sideView: false, camDist: 7.4f,
                        casterOff: new Vec2(0f, 0f), targetOff: new Vec2(+120f, 0f),
                        startOrder: (s, c, t) => s.Apply(c, Order.CastOn(FindAbilityIndex<RyougiShikiR>(c), t.Id, t.Position)),
                        sampleTimes: new[] { 1.28f, 1.40f, 1.52f, 1.60f, 1.68f, 1.78f, 1.88f, 2.04f },
                        ref zSlot, sb);

                    CaptureAnimTimeline(arena, ryougiPrefab, victimPrefab, outDir, "anim_R_thrusts_side", sideView: true, camDist: 5.0f,
                        casterOff: new Vec2(0f, 0f), targetOff: new Vec2(+120f, 0f),
                        startOrder: (s, c, t) => s.Apply(c, Order.CastOn(FindAbilityIndex<RyougiShikiR>(c), t.Id, t.Position)),
                        sampleTimes: new[] { 0.08f, 0.18f, 0.32f, 0.48f, 0.76f, 1.06f, 1.14f, 1.23f },
                        ref zSlot, sb);

                    CaptureAnimTimeline(arena, ryougiPrefab, victimPrefab, outDir, "anim_Q_side", sideView: true, camDist: 4.5f,
                        casterOff: new Vec2(-80f, 0f), targetOff: new Vec2(+240f, 0f),
                        startOrder: (s, c, t) => s.Apply(c, Order.Cast(FindAbilityIndex<RyougiShikiQ>(c), t.Position)),
                        sampleTimes: new[] { 0.06f, 0.14f, 0.20f, 0.24f, 0.30f, 0.38f, 0.48f, 0.58f },
                        ref zSlot, sb);

                    CaptureAnimTimeline(arena, ryougiPrefab, victimPrefab, outDir, "anim_Q_game", sideView: false, camDist: 5.4f,
                        casterOff: new Vec2(-80f, 0f), targetOff: new Vec2(+240f, 0f),
                        startOrder: (s, c, t) => s.Apply(c, Order.Cast(FindAbilityIndex<RyougiShikiQ>(c), t.Position)),
                        sampleTimes: new[] { 0.06f, 0.14f, 0.20f, 0.24f, 0.30f, 0.38f, 0.48f, 0.58f },
                        ref zSlot, sb);

                    CaptureAnimTimeline(arena, ryougiPrefab, victimPrefab, outDir, "anim_F_side", sideView: true, camDist: 4.5f,
                        casterOff: new Vec2(-80f, 0f), targetOff: new Vec2(+450f, 0f),
                        startOrder: (s, c, t) => s.Apply(c, Order.Cast(FindAbilityIndex<RyougiShikiF>(c), t.Position)),
                        sampleTimes: new[] { 0.04f, 0.10f, 0.15f, 0.18f, 0.23f, 0.29f, 0.36f, 0.46f },
                        ref zSlot, sb);

                    CaptureAnimTimeline(arena, ryougiPrefab, victimPrefab, outDir, "anim_F_game", sideView: false, camDist: 5.6f,
                        casterOff: new Vec2(-80f, 0f), targetOff: new Vec2(+450f, 0f),
                        startOrder: (s, c, t) => s.Apply(c, Order.Cast(FindAbilityIndex<RyougiShikiF>(c), t.Position)),
                        sampleTimes: new[] { 0.04f, 0.10f, 0.15f, 0.18f, 0.23f, 0.29f, 0.36f, 0.46f },
                        ref zSlot, sb);

                    CaptureAnimTimeline(arena, ryougiPrefab, victimPrefab, outDir, "anim_D_side", sideView: true, camDist: 6.4f,
                        casterOff: new Vec2(-120f, 0f), targetOff: new Vec2(+120f, 0f),
                        startOrder: (s, c, t) => s.Apply(c, Order.CastOn(FindAbilityIndex<RyougiShikiD>(c), t.Id, t.Position)),
                        sampleTimes: new[] { 0.04f, 0.10f, 0.18f, 0.26f, 0.34f, 0.42f, 0.50f, 0.62f },
                        ref zSlot, sb);

                    CaptureAnimTimeline(arena, ryougiPrefab, victimPrefab, outDir, "anim_W_side", sideView: true, camDist: 5.4f,
                        casterOff: new Vec2(-200f, 0f), targetOff: new Vec2(+200f, 0f),
                        startOrder: (s, c, t) => s.Apply(c, Order.CastOn(FindAbilityIndex<RyougiShikiW>(c), t.Id, t.Position)),
                        sampleTimes: new[] { 0.04f, 0.10f, 0.18f, 0.25f, 0.32f, 0.40f, 0.52f, 0.66f },
                        ref zSlot, sb);

                    CaptureAnimTimeline(arena, ryougiPrefab, victimPrefab, outDir, "anim_AA_side", sideView: true, camDist: 4.4f,
                        casterOff: new Vec2(0f, 0f), targetOff: new Vec2(+110f, 0f),
                        startOrder: (s, c, t) => s.Apply(c, Order.AttackUnit(t.Id, t.Position)),
                        sampleTimes: new[] { 0.12f, 0.24f, 0.35f, 0.44f, 1.38f, 1.52f, 1.65f, 1.75f },
                        ref zSlot, sb);

                    CaptureAnimTimeline(arena, ryougiPrefab, victimPrefab, outDir, "anim_T_pickup_side", sideView: true, camDist: 4.8f,
                        casterOff: new Vec2(0f, 0f), targetOff: new Vec2(+140f, 0f),
                        startOrder: (s, c, t) => s.Apply(c, Order.Cast(FindAbilityIndex<RyougiShikiT>(c), c.Position)),
                        sampleTimes: new[] { 0.04f, 0.12f, 0.22f, 0.34f, 1.12f, 1.20f, 1.32f, 1.48f },
                        ref zSlot, sb);
                }
            }
            finally
            {
                ClearChromaticSever();
            }

            sb.AppendLine($"Saved anim audit strips to: {outDir}");
            return sb.ToString();
        }

        static void CaptureAnimTimeline(
            VisualAuditArena arena,
            GameObject ryougiPrefab,
            GameObject victimPrefab,
            string outDir,
            string tag,
            bool sideView,
            float camDist,
            Vec2 casterOff,
            Vec2 targetOff,
            Action<Simulation, Unit, Unit> startOrder,
            float[] sampleTimes,
            ref int zSlot,
            StringBuilder sb)
        {
            float zShift = zSlot++ * CellZStrideMeters;
            var arenaRoot = arena.Camera.transform.parent;
            Vector3 baseWorld = PositionArenaSlot(arena, arenaRoot, zShift);
            Vec2 simBase = new Vec2(arena.SimOrigin.X, arena.SimOrigin.Y + zShift / WorldScale.MetersPerUnit);

            var uvGo = new GameObject("_RyougiAnimAuditUv") { hideFlags = HideFlags.HideAndDontSave };
            var heroGo = InstantiateHero(ryougiPrefab, RyougiFbxPath, baseWorld, Quaternion.LookRotation(Vector3.right, Vector3.up));
            var victimGo = InstantiateHero(victimPrefab, VictimFbxPath, baseWorld, Quaternion.LookRotation(Vector3.left, Vector3.up));
            var uv = uvGo.AddComponent<UnitViews>();
            var loadoutView = new RyougiShikiLoadoutView();

            const int cellW = 340, cellH = 250, cols = 4, gap = 2;
            int count = sampleTimes.Length;
            int rows = (count + cols - 1) / cols;
            var sheet = CreateDarkSheet(cols * cellW + (cols - 1) * gap, rows * cellH + (rows - 1) * gap);

            try
            {
                var sim = new Simulation();
                var caster = sim.Spawn(0, simBase + casterOff, 2000f, 360f, Loadouts.RyougiShiki);
                var target = sim.Spawn(1, simBase + targetOff, 50000f, 340f, Loadouts.Bruno);

                var casterEntry = BuildEntry(heroGo, ryougiPrefab, caster, loadoutView);
                var victimEntry = BuildEntry(victimGo, victimPrefab, target, null);
                uv.entries.Add(casterEntry);
                uv.entries.Add(victimEntry);

                SyncActorTransform(heroGo.transform, sim, caster, baseWorld.y);
                SyncActorTransform(victimGo.transform, sim, target, baseWorld.y);
                loadoutView.MarkSeen(sim, caster, casterEntry, resetActive: true);

                long seenAttackTick = -1;
                startOrder(sim, caster, target);
                DispatchTickEvents(sim, sim.Tick, uv, casterEntry, caster, loadoutView, onCue: null);
                float elapsed = 0f;
                sb.AppendLine($"=== {tag} ===");

                for (int cellIdx = 0; cellIdx < count; cellIdx++)
                {
                    float targetT = sampleTimes[cellIdx];
                    while (elapsed + SimDt * 0.5f < targetT)
                    {
                        Vec2 prevPos = caster.Position;
                        sim.Step();
                        elapsed += SimDt;

                        SyncActorTransform(heroGo.transform, sim, caster, baseWorld.y);
                        SyncActorTransform(victimGo.transform, sim, target, baseWorld.y);
                        DispatchTickEvents(sim, sim.Tick, uv, casterEntry, caster, loadoutView, onCue: null);

                        if (caster.LastAttackTick > seenAttackTick)
                        {
                            seenAttackTick = caster.LastAttackTick;
                            casterEntry.AttackAnimToggle = !casterEntry.AttackAnimToggle;
                            if (loadoutView.TryResolveBasicAttackAnim(caster, casterEntry.Animation, casterEntry.AttackAnimToggle, out var ac, out var ar, out var ad))
                            {
                                float pace = Mathf.Max(0.1f, Simulation.BasicAttackRate(caster));
                                casterEntry.ActionBaseRate = ar * pace;
                                casterEntry.ActionRemaining = ad / pace;
                                casterEntry.PlayOutRate = -1f;
                                casterEntry.Clip = ac;
                                var ast = casterEntry.Animation[ac];
                                ast.time = 0f;
                                ast.speed = casterEntry.ActionBaseRate;
                                casterEntry.Animation.Play(ac, PlayMode.StopAll);
                                loadoutView.OnAttackStart(uv, caster, casterEntry.AttackAnimToggle ? 0 : 1, pace);
                            }
                        }

                        float unitDt = SimDt * Mathf.Max(0f, caster.TimeScale);
                        if (casterEntry.ActionRemaining > 0f && !float.IsPositiveInfinity(casterEntry.ActionRemaining))
                            casterEntry.ActionRemaining = Mathf.Max(0f, casterEntry.ActionRemaining - unitDt);

                        float spd = Vec2.Distance(caster.Position, prevPos) / SimDt;
                        casterEntry.CurrentUnit = caster;
                        casterEntry.CurrentTimeScale = caster.TimeScale;
                        loadoutView.StepHeroView(uv, casterEntry, 0, sim, caster, false, true, caster, spd);

                        if (casterEntry.ActionRemaining <= 0f)
                        {
                            string fallback = spd > 18f
                                ? loadoutView.ResolveWalkClip(sim, caster, casterEntry.Animation, out float wm)
                                : loadoutView.ResolveIdleClip(sim, caster, casterEntry.Animation);
                            float rate = spd > 18f ? (caster.CurrentMoveSpeed / 360f) : 1f;
                            if (casterEntry.Clip != fallback && !string.IsNullOrEmpty(fallback))
                            {
                                casterEntry.Clip = fallback;
                                casterEntry.ActionBaseRate = rate;
                                var fst = casterEntry.Animation[fallback];
                                fst.wrapMode = WrapMode.Loop;
                                fst.time = 0f;
                                casterEntry.Animation.Play(fallback, PlayMode.StopAll);
                            }
                        }

                        if (!string.IsNullOrEmpty(casterEntry.Clip) && casterEntry.Animation[casterEntry.Clip] is AnimationState st)
                        {
                            float next = st.time + unitDt * casterEntry.ActionBaseRate;
                            float targetClipTime = st.wrapMode == WrapMode.Loop && st.length > 1e-4f
                                ? next % st.length
                                : Mathf.Clamp(next, 0f, Mathf.Max(0f, st.length - 0.001f));
                            st.time = targetClipTime;
                            st.clip.SampleAnimation(heroGo, targetClipTime);
                        }

                        StepIdleOrStunAnimation(victimEntry, target, SimDt);
                    }

                    Vector3 focus = heroGo.transform.position;
                    focus.y = baseWorld.y;
                    Vector3 localFocus = focus - arena.WorldOrigin;
                    float hFocus = tag.Contains("R_vault") ? 1.50f : 1.15f;
                    if (sideView) arena.FrameSideView(localFocus, distance: camDist, height: hFocus, fov: 36f);
                    else arena.FrameGameCam(localFocus, distance: camDist + 1.2f, pitchDeg: 52f, focusHeight: hFocus - 0.15f, fov: 36f);

                    Vector3 savedCamPos = arena.Camera.transform.position;
                    Quaternion savedCamRot = arena.Camera.transform.rotation;
                    float savedCamFov = arena.Camera.fieldOfView;

                    // Render via a fresh temporary pose clone (no active Legacy Animation graph cache) so every frame shows the exact clip@time!
                    var curSt = !string.IsNullOrEmpty(casterEntry.Clip) ? casterEntry.Animation[casterEntry.Clip] : null;
                    float stT = curSt != null ? curSt.time : 0f;
                    var poseClone = Object.Instantiate(ryougiPrefab, heroGo.transform.position, heroGo.transform.rotation);
                    poseClone.hideFlags = HideFlags.HideAndDontSave;
                    var cloneAnim = poseClone.GetComponent<Animation>();
                    if (cloneAnim != null) cloneAnim.enabled = false;
                    if (curSt != null && curSt.clip != null) curSt.clip.SampleAnimation(poseClone, stT);
                    foreach (var smr in poseClone.GetComponentsInChildren<SkinnedMeshRenderer>(true)) smr.updateWhenOffscreen = true;
                    foreach (var r in casterEntry.Renderers) if (r != null) r.enabled = false;

                    // Use a fresh isolated camera per cell so Graphics.DrawMesh projectiles from earlier cells never ghost into later cells.
                    var cellCamGo = CreateCellCamera(arena, focus, zoom: 1f, focusHeight: 0f, out var cellCam);
                    cellCam.fieldOfView = savedCamFov;
                    cellCam.transform.SetPositionAndRotation(savedCamPos, savedCamRot);
                    try
                    {
                        DrawActiveProjectiles(sim, caster, baseWorld.y, cellCam);
                        loadoutView.OnLateUpdate(uv, casterEntry, 0);
                        RenderCameraIntoSheet(cellCam, sheet, cellIdx, cellW, cellH, cols, rows, gap);
                    }
                    finally
                    {
                        RestoreArenaCameraTag(arena, cellCamGo);
                        Object.DestroyImmediate(poseClone);
                        foreach (var r in casterEntry.Renderers) if (r != null) r.enabled = true;
                    }

                    sb.AppendLine($"  #{cellIdx} t={elapsed:0.00}s clip={casterEntry.Clip}({stT:0.00}s rate={casterEntry.ActionBaseRate:0.00} rem={casterEntry.ActionRemaining:0.00}) h={sim.UnitHeight(caster) * 0.01f:0.00}m projs={sim.Projectiles.Count} swingRem={caster.AttackSwingRemaining:0.00} kb={caster.Knockback != null}");
                }

                sheet.Apply(false);
                File.WriteAllBytes(Path.Combine(outDir, tag + ".png"), sheet.EncodeToPNG());
            }
            finally
            {
                Object.DestroyImmediate(sheet);
                loadoutView.Cleanup(uv, uv.entries.Count > 0 ? uv.entries[0] : null, 0, dropTimed: true);
                Object.DestroyImmediate(heroGo);
                Object.DestroyImmediate(victimGo);
                Object.DestroyImmediate(uvGo);
            }
        }

        /// <summary>
        /// Renders the complete 5-PNG audit package for Ryougi Shiki <c>R</c> into <paramref name="outDir"/>:
        /// <c>strip_day_1.png</c> (2x2 closeup beats 1-4), <c>strip_day_2.png</c> (2x2 closeup beats 5-8),
        /// <c>strip_night.png</c> (2x2 closeup night peaks &amp; tail), <c>ab_benchmark.png</c> (2x1 closeup vs Tohno W / Ikki slash impact),
        /// and <c>hd_peak.png</c> (960x540 real gameplay-distance zoom 0.85f).
        /// </summary>
        public static string RenderR(string outDir)
        {
            Directory.CreateDirectory(outDir);
            VisualAuditArena.EnsureHeroDataLoaded();

            var ryougiPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(RyougiFbxPath);
            if (ryougiPrefab == null) return $"ERR: Prefab not found at {RyougiFbxPath}";
            var tohnoPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(TohnoFbxPath) ?? ryougiPrefab;
            var victimPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(VictimFbxPath) ?? ryougiPrefab;

            var sb = new StringBuilder();
            int zSlot = 0;

            try
            {
                // 1-2. Day closeup strips (2x2, 640x420 per cell, zoom 0.44f) + A/B benchmark (2x1, 640x480, zoom 0.48f) + HD peak (960x540, zoom 0.85f)
                using (var arena = VisualAuditArena.Create(VisualArenaSurface.SplitAsphaltAndTile, nightShare: 0f))
                {
                    var beatsDay1 = new[]
                    {
                        new BeatSpec(RBeatKind.Thrust1, 0.055f, "RThrust1"),
                        new BeatSpec(RBeatKind.Thrust2, 0.055f, "RThrust2"),
                        new BeatSpec(RBeatKind.Thrust3, 0.055f, "RThrust3"),
                        new BeatSpec(RBeatKind.Launch, 0.055f, "RLaunch"),
                    };
                    string day1Path = Path.Combine(outDir, "strip_day_1.png");
                    CaptureRStrip(arena, ryougiPrefab, victimPrefab, beatsDay1, day1Path,
                        cellW: 640, cellH: 420, columns: 2, zoom: 0.44f, ref zSlot, sb);

                    var beatsDay2 = new[]
                    {
                        new BeatSpec(RBeatKind.Vault, 0.14f, "RVault"),
                        new BeatSpec(RBeatKind.KnifeThrow, 0.045f, "RKnifeThrow"),
                        new BeatSpec(RBeatKind.KnifeHitPeak, 0.095f, "RKnifeHitPeak"),
                        new BeatSpec(RBeatKind.Tail050, 0.45f, "RKnifeHit+0.45s"),
                    };
                    string day2Path = Path.Combine(outDir, "strip_day_2.png");
                    CaptureRStrip(arena, ryougiPrefab, victimPrefab, beatsDay2, day2Path,
                        cellW: 640, cellH: 420, columns: 2, zoom: 0.46f, ref zSlot, sb);

                    // 4. A/B benchmark (2x1 side-by-side closeup, zoom 0.48f, 640x480 per side)
                    string abPath = Path.Combine(outDir, "ab_benchmark.png");
                    CaptureAbBenchmark(arena, ryougiPrefab, tohnoPrefab, victimPrefab, abPath,
                        cellW: 640, cellH: 480, zoom: 0.48f, ref zSlot, sb);

                    // 5. Standalone HD peak at real gameplay distance (zoom 0.85f, 960x540)
                    string hdPath = Path.Combine(outDir, "hd_peak.png");
                    CaptureSingleRBeatPng(arena, ryougiPrefab, victimPrefab,
                        new BeatSpec(RBeatKind.KnifeHitPeak, 0.095f, "HdPeak"),
                        hdPath, width: VisualAuditArena.DefaultRealHdWidth, height: VisualAuditArena.DefaultRealHdHeight,
                        zoom: 0.85f, ref zSlot, sb);
                }

                // 3. Night closeup strip (2x2, 640x420 per cell, zoom 0.44f, nightShare: 1f)
                using (var nightArena = VisualAuditArena.Create(VisualArenaSurface.DarkAsphalt, nightShare: 1f))
                {
                    var beatsNight = new[]
                    {
                        new BeatSpec(RBeatKind.Thrust1, 0.055f, "Night_RThrust1"),
                        new BeatSpec(RBeatKind.Thrust3, 0.055f, "Night_RThrust3"),
                        new BeatSpec(RBeatKind.Launch, 0.055f, "Night_RLaunch"),
                        new BeatSpec(RBeatKind.KnifeHitPeak, 0.095f, "Night_RKnifeHitPeak"),
                    };
                    string nightPath = Path.Combine(outDir, "strip_night.png");
                    CaptureRStrip(nightArena, ryougiPrefab, victimPrefab, beatsNight, nightPath,
                        cellW: 640, cellH: 420, columns: 2, zoom: 0.44f, ref zSlot, sb);
                }
            }
            finally
            {
                ClearChromaticSever();
            }

            sb.AppendLine($"Saved 5 PNGs to: {outDir}");
            return sb.ToString();
        }

        /// <summary>
        /// Phase 5 helper: renders a 2x2 closeup sheet (<c>zoom 0.48f</c>, <c>640x420</c> per cell, day SplitAsphaltAndTile)
        /// covering Ryougi Shiki's remaining kit (<c>Q</c> throw/ricochet, <c>W</c> knife-dash, <c>E</c> backhop throw, <c>T/D</c> falling knife &amp; pickup slash).
        /// </summary>
        public static string RenderFinalKitSheet(string outPath)
        {
            string dir = Path.GetDirectoryName(outPath);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            VisualAuditArena.EnsureHeroDataLoaded();

            var ryougiPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(RyougiFbxPath);
            if (ryougiPrefab == null) return $"ERR: Prefab not found at {RyougiFbxPath}";
            var victimPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(VictimFbxPath) ?? ryougiPrefab;

            const int cellW = 640, cellH = 420, cols = 2, rows = 2, gap = 2;
            int totalW = cols * cellW + (cols - 1) * gap;
            int totalH = rows * cellH + (rows - 1) * gap;
            var sheet = CreateDarkSheet(totalW, totalH);
            var sb = new StringBuilder();
            int zSlot = 0;

            try
            {
                using (var arena = VisualAuditArena.Create(VisualArenaSurface.SplitAsphaltAndTile, nightShare: 0f))
                {
                    CaptureKitCellIntoSheet(arena, ryougiPrefab, victimPrefab, kitIndex: 0, sheet, 0, cellW, cellH, cols, rows, gap, zoom: 0.48f, ref zSlot, sb);
                    CaptureKitCellIntoSheet(arena, ryougiPrefab, victimPrefab, kitIndex: 1, sheet, 1, cellW, cellH, cols, rows, gap, zoom: 0.48f, ref zSlot, sb);
                    CaptureKitCellIntoSheet(arena, ryougiPrefab, victimPrefab, kitIndex: 2, sheet, 2, cellW, cellH, cols, rows, gap, zoom: 0.48f, ref zSlot, sb);
                    CaptureKitCellIntoSheet(arena, ryougiPrefab, victimPrefab, kitIndex: 3, sheet, 3, cellW, cellH, cols, rows, gap, zoom: 0.48f, ref zSlot, sb);
                }

                sheet.Apply(false);
                File.WriteAllBytes(outPath, sheet.EncodeToPNG());
                sb.AppendLine($"Saved final kit sheet: {outPath}");
            }
            finally
            {
                ClearChromaticSever();
                Object.DestroyImmediate(sheet);
            }

            return sb.ToString();
        }

        /// <summary>
        /// Renders closeup audition sheets (max 4 cells per 2x2 PNG, <c>640x420</c> per cell, <c>zoom 0.45f</c>)
        /// for a list of <see cref="VfxPlayer"/> .mdx/.vpcf paths on BOTH day and night <c>SplitAsphaltAndTile</c>,
        /// posed with the real Ryougi Shiki model and an enemy dummy.
        /// </summary>
        public static string RenderMdxAudition(string outDir, IReadOnlyList<string> assetPaths, float scale = 1.0f)
        {
            if (assetPaths == null || assetPaths.Count == 0) return "ERR: No asset paths provided.";
            Directory.CreateDirectory(outDir);
            VisualAuditArena.EnsureHeroDataLoaded();

            var ryougiPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(RyougiFbxPath);
            if (ryougiPrefab == null) return $"ERR: Prefab not found at {RyougiFbxPath}";
            var victimPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(VictimFbxPath) ?? ryougiPrefab;

            var sb = new StringBuilder();
            int zSlot = 0;

            try
            {
                using (var dayArena = VisualAuditArena.Create(VisualArenaSurface.SplitAsphaltAndTile, nightShare: 0f))
                    RenderMdxAuditionPass(dayArena, ryougiPrefab, victimPrefab, assetPaths, scale, outDir, "audition_day", ref zSlot, sb);

                using (var nightArena = VisualAuditArena.Create(VisualArenaSurface.SplitAsphaltAndTile, nightShare: 1f))
                    RenderMdxAuditionPass(nightArena, ryougiPrefab, victimPrefab, assetPaths, scale, outDir, "audition_night", ref zSlot, sb);
            }
            finally
            {
                ClearChromaticSever();
            }

            return sb.ToString();
        }

        static void RenderMdxAuditionPass(
            VisualAuditArena arena,
            GameObject ryougiPrefab,
            GameObject victimPrefab,
            IReadOnlyList<string> assetPaths,
            float scale,
            string outDir,
            string filePrefix,
            ref int zSlot,
            StringBuilder sb)
        {
            const int cellW = 640, cellH = 420, maxPerSheet = 4, cols = 2, gap = 2;
            int sheetCount = (assetPaths.Count + maxPerSheet - 1) / maxPerSheet;
            var arenaRoot = arena.Camera.transform.parent;

            for (int s = 0; s < sheetCount; s++)
            {
                int start = s * maxPerSheet;
                int count = Math.Min(maxPerSheet, assetPaths.Count - start);
                int rows = (count + cols - 1) / cols;
                int totalW = cols * cellW + (cols - 1) * gap;
                int totalH = rows * cellH + (rows - 1) * gap;
                var sheet = CreateDarkSheet(totalW, totalH);

                try
                {
                    for (int i = 0; i < count; i++)
                    {
                        string path = assetPaths[start + i];
                        float zShift = zSlot++ * CellZStrideMeters;
                        Vector3 baseWorld = PositionArenaSlot(arena, arenaRoot, zShift);

                        var heroGo = InstantiateHero(ryougiPrefab, RyougiFbxPath,
                            baseWorld + new Vector3(-0.65f, 0f, 0f), Quaternion.LookRotation(Vector3.right, Vector3.up));
                        var victimGo = InstantiateHero(victimPrefab, VictimFbxPath,
                            baseWorld + new Vector3(+0.65f, 0f, 0f), Quaternion.LookRotation(Vector3.left, Vector3.up));

                        SampleHeroPose(heroGo, "atk_ex01", 0.24f);
                        SampleHeroPose(victimGo, "stand", 0.10f);

                        var vfxGo = new GameObject("_AuditionVfxPlayer") { hideFlags = HideFlags.HideAndDontSave };
                        var player = vfxGo.AddComponent<VfxPlayer>();
                        var cellCamGo = CreateCellCamera(arena, baseWorld + new Vector3(0.05f, 0f, 0f), zoom: 0.45f, focusHeight: 0.85f, out var cellCam);
                        var prevPlayer = VfxPlayer.EditorBeginSession(player, cellCam);
                        var prevClock = VfxPlayer.UnitClockResolver;
                        VfxPlayer.UnitClockResolver = _ => 1f;

                        try
                        {
                            Vector3 fxPos = baseWorld + new Vector3(0.15f, 0.95f, 0f);
                            Quaternion fxRot = Quaternion.LookRotation(Vector3.right, Vector3.up);

                            float bestTime = ProbeBestMdxPeakTime(player, path, fxPos, fxRot, scale, out string meta);
                            player.EditorClearEffects();

                            var fx = VfxPlayer.Play(path, fxPos, fxRot);
                            int activeParts = 0;
                            if (fx != null)
                            {
                                fx.Scale = scale;
                                int steps = Mathf.Max(1, Mathf.RoundToInt(bestTime / SimDt));
                                for (int k = 0; k < steps; k++) player.EditorStep(SimDt);
                                activeParts = VfxPlayer.EditorActiveParticleCount(fx);
                            }

                            RenderCameraIntoSheet(cellCam, sheet, i, cellW, cellH, cols, rows, gap);
                            sb.AppendLine($"[{filePrefix}_{s} cell {i}] {path} | spawned={fx != null} t={bestTime:0.00}s active={activeParts} {meta}");
                        }
                        finally
                        {
                            player.EditorClearEffects();
                            VfxPlayer.UnitClockResolver = prevClock;
                            VfxPlayer.EditorEndSession(prevPlayer);
                            RestoreArenaCameraTag(arena, cellCamGo);
                            Object.DestroyImmediate(vfxGo);
                            Object.DestroyImmediate(heroGo);
                            Object.DestroyImmediate(victimGo);
                        }
                    }

                    sheet.Apply(false);
                    string pngPath = Path.Combine(outDir, $"{filePrefix}_{s}.png");
                    File.WriteAllBytes(pngPath, sheet.EncodeToPNG());
                    sb.AppendLine($"Saved audition sheet: {pngPath}");
                }
                finally
                {
                    Object.DestroyImmediate(sheet);
                }
            }
        }

        static float ProbeBestMdxPeakTime(VfxPlayer player, string path, Vector3 pos, Quaternion rot, float scale, out string meta)
        {
            meta = "";
            var fx = VfxPlayer.Play(path, pos, rot);
            if (fx == null) { meta = "(FAILED TO LOAD)"; return 0.12f; }
            fx.Scale = scale;

            float seqLen = 0.50f;
            if (fx.Mdx != null)
            {
                var def = fx.Mdx.Definition;
                int seqCount = def.Sequences.Count;
                int geosets = def.GeosetCount;
                if (seqCount > 0)
                {
                    var s0 = def.Sequences[0];
                    seqLen = Mathf.Max(0.08f, (s0.EndFrame - s0.StartFrame) * 0.001f);
                }
                meta = $"geosets={geosets} seqs={seqCount} seq0={seqLen:0.00}s";
            }

            float[] probes = { 0.04f, 0.08f, 0.14f, 0.22f, 0.34f, 0.48f };
            float targetFracTime = Mathf.Clamp(seqLen * 0.32f, 0.05f, 0.45f);
            float bestT = targetFracTime;
            int bestScore = -1;
            float elapsed = 0f;

            for (int i = 0; i < probes.Length; i++)
            {
                float target = probes[i];
                if (target > seqLen * 0.92f && i > 0) break;
                while (elapsed + SimDt * 0.5f < target)
                {
                    player.EditorStep(SimDt);
                    elapsed += SimDt;
                }
                int live = fx.Mdx != null ? fx.Mdx.LiveParticleCount : VfxPlayer.EditorActiveParticleCount(fx);
                int total = VfxPlayer.EditorActiveParticleCount(fx);
                bool hasBounds = player.EditorTryGetBounds(fx, out var bMin, out var bMax);
                float diag = hasBounds ? (bMax - bMin).magnitude : 0f;
                int score = live * 10 + total + (diag > 0.05f ? 25 : 0);
                if (score > bestScore && total > 0)
                {
                    bestScore = score;
                    bestT = elapsed;
                }
            }

            // If geoset-only (0 live particles), favor ~32% of seq0 so slash/model animation is mid-swing.
            if (fx.Mdx != null && fx.Mdx.LiveParticleCount == 0 && fx.Mdx.Definition.GeosetCount > 0)
                bestT = targetFracTime;

            return Mathf.Clamp(bestT, 0.04f, Mathf.Max(0.06f, seqLen * 0.85f));
        }

        // ── Ryougi Shiki R Capture Pipeline ─────────────────────────────────

        static void CaptureRStrip(
            VisualAuditArena arena,
            GameObject ryougiPrefab,
            GameObject victimPrefab,
            BeatSpec[] beats,
            string outPath,
            int cellW,
            int cellH,
            int columns,
            float zoom,
            ref int zSlot,
            StringBuilder sb)
        {
            int count = beats.Length;
            int rows = (count + columns - 1) / columns;
            const int gap = 2;
            int totalW = columns * cellW + (columns - 1) * gap;
            int totalH = rows * cellH + (rows - 1) * gap;
            var sheet = CreateDarkSheet(totalW, totalH);

            try
            {
                for (int i = 0; i < count; i++)
                {
                    CaptureRBeatIntoTarget(arena, ryougiPrefab, victimPrefab, beats[i], zoom, ref zSlot,
                        onRender: cam => RenderCameraIntoSheet(cam, sheet, i, cellW, cellH, columns, rows, gap), sb);
                }
                sheet.Apply(false);
                File.WriteAllBytes(outPath, sheet.EncodeToPNG());
            }
            finally
            {
                Object.DestroyImmediate(sheet);
            }
        }

        static void CaptureSingleRBeatPng(
            VisualAuditArena arena,
            GameObject ryougiPrefab,
            GameObject victimPrefab,
            BeatSpec beat,
            string outPath,
            int width,
            int height,
            float zoom,
            ref int zSlot,
            StringBuilder sb)
        {
            CaptureRBeatIntoTarget(arena, ryougiPrefab, victimPrefab, beat, zoom, ref zSlot,
                onRender: cam => RenderCameraToPng(cam, outPath, width, height), sb);
        }

        static void CaptureRBeatIntoTarget(
            VisualAuditArena arena,
            GameObject ryougiPrefab,
            GameObject victimPrefab,
            BeatSpec beat,
            float zoom,
            ref int zSlot,
            Action<Camera> onRender,
            StringBuilder sb)
        {
            float zShift = zSlot++ * CellZStrideMeters;
            var arenaRoot = arena.Camera.transform.parent;
            Vector3 baseWorld = PositionArenaSlot(arena, arenaRoot, zShift);
            Vec2 simBase = new Vec2(arena.SimOrigin.X, arena.SimOrigin.Y + zShift / WorldScale.MetersPerUnit);

            var uvGo = new GameObject("_RyougiAuditUv") { hideFlags = HideFlags.HideAndDontSave };
            var vfxGo = new GameObject("_RyougiAuditVfx") { hideFlags = HideFlags.HideAndDontSave };
            var heroGo = InstantiateHero(ryougiPrefab, RyougiFbxPath, baseWorld, Quaternion.LookRotation(Vector3.right, Vector3.up));
            var victimGo = InstantiateHero(victimPrefab, VictimFbxPath, baseWorld, Quaternion.LookRotation(Vector3.left, Vector3.up));

            var uv = uvGo.AddComponent<UnitViews>();
            var player = vfxGo.AddComponent<VfxPlayer>();
            var loadoutView = new RyougiShikiLoadoutView();

            // Throwaway non-rendered camera tagged MainCamera during non-capture simulation ticks so
            // Graphics.DrawMesh(..., Camera.main) from intermediate ticks never queues onto the render camera.
            var stepCamGo = CreateCellCamera(arena, baseWorld, zoom, focusHeight: 0.90f, out var stepCam);
            var prevPlayer = VfxPlayer.EditorBeginSession(player, stepCam);
            var prevClock = VfxPlayer.UnitClockResolver;
            var projFx = new Dictionary<int, VfxPlayer.Effect>(4);

            ClearChromaticSever();

            try
            {
                var sim = new Simulation();
                // Keep both actors cleanly on sunlit tile (never parked directly on the bright x=0 seam)
                Vec2 cStart = simBase + new Vec2(+110f, 0f);
                Vec2 tStart = simBase + new Vec2(+260f, 0f);
                var caster = sim.Spawn(0, cStart, 2000f, 360f, Loadouts.RyougiShiki);
                var target = sim.Spawn(1, tStart, 50000f, 340f, Loadouts.Bruno);
                VfxPlayer.UnitClockResolver = id => sim.GetUnit(id)?.TimeScale ?? 1f;

                var casterEntry = BuildEntry(heroGo, ryougiPrefab, caster, loadoutView);
                var victimEntry = BuildEntry(victimGo, victimPrefab, target, null);
                uv.entries.Add(casterEntry);
                uv.entries.Add(victimEntry);

                SyncActorTransform(heroGo.transform, sim, caster, baseWorld.y);
                SyncActorTransform(victimGo.transform, sim, target, baseWorld.y);
                loadoutView.MarkSeen(sim, caster, casterEntry, resetActive: true);

                int rIdx = FindAbilityIndex<RyougiShikiR>(caster);
                sim.Apply(caster, Order.CastOn(rIdx, target.Id, target.Position));
                DispatchTickEvents(sim, sim.Tick, uv, casterEntry, caster, loadoutView, onCue: null);

                int targetCue = CueForBeat(beat.Kind);
                float cueSeenAt = -1f;
                float elapsed = 0f;
                bool captured = false;

                for (int tick = 0; tick < MaxSimTicks; tick++)
                {
                    Vec2 prevCasterPos = caster.Position;
                    sim.Step();
                    elapsed += SimDt;
                    long tk = sim.Tick;

                    SyncActorTransform(heroGo.transform, sim, caster, baseWorld.y);
                    SyncActorTransform(victimGo.transform, sim, target, baseWorld.y);

                    DispatchTickEvents(sim, tk, uv, casterEntry, caster, loadoutView, ev =>
                    {
                        if (ev.SecondaryId == targetCue && cueSeenAt < 0f)
                            cueSeenAt = elapsed;
                    });

                    float speed = Vec2.Distance(caster.Position, prevCasterPos) / SimDt;
                    float unitDt = SimDt * Mathf.Max(0f, caster.TimeScale);
                    casterEntry.CurrentUnit = caster;
                    casterEntry.CurrentTimeScale = caster.TimeScale;
                    victimEntry.CurrentUnit = target;
                    victimEntry.CurrentTimeScale = target.TimeScale;

                    loadoutView.StepHeroView(uv, casterEntry, 0, sim, caster,
                        hidden: false, ownHeroUnit: true, ownUnit: caster, unitSpeed: speed);
                    StepEntryAnimation(casterEntry, unitDt);
                    StepIdleOrStunAnimation(victimEntry, target, SimDt);
                    StepUnitViewsTimedEffects(uv, sim, unitDt);
                    SyncProjectileVfx(sim, caster, baseWorld.y, projFx);
                    player.EditorStep(unitDt);

                    bool readyToCapture = cueSeenAt >= 0f && (elapsed - cueSeenAt) + SimDt * 0.5f >= beat.DelayAfterCue;
                    if (!readyToCapture)
                    {
                        // Keep step camera framed on current action so any camera-aware logic updates accurately.
                        Vector3 mid = ComputeRFocus(beat.Kind, heroGo.transform.position, victimGo.transform.position, baseWorld.y);
                        FrameCameraDirectly(arena, stepCam, mid, zoom, focusHeight: 0.90f);
                        loadoutView.OnLateUpdate(uv, casterEntry, 0);
                        continue;
                    }

                    // Switch to a brand-new isolated per-cell camera for the final capture frame.
                    Vector3 focusWorld = ComputeRFocus(beat.Kind, heroGo.transform.position, victimGo.transform.position, baseWorld.y);
                    RestoreArenaCameraTag(arena, stepCamGo);
                    stepCamGo = null;

                    var cellCamGo = CreateCellCamera(arena, focusWorld, zoom, focusHeight: 0.90f, out var cellCam);
                    player.EditorOverrideCamera = cellCam;
                    try
                    {
                        loadoutView.OnLateUpdate(uv, casterEntry, 0);
                        DrawActiveProjectiles(sim, caster, baseWorld.y);
                        onRender(cellCam);
                        captured = true;
                        sb.AppendLine($"[{beat.Label}] tick={tk} t={elapsed:0.00}s phase={RyougiShikiR.Of(caster)?.Phase} vfx={VfxPlayer.HasActiveEffects} projs={sim.Projectiles.Count} knives={RyougiShikiD.Of(caster)?.Knives.Count ?? 0}");
                    }
                    finally
                    {
                        RestoreArenaCameraTag(arena, cellCamGo);
                    }
                    break;
                }

                if (!captured)
                {
                    Vector3 focusWorld = ComputeRFocus(beat.Kind, heroGo.transform.position, victimGo.transform.position, baseWorld.y);
                    RestoreArenaCameraTag(arena, stepCamGo);
                    stepCamGo = null;
                    var cellCamGo = CreateCellCamera(arena, focusWorld, zoom, focusHeight: 0.90f, out var cellCam);
                    player.EditorOverrideCamera = cellCam;
                    try
                    {
                        loadoutView.OnLateUpdate(uv, casterEntry, 0);
                        DrawActiveProjectiles(sim, caster, baseWorld.y);
                        onRender(cellCam);
                        sb.AppendLine($"[{beat.Label}] FALLBACK end-of-sim cueSeenAt={cueSeenAt:0.00}s");
                    }
                    finally
                    {
                        RestoreArenaCameraTag(arena, cellCamGo);
                    }
                }
            }
            finally
            {
                DestroyProjectileVfx(projFx);
                loadoutView.Cleanup(uv, uv.entries.Count > 0 ? uv.entries[0] : null, 0, dropTimed: true);
                player.EditorClearEffects();
                ClearChromaticSever();
                VfxPlayer.UnitClockResolver = prevClock;
                VfxPlayer.EditorEndSession(prevPlayer);
                if (stepCamGo != null) RestoreArenaCameraTag(arena, stepCamGo);
                Object.DestroyImmediate(vfxGo);
                Object.DestroyImmediate(heroGo);
                Object.DestroyImmediate(victimGo);
                Object.DestroyImmediate(uvGo);
            }
        }

        // ── A/B Benchmark (Left: Ryougi R peak | Right: Tohno W + Ikki slash impact peak) ──

        static void CaptureAbBenchmark(
            VisualAuditArena arena,
            GameObject ryougiPrefab,
            GameObject tohnoPrefab,
            GameObject victimPrefab,
            string outPath,
            int cellW,
            int cellH,
            float zoom,
            ref int zSlot,
            StringBuilder sb)
        {
            const int cols = 2, rows = 1, gap = 2;
            int totalW = cols * cellW + gap;
            var sheet = CreateDarkSheet(totalW, cellH);

            try
            {
                // Left cell: Ryougi Shiki R finisher peak
                CaptureRBeatIntoTarget(arena, ryougiPrefab, victimPrefab,
                    new BeatSpec(RBeatKind.KnifeHitPeak, 0.095f, "AB_Left_RyougiR"),
                    zoom, ref zSlot,
                    onRender: cam => RenderCameraIntoSheet(cam, sheet, 0, cellW, cellH, cols, rows, gap), sb);

                // Right cell: TohnoShiki W flurry peak + Ikki T hit slash impact at identical framing
                CaptureTohnoBenchmarkCell(arena, tohnoPrefab, victimPrefab, sheet, 1, cellW, cellH, cols, rows, gap, zoom, ref zSlot, sb);

                sheet.Apply(false);
                File.WriteAllBytes(outPath, sheet.EncodeToPNG());
            }
            finally
            {
                Object.DestroyImmediate(sheet);
            }
        }

        static void CaptureTohnoBenchmarkCell(
            VisualAuditArena arena,
            GameObject tohnoPrefab,
            GameObject victimPrefab,
            Texture2D sheet,
            int cellIndex,
            int cellW,
            int cellH,
            int cols,
            int rows,
            int gap,
            float zoom,
            ref int zSlot,
            StringBuilder sb)
        {
            float zShift = zSlot++ * CellZStrideMeters;
            var arenaRoot = arena.Camera.transform.parent;
            Vector3 baseWorld = PositionArenaSlot(arena, arenaRoot, zShift);
            Vec2 simBase = new Vec2(arena.SimOrigin.X, arena.SimOrigin.Y + zShift / WorldScale.MetersPerUnit);

            var uvGo = new GameObject("_TohnoBenchUv") { hideFlags = HideFlags.HideAndDontSave };
            var vfxGo = new GameObject("_TohnoBenchVfx") { hideFlags = HideFlags.HideAndDontSave };
            var tohnoGo = InstantiateHero(tohnoPrefab, TohnoFbxPath, baseWorld, Quaternion.LookRotation(Vector3.right, Vector3.up));
            var victimGo = InstantiateHero(victimPrefab, VictimFbxPath, baseWorld, Quaternion.LookRotation(Vector3.left, Vector3.up));

            var uv = uvGo.AddComponent<UnitViews>();
            var player = vfxGo.AddComponent<VfxPlayer>();
            var tohnoView = new TohnoShikiLoadoutView();

            var stepCamGo = CreateCellCamera(arena, baseWorld, zoom, focusHeight: 0.90f, out var stepCam);
            var prevPlayer = VfxPlayer.EditorBeginSession(player, stepCam);
            var prevClock = VfxPlayer.UnitClockResolver;

            try
            {
                var sim = new Simulation();
                Vec2 cStart = simBase + new Vec2(-85f, 0f);
                Vec2 tStart = simBase + new Vec2(+60f, 0f);
                var caster = sim.Spawn(0, cStart, 2000f, 340f, Loadouts.TohnoShiki);
                var target = sim.Spawn(1, tStart, 50000f, 340f, Loadouts.Bruno);
                VfxPlayer.UnitClockResolver = id => sim.GetUnit(id)?.TimeScale ?? 1f;

                var casterEntry = BuildEntry(tohnoGo, tohnoPrefab, caster, tohnoView);
                var victimEntry = BuildEntry(victimGo, victimPrefab, target, null);
                uv.entries.Add(casterEntry);
                uv.entries.Add(victimEntry);

                SyncActorTransform(tohnoGo.transform, sim, caster, baseWorld.y);
                SyncActorTransform(victimGo.transform, sim, target, baseWorld.y);
                tohnoView.MarkSeen(sim, caster, casterEntry, resetActive: true);

                int wIdx = FindAbilityIndex<TohnoShikiW>(caster);
                sim.Apply(caster, Order.Cast(wIdx, target.Position));
                DispatchTickEvents(sim, sim.Tick, uv, casterEntry, caster, tohnoView, onCue: null);

                bool ikkiImpactSpawned = false;
                float hitPeakTime = -1f;
                float elapsed = 0f;

                for (int tick = 0; tick < 120; tick++)
                {
                    Vec2 prevCasterPos = caster.Position;
                    sim.Step();
                    elapsed += SimDt;
                    long tk = sim.Tick;

                    SyncActorTransform(tohnoGo.transform, sim, caster, baseWorld.y);
                    SyncActorTransform(victimGo.transform, sim, target, baseWorld.y);

                    DispatchTickEvents(sim, tk, uv, casterEntry, caster, tohnoView, onCue: null);

                    float speed = Vec2.Distance(caster.Position, prevCasterPos) / SimDt;
                    float unitDt = SimDt * Mathf.Max(0f, caster.TimeScale);
                    casterEntry.CurrentUnit = caster;
                    casterEntry.CurrentTimeScale = caster.TimeScale;
                    victimEntry.CurrentUnit = target;
                    victimEntry.CurrentTimeScale = target.TimeScale;

                    tohnoView.StepHeroView(uv, casterEntry, 0, sim, caster,
                        hidden: false, ownHeroUnit: true, ownUnit: caster, unitSpeed: speed);
                    StepEntryAnimation(casterEntry, unitDt);
                    StepIdleOrStunAnimation(victimEntry, target, SimDt);
                    StepUnitViewsTimedEffects(uv, sim, unitDt);

                    var tw = TohnoShikiW.Of(caster);
                    if (!ikkiImpactSpawned && tw != null && tw.Active && tw.SlashesDone >= 3)
                    {
                        ikkiImpactSpawned = true;
                        hitPeakTime = elapsed;
                        Vector3 impactPos = victimGo.transform.position + Vector3.up * 0.95f;
                        var slashFx = VfxPlayer.Play(AbilityVisual.IkkiFFHitSlashEffect, impactPos, tohnoGo.transform.rotation);
                        if (slashFx != null) slashFx.Scale = 1.2f;
                    }

                    player.EditorStep(unitDt);

                    if (hitPeakTime >= 0f && elapsed - hitPeakTime >= 0.05f)
                    {
                        Vector3 focusWorld = (tohnoGo.transform.position + victimGo.transform.position) * 0.5f;
                        focusWorld.y = baseWorld.y;
                        RestoreArenaCameraTag(arena, stepCamGo);
                        stepCamGo = null;

                        var cellCamGo = CreateCellCamera(arena, focusWorld, zoom, focusHeight: 0.90f, out var cellCam);
                        player.EditorOverrideCamera = cellCam;
                        try
                        {
                            tohnoView.OnLateUpdate(uv, casterEntry, 0);
                            RenderCameraIntoSheet(cellCam, sheet, cellIndex, cellW, cellH, cols, rows, gap);
                            sb.AppendLine($"[AB_Right_TohnoW+IkkiImpact] tick={tk} t={elapsed:0.00}s slashes={tw?.SlashesDone} vfx={VfxPlayer.HasActiveEffects}");
                        }
                        finally
                        {
                            RestoreArenaCameraTag(arena, cellCamGo);
                        }
                        break;
                    }

                    tohnoView.OnLateUpdate(uv, casterEntry, 0);
                }
            }
            finally
            {
                tohnoView.Cleanup(uv, uv.entries.Count > 0 ? uv.entries[0] : null, 0, dropTimed: true);
                player.EditorClearEffects();
                ClearChromaticSever();
                VfxPlayer.UnitClockResolver = prevClock;
                VfxPlayer.EditorEndSession(prevPlayer);
                if (stepCamGo != null) RestoreArenaCameraTag(arena, stepCamGo);
                Object.DestroyImmediate(vfxGo);
                Object.DestroyImmediate(tohnoGo);
                Object.DestroyImmediate(victimGo);
                Object.DestroyImmediate(uvGo);
            }
        }

        // ── Phase 5 Final Kit Sheet (Q / W / E / T+D) ───────────────────────

        static void CaptureKitCellIntoSheet(
            VisualAuditArena arena,
            GameObject ryougiPrefab,
            GameObject victimPrefab,
            int kitIndex,
            Texture2D sheet,
            int cellIndex,
            int cellW,
            int cellH,
            int cols,
            int rows,
            int gap,
            float zoom,
            ref int zSlot,
            StringBuilder sb)
        {
            float zShift = zSlot++ * CellZStrideMeters;
            var arenaRoot = arena.Camera.transform.parent;
            Vector3 baseWorld = PositionArenaSlot(arena, arenaRoot, zShift);
            Vec2 simBase = new Vec2(arena.SimOrigin.X, arena.SimOrigin.Y + zShift / WorldScale.MetersPerUnit);

            var uvGo = new GameObject("_RyougiKitUv") { hideFlags = HideFlags.HideAndDontSave };
            var vfxGo = new GameObject("_RyougiKitVfx") { hideFlags = HideFlags.HideAndDontSave };
            var heroGo = InstantiateHero(ryougiPrefab, RyougiFbxPath, baseWorld, Quaternion.LookRotation(Vector3.right, Vector3.up));
            var victimGo = InstantiateHero(victimPrefab, VictimFbxPath, baseWorld, Quaternion.LookRotation(Vector3.left, Vector3.up));

            var uv = uvGo.AddComponent<UnitViews>();
            var player = vfxGo.AddComponent<VfxPlayer>();
            var loadoutView = new RyougiShikiLoadoutView();

            var stepCamGo = CreateCellCamera(arena, baseWorld, zoom, focusHeight: 0.90f, out var stepCam);
            var prevPlayer = VfxPlayer.EditorBeginSession(player, stepCam);
            var prevClock = VfxPlayer.UnitClockResolver;
            var projFx = new Dictionary<int, VfxPlayer.Effect>(4);

            try
            {
                var sim = new Simulation();
                Vec2 cStart = simBase + new Vec2(-130f, 0f);
                Vec2 tStart = simBase + new Vec2(+110f, 0f);
                var caster = sim.Spawn(0, cStart, 2000f, 360f, Loadouts.RyougiShiki);
                var target = sim.Spawn(1, tStart, 50000f, 340f, Loadouts.Bruno);
                VfxPlayer.UnitClockResolver = id => sim.GetUnit(id)?.TimeScale ?? 1f;

                var casterEntry = BuildEntry(heroGo, ryougiPrefab, caster, loadoutView);
                var victimEntry = BuildEntry(victimGo, victimPrefab, target, null);
                uv.entries.Add(casterEntry);
                uv.entries.Add(victimEntry);

                SyncActorTransform(heroGo.transform, sim, caster, baseWorld.y);
                SyncActorTransform(victimGo.transform, sim, target, baseWorld.y);
                loadoutView.MarkSeen(sim, caster, casterEntry, resetActive: true);

                int abIdx;
                int cueWatch;
                float postDelay;
                string tag;
                if (kitIndex == 0)
                {
                    abIdx = FindAbilityIndex<RyougiShikiQ>(caster);
                    cueWatch = RyougiShikiCues.QHit;
                    postDelay = 0.04f;
                    tag = "Kit_Q";
                    sim.Apply(caster, Order.Cast(abIdx, target.Position));
                }
                else if (kitIndex == 1)
                {
                    abIdx = FindAbilityIndex<RyougiShikiW>(caster);
                    cueWatch = RyougiShikiCues.WDash;
                    postDelay = 0.08f;
                    tag = "Kit_W";
                    sim.Apply(caster, Order.CastOn(abIdx, target.Id, target.Position));
                }
                else if (kitIndex == 2)
                {
                    abIdx = FindAbilityIndex<RyougiShikiE>(caster);
                    cueWatch = RyougiShikiCues.EHit;
                    postDelay = 0.04f;
                    tag = "Kit_E";
                    sim.Apply(caster, Order.Cast(abIdx, target.Position));
                }
                else
                {
                    abIdx = FindAbilityIndex<RyougiShikiT>(caster);
                    cueWatch = RyougiShikiCues.KnifePickup;
                    postDelay = 0.05f;
                    tag = "Kit_T_Pickup";
                    sim.Apply(caster, Order.Cast(abIdx, caster.Position));
                }

                DispatchTickEvents(sim, sim.Tick, uv, casterEntry, caster, loadoutView, onCue: null);

                float seenAt = -1f;
                float elapsed = 0f;
                for (int tick = 0; tick < 180; tick++)
                {
                    Vec2 prevCasterPos = caster.Position;
                    sim.Step();
                    elapsed += SimDt;
                    long tk = sim.Tick;

                    SyncActorTransform(heroGo.transform, sim, caster, baseWorld.y);
                    SyncActorTransform(victimGo.transform, sim, target, baseWorld.y);

                    DispatchTickEvents(sim, tk, uv, casterEntry, caster, loadoutView, ev =>
                    {
                        if (ev.SecondaryId == cueWatch && seenAt < 0f) seenAt = elapsed;
                    });

                    float speed = Vec2.Distance(caster.Position, prevCasterPos) / SimDt;
                    float unitDt = SimDt * Mathf.Max(0f, caster.TimeScale);
                    casterEntry.CurrentUnit = caster;
                    casterEntry.CurrentTimeScale = caster.TimeScale;
                    loadoutView.StepHeroView(uv, casterEntry, 0, sim, caster,
                        hidden: false, ownHeroUnit: true, ownUnit: caster, unitSpeed: speed);
                    StepEntryAnimation(casterEntry, unitDt);
                    StepIdleOrStunAnimation(victimEntry, target, SimDt);
                    StepUnitViewsTimedEffects(uv, sim, unitDt);
                    SyncProjectileVfx(sim, caster, baseWorld.y, projFx);
                    player.EditorStep(unitDt);

                    bool captureNow = (seenAt >= 0f && elapsed - seenAt >= postDelay) || tick == 179;
                    if (!captureNow)
                    {
                        loadoutView.OnLateUpdate(uv, casterEntry, 0);
                        continue;
                    }

                    Vector3 focusWorld = kitIndex == 3
                        ? heroGo.transform.position
                        : (heroGo.transform.position + victimGo.transform.position) * 0.5f;
                    focusWorld.y = baseWorld.y;

                    RestoreArenaCameraTag(arena, stepCamGo);
                    stepCamGo = null;
                    var cellCamGo = CreateCellCamera(arena, focusWorld, zoom, focusHeight: 0.90f, out var cellCam);
                    player.EditorOverrideCamera = cellCam;
                    try
                    {
                        loadoutView.OnLateUpdate(uv, casterEntry, 0);
                        DrawActiveProjectiles(sim, caster, baseWorld.y);
                        RenderCameraIntoSheet(cellCam, sheet, cellIndex, cellW, cellH, cols, rows, gap);
                        sb.AppendLine($"[{tag}] tick={tk} t={elapsed:0.00}s cueSeen={seenAt >= 0f}");
                    }
                    finally
                    {
                        RestoreArenaCameraTag(arena, cellCamGo);
                    }
                    break;
                }
            }
            finally
            {
                DestroyProjectileVfx(projFx);
                loadoutView.Cleanup(uv, uv.entries.Count > 0 ? uv.entries[0] : null, 0, dropTimed: true);
                player.EditorClearEffects();
                ClearChromaticSever();
                VfxPlayer.UnitClockResolver = prevClock;
                VfxPlayer.EditorEndSession(prevPlayer);
                if (stepCamGo != null) RestoreArenaCameraTag(arena, stepCamGo);
                Object.DestroyImmediate(vfxGo);
                Object.DestroyImmediate(heroGo);
                Object.DestroyImmediate(victimGo);
                Object.DestroyImmediate(uvGo);
            }
        }

        // ── Helpers ─────────────────────────────────────────────────────────

        static int CueForBeat(RBeatKind kind) => kind switch
        {
            RBeatKind.Thrust1 => RyougiShikiCues.RThrust1,
            RBeatKind.Thrust2 => RyougiShikiCues.RThrust2,
            RBeatKind.Thrust3 => RyougiShikiCues.RThrust3,
            RBeatKind.Launch => RyougiShikiCues.RLaunch,
            RBeatKind.Vault => RyougiShikiCues.RVault,
            RBeatKind.KnifeThrow => RyougiShikiCues.RKnifeThrow,
            RBeatKind.KnifeHitPeak => RyougiShikiCues.RKnifeHit,
            RBeatKind.FollowThrough025 => RyougiShikiCues.RKnifeHit,
            RBeatKind.Tail050 => RyougiShikiCues.RKnifeHit,
            _ => RyougiShikiCues.RKnifeHit,
        };

        static Vector3 ComputeRFocus(RBeatKind kind, Vector3 casterWorld, Vector3 victimWorld, float floorY)
        {
            float t = kind switch
            {
                RBeatKind.Vault => 0.45f,
                RBeatKind.KnifeThrow => 0.50f,
                RBeatKind.KnifeHitPeak => 0.58f,
                RBeatKind.FollowThrough025 => 0.56f,
                RBeatKind.Tail050 => 0.52f,
                _ => 0.50f,
            };
            Vector3 p = Vector3.Lerp(casterWorld, victimWorld, t);
            p.y = floorY;
            return p;
        }

        internal static Vector3 PositionArenaSlot(VisualAuditArena arena, Transform arenaRoot, float zShiftMeters)
        {
            float wx = arena.WorldOrigin.x;
            float wz = arena.WorldOrigin.z + zShiftMeters;
            float floorY = WorldScale.GroundY(wx, wz);
            Vector3 origin = new Vector3(wx, floorY, wz);
            if (arenaRoot != null) arenaRoot.position = origin;
            return origin;
        }

        internal static GameObject CreateCellCamera(VisualAuditArena arena, Vector3 focusWorld, float zoom, float focusHeight, out Camera cellCam)
        {
            arena.Camera.tag = "Untagged";
            var go = new GameObject("_RyougiAuditCellCam") { hideFlags = HideFlags.HideAndDontSave, tag = "MainCamera" };
            cellCam = go.AddComponent<Camera>();
            cellCam.clearFlags = arena.Camera.clearFlags;
            cellCam.backgroundColor = arena.Camera.backgroundColor;
            cellCam.nearClipPlane = arena.Camera.nearClipPlane;
            cellCam.farClipPlane = arena.Camera.farClipPlane;
            cellCam.fieldOfView = VisualAuditArena.FuyukiGameFovDeg;
            VisualAuditArena.ConfigureRealPostProcessing(cellCam, enabled: true);
            FrameCameraDirectly(arena, cellCam, focusWorld, zoom, focusHeight);
            return go;
        }

        internal static void FrameCameraDirectly(VisualAuditArena arena, Camera cam, Vector3 focusWorld, float zoom, float focusHeight)
        {
            Vector3 localFocus = focusWorld - arena.WorldOrigin;
            arena.FrameFuyukiCam(localFocus, zoom: zoom, yawDeg: 0f, focusHeight: focusHeight);
            cam.fieldOfView = arena.Camera.fieldOfView;
            cam.transform.SetPositionAndRotation(arena.Camera.transform.position, arena.Camera.transform.rotation);
        }

        internal static void RestoreArenaCameraTag(VisualAuditArena arena, GameObject cellCamGo)
        {
            if (cellCamGo != null)
            {
                cellCamGo.tag = "Untagged";
                Object.DestroyImmediate(cellCamGo);
            }
            if (arena?.Camera != null) arena.Camera.tag = "MainCamera";
        }

        internal static GameObject InstantiateHero(GameObject prefab, string fbxPath, Vector3 pos, Quaternion rot)
        {
            var go = Object.Instantiate(prefab, pos, rot);
            go.hideFlags = HideFlags.HideAndDontSave;
            var anim = go.GetComponent<Animation>() ?? go.AddComponent<Animation>();
            AnimationClip firstIdle = null;
            foreach (var asset in AssetDatabase.LoadAllAssetsAtPath(fbxPath))
            {
                if (asset is AnimationClip clip && !clip.name.StartsWith("__preview__") && anim[clip.name] == null)
                {
                    anim.AddClip(clip, clip.name);
                    if (firstIdle == null && (clip.name == "idle" || clip.name == "stand" || clip.name.IndexOf("idle", StringComparison.OrdinalIgnoreCase) >= 0))
                        firstIdle = clip;
                }
            }
            if (firstIdle != null)
            {
                var st = anim[firstIdle.name];
                st.wrapMode = WrapMode.Loop;
                anim.Play(firstIdle.name, PlayMode.StopAll);
                anim.Sample();
            }
            foreach (var smr in go.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                smr.updateWhenOffscreen = true;
            return go;
        }

        static void SampleHeroPose(GameObject go, string clipName, float timeSec)
        {
            var anim = go?.GetComponent<Animation>();
            if (anim == null || anim[clipName] == null) return;
            var st = anim[clipName];
            st.wrapMode = WrapMode.ClampForever;
            st.speed = 0f;
            st.time = Mathf.Clamp(timeSec, 0f, Mathf.Max(0f, st.length - 0.002f));
            anim.Play(clipName, PlayMode.StopAll);
            anim.Sample();
        }

        internal static UnitViews.Entry BuildEntry(GameObject go, GameObject prefab, Unit unit, UnitViews.IUnitLoadoutView view)
        {
            Transform hitLoc = null;
            foreach (var t in go.GetComponentsInChildren<Transform>(true))
            {
                if (t.name == "attach_hitloc" || t.name == "chest") { hitLoc = t; break; }
            }
            return new UnitViews.Entry
            {
                Transform = go.transform,
                HitLocation = hitLoc,
                Animation = go.GetComponent<Animation>(),
                Renderers = go.GetComponentsInChildren<Renderer>(true),
                ModelPrefab = prefab,
                Loadout = unit.Loadout,
                LoadoutView = view,
                CurrentUnit = unit,
                CurrentTimeScale = unit.TimeScale,
            };
        }

        internal static void SyncActorTransform(Transform tr, Simulation sim, Unit u, float floorY)
        {
            float x = u.Position.X * WorldScale.MetersPerUnit;
            float z = u.Position.Y * WorldScale.MetersPerUnit;
            float y = floorY + sim.UnitHeight(u) * WorldScale.MetersPerUnit;
            tr.position = new Vector3(x, y, z);
            if (u.Facing.LengthSquared() > 1e-4f)
                tr.rotation = Quaternion.LookRotation(new Vector3(u.Facing.X, 0f, u.Facing.Y), Vector3.up);
        }

        internal static void DispatchTickEvents(
            Simulation sim,
            long tick,
            UnitViews uv,
            UnitViews.Entry casterEntry,
            Unit caster,
            UnitViews.IUnitLoadoutView view,
            Action<SimEvent> onCue)
        {
            var events = sim.Events;
            for (int i = 0; i < events.Count; i++)
            {
                var ev = events[i];
                if (ev.Tick != tick || ev.UnitId != caster.Id) continue;

                switch (ev.Kind)
                {
                    case SimEventKind.CastStart:
                        view.OnCastStart(uv, casterEntry, caster, ev.AbilityIndex, hidden: false);
                        break;
                    case SimEventKind.CastExecute:
                        view.OnCastExecute(uv, casterEntry, caster, ev.AbilityIndex, hidden: false);
                        break;
                    case SimEventKind.DashHit:
                        view.OnDashHit(uv, casterEntry, caster, ev, own: true, hidden: false);
                        break;
                    case SimEventKind.AbilityCue:
                        view.OnAbilityCue(uv, casterEntry, caster, ev, own: true, hidden: false);
                        onCue?.Invoke(ev);
                        break;
                    case SimEventKind.Blink:
                        view.OnBlink(uv, casterEntry, caster, ev.Position, fromVisible: true, hidden: false);
                        break;
                }
                view.OnSimEvent(uv, casterEntry, caster, ev, own: true, hidden: false);
            }
        }

        internal static void StepEntryAnimation(UnitViews.Entry e, float unitDt)
        {
            if (e == null || e.Animation == null) return;
            if (e.ActionRemaining > 0f)
                e.ActionRemaining = Mathf.Max(0f, e.ActionRemaining - unitDt);

            string clip = e.Clip;
            if (string.IsNullOrEmpty(clip) || e.Animation[clip] == null)
            {
                clip = e.Animation["idle"] != null ? "idle" : (e.Animation["stand"] != null ? "stand" : null);
                if (clip == null) return;
                e.Clip = clip;
                e.ActionBaseRate = 1f;
            }
            var st = e.Animation[clip];
            float rate = e.ActionBaseRate;
            float next = st.time + unitDt * rate;
            float targetTime = st.wrapMode == WrapMode.Loop && st.length > 1e-4f
                ? next % st.length
                : Mathf.Clamp(next, 0f, Mathf.Max(0f, st.length - 0.001f));
            st.time = targetTime;
            if (e.Transform != null && st.clip != null)
                st.clip.SampleAnimation(e.Transform.gameObject, targetTime);
        }

        internal static void StepIdleOrStunAnimation(UnitViews.Entry e, Unit unit, float dt)
        {
            if (e?.Animation == null) return;
            string clip = unit.IsStunned && e.Animation["stun"] != null ? "stun"
                : (e.Animation["stand"] != null ? "stand" : (e.Animation["idle"] != null ? "idle" : null));
            if (clip == null) return;
            var st = e.Animation[clip];
            st.wrapMode = WrapMode.Loop;
            st.time = st.length > 1e-4f ? (st.time + dt) % st.length : 0f;
            e.Animation.Play(clip, PlayMode.StopAll);
            e.Animation.Sample();
        }

        internal static void StepUnitViewsTimedEffects(UnitViews uv, Simulation sim, float frameDt)
        {
            if (TimedEffectsField?.GetValue(uv) is System.Collections.IList list && list.Count > 0)
            {
                for (int i = list.Count - 1; i >= 0; i--)
                {
                    object item = list[i];
                    if (item == null) { list.RemoveAt(i); continue; }
                    var t = item.GetType();
                    var fx = (VfxPlayer.Effect)t.GetField("Effect").GetValue(item);
                    int clockId = (int)t.GetField("ClockUnitId").GetValue(item);
                    float rem = (float)t.GetField("Remaining").GetValue(item);
                    float baseMult = (float)t.GetField("BaseClockMultiplier").GetValue(item);
                    bool destroyImm = (bool)t.GetField("DestroyImmediate").GetValue(item);

                    if (fx != null && fx.IsAlive)
                        fx.ClockMultiplier = baseMult;
                    float scale = sim.GetUnit(clockId)?.TimeScale ?? 1f;
                    rem -= frameDt * scale;
                    t.GetField("Remaining").SetValue(item, rem);

                    if (fx == null || !fx.IsAlive) { list.RemoveAt(i); continue; }
                    if (rem <= 0f)
                    {
                        if (destroyImm) fx.Destroy();
                        else fx.Stop();
                        list.RemoveAt(i);
                    }
                }
            }

            if (FollowsField?.GetValue(uv) is System.Collections.IList followsList && followsList.Count > 0)
            {
                for (int i = followsList.Count - 1; i >= 0; i--)
                {
                    object item = followsList[i];
                    if (item == null) { followsList.RemoveAt(i); continue; }
                    var tup = ((VfxPlayer.Effect effect, Transform at, UnitViews.Entry entry, int ownerId))item;
                    if (tup.effect == null || !tup.effect.IsAlive || tup.at == null) { followsList.RemoveAt(i); continue; }
                    tup.effect.SetControlPoint(0, tup.at.position, tup.at.rotation);
                }
            }

            StepAfterimagesMethod?.Invoke(uv, new object[] { false, frameDt });
        }

        static void SyncProjectileVfx(Simulation sim, Unit caster, float floorY, Dictionary<int, VfxPlayer.Effect> projFx)
        {
            var seen = new HashSet<int>();
            var projectiles = sim.Projectiles;
            for (int i = 0; i < projectiles.Count; i++)
            {
                var p = projectiles[i];
                if (p.SourceId != caster.Id || p.SourceItem != ItemId.None) continue;
                if ((uint)p.AbilityIndex >= (uint)caster.Abilities.Count) continue;
                var visual = AbilityVisual.For(caster.Abilities[p.AbilityIndex], caster);
                if (visual == null || string.IsNullOrEmpty(visual.ProjectileEffect)) continue;

                seen.Add(p.Id);
                ComputeProjectilePose(p, visual, floorY, out var pos, out var rot);
                if (!projFx.TryGetValue(p.Id, out var fx) || fx == null || !fx.IsAlive)
                {
                    fx = VfxPlayer.Play(visual.ProjectileEffect, pos, rot);
                    if (fx != null)
                    {
                        if (visual.ProjectileScale > 0f && visual.ProjectileScale != 1f) fx.Scale = visual.ProjectileScale;
                        fx.BindClock(p.SourceId);
                    }
                    projFx[p.Id] = fx;
                }
                else
                {
                    fx.SetControlPoint(0, pos, rot);
                }
            }

            if (projFx.Count > seen.Count)
            {
                var dead = new List<int>();
                foreach (var kv in projFx)
                    if (!seen.Contains(kv.Key)) dead.Add(kv.Key);
                for (int i = 0; i < dead.Count; i++)
                {
                    projFx[dead[i]]?.Stop();
                    projFx.Remove(dead[i]);
                }
            }
        }

        static void DestroyProjectileVfx(Dictionary<int, VfxPlayer.Effect> projFx)
        {
            foreach (var kv in projFx) kv.Value?.Destroy();
            projFx.Clear();
        }

        internal static void DrawActiveProjectiles(Simulation sim, Unit caster, float floorY, Camera cam = null)
        {
            var projectiles = sim.Projectiles;
            for (int i = 0; i < projectiles.Count; i++)
            {
                var p = projectiles[i];
                if (p.SourceId != caster.Id || p.SourceItem != ItemId.None) continue;
                if ((uint)p.AbilityIndex >= (uint)caster.Abilities.Count) continue;
                var ab = caster.Abilities[p.AbilityIndex];
                var visual = AbilityVisual.For(ab, caster);
                if (visual?.DrawProjectile == null && visual?.DrawProjectileState == null) continue;
                ComputeProjectilePose(p, visual, floorY, out var pos, out var rot);
                if (cam != null)
                {
                    if (ab is RyougiShikiF)
                        RyougiShikiVfxEngine.DrawBoomerangKnifeProjectile(pos, rot, p.Elapsed, cam, returning: p.Variant == RyougiShikiF.VariantReturning);
                    else
                        RyougiShikiVfxEngine.DrawKnifeProjectile(pos, rot, p.Elapsed, scarletAccent: ab is RyougiShikiR || ab is RyougiShikiE || p.Ricocheted, cam);
                }
                else
                {
                    if (visual.DrawProjectileState != null) visual.DrawProjectileState(pos, rot, p);
                    else visual.DrawProjectile(pos, rot, p.Elapsed);
                }
            }
        }

        static void ComputeProjectilePose(Projectile p, AbilityVisual visual, float floorY, out Vector3 pos, out Quaternion rot)
        {
            float heightMeters = (visual?.ProjectileHeight ?? 0f) * WorldScale.MetersPerUnit;
            pos = new Vector3(p.Position.X * WorldScale.MetersPerUnit, floorY + heightMeters, p.Position.Y * WorldScale.MetersPerUnit);
            var dir = new Vector3(p.Direction.X, 0f, p.Direction.Y);
            rot = dir.sqrMagnitude > 1e-6f ? Quaternion.LookRotation(dir, Vector3.up) : Quaternion.identity;
        }

        internal static int FindAbilityIndex<T>(Unit unit) where T : Ability
        {
            for (int i = 0; i < unit.Abilities.Count; i++)
                if (unit.Abilities[i] is T) return i;
            return -1;
        }

        internal static Texture2D CreateDarkSheet(int width, int height)
        {
            var tex = new Texture2D(width, height, TextureFormat.RGB24, false) { hideFlags = HideFlags.HideAndDontSave };
            var px = new Color32[width * height];
            var bg = new Color32(18, 20, 24, 255);
            for (int i = 0; i < px.Length; i++) px[i] = bg;
            tex.SetPixels32(px);
            return tex;
        }

        internal static void RenderCameraIntoSheet(Camera cam, Texture2D sheet, int cellIndex, int cellW, int cellH, int cols, int rows, int gap)
        {
            var rt = new RenderTexture(cellW, cellH, 24, RenderTextureFormat.ARGB32) { hideFlags = HideFlags.HideAndDontSave };
            var cellTex = new Texture2D(cellW, cellH, TextureFormat.RGB24, false) { hideFlags = HideFlags.HideAndDontSave };
            var prevTarget = cam.targetTexture;
            var prevActive = RenderTexture.active;
            try
            {
                cam.targetTexture = rt;
                cam.Render();
                RenderTexture.active = rt;
                cellTex.ReadPixels(new Rect(0, 0, cellW, cellH), 0, 0);
                cellTex.Apply(false);

                int col = cellIndex % cols;
                int row = cellIndex / cols;
                int dstX = col * (cellW + gap);
                int dstY = (rows - 1 - row) * (cellH + gap);
                sheet.SetPixels(dstX, dstY, cellW, cellH, cellTex.GetPixels());
            }
            finally
            {
                RenderTexture.active = prevActive;
                cam.targetTexture = prevTarget;
                Object.DestroyImmediate(rt);
                Object.DestroyImmediate(cellTex);
            }
        }

        internal static void RenderCameraToPng(Camera cam, string outputPath, int width, int height)
        {
            string dir = Path.GetDirectoryName(outputPath);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            var rt = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32) { hideFlags = HideFlags.HideAndDontSave };
            var tex = new Texture2D(width, height, TextureFormat.RGB24, false) { hideFlags = HideFlags.HideAndDontSave };
            var prevTarget = cam.targetTexture;
            var prevActive = RenderTexture.active;
            try
            {
                cam.targetTexture = rt;
                cam.Render();
                RenderTexture.active = rt;
                tex.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                tex.Apply(false);
                File.WriteAllBytes(outputPath, tex.EncodeToPNG());
            }
            finally
            {
                RenderTexture.active = prevActive;
                cam.targetTexture = prevTarget;
                Object.DestroyImmediate(rt);
                Object.DestroyImmediate(tex);
            }
        }

    }
}
