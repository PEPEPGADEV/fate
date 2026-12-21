using System.Collections.Generic;
using Fbt.Core;
using Fbt.Net;
using UnityEngine;
using static Fbt.View.UnitViews;

namespace Fbt.View
{
    /// <summary>
    /// Valencina sounds and voice. Everything hangs on the kit's cues, never on clip seconds: cast speed scales the clips.
    /// A thrust sounds when the pass starts, its round when the thrust meets a target.
    /// </summary>
    // shortcut: no sounds for T and for her death (Limbus has none).
    internal sealed class ValencinaAudio
    {
        const string Sfx = "Valencina/Sfx/", Lines = "Valencina/Voice/9SV-BAT8-";
        const string Draw = Sfx + "thumbfather_1_1-1", Slash = Sfx + "thumbfather_1_1-2", SlashBack = Sfx + "thumbfather_1_2";
        const string Shot = Sfx + "thumbfather_2_1", Slide = Sfx + "thumbfather_2_2-1", Thrust = Sfx + "thumbfather_2_3";
        const string Ignite = Sfx + "thumbfather_3_1-1", LowSpin = Sfx + "thumbfather_3_1-2", Cut = Sfx + "thumbfather_3_2-2";
        const string HeavyCut = Sfx + "thumbfather_3_2-4", GoldenLayer = Sfx + "thumbfather_3_4-1";
        const string ClashWon = Sfx + "thumbfather_p_3", ClashWonTail = Sfx + "thumbfather_w_1", Leap = Sfx + "human_jump";
        const string Reload = Sfx + "thumbrodion_ad3-2", DryClick = Sfx + "thumbrodion_ad3-1";
        const string Evade = Sfx + "Evade_Win", Graze = Sfx + "Defense_Evasion";
        const string Plunge = Sfx + "thumbfather_3_3", Finale = Sfx + "thumbfather_3_4-2", FinaleTail = GoldenLayer, FinaleStep = Sfx + "thumbfather_3_4-3";
        const string TremorBurst = "LeiHeng/Sfx/eomcapo_1_1-0", TremorBurstScorch = "LeiHeng/Sfx/eomcapo_3_3-2";
        static readonly string[] Clashes = { Sfx + "thumbfather_p_1", Sfx + "thumbfather_p_2", ClashWon };

        // Between the two sweeps of Q1, and from the shot to the slide after it, in seconds of the clips.
        const float SpinSecondSweep = 0.20f / 0.23f, SlideAfterShot = 0.18f, ClashTailDelay = 0.10f;
        // Every strike is recorded at full scale: under a second sound it steps back, or the sum clips and rasps.
        const float GoldenVolume = 0.45f, UnderGolden = 0.6f, GlintVolume = 0.4f;
        // G: the second cut after the pass and after the second strike, and what follows the shot, in seconds of the clip.
        const float PassSecondCut = 0.09f, StrikeSecondCut = 0.18f, FinaleTailDelay = 0.35f, FinaleStepDelay = 0.70f;
        const float ZoneSoundGap = 0.2f, ClashSoundGap = 0.1f, SlashSoundGap = 0.15f;
        const float SecondHitDelay = 0.09f; // both hits of Contrattempo land in one tick: the ear needs them apart
    const string Theme = "Valencina/valencina_theme";
        const float ThemeVolume = 0.5f, ThemeFadeSeconds = 0.8f;

        /// <summary>Lines for one moment; the same one never comes twice in a row.</summary>
        sealed class LinePool
        {
            readonly string[] clips;
            int last = -1;
            public readonly float Volume;

            public LinePool(float volume, params string[] ids)
            {
                Volume = volume;
                clips = System.Array.ConvertAll(ids, id => Lines + id);
            }

            public string Next() => PickRandomNoRepeat(clips, ref last);
            public void Reset() => last = -1;
        }

        // Families as Limbus numbers them; the quiet ones (BR1, BR3-1) play at full volume.
        static readonly LinePool Light = new LinePool(1f, "BR1-1", "BR1-1-01", "BR1-1-02", "BR1-1-03", "BR1-1-04", "BR1-1-05", "BR1-1-06");
        static readonly LinePool Breath = new LinePool(1f, "BR3-1", "BR3-1-01", "BR3-1-02", "BR3-1-03", "BR3-1-04", "BR3-1-05", "BR3-1-06",
            "BR3-1-07", "BR3-1-08", "BR3-1-09", "BR3-1-10");
        static readonly LinePool Strike = new LinePool(0.85f, "BR3-2", "BR3-2-01", "BR3-2-02", "BR3-2-03", "BR3-2-04", "BR3-2-05", "BR3-2-06",
            "BR3-2-07", "BR3-2-08", "BR3-2-09", "BR3-2-10");
        static readonly LinePool CervoShort = new LinePool(1f, "BR4-3", "BR4-3-01");
        static readonly LinePool CervoHeavy = new LinePool(0.9f, "BR4-1", "BR4-1-01", "BR4-1-02", "BR4-1-03", "BR4-1-04", "BR4-2", "BR4-2-01",
            "BR4-4", "BR4-4-01");
        static readonly LinePool BlastSecond = new LinePool(0.9f, "BR5-1", "BR3-2-10");
        static readonly LinePool BlastFinish = new LinePool(0.9f, "BR5-2", "BR5-2-01");
        static readonly LinePool ElefanteLaugh = new LinePool(1f, "06-1", "06-1-01");
        static readonly LinePool ElefanteThird = new LinePool(0.9f, "06-2");
        static readonly LinePool ElefanteFinish = new LinePool(0.95f, "06-3", "06-3-01", "06-4", "06-4-01");
        static readonly LinePool Won = new LinePool(0.95f, "BR2-1", "BR2-1-01", "BR2-1-02", "BR2-1-03", "BR2-1-04");
        static readonly LinePool Tied = new LinePool(1f, "BR1-1-04", "BR3-2-07", "BR1-1-06", "BR3-1-02", "BR3-1");
        static readonly LinePool ReadHit = new LinePool(1f, "08");
        static readonly LinePool ReadMissed = new LinePool(1f, "11-1", "11-2", "11-2-01", "11-2-02", "11-2-03");

        // One phrase for the whole G, the other one the next time.
        static readonly LinePool Disposal = new LinePool(1f, "07-1", "07-2");

        static readonly LinePool[] AllPools =
        {
            Light, Breath, Strike, CervoShort, CervoHeavy, BlastSecond, BlastFinish,
            ElefanteLaugh, ElefanteThird, ElefanteFinish, Won, Tied, ReadHit, ReadMissed, Disposal,
        };

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            for (int i = 0; i < AllPools.Length; i++)
                AllPools[i].Reset();
        }

        AudioSource voice;
        int voicePriority;
        float voiceVolume = 1f;
        readonly List<(string Clip, float Volume, float Delay)> delayed = new List<(string, float, float)>();
        bool shotArmed, shotSpent, shotDashSeen, secondCutArmed, disposalDraw, wasInZone, readSlashHeard;
        ValencinaCue shotCue;
        float zoneGap, clashGap, slashGap;
        int lastClash = -1;
        float prevAttackCooldown;
        long seenAttackTick = -1;
        bool themeOn;
        int themeRound = -1;
        float themeGain;

        /// <summary>Her theme is the music of the match, also while the world is paused and the source with it.</summary>
        public bool MusicActive { get; private set; }

        public void MarkSeen(Unit unit, bool resetActive)
        {
            LoadClip(TremorBurst);
            LoadClip(TremorBurstScorch);
            delayed.Clear();
            shotArmed = secondCutArmed = disposalDraw = false;
            wasInZone = ValencinaD.Of(unit)?.InRhythmZone == true;
            prevAttackCooldown = unit?.WardAttackCooldown ?? 0f;
            seenAttackTick = unit?.LastAttackTick ?? -1;
            if (resetActive || unit == null || !unit.IsAlive) StopVoice();
            if (resetActive) themeOn = false;
        }

        public void Cleanup(Entry e)
        {
            themeOn = false;
            MusicActive = false;
            if (e?.ComboMusic != null) e.ComboMusic.Stop();
            delayed.Clear();
            StopVoice();
            if (voice != null) ViewRuntimeUtils.DestroySafe(voice);
            voice = null;
        }

        public void OnPauseChanged(bool paused) => PauseSource(voice, paused);

        void StopVoice()
        {
            if (voice != null) voice.Stop();
            voicePriority = 0;
        }

        /// <summary>One voice at a time: a lower priority waits, an equal or higher one cuts in.</summary>
        void Say(UnitViews owner, Entry e, Unit unit, LinePool pool, int priority, float chance = 1f)
        {
            if (PhantomSounds.ShouldSuppressRealSound()) return;
            if (chance < 1f && Random.value > chance) return;
            if (voice == null)
            {
                if (e.Audio == null) return;
                voice = AddAudioSource(e.Audio.gameObject, spatial: true);
            }
            if (!voice.isActiveAndEnabled) return;
            if (voice.isPlaying && (priority < voicePriority || priority == 0)) return;
            var clip = LoadClip(pool.Next());
            if (clip == null) return;
            voice.Stop();
            voice.clip = clip;
            voiceVolume = pool.Volume;
            voicePriority = priority;
            SyncVoice(unit);
            voice.Play();
            if (owner.wasWorldPaused) voice.Pause();
        }

        void SyncVoice(Unit unit)
        {
            voice.volume = GameSettings.Current.SfxVolume * voiceVolume;
            voice.pitch = ViewClock.EffectiveAudioPitch(unit?.TimeScale ?? 1f);
        }

        public void OnCastStart(UnitViews owner, Entry e, Unit unit, Ability ability, bool hidden)
        {
            delayed.Clear();
            secondCutArmed = disposalDraw = false;
            if (hidden) return;
            switch (ability)
            {
                case ValencinaQ:
                case ValencinaD:
                    PlaySound(e, Draw);
                    break;
                case ValencinaQRecast:
                    PlaySound(e, Leap, 0.6f);
                    break;
                case ValencinaWRecast:
                    PlaySound(e, Slide);
                    break;
                case ValencinaW:
                    PlaySound(e, Ignite, 0.85f);
                    break;
                case ValencinaF:
                    PlaySound(e, Draw);
                    break;
                case ValencinaR:
                    PlaySound(e, Draw);
                    Say(owner, e, unit, Breath, priority: 1);
                    break;
                case ValencinaG:
                    disposalDraw = true;
                    PlaySound(e, Ignite);
                    Say(owner, e, unit, Disposal, priority: 5);
                    break;
                case ValencinaSeriesStrike { Series: ValencinaG, Number: 3 }:
                    PlaySound(e, Cut, 0.6f);
                    break;
                case ValencinaSeriesStrike { Series: ValencinaR, Number: 4 }:
                    PlaySound(e, LowSpin, 0.8f);
                    break;
            }
        }

        public void OnCue(UnitViews owner, Entry e, Unit unit, ValencinaCue cue, bool golden, bool spent, bool hidden)
        {
            bool disposal = cue >= ValencinaCue.Disposal1 && cue <= ValencinaCue.Disposal5;
            if (disposal || (cue >= ValencinaCue.Blast1 && cue <= ValencinaCue.Elefante4))
            {
                shotArmed = disposal ? cue == ValencinaCue.Disposal5 : cue != ValencinaCue.Blast3;
                shotSpent = spent;
                shotDashSeen = false;
                shotCue = cue;
                secondCutArmed = cue == ValencinaCue.Disposal1 || cue == ValencinaCue.Disposal2;
                disposalDraw = false;
            }
            if (cue == ValencinaCue.Slash1 || cue == ValencinaCue.Slash2) slashGap = SlashSoundGap;
            if (cue == ValencinaCue.ReadSlash) readSlashHeard = false;
            if (hidden) return;
            // The trigger of G comes right behind its golden layer.
            if (golden) PlaySound(e, GoldenLayer, cue == ValencinaCue.Disposal5 ? 0.3f : GoldenVolume);
            float strike = golden ? UnderGolden : 1f;
            switch (cue)
            {
                case ValencinaCue.Reload: // E's cast; with Contrappunto only a read inside a series
                    PlaySound(e, Reload);
                    break;
                case ValencinaCue.Spin:
                    PlaySound(e, Slash, 0.9f);
                    delayed.Add((SlashBack, 0.9f, SpinSecondSweep * (ValencinaQ.Of(unit)?.CastTimeFor(unit) ?? 0.23f)));
                    Say(owner, e, unit, Light, priority: 0, chance: 0.6f);
                    break;
                case ValencinaCue.Pierce:
                    PlaySound(e, Thrust, 0.95f * strike);
                    Say(owner, e, unit, Light, priority: 1, chance: 0.8f);
                    break;
                case ValencinaCue.Coniglio1:
                    PlaySound(e, LowSpin, 0.95f);
                    Say(owner, e, unit, Breath, priority: 0, chance: 0.7f);
                    break;
                case ValencinaCue.Coniglio2:
                    PlaySound(e, Thrust, 0.95f * strike);
                    Say(owner, e, unit, Strike, priority: 1, chance: 0.8f);
                    break;
                case ValencinaCue.Lunge:
                    PlaySound(e, Slash, 0.9f);
                    Say(owner, e, unit, Breath, priority: 0, chance: 0.7f);
                    break;
                case ValencinaCue.Cervo1:
                    PlaySound(e, SlashBack, 0.9f * strike);
                    Say(owner, e, unit, CervoShort, priority: 0, chance: 0.6f);
                    break;
                case ValencinaCue.Cervo2:
                    PlaySound(e, Thrust, 0.95f * strike);
                    Say(owner, e, unit, Strike, priority: 1, chance: 0.6f);
                    break;
                case ValencinaCue.Cervo3:
                    PlaySound(e, HeavyCut, strike);
                    Say(owner, e, unit, CervoHeavy, priority: 2);
                    break;
                case ValencinaCue.Stance:
                case ValencinaCue.RhythmMiss:
                    PlaySound(e, Slide);
                    break;
                case ValencinaCue.Foresight:
                    PlaySound(e, Ignite, 0.6f);
                    break;
                case ValencinaCue.Blast1:
                    PlaySound(e, Thrust, 0.95f);
                    Say(owner, e, unit, Strike, priority: 1);
                    break;
                case ValencinaCue.Blast2:
                    PlaySound(e, Thrust, 0.95f * strike);
                    Say(owner, e, unit, BlastSecond, priority: 1);
                    break;
                case ValencinaCue.Blast3:
                    PlaySound(e, HeavyCut, strike);
                    Say(owner, e, unit, BlastFinish, priority: 3);
                    break;
                case ValencinaCue.Elefante1:
                    PlaySound(e, Leap, 0.9f);
                    break;
                case ValencinaCue.Elefante2:
                    PlaySound(e, Thrust, 0.95f * strike);
                    Say(owner, e, unit, ElefanteLaugh, priority: 3);
                    break;
                case ValencinaCue.Elefante3:
                    PlaySound(e, SlashBack, 0.9f * strike);
                    Say(owner, e, unit, ElefanteThird, priority: 2);
                    break;
                case ValencinaCue.Elefante4:
                    PlaySound(e, Cut, 0.35f * strike);
                    PlaySound(e, HeavyCut, 0.7f * strike);
                    Say(owner, e, unit, ElefanteFinish, priority: 4);
                    break;
                case ValencinaCue.Disposal1:
                case ValencinaCue.Disposal2:
                    PlaySound(e, Slash, 0.9f * strike);
                    break;
                case ValencinaCue.Disposal3:
                    PlaySound(e, HeavyCut, strike);
                    break;
                case ValencinaCue.Disposal4:
                    PlaySound(e, Plunge, strike);
                    break;
                case ValencinaCue.Slash1:
                    PlaySound(e, Slash, 0.6f);
                    Say(owner, e, unit, Light, priority: 0, chance: 0.3f);
                    break;
                case ValencinaCue.Slash2:
                    PlaySound(e, SlashBack, 0.6f);
                    break;
                // From up close the dash and the cut sound together: neither is at full volume.
                case ValencinaCue.ReadSlash:
                    PlaySound(e, Slash, 0.5f);
                    break;
                // One cue per enemy in the way, one cut for the whole dash.
                case ValencinaCue.ReadSlashHit:
                    if (readSlashHeard) break;
                    readSlashHeard = true;
                    PlaySound(e, HeavyCut, 0.75f);
                    Say(owner, e, unit, Strike, priority: 1, chance: 0.8f);
                    break;
                case ValencinaCue.Evade:
                    PlaySound(e, Evade);
                    break;
                case ValencinaCue.Graze:
                    PlaySound(e, Graze);
                    break;
                case ValencinaCue.Read:
                    PlaySound(e, Ignite, 0.9f);
                    Say(owner, e, unit, ReadHit, priority: 3);
                    break;
                case ValencinaCue.ReadMiss:
                    Say(owner, e, unit, ReadMissed, priority: 3);
                    break;
                case ValencinaCue.Incision:
                    PlaySound(e, Ignite, 0.45f);
                    break;
                case ValencinaCue.Again:
                    delayed.Add((SlashBack, 0.7f, SecondHitDelay));
                    break;
                case ValencinaCue.Tear:
                    PlaySound(e, Plunge, 0.7f);
                    break;
                case ValencinaCue.CounterWon:
                    if (!TakeClash()) break;
                    PlaySound(e, ClashWon, 0.75f);
                    delayed.Add((ClashWonTail, 0.5f, ClashTailDelay));
                    Say(owner, e, unit, Won, priority: 2);
                    break;
                case ValencinaCue.CounterTied:
                    if (!TakeClash()) break;
                    PlaySound(e, PickRandomNoRepeat(Clashes, ref lastClash));
                    Say(owner, e, unit, Tied, priority: 1);
                    break;
                case ValencinaCue.CounterLost:
                    if (TakeClash()) PlaySound(e, PickRandomNoRepeat(Clashes, ref lastClash), 0.6f);
                    break;
                case ValencinaCue.Overheat:
                    PlaySound(e, Ignite);
                    break;
                case ValencinaCue.OverheatEnd:
                    PlaySound(e, Draw);
                    break;
            }
        }

        public void OnTremorBurst(UnitViews owner, Entry targetEntry, Vector3 worldPos, Unit unit, bool scorched)
        {
            float timeScale = targetEntry?.CurrentTimeScale ?? unit?.TimeScale ?? 1f;
            owner.PlayPositionalSound(scorched ? TremorBurstScorch : TremorBurst, worldPos, timeScale, unit?.Id ?? -1,
                volumeScale: scorched ? 0.78f : 0.72f, minDist: 14f, maxDist: 95f);
        }

        /// <summary>The round goes off in the target, once per strike; with an empty drum the hammer only clicks.</summary>
        public void OnDashHit(UnitViews owner, Entry e, Unit unit, Ability ability, in SimEvent ev, bool hidden)
        {
            // G flies on through a Master: the second cut and the shot belong to the hero that stops it.
            if ((ability is ValencinaG || ability is ValencinaSeriesStrike { Series: ValencinaG })
                && owner.boundClient?.World?.GetUnit(ev.SecondaryId)?.Kind != UnitKind.Hero) return;
            if (secondCutArmed && (ability is ValencinaG || ability is ValencinaSeriesStrike { Series: ValencinaG, Number: 2 }))
            {
                secondCutArmed = false;
                if (!hidden) delayed.Add((SlashBack, 0.6f, ability is ValencinaG ? PassSecondCut : StrikeSecondCut));
            }
            if (!shotArmed || !(ability is ValencinaPass { Shoots: true } or ValencinaPass { EmptiesDrum: true })) return;
            if (!hidden) Fire(e);
            else
            {
                shotArmed = false;
                if (owner.IsPointVisible(ev.Position)) owner.PlayPositionalSound(ShotClip, WorldScale.ToWorld(ev.Position), unit.TimeScale, unit.Id);
            }
        }

        string ShotClip => !shotSpent ? DryClick : shotCue == ValencinaCue.Disposal5 ? Finale : Shot;

        void Fire(Entry e)
        {
            shotArmed = false;
            bool blast = shotCue == ValencinaCue.Blast1 || shotCue == ValencinaCue.Blast2;
            PlaySound(e, ShotClip, !shotSpent || blast ? 1f : 0.85f);
            if (blast) delayed.Add((Slide, 1f, SlideAfterShot));
            if (!shotSpent || shotCue != ValencinaCue.Disposal5) return;
            delayed.Add((FinaleTail, 0.5f, FinaleTailDelay));
            delayed.Add((FinaleStep, 0.8f, FinaleStepDelay));
        }

        // A thrust that met nobody still fires where it stopped, as its effect does; a stun takes the shot of F only.
        void StepMissedShot(Entry e, Unit unit, bool hidden)
        {
            if (!shotArmed) return;
            bool unbroken = shotCue >= ValencinaCue.Elefante1;
            if (unit.IsStunned && !unbroken) shotArmed = false;
            else if (unit.Dash != null) shotDashSeen = true;
            else if (shotDashSeen)
            {
                // Heard or not, the round is gone: it must not go off on a later dash.
                if (!hidden && (shotSpent || unbroken)) Fire(e);
                shotArmed = false;
            }
        }

        /// <summary>Two dashes that meet are resolved by the shared clash, without a cue of hers.</summary>
        public void OnSimEvent(UnitViews owner, Entry e, Unit unit, in SimEvent ev, bool hidden)
        {
            if (ev.Kind == SimEventKind.CastCancel)
            {
                delayed.Clear();
                StopDisposalDraw();
            }
            else if (ev.Kind == SimEventKind.AttackClash && !hidden && TakeClash())
            {
                PlaySound(e, PickRandomNoRepeat(Clashes, ref lastClash));
                Say(owner, e, unit, Tied, priority: 1);
            }
        }

        // G stunned out of its windup: the phrase breaks off with it.
        void StopDisposalDraw()
        {
            if (disposalDraw) StopVoice();
            disposalDraw = false;
        }

        bool TakeClash()
        {
            if (clashGap > 0f) return false;
            clashGap = ClashSoundGap;
            return true;
        }

        /// <summary>Every frame: delayed sounds, the golden zone, strikes on wards, the voice's pitch and volume.</summary>
        public void Step(UnitViews owner, Entry e)
        {
            var unit = e.CurrentUnit;
            Step(owner, e, unit, e.HiddenByFog || e.MeshHidden, lenStealthEnemy: false);
        }

        /// <summary>Every frame: delayed sounds, the golden zone, strikes on wards, the voice's pitch and volume.</summary>
        public void Step(UnitViews owner, Entry e, Unit unit, bool hidden, bool lenStealthEnemy = false)
        {
            if (unit == null) return;
            StepTheme(owner, e, unit, hidden, lenStealthEnemy);
            if (owner.wasWorldPaused) return;
            if (!unit.IsAlive)
            {
                StopVoice();
                delayed.Clear();
                shotArmed = secondCutArmed = disposalDraw = wasInZone = false;
                prevAttackCooldown = 0f;
                return;
            }
            if (voice != null) SyncVoice(unit);
            // No control stops a running G.
            if (unit.IsStunned && ValencinaG.Of(unit)?.Running != true)
            {
                delayed.Clear();
                StopDisposalDraw();
            }
            StepMissedShot(e, unit, hidden);
            float dt = Time.deltaTime * e.CurrentTimeScale;
            zoneGap -= dt;
            clashGap -= dt;
            slashGap -= dt;
            for (int i = delayed.Count - 1; i >= 0; i--)
            {
                var (clip, volume, delay) = delayed[i];
                if (delay > dt)
                {
                    delayed[i] = (clip, volume, delay - dt);
                    continue;
                }
                delayed.RemoveAt(i);
                if (!hidden) PlaySound(e, clip, volume);
            }

            // The glint is the golden zone; with an empty drum it is grey and only clicks.
            var d = ValencinaD.Of(unit);
            bool inZone = d != null && d.InRhythmZone;
            if (inZone && !wasInZone && zoneGap <= 0f)
            {
                zoneGap = ZoneSoundGap;
                if (!hidden) PlaySound(e, d.Drum > 0 ? Draw : DryClick, GlintVolume);
            }
            wasInZone = inZone;

            // A strike on a ward has no cue. The cuts on a hero have theirs: there the swing still runs, or the first cut has just killed.
            if (ConsumeBasicAttackLanded(unit, rollbackEvents: true, ref prevAttackCooldown, ref seenAttackTick)
                && unit.AttackSwingRemaining <= 0f && slashGap <= 0f && !hidden)
            {
                PlaySound(e, SlashBack, 0.6f);
                Say(owner, e, unit, Light, priority: 0, chance: 0.3f);
            }
        }

        /// <summary>
        /// Her theme runs from the moment G opens (the end of her first overheat of the round), only when G is not locked (in a
        /// match it needs her relic), until her death or the round's end. Through the fog it does not start: it would tell that G is open. It goes silent under the combo music of another hero and stays spatial/muted under Len stealth.
        /// </summary>
        void StepTheme(UnitViews owner, Entry e, Unit unit, bool hidden, bool lenStealthEnemy)
        {
            bool previewPodium = owner.net != null && owner.net.CanPreview && owner.net.PreviewPodium;
            bool inMatch = owner.net != null && owner.net.CurrentLobbyPhase == LobbyPhase.InMatch;
            if (!GameSettings.Current.MusicEnabled || previewPodium || !inMatch)
            {
                if (e.ComboMusic != null && e.ComboMusic.isPlaying) e.ComboMusic.Stop();
                themeGain = 0f;
                MusicActive = false;
                return;
            }

            if (owner.wasWorldPaused)
            {
                if (e.ComboMusic != null && MusicActive)
                    e.ComboMusic.volume = GameSettings.Current.MusicVolume * ThemeVolume * themeGain;
                return;
            }

            var rounds = owner.boundClient?.World?.Rounds;
            bool roundsOn = rounds != null && rounds.Enabled;
            int round = roundsOn ? rounds.RoundNumber : -1;
            bool over = !unit.IsAlive || (roundsOn && rounds.MatchEnded);
            if (over || round != themeRound) themeOn = false;
            themeRound = round;
            // Not the overheat itself: its end, which opens G, and only if G is hers to use (the relic in a match).
            var g = ValencinaG.Of(unit);
            bool gReady = g != null && (g.Open || g.Running) && !g.IsLocked(owner.boundClient?.World, unit);
            if (gReady && !over) themeOn = true;

            if (e.ComboMusic != null && (e.ComboMusic.spatialBlend > 0.5f) != lenStealthEnemy)
                ConfigureAudioSource(e.ComboMusic, spatial: lenStealthEnemy);

            bool own = owner.boundClient != null && owner.boundClient.OwnUnitId == unit.Id;
            bool play = themeOn && !(lenStealthEnemy && hidden && !own);
            bool running = e.ComboMusic != null && e.ComboMusic.isPlaying;
            MusicActive = running;
            if (!play && !running) return;
            if (!running)
            {
                if (((e.HiddenByFog || (lenStealthEnemy && hidden)) && !own) || e.Transform == null) return;
                var clip = LoadClip(Theme);
                if (clip == null) return;
                if (e.ComboMusic == null) e.ComboMusic = AddAudioSource(e.Transform.gameObject, spatial: lenStealthEnemy);
                e.ComboMusic.clip = clip;
                e.ComboMusic.loop = true;
                themeGain = 0f;
                e.ComboMusic.volume = 0f;
                e.ComboMusic.Play();
                MusicActive = true;
            }
            bool duck = owner.IsOtherComboMusicActive || EarlierValencinaMusic(owner, e);
            float target = play && !duck ? 1f : 0f;
            themeGain = Mathf.MoveTowards(themeGain, target, Time.deltaTime / ThemeFadeSeconds);
            e.ComboMusic.volume = GameSettings.Current.MusicVolume * ThemeVolume * themeGain;
            if (play || themeGain > 0f) return;
            e.ComboMusic.Stop();
            MusicActive = false;
        }

        // Of two Valencinas the earlier one is heard; other heroes' passive themes (e.g. Ricardo) do not duck her.
        static bool EarlierValencinaMusic(UnitViews owner, Entry e)
        {
            foreach (var other in owner.entries)
            {
                if (other == e) return false;
                if (other != null && other.LoadoutView is ValencinaLoadoutView { IsComboMusicActive: true })
                    return true;
            }
            return false;
        }
    }
}
