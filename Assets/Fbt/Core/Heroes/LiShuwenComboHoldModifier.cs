using System.IO;

namespace Fbt.Core
{
    /// <summary>
    /// Unpurgable combo stun-hold pinning the victim in place during <see cref="LiShuwenCombo"/>
    /// until the Sumi-E calligraphy freeze-frame finishes or the victim is killed.
    /// </summary>
    public sealed class LiShuwenComboHoldModifier : Modifier
    {
        public int SourceUnitId { get; internal set; } = -1;

        public override bool Stuns => true;
        public override bool BlocksActions => true;
        public override bool Anchors => true;
        public override float MoveSpeedAbsolute => 0f;
        internal override int DamageRecapAbilityIndex(Unit caster) =>
            caster != null && caster.FindAbility<LiShuwenCombo>() is Ability ab ? caster.abilities.IndexOf(ab) : -1;

        public static LiShuwenComboHoldModifier Of(Unit target, int sourceUnitId = -1)
        {
            if (target == null) return null;
            for (int i = 0; i < target.modifiers.Count; i++)
            {
                if (target.modifiers[i] is LiShuwenComboHoldModifier h
                    && (sourceUnitId < 0 || h.SourceUnitId == sourceUnitId))
                    return h;
            }
            return null;
        }

        internal override void Write(BinaryWriter w) => w.Write(SourceUnitId);

        internal override void Read(BinaryReader r)
        {
            SourceUnitId = r.ReadInt32();
            if (SourceUnitId < -1) throw new InvalidDataException("Bad LiShuwenComboHoldModifier.");
        }
    }
}
