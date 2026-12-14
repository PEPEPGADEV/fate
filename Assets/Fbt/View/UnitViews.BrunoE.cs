using System.Collections.Generic;
using Fbt.Core;
using UnityEngine;

namespace Fbt.View
{
    public sealed partial class UnitViews
    {
        const string BrunoEvadeVoice2 = "Bruno/Voice/Combat/S_PL_evade_02";
        const string BrunoGuardBreakVoice1 = "Bruno/Voice/Combat/S_PL_gdcrash_01";
        const string BrunoHitSmallSfx = "Bruno/Sfx/S_hit_std_S";
        const string BrunoHitMediumSfx = "Bruno/Sfx/S_hit_std_M";
        const string BrunoSplitSwingSfx = "Bruno/Sfx/S_swing03";

        static readonly (float heightFrac, float tiltDeg, float arcFrac, float maxHalfWidth)[] BrunoESlashPresets =
        {
            (0.75f, +28f, 0.62f, 0.088f),
            (0.54f, -22f, 0.65f, 0.092f),
            (0.35f, +18f, 0.58f, 0.084f),
        };

        sealed partial class BrunoLoadoutView
        {
            sealed class BrunoBodyMarkVisual
            {
                public int VictimId;
                public readonly BrunoBodyZipperVfx.BodyZipperHandle[] Handles = new BrunoBodyZipperVfx.BodyZipperHandle[3];
                public float LastOpenU;
            }

            public BrunoBodyZipperVfx BodyZipperVfx;
            public BrunoBodyZipperVfx.BodyZipperHandle SelfSplitHandle;
            public bool LastEDashing;
            public float SelfSplitSparkAccum;
            readonly List<BrunoBodyMarkVisual> markedBodySlashes = new List<BrunoBodyMarkVisual>(4);

            public bool HidesUnitMesh => SelfSplitHandle.IsValid;

            void EnsureBrunoEBodyVfx()
            {
                EnsureVfx();
                if (BodyZipperVfx == null)
                    BodyZipperVfx = new BrunoBodyZipperVfx(null, ZipperVfx);
            }

            void ClearSelfSplit()
            {
                if (SelfSplitHandle.IsValid)
                {
                    BodyZipperVfx?.RemoveSplit(SelfSplitHandle);
                    SelfSplitHandle = default;
                }
                SelfSplitSparkAccum = 0f;
            }

            void ClearMarkVisualHandles(BrunoBodyMarkVisual mv)
            {
                if (mv == null) return;
                for (int s = 0; s < mv.Handles.Length; s++)
                {
                    if (mv.Handles[s].IsValid)
                    {
                        BodyZipperVfx?.RemoveSlash(mv.Handles[s]);
                        mv.Handles[s] = default;
                    }
                }
            }

            void ClearAllMarkedBodySlashes()
            {
                for (int i = 0; i < markedBodySlashes.Count; i++)
                    ClearMarkVisualHandles(markedBodySlashes[i]);
                markedBodySlashes.Clear();
            }

            void MarkBrunoESeen(bool resetActive)
            {
                if (!resetActive) return;
                ClearSelfSplit();
                ClearAllMarkedBodySlashes();
                LastEDashing = false;
            }

            void CleanupBrunoE()
            {
                ClearSelfSplit();
                ClearAllMarkedBodySlashes();
                BodyZipperVfx?.Dispose();
                BodyZipperVfx = null;
                LastEDashing = false;
            }

            bool OnBrunoEAbilityCue(UnitViews owner, Entry e, Unit unit, in SimEvent ev, bool own, bool hidden)
            {
                var be = BrunoE.Of(unit);
                int eIdx = be != null ? IndexOfAbility(unit, be) : -1;
                if (eIdx < 0 || ev.AbilityIndex != eIdx) return false;

                BrunoE.UnpackCue(ev.SecondaryId, out int cue, out int victimId, out int ripIndex);
                Vector3 worldPos = WorldScale.ToWorld(ev.Position);
                bool posVisible = !hidden || owner.IsPointVisible(ev.Position);
                EnsureVfx();

                switch (cue)
                {
                    case BrunoE.CueSplitStart:
                        if (posVisible)
                        {
                            owner.PlayPositionalSound(BrunoZipperOpenSfx, worldPos, unit.TimeScale, unit.Id, volumeScale: 1.15f);
                            owner.PlayPositionalSound(BrunoSplitSwingSfx, worldPos, unit.TimeScale, unit.Id, volumeScale: 0.85f);
                            owner.PlayPositionalSound((ev.Id & 1u) == 0u ? BrunoEvadeVoice1 : BrunoEvadeVoice2, worldPos, unit.TimeScale, unit.Id, volumeScale: 0.80f);
                            ZipperVfx.SpawnBurstSparks(worldPos + Vector3.up * 0.95f, Vector3.up, Vector3.forward, 18, 1.15f);
                            KatakanaVfx.SpawnZipperCue(worldPos + Vector3.up * 1.25f, Vector3.forward, count: 2, scale: 0.96f);
                            if (own) FollowCamera.Shake(1.4f, 0.08f);
                        }
                        break;

                    case BrunoE.CueSplitEnd:
                        if (posVisible)
                        {
                            owner.PlayPositionalSound(BrunoZipperExitSfx, worldPos, unit.TimeScale, unit.Id, volumeScale: 0.92f);
                            ZipperVfx.SpawnBurstSparks(worldPos + Vector3.up * 0.92f, Vector3.up, Vector3.forward, 12, 0.95f);
                        }
                        break;

                    case BrunoE.CueEvadeSuccess:
                        if (posVisible)
                        {
                            owner.PlayPositionalSound(BrunoZipperEnterSfx, worldPos, unit.TimeScale, unit.Id, volumeScale: 1.18f);
                            owner.PlayPositionalSound(BrunoEvadeVoice2, worldPos, unit.TimeScale, unit.Id, volumeScale: 0.88f);
                            ZipperVfx.SpawnBurstSparks(worldPos + Vector3.up * 1.05f, Vector3.up, Vector3.forward, 26, 1.32f);
                            KatakanaVfx.SpawnZipperCue(worldPos + Vector3.up * 1.45f, Vector3.forward, count: 3, scale: 1.12f);
                            if (own) FollowCamera.Shake(2.1f, 0.10f);
                        }
                        break;

                    case BrunoE.CueMarkApplied:
                        if (posVisible)
                        {
                            Vector3 chestPos = ResolveVictimChestPos(owner, victimId, worldPos);
                            owner.PlayPositionalSound(BrunoZipperOpenSfx, chestPos, unit.TimeScale, unit.Id, volumeScale: 1.10f);
                            owner.PlayPositionalSound(BrunoHitSmallSfx, chestPos, unit.TimeScale, unit.Id, volumeScale: 0.95f);
                            ZipperVfx.SpawnBurstSparks(chestPos, Vector3.up, Vector3.forward, 18, 1.12f);
                            KatakanaVfx.SpawnZipperCue(chestPos + Vector3.up * 0.35f, Vector3.forward, count: 2, scale: 0.95f);
                            if (own) FollowCamera.Shake(1.5f, 0.07f);
                        }
                        break;

                    case BrunoE.CueMarkDetonated:
                        if (posVisible)
                        {
                            bool finalRip = ripIndex >= 2;
                            float heightOff = ripIndex == 0 ? 1.32f : (ripIndex == 1 ? 0.98f : 0.68f);
                            Vector3 burstPos = ResolveVictimPosAtHeight(owner, victimId, worldPos, heightOff);
                            owner.PlayPositionalSound(BrunoZipperExitSfx, burstPos, unit.TimeScale, unit.Id, volumeScale: finalRip ? 1.25f : 1.05f);
                            owner.PlayPositionalSound(finalRip ? BrunoHitHeavySfx : BrunoHitMediumSfx, burstPos, unit.TimeScale, unit.Id, volumeScale: finalRip ? 1.18f : 0.98f);
                            ZipperVfx.SpawnBurstSparks(burstPos, Vector3.up, Vector3.forward, finalRip ? 30 : 20, finalRip ? 1.38f : 1.12f);
                            KatakanaVfx.SpawnImpactBurst(burstPos + Vector3.up * 0.22f, heavy: finalRip, scale: finalRip ? 1.18f : 0.95f);
                            if (own) FollowCamera.Shake(finalRip ? 2.6f : 1.6f, finalRip ? 0.11f : 0.07f);
                        }
                        break;

                    case BrunoE.CueSplitPierced:
                        if (posVisible)
                        {
                            owner.PlayPositionalSound(BrunoGuardBreakVoice1, worldPos, unit.TimeScale, unit.Id, volumeScale: 0.90f);
                            ZipperVfx.SpawnBurstSparks(worldPos + Vector3.up * 0.95f, Vector3.up, Vector3.forward, 16, 1.15f);
                            if (own) FollowCamera.Shake(2.6f, 0.12f);
                        }
                        break;
                }
                return true;
            }

            static Vector3 ResolveVictimPosAtHeight(UnitViews owner, int victimId, Vector3 fallbackGround, float heightOffset)
            {
                if (owner != null && (uint)victimId < (uint)owner.entries.Count
                    && owner.entries[victimId] is Entry ve && ve.Transform != null)
                    return ve.Transform.position + Vector3.up * heightOffset;
                return fallbackGround + Vector3.up * heightOffset;
            }

            static Vector3 ResolveVictimChestPos(UnitViews owner, int victimId, Vector3 fallbackGround) =>
                ResolveVictimPosAtHeight(owner, victimId, fallbackGround, 1.05f);

            public bool SyncBrunoE(UnitViews owner, Entry e, Simulation drawnWorld, Unit unit, bool hidden, float dt)
            {
                var be = BrunoE.Of(unit);
                if (be == null || unit == null)
                {
                    ClearSelfSplit();
                    ClearAllMarkedBodySlashes();
                    LastEDashing = false;
                    return false;
                }

                bool dashing = unit.IsAlive && be.IsDashing;
                bool acting = dashing;

                if (dashing)
                {
                    if (!SelfSplitHandle.IsValid && !hidden && e.Transform != null && e.Renderers != null)
                        SpawnBrunoSelfSplit(e, unit, be);

                    if (SelfSplitHandle.IsValid && BodyZipperVfx != null)
                    {
                        float total = Mathf.Max(0.12f, be.DashTotalDuration);
                        float t = Mathf.Clamp01(be.DashElapsed / total);
                        float zipWrap, gap;
                        if (t < 0.20f)
                        {
                            float p = t / 0.20f;
                            zipWrap = 1f - (1f - p) * (1f - p);
                            gap = p * p * 0.88f;
                        }
                        else if (t < 0.78f)
                        {
                            float mid = (t - 0.20f) / 0.58f;
                            zipWrap = 1f;
                            gap = Mathf.Lerp(0.88f, 1.00f, Mathf.Sin(mid * Mathf.PI));
                        }
                        else
                        {
                            float c = (t - 0.78f) / 0.22f;
                            float smooth = c * c * (3f - 2f * c);
                            gap = 1f - smooth;
                            zipWrap = Mathf.Lerp(1f, 0.12f, smooth);
                        }

                        BodyZipperVfx.SetSplitProgress(SelfSplitHandle, zipWrap, gap);
                        BodyZipperVfx.SetSplitVisible(SelfSplitHandle, !hidden);
                        BodyZipperVfx.SyncSplitFollow(SelfSplitHandle);

                        if (!hidden && dt > 0f && e.Transform != null)
                        {
                            SelfSplitSparkAccum += dt * 42f;
                            while (SelfSplitSparkAccum >= 1f)
                            {
                                SelfSplitSparkAccum -= 1f;
                                Vector3 midWorld = e.Transform.position + Vector3.up * 0.96f;
                                Vector3 backDir = -new Vector3(be.DashDirection.X, 0f, be.DashDirection.Y);
                                ZipperVfx.SpawnBurstSparks(midWorld, Vector3.up, backDir.sqrMagnitude > 1e-4f ? backDir.normalized : Vector3.back, 1, 0.72f);
                            }
                        }
                    }
                }
                else
                {
                    if (LastEDashing)
                    {
                        ClearSelfSplit();
                        if (unit.IsAlive && !hidden && e.Animation != null && !Simulation.IsEffectivelyStunned(unit))
                        {
                            string rec = ResolveClip(e.Animation, "recovery") ?? ResolveClip(e.Animation, "zipper_dive_end");
                            if (rec != null)
                            {
                                e.ActionBaseRate = 1.95f;
                                e.ActionRemaining = 0.22f;
                                e.PlayOutRate = 1.65f;
                                PlayFromStart(e, rec, 1.95f * unit.TimeScale, unit.TimeScale);
                            }
                        }
                    }
                    else if (SelfSplitHandle.IsValid)
                    {
                        ClearSelfSplit();
                    }
                }
                LastEDashing = dashing;

                SyncBrunoEMarkedEnemySlashes(owner, drawnWorld, unit);

                if (BodyZipperVfx != null)
                    BodyZipperVfx.Step(dt);

                return acting;
            }

            void SpawnBrunoSelfSplit(Entry e, Unit unit, BrunoE be)
            {
                EnsureBrunoEBodyVfx();
                if (e.Transform == null || e.Renderers == null) return;

                // Sample a sleek forward-leaning dodge pose before baking Bruno's split halves.
                if (e.Animation != null)
                {
                    string poseClip = ResolveClip(e.Animation, "dash")
                        ?? ResolveClip(e.Animation, "zipper_dive_start")
                        ?? ResolveClip(e.Animation, "stand");
                    var st = poseClip != null ? e.Animation[poseClip] : null;
                    if (st != null)
                    {
                        float sampleTime = Mathf.Clamp(st.length * 0.35f, 0f, Mathf.Max(0f, st.length - 0.02f));
                        e.Bodygroups?.ApplyAt(st.clip, sampleTime);
                        e.Animation.Play(poseClip);
                        st.time = sampleTime;
                        e.Animation.Sample();
                    }
                }

                bool swappedMats = false;
                Material[][] savedTranslucent = null;
                if (e.UsingTranslucentMaterials && e.DefaultMaterials != null)
                {
                    swappedMats = true;
                    savedTranslucent = new Material[e.Renderers.Length][];
                    for (int r = 0; r < e.Renderers.Length; r++)
                    {
                        var rend = e.Renderers[r];
                        if (rend == null || r >= e.DefaultMaterials.Length || e.DefaultMaterials[r] == null) continue;
                        savedTranslucent[r] = rend.sharedMaterials;
                        rend.sharedMaterials = e.DefaultMaterials[r];
                    }
                }

                if (BrunoBodyZipperVfx.ComputeBodyBounds(e.Renderers, e.Ring, out var centroid, out float minY, out float maxY))
                {
                    Vector3 fwd = new Vector3(be.DashDirection.X, 0f, be.DashDirection.Y);
                    if (fwd.sqrMagnitude < 1e-4f) fwd = e.Transform.forward;
                    fwd.y = 0f;
                    if (fwd.sqrMagnitude < 1e-4f) fwd = Vector3.forward;
                    fwd.Normalize();
                    Vector3 right = Vector3.Cross(Vector3.up, fwd).normalized;

                    Vector3 planeOrigin = new Vector3(centroid.x, Mathf.Lerp(minY, maxY, 0.50f), centroid.z);
                    Vector3 planeNormal = (Quaternion.AngleAxis(14f, fwd) * Vector3.up).normalized;
                    Vector3 slideDir = (-fwd * 0.55f + right * 0.84f).normalized;

                    SelfSplitHandle = BodyZipperVfx.SpawnBodySplit(
                        e.Renderers,
                        e.Ring,
                        planeOrigin,
                        planeNormal,
                        fwd,
                        slideDir,
                        maxGapM: 0.42f,
                        maxSlideM: 0.30f,
                        maxTiltDeg: 13f,
                        toothScale: 0.42f,
                        zipAroundDur: 0.05f,
                        splitOpenDur: 0.06f,
                        holdDur: 0.16f,
                        closeDur: 0.08f,
                        autoRejoin: false,
                        manageSourceRenderers: false);
                    if (SelfSplitHandle.IsValid)
                        BodyZipperVfx.SetSplitFollow(SelfSplitHandle, e.Transform);
                }

                if (swappedMats && savedTranslucent != null)
                {
                    for (int r = 0; r < e.Renderers.Length; r++)
                        if (e.Renderers[r] != null && savedTranslucent[r] != null)
                            e.Renderers[r].sharedMaterials = savedTranslucent[r];
                }
            }

            void SyncBrunoEMarkedEnemySlashes(UnitViews owner, Simulation drawnWorld, Unit bruno)
            {
                if (drawnWorld == null || owner == null || bruno == null)
                {
                    ClearAllMarkedBodySlashes();
                    return;
                }

                // Prune expired / dispelled / dead target slashes.
                for (int i = markedBodySlashes.Count - 1; i >= 0; i--)
                {
                    var mv = markedBodySlashes[i];
                    var victim = drawnWorld.GetUnit(mv.VictimId);
                    if (victim == null || !victim.IsAlive || BrunoBodyZipperModifier.Of(victim, bruno) == null)
                    {
                        ClearMarkVisualHandles(mv);
                        markedBodySlashes.RemoveAt(i);
                    }
                }

                // Attach & update up to 3 draped 3D golden torso zippers per marked enemy, peeling off sequentially as each rip detonates.
                for (int i = 0; i < drawnWorld.Units.Count; i++)
                {
                    var u = drawnWorld.Units[i];
                    if (u == null || !u.IsAlive || u.Team == bruno.Team) continue;
                    var mod = BrunoBodyZipperModifier.Of(u, bruno);
                    if (mod == null || mod.RemainingRips <= 0) continue;
                    if ((uint)u.Id >= (uint)owner.entries.Count) continue;
                    var ve = owner.entries[u.Id];
                    if (ve == null || ve.Transform == null || ve.Renderers == null) continue;

                    BrunoBodyMarkVisual vis = null;
                    for (int k = 0; k < markedBodySlashes.Count; k++)
                        if (markedBodySlashes[k].VictimId == u.Id) { vis = markedBodySlashes[k]; break; }

                    bool victimVisible = !ve.HiddenByFog && !ve.HiddenInSky && !ve.MeshHidden && ve.Transform.gameObject.activeSelf;

                    if (vis == null)
                    {
                        if (!victimVisible) continue;
                        vis = new BrunoBodyMarkVisual { VictimId = u.Id, LastOpenU = 0.34f };
                        markedBodySlashes.Add(vis);
                    }

                    int totalSlots = Mathf.Clamp(mod.TotalRips, 1, BrunoESlashPresets.Length);
                    int remSlots = Mathf.Clamp(mod.RemainingRips, 0, totalSlots);
                    int firstActive = totalSlots - remSlots;

                    float openU;
                    if (mod.IsDetonating)
                    {
                        openU = 0.96f;
                    }
                    else
                    {
                        float totalDur = Mathf.Max(0.2f, mod.TotalDuration);
                        float frac = 1f - Mathf.Clamp01(mod.Remaining / totalDur);
                        openU = Mathf.Lerp(0.30f, 0.88f, frac * frac);
                    }
                    bool updateOpen = Mathf.Abs(openU - vis.LastOpenU) > 0.015f;

                    Vector3 frontDir = ve.Transform.forward;
                    frontDir.y = 0f;
                    if (frontDir.sqrMagnitude < 1e-4f) frontDir = Vector3.forward;
                    else frontDir.Normalize();

                    for (int s = 0; s < vis.Handles.Length; s++)
                    {
                        bool want = s >= firstActive && s < totalSlots;
                        if (!want)
                        {
                            if (vis.Handles[s].IsValid)
                            {
                                BodyZipperVfx?.RemoveSlash(vis.Handles[s]);
                                vis.Handles[s] = default;
                            }
                            continue;
                        }

                        if (!vis.Handles[s].IsValid && victimVisible)
                        {
                            EnsureBrunoEBodyVfx();
                            var preset = BrunoESlashPresets[s];
                            vis.Handles[s] = BodyZipperVfx.AttachBodySlash(
                                ve.Transform,
                                ve.Renderers,
                                ve.Ring,
                                frontDir,
                                heightFrac: preset.heightFrac,
                                tiltDeg: preset.tiltDeg,
                                arcFraction: preset.arcFrac,
                                openFrontU: openU,
                                maxHalfWidth: preset.maxHalfWidth,
                                toothScale: 0.36f);
                        }

                        if (vis.Handles[s].IsValid)
                        {
                            BodyZipperVfx?.SetSlashVisible(vis.Handles[s], victimVisible);
                            if (victimVisible && updateOpen)
                                BodyZipperVfx?.SetSlashOpenFront(vis.Handles[s], openU, alpha: 1f);
                        }
                    }

                    if (victimVisible && updateOpen) vis.LastOpenU = openU;
                }
            }

            void OnBrunoELateUpdate(UnitViews owner, Entry e)
            {
                if (SelfSplitHandle.IsValid && BodyZipperVfx != null)
                    BodyZipperVfx.SyncSplitFollow(SelfSplitHandle);
            }
        }
    }
}
