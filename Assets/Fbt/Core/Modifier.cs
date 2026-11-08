using System;
using System.Collections.Generic;
using System.IO;

namespace Fbt.Core
{
    public abstract class Modifier
    {
        public Unit Parent { get; internal set; }
        public Unit Caster { get; internal set; }
        /// <summary>Simulated seconds left, on the parent's clock.</summary>
        public float Remaining { get; internal set; }
        public virtual bool Stuns => false;

        /// <summary>Extra snapshot state of the modifier type, written after the common fields.</summary>
        internal virtual void Write(BinaryWriter w) { }
        internal virtual void Read(BinaryReader r) { }
    }

    /// <summary>Blocks movement, orders and casts; interrupts the current cast or dash.</summary>
    public sealed class StunModifier : Modifier
    {
        public override bool Stuns => true;
    }

    public enum ParryKind : byte { None, Deflect, Reflect }

    /// <summary>
    /// Lua CustomDefense (regular slot): blocks attacks of its LVL or lower arriving inside its frontal
    /// arc; a stronger one pierces and breaks it. See <see cref="Simulation.ResolveDefense"/>.
    /// </summary>
    public sealed class DefenseModifier : Modifier
    {
        /// <summary>Combat LVL 1-5 (0 means none; 6 is the unblockable top tier).</summary>
        public int Level { get; internal set; }
        /// <summary>Full arc in degrees around the facing; 360 covers every side.</summary>
        public float Angle { get; internal set; } = 360f;
        public ParryKind Parry { get; internal set; }

        internal override void Write(BinaryWriter w)
        {
            w.Write(Level);
            w.Write(Angle);
            w.Write((byte)Parry);
        }

        internal override void Read(BinaryReader r)
        {
            Level = r.ReadInt32();
            Angle = r.ReadSingle();
            byte parry = r.ReadByte();
            if (Level < 0 || Level > 6 || !(Angle > 0f && Angle <= 360f) || parry > (byte)ParryKind.Reflect)
                throw new InvalidDataException("Bad defense modifier.");
            Parry = (ParryKind)parry;
        }
    }

    // Type ids for snapshots. Ids follow registration order, so server and client
    // (same build) agree. Every modifier type must be registered here.
    public static class ModifierTypes
    {
        static readonly List<Func<Modifier>> factories = new List<Func<Modifier>>();
        static readonly Dictionary<Type, int> ids = new Dictionary<Type, int>();

        static ModifierTypes()
        {
            Register<StunModifier>();
            Register<DefenseModifier>();
        }

        static void Register<T>() where T : Modifier, new()
        {
            ids.Add(typeof(T), factories.Count);
            factories.Add(() => new T());
        }

        internal static int IdOf(Modifier m) =>
            ids.TryGetValue(m.GetType(), out int id)
                ? id
                : throw new InvalidOperationException($"{m.GetType().Name} is not registered in ModifierTypes.");

        internal static Modifier Create(int id) =>
            id >= 0 && id < factories.Count ? factories[id]() : throw new InvalidDataException($"Bad modifier type {id}.");
    }
}
