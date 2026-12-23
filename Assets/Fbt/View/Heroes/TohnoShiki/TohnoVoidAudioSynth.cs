using System;
using UnityEngine;

namespace Fbt.View
{
    /// <summary>
    /// Procedural PCM <see cref="AudioClip"/> synthesis companion for <see cref="TohnoVoidAudioView"/>.
    /// Every generated clip carries <see cref="HideFlags.HideAndDontSave"/> and is owned/disposed by
    /// <see cref="TohnoVoidAudioView.DisposeSharedClips"/>.
    /// </summary>
    internal static class TohnoVoidAudioSynth
    {
        internal const int SampleRate = 22050;

        static AudioClip MakeClip(string name, float[] samples)
        {
            var clip = AudioClip.Create(name, samples.Length, 1, SampleRate, stream: false);
            clip.hideFlags = HideFlags.HideAndDontSave;
            clip.SetData(samples, 0);
            return clip;
        }

        static float NextNoise(ref uint rng)
        {
            rng = rng * 1664525u + 1013904223u;
            return ((rng >> 9) / 4194304f) - 1f;
        }

        static float QuantizeLoopFreq(float freqHz, float durSeconds) =>
            Mathf.Max(1f, Mathf.Round(freqHz * durSeconds)) / durSeconds;

        internal static AudioClip BuildWoodFootstepClip(string name, uint seed, float baseFreq, bool withCreak, bool sharper = false)
        {
            int len = (int)(SampleRate * (withCreak ? 0.28f : 0.16f));
            var buf = new float[len];
            uint rng = seed;
            float lp = 0f;
            float lp2 = 0f;
            for (int i = 0; i < len; i++)
            {
                float t = i / (float)SampleRate;
                float n = NextNoise(ref rng);
                lp += (n - lp) * (sharper ? 0.30f : 0.18f);
                lp2 += (lp - lp2) * 0.08f;

                // Heel thud + resonant hollow wooden floorboard tap.
                float envThud = Mathf.Exp(-t * (sharper ? 38f : 28f));
                float envTap = Mathf.Exp(-t * (sharper ? 85f : 65f));
                float thud = Mathf.Sin(2f * Mathf.PI * (baseFreq * (1f - t * 2.2f)) * t) * envThud * 0.52f;
                float woodBody = Mathf.Sin(2f * Mathf.PI * (baseFreq * 2.45f) * t) * envTap * 0.24f;
                float grit = (lp - lp2) * envTap * (sharper ? 0.65f : 0.45f);
                float s = thud + woodBody + grit;

                if (withCreak && t > 0.045f)
                {
                    float ct = t - 0.045f;
                    float cEnv = Mathf.Clamp01(ct / 0.04f) * Mathf.Exp(-ct * 11f);
                    float creakFreq = 260f + 90f * Mathf.Sin(ct * 28f);
                    float creak = Mathf.Sin(2f * Mathf.PI * creakFreq * ct) * Mathf.Sin(2f * Mathf.PI * 19f * ct);
                    s += creak * cEnv * 0.11f;
                }
                buf[i] = Mathf.Clamp(s, -0.95f, 0.95f);
            }
            return MakeClip(name, buf);
        }

        internal static AudioClip BuildAmbientDroneClip()
        {
            // Seamless 8.0 s gothic wooden-hall room tone: deep 36/54 Hz sub-warmth, slowly drifting hollow wood-room
            // cavity resonance (115..210 Hz), and ultra-subtle Tsukihime bowed minor-9th / tritone ghost harmonic breath.
            const float dur = 8.0f;
            int len = (int)(SampleRate * dur);
            var buf = new float[len];
            uint rng = 7771u;
            float lpLow = 0f;
            float cavY1 = 0f, cavY2 = 0f;
            float airLp1 = 0f, airLp2 = 0f;

            float fSub1 = QuantizeLoopFreq(36.0f, dur);
            float fSub2 = QuantizeLoopFreq(54.0f, dur);
            float fWood1 = QuantizeLoopFreq(124.0f, dur);
            float fWood2 = QuantizeLoopFreq(178.0f, dur);
            float fA2 = QuantizeLoopFreq(110.0f, dur);
            float fBb2 = QuantizeLoopFreq(116.54f, dur);
            float fEb3 = QuantizeLoopFreq(155.56f, dur);
            float fE3 = QuantizeLoopFreq(164.81f, dur);
            float fBb3 = QuantizeLoopFreq(233.08f, dur);

            // Pre-warm noise filters so sample 0 matches steady state.
            const float cavR = 0.985f;
            const float cavA2 = cavR * cavR;
            for (int w = 0; w < 512; w++)
            {
                float wn = NextNoise(ref rng);
                lpLow += (wn - lpLow) * 0.012f;
                airLp1 += (wn - airLp1) * 0.065f;
                airLp2 += (airLp1 - airLp2) * 0.024f;
                float a1 = 2f * cavR * Mathf.Cos(2f * Mathf.PI * 162f / SampleRate);
                float cy = (airLp1 - airLp2) * (1f - cavR) * 0.9f + a1 * cavY1 - cavA2 * cavY2;
                cavY2 = cavY1;
                cavY1 = cy;
            }

            const int fadeLen = 512;
            for (int i = 0; i < len + fadeLen; i++)
            {
                float t = (i % len) / (float)SampleRate;
                float cyc1 = 2f * Mathf.PI * (1f / dur) * t;
                float cyc2 = 2f * Mathf.PI * (2f / dur) * t;

                float n = NextNoise(ref rng);
                lpLow += (n - lpLow) * 0.012f;
                airLp1 += (n - airLp1) * 0.065f;
                airLp2 += (airLp1 - airLp2) * 0.024f;

                // Slowly drifting hollow wooden-hall cavity resonance (118..206 Hz).
                float cavFreq = 162f + 44f * Mathf.Sin(cyc1 + 0.4f);
                float cavA1 = 2f * cavR * Mathf.Cos(2f * Mathf.PI * cavFreq / SampleRate);
                float cavOut = (airLp1 - airLp2) * (1f - cavR) * 0.95f + cavA1 * cavY1 - cavA2 * cavY2;
                cavY2 = cavY1;
                cavY1 = cavOut;

                float breath = 0.74f + 0.26f * Mathf.Sin(cyc1);
                float sub = (Mathf.Sin(2f * Mathf.PI * fSub1 * t) * 0.28f
                           + Mathf.Sin(2f * Mathf.PI * fSub2 * t + 0.6f) * 0.16f) * breath;

                float woodGlow = (Mathf.Sin(2f * Mathf.PI * fWood1 * t) * 0.045f
                                + Mathf.Sin(2f * Mathf.PI * fWood2 * t + 1.2f) * 0.028f)
                               * (0.55f + 0.45f * Mathf.Sin(cyc2 + 0.8f));

                // Subliminal Tsukihime bowed minor-9th / tritone ghost harmonic breath (A2 / Bb2 / Eb3 / E3).
                float swellA = Mathf.Pow(0.5f + 0.5f * Mathf.Sin(cyc1 - 0.5f), 2.4f);
                float swellB = Mathf.Pow(0.5f + 0.5f * Mathf.Sin(cyc1 + Mathf.PI - 0.5f), 2.8f);
                float ghost = (Mathf.Sin(2f * Mathf.PI * fA2 * t) * 0.046f
                             + Mathf.Sin(2f * Mathf.PI * fE3 * t + 0.3f) * 0.028f) * swellA
                            + (Mathf.Sin(2f * Mathf.PI * fBb2 * t + 0.9f) * 0.036f
                             + Mathf.Sin(2f * Mathf.PI * fEb3 * t + 1.5f) * 0.024f
                             + Mathf.Sin(2f * Mathf.PI * fBb3 * t + 2.1f) * 0.015f) * swellB;

                float darkAir = lpLow * 1.35f * (0.68f + 0.32f * Mathf.Sin(cyc2));
                float sample = Mathf.Clamp((sub + woodGlow + cavOut * 0.72f + ghost + darkAir) * 0.56f, -0.88f, 0.88f);

                if (i < len)
                {
                    buf[i] = sample;
                }
                else
                {
                    int headIdx = i - len;
                    float w = headIdx / (float)fadeLen;
                    buf[headIdx] = buf[headIdx] * w + sample * (1f - w);
                }
            }
            return MakeClip("VoidManorDrone", buf);
        }

        internal static AudioClip BuildMidnightWindRainClip()
        {
            // Seamless 6.0 s muffled midnight wind howling past leaded arched windows + soft indoor rain patter + eaves drips.
            const float dur = 6.0f;
            int len = (int)(SampleRate * dur);
            var buf = new float[len];
            uint rng = 5413u;

            float lpW1 = 0f, lpW2 = 0f;
            float lpR1 = 0f, lpR2 = 0f;
            float howl1Y1 = 0f, howl1Y2 = 0f;
            float howl2Y1 = 0f, howl2Y2 = 0f;
            const float r1 = 0.988f;
            const float r2 = 0.984f;
            const float r1Sq = r1 * r1;
            const float r2Sq = r2 * r2;

            // Deterministic sparse raindrop glass patters + 3 occasional wet eaves drips wrapped modulo dur.
            float[] eavesTimes = { 1.15f, 3.42f, 5.18f };
            float[] eavesBaseHz = { 710f, 640f, 775f };
            const int patterCount = 20;
            var patterTimes = new float[patterCount];
            var patterFreqs = new float[patterCount];
            var patterAmps = new float[patterCount];
            uint dropRng = 9941u;
            for (int k = 0; k < patterCount; k++)
            {
                float u = (NextNoise(ref dropRng) + 1f) * 0.5f;
                patterTimes[k] = (k + u * 0.78f) * (dur / patterCount);
                patterFreqs[k] = 1750f + ((NextNoise(ref dropRng) + 1f) * 0.5f) * 1450f;
                patterAmps[k] = 0.025f + ((NextNoise(ref dropRng) + 1f) * 0.5f) * 0.040f;
            }

            // Pre-warm all filters for click-free seamless entry.
            for (int w = 0; w < 512; w++)
            {
                float wn = NextNoise(ref rng);
                lpW1 += (wn - lpW1) * 0.032f;
                lpW2 += (lpW1 - lpW2) * 0.016f;
                lpR1 += (wn - lpR1) * 0.34f;
                lpR2 += (lpR1 - lpR2) * 0.14f;
                float a1 = 2f * r1 * Mathf.Cos(2f * Mathf.PI * 285f / SampleRate);
                float y1 = wn * (1f - r1) * 0.35f + a1 * howl1Y1 - r1Sq * howl1Y2;
                howl1Y2 = howl1Y1;
                howl1Y1 = y1;
                float b1 = 2f * r2 * Mathf.Cos(2f * Mathf.PI * 480f / SampleRate);
                float y2 = wn * (1f - r2) * 0.24f + b1 * howl2Y1 - r2Sq * howl2Y2;
                howl2Y2 = howl2Y1;
                howl2Y1 = y2;
            }

            const int fadeLen = 512;
            for (int i = 0; i < len + fadeLen; i++)
            {
                float t = (i % len) / (float)SampleRate;
                float cyc1 = 2f * Mathf.PI * (1f / dur) * t;
                float cyc2 = 2f * Mathf.PI * (2f / dur) * t;
                float n = NextNoise(ref rng);

                // Muffled low-mid outdoor wind draft sweeping against masonry walls.
                lpW1 += (n - lpW1) * 0.032f;
                lpW2 += (lpW1 - lpW2) * 0.016f;
                float gustEnv = 0.56f + 0.30f * Mathf.Sin(cyc1) + 0.14f * Mathf.Sin(cyc2 + 1.1f);
                float windBody = lpW2 * 2.10f * gustEnv;

                // Resonant cold window-mullion howl gliding softly between 240..335 Hz and 435..535 Hz.
                float fc1 = 285f + 46f * Mathf.Sin(cyc1 + 0.35f);
                float a1 = 2f * r1 * Mathf.Cos(2f * Mathf.PI * fc1 / SampleRate);
                float howl1 = n * (1f - r1) * 0.36f + a1 * howl1Y1 - r1Sq * howl1Y2;
                howl1Y2 = howl1Y1;
                howl1Y1 = howl1;

                float fc2 = 485f + 50f * Mathf.Sin(cyc2 + 1.7f);
                float b1 = 2f * r2 * Mathf.Cos(2f * Mathf.PI * fc2 / SampleRate);
                float howl2 = n * (1f - r2) * 0.22f + b1 * howl2Y1 - r2Sq * howl2Y2;
                howl2Y2 = howl2Y1;
                howl2Y1 = howl2;

                float howl = (howl1 * 0.42f + howl2 * 0.24f) * (0.45f + 0.55f * gustEnv);

                // Damped indoor rain patter against leaded glass.
                lpR1 += (n - lpR1) * 0.34f;
                lpR2 += (lpR1 - lpR2) * 0.14f;
                float rainBed = (lpR1 - lpR2) * (0.20f + 0.07f * Mathf.Sin(cyc2 + 0.5f));

                float patter = 0f;
                for (int k = 0; k < patterCount; k++)
                {
                    float dt = t - patterTimes[k];
                    if (dt < 0f) dt += dur;
                    if (dt > 0.045f) continue;
                    patter += Mathf.Exp(-dt * 115f) * Mathf.Sin(2f * Mathf.PI * patterFreqs[k] * dt) * patterAmps[k];
                }

                // Occasional wet eaves drips outside the arched window.
                float eaves = 0f;
                for (int k = 0; k < eavesTimes.Length; k++)
                {
                    float dt = t - eavesTimes[k];
                    if (dt < 0f) dt += dur;
                    if (dt > 0.16f) continue;
                    float fDrop = eavesBaseHz[k] * (1f + 0.42f * (1f - Mathf.Exp(-dt * 42f)));
                    eaves += Mathf.Exp(-dt * 34f) * Mathf.Sin(2f * Mathf.PI * fDrop * dt) * 0.11f;
                }

                float sample = Mathf.Clamp((windBody + howl + rainBed + patter + eaves) * 0.72f, -0.88f, 0.88f);
                if (i < len)
                {
                    buf[i] = sample;
                }
                else
                {
                    int headIdx = i - len;
                    float w = headIdx / (float)fadeLen;
                    buf[headIdx] = buf[headIdx] * w + sample * (1f - w);
                }
            }
            return MakeClip("VoidMidnightWindRain", buf);
        }

        internal static AudioClip BuildHouseCreakClip()
        {
            int len = (int)(SampleRate * 1.15f);
            var buf = new float[len];
            uint rng = 9091u;
            float phase = 0f;
            for (int i = 0; i < len; i++)
            {
                float t = i / (float)SampleRate;
                float env = Mathf.Sin(Mathf.Clamp01(t / 1.15f) * Mathf.PI);
                env *= env;
                float freq = Mathf.Lerp(175f, 118f, t / 1.15f) + 22f * Mathf.Sin(t * 14f);
                phase += 2f * Mathf.PI * freq / SampleRate;
                float stickSlip = Mathf.Sin(phase) + 0.45f * Mathf.Sin(phase * 2.02f) + 0.20f * Mathf.Sin(phase * 3.1f);
                float grain = 0.55f + 0.45f * Mathf.Sin(2f * Mathf.PI * (9f + 6f * t) * t);
                float dust = NextNoise(ref rng) * 0.03f;
                buf[i] = Mathf.Clamp((stickSlip * grain * 0.32f + dust) * env, -0.9f, 0.9f);
            }
            return MakeClip("VoidHouseCreak", buf);
        }

        internal static AudioClip BuildHeartbeatClip()
        {
            int len = (int)(SampleRate * 0.48f);
            var buf = new float[len];
            for (int i = 0; i < len; i++)
            {
                float t = i / (float)SampleRate;
                float lub = Mathf.Exp(-t * 22f) * Mathf.Sin(2f * Mathf.PI * (58f * Mathf.Exp(-t * 3.5f)) * t);
                float t2 = t - 0.16f;
                float dub = t2 > 0f ? Mathf.Exp(-t2 * 26f) * Mathf.Sin(2f * Mathf.PI * (50f * Mathf.Exp(-t2 * 3.5f)) * t2) * 0.78f : 0f;
                buf[i] = Mathf.Clamp((lub + dub) * 0.85f, -0.95f, 0.95f);
            }
            return MakeClip("VoidHeartbeat", buf);
        }

        internal static AudioClip BuildResonantHumClip(string name, float f1, float f2, float f3, float shimmerHz)
        {
            const float dur = 4.0f;
            int len = (int)(SampleRate * dur);
            var buf = new float[len];
            // Quantize frequencies to exact loop period for seamless looping.
            float q1 = Mathf.Round(f1 * dur) / dur;
            float q2 = Mathf.Round(f2 * dur) / dur;
            float q3 = Mathf.Round(f3 * dur) / dur;
            float qS = Mathf.Max(1f, Mathf.Round(shimmerHz * dur)) / dur;
            for (int i = 0; i < len; i++)
            {
                float t = i / (float)SampleRate;
                float pulse = 0.62f + 0.38f * Mathf.Sin(2f * Mathf.PI * qS * t);
                float s = Mathf.Sin(2f * Mathf.PI * q1 * t) * 0.42f
                        + Mathf.Sin(2f * Mathf.PI * q2 * t + 0.5f) * 0.22f
                        + Mathf.Sin(2f * Mathf.PI * q3 * t + 1.1f) * 0.10f;
                buf[i] = Mathf.Clamp(s * pulse * 0.55f, -0.85f, 0.85f);
            }
            return MakeClip(name, buf);
        }

        internal static AudioClip BuildGlassesClip(bool openingEyes)
        {
            int len = (int)(SampleRate * (openingEyes ? 0.55f : 0.24f));
            var buf = new float[len];
            uint rng = openingEyes ? 331u : 449u;
            for (int i = 0; i < len; i++)
            {
                float t = i / (float)SampleRate;
                // Crisp glasses frame hinge click in first 25 ms.
                float click = Mathf.Exp(-t * 140f) * (Mathf.Sin(2f * Mathf.PI * 1950f * t) * 0.45f + NextNoise(ref rng) * 0.25f);
                float tail = 0f;
                if (openingEyes)
                {
                    // Eerie cold glassy resonance as Mystic Eyes unveil Death Lines.
                    float env = Mathf.Clamp01(t / 0.07f) * Mathf.Exp(-t * 5.2f);
                    tail = (Mathf.Sin(2f * Mathf.PI * 640f * t) * 0.24f
                          + Mathf.Sin(2f * Mathf.PI * 965f * t) * 0.16f
                          + Mathf.Sin(2f * Mathf.PI * 142f * t) * 0.20f) * env;
                }
                else
                {
                    float env = Mathf.Exp(-t * 22f);
                    tail = Mathf.Sin(2f * Mathf.PI * 340f * t) * env * 0.18f;
                }
                buf[i] = Mathf.Clamp(click + tail, -0.9f, 0.9f);
            }
            return MakeClip(openingEyes ? "VoidGlassesOff" : "VoidGlassesOn", buf);
        }

        internal static AudioClip BuildDoorKnockClip()
        {
            int len = (int)(SampleRate * 0.44f);
            var buf = new float[len];
            uint rng = 613u;
            for (int i = 0; i < len; i++)
            {
                float t = i / (float)SampleRate;
                float s = 0f;
                // Double heavy hollow locked-door rattle.
                for (int k = 0; k < 2; k++)
                {
                    float kt = t - k * 0.14f;
                    if (kt < 0f) continue;
                    float e = Mathf.Exp(-kt * 26f);
                    s += (Mathf.Sin(2f * Mathf.PI * 112f * kt) * 0.55f
                        + Mathf.Sin(2f * Mathf.PI * 245f * kt) * 0.28f
                        + Mathf.Sin(2f * Mathf.PI * 1480f * kt) * Mathf.Exp(-kt * 55f) * 0.24f
                        + NextNoise(ref rng) * Mathf.Exp(-kt * 60f) * 0.22f) * e;
                }
                buf[i] = Mathf.Clamp(s, -0.95f, 0.95f);
            }
            return MakeClip("VoidFakeDoorKnock", buf);
        }

        internal static AudioClip BuildShardChordClip()
        {
            // Haunting ascending crystalline memory triad (D5 - A5 - E6).
            int len = (int)(SampleRate * 1.15f);
            var buf = new float[len];
            float[] notes = { 587.33f, 880.0f, 1318.51f };
            for (int i = 0; i < len; i++)
            {
                float t = i / (float)SampleRate;
                float s = 0f;
                for (int n = 0; n < notes.Length; n++)
                {
                    float nt = t - n * 0.075f;
                    if (nt < 0f) continue;
                    float env = Mathf.Clamp01(nt / 0.015f) * Mathf.Exp(-nt * 3.1f);
                    s += (Mathf.Sin(2f * Mathf.PI * notes[n] * nt) * 0.34f
                        + Mathf.Sin(2f * Mathf.PI * notes[n] * 2f * nt) * 0.09f) * env;
                }
                buf[i] = Mathf.Clamp(s, -0.9f, 0.9f);
            }
            return MakeClip("VoidShardMemoryChord", buf);
        }

        internal static AudioClip BuildKeyJingleClip()
        {
            int len = (int)(SampleRate * 0.82f);
            var buf = new float[len];
            float[] freqs = { 2480f, 3310f, 4120f, 1650f };
            for (int i = 0; i < len; i++)
            {
                float t = i / (float)SampleRate;
                float s = 0f;
                for (int k = 0; k < 3; k++)
                {
                    float kt = t - k * 0.085f;
                    if (kt < 0f) continue;
                    float e = Mathf.Exp(-kt * 11f);
                    s += (Mathf.Sin(2f * Mathf.PI * freqs[k] * kt) * 0.24f
                        + Mathf.Sin(2f * Mathf.PI * freqs[(k + 1) % freqs.Length] * kt) * 0.16f) * e;
                }
                // Warm antique manor latch unlock thud.
                float latch = Mathf.Exp(-t * 16f) * Mathf.Sin(2f * Mathf.PI * 196f * t) * 0.30f;
                buf[i] = Mathf.Clamp(s + latch, -0.9f, 0.9f);
            }
            return MakeClip("VoidKeyJingle", buf);
        }

        internal static AudioClip BuildEchoSighClip()
        {
            int len = (int)(SampleRate * 0.72f);
            var buf = new float[len];
            uint rng = 823u;
            float lp = 0f;
            for (int i = 0; i < len; i++)
            {
                float t = i / (float)SampleRate;
                float env = Mathf.Sin(Mathf.Clamp01(t / 0.72f) * Mathf.PI);
                lp += (NextNoise(ref rng) - lp) * 0.10f;
                float chime = Mathf.Sin(2f * Mathf.PI * 740f * t) * 0.14f + Mathf.Sin(2f * Mathf.PI * 1108f * t) * 0.08f;
                buf[i] = Mathf.Clamp((lp * 0.35f + chime) * env * env, -0.85f, 0.85f);
            }
            return MakeClip("VoidEchoSigh", buf);
        }

        internal static AudioClip BuildClockTickClip()
        {
            int len = (int)(SampleRate * 0.28f);
            var buf = new float[len];
            for (int i = 0; i < len; i++)
            {
                float t = i / (float)SampleRate;
                float wood = Mathf.Exp(-t * 48f) * Mathf.Sin(2f * Mathf.PI * 520f * t) * 0.45f;
                float body = Mathf.Exp(-t * 15f) * Mathf.Sin(2f * Mathf.PI * 138f * t) * 0.38f;
                buf[i] = Mathf.Clamp(wood + body, -0.9f, 0.9f);
            }
            return MakeClip("VoidClockTick", buf);
        }

        internal static AudioClip BuildClockBellClip()
        {
            // Deep antique grandfather-clock bronze bell toll (low C3/G3/Eb4 inharmonic partials).
            int len = (int)(SampleRate * 2.4f);
            var buf = new float[len];
            for (int i = 0; i < len; i++)
            {
                float t = i / (float)SampleRate;
                float strike = Mathf.Exp(-t * 28f) * Mathf.Sin(2f * Mathf.PI * 820f * t) * 0.22f;
                float s = strike
                    + Mathf.Sin(2f * Mathf.PI * 130.8f * t) * Mathf.Exp(-t * 1.15f) * 0.46f
                    + Mathf.Sin(2f * Mathf.PI * 261.6f * t) * Mathf.Exp(-t * 1.65f) * 0.28f
                    + Mathf.Sin(2f * Mathf.PI * 311.1f * t) * Mathf.Exp(-t * 2.10f) * 0.18f
                    + Mathf.Sin(2f * Mathf.PI * 523.3f * t) * Mathf.Exp(-t * 3.40f) * 0.10f;
                buf[i] = Mathf.Clamp(s * 0.85f, -0.95f, 0.95f);
            }
            return MakeClip("VoidClockBell", buf);
        }

        internal static AudioClip BuildTinnitusClip()
        {
            // Seamless 6.0 s dark Tsukihime bowed-glass minor dissonance + soft muted ocular hum (no harsh high whine).
            const float dur = 6.0f;
            int len = (int)(SampleRate * dur);
            var buf = new float[len];
            uint rng = 4099u;
            float bp1 = 0f, bp2 = 0f;

            // Quantized to exact integer cycles in 6.0 s for click-free looping.
            float fHum1 = QuantizeLoopFreq(146.83f, dur);    // D3 warm muted ocular hum
            float fHum2 = QuantizeLoopFreq(220.00f, dur);    // A3 soft fifth undertone
            float fGlass1 = QuantizeLoopFreq(587.33f, dur);  // D5 bowed glass
            float fGlass2 = QuantizeLoopFreq(622.25f, dur);  // Eb5 eerie minor-2nd tension
            float fGlass3 = QuantizeLoopFreq(830.61f, dur);  // Ab5 tritone shimmer
            float fGlass4 = QuantizeLoopFreq(1174.66f, dur); // D6 faint glassy overtone

            for (int w = 0; w < 256; w++)
            {
                float wn = NextNoise(ref rng);
                bp1 += (wn - bp1) * 0.26f;
                bp2 += (bp1 - bp2) * 0.14f;
            }

            const int fadeLen = 512;
            for (int i = 0; i < len + fadeLen; i++)
            {
                float t = (i % len) / (float)SampleRate;
                float cyc1 = 2f * Mathf.PI * (1f / dur) * t;
                float cyc2 = 2f * Mathf.PI * (2f / dur) * t;
                float cyc3 = 2f * Mathf.PI * (3f / dur) * t;

                float n = NextNoise(ref rng);
                bp1 += (n - bp1) * 0.26f;
                bp2 += (bp1 - bp2) * 0.14f;
                float bowAir = (bp1 - bp2) * (0.045f + 0.025f * Mathf.Sin(cyc2));

                float humPulse = 0.78f + 0.22f * Mathf.Sin(cyc1);
                float hum = (Mathf.Sin(2f * Mathf.PI * fHum1 * t) * 0.24f
                           + Mathf.Sin(2f * Mathf.PI * fHum2 * t + 0.5f) * 0.11f) * humPulse;

                // Staggered slow bowing envelopes so the minor-2nd and tritone rub gently without ear fatigue.
                float bowA = 0.45f + 0.55f * Mathf.Pow(0.5f + 0.5f * Mathf.Sin(cyc1 + 0.2f), 1.8f);
                float bowB = 0.30f + 0.70f * Mathf.Pow(0.5f + 0.5f * Mathf.Sin(cyc1 + 2.4f), 2.2f);
                float bowC = 0.25f + 0.75f * Mathf.Pow(0.5f + 0.5f * Mathf.Sin(cyc2 + 0.9f), 2.0f);
                float vibrato = 0.92f + 0.08f * Mathf.Sin(cyc3);

                float bowedGlass = (Mathf.Sin(2f * Mathf.PI * fGlass1 * t) * 0.16f * bowA
                                  + Mathf.Sin(2f * Mathf.PI * fGlass2 * t + 0.7f) * 0.14f * bowB
                                  + Mathf.Sin(2f * Mathf.PI * fGlass3 * t + 1.4f) * 0.09f * bowC
                                  + Mathf.Sin(2f * Mathf.PI * fGlass4 * t + 2.1f) * 0.04f * bowA) * vibrato;

                float sample = Mathf.Clamp((hum + bowedGlass + bowAir) * 0.78f, -0.82f, 0.82f);
                if (i < len)
                {
                    buf[i] = sample;
                }
                else
                {
                    int headIdx = i - len;
                    float w = headIdx / (float)fadeLen;
                    buf[headIdx] = buf[headIdx] * w + sample * (1f - w);
                }
            }
            return MakeClip("VoidOcularDreadBed", buf);
        }

        internal static AudioClip BuildNanayaWhisperClip()
        {
            // Eerie breathy unvoiced whisper sweep ("shhh...").
            int len = (int)(SampleRate * 0.92f);
            var buf = new float[len];
            uint rng = 1337u;
            float bp1 = 0f, bp2 = 0f;
            for (int i = 0; i < len; i++)
            {
                float t = i / (float)SampleRate;
                float n = NextNoise(ref rng);
                bp1 += (n - bp1) * 0.32f;
                bp2 += (bp1 - bp2) * 0.12f;
                float breath = bp1 - bp2;
                float env = Mathf.Sin(Mathf.Clamp01(t / 0.92f) * Mathf.PI);
                float syll = 0.45f + 0.55f * Mathf.Pow(Mathf.Sin(t * 7.5f), 2f);
                buf[i] = Mathf.Clamp(breath * env * syll * 1.15f, -0.85f, 0.85f);
            }
            return MakeClip("VoidNanayaWhisper", buf);
        }

        internal static AudioClip BuildDoorCreakClip()
        {
            int len = (int)(SampleRate * 0.62f);
            var buf = new float[len];
            float phase = 0f;
            for (int i = 0; i < len; i++)
            {
                float t = i / (float)SampleRate;
                float env = Mathf.Sin(Mathf.Clamp01(t / 0.62f) * Mathf.PI);
                float freq = Mathf.Lerp(310f, 190f, t / 0.62f) + 34f * Mathf.Sin(t * 21f);
                phase += 2f * Mathf.PI * freq / SampleRate;
                float hinge = Mathf.Sin(phase) * 0.50f + Mathf.Sin(phase * 2.04f) * 0.28f;
                float stick = 0.55f + 0.45f * Mathf.Sin(2f * Mathf.PI * 16f * t);
                buf[i] = Mathf.Clamp(hinge * stick * env * 0.52f, -0.9f, 0.9f);
            }
            return MakeClip("VoidDoorCreak", buf);
        }

        internal static AudioClip BuildDoorSlamClip()
        {
            int len = (int)(SampleRate * 0.42f);
            var buf = new float[len];
            uint rng = 2477u;
            float lp = 0f;
            for (int i = 0; i < len; i++)
            {
                float t = i / (float)SampleRate;
                float n = NextNoise(ref rng);
                lp += (n - lp) * 0.24f;
                float boom = Mathf.Exp(-t * 14f) * Mathf.Sin(2f * Mathf.PI * (76f * Mathf.Exp(-t * 2.8f)) * t) * 0.72f;
                float slap = Mathf.Exp(-t * 48f) * lp * 0.78f;
                float rattle = t > 0.05f ? Mathf.Exp(-(t - 0.05f) * 20f) * Mathf.Sin(2f * Mathf.PI * 240f * t) * 0.24f : 0f;
                buf[i] = Mathf.Clamp(boom + slap + rattle, -0.95f, 0.95f);
            }
            return MakeClip("VoidDoorSlam", buf);
        }

        internal static AudioClip BuildEyesLockedClip()
        {
            int len = (int)(SampleRate * 0.14f);
            var buf = new float[len];
            uint rng = 5531u;
            for (int i = 0; i < len; i++)
            {
                float t = i / (float)SampleRate;
                float click = Mathf.Exp(-t * 120f) * (Mathf.Sin(2f * Mathf.PI * 880f * t) * 0.45f + NextNoise(ref rng) * 0.22f);
                float thump = Mathf.Exp(-t * 42f) * Mathf.Sin(2f * Mathf.PI * 165f * t) * 0.28f;
                buf[i] = Mathf.Clamp(click + thump, -0.9f, 0.9f);
            }
            return MakeClip("VoidEyesLocked", buf);
        }

        internal static AudioClip BuildCrouchClothStepClip()
        {
            // Ultra-soft cloth/sock rustle across wooden floorboards for stealth crouching.
            int len = (int)(SampleRate * 0.13f);
            var buf = new float[len];
            uint rng = 1913u;
            float lp1 = 0f;
            float lp2 = 0f;
            for (int i = 0; i < len; i++)
            {
                float t = i / (float)SampleRate;
                float n = NextNoise(ref rng);
                lp1 += (n - lp1) * 0.26f;
                lp2 += (lp1 - lp2) * 0.09f;
                float cloth = lp1 - lp2;
                float env = Mathf.Sin(Mathf.Clamp01(t / 0.13f) * Mathf.PI);
                float softPad = Mathf.Exp(-t * 28f) * Mathf.Sin(2f * Mathf.PI * 74f * t) * 0.16f;
                buf[i] = Mathf.Clamp((cloth * 0.55f + softPad) * env, -0.85f, 0.85f);
            }
            return MakeClip("VoidCrouchClothStep", buf);
        }

        internal static AudioClip BuildSprintFootstepClip(string name, uint seed, float baseFreq)
        {
            // Heavy, punchy oak floorboard boot strike for panicked sprinting.
            int len = (int)(SampleRate * 0.22f);
            var buf = new float[len];
            uint rng = seed;
            float lp = 0f;
            float lp2 = 0f;
            for (int i = 0; i < len; i++)
            {
                float t = i / (float)SampleRate;
                float n = NextNoise(ref rng);
                lp += (n - lp) * 0.30f;
                lp2 += (lp - lp2) * 0.08f;
                float subEnv = Mathf.Exp(-t * 22f);
                float bodyEnv = Mathf.Exp(-t * 48f);
                float slapEnv = Mathf.Exp(-t * 95f);
                float sub = Mathf.Sin(2f * Mathf.PI * (baseFreq * (1f - t * 2.5f)) * t) * subEnv * 0.64f;
                float board = Mathf.Sin(2f * Mathf.PI * (baseFreq * 2.35f) * t) * bodyEnv * 0.32f;
                float slap = (lp - lp2) * slapEnv * 0.72f;
                float rumble = lp2 * Mathf.Exp(-t * 16f) * 0.30f;
                buf[i] = Mathf.Clamp(sub + board + slap + rumble, -0.95f, 0.95f);
            }
            return MakeClip(name, buf);
        }

        internal static AudioClip BuildDoorWarpWhooshClip()
        {
            // Eerie 0.65 s non-Euclidean spatial-fold: reverse low-sub suction + crystalline phase-shift sweep.
            const float dur = 0.65f;
            const float foldT = 0.38f;
            int len = (int)(SampleRate * dur);
            var buf = new float[len];
            uint rng = 4219u;
            float lp1 = 0f;
            float lp2 = 0f;
            float subPhase = 0f;
            float cPhase1 = 0f;
            float cPhase2 = 0f;
            for (int i = 0; i < len; i++)
            {
                float t = i / (float)SampleRate;
                float envIn = Mathf.Clamp01(t / 0.02f);
                float envOut = Mathf.Clamp01((dur - t) / 0.07f);

                // Asymmetric reverse-suction contour rising into the spatial fold at 0.38 s, then snapping hollow.
                float suctionEnv = t < foldT
                    ? Mathf.Pow(t / foldT, 2.2f)
                    : Mathf.Exp(-(t - foldT) * 9.5f);

                float subFreq = t < foldT
                    ? Mathf.Lerp(112f, 38f, t / foldT)
                    : Mathf.Lerp(40f, 82f, Mathf.Clamp01((t - foldT) / (dur - foldT)));
                subPhase += 2f * Mathf.PI * subFreq / SampleRate;
                float sub = Mathf.Sin(subPhase) * (0.28f + 0.56f * suctionEnv);

                // Bandpass-swept reverse air whoosh.
                float n = NextNoise(ref rng);
                float cutoff = t < foldT ? Mathf.Lerp(0.06f, 0.42f, t / foldT) : Mathf.Lerp(0.36f, 0.08f, (t - foldT) / (dur - foldT));
                lp1 += (n - lp1) * cutoff;
                lp2 += (lp1 - lp2) * (cutoff * 0.35f);
                float air = (lp1 - lp2) * suctionEnv * 0.95f;

                // Crystalline phase-shift twin partials with FM warp inversion across the fold point.
                float fmRate = t < foldT ? Mathf.Lerp(4f, 22f, t / foldT) : Mathf.Lerp(18f, 3f, (t - foldT) / (dur - foldT));
                float fmDepth = 48f * suctionEnv;
                float cFreq1 = (t < foldT ? Mathf.Lerp(620f, 1280f, t / foldT) : Mathf.Lerp(1420f, 540f, (t - foldT) / (dur - foldT)))
                             + fmDepth * Mathf.Sin(2f * Mathf.PI * fmRate * t);
                float cFreq2 = cFreq1 * 1.498f + (t < foldT ? 6f : -9f);
                cPhase1 += 2f * Mathf.PI * cFreq1 / SampleRate;
                cPhase2 += 2f * Mathf.PI * cFreq2 / SampleRate;
                float crystal = (Mathf.Sin(cPhase1) * 0.24f + Mathf.Sin(cPhase2) * 0.16f) * (0.18f + 0.82f * suctionEnv);

                // Crisp phase-inversion snap right at foldT.
                float snap = t >= foldT ? Mathf.Exp(-(t - foldT) * 65f) * Mathf.Sin(2f * Mathf.PI * 195f * (t - foldT)) * 0.36f : 0f;

                buf[i] = Mathf.Clamp((sub * 0.65f + air * 0.58f + crystal + snap) * envIn * envOut, -0.95f, 0.95f);
            }
            return MakeClip("VoidDoorWarpWhoosh", buf);
        }

        internal static AudioClip BuildDoorSlamTrapClip()
        {
            // Thunderous heavy mahogany trap door slam with iron bolt clank + dark hall slap-back echoes.
            const float dur = 0.62f;
            int len = (int)(SampleRate * dur);
            var buf = new float[len];
            uint rng = 6421u;
            float lp = 0f;
            for (int i = 0; i < len; i++)
            {
                float t = i / (float)SampleRate;
                float n = NextNoise(ref rng);
                lp += (n - lp) * 0.22f;

                float boom = Mathf.Exp(-t * 9.5f) * Mathf.Sin(2f * Mathf.PI * (62f * Mathf.Exp(-t * 2.4f)) * t) * 0.78f;
                float chest = Mathf.Exp(-t * 17f) * Mathf.Sin(2f * Mathf.PI * 108f * t) * 0.42f;
                float jambCrack = Mathf.Exp(-t * 58f) * (lp * 0.85f + Mathf.Sin(2f * Mathf.PI * 228f * t) * 0.36f);

                float bolt = 0f;
                if (t > 0.042f)
                {
                    float bt = t - 0.042f;
                    bolt = Mathf.Exp(-bt * 34f) * (
                        Mathf.Sin(2f * Mathf.PI * 710f * bt) * 0.24f
                        + Mathf.Sin(2f * Mathf.PI * 1240f * bt) * 0.18f
                        + Mathf.Sin(2f * Mathf.PI * 1960f * bt) * 0.10f);
                }

                // Corridor slap-back reverb echoes at 0.14 s and 0.27 s.
                float echo1 = t > 0.14f
                    ? Mathf.Exp(-(t - 0.14f) * 14f) * (Mathf.Sin(2f * Mathf.PI * 74f * (t - 0.14f)) * 0.22f + lp * 0.16f)
                    : 0f;
                float echo2 = t > 0.27f
                    ? Mathf.Exp(-(t - 0.27f) * 12f) * (Mathf.Sin(2f * Mathf.PI * 66f * (t - 0.27f)) * 0.12f + lp * 0.09f)
                    : 0f;

                float envOut = Mathf.Clamp01((dur - t) / 0.05f);
                buf[i] = Mathf.Clamp((boom + chest + jambCrack + bolt + echo1 + echo2) * envOut, -0.95f, 0.95f);
            }
            return MakeClip("VoidDoorSlamTrap", buf);
        }

        internal static AudioClip BuildDoorknobRattleClip()
        {
            // Frantic rapid brass doorknob / mortise latch rattle burst.
            const float dur = 0.22f;
            int len = (int)(SampleRate * dur);
            var buf = new float[len];
            uint rng = 7127u;
            float[] hits = { 0.0f, 0.058f, 0.122f };
            for (int i = 0; i < len; i++)
            {
                float t = i / (float)SampleRate;
                float s = 0f;
                for (int k = 0; k < hits.Length; k++)
                {
                    float kt = t - hits[k];
                    if (kt < 0f) continue;
                    float e = Mathf.Exp(-kt * 44f);
                    float metal = Mathf.Sin(2f * Mathf.PI * (760f + k * 75f) * kt) * 0.28f
                                + Mathf.Sin(2f * Mathf.PI * (1380f - k * 90f) * kt) * 0.24f
                                + Mathf.Sin(2f * Mathf.PI * 2410f * kt) * 0.16f
                                + Mathf.Sin(2f * Mathf.PI * 3560f * kt) * Mathf.Exp(-kt * 75f) * 0.10f;
                    float woodThud = Mathf.Sin(2f * Mathf.PI * 134f * kt) * Mathf.Exp(-kt * 32f) * 0.24f;
                    float grit = NextNoise(ref rng) * Mathf.Exp(-kt * 90f) * 0.22f;
                    s += (metal + woodThud + grit) * e;
                }
                buf[i] = Mathf.Clamp(s * 0.9f, -0.95f, 0.95f);
            }
            return MakeClip("VoidDoorknobRattle", buf);
        }

        internal static AudioClip BuildMuffledStepClip()
        {
            // Heavily low-passed hurried footstep heard through a closed mahogany door.
            const float dur = 0.16f;
            int len = (int)(SampleRate * dur);
            var buf = new float[len];
            uint rng = 7309u;
            float lp1 = 0f;
            float lp2 = 0f;
            for (int i = 0; i < len; i++)
            {
                float t = i / (float)SampleRate;
                float n = NextNoise(ref rng);
                lp1 += (n - lp1) * 0.065f;
                lp2 += (lp1 - lp2) * 0.045f;
                float thud = Mathf.Exp(-t * 25f) * Mathf.Sin(2f * Mathf.PI * (72f * Mathf.Exp(-t * 2.5f)) * t) * 0.68f;
                float dullWood = Mathf.Exp(-t * 42f) * Mathf.Sin(2f * Mathf.PI * 146f * t) * 0.26f;
                float muffledNoise = lp2 * Mathf.Exp(-t * 32f) * 1.15f;
                buf[i] = Mathf.Clamp(thud + dullWood + muffledNoise, -0.95f, 0.95f);
            }
            return MakeClip("VoidMuffledStep", buf);
        }

        internal static AudioClip BuildBarricadeBumpClip()
        {
            // Heavy hollow braced wooden-plank thud + loose nail / stacked-chair clatter rattle (~0.31 s).
            const float dur = 0.31f;
            int len = (int)(SampleRate * dur);
            var buf = new float[len];
            uint rng = 8017u;
            float lp = 0f;
            float[] rattleHits = { 0.072f, 0.132f, 0.194f };
            for (int i = 0; i < len; i++)
            {
                float t = i / (float)SampleRate;
                float n = NextNoise(ref rng);
                lp += (n - lp) * 0.24f;

                float plank = Mathf.Exp(-t * 22f) * (
                    Mathf.Sin(2f * Mathf.PI * 94f * t) * 0.56f
                    + Mathf.Sin(2f * Mathf.PI * 184f * t) * 0.32f
                    + Mathf.Sin(2f * Mathf.PI * 298f * t) * Mathf.Exp(-t * 38f) * 0.18f);
                float impactNoise = lp * Mathf.Exp(-t * 52f) * 0.48f;

                // Secondary braced-timber rebound knock.
                float rebound = t > 0.052f
                    ? Mathf.Exp(-(t - 0.052f) * 34f) * Mathf.Sin(2f * Mathf.PI * 138f * (t - 0.052f)) * 0.28f
                    : 0f;

                // Loose nail / wooden chair-leg rattle cascade.
                float rattle = 0f;
                for (int k = 0; k < rattleHits.Length; k++)
                {
                    float rt = t - rattleHits[k];
                    if (rt < 0f) continue;
                    float decay = Mathf.Exp(-rt * 58f) * (1f - k * 0.24f);
                    float woodClack = Mathf.Sin(2f * Mathf.PI * (420f + k * 65f) * rt) * 0.20f;
                    float nailPing = Mathf.Sin(2f * Mathf.PI * (1680f + k * 310f) * rt) * 0.14f
                                   + Mathf.Sin(2f * Mathf.PI * 2640f * rt) * 0.08f;
                    rattle += (woodClack + nailPing + n * 0.12f) * decay;
                }

                float envOut = Mathf.Clamp01((dur - t) / 0.025f);
                buf[i] = Mathf.Clamp((plank + impactNoise + rebound + rattle) * envOut, -0.95f, 0.95f);
            }
            return MakeClip("VoidBarricadeBump", buf);
        }

        internal static AudioClip BuildDecoyShardTrapClip()
        {
            // Deceptive crystalline chime shattering into warped, distorted descending tritone dissonance.
            const float dur = 1.16f;
            int len = (int)(SampleRate * dur);
            var buf = new float[len];
            uint rng = 8629u;
            float p1 = 0f, p2 = 0f, p3 = 0f, pSub = 0f;
            float[] shatterTimes = { 0.03f, 0.065f, 0.105f, 0.155f, 0.21f, 0.275f };
            float[] shatterFreqs = { 2640f, 3890f, 4920f, 3210f, 5580f, 4340f };
            for (int i = 0; i < len; i++)
            {
                float t = i / (float)SampleRate;

                // Pitch droops sickeningly from bright memory triad into a cursed tritone/minor-2nd cluster.
                float bend = Mathf.Pow(Mathf.Clamp01((t - 0.05f) / (dur - 0.05f)), 0.78f);
                float f1 = Mathf.Lerp(587.33f, 415.30f, bend);   // D5 -> Ab4 (tritone drop)
                float f2 = Mathf.Lerp(880.00f, 554.37f, bend);   // A5 -> C#5
                float f3 = Mathf.Lerp(1318.51f, 587.33f, bend);  // E6 -> D5 (clashing minor 2nd against C#5)
                float fSub = Mathf.Lerp(152f, 92f, bend);
                p1 += 2f * Mathf.PI * f1 / SampleRate;
                p2 += 2f * Mathf.PI * f2 / SampleRate;
                p3 += 2f * Mathf.PI * f3 / SampleRate;
                pSub += 2f * Mathf.PI * fSub / SampleRate;

                float toneEnv = Mathf.Clamp01(t / 0.012f) * Mathf.Exp(-t * 2.25f);
                float rawVoice = (Mathf.Sin(p1) * 0.42f + Mathf.Sin(p2) * 0.34f + Mathf.Sin(p3) * 0.22f + Mathf.Sin(pSub) * 0.36f) * toneEnv;
                // Gentle cursed harmonic overdrive as the trap twists.
                float drive = 1.0f + 1.65f * bend;
                float warped = (float)Math.Tanh(rawVoice * drive) * 0.68f;

                // Cascading razor glass-shatter shards over first 0.35 s.
                float shatter = 0f;
                for (int k = 0; k < shatterTimes.Length; k++)
                {
                    float st = t - shatterTimes[k];
                    if (st < 0f) continue;
                    float se = Mathf.Exp(-st * (42f + k * 7f));
                    shatter += (Mathf.Sin(2f * Mathf.PI * shatterFreqs[k] * st) * 0.22f
                              + Mathf.Sin(2f * Mathf.PI * (shatterFreqs[k] * 1.37f) * st) * 0.12f
                              + NextNoise(ref rng) * Mathf.Exp(-st * 85f) * 0.24f) * se;
                }

                float envOut = Mathf.Clamp01((dur - t) / 0.08f);
                buf[i] = Mathf.Clamp((warped + shatter * 0.65f) * envOut, -0.95f, 0.95f);
            }
            return MakeClip("VoidDecoyShardTrap", buf);
        }

        internal static AudioClip BuildSanctuaryChimeClip()
        {
            // Serene, warm Tsukihime harp + glass celesta harmonic chord (D major 9th arpeggio).
            const float dur = 1.95f;
            int len = (int)(SampleRate * dur);
            var buf = new float[len];
            float[] notes = { 293.66f, 440.00f, 659.25f, 739.99f, 880.00f, 1174.66f };
            float[] gains = { 0.28f, 0.26f, 0.24f, 0.20f, 0.18f, 0.13f };
            for (int i = 0; i < len; i++)
            {
                float t = i / (float)SampleRate;
                float s = 0f;
                for (int n = 0; n < notes.Length; n++)
                {
                    float nt = t - n * 0.068f;
                    if (nt < 0f) continue;
                    float env = Mathf.Clamp01(nt / 0.014f) * Mathf.Exp(-nt * (1.75f + n * 0.18f));
                    float f = notes[n];
                    // Warm harp fundamental + glassy 2nd harmonic + gentle chorus shimmer.
                    float voice = Mathf.Sin(2f * Mathf.PI * f * nt) * 0.62f
                                + Mathf.Sin(2f * Mathf.PI * (f + 1.35f) * nt + 0.4f) * 0.22f
                                + Mathf.Sin(2f * Mathf.PI * (f * 2.0f) * nt) * Mathf.Exp(-nt * 3.4f) * 0.24f
                                + Mathf.Sin(2f * Mathf.PI * (f * 3.0f) * nt) * Mathf.Exp(-nt * 6.0f) * 0.08f;
                    s += voice * gains[n] * env;
                }
                float envOut = Mathf.Clamp01((dur - t) / 0.16f);
                buf[i] = Mathf.Clamp(s * 0.85f * envOut, -0.92f, 0.92f);
            }
            return MakeClip("VoidSanctuaryChime", buf);
        }

        internal static AudioClip BuildMirrorCrackClip()
        {
            // Razor-sharp glass spiderweb fracture crack + piercing cold metallic knife-ring sting.
            const float dur = 0.78f;
            int len = (int)(SampleRate * dur);
            var buf = new float[len];
            uint rng = 9311u;
            float[] cracks = { 0.0f, 0.024f, 0.056f, 0.095f, 0.145f, 0.205f };
            float[] crackFreqs = { 3620f, 4880f, 2940f, 5410f, 4120f, 3380f };
            for (int i = 0; i < len; i++)
            {
                float t = i / (float)SampleRate;
                float n = NextNoise(ref rng);

                // Initial brittle glass snap + cascading spiderweb fissure ticks.
                float glass = 0f;
                for (int k = 0; k < cracks.Length; k++)
                {
                    float ct = t - cracks[k];
                    if (ct < 0f) continue;
                    float amp = k == 0 ? 1.0f : (0.58f - k * 0.07f);
                    float e = Mathf.Exp(-ct * (k == 0 ? 52f : 78f));
                    glass += (Mathf.Sin(2f * Mathf.PI * crackFreqs[k] * ct) * 0.34f
                            + Mathf.Sin(2f * Mathf.PI * (crackFreqs[k] * 1.41f) * ct) * 0.20f
                            + n * Mathf.Exp(-ct * 110f) * 0.42f) * e * amp;
                }

                // Piercing high steel knife-ring sting (inharmonic blade overtones).
                float kt = t - 0.012f;
                float knife = 0f;
                if (kt > 0f)
                {
                    float kEnv = Mathf.Clamp01(kt / 0.008f);
                    float shimmer = 0.84f + 0.16f * Mathf.Sin(2f * Mathf.PI * 19f * kt);
                    knife = (Mathf.Sin(2f * Mathf.PI * 2093f * kt) * Mathf.Exp(-kt * 3.8f) * 0.24f
                           + Mathf.Sin(2f * Mathf.PI * 3148f * kt) * Mathf.Exp(-kt * 4.9f) * 0.20f
                           + Mathf.Sin(2f * Mathf.PI * 4892f * kt) * Mathf.Exp(-kt * 6.5f) * 0.14f
                           + Mathf.Sin(2f * Mathf.PI * 6120f * kt) * Mathf.Exp(-kt * 9.0f) * 0.09f) * kEnv * shimmer;
                }

                float envOut = Mathf.Clamp01((dur - t) / 0.06f);
                buf[i] = Mathf.Clamp((glass * 0.72f + knife * 0.82f) * envOut, -0.95f, 0.95f);
            }
            return MakeClip("VoidMirrorCrack", buf);
        }

        internal static AudioClip BuildFoyerPendulumClip(string name, float clickFreq, float bodyFreq, float highBodyFreq)
        {
            // Heavy resonant tall oak-case grandfather clock pendulum tick or tock.
            const float dur = 0.36f;
            int len = (int)(SampleRate * dur);
            var buf = new float[len];
            for (int i = 0; i < len; i++)
            {
                float t = i / (float)SampleRate;
                float escapement = Mathf.Exp(-t * 62f) * Mathf.Sin(2f * Mathf.PI * clickFreq * t) * 0.42f;
                float oakBody = Mathf.Exp(-t * 14f) * Mathf.Sin(2f * Mathf.PI * bodyFreq * t) * 0.46f;
                float oakOver = Mathf.Exp(-t * 24f) * Mathf.Sin(2f * Mathf.PI * highBodyFreq * t) * 0.22f;
                float envOut = Mathf.Clamp01((dur - t) / 0.03f);
                buf[i] = Mathf.Clamp((escapement + oakBody + oakOver) * envOut, -0.92f, 0.92f);
            }
            return MakeClip(name, buf);
        }

        internal static AudioClip BuildLonelyPianoClip(string name, float freq, uint seed)
        {
            // Melancholic, slightly detuned minor-key grand piano note with stretched inharmonic partials + dark ballroom decay.
            const float dur = 3.20f;
            int len = (int)(SampleRate * dur);
            var buf = new float[len];
            uint rng = seed;
            float lp = 0f;
            // Subtle aged-mansion detuning between unison strings (~-7 cents).
            float detune = freq * 0.9959f;
            const float inharmB = 0.00036f;
            for (int i = 0; i < len; i++)
            {
                float t = i / (float)SampleRate;
                float attack = Mathf.Clamp01(t / 0.008f);
                float s = 0f;
                for (int h = 1; h <= 6; h++)
                {
                    float stretch = Mathf.Sqrt(1f + inharmB * h * h);
                    float hf1 = freq * h * stretch;
                    float hf2 = detune * h * stretch;
                    float hDecay = Mathf.Exp(-t * (0.95f + h * 0.58f));
                    float hGain = 1f / (h * Mathf.Pow(h, 0.35f));
                    s += (Mathf.Sin(2f * Mathf.PI * hf1 * t) * 0.58f
                        + Mathf.Sin(2f * Mathf.PI * hf2 * t + 0.3f * h) * 0.42f) * hGain * hDecay;
                }

                // Soft felt hammer knock at strike onset.
                float n = NextNoise(ref rng);
                lp += (n - lp) * 0.14f;
                float hammer = lp * Mathf.Exp(-t * 85f) * 0.38f;

                // Subtle dark ballroom reverb tail swell (soft delayed sympathetic shimmer after 60 ms pre-delay).
                float hall = 0f;
                if (t > 0.06f)
                {
                    float ht = t - 0.06f;
                    float tailEnv = Mathf.Clamp01(ht / 0.20f) * Mathf.Exp(-ht * 0.85f);
                    hall = Mathf.Sin(2f * Mathf.PI * freq * ht + 1.1f) * tailEnv * 0.12f;
                }

                float envOut = Mathf.Clamp01((dur - t) / 0.22f);
                buf[i] = Mathf.Clamp((s * 0.44f * attack + hammer + hall) * envOut, -0.92f, 0.92f);
            }
            return MakeClip(name, buf);
        }

        internal static AudioClip BuildFurinChimeClip()
        {
            // Delicate Edo glass/brass wind-chime (furin) tinkle burst carried on a cold night draft.
            const float dur = 1.85f;
            int len = (int)(SampleRate * dur);
            var buf = new float[len];
            uint rng = 4567u;
            float lp = 0f;
            float[] strikes = { 0.02f, 0.17f, 0.29f, 0.52f };
            float[] bases = { 2349.3f, 2793.8f, 2349.3f, 3136.0f };
            float[] amps = { 0.34f, 0.28f, 0.22f, 0.25f };
            for (int i = 0; i < len; i++)
            {
                float t = i / (float)SampleRate;
                float s = 0f;
                for (int k = 0; k < strikes.Length; k++)
                {
                    float st = t - strikes[k];
                    if (st < 0f) continue;
                    float f = bases[k];
                    float atk = Mathf.Clamp01(st / 0.005f);
                    float glass = Mathf.Sin(2f * Mathf.PI * f * st) * Mathf.Exp(-st * 2.9f) * 0.62f
                                + Mathf.Sin(2f * Mathf.PI * (f * 1.504f) * st) * Mathf.Exp(-st * 4.4f) * 0.26f
                                + Mathf.Sin(2f * Mathf.PI * (f * 2.27f) * st) * Mathf.Exp(-st * 7.2f) * 0.12f;
                    s += glass * atk * amps[k];
                }
                // Faint cold draft brush.
                lp += (NextNoise(ref rng) - lp) * 0.08f;
                float draftEnv = Mathf.Sin(Mathf.Clamp01(t / dur) * Mathf.PI);
                float draft = lp * draftEnv * draftEnv * 0.16f;
                float envOut = Mathf.Clamp01((dur - t) / 0.14f);
                buf[i] = Mathf.Clamp((s + draft) * envOut, -0.90f, 0.90f);
            }
            return MakeClip("VoidFurinChime", buf);
        }

        internal static AudioClip BuildLibraryBookThudClip()
        {
            // Muffled heavy hardcover book hitting oak library floorboards + fluttering pages.
            const float dur = 0.55f;
            int len = (int)(SampleRate * dur);
            var buf = new float[len];
            uint rng = 5903u;
            float lp1 = 0f, lp2 = 0f;
            for (int i = 0; i < len; i++)
            {
                float t = i / (float)SampleRate;
                float n = NextNoise(ref rng);
                lp1 += (n - lp1) * 0.22f;
                lp2 += (lp1 - lp2) * 0.07f;

                float thud = Mathf.Exp(-t * 18f) * Mathf.Sin(2f * Mathf.PI * (84f * Mathf.Exp(-t * 2.2f)) * t) * 0.64f;
                float coverSlap = Mathf.Exp(-t * 52f) * (lp1 * 0.55f + Mathf.Sin(2f * Mathf.PI * 192f * t) * 0.28f);

                // Papery page flutter shortly after impact (0.07..0.42 s).
                float flutter = 0f;
                if (t > 0.07f)
                {
                    float ft = t - 0.07f;
                    float fEnv = Mathf.Clamp01(ft / 0.03f) * Mathf.Exp(-ft * 8.5f);
                    float riffle = 0.45f + 0.55f * Mathf.Pow(Mathf.Sin(2f * Mathf.PI * 24f * ft), 2f);
                    flutter = (lp1 - lp2) * fEnv * riffle * 0.65f;
                }
                float envOut = Mathf.Clamp01((dur - t) / 0.04f);
                buf[i] = Mathf.Clamp((thud + coverSlap + flutter) * envOut, -0.92f, 0.92f);
            }
            return MakeClip("VoidLibraryBookThud", buf);
        }

        internal static AudioClip BuildShutterRattleClip()
        {
            // Wind-buffeted wooden window shutters rattling and groaning in their frame.
            const float dur = 0.85f;
            int len = (int)(SampleRate * dur);
            var buf = new float[len];
            uint rng = 6199u;
            float lp = 0f;
            float creakPhase = 0f;
            float[] knocks = { 0.03f, 0.21f, 0.34f, 0.56f };
            float[] knockAmps = { 0.52f, 0.68f, 0.44f, 0.36f };
            for (int i = 0; i < len; i++)
            {
                float t = i / (float)SampleRate;
                float n = NextNoise(ref rng);
                lp += (n - lp) * 0.11f;

                float clacks = 0f;
                for (int k = 0; k < knocks.Length; k++)
                {
                    float kt = t - knocks[k];
                    if (kt < 0f) continue;
                    float e = Mathf.Exp(-kt * 32f);
                    clacks += (Mathf.Sin(2f * Mathf.PI * (162f + k * 14f) * kt) * 0.52f
                             + Mathf.Sin(2f * Mathf.PI * 335f * kt) * Mathf.Exp(-kt * 55f) * 0.26f
                             + lp * 0.34f) * e * knockAmps[k];
                }

                // Subtle wooden frame creak + thin wind gust.
                float env = Mathf.Sin(Mathf.Clamp01(t / dur) * Mathf.PI);
                float cFreq = Mathf.Lerp(215f, 165f, t / dur) + 18f * Mathf.Sin(t * 17f);
                creakPhase += 2f * Mathf.PI * cFreq / SampleRate;
                float creak = Mathf.Sin(creakPhase) * (0.5f + 0.5f * Mathf.Sin(2f * Mathf.PI * 13f * t)) * env * env * 0.16f;
                float gust = lp * env * 0.24f;

                buf[i] = Mathf.Clamp(clacks + creak + gust, -0.92f, 0.92f);
            }
            return MakeClip("VoidShutterRattle", buf);
        }

        internal static AudioClip BuildBreathLoopClip()
        {
            // Seamless 4.0 s hushed breathing loop (2 complete 2.0 s inhale-pause-exhale-rest cycles, zero-amplitude loop edges).
            const float dur = 4.0f;
            const float cycle = 2.0f;
            int len = (int)(SampleRate * dur);
            var buf = new float[len];
            uint rng = 3457u;
            float bpIn1 = 0f, bpIn2 = 0f;
            float bpEx1 = 0f, bpEx2 = 0f;
            for (int i = 0; i < len; i++)
            {
                float t = i / (float)SampleRate;
                float ct = t % cycle;
                float n = NextNoise(ref rng);

                // Inhale bandpass (slightly higher, nasal/tight): 0.05..0.78 s.
                bpIn1 += (n - bpIn1) * 0.28f;
                bpIn2 += (bpIn1 - bpIn2) * 0.11f;
                float inNoise = bpIn1 - bpIn2;
                float inEnv = 0f;
                if (ct > 0.05f && ct < 0.78f)
                {
                    float u = (ct - 0.05f) / 0.73f;
                    inEnv = Mathf.Sin(u * Mathf.PI);
                    inEnv *= inEnv;
                }

                // Exhale bandpass (warmer, breathier): 0.94..1.78 s.
                bpEx1 += (n - bpEx1) * 0.17f;
                bpEx2 += (bpEx1 - bpEx2) * 0.06f;
                float exNoise = bpEx1 - bpEx2;
                float exEnv = 0f;
                if (ct > 0.94f && ct < 1.78f)
                {
                    float u = (ct - 0.94f) / 0.84f;
                    exEnv = Mathf.Sin(u * Mathf.PI);
                }

                float s = inNoise * inEnv * 0.72f + exNoise * exEnv * 0.88f;
                buf[i] = Mathf.Clamp(s, -0.85f, 0.85f);
            }
            return MakeClip("VoidBreathLoop", buf);
        }

        internal static AudioClip BuildKeyUnlockLoopClip()
        {
            // Seamless 2.0 s mechanical brass key grinding & heavy iron lock tumblers turning loop.
            const float dur = 2.0f;
            int len = (int)(SampleRate * dur);
            var buf = new float[len];
            uint rng = 6791u;
            float lp1 = 0f, lp2 = 0f;
            float[] tumblerTimes = { 0.16f, 0.62f, 1.14f, 1.64f };
            float[] tumblerPitch = { 960f, 1120f, 890f, 1240f };
            // Pre-warm noise filters so sample 0 matches steady-state level.
            for (int w = 0; w < 256; w++)
            {
                float wn = NextNoise(ref rng);
                lp1 += (wn - lp1) * 0.44f;
                lp2 += (lp1 - lp2) * 0.18f;
            }
            const int fadeLen = 128;
            for (int i = 0; i < len + fadeLen; i++)
            {
                float t = (i % len) / (float)SampleRate;
                float n = NextNoise(ref rng);
                lp1 += (n - lp1) * 0.44f;
                lp2 += (lp1 - lp2) * 0.18f;

                // Continuous metallic key-turning friction modulated by 2 Hz torque surges (exact integer cycles in 2 s).
                float torque = 0.25f + 0.75f * Mathf.Pow(Mathf.Sin(Mathf.PI * 2.0f * t), 2f);
                float scrape = (lp1 - lp2) * torque * 0.56f;
                float brassHum = (Mathf.Sin(2f * Mathf.PI * 420f * t) * 0.08f
                                + Mathf.Sin(2f * Mathf.PI * 1640f * t) * 0.06f) * torque;

                // Four distinct mechanical lock-tumbler catches + deadbolt spring clicks per loop.
                float clicks = 0f;
                for (int k = 0; k < tumblerTimes.Length; k++)
                {
                    float kt = t - tumblerTimes[k];
                    if (kt < 0f) kt += dur;
                    if (kt > 0.20f) continue;
                    float e = Mathf.Exp(-kt * 48f);
                    float f = tumblerPitch[k];
                    float metalClick = Mathf.Sin(2f * Mathf.PI * f * kt) * 0.30f
                                     + Mathf.Sin(2f * Mathf.PI * (f * 1.83f) * kt) * 0.22f
                                     + Mathf.Sin(2f * Mathf.PI * (f * 2.91f) * kt) * Mathf.Exp(-kt * 80f) * 0.14f;
                    float boltClunk = Mathf.Sin(2f * Mathf.PI * 215f * kt) * Mathf.Exp(-kt * 32f) * 0.26f;
                    clicks += (metalClick + boltClunk) * e;
                }

                float sample = Mathf.Clamp(scrape + brassHum + clicks, -0.92f, 0.92f);
                if (i < len)
                {
                    buf[i] = sample;
                }
                else
                {
                    int headIdx = i - len;
                    float w = headIdx / (float)fadeLen;
                    buf[headIdx] = buf[headIdx] * w + sample * (1f - w);
                }
            }
            return MakeClip("VoidKeyUnlockLoop", buf);
        }

        internal static AudioClip BuildCeilingFootstepClip()
        {
            // Heavy, heavily low-passed muffled oak footstep pacing on ceiling floorboards directly overhead.
            const float dur = 0.34f;
            int len = (int)(SampleRate * dur);
            var buf = new float[len];
            uint rng = 4817u;
            float lp1 = 0f, lp2 = 0f;
            float creakPhase = 0f;
            for (int i = 0; i < len; i++)
            {
                float t = i / (float)SampleRate;
                float n = NextNoise(ref rng);
                lp1 += (n - lp1) * 0.055f;
                lp2 += (lp1 - lp2) * 0.036f;

                float thump = Mathf.Exp(-t * 14f) * Mathf.Sin(2f * Mathf.PI * (58f * Mathf.Exp(-t * 2.4f)) * t) * 0.72f;
                float joist = Mathf.Exp(-t * 22f) * Mathf.Sin(2f * Mathf.PI * 108f * t) * 0.34f;
                float dullImpact = lp2 * Mathf.Exp(-t * 18f) * 1.25f;

                // Subtle overhead ceiling board weight groan after heel lands.
                float groan = 0f;
                if (t > 0.055f)
                {
                    float ct = t - 0.055f;
                    float cEnv = Mathf.Clamp01(ct / 0.045f) * Mathf.Exp(-ct * 9.5f);
                    float cFreq = Mathf.Lerp(178f, 134f, ct / 0.28f) + 12f * Mathf.Sin(ct * 19f);
                    creakPhase += 2f * Mathf.PI * cFreq / SampleRate;
                    groan = Mathf.Sin(creakPhase) * (0.55f + 0.45f * Mathf.Sin(2f * Mathf.PI * 14f * ct)) * cEnv * 0.16f;
                }

                float envOut = Mathf.Clamp01((dur - t) / 0.03f);
                buf[i] = Mathf.Clamp((thump + joist + dullImpact + groan) * envOut, -0.94f, 0.94f);
            }
            return MakeClip("VoidCeilingFootstep", buf);
        }

        internal static AudioClip BuildDownstairsThudClip()
        {
            // Distant muffled heavy door thud echoing up from the floor below.
            const float dur = 0.56f;
            int len = (int)(SampleRate * dur);
            var buf = new float[len];
            uint rng = 7639u;
            float lp1 = 0f, lp2 = 0f;
            for (int i = 0; i < len; i++)
            {
                float t = i / (float)SampleRate;
                float n = NextNoise(ref rng);
                lp1 += (n - lp1) * 0.068f;
                lp2 += (lp1 - lp2) * 0.040f;

                float boom = Mathf.Exp(-t * 9.2f) * Mathf.Sin(2f * Mathf.PI * (49f * Mathf.Exp(-t * 1.8f)) * t) * 0.74f;
                float frame = Mathf.Exp(-t * 16f) * Mathf.Sin(2f * Mathf.PI * 88f * t) * 0.36f;
                float air = lp2 * Mathf.Exp(-t * 19f) * 1.15f;
                float stairwellEcho = t > 0.13f
                    ? Mathf.Exp(-(t - 0.13f) * 8.5f) * (Mathf.Sin(2f * Mathf.PI * 64f * (t - 0.13f)) * 0.22f + lp2 * 0.35f)
                    : 0f;

                float envOut = Mathf.Clamp01((dur - t) / 0.05f);
                buf[i] = Mathf.Clamp((boom + frame + air + stairwellEcho) * envOut, -0.94f, 0.94f);
            }
            return MakeClip("VoidDownstairsThud", buf);
        }

        internal static AudioClip BuildFurnitureScrapeClip()
        {
            // Eerie muffled heavy wooden chair/cabinet leg dragging slowly across oak floorboards downstairs.
            const float dur = 1.05f;
            int len = (int)(SampleRate * dur);
            var buf = new float[len];
            uint rng = 6911u;
            float lp1 = 0f, lp2 = 0f;
            float phase = 0f;
            for (int i = 0; i < len; i++)
            {
                float t = i / (float)SampleRate;
                float n = NextNoise(ref rng);
                lp1 += (n - lp1) * 0.095f;
                lp2 += (lp1 - lp2) * 0.045f;

                float u = Mathf.Clamp01(t / dur);
                float env = Mathf.Sin(u * Mathf.PI);
                // Irregular stick-slip drag rhythm.
                float drag = 0.42f + 0.38f * Mathf.Sin(2f * Mathf.PI * (6.5f + 3.2f * u) * t)
                                   + 0.20f * Mathf.Sin(2f * Mathf.PI * 15.5f * t + 0.7f);
                float freq = Mathf.Lerp(118f, 84f, u) + 14f * Mathf.Sin(t * 11f);
                phase += 2f * Mathf.PI * freq / SampleRate;

                float woodGroan = (Mathf.Sin(phase) * 0.52f + Mathf.Sin(phase * 1.98f) * 0.26f) * drag;
                float floorRumble = lp2 * 1.15f * (0.55f + 0.45f * drag);
                buf[i] = Mathf.Clamp((woodGroan * 0.52f + floorRumble * 0.48f) * env, -0.90f, 0.90f);
            }
            return MakeClip("VoidFurnitureScrape", buf);
        }

        internal static AudioClip BuildWaterDripClip()
        {
            // Cold echoing water-drip plink in a dark corridor with two soft reverberant slap-back echoes.
            const float dur = 0.44f;
            int len = (int)(SampleRate * dur);
            var buf = new float[len];
            float[] echoes = { 0.0f, 0.115f, 0.235f };
            float[] gains = { 0.76f, 0.28f, 0.11f };
            for (int i = 0; i < len; i++)
            {
                float t = i / (float)SampleRate;
                float s = 0f;
                for (int k = 0; k < echoes.Length; k++)
                {
                    float dt = t - echoes[k];
                    if (dt < 0f || dt > 0.14f) continue;
                    // Classic upward bubble-cavity pitch glide (1180 -> 1860 Hz).
                    float f = 1180f + 680f * (1f - Mathf.Exp(-dt * 48f));
                    float atk = Mathf.Clamp01(dt / 0.0025f);
                    float drop = (Mathf.Sin(2f * Mathf.PI * f * dt) * 0.74f
                                + Mathf.Sin(2f * Mathf.PI * (f * 2.02f) * dt) * Mathf.Exp(-dt * 68f) * 0.22f)
                               * Mathf.Exp(-dt * 40f) * atk;
                    s += drop * gains[k];
                }
                float envOut = Mathf.Clamp01((dur - t) / 0.03f);
                buf[i] = Mathf.Clamp(s * envOut, -0.90f, 0.90f);
            }
            return MakeClip("VoidWaterDrip", buf);
        }

        internal static AudioClip BuildSchizoRouteEnterClip()
        {
            // Unmistakable 3.20 s Tsukihime psychological-split stinger for entering the 3rd (Schizophrenic) route:
            // (1) brittle spectacles lens-crack cascade + chest-thump sub-drop at 0.00 s so it cuts through combat SFX,
            // (2) dark antique bell toll + minor-2nd/tritone bowed-glass dissonance swell ("two minds in one skull"),
            // (3) twin deep lub-dub heartbeat pulses beneath the chord, and (4) cold whisper breath tail.
            const float dur = 3.20f;
            int len = (int)(SampleRate * dur);
            var buf = new float[len];
            uint rng = 0x7E4B219Du;
            float[] crackTimes = { 0.000f, 0.022f, 0.052f, 0.088f, 0.132f, 0.184f };
            float[] crackFreqs = { 3780f, 5120f, 3140f, 5640f, 4280f, 3520f };
            float subPhase = 0f;
            float bp1 = 0f, bp2 = 0f;

            for (int i = 0; i < len; i++)
            {
                float t = i / (float)SampleRate;
                float n = NextNoise(ref rng);

                // 1. Brittle spectacles lens-crack cascade (0.00..0.34 s).
                float glass = 0f;
                for (int k = 0; k < crackTimes.Length; k++)
                {
                    float ct = t - crackTimes[k];
                    if (ct < 0f || ct > 0.28f) continue;
                    float amp = k == 0 ? 1.00f : (0.62f - k * 0.07f);
                    float env = Mathf.Exp(-ct * (k == 0 ? 44f : 68f));
                    glass += (Mathf.Sin(2f * Mathf.PI * crackFreqs[k] * ct) * 0.34f
                            + Mathf.Sin(2f * Mathf.PI * (crackFreqs[k] * 1.414f) * ct) * 0.22f
                            + n * Mathf.Exp(-ct * 96f) * 0.44f) * env * amp;
                }

                // 2. Deep chest-thump sub-bass pitch drop (96 Hz -> 34 Hz) anchoring the psychological snap.
                float subFreq = 34f + 62f * Mathf.Exp(-t * 6.8f);
                subPhase += 2f * Mathf.PI * subFreq / SampleRate;
                float subAtk = Mathf.Clamp01(t / 0.012f);
                float subDrop = Mathf.Sin(subPhase) * Mathf.Exp(-t * 2.15f) * subAtk * 0.56f;

                // 3. Dark Tsukihime antique bell toll (C3 / G3 / Eb4 inharmonic metallic partials) entering at 0.05 s.
                float bt = t - 0.05f;
                float bell = 0f;
                if (bt > 0f)
                {
                    float bAtk = Mathf.Clamp01(bt / 0.014f);
                    bell = (Mathf.Sin(2f * Mathf.PI * 130.81f * bt) * Mathf.Exp(-bt * 0.95f) * 0.34f
                          + Mathf.Sin(2f * Mathf.PI * 196.00f * bt) * Mathf.Exp(-bt * 1.25f) * 0.20f
                          + Mathf.Sin(2f * Mathf.PI * 311.13f * bt) * Mathf.Exp(-bt * 1.60f) * 0.16f
                          + Mathf.Sin(2f * Mathf.PI * 622.25f * bt) * Mathf.Exp(-bt * 2.80f) * 0.08f) * bAtk;
                }

                // 4. Eerie bowed-glass minor-2nd & tritone shimmer (D5 / Eb5 / Ab5) swelling smoothly behind the snap.
                float gt = t - 0.14f;
                float bowed = 0f;
                if (gt > 0f)
                {
                    float gAtk = Mathf.Clamp01(gt / 0.42f);
                    float gDec = Mathf.Exp(-gt * 0.88f);
                    float vib = 1f + 0.008f * Mathf.Sin(2f * Mathf.PI * 3.4f * gt);
                    bowed = (Mathf.Sin(2f * Mathf.PI * 587.33f * vib * gt) * 0.15f
                           + Mathf.Sin(2f * Mathf.PI * 622.25f * gt + 0.8f) * 0.13f
                           + Mathf.Sin(2f * Mathf.PI * 830.61f * gt + 1.5f) * 0.085f
                           + Mathf.Sin(2f * Mathf.PI * 293.66f * gt + 0.3f) * 0.12f) * gAtk * gDec;
                }

                // 5. Twin heavy lub-dub heartbeat pulses at 0.42/0.60 s and 1.24/1.42 s.
                float hb = 0f;
                float[] hbT = { 0.42f, 0.60f, 1.24f, 1.42f };
                float[] hbF = { 56f, 44f, 54f, 42f };
                float[] hbG = { 0.40f, 0.28f, 0.34f, 0.22f };
                for (int h = 0; h < hbT.Length; h++)
                {
                    float ht = t - hbT[h];
                    if (ht < 0f || ht > 0.24f) continue;
                    float hAtk = Mathf.Clamp01(ht / 0.010f);
                    hb += Mathf.Sin(2f * Mathf.PI * hbF[h] * ht) * Mathf.Exp(-ht * 19f) * hAtk * hbG[h];
                }

                // 6. Cold ghostly breath whisper sweep (0.30..2.45 s).
                bp1 += (n - bp1) * 0.24f;
                bp2 += (bp1 - bp2) * 0.10f;
                float breath = bp1 - bp2;
                float wt = Mathf.Clamp01((t - 0.30f) / 2.15f);
                float breathEnv = (t > 0.30f && t < 2.45f)
                    ? Mathf.Sin(wt * Mathf.PI) * (0.55f + 0.45f * Mathf.Sin(t * 6.2f)) * 0.30f
                    : 0f;

                float envOut = Mathf.Clamp01((dur - t) / 0.22f);
                float mix = (glass * 0.62f + subDrop + bell * 0.85f + bowed * 0.92f + hb + breath * breathEnv) * envOut;
                buf[i] = Mathf.Clamp(System.MathF.Tanh(mix * 1.12f) * 0.92f, -0.94f, 0.94f);
            }
            return MakeClip("SchizoRouteEnterStinger", buf);
        }
    }
}
