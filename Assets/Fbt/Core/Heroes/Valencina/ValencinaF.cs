namespace Fbt.Core
{
    /// <summary>
    /// Valencina F, I'll Gladly Blast a Hole Through You: a long thrust that stops in the first enemy and shoots, a second
    /// one and a heavy saber pass. The series goes on even when the first thrust met nobody.
    /// </summary>
    public sealed class ValencinaF : ValencinaSeries
    {
        public const string Name = "valencina_f";

        public static ValencinaF Of(Unit unit) => unit?.FindAbility<ValencinaF>();

        internal override ValencinaRhythmChain Chain => ValencinaRhythmChain.F;
        internal override ValencinaCue FirstCue => ValencinaCue.Blast1;
        private protected override bool EndsOnMiss => false;

        internal static void AddTo(Unit unit)
        {
            var kv = HeroData.Ability(Name);
            var f = new ValencinaF();
            f.LoadSeries(kv, Kv1.Block(kv, "AbilityValues"));
            unit.AddAbility(f);
            f.AddStrikes(unit, "valencina_f_recast", "valencina_f_finish");
        }
    }
}