using System;
using System.IO;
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
    /// Live EditMode visual audit for the remaining Ryougi Shiki kit VFX (<c>E</c>, <c>D</c>, <c>F</c>, <c>T</c>, <c>AA</c>):
    /// produces compact 2x2 day &amp; night close-framed sheets plus a 15m gameplay-zoom HD peak sheet, and verifies clean
    /// +0.45s fade-out (<c>vfx=False</c>).
    /// </summary>
    public static class RyougiShikiKitVfxAudit
    {
        enum KitBeat
        {
            E_ThrowBackhop,
            E_HitAndDrop,
            D_VaultAndDrop,
            D_Land,
            F_TurnApex,
            F_ReturnHit,
            T_TossAndPlunge,
            T_Land,
            Tail_E_045,
        }

        public static string RenderKit(string outDir)
        {
            Directory.CreateDirectory(outDir);
            VisualAuditArena.EnsureHeroDataLoaded();

            var ryougiPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(RyougiShikiVfxAudit.RyougiFbxPath);
            if (ryougiPrefab == null) return $"ERR: Prefab not found at {RyougiShikiVfxAudit.RyougiFbxPath}";
            var victimPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(RyougiShikiVfxAudit.VictimFbxPath) ?? ryougiPrefab;

            var sb = new StringBuilder();
            int zSlot = 0;

            var group1 = new[] { KitBeat.E_ThrowBackhop, KitBeat.E_HitAndDrop, KitBeat.D_VaultAndDrop, KitBeat.D_Land };
            var group2 = new[] { KitBeat.F_TurnApex, KitBeat.F_ReturnHit, KitBeat.T_TossAndPlunge, KitBeat.T_Land };
            var hdPeaks = new[] { KitBeat.E_HitAndDrop, KitBeat.D_VaultAndDrop, KitBeat.F_ReturnHit, KitBeat.T_Land };

            try
            {
                using (var dayArena = VisualAuditArena.Create(VisualArenaSurface.SplitAsphaltAndTile, nightShare: 0f))
                {
                    CaptureStrip(dayArena, ryougiPrefab, victimPrefab, group1,
                        Path.Combine(outDir, "strip_ed_day.png"), cellW: 640, cellH: 420, zoom: 0.56f, ref zSlot, sb, "Day");

                    CaptureStrip(dayArena, ryougiPrefab, victimPrefab, group2,
                        Path.Combine(outDir, "strip_ftaa_day.png"), cellW: 640, cellH: 420, zoom: 0.56f, ref zSlot, sb, "Day");

                    CaptureStrip(dayArena, ryougiPrefab, victimPrefab, hdPeaks,
                        Path.Combine(outDir, "hd_kit_15m.png"), cellW: 640, cellH: 380, zoom: 0.85f, ref zSlot, sb, "Hd15m");

                    // Verify clean fade-out at +0.45s
                    CaptureBeatIntoTarget(dayArena, ryougiPrefab, victimPrefab, KitBeat.Tail_E_045, zoom: 0.56f, ref zSlot,
                        onRender: _ => { }, sb, "FadeCheck");
                }

                using (var nightArena = VisualAuditArena.Create(VisualArenaSurface.DarkAsphalt, nightShare: 1f))
                {
                    CaptureStrip(nightArena, ryougiPrefab, victimPrefab, group1,
                        Path.Combine(outDir, "strip_ed_night.png"), cellW: 640, cellH: 420, zoom: 0.56f, ref zSlot, sb, "Night");

                    CaptureStrip(nightArena, ryougiPrefab, victimPrefab, group2,
                        Path.Combine(outDir, "strip_ftaa_night.png"), cellW: 640, cellH: 420, zoom: 0.56f, ref zSlot, sb, "Night");
                }
            }
            finally
            {
                RyougiShikiVfxAudit.ClearChromaticSever();
            }

            sb.AppendLine($"Saved 5 kit audit PNGs to: {outDir}");
            return sb.ToString();
        }

        static void CaptureStrip(
            VisualAuditArena arena,
            GameObject ryougiPrefab,
            GameObject victimPrefab,
            KitBeat[] beats,
            string outPath,
            int cellW,
            int cellH,
            float zoom,
            ref int zSlot,
            StringBuilder sb,
            string prefix)
        {
            const int cols = 2, rows = 2, gap = 2;
            var sheet = RyougiShikiVfxAudit.CreateDarkSheet(cols * cellW + gap, rows * cellH + gap);
            try
            {
                for (int i = 0; i < beats.Length; i++)
                {
                    CaptureBeatIntoTarget(arena, ryougiPrefab, victimPrefab, beats[i], zoom, ref zSlot,
                        onRender: cam => RyougiShikiVfxAudit.RenderCameraIntoSheet(cam, sheet, i, cellW, cellH, cols, rows, gap),
                        sb, prefix);
                }
                sheet.Apply(false);
                File.WriteAllBytes(outPath, sheet.EncodeToPNG());
            }
            finally
            {
                Object.DestroyImmediate(sheet);
            }
        }

        static void CaptureBeatIntoTarget(
            VisualAuditArena arena,
            GameObject ryougiPrefab,
            GameObject victimPrefab,
            KitBeat beat,
            float zoom,
            ref int zSlot,
            Action<Camera> onRender,
            StringBuilder sb,
            string prefix)
        {
            float zShift = zSlot++ * RyougiShikiVfxAudit.CellZStrideMeters;
            var arenaRoot = arena.Camera.transform.parent;
            Vector3 baseWorld = RyougiShikiVfxAudit.PositionArenaSlot(arena, arenaRoot, zShift);
            Vec2 simBase = new Vec2(arena.SimOrigin.X, arena.SimOrigin.Y + zShift / WorldScale.MetersPerUnit);

            var uvGo = new GameObject("_RyougiKitAuditUv") { hideFlags = HideFlags.HideAndDontSave };
            var vfxGo = new GameObject("_RyougiKitAuditVfx") { hideFlags = HideFlags.HideAndDontSave };
            var heroGo = RyougiShikiVfxAudit.InstantiateHero(ryougiPrefab, RyougiShikiVfxAudit.RyougiFbxPath, baseWorld, Quaternion.LookRotation(Vector3.right, Vector3.up));
            var victimGo = RyougiShikiVfxAudit.InstantiateHero(victimPrefab, RyougiShikiVfxAudit.VictimFbxPath, baseWorld, Quaternion.LookRotation(Vector3.left, Vector3.up));

            var uv = uvGo.AddComponent<UnitViews>();
            var player = vfxGo.AddComponent<VfxPlayer>();
            var loadoutView = new RyougiShikiLoadoutView();

            var stepCamGo = RyougiShikiVfxAudit.CreateCellCamera(arena, baseWorld, zoom, focusHeight: 0.90f, out var stepCam);
            var prevPlayer = VfxPlayer.EditorBeginSession(player, stepCam);
            var prevClock = VfxPlayer.UnitClockResolver;

            try
            {
                var sim = new Simulation();
                Vec2 cStart, tStart;
                switch (beat)
                {
                    case KitBeat.D_VaultAndDrop:
                    case KitBeat.D_Land:
                        cStart = simBase + new Vec2(-40f, 0f);
                        tStart = simBase + new Vec2(+190f, 0f);
                        break;
                    case KitBeat.F_TurnApex:
                    case KitBeat.F_ReturnHit:
                        cStart = simBase + new Vec2(-220f, 0f);
                        tStart = simBase + new Vec2(+240f, 0f);
                        break;
                    case KitBeat.T_TossAndPlunge:
                    case KitBeat.T_Land:
                        cStart = simBase + new Vec2(+80f, 0f);
                        tStart = simBase + new Vec2(+240f, 0f);
                        break;
                    default:
                        cStart = simBase + new Vec2(-50f, 0f);
                        tStart = simBase + new Vec2(+290f, 0f);
                        break;
                }

                var caster = sim.Spawn(0, cStart, 2000f, 360f, Loadouts.RyougiShiki);
                var target = sim.Spawn(1, tStart, 50000f, 340f, Loadouts.Bruno);
                VfxPlayer.UnitClockResolver = id => sim.GetUnit(id)?.TimeScale ?? 1f;

                var casterEntry = RyougiShikiVfxAudit.BuildEntry(heroGo, ryougiPrefab, caster, loadoutView);
                var victimEntry = RyougiShikiVfxAudit.BuildEntry(victimGo, victimPrefab, target, null);
                uv.entries.Add(casterEntry);
                uv.entries.Add(victimEntry);

                RyougiShikiVfxAudit.SyncActorTransform(heroGo.transform, sim, caster, baseWorld.y);
                RyougiShikiVfxAudit.SyncActorTransform(victimGo.transform, sim, target, baseWorld.y);
                loadoutView.MarkSeen(sim, caster, casterEntry, resetActive: true);

                switch (beat)
                {
                    case KitBeat.E_ThrowBackhop:
                    case KitBeat.E_HitAndDrop:
                    case KitBeat.Tail_E_045:
                        sim.Apply(caster, Order.Cast(RyougiShikiVfxAudit.FindAbilityIndex<RyougiShikiE>(caster), target.Position));
                        break;
                    case KitBeat.D_VaultAndDrop:
                    case KitBeat.D_Land:
                        sim.Apply(caster, Order.CastOn(RyougiShikiVfxAudit.FindAbilityIndex<RyougiShikiD>(caster), target.Id, target.Position));
                        break;
                    case KitBeat.F_TurnApex:
                    case KitBeat.F_ReturnHit:
                        sim.Apply(caster, Order.Cast(RyougiShikiVfxAudit.FindAbilityIndex<RyougiShikiF>(caster), target.Position));
                        break;
                    case KitBeat.T_TossAndPlunge:
                    case KitBeat.T_Land:
                        sim.Apply(caster, Order.Cast(RyougiShikiVfxAudit.FindAbilityIndex<RyougiShikiT>(caster), caster.Position));
                        break;
                }
                RyougiShikiVfxAudit.DispatchTickEvents(sim, sim.Tick, uv, casterEntry, caster, loadoutView, onCue: null);

                // T is instant-cast (CastTime == 0), so TToss fires during sim.Apply at t=0 before the step loop.
                float triggerAt = beat == KitBeat.T_TossAndPlunge ? 0f : -1f;
                float delayTarget = beat switch
                {
                    KitBeat.E_ThrowBackhop => 0.085f,
                    KitBeat.E_HitAndDrop => 0.065f,
                    KitBeat.Tail_E_045 => 0.45f,
                    KitBeat.D_VaultAndDrop => 0.065f,
                    KitBeat.D_Land => 0.060f,
                    KitBeat.F_TurnApex => 0.065f,
                    KitBeat.F_ReturnHit => 0.065f,
                    KitBeat.T_TossAndPlunge => 0.96f, // Late plunge phase with red locked vertical spear + ground reticle!
                    KitBeat.T_Land => 0.050f,
                    _ => 0.060f,
                };
                float elapsed = 0f;
                Vector3 focusOverride = Vector3.zero;
                bool hasFocusOverride = false;

                for (int tick = 0; tick < 200; tick++)
                {
                    Vec2 prevCasterPos = caster.Position;
                    sim.Step();
                    elapsed += RyougiShikiVfxAudit.SimDt;
                    long tk = sim.Tick;

                    RyougiShikiVfxAudit.SyncActorTransform(heroGo.transform, sim, caster, baseWorld.y);
                    RyougiShikiVfxAudit.SyncActorTransform(victimGo.transform, sim, target, baseWorld.y);

                    var events = sim.Events;
                    for (int ei = 0; ei < events.Count; ei++)
                    {
                        var ev = events[ei];
                        if (ev.Tick != tk || ev.UnitId != caster.Id || ev.Kind != SimEventKind.AbilityCue) continue;
                        if (beat == KitBeat.E_ThrowBackhop && ev.SecondaryId == RyougiShikiCues.EThrow && triggerAt < 0f)
                            triggerAt = elapsed;
                        else if ((beat == KitBeat.E_HitAndDrop || beat == KitBeat.Tail_E_045) && ev.SecondaryId == RyougiShikiCues.EHit && triggerAt < 0f)
                            triggerAt = elapsed;
                        else if (beat == KitBeat.D_VaultAndDrop && ev.SecondaryId == RyougiShikiCues.DKnifeDrop && triggerAt < 0f)
                            triggerAt = elapsed;
                        else if (beat == KitBeat.D_Land && ev.SecondaryId == RyougiShikiCues.DLand && triggerAt < 0f)
                            triggerAt = elapsed;
                        else if (beat == KitBeat.F_TurnApex && ev.SecondaryId == RyougiShikiCues.FTurn && triggerAt < 0f)
                        {
                            triggerAt = elapsed;
                            focusOverride = new Vector3(ev.Position.X * WorldScale.MetersPerUnit, baseWorld.y, ev.Position.Y * WorldScale.MetersPerUnit);
                            hasFocusOverride = true;
                        }
                        else if (beat == KitBeat.F_ReturnHit && ev.SecondaryId == RyougiShikiCues.FHitReturn && triggerAt < 0f)
                            triggerAt = elapsed;
                        else if (beat == KitBeat.T_TossAndPlunge && ev.SecondaryId == RyougiShikiCues.TToss && triggerAt < 0f)
                            triggerAt = elapsed;
                        else if (beat == KitBeat.T_Land && ev.SecondaryId == RyougiShikiCues.TLand && triggerAt < 0f)
                            triggerAt = elapsed;
                    }

                    RyougiShikiVfxAudit.DispatchTickEvents(sim, tk, uv, casterEntry, caster, loadoutView, onCue: null);

                    float speed = Vec2.Distance(caster.Position, prevCasterPos) / RyougiShikiVfxAudit.SimDt;
                    float unitDt = RyougiShikiVfxAudit.SimDt * Mathf.Max(0f, caster.TimeScale);
                    casterEntry.CurrentUnit = caster;
                    casterEntry.CurrentTimeScale = caster.TimeScale;
                    victimEntry.CurrentUnit = target;
                    victimEntry.CurrentTimeScale = target.TimeScale;

                    loadoutView.StepHeroView(uv, casterEntry, 0, sim, caster,
                        hidden: false, ownHeroUnit: true, ownUnit: caster, unitSpeed: speed);
                    RyougiShikiVfxAudit.StepEntryAnimation(casterEntry, unitDt);
                    RyougiShikiVfxAudit.StepIdleOrStunAnimation(victimEntry, target, RyougiShikiVfxAudit.SimDt);
                    RyougiShikiVfxAudit.StepUnitViewsTimedEffects(uv, sim, unitDt);
                    player.EditorStep(unitDt);

                    bool ready = triggerAt >= 0f && (elapsed - triggerAt) + RyougiShikiVfxAudit.SimDt * 0.5f >= delayTarget;
                    if (!ready)
                    {
                        Vector3 mid = (heroGo.transform.position + victimGo.transform.position) * 0.5f;
                        mid.y = baseWorld.y;
                        RyougiShikiVfxAudit.FrameCameraDirectly(arena, stepCam, mid, zoom, focusHeight: 0.90f);
                        loadoutView.OnLateUpdate(uv, casterEntry, 0);
                        continue;
                    }

                    Vector3 focusWorld = hasFocusOverride
                        ? Vector3.Lerp(focusOverride, victimGo.transform.position, 0.25f)
                        : beat switch
                        {
                            KitBeat.E_HitAndDrop or KitBeat.F_ReturnHit => victimGo.transform.position,
                            KitBeat.T_TossAndPlunge or KitBeat.T_Land => heroGo.transform.position + Vector3.up * 0.9f,
                            KitBeat.D_VaultAndDrop => Vector3.Lerp(heroGo.transform.position, victimGo.transform.position, 0.55f),
                            KitBeat.D_Land => Vector3.Lerp(heroGo.transform.position, victimGo.transform.position, 0.35f),
                            _ => Vector3.Lerp(heroGo.transform.position, victimGo.transform.position, 0.35f),
                        };
                    focusWorld.y = baseWorld.y;

                    RyougiShikiVfxAudit.RestoreArenaCameraTag(arena, stepCamGo);
                    stepCamGo = null;
                    var cellCamGo = RyougiShikiVfxAudit.CreateCellCamera(arena, focusWorld, zoom,
                        focusHeight: beat == KitBeat.T_TossAndPlunge ? 1.45f : 0.95f, out var cellCam);
                    player.EditorOverrideCamera = cellCam;
                    try
                    {
                        loadoutView.OnLateUpdate(uv, casterEntry, 0);
                        RyougiShikiVfxAudit.DrawActiveProjectiles(sim, caster, baseWorld.y, cellCam);
                        onRender(cellCam);
                        sb.AppendLine($"[{prefix}_{beat}] tick={tk} t={elapsed:0.00}s vfx={VfxPlayer.HasActiveEffects} knives={RyougiShikiD.Of(caster)?.Knives.Count ?? 0}");
                    }
                    finally
                    {
                        RyougiShikiVfxAudit.RestoreArenaCameraTag(arena, cellCamGo);
                    }
                    break;
                }
            }
            finally
            {
                loadoutView.Cleanup(uv, uv.entries.Count > 0 ? uv.entries[0] : null, 0, dropTimed: true);
                player.EditorClearEffects();
                RyougiShikiVfxAudit.ClearChromaticSever();
                VfxPlayer.UnitClockResolver = prevClock;
                VfxPlayer.EditorEndSession(prevPlayer);
                if (stepCamGo != null) RyougiShikiVfxAudit.RestoreArenaCameraTag(arena, stepCamGo);
                Object.DestroyImmediate(vfxGo);
                Object.DestroyImmediate(heroGo);
                Object.DestroyImmediate(victimGo);
                Object.DestroyImmediate(uvGo);
            }
        }
    }
}
