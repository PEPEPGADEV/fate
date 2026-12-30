using Fbt.Core;
using UnityEngine;
using static Fbt.View.UnitViews;

namespace Fbt.View
{
    /// <summary>
    /// Dedicated FGO Arcade (<c>SVT_0005</c>) combat SFX &amp; Japanese voiceover bank (Tetsu Inada)
    /// for Hassan of the Cursed Arm (<c>Assets/Art/Audio/Resources/Audio/Hassan/</c>).
    /// Routes spatial 3D speech through <see cref="Entry.VoiceAudio"/> with priority gating and no-repeat pools,
    /// and strictly obeys Fog of War, True Invisibility decoy secrecy (<see cref="HassanCues.HideInCloak"/>),
    /// and <see cref="PhantomSounds"/> suppression.
    /// </summary>
    internal sealed class HassanAudio
    {
        const string SfxDir = "Hassan/Sfx/";
        const string VoDir = "Hassan/Voice/";

        // ── Basic Attacks (Cloaked/Uncloaked dirk vs Shaytan/Transplant claws) ─
        public const string SfxAaDirk1 = SfxDir + "sfx_aa_dirk_1";
        public const string SfxAaDirk2 = SfxDir + "sfx_aa_dirk_2";
        public const string SfxAaClaw1 = SfxDir + "sfx_aa_claw_1";
        public const string SfxAaClaw2 = SfxDir + "sfx_aa_claw_2";

        // ── Q — Throwing Dirk, Flank/Backstab, Wall Embed, Cloak Fan & Shotgun ─
        public const string SfxDirkFlick = SfxDir + "sfx_dirk_flick";
        public const string SfxDirkWhistle = SfxDir + "sfx_dirk_whistle";
        public const string SfxDirkHit = SfxDir + "sfx_dirk_hit";
        public const string SfxDirkCrit = SfxDir + "sfx_dirk_crit";
        public const string SfxDirkWall = SfxDir + "sfx_dirk_wall";
        public const string SfxDirkFanBurst = SfxDir + "sfx_dirk_fan_burst";
        public const string SfxDirkFanSweep = SfxDir + "sfx_dirk_fan_sweep";

        // ── D — Presence Concealment & Desert Cloak ──────────────────────────
        public const string SfxStealthShimmer = SfxDir + "sfx_stealth_shimmer";
        public const string SfxCloakSnap = SfxDir + "sfx_cloak_snap";
        public const string SfxDarkWind = SfxDir + "sfx_dark_wind";

        // ── W — Wind Leap & Wall Perch ───────────────────────────────────────
        public const string SfxWindLeap = SfxDir + "sfx_wind_leap";
        public const string SfxWallPerch = SfxDir + "sfx_wall_perch";

        // ── E — Body Modification: Cursed Transplant & Jagged Seam ───────────
        public const string SfxTransplantRip = SfxDir + "sfx_transplant_rip";
        public const string SfxClawCarve = SfxDir + "sfx_claw_carve";
        public const string SfxPoisonSlosh = SfxDir + "sfx_poison_slosh";

        // ── F — Dirk Wire Trap ───────────────────────────────────────────────
        public const string SfxTrapSnap = SfxDir + "sfx_trap_snap";
        public const string SfxTrapShatter = SfxDir + "sfx_trap_shatter";

        // ── T — Shaytan's Grasp ──────────────────────────────────────────────
        public const string SfxGraspLaunch = SfxDir + "sfx_grasp_launch";
        public const string SfxGraspClinch = SfxDir + "sfx_grasp_clinch";
        public const string SfxGraspSlam = SfxDir + "sfx_grasp_slam";

        // ── R — Zabaniya: Delusional Heartbeat & G — Shadow of Alamut ────────
        public const string SfxZabaniyaUnwrap = SfxDir + "sfx_zabaniya_unwrap";
        public const string SfxZabaniyaMiasma = SfxDir + "sfx_zabaniya_miasma";
        public const string SfxZabaniyaSealBreak = SfxDir + "sfx_zabaniya_seal_break";
        public const string SfxZabaniyaArmSnap = SfxDir + "sfx_zabaniya_arm_snap";
        public const string SfxZabaniyaTouch = SfxDir + "sfx_zabaniya_touch";
        public const string SfxZabaniyaMold = SfxDir + "sfx_zabaniya_mold";
        public const string SfxZabaniyaHeartbeat = SfxDir + "sfx_zabaniya_heartbeat";
        public const string SfxZabaniyaSqueeze = SfxDir + "sfx_zabaniya_squeeze";
        public const string SfxZabaniyaShatter = SfxDir + "sfx_zabaniya_shatter";
        public const string SfxZabaniyaGore = SfxDir + "sfx_zabaniya_gore";
        public const string SfxAlamutVortex = SfxDir + "sfx_alamut_vortex";

        sealed class LinePool
        {
            readonly string[] clips;
            int last = -1;
            public readonly float Volume;

            public LinePool(float volume, params string[] ids)
            {
                Volume = volume;
                clips = System.Array.ConvertAll(ids, id => VoDir + id);
            }

            public string Next() => PickRandomNoRepeat(clips, ref last);
            public void Reset() => last = -1;
        }

        // ── Tetsu Inada Voiceline Pools (FGO Arcade SVT_0005) ────────────────
        static readonly LinePool PoolAttackLight = new LinePool(0.84f,
            "vo_atk_01", "vo_atk_02", "vo_atk_03", "vo_atk_04", "vo_atk_05");

        static readonly LinePool PoolAttackHeavy = new LinePool(0.88f,
            "vo_atk_06", "vo_atk_07", "vo_engage_01");

        static readonly LinePool PoolFanZakuro = new LinePool(0.95f,
            "vo_fan_zakuro"); // 「柘榴と散れ！」

        static readonly LinePool PoolDodge = new LinePool(0.90f,
            "vo_dodge_01", "vo_dodge_02");

        static readonly LinePool PoolStealth = new LinePool(0.90f,
            "vo_stealth_01", "vo_stealth_02");

        static readonly LinePool PoolAmbush = new LinePool(0.92f,
            "vo_ambush_01", "vo_ambush_02", "vo_ambush_03");

        static readonly LinePool PoolTransplant = new LinePool(0.94f,
            "vo_transplant_01", "vo_transplant_02", "vo_transplant_03");

        static readonly LinePool PoolFinisher = new LinePool(0.92f,
            "vo_grasp_02", "vo_atk_07", "vo_engage_01");

        static readonly LinePool PoolGrasp = new LinePool(0.94f,
            "vo_grasp_01", "vo_grasp_02", "vo_grasp_03");

        static readonly LinePool PoolZabaniyaShout = new LinePool(1.00f,
            "vo_zabaniya_crush"); // 「ザバーニーヤ！！」 (R1 arm lash & G Alamut execute)

        static readonly LinePool PoolZabaniyaReady = new LinePool(0.94f,
            "vo_zabaniya_ready"); // 「フフフフ、見つけたぞ」

        static readonly LinePool PoolZabaniyaCrushGlobal = new LinePool(1.00f,
            "vo_zabaniya_cast_2"); // 「苦悶を零せ！」 (1.421 s — map-wide R2 heart detonation chant)

        static readonly LinePool PoolAlamutStart = new LinePool(0.96f,
            "vo_alamut_start_1", "vo_alamut_start_2"); // 「瞬きの間に殺してみせよう」

        static readonly LinePool PoolKill = new LinePool(0.94f,
            "vo_kill_01", "vo_kill_02", "vo_kill_03", "vo_kill_04");

        static readonly LinePool PoolDeath = new LinePool(0.96f,
            "vo_dead_01", "vo_dead_02", "vo_dead_03");

        static readonly LinePool[] AllPools =
        {
            PoolAttackLight, PoolAttackHeavy, PoolFanZakuro, PoolDodge, PoolStealth,
            PoolAmbush, PoolTransplant, PoolFinisher, PoolGrasp, PoolZabaniyaShout,
            PoolZabaniyaReady, PoolZabaniyaCrushGlobal, PoolAlamutStart,
            PoolKill, PoolDeath,
        };

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            for (int i = 0; i < AllPools.Length; i++)
                AllPools[i].Reset();
        }

        const float LightEffortCooldown = 0.85f;
        const float StealthShiftCooldown = 0.45f;
        const float DirkHitClusterGap = 0.035f;
        const float CarveClusterGap = 0.055f;
        const float ClawBasicImpactSuppressWindow = 0.14f;
        const float HeldHeartBeatStartDelay = 0.48f;
        const float HeldHeartBeatIntervalMax = 0.96f;
        const float HeldHeartBeatIntervalMin = 0.72f;

        AudioSource voice;
        AudioSource crushSfx;
        GameObject crushVoiceHost;
        AudioSource crushVoice;
        int voicePriority;
        float voiceVolume = 1f;
        float crushSfxVolume = 1f;
        float crushVoiceVolume = 1f;
        bool zabaniyaCrushChant;
        int crushBeatStage;
        float heldHeartBeatTimer = -1f;
        float lightEffortGap;
        float stealthShiftGap;
        float dirkHitGap;
        float carveGap;
        float clawImpactGap;
        float pendingKillTauntDelay = -1f;
        float prevAttackCooldown;
        long seenAttackLandTick = -1;
        uint seenWorldEventId;
        byte lastDelusionFinaleSession;

        public void MarkSeen(Simulation drawnWorld, Unit unit, bool resetActive)
        {
            prevAttackCooldown = unit?.WardAttackCooldown ?? 0f;
            seenAttackLandTick = unit?.LastAttackTick ?? -1;
            if (drawnWorld != null)
            {
                uint maxId = 0;
                var evs = drawnWorld.Events;
                for (int i = 0; i < evs.Count; i++)
                    if (evs[i].Id > maxId) maxId = evs[i].Id;
                seenWorldEventId = maxId;
            }
            if (resetActive || unit == null || !unit.IsAlive)
            {
                zabaniyaCrushChant = false;
                crushBeatStage = 0;
                lastDelusionFinaleSession = 0;
                heldHeartBeatTimer = -1f;
                pendingKillTauntDelay = -1f;
                lightEffortGap = stealthShiftGap = dirkHitGap = carveGap = clawImpactGap = 0f;
                StopVoice();
                StopCrushVoice();
                StopCrushSfx();
            }
        }

        public void Cleanup(Entry e)
        {
            zabaniyaCrushChant = false;
            crushBeatStage = 0;
            lastDelusionFinaleSession = 0;
            heldHeartBeatTimer = -1f;
            pendingKillTauntDelay = -1f;
            lightEffortGap = stealthShiftGap = dirkHitGap = carveGap = clawImpactGap = 0f;
            StopVoice();
            StopCrushVoice();
            StopCrushSfx();
            if (crushSfx != null) { ViewRuntimeUtils.DestroySafe(crushSfx); crushSfx = null; }
            if (crushVoiceHost != null) { ViewRuntimeUtils.DestroySafe(crushVoiceHost); crushVoiceHost = null; }
            crushVoice = null;
            voice = null;
        }

        public void OnPauseChanged(bool paused)
        {
            PauseSource(voice, paused);
            PauseSource(crushVoice, paused);
            PauseSource(crushSfx, paused);
        }

        void StopVoice()
        {
            if (voice != null) voice.Stop();
            voicePriority = 0;
        }

        void StopCrushVoice()
        {
            if (crushVoice != null) crushVoice.Stop();
            zabaniyaCrushChant = false;
        }

        void PlayGlobalCrushVoice(UnitViews owner, Unit unit, LinePool pool)
        {
            if (owner == null || pool == null || PhantomSounds.ShouldSuppressRealSound()) return;
            var clip = LoadClip(pool.Next());
            if (clip == null) return;
            StopVoice();
            if (crushVoice == null)
            {
                // Parented under UnitViews (not Entry.Transform) so Mansion/FoW unit-root muffling never attenuates this map-wide 2D cue.
                crushVoiceHost = new GameObject("HassanCrushVoice2D");
                crushVoiceHost.transform.SetParent(owner.transform, false);
                crushVoice = AddAudioSource(crushVoiceHost, spatial: false, priority: 24);
            }
            if (crushVoice == null || !crushVoice.isActiveAndEnabled) return;
            crushVoice.Stop();
            crushVoice.clip = clip;
            crushVoiceVolume = pool.Volume;
            SyncCrushVoice(unit);
            crushVoice.Play();
            if (owner.wasWorldPaused)
                crushVoice.Pause();
            zabaniyaCrushChant = true;
        }

        void SyncCrushVoice(Unit unit)
        {
            if (crushVoice == null) return;
            // Slight headroom boost (clamped to 1) so the map-wide R2 voice punches clearly over battle SFX at mid SFX slider levels.
            crushVoice.volume = Mathf.Clamp01(GameSettings.Current.SfxVolume * crushVoiceVolume * 1.25f);
            crushVoice.pitch = ViewClock.EffectiveAudioPitch(unit?.TimeScale ?? 1f);
        }

        void StopCrushSfx()
        {
            if (crushSfx != null) crushSfx.Stop();
            crushBeatStage = 0;
        }

        void PlayCancellableCrushSfx(UnitViews owner, Entry e, Unit unit, string clipPath, float volume)
        {
            if (owner == null || e?.Transform == null || PhantomSounds.ShouldSuppressRealSound()) return;
            var clip = LoadClip(clipPath);
            if (clip == null) return;
            if (crushSfx == null)
                crushSfx = AddAudioSource(e.Transform.gameObject, spatial: true, minDist: 14f, maxDist: 95f, priority: 48);
            if (crushSfx == null || !crushSfx.isActiveAndEnabled) return;
            crushSfx.Stop();
            crushSfx.clip = clip;
            crushSfxVolume = volume;
            SyncCrushSfx(unit);
            crushSfx.Play();
            if (owner.wasWorldPaused)
                crushSfx.Pause();
        }

        void SyncCrushSfx(Unit unit)
        {
            if (crushSfx == null) return;
            crushSfx.volume = GameSettings.Current.SfxVolume * crushSfxVolume;
            crushSfx.pitch = ViewClock.EffectiveAudioPitch(unit?.TimeScale ?? 1f);
        }

        void Say(
            UnitViews owner,
            Entry e,
            Unit unit,
            LinePool pool,
            int priority,
            float chance = 1f,
            bool allowEqualOverride = false,
            bool bypassFogCheck = false)
        {
            if (owner == null || e == null || pool == null || PhantomSounds.ShouldSuppressRealSound())
                return;
            if (crushVoice != null && crushVoice.isPlaying)
                return;
            if (!bypassFogCheck && (e.HiddenByFog || e.HiddenByCamo || e.HiddenInSky))
                return;
            if (priority == 0 && lightEffortGap > 0f)
                return;
            if (chance < 1f && Random.value > chance)
                return;

            if (voice == null)
            {
                if (e.VoiceAudio == null) return;
                // Reuse pre-created child VoiceAudio source so AudioLowPassFilter never triggers Unity 6 AddComponent/Destroy warnings.
                voice = ConfigureAudioSource(e.VoiceAudio, spatial: true);
            }
            if (!voice.isActiveAndEnabled) return;
            if (voice.isPlaying)
            {
                bool blocked = allowEqualOverride ? priority < voicePriority : priority <= voicePriority;
                if (blocked || priority == 0)
                    return;
            }

            var clip = LoadClip(pool.Next());
            if (clip == null) return;

            voice.Stop();
            voice.clip = clip;
            voiceVolume = pool.Volume;
            voicePriority = priority;
            if (priority == 0)
                lightEffortGap = LightEffortCooldown;
            SyncVoice(unit);
            voice.Play();
            if (owner.wasWorldPaused)
                voice.Pause();
        }

        void SyncVoice(Unit unit)
        {
            if (voice == null) return;
            voice.volume = GameSettings.Current.SfxVolume * voiceVolume;
            voice.pitch = ViewClock.EffectiveAudioPitch(unit?.TimeScale ?? 1f);
        }

        public void OnAttackStart(UnitViews owner, Unit unit, int variant)
        {
            if (owner == null || unit == null || !unit.IsAlive) return;
            if ((uint)unit.Id >= (uint)owner.entries.Count) return;
            var e = owner.entries[unit.Id];
            if (e == null || e.HiddenByFog || e.HiddenByCamo || e.HiddenInSky || e.MeshHidden) return;

            bool transplant = HassanE.Of(unit)?.IsTransplantActive == true;
            bool shaytan = transplant || HassanD.CurrentForm(unit) == HassanForm.Shaytan;
            string swing = shaytan
                ? ((variant & 1) == 0 ? SfxAaClaw1 : SfxAaClaw2)
                : ((variant & 1) == 0 ? SfxAaDirk1 : SfxAaDirk2);

            Vector3 pos = e.Transform != null ? e.Transform.position + Vector3.up * 1.05f : WorldScale.ToWorld(unit.Position) + Vector3.up * 1.05f;
            float pitch = Random.Range(0.95f, 1.06f);
            owner.PlayPositionalSound(swing, pos, unit.TimeScale, unit.Id, volumeScale: shaytan ? 0.84f : 0.76f, pitchScale: pitch);

            if (shaytan)
                Say(owner, e, unit, PoolAttackHeavy, priority: 0, chance: 0.42f);
            else
                Say(owner, e, unit, PoolAttackLight, priority: 0, chance: 0.34f);
        }

        public void Step(UnitViews owner, Entry e, Simulation drawnWorld, Unit unit, bool hidden)
        {
            if (owner == null || e == null || unit == null) return;

            // Scan global HeroKilled events so Hassan comments on his kills (deferring politely if mid-"ZABANIYA!!").
            if (drawnWorld != null)
            {
                var evs = drawnWorld.Events;
                uint maxId = seenWorldEventId;
                for (int i = 0; i < evs.Count; i++)
                {
                    var ev = evs[i];
                    if (ev.Id <= seenWorldEventId) continue;
                    if (ev.Id > maxId) maxId = ev.Id;
                    if (ev.Kind == SimEventKind.HeroKilled && ev.SecondaryId == unit.Id && ev.UnitId != unit.Id && unit.IsAlive)
                    {
                        bool highVoicePlaying = (voice != null && voice.isPlaying && voicePriority >= 5)
                            || (crushVoice != null && crushVoice.isPlaying);
                        if (highVoicePlaying)
                            pendingKillTauntDelay = 1.15f;
                        else if (!hidden)
                            Say(owner, e, unit, PoolKill, priority: 3);
                    }
                }
                seenWorldEventId = maxId;
            }

            if (owner.wasWorldPaused) return;

            if (!unit.IsAlive)
            {
                StopVoice();
                StopCrushVoice();
                StopCrushSfx();
                heldHeartBeatTimer = -1f;
                pendingKillTauntDelay = -1f;
                prevAttackCooldown = 0f;
                return;
            }

            if (voice != null)
            {
                if (!voice.isPlaying)
                    voicePriority = 0;
                else
                    SyncVoice(unit);
            }

            if (crushVoice != null)
            {
                if (!crushVoice.isPlaying)
                    zabaniyaCrushChant = false;
                else
                    SyncCrushVoice(unit);
            }

            if (crushSfx != null && crushSfx.isPlaying)
                SyncCrushSfx(unit);

            var hrStep = HassanR.Of(unit);
            bool castingR2 = hrStep != null && hrStep.Recast != null && unit.Casting == hrStep.Recast;
            bool inCrushBuildup = hrStep != null && (hrStep.Detonating || castingR2);
            bool inCrushFollowThrough = hrStep != null && hrStep.CrushPoseRemaining > 0f;

            if ((zabaniyaCrushChant || (crushSfx != null && crushSfx.isPlaying))
                && (Simulation.IsEffectivelyStunned(unit) || (!inCrushBuildup && !inCrushFollowThrough)))
            {
                if (zabaniyaCrushChant) StopCrushVoice();
                StopCrushSfx();
            }

            // Escalating cardiac heartbeat pulses across the R2 crush buildup (state-driven fallback if ZabaniyaCrushStart cue was lost to packet loss / FoW)
            if (inCrushBuildup)
            {
                float crushWindup = hrStep.EffectiveCrushWindup(unit);
                float sq = castingR2 && crushWindup > 1e-4f
                    ? Mathf.Clamp01(1f - unit.CastRemaining / crushWindup)
                    : (crushWindup > 1e-4f ? Mathf.Clamp01(1f - hrStep.DetonateRemaining / crushWindup) : hrStep.DetonateProgress01);
                if (crushBeatStage == 0)
                {
                    heldHeartBeatTimer = -1f;
                    crushBeatStage = sq < 0.42f ? 1 : (sq < 0.78f ? 2 : 3);
                    if (!zabaniyaCrushChant && sq < 0.70f)
                        PlayGlobalCrushVoice(owner, unit, PoolZabaniyaCrushGlobal);
                }
                if (crushBeatStage == 1 && sq >= 0.42f)
                {
                    crushBeatStage = 2;
                    PlayCrushTensionBeat(owner, e, drawnWorld, unit, hrStep.MarkedTargetId, hidden, pitch: 1.16f, volume: 0.68f, addSealStress: false);
                }
                else if (crushBeatStage == 2 && sq >= 0.78f)
                {
                    crushBeatStage = 3;
                    PlayCrushTensionBeat(owner, e, drawnWorld, unit, hrStep.MarkedTargetId, hidden, pitch: 1.36f, volume: 0.82f, addSealStress: true);
                }
            }
            else
            {
                crushBeatStage = 0;
            }

            float baseDt = owner != null ? (owner.wasWorldPaused ? 0f : owner.frameDt) : Time.deltaTime;
            float dt = baseDt * Mathf.Max(0f, e.CurrentTimeScale);

            // Repeating cardiac lub-dub while Hassan runs around holding the molded Mirror-Heart (arming + recast window)
            if (hrStep != null && hrStep.HasHeldHeart && !inCrushBuildup)
            {
                if (heldHeartBeatTimer < 0f)
                    heldHeartBeatTimer = HeldHeartBeatStartDelay;
                heldHeartBeatTimer -= dt;
                if (heldHeartBeatTimer <= 0f)
                {
                    bool ready = hrStep.IsRecastReady;
                    float urgency = ready && hrStep.RecastWindow > 1e-4f
                        ? Mathf.Clamp01(1f - hrStep.RecastRemaining / hrStep.RecastWindow)
                        : 0f;
                    float beatPitch = ready ? Mathf.Lerp(1.00f, 1.12f, urgency) : 0.94f;
                    float beatVol = ready ? Mathf.Lerp(0.78f, 0.92f, urgency) : 0.72f;
                    PlayHeartbeatOnHolderAndVictim(owner, e, drawnWorld, unit, hrStep.MarkedTargetId, hidden, beatVol, beatPitch, victimVolumeScale: 0.94f);
                    heldHeartBeatTimer = ready
                        ? Mathf.Lerp(HeldHeartBeatIntervalMax, HeldHeartBeatIntervalMin, urgency)
                        : HeldHeartBeatIntervalMax;
                }
            }
            else
            {
                heldHeartBeatTimer = -1f;
            }
            if (lightEffortGap > 0f) lightEffortGap = Mathf.Max(0f, lightEffortGap - dt);
            if (stealthShiftGap > 0f) stealthShiftGap = Mathf.Max(0f, stealthShiftGap - dt);
            if (dirkHitGap > 0f) dirkHitGap = Mathf.Max(0f, dirkHitGap - dt);
            if (carveGap > 0f) carveGap = Mathf.Max(0f, carveGap - dt);
            if (clawImpactGap > 0f) clawImpactGap = Mathf.Max(0f, clawImpactGap - dt);

            if (pendingKillTauntDelay >= 0f)
            {
                pendingKillTauntDelay -= dt;
                if (pendingKillTauntDelay < 0f && !hidden)
                    Say(owner, e, unit, PoolKill, priority: 3);
            }

            // Cloaked / Uncloaked dirk melee basic hits (and ward / lethal strikes where ShaytanClawHit does not emit):
            if (ConsumeBasicAttackLanded(unit, rollbackEvents: true, ref prevAttackCooldown, ref seenAttackLandTick)
                && clawImpactGap <= 0f && !hidden)
            {
                PlaySound(e, SfxDirkHit, 0.72f);
            }
        }

        public void OnSimEvent(UnitViews owner, Entry e, Unit unit, in SimEvent ev, bool hidden)
        {
            if (ev.Kind == SimEventKind.CastCancel)
            {
                if (zabaniyaCrushChant)
                    StopCrushVoice();
                StopCrushSfx();
            }
            else if (ev.Kind == SimEventKind.HeroKilled && unit != null && ev.UnitId == unit.Id)
            {
                // Detach death monologue onto a world positional source so Entry voice teardown on !IsAlive never truncates it.
                StopVoice();
                StopCrushVoice();
                pendingKillTauntDelay = -1f;
                if (owner == null || PhantomSounds.ShouldSuppressRealSound()) return;
                bool deathVis = !hidden || owner.IsPointVisible(unit.Position);
                if (deathVis)
                {
                    Vector3 pos = e?.Transform != null
                        ? e.Transform.position + Vector3.up * 1.0f
                        : WorldScale.ToWorld(unit.Position) + Vector3.up * 1.0f;
                    owner.PlayPositionalSound(PoolDeath.Next(), pos, 1f, unit.Id, volumeScale: PoolDeath.Volume);
                }
            }
        }

        public void OnAbilityCue(
            UnitViews owner,
            Entry e,
            Simulation world,
            Unit unit,
            Unit ownUnit,
            in SimEvent ev,
            bool own,
            bool hidden,
            bool cuePosVisible,
            Vector3 cueWorld)
        {
            if (owner == null || e == null || unit == null) return;

            switch (ev.SecondaryId)
            {
                case HassanCues.EnterStealth:
                    if (!hidden && stealthShiftGap <= 0f)
                    {
                        stealthShiftGap = StealthShiftCooldown;
                        PlaySound(e, SfxStealthShimmer, 0.50f);
                    }
                    break;

                case HassanCues.BreakStealth:
                    if (!hidden && stealthShiftGap <= 0f)
                    {
                        stealthShiftGap = StealthShiftCooldown;
                        PlaySound(e, SfxCloakSnap, 0.44f);
                    }
                    break;

                case HassanCues.DropCloak:
                    if (!hidden)
                    {
                        PlaySound(e, SfxDarkWind, 0.82f);
                        Say(owner, e, unit, PoolDodge, priority: 1, chance: 0.75f);
                    }
                    if (cuePosVisible)
                        owner.PlayPositionalSound(SfxCloakSnap, cueWorld + Vector3.up * 0.90f, unit.TimeScale, unit.Id, 0.88f);
                    break;

                case HassanCues.FormDropCloak:
                    if (cuePosVisible)
                        owner.PlayPositionalSound(SfxCloakSnap, cueWorld + Vector3.up * 0.90f, unit.TimeScale, unit.Id, 0.70f);
                    break;

                case HassanCues.HideInCloak:
                {
                    // Strictly ally-only so enemies never get an audio tell distinguishing True-Invis cloak hiding from the decoy clone!
                    bool allyViewer = own || (world != null && ownUnit != null && world.AreAllies(unit, ownUnit));
                    if (allyViewer)
                    {
                        PlaySound(e, SfxStealthShimmer, 0.78f);
                        PlaySound(e, SfxCloakSnap, 0.62f);
                        Say(owner, e, unit, PoolStealth, priority: 1, chance: 0.85f, bypassFogCheck: true);
                    }
                    break;
                }

                case HassanCues.ReclaimCloak:
                    if (!hidden && HassanD.CurrentForm(unit) == HassanForm.Cloaked)
                    {
                        PlaySound(e, SfxCloakSnap, 0.84f);
                        PlaySound(e, SfxStealthShimmer, 0.45f);
                    }
                    break;

                case HassanCues.DirkFanThrow:
                    if (!hidden)
                    {
                        PlaySound(e, SfxDirkFanBurst, 0.92f);
                        PlaySound(e, SfxDirkFanSweep, 0.96f);
                        Say(owner, e, unit, PoolFanZakuro, priority: 2, allowEqualOverride: true);
                    }
                    break;

                case HassanCues.DelusionPossessStart:
                {
                    // Strictly ally-only soft takeover SFX (no duplicate vo_zabaniya_ready — that chuckle is reserved for the dying world!).
                    bool allyViewer = own || (world != null && ownUnit != null && world.AreAllies(unit, ownUnit));
                    if (allyViewer)
                    {
                        Vector3 pos = cueWorld + Vector3.up * 1.05f;
                        owner.PlayPositionalSound(SfxStealthShimmer, pos, unit.TimeScale, unit.Id, 0.80f);
                        owner.PlayPositionalSound(SfxZabaniyaTouch, pos, unit.TimeScale, unit.Id, 0.72f);
                    }
                    break;
                }

                case HassanCues.ShadowThrowFlash:
                case HassanCues.DirkThrow:
                    if (!hidden)
                    {
                        Vector3 pos = e.Transform != null ? e.Transform.position + Vector3.up * 1.1f : cueWorld + Vector3.up * 1.1f;
                        float pitch = Random.Range(0.95f, 1.05f);
                        owner.PlayPositionalSound(SfxDirkFlick, pos, unit.TimeScale, unit.Id, 0.86f, pitchScale: pitch);
                        owner.PlayPositionalSound(SfxDirkWhistle, pos, unit.TimeScale, unit.Id, 0.74f, pitchScale: pitch);
                        if (ev.SecondaryId == HassanCues.ShadowThrowFlash)
                            PlaySound(e, SfxStealthShimmer, 0.46f);
                        Say(owner, e, unit, PoolAttackLight, priority: 0, chance: 0.36f);
                    }
                    break;

                case HassanCues.TransplantUnseal:
                    if (!hidden)
                    {
                        PlaySound(e, SfxZabaniyaSealBreak, 0.86f);
                        PlaySound(e, SfxTransplantRip, 0.92f);
                        Say(owner, e, unit, PoolTransplant, priority: 2, allowEqualOverride: true);
                    }
                    break;

                case HassanCues.TransplantShotgunThrow:
                    if (!hidden)
                    {
                        PlaySound(e, SfxDirkFanBurst, 0.80f);
                        PlaySound(e, SfxDirkFlick, 0.94f);
                        PlaySound(e, SfxDirkWhistle, 0.80f);
                        Say(owner, e, unit, PoolAttackHeavy, priority: 1, chance: 0.55f);
                    }
                    break;

                case HassanCues.TransplantClawCarve:
                    clawImpactGap = ClawBasicImpactSuppressWindow;
                    if (cuePosVisible && carveGap <= 0f)
                    {
                        carveGap = CarveClusterGap;
                        Vector3 victimChest = cueWorld + Vector3.up * 1.02f;
                        owner.PlayPositionalSound(SfxPoisonSlosh, victimChest, unit.TimeScale, unit.Id, 0.86f, pitchScale: Random.Range(0.96f, 1.04f));
                        owner.PlayPositionalSound(SfxZabaniyaMold, victimChest, unit.TimeScale, unit.Id, 0.76f);
                    }
                    break;

                case HassanCues.TransplantFinisherSlash:
                    if (!hidden)
                    {
                        PlaySound(e, SfxTransplantRip, 0.96f);
                        PlaySound(e, SfxClawCarve, 0.92f);
                        Say(owner, e, unit, PoolFinisher, priority: 2, allowEqualOverride: true);
                    }
                    if (cuePosVisible)
                        owner.PlayPositionalSound(SfxGraspSlam, cueWorld + Vector3.up * 0.82f, unit.TimeScale, unit.Id, 0.88f);
                    break;

                case HassanCues.TransplantStitchEnd:
                    if (!hidden && !e.MeshHidden)
                    {
                        PlaySound(e, SfxZabaniyaUnwrap, 0.62f);
                        PlaySound(e, SfxCloakSnap, 0.55f);
                    }
                    break;

                case HassanCues.DirkHit:
                case HassanCues.DirkBackstabHit:
                    if (cuePosVisible && dirkHitGap <= 0f)
                    {
                        dirkHitGap = DirkHitClusterGap;
                        bool backstab = ev.SecondaryId == HassanCues.DirkBackstabHit;
                        Vector3 hitPos = cueWorld + Vector3.up * 0.95f;
                        owner.PlayPositionalSound(
                            backstab ? SfxDirkCrit : SfxDirkHit,
                            hitPos,
                            unit.TimeScale,
                            unit.Id,
                            volumeScale: backstab ? 0.94f : 0.78f,
                            pitchScale: Random.Range(0.96f, 1.04f));
                    }
                    break;

                case HassanCues.LeapStart:
                    if (!hidden)
                    {
                        PlaySound(e, SfxWindLeap, 0.86f);
                        Say(owner, e, unit, PoolAttackLight, priority: 0, chance: 0.30f);
                    }
                    break;

                case HassanCues.WallPerch:
                    if (!hidden)
                    {
                        PlaySound(e, SfxWallPerch, 0.82f);
                        PlaySound(e, SfxCloakSnap, 0.52f);
                    }
                    break;

                case HassanCues.ReboundLeap:
                    if (!hidden)
                    {
                        PlaySound(e, SfxWindLeap, 0.95f);
                        PlaySound(e, SfxCloakSnap, 0.68f);
                        Say(owner, e, unit, PoolAmbush, priority: 1, chance: 0.72f);
                    }
                    break;

                case HassanCues.ReboundSlashHit:
                    if (cuePosVisible)
                    {
                        Vector3 hitPos = cueWorld + Vector3.up * 0.95f;
                        owner.PlayPositionalSound(SfxDirkCrit, hitPos, unit.TimeScale, unit.Id, 0.95f);
                        owner.PlayPositionalSound(SfxPoisonSlosh, hitPos, unit.TimeScale, unit.Id, 0.76f);
                    }
                    break;

                case HassanCues.DecoyPoisonBurst:
                    if (cuePosVisible)
                    {
                        Vector3 burstPos = cueWorld + Vector3.up * 0.95f;
                        owner.PlayPositionalSound(SfxDirkCrit, burstPos, unit.TimeScale, unit.Id, 0.92f);
                        owner.PlayPositionalSound(SfxPoisonSlosh, burstPos, unit.TimeScale, unit.Id, 0.88f);
                    }
                    break;

                case HassanCues.TrapPlaced:
                    if (!hidden)
                    {
                        PlaySound(e, SfxDirkFlick, 0.74f);
                        Say(owner, e, unit, PoolStealth, priority: 1, chance: 0.35f);
                    }
                    if (cuePosVisible)
                        owner.PlayPositionalSound(SfxDirkWall, cueWorld + Vector3.up * 1.15f, unit.TimeScale, unit.Id, 0.78f);
                    break;

                case HassanCues.TrapTriggered:
                {
                    bool concealedFromViewer = world != null && ownUnit != null && !world.AreAllies(unit, ownUnit)
                        && HassanT.IsPointInOwnerCloud(unit, ev.Position);
                    if (cuePosVisible && !concealedFromViewer)
                    {
                        Vector3 trigPos = cueWorld + Vector3.up * 1.15f;
                        owner.PlayPositionalSound(SfxTrapSnap, trigPos, unit.TimeScale, unit.Id, 0.92f);
                        owner.PlayPositionalSound(SfxDirkHit, trigPos, unit.TimeScale, unit.Id, 0.78f);
                    }
                    if (!hidden)
                        Say(owner, e, unit, PoolAmbush, priority: 1, chance: 0.45f);
                    break;
                }

                case HassanCues.TrapDestroyed:
                {
                    bool concealedFromViewer = world != null && ownUnit != null && !world.AreAllies(unit, ownUnit)
                        && HassanT.IsPointInOwnerCloud(unit, ev.Position);
                    if (cuePosVisible && !concealedFromViewer)
                        owner.PlayPositionalSound(SfxTrapShatter, cueWorld + Vector3.up * 1.15f, unit.TimeScale, unit.Id, 0.82f);
                    break;
                }

                case HassanCues.ShaytanClawHit:
                    clawImpactGap = ClawBasicImpactSuppressWindow;
                    if (cuePosVisible)
                    {
                        Vector3 hitPos = cueWorld + Vector3.up * 1.0f;
                        owner.PlayPositionalSound(SfxClawCarve, hitPos, unit.TimeScale, unit.Id, 0.88f, pitchScale: Random.Range(0.95f, 1.05f));
                        owner.PlayPositionalSound(SfxGraspClinch, hitPos, unit.TimeScale, unit.Id, 0.74f);
                    }
                    break;

                case HassanCues.SandCloudCast:
                    if (!hidden)
                        Say(owner, e, unit, PoolStealth, priority: 2, allowEqualOverride: true);
                    if (cuePosVisible)
                    {
                        Vector3 cloudPos = cueWorld + Vector3.up * 0.85f;
                        owner.PlayPositionalSound(SfxAlamutVortex, cloudPos, unit.TimeScale, unit.Id, 0.90f);
                        owner.PlayPositionalSound(SfxDarkWind, cloudPos, unit.TimeScale, unit.Id, 0.84f);
                    }
                    break;

                case HassanCues.ZabaniyaCastStart:
                    if (!hidden)
                    {
                        PlaySound(e, SfxZabaniyaUnwrap, 0.94f);
                        PlaySound(e, SfxZabaniyaMiasma, 0.78f);
                    }
                    break;

                case HassanCues.ZabaniyaLash:
                    if (!hidden)
                    {
                        PlaySound(e, SfxZabaniyaSealBreak, 0.92f);
                        PlaySound(e, SfxZabaniyaArmSnap, 0.88f);
                        Say(owner, e, unit, PoolZabaniyaShout, priority: 4, allowEqualOverride: true);
                    }
                    break;

                case HassanCues.ZabaniyaArmMiss:
                    if (!hidden)
                        PlaySound(e, SfxCloakSnap, 0.68f);
                    break;

                case HassanCues.ZabaniyaLinkMolded:
                    heldHeartBeatTimer = HeldHeartBeatStartDelay;
                    if (cuePosVisible)
                    {
                        Vector3 chest = cueWorld + Vector3.up * 1.05f;
                        owner.PlayPositionalSound(SfxZabaniyaTouch, chest, unit.TimeScale, unit.Id, 0.92f);
                        owner.PlayPositionalSound(SfxZabaniyaMold, chest, unit.TimeScale, unit.Id, 0.95f);
                    }
                    break;

                case HassanCues.ZabaniyaHeartReady:
                {
                    heldHeartBeatTimer = HeldHeartBeatIntervalMax;
                    if (!hidden)
                    {
                        PlaySound(e, SfxZabaniyaMold, 0.55f);
                        Say(owner, e, unit, PoolZabaniyaReady, priority: 3);
                    }
                    var hr = HassanR.Of(unit);
                    PlayHeartbeatOnHolderAndVictim(owner, e, world, unit, hr != null ? hr.MarkedTargetId : -1, hidden, volume: 1.00f, pitch: 1.00f, victimVolumeScale: 0.95f);
                    break;
                }

                case HassanCues.ZabaniyaLinkBroken:
                    heldHeartBeatTimer = -1f;
                    if (zabaniyaCrushChant) StopCrushVoice();
                    StopCrushSfx();
                    if (!hidden)
                    {
                        PlaySound(e, SfxTrapShatter, 0.68f);
                        PlaySound(e, SfxDarkWind, 0.58f);
                    }
                    if (cuePosVisible && (hidden || e.Transform == null || Vector3.SqrMagnitude(cueWorld - e.Transform.position) > 8.5f * 8.5f))
                        owner.PlayPositionalSound(SfxTrapShatter, cueWorld + Vector3.up * 1.05f, unit.TimeScale, unit.Id, 0.62f);
                    break;

                case HassanCues.ZabaniyaCrushStart:
                {
                    heldHeartBeatTimer = -1f;
                    crushBeatStage = 1;
                    // Global 2D map-wide chant ("苦悶を零せ！", 1.421 s) bypasses FoW & distance across the unlimited-range
                    // 1.50 s R2 crush cast and cuts off immediately if Hassan is stunned, killed, or cancelled mid-cast.
                    PlayGlobalCrushVoice(owner, unit, PoolZabaniyaCrushGlobal);
                    if (!hidden)
                    {
                        // Duck concurrent squeeze/mold SFX under the map-wide voice so the phrase cuts cleanly through combat.
                        PlayCancellableCrushSfx(owner, e, unit, SfxZabaniyaSqueeze, 0.56f);
                        PlaySound(e, SfxZabaniyaMold, 0.42f);
                    }
                    if (cuePosVisible)
                    {
                        Vector3 victimChest = cueWorld + Vector3.up * 1.05f;
                        owner.PlayPositionalSound(SfxZabaniyaHeartbeat, victimChest, unit.TimeScale, unit.Id, 0.62f, pitchScale: 0.96f);
                        bool farOrHidden = hidden || e.Transform == null
                            || Vector3.SqrMagnitude(cueWorld - e.Transform.position) > 8.5f * 8.5f;
                        if (farOrHidden)
                            owner.PlayPositionalSound(SfxZabaniyaSqueeze, victimChest, unit.TimeScale, unit.Id, 0.48f);
                    }
                    break;
                }

                case HassanCues.ZabaniyaCrush:
                case HassanCues.ZabaniyaExecute:
                case HassanCues.DelusionHeartPierce:
                {
                    zabaniyaCrushChant = false;
                    StopCrushSfx();
                    bool isDelusionPierce = ev.SecondaryId == HassanCues.DelusionHeartPierce;
                    bool grandCombo = isDelusionPierce || ev.SecondaryId == HassanCues.ZabaniyaExecute;
                    var hgPierce = isDelusionPierce ? HassanCombo.Of(unit) : null;
                    bool isPierceParticipant = isDelusionPierce && ownUnit != null && (ownUnit.Id == unit.Id || (hgPierce != null && ownUnit.Id == hgPierce.TargetUnitId));
                    bool separated = !cuePosVisible || e.Transform == null
                        || Vector3.SqrMagnitude(cueWorld - e.Transform.position) > 9.0f * 9.0f;
                    if (!hidden && separated && !isDelusionPierce)
                        PlaySound(e, SfxZabaniyaShatter, 0.88f);
                    if (cuePosVisible || isPierceParticipant)
                    {
                        Vector3 victimChest = cueWorld + Vector3.up * 1.05f;
                        bool spatial = !isPierceParticipant;
                        owner.PlayPositionalSound(SfxZabaniyaShatter, victimChest, unit.TimeScale, unit.Id, 1.00f, spatial: spatial, bypassEnvironmentMuffle: isPierceParticipant);
                        owner.PlayPositionalSound(SfxZabaniyaGore, victimChest, unit.TimeScale, unit.Id, 1.00f, spatial: spatial, bypassEnvironmentMuffle: isPierceParticipant);
                        if (isDelusionPierce)
                        {
                            owner.PlayPositionalSound(HassanDelusionFx.SfxFleshStab, victimChest, unit.TimeScale, unit.Id, 1.00f, spatial: spatial, bypassEnvironmentMuffle: isPierceParticipant);
                            owner.PlayPositionalSound(HassanDelusionFx.SfxBloodGushA, victimChest, unit.TimeScale, unit.Id, 1.00f, spatial: spatial, bypassEnvironmentMuffle: isPierceParticipant);
                            owner.PlayPositionalSound(HassanDelusionFx.SfxBloodGushB, victimChest, unit.TimeScale, unit.Id, 0.90f, spatial: spatial, bypassEnvironmentMuffle: isPierceParticipant, pitchScale: 0.94f);
                            owner.PlayPositionalSound(HassanDelusionFx.SfxBloodyKill, victimChest, unit.TimeScale, unit.Id, 0.88f, spatial: spatial, bypassEnvironmentMuffle: isPierceParticipant);
                        }
                        else
                        {
                            owner.PlayPositionalSound(SfxGraspSlam, victimChest, unit.TimeScale, unit.Id, grandCombo ? 1.00f : 0.86f);
                        }
                    }
                    break;
                }

                case HassanCues.DelusionStalkStart:
                {
                    // Strictly silent for enemies: only Hassan and his allies hear the soft stealth entry cue.
                    bool allyViewer = own || (world != null && ownUnit != null && world.AreAllies(unit, ownUnit));
                    if (allyViewer)
                    {
                        PlaySound(e, SfxStealthShimmer, 0.72f);
                        PlaySound(e, SfxDarkWind, 0.58f);
                        Say(owner, e, unit, PoolStealth, priority: 2, allowEqualOverride: true, bypassFogCheck: true);
                    }
                    break;
                }

                case HassanCues.DelusionFinaleStart:
                {
                    // Beat 1 (victim face close-up + Hassan standing right behind their back): eerie silence + unwrap + booming heartbeat
                    // (deduped per SessionId so client prediction + snapshot resync never double-fire; voice climax waits for Beat 2 "ZABANIYA!!").
                    var hg = HassanCombo.Of(unit);
                    byte session = hg != null ? hg.SessionId : (byte)0;
                    if (session != 0 && session == lastDelusionFinaleSession)
                        break;
                    lastDelusionFinaleSession = session;
                    bool isParticipant = own || (ownUnit != null && hg != null && ownUnit.Id == hg.TargetUnitId);
                    if (!hidden || isParticipant)
                    {
                        PlaySound(e, SfxZabaniyaUnwrap, 0.94f);
                        PlaySound(e, SfxZabaniyaSealBreak, 0.88f);
                    }
                    if (cuePosVisible || isParticipant)
                    {
                        Vector3 chest = cueWorld + Vector3.up * 1.05f;
                        bool spatial = !isParticipant;
                        owner.PlayPositionalSound(SfxZabaniyaHeartbeat, chest, unit.TimeScale, unit.Id, 0.98f, spatial: spatial, bypassEnvironmentMuffle: isParticipant, pitchScale: 0.92f);
                        owner.PlayPositionalSound(SfxDarkWind, chest, unit.TimeScale, unit.Id, 0.78f, spatial: spatial, bypassEnvironmentMuffle: isParticipant, pitchScale: 0.88f);
                    }
                    break;
                }
            }
        }

        void PlayHeartbeatOnHolderAndVictim(
            UnitViews owner,
            Entry e,
            Simulation world,
            Unit unit,
            int markedTargetId,
            bool hidden,
            float volume,
            float pitch,
            float victimVolumeScale = 1f)
        {
            if (owner == null || e == null || unit == null || PhantomSounds.ShouldSuppressRealSound()) return;

            if (!hidden && e.Transform != null)
            {
                Vector3 casterPos = e.Transform.position + Vector3.up * 1.15f;
                owner.PlayPositionalSound(SfxZabaniyaHeartbeat, casterPos, unit.TimeScale, unit.Id, volume, pitchScale: pitch);
            }

            if (world != null && markedTargetId >= 0 && (uint)markedTargetId < (uint)owner.entries.Count)
            {
                var ve = owner.entries[markedTargetId];
                if (ve != null && !ve.HiddenByFog && ve.Transform != null)
                {
                    bool farOrHidden = hidden || e.Transform == null
                        || Vector3.SqrMagnitude(ve.Transform.position - e.Transform.position) > 8.5f * 8.5f;
                    if (farOrHidden)
                    {
                        Vector3 victimPos = ve.Transform.position + Vector3.up * 1.15f;
                        owner.PlayPositionalSound(SfxZabaniyaHeartbeat, victimPos, unit.TimeScale, unit.Id, volume * victimVolumeScale, pitchScale: pitch);
                    }
                }
            }
        }

        void PlayCrushTensionBeat(
            UnitViews owner,
            Entry e,
            Simulation world,
            Unit unit,
            int markedTargetId,
            bool hidden,
            float pitch,
            float volume,
            bool addSealStress)
        {
            if (owner == null || e == null || unit == null || PhantomSounds.ShouldSuppressRealSound()) return;

            PlayHeartbeatOnHolderAndVictim(owner, e, world, unit, markedTargetId, hidden, volume, pitch);

            if (!hidden && e.Transform != null)
            {
                Vector3 casterPos = e.Transform.position + Vector3.up * 1.15f;
                if (addSealStress)
                    owner.PlayPositionalSound(SfxZabaniyaSealBreak, casterPos, unit.TimeScale, unit.Id, 0.42f, pitchScale: 1.18f);
                else
                    owner.PlayPositionalSound(SfxZabaniyaMold, casterPos, unit.TimeScale, unit.Id, 0.34f, pitchScale: 1.12f);
            }

            if (addSealStress && world != null && markedTargetId >= 0 && (uint)markedTargetId < (uint)owner.entries.Count)
            {
                var ve = owner.entries[markedTargetId];
                if (ve != null && !ve.HiddenByFog && ve.Transform != null)
                {
                    bool farOrHidden = hidden || e.Transform == null
                        || Vector3.SqrMagnitude(ve.Transform.position - e.Transform.position) > 8.5f * 8.5f;
                    if (farOrHidden)
                    {
                        Vector3 victimPos = ve.Transform.position + Vector3.up * 1.15f;
                        owner.PlayPositionalSound(SfxZabaniyaSealBreak, victimPos, unit.TimeScale, unit.Id, 0.38f, pitchScale: 1.18f);
                    }
                }
            }
        }
    }
}
