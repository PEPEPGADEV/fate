using System;

namespace Fbt.Core
{
    /// <summary>
    /// One accelerating perception-fracture proc inside Tohno Shiki's <see cref="TohnoEvolution.Satsujinki"/>
    /// awakening sequence (0.00 -> 13.50 s): each proc fires a heartbeat beat, Mystic Eyes world lines,
    /// escalating Schizophrenia madness (virtual Nanaya stacks 50 -> 99), and a Satsujinki model flicker,
    /// then snaps cleanly back to normal world vision before the next faster proc.
    /// </summary>
    public readonly struct SatsujinkiAwakeningProc
    {
        public readonly float StartSec;
        public readonly float DurationSec;
        public readonly int VirtualNanayaStacks;
        public readonly float FlickerStartFrac;
        public readonly float FlickerEndFrac;
        public readonly float FlickerAlpha;
        public readonly bool SolidFlicker;

        public SatsujinkiAwakeningProc(
            float startSec,
            float durationSec,
            int virtualNanayaStacks,
            float flickerStartFrac,
            float flickerEndFrac,
            float flickerAlpha,
            bool solidFlicker)
        {
            StartSec = startSec;
            DurationSec = durationSec;
            VirtualNanayaStacks = virtualNanayaStacks;
            FlickerStartFrac = flickerStartFrac;
            FlickerEndFrac = flickerEndFrac;
            FlickerAlpha = flickerAlpha;
            SolidFlicker = solidFlicker;
        }
    }

    public readonly struct SatsujinkiAwakeningSample
    {
        public readonly bool Active;
        public readonly int ProcIndex;
        public readonly bool InProc;
        public readonly bool IsFinalSnap;
        public readonly float ProcEnvelope01;
        public readonly float ProcProgress01;
        public readonly int VirtualNanayaStacks;
        public readonly float Madness01;
        public readonly float HeartbeatIntensity01;
        public readonly float AudioMuffle01;
        public readonly float EyesIntensity01;
        public readonly float SchizoDereal01;
        public readonly float LensCrack01;
        public readonly float Chromatic01;
        public readonly bool ShowSatsujinkiModel;
        public readonly float SatsujinkiModelAlpha;
        public readonly bool BaseModelVisible;

        public SatsujinkiAwakeningSample(
            bool active,
            int procIndex,
            bool inProc,
            bool isFinalSnap,
            float procEnvelope01,
            float procProgress01,
            int virtualNanayaStacks,
            float madness01,
            float heartbeatIntensity01,
            float audioMuffle01,
            float eyesIntensity01,
            float schizoDereal01,
            float lensCrack01,
            float chromatic01,
            bool showSatsujinkiModel,
            float satsujinkiModelAlpha,
            bool baseModelVisible)
        {
            Active = active;
            ProcIndex = procIndex;
            InProc = inProc;
            IsFinalSnap = isFinalSnap;
            ProcEnvelope01 = procEnvelope01;
            ProcProgress01 = procProgress01;
            VirtualNanayaStacks = virtualNanayaStacks;
            Madness01 = madness01;
            HeartbeatIntensity01 = heartbeatIntensity01;
            AudioMuffle01 = audioMuffle01;
            EyesIntensity01 = eyesIntensity01;
            SchizoDereal01 = schizoDereal01;
            LensCrack01 = lensCrack01;
            Chromatic01 = chromatic01;
            ShowSatsujinkiModel = showSatsujinkiModel;
            SatsujinkiModelAlpha = satsujinkiModelAlpha;
            BaseModelVisible = baseModelVisible;
        }
    }

    /// <summary>
    /// Deterministic pure-C# timeline for Tohno Shiki's 13.50 s (810-tick) Satsujinki awakening transition.
    /// Shared by Core (<see cref="TohnoShikiD"/> illusion state) and View (<c>SatsujinkiAwakeningView</c>)
    /// so heartbeat, Mystic Eyes, escalating 50->99 Schizophrenia derealization, and model flickers stay
    /// frame-accurate across host and remote snapshots.
    /// </summary>
    public static class SatsujinkiAwakeningSchedule
    {
        public const int FinalSnapTick = 720; // 12.00 s @ 60 Hz
        public const int TotalTicks = 810;    // 13.50 s @ 60 Hz
        public const float FinalSnapSec = FinalSnapTick * Simulation.TickDt;
        public const float TotalDurationSec = TotalTicks * Simulation.TickDt;

        // 13 strictly accelerating procs (intervals 1.65 -> 0.42 s) with unmistakable normal-world gaps
        // between every single beat (1.03 s -> 0.16 s), climbing cleanly from 50 -> 99 virtual Nanaya stacks.
        public static readonly SatsujinkiAwakeningProc[] Procs =
        {
            new SatsujinkiAwakeningProc(0.55f,  0.62f, 50, 0.22f, 0.56f, 0.62f, solidFlicker: false),
            new SatsujinkiAwakeningProc(2.20f,  0.60f, 54, 0.20f, 0.58f, 0.72f, solidFlicker: false),
            new SatsujinkiAwakeningProc(3.68f,  0.56f, 59, 0.18f, 0.62f, 0.84f, solidFlicker: false),
            new SatsujinkiAwakeningProc(5.00f,  0.52f, 64, 0.16f, 0.64f, 1.00f, solidFlicker: true),
            new SatsujinkiAwakeningProc(6.18f,  0.48f, 69, 0.14f, 0.68f, 1.00f, solidFlicker: true),
            new SatsujinkiAwakeningProc(7.22f,  0.44f, 74, 0.12f, 0.72f, 1.00f, solidFlicker: true),
            new SatsujinkiAwakeningProc(8.14f,  0.40f, 79, 0.10f, 0.75f, 1.00f, solidFlicker: true),
            new SatsujinkiAwakeningProc(8.94f,  0.36f, 83, 0.09f, 0.78f, 1.00f, solidFlicker: true),
            new SatsujinkiAwakeningProc(9.62f,  0.32f, 87, 0.08f, 0.80f, 1.00f, solidFlicker: true),
            new SatsujinkiAwakeningProc(10.20f, 0.28f, 91, 0.07f, 0.82f, 1.00f, solidFlicker: true),
            new SatsujinkiAwakeningProc(10.70f, 0.25f, 95, 0.06f, 0.85f, 1.00f, solidFlicker: true),
            new SatsujinkiAwakeningProc(11.14f, 0.24f, 97, 0.05f, 0.88f, 1.00f, solidFlicker: true),
            new SatsujinkiAwakeningProc(11.56f, 0.28f, 99, 0.04f, 0.92f, 1.00f, solidFlicker: true),
        };

        public static SatsujinkiAwakeningSample Sample(float elapsedSec)
        {
            if (elapsedSec < 0f || elapsedSec >= TotalDurationSec)
                return default;

            if (elapsedSec >= FinalSnapSec)
            {
                return new SatsujinkiAwakeningSample(
                    active: true,
                    procIndex: Procs.Length,
                    inProc: false,
                    isFinalSnap: true,
                    procEnvelope01: 0f,
                    procProgress01: 0f,
                    virtualNanayaStacks: 99,
                    madness01: 0f,
                    heartbeatIntensity01: 0f,
                    audioMuffle01: 0f,
                    eyesIntensity01: 0f,
                    schizoDereal01: 0f,
                    lensCrack01: 0f,
                    chromatic01: 0f,
                    showSatsujinkiModel: true,
                    satsujinkiModelAlpha: 1f,
                    baseModelVisible: false);
            }

            int lastCompletedProc = -1;
            for (int i = 0; i < Procs.Length; i++)
            {
                var p = Procs[i];
                float endSec = p.StartSec + p.DurationSec;
                if (elapsedSec < p.StartSec)
                    break;
                if (elapsedSec < endSec)
                {
                    float localT = elapsedSec - p.StartSec;
                    float prog = Math.Clamp(localT / Math.Max(0.01f, p.DurationSec), 0f, 1f);
                    float attackSec = MathF.Min(0.032f, p.DurationSec * 0.16f);
                    float releaseSec = MathF.Min(0.068f, p.DurationSec * 0.28f);

                    float env;
                    if (localT < attackSec)
                        env = SmoothStep01(localT / attackSec);
                    else if (localT > p.DurationSec - releaseSec)
                        env = SmoothStep01((p.DurationSec - localT) / releaseSec);
                    else
                        env = 1f;

                    float madness01 = Math.Clamp((p.VirtualNanayaStacks - 50f) / 49f, 0f, 1f);
                    float heartbeat = (0.58f + 0.42f * madness01) * env;
                    float muffle = (0.48f + 0.50f * madness01) * env;
                    float eyes = (0.78f + 0.22f * Math.Clamp(madness01 * 1.45f, 0f, 1f)) * env;
                    // Exact Schizophrenia 50 -> 99 progression curve (matches TohnoSchizophreniaView: 0.32 -> 1.00 dereal, 62+ lens crack, chromatic split).
                    float schizoDereal = (0.34f + 0.66f * madness01) * env;
                    float lensCrack = p.VirtualNanayaStacks >= 59
                        ? Math.Clamp((p.VirtualNanayaStacks - 58f) / 40f, 0f, 1f) * env
                        : 0f;
                    float chromatic = (0.10f + 0.78f * madness01 * madness01 + 0.12f * madness01) * env;

                    bool inFlicker = prog >= p.FlickerStartFrac && prog <= p.FlickerEndFrac;
                    float flickerAlpha = 0f;
                    if (inFlicker)
                    {
                        float fSpan = Math.Max(0.01f, p.FlickerEndFrac - p.FlickerStartFrac);
                        float fu = Math.Clamp((prog - p.FlickerStartFrac) / fSpan, 0f, 1f);
                        if (p.SolidFlicker)
                        {
                            flickerAlpha = 1f;
                        }
                        else
                        {
                            float edge = fu < 0.2f ? fu / 0.2f : (fu > 0.8f ? (1f - fu) / 0.2f : 1f);
                            flickerAlpha = p.FlickerAlpha * Math.Clamp(edge, 0f, 1f);
                        }
                    }

                    bool baseVisible = !(inFlicker && p.SolidFlicker);

                    return new SatsujinkiAwakeningSample(
                        active: true,
                        procIndex: i,
                        inProc: true,
                        isFinalSnap: false,
                        procEnvelope01: env,
                        procProgress01: prog,
                        virtualNanayaStacks: p.VirtualNanayaStacks,
                        madness01: madness01,
                        heartbeatIntensity01: heartbeat,
                        audioMuffle01: muffle,
                        eyesIntensity01: eyes,
                        schizoDereal01: schizoDereal,
                        lensCrack01: lensCrack,
                        chromatic01: Math.Clamp(chromatic, 0f, 1f),
                        showSatsujinkiModel: inFlicker && flickerAlpha > 0.01f,
                        satsujinkiModelAlpha: flickerAlpha,
                        baseModelVisible: baseVisible);
                }
                lastCompletedProc = i;
            }

            // Normal world vision gap between procs (or brief calm before Proc 0).
            int gapStacks = lastCompletedProc >= 0 ? Procs[lastCompletedProc].VirtualNanayaStacks : 50;
            return new SatsujinkiAwakeningSample(
                active: true,
                procIndex: lastCompletedProc,
                inProc: false,
                isFinalSnap: false,
                procEnvelope01: 0f,
                procProgress01: 0f,
                virtualNanayaStacks: gapStacks,
                madness01: 0f,
                heartbeatIntensity01: 0f,
                audioMuffle01: 0f,
                eyesIntensity01: 0f,
                schizoDereal01: 0f,
                lensCrack01: 0f,
                chromatic01: 0f,
                showSatsujinkiModel: false,
                satsujinkiModelAlpha: 0f,
                baseModelVisible: true);
        }

        static float SmoothStep01(float x)
        {
            float t = Math.Clamp(x, 0f, 1f);
            return t * t * (3f - 2f * t);
        }
    }
}
