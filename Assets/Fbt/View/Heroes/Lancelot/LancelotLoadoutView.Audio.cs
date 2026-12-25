using Fbt.Core;
using Fbt.Net;
using UnityEngine;
using static Fbt.View.UnitViews;

namespace Fbt.View
{
    // Sounds that belong to no single skill: his voice, the basic attack, the music of Madness.
    internal sealed partial class LancelotLoadoutView
    {
        // The swing is heard this long before the blow of a basic attack lands.
        const float SwingLead = 0.10f;
        /// <summary>Music of the form: "The Battle Is to the Strong", Fate/Zero (the user's file). Without it the form is simply silent.</summary>
        const string MadnessMusic = "Lancelot/madness_ost";
        const float MusicNear = 14f, MusicFar = 52f, MusicVolume = 0.9f, MusicIn = 4f, MusicOut = 1.6f;
        // Second of the track where the whole orchestra strikes. It meets the burst of the form, so the wind-up plays the rise before it (from about 18.4).
        const float MusicStrike = 19.44f;

        float attackCooldown, musicFade;
        long attackTick = -1, swungTick = -1;
        bool musicOn, musicHeard;

        public bool IsComboMusicActive => musicOn;
        public bool SuppressesMatchMusic => musicHeard;

        void Shout(Entry e) => PlaySound(e, PickRandomNoRepeat(Shouts, ref lastShout), 0.8f);

        void StepAttackSounds(UnitViews owner, Entry e, Unit unit, bool hidden)
        {
            bool landed = ConsumeBasicAttackLanded(unit, rollbackEvents: true, ref attackCooldown, ref attackTick);
            if (unit.LastAttackTick < swungTick) swungTick = unit.LastAttackTick;
            bool swings = unit.LastAttackTick > swungTick && unit.AttackSwingRemaining > 0f && unit.AttackSwingRemaining <= SwingLead;
            if (swings) swungTick = unit.LastAttackTick;
            if (hidden || !(swings || landed) || LancelotArmory.Of(unit)?.IsRangedBasicAttackActive(unit) == true) return; // the shots sound by their cues
            var style = StyleOf(owner, unit, null);
            if (swings) PlaySwing(e, style, 0.7f);
            if (landed) PlaySound(e, PickRandomNoRepeat(style.Hits, ref lastHit), style.HitVolume * 0.7f);
        }

        void StopMusic(Entry e)
        {
            if (musicOn && e?.ComboMusic != null)
            {
                e.ComboMusic.Stop();
                e.ComboMusic.loop = false;
            }
            musicOn = musicHeard = false;
            musicFade = 0f;
        }

        // Heard from him by everyone near; the match music gives way to it.
        void StepMusic(UnitViews owner, Entry e, Simulation world, Unit unit, bool hidden, bool own)
        {
            var net = owner.net;
            bool silent = !GameSettings.Current.MusicEnabled || net != null && (net.CanPreview && net.PreviewPodium || net.CurrentLobbyPhase != LobbyPhase.InMatch)
                || world != null && world.Rounds.Enabled && world.Rounds.MatchEnded;
            if (silent)
            {
                StopMusic(e);
                return;
            }
            bool windup = unit.Casting is LancelotMadness;
            bool form = unit.IsAlive && (windup || LancelotMadness.FormOf(unit) != null);
            if (form && !musicOn) StartMusic(owner, e, windup ? unit.CastRemaining : 0f);
            if (!musicOn) return;
            if (owner.wasWorldPaused) return;
            if (e.ComboMusic == null || !e.ComboMusic.isPlaying)
            {
                StopMusic(e);
                return;
            }
            bool seen = form && !hidden && !e.MeshHidden;
            musicFade = Mathf.MoveTowards(musicFade, seen ? 1f : 0f, (seen ? MusicIn : MusicOut) * Time.deltaTime);
            if (!form && musicFade <= 0.005f)
            {
                StopMusic(e);
                return;
            }
            e.ComboMusic.volume = GameSettings.Current.MusicVolume * MusicVolume * musicFade;
            var camera = Camera.main;
            musicHeard = musicFade > 0.2f && (own || camera != null && Vector3.Distance(camera.transform.position, e.Transform.position) < MusicFar - 4f);
        }

        void StartMusic(UnitViews owner, Entry e, float untilBurst)
        {
            var clip = LoadClip(MadnessMusic);
            if (clip == null || e.Transform == null) return;
            if (e.ComboMusic == null) e.ComboMusic = AddAudioSource(e.Transform.gameObject, spatial: true, minDist: MusicNear, maxDist: MusicFar);
            if (e.ComboMusic == null) return;
            ConfigureAudioSource(e.ComboMusic, spatial: true, minDist: MusicNear, maxDist: MusicFar);
            e.ComboMusic.Stop();
            e.ComboMusic.clip = clip;
            e.ComboMusic.loop = true;
            e.ComboMusic.time = Mathf.Clamp(MusicStrike - untilBurst, 0f, clip.length * 0.5f);
            e.ComboMusic.volume = 0f;
            e.ComboMusic.Play();
            if (owner.wasWorldPaused) e.ComboMusic.Pause();
            musicOn = true;
            musicFade = 0f;
        }
    }
}
