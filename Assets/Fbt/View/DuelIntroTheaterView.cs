using System;
using System.Collections.Generic;
using Fbt.Core;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Fbt.View
{
    /// <summary>
    /// Renders the 5-second Round 8 Duel pre-fight theatrical intro on the cavern arena:
    /// - Real Warcraft III Motivating Horse (<c>units/critters/packhorse/packhorse.mdx</c>) spawning before
    ///   a buffed duelist and popping the thumbs-up horse emote (<c>war3mapimported/bq-8.mdx</c>) above its head;
    /// - Trained Assassin (real Li Shuwen 3D model with Bodygroups &amp; <c>cqq</c> T one-inch punch stance)
    ///   ambushing directly BEHIND the enemy duelist's back right at the start of the 5 s barrier delay,
    ///   calling his T voice line (<c>LiShuwen/li_shuwen_t_voice</c>), charging crimson qi, and breaking the
    ///   victim's knees with full Li Shuwen T impact VFX, layered strike SFX, and camera shake;
    /// - Teleport-back burst VFX when a Tag-In ally returns to their waiting room after 3 s.
    /// </summary>
    internal static class DuelIntroTheaterView
    {
        internal const string HorseModelEffect = "units/critters/packhorse/packhorse.mdx";
        internal const string HorseThumbsUpEmoteEffect = "war3mapimported/bq-8.mdx";
        internal const string HorseThumbsDownEmoteEffect = "war3mapimported/bq-2.mdx";
        const string AssassinVoiceSound = "LiShuwen/li_shuwen_t_voice";
        const string DisrespectTauntSound = "LiShuwen/K-UW-DHB";
        const string AssassinMemeFlashPath = "Hud/duel_assassin_flash";
        const string SquashRainMusicPath = "Audio/Items/Squash/duel_squash_rain_vdv";
        const string ArenaZoneMusicPath = "Audio/Events/Duel/duel_arena_zone_music";
        const string TriadFightStartSoundPath = "Audio/Triad/triad_fight_start";
        const string TriadHandsDamagedSoundPath = "Audio/Triad/triad_hands_damaged";
        const string TriadLegsBrokenSoundPath = "Audio/Triad/triad_legs_broken";
        const string TriadHeadConcussedSoundPath = "Audio/Triad/triad_head_concussed";
        const string SmokePoofEffect = "particles/main/items/kagebunshin/naruto_kagebunshin_poof.vpcf";
        const float SquashRainMusicVolume = 0.78f;
        const float SquashRainFadeOutSeconds = 0.40f;
        const float ArenaZoneMusicVolume = 0.72f;
        const float ArenaZoneFadeOutSeconds = 0.60f;
        const float ArenaZoneDuckFadeSeconds = 0.25f;
        const float ArenaZoneResumeFadeSeconds = 0.35f;

        const float CqqHoldTime = 0.90f;
        const float CqqBurstStart = 2.32f;
        const float CqqPostJabDelay = 0.60f;
        const float AssassinPostHitHold = 1.85f;
        const float AssassinEmoteDuration = 1.75f;
        const float AssassinEmoteSize = 1.42f;
        const float AssassinEmoteHeadOffsetY = 1.25f;
        const float AssassinEmoteFallbackOffsetY = 2.95f;
        const float AssassinEmoteFloatY = 0.24f;

        static readonly Color CrimsonTint = new Color(1.00f, 0.14f, 0.12f, 1.0f);
        static readonly Color JabCrimsonTint = new Color(1.00f, 0.08f, 0.12f, 1.0f);
        static readonly Color DisrespectHorseTint = new Color(1.00f, 0.74f, 0.72f, 1.0f);

        sealed class HorseActor
        {
            public int SubjectUnitId;
            public VfxPlayer.Effect ModelFx;
            public VfxPlayer.Effect EmoteFx;
            public float Remaining;
        }

        sealed class AssassinActor
        {
            public int SubjectUnitId;
            public GameObject Go;
            public Transform HeadAnchor;
            public bool HasHeadAnchor;
            public Animation Anim;
            public Bodygroups Bodygroups;
            public VfxPlayer.Effect ChargeOrbFx;
            public VfxPlayer.Effect ChargeArcsFx;
            public GameObject EmoteGo;
            public Material EmoteMat;
            public float EmoteElapsed;
            public float EmoteDuration;
            public Vector3 Dir;
            public Vector3 VictimPos;
            public bool Struck;
            public float Remaining;
        }

        static readonly List<HorseActor> horses = new List<HorseActor>(2);
        static readonly List<AssassinActor> assassins = new List<AssassinActor>(2);
        static GameObject rainAudioGo;
        static AudioSource rainAudio;
        static AudioClip rainAudioClip;
        static bool rainAudioLoaded;
        static bool rainAudioPaused;
        static float rainAudioFade;
        static GameObject zoneAudioGo;
        static AudioSource zoneAudio;
        static AudioClip zoneAudioClip;
        static bool zoneAudioLoaded;
        static bool zoneAudioPaused;
        static bool zoneAudioDucked;
        static float zoneAudioFade;
        static bool triadClipsLoaded;
        static AudioClip triadFightStartClip;
        static AudioClip triadHandsClip;
        static AudioClip triadLegsClip;
        static AudioClip triadHeadClip;
        static AudioClip synthHandsClip;
        static AudioClip synthLegsClip;
        static AudioClip synthRepairClip;
        static bool reloadHooked;

        internal static bool IsSquashRainMusicActive => rainAudio != null && rainAudio.isPlaying && rainAudioFade > 0.01f;
        internal static bool IsArenaZoneMusicActive =>
            zoneAudio != null && (zoneAudio.isPlaying || zoneAudioPaused) && (zoneAudioFade > 0.01f || zoneAudioDucked);
        internal static bool IsEventMusicActive => IsSquashRainMusicActive || IsArenaZoneMusicActive;

        internal static void OnDuelCue(UnitViews views, Unit subject, SimEvent ev, GameObject assassinPrefab, bool own)
        {
            HookReload();
            short cue = (short)ev.SecondaryId;
            Vector3 subjectPos = WorldScale.ToWorld(ev.Position);
            if (views != null && subject != null)
            {
                var tr = views.Drawn(subject.Id, out _);
                if (tr != null) subjectPos = tr.position;
            }

            switch (cue)
            {
                case DuelState.CueHorseSpawn:
                    SpawnDuelHorse(views, subject, subjectPos, disrespect: false);
                    break;
                case DuelState.CueHorseDisrespectSpawn:
                    SpawnDuelHorse(views, subject, subjectPos, disrespect: true);
                    break;
                case DuelState.CueAssassinAppear:
                    SpawnTrainedAssassin(views, subject, subjectPos, assassinPrefab);
                    break;
                case DuelState.CueAssassinHit:
                    TriggerAssassinKneeBreaker(views, subject, subjectPos, own);
                    break;
                case DuelState.CueFightStart:
                    ClearHorses();
                    ClearAssassins();
                    CleanupSquashRainMusic();
                    CleanupArenaZoneMusic();
                    DuelTomatoView.CleanupAll();
                    if (ev.AbilityIndex != 1) CleanupTriadAudio();
                    FollowCamera.Shake(4.2f, 0.16f);
                    if (ev.AbilityIndex == 1)
                    {
                        EnsureTriadClipsLoaded();
                        if (triadFightStartClip != null)
                            GameAudioManager.PlayGlobalSfx(triadFightStartClip, 1.0f);
                    }
                    break;
                case DuelState.CueTagInReturn:
                    SpawnTagInReturnBurst(subjectPos);
                    break;
                case DuelState.CueBetWon:
                    GameAudioManager.PlayUiClick();
                    break;
                case DuelState.CueTomatoThrow:
                    DuelTomatoView.SpawnThrow(views, subject, ev);
                    break;
                case DuelState.CueTriadHandsDamaged:
                case DuelState.CueTriadLegsBroken:
                case DuelState.CueTriadHeadConcussed:
                case DuelState.CueTriadRepaired:
                    HandleTriadMalfunctionCue(views, subject, cue, ev.AbilityIndex);
                    break;
            }
        }

        static void HandleTriadMalfunctionCue(UnitViews views, Unit subject, short cue, int packedMeta)
        {
            int affectedTeam = cue == DuelState.CueTriadRepaired
                ? (packedMeta >> 4)
                : packedMeta;
            if (affectedTeam != 0 && affectedTeam != 1)
                affectedTeam = subject != null ? subject.Team : -1;
            int viewerTeam = views?.ActiveOwnUnit != null ? views.ActiveOwnUnit.Team : -1;
            if (viewerTeam != affectedTeam) return;

            EnsureTriadClipsLoaded();
            switch (cue)
            {
                case DuelState.CueTriadHandsDamaged:
                {
                    var clip = triadHandsClip != null ? triadHandsClip : (synthHandsClip ??= BuildSynthTriadCueClip(kind: 0));
                    GameAudioManager.PlayGlobalSfx(clip, triadHandsClip != null ? 1.0f : 0.72f);
                    FollowCamera.Shake(2.4f, 0.14f);
                    break;
                }
                case DuelState.CueTriadLegsBroken:
                {
                    var clip = triadLegsClip != null ? triadLegsClip : (synthLegsClip ??= BuildSynthTriadCueClip(kind: 1));
                    GameAudioManager.PlayGlobalSfx(clip, triadLegsClip != null ? 1.0f : 0.72f);
                    FollowCamera.Shake(2.8f, 0.16f);
                    break;
                }
                case DuelState.CueTriadHeadConcussed:
                {
                    var clip = triadHeadClip != null ? triadHeadClip : (synthHandsClip ??= BuildSynthTriadCueClip(kind: 0));
                    GameAudioManager.PlayGlobalSfx(clip, 1.0f);
                    FollowCamera.Shake(3.2f, 0.18f);
                    break;
                }
                case DuelState.CueTriadRepaired:
                {
                    var clip = synthRepairClip ??= BuildSynthTriadCueClip(kind: 2);
                    GameAudioManager.PlayGlobalSfx(clip, 0.75f);
                    break;
                }
            }
        }

        static void EnsureTriadClipsLoaded()
        {
            if (triadClipsLoaded) return;
            triadClipsLoaded = true;
            triadFightStartClip = LoadTriadAudioClip(TriadFightStartSoundPath);
            triadHandsClip = LoadTriadAudioClip(TriadHandsDamagedSoundPath);
            triadLegsClip = LoadTriadAudioClip(TriadLegsBrokenSoundPath);
            triadHeadClip = LoadTriadAudioClip(TriadHeadConcussedSoundPath);
        }

        static AudioClip LoadTriadAudioClip(string resourcePath)
        {
            var clip = Resources.Load<AudioClip>(resourcePath);
            if (clip != null && clip.loadType != AudioClipLoadType.Streaming && clip.loadState == AudioDataLoadState.Unloaded)
                clip.LoadAudioData();
            return clip;
        }

        static AudioClip BuildSynthTriadCueClip(int kind)
        {
            const int sr = 22050;
            float dur = kind == 2 ? 0.34f : 0.42f;
            int n = Mathf.Max(1, Mathf.RoundToInt(sr * dur));
            var samples = new float[n];
            uint rng = (uint)(0x9E3779B9u ^ (kind + 1) * 2654435761u);
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)sr;
                float env = Mathf.Exp(-t * (kind == 2 ? 9.5f : 7.2f));
                rng = rng * 1664525u + 1013904223u;
                float noise = ((rng >> 9) / 8388608f) - 1f;
                float s;
                if (kind == 0)
                {
                    // Metallic cannon-breech clang + resonant ring.
                    float f1 = Mathf.Lerp(540f, 190f, Mathf.Clamp01(t * 4.5f));
                    s = (Mathf.Sin(2f * Mathf.PI * f1 * t) * 0.52f
                        + Mathf.Sin(2f * Mathf.PI * 1180f * t) * 0.24f * Mathf.Exp(-t * 14f)
                        + noise * 0.35f * Mathf.Exp(-t * 22f)) * env;
                }
                else if (kind == 1)
                {
                    // Grinding track / chassis crunch.
                    float grind = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(210f, 82f, t / dur) * t)
                        * (0.65f + 0.35f * Mathf.Sin(2f * Mathf.PI * 26f * t));
                    s = (grind * 0.62f + noise * 0.32f * Mathf.Exp(-t * 10f)) * env;
                }
                else
                {
                    // Crisp wrench ratchet + harmonic confirmation chime.
                    float click = t < 0.055f ? noise * Mathf.Exp(-t * 60f) * 0.55f : 0f;
                    float fA = t < 0.14f ? 660f : 990f;
                    float chimeEnv = t < 0.14f ? Mathf.Exp(-t * 12f) : Mathf.Exp(-(t - 0.14f) * 10f);
                    s = click + (Mathf.Sin(2f * Mathf.PI * fA * t) * 0.42f + Mathf.Sin(2f * Mathf.PI * fA * 1.5f * t) * 0.16f) * chimeEnv;
                }
                samples[i] = Mathf.Clamp(s, -0.95f, 0.95f);
            }
            var clip = AudioClip.Create($"TriadCueSynth_{kind}", n, 1, sr, false);
            clip.hideFlags = HideFlags.HideAndDontSave;
            clip.SetData(samples, 0);
            return clip;
        }

        static void CleanupTriadAudio()
        {
            triadClipsLoaded = false;
            triadFightStartClip = null;
            triadHandsClip = null;
            triadLegsClip = null;
            triadHeadClip = null;
            if (synthHandsClip != null) { ViewRuntimeUtils.DestroySafe(synthHandsClip); synthHandsClip = null; }
            if (synthLegsClip != null) { ViewRuntimeUtils.DestroySafe(synthLegsClip); synthLegsClip = null; }
            if (synthRepairClip != null) { ViewRuntimeUtils.DestroySafe(synthRepairClip); synthRepairClip = null; }
        }

        static void SpawnDuelHorse(UnitViews views, Unit duelist, Vector3 duelistPos, bool disrespect)
        {
            Vector3 forward = duelist != null && duelist.Facing.LengthSquared() > 1e-4f
                ? new Vector3(duelist.Facing.X, 0f, duelist.Facing.Y).normalized
                : (duelist != null && duelist.Team == 1 ? Vector3.left : Vector3.right);
            Vector3 right = Vector3.Cross(Vector3.up, forward).normalized;

            // If both Motivation and Disrespect horses appear for the same duelist, offset side-by-side cleanly.
            int subjectId = duelist?.Id ?? -1;
            bool alreadyHasHorse = false;
            for (int i = 0; i < horses.Count; i++)
                if (horses[i].SubjectUnitId == subjectId) { alreadyHasHorse = true; break; }
            float lateral = alreadyHasHorse ? (disrespect ? 1.35f : -1.35f) : (disrespect ? 0.35f : 0f);

            Vector3 horsePos = duelistPos + forward * 2.25f + right * lateral;
            horsePos.y = WorldScale.GroundY(horsePos.x, horsePos.z);
            Vector3 toDuelist = duelistPos - horsePos;
            toDuelist.y = 0f;
            Quaternion faceDuelist = toDuelist.sqrMagnitude > 1e-4f
                ? Quaternion.LookRotation(toDuelist.normalized, Vector3.up)
                : Quaternion.LookRotation(-forward, Vector3.up);

            var modelFx = VfxPlayer.Play(HorseModelEffect, horsePos, faceDuelist);
            if (modelFx != null)
            {
                modelFx.Scale = 1.65f;
                modelFx.SetSequence(12); // "Stand Victory" — nods/cheers instead of walking in place.
                if (disrespect) modelFx.SetTint(DisrespectHorseTint);
            }

            // bq-8.mdx / bq-2.mdx carry +1.5..2.25 m vertical offset in VRTX/KGSC; +0.95 m at scale 0.92
            // floats the thumbs-up / thumbs-down smiley cleanly above the 1.65x WC3 horse's head.
            string emotePath = disrespect ? HorseThumbsDownEmoteEffect : HorseThumbsUpEmoteEffect;
            Vector3 emotePos = horsePos + Vector3.up * 0.95f;
            var emoteFx = VfxPlayer.Play(emotePath, emotePos, Quaternion.identity);
            if (emoteFx != null)
            {
                emoteFx.Scale = 0.92f;
                emoteFx.SetSequence(0);
            }

            if (disrespect)
                views?.PlayPositionalSound(DisrespectTauntSound, horsePos, 1f, subjectId, 0.95f);

            horses.Add(new HorseActor
            {
                SubjectUnitId = subjectId,
                ModelFx = modelFx,
                EmoteFx = emoteFx,
                Remaining = DuelState.IntroDuration - DuelState.IntroHorseCueElapsed + 0.15f,
            });
        }

        static void SpawnTrainedAssassin(UnitViews views, Unit victim, Vector3 victimPos, GameObject assassinPrefab)
        {
            int subjectId = victim?.Id ?? -1;
            for (int i = assassins.Count - 1; i >= 0; i--)
            {
                if (assassins[i].SubjectUnitId == subjectId)
                {
                    DestroyAssassinActor(assassins[i]);
                    assassins.RemoveAt(i);
                }
            }
            Vector3 victimForward = victim != null && victim.Facing.LengthSquared() > 1e-4f
                ? new Vector3(victim.Facing.X, 0f, victim.Facing.Y).normalized
                : (victim != null && victim.Team == 1 ? Vector3.left : Vector3.right);

            // Ambush directly BEHIND the victim's back, facing straight forward into their back!
            Vector3 spawnPos = victimPos - victimForward * 1.18f;
            spawnPos.y = WorldScale.GroundY(spawnPos.x, spawnPos.z);
            Vector3 strikeDir = victimForward;
            Quaternion rot = Quaternion.LookRotation(strikeDir, Vector3.up);

            // Crisp stealth arrival smoke burst behind the victim.
            var appearSmoke = VfxPlayer.Play(SmokePoofEffect, spawnPos + Vector3.up * 0.85f, Quaternion.identity);
            if (appearSmoke != null) appearSmoke.SetUniformScale(0.90f);

            GameObject go = null;
            Animation anim = null;
            Bodygroups bg = null;
            if (assassinPrefab != null)
            {
                go = Object.Instantiate(assassinPrefab, spawnPos, rot);
                go.name = "DuelTrainedAssassin";
                go.hideFlags = HideFlags.DontSave;

                var renderers = go.GetComponentsInChildren<Renderer>(true);
                bg = go.GetComponent<Bodygroups>() ?? go.AddComponent<Bodygroups>();
                bg.Init(renderers);

                anim = go.GetComponentInChildren<Animation>(true);
                if (anim != null)
                {
                    anim.playAutomatically = false;
                    anim.cullingType = AnimationCullingType.AlwaysAnimate;
                    anim.Stop();
                    if (anim["cqq"] is AnimationState st)
                    {
                        st.wrapMode = WrapMode.ClampForever;
                        st.time = CqqHoldTime;
                        st.speed = 0f;
                        anim.Play("cqq");
                        anim.Sample();
                        bg.ApplyAt(st.clip, CqqHoldTime);
                    }
                    else if (anim.clip != null)
                    {
                        bg.ApplyAt(anim.clip, 0f);
                    }
                }
            }

            // Real Li Shuwen T voice line + crimson qi gathering at his fist behind the victim's back!
            views?.PlayPositionalSound(AssassinVoiceSound, spawnPos, 1f, victim?.Id ?? -1, 1.0f);

            Vector3 fistPos = spawnPos + Vector3.up * 1.12f + strikeDir * 0.42f;
            var chargeOrbFx = VfxPlayer.Play(AbilityVisual.LiShuwenTCrimsonChargeEffect, fistPos, rot);
            if (chargeOrbFx != null) chargeOrbFx.SetUniformScale(0.92f);

            var chargeArcsFx = VfxPlayer.Play(AbilityVisual.LiShuwenTCrimsonArcsEffect, fistPos, rot);
            if (chargeArcsFx != null)
            {
                chargeArcsFx.Scale = 0.56f;
                chargeArcsFx.SetTint(CrimsonTint);
                chargeArcsFx.SetSequence(0);
            }

            Transform headAnchor = go != null ? UnitViews.ResolveHeadBone(go.transform, Loadouts.LiShuwen) : null;
            assassins.Add(new AssassinActor
            {
                SubjectUnitId = subjectId,
                Go = go,
                HeadAnchor = headAnchor,
                HasHeadAnchor = headAnchor != null,
                Anim = anim,
                Bodygroups = bg,
                ChargeOrbFx = chargeOrbFx,
                ChargeArcsFx = chargeArcsFx,
                Dir = strikeDir,
                VictimPos = victimPos,
                Struck = false,
                Remaining = 2.60f,
            });
        }

        static void TriggerAssassinKneeBreaker(UnitViews views, Unit victim, Vector3 victimPos, bool own)
        {
            int subjectId = victim?.Id ?? -1;
            AssassinActor actor = null;
            for (int i = 0; i < assassins.Count; i++)
            {
                if (assassins[i].SubjectUnitId == subjectId)
                {
                    actor = assassins[i];
                    break;
                }
            }
            if (actor == null && assassins.Count == 1)
                actor = assassins[0];

            Vector3 dir = actor != null ? actor.Dir : (victim != null && victim.Team == 1 ? Vector3.left : Vector3.right);
            Vector3 strikeOrigin = actor != null && actor.Go != null
                ? actor.Go.transform.position
                : victimPos - dir * 1.15f;
            Quaternion rot = Quaternion.LookRotation(dir, Vector3.up);

            if (actor != null)
            {
                actor.Struck = true;
                actor.Remaining = AssassinPostHitHold;
                if (actor.ChargeOrbFx != null)
                {
                    if (actor.ChargeOrbFx.IsAlive) actor.ChargeOrbFx.Destroy();
                    actor.ChargeOrbFx = null;
                }
                if (actor.ChargeArcsFx != null)
                {
                    if (actor.ChargeArcsFx.IsAlive) actor.ChargeArcsFx.Destroy();
                    actor.ChargeArcsFx = null;
                }
                if (actor.Anim != null && actor.Anim["cqq"] is AnimationState st)
                {
                    st.time = CqqHoldTime;
                    st.speed = (CqqBurstStart - CqqHoldTime) / CqqPostJabDelay;
                    actor.Anim.Play("cqq");
                }
                SpawnAssassinOverheadEmote(actor, strikeOrigin);
            }

            // Exact close-range Li Shuwen T first punch jab ONLY (UnitViews.LiShuwenT CuePunchJab: crisp one-inch jab, no delayed blast wave).
            Vector3 fistPos = strikeOrigin + Vector3.up * 1.28f + dir * 0.68f;
            var rings = VfxPlayer.Play(AbilityVisual.LiShuwenTJabRingsEffect, fistPos, rot);
            if (rings != null)
            {
                rings.Scale = 0.40f;
                rings.SetTint(JabCrimsonTint);
                rings.SetSequence(0);
            }
            VfxPlayer.Play(AbilityVisual.LiShuwenTJabFlashEffect, fistPos, rot);
            VfxPlayer.Play(AbilityVisual.LiShuwenTJabFlashEffect, victimPos + Vector3.up * 0.95f, rot);

            views?.PlayPositionalSound("LiShuwen/K-UW-FHit2", victimPos, 1f, victim?.Id ?? -1, 0.95f);
            FollowCamera.Shake(5.5f, 0.16f);

            if (own)
            {
                // Dramatic fullscreen meme flash of Old Li Shuwen on knee-break impact (victim's screen only).
                GameHud.TriggerScreenFlash(new Color(0.95f, 0.14f, 0.14f, 0.28f), Color.clear, 0.35f);
                GameHud.TriggerMemeFlash(AssassinMemeFlashPath, 0.72f);
            }
        }

        static void SpawnTagInReturnBurst(Vector3 fromPos)
        {
            var fx = VfxPlayer.Play(ItemVisual.KaleidoscopeDepartMdx, fromPos, Quaternion.identity);
            if (fx != null)
            {
                fx.Scale = 1.35f;
                fx.Stop();
            }
        }

        internal static void Update(Simulation world, bool active, float dt, bool suppressByComboMusic = false)
        {
            if (!active || world == null || !world.Rounds.Enabled)
            {
                if (horses.Count > 0 || assassins.Count > 0 || rainAudioGo != null || zoneAudioGo != null) CleanupAll();
                else DuelTomatoView.CleanupAll();
                return;
            }
            if (!world.Rounds.Duel.IsActive)
            {
                if (horses.Count > 0) ClearHorses();
                if (assassins.Count > 0) ClearAssassins();
                DuelTomatoView.CleanupAll();
                UpdateSquashRainMusic(world, dt);
                UpdateArenaZoneMusic(world, dt, suppressByComboMusic);
                return;
            }
            if (world.Rounds.Duel.IsTriadArena)
                EnsureTriadClipsLoaded();
            UpdateSquashRainMusic(world, dt);
            UpdateArenaZoneMusic(world, dt, suppressByComboMusic);
            if (world.IsSimulationPaused) return;
            DuelTomatoView.Update(world, dt);

            for (int i = horses.Count - 1; i >= 0; i--)
            {
                var h = horses[i];
                h.Remaining -= dt;
                if (h.Remaining <= 0f)
                {
                    if (h.ModelFx != null && h.ModelFx.IsAlive) h.ModelFx.Destroy();
                    if (h.EmoteFx != null && h.EmoteFx.IsAlive) h.EmoteFx.Destroy();
                    horses.RemoveAt(i);
                }
            }

            for (int i = assassins.Count - 1; i >= 0; i--)
            {
                var a = assassins[i];
                a.Remaining -= dt;
                if (a.Struck && a.Anim != null && a.Anim["cqq"] is AnimationState st)
                {
                    if (st.time >= CqqBurstStart) st.speed = 0f;
                    a.Bodygroups?.ApplyAt(st.clip, st.time);
                }
                if (a.EmoteGo != null)
                    UpdateAssassinOverheadEmote(a, dt);
                if (a.Remaining <= 0f)
                {
                    Vector3 vanishPos = a.Go != null ? a.Go.transform.position : a.VictimPos;
                    var poof = VfxPlayer.Play(SmokePoofEffect, vanishPos + Vector3.up * 0.9f, Quaternion.identity);
                    if (poof != null) poof.SetUniformScale(0.95f);
                    DestroyAssassinActor(a);
                    assassins.RemoveAt(i);
                }
            }
        }

        static void SpawnAssassinOverheadEmote(AssassinActor a, Vector3 fallbackOrigin)
        {
            DestroyAssassinEmote(a);
            var tex = Resources.Load<Texture2D>(AssassinMemeFlashPath);
            if (tex == null) return;

            var shader = Shader.Find("Sprites/Default") ?? Shader.Find("Universal Render Pipeline/Unlit");
            if (shader == null) return;

            var mat = new Material(shader) { name = "DuelAssassinOverheadEmoteMat", hideFlags = HideFlags.DontSave };
            mat.mainTexture = tex;
            mat.color = Color.white;
            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", Color.white);
            mat.renderQueue = 3100;

            var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quad.name = "DuelAssassinOverheadEmote";
            quad.hideFlags = HideFlags.DontSave;
            if (quad.TryGetComponent<Collider>(out var col)) Object.Destroy(col);
            if (quad.TryGetComponent<MeshRenderer>(out var mr))
            {
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                mr.receiveShadows = false;
                mr.sharedMaterial = mat;
            }

            a.EmoteGo = quad;
            a.EmoteMat = mat;
            a.EmoteElapsed = 0f;
            a.EmoteDuration = AssassinEmoteDuration;
            a.EmoteGo.transform.position = ResolveAssassinEmoteOrigin(a, fallbackOrigin);
            UpdateAssassinOverheadEmote(a, 0f);
        }

        static Vector3 ResolveAssassinEmoteOrigin(AssassinActor a, Vector3 fallbackOrigin)
        {
            if (a.HasHeadAnchor && a.HeadAnchor != null)
                return a.HeadAnchor.position + Vector3.up * AssassinEmoteHeadOffsetY;
            Vector3 rootPos = a.Go != null ? a.Go.transform.position : fallbackOrigin;
            return rootPos + Vector3.up * AssassinEmoteFallbackOffsetY;
        }

        static void UpdateAssassinOverheadEmote(AssassinActor a, float dt)
        {
            if (a.EmoteGo == null) return;
            a.EmoteElapsed += dt;
            if (a.EmoteElapsed >= a.EmoteDuration)
            {
                DestroyAssassinEmote(a);
                return;
            }

            float dur = Mathf.Max(0.01f, a.EmoteDuration);
            float t = Mathf.Clamp01(a.EmoteElapsed / dur);

            // Elastic pop-in matching Li Shuwen's F overhead emote, steady hold, crisp fade-out.
            float scaleMult;
            float alpha;
            const float PopInEnd = 0.11f;
            const float SettleEnd = 0.22f;
            const float FadeOutWindow = 0.22f;
            float timeLeft = dur - a.EmoteElapsed;

            if (a.EmoteElapsed < PopInEnd)
            {
                float u = Mathf.SmoothStep(0f, 1f, a.EmoteElapsed / PopInEnd);
                scaleMult = Mathf.Lerp(0.18f, 1.16f, u);
                alpha = Mathf.Clamp01(a.EmoteElapsed / 0.06f);
            }
            else if (a.EmoteElapsed < SettleEnd)
            {
                float u = (a.EmoteElapsed - PopInEnd) / (SettleEnd - PopInEnd);
                scaleMult = Mathf.Lerp(1.16f, 1.00f, u);
                alpha = 1f;
            }
            else if (timeLeft < FadeOutWindow)
            {
                float u = Mathf.Clamp01(timeLeft / FadeOutWindow);
                scaleMult = Mathf.Lerp(0.55f, 1.00f, u);
                alpha = u;
            }
            else
            {
                scaleMult = 1.00f;
                alpha = 1f;
            }

            Vector3 basePos = ResolveAssassinEmoteOrigin(a, a.VictimPos);
            float lift = Mathf.SmoothStep(0f, AssassinEmoteFloatY, t);
            a.EmoteGo.transform.position = basePos + Vector3.up * lift;

            float worldSize = AssassinEmoteSize * scaleMult;
            a.EmoteGo.transform.localScale = new Vector3(worldSize, worldSize, 1f);

            var cam = HudChrome.MainCamera;
            if (cam != null)
                a.EmoteGo.transform.rotation = cam.transform.rotation;

            if (a.EmoteMat != null)
            {
                var c = new Color(1f, 1f, 1f, alpha);
                a.EmoteMat.color = c;
                if (a.EmoteMat.HasProperty("_BaseColor")) a.EmoteMat.SetColor("_BaseColor", c);
            }
        }

        static void DestroyAssassinEmote(AssassinActor a)
        {
            if (a == null) return;
            if (a.EmoteGo != null) { Object.Destroy(a.EmoteGo); a.EmoteGo = null; }
            if (a.EmoteMat != null) { Object.Destroy(a.EmoteMat); a.EmoteMat = null; }
        }

        static void DestroyAssassinActor(AssassinActor a)
        {
            if (a == null) return;
            if (a.ChargeOrbFx != null && a.ChargeOrbFx.IsAlive) a.ChargeOrbFx.Destroy();
            if (a.ChargeArcsFx != null && a.ChargeArcsFx.IsAlive) a.ChargeArcsFx.Destroy();
            DestroyAssassinEmote(a);
            if (a.Go != null) Object.Destroy(a.Go);
        }

        static void ClearAssassins()
        {
            for (int i = 0; i < assassins.Count; i++)
                DestroyAssassinActor(assassins[i]);
            assassins.Clear();
        }

        static void UpdateSquashRainMusic(Simulation world, float dt)
        {
            var duel = world.Rounds.Duel;
            bool rainActive = duel.IsFighting && (duel.SquashRainRemaining0 > 0f || duel.SquashRainRemaining1 > 0f);
            bool paused = world.IsSimulationPaused;

            if (rainActive)
            {
                HookReload();
                if (!rainAudioLoaded)
                {
                    rainAudioLoaded = true;
                    rainAudioClip = Resources.Load<AudioClip>(SquashRainMusicPath);
                }
                if (rainAudioClip == null) return;

                if (rainAudio == null)
                {
                    rainAudioGo = new GameObject("DuelSquashRainAudio");
                    rainAudioGo.hideFlags = HideFlags.DontSave;
                    rainAudio = rainAudioGo.AddComponent<AudioSource>();
                    rainAudio.playOnAwake = false;
                    rainAudio.spatialBlend = 0f;
                    rainAudio.loop = true;
                    rainAudio.clip = rainAudioClip;
                }

                if (paused)
                {
                    if (rainAudio.isPlaying)
                    {
                        rainAudio.Pause();
                        rainAudioPaused = true;
                    }
                    return;
                }

                if (rainAudioPaused)
                {
                    rainAudioPaused = false;
                    rainAudio.UnPause();
                }
                else if (!rainAudio.isPlaying)
                {
                    rainAudio.time = 0f;
                    rainAudio.Play();
                }

                rainAudioFade = 1f;
                rainAudio.volume = GameSettings.Current.SfxVolume * SquashRainMusicVolume * ViewClock.EnvironmentSfxScale;
                return;
            }

            if (rainAudio == null) return;
            if (paused)
            {
                if (rainAudio.isPlaying)
                {
                    rainAudio.Pause();
                    rainAudioPaused = true;
                }
                return;
            }
            if (rainAudioPaused)
            {
                rainAudioPaused = false;
                rainAudio.UnPause();
            }

            if (rainAudio.isPlaying && rainAudioFade > 0f)
            {
                rainAudioFade = Mathf.Max(0f, rainAudioFade - dt / SquashRainFadeOutSeconds);
                rainAudio.volume = GameSettings.Current.SfxVolume * SquashRainMusicVolume * ViewClock.EnvironmentSfxScale * rainAudioFade;
                if (rainAudioFade <= 0.001f)
                    rainAudio.Stop();
            }
        }

        static void UpdateArenaZoneMusic(Simulation world, float dt, bool suppressByComboMusic)
        {
            var duel = world.Rounds.Duel;
            bool zoneActive = duel.IsFighting && world.Rounds.IsCaptureZoneActive;
            bool musicEnabled = GameSettings.Current.MusicEnabled;
            bool paused = world.IsSimulationPaused;

            if (!musicEnabled)
            {
                if (zoneAudio != null && (zoneAudio.isPlaying || zoneAudioPaused))
                    zoneAudio.Stop();
                zoneAudioPaused = false;
                zoneAudioDucked = false;
                zoneAudioFade = 0f;
                return;
            }

            if (zoneActive)
            {
                HookReload();
                if (!zoneAudioLoaded)
                {
                    zoneAudioLoaded = true;
                    zoneAudioClip = Resources.Load<AudioClip>(ArenaZoneMusicPath);
                }
                if (zoneAudioClip == null) return;

                if (zoneAudio == null)
                {
                    zoneAudioGo = new GameObject("DuelArenaZoneAudio");
                    zoneAudioGo.hideFlags = HideFlags.DontSave;
                    zoneAudio = zoneAudioGo.AddComponent<AudioSource>();
                    zoneAudio.playOnAwake = false;
                    zoneAudio.spatialBlend = 0f;
                    zoneAudio.loop = true;
                    zoneAudio.ignoreListenerPause = true;
                    zoneAudio.clip = zoneAudioClip;
                }

                if (paused)
                {
                    if (zoneAudio.isPlaying)
                    {
                        zoneAudio.Pause();
                        zoneAudioPaused = true;
                    }
                    return;
                }

                bool previewing = GameAudioManager.Instance != null
                    && (GameAudioManager.Instance.PreviewActive || GameAudioManager.Instance.PreviewLoading);
                bool duck = IsSquashRainMusicActive || suppressByComboMusic || previewing;
                float stepDt = dt > 0f ? dt : Time.unscaledDeltaTime;

                if (duck)
                {
                    zoneAudioDucked = true;
                    if (zoneAudio.isPlaying)
                    {
                        zoneAudioFade = Mathf.Max(0f, zoneAudioFade - stepDt / ArenaZoneDuckFadeSeconds);
                        zoneAudio.volume = GameSettings.Current.MusicVolume * ArenaZoneMusicVolume * ViewClock.EnvironmentMusicScale * zoneAudioFade;
                        if (zoneAudioFade <= 0.001f)
                        {
                            zoneAudio.Pause();
                            zoneAudioPaused = true;
                        }
                    }
                    return;
                }

                bool resumingFromDuck = zoneAudioDucked;
                zoneAudioDucked = false;
                if (zoneAudioPaused)
                {
                    zoneAudioPaused = false;
                    zoneAudio.UnPause();
                }
                else if (!zoneAudio.isPlaying)
                {
                    zoneAudio.time = 0f;
                    zoneAudioFade = 1f;
                    zoneAudio.Play();
                }

                zoneAudioFade = resumingFromDuck
                    ? Mathf.Min(1f, zoneAudioFade + stepDt / ArenaZoneResumeFadeSeconds)
                    : Mathf.Min(1f, zoneAudioFade <= 0f ? 1f : zoneAudioFade + stepDt / ArenaZoneResumeFadeSeconds);
                zoneAudio.volume = GameSettings.Current.MusicVolume * ArenaZoneMusicVolume * ViewClock.EnvironmentMusicScale * zoneAudioFade;
                return;
            }

            if (zoneAudio == null) return;
            zoneAudioDucked = false;
            if (paused)
            {
                if (zoneAudio.isPlaying)
                {
                    zoneAudio.Pause();
                    zoneAudioPaused = true;
                }
                return;
            }
            if (zoneAudioPaused)
            {
                zoneAudioPaused = false;
                if (zoneAudioFade > 0.001f) zoneAudio.UnPause();
                else zoneAudio.Stop();
            }

            if (zoneAudio.isPlaying && zoneAudioFade > 0f)
            {
                float stepDt = dt > 0f ? dt : Time.unscaledDeltaTime;
                zoneAudioFade = Mathf.Max(0f, zoneAudioFade - stepDt / ArenaZoneFadeOutSeconds);
                zoneAudio.volume = GameSettings.Current.MusicVolume * ArenaZoneMusicVolume * ViewClock.EnvironmentMusicScale * zoneAudioFade;
                if (zoneAudioFade <= 0.001f)
                {
                    zoneAudio.Stop();
                    zoneAudioFade = 0f;
                }
            }
        }

        static void CleanupSquashRainMusic()
        {
            if (rainAudio != null)
            {
                rainAudio.Stop();
                rainAudio = null;
            }
            if (rainAudioGo != null)
            {
                ViewRuntimeUtils.DestroySafe(rainAudioGo);
                rainAudioGo = null;
            }
            rainAudioPaused = false;
            rainAudioFade = 0f;
        }

        static void CleanupArenaZoneMusic()
        {
            if (zoneAudio != null)
            {
                zoneAudio.Stop();
                zoneAudio = null;
            }
            if (zoneAudioGo != null)
            {
                ViewRuntimeUtils.DestroySafe(zoneAudioGo);
                zoneAudioGo = null;
            }
            zoneAudioPaused = false;
            zoneAudioDucked = false;
            zoneAudioFade = 0f;
        }

        static void ClearHorses()
        {
            for (int i = 0; i < horses.Count; i++)
            {
                var h = horses[i];
                if (h.ModelFx != null && h.ModelFx.IsAlive) h.ModelFx.Destroy();
                if (h.EmoteFx != null && h.EmoteFx.IsAlive) h.EmoteFx.Destroy();
            }
            horses.Clear();
        }

        internal static void CleanupAll()
        {
            ClearHorses();
            ClearAssassins();
            CleanupSquashRainMusic();
            CleanupArenaZoneMusic();
            CleanupTriadAudio();
            DuelTomatoView.CleanupAll();
        }

        static void HookReload()
        {
            if (reloadHooked) return;
            reloadHooked = true;
            Application.quitting += CleanupAll;
#if UNITY_EDITOR
            UnityEditor.AssemblyReloadEvents.beforeAssemblyReload += CleanupAll;
#endif
        }
    }
}
