using Fbt.Core;
using UnityEngine;

namespace Fbt.View
{
    public sealed partial class UnitViews
    {
        enum HeiSfxChannel
        {
            BladeThrow = 0,
            BladePlant = 1,
            WireLink = 2,
            ElectricShock = 3,
            SelfSurge = 4,
            BladeSlash = 5,
            CableMotion = 6,
            BlinkStep = 7,
            HeavyImpact = 8,
            WebCue = 9,
            Count = 10,
        }

        static readonly float[] HeiSfxDefaultCooldowns =
        {
            0.052f, // BladeThrow: allows every staggered 0.068 s dagger flick while preventing same-tick stack
            0.060f, // BladePlant: crisp sequential metal pins & R hit connects without same-frame stack
            0.145f, // WireLink: single clean electric wire lock per link burst
            0.115f, // ElectricShock: keeps rapid R strikes & Q shocks audible while capping overlap
            0.260f, // SelfSurge: Hei 600 MS surge feedback
            0.060f, // BladeSlash: rapid R / AirCombo cuts without same-frame doubling
            0.085f, // CableMotion: grapple shoot/bite/latch/tow/spin whooshes
            0.080f, // BlinkStep: blinks & shadow teleports
            0.110f, // HeavyImpact: slams, wall slams, finishers, T detonation
            0.065f, // WebCue: F stakes & web rips
        };

        static readonly string[] HeiElectricZapClips =
        {
            "Zenitsu/harpystorm_transfer_01",
            "Zenitsu/harpystorm_transfer_02",
            "Zenitsu/harpystorm_transfer_03",
            "Zenitsu/harpystorm_transfer_04",
        };

        static readonly string[] HeiKnifeThrowClips =
        {
            "Billy/Knives/push_slash1",
            "Billy/Knives/push_slash2",
        };

        static readonly string[] HeiKnifeSlashClips =
        {
            "Billy/Knives/knife_slash1",
            "Billy/Knives/knife_slash2",
        };

        static readonly string[] HeiMetalClackClips =
        {
            "Billy/Knives/bknife_clack01",
            "Billy/Knives/bknife_clack02",
        };

        static readonly string[] HeiStormSlashClips =
        {
            "Vespa/vespa_slash_1",
            "Vespa/vespa_slash_2",
            "Vespa/vespa_slash_3",
            "Vespa/vespa_slash_4",
        };

        static readonly string[] HeiBladeHitClips =
        {
            "Vespa/vespa_flurry_hit",
            "Billy/Knives/knife_hit_light1",
            "Billy/Knives/knife_hit_light2",
        };

        sealed class HeiAudioBus
        {
            public readonly float[] NextTime = new float[(int)HeiSfxChannel.Count];
            public readonly int[] Counters = new int[(int)HeiSfxChannel.Count];
        }

        readonly float[] globalHeiSfxNextTime = new float[(int)HeiSfxChannel.Count];
        readonly int[] globalHeiSfxCounters = new int[(int)HeiSfxChannel.Count];

        void ClearHeiAudioState()
        {
            System.Array.Clear(globalHeiSfxNextTime, 0, globalHeiSfxNextTime.Length);
            System.Array.Clear(globalHeiSfxCounters, 0, globalHeiSfxCounters.Length);
            for (int i = 0; i < entries.Count; i++)
            {
                if (entries[i]?.LoadoutView is HeiLoadoutView hv && hv.AudioBus != null)
                {
                    System.Array.Clear(hv.AudioBus.NextTime, 0, hv.AudioBus.NextTime.Length);
                    System.Array.Clear(hv.AudioBus.Counters, 0, hv.AudioBus.Counters.Length);
                }
            }
        }

        static HeiAudioBus EnsureHeiAudioBus(HeiLoadoutView hv)
        {
            if (hv == null) return null;
            return hv.AudioBus ?? (hv.AudioBus = new HeiAudioBus());
        }

        bool TryConsumeHeiSfx(HeiLoadoutView hv, HeiSfxChannel channel, float cooldownSec, out int variantIdx)
        {
            int idx = (int)channel;
            float cd = cooldownSec >= 0f ? cooldownSec : HeiSfxDefaultCooldowns[idx];
            float now = Time.unscaledTime;

            if (hv != null)
            {
                var bus = EnsureHeiAudioBus(hv);
                if (now < bus.NextTime[idx])
                {
                    variantIdx = bus.Counters[idx];
                    return false;
                }
                bus.NextTime[idx] = now + cd;
                variantIdx = bus.Counters[idx]++;
                // Also update global anti-stack floor (half cooldown) so multi-Hei / positional bursts never clip.
                float globalFloor = now + cd * 0.55f;
                if (globalFloor > globalHeiSfxNextTime[idx])
                    globalHeiSfxNextTime[idx] = globalFloor;
                return true;
            }

            if (now < globalHeiSfxNextTime[idx])
            {
                variantIdx = globalHeiSfxCounters[idx];
                return false;
            }
            globalHeiSfxNextTime[idx] = now + cd;
            variantIdx = globalHeiSfxCounters[idx]++;
            return true;
        }

        void SuppressHeiSfxChannel(HeiLoadoutView hv, HeiSfxChannel channel, float durationSec)
        {
            int idx = (int)channel;
            float until = Time.unscaledTime + Mathf.Max(0f, durationSec);
            if (hv != null)
            {
                var bus = EnsureHeiAudioBus(hv);
                if (until > bus.NextTime[idx]) bus.NextTime[idx] = until;
            }
            if (until > globalHeiSfxNextTime[idx])
                globalHeiSfxNextTime[idx] = until;
        }

        static string PickHeiElectricClip(int variant) =>
            HeiElectricZapClips[(variant & 0x7FFFFFFF) % HeiElectricZapClips.Length];

        static string PickHeiKnifeThrowClip(int variant) =>
            HeiKnifeThrowClips[(variant & 0x7FFFFFFF) % HeiKnifeThrowClips.Length];

        static string PickHeiKnifeSlashClip(int variant) =>
            HeiKnifeSlashClips[(variant & 0x7FFFFFFF) % HeiKnifeSlashClips.Length];

        static string PickHeiMetalClackClip(int variant) =>
            HeiMetalClackClips[(variant & 0x7FFFFFFF) % HeiMetalClackClips.Length];

        static string PickHeiStormSlashClip(int variant) =>
            HeiStormSlashClips[(variant & 0x7FFFFFFF) % HeiStormSlashClips.Length];

        static string PickHeiBladeHitClip(int variant) =>
            HeiBladeHitClips[(variant & 0x7FFFFFFF) % HeiBladeHitClips.Length];

        /// <summary>
        /// Plays a single rate-limited Hei sound: attached to Hei's AudioSource when visible,
        /// or positioned at <paramref name="worldPos"/> when hidden (if <paramref name="allowPositionalWhenHidden"/>).
        /// </summary>
        bool PlayHeiCueSfx(
            Entry e, HeiLoadoutView hv, Unit unit, bool hidden, Vector3 worldPos,
            HeiSfxChannel channel, string clip, float volume,
            float cooldownSec = -1f, bool allowPositionalWhenHidden = true,
            float minDist = 12f, float maxDist = 95f)
        {
            if (string.IsNullOrEmpty(clip)) return false;
            if (hidden && !allowPositionalWhenHidden) return false;
            if (!TryConsumeHeiSfx(hv, channel, cooldownSec, out _)) return false;

            if (!hidden && e != null)
                PlaySound(e, clip, volume);
            else
                PlayPositionalSound(clip, worldPos, unit != null ? unit.TimeScale : 1f, unit != null ? unit.Id : -1, volume, minDist, maxDist);
            return true;
        }

        bool PlayHeiCueSfxVariant(
            Entry e, HeiLoadoutView hv, Unit unit, bool hidden, Vector3 worldPos,
            HeiSfxChannel channel, System.Func<int, string> clipPicker, float volume,
            float cooldownSec = -1f, bool allowPositionalWhenHidden = true,
            float minDist = 12f, float maxDist = 95f)
        {
            if (clipPicker == null) return false;
            if (hidden && !allowPositionalWhenHidden) return false;
            if (!TryConsumeHeiSfx(hv, channel, cooldownSec, out int variant)) return false;
            string clip = clipPicker(variant);
            if (string.IsNullOrEmpty(clip)) return false;

            if (!hidden && e != null)
                PlaySound(e, clip, volume);
            else
                PlayPositionalSound(clip, worldPos, unit != null ? unit.TimeScale : 1f, unit != null ? unit.Id : -1, volume, minDist, maxDist);
            return true;
        }

        bool PlayHeiPosSfx(
            HeiLoadoutView hv, Unit unit, Vector3 worldPos,
            HeiSfxChannel channel, string clip, float volume,
            float cooldownSec = -1f, float minDist = 12f, float maxDist = 95f)
        {
            if (string.IsNullOrEmpty(clip)) return false;
            if (!TryConsumeHeiSfx(hv, channel, cooldownSec, out _)) return false;
            PlayPositionalSound(clip, worldPos, unit != null ? unit.TimeScale : 1f, unit != null ? unit.Id : -1, volume, minDist, maxDist);
            return true;
        }

        bool PlayHeiPosSfxVariant(
            HeiLoadoutView hv, Unit unit, Vector3 worldPos,
            HeiSfxChannel channel, System.Func<int, string> clipPicker, float volume,
            float cooldownSec = -1f, float minDist = 12f, float maxDist = 95f)
        {
            if (clipPicker == null) return false;
            if (!TryConsumeHeiSfx(hv, channel, cooldownSec, out int variant)) return false;
            string clip = clipPicker(variant);
            if (string.IsNullOrEmpty(clip)) return false;
            PlayPositionalSound(clip, worldPos, unit != null ? unit.TimeScale : 1f, unit != null ? unit.Id : -1, volume, minDist, maxDist);
            return true;
        }
    }
}
