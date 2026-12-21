namespace Fbt.Core
{
    /// <summary>
    /// Valencina talent node indices and tuning constants (mapped onto <see cref="TalentCatalog.ValencinaTree"/>).
    /// </summary>
    public static class ValencinaTalents
    {
        /// <summary>White 1 — Casing: a crit of a golden strike puts a round back.</summary>
        public const int Casing = 0;
        /// <summary>White 2 — Cool Head: a lost clash gives Poise.</summary>
        public const int CoolHead = 1;
        public const int CoolHeadPoise = 4;
        /// <summary>White 3 — Red Line: her skill strikes hit harder while full AF burns the eye.</summary>
        public const int RedLine = 2;
        public const float RedLineDamagePct = 12f;
        /// <summary>White 4 — Borrowed Beat: an enemy skill slipped past under Foresight puts a round back.</summary>
        public const int BorrowedBeat = 3;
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
        /// <summary>Yellow 3 — Preda Segnata: the Incision opens faster on the prey of T and slower on everyone else.</summary>
        public const int Preda = 10;
        public const int PredaCuts = 2, PredaOtherCuts = 4;
        /// <summary>Yellow 4 — La Spada di Palermo: golden hits heal, each Tremor Burst of her skills raises their damage for a while.</summary>
        public const int Spada = 11;
        public const float SpadaHealPct = 1.5f, SpadaDamagePct = 8f, SpadaDuration = 4f;
        public const int SpadaMax = 3;

        /// <summary>
        /// Red 1 — Contrappunto: E pressed on an open scale of Q, W, D, F or R makes the next strike of that chain, and a golden
        /// one reads while she strikes. Nothing read = the usual price of E and the end of the series. Her passive evasion is gone.
        /// </summary>
        public const int Contrappunto = 12;
        /// <summary>
        /// Red 2 — Candela: AF is always full outside overheat and a missed press does not touch it but costs more eye; from her
        /// first hit on a hero the eye burns until overheat, in or out of combat.
        /// </summary>
        public const int Candela = 13;

        /// <summary>Eye a missed press costs under Candela, instead of <see cref="ValencinaD.MissEye"/>.</summary>
        public const int CandelaMissEye = 5;
        /// <summary>Candela on the hunt: a won or tied clash with the prey, or a golden hit on it, stops the burning eye this long…</summary>
        public const float CandelaShadeSeconds = 1.5f;
        /// <summary>…adding up to this much. The eye does not come back, it only stops burning.</summary>
        public const float CandelaShadeMax = 3f;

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