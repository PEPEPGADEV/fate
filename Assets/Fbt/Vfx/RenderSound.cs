using System;
using System.Collections.Generic;
using System.Numerics;

namespace Fbt.Vfx
{
    /// <summary>One live particle sound slot emitted by <see cref="RenderSound.Fill"/>.</summary>
    public struct SoundInstance
    {
        public int ParticleId;
        public string SoundName;
        public Vector3 Position;
        public float Volume;
        public float Pitch;
        public bool SuppressStop;
    }

    /// <summary>
    /// C_OP_RenderSound (VRF RenderSound): follows up to <see cref="MaxSounds"/> particles by id,
    /// exposing each slot's sound name, position, volume and pitch for the view's audio player.
    /// Particles past the sixteenth wait until an active slot dies.
    /// </summary>
    public sealed class RenderSound : Renderer
    {
        public const int MaxSounds = 16;

        public readonly string SoundName;
        public readonly float VolumeScale;
        public readonly Field VolumeField;
        public readonly float PitchScale;
        public readonly Field PitchField;
        public readonly bool SuppressStopSoundEvent;

        sealed class SystemState : IReusableState
        {
            public readonly int[] ParticleIds = new int[MaxSounds];
            public readonly bool[] Allocated = new bool[MaxSounds];
            public readonly bool[] Used = new bool[MaxSounds];

            public void Reset()
            {
                Array.Clear(ParticleIds, 0, MaxSounds);
                Array.Clear(Allocated, 0, MaxSounds);
                Array.Clear(Used, 0, MaxSounds);
            }
        }

        internal override void InitState(ParticleSystem s) => s.State<SystemState>(this);

        public RenderSound(Kv kv) : base(kv)
        {
            AllocateStateSlot();
            SoundName = kv.Str("m_pszSoundName", "") ?? "";
            VolumeScale = kv.Float("m_flVolumeScale", 1f);
            VolumeField = kv.Field("m_nVolumeField", Field.Alpha);
            PitchScale = kv.Float("m_flPitchScale", 1f);
            PitchField = kv.Field("m_nPitchField", Field.NoneDisabled);
            SuppressStopSoundEvent = kv.Bool("m_bSuppressStopSoundEvent");

            // shortcut: Source 2 channel/duration/dB-attenuation overrides use Unity 3D AudioSource rolloff and clip length instead.
            kv.Ignore("m_nChannel", "Unity AudioSource does not use Source 2 channel slots");
            kv.Ignore("m_flDurationScale", "clip duration is driven by the AudioClip");
            kv.Ignore("m_nSndLvlField", "3D attenuation uses Unity AudioSource rolloff");
            kv.Ignore("m_flSndLvlScale", "3D attenuation uses Unity AudioSource rolloff");
        }

        public override void Restart(ParticleSystem s) => s.ResetState(this);

        /// <summary>Updates particle-id slots for <paramref name="s"/> and writes all active slots into <paramref name="into"/>.</summary>
        public void Fill(ParticleSystem s, List<SoundInstance> into)
        {
            into.Clear();
            var st = s.State<SystemState>(this);
            Array.Clear(st.Used, 0, MaxSounds);
            int usedCount = 0;

            if (SoundName.Length > 0 && !s.Disabled && Strength(s) > 0f && s.Particles.Count > 0)
            {
                var b = s.Particles;
                int count = b.Count;
                var ids = b.Floats(Field.ParticleId);
                var pos = b.Vectors(Field.Position);
                bool hasVol = VolumeField != Field.NoneDisabled && (int)VolumeField >= 0 && Fields.IsScalar(VolumeField);
                var volArr = hasVol ? b.TryFloats(VolumeField) : null;
                float cVol = hasVol ? b.ConstantFloats[(int)VolumeField] : 1f;
                bool hasPitch = PitchField != Field.NoneDisabled && (int)PitchField >= 0 && Fields.IsScalar(PitchField);
                var pitchArr = hasPitch ? b.TryFloats(PitchField) : null;
                float cPitch = hasPitch ? b.ConstantFloats[(int)PitchField] : 1f;

                for (int i = 0; i < count; i++)
                {
                    int pid = (int)ids[i];
                    int slot = ClaimSlot(st, pid);
                    if (slot < 0) continue;
                    if (!st.Used[slot]) { st.Used[slot] = true; usedCount++; }
                    float vol = VolumeScale * (hasVol ? (volArr != null ? volArr[i] : cVol) : 1f);
                    float pitch = PitchScale * (hasPitch ? (pitchArr != null ? pitchArr[i] : cPitch) : 1f);
                    into.Add(new SoundInstance
                    {
                        ParticleId = pid,
                        SoundName = SoundName,
                        Position = pos[i],
                        Volume = Math.Max(0f, vol),
                        Pitch = pitch > 0f ? pitch : 1f,
                        SuppressStop = SuppressStopSoundEvent,
                    });
                    if (usedCount == MaxSounds) break;
                }
            }

            if (usedCount < MaxSounds)
            {
                for (int i = 0; i < MaxSounds; i++)
                    if (st.Allocated[i] && !st.Used[i])
                        st.Allocated[i] = false;
            }
        }

        static int ClaimSlot(SystemState st, int particleId)
        {
            int free = -1;
            for (int i = 0; i < MaxSounds; i++)
            {
                if (st.Allocated[i] && st.ParticleIds[i] == particleId) return i;
                if (!st.Allocated[i] && free < 0) free = i;
            }
            if (free >= 0)
            {
                st.Allocated[free] = true;
                st.ParticleIds[free] = particleId;
            }
            return free;
        }
    }
}
