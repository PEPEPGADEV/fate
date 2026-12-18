using System.Collections.Generic;
using Fbt.Core;
using UnityEngine;

namespace Fbt.View
{
    public sealed partial class UnitViews
    {
        const string BrunoAriVoiceLoopSfx = "Bruno/Voice/Combat/S_PL_ghha_03";
        const string BrunoArrivederciVoiceSfx = "Bruno/Voice/Combat/S_PL_ghha_04";
        const string BrunoOramudaSfx = "Bruno/Sfx/S_oramuda_st";
        const string BrunoStandRushSfx = "Bruno/Sfx/S_std_rush";
        const string BrunoSlamSwingSfx = "Bruno/Sfx/S_std_swing05";
        const string BrunoBarrageHitSmallSfx = "Bruno/Sfx/S_hit_std_S";
        const string BrunoBarrageHitMedSfx = "Bruno/Sfx/S_hit_std_M";
        const string BrunoArrivederciShatterSfx = "Bruno/Sfx/arrivederci_shatter";

        static readonly Color BrunoAirLockGold = new Color(1.00f, 0.86f, 0.30f, 0.92f);
        static readonly Color BrunoAirLockArrivederci = new Color(0.32f, 0.82f, 1.00f, 0.96f);

        sealed class ArrivederciShatterState
        {
            public int UnitId;
            public BrunoBodyZipperVfx.BodyZipperHandle Handle;
            public bool SawDead;
            public float GraceRemaining;
            public Vector3 OriginWorld;
        }

        struct PendingArrivederciShatter
        {
            public int UnitId;
            public int CasterId;
            public Vector3 ImpactDir;
            public Vector3 BurstWorld;
            public float ClockScale;
        }

        BrunoZipperVfx arrivederciShatterSparks;
        BrunoBodyZipperVfx arrivederciShatterVfx;
        BrunoKatakanaVfx arrivederciShatterKata;
        readonly Dictionary<int, ArrivederciShatterState> zipperShatteredUnits = new Dictionary<int, ArrivederciShatterState>(4);
        readonly List<int> zipperShatterCleanupScratch = new List<int>(4);
        readonly List<PendingArrivederciShatter> pendingArrivederciShatters = new List<PendingArrivederciShatter>(4);

        bool IsUnitZipperShattered(int unitId) => zipperShatteredUnits.ContainsKey(unitId);

        void EnsureArrivederciShatterHost()
        {
            if (arrivederciShatterSparks == null) arrivederciShatterSparks = new BrunoZipperVfx();
            if (arrivederciShatterVfx == null) arrivederciShatterVfx = new BrunoBodyZipperVfx(null, arrivederciShatterSparks);
            if (arrivederciShatterKata == null) arrivederciShatterKata = new BrunoKatakanaVfx();
        }

        void TriggerBrunoArrivederciShatter(int victimId, Vector3 impactDir, Vector3 burstWorld, float clockScale, int casterId)
        {
            if (victimId < 0 || IsUnitZipperShattered(victimId)) return;
            for (int i = 0; i < pendingArrivederciShatters.Count; i++)
                if (pendingArrivederciShatters[i].UnitId == victimId) return;
            pendingArrivederciShatters.Add(new PendingArrivederciShatter
            {
                UnitId = victimId,
                CasterId = casterId,
                ImpactDir = impactDir,
                BurstWorld = burstWorld,
                ClockScale = Mathf.Clamp(clockScale, 0.1f, 2.0f),
            });
        }

        void StepBrunoArrivederciShatters()
        {
            bool hideForPhase = IsBisectionHiddenForPhase();
            if (pendingArrivederciShatters.Count > 0)
            {
                for (int i = 0; i < pendingArrivederciShatters.Count; i++)
                {
                    if (hideForPhase) continue;
                    var req = pendingArrivederciShatters[i];
                    if ((uint)req.UnitId >= (uint)entries.Count || IsUnitZipperShattered(req.UnitId)) continue;
                    var entry = entries[req.UnitId];
                    var unit = entry?.CurrentUnit ?? ResolveDrawnUnit(req.UnitId);
                    if (entry?.Transform == null || unit == null || entry.HiddenByFog || entry.HiddenInSky) continue;
                    ExecuteBrunoArrivederciShatter(entry, unit, req);
                }
                pendingArrivederciShatters.Clear();
            }

            if (zipperShatteredUnits.Count > 0)
            {
                zipperShatterCleanupScratch.Clear();
                foreach (var kv in zipperShatteredUnits)
                {
                    int id = kv.Key;
                    var st = kv.Value;
                    var entry = id >= 0 && id < entries.Count ? entries[id] : null;
                    var unit = entry?.CurrentUnit;

                    bool restore = entry == null || entry.Transform == null || unit == null;
                    if (!restore)
                    {
                        if (IsUnitDeadForDecapitation(unit)) st.SawDead = true;
                        else if (st.SawDead) restore = true;
                        else
                        {
                            if (!wasWorldPaused && frameDt > 0f) st.GraceRemaining -= frameDt;
                            if (st.GraceRemaining <= 0f) restore = true;
                        }
                    }

                    if (restore)
                    {
                        zipperShatterCleanupScratch.Add(id);
                        continue;
                    }

                    bool visible = !hideForPhase && (!FogOfWarView.IsActive || IsPointVisible(WorldScale.ToSim(st.OriginWorld)));
                    arrivederciShatterVfx?.SetShatterVisible(st.Handle, visible);
                }

                for (int i = 0; i < zipperShatterCleanupScratch.Count; i++)
                {
                    int id = zipperShatterCleanupScratch[i];
                    if (zipperShatteredUnits.TryGetValue(id, out var st))
                    {
                        arrivederciShatterVfx?.RemoveShatter(st.Handle);
                        zipperShatteredUnits.Remove(id);
                    }
                    RestoreBisectedUnitMesh(id);
                }
            }

            if (arrivederciShatterVfx != null || arrivederciShatterSparks != null || arrivederciShatterKata != null)
            {
                float dt = wasWorldPaused ? 0f : frameDt * (boundClient?.World?.GlobalTimeScale ?? 1f);
                arrivederciShatterVfx?.Step(dt);
                arrivederciShatterSparks?.Step(dt, Camera.main);
                arrivederciShatterKata?.Step(dt, Camera.main);
            }
        }

        void ExecuteBrunoArrivederciShatter(Entry victimEntry, Unit victimUnit, in PendingArrivederciShatter req)
        {
            if (victimEntry?.Transform == null || victimUnit == null || victimEntry.Renderers == null) return;
            EnsureArrivederciShatterHost();

            Vector3 savedPos = victimEntry.Transform.position;
            Quaternion savedRot = victimEntry.Transform.rotation;

            // Sample an upright/hit pose so the 7 sliced zipper chunks are crisp and dramatic even if death clip started collapsing.
            if (victimEntry.Animation != null)
            {
                string poseClip = ResolveClip(victimEntry.Animation, "knockback")
                    ?? ResolveClip(victimEntry.Animation, "hurt")
                    ?? ResolveClip(victimEntry.Animation, "stand")
                    ?? ResolveClip(victimEntry.Animation, "idle")
                    ?? ResolveClip(victimEntry.Animation, "lancer2_idle");
                var st = poseClip != null ? victimEntry.Animation[poseClip] : null;
                if (st != null)
                {
                    float sampleTime = Mathf.Min(st.length * 0.22f, Mathf.Max(0f, st.length - 0.02f));
                    victimEntry.Bodygroups?.ApplyAt(st.clip, sampleTime);
                    victimEntry.Animation.Play(poseClip);
                    st.time = sampleTime;
                    victimEntry.Animation.Sample();
                }
            }

            float groundY = WorldScale.GroundY(savedPos.x, savedPos.z);
            float bakeY = Mathf.Max(savedPos.y, groundY + 0.72f);
            Vector3 bakePos = new Vector3(savedPos.x, bakeY, savedPos.z);
            victimEntry.Transform.position = bakePos;

            Vector3 frontDir = victimEntry.Transform.forward;
            frontDir.y = 0f;
            if (frontDir.sqrMagnitude < 1e-4f) frontDir = Vector3.forward;
            else frontDir.Normalize();

            Vector3 blowDir = new Vector3(req.ImpactDir.x, 0f, req.ImpactDir.z);
            if (blowDir.sqrMagnitude < 1e-4f) blowDir = -frontDir;
            else blowDir.Normalize();

            // Temporarily ensure opaque hero materials when baking translucent/stealthed units.
            bool swappedMats = false;
            Material[][] savedTranslucentMats = null;
            if (victimEntry.UsingTranslucentMaterials && victimEntry.DefaultMaterials != null)
            {
                swappedMats = true;
                savedTranslucentMats = new Material[victimEntry.Renderers.Length][];
                for (int r = 0; r < victimEntry.Renderers.Length; r++)
                {
                    var rend = victimEntry.Renderers[r];
                    if (rend == null || r >= victimEntry.DefaultMaterials.Length || victimEntry.DefaultMaterials[r] == null) continue;
                    savedTranslucentMats[r] = rend.sharedMaterials;
                    rend.sharedMaterials = victimEntry.DefaultMaterials[r];
                }
            }

            Vector3 burstPos = bakePos + Vector3.up * 0.85f;
            float clockScale = req.ClockScale;
            int casterId = req.CasterId;
            var handle = arrivederciShatterVfx.SpawnArrivederciShatter(
                victimEntry.Transform,
                victimEntry.Renderers,
                victimEntry.Ring,
                frontDir,
                blowDir,
                tensionDur: 0.22f,
                burstForce: 4.15f,
                toothScale: 0.40f,
                onBurst: () =>
                {
                    if (IsBisectionHiddenForPhase()) return;
                    if (!FogOfWarView.IsActive || IsPointVisible(WorldScale.ToSim(burstPos)))
                    {
                        PlayPositionalSound(BrunoArrivederciShatterSfx, burstPos, clockScale, casterId, volumeScale: 1.30f);
                        arrivederciShatterKata?.SpawnImpactBurst(burstPos, heavy: true, scale: 1.32f);
                    }
                },
                manageSourceRenderers: false);

            if (swappedMats && savedTranslucentMats != null)
            {
                for (int r = 0; r < victimEntry.Renderers.Length; r++)
                    if (victimEntry.Renderers[r] != null && savedTranslucentMats[r] != null)
                        victimEntry.Renderers[r].sharedMaterials = savedTranslucentMats[r];
            }

            victimEntry.Transform.SetPositionAndRotation(savedPos, savedRot);
            if (!handle.IsValid) return;

            zipperShatteredUnits[victimUnit.Id] = new ArrivederciShatterState
            {
                UnitId = victimUnit.Id,
                Handle = handle,
                SawDead = IsUnitDeadForDecapitation(victimUnit),
                GraceRemaining = 0.55f,
                OriginWorld = bakePos,
            };

            victimEntry.MeshHidden = true;
            if (victimEntry.Bodygroups != null) victimEntry.Bodygroups.SetMeshHidden(true, victimEntry.Renderers);
            else
            {
                for (int r = 0; r < victimEntry.Renderers.Length; r++)
                    if (victimEntry.Renderers[r] != null && victimEntry.Renderers[r] != victimEntry.Ring)
                        victimEntry.Renderers[r].enabled = false;
            }
        }

        void ClearBrunoArrivederciShatters()
        {
            pendingArrivederciShatters.Clear();
            foreach (var id in zipperShatteredUnits.Keys) RestoreBisectedUnitMesh(id);
            zipperShatteredUnits.Clear();
            arrivederciShatterVfx?.Dispose();
            arrivederciShatterVfx = null;
            arrivederciShatterSparks?.Dispose();
            arrivederciShatterSparks = null;
            arrivederciShatterKata?.Dispose();
            arrivederciShatterKata = null;
        }

        bool ShowBrunoTStandAction(Entry e, BrunoStandLoadoutView sv, Simulation drawnWorld, Unit unit, BrunoStandCore core, BrunoStandAction action, bool actionChanged)
        {
            var owner = drawnWorld?.GetUnit(unit.OwnerUnitId);
            switch (action)
            {
                case BrunoStandAction.OverheadSlam:
                {
                    var t = BrunoT.Of(owner);
                    if (actionChanged)
                        PlayBrunoStandClip(e, unit, "attack_3", 1.35f, Mathf.Max(0.45f, core.ActionRemaining));
                    if (t != null && t.Phase == BrunoTPhase.SlamWindup)
                    {
                        float hM = t.StartHeight * WorldScale.MetersPerUnit + 0.45f;
                        sv.LastVerticalOffset = hM;
                        sv.LastPitchDeg = 18f;
                        sv.LastForwardOffset = -0.10f;
                    }
                    else if (t != null && t.Phase == BrunoTPhase.SlamDrop)
                    {
                        float hM = t.StartHeight * WorldScale.MetersPerUnit + 0.40f;
                        float p = Mathf.Clamp01(t.PhaseElapsed / Mathf.Max(0.04f, t.SlamDropDuration));
                        sv.LastVerticalOffset = Mathf.Lerp(hM, 0.05f, p * p);
                        sv.LastPitchDeg = Mathf.Lerp(22f, 10f, p);
                        sv.LastForwardOffset = Mathf.Lerp(-0.10f, 0.05f, p);
                    }
                    else
                    {
                        sv.LastVerticalOffset = 0.05f;
                    }
                    return core.ActionRemaining > 0f;
                }
                case BrunoStandAction.ArrivederciBarrage:
                {
                    var arr = BrunoTArrivederci.Of(owner);
                    if (arr == null || arr.Phase != BrunoArrivederciPhase.Barrage)
                    {
                        ClearActionClip(e);
                        return false;
                    }
                    string clip = ResolveClip(e.Animation, "ari_loop") ?? ResolveClip(e.Animation, "spell_channel_one");
                    if (clip != null)
                    {
                        var st = e.Animation[clip];
                        if (st != null) st.wrapMode = WrapMode.Loop;
                        if (actionChanged || e.Clip != clip || !e.Animation.IsPlaying(clip))
                        {
                            e.ActionBaseRate = 2.35f;
                            e.ActionRemaining = 0.20f;
                            e.PlayOutRate = -1f;
                            PlayFromStart(e, clip, 2.35f * unit.TimeScale, unit.TimeScale);
                        }
                        else
                        {
                            e.ActionRemaining = Mathf.Max(e.ActionRemaining, 0.16f);
                        }
                    }
                    // Track the hovering victim's live elevation so Sticky Fingers' upward fists stay buried right in the victim's torso!
                    Unit victim = arr.VictimId >= 0 ? drawnWorld?.GetUnit(arr.VictimId) : null;
                    float vFootY = victim != null ? drawnWorld.UnitHeight(victim) * WorldScale.MetersPerUnit : 1.30f;
                    sv.LastVerticalOffset = Mathf.Max(-0.15f, vFootY - 0.75f);
                    sv.LastPitchDeg = -18f;
                    sv.LastForwardOffset = 0.38f;
                    return core.ActionRemaining > 0f;
                }
                case BrunoStandAction.ArrivederciFinish:
                {
                    var arr = BrunoTArrivederci.Of(owner);
                    if (actionChanged)
                    {
                        string fin = ResolveClip(e.Animation, "attack_heavy") ?? ResolveClip(e.Animation, "gha_finish");
                        if (fin != null)
                            PlayBrunoStandClip(e, unit, fin, 1.30f, Mathf.Max(0.55f, core.ActionRemaining));
                    }
                    Unit victim = arr != null && arr.VictimId >= 0 ? drawnWorld?.GetUnit(arr.VictimId) : null;
                    float vFootY = victim != null ? drawnWorld.UnitHeight(victim) * WorldScale.MetersPerUnit : 1.75f;
                    sv.LastVerticalOffset = Mathf.Max(0.10f, vFootY - 0.90f);
                    sv.LastPitchDeg = -8f;
                    sv.LastForwardOffset = -0.35f;
                    return core.ActionRemaining > 0f;
                }
                default:
                    return false;
            }
        }

        sealed partial class BrunoLoadoutView
        {
            public BrunoTPhase LastTPhase;
            public BrunoArrivederciPhase LastArrPhase;
            public bool ArrFinisherLanded;
            public BrunoZipperVfx.ZipperHandle ArrDiveZipper;
            public BrunoZipperVfx.ZipperHandle ArrVictimZipper;
            public AudioSource ArrVoiceSource;
            public AudioLowPassFilter ArrVoiceLowPass;
            public bool ArrVoicePaused;
            public float ArrVictimFlinchRemaining;
            public float ArrVictimFlinchSign = 1f;
            public int ArrBarrageSoundSeq;
            public LineRenderer AirborneLockRing;

            void EnsureBrunoTOverlays()
            {
                if (OverlayRoot == null || AirborneLockRing != null) return;
                AirborneLockRing = CreateBrunoLine(OverlayRoot.transform, "AirborneLockRing", 0.085f, loop: true);
            }

            void HideBrunoTOverlays()
            {
                SetLineActive(AirborneLockRing, false);
            }

            void EnsureArrVoiceSource(Vector3 worldPos)
            {
                if (ArrVoiceSource == null)
                {
                    var go = new GameObject("BrunoArrivederciVoice") { hideFlags = HideFlags.DontSave };
                    go.transform.position = worldPos;
                    ArrVoiceSource = go.AddComponent<AudioSource>();
                    ArrVoiceSource.playOnAwake = false;
                    ArrVoiceSource.loop = false;
                    ArrVoiceSource.spatialBlend = 1f;
                    ArrVoiceSource.rolloffMode = AudioRolloffMode.Linear;
                    ArrVoiceSource.minDistance = 14f;
                    ArrVoiceSource.maxDistance = 105f;
                    ArrVoiceLowPass = go.AddComponent<AudioLowPassFilter>();
                    ArrVoiceLowPass.enabled = false;
                }
                else
                {
                    ArrVoiceSource.transform.position = worldPos;
                }
            }

            void PlayManagedArrVoice(string clipPath, Vector3 worldPos, float unitTimeScale, float volumeScale, bool worldPaused)
            {
                var clip = LoadClip(clipPath, defaultIkkiFolder: true);
                if (clip == null) return;
                EnsureArrVoiceSource(worldPos);
                ArrVoiceSource.Stop();
                ArrVoiceSource.clip = clip;
                ArrVoiceSource.volume = GameSettings.Current.SfxVolume * volumeScale;
                ViewClock.ApplyBulletTimeAudio(ArrVoiceSource, null, ArrVoiceLowPass, unitTimeScale);
                ArrVoiceSource.Play();
                ArrVoicePaused = worldPaused;
                if (worldPaused) ArrVoiceSource.Pause();
            }

            void StopManagedArrVoice()
            {
                if (ArrVoiceSource != null && ArrVoiceSource.isPlaying)
                    ArrVoiceSource.Stop();
                ArrVoicePaused = false;
            }

            void MarkBrunoTSeen(bool resetActive)
            {
                if (!resetActive) return;
                LastTPhase = BrunoTPhase.None;
                LastArrPhase = BrunoArrivederciPhase.None;
                ArrFinisherLanded = false;
                ArrDiveZipper = default;
                ArrVictimZipper = default;
                ArrVictimFlinchRemaining = 0f;
                ArrBarrageSoundSeq = 0;
                airborneLockGroundCache.Invalidate();
                StopManagedArrVoice();
                HideBrunoTOverlays();
            }

            void CleanupBrunoT()
            {
                LastTPhase = BrunoTPhase.None;
                LastArrPhase = BrunoArrivederciPhase.None;
                ArrFinisherLanded = false;
                ArrDiveZipper = default;
                ArrVictimZipper = default;
                ArrVictimFlinchRemaining = 0f;
                ArrBarrageSoundSeq = 0;
                airborneLockGroundCache.Invalidate();
                if (ArrVoiceSource != null)
                {
                    Destroy(ArrVoiceSource.gameObject);
                    ArrVoiceSource = null;
                    ArrVoiceLowPass = null;
                }
                AirborneLockRing = null;
            }

            readonly BrunoGroundRingCache airborneLockGroundCache = new BrunoGroundRingCache();

            public bool HasBrunoTAirborneOverlay(Simulation drawnWorld, Unit unit)
            {
                if (drawnWorld == null || unit == null || !unit.IsAlive) return false;
                var t = BrunoT.Of(unit);
                if (t == null || t.Phase != BrunoTPhase.None) return false;
                var arr = t.ArrivederciForm;
                if (arr != null && arr.Phase != BrunoArrivederciPhase.None) return false;
                bool isArr = arr != null && t.Stacks >= t.MaxStacks;
                if (!isArr && !t.IsReady) return false;
                if (isArr && !arr.IsReady) return false;
                if (BrunoStandController.Of(unit)?.IsStandStunned(drawnWorld) == true) return false;
                float radius = isArr ? arr.EffectiveCastRadius(unit) : t.EffectiveCastRadius(unit);
                int lvl = isArr ? arr.EffectiveCombatLevel(unit) : t.EffectiveCombatLevel(unit);
                return BrunoT.FindNearestAirborneEnemy(drawnWorld, unit, radius, lvl) != null;
            }

            public void SyncBrunoTOverlays(UnitViews owner, Simulation drawnWorld, Unit unit)
            {
                var t = BrunoT.Of(unit);
                if (t == null) return;
                var arr = t.ArrivederciForm;
                bool isArr = arr != null && t.Stacks >= t.MaxStacks;
                float radius = isArr ? arr.EffectiveCastRadius(unit) : t.EffectiveCastRadius(unit);
                int lvl = isArr ? arr.EffectiveCombatLevel(unit) : t.EffectiveCombatLevel(unit);
                var target = BrunoT.FindNearestAirborneEnemy(drawnWorld, unit, radius, lvl);
                if (target == null) return;

                EnsureBrunoTOverlays();
                Vector3 ground = WorldScale.ToWorld(target.Position);
                airborneLockGroundCache.EnsureSampled(ground, band0R: 1.05f, moveEpsilon: 0.02f);
                float pulse = 1f + 0.09f * Mathf.Sin(OverlayPhase * 10.5f);
                Color col = isArr ? BrunoAirLockArrivederci : BrunoAirLockGold;
                SetLineActive(AirborneLockRing, true);
                SetLineColor(AirborneLockRing, col, BrunoAirLockGold);
                DrawBrunoCircle(AirborneLockRing, ground, Vector3.up, 1.05f * pulse, 32, OverlayPhase * 2.4f,
                    sampleVisualGround: true, groundCache: airborneLockGroundCache);
            }

            public bool SyncBrunoTAnims(UnitViews owner, Entry e, Simulation drawnWorld, Unit unit, bool hidden, bool sameTeam, float dt)
            {
                if (ArrVictimFlinchRemaining > 0f)
                    ArrVictimFlinchRemaining = Mathf.Max(0f, ArrVictimFlinchRemaining - dt);

                if (ArrVoiceSource != null)
                {
                    if (owner.wasWorldPaused && ArrVoiceSource.isPlaying)
                    {
                        ArrVoiceSource.Pause();
                        ArrVoicePaused = true;
                    }
                    else if (!owner.wasWorldPaused && ArrVoicePaused)
                    {
                        ArrVoiceSource.UnPause();
                        ArrVoicePaused = false;
                    }
                    if (ArrVoiceSource.isPlaying && e.Transform != null)
                    {
                        ArrVoiceSource.transform.position = e.Transform.position;
                        ViewClock.ApplyBulletTimeAudio(ArrVoiceSource, null, ArrVoiceLowPass, unit.TimeScale);
                    }
                }

                var t = BrunoT.Of(unit);
                var arr = BrunoTArrivederci.Of(unit);
                bool acting = false;

                if (t != null && unit.IsAlive && t.Phase != BrunoTPhase.None)
                {
                    acting = true;
                    if (LastTPhase == BrunoTPhase.None && !hidden && e.Animation != null)
                    {
                        string clip = ResolveClip(e.Animation, "stand_command") ?? ResolveClip(e.Animation, "spell_2");
                        if (clip != null)
                        {
                            e.ActionBaseRate = 1.65f;
                            e.ActionRemaining = t.SlamWindup + t.SlamDropDuration + 0.20f;
                            e.PlayOutRate = 1.2f;
                            PlayFromStart(e, clip, 1.65f * unit.TimeScale, unit.TimeScale);
                        }
                    }
                    LastTPhase = t.Phase;
                }
                else
                {
                    LastTPhase = BrunoTPhase.None;
                }

                if (arr != null && unit.IsAlive && arr.Phase != BrunoArrivederciPhase.None)
                {
                    acting = true;
                    if (ArrDiveZipper.IsValid)
                    {
                        bool vis = sameTeam || owner.IsPointVisible(arr.DiveOrigin);
                        ZipperVfx.SetVisible(ArrDiveZipper, vis);
                        ZipperVfx.SetIgnoreFow(ArrDiveZipper, sameTeam);
                    }
                    if (ArrVictimZipper.IsValid)
                    {
                        bool vis = sameTeam || owner.IsPointVisible(arr.VictimPos);
                        ZipperVfx.SetVisible(ArrVictimZipper, vis);
                        ZipperVfx.SetIgnoreFow(ArrVictimZipper, sameTeam);
                    }

                    if (arr.Phase == BrunoArrivederciPhase.Dive)
                    {
                        ArrFinisherLanded = false;
                        if (LastArrPhase != BrunoArrivederciPhase.Dive && !hidden && e.Animation != null)
                        {
                            string diveClip = ResolveClip(e.Animation, "spell_5") ?? ResolveClip(e.Animation, "zipper_dive_start");
                            if (diveClip != null)
                            {
                                float clipLen = e.Animation[diveClip] != null ? e.Animation[diveClip].length : 1.13f;
                                float rate = Mathf.Clamp(clipLen / Mathf.Max(0.15f, arr.DiveDuration), 1.0f, 3.6f);
                                e.ActionBaseRate = rate;
                                e.ActionRemaining = arr.DiveDuration + 0.08f;
                                e.PlayOutRate = -1f;
                                PlayFromStart(e, diveClip, rate * unit.TimeScale, unit.TimeScale);
                            }
                        }
                    }
                    else if (arr.Phase == BrunoArrivederciPhase.Barrage)
                    {
                        ArrFinisherLanded = false;
                        // Real bone-driven rise out of the floor zipper (zipper_escape -> stand_command), no stiff elevator sink!
                        LastDiveSinkOffset = 0f;
                        if (!hidden && e.Animation != null)
                        {
                            float riseEndSec = Mathf.Max(0.45f, arr.BarrageDuration * 0.72f);
                            float emergeSec = riseEndSec * 0.16f;
                            float vaultSec = riseEndSec * 0.36f;
                            if (arr.PhaseElapsed < riseEndSec)
                            {
                                string riseClip = ResolveClip(e.Animation, "zipper_escape") ?? ResolveClip(e.Animation, "zipper_dive_end");
                                if (riseClip != null)
                                {
                                    if (LastArrPhase != BrunoArrivederciPhase.Barrage || e.Clip != riseClip)
                                        PlayFromStart(e, riseClip, 0f, unit.TimeScale, fadeOverride: 0f);
                                    var st = e.Animation[riseClip];
                                    if (st != null)
                                    {
                                        float tSec = arr.PhaseElapsed;
                                        float normT;
                                        if (tSec < emergeSec)
                                        {
                                            // Hand & shoulders begin emerging from the floor zipper while Sticky Fingers opens the barrage.
                                            normT = Mathf.Lerp(0.00f, 0.12f, tSec / Mathf.Max(0.05f, emergeSec));
                                        }
                                        else if (tSec < vaultSec)
                                        {
                                            // Crisp hand-vault out of the zipper into a low wide lunge.
                                            normT = Mathf.Lerp(0.12f, 0.54f, (tSec - emergeSec) / Mathf.Max(0.05f, vaultSec - emergeSec));
                                        }
                                        else
                                        {
                                            // Both feet planted — Bruno rises cleanly to full height before the Arrivederci callout.
                                            float s = Mathf.Clamp01((tSec - vaultSec) / Mathf.Max(0.05f, riseEndSec - vaultSec));
                                            s = s * s * (3f - 2f * s);
                                            normT = Mathf.Lerp(0.54f, 0.99f, s);
                                        }
                                        st.wrapMode = WrapMode.ClampForever;
                                        st.time = normT * st.length;
                                        st.speed = 0f;
                                        e.Animation.Sample();
                                    }
                                    e.ActionBaseRate = 0f;
                                    e.ActionRemaining = 0.25f;
                                }
                            }
                            else
                            {
                                string cmdClip = ResolveClip(e.Animation, "stand_command") ?? ResolveClip(e.Animation, "spell_2");
                                if (cmdClip != null)
                                {
                                    if (e.Clip != cmdClip)
                                    {
                                        e.ActionBaseRate = 1.45f;
                                        e.ActionRemaining = Mathf.Max(0.28f, arr.BarrageDuration - arr.PhaseElapsed + 0.12f);
                                        PlayFromStart(e, cmdClip, 1.45f * unit.TimeScale, unit.TimeScale, fadeOverride: 0.12f);
                                    }
                                    else
                                    {
                                        e.ActionRemaining = Mathf.Max(e.ActionRemaining, 0.16f);
                                    }
                                }
                            }
                        }
                    }
                    else if (arr.Phase == BrunoArrivederciPhase.FinisherWindup)
                    {
                        LastDiveSinkOffset = 0f;
                        if (LastArrPhase != BrunoArrivederciPhase.FinisherWindup && !hidden && e.Animation != null)
                        {
                            string clip = ResolveClip(e.Animation, "taunt") ?? ResolveClip(e.Animation, "gha_finish");
                            if (clip != null)
                            {
                                e.ActionBaseRate = 1.35f;
                                e.ActionRemaining = arr.FinisherWindupDuration + 0.36f;
                                PlayFromStart(e, clip, 1.35f * unit.TimeScale, unit.TimeScale, fadeOverride: 0.10f);
                                e.PlayOutRate = 1.10f;
                            }
                        }
                    }
                    LastArrPhase = arr.Phase;
                }
                else
                {
                    if (LastArrPhase != BrunoArrivederciPhase.None)
                    {
                        if (ArrVictimZipper.IsValid)
                        {
                            ZipperVfx.BeginClose(ArrVictimZipper, 0.28f);
                            ArrVictimZipper = default;
                        }
                        if (ArrDiveZipper.IsValid)
                        {
                            ZipperVfx.BeginClose(ArrDiveZipper, 0.22f);
                            ArrDiveZipper = default;
                        }
                        // If Arrivederci was interrupted before the finisher impact landed, stop voice & hero pose cleanly!
                        if (!ArrFinisherLanded)
                        {
                            StopManagedArrVoice();
                            ClearActionClip(e);
                        }
                    }
                    ArrFinisherLanded = false;
                    LastArrPhase = BrunoArrivederciPhase.None;
                }

                return acting;
            }

            bool OnBrunoTAbilityCue(UnitViews owner, Entry e, Unit unit, in SimEvent ev, bool own, bool hidden)
            {
                var t = BrunoT.Of(unit);
                var arr = BrunoTArrivederci.Of(unit);
                int tIdx = t != null ? IndexOfAbility(unit, t) : -1;
                int arrIdx = arr != null ? IndexOfAbility(unit, arr) : -1;

                if (tIdx >= 0 && ev.AbilityIndex == tIdx)
                {
                    BrunoT.UnpackCue(ev.SecondaryId, out int cue, out _);
                    Vector3 worldPos = WorldScale.ToWorld(ev.Position);
                    bool posVisible = !hidden || owner.IsPointVisible(ev.Position);
                    EnsureVfx();

                    switch (cue)
                    {
                        case BrunoT.CueSlamStart:
                            if (posVisible)
                            {
                                owner.PlayPositionalSound(BrunoStandSwingSfx, worldPos + Vector3.up * 1.6f, unit.TimeScale, unit.Id, volumeScale: 1.0f);
                                owner.PlayPositionalSound((ev.Id & 1u) == 0u ? BrunoSkillVoice1 : BrunoSkillVoice2,
                                    e.Transform != null ? e.Transform.position : worldPos, unit.TimeScale, unit.Id, volumeScale: 0.85f);
                                ZipperVfx.SpawnBurstSparks(worldPos + Vector3.up * 1.8f, Vector3.up, Vector3.forward, 12, 1.05f);
                            }
                            break;
                        case BrunoT.CueSlamStrike:
                            if (posVisible)
                            {
                                owner.PlayPositionalSound(BrunoSlamSwingSfx, worldPos + Vector3.up * 1.4f, unit.TimeScale, unit.Id, volumeScale: 1.15f);
                                ZipperVfx.SpawnBurstSparks(worldPos + Vector3.up * 1.5f, Vector3.down, Vector3.forward, 14, 1.12f);
                            }
                            break;
                        case BrunoT.CueSlamImpact:
                            if (posVisible)
                            {
                                owner.PlayPositionalSound(BrunoGroundHitSfx, worldPos, unit.TimeScale, unit.Id, volumeScale: 1.25f);
                                owner.PlayPositionalSound(BrunoStandHitHeavySfx, worldPos + Vector3.up * 0.4f, unit.TimeScale, unit.Id, volumeScale: 1.18f);
                                ZipperVfx.SpawnBurstSparks(worldPos + Vector3.up * 0.25f, Vector3.up, Vector3.forward, 26, 1.42f);
                                KatakanaVfx.SpawnImpactBurst(worldPos + Vector3.up * 0.75f, heavy: true, scale: 1.18f);
                                if (own) FollowCamera.Shake(3.6f, 0.15f);
                            }
                            break;
                    }
                    return true;
                }

                if (arrIdx >= 0 && ev.AbilityIndex == arrIdx)
                {
                    BrunoTArrivederci.UnpackCue(ev.SecondaryId, out int cue, out int victimId);
                    Vector3 worldPos = WorldScale.ToWorld(ev.Position);
                    bool posVisible = !hidden || owner.IsPointVisible(ev.Position)
                        || (arr != null && owner.IsPointVisible(arr.VictimPos));
                    EnsureVfx();

                    switch (cue)
                    {
                        case BrunoTArrivederci.CueDiveStart:
                        {
                            Vector3 fwd = arr != null
                                ? new Vector3(arr.LaunchDir.X, 0f, arr.LaunchDir.Y)
                                : (e.Transform != null ? e.Transform.forward : Vector3.forward);
                            if (fwd.sqrMagnitude < 1e-4f) fwd = Vector3.forward;
                            fwd.Normalize();

                            Vector3 diveW = WorldScale.ToWorld(arr != null ? arr.DiveOrigin : ev.Position);
                            diveW.y = BrunoZipperVfx.SampleGroundConformed(diveW.x, diveW.z);
                            Vector3 victimW = WorldScale.ToWorld(arr != null ? arr.VictimPos : ev.Position);
                            victimW.y = BrunoZipperVfx.SampleGroundConformed(victimW.x, victimW.z);
                            Vector3 emergeW = WorldScale.ToWorld(arr != null ? arr.EmergePos : ev.Position);
                            Vector3 linearCenter = Vector3.Lerp(emergeW, victimW, 0.52f);
                            linearCenter.y = BrunoZipperVfx.SampleGroundConformed(linearCenter.x, linearCenter.z);

                            float victimZipperHold = arr != null
                                ? arr.DiveDuration + arr.BarrageDuration + arr.FinisherWindupDuration + 0.30f
                                : 2.40f;
                            ArrDiveZipper = ZipperVfx.SpawnGroundZipper(diveW, fwd,
                                length: 2.35f, maxHalfWidth: 0.52f,
                                openDur: 0.12f, holdDur: arr != null ? arr.DiveDuration : 0.28f, closeDur: 0.20f,
                                toothScale: 0.96f, curveBend: 0f, sampleGround: true);
                            // Terrain-conforming linear zipper spanning cleanly under both Bruno and the enemy (never breaks on curbs!).
                            ArrVictimZipper = ZipperVfx.SpawnGroundZipper(linearCenter, fwd,
                                length: 2.95f, maxHalfWidth: 0.56f,
                                openDur: 0.16f, holdDur: victimZipperHold, closeDur: 0.24f,
                                toothScale: 1.02f, curveBend: 0f, sampleGround: true);

                            ZipperVfx.SetIgnoreFow(ArrDiveZipper, LastSameTeam);
                            ZipperVfx.SetIgnoreFow(ArrVictimZipper, LastSameTeam);

                            if (posVisible)
                            {
                                owner.PlayPositionalSound(BrunoZipperOpenSfx, diveW, unit.TimeScale, unit.Id, volumeScale: 1.12f);
                                owner.PlayPositionalSound(BrunoZipperEnterSfx, victimW, unit.TimeScale, unit.Id, volumeScale: 1.15f);
                                ZipperVfx.SpawnBurstSparks(diveW + Vector3.up * 0.20f, Vector3.up, fwd, 14, 1.10f);
                                ZipperVfx.SpawnBurstSparks(victimW + Vector3.up * 0.25f, Vector3.up, fwd, 18, 1.25f);
                                KatakanaVfx.SpawnZipperCue(victimW + Vector3.up * 0.45f, fwd, count: 2, scale: 1.08f);
                            }
                            break;
                        }
                        case BrunoTArrivederci.CueBarrageStart:
                        {
                            ArrBarrageSoundSeq = 0;
                            if (posVisible)
                            {
                                Vector3 fwd = arr != null ? new Vector3(arr.LaunchDir.X, 0f, arr.LaunchDir.Y) : Vector3.forward;
                                owner.PlayPositionalSound(BrunoZipperExitSfx, worldPos, unit.TimeScale, unit.Id, volumeScale: 1.12f);
                                owner.PlayPositionalSound(BrunoStandRushSfx, worldPos + Vector3.up * 0.8f, unit.TimeScale, unit.Id, volumeScale: 0.92f);
                                PlayManagedArrVoice(BrunoAriVoiceLoopSfx, worldPos + Vector3.up * 1.1f, unit.TimeScale, 1.12f, owner.wasWorldPaused);
                                ZipperVfx.SpawnBurstSparks(worldPos + Vector3.up * 0.35f, Vector3.up, fwd, 20, 1.28f);
                                KatakanaVfx.SpawnAriBarrage(worldPos + Vector3.up * 0.65f, fwd, count: 3, scale: 1.05f);
                            }
                            break;
                        }
                        case BrunoTArrivederci.CueBarrageHit:
                        {
                            ArrVictimFlinchRemaining = 0.10f;
                            ArrVictimFlinchSign = -ArrVictimFlinchSign;
                            int seq = ArrBarrageSoundSeq++;
                            if (posVisible)
                            {
                                float prog = arr != null ? Mathf.Clamp01(arr.PhaseElapsed / Mathf.Max(0.1f, arr.BarrageDuration)) : 0.5f;
                                Vector3 hitW = worldPos + Vector3.up * (1.85f + 0.70f * prog);
                                Vector3 fwd = arr != null ? new Vector3(arr.LaunchDir.X, 0f, arr.LaunchDir.Y) : Vector3.forward;
                                owner.PlayPositionalSound((seq & 1) == 0 ? BrunoBarrageHitSmallSfx : BrunoBarrageHitMedSfx,
                                    hitW, unit.TimeScale, unit.Id, volumeScale: 0.85f);
                                if (seq % 5 == 0)
                                    owner.PlayPositionalSound(BrunoOramudaSfx, hitW, unit.TimeScale, unit.Id, volumeScale: 0.72f);
                                ZipperVfx.SpawnBurstSparks(hitW, Vector3.up, fwd, 7, 0.92f);
                                if (seq % 2 == 0)
                                    KatakanaVfx.SpawnAriBarrage(hitW - Vector3.up * 0.45f, fwd, count: 2, scale: 0.95f);
                                if (own) FollowCamera.Shake(1.05f, 0.05f);
                            }
                            break;
                        }
                        case BrunoTArrivederci.CueArrivederciVoice:
                        {
                            // Cut "ARI ARI ARI..." cleanly right before Bruno delivers the iconic "ARRIVEDERCI!" callout!
                            StopManagedArrVoice();
                            if (posVisible)
                            {
                                PlayManagedArrVoice(BrunoArrivederciVoiceSfx, worldPos + Vector3.up * 1.3f, unit.TimeScale, 1.30f, owner.wasWorldPaused);
                                ZipperVfx.SpawnBurstSparks(worldPos + Vector3.up * 1.2f, Vector3.up, Vector3.forward, 16, 1.22f);
                                KatakanaVfx.SpawnMenacingAura(worldPos + Vector3.up * 0.8f, radius: 0.95f, count: 3, scale: 0.95f);
                            }
                            break;
                        }
                        case BrunoTArrivederci.CueFinisherImpact:
                        case BrunoTArrivederci.CueFinisherKillShatter:
                        {
                            ArrFinisherLanded = true;
                            bool lethalShatter = cue == BrunoTArrivederci.CueFinisherKillShatter;
                            Vector3 fwd = arr != null
                                ? new Vector3(arr.LaunchDir.X, 0f, arr.LaunchDir.Y)
                                : (e.Transform != null ? e.Transform.forward : Vector3.forward);
                            if (fwd.sqrMagnitude < 1e-4f) fwd = Vector3.forward;
                            fwd.Normalize();

                            if (ArrVictimZipper.IsValid)
                            {
                                ZipperVfx.BeginClose(ArrVictimZipper, 0.28f);
                                ArrVictimZipper = default;
                            }

                            if (posVisible)
                            {
                                Vector3 hitW = worldPos + Vector3.up * 2.45f;
                                owner.PlayPositionalSound(BrunoFinisherHitSfx, hitW, unit.TimeScale, unit.Id, volumeScale: 1.28f);
                                owner.PlayPositionalSound(BrunoStandHitHeavySfx, hitW, unit.TimeScale, unit.Id, volumeScale: 1.25f);
                                ZipperVfx.SpawnBurstSparks(hitW, Vector3.up, fwd, lethalShatter ? 34 : 28, lethalShatter ? 1.55f : 1.40f);
                                KatakanaVfx.SpawnImpactBurst(hitW + Vector3.up * 0.35f, heavy: true, scale: lethalShatter ? 1.38f : 1.25f);
                                if (own) FollowCamera.Shake(lethalShatter ? 5.6f : 4.8f, lethalShatter ? 0.22f : 0.18f);
                            }

                            if (lethalShatter && victimId >= 0)
                                owner.TriggerBrunoArrivederciShatter(victimId, fwd, worldPos, unit.TimeScale, unit.Id);
                            break;
                        }
                    }
                    return true;
                }

                return false;
            }

            void OnBrunoTLateUpdate(UnitViews owner, Entry e)
            {
                var unit = e.CurrentUnit;
                if (unit == null || !unit.IsAlive) return;

                // Pose the victim cleanly during base T slam drop!
                var t = BrunoT.Of(unit);
                if (t != null && t.Phase != BrunoTPhase.None && t.VictimId >= 0 && t.VictimId < owner.entries.Count)
                {
                    var ve = owner.entries[t.VictimId];
                    if (ve?.Transform != null && ve.CurrentUnit != null && ve.CurrentUnit.IsAlive && !ve.HiddenByFog)
                    {
                        var vFwd = new Vector3(ve.CurrentUnit.Facing.X, 0f, ve.CurrentUnit.Facing.Y);
                        if (vFwd.sqrMagnitude < 1e-4f) vFwd = Vector3.forward;
                        float tilt = t.Phase == BrunoTPhase.SlamDrop ? 38f : 16f;
                        ve.Transform.rotation = Quaternion.LookRotation(vFwd.normalized, Vector3.up) * Quaternion.Euler(tilt, 0f, 0f);
                        SampleVictimClip(ve, ResolveVictimAirborneClip(ve.Animation), t.Phase == BrunoTPhase.SlamDrop ? 0.42f : 0.18f);
                    }
                }

                // Pose the suspended victim during Arrivederci's 3-second upward barrage (jolting on every punch!).
                var arr = BrunoTArrivederci.Of(unit);
                if (arr != null && arr.Phase != BrunoArrivederciPhase.None && arr.VictimId >= 0 && arr.VictimId < owner.entries.Count)
                {
                    var ve = owner.entries[arr.VictimId];
                    if (ve?.Transform != null && ve.CurrentUnit != null && ve.CurrentUnit.IsAlive && !ve.HiddenByFog)
                    {
                        Vector3 fwd = new Vector3(arr.LaunchDir.X, 0f, arr.LaunchDir.Y);
                        if (fwd.sqrMagnitude < 1e-4f) fwd = Vector3.forward;
                        fwd.Normalize();
                        float flinchU = Mathf.Clamp01(ArrVictimFlinchRemaining / 0.14f);
                        float pitch = -12f - flinchU * 10f;
                        float roll = ArrVictimFlinchSign * flinchU * 9f;
                        ve.Transform.rotation = Quaternion.LookRotation(-fwd, Vector3.up) * Quaternion.Euler(pitch, 0f, roll);
                        SampleVictimClip(ve, ResolveVictimAirborneClip(ve.Animation), 0.18f + flinchU * 0.25f);
                    }
                }
            }
        }
    }
}
