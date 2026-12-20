using System.Collections.Generic;
using Fbt.Core;
using UnityEngine;

namespace Fbt.View
{
    public sealed partial class UnitViews
    {
        const string BrunoZipperOpenSfx = "Bruno/Sfx/S_5bct_zipper1";
        const string BrunoZipperEnterSfx = "Bruno/Sfx/S_5bct_zipper2";
        const string BrunoZipperExitSfx = "Bruno/Sfx/S_5bct_zipper3";
        const string BrunoGroundHitSfx = "Bruno/Sfx/S_groundHit";
        const string BrunoStandAppearSfx = "Bruno/Sfx/S_std_appear";
        const string BrunoStandDisappearSfx = "Bruno/Sfx/S_std_disappear";
        const string BrunoSkillVoice1 = "Bruno/Voice/Combat/S_PL_skill_01";
        const string BrunoSkillVoice2 = "Bruno/Voice/Combat/S_PL_skill_02";
        const string BrunoEvadeVoice1 = "Bruno/Voice/Combat/S_PL_evade_01";

        static readonly Color BrunoExitGold = new Color(1.00f, 0.84f, 0.30f, 0.96f);
        static readonly Color BrunoExitSapphire = new Color(0.28f, 0.68f, 1.00f, 0.92f);
        static readonly Color BrunoSecondaryRing = new Color(0.24f, 0.56f, 0.96f, 0.48f);
        static readonly Color BrunoAttackHintRing = new Color(0.98f, 0.82f, 0.30f, 0.72f);
        static readonly Color BrunoAttackCooldownRing = new Color(0.45f, 0.52f, 0.65f, 0.32f);
        static readonly Color BrunoWallPreviewCol = new Color(1.00f, 0.84f, 0.32f, 0.90f);
        static readonly Color BrunoGroundPreviewCol = new Color(0.32f, 0.72f, 1.00f, 0.85f);
        static readonly Color BrunoUnlinkedCrossOuter = new Color(0.98f, 0.22f, 0.24f, 0.96f);
        static readonly Color BrunoUnlinkedCrossInner = new Color(1.00f, 0.52f, 0.46f, 0.96f);

        static Material brunoIndicatorLineMat;

        static Material GetBrunoIndicatorMaterial()
        {
            if (brunoIndicatorLineMat != null) return brunoIndicatorLineMat;
            var sh = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Sprites/Default");
            brunoIndicatorLineMat = new Material(sh) { name = "BrunoZipperIndicatorMat", hideFlags = HideFlags.DontSave };
            brunoIndicatorLineMat.SetColor("_BaseColor", Color.white);
            if (brunoIndicatorLineMat.HasProperty("_Surface")) brunoIndicatorLineMat.SetFloat("_Surface", 1f);
            if (brunoIndicatorLineMat.HasProperty("_Blend")) brunoIndicatorLineMat.SetFloat("_Blend", 0f);
            if (brunoIndicatorLineMat.HasProperty("_SrcBlend")) brunoIndicatorLineMat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            if (brunoIndicatorLineMat.HasProperty("_DstBlend")) brunoIndicatorLineMat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            if (brunoIndicatorLineMat.HasProperty("_ZWrite")) brunoIndicatorLineMat.SetFloat("_ZWrite", 0f);
            brunoIndicatorLineMat.renderQueue = 3110;
            return brunoIndicatorLineMat;
        }

        static void DisposeSharedBrunoAssets()
        {
            DestroyRuntimeObj(ref brunoIndicatorLineMat);
            DisposeSharedBrunoBarrierAssets();
            DisposeSharedBrunoGangPool();
            s_brunoCircleCache.Clear();
            s_activeOverlayFrame = null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetBrunoOverlayStatics()
        {
            s_brunoCircleCache.Clear();
            s_activeOverlayFrame = null;
        }

        sealed class BrunoPortalVisual
        {
            public int PortalId;
            public BrunoZipperVfx.ZipperHandle Handle;
            public Vector3 CenterWorld;
            public Vector3 NormalWorld;
            public bool IsWall;
        }

        sealed partial class BrunoLoadoutView : IUnitLoadoutView
        {
            public BrunoZipperVfx ZipperVfx;
            public BrunoKatakanaVfx KatakanaVfx;
            public readonly List<BrunoPortalVisual> Portals = new List<BrunoPortalVisual>(4);

            public GameObject OverlayRoot;
            public LineRenderer SelectedRing;
            public LineRenderer SelectedInnerRing;
            public LineRenderer SelectedBeacon;
            public readonly LineRenderer[] SecondaryRings = new LineRenderer[BrunoD.MaxPortalsCap];
            public LineRenderer TravelArc;
            public LineRenderer SurfacePreviewLine;
            public readonly LineRenderer[] AttackHintRings = new LineRenderer[BrunoD.MaxPortalsCap];
            public LineRenderer AimStrikeRing;
            public LineRenderer AimReachRing;
            // Team-only red 'X' crosses above out-of-link-range (>2000 u) portals (plus placement preview cross).
            public readonly LineRenderer[] UnlinkedCrossA = new LineRenderer[BrunoD.MaxPortalsCap];
            public readonly LineRenderer[] UnlinkedCrossB = new LineRenderer[BrunoD.MaxPortalsCap];
            public LineRenderer PreviewCrossA, PreviewCrossB;
            readonly List<LineRenderer> activeOverlayLines = new List<LineRenderer>(32);
            readonly HashSet<LineRenderer> activeOverlayLineSet = new HashSet<LineRenderer>();
            readonly HashSet<LineRenderer> frameOverlayLineSet = new HashSet<LineRenderer>();

            public BrunoZipperPhase LastPhase;
            public float OverlayPhase;
            public float LastDiveSinkOffset;
            public Vector3 LastWallSlideOffset;
            public int AttackCycle;

            public bool SnapsTurn(Unit unit) =>
                BrunoW.Of(unit)?.Phase is BrunoWPhase.Riding or BrunoWPhase.Kicking || BrunoE.Of(unit)?.IsDashing == true;

            public bool TryResolveBasicAttackAnim(Unit unit, Animation anim, bool toggle, out string clip, out float rate, out float duration)
            {
                // Sync Bruno's 3 standing strikes (jab / snap-kick / cross) so peak extension hits dead-on at Simulation.HeroAttackPoint (0.35 s) with zero freeze!
                int step = AttackCycle % 3;
                AttackCycle = (AttackCycle + 1) % 3;
                string want = step == 0 ? "attack_1" : (step == 1 ? "attack_2" : "attack_3");
                float impactAt = step == 0 ? 0.145f : (step == 1 ? 0.205f : 0.450f);
                clip = ResolveClip(anim, want) ?? ResolveClip(anim, "attack_2") ?? ResolveClip(anim, "attack_1");
                if (clip == null) { rate = 1f; duration = 0.5f; return false; }
                float clipLen = anim[clip] != null ? anim[clip].length : 0.70f;
                rate = Mathf.Clamp(impactAt / Simulation.HeroAttackPoint, 0.44f, 1.45f);
                duration = Mathf.Clamp(clipLen / rate, 0.42f, 1.25f);
                return true;
            }

            public void EnsureVfx()
            {
                if (ZipperVfx == null) ZipperVfx = new BrunoZipperVfx();
                if (KatakanaVfx == null) KatakanaVfx = new BrunoKatakanaVfx();
            }

            public void EnsureOverlays()
            {
                if (OverlayRoot != null) return;
                OverlayRoot = new GameObject("BrunoZipperOverlays") { hideFlags = HideFlags.DontSave };
                SelectedRing = CreateBrunoLine(OverlayRoot.transform, "SelectedExitRing", 0.085f, loop: true);
                SelectedInnerRing = CreateBrunoLine(OverlayRoot.transform, "SelectedInnerRing", 0.055f, loop: true);
                SelectedBeacon = CreateBrunoLine(OverlayRoot.transform, "SelectedBeacon", 0.075f, loop: false);
                TravelArc = CreateBrunoLine(OverlayRoot.transform, "TravelArc", 0.070f, loop: false);
                SurfacePreviewLine = CreateBrunoLine(OverlayRoot.transform, "SurfacePreview", 0.080f, loop: false);
                AimStrikeRing = CreateBrunoLine(OverlayRoot.transform, "AimStrikeRing", 0.085f, loop: true);
                AimReachRing = CreateBrunoLine(OverlayRoot.transform, "AimReachRing", 0.045f, loop: true);
                PreviewCrossA = CreateBrunoLine(OverlayRoot.transform, "PreviewCrossA", 0.105f, loop: false);
                PreviewCrossB = CreateBrunoLine(OverlayRoot.transform, "PreviewCrossB", 0.105f, loop: false);
                for (int i = 0; i < BrunoD.MaxPortalsCap; i++)
                {
                    SecondaryRings[i] = CreateBrunoLine(OverlayRoot.transform, $"SecondaryExitRing{i}", 0.055f, loop: true);
                    AttackHintRings[i] = CreateBrunoLine(OverlayRoot.transform, $"AttackHint{i}", 0.055f, loop: true);
                    UnlinkedCrossA[i] = CreateBrunoLine(OverlayRoot.transform, $"UnlinkedCross{i}A", 0.115f, loop: false);
                    UnlinkedCrossB[i] = CreateBrunoLine(OverlayRoot.transform, $"UnlinkedCross{i}B", 0.115f, loop: false);
                }
                EnsureBrunoQOverlays();
                EnsureBrunoWOverlays();
                EnsureBrunoTOverlays();
                EnsureBrunoBarrierOverlays();
                EnsureBrunoTalentOverlays();
                HideAllOverlays();
            }

            public void BeginOverlayFrame()
            {
                frameOverlayLineSet.Clear();
                s_activeOverlayFrame = this;
            }

            public void MarkOverlayLineActive(LineRenderer lr)
            {
                frameOverlayLineSet.Add(lr);
                if (activeOverlayLineSet.Add(lr))
                    activeOverlayLines.Add(lr);
            }

            public void UnmarkOverlayLineFrame(LineRenderer lr)
            {
                frameOverlayLineSet.Remove(lr);
            }

            public void EndOverlayFrame()
            {
                if (s_activeOverlayFrame == this)
                    s_activeOverlayFrame = null;
                for (int i = activeOverlayLines.Count - 1; i >= 0; i--)
                {
                    var lr = activeOverlayLines[i];
                    if (lr == null)
                    {
                        activeOverlayLines.RemoveAt(i);
                        activeOverlayLineSet.Remove(lr);
                        continue;
                    }
                    if (!frameOverlayLineSet.Contains(lr))
                    {
                        if (lr.gameObject.activeSelf)
                            lr.gameObject.SetActive(false);
                        activeOverlayLineSet.Remove(lr);
                        activeOverlayLines.RemoveAt(i);
                    }
                }
                frameOverlayLineSet.Clear();
            }

            public void HideAllOverlays()
            {
                if (OverlayRoot == null || activeOverlayLines.Count == 0) return;
                for (int i = 0; i < activeOverlayLines.Count; i++)
                    SetLineActive(activeOverlayLines[i], false);
                activeOverlayLines.Clear();
                activeOverlayLineSet.Clear();
                frameOverlayLineSet.Clear();
                HideBrunoQOverlays();
                HideBrunoWOverlays();
                HideBrunoTOverlays();
                HideBrunoTalentOverlays();
            }

            public void GetCachedPortalPose(in BrunoZipperPortal portal, out Vector3 center, out Vector3 normal)
            {
                for (int i = 0; i < Portals.Count; i++)
                {
                    if (Portals[i].PortalId == portal.Id)
                    {
                        center = Portals[i].CenterWorld;
                        normal = Portals[i].NormalWorld;
                        return;
                    }
                }
                ResolvePortalWorldPose(portal, out center, out normal);
            }

            public void MarkSeen(Simulation drawnWorld, Unit unit, Entry e, bool resetActive)
            {
                MarkGangComboSeen(resetActive);
                MarkBrunoQSeen(resetActive);
                MarkBrunoWSeen(resetActive);
                MarkBrunoESeen(resetActive);
                MarkBrunoRSeen(resetActive);
                MarkBrunoTSeen(resetActive);
                MarkBrunoBarrierSeen(resetActive);
                MarkBrunoTalentsSeen(resetActive);
                if (resetActive)
                {
                    LastPhase = BrunoZipperPhase.None;
                    LastDiveSinkOffset = 0f;
                    LastWallSlideOffset = Vector3.zero;
                    AttackCycle = 0;
                    Portals.Clear();
                    ZipperVfx?.Clear();
                    KatakanaVfx?.Clear();
                    HideAllOverlays();
                }
            }

            public void Cleanup(UnitViews owner, Entry e, int entryIndex, bool dropTimed)
            {
                CleanupGangCombo();
                CleanupBrunoQ();
                CleanupBrunoW();
                CleanupBrunoE();
                CleanupBrunoR();
                CleanupBrunoT();
                CleanupBrunoBarrier();
                CleanupBrunoTalents();
                Portals.Clear();
                ZipperVfx?.Dispose();
                ZipperVfx = null;
                KatakanaVfx?.Dispose();
                KatakanaVfx = null;
                if (OverlayRoot != null)
                {
                    RemoveBrunoCircleCacheUnder(OverlayRoot.transform);
                    Destroy(OverlayRoot);
                    OverlayRoot = null;
                }
                activeOverlayLines.Clear();
                activeOverlayLineSet.Clear();
                frameOverlayLineSet.Clear();
                SelectedRing = SelectedInnerRing = SelectedBeacon = TravelArc = SurfacePreviewLine = AimStrikeRing = AimReachRing = null;
                PreviewCrossA = PreviewCrossB = null;
                System.Array.Clear(SecondaryRings, 0, SecondaryRings.Length);
                System.Array.Clear(AttackHintRings, 0, AttackHintRings.Length);
                System.Array.Clear(UnlinkedCrossA, 0, UnlinkedCrossA.Length);
                System.Array.Clear(UnlinkedCrossB, 0, UnlinkedCrossB.Length);
                LastPhase = BrunoZipperPhase.None;
                LastDiveSinkOffset = 0f;
                LastWallSlideOffset = Vector3.zero;
            }

            public void OnAbilityCue(UnitViews owner, Entry e, Unit unit, in SimEvent ev, bool own, bool hidden)
            {
                if (unit == null) return;
                var d = BrunoD.Of(unit);
                var standCtrl = BrunoStandController.Of(unit);
                int dIdx = d != null ? IndexOfAbility(unit, d) : -1;
                int sIdx = standCtrl != null ? IndexOfAbility(unit, standCtrl) : -1;

                if (ev.AbilityIndex == dIdx)
                {
                    BrunoD.UnpackCue(ev.SecondaryId, out int cue, out int portalId);
                    Vector3 worldPos = WorldScale.ToWorld(ev.Position);
                    bool posVisible = !hidden || owner.IsPointVisible(ev.Position);
                    bool usePortalCenter = cue != BrunoD.CueUppercutStart && cue != BrunoD.CueUppercutHit && cue != BrunoD.CueGrabReach
                        && cue != BrunoD.CueHiddenPlacementStart
                        && cue != BrunoD.CueHiddenItemCast && cue != BrunoD.CueZipperMarksDetonate;
                    if (usePortalCenter && d != null && d.TryGetPortalById(portalId, out var portal))
                        worldPos = ResolvePortalCenterWorld(portal);
                    EnsureVfx();

                    switch (cue)
                    {
                        case BrunoD.CueZipperOpened:
                            if (IsBrunoPortalCueVisible(owner, unit, d, portalId, ev.Position, posVisible))
                            {
                                owner.PlayPositionalSound(BrunoGroundHitSfx, worldPos, unit.TimeScale, unit.Id, volumeScale: 0.92f);
                                owner.PlayPositionalSound(BrunoZipperOpenSfx, worldPos, unit.TimeScale, unit.Id, volumeScale: 1.05f);
                                ZipperVfx.SpawnBurstSparks(worldPos, Vector3.up, Vector3.forward, 12, 1.05f);
                                KatakanaVfx.SpawnZipperCue(worldPos + Vector3.up * 0.25f, Vector3.forward, count: 2, scale: 0.95f);
                            }
                            if (!hidden)
                                owner.PlayPositionalSound((ev.Id & 1u) == 0u ? BrunoSkillVoice1 : BrunoSkillVoice2, e.Transform != null ? e.Transform.position : worldPos, unit.TimeScale, unit.Id, volumeScale: 0.78f);
                            break;
                        case BrunoD.CueZipperClosed:
                            if (IsBrunoPortalCueVisible(owner, unit, d, portalId, ev.Position, posVisible))
                            {
                                owner.PlayPositionalSound(BrunoZipperExitSfx, worldPos, unit.TimeScale, unit.Id, volumeScale: 0.72f);
                                ZipperVfx.SpawnBurstSparks(worldPos, Vector3.up, Vector3.forward, 7, 0.80f);
                            }
                            break;
                        case BrunoD.CueEnterStart:
                            if (posVisible)
                            {
                                owner.PlayPositionalSound(BrunoZipperEnterSfx, worldPos, unit.TimeScale, unit.Id, volumeScale: 1.05f);
                                ZipperVfx.SpawnBurstSparks(worldPos, Vector3.up, Vector3.forward, 10, 0.95f);
                            }
                            break;
                        case BrunoD.CueHiddenStart:
                            if (posVisible)
                            {
                                ZipperVfx.SpawnBurstSparks(worldPos, Vector3.up, Vector3.forward, 10, 0.85f);
                                KatakanaVfx.SpawnZipperCue(worldPos + Vector3.up * 0.15f, Vector3.forward, count: 1, scale: 0.82f);
                            }
                            break;
                        case BrunoD.CueExitStart:
                            if (posVisible)
                            {
                                owner.PlayPositionalSound(BrunoZipperExitSfx, worldPos, unit.TimeScale, unit.Id, volumeScale: 1.08f);
                                owner.PlayPositionalSound(BrunoEvadeVoice1, e.Transform != null ? e.Transform.position : worldPos, unit.TimeScale, unit.Id, volumeScale: 0.76f);
                                ZipperVfx.SpawnBurstSparks(worldPos, Vector3.up, Vector3.forward, 14, 1.15f);
                                KatakanaVfx.SpawnZipperCue(worldPos + Vector3.up * 0.35f, Vector3.forward, count: 2, scale: 1.02f);
                            }
                            break;
                        case BrunoD.CueUppercutStart:
                            if (posVisible)
                            {
                                owner.PlayPositionalSound(BrunoZipperOpenSfx, worldPos, unit.TimeScale, unit.Id, volumeScale: 1.10f);
                                owner.PlayPositionalSound(BrunoSkillVoice1, worldPos, unit.TimeScale, unit.Id, volumeScale: 0.85f);
                                ZipperVfx.SpawnBurstSparks(worldPos, Vector3.up, Vector3.forward, 14, 1.15f);
                            }
                            break;
                        case BrunoD.CueUppercutHit:
                            if (posVisible)
                            {
                                owner.PlayPositionalSound(BrunoGroundHitSfx, worldPos, unit.TimeScale, unit.Id, volumeScale: 1.18f);
                                owner.PlayPositionalSound(BrunoZipperExitSfx, worldPos, unit.TimeScale, unit.Id, volumeScale: 1.05f);
                                ZipperVfx.SpawnBurstSparks(worldPos + Vector3.up * 0.35f, Vector3.up, Vector3.forward, 22, 1.35f);
                                KatakanaVfx.SpawnZipperCue(worldPos + Vector3.up * 0.65f, Vector3.forward, count: 3, scale: 1.15f);
                                if (own) FollowCamera.Shake(3.0f, 0.14f);
                            }
                            break;
                        case BrunoD.CueGrabReach:
                            if (posVisible)
                            {
                                owner.PlayPositionalSound(BrunoZipperOpenSfx, worldPos, unit.TimeScale, unit.Id, volumeScale: 1.08f);
                                owner.PlayPositionalSound(BrunoSkillVoice2, worldPos, unit.TimeScale, unit.Id, volumeScale: 0.82f);
                                ZipperVfx.SpawnBurstSparks(worldPos, Vector3.up, Vector3.forward, 12, 1.05f);
                            }
                            break;
                        case BrunoD.CueGrabLatch:
                            if (posVisible)
                            {
                                owner.PlayPositionalSound(BrunoGroundHitSfx, worldPos, unit.TimeScale, unit.Id, volumeScale: 1.10f);
                                owner.PlayPositionalSound(BrunoZipperEnterSfx, worldPos, unit.TimeScale, unit.Id, volumeScale: 1.15f);
                                ZipperVfx.SpawnBurstSparks(worldPos + Vector3.up * 0.45f, Vector3.up, Vector3.forward, 18, 1.25f);
                                KatakanaVfx.SpawnZipperCue(worldPos + Vector3.up * 0.55f, Vector3.forward, count: 2, scale: 1.08f);
                                if (own) FollowCamera.Shake(2.4f, 0.12f);
                            }
                            break;
                        case BrunoD.CueGrabSubmerged:
                            if (posVisible)
                            {
                                owner.PlayPositionalSound(BrunoZipperEnterSfx, worldPos, unit.TimeScale, unit.Id, volumeScale: 1.0f);
                                ZipperVfx.SpawnBurstSparks(worldPos, Vector3.up, Vector3.forward, 16, 1.10f);
                            }
                            break;
                        case BrunoD.CueGrabEmerge:
                            if (posVisible)
                            {
                                owner.PlayPositionalSound(BrunoZipperExitSfx, worldPos, unit.TimeScale, unit.Id, volumeScale: 1.20f);
                                owner.PlayPositionalSound(BrunoGroundHitSfx, worldPos, unit.TimeScale, unit.Id, volumeScale: 1.05f);
                                ZipperVfx.SpawnBurstSparks(worldPos + Vector3.up * 0.25f, Vector3.up, Vector3.forward, 22, 1.32f);
                                KatakanaVfx.SpawnZipperCue(worldPos + Vector3.up * 0.50f, Vector3.forward, count: 3, scale: 1.12f);
                                if (own) FollowCamera.Shake(2.8f, 0.14f);
                            }
                            break;
                        case BrunoD.CueGrabWhiff:
                            if (posVisible)
                            {
                                owner.PlayPositionalSound(BrunoZipperExitSfx, worldPos, unit.TimeScale, unit.Id, volumeScale: 0.90f);
                                ZipperVfx.SpawnBurstSparks(worldPos, Vector3.up, Vector3.forward, 10, 0.90f);
                            }
                            break;
                        default:
                            OnBrunoTalentAbilityCue(owner, e, unit, d, cue, portalId, in ev, worldPos, own, posVisible);
                            break;
                    }
                }
                else if (ev.AbilityIndex == sIdx)
                {
                    Vector3 worldPos = WorldScale.ToWorld(ev.Position) + Vector3.up * 0.95f;
                    bool posVisible = !hidden || owner.IsPointVisible(ev.Position);
                    if (!posVisible) return;
                    EnsureVfx();
                    switch (ev.SecondaryId)
                    {
                        case BrunoStandController.CueSummon:
                            owner.PlayPositionalSound(BrunoStandAppearSfx, worldPos, unit.TimeScale, unit.Id, volumeScale: 0.95f);
                            KatakanaVfx.SpawnMenacingAura(worldPos - Vector3.up * 0.55f, radius: 0.72f, count: 2, scale: 0.78f);
                            break;
                        case BrunoStandController.CueDismiss:
                        case BrunoStandController.CueRecallAfterStun:
                            owner.PlayPositionalSound(BrunoStandDisappearSfx, worldPos, unit.TimeScale, unit.Id, volumeScale: 0.88f);
                            break;
                        case BrunoStandController.CueTeleportSync:
                            owner.PlayPositionalSound(BrunoStandAppearSfx, worldPos, unit.TimeScale, unit.Id, volumeScale: 0.68f);
                            break;
                        case BrunoStandController.CueAttackHit:
                            owner.PlayPositionalSound(BrunoGroundHitSfx, worldPos, unit.TimeScale, unit.Id, volumeScale: 0.58f);
                            break;
                    }
                }
                else if (!OnBrunoQAbilityCue(owner, e, unit, in ev, own, hidden)
                    && !OnBrunoWAbilityCue(owner, e, unit, in ev, own, hidden)
                    && !OnBrunoEAbilityCue(owner, e, unit, in ev, own, hidden)
                    && !OnBrunoRAbilityCue(owner, e, unit, in ev, own, hidden)
                    && !OnBrunoTAbilityCue(owner, e, unit, in ev, own, hidden)
                    && !OnBrunoBarrierAbilityCue(owner, e, unit, in ev, own, hidden))
                {
                    OnGangComboAbilityCue(owner, e, unit, in ev, own, hidden);
                }
            }

            public void OnLateUpdate(UnitViews owner, Entry e, int entryIndex)
            {
                if (e == null || e.Transform == null) return;
                if (LastDiveSinkOffset != 0f || LastWallSlideOffset.sqrMagnitude > 1e-6f)
                    e.Transform.position += Vector3.up * LastDiveSinkOffset + LastWallSlideOffset;

                // While Sticky Fingers pulls a grabbed enemy down into the exit zipper (D -> E), sink/slide the victim smoothly.
                var d = BrunoD.Of(e.CurrentUnit);
                if (d != null && d.Phase == BrunoZipperPhase.GrabPulling && d.GrabVictimId >= 0
                    && d.GrabVictimId < owner.entries.Count)
                {
                    var ve = owner.entries[d.GrabVictimId];
                    if (ve != null && ve.Transform != null && ve.CurrentUnit != null && ve.CurrentUnit.IsAlive)
                    {
                        float total = Mathf.Max(0.08f, d.GrabPullDuration);
                        float p = 1f - Mathf.Clamp01(d.PhaseRemaining / total);
                        float eased = p * p;
                        if (d.TryGetPortalById(d.SelectedExitZipperId, out var exitP) && exitP.IsWall)
                        {
                            var nrm = new Vector3(exitP.Normal.X, 0f, exitP.Normal.Y);
                            if (nrm.sqrMagnitude > 1e-4f)
                                ve.Transform.position -= nrm.normalized * (0.85f * eased);
                        }
                        else
                        {
                            ve.Transform.position += Vector3.up * (-1.30f * eased);
                        }
                    }
                }

                OnBrunoQLateUpdate(owner, e);
                OnBrunoELateUpdate(owner, e);
                OnBrunoRLateUpdate(owner, e);
                OnBrunoTLateUpdate(owner, e);
                OnBrunoTalentsLateUpdate(owner, e);
                OnGangComboLateUpdate(owner, e);
            }
        }

        sealed class BrunoStandLoadoutView : IUnitLoadoutView
        {
            public BrunoStandAction LastAction;
            public long LastSeenAttackTick = -1;
            public float HoverPhase;
            public float LastVerticalOffset;
            public float LastPitchDeg;
            public float LastForwardOffset;
            public int AttackCycle;
            public Transform RightForearmBone;
            public SkinnedMeshRenderer RightArmRenderer;

            public void MarkSeen(Simulation drawnWorld, Unit unit, Entry e, bool resetActive)
            {
                if (resetActive)
                {
                    LastAction = BrunoStandAction.Idle;
                    LastSeenAttackTick = e != null ? e.SeenAttackTick : -1;
                    HoverPhase = 0f;
                    LastVerticalOffset = 0f;
                    LastPitchDeg = 0f;
                    LastForwardOffset = 0f;
                    AttackCycle = 0;
                }
            }

            public void Cleanup(UnitViews owner, Entry e, int entryIndex, bool dropTimed)
            {
                if (RightArmRenderer != null) RightArmRenderer.enabled = true;
                RightArmRenderer = null;
                RightForearmBone = null;
                LastAction = BrunoStandAction.Idle;
                LastSeenAttackTick = -1;
                HoverPhase = 0f;
                LastVerticalOffset = 0f;
                LastPitchDeg = 0f;
                LastForwardOffset = 0f;
                AttackCycle = 0;
            }

            public bool SnapsTurn(Unit unit) => true;

            public bool TryResolveBasicAttackAnim(Unit unit, Animation anim, bool toggle, out string clip, out float rate, out float duration)
            {
                // Sync Sticky Fingers' 3 heavy Stand punches (straight / rising uppercut / overhead smash) to hit dead-on at Simulation.HeroAttackPoint (0.35 s)!
                int step = AttackCycle % 3;
                AttackCycle = (AttackCycle + 1) % 3;
                string want = step == 0 ? "attack_heavy" : (step == 1 ? "attack_2" : "attack_3");
                float impactAt = step == 0 ? 0.347f : (step == 1 ? 0.220f : 0.330f);
                clip = ResolveClip(anim, want) ?? ResolveClip(anim, "attack_heavy") ?? ResolveClip(anim, "attack_1");
                if (clip == null) { rate = 1f; duration = 0.65f; return false; }
                float clipLen = anim[clip] != null ? anim[clip].length : 0.80f;
                rate = Mathf.Clamp(impactAt / Simulation.HeroAttackPoint, 0.58f, 1.35f);
                duration = Mathf.Clamp(clipLen / rate, 0.45f, 1.15f);
                return true;
            }

            public void OnLateUpdate(UnitViews owner, Entry e, int entryIndex)
            {
                if (e == null || e.Transform == null || e.CurrentUnit == null || !e.CurrentUnit.IsAlive) return;
                float bob = 0.16f + 0.075f * Mathf.Sin(HoverPhase * 3.4f);
                var flatFwd = new Vector3(e.CurrentUnit.Facing.X, 0f, e.CurrentUnit.Facing.Y);
                if (flatFwd.sqrMagnitude > 1e-4f) flatFwd.Normalize();
                else flatFwd = Vector3.forward;

                e.Transform.position += Vector3.up * (bob + LastVerticalOffset) + flatFwd * LastForwardOffset;
                if (Mathf.Abs(LastPitchDeg) > 0.05f)
                    e.Transform.rotation = Quaternion.LookRotation(flatFwd, Vector3.up) * Quaternion.Euler(LastPitchDeg, 0f, 0f);
            }
        }

        static void ResolvePortalWorldPose(in BrunoZipperPortal portal, out Vector3 center, out Vector3 normal)
        {
            Vector3 surf = WorldScale.ToWorld(portal.SurfacePosition);
            if (!portal.IsWall)
            {
                surf.y = BrunoZipperVfx.SampleGroundConformed(surf.x, surf.z);
                center = surf;
                normal = Vector3.up;
                return;
            }

            Vector3 street = WorldScale.ToWorld(portal.Position);
            Vector3 fallbackNrm = new Vector3(portal.Normal.X, 0f, portal.Normal.Y);
            if (fallbackNrm.sqrMagnitude < 1e-5f) fallbackNrm = Vector3.forward;
            else fallbackNrm.Normalize();

            // Sample rendered 3D sidewalk/street height on the walkable side so brick sidewalks (+0.27m) never bury the bottom stop
            // and elevated building foundations never push the wall zipper up into second-floor balconies.
            float navGroundY = WorldScale.GroundY(street.x, street.z);
            float groundY = MapWorld.Current != null && MapWorld.Current.TrySampleVisualGroundY(street.x, street.z, navGroundY, out float visGroundY)
                ? visGroundY
                : navGroundY;

            // Validate and snap onto a real wide flat 3D exterior wall face (never sideways on poles/corners/jagged nav cells).
            if (MapWorld.Current != null)
            {
                if (MapWorld.Current.TryValidateFlatWallFace(surf, fallbackNrm, groundY, 0.42f, out var flatHit, out var flatN))
                {
                    float dx = flatHit.x - surf.x, dz = flatHit.z - surf.z;
                    if (dx * dx + dz * dz <= 1.6f * 1.6f)
                    {
                        normal = flatN;
                        center = new Vector3(flatHit.x, groundY + 1.12f, flatHit.z) + flatN * 0.065f;
                        return;
                    }
                }

                // Server nav-fallback normal can be jagged on 32 u grid corners: fan-probe from walkable street toward surf!
                Vector3 streetBase = new Vector3(street.x, groundY + 1.12f, street.z);
                Vector3 toSurf = new Vector3(surf.x - street.x, 0f, surf.z - street.z);
                Vector3 baseDir = toSurf.sqrMagnitude > 1e-4f ? toSurf.normalized : -fallbackNrm;
                float bestDistSq = float.PositiveInfinity;
                bool foundFan = false;
                Vector3 bestCenter = default, bestN = fallbackNrm;
                float[] fanDegs = { 0f, -25f, 25f, -50f, 50f, -75f, 75f };
                for (int i = 0; i < fanDegs.Length; i++)
                {
                    Vector3 dir = Quaternion.Euler(0f, fanDegs[i], 0f) * baseDir;
                    Vector3 start = streetBase - dir * 0.65f;
                    var ray = new Ray(start, dir);
                    if (!MapWorld.Current.TryRayObstacle(ray, start, 3.6f, out var hit, out var hitN)) continue;
                    if (Mathf.Abs(hitN.y) >= 0.48f) continue;
                    Vector3 hN = new Vector3(hitN.x, 0f, hitN.z);
                    if (hN.sqrMagnitude < 1e-4f) continue;
                    hN.Normalize();
                    if (Vector3.Dot(hN, -dir) < 0.25f) continue;
                    if (!MapWorld.Current.TryValidateFlatWallFace(hit, hN, groundY, 0.40f, out var fh, out var fn)) continue;
                    float dSq = (fh.x - surf.x) * (fh.x - surf.x) + (fh.z - surf.z) * (fh.z - surf.z);
                    if (dSq < bestDistSq && dSq <= 2.2f * 2.2f)
                    {
                        bestDistSq = dSq;
                        bestN = fn;
                        bestCenter = new Vector3(fh.x, groundY + 1.12f, fh.z) + fn * 0.065f;
                        foundFan = true;
                    }
                }
                if (foundFan)
                {
                    normal = bestN;
                    center = bestCenter;
                    return;
                }

                // Narrow pillar/fence/corner fallback: snap onto the first front obstacle face from street toward surf so the zipper is never buried inside a mesh.
                var directRay = new Ray(streetBase - baseDir * 0.45f, baseDir);
                if (MapWorld.Current.TryRayObstacle(directRay, streetBase - baseDir * 0.45f, 3.2f, out var dHit, out var dN))
                {
                    Vector3 hN = new Vector3(dN.x, 0f, dN.z);
                    if (hN.sqrMagnitude > 1e-4f && Mathf.Abs(dN.y) < 0.65f)
                    {
                        hN.Normalize();
                        if (Vector3.Dot(hN, -baseDir) > 0.15f)
                        {
                            normal = hN;
                            center = new Vector3(dHit.x, groundY + 1.12f, dHit.z) + hN * 0.065f;
                            return;
                        }
                    }
                }
            }

            normal = fallbackNrm;
            center = new Vector3(surf.x, groundY + 1.12f, surf.z) + fallbackNrm * 0.065f;
        }

        static Vector3 ResolvePortalCenterWorld(in BrunoZipperPortal portal)
        {
            ResolvePortalWorldPose(portal, out var center, out _);
            return center;
        }

        static LineRenderer CreateBrunoLine(Transform parent, string name, float width, bool loop)
        {
            var go = new GameObject(name) { hideFlags = HideFlags.DontSave };
            go.transform.SetParent(parent, false);
            var lr = go.AddComponent<LineRenderer>();
            lr.useWorldSpace = true;
            lr.loop = loop;
            lr.widthMultiplier = width;
            lr.numCapVertices = 4;
            lr.numCornerVertices = 4;
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            lr.receiveShadows = false;
            lr.sharedMaterial = GetBrunoIndicatorMaterial();
            lr.positionCount = 0;
            go.SetActive(false);
            return lr;
        }

        static BrunoLoadoutView s_activeOverlayFrame;

        struct BrunoCircleCacheEntry
        {
            public Vector3 Center;
            public Vector3 Normal;
            public float Radius;
            public int Segs;
            public float RotAngle;
            public bool SampleVisualGround;
            public bool UsedGroundCache;
            public MapWorld MapWorld;
        }

        static readonly Dictionary<LineRenderer, BrunoCircleCacheEntry> s_brunoCircleCache = new Dictionary<LineRenderer, BrunoCircleCacheEntry>(32);
        static readonly List<LineRenderer> s_brunoCirclePruneBuf = new List<LineRenderer>(32);
        static Vector3[] s_brunoCirclePosBuf = new Vector3[64];

        static void RemoveBrunoCircleCacheUnder(Transform overlayRoot)
        {
            if (s_brunoCircleCache.Count == 0) return;
            s_brunoCirclePruneBuf.Clear();
            foreach (var key in s_brunoCircleCache.Keys)
            {
                if (key == null || (overlayRoot != null && key.transform.IsChildOf(overlayRoot)))
                    s_brunoCirclePruneBuf.Add(key);
            }
            for (int i = 0; i < s_brunoCirclePruneBuf.Count; i++)
                s_brunoCircleCache.Remove(s_brunoCirclePruneBuf[i]);
            s_brunoCirclePruneBuf.Clear();
        }

        static void SetLineActive(LineRenderer lr, bool active)
        {
            if (lr == null) return;
            if (active)
            {
                if (s_activeOverlayFrame != null)
                    s_activeOverlayFrame.MarkOverlayLineActive(lr);
                if (!lr.gameObject.activeSelf)
                    lr.gameObject.SetActive(true);
            }
            else
            {
                if (s_activeOverlayFrame != null)
                    s_activeOverlayFrame.UnmarkOverlayLineFrame(lr);
                if (lr.gameObject.activeSelf)
                    lr.gameObject.SetActive(false);
            }
        }

        static void SetLineColor(LineRenderer lr, Color start, Color end)
        {
            if (lr == null) return;
            lr.startColor = start;
            lr.endColor = end;
        }

        sealed class BrunoGroundRingCache
        {
            const int AngularBins = 32;
            public bool Valid;
            MapWorld cachedMapWorld;
            Vector2 centerXZ;
            float centerY;
            float r0, r1, r2;
            int bandCount;
            readonly float[] ring0Y = new float[AngularBins];
            readonly float[] ring1Y = new float[AngularBins];
            readonly float[] ring2Y = new float[AngularBins];

            public void Invalidate()
            {
                Valid = false;
                cachedMapWorld = null;
            }

            public void EnsureSampled(Vector3 center, float band0R, float band1R = 0f, float band2R = 0f, float moveEpsilon = 0.02f)
            {
                int bands = band2R > 0.01f ? 3 : (band1R > 0.01f ? 2 : 1);
                var mw = MapWorld.Current;
                float dx = center.x - centerXZ.x;
                float dz = center.z - centerXZ.y;
                if (Valid
                    && cachedMapWorld == mw
                    && bandCount == bands
                    && dx * dx + dz * dz <= moveEpsilon * moveEpsilon
                    && Mathf.Abs(r0 - band0R) <= 0.02f
                    && (bands < 2 || Mathf.Abs(r1 - band1R) <= 0.02f)
                    && (bands < 3 || Mathf.Abs(r2 - band2R) <= 0.02f))
                {
                    return;
                }

                cachedMapWorld = mw;
                centerXZ = new Vector2(center.x, center.z);
                r0 = band0R;
                r1 = band1R;
                r2 = band2R;
                bandCount = bands;
                centerY = BrunoZipperVfx.SampleGroundConformed(center.x, center.z);

                // Matches DrawBrunoCircle ground basis (normal = up): right = (-1,0,0), up = (0,0,1).
                const float step = Mathf.PI * 2f / AngularBins;
                for (int i = 0; i < AngularBins; i++)
                {
                    float a = i * step;
                    float xDir = -Mathf.Cos(a);
                    float zDir = Mathf.Sin(a);
                    ring0Y[i] = BrunoZipperVfx.SampleGroundConformed(center.x + xDir * band0R, center.z + zDir * band0R);
                    if (bands >= 2)
                        ring1Y[i] = BrunoZipperVfx.SampleGroundConformed(center.x + xDir * band1R, center.z + zDir * band1R);
                    if (bands >= 3)
                        ring2Y[i] = BrunoZipperVfx.SampleGroundConformed(center.x + xDir * band2R, center.z + zDir * band2R);
                }
                Valid = true;
            }

            public float SamplePolarY(float angle, float radius)
            {
                if (!Valid) return centerY;
                float u = Mathf.Repeat(angle / (Mathf.PI * 2f), 1f);
                float f = u * AngularBins;
                int i0 = (int)f;
                if (i0 >= AngularBins) i0 = 0;
                int i1 = i0 + 1;
                if (i1 >= AngularBins) i1 = 0;
                float frac = f - i0;

                float y0 = Mathf.Lerp(ring0Y[i0], ring0Y[i1], frac);
                if (bandCount == 1)
                {
                    if (radius >= r0 * 0.65f) return y0;
                    return Mathf.Lerp(centerY, y0, Mathf.Clamp01(radius / Mathf.Max(1e-4f, r0)));
                }

                if (radius <= r0)
                    return Mathf.Lerp(centerY, y0, Mathf.Clamp01(radius / Mathf.Max(1e-4f, r0)));

                float y1 = Mathf.Lerp(ring1Y[i0], ring1Y[i1], frac);
                if (bandCount == 2 || radius <= r1)
                {
                    float span01 = Mathf.Max(1e-4f, r1 - r0);
                    return Mathf.Lerp(y0, y1, Mathf.Clamp01((radius - r0) / span01));
                }

                float y2 = Mathf.Lerp(ring2Y[i0], ring2Y[i1], frac);
                float span12 = Mathf.Max(1e-4f, r2 - r1);
                return Mathf.Lerp(y1, y2, Mathf.Clamp01((radius - r1) / span12));
            }

            public float SampleWorldXZ(float worldX, float worldZ)
            {
                if (!Valid) return BrunoZipperVfx.SampleGroundConformed(worldX, worldZ);
                float dx = worldX - centerXZ.x;
                float dz = worldZ - centerXZ.y;
                float r = Mathf.Sqrt(dx * dx + dz * dz);
                if (r <= 1e-4f) return centerY;
                float ang = Mathf.Atan2(dz, -dx);
                return SamplePolarY(ang, r);
            }
        }

        static void DrawBrunoCircle(LineRenderer lr, Vector3 center, Vector3 normal, float radius, int segs, float rotAngle,
            bool sampleVisualGround = false, BrunoGroundRingCache groundCache = null)
        {
            if (lr == null || segs <= 0) return;
            bool useCachedGround = sampleVisualGround && groundCache != null && groundCache.Valid;
            var currentMap = MapWorld.Current;
            if (s_brunoCircleCache.TryGetValue(lr, out var prev)
                && lr.positionCount == segs
                && prev.Segs == segs
                && prev.SampleVisualGround == sampleVisualGround
                && prev.UsedGroundCache == useCachedGround
                && prev.MapWorld == currentMap
                && (prev.Center - center).sqrMagnitude <= 1e-6f
                && (prev.Normal - normal).sqrMagnitude <= 1e-6f
                && Mathf.Abs(prev.Radius - radius) <= 1e-4f
                && Mathf.Abs(prev.RotAngle - rotAngle) <= 1e-4f)
            {
                return;
            }

            if (lr.positionCount != segs) lr.positionCount = segs;
            if (s_brunoCirclePosBuf.Length < segs) s_brunoCirclePosBuf = new Vector3[segs];
            Vector3 n = normal.sqrMagnitude > 1e-5f ? normal.normalized : Vector3.up;
            Vector3 refAxis = Mathf.Abs(n.y) > 0.9f ? Vector3.forward : Vector3.up;
            Vector3 right = Vector3.Cross(refAxis, n).normalized;
            Vector3 up = Vector3.Cross(n, right).normalized;
            float step = Mathf.PI * 2f / segs;
            for (int i = 0; i < segs; i++)
            {
                float a = rotAngle + i * step;
                Vector3 pt = center + (right * Mathf.Cos(a) + up * Mathf.Sin(a)) * radius;
                if (n.y > 0.85f)
                {
                    pt.y = useCachedGround
                        ? groundCache.SampleWorldXZ(pt.x, pt.z) + 0.08f
                        : (sampleVisualGround
                            ? BrunoZipperVfx.SampleGroundConformed(pt.x, pt.z) + 0.08f
                            : Mathf.Max(WorldScale.GroundY(pt.x, pt.z), center.y - 0.08f) + 0.08f);
                }
                s_brunoCirclePosBuf[i] = pt;
            }
            lr.SetPositions(s_brunoCirclePosBuf);
            s_brunoCircleCache[lr] = new BrunoCircleCacheEntry
            {
                Center = center,
                Normal = normal,
                Radius = radius,
                Segs = segs,
                RotAngle = rotAngle,
                SampleVisualGround = sampleVisualGround,
                UsedGroundCache = useCachedGround,
                MapWorld = currentMap,
            };
        }

        static void DrawBrunoBeacon(LineRenderer lr, Vector3 portalCenter, bool isWall, Vector3 normal, float bobPhase)
        {
            if (lr == null) return;
            if (lr.positionCount != 5) lr.positionCount = 5;
            float bob = Mathf.Sin(bobPhase * 5.2f) * 0.16f;
            Vector3 apex = isWall
                ? portalCenter + Vector3.up * (1.35f + bob) + normal * 0.25f
                : portalCenter + Vector3.up * (1.15f + bob);
            Vector3 side = Camera.main != null ? Camera.main.transform.right : Vector3.right;
            side.y = 0f;
            if (side.sqrMagnitude < 1e-4f) side = Vector3.right;
            side.Normalize();
            lr.SetPosition(0, apex + Vector3.up * 0.95f);
            lr.SetPosition(1, apex);
            lr.SetPosition(2, apex + side * 0.34f + Vector3.up * 0.40f);
            lr.SetPosition(3, apex);
            lr.SetPosition(4, apex - side * 0.34f + Vector3.up * 0.40f);
        }

        static void DrawBrunoUnlinkedCross(LineRenderer lineA, LineRenderer lineB, Vector3 portalCenter, bool isWall, Vector3 normal, float phase)
        {
            if (lineA == null || lineB == null) return;
            float bob = Mathf.Sin(phase * 4.2f) * 0.10f;
            float half = 0.42f * (1f + 0.05f * Mathf.Sin(phase * 6.5f));
            Vector3 center = isWall
                ? portalCenter + Vector3.up * (1.42f + bob) + normal * 0.28f
                : portalCenter + Vector3.up * (1.32f + bob);

            var cam = Camera.main;
            Vector3 right = cam != null ? cam.transform.right : Vector3.right;
            Vector3 up = cam != null ? cam.transform.up : Vector3.up;
            right.Normalize();
            up.Normalize();

            SetLineActive(lineA, true);
            SetLineActive(lineB, true);
            SetLineColor(lineA, BrunoUnlinkedCrossOuter, BrunoUnlinkedCrossInner);
            SetLineColor(lineB, BrunoUnlinkedCrossOuter, BrunoUnlinkedCrossInner);
            if (lineA.positionCount != 2) lineA.positionCount = 2;
            if (lineB.positionCount != 2) lineB.positionCount = 2;

            lineA.SetPosition(0, center - right * half - up * half);
            lineA.SetPosition(1, center + right * half + up * half);
            lineB.SetPosition(0, center - right * half + up * half);
            lineB.SetPosition(1, center + right * half - up * half);
        }

        static void DrawBrunoArc(LineRenderer lr, Vector3 from, Vector3 to, float phase)
        {
            if (lr == null) return;
            const int pts = 24;
            if (lr.positionCount != pts) lr.positionCount = pts;
            float horiz = Vector3.Distance(from, to);
            float lift = Mathf.Clamp(horiz * 0.26f, 0.95f, 3.8f);
            for (int i = 0; i < pts; i++)
            {
                float t = i / (float)(pts - 1);
                Vector3 p = Vector3.Lerp(from, to, t);
                p.y += Mathf.Sin(t * Mathf.PI) * lift + 0.20f;
                lr.SetPosition(i, p);
            }
            float pulse = 0.72f + 0.28f * Mathf.Sin(phase * 6f);
            SetLineColor(lr,
                new Color(BrunoExitSapphire.r, BrunoExitSapphire.g, BrunoExitSapphire.b, 0.45f * pulse),
                new Color(BrunoExitGold.r, BrunoExitGold.g, BrunoExitGold.b, 0.95f * pulse));
        }

        bool ShowBruno(Entry e, Simulation drawnWorld, Unit unit, bool hidden, bool ownHeroUnit, Unit viewer)
        {
            if (!(e.LoadoutView is BrunoLoadoutView bv))
            {
                bv = new BrunoLoadoutView();
                e.LoadoutView = bv;
            }
            bv.EnsureVfx();

            float dt = wasWorldPaused ? 0f : frameDt * unit.TimeScale;
            bv.OverlayPhase += wasWorldPaused ? 0f : frameDt;
            bv.LastDiveSinkOffset = 0f;
            bv.LastWallSlideOffset = Vector3.zero;

            var d = BrunoD.Of(unit);
            bool sameTeam = viewer == null || viewer.Team == unit.Team;
            bv.LastSameTeam = sameTeam;
            bv.LastArmDt = dt;

            // 1. Sync live 3D ground/wall zippers with BrunoD.Portals, BrunoW track, BrunoT / Arrivederci, and Passione Gang G combo.
            SyncBrunoPortals(bv, drawnWorld, unit, d, sameTeam, viewer);
            bool wActing = bv.SyncBrunoWTrackAndAnims(this, e, unit, hidden, sameTeam, dt);
            bool eActing = bv.SyncBrunoE(this, e, drawnWorld, unit, hidden, dt);
            bool rAllowBodyPose = !wActing && !eActing
                && (d == null || d.Phase == BrunoZipperPhase.None || d.Phase == BrunoZipperPhase.Approaching);
            bool rActing = bv.SyncBrunoRAnims(this, e, unit, hidden, dt, rAllowBodyPose);
            bool tActing = bv.SyncBrunoTAnims(this, e, drawnWorld, unit, hidden, sameTeam, dt);
            bool barrierActing = bv.SyncBrunoBarrier(this, e, unit, hidden, sameTeam, dt);
            bool gangActing = SyncBrunoGangCombo(bv, e, drawnWorld, unit, hidden, ownHeroUnit);
            bv.SyncBrunoTalentUnitEffects(this, drawnWorld, unit, viewer, dt);
            bv.ZipperVfx.Step(dt, Camera.main);
            bv.KatakanaVfx.Step(dt, Camera.main);

            // 2. Sync overlays: own-player exit selector/rings/preview + team-only out-of-link-range crosses.
            SyncBrunoOverlays(bv, drawnWorld, unit, d, ownHeroUnit, sameTeam, viewer);

            // 3. Drive Bruno's enter (spell_5) & exit (zipper_escape on ground / zipper_dive_end on wall) animations.
            bool heroActing = wActing || eActing || rActing || tActing || barrierActing || gangActing;
            if (!heroActing && unit.IsAlive && unit.MoveTarget.HasValue && unit.Dash == null
                && e.Clip != null && (e.Clip == "stand_command" || e.Clip == "rush_start"))
                ClearActionClip(e);
            if (d != null && unit.IsAlive)
            {
                var phase = d.Phase;
                if (phase == BrunoZipperPhase.Entering)
                {
                    heroActing = true;
                    bool isWall = d.TryGetPortalById(d.ActiveZipperId, out var enterPortal) && enterPortal.IsWall;
                    if (bv.LastPhase != BrunoZipperPhase.Entering && !hidden && e.Animation != null)
                    {
                        string clip = ResolveClip(e.Animation, "spell_5") ?? ResolveClip(e.Animation, "zipper_dive_start");
                        if (clip != null)
                        {
                            float clipLen = e.Animation[clip] != null ? e.Animation[clip].length : 1.13f;
                            float rate = Mathf.Clamp(clipLen / Mathf.Max(0.15f, d.EnterDuration), 0.8f, 3.6f);
                            e.ActionBaseRate = rate;
                            e.ActionRemaining = d.EnterDuration + 0.08f;
                            e.PlayOutRate = -1f;
                            PlayFromStart(e, clip, rate * unit.TimeScale, unit.TimeScale);
                        }
                    }
                    // Ground spell_5 already has the exact underground sink baked into its bone curves (0 extra sink).
                    // On vertical walls, counteract the late downward plunge while sliding horizontally into the wall face.
                    if (isWall)
                    {
                        float progress = 1f - Mathf.Clamp01(d.PhaseRemaining / Mathf.Max(0.05f, d.EnterDuration));
                        float slideT = Mathf.Clamp01((progress - 0.35f) / 0.65f);
                        float plungeT = Mathf.Clamp01((progress - 0.65f) / 0.35f);
                        bv.LastWallSlideOffset = -new Vector3(enterPortal.Normal.X, 0f, enterPortal.Normal.Y) * (0.88f * slideT * slideT);
                        bv.LastDiveSinkOffset = 1.25f * plungeT * plungeT;
                    }
                }
                else if (phase == BrunoZipperPhase.UppercutWindup)
                {
                    heroActing = true;
                    bool isWall = d.TryGetPortalById(d.ActiveZipperId, out var upPortal) && upPortal.IsWall;
                    if (bv.LastPhase != BrunoZipperPhase.UppercutWindup && !hidden && e.Animation != null)
                    {
                        string clip = isWall
                            ? ResolveClip(e.Animation, "zipper_dive_end")
                            : (ResolveClip(e.Animation, "zipper_escape") ?? ResolveClip(e.Animation, "zipper_dive_end"));
                        if (clip != null)
                        {
                            float clipLen = e.Animation[clip] != null ? e.Animation[clip].length : 0.93f;
                            float rate = Mathf.Clamp(clipLen / Mathf.Max(0.25f, d.UppercutExitDuration), 0.7f, 2.8f);
                            e.ActionBaseRate = rate;
                            e.ActionRemaining = d.UppercutExitDuration + 0.08f;
                            e.PlayOutRate = rate;
                            PlayFromStart(e, clip, rate * unit.TimeScale, unit.TimeScale);
                        }
                    }
                    if (isWall)
                    {
                        float p = 1f - Mathf.Clamp01(d.PhaseRemaining / Mathf.Max(0.05f, d.UppercutWindupDuration));
                        bv.LastWallSlideOffset = -new Vector3(upPortal.Normal.X, 0f, upPortal.Normal.Y) * (0.72f * (1f - p * 0.45f));
                    }
                }
                else if (phase == BrunoZipperPhase.Exiting)
                {
                    heroActing = true;
                    bool isWall = d.TryGetPortalById(d.ActiveZipperId, out var exitPortal) && exitPortal.IsWall;
                    bool continuedFromUppercut = bv.LastPhase == BrunoZipperPhase.UppercutWindup;
                    if (!continuedFromUppercut && bv.LastPhase != BrunoZipperPhase.Exiting && !hidden && e.Animation != null)
                    {
                        string clip = isWall
                            ? ResolveClip(e.Animation, "zipper_dive_end")
                            : (ResolveClip(e.Animation, "zipper_escape") ?? ResolveClip(e.Animation, "zipper_dive_end"));
                        if (clip != null)
                        {
                            float clipLen = e.Animation[clip] != null ? e.Animation[clip].length : 0.93f;
                            float totalDur = d.PhaseTotalDuration > 0.05f ? d.PhaseTotalDuration : d.ExitDuration;
                            float rate = Mathf.Clamp(clipLen / Mathf.Max(0.18f, totalDur), 0.8f, 3.2f);
                            e.ActionBaseRate = rate;
                            e.ActionRemaining = totalDur + 0.10f;
                            e.PlayOutRate = rate;
                            PlayFromStart(e, clip, rate * unit.TimeScale, unit.TimeScale);
                        }
                    }
                    // Ground zipper_escape already rises cleanly out of the ground (0 extra offset).
                    if (isWall)
                    {
                        float totalDur = d.PhaseTotalDuration > 0.05f ? d.PhaseTotalDuration : d.ExitDuration;
                        float progress = 1f - Mathf.Clamp01(d.PhaseRemaining / Mathf.Max(0.05f, totalDur));
                        float riseT = 1f - (1f - progress) * (1f - progress);
                        float wallRem = continuedFromUppercut ? 0.40f * (1f - riseT) : 0.72f * (1f - riseT);
                        bv.LastWallSlideOffset = -new Vector3(exitPortal.Normal.X, 0f, exitPortal.Normal.Y) * wallRem;
                    }
                }
                bv.LastPhase = phase;
            }
            else
            {
                bv.LastPhase = BrunoZipperPhase.None;
            }

            return heroActing;
        }

        void SyncBrunoOverlays(BrunoLoadoutView bv, Simulation drawnWorld, Unit unit, BrunoD d, bool ownHeroUnit, bool sameTeam, Unit viewer)
        {
            if (unit == null || !unit.IsAlive || d == null)
            {
                bv.HideAllOverlays();
                return;
            }

            var w = BrunoW.Of(unit);
            bool anyUnlinkedPortal = false;
            if (sameTeam && d.PortalCount >= 2)
            {
                for (int i = 0; i < d.PortalCount; i++)
                {
                    if (!d.IsPortalLinked(d.GetPortal(i).Id, unit))
                    {
                        anyUnlinkedPortal = true;
                        break;
                    }
                }
            }
            bool hiddenInside = ownHeroUnit && d.Phase == BrunoZipperPhase.Hidden && d.PortalCount > 0;
            bool exitWindupActive = ownHeroUnit && (d.Phase == BrunoZipperPhase.UppercutWindup || d.Phase == BrunoZipperPhase.GrabWindup);
            bool showPortalReach = ownHeroUnit && d.PortalCount > 0
                && (d.Phase == BrunoZipperPhase.None || d.Phase == BrunoZipperPhase.Approaching);
            bool attackArmed = GameSettings.Current.GroundZoneInteractByAttackClick
                && ownHeroUnit && !hiddenInside && !exitWindupActive
                && (d.PortalCount > 0 || (w != null && w.CanInitiateRide(unit)))
                && playerInput != null && playerInput.IsAttackArmed;
            bool showSurfacePreview = ownHeroUnit
                && (!hiddenInside || d.CanPlacePortalWhileHidden(unit))
                && !exitWindupActive && playerInput != null && playerInput.HasSurfacePreview;
            bool showHiddenPlaceForming = BrunoLoadoutView.IsHiddenPlacementVisible(this, d, sameTeam);
            bool showAirborneLock = ownHeroUnit && !hiddenInside && !exitWindupActive && bv.HasBrunoTAirborneOverlay(drawnWorld, unit);
            bool showMineOverlay = ownHeroUnit && BrunoTalents.HasZipperMine(unit) && d.PortalCount > 0;
            bool allyHiddenOverlay = !ownHeroUnit && bv.HasLocalAllyHiddenInPortal(drawnWorld, unit, viewer);
            bool allyPortalHintOverlay = !ownHeroUnit && sameTeam && bv.HasLocalAllyPortalHints(this, unit, d, viewer);

            if (!anyUnlinkedPortal && !hiddenInside && !exitWindupActive && !showPortalReach && !attackArmed && !showSurfacePreview && !showHiddenPlaceForming && !showAirborneLock && !showMineOverlay && !allyHiddenOverlay && !allyPortalHintOverlay)
            {
                bv.HideAllOverlays();
                return;
            }

            bv.EnsureOverlays();
            bv.BeginOverlayFrame();
            try
            {
            if (showPortalReach)
                bv.SyncBrunoQPortalOverlays(this, unit, d, ownHeroUnit);
            if (attackArmed)
                bv.SyncBrunoWOverlays(this, unit, ownHeroUnit);
            if (showAirborneLock)
                bv.SyncBrunoTOverlays(this, drawnWorld, unit);

            // Team-only red 'X' cross floating above isolated portals (beyond effective link range from every other active portal).
            if (anyUnlinkedPortal)
            {
                for (int i = 0; i < d.PortalCount && i < bv.UnlinkedCrossA.Length; i++)
                {
                    var p = d.GetPortal(i);
                    if (p.IsMineSnapped || d.IsPortalLinked(p.Id, unit)) continue;
                    bv.GetCachedPortalPose(p, out Vector3 c, out Vector3 n);
                    DrawBrunoUnlinkedCross(bv.UnlinkedCrossA[i], bv.UnlinkedCrossB[i], c, p.IsWall, n, bv.OverlayPhase);
                }
            }

            if (hiddenInside)
            {
                bool linked = d.IsPortalLinked(d.ActiveZipperId, unit);
                int selectedId = d.SelectedExitZipperId;
                if (!d.CanTravelBetween(d.ActiveZipperId, selectedId, unit) || !d.TryGetPortalById(selectedId, out var selectedPortal))
                {
                    if (!d.TryGetPortalById(d.ActiveZipperId, out selectedPortal))
                        selectedPortal = d.GetPortal(d.PortalCount - 1);
                    selectedId = selectedPortal.Id;
                }

                bv.GetCachedPortalPose(selectedPortal, out Vector3 selCenter, out Vector3 selNrm);
                float pulse = 1f + 0.08f * Mathf.Sin(bv.OverlayPhase * 7.5f);

                SetLineActive(bv.SelectedRing, true);
                SetLineColor(bv.SelectedRing, BrunoExitGold, BrunoExitGold);
                DrawBrunoCircle(bv.SelectedRing, selCenter + selNrm * 0.06f, selNrm, 1.38f * pulse, 36, bv.OverlayPhase * 1.1f);

                SetLineActive(bv.SelectedInnerRing, true);
                SetLineColor(bv.SelectedInnerRing, BrunoExitSapphire, BrunoExitGold);
                DrawBrunoCircle(bv.SelectedInnerRing, selCenter + selNrm * 0.08f, selNrm, 0.96f, 24, -bv.OverlayPhase * 1.8f);

                SetLineActive(bv.SelectedBeacon, true);
                SetLineColor(bv.SelectedBeacon, BrunoExitSapphire, BrunoExitGold);
                DrawBrunoBeacon(bv.SelectedBeacon, selCenter, selectedPortal.IsWall, selNrm, bv.OverlayPhase);

                if (linked)
                {
                    for (int i = 0; i < d.PortalCount && i < bv.SecondaryRings.Length; i++)
                    {
                        var p = d.GetPortal(i);
                        if (p.Id == selectedId || !d.CanTravelBetween(d.ActiveZipperId, p.Id, unit)) continue;
                        bv.GetCachedPortalPose(p, out Vector3 otherCenter, out Vector3 otherNrm);
                        var secLr = bv.SecondaryRings[i];
                        SetLineActive(secLr, true);
                        SetLineColor(secLr, BrunoSecondaryRing, BrunoSecondaryRing);
                        DrawBrunoCircle(secLr, otherCenter + otherNrm * 0.05f, otherNrm, 1.12f, 28, 0f);
                    }

                    if (selectedId != d.ActiveZipperId && d.TryGetPortalById(d.ActiveZipperId, out var entryPortal))
                    {
                        bv.GetCachedPortalPose(entryPortal, out Vector3 entryCenter, out _);
                        SetLineActive(bv.TravelArc, true);
                        DrawBrunoArc(bv.TravelArc, entryCenter, selCenter, bv.OverlayPhase);
                    }
                }

                // When W (Uppercut) or E (Grab) is armed, draw the exact portal-offset aim circle and reach halo!
                int armedSlot = playerInput != null ? playerInput.ArmedSlot : -1;
                var slots = Loadouts.Slots(unit.Loadout);
                Ability armedAbility = armedSlot >= 0 && armedSlot < slots.Count
                    && slots[armedSlot] >= 0 && slots[armedSlot] < unit.Abilities.Count
                    ? (drawnWorld != null ? drawnWorld.ActiveForm(unit, slots[armedSlot]) : unit.Abilities[slots[armedSlot]])
                    : null;
                if (armedAbility is BrunoZipperExitW || armedAbility is BrunoZipperExitE)
                {
                    bool isUppercut = armedAbility is BrunoZipperExitW;
                    float maxOff = isUppercut ? d.UppercutMaxAimOffset : d.GrabMaxAimOffset;
                    float hitR = isUppercut ? d.UppercutRadius : d.GrabRadius;
                    var strikeSim = BrunoD.ComputeExitStrikeCenter(selectedPortal, d.AimPoint, d.HasAimPoint, maxOff, out _);
                    Vector3 strikeWorld = WorldScale.ToWorld(strikeSim);
                    Vector3 portalGround = WorldScale.ToWorld(selectedPortal.SurfacePosition);

                    Color mainCol = isUppercut ? BrunoExitGold : BrunoExitSapphire;
                    Color reachCol = new Color(mainCol.r, mainCol.g, mainCol.b, 0.36f);
                    SetLineActive(bv.AimReachRing, true);
                    SetLineColor(bv.AimReachRing, reachCol, reachCol);
                    DrawBrunoCircle(bv.AimReachRing, portalGround, Vector3.up, (maxOff + hitR * 0.25f) * WorldScale.MetersPerUnit, 40, 0f);

                    SetLineActive(bv.AimStrikeRing, true);
                    SetLineColor(bv.AimStrikeRing, mainCol, Color.Lerp(mainCol, Color.white, 0.35f));
                    DrawBrunoCircle(bv.AimStrikeRing, strikeWorld, Vector3.up, hitR * WorldScale.MetersPerUnit, 32, bv.OverlayPhase * 2.2f);
                }
            }
            else if (exitWindupActive)
            {
                bool isUppercut = d.Phase == BrunoZipperPhase.UppercutWindup;
                float hitR = isUppercut ? d.UppercutRadius : d.GrabRadius;
                Vector3 strikeWorld = WorldScale.ToWorld(d.ExitStrikePoint);
                Color mainCol = isUppercut ? BrunoExitGold : BrunoExitSapphire;
                SetLineActive(bv.AimStrikeRing, true);
                SetLineColor(bv.AimStrikeRing, mainCol, Color.white);
                DrawBrunoCircle(bv.AimStrikeRing, strikeWorld, Vector3.up, hitR * WorldScale.MetersPerUnit, 32, bv.OverlayPhase * 4.5f);
            }
            else if (attackArmed)
            {
                bool onEnterCd = d.EnterCharges <= 0;
                for (int i = 0; i < d.PortalCount && i < bv.AttackHintRings.Length; i++)
                {
                    var p = d.GetPortal(i);
                    if (p.IsMineSnapped) continue;
                    var lr = bv.AttackHintRings[i];
                    bv.GetCachedPortalPose(p, out Vector3 c, out Vector3 n);
                    SetLineActive(lr, true);
                    if (onEnterCd) SetLineColor(lr, BrunoAttackCooldownRing, BrunoAttackCooldownRing);
                    else SetLineColor(lr, BrunoAttackHintRing, BrunoExitSapphire);
                    DrawBrunoCircle(lr, c + n * 0.05f, n, d.ClickRadius * WorldScale.MetersPerUnit * 0.92f, 32, bv.OverlayPhase * 0.8f);
                }
            }

            bv.SyncBrunoTalentOverlays(this, drawnWorld, unit, d, ownHeroUnit, sameTeam, hiddenInside, viewer);

            if (showSurfacePreview)
            {
                Vector3 pc = playerInput.SurfacePreviewWorld;
                Vector3 pn = playerInput.SurfacePreviewNormal;
                bool isWall = playerInput.SurfacePreviewIsWall;
                bool previewTooFar = d.WouldExceedLinkRange(playerInput.SurfacePreviewEntrySim, unit);
                Vector3 axis;
                if (isWall)
                {
                    axis = Vector3.up;
                }
                else if (hiddenInside && d.TryGetRangeOrigin(drawnWorld, unit, out var hiddenOrigin))
                {
                    var aimDir = Simulation.SafeDirection(hiddenOrigin, playerInput.SurfacePreviewEntrySim, unit.Facing, out _);
                    axis = new Vector3(aimDir.X, 0f, aimDir.Y);
                }
                else
                {
                    axis = new Vector3(unit.Facing.X, 0f, unit.Facing.Y);
                }
                if (axis.sqrMagnitude < 1e-4f) axis = Vector3.forward;
                else axis.Normalize();
                float halfLen = isWall ? 1.05f : 1.12f;
                Vector3 offset = isWall ? pn * 0.06f : Vector3.up * 0.08f;
                SetLineActive(bv.SurfacePreviewLine, true);
                var col = previewTooFar ? BrunoUnlinkedCrossOuter : (isWall ? BrunoWallPreviewCol : BrunoGroundPreviewCol);
                SetLineColor(bv.SurfacePreviewLine, col, col);
                if (bv.SurfacePreviewLine.positionCount != 2) bv.SurfacePreviewLine.positionCount = 2;
                bv.SurfacePreviewLine.SetPosition(0, pc - axis * halfLen + offset);
                bv.SurfacePreviewLine.SetPosition(1, pc + axis * halfLen + offset);
                if (previewTooFar)
                    DrawBrunoUnlinkedCross(bv.PreviewCrossA, bv.PreviewCrossB, pc, isWall, pn, bv.OverlayPhase);
            }
            }
            finally
            {
                bv.EndOverlayFrame();
            }
        }

        bool ShowBrunoStand(Entry e, Simulation drawnWorld, Unit unit, bool hidden)
        {
            if (!(e.LoadoutView is BrunoStandLoadoutView sv))
            {
                sv = new BrunoStandLoadoutView();
                e.LoadoutView = sv;
            }
            if (!wasWorldPaused) sv.HoverPhase += frameDt * unit.TimeScale;
            sv.LastVerticalOffset = 0f;
            sv.LastPitchDeg = 0f;
            sv.LastForwardOffset = 0f;
            if (!unit.IsAlive)
            {
                sv.LastAction = BrunoStandAction.Idle;
                sv.LastSeenAttackTick = e.SeenAttackTick;
                return false;
            }
            if (hidden || e.Animation == null) return false;

            bool basicAttackStarted = e.SeenAttackTick != sv.LastSeenAttackTick;
            sv.LastSeenAttackTick = e.SeenAttackTick;

            var core = BrunoStandCore.Of(unit);
            if (Simulation.IsEffectivelyStunned(unit))
            {
                string hurt = ResolveClip(e.Animation, "hurt");
                if (hurt != null && e.Clip != hurt)
                {
                    e.ActionBaseRate = 1.0f;
                    e.ActionRemaining = 0.45f;
                    e.PlayOutRate = -1f;
                    PlayFromStart(e, hurt, unit.TimeScale, unit.TimeScale);
                }
                return true;
            }

            if (core == null) return false;
            var action = core.Action;
            var prevAction = sv.LastAction;
            bool actionChanged = action != prevAction;
            sv.LastAction = action;

            if (action == BrunoStandAction.Idle)
            {
                if (actionChanged && !basicAttackStarted)
                    ClearActionClip(e);
                return false;
            }

            switch (action)
            {
                case BrunoStandAction.Summon:
                    if (actionChanged)
                        PlayBrunoStandClip(e, unit, "summon", 1.15f, Mathf.Max(0.35f, core.ActionRemaining));
                    return core.ActionRemaining > 0f;
                case BrunoStandAction.PunchGround:
                    if (actionChanged)
                        PlayBrunoStandClip(e, unit, "zipper_slam", 1.85f, Mathf.Max(0.45f, core.ActionRemaining));
                    return core.ActionRemaining > 0f;
                case BrunoStandAction.PunchWall:
                    if (actionChanged)
                        PlayBrunoStandClip(e, unit, "zipper_punch", 1.95f, Mathf.Max(0.45f, core.ActionRemaining));
                    return core.ActionRemaining > 0f;
                case BrunoStandAction.Uppercut:
                    if (actionChanged)
                        PlayBrunoStandClip(e, unit, "attack_2", 1.15f, Mathf.Max(0.55f, core.ActionRemaining));
                    // Rocket upward out of the zipper into the uppercut peak.
                    sv.LastVerticalOffset = Mathf.Lerp(0.32f, -0.45f, Mathf.Clamp01(core.ActionRemaining / 0.55f));
                    return core.ActionRemaining > 0f;
                case BrunoStandAction.GrabReach:
                    if (actionChanged)
                        PlayBrunoStandClip(e, unit, "zipper_punch", 2.05f, Mathf.Max(0.35f, core.ActionRemaining));
                    return core.ActionRemaining > 0f;
                case BrunoStandAction.GrabPull:
                    if (actionChanged)
                        PlayBrunoStandClip(e, unit, "zipper_pull", 2.15f, Mathf.Max(0.36f, core.ActionRemaining));
                    // Sink back into the zipper as Sticky Fingers drags the victim down.
                    sv.LastVerticalOffset = Mathf.Lerp(-0.88f, 0.05f, Mathf.Clamp01(core.ActionRemaining / 0.36f));
                    return core.ActionRemaining > 0f;
                case BrunoStandAction.HookWindup:
                    if (actionChanged)
                        PlayBrunoStandClip(e, unit, "zipper_punch", 1.85f, Mathf.Max(0.25f, core.ActionRemaining));
                    return core.ActionRemaining > 0f;
                case BrunoStandAction.HookExtend:
                {
                    string punchClip = ResolveClip(e.Animation, "zipper_punch");
                    if (punchClip != null)
                    {
                        var st = e.Animation[punchClip];
                        if (actionChanged && e.Clip != punchClip)
                            PlayBrunoStandClip(e, unit, punchClip, 1.35f, Mathf.Max(0.45f, core.ActionRemaining));
                        // Hold Sticky Fingers' extended straight-arm lunge pose while the detached fist flies forward!
                        if (st != null && st.time >= st.length * 0.45f)
                        {
                            st.time = st.length * 0.45f;
                            st.speed = 0f;
                            e.ActionBaseRate = 0f;
                        }
                        e.ActionRemaining = Mathf.Max(e.ActionRemaining, 0.12f);
                    }
                    return core.ActionRemaining > 0f;
                }
                case BrunoStandAction.HookPull:
                    if (actionChanged)
                        PlayBrunoStandClip(e, unit, "zipper_pull", 2.10f, Mathf.Max(0.32f, core.ActionRemaining));
                    return core.ActionRemaining > 0f;
                case BrunoStandAction.SlamGround:
                    if (actionChanged)
                        PlayBrunoStandClip(e, unit, "zipper_slam", 1.75f, Mathf.Max(0.48f, core.ActionRemaining));
                    return core.ActionRemaining > 0f;
                case BrunoStandAction.OverheadSlam:
                case BrunoStandAction.ArrivederciBarrage:
                case BrunoStandAction.ArrivederciFinish:
                    return ShowBrunoTStandAction(e, sv, drawnWorld, unit, core, action, actionChanged);
                case BrunoStandAction.Guard:
                    return ShowBrunoBarrierStandAction(e, sv, unit, core, actionChanged);
                case BrunoStandAction.RushDash:
                case BrunoStandAction.RushBarrage:
                case BrunoStandAction.RushFinisher:
                    return ShowBrunoRStandAction(e, sv, drawnWorld, unit, core, action, actionChanged);
                case BrunoStandAction.Returning:
                {
                    string dashClip = ResolveClip(e.Animation, "dash");
                    if (dashClip != null && e.Clip != dashClip)
                    {
                        e.ActionBaseRate = 1.35f;
                        e.ActionRemaining = 0.25f;
                        e.PlayOutRate = -1f;
                        PlayFromStart(e, dashClip, 1.35f * unit.TimeScale, unit.TimeScale);
                    }
                    return true;
                }
                default:
                    return ShowBrunoComboStandAction(e, sv, drawnWorld, unit, core, action, actionChanged);
            }
        }

        void PlayBrunoStandClip(Entry e, Unit unit, string clipName, float rate, float dur)
        {
            string clip = ResolveClip(e.Animation, clipName);
            if (clip == null) return;
            e.ActionBaseRate = rate;
            e.ActionRemaining = dur;
            e.PlayOutRate = -1f;
            PlayFromStart(e, clip, rate * unit.TimeScale, unit.TimeScale);
        }
    }
}
