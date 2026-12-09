namespace Fbt.Core
{
    /// <summary>
    /// Hei D (Passive): conceals Hei's health bar from enemies, replacing it with a mystery '?' indicator
    /// while remaining fully visible to Hei and allies.
    /// </summary>
    public sealed class HeiD : Ability, IPassiveStatsAbility
    {
        public const string Name = "hei_d";

        public override bool IsPassive => true;

        public static HeiD FromData()
        {
            HeroData.Ability(Name);
            return new HeiD();
        }

        public static HeiD Of(Unit unit) => unit?.FindAbility<HeiD>();

        public bool HidesHealthFromEnemies(Unit owner) => owner != null && !owner.ArePassivesDisabled;

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target) { }
    }
}
