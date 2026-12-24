namespace Fbt.Core
{
    /// <summary>
    /// Valencina R, Sezionatura di Elefante: a charge of four unbreakable lunges, each firing a round. Three drive the target
    /// ahead, the last passes through it with a double Tremor Burst and leaves her in the low stance.
    /// </summary>
    public sealed class ValencinaR : ValencinaSeries
    {
        public const string Name = "valencina_r";
        internal override AbilityMimicKind MimicKind => AbilityMimicKind.FlurryCounter;

        public static ValencinaR Of(Unit unit) => unit?.FindAbility<ValencinaR>();

        internal override ValencinaRhythmChain Chain => ValencinaRhythmChain.R;
        internal override ValencinaCue FirstCue => ValencinaCue.Elefante1;
        private protected override bool EndsOnMiss => false;

        internal static void AddTo(Unit unit)
        {
            var kv = HeroData.Ability(Name);
            var r = new ValencinaR();
            r.LoadSeries(kv, Kv1.Block(kv, "AbilityValues"));
            unit.AddAbility(r);
            r.AddStrikes(unit, "valencina_r_2", "valencina_r_3", "valencina_r_4");
        }
    }
}