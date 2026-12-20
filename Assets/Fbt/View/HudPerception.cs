using System;
using System.Collections.Generic;
using Fbt.Core;
using UnityEngine;

namespace Fbt.View
{
    // Stable per-seed perception state shared across every HUD surface without mutating Simulation.
    // Fake Health anchors one shifted HP offset per unit and then tracks real damage/healing normally.
    // Fake Cooldowns anchor one shifted timer per skill and count down normally (re-rolling when cast).
    internal static class HudPerception
    {
        readonly struct CooldownKey : IEquatable<CooldownKey>
        {
            public readonly int UnitId;
            public readonly Type AbilityType;
            public readonly bool IsCharge;

            public CooldownKey(int unitId, Type abilityType, bool isCharge)
            {
                UnitId = unitId;
                AbilityType = abilityType;
                IsCharge = isCharge;
            }

            public bool Equals(CooldownKey other) =>
                UnitId == other.UnitId && AbilityType == other.AbilityType && IsCharge == other.IsCharge;

            public override bool Equals(object obj) => obj is CooldownKey other && Equals(other);
            public override int GetHashCode() => HashCode.Combine(UnitId, AbilityType, IsCharge);
        }

        struct CooldownTrack
        {
            public long AnchorTick;
            public float AnchorRemaining;
            public float LastActual;
            public int RollCount;
        }

        static int healthSeed;
        static readonly Dictionary<int, float> healthOffsets = new Dictionary<int, float>(16);

        static int cooldownSeed;
        static readonly Dictionary<CooldownKey, CooldownTrack> cooldownTracks = new Dictionary<CooldownKey, CooldownTrack>(32);

        static float GetOrCreateHealthOffset(int seed, int poolId, float actual, float maximum)
        {
            if (healthSeed != seed)
            {
                healthSeed = seed;
                healthOffsets.Clear();
            }
            if (healthOffsets.TryGetValue(poolId, out float existing))
                return existing;

            uint h = unchecked((uint)HashCode.Combine(seed, poolId, 0x2F6E2B1));
            float actualFrac = maximum > 0f ? Mathf.Clamp01(actual / maximum) : 1f;
            float fakeFrac = 0.12f + (h % 8400u) / 10000f;
            if (Mathf.Abs(fakeFrac - actualFrac) < 0.22f)
                fakeFrac = Mathf.Clamp(fakeFrac >= 0.54f ? fakeFrac - 0.42f : fakeFrac + 0.42f, 0.10f, 0.96f);
            float offset = (fakeFrac - actualFrac) * maximum;
            healthOffsets[poolId] = offset;
            return offset;
        }

        internal static float? HealthFraction(Simulation sim, Unit viewer, Unit subject)
        {
            var effect = Perception.Find(viewer, PerceptionEffect.Health);
            if (effect == null || subject == null) return null;
            var pool = sim != null ? (sim.HealthPoolUnit(subject) ?? subject) : subject;
            if (!(pool.MaxHealth > 0f) || !pool.IsAlive) return null;
            float offset = GetOrCreateHealthOffset(effect.Seed, pool.Id, pool.Health, pool.MaxHealth);
            return Mathf.Clamp(pool.Health + offset, 1f, pool.MaxHealth) / pool.MaxHealth;
        }

        internal static float Health(Simulation sim, Unit viewer, Unit subject, float maximum, float? lastSeen = null)
        {
            if (subject == null) return 0f;
            var pool = sim != null ? (sim.HealthPoolUnit(subject) ?? subject) : subject;
            float actual = lastSeen ?? pool.Health;
            var effect = Perception.Find(viewer, PerceptionEffect.Health);
            if (effect == null || !(maximum > 0f) || (!lastSeen.HasValue && !pool.IsAlive))
                return actual;
            float offset = GetOrCreateHealthOffset(effect.Seed, pool.Id, actual, maximum);
            return Mathf.Clamp(actual + offset, 1f, maximum);
        }

        static float PickFakeCooldown(int seed, CooldownKey key, int roll, float maximum, bool allowReady)
        {
            uint h = unchecked((uint)HashCode.Combine(seed, key.UnitId, key.AbilityType, key.IsCharge, roll, 0x71D3A4B));
            if (allowReady && (h % 100u) < 30u) return 0f;
            float minCd = Mathf.Min(maximum, Mathf.Max(maximum < 1f ? 0.2f : 1.0f, maximum * 0.22f));
            float t = ((h / 100u) % 10000u) / 9999f;
            return Mathf.Lerp(minCd, maximum, t);
        }

        internal static float Cooldown(Simulation sim, Unit viewer, Unit subject, Ability ability, float maximum, float? charge = null)
        {
            float actual = charge ?? (ability != null ? ability.CooldownRemainingFor(subject) : 0f);
            var effect = Perception.Find(viewer, PerceptionEffect.Cooldowns);
            if (effect == null || maximum <= 0f) return actual;

            if (cooldownSeed != effect.Seed)
            {
                cooldownSeed = effect.Seed;
                cooldownTracks.Clear();
            }

            long tick = sim?.Tick ?? 0L;
            var key = new CooldownKey(subject?.Id ?? 0, ability?.GetType(), charge.HasValue);
            if (!cooldownTracks.TryGetValue(key, out var track))
            {
                track = new CooldownTrack
                {
                    AnchorTick = tick,
                    AnchorRemaining = PickFakeCooldown(effect.Seed, key, 0, maximum, allowReady: true),
                    LastActual = actual,
                    RollCount = 0,
                };
                cooldownTracks[key] = track;
            }
            else
            {
                // When the ability is actually cast (real cooldown jumps up), start a fresh fake countdown.
                if (actual > track.LastActual + 0.25f)
                {
                    track.RollCount++;
                    track.AnchorTick = tick;
                    track.AnchorRemaining = PickFakeCooldown(effect.Seed, key, track.RollCount, maximum, allowReady: false);
                }
                track.LastActual = actual;
                cooldownTracks[key] = track;
            }

            float elapsed = Math.Max(0L, tick - track.AnchorTick) * Simulation.TickDt;
            return Mathf.Max(0f, track.AnchorRemaining - elapsed);
        }

        internal static IPerceptionModifier InventoryEffect(Unit viewer, Unit subject) =>
            viewer != null && viewer.Id == subject?.Id ? Perception.Find(viewer, PerceptionEffect.Inventory) : null;

        internal static ushort ItemCount(Simulation sim, IPerceptionModifier effect, int slot, in ItemSlot item)
        {
            if (effect == null || slot >= ItemCatalog.MainSlotCount || item.IsEmpty) return item.Charges;
            // Give even permanent items a decoy count so they cannot be identified by an absent label.
            uint sample = unchecked((uint)HashCode.Combine(effect.Seed, (sim?.Tick ?? 0L) / Simulation.TickRate, slot));
            int count = 1 + (int)(sample % 9);
            return (ushort)(count == item.Charges ? 1 + count % 9 : count);
        }
    }
}
