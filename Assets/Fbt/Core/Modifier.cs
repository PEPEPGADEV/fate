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
    }

    /// <summary>Blocks movement, orders and casts; interrupts the current cast or dash.</summary>
    public sealed class StunModifier : Modifier
    {
        public override bool Stuns => true;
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
