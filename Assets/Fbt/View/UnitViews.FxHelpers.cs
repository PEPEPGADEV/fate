using System.Collections.Generic;
using Fbt.Core;
using UnityEngine;

namespace Fbt.View
{
    public sealed partial class UnitViews
    {
        readonly HashSet<int> cinematicHiddenBarUnits = new HashSet<int>();
        readonly HashSet<int> cinematicHiddenOutlineUnits = new HashSet<int>();
        readonly HashSet<int> cinematicHiddenMeshUnits = new HashSet<int>();

        void BeginCinematicChromeFrame()
        {
            cinematicHiddenBarUnits.Clear();
            cinematicHiddenOutlineUnits.Clear();
            cinematicHiddenMeshUnits.Clear();
        }

        internal void HideCinematicChromeFor(int unitId, bool hideBar = true, bool hideOutline = true)
        {
            if (unitId < 0) return;
            if (hideBar) cinematicHiddenBarUnits.Add(unitId);
            if (hideOutline) cinematicHiddenOutlineUnits.Add(unitId);
        }

        internal void HideCinematicMeshFor(int unitId)
        {
            if (unitId < 0) return;
            cinematicHiddenMeshUnits.Add(unitId);
            if (unitId < entries.Count)
            {
                var e = entries[unitId];
                if (e != null && !e.MeshHidden)
                {
                    e.MeshHidden = true;
                    if (e.Bodygroups != null) e.Bodygroups.SetMeshHidden(true, e.Renderers);
                    else if (e.Renderers != null) foreach (var r in e.Renderers) if (r != null) r.enabled = false;
                }
            }
        }

        internal bool IsCinematicMeshHidden(int unitId) =>
            unitId >= 0 && cinematicHiddenMeshUnits.Contains(unitId);

        internal GameObject GetUnitModelPrefab(int unitId) =>
            (uint)unitId < (uint)entries.Count ? entries[unitId]?.ModelPrefab : null;

        internal bool IsOverheadBarHidden(int unitId) =>
            unitId >= 0 && cinematicHiddenBarUnits.Contains(unitId);

        void FilterCinematicStatusOutlines()
        {
            if (cinematicHiddenOutlineUnits.Count == 0) return;
            foreach (int u in cinematicHiddenOutlineUnits)
            {
                if ((uint)u < (uint)entries.Count && entries[u].StunFx != null)
                {
                    entries[u].StunFx.Destroy();
                    entries[u].StunFx = null;
                }
            }
            if (statusDrawList.Count == 0) return;
            for (int i = statusDrawList.Count - 1; i >= 0; i--)
            {
                var r = statusDrawList[i].Renderers;
                for (int u = 0; u < entries.Count; u++)
                {
                    if (entries[u].Renderers == r && cinematicHiddenOutlineUnits.Contains(u))
                    {
                        statusDrawList.RemoveAt(i);
                        break;
                    }
                }
            }
        }

        internal static bool NeedsHeroSnapTurn(Unit unit) =>
            CreateLoadoutViewForUnit(unit)?.SnapsTurn(unit) == true;

        void ClearWorldAndOverlayFx()
        {
            HoverOutlineRenderFeature.ClearStatusEntries();
            HoverOutlineRenderFeature.ClearTranslucentEntries();
            ClearGroundDecals();
            HoverOutlineRenderFeature.ClearRendSpace();
            HoverOutlineRenderFeature.ClearNoirAim();
            HoverOutlineRenderFeature.ClearChromaticSever();
            HoverOutlineRenderFeature.ClearDelusionDecay();
            MapSky.Current?.SetLocalDelusionDecay(0f);
            FuyukiWinterTheme.SetDelusionMaterialSwapRequired(MapWorld.Current, false);
            delusionWorldAudio.Clear();
            wasDelusionDecayRendered = false;
            delusionShatterRemaining = 0f;
            ActiveFirstPersonCamera = default;
            FirstPersonHiddenUnitId = -1;
            FirstPersonHitmarkerAlpha = 0f;
            FirstPersonHitmarkerHeadshot = false;
            FirstPersonHeadshotBannerAlpha = 0f;
            FirstPersonTargetLock = FirstPersonLockKind.None;
            FirstPersonLockedTargetDistance = -1f;
            ClearRendSpaceWorldFx();
            ClearLeiHengWorldFx();
            ClearLeiHengTargetStatusFx();
            ClearHeiWorldFx();
            ClearBillyWorldFx();
            ClearRicardoWorldFx();
            ClearDecapitations();
            ClearBisections();
            ClearBrunoArrivederciShatters();
            ClearTeterivBeerFx();
            HideShiroWorldVisuals();
            ClearProjectilePoseTracks();
        }

        void LateUpdate()
        {
            int perfTok = PerfSpikeTracker.BeginScope(PerfScope.Units);
            try
            {
                StepVespaComboPoses();
                StepLiShuwenTPoses();
                StepDecapitations();
                StepBisections();
                StepBrunoArrivederciShatters();
                StepVespaMangRings();
                StepVespaShinAuras();
                StepBillyBulletTrails(wasWorldPaused);
                for (int i = 0; i < entries.Count; i++)
                {
                    var lv = entries[i].LoadoutView;
                    if (lv == null) continue;
                    try { lv.OnLateUpdate(this, entries[i], i); }
                    catch (System.Exception ex) { Debug.LogException(ex, this); }
                }
                // Sample after all cross-unit pose adjustments, including holds and cinematic moves.
                foreach (var e in entries)
                    e.Double?.CopyPose(e);
                TohnoMansionEventView.ApplyAtmosphereIfActive();
                AngraMainyuEventView.ApplyAtmosphereIfActive();
            }
            finally
            {
                PerfSpikeTracker.EndScope(PerfScope.Units, perfTok);
            }
        }

        void TriggerHeroEyeLasers(
            ref EyeLaserRig rig,
            EyeLaserStyle style,
            Entry e,
            Unit unit,
            in EyeLaserAnchor anchor,
            float durationSec = EyeLaserRig.DefaultDuration)
        {
            if (e == null || e.Transform == null || unit == null || !unit.IsAlive) return;
            EnsureSharedLeiHengVfxAssets();
            rig ??= new EyeLaserRig(style);
            block ??= new MaterialPropertyBlock();
            rig.Trigger(e.Transform, lhQuadMesh, lhSpriteAlphaMat, lhSpriteAddMat, lhRingAddMat, durationSec);
            var cam = Camera.main;
            Quaternion camRot = cam != null ? cam.transform.rotation : Quaternion.identity;
            Vector3 fallbackFwd = GetLeiHengForward(e, unit);
            rig.Update(
                e.Transform,
                in anchor,
                fallbackFwd,
                e.HeadHeight,
                visible: true,
                cam, camRot,
                dt: 0f,
                clock: Mathf.Max(0.01f, unit.TimeScale),
                block);
            Vector3 facePos = anchor.HeadBone != null
                ? anchor.HeadBone.position + fallbackFwd * 0.25f
                : e.Transform.position + Vector3.up * (e.HeadHeight > 0.2f ? e.HeadHeight : 1.95f) + fallbackFwd * 0.25f;
            SpawnLeiHengFlashLight(unit.Id, facePos, rig.FlashLightColor, 4.6f, 4.8f, 0.30f);
        }

        void StepHeroEyeLasers(
            EyeLaserRig rig,
            Entry e,
            int entryIndex,
            Unit unit,
            bool aliveVisible,
            in EyeLaserAnchor anchor,
            Camera cam,
            Quaternion camRot)
        {
            if (rig == null || !rig.IsActive) return;
            if (unit == null || !unit.IsAlive || e == null || e.Transform == null)
            {
                rig.Stop();
                return;
            }
            block ??= new MaterialPropertyBlock();
            float clock = ResolveUnitClock(entryIndex);
            float dt = wasWorldPaused ? 0f : frameDt * clock;
            Vector3 fallbackFwd = GetLeiHengForward(e, unit);
            rig.Update(
                e.Transform,
                in anchor,
                fallbackFwd,
                e.HeadHeight,
                aliveVisible,
                cam, camRot,
                dt, clock,
                block);
        }

        internal static string ResolveIdleClip(Simulation world, Unit unit, Animation anim) =>
            ResolveIdleClip(world, unit, anim, null);

        static string ResolveIdleClip(Simulation world, Unit unit, Animation anim, IUnitLoadoutView view)
        {
            string clip = (view ?? CreateLoadoutViewForUnit(unit))?.ResolveIdleClip(world, unit, anim);
            if (!string.IsNullOrEmpty(clip)) return clip;
            if (anim != null && anim["lancer2_idle"] != null && anim["lancer2_idle_true"] != null)
                return IsVespaInCombat(world, unit) ? "lancer2_idle" : "lancer2_idle_true";
            return "stand";
        }

        internal static string ResolveWalkClip(Unit unit, Animation anim, out float speedMult) =>
            ResolveWalkClip(null, unit, anim, out speedMult, null);

        internal static string ResolveWalkClip(Simulation world, Unit unit, Animation anim, out float speedMult) =>
            ResolveWalkClip(world, unit, anim, out speedMult, null);

        static string ResolveWalkClip(Simulation world, Unit unit, Animation anim, out float speedMult, IUnitLoadoutView view)
        {
            var lv = view ?? CreateLoadoutViewForUnit(unit);
            if (lv != null)
            {
                string clip = lv.ResolveWalkClip(world, unit, anim, out speedMult);
                if (!string.IsNullOrEmpty(clip)) return clip;
            }
            if (anim != null && anim["lancer2_walk"] != null && anim["lancer2_walk1"] != null)
            {
                float moveSpeed = unit != null ? unit.CurrentMoveSpeed : 320f;
                if (moveSpeed >= 500f) { speedMult = 1.5f; return "lancer2_walk1"; }
                speedMult = Mathf.Clamp(moveSpeed / 320f, 0.75f, 1.5f);
                return "lancer2_walk";
            }
            speedMult = 1f;
            return "walk";
        }

        internal static Vector3 HitPos(Entry e, float fallbackHeight = 0.9f) =>
            e.HitLocation != null ? e.HitLocation.position : e.Transform.position + Vector3.up * fallbackHeight;

        internal static bool SyncLoopEffect(
            ref VfxPlayer.Effect fx, bool active, string path, int clockUnitId,
            Vector3 pos, Quaternion rot, bool destroyOnEnd = false,
            System.Action<VfxPlayer.Effect> onSpawn = null)
        {
            bool spawned = false;
            if (active)
            {
                if (fx == null || !fx.IsAlive)
                {
                    fx = VfxPlayer.Play(path, pos, rot);
                    if (fx != null)
                    {
                        fx.BindClock(clockUnitId);
                        onSpawn?.Invoke(fx);
                        spawned = true;
                    }
                }
                fx?.SetControlPoint(0, pos, rot);
            }
            else if (fx != null)
            {
                if (destroyOnEnd) fx.Destroy();
                else if (fx.IsAlive) fx.Stop();
                fx = null;
            }
            return spawned;
        }

        internal static AudioClip LoadClip(string name, bool defaultIkkiFolder = false)
        {
            if (string.IsNullOrEmpty(name)) return null;
            if (!soundClips.TryGetValue(name, out var clip))
            {
                string path = defaultIkkiFolder && !name.Contains("/") ? "Audio/Ikki/" + name : "Audio/" + name;
                clip = Resources.Load<AudioClip>(path);
                soundClips[name] = clip;
                if (clip == null && defaultIkkiFolder) Debug.LogWarning($"Missing ability audio: {name}");
            }
            if (clip != null && clip.loadType != AudioClipLoadType.Streaming && clip.loadState == AudioDataLoadState.Unloaded)
                clip.LoadAudioData();
            return clip;
        }

        internal static AudioSource ConfigureAudioSource(AudioSource source, bool spatial, float minDist = 12f, float maxDist = 95f, int priority = -1)
        {
            source.playOnAwake = false;
            if (priority >= 0) source.priority = priority;
            source.spatialBlend = spatial ? 1f : 0f;
            source.dopplerLevel = 0f;
            if (spatial)
            {
                source.rolloffMode = AudioRolloffMode.Linear;
                source.minDistance = minDist;
                source.maxDistance = maxDist;
            }
            return source;
        }

        internal static AudioSource AddAudioSource(GameObject host, bool spatial, float minDist = 12f, float maxDist = 95f, int priority = 64)
        {
            audioSourceMutationVersion++;
            return ConfigureAudioSource(host.AddComponent<AudioSource>(), spatial, minDist, maxDist, priority);
        }

        static IUnitLoadoutView CreateLoadoutView(string loadout) => loadout switch
        {
            Loadouts.Ikki => new IkkiLoadoutView(),
            Loadouts.Zenitsu => new ZenitsuLoadoutView(),
            Loadouts.Vespa => new VespaLoadoutView(),
            Loadouts.LiShuwen => new LiShuwenLoadoutView(),
            Loadouts.LeiHeng => new LeiHengLoadoutView(),
            Loadouts.Valencina => new ValencinaLoadoutView(),
            Loadouts.MetalBat => new MetalBatLoadoutView(),
            Loadouts.Hei => new HeiLoadoutView(),
            Loadouts.Billy => new BillyLoadoutView(),
            Loadouts.Ricardo => new RicardoLoadoutView(),
            Loadouts.Bruno => new BrunoLoadoutView(),
            Loadouts.BrunoStand => new BrunoStandLoadoutView(),
            Loadouts.Rohan => new RohanLoadoutView(),
            Loadouts.RohanStand => new RohanStandLoadoutView(),
            Loadouts.Kira => new KiraLoadoutView(KiraViewRole.Hero),
            Loadouts.KiraStand => new KiraLoadoutView(KiraViewRole.Stand),
            Loadouts.SheerHeartAttack => new KiraLoadoutView(KiraViewRole.SheerHeartAttack),
            Loadouts.Okada => new OkadaLoadoutView(),
            Loadouts.RyougiShiki => new RyougiShikiLoadoutView(),
            Loadouts.Hassan => new HassanLoadoutView(),
            Loadouts.KnifeTrap => new HassanTrapView(),
            Loadouts.TohnoShiki => new TohnoShikiLoadoutView(),
            Loadouts.Kiritsugu or Loadouts.Rin or Loadouts.Ilyasviel or Loadouts.Len or Loadouts.Shiro or Loadouts.DarkSakura or Loadouts.HeraclesSummon => new MasterLoadoutView(),
            Loadouts.Pepsiman => new PepsimanUnitView(),
            Loadouts.PepsiVending or Loadouts.ColaVending => new PepsimanVendingView(),
            Loadouts.BigPepsiCanVehicle => new BigPepsiCanView(),
            _ => null,
        };

        internal static string PickRandomNoRepeat(string[] pool, ref int lastIdx)
        {
            if (pool == null || pool.Length == 0) return null;
            int count = pool.Length, idx = Random.Range(0, count);
            if (count > 1 && idx == lastIdx) idx = (idx + 1 + Random.Range(0, count - 1)) % count;
            lastIdx = idx;
            return pool[idx];
        }

        static IUnitLoadoutView CreateLoadoutViewForUnit(Unit unit)
        {
            if (unit == null) return null;
            if (unit.Loadout == Loadouts.Ikki || IkkiT.Of(unit) != null) return new IkkiLoadoutView();
            if (unit.Loadout == Loadouts.Zenitsu || ZenitsuD.Of(unit) != null) return new ZenitsuLoadoutView();
            if (unit.Loadout == Loadouts.Vespa || VespaD.Of(unit) != null) return new VespaLoadoutView();
            if (unit.Loadout == Loadouts.LiShuwen || LiShuwenR.Of(unit) != null) return new LiShuwenLoadoutView();
            if (unit.Loadout == Loadouts.LeiHeng || LeiHengD.Of(unit) != null) return new LeiHengLoadoutView();
            if (unit.Loadout == Loadouts.MetalBat || MetalBatD.Of(unit) != null) return new MetalBatLoadoutView();
            if (unit.Loadout == Loadouts.Hei || HeiD.Of(unit) != null) return new HeiLoadoutView();
            if (unit.Loadout == Loadouts.Billy || BillyD.Of(unit) != null) return new BillyLoadoutView();
            if (unit.Loadout == Loadouts.Ricardo || RicardoD.Of(unit) != null) return new RicardoLoadoutView();
            if (unit.Loadout == Loadouts.Bruno || BrunoD.Of(unit) != null) return new BrunoLoadoutView();
            if (unit.Loadout == Loadouts.BrunoStand || BrunoStandCore.Of(unit) != null) return new BrunoStandLoadoutView();
            if (unit.Loadout == Loadouts.Rohan || RohanStandController.Of(unit) != null) return new RohanLoadoutView();
            if (unit.Loadout == Loadouts.RohanStand || RohanStandCore.Of(unit) != null) return new RohanStandLoadoutView();
            if (unit.Loadout == Loadouts.Kira || KiraStandController.Of(unit) != null) return new KiraLoadoutView(KiraViewRole.Hero);
            if (unit.Loadout == Loadouts.KiraStand || KiraStandCore.Of(unit) != null) return new KiraLoadoutView(KiraViewRole.Stand);
            if (unit.Loadout == Loadouts.SheerHeartAttack) return new KiraLoadoutView(KiraViewRole.SheerHeartAttack);
            if (unit.Loadout == Loadouts.Okada || OkadaD.Of(unit) != null) return new OkadaLoadoutView();
            if (unit.Loadout == Loadouts.RyougiShiki || RyougiShikiD.Of(unit) != null) return new RyougiShikiLoadoutView();
            if (unit.Loadout == Loadouts.Hassan || HassanD.Of(unit) != null) return new HassanLoadoutView();
            if (unit.Loadout == Loadouts.KnifeTrap) return new HassanTrapView();
            if (unit.Loadout == Loadouts.TohnoShiki) return new TohnoShikiLoadoutView();
            if (unit.Loadout == Loadouts.Valencina || ValencinaD.Of(unit) != null) return new ValencinaLoadoutView();
            if (unit.Kind == UnitKind.Master || unit.Loadout == Loadouts.HeraclesSummon) return new MasterLoadoutView();
            if (unit.Loadout == Loadouts.Pepsiman) return new PepsimanUnitView();
            if (unit.Loadout == Loadouts.PepsiVending || unit.Loadout == Loadouts.ColaVending)
                return new PepsimanVendingView();
            if (unit.Loadout == Loadouts.BigPepsiCanVehicle) return new BigPepsiCanView();
            return null;
        }

        static void EnsureLoadoutViewForUnit(Entry e, Unit unit) => e.LoadoutView ??= CreateLoadoutViewForUnit(unit);

        internal GameObject GetPreviewPrefab(string loadout) => loadout switch
        {
            Loadouts.Zenitsu or Loadouts.Vespa or Loadouts.LiShuwen or Loadouts.LeiHeng or Loadouts.MetalBat or Loadouts.Hei or Loadouts.Billy or Loadouts.Ricardo or Loadouts.Bruno or Loadouts.Rohan or Loadouts.TohnoShiki or Loadouts.Valencina or Loadouts.Kira or Loadouts.KiraStand or Loadouts.SheerHeartAttack or Loadouts.Okada or Loadouts.RyougiShiki or Loadouts.Hassan => ResolveHeroPrefab(loadout),
            Loadouts.Kiritsugu => kiritsuguModel != null ? kiritsuguModel : unitModel,
            Loadouts.Rin => rinModel != null ? rinModel : unitModel,
            Loadouts.Ilyasviel => ilyasvielModel != null ? ilyasvielModel : unitModel,
            Loadouts.Len => lenModel != null ? lenModel : unitModel,
            Loadouts.Shiro => shiroModel != null ? shiroModel : unitModel,
            Loadouts.DarkSakura => darkSakuraModel != null ? darkSakuraModel : unitModel,
            Loadouts.AngraGrail => angraGrailModel != null ? angraGrailModel : unitModel,
            _ => unitModel,
        };

        /// <summary>Starts an action clip at <paramref name="startSec"/>; it runs for <paramref name="duration"/> unit seconds, then at <paramref name="playOutRate"/> until an order.</summary>
        internal static void PlayActionClipAt(Entry e, Unit unit, string clip, float startSec, float duration,
            float rate, float playOutRate, bool ignoresStun = false, bool ignoresInterrupt = false, float fade = 0f)
        {
            if (e?.Animation == null || e.Animation[clip] == null) return;
            var st = e.Animation[clip];
            float clampedTime = Mathf.Clamp(startSec, 0f, st.length);
            e.Clip = clip;
            e.ActionRemaining = duration;
            e.ActionBaseRate = rate;
            e.PlayOutRate = playOutRate;
            e.ActionIgnoresStun = ignoresStun;
            e.ActionIgnoresInterrupt = ignoresInterrupt;
            e.Bodygroups?.ApplyAt(st.clip, clampedTime);
            if (fade > 0f && !e.Animation.IsPlaying(clip)) e.Animation.CrossFade(clip, fade);
            else
            {
                e.Animation.Stop();
                e.Animation.Play(clip);
            }
            st.time = clampedTime;
            st.speed = rate * unit.TimeScale;
            e.Animation.Sample();
        }

        const int MaxLightningVoices = 12;
        const float ComboLightningVisualDuration = 0.9f;
        readonly List<AudioSource> lightningPool = new List<AudioSource>();
        readonly List<AudioLowPassFilter> lightningLowPassPool = new List<AudioLowPassFilter>();
        readonly List<int> lightningOwners = new List<int>();
        readonly List<float> lightningBaseVolumes = new List<float>();
        readonly List<float> lightningTimeScales = new List<float>();
        readonly List<float> lightningPitchScales = new List<float>();
        readonly List<bool> lightningBypassMuffle = new List<bool>();
        int nextLightningVoice;

        struct MuffledAudioState
        {
            public float BaseVolume;
            public float LastAppliedVolume;
            public bool Seen;
        }

        sealed class CachedMuffleEntry
        {
            public readonly List<AudioSource> Sources = new List<AudioSource>(8);
            public AudioLowPassFilter RootLowPass;
            public bool HasRootAudio;
            public int LastChildCount = -1;
            public int LastRefreshFrame = -1000;
            public int LastAudioMutationVersion = -1;
            public AudioSource LastAudio;
            public AudioSource LastVoiceAudio;
            public AudioSource LastStrashilkaWaitAudio;
            public AudioSource LastComboMusic;
        }

        const int MuffleCacheRefreshIntervalFrames = 30;
        static int audioSourceMutationVersion;
        readonly Dictionary<AudioSource, MuffledAudioState> muffledAudioSources = new Dictionary<AudioSource, MuffledAudioState>(32);
        readonly Dictionary<Transform, CachedMuffleEntry> muffleEntryCache = new Dictionary<Transform, CachedMuffleEntry>(32);
        readonly List<Transform> muffleCacheStale = new List<Transform>(16);
        readonly List<AudioSource> muffleAudioStale = new List<AudioSource>(16);
        readonly List<AudioLowPassFilter> envRootLowPasses = new List<AudioLowPassFilter>(16);

        /// <summary>
        /// Rollback-safe deduplicator for legacy monotonic <c>Last*Tick</c> markers on abilities:
        /// suppresses re-triggered visuals when client prediction shifts an already-shown event within <paramref name="shiftWindowTicks"/>.
        /// Prefer emitting <see cref="Fbt.Core.SimEvent"/> via <see cref="PredictedEventFilter"/> for new skills.
        /// </summary>
        internal static bool ConsumePredictedTick(long tick, bool usePredicted, ref long seen, int shiftWindowTicks = 6)
        {
            if (tick < seen) seen = tick;
            if (tick <= seen) return false;
            bool shifted = usePredicted && seen >= 0 && tick - seen < shiftWindowTicks;
            seen = tick;
            return !shifted;
        }

        AudioSource CreateLightningVoice()
        {
            var voiceGo = new GameObject("Positional ability sound");
            voiceGo.transform.SetParent(transform);
            var source = AddAudioSource(voiceGo, spatial: true, priority: 140);
            var lowPass = voiceGo.AddComponent<AudioLowPassFilter>();
            lowPass.cutoffFrequency = 22000f;
            lowPass.lowpassResonanceQ = 1.15f;
            lowPass.enabled = false;
            lightningPool.Add(source);
            lightningLowPassPool.Add(lowPass);
            lightningOwners.Add(-1);
            lightningBaseVolumes.Add(1f);
            lightningTimeScales.Add(1f);
            lightningPitchScales.Add(1f);
            lightningBypassMuffle.Add(false);
            return source;
        }

        internal void PlayPositionalSound(string clipPath, Vector3 position, float unitTimeScale = 1f, int unitId = -1, float volumeScale = 1f, float minDist = 12f, float maxDist = 95f, bool spatial = true, bool bypassEnvironmentMuffle = false, float pitchScale = 1f)
        {
            if (string.IsNullOrEmpty(clipPath)) return;
            if (PhantomSounds.ShouldSuppressRealSound()) return;
            var clip = LoadClip(clipPath, defaultIkkiFolder: true);
            if (clip == null) return;
            int idx = -1;
            for (int i = 0; i < lightningPool.Count; i++)
                if (lightningPool[i] != null && !lightningPool[i].isPlaying) { idx = i; break; }
            if (idx < 0)
            {
                if (lightningPool.Count < MaxLightningVoices) { CreateLightningVoice(); idx = lightningPool.Count - 1; }
                else
                {
                    for (int n = 0; n < lightningPool.Count; n++)
                    {
                        int candidate = (nextLightningVoice + n) % lightningPool.Count;
                        if (candidate >= lightningBypassMuffle.Count || !lightningBypassMuffle[candidate])
                        {
                            idx = candidate;
                            nextLightningVoice = candidate + 1;
                            break;
                        }
                    }
                    if (idx < 0) idx = nextLightningVoice++ % lightningPool.Count;
                }
            }
            var source = lightningPool[idx];
            lightningOwners[idx] = unitId;
            float baseVol = GameSettings.Current.SfxVolume * volumeScale;
            lightningBaseVolumes[idx] = baseVol;
            lightningTimeScales[idx] = unitTimeScale;
            lightningPitchScales[idx] = pitchScale;
            lightningBypassMuffle[idx] = bypassEnvironmentMuffle;
            ConfigureAudioSource(source, spatial, minDist, maxDist);
            source.transform.position = position;
            float mansionSfx = 1f, mansionCutoff = 22000f;
            bool mansionMuffled = !bypassEnvironmentMuffle
                && ViewClock.EvaluateMansionSourceMuffle(position, out mansionSfx, out mansionCutoff);
            source.volume = bypassEnvironmentMuffle
                ? baseVol
                : baseVol * ViewClock.EnvironmentSfxScale * (mansionMuffled ? mansionSfx : 1f);
            var lp = lightningLowPassPool[idx];
            ViewClock.ApplyBulletTimeAudio(null, null, lp, unitTimeScale, allowEnvironmentMuffle: !bypassEnvironmentMuffle);
            if (mansionMuffled && lp != null)
            {
                float effCutoff = lp.enabled ? Mathf.Min(lp.cutoffFrequency, mansionCutoff) : mansionCutoff;
                if (!lp.enabled) lp.enabled = true;
                if (Mathf.Abs(lp.cutoffFrequency - effCutoff) > 1e-3f) lp.cutoffFrequency = effCutoff;
            }
            source.pitch = ViewClock.EffectiveAudioPitch(unitTimeScale) * pitchScale;
            source.clip = clip;
            source.Play();
            if (wasWorldPaused) source.Pause();
        }

        void ApplyEnvironmentAudioMuffle()
        {
            float muffle = ViewClock.EnvironmentMuffle;
            bool globalMuffle = muffle > 0.0005f;
            bool mansionAcoustic = ViewClock.MansionFoWAcousticActive;
            if (!globalMuffle && !mansionAcoustic)
            {
                if (muffledAudioSources.Count > 0 || envRootLowPasses.Count > 0)
                    RestoreEnvironmentAudioMuffle();
                if (ViewClock.MentalDistortion01 > 0.001f)
                {
                    for (int i = 0; i < lightningPool.Count; i++)
                    {
                        var src = lightningPool[i];
                        if (src == null || !src.isPlaying) continue;
                        float ts = lightningOwners[i] >= 0 ? ResolveUnitClock(lightningOwners[i]) : lightningTimeScales[i];
                        float pitchScale = i < lightningPitchScales.Count ? lightningPitchScales[i] : 1f;
                        float targetPitch = ViewClock.EffectiveAudioPitch(ts) * pitchScale;
                        if (Mathf.Abs(src.pitch - targetPitch) > 1e-3f) src.pitch = targetPitch;
                    }
                }
                return;
            }

            float globalSfxScale = globalMuffle ? ViewClock.EnvironmentSfxScale : 1f;
            float globalMusicScale = globalMuffle ? ViewClock.EnvironmentMusicScale : 1f;
            float globalCutoff = globalMuffle ? ViewClock.EffectiveEnvironmentLowPassCutoff() : 22000f;

            // Mark all tracked sources unseen for this frame so destroyed/inactive ones are pruned cleanly.
            muffleAudioStale.Clear();
            foreach (var kv in muffledAudioSources) muffleAudioStale.Add(kv.Key);
            for (int i = 0; i < muffleAudioStale.Count; i++)
            {
                var key = muffleAudioStale[i];
                var st = muffledAudioSources[key];
                st.Seen = false;
                muffledAudioSources[key] = st;
            }

            int frame = Time.frameCount;
            int mutVer = audioSourceMutationVersion;
            for (int i = 0; i < entries.Count; i++)
            {
                var e = entries[i];
                if (e == null || e.Transform == null) continue;
                float unitScale = e.CurrentUnit != null ? e.CurrentUnit.TimeScale : 1f;
                bool foggedInMansion = mansionAcoustic && e.HiddenByFog;
                bool needUnitMuffle = globalMuffle || foggedInMansion;
                ViewClock.ApplyBulletTimeAudio(e.Audio, e.StrashilkaWaitAudio ?? e.VoiceAudio, e.AudioLowPass, unitScale);
                if (foggedInMansion && e.AudioLowPass != null)
                {
                    float lpCutoff = e.AudioLowPass.enabled
                        ? Mathf.Min(e.AudioLowPass.cutoffFrequency, ViewClock.MansionFoggedLowPassCutoff)
                        : ViewClock.MansionFoggedLowPassCutoff;
                    if (!e.AudioLowPass.enabled) e.AudioLowPass.enabled = true;
                    if (Mathf.Abs(e.AudioLowPass.cutoffFrequency - lpCutoff) > 1e-3f)
                        e.AudioLowPass.cutoffFrequency = lpCutoff;
                }

                var tr = e.Transform;
                if (!needUnitMuffle)
                {
                    if (muffleEntryCache.TryGetValue(tr, out var visCached) && visCached.RootLowPass != null && visCached.RootLowPass.enabled)
                        visCached.RootLowPass.enabled = false;
                    continue;
                }

                bool firstSeen = !muffleEntryCache.TryGetValue(tr, out var cached);
                if (firstSeen)
                {
                    cached = new CachedMuffleEntry();
                    muffleEntryCache[tr] = cached;
                }

                int childCount = tr.childCount;
                bool needsRefresh = firstSeen
                    || cached.LastChildCount != childCount
                    || cached.LastAudioMutationVersion != mutVer
                    || (frame - cached.LastRefreshFrame) >= MuffleCacheRefreshIntervalFrames
                    || cached.LastAudio != e.Audio
                    || cached.LastVoiceAudio != e.VoiceAudio
                    || cached.LastStrashilkaWaitAudio != e.StrashilkaWaitAudio
                    || cached.LastComboMusic != e.ComboMusic;

                if (needsRefresh)
                {
                    cached.Sources.Clear();
                    tr.GetComponentsInChildren(true, cached.Sources);
                    bool hasRoot = false;
                    var rootGo = tr.gameObject;
                    for (int s = 0; s < cached.Sources.Count; s++)
                    {
                        var src = cached.Sources[s];
                        if (src != null && src.gameObject == rootGo)
                        {
                            hasRoot = true;
                            break;
                        }
                    }
                    cached.HasRootAudio = hasRoot;
                    cached.LastChildCount = childCount;
                    cached.LastRefreshFrame = firstSeen ? frame - (i % MuffleCacheRefreshIntervalFrames) : frame;
                    cached.LastAudioMutationVersion = mutVer;
                    cached.LastAudio = e.Audio;
                    cached.LastVoiceAudio = e.VoiceAudio;
                    cached.LastStrashilkaWaitAudio = e.StrashilkaWaitAudio;
                    cached.LastComboMusic = e.ComboMusic;
                }

                float unitSfxScale = globalSfxScale * (foggedInMansion ? ViewClock.MansionFoggedSfxScale : 1f);
                float unitMusicScale = foggedInMansion ? 0f : globalMusicScale;
                float unitCutoff = foggedInMansion
                    ? Mathf.Min(globalCutoff, ViewClock.MansionFoggedLowPassCutoff)
                    : globalCutoff;

                var sources = cached.Sources;
                for (int s = 0; s < sources.Count; s++)
                {
                    var src = sources[s];
                    if (src == null) continue;
                    float factor = src == e.ComboMusic ? unitMusicScale : unitSfxScale;
                    ApplyMuffleToSource(src, factor);
                }

                if (cached.HasRootAudio)
                {
                    var rootLp = cached.RootLowPass;
                    if (rootLp == null)
                    {
                        rootLp = tr.GetComponent<AudioLowPassFilter>();
                        if (rootLp == null)
                        {
                            rootLp = tr.gameObject.AddComponent<AudioLowPassFilter>();
                            rootLp.lowpassResonanceQ = 1.15f;
                        }
                        cached.RootLowPass = rootLp;
                    }
                    if (!envRootLowPasses.Contains(rootLp)) envRootLowPasses.Add(rootLp);
                    if (!rootLp.enabled) rootLp.enabled = true;
                    rootLp.cutoffFrequency = unitCutoff;
                }
            }

            if (muffleEntryCache.Count > entries.Count + 16)
                PruneMuffleEntryCache();

            for (int i = 0; i < lightningPool.Count; i++)
            {
                var src = lightningPool[i];
                if (src == null || !src.isPlaying) continue;
                bool bypass = i < lightningBypassMuffle.Count && lightningBypassMuffle[i];
                float mSfx = 1f, mCutoff = 22000f;
                bool mansionSrcMuffled = !bypass && mansionAcoustic
                    && ViewClock.EvaluateMansionSourceMuffle(src.transform.position, out mSfx, out mCutoff);
                float effSfx = bypass ? 1f : globalSfxScale * (mansionSrcMuffled ? mSfx : 1f);
                src.volume = lightningBaseVolumes[i] * effSfx;
                float ts = lightningOwners[i] >= 0 ? ResolveUnitClock(lightningOwners[i]) : lightningTimeScales[i];
                float pitchScale = i < lightningPitchScales.Count ? lightningPitchScales[i] : 1f;
                var lp = lightningLowPassPool[i];
                ViewClock.ApplyBulletTimeAudio(null, null, lp, ts, allowEnvironmentMuffle: !bypass);
                if (mansionSrcMuffled && lp != null)
                {
                    float effCutoff = lp.enabled ? Mathf.Min(lp.cutoffFrequency, mCutoff) : mCutoff;
                    if (!lp.enabled) lp.enabled = true;
                    if (Mathf.Abs(lp.cutoffFrequency - effCutoff) > 1e-3f) lp.cutoffFrequency = effCutoff;
                }
                float targetPitch = ViewClock.EffectiveAudioPitch(ts) * pitchScale;
                if (Mathf.Abs(src.pitch - targetPitch) > 1e-3f) src.pitch = targetPitch;
            }

            muffleAudioStale.Clear();
            foreach (var kv in muffledAudioSources)
                if (kv.Key == null || !kv.Value.Seen) muffleAudioStale.Add(kv.Key);
            for (int i = 0; i < muffleAudioStale.Count; i++)
            {
                var src = muffleAudioStale[i];
                if (src != null) src.volume = muffledAudioSources[src].BaseVolume;
                muffledAudioSources.Remove(src);
            }
        }

        void ApplyMuffleToSource(AudioSource src, float factor)
        {
            float baseVol;
            if (muffledAudioSources.TryGetValue(src, out var st)
                && Mathf.Abs(src.volume - st.LastAppliedVolume) <= 0.002f)
            {
                baseVol = st.BaseVolume;
            }
            else
            {
                baseVol = src.volume;
            }
            float nextVol = baseVol * factor;
            src.volume = nextVol;
            muffledAudioSources[src] = new MuffledAudioState
            {
                BaseVolume = baseVol,
                LastAppliedVolume = nextVol,
                Seen = true,
            };
        }

        void PruneMuffleEntryCache()
        {
            if (muffleEntryCache.Count == 0) return;
            muffleCacheStale.Clear();
            foreach (var kv in muffleEntryCache)
                if (kv.Key == null) muffleCacheStale.Add(kv.Key);
            for (int i = 0; i < muffleCacheStale.Count; i++)
                muffleEntryCache.Remove(muffleCacheStale[i]);
            muffleCacheStale.Clear();
        }

        void RestoreEnvironmentAudioMuffle()
        {
            foreach (var kv in muffledAudioSources)
                if (kv.Key != null) kv.Key.volume = kv.Value.BaseVolume;
            muffledAudioSources.Clear();

            for (int i = 0; i < envRootLowPasses.Count; i++)
                if (envRootLowPasses[i] != null) envRootLowPasses[i].enabled = false;
            envRootLowPasses.Clear();
            PruneMuffleEntryCache();

            for (int i = 0; i < lightningPool.Count; i++)
            {
                var src = lightningPool[i];
                if (src == null || !src.isPlaying) continue;
                bool bypass = i < lightningBypassMuffle.Count && lightningBypassMuffle[i];
                src.volume = lightningBaseVolumes[i];
                float ts = lightningOwners[i] >= 0 ? ResolveUnitClock(lightningOwners[i]) : lightningTimeScales[i];
                float pitchScale = i < lightningPitchScales.Count ? lightningPitchScales[i] : 1f;
                ViewClock.ApplyBulletTimeAudio(null, null, lightningLowPassPool[i], ts, allowEnvironmentMuffle: !bypass);
                float targetPitch = ViewClock.EffectiveAudioPitch(ts) * pitchScale;
                if (Mathf.Abs(src.pitch - targetPitch) > 1e-3f) src.pitch = targetPitch;
            }

            for (int i = 0; i < entries.Count; i++)
            {
                var e = entries[i];
                if (e == null || e.AudioLowPass == null) continue;
                float unitScale = e.CurrentUnit != null ? e.CurrentUnit.TimeScale : 1f;
                ViewClock.ApplyBulletTimeAudio(e.Audio, e.StrashilkaWaitAudio, e.AudioLowPass, unitScale);
            }
        }

        internal static bool ConsumeBasicAttackLanded(Unit unit, bool rollbackEvents, ref float prevAttackCd, ref long seenAttackLandTick)
        {
            if (unit == null || !unit.IsAlive)
            {
                prevAttackCd = 0f;
                return false;
            }
            float curAttackCd = unit.WardAttackCooldown;
            bool landed = curAttackCd > prevAttackCd + 0.15f && !unit.IsStunned;
            prevAttackCd = curAttackCd;
            if (unit.LastAttackTick < seenAttackLandTick) seenAttackLandTick = unit.LastAttackTick;
            if (!landed || unit.LastAttackTick <= seenAttackLandTick) return false;
            bool shifted = rollbackEvents && seenAttackLandTick >= 0 && unit.LastAttackTick - seenAttackLandTick < 6;
            seenAttackLandTick = unit.LastAttackTick;
            return !shifted;
        }

        internal static void SampleClipAt(Entry e, string clipName, float timeSec)
        {
            if (e.Animation == null || e.Animation[clipName] == null) return;
            var st = e.Animation[clipName];
            float clampedTime = Mathf.Clamp(timeSec, 0f, st.length);
            bool switching = e.Clip != clipName;
            e.Clip = clipName;
            ClearActionClip(e);
            e.ActionBaseRate = 0f;
            e.Bodygroups?.ApplyAt(st.clip, clampedTime);
            if (switching || !e.Animation.IsPlaying(clipName) || st.weight < 0.999f)
            {
                e.Animation.Stop();
                e.Animation.Play(clipName);
            }
            st.time = clampedTime;
            st.speed = 0f;
            e.Animation.Sample();
        }

        static string PickRandomVoice(string lastVoiceClip, string[] pool)
        {
            if (pool == null || pool.Length == 0) return null;
            if (pool.Length == 1) return pool[0];
            int idx = Random.Range(0, pool.Length);
            if (pool[idx] == lastVoiceClip) idx = (idx + 1 + Random.Range(0, pool.Length - 1)) % pool.Length;
            return pool[idx];
        }

        internal void SpawnAfterimage(
            GameObject prefab, Vector3 position, Quaternion rotation, string clipName, float clipTime,
            int entryIndex = -1, float unitTimeScale = 1f, float animRate = -1f, float freezeDuration = 0.10f,
            float startAlpha = 0.72f, float fadeDelay = 0f, float fadeDuration = 0.95f,
            Color? tint = null, bool hideHarpoon = false, Color? glow = null) =>
            SpawnIkkiAfterimage(prefab, position, rotation, clipName, clipTime, entryIndex, unitTimeScale,
                animRate, freezeDuration, startAlpha, fadeDelay, fadeDuration, tint, hideHarpoon, glow);
    }
}
