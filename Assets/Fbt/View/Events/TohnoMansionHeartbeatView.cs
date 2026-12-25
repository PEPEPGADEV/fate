using System;
using System.Collections.Generic;
using Fbt.Core;
using UnityEngine;
using UnityEngine.Rendering;
using Num = System.Numerics;

namespace Fbt.View
{
    /// <summary>
    /// Enemy-visible Fog of War heartbeat echoes for Tohno's allies during the Round 10 Tohno Mansion Event:
    /// renders a frozen crimson translucent hero silhouette laced with 3D Mystic Eyes Death Lines and a
    /// double-beat ("lub-dub") expanding crimson Mystic Eyes activation shockwave right through mansion walls
    /// and opaque Fog of War, accompanied by spatial heartbeat audio, without revealing the live moving hero.
    /// Hero-agnostic shared View class (zero references to concrete hero types or <c>Loadouts.&lt;Hero&gt;</c>).
    /// </summary>
    internal static class TohnoMansionHeartbeatView
    {
        const string SfxHeartbeat = "TohnoShiki/QY-T2";
        const int SpatialVoiceCount = 4;
        const float Wave1Duration = 0.92f;
        const float Wave2Start = 0.30f;
        const float Wave2Duration = 0.88f;
        const float MaxWaveRadiusMeters = 9.6f;

        static readonly int IdBaseMap = Shader.PropertyToID("_BaseMap");
        static readonly int IdMainTex = Shader.PropertyToID("_MainTex");
        static readonly int IdBaseColor = Shader.PropertyToID("_BaseColor");
        static readonly int IdColor = Shader.PropertyToID("_Color");
        static readonly int IdCutoff = Shader.PropertyToID("_Cutoff");
        static readonly int IdAlphaClip = Shader.PropertyToID("_AlphaClip");
        static readonly int IdCull = Shader.PropertyToID("_Cull");

        sealed class EchoRigSlot
        {
            public int UnitId = -1;
            public string Loadout;
            public GameObject Prefab;
            public TohnoComboCloneRig Rig;
            public Material[][] EchoMaterials;
            public bool WasActive;
            public float LastElapsed;
            public bool SuppressedForLocalViewer;
            public Vector3 FrozenWorldPos;
            public Quaternion FrozenRot = Quaternion.identity;
        }

        sealed class HeartbeatVoice
        {
            public GameObject Host;
            public Transform Transform;
            public AudioSource Source;
        }

        internal struct HeartbeatEdgePing
        {
            public Vector3 WorldPos;
            public float Alpha;
            public float BeatPulse;
            public float Wave1Prog;
            public float Wave1Alpha;
            public float Wave2Prog;
            public float Wave2Alpha;
            public float Phase;
        }

        static readonly EchoRigSlot[] rigSlots = new EchoRigSlot[TohnoMansionEventState.MaxHeartbeatPingSlots];
        static readonly List<HoverOutlineRenderFeature.MansionHeartbeatEchoEntry> activeDrawList =
            new List<HoverOutlineRenderFeature.MansionHeartbeatEchoEntry>(TohnoMansionEventState.MaxHeartbeatPingSlots);
        static readonly List<HeartbeatEdgePing> activeEdgePings =
            new List<HeartbeatEdgePing>(TohnoMansionEventState.MaxHeartbeatPingSlots);

        internal static IReadOnlyList<HeartbeatEdgePing> ActiveEdgePings => activeEdgePings;

        static Shader cachedEchoShader;
        static GameObject audioHost;
        static HeartbeatVoice[] voices;
        static int nextVoice;
        static AudioClip heartbeatFallbackClip;
        static float animClock;
        static bool lastPaused;

#if UNITY_EDITOR
        static bool reloadHooked;
#endif

        internal static void Update(Simulation world, Unit ownUnit, UnitViews views, bool active, float dt)
        {
            bool paused = VfxPlayer.Paused;
            if (paused != lastPaused)
            {
                SyncPauseState(paused);
                lastPaused = paused;
            }

            if (!active || world == null || !world.Rounds.TohnoMansionEvent.Active
                || world.Rounds.TohnoMansionEvent.FinaleActive
                || ownUnit == null || !ownUnit.IsAlive)
            {
                HideAll();
                return;
            }

            var ev = world.Rounds.TohnoMansionEvent;
            // FFA: every hero (including Tohno) sees crimson Fog-of-War heartbeat echoes of every OTHER hero.
            if (ev.HeartbeatPingSlots.Count == 0)
            {
                HideAll();
                return;
            }

            float stepDt = paused ? 0f : Mathf.Clamp(dt, 0f, 0.1f);
            animClock += stepDt;

            EnsureShader();
            if (cachedEchoShader == null)
            {
                activeEdgePings.Clear();
                HoverOutlineRenderFeature.ClearMansionHeartbeatEchoes();
                return;
            }

            activeDrawList.Clear();
            activeEdgePings.Clear();
            int count = Mathf.Min(ev.HeartbeatPingSlots.Count, rigSlots.Length);
            for (int i = 0; i < count; i++)
            {
                var simSlot = ev.HeartbeatPingSlots[i];
                var rigSlot = rigSlots[i] ??= new EchoRigSlot();

                if (!simSlot.Active || simSlot.UnitId == ownUnit.Id || simSlot.UnitId == ev.TriggerUnitId || simSlot.Duration <= 1e-4f || simSlot.Elapsed >= simSlot.Duration)
                {
                    rigSlot.WasActive = false;
                    rigSlot.LastElapsed = 0f;
                    rigSlot.SuppressedForLocalViewer = false;
                    SetRigActive(rigSlot, false);
                    continue;
                }

                bool freshPing = !rigSlot.WasActive
                    || rigSlot.UnitId != simSlot.UnitId
                    || simSlot.Elapsed < rigSlot.LastElapsed - 0.05f;
                rigSlot.WasActive = true;
                rigSlot.LastElapsed = simSlot.Elapsed;

                if (freshPing)
                {
                    rigSlot.UnitId = simSlot.UnitId;
                    bool alreadySeen = FogOfWarView.IsActive
                        ? (FogOfWarView.TrySampleSimPointVisible(simSlot.Position, out bool vis, ownUnit.Team) && vis)
                        : world.HasSightFor(ownUnit, simSlot.Position);
                    rigSlot.SuppressedForLocalViewer = alreadySeen;

                    if (!alreadySeen)
                    {
                        var ally = world.GetUnit(simSlot.UnitId);
                        PrepareFrozenEcho(world, ally, views, simSlot, rigSlot);
                        PlayHeartbeatAudio(rigSlot.FrozenWorldPos, i);
                    }
                }

                if (rigSlot.SuppressedForLocalViewer)
                {
                    SetRigActive(rigSlot, false);
                    continue;
                }

                if (rigSlot.Rig?.Root == null)
                {
                    var ally = world.GetUnit(simSlot.UnitId);
                    PrepareFrozenEcho(world, ally, views, simSlot, rigSlot);
                }

                SetRigActive(rigSlot, rigSlot.Rig?.Root != null);

                EvaluateHeartbeatCurves(
                    simSlot.Elapsed,
                    simSlot.Duration,
                    out float modelAlpha,
                    out float beatPulse,
                    out float dissolve,
                    out float wave1Prog,
                    out float wave1Alpha,
                    out float wave2Prog,
                    out float wave2Alpha,
                    out float lingerAlpha);

                float pingPhase = animClock + i * 1.73f;
                activeDrawList.Add(new HoverOutlineRenderFeature.MansionHeartbeatEchoEntry
                {
                    Renderers = rigSlot.Rig?.Renderers,
                    EchoMaterials = rigSlot.EchoMaterials,
                    WorldOrigin = rigSlot.FrozenWorldPos,
                    Alpha = modelAlpha,
                    BeatPulse = beatPulse,
                    Dissolve = dissolve,
                    Phase = pingPhase,
                    Wave1Prog = wave1Prog,
                    Wave1Alpha = wave1Alpha,
                    Wave2Prog = wave2Prog,
                    Wave2Alpha = wave2Alpha,
                    LingerAlpha = lingerAlpha,
                    MaxWaveRadiusM = MaxWaveRadiusMeters,
                });

                if (modelAlpha > 0.004f || wave1Alpha > 0.004f || wave2Alpha > 0.004f)
                {
                    activeEdgePings.Add(new HeartbeatEdgePing
                    {
                        WorldPos = rigSlot.FrozenWorldPos,
                        Alpha = modelAlpha,
                        BeatPulse = beatPulse,
                        Wave1Prog = wave1Prog,
                        Wave1Alpha = wave1Alpha,
                        Wave2Prog = wave2Prog,
                        Wave2Alpha = wave2Alpha,
                        Phase = pingPhase,
                    });
                }
            }

            // Hide any unused trailing slots.
            for (int i = count; i < rigSlots.Length; i++)
            {
                if (rigSlots[i] == null) continue;
                rigSlots[i].WasActive = false;
                rigSlots[i].LastElapsed = 0f;
                rigSlots[i].SuppressedForLocalViewer = false;
                SetRigActive(rigSlots[i], false);
            }

            if (activeDrawList.Count > 0)
                HoverOutlineRenderFeature.SetMansionHeartbeatEchoes(activeDrawList);
            else
                HoverOutlineRenderFeature.ClearMansionHeartbeatEchoes();
        }

        internal static void EvaluateHeartbeatCurves(
            float elapsed,
            float duration,
            out float modelAlpha,
            out float beatPulse,
            out float dissolve,
            out float wave1Prog,
            out float wave1Alpha,
            out float wave2Prog,
            out float wave2Alpha,
            out float lingerAlpha)
        {
            float dur = Mathf.Max(0.25f, duration);
            float t = Mathf.Clamp(elapsed, 0f, dur);

            // Wave 1 ("lub") & Wave 2 ("dub"): twin surgical Mystic Eyes crimson shockwaves.
            wave1Prog = Mathf.Clamp01(t / Wave1Duration);
            wave1Alpha = t <= Wave1Duration
                ? ViewRuntimeUtils.SmoothRange01(0.00f, 0.06f, wave1Prog)
                    * (1f - ViewRuntimeUtils.SmoothRange01(0.42f, 1.00f, wave1Prog))
                : 0f;

            if (t >= Wave2Start && t <= Wave2Start + Wave2Duration)
            {
                wave2Prog = Mathf.Clamp01((t - Wave2Start) / Wave2Duration);
                wave2Alpha = ViewRuntimeUtils.SmoothRange01(0.00f, 0.07f, wave2Prog)
                    * (1f - ViewRuntimeUtils.SmoothRange01(0.40f, 1.00f, wave2Prog)) * 0.92f;
            }
            else
            {
                wave2Prog = 0f;
                wave2Alpha = 0f;
            }

            // Crisp lub-dub heartbeat brightness & scale throb on the red silhouette.
            float b1 = Mathf.Exp(-Mathf.Pow((t - 0.05f) / 0.14f, 2f));
            float b2 = Mathf.Exp(-Mathf.Pow((t - (Wave2Start + 0.04f)) / 0.16f, 2f)) * 0.92f;
            beatPulse = Mathf.Clamp01(Mathf.Max(b1, b2));

            // Snap in sharply, linger cleanly ("he was here"), then fracture-dissolve back into mist.
            float fadeStart = dur * 0.64f;
            float fadeIn = ViewRuntimeUtils.SmoothRange01(0.00f, 0.09f, t);
            float fadeOut = 1f - ViewRuntimeUtils.SmoothRange01(fadeStart, dur, t);
            modelAlpha = fadeIn * fadeOut;
            lingerAlpha = modelAlpha;
            dissolve = ViewRuntimeUtils.SmoothRange01(fadeStart - 0.04f, dur, t);
        }

        internal static void HideAll()
        {
            activeDrawList.Clear();
            activeEdgePings.Clear();
            HoverOutlineRenderFeature.ClearMansionHeartbeatEchoes();
            for (int i = 0; i < rigSlots.Length; i++)
            {
                var s = rigSlots[i];
                if (s == null) continue;
                s.WasActive = false;
                s.LastElapsed = 0f;
                s.SuppressedForLocalViewer = false;
                SetRigActive(s, false);
            }
            if (voices != null)
            {
                for (int i = 0; i < voices.Length; i++)
                    if (voices[i]?.Source != null && voices[i].Source.isPlaying)
                        voices[i].Source.Stop();
            }
            lastPaused = false;
        }

        internal static void DisposeSharedAssets()
        {
            HideAll();
            for (int i = 0; i < rigSlots.Length; i++)
            {
                if (rigSlots[i] == null) continue;
                DestroyRigSlot(rigSlots[i]);
                rigSlots[i] = null;
            }
            ViewRuntimeUtils.DestroySafe(ref audioHost);
            voices = null;
            ViewRuntimeUtils.DestroySafe(ref heartbeatFallbackClip);
            cachedEchoShader = null;
            animClock = 0f;
        }

        static void SyncPauseState(bool paused)
        {
            if (voices == null) return;
            for (int i = 0; i < voices.Length; i++)
                UnitViews.PauseSource(voices[i]?.Source, paused);
        }

        static void SetRigActive(EchoRigSlot slot, bool active)
        {
            if (slot?.Rig?.Root != null && slot.Rig.Root.activeSelf != active)
                slot.Rig.Root.SetActive(active);
        }

        static void PrepareFrozenEcho(
            Simulation world,
            Unit ally,
            UnitViews views,
            MansionHeartbeatPingSlot simSlot,
            EchoRigSlot rigSlot)
        {
            rigSlot.FrozenWorldPos = WorldScale.ToWorld(simSlot.Position);
            var f = simSlot.Facing;
            Vector3 fwd = f.LengthSquared() > 1e-4f
                ? new Vector3(f.X, 0f, f.Y).normalized
                : Vector3.forward;
            rigSlot.FrozenRot = Quaternion.LookRotation(fwd, Vector3.up);

            string loadout = ally != null ? ally.Loadout : string.Empty;
            GameObject prefab = !string.IsNullOrEmpty(loadout) ? views?.ResolveHeroPrefab(loadout) : null;
            if (prefab == null)
            {
                SetRigActive(rigSlot, false);
                return;
            }

            bool isTohno = string.Equals(loadout, Loadouts.TohnoShiki, StringComparison.Ordinal);
            if (rigSlot.Rig == null || rigSlot.Prefab != prefab || !string.Equals(rigSlot.Loadout, loadout, StringComparison.Ordinal))
            {
                DestroyRigSlot(rigSlot);
                HookEditorReload();
                rigSlot.Rig = TohnoComboCloneRig.Spawn(prefab, $"MansionHeartbeatEcho_{simSlot.UnitId}", isTohnoCaster: isTohno);
                rigSlot.Prefab = prefab;
                rigSlot.Loadout = loadout;
                BuildEchoMaterials(rigSlot);
            }

            if (rigSlot.Rig?.Root == null) return;

            rigSlot.Rig.Root.SetActive(true);
            rigSlot.Rig.Root.transform.SetPositionAndRotation(rigSlot.FrozenWorldPos, rigSlot.FrozenRot);

            // Sample a frozen snapshot pose matching what the hero was doing when their heart beat.
            var anim = rigSlot.Rig.Anim;
            string clip = ResolveSnapshotClip(world, ally, anim, simSlot.PoseHint, out float sampleTime);
            if (!string.IsNullOrEmpty(clip))
                rigSlot.Rig.Sample(clip, sampleTime, forceGlassesOff: isTohno);
        }

        static string ResolveSnapshotClip(Simulation world, Unit ally, Animation anim, byte poseHint, out float sampleTime)
        {
            sampleTime = 0.16f;
            if (anim == null) return null;

            string clip;
            if (poseHint == 2)
            {
                clip = TohnoComboCloneRig.PickClip(anim, "attack_1", "attack", "spell_one", "spell_four", "walk", "stand");
                sampleTime = 0.18f;
            }
            else if (poseHint == 1)
            {
                clip = ally != null ? UnitViews.ResolveWalkClip(world, ally, anim, out _) : null;
                if (string.IsNullOrEmpty(clip) || anim[clip] == null)
                    clip = TohnoComboCloneRig.PickClip(anim, "walk", "run", "lancer2_walk", "walk_1", "move", "stand");
                var st = !string.IsNullOrEmpty(clip) ? anim[clip] : null;
                sampleTime = st != null && st.length > 0.05f ? st.length * 0.28f : 0.20f;
            }
            else
            {
                clip = TohnoComboCloneRig.PickClip(anim, "stand", "stand_ready", "lancer2_idle", "lancer2_idle_true", "idle", "walk");
                sampleTime = 0.12f;
            }
            return clip;
        }

        static void BuildEchoMaterials(EchoRigSlot slot)
        {
            if (slot?.Rig?.Renderers == null || cachedEchoShader == null) return;
            var renderers = slot.Rig.Renderers;
            var opaqueMats = slot.Rig.OpaqueMats;
            slot.EchoMaterials = new Material[renderers.Length][];

            for (int i = 0; i < renderers.Length; i++)
            {
                var r = renderers[i];
                if (r == null || r is ParticleSystemRenderer || r is TrailRenderer || r is LineRenderer)
                    continue;
                var src = opaqueMats != null && i < opaqueMats.Length ? opaqueMats[i] : r.sharedMaterials;
                if (src == null || src.Length == 0) continue;

                var dst = new Material[src.Length];
                for (int m = 0; m < src.Length; m++)
                {
                    var sm = src[m];
                    var em = new Material(cachedEchoShader)
                    {
                        name = sm != null ? ("MansionEcho_" + sm.name) : "MansionEcho",
                        hideFlags = HideFlags.HideAndDontSave,
                    };
                    if (sm != null)
                    {
                        Texture tex = null;
                        if (sm.HasProperty(IdBaseMap)) tex = sm.GetTexture(IdBaseMap);
                        else if (sm.HasProperty(IdMainTex)) tex = sm.GetTexture(IdMainTex);
                        if (tex != null) em.SetTexture(IdBaseMap, tex);

                        if (sm.HasProperty(IdBaseColor)) em.SetColor(IdBaseColor, sm.GetColor(IdBaseColor));
                        else if (sm.HasProperty(IdColor)) em.SetColor(IdBaseColor, sm.GetColor(IdColor));

                        if (sm.HasProperty(IdCull)) em.SetFloat(IdCull, sm.GetFloat(IdCull));
                        else em.SetFloat(IdCull, (float)CullMode.Off);

                        bool alphaTest = sm.IsKeywordEnabled("_ALPHATEST_ON")
                            || (sm.HasProperty(IdAlphaClip) && sm.GetFloat(IdAlphaClip) > 0.5f);
                        if (alphaTest)
                        {
                            em.EnableKeyword("_ALPHATEST_ON");
                            em.SetFloat(IdAlphaClip, 1f);
                            em.SetFloat(IdCutoff, sm.HasProperty(IdCutoff) ? sm.GetFloat(IdCutoff) : 0.5f);
                        }
                    }
                    else
                    {
                        em.SetFloat(IdCull, (float)CullMode.Off);
                    }
                    dst[m] = em;
                }
                slot.EchoMaterials[i] = dst;
                // Assigning echo materials (custom LightMode tags only) keeps URP's standard Opaque/Transparent
                // passes from drawing the ghost; only HoverOutlineRenderFeature's MansionHeartbeatEchoPass draws it.
                r.sharedMaterials = dst;
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = false;
            }
        }

        static void DestroyRigSlot(EchoRigSlot slot)
        {
            if (slot == null) return;
            if (slot.EchoMaterials != null)
            {
                for (int i = 0; i < slot.EchoMaterials.Length; i++)
                {
                    var arr = slot.EchoMaterials[i];
                    if (arr == null) continue;
                    for (int m = 0; m < arr.Length; m++)
                        ViewRuntimeUtils.DestroySafe(ref arr[m]);
                }
                slot.EchoMaterials = null;
            }
            slot.Rig?.DestroyRig();
            slot.Rig = null;
            slot.Prefab = null;
            slot.Loadout = null;
        }

        static void PlayHeartbeatAudio(Vector3 worldPos, int slotIndex)
        {
            if (!Application.isPlaying) return;
            EnsureAudio();
            if (voices == null || voices.Length == 0) return;

            var clip = UnitViews.LoadClip(SfxHeartbeat) ?? heartbeatFallbackClip;
            if (clip == null) return;

            HeartbeatVoice chosen = null;
            for (int i = 0; i < voices.Length; i++)
            {
                if (voices[i]?.Source != null && !voices[i].Source.isPlaying)
                {
                    chosen = voices[i];
                    break;
                }
            }
            if (chosen == null)
            {
                chosen = voices[nextVoice % voices.Length];
                nextVoice++;
            }
            if (chosen?.Source == null) return;

            chosen.Transform.position = worldPos;
            chosen.Source.clip = clip;
            chosen.Source.pitch = 0.94f + (slotIndex % 4) * 0.03f;
            chosen.Source.volume = 0.88f * GameSettings.Current.SfxVolume;
            chosen.Source.Play();
        }

        static void EnsureShader()
        {
            if (cachedEchoShader != null) return;
            cachedEchoShader = Resources.Load<Shader>("MansionHeartbeatEcho")
                ?? Shader.Find("Fbt/MansionHeartbeatEcho");
            HookEditorReload();
        }

        static void EnsureAudio()
        {
            HookEditorReload();
            if (heartbeatFallbackClip == null)
                heartbeatFallbackClip = TohnoVoidAudioSynth.BuildHeartbeatClip();
            if (audioHost != null) return;

            audioHost = new GameObject("TohnoMansionHeartbeatAudio") { hideFlags = HideFlags.DontSave };
            voices = new HeartbeatVoice[SpatialVoiceCount];
            for (int i = 0; i < SpatialVoiceCount; i++)
            {
                var vg = new GameObject($"MansionHeartbeatVoice_{i}") { hideFlags = HideFlags.DontSave };
                vg.transform.SetParent(audioHost.transform, false);
                var src = vg.AddComponent<AudioSource>();
                src.playOnAwake = false;
                src.spatialBlend = 1f;
                src.dopplerLevel = 0f;
                src.rolloffMode = AudioRolloffMode.Linear;
                src.minDistance = 26f;
                src.maxDistance = 88f;
                src.priority = 64;
                voices[i] = new HeartbeatVoice { Host = vg, Transform = vg.transform, Source = src };
            }
        }

        static void HookEditorReload()
        {
#if UNITY_EDITOR
            if (reloadHooked) return;
            reloadHooked = true;
            UnityEditor.AssemblyReloadEvents.beforeAssemblyReload += DisposeSharedAssets;
#endif
        }
    }
}
