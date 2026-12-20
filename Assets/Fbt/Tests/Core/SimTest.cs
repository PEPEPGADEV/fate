using System.IO;
using NUnit.Framework;

namespace Fbt.Core.Tests
{
    /// <summary>Shared simulation test helpers (snapshot round-trip, stepping, ability slot lookup).</summary>
    public static class SimTest
    {
        public static byte[] Snapshot(Simulation sim)
        {
            using var ms = new MemoryStream();
            using (var w = new BinaryWriter(ms)) sim.WriteState(w);
            return ms.ToArray();
        }

        public static void Restore(Simulation sim, byte[] data)
        {
            using var ms = new MemoryStream(data);
            using var r = new BinaryReader(ms);
            sim.ReadState(r);
        }

        public static Simulation RoundTrip(Simulation source, bool isAuthority = false)
        {
            var bytes = Snapshot(source);
            var mirror = new Simulation(isAuthority: isAuthority, nav: source.Nav);
            Restore(mirror, bytes);
            CollectionAssert.AreEqual(bytes, Snapshot(mirror), "Snapshot round-trip bytes differed.");
            return mirror;
        }

        public static void StepSeconds(Simulation sim, float seconds)
        {
            int ticks = TestTime.Ticks(seconds);
            for (int i = 0; i < ticks; i++) sim.Step();
        }

        public static int AbilityIndex<T>(Unit unit) where T : Ability
        {
            if (unit != null)
            {
                for (int i = 0; i < unit.Abilities.Count; i++)
                    if (unit.Abilities[i] is T)
                        return i;
            }
            Assert.Fail($"Unit {unit?.Loadout ?? "<null>"} has no {typeof(T).Name} ability.");
            return -1;
        }
    }

    /// <summary>Minimal pure teleport-lock debuff for unit tests without stun/action-block side effects.</summary>
    internal sealed class TestTeleportLockModifier : Modifier
    {
        public override bool DisablesTeleport => true;
        public override bool CanDispel(bool strong, bool buffs, bool debuffs) => debuffs;
    }

    /// <summary>Minimal pure undispellable stun for unit tests without move-speed override side effects.</summary>
    internal sealed class TestUndispellableStunModifier : Modifier
    {
        public override bool Stuns => true;
        public override bool CanDispel(bool strong, bool buffs, bool debuffs) => false;
    }
}
