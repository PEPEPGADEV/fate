using System.Collections.Generic;
using Fbt.Core;
using Fbt.Net;
using UnityEngine;

namespace Fbt.View
{
    public sealed partial class UnitViews
    {
        // Created by ChatGPT/Codex: matches the imported Harpy RenderSound event used by each lightning root.
        const int MaxLightningVoices = 20;
        readonly List<AudioSource> lightningPool = new List<AudioSource>();
        readonly List<AudioLowPassFilter> lightningLowPassPool = new List<AudioLowPassFilter>();
        readonly List<int> lightningOwners = new List<int>();
        int nextLightningVoice;

        AudioSource CreateLightningVoice()
        {
            var voiceGo = new GameObject("Combo lightning sound");
            voiceGo.transform.SetParent(transform);
            var source = voiceGo.AddComponent<AudioSource>();
            source.playOnAwake = false; source.spatialBlend = 1f; source.dopplerLevel = 0f;
            source.rolloffMode = AudioRolloffMode.Linear; source.minDistance = 12f; source.maxDistance = 95f;
            var lowPass = voiceGo.AddComponent<AudioLowPassFilter>();
            lowPass.cutoffFrequency = 22000f; lowPass.lowpassResonanceQ = 1.15f; lowPass.enabled = false;
            lightningPool.Add(source);
            lightningLowPassPool.Add(lowPass);
            lightningOwners.Add(-1);
            return source;
        }

        void PrewarmZenitsuCombo()
        {
            // 0.1s waves of 3-4 strikes over 0.9s keep ~36 trees alive simultaneously (+4 pending LateUpdate recycle).
            VfxPlayer.Precache("particles/main/heroes/zenitsu/zenitsu_g/zenitsu_lighting_strike.vpcf", 42);
            VfxPlayer.Precache("particles/main/heroes/zenitsu/zenitsu_g/zen_blinkv2.vpcf", 4);
            VfxPlayer.Precache("particles/main/heroes/zenitsu/zenitsu_d/zenitsu_burst_futurework.vpcf", 4);
            string[] clips =
            {
                "Zenitsu/harpystorm_transfer_01", "Zenitsu/harpystorm_transfer_02",
                "Zenitsu/harpystorm_transfer_03", "Zenitsu/harpystorm_transfer_04",
                "Zenitsu/zenitsu_combo", "Zenitsu/zenitsu_G_ost", "Zenitsu/zenitsu_G_ost2",
                "Zenitsu/zenitsu_G_q", "Zenitsu/zenitsu_G_q2", "Zenitsu/zenitsu_G_q3",
            };
            for (int i = 0; i < clips.Length; i++)
                if (!soundClips.ContainsKey(clips[i])) soundClips[clips[i]] = Resources.Load<AudioClip>("Audio/" + clips[i]);
            while (lightningPool.Count < MaxLightningVoices) CreateLightningVoice();
        }

        void PlayLightningSound(Vector3 position, float unitTimeScale, int unitId = -1)
        {
            string key = "Zenitsu/harpystorm_transfer_0" + Random.Range(1, 5);
            if (!soundClips.TryGetValue(key, out var clip))
            {
                clip = Resources.Load<AudioClip>("Audio/" + key);
                soundClips.Add(key, clip);
            }
            if (clip == null) return;
            int idx = -1;
            for (int i = 0; i < lightningPool.Count; i++)
                if (lightningPool[i] != null && !lightningPool[i].isPlaying) { idx = i; break; }
            if (idx < 0)
            {
                if (lightningPool.Count < MaxLightningVoices) { CreateLightningVoice(); idx = lightningPool.Count - 1; }
                else idx = nextLightningVoice++ % lightningPool.Count;
            }
            var source = lightningPool[idx];
            lightningOwners[idx] = unitId;
            source.transform.position = position;
            source.volume = GameSettings.Current.SfxVolume;
            ViewClock.ApplyBulletTimeAudio(source, null, lightningLowPassPool[idx], unitTimeScale);
            source.clip = clip;
            source.Play();
        }

        // Created by ChatGPT/Codex: impacts play on the actual victim, including a lethal hit.
        void PlayImpact(int victimId)
        {
            if (victimId >= 0 && victimId < entries.Count && !entries[victimId].Hidden) PlaySound(entries[victimId], "YH-hit");
        }


        // Created by ChatGPT/Codex.
        const string ZenitsuBreath = "particles/main/heroes/zenitsu/zenitsu_d/zen_breath.vpcf";
        const string ZenitsuBurst = "particles/main/heroes/zenitsu/zenitsu_d/zenitsu_burst_futurework.vpcf";

        // Created by ChatGPT/Codex: the hold, clear cue and bursts follow the caster's drawn simulation.
        bool ShowZenitsuFinisher(Entry e, Unit unit, bool hidden)
        {
            var d = ZenitsuD.Of(unit);
            if (d == null) return false;
            if (NewZenitsuEvent(d.LastFinisherTick, ref e.SeenZenitsuFinisher) && !hidden && d.FinishDuration == ZenitsuD.FinisherDelay)
                PlaySound(e, Random.Range(0, 2) == 0 ? "Zenitsu/zenitsu_d_clear" : "Zenitsu/zenitsu_d_clear2");
            if (NewZenitsuEvent(d.LastBurstTick, ref e.SeenZenitsuBurst))
            {
                foreach (int id in d.BurstTargets)
                {
                    if (id < 0 || id >= entries.Count) continue;
                    var target = entries[id];
                    if (target.Hidden || !target.Transform.gameObject.activeSelf) continue;
                    PlaySound(target, Random.Range(0, 2) == 0 ? "Zenitsu/zenitsu_d_mark" : "Zenitsu/zenitsu_d_mark2");
                    SpawnTimed(ZenitsuBurst, unit, id, target.HitLocation, 0.75f, target.Transform.position, target.Transform.rotation, boneAttachment: target.HitLocation != null);
                }
            }
            if (!d.Finishing || d.FinishDuration != ZenitsuD.FinisherDelay) return false;
            const string clip = "spell17";
            float rate = ZenitsuD.FinisherRate * unit.TimeScale;
            if (e.Animation != null && e.Animation[clip] is AnimationState state)
            {
                if (e.Clip != clip && PlayFromStart(e, clip, rate, unit.TimeScale))
                    state.time = (ZenitsuD.FinisherDelay - unit.LockRemaining) * ZenitsuD.FinisherRate;
                state.speed = rate;
            }
            return true;
        }

        // Created by ChatGPT/Codex: a small reconciliation shift is still the same finisher event.
        static bool NewZenitsuEvent(long tick, ref long seen)
        {
            if (tick <= seen) return false;
            bool shifted = seen >= 0 && tick - seen < ZenitsuD.FinisherDelay / 2f / Simulation.TickDt;
            seen = tick;
            return !shifted;
        }

        // Created by ChatGPT/Codex: cues and height read the same drawn timeline as the paired motion.
        bool ShowZenitsuE(Entry e, Unit unit, bool hidden, bool own)
        {
            var air = ZenitsuE.Of(unit);
            if (air == null) return false;
            const string root = "particles/main/heroes/zenitsu/";
            var at = e.Transform;
            var ground = new Vector3(at.position.x, WorldScale.GroundY(at.position.x, at.position.z), at.position.z);
            if (!air.Airborne || air.Interrupted || ZenitsuE.AirDuration - air.AirRemaining >= ZenitsuE.RiseDuration)
            {
                e.ZenitsuRise?.Stop(); e.ZenitsuRise = null;
            }
            if (!air.Airborne) { e.ZenitsuFall?.Stop(); e.ZenitsuFall = null; }
            if (NewZenitsuEvent(air.LastHitTick, ref e.SeenEHit) && !hidden && air.TargetId >= 0 && air.TargetId < entries.Count)
            {
                var victim = entries[air.TargetId];
                if (!victim.Hidden) PlaySound(victim, "Zenitsu/zenitsu_e_hit");
            }
            if (NewZenitsuEvent(air.LastAirTick, ref e.SeenEAir) && !hidden && air.Airborne)
            {
                PlaySound(e, "Zenitsu/zenitsu_e_lift");
                var rise = SpawnTimed(root + "zenitsu_e/kez_katana_impale.vpcf", unit, -1, null,
                    ZenitsuE.RiseDuration, at.position + Vector3.up * 2f, at.rotation);
                e.ZenitsuRise = rise;
                rise?.SetControlPoint(3, ground + Vector3.up * ((air.AirHeight + ZenitsuE.CasterHeightOffset) * WorldScale.MetersPerUnit), at.rotation);
            }
            if (air.Airborne && (air.Interrupted || air.AirRemaining <= ZenitsuE.FallDuration + ZenitsuE.FallEffectLead)
                && NewZenitsuEvent(air.LastAirTick, ref e.SeenEDrop) && !hidden)
            {
                PlaySound(e, "Zenitsu/zenitsu_e_drop");
                var fall = SpawnTimed(root + "zenitsu_dash/zen_lighting_impale_strike.vpcf", unit, -1, null,
                    ZenitsuE.FallDuration + ZenitsuE.FallEffectLead, at.position + Vector3.up * 2.56f, at.rotation);
                e.ZenitsuFall = fall;
                fall?.SetControlPoint(3, at.position - Vector3.up * 7.68f, at.rotation);
            }
            if (NewZenitsuEvent(air.LastLandTick, ref e.SeenELand) && !hidden)
            {
                SpawnTimed(root + "zenitsu_e/zen_e_dust.vpcf", unit, -1, null, 1.6f, ground, at.rotation);
                // shortcut: stock projected decals, deferred light and inherited flecks are skipped by the VFX runtime; add them when this landing needs full Source parity.
                var crack = SpawnTimed(root + "zenitsu_dash/zen_aftershock_crack.vpcf", unit, -1, null, 1.5f, ground, at.rotation);
                VfxPlayer.SetControlPointValue(crack, 1, Vector3.one * 300f);
                crack?.SetControlPoint(3, ground, at.rotation);
                if (own) FollowCamera.Shake(22f, 0.4f);
            }
            if (!air.Airborne) return false;
            const string clip = "1";
            float rate = 0.7f * unit.TimeScale;
            if (e.Animation != null && e.Animation[clip] is AnimationState state)
            {
                if (e.Clip != clip && PlayFromStart(e, clip, rate, unit.TimeScale))
                    state.time = (ZenitsuE.AirDuration - air.AirRemaining) * 0.7f;
                state.speed = rate;
            }
            return true;
        }

        // Created by ChatGPT/Codex: mirror F's route visibility, precast, strike and per-victim sounds.
        bool ShowZenitsuF(Entry e, Unit unit, bool hidden, bool own, Unit viewer)
        {
            var f = ZenitsuF.Of(unit);
            if (own) RouteCamera = null;
            if (f == null) return false;
            const string root = "particles/main/heroes/zenitsu/";
            bool planning = unit.IsAlive && unit.Casting == f;
            int shown = planning && !hidden && (own || viewer != null && unit.Team != viewer.Team) ? f.Points.Count : 0;
            if (shown != e.ShownRouteCount)
            {
                if (shown < e.ShownRouteCount)
                {
                    foreach (var beam in e.RouteEffects) beam.Destroy();
                    e.RouteEffects.Clear(); e.ShownRouteCount = 0;
                }
                var start = WorldScale.ToWorld(e.ShownRouteCount > 0 ? f.Points[e.ShownRouteCount - 1] : f.Origin);
                for (int i = e.ShownRouteCount; i < shown; i++)
                {
                    var end = WorldScale.ToWorld(f.Points[i]);
                    var beam = VfxPlayer.Play(own ? root + "zenitsu_f/zenitsu_range.vpcf" : "particles/main/vfx/warning/zenitsu_f.vpcf", start, Quaternion.identity);
                    if (beam != null)
                    {
                        beam.BindClock(unit.Id);
                        beam.SetControlPoint(2, own ? start : end, Quaternion.identity);
                        if (own)
                        {
                            beam.SetControlPoint(1, end, Quaternion.identity);
                            VfxPlayer.SetControlPointValue(beam, 4, Vector3.one * 255f);
                            VfxPlayer.SetControlPointValue(beam, 6, Vector3.right);
                        }
                        e.RouteEffects.Add(beam);
                    }
                    if (own)
                    {
                        var precast = VfxPlayer.Play(root + "zenitsu_f/zenitsu_precast_a.vpcf", start, Quaternion.identity);
                        if (precast != null)
                        {
                            precast.BindClock(unit.Id);
                            precast.SetControlPoint(2, end, Quaternion.identity);
                            e.RouteEffects.Add(precast);
                        }
                    }
                    start = end;
                }
                e.ShownRouteCount = shown;
            }
            if (own && planning && f.Points.Count > 0) RouteCamera = WorldScale.ToWorld(f.Points[f.Points.Count - 1]);
            if (f.LastReleaseTick > e.SeenFRelease)
            {
                e.SeenFRelease = f.LastReleaseTick;
                e.HeardGodspeedVictims.Clear();
                if (!hidden)
                {
                    SpawnTimed(root + "zenitsu_g/zenitsu_g_release.vpcf", unit, -1, null, 3.5f, e.Transform.position, e.Transform.rotation);
                    PlaySound(e, "Zenitsu/zenitsu_combo");
                }
            }
            if (f.LastStrikeTick > e.SeenFStrike)
            {
                e.SeenFStrike = f.LastStrikeTick;
                if (!hidden)
                {
                    var origin = WorldScale.ToWorld(f.StrikeOrigin) + Vector3.up * 0.5f;
                    var strike = SpawnTimed(root + "zenitsu_f/zenitsu_strike.vpcf", unit, -1, null, 3f, origin, Quaternion.identity);
                    strike?.SetControlPoint(1, origin + Vector3.up * 14f, Quaternion.identity);
                    PlaySound(e, "Zenitsu/zenitsu_F_vfx");
                    // Created by ChatGPT/Codex: the strike particle's original RenderSound cue is played explicitly.
                    PlaySound(e, "Zenitsu/harpystorm_transfer_0" + Random.Range(1, 5));
                    if (own || viewer != null && System.Numerics.Vector2.Distance(viewer.Position, f.StrikeOrigin) <= 1200f)
                        FollowCamera.Shake(12f, 1f);
                }
            }
            foreach (int id in f.HitTargets)
                if (e.HeardGodspeedVictims.Add(id) && !hidden && id >= 0 && id < entries.Count && !entries[id].Hidden)
                    PlaySound(entries[id], "Zenitsu/zenitsu_e_drop");
            if (!f.Releasing || !unit.IsAlive) return false;
            const string clip = "spell8";
            if (e.Animation?[clip] is AnimationState state)
            {
                if (e.Clip != clip && PlayFromStart(e, clip, unit.TimeScale, unit.TimeScale)) state.time = ZenitsuF.ReleaseDuration - f.ReleaseRemaining;
                state.speed = unit.TimeScale;
            }
            return true;
        }

        // Created by ChatGPT/Codex: the impulse follows the lifted victim on the caster's clock.
        void ShowZenitsuR(Entry e, Unit unit, bool hidden)
        {
            var r = ZenitsuR.Of(unit);
            if (r == null) return;
            if (!r.OwnTarget || hidden) { e.RImpulse?.Destroy(); e.RImpulse = null; }
            if (NewZenitsuEvent(r.LastAirTick, ref e.SeenRAir) && !hidden && r.OwnTarget && r.TargetId >= 0 && r.TargetId < entries.Count)
            {
                var victim = entries[r.TargetId];
                e.RImpulse = SpawnTimed("particles/main/vfx/vfx_hit_impulse.vpcf", unit, r.TargetId, victim.Transform,
                    r.AirRemaining, victim.Transform.position, victim.Transform.rotation);
            }
            if (r.HitTargets.Count < e.RHitCount) e.RHitCount = r.HitTargets.Count;
            if (unit.LastExecuteAbility == 7 && NewZenitsuEvent(unit.LastExecuteTick, ref e.SeenRRelease)) e.RHitCount = 0;
            while (e.RHitCount < r.HitTargets.Count)
            {
                int id = r.HitTargets[e.RHitCount++];
                if (!hidden && id >= 0 && id < entries.Count && !entries[id].Hidden)
                    PlaySound(entries[id], "Zenitsu/zenitsu_e_drop");
            }
        }

        // Created by ChatGPT/Codex: T has a world opening, an attached charge seal and retained final contacts.
        void ShowZenitsuT(Entry e, Unit unit, bool hidden)
        {
            var t = ZenitsuT.Of(unit);
            if (t == null) return;
            if (NewZenitsuEvent(t.LastReleaseTick, ref e.SeenDanceRelease))
            {
                e.DanceHitCount = 0;
                if (!hidden) PlaySound(e, "Zenitsu/zenitsu_t_normal");
            }
            if (NewZenitsuEvent(t.LastOpeningTick, ref e.SeenDanceOpening) && !hidden)
            {
                var ground = WorldScale.ToWorld(t.OpeningPosition);
                var shock = SpawnTimed("particles/main/heroes/zenitsu/zenitsu_r/earthshaker_arcana_aftershock_v2.vpcf",
                    unit, -1, null, 1.5f, ground, Quaternion.identity);
                if (shock != null)
                {
                    VfxPlayer.SetControlPointValue(shock, 1, Vector3.one * t.AftershockRadius);
                    shock.SetControlPoint(3, ground, Quaternion.identity);
                }
            }
            bool pulsing = !hidden && unit.IsAlive && unit.Casting == t && t.LastPulseTick >= 0;
            if (!pulsing) { e.TPulse?.Stop(); e.TPulse = null; }
            else
            {
                if (e.TPulse == null)
                {
                    e.TPulse = VfxPlayer.Play("particles/main/heroes/zenitsu/zenitsu_shared/4261000_seal.vpcf",
                        e.Transform.position, e.Transform.rotation);
                    e.TPulse?.BindClock(unit.Id);
                }
                if (e.TPulse != null)
                    e.TPulse.SetControlPoint(0, e.Transform.position, e.Transform.rotation);
            }
            while (e.DanceHitCount < t.HitTargets.Count)
            {
                int id = t.HitTargets[e.DanceHitCount++];
                if (!hidden && id >= 0 && id < entries.Count && !entries[id].Hidden)
                    PlaySound(entries[id], "Zenitsu/zenitsu_e_drop");
            }
        }

        // Created by ChatGPT/Codex: the combo's camera remains local; its particles and impacts use the drawn timeline.
        bool ShowZenitsuCombo(Entry e, Unit unit, bool hidden, bool own)
        {
            var g = ZenitsuCombo.Of(unit);
            if (g == null) return false;
            for (int i = 0; i < lightningPool.Count; i++)
                if ((lightningOwners[i] == unit.Id || lightningOwners[i] < 0) && lightningPool[i] != null && lightningPool[i].isPlaying)
                    ViewClock.ApplyBulletTimeAudio(lightningPool[i], null, lightningLowPassPool[i], unit.TimeScale);
            const string root = "particles/main/heroes/zenitsu/";
            bool pulsing = !hidden && unit.IsAlive && unit.Casting == g && g.LastPulseTick >= 0;
            if (!pulsing) { e.ComboPulse?.Stop(); e.ComboPulse = null; }
            else
            {
                if (e.ComboPulse == null)
                {
                    e.ComboPulse = VfxPlayer.Play(root + "zenitsu_shared/4261000_seal.vpcf", e.Transform.position, e.Transform.rotation);
                    e.ComboPulse?.BindClock(unit.Id);
                }
                if (e.ComboPulse != null)
                    e.ComboPulse.SetControlPoint(0, e.Transform.position, e.Transform.rotation);
            }
            if (g.BlinkEvent < e.SeenComboBlink) e.SeenComboBlink = g.BlinkEvent;
            if (g.LastBlastTick > e.SeenComboBlast)
            {
                bool shifted = e.SeenComboBlast >= 0 && g.LastBlastTick - e.SeenComboBlast < 12;
                e.SeenComboBlast = g.LastBlastTick;
                if (!hidden && !shifted)
                {
                    SpawnTimed(root + "zenitsu_g/zenitsu_g_release.vpcf", unit, -1, null, 3.5f,
                        WorldScale.ToWorld(g.LaunchOrigin), e.Transform.rotation);
                    PlaySound(e, "Zenitsu/zenitsu_combo");
                }
            }
            if (g.BlinkEvent > e.SeenComboBlink)
            {
                e.SeenComboBlink = g.BlinkEvent;
                if (!hidden) SpawnTimed(root + "zenitsu_g/zen_blinkv2.vpcf", unit, -1, null, 2f,
                    WorldScale.ToWorld(g.BlinkPosition) + Vector3.up * (g.BlinkHeight * WorldScale.MetersPerUnit), Quaternion.identity);
            }
            if (g.LastLightningTick > e.SeenComboLightning)
            {
                bool shifted = e.SeenComboLightning >= 0 && g.LastLightningTick - e.SeenComboLightning < 6;
                e.SeenComboLightning = g.LastLightningTick;
                if (!hidden && !shifted)
                    foreach (var position in g.LightningPositions)
                    {
                        var at = WorldScale.ToWorld(position);
                        var fx = SpawnTimed(root + "zenitsu_g/zenitsu_lighting_strike.vpcf", unit, -1, null, 0.9f, at, Quaternion.identity, destroyImmediate: true);
                        fx?.SetControlPoint(2, at, Quaternion.identity);
                        PlayLightningSound(at, unit.TimeScale, unit.Id);
                    }
            }
            bool music = GameSettings.Current.MusicEnabled && own && unit.IsAlive && g.Stage >= ThunderComboStage.Cinematic;
            if (e.ComboMusic == null && music)
            {
                e.ComboMusic = e.Transform.gameObject.AddComponent<AudioSource>();
                e.ComboMusic.playOnAwake = false; e.ComboMusic.spatialBlend = 0f;
            }
            if (e.ComboSfx == null && music)
            {
                e.ComboSfx = e.Transform.gameObject.AddComponent<AudioSource>();
                e.ComboSfx.playOnAwake = false; e.ComboSfx.spatialBlend = 0f;
            }
            if (e.ComboMusic != null) e.ComboMusic.volume = GameSettings.Current.MusicVolume;
            if (!music)
            {
                if (e.ComboMusic != null) e.ComboMusic.Stop();
            if (e.ComboSfx != null) e.ComboSfx.Stop();
                e.ComboMusicStarted = false;
            }
            else if (!e.ComboMusicStarted)
            {
                e.ComboMusicStarted = true;
                string ostKey = "Zenitsu/zenitsu_G_ost" + (Random.Range(0, 2) == 0 ? "" : "2");
                if (!soundClips.TryGetValue(ostKey, out var ostClip)) soundClips[ostKey] = ostClip = Resources.Load<AudioClip>("Audio/" + ostKey);
                e.ComboMusic.clip = ostClip;
                e.ComboMusic.Play();
            }
            if (unit.LastCastTick > e.SeenComboCast)
            {
                bool shifted = e.SeenComboCast >= 0 && unit.LastCastTick - e.SeenComboCast < 6;
                e.SeenComboCast = unit.LastCastTick;
                if (!shifted)
                {
                    if (unit.LastCastAbility == 9 && own) FollowCamera.Shake(10f, 5f);
                    if (unit.LastCastAbility == 10)
                    {
                        e.HeardComboVictims.Clear();
                        if (own && e.ComboSfx != null)
                        {
                            int sample = Random.Range(0, 3);
                            string qKey = "Zenitsu/zenitsu_G_q" + (sample == 0 ? "" : (sample + 1).ToString());
                            if (!soundClips.TryGetValue(qKey, out var clip)) soundClips[qKey] = clip = Resources.Load<AudioClip>("Audio/" + qKey);
                            if (clip != null) e.ComboSfx.PlayOneShot(clip, GameSettings.Current.SfxVolume);
                        }
                    }
                }
            }
            if (g.InFlight || e.ComboStage >= ThunderComboStage.Flight)
                foreach (int id in ZenitsuD.Of(unit).MarkedTargets)
                    if (e.HeardComboVictims.Add(id) && !hidden && id >= 0 && id < entries.Count && !entries[id].Hidden) PlaySound(entries[id], "Zenitsu/zenitsu_e_drop");
            string pose = g.Stage == ThunderComboStage.Overcharge ? "spell8"
                : g.Stage == ThunderComboStage.DashPrecast ? "spell8_reserve"
                : g.Stage == ThunderComboStage.Flight || g.Stage == ThunderComboStage.Blink ? "spell9_reserve" : null;
            if (pose != null && !ZenitsuD.Of(unit).Finishing && e.Animation?[pose] is AnimationState state)
            {
                float rate = (g.Stage == ThunderComboStage.DashPrecast ? 1.2f : 1f) * unit.TimeScale;
                if (e.ComboStage != g.Stage || e.Clip != pose) PlayFromStart(e, pose, rate, unit.TimeScale);
                state.speed = rate;
            }
            e.ComboStage = g.Stage;
            return g.Active;
        }

        // Created by ChatGPT/Codex: both the pose and the effect follow the actual charge/dash lifecycle.
        static bool ShowZenitsuChargeAndDash(Entry e, Unit unit, bool hidden)
        {
            bool charging = unit.IsAlive && !unit.IsStunned && (unit.Casting is ZenitsuChargedDash || unit.Casting is ZenitsuF || unit.Casting is ZenitsuCombo);
            // Created by ChatGPT/Codex: R's final windup reuses the charge pose without restarting the charge particle.
            var dance = ZenitsuT.Of(unit);
            bool preparing = unit.IsAlive && !unit.IsStunned && (ZenitsuR.Of(unit)?.Stage == ThunderLaunchStage.Windup || dance?.Preparing == true);
            var dash = unit.Dash;
            bool routeDash = dash != null && dash.AbilityIndex >= 0 && unit.Abilities[dash.AbilityIndex] is ZenitsuF;
            // Created by ChatGPT/Codex: combo Q uses the original enlarged lightning tree.
            bool comboDash = dash != null && dash.AbilityIndex >= 0 && unit.Abilities[dash.AbilityIndex] is ZenitsuComboDash;
            bool dashing = unit.IsAlive && dash != null && dash.AbilityIndex >= 0 && (unit.Abilities[dash.AbilityIndex] is ZenitsuChargedDash || routeDash || comboDash);
            // Created by ChatGPT/Codex: full E replaces the falling model with the same lightning as its dash.
            bool falling = ZenitsuE.Of(unit)?.Falling == true;
            const string root = "particles/main/heroes/zenitsu/";
            const string chargePath = root + "zenitsu_shared/zenitsu_charge.vpcf";
            string path = hidden ? null : charging ? chargePath
                : comboDash ? root + "zenitsu_dash/stormspirit_orchid_ball_lightning_big.vpcf"
                : dashing && dance?.Stage == ThunderDanceStage.Passes ? root + "zenitsu_r/zen_dash_lightning.vpcf"
                : routeDash ? root + "zenitsu_f/stormspirit_orchid_ball_lightning_withtrails.vpcf"
                : dashing || falling ? root + (falling || ZenitsuChargedDash.IsFullDash(unit) ? "zenitsu_dash/stormspirit_orchid_ball_lightning.vpcf"
                    : "zenitsu_shared/stormspirit_orchid_ball_lightning_simple.vpcf") : null;

            var at = e.Transform;
            if (e.ZenitsuEffectPath != path)
            {
                if (e.ZenitsuEffect is VfxPlayer.Effect previous)
                {
                    if (hidden) previous.Destroy();
                    else
                    {
                        if (e.ZenitsuEffectPath == chargePath)
                            previous.ClockMultiplier = 1f;
                        else
                            previous.SetControlPoint(2, at.position, at.rotation);
                        previous.Stop();
                    }
                }
                e.ZenitsuEffectPath = path;
                e.ZenitsuEffect = path != null ? VfxPlayer.Play(path, at.position, at.rotation) : null;
                e.ZenitsuEffect?.BindClock(unit.Id);
                // Created by ChatGPT/Codex.
                BindParticleModel(e.ZenitsuEffect, e);
            }

            // Created by ChatGPT/Codex: airborne staging owns its pose but keeps its lightning attached.
            if (!charging && !dashing && !preparing)
            {
                if (e.ZenitsuEffect != null)
                {
                    e.ZenitsuEffect.ClockMultiplier = 1f;
                    e.ZenitsuEffect.SetControlPoint(2, at.position, at.rotation);
                }
                return false;
            }
            string clip = charging || preparing ? "spell9" : routeDash ? "walk" : "spell15";
            float clockMultiplier = charging && (unit.Casting is ZenitsuChargedDash || unit.Casting is ZenitsuF)
                ? unit.ResourceGainMultiplier
                : dashing ? dash.Clock.Scale : 1f;
            float rate = unit.TimeScale * clockMultiplier;
            // Created by ChatGPT/Codex: F stretches the entire charge pose over its remaining cast after spending D.
            float poseScale = charging && unit.Casting is ZenitsuF f && e.Animation?[clip] != null
                ? e.Animation[clip].length / f.ChargeCastDuration
                : charging && unit.Casting is ZenitsuT t && e.Animation?[clip] != null ? e.Animation[clip].length / t.CastTime : 1f;
            // Created by ChatGPT/Codex: the combo charge pose spans all three seconds without consuming D's reserve.
            if (charging && unit.Casting is ZenitsuCombo g && e.Animation?[clip] != null) poseScale = e.Animation[clip].length / g.CastTime;
            if (e.Animation != null && e.Animation[clip] is AnimationState state)
            {
                if (e.Clip != clip && PlayFromStart(e, clip, rate * poseScale, unit.TimeScale))
                {
                    float elapsed = charging ? unit.Casting is ZenitsuF godspeed ? godspeed.ChargeCastDuration - unit.CastRemaining
                        : unit.Casting.CastTime - unit.CastRemaining
                        : preparing ? dance?.Preparing == true
                            ? (dance.Stage == ThunderDanceStage.CloseWindup ? ZenitsuT.CloseWindupDuration : ZenitsuT.DistantWindupDuration) - dance.StageRemaining
                            : ZenitsuR.WindupDuration - ZenitsuR.Of(unit).StageRemaining : dash.Elapsed;
                    state.time = charging || preparing ? elapsed * poseScale : elapsed % state.length;
                }
                state.speed = rate * poseScale;
            }
            if (e.ZenitsuEffect != null)
            {
                e.ZenitsuEffect.ClockMultiplier = clockMultiplier;
                e.ZenitsuEffect.SetControlPoint(charging ? 0 : 2, at.position, at.rotation);
            }
            return true;
        }

        // Created by ChatGPT/Codex.
        static void ClearZenitsuEffect(Entry e)
        {
            // Created by ChatGPT/Codex: a rebind or disconnect stops owner-only music and charge particles.
            e.ComboPulse?.Destroy(); e.ComboPulse = null;
            if (e.ComboMusic != null) e.ComboMusic.Stop();
            if (e.ComboSfx != null) e.ComboSfx.Stop();
            e.ComboMusicStarted = false; e.ComboStage = ThunderComboStage.None;
            // Created by ChatGPT/Codex.
            e.TPulse?.Destroy(); e.TPulse = null;
            // Created by ChatGPT/Codex.
            e.RImpulse?.Destroy(); e.RImpulse = null;
            // Created by ChatGPT/Codex.
            foreach (var beam in e.RouteEffects) beam.Destroy();
            e.RouteEffects.Clear(); e.ShownRouteCount = 0;
            // Created by ChatGPT/Codex.
            e.ZenitsuRise?.Destroy(); e.ZenitsuRise = null;
            e.ZenitsuFall?.Destroy(); e.ZenitsuFall = null;
            e.ZenitsuEffect?.Destroy();
            e.ZenitsuEffect = null;
            e.ZenitsuEffectPath = null;
        }

    }
}
