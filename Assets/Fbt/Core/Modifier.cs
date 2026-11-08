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

    /// <summary>Blocks movement, orders and casts; interrupts the current cast.</summary>
    public sealed class StunModifier : Modifier
    {
        public override bool Stuns => true;
    }
}
