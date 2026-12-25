using System.Collections.Generic;
using Fbt.Core;
using UnityEngine;

namespace Fbt.View
{
    /// <summary>Local decoy cues chosen from the opposing roster, independent of actual casts.</summary>
    internal sealed class PhantomSounds
    {
        static readonly string[] Market =
        {
            "Items/fate_pig_summon", "Items/fate_pig_explosion", "Items/dante_finish", "Items/kawarimi",
            "Items/contract", "Items/Strashilka/freddy_laugh", "Items/teteriv_beer", "Items/Squash/squash_hmm"
        };

        // The first entry is the combo cue (null for heroes without G), followed by T/R lines.
        // Some heroes have no recorded lines for a slot, e.g. the blackout uses thunder.
        static readonly Dictionary<string, string[]> EnemyCues = new Dictionary<string, string[]>
        {
            [Loadouts.Ikki] = new[] { "Ikki/YH-G", "Ikki/ikki_T" },
            [Loadouts.Zenitsu] = new[] { "Zenitsu/zenitsu_combo", "Zenitsu/zenitsu_t_normal", "Zenitsu/zenitsu_R" },
            [Loadouts.Vespa] = new[] { "Vespa/vespa_jump_crash", "Vespa/Voice/vespa_vo_t_cast_1", "Vespa/Voice/vespa_vo_t_cast_2" },
            [Loadouts.LiShuwen] = new[] { UnitViews.LiShuwenGVoice0, UnitViews.LiShuwenTVoiceSound, UnitViews.LiShuwenRVoiceSound },
            [Loadouts.LeiHeng] = new[] { "LeiHeng/Voice/8SV-031", "LeiHeng/Voice/8SV-027" },
            [Loadouts.MetalBat] = new[] { "MetalBat/Voice/mb_vo_g_naguru_shika_dekinee",
                "MetalBat/Voice/mb_vo_t1_kenka_utten_no_ka", "MetalBat/Voice/mb_vo_r_buttsubusu" },
            [Loadouts.Hei] = new[] { "Vespa/vespa_f_thunder_tail" },
            [Loadouts.Billy] = new[] { "Billy/billy_np_duel", "Billy/billy_np_kuraina", "Billy/s105_selectnp" },
            [Loadouts.Ricardo] = new[] { "Ricardo/Voice/vo_yell_euaaa_power", "Ricardo/Voice/vo_charge_strain", "Ricardo/Voice/vo_coupons_setup" },
            [Loadouts.Bruno] = new[] { "Bruno/Voice/Combat/S_PL_atkGL_01", "Bruno/Voice/Combat/S_PL_ghha_04", "Bruno/Voice/Combat/S_PL_skill_12" },
            [Loadouts.Rohan] = new[] { "Rohan/Voice/Combat/daga_kotowaru", "Rohan/Voice/Combat/S_PL_original_01", "Rohan/Voice/Combat/S_PL_original_02", "Rohan/Voice/Combat/S_PL_skill_02" },
            [Loadouts.Okada] = new[] { "Okada/okada_combo_activate", "Okada/okada_ult_cast", "Okada/okada_d" },
        };

        readonly List<string> combos = new List<string>();
        readonly List<(string Path, Unit Source)> voices = new List<(string, Unit)>();
        readonly List<Unit> visibleEnemies = new List<Unit>();
        AudioSource source2D;
        AudioSource source3D;
        Transform spatialTransform;
        System.Random random;
        int? seed;
        int untilCombo;
        float nextAt;
        bool paused;
        bool itemNext;
        string previous;

        static bool suppressRealSounds;
        static System.Random suppressRandom;
        static int? suppressSeed;

        internal static bool ShouldSuppressRealSound() =>
            suppressRealSounds && suppressRandom != null && suppressRandom.Next(2) == 0;

        internal void Stop()
        {
            seed = null;
            previous = null;
            paused = false;
            suppressRealSounds = false;
            suppressSeed = null;
            suppressRandom = null;
            StopSource(source2D);
            StopSource(source3D);
        }

        static void StopSource(AudioSource src)
        {
            if (src == null) return;
            src.Stop();
            src.clip = null;
        }

        void EnsureSources(GameObject host)
        {
            if (source2D == null)
                source2D = UnitViews.AddAudioSource(host, spatial: false);
            if (source3D == null)
            {
                if (spatialTransform == null)
                {
                    var go = new GameObject("PhantomSounds3D");
                    go.transform.SetParent(host.transform, false);
                    spatialTransform = go.transform;
                }
                source3D = UnitViews.AddAudioSource(spatialTransform.gameObject, spatial: true);
            }
        }

        internal void Update(GameObject host, Simulation world, Unit viewer)
        {
            var effect = Perception.Find(viewer, PerceptionEffect.Sounds);
            if (effect is not Modifier modifier || host == null || world == null || viewer == null || !viewer.IsAlive
                || (world.Rounds.Enabled && (world.Rounds.MatchEnded || world.Rounds.InBuyPhase)))
            {
                Stop();
                return;
            }
            if (seed != effect.Seed)
            {
                Stop();
                EnsureSources(host);
                seed = effect.Seed;
                random = new System.Random(effect.Seed);
                suppressSeed = effect.Seed;
                suppressRandom = new System.Random(unchecked(effect.Seed ^ 0x5A3C96E1));
                suppressRealSounds = true;
                untilCombo = random.Next(2);
                itemNext = random.Next(2) == 0;
                nextAt = modifier.Remaining;
            }
            else
            {
                EnsureSources(host);
                suppressRealSounds = true;
            }

            float volume = GameSettings.Current.SfxVolume * 0.85f;
            float pitch = ViewClock.EffectiveAudioPitch(viewer.TimeScale);
            source2D.volume = volume;
            source2D.pitch = pitch;
            source3D.volume = volume;
            source3D.pitch = pitch;

            if (world.Paused || viewer.TimeScale <= 0f)
            {
                if (!paused)
                {
                    source2D.Pause();
                    source3D.Pause();
                }
                paused = true;
                return;
            }
            if (paused)
            {
                source2D.UnPause();
                source3D.UnPause();
            }
            paused = false;
            if (modifier.Remaining > nextAt || source2D.isPlaying || source3D.isPlaying) return;

            RefreshCues(world, viewer);
            // One or two intervening sounds keep G at roughly 40%, with no consecutive combos.
            bool combo = combos.Count > 0 && untilCombo == 0;
            bool playMarket = !combo && (itemNext || voices.Count == 0);
            string path;
            Unit voiceOwner = null;
            if (combo)
            {
                int index = random.Next(combos.Count);
                path = combos[index] == previous ? combos[(index + 1) % combos.Count] : combos[index];
                untilCombo = voices.Count == 0 ? 1 : random.Next(1, 3);
            }
            else if (playMarket)
            {
                int index = random.Next(Market.Length);
                path = Market[index] == previous ? Market[(index + 1) % Market.Length] : Market[index];
                if (untilCombo > 0) untilCombo--;
                itemNext = voices.Count > 0 && !itemNext;
            }
            else
            {
                int index = random.Next(voices.Count);
                if (voices[index].Path == previous) index = (index + 1) % voices.Count;
                path = voices[index].Path;
                voiceOwner = voices[index].Source;
                if (untilCombo > 0) untilCombo--;
                itemNext = !itemNext;
            }

            previous = path;
            nextAt = modifier.Remaining - (1.1f + (float)random.NextDouble());
            var clip = UnitViews.LoadClip(path);
            if (clip == null) return;

            if (combo)
            {
                source2D.clip = clip;
                source2D.Play();
            }
            else
            {
                spatialTransform.position = PickSpatialPosition(viewer, voiceOwner);
                source3D.clip = clip;
                source3D.Play();
            }
        }

        Vector3 PickSpatialPosition(Unit viewer, Unit preferredSource)
        {
            if (preferredSource != null)
                return WorldScale.ToWorld(preferredSource.Position) + Vector3.up * 1.2f;
            if (visibleEnemies.Count > 0)
            {
                var enemy = visibleEnemies[random.Next(visibleEnemies.Count)];
                return WorldScale.ToWorld(enemy.Position) + Vector3.up * 1.2f;
            }
            var center = WorldScale.ToWorld(viewer.Position);
            float angle = (float)(random.NextDouble() * System.Math.PI * 2.0);
            float dist = 4f + (float)random.NextDouble() * 6f;
            float x = center.x + Mathf.Cos(angle) * dist;
            float z = center.z + Mathf.Sin(angle) * dist;
            return new Vector3(x, WorldScale.GroundY(x, z) + 1.2f, z);
        }

        void RefreshCues(Simulation world, Unit viewer)
        {
            combos.Clear();
            voices.Clear();
            visibleEnemies.Clear();
            bool visibleCombo = false;
            bool visibleVoice = false;
            foreach (var unit in world.Units)
            {
                if (unit.Kind != UnitKind.Hero || !world.AreHostile(viewer, unit)) continue;
                bool visible = unit.IsAlive && world.IsVisibleTo(unit, viewer) && !world.IsCamouflagedFrom(unit, viewer);
                if (visible) visibleEnemies.Add(unit);
                if (unit.Loadout == null || !EnemyCues.TryGetValue(unit.Loadout, out var clips)) continue;
                // Prefer visible enemies separately for each category. A visible hero without G
                // still contributes voice lines while the combo pool falls back to the roster.
                if (clips[0] != null && (visible || !visibleCombo))
                {
                    if (visible && !visibleCombo) combos.Clear();
                    visibleCombo |= visible;
                    combos.Add(clips[0]);
                }
                if (clips.Length > 1 && (visible || !visibleVoice))
                {
                    if (visible && !visibleVoice) voices.Clear();
                    visibleVoice |= visible;
                    for (int i = 1; i < clips.Length; i++)
                        voices.Add((clips[i], visible ? unit : null));
                }
            }
        }
    }
}
