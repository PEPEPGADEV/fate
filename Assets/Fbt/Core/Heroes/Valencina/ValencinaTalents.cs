namespace Fbt.Core
{
    /// <summary>
    /// Valencina talent node indices and tuning constants (mapped onto <see cref="TalentCatalog.ValencinaTree"/>).
    /// </summary>
    public static class ValencinaTalents
    {
        /// <summary>White 1 — Incendiary: a crit of a golden strike sets more Burn.</summary>
        public const int Incendiary = 0;
        public const int IncendiaryBurn = 2;
        /// <summary>White 2 — Cool Head: a lost clash gives Poise.</summary>
        public const int CoolHead = 1;
        public const int CoolHeadPoise = 4;
        /// <summary>White 3 — Red Line: her skill strikes hit harder while full AF burns the eye.</summary>
        public const int RedLine = 2;
        public const float RedLineDamagePct = 12f;
        /// <summary>White 4 — Borrowed Beat: every read of E gives more AF.</summary>
        public const int BorrowedBeat = 3;
        public const int BorrowedBeatFuture = 2;
        /// <summary>White 5 — In Step: a golden strike speeds up her walk.</summary>
        public const int InStep = 4;
        public const float InStepSpeed = 60f, InStepDuration = 1.5f;
        /// <summary>White 6 — No Bow: D or R finished on the beat leaves no low stance.</summary>
        public const int NoBow = 5;
        /// <summary>White 7 — Duelist: after a won clash her first golden hit on that enemy is a crit for sure.</summary>
        public const int Duelist = 6;
        public const float DuelistDuration = 3f;
        /// <summary>White 8 — Deep Cut: a torn Incision leaves Burn.</summary>
        public const int DeepCut = 7;
        public const int DeepCutBurn = 2;

        /// <summary>
        /// Yellow 1 — Contrattempo: after three golden presses in a row the next needle runs backwards and its zone comes late;
        /// a golden strike from it hits twice.
        /// </summary>
        public const int Contrattempo = 8;
        public const int ContrattempoStreak = 3;
        /// <summary>Scale second its zone opens at, the same for every chain: later than any ordinary one, so the learnt rhythm is off.</summary>
        public const float ContrattempoZoneStart = 0.43f;
        public const float ContrattempoDamagePct = 50f;
        /// <summary>Yellow 2 — Fuoco a Volonta: every so many golden strikes that hit a hero empower her next basic attack like a read of E.</summary>
        public const int Fuoco = 9;
        public const int FuocoHits = 4;
        /// <summary>Yellow 3 — Preda Segnata: the Incision opens with fewer cuts, on everyone.</summary>
        public const int Preda = 10;
        public const int PredaCuts = 2;
        /// <summary>Yellow 4 — La Spada di Palermo: golden hits heal, each Tremor Burst of her skills raises their damage for a while.</summary>
        public const int Spada = 11;
        public const float SpadaHealPct = 1.5f, SpadaDamagePct = 8f, SpadaDuration = 4f;
        public const int SpadaMax = 3;

        /// <summary>
        /// Red 1 — Contrappunto: E pressed on an open scale of Q, W, D, F or R makes the next strike of that chain, and a golden
        /// one reads until that strike ends; anything the strike clashes with counts as read, and so does a clash her chain won or
        /// tied just before. Nothing read = the usual price of E and the end of the series.
        /// </summary>
        public const int Contrappunto = 12;
        /// <summary>
        /// Red 2 — Candela: AF is always full outside overheat and a missed press does not touch it but costs more eye; from her
        /// first hit on a hero the eye burns slowly until overheat, in or out of combat. The golden zones stay in overheat:
        /// a press on the beat is golden there too, one outside it is an ordinary strike without a price.
        /// </summary>
        public const int Candela = 13;

        /// <summary>Eye a missed press costs under Candela, instead of <see cref="ValencinaD.MissEye"/>.</summary>
        public const int CandelaMissEye = 5;
        /// <summary>Seconds per eye the candle burns, instead of <see cref="ValencinaD.PeakEyeInterval"/>: her AF is always full, so at the usual pace she would live in overheat.</summary>
        public const float CandelaEyeInterval = 2f;

        /// <summary>Contrappunto: a clash her chain strike won or tied counts as a read for an E pressed this soon after.</summary>
        public const float ContrappuntoCreditSeconds = 2f;

        public static bool Has(Unit unit, int index) =>
            unit != null && unit.Loadout == Loadouts.Valencina && unit.HasTalent(index);

        public static bool HasContrappunto(Unit unit) => Has(unit, Contrappunto);
        public static bool HasCandela(Unit unit) => Has(unit, Candela);

        internal static void OnTalentsChanged(Simulation sim, Unit hero, int unlockedNodeIndex)
        {
            if (sim == null || hero == null || hero.Loadout != Loadouts.Valencina) return;
            if (!(ValencinaD.Of(hero) is ValencinaD d)) return;
            d.SyncCandle(hero);
            d.DropLostTalents(hero);
        }
    }
}