using System;

namespace Fbt.Core
{
    // Abilities a unit spawns with, by key. The key travels in snapshots so a client builds the same unit.
    public static class Loadouts
    {
        /// <summary>Prototype hero for the network test: Q = LinearDash.</summary>
        public const string Proto = "proto";
        /// <summary>Ikki; needs <see cref="HeroData"/> loaded with ikki.kv and ikki_abilities.kv.</summary>
        public const string Ikki = "ikki";
        /// <summary>Ikki's entry in ikki.kv.</summary>
        public const string IkkiHero = "npc_dota_hero_juggernaut_template";

        public const string Zenitsu = "zenitsu";
        public const string ZenitsuHero = "npc_dota_hero_zuus_template";

        public const string Vespa = "vespa";
        public const string VespaHero = "npc_dota_hero_vespa_template";

        public const string LiShuwen = "li_shuwen";
        public const string LiShuwenHero = "npc_dota_hero_li_shuwen_template";

        public const string LeiHeng = "lei_heng";
        public const string LeiHengHero = "npc_dota_hero_lei_heng_template";

        public const string MetalBat = "metal_bat";
        public const string MetalBatHero = "npc_dota_hero_metal_bat_template";

        /// <summary>Hei (BK-201): Black Reaper playable Servant.</summary>
        public const string Hei = "hei";
        public const string HeiHero = "npc_dota_hero_hei_template";

        public const string Billy = "billy";
        public const string BillyHero = "npc_dota_hero_billy_template";

        public const string Ricardo = "ricardo";
        public const string RicardoHero = "npc_dota_hero_ricardo";

        /// <summary>Bruno Bucciarati (JoJo Part 5) &amp; Sticky Fingers Stand unit.</summary>
        public const string Bruno = "bruno";
        public const string BrunoHero = "npc_dota_hero_bruno_template";
        public const string BrunoStand = "bruno_stand";

        /// <summary>Kishibe Rohan (JoJo Part 4) &amp; Heaven's Door Stand unit.</summary>
        public const string Rohan = "rohan";
        public const string RohanHero = "npc_dota_hero_rohan";
        public const string RohanStand = "rohan_stand";

        /// <summary>Tohno Shiki (Tsukihime): playable hero with three runtime form models (no personal relic; evolution-driven talent tree).</summary>
        public const string TohnoShiki = "tohno_shiki";
        public const string TohnoShikiHero = "npc_dota_hero_tohno_shiki_template";

        public const string Valencina = "valencina";
        public const string ValencinaHero = "npc_dota_hero_valencina_template";

        /// <summary>Yoshikage Kira (JoJo Part 4): playable hero with Killer Queen Stand and Sheer Heart Attack summon.</summary>
        public const string Kira = "kira";
        public const string KiraHero = "npc_dota_hero_kira_template";
        public const string KiraStand = "kira_stand";
        public const string SheerHeartAttack = "sheer_heart_attack";

        /// <summary>Okada Izo (Fate/Balance): Hitokiri of Tosa playable Assassin with Manslayer clone-empowered Shimatsuken.</summary>
        public const string Okada = "okada";
        public const string OkadaHero = "npc_dota_hero_okada_template";

        /// <summary>Ryougi Shiki (Kara no Kyoukai): sandbox-only knife assassin (ricochets, knife-reset dash, backhop throw, falling knife, aerial vault).</summary>
        public const string RyougiShiki = "ryougi_shiki";
        public const string RyougiShikiHero = "npc_dota_hero_ryougi_shiki_template";
        /// <summary>Lancelot (Berserker, Fate/Zero): turns street props and the weapons of caught enemies into his own.</summary>
        public const string Lancelot = "lancelot";
        public const string LancelotHero = "npc_dota_hero_lancelot_template";


        public const string Kiritsugu = "kiritsugu";
        public const string Rin = "rin";
        public const string Ilyasviel = "ilyasviel";
        public const string Len = "len";
        public const string Shiro = "shiro";
        public const string DarkSakura = "dark_sakura";
        public const string HeraclesSummon = "heracles_summon";
        public const string HeroDecoy = "hero_decoy";
        public const string WardObserver = "ward_observer";
        public const string WardSentry = "ward_sentry";
        public const string StrashilkaMine = "strashilka_mine";
        public const string StrashilkaHunter = "strashilka_hunter";
        public const string Squash = "squash";
        public const string HitogamiRat = "hitogami_rat";
        public const string Pepsiman = "pepsiman";
        public const string PepsiVending = "pepsi_vending";
        public const string ColaVending = "cola_vending";
        public const string BigPepsiCanVehicle = "big_pepsi_can_vehicle";

        public static readonly System.Collections.Generic.IReadOnlyList<string> PlayableHeroes = new[] { Ikki, Zenitsu, Vespa, LiShuwen, LeiHeng, MetalBat, Billy, Ricardo, Hei, Bruno, Rohan, Valencina, TohnoShiki, Kira, Okada };
        public static readonly System.Collections.Generic.IReadOnlyList<string> SandboxHeroes = new[] { Ikki, Zenitsu, Vespa, LiShuwen, LeiHeng, MetalBat, Billy, Ricardo, Hei, Bruno, Rohan, Valencina, TohnoShiki, Kira, Okada, RyougiShiki, Lancelot };
        public static readonly System.Collections.Generic.IReadOnlyList<string> PlayableMasters = new[] { Kiritsugu, Rin, Ilyasviel, Len, Shiro, DarkSakura };

        public static bool IsSandboxOnly(string loadout) => loadout == RyougiShiki || loadout == Lancelot;

        public static bool IsMaster(string loadout) =>
            loadout == Kiritsugu || loadout == Rin || loadout == Ilyasviel || loadout == Len || loadout == Shiro || loadout == DarkSakura;

        public static bool IsKnownLoadout(string loadout) =>
            HeroKey(loadout) != null || IsMaster(loadout)
            || loadout == Proto || loadout == HeraclesSummon || loadout == HeroDecoy
            || loadout == BrunoStand || loadout == RohanStand || loadout == KiraStand || loadout == SheerHeartAttack
            || loadout == WardObserver || loadout == WardSentry
            || loadout == StrashilkaMine || loadout == StrashilkaHunter || loadout == Squash || loadout == HitogamiRat
            || loadout == Pepsiman || loadout == PepsiVending || loadout == ColaVending
            || loadout == BigPepsiCanVehicle;

        internal const byte WireIdEmpty = 0;
        internal const byte WireIdCustomString = 255;

        internal static byte WireIdOf(string loadout)
        {
            if (string.IsNullOrEmpty(loadout)) return WireIdEmpty;
            return loadout switch
            {
                Proto => 1,
                Ikki => 2,
                Zenitsu => 3,
                Vespa => 4,
                LiShuwen => 5,
                LeiHeng => 6,
                MetalBat => 7,
                Hei => 8,
                Billy => 9,
                Ricardo => 10,
                Bruno => 11,
                BrunoStand => 12,
                Rohan => 13,
                RohanStand => 14,
                TohnoShiki => 15,
                Valencina => 16,
                Kiritsugu => 17,
                Rin => 18,
                Ilyasviel => 19,
                Len => 20,
                Shiro => 21,
                HeraclesSummon => 22,
                HeroDecoy => 23,
                WardObserver => 24,
                WardSentry => 25,
                StrashilkaMine => 26,
                StrashilkaHunter => 27,
                Squash => 28,
                HitogamiRat => 29,
                Kira => 30,
                KiraStand => 31,
                SheerHeartAttack => 32,
                Okada => 33,
                DarkSakura => 34,
                RyougiShiki => 35,
                Lancelot => 36,
                _ => WireIdCustomString,
            };
        }

        internal static string FromWireId(byte id) => id switch
        {
            WireIdEmpty => "",
            1 => Proto,
            2 => Ikki,
            3 => Zenitsu,
            4 => Vespa,
            5 => LiShuwen,
            6 => LeiHeng,
            7 => MetalBat,
            8 => Hei,
            9 => Billy,
            10 => Ricardo,
            11 => Bruno,
            12 => BrunoStand,
            13 => Rohan,
            14 => RohanStand,
            15 => TohnoShiki,
            16 => Valencina,
            17 => Kiritsugu,
            18 => Rin,
            19 => Ilyasviel,
            20 => Len,
            21 => Shiro,
            22 => HeraclesSummon,
            23 => HeroDecoy,
            24 => WardObserver,
            25 => WardSentry,
            26 => StrashilkaMine,
            27 => StrashilkaHunter,
            28 => Squash,
            29 => HitogamiRat,
            30 => Kira,
            31 => KiraStand,
            32 => SheerHeartAttack,
            33 => Okada,
            34 => DarkSakura,
            35 => RyougiShiki,
            36 => Lancelot,
            _ => null,
        };

        public static string HeroKey(string loadout) => loadout switch
        {
            Ikki => IkkiHero,
            Zenitsu => ZenitsuHero,
            Vespa => VespaHero,
            LiShuwen => LiShuwenHero,
            LeiHeng => LeiHengHero,
            MetalBat => MetalBatHero,
            Hei => HeiHero,
            Billy => BillyHero,
            Ricardo => RicardoHero,
            Bruno => BrunoHero,
            Rohan => RohanHero,
            TohnoShiki => TohnoShikiHero,
            Valencina => ValencinaHero,
            Kira => KiraHero,
            Okada => OkadaHero,
            RyougiShiki => RyougiShikiHero,
            Lancelot => LancelotHero,
            _ => null,
        };

        /// <summary>Approximate standing head-center height above ground (game units, 100 = 1 m) matched to animated unit rigs.</summary>
        public static float HeadHeight(string loadout) => loadout switch
        {
            Ikki => 181f,
            Zenitsu => 120f,
            Vespa => 196f,
            LiShuwen => 188f,
            LeiHeng => 202f,
            MetalBat => 190f,
            Billy => 161f,
            Ricardo => 198f,
            Hei => 185f,
            Bruno => 186f,
            BrunoStand => 194f,
            Rohan => 184f,
            RohanStand => 168f,
            TohnoShiki => 184f,
            Kira => 184f,
            KiraStand => 192f,
            SheerHeartAttack => 65f,
            Okada => 182f,
            RyougiShiki => 184f,
            Lancelot => 190f,
            Kiritsugu => 180f,
            Rin => 179f,
            Ilyasviel => 153f,
            Len => 148f,
            Shiro => 168f,
            DarkSakura => 173f,
            _ => 175f,
        };

        /// <summary>
        /// Animated pose-aware head center offset (forward lean along <see cref="Unit.Facing"/> and height above feet,
        /// in game units) matched to each rig's real idle/walk/combat animations.
        /// </summary>
        public static void HeadOffset(Simulation sim, Unit unit, out float forwardOffset, out float headHeight)
        {
            if (unit == null)
            {
                forwardOffset = 0f;
                headHeight = 175f;
                return;
            }
            bool moving = unit.MoveTarget.HasValue && unit.Dash == null && unit.Casting == null;
            switch (unit.Loadout)
            {
                case Ikki:
                    forwardOffset = moving ? 35f : -6f;
                    headHeight = moving ? 154f : 181f;
                    return;
                case Zenitsu:
                    forwardOffset = moving ? 40f : 24f;
                    headHeight = moving ? 121f : 120f;
                    return;
                case Vespa:
                    if (moving)
                    {
                        bool fast = unit.CurrentMoveSpeed >= 500f;
                        forwardOffset = fast ? 60f : 44f;
                        headHeight = fast ? 154f : 163f;
                    }
                    else if (IsVespaCombatCrouch(sim, unit))
                    {
                        forwardOffset = -16f;
                        headHeight = 148f;
                    }
                    else
                    {
                        forwardOffset = -8f;
                        headHeight = 196f;
                    }
                    return;
                case LiShuwen:
                    forwardOffset = moving ? 26f : -8f;
                    headHeight = moving ? 174f : 188f;
                    return;
                case LeiHeng:
                    if (moving && unit.CurrentMoveSpeed >= 420f)
                    {
                        forwardOffset = 40f;
                        headHeight = 179f;
                    }
                    else
                    {
                        forwardOffset = moving ? 2f : -6f;
                        headHeight = 202f;
                    }
                    return;
                case MetalBat:
                    forwardOffset = moving ? 50f : -10f;
                    headHeight = moving ? 172f : 190f;
                    return;
                case Billy:
                    forwardOffset = moving ? 3f : -2f;
                    headHeight = 161f;
                    return;
                case Kiritsugu:
                    forwardOffset = moving ? 52f : -2f;
                    headHeight = moving ? 141f : 180f;
                    return;
                case Rin:
                    forwardOffset = -2f;
                    headHeight = 179f;
                    return;
                case Ilyasviel:
                    forwardOffset = -6f;
                    headHeight = 153f;
                    return;
                case Len:
                    forwardOffset = 4f;
                    headHeight = 148f;
                    return;
                case Shiro:
                    forwardOffset = 12f;
                    headHeight = 168f;
                    return;
                default:
                    forwardOffset = 0f;
                    headHeight = HeadHeight(unit.Loadout);
                    return;
            }
        }

        static bool IsVespaCombatCrouch(Simulation sim, Unit unit)
        {
            if (sim == null || unit == null) return false;
            if (unit.Casting != null || unit.Dash != null) return true;
            var t = VespaT.Of(unit);
            if (t != null && t.State != VespaHarpoonState.InHand) return true;
            var f = VespaF.Of(unit);
            if (f != null && (f.BuffActive || f.FlurryActive)) return true;
            var vc = VespaCombo.Of(unit);
            if (vc != null && vc.Active) return true;
            var vg = VespaGuard.Of(unit);
            if (vg != null && vg.StanceActive) return true;
            var vhd = VespaHwandoD.Of(unit);
            if (vhd != null && vhd.SpinActive) return true;
            var w = VespaW.Of(unit);
            if (w != null && w.FlurryActive) return true;
            long last = Math.Max(
                Math.Max(unit.LastDamagedTick, unit.LastAttackTick),
                Math.Max(Math.Max(unit.LastCastTick, unit.LastExecuteTick), Math.Max(unit.LastDashEndTick, unit.LastParriedTick)));
            if (w != null && w.LastPokeHitTick > last) last = w.LastPokeHitTick;
            if (w != null && w.LastSlashTick > last) last = w.LastSlashTick;
            var d = VespaD.Of(unit);
            if (d != null && d.LastBurstTick > last) last = d.LastBurstTick;
            return last >= 0 && sim.Tick - last <= Simulation.TickRate * 4;
        }

        static readonly int[] NoSlots = new int[0];
        static readonly int[] ProtoSlots = { 0 };
        // Q W E D F R T G (Dota layout); hidden recasts keep their existing ability indexes.
        static readonly int[] IkkiSlots = { 0, 1, 2, 9, 4, 5, 10, 12 };
        // New skills are appended to preserve existing input indexes.
        static readonly int[] ZenitsuSlots = { 0, 2, 3, 1, 4, 7, 8, 9 };
        // Q(0), W(2), E(3), D(5), F(8), R(6), T(10), G(9); hidden recasts at 1, 4, 7, 11, 12.
        static readonly int[] VespaSlots = { 0, 2, 3, 5, 8, 6, 10, 9 };
        // Q(0), W(1), E(2), D(5), F(4), R(3), T(7), G(8); hidden Q recast at 6.
        static readonly int[] LiShuwenSlots = { 0, 1, 2, 5, 4, 3, 7, 8 };
        // Q(0), W(2), E(5), D(4), F(7), R(6), T(9), G(8); hidden recasts at 1 (Q2) and 3 (W2).
        static readonly int[] LeiHengSlots = { 0, 2, 5, 4, 7, 6, 9, 8 };
        // Q(0), W(1), E(2), D(3), F(4), R(5), T(7), G(6); active forms at 8 (D Heavy Ball) and 9 (T Catch).
        static readonly int[] MetalBatSlots = { 0, 1, 2, 3, 4, 5, 7, 6 };
        // Q(0), W(1), E(2), D(3) passive, F(6), R(5), T(7), G(8); hidden Q recast at 4.
        static readonly int[] HeiSlots = { 0, 1, 2, 3, 6, 5, 7, 8 };
        // Q(0), W(1), E(2), D(3), F(4), R(5), T(6), G(7); hidden G shot trigger at 8 (cast from Q).
        static readonly int[] BillySlots = { 0, 1, 2, 3, 4, 5, 6, 7 };
        // Q(0), W(1), E(2), D(3), F(4), R(5), T(6), G(7); hidden T2 form at 8 (active form of T).
        static readonly int[] RicardoSlots = { 0, 1, 2, 3, 4, 5, 6, 7 };
        // Bruno Bucciarati: Q(6 = Zipper Arm, overridden by 3 ExitQ / 9 RideKick), W(7 = Zipper Glide, overridden by 4 ExitW / 8 Recast / 10 RideReverse), E(15 = Zipper Split / 16 = Unzip, overridden by 5 ExitE), D(13 = Stand Barrier), F(0 = Open Zipper), R(14 = Ari Rush), T(11 = Zipper Slam / 12 = Arrivederci at 3 stacks), G(2 = Passione Gang Beatdown); hidden Stand controller at 1.
        static readonly int[] BrunoSlots = { 6, 7, 15, 13, 0, 14, 11, 2 };
        // Q (6) automatically switches to melee (7). Keep existing ability indices stable.
        static readonly int[] RohanSlots = { 6, 5, 1, 0, 3, 2, 4, 11 };
        // Tohno Shiki: Q(0), W(1), E(2), D(3 = stance swap; SatsujinkiF in TrueTohno),
        // F(10 = Mystic Eyes in base stances, TrueTohno, and Satsujinki Nanaya stance; SatsujinkiF in Satsujinki Tohno stance; NanayaF in PureNanaya),
        // R(4 = 17·Split), T(19 = TrueTohnoT, hidden outside TrueTohno/Satsujinki), G(17 = TrueTohnoCombo / PureNanayaCombo by evolution & Satsujinki stance, hidden before evolution);
        // hidden abilities at 5 (SatsujinkiF), 6 (NanayaQ), 7 (NanayaW), 8 (NanayaE), 9 (NanayaR), 11 (NanayaCombo),
        // 12 (NanayaF), 13 (F-Q), 14 (F-W), 15 (Q2 after W), 16 (E2 after W), 18 (PureNanayaCombo).
        static readonly int[] TohnoShikiSlots = { 0, 1, 2, 3, 10, 4, 19, 17 };
        // Q(0), W(4), E(3), D(2), F(6), R(9), no T, G(13); hidden recasts at 1 (Q2), 5 (W2), 7-8 (F2, F3), 10-12 (R2-R4), 14-17 (G2-G5).
        static readonly int[] ValencinaSlots = { 0, 4, 3, 2, 6, 9, -1, 13 };
        // Q(1), W(2), E(3), D(4), F(5), R(6), T(7), G(8); hidden KiraStandController at 0.
        static readonly int[] KiraSlots = { 1, 2, 3, 4, 5, 6, 7, 8 };
        // Q(0), W(1), E(2), D(3), F(4), R(7 = Shimatsuken Mimicry), T(5 = OkadaR Flurry), G(6).
        static readonly int[] OkadaSlots = { 0, 1, 2, 3, 4, 7, 5, 6 };
        // Q(0), W(1), E(2), D(3), F(-1), R(4), T(5), G(-1).
        static readonly int[] RyougiShikiSlots = { 0, 1, 2, 3, -1, 4, 5, -1 };
        // Q(0), W(1), E(2), D(3), F(46), R(4), T(39). Weapon forms cast through their slots: 5 club Q, 6 club E, 7+ trophy moves, 40+ guns; G(32), 33+ the buttons of its form.
        static readonly int[] LancelotSlots = { 0, 1, 2, 3, 46, 4, 39, 32 };
        // Q W E D F [skip R] + passive Provision & ManaRestore.
        static readonly int[] MasterSlots = { 0, 1, 2, 3, 4, -1, 5, 6 };
        // Q W E D F R(HeraclesCharge, unlocked by Master Upgrade) T(Provision) G(ManaRestore).
        static readonly int[] IlyasvielSlots = { 0, 1, 2, 3, 4, 8, 5, 6 };
        // Q W E D F R(DarkSakuraCorruption) T(Provision) G(ManaRestore).
        static readonly int[] DarkSakuraSlots = { 0, 1, 2, 3, 4, 8, 5, 6 };
        // Q W E D F R(LenSleepOrb / LenSnowstorm, unlocked by Master Upgrade) T(Provision) G(ManaRestore).
        static readonly int[] LenSlots = { 0, 1, 2, 3, 4, 10, 5, 6 };
        // Q W E D F R(Provision/Projection) [skip T] G(ManaRestore).
        static readonly int[] ShiroSlots = { 0, 1, 2, 3, 4, 5, -1, 6 };
        // Q(Detonate), W(Shrink), E(Grow).
        static readonly int[] BigPepsiCanSlots = { 0, 1, 2 };

        /// <summary>Ability index behind each key slot, or -1 for an empty slot.</summary>
        public static System.Collections.Generic.IReadOnlyList<int> Slots(string loadout) => loadout switch
        {
            Proto => ProtoSlots,
            Ikki => IkkiSlots,
            Zenitsu => ZenitsuSlots,
            Vespa => VespaSlots,
            LiShuwen => LiShuwenSlots,
            LeiHeng => LeiHengSlots,
            Valencina => ValencinaSlots,
            MetalBat => MetalBatSlots,
            Hei => HeiSlots,
            Billy => BillySlots,
            Ricardo => RicardoSlots,
            Bruno => BrunoSlots,
            Rohan => RohanSlots,
            Kira => KiraSlots,
            Okada => OkadaSlots,
            RyougiShiki => RyougiShikiSlots,
            Lancelot => LancelotSlots,
            TohnoShiki => TohnoShikiSlots,
            Kiritsugu or Rin => MasterSlots,
            DarkSakura => DarkSakuraSlots,
            Ilyasviel => IlyasvielSlots,
            Len => LenSlots,
            Shiro => ShiroSlots,
            BigPepsiCanVehicle => BigPepsiCanSlots,
            _ => NoSlots,
        };

        internal static void Apply(Unit unit)
        {
            string key = HeroKey(unit.Loadout);
            if (key != null)
            {
                var hero = HeroData.Hero(key);
                unit.BaseStrength = Kv1.Float(hero, "AttributeBaseStrength", 0f);
                unit.BaseAgility = Kv1.Float(hero, "AttributeBaseAgility");
                unit.BaseIntelligence = Kv1.Float(hero, "AttributeBaseIntelligence", 0f);
                unit.MagicResistance = Kv1.Float(hero, "MagicalResistance", 0f) / 100f;
                unit.TurnRate = Kv1.Float(hero, "MovementTurnRate", unit.TurnRate);
                unit.HullRadius = Math.Max(1f, Kv1.Float(hero, "HullRadius", Simulation.HullRadius));
            }

            switch (unit.Loadout)
            {
                case null:
                    return;
                case Proto:
                    unit.AddAbility(new LinearDash { Cooldown = 2f });
                    return;
                case Ikki:
                    unit.AddAbility(IkkiQ.FromData());
                    unit.AddAbility(IkkiW.FromData());
                    // Slot 2 is E; its recast lives in slot 3 and is cast through E's slot (IkkiE.ActiveForm).
                    var e = unit.AddAbility(IkkiE.FromData());
                    e.Recast = unit.AddAbility(IkkiEE.FromData());
                    e.Recast.Marker = e;
                    e.Recast.CastFrom = e;
                    // Slot 4 is F (Combat Boost).
                    unit.AddAbility(IkkiF.FromData());
                    var book = unit.AddAbility(new IkkiR());
                    book.Dashes = new[]
                    {
                        unit.AddAbility(IkkiBookDash.FromData(IkkiBookDash.Q)),
                        unit.AddAbility(IkkiBookDash.FromData(IkkiBookDash.W)),
                        unit.AddAbility(IkkiBookDash.FromData(IkkiBookDash.E)),
                    };
                    for (int i = 0; i < book.Dashes.Length; i++) book.Dashes[i].CastFrom = unit.Abilities[i];
                    unit.AddAbility(IkkiD.FromData());
                    unit.AddAbility(IkkiT.FromData());
                    var boost = (IkkiF)unit.Abilities[4];
                    boost.Dash = unit.AddAbility(IkkiFF.FromData());
                    boost.Dash.CastFrom = boost;
                    unit.AddAbility(IkkiCombo.FromData());
                    return;
                case Zenitsu:
                    unit.AddAbility(ZenitsuQ.FromData());
                    unit.AddAbility(ZenitsuD.FromData());
                    unit.AddAbility(ZenitsuW.FromData());
                    unit.AddAbility(ZenitsuE.FromData());
                    var godspeed = unit.AddAbility(ZenitsuF.FromData());
                    godspeed.RouteQ = unit.AddAbility(new ZenitsuRouteOrder(godspeed, false));
                    godspeed.RouteW = unit.AddAbility(new ZenitsuRouteOrder(godspeed, true));
                    godspeed.RouteQ.CastFrom = unit.Abilities[0];
                    godspeed.RouteW.CastFrom = unit.Abilities[2];
                    unit.AddAbility(ZenitsuR.FromData());
                    unit.AddAbility(ZenitsuT.FromData());
                    var combo = unit.AddAbility(ZenitsuCombo.FromData());
                    combo.DashAbility = unit.AddAbility(new ZenitsuComboDash(combo));
                    combo.DashAbility.CastFrom = unit.Abilities[0];
                    return;
                case Vespa:
                    var vq = unit.AddAbility(VespaQ.FromData());
                    vq.Recast = unit.AddAbility(VespaQRecast.FromData());
                    vq.Recast.Primary = vq;
                    vq.Recast.CastFrom = vq;
                    unit.AddAbility(VespaW.FromData());
                    var ve = unit.AddAbility(VespaE.FromData());
                    ve.Stinger = unit.AddAbility(VespaEStinger.FromData());
                    ve.Stinger.Primary = ve;
                    ve.Stinger.CastFrom = ve;
                    var vd = unit.AddAbility(VespaD.FromData());
                    var vt = unit.AddAbility(VespaT.FromData());
                    vt.ReturnAbility = unit.AddAbility(VespaTReturn.FromData());
                    vt.ReturnAbility.Primary = vt;
                    vt.ReturnAbility.CastFrom = vt;
                    unit.AddAbility(VespaF.FromData());
                    unit.AddAbility(VespaCombo.FromData());
                    var vg = unit.AddAbility(VespaGuard.FromData());
                    vg.Recast = unit.AddAbility(VespaGuardRecast.FromData());
                    vg.Recast.Primary = vg;
                    vg.Recast.CastFrom = vg;
                    var vtd = unit.AddAbility(VespaTDash.FromData());
                    vtd.Primary = vt;
                    vtd.CastFrom = vd;
                    vt.DashAbility = vtd;
                    vd.HarpoonDash = vtd;
                    var vhd = unit.AddAbility(VespaHwandoD.FromData());
                    vhd.Primary = vd;
                    vhd.CastFrom = vd;
                    vd.HwandoActive = vhd;
                    return;
                case LiShuwen:
                    var lq = unit.AddAbility(LiShuwenQ.FromData());
                    unit.AddAbility(LiShuwenW.FromData());
                    unit.AddAbility(LiShuwenE.FromData());
                    unit.AddAbility(LiShuwenR.FromData());
                    var lf = unit.AddAbility(LiShuwenF.FromData());
                    unit.AddAbility(LiShuwenD.FromData());
                    lq.Recast = unit.AddAbility(LiShuwenQRecast.FromData());
                    lq.Recast.Primary = lq;
                    lq.Recast.CastFrom = lq;
                    unit.AddAbility(LiShuwenT.FromData());
                    unit.AddAbility(LiShuwenCombo.FromData());
                    lf.ShadowClone = unit.AddAbility(LiShuwenShadowF.FromData());
                    lf.ShadowClone.CastFrom = lf;
                    return;
                case LeiHeng:
                    var lhq = unit.AddAbility(LeiHengQ.FromData());
                    lhq.Recast = unit.AddAbility(LeiHengQRecast.FromData());
                    lhq.Recast.Primary = lhq;
                    lhq.Recast.CastFrom = lhq;
                    var lhw = unit.AddAbility(LeiHengW.FromData());
                    lhw.Recast = unit.AddAbility(LeiHengWRecast.FromData());
                    lhw.Recast.Primary = lhw;
                    lhw.Recast.CastFrom = lhw;
                    unit.AddAbility(LeiHengD.FromData());
                    unit.AddAbility(LeiHengE.FromData());
                    unit.AddAbility(LeiHengR.FromData());
                    unit.AddAbility(LeiHengF.FromData());
                    unit.AddAbility(LeiHengCombo.FromData());
                    unit.AddAbility(LeiHengT.FromData());
                    return;
                case MetalBat:
                    unit.AddAbility(MetalBatQ.FromData());
                    unit.AddAbility(MetalBatW.FromData());
                    unit.AddAbility(MetalBatE.FromData());
                    var mbd = unit.AddAbility(MetalBatD.FromData());
                    unit.AddAbility(MetalBatF.FromData());
                    unit.AddAbility(MetalBatR.FromData());
                    unit.AddAbility(MetalBatCombo.FromData());
                    var mbt = unit.AddAbility(MetalBatTUnbroken.FromData());
                    var mbHeavy = unit.AddAbility(MetalBatDHeavyBall.FromData());
                    mbHeavy.CastFrom = mbd;
                    mbd.HeavyBallActive = mbHeavy;
                    var mbCatch = unit.AddAbility(MetalBatTCatch.FromData());
                    mbCatch.CastFrom = mbt;
                    mbt.CatchForm = mbCatch;
                    return;
                case Hei:
                    var hq = unit.AddAbility(HeiQ.FromData());
                    unit.AddAbility(HeiW.FromData());
                    unit.AddAbility(HeiE.FromData());
                    unit.AddAbility(HeiD.FromData());
                    hq.Recast = unit.AddAbility(HeiQRecast.FromData());
                    hq.Recast.Primary = hq;
                    hq.Recast.CastFrom = hq;
                    unit.AddAbility(HeiR.FromData());
                    var hf = unit.AddAbility(HeiF.FromData());
                    var ht = unit.AddAbility(HeiT.FromData());
                    unit.AddAbility(HeiCombo.FromData());
                    unit.AddAbility(HeiDaggerNetwork.FromData());
                    hf.AirVolley = unit.AddAbility(HeiFAirVolley.FromData());
                    hf.AirVolley.Primary = hf;
                    hf.AirVolley.CastFrom = hf;
                    ht.AirDrop = unit.AddAbility(HeiTAirDrop.FromData());
                    ht.AirDrop.Primary = ht;
                    ht.AirDrop.CastFrom = ht;
                    return;
                case Billy:
                    var billyQ = unit.AddAbility(BillyQ.FromData());
                    unit.AddAbility(BillyW.FromData());
                    unit.AddAbility(BillyE.FromData());
                    unit.AddAbility(BillyD.FromData());
                    unit.AddAbility(BillyF.FromData());
                    unit.AddAbility(BillyR.FromData());
                    unit.AddAbility(BillyT.FromData());
                    var billyG = unit.AddAbility(BillyCombo.FromData());
                    billyG.ShotAbility = unit.AddAbility(new BillyComboShot(billyG));
                    billyG.ShotAbility.CastFrom = billyQ;
                    return;
                case Ricardo:
                    unit.AddAbility(RicardoQ.FromData());
                    unit.AddAbility(RicardoW.FromData());
                    unit.AddAbility(RicardoE.FromData());
                    var ricD = unit.AddAbility(RicardoD.FromData());
                    unit.AddAbility(RicardoF.FromData());
                    unit.AddAbility(RicardoR.FromData());
                    unit.AddAbility(RicardoT.FromData());
                    unit.AddAbility(RicardoCombo.FromData());
                    var ricDFamily = unit.AddAbility(RicardoDFamily.FromData());
                    ricDFamily.CastFrom = ricD;
                    var ricDMiddle = unit.AddAbility(RicardoDMiddle.FromData());
                    ricDMiddle.CastFrom = ricD;
                    ricD.FamilyForm = ricDFamily;
                    ricD.MiddleForm = ricDMiddle;
                    return;
                case Bruno:
                    var brunoD = unit.AddAbility(BrunoD.FromData());
                    unit.AddAbility(BrunoStandController.FromData());
                    unit.AddAbility(BrunoCombo.FromData());
                    brunoD.ExitQ = unit.AddAbility(new BrunoZipperExitQ { Source = brunoD });
                    brunoD.ExitW = unit.AddAbility(new BrunoZipperExitW { Source = brunoD });
                    brunoD.ExitE = unit.AddAbility(new BrunoZipperExitE { Source = brunoD });
                    unit.AddAbility(BrunoQ.FromData());
                    var brunoW = unit.AddAbility(BrunoW.FromData());
                    brunoW.RecastForm = unit.AddAbility(new BrunoWRecast { Source = brunoW });
                    brunoW.RideKickForm = unit.AddAbility(new BrunoWRideKick { Source = brunoW });
                    brunoW.RideReverseForm = unit.AddAbility(new BrunoWRideReverse { Source = brunoW });
                    var brunoT = unit.AddAbility(BrunoT.FromData());
                    var brunoArrivederci = unit.AddAbility(BrunoTArrivederci.FromData());
                    brunoArrivederci.Source = brunoT;
                    brunoArrivederci.CastFrom = brunoT;
                    brunoT.ArrivederciForm = brunoArrivederci;
                    unit.AddAbility(BrunoStandBarrier.FromData());
                    unit.AddAbility(BrunoR.FromData());
                    var brunoE = unit.AddAbility(BrunoE.FromData());
                    var brunoEUnzip = unit.AddAbility(new BrunoEUnzip { Source = brunoE, CastTime = brunoE.UnzipCastTime });
                    brunoEUnzip.CastFrom = brunoE;
                    brunoE.UnzipForm = brunoEUnzip;
                    return;
                case BrunoStand:
                    unit.MagicResistance = 0.30f;
                    unit.AddAbility(new BrunoStandCore());
                    return;
                case Rohan:
                    unit.AddAbility(RohanStandController.FromData());
                    var ripPage = RohanE.FromData();
                    unit.AddAbility(ripPage);
                    unit.AddAbility(RohanR.FromData());
                    var inspiration = RohanF.FromData();
                    unit.AddAbility(inspiration);
                    unit.AddAbility(RohanT.FromData());
                    unit.AddAbility(RohanW.FromData());
                    var paper = RohanQ.FromData();
                    unit.AddAbility(paper);
                    paper.Melee.CastFrom = paper;
                    unit.AddAbility(paper.Melee);
                    ripPage.PaperStack.CastFrom = ripPage;
                    unit.AddAbility(ripPage.PaperStack);
                    inspiration.ZealDash.CastFrom = inspiration;
                    unit.AddAbility(inspiration.ZealDash);
                    unit.AddAbility(new RohanStoryAbility());
                    unit.AddAbility(RohanCombo.FromData());
                    return;
                case RohanStand:
                    unit.MagicResistance = 0.30f;
                    unit.AddAbility(new RohanStandCore());
                    return;
                case TohnoShiki:
                {
                    var tq = unit.AddAbility(TohnoShikiQ.FromData());
                    var tw = unit.AddAbility(TohnoShikiW.FromData());
                    var te = unit.AddAbility(TohnoShikiE.FromData());
                    var td = unit.AddAbility(TohnoShikiD.FromData());
                    var tr = unit.AddAbility(TohnoShikiR.FromData());
                    var sf = unit.AddAbility(SatsujinkiF.FromData());
                    var nq = unit.AddAbility(NanayaQ.FromData());
                    var nw = unit.AddAbility(NanayaW.FromData());
                    var ne = unit.AddAbility(NanayaE.FromData());
                    var nr = unit.AddAbility(NanayaR.FromData());
                    var tg = unit.AddAbility(TohnoShikiCombo.FromData());
                    var ng = unit.AddAbility(NanayaCombo.FromData());
                    var nf = unit.AddAbility(NanayaF.FromData());
                    var nfQ = unit.AddAbility(new NanayaFRouteOrder(nf, isRelease: false));
                    var nfW = unit.AddAbility(new NanayaFRouteOrder(nf, isRelease: true));
                    var nq2 = unit.AddAbility(NanayaQ2.FromData());
                    var ne2 = unit.AddAbility(NanayaE2.FromData());
                    var ttg = unit.AddAbility(TrueTohnoCombo.FromData());
                    var png = unit.AddAbility(PureNanayaCombo.FromData());
                    unit.AddAbility(TrueTohnoT.FromData());
                    nq.CastFrom = tq;
                    nw.CastFrom = tw;
                    ne.CastFrom = te;
                    nr.CastFrom = tr;
                    sf.CastFrom = tg;
                    nf.CastFrom = tg;
                    ng.CastFrom = ttg;
                    png.CastFrom = ttg;
                    nfQ.CastFrom = tq;
                    nfW.CastFrom = tw;
                    nq2.CastFrom = tq;
                    ne2.CastFrom = te;
                    nf.RouteQ = nfQ;
                    nf.RouteW = nfW;
                    nw.FollowUpQ2 = nq2;
                    nq.FollowUpE2 = ne2;
                    td.NanayaSkills = new Ability[] { nq, nw, ne, nr, nf };
                    return;
                }
                case Valencina:
                    var vaq = unit.AddAbility(ValencinaQ.FromData());
                    vaq.Recast = unit.AddAbility(ValencinaQRecast.FromData());
                    vaq.Recast.Primary = vaq;
                    vaq.Recast.CastFrom = vaq;
                    unit.AddAbility(ValencinaD.FromData());
                    unit.AddAbility(ValencinaE.FromData());
                    var vaw = unit.AddAbility(ValencinaW.FromData());
                    vaw.Recast = unit.AddAbility(ValencinaWRecast.FromData());
                    vaw.Recast.Primary = vaw;
                    vaw.Recast.CastFrom = vaw;
                    ValencinaF.AddTo(unit);
                    ValencinaR.AddTo(unit);
                    ValencinaG.AddTo(unit);
                    return;
                case Kira:
                    unit.AddAbility(KiraStandController.FromData());
                    unit.AddAbility(KiraQ.FromData());
                    unit.AddAbility(KiraW.FromData());
                    unit.AddAbility(KiraE.FromData());
                    unit.AddAbility(KiraD.FromData());
                    unit.AddAbility(KiraF.FromData());
                    unit.AddAbility(KiraR.FromData());
                    unit.AddAbility(KiraT.FromData());
                    unit.AddAbility(KiraCombo.FromData());
                    unit.AddAbility(new KiraSeveredHand());
                    return;
                case KiraStand:
                    unit.MagicResistance = 0.30f;
                    unit.AddAbility(new KiraStandCore());
                    return;
                case SheerHeartAttack:
                    unit.MagicResistance = KiraF.DefaultShaMagicResist;
                    unit.AddAbility(new SheerHeartAttackAbility());
                    return;
                case Okada:
                    unit.AddAbility(OkadaQ.FromData());
                    unit.AddAbility(OkadaW.FromData());
                    unit.AddAbility(OkadaE.FromData());
                    unit.AddAbility(OkadaD.FromData());
                    unit.AddAbility(OkadaF.FromData());
                    unit.AddAbility(OkadaR.FromData());
                    unit.AddAbility(OkadaCombo.FromData());
                    unit.AddAbility(OkadaShimatsuken.FromData());
                    return;
                case RyougiShiki:
                    unit.AddAbility(RyougiShikiQ.FromData());
                    unit.AddAbility(RyougiShikiW.FromData());
                    unit.AddAbility(RyougiShikiE.FromData());
                    unit.AddAbility(RyougiShikiD.FromData());
                    unit.AddAbility(RyougiShikiR.FromData());
                    unit.AddAbility(RyougiShikiT.FromData());
                    break;
                case Lancelot:
                    var grab = unit.AddAbility(LancelotQ.FromData());
                    unit.AddAbility(LancelotW.FromData());
                    var lunge = unit.AddAbility(LancelotE.FromData());
                    var owner = unit.AddAbility(LancelotD.FromData());
                    var give = unit.AddAbility(LancelotR.FromData());
                    grab.Sweep = unit.AddAbility(LancelotClubSweep.FromData());
                    lunge.Vault = unit.AddAbility(LancelotClubVault.FromData());
                    lunge.Moves = new LancelotWeaponAbility[]
                    {
                        unit.AddAbility(LancelotTrophyCut.FromData()),
                        unit.AddAbility(LancelotKnifeStep.FromData()),
                        unit.AddAbility(LancelotHeavySlam.FromData()),
                        unit.AddAbility(LancelotReel.FromData()),
                        unit.AddAbility(LancelotRam.FromData()),
                        unit.AddAbility(LancelotSlideShot.FromData()),
                        unit.AddAbility(LancelotDoubleRush.FromData()),
                    };
                    owner.Hurl = unit.AddAbility(LancelotHurl.FromData());
                    give.ReelIn = unit.AddAbility(LancelotReelIn.FromData());
                    grab.Techniques = new LancelotTechnique[]
                    {
                        unit.AddAbility(LancelotThunder.FromData()),
                        unit.AddAbility(LancelotHomeRun.FromData()),
                        unit.AddAbility(LancelotPalm.FromData()),
                        unit.AddAbility(LancelotDrag.FromData()),
                        unit.AddAbility(LancelotRift.FromData()),
                        unit.AddAbility(LancelotPage.FromData()),
                        unit.AddAbility(LancelotTouch.FromData()),
                        unit.AddAbility(LancelotShadow.FromData()),
                        unit.AddAbility(LancelotAmbush.FromData()),
                        unit.AddAbility(LancelotWeb.FromData()),
                        unit.AddAbility(LancelotPass.FromData()),
                        unit.AddAbility(LancelotTriple.FromData()),
                        unit.AddAbility(LancelotHarpoon.FromData()),
                        unit.AddAbility(LancelotWire.FromData()),
                        unit.AddAbility(LancelotRicochet.FromData()),
                        unit.AddAbility(LancelotThrust.FromData()),
                    };
                    grab.Sweep.CastFrom = grab;
                    foreach (var technique in grab.Techniques) technique.CastFrom = grab;
                    lunge.Vault.CastFrom = lunge;
                    foreach (var move in lunge.Moves) move.CastFrom = lunge;
                    owner.Hurl.CastFrom = owner;
                    give.ReelIn.CastFrom = give;
                    var madness = unit.AddAbility(LancelotMadness.FromData());
                    madness.Onslaught = unit.AddAbility(LancelotOnslaught.FromData());
                    madness.Cleave = unit.AddAbility(LancelotCleave.FromData());
                    madness.Pursuit = unit.AddAbility(LancelotPursuit.FromData());
                    madness.Break = unit.AddAbility(LancelotBreak.FromData());
                    madness.Shackle = unit.AddAbility(LancelotShackle.FromData());
                    madness.Overload = unit.AddAbility(LancelotOverload.FromData());
                    madness.Onslaught.CastFrom = grab;
                    madness.Cleave.CastFrom = unit.FindAbility<LancelotW>();
                    madness.Pursuit.CastFrom = lunge;
                    madness.Break.CastFrom = give;
                    madness.Shackle.CastFrom = owner;
                    madness.Overload.CastFrom = madness;
                    var armory = unit.AddAbility(LancelotArmory.FromData());
                    armory.Gatling = unit.AddAbility(LancelotGatling.FromData());
                    grab.Burst = unit.AddAbility(LancelotBurst.FromData());
                    lunge.SlideFire = unit.AddAbility(LancelotSlideFire.FromData());
                    give.Magazine = unit.AddAbility(LancelotMagazine.FromData());
                    grab.PierceShot = unit.AddAbility(LancelotPierceShot.FromData());
                    lunge.Recoil = unit.AddAbility(LancelotRecoil.FromData());
                    armory.Gatling.CastFrom = armory;
                    grab.Burst.CastFrom = grab;
                    lunge.SlideFire.CastFrom = lunge;
                    give.Magazine.CastFrom = give;
                    grab.PierceShot.CastFrom = grab;
                    lunge.Recoil.CastFrom = lunge;
                    unit.AddAbility(LancelotFog.FromData());
                    return;
                case Kiritsugu:
                case Rin:
                case Ilyasviel:
                case Len:
                case Shiro:
                case DarkSakura:
                    unit.AddAbility(SealDelayedTeleport.FromData());
                    unit.AddAbility(SealShortTeleport.FromData());
                    unit.AddAbility(SealRecoveryBurst.FromData());
                    unit.AddAbility(SealProtection.FromData());
                    Ability masterF = unit.Loadout switch
                    {
                        Kiritsugu => KiritsuguShot.FromData(),
                        Rin => RinBoundedField.FromData(),
                        Ilyasviel => IlyasvielBlessing.FromData(),
                        Shiro => ShiroSwordBarrage.FromData(),
                        DarkSakura => DarkSakuraShadowGiant.FromData(),
                        _ => LenDream.FromData(),
                    };
                    unit.AddAbility(masterF);
                    var provision = unit.AddAbility(new MasterProvisionPassive(unit.Loadout));
                    unit.AddAbility(ManaRestoreAbility.FromData(unit.Loadout));
                    unit.AddAbility(new MasterCoreAbility());
                    if (unit.Loadout == Ilyasviel)
                    {
                        unit.AddAbility(HeraclesCharge.FromData());
                    }
                    else if (unit.Loadout == DarkSakura)
                    {
                        unit.AddAbility(DarkSakuraCorruption.FromData());
                    }
                    else if (unit.Loadout == Len)
                    {
                        unit.AddAbility(new LenCatDash());
                        var dream = (LenDream)masterF;
                        dream.Swap = unit.AddAbility(LenSwap.FromData());
                        dream.Swap.CastFrom = dream;
                        var sleepOrb = unit.AddAbility(LenSleepOrb.FromData());
                        var snowstorm = unit.AddAbility(LenSnowstorm.FromData());
                        sleepOrb.Storm = snowstorm;
                        snowstorm.Orb = sleepOrb;
                        snowstorm.CastFrom = sleepOrb;
                    }
                    else if (unit.Loadout == Shiro)
                    {
                        var barrage = (ShiroSwordBarrage)masterF;
                        barrage.Caliburn = unit.AddAbility(ShiroCaliburn.FromData());
                        barrage.Caliburn.CastFrom = barrage;
                        barrage.Avalon = unit.AddAbility(ShiroAvalon.FromData());
                        barrage.Avalon.CastFrom = barrage;
                        barrage.NineLives = unit.AddAbility(ShiroNineLives.FromData());
                        barrage.NineLives.CastFrom = barrage;
                        barrage.Azoth = unit.AddAbility(ShiroAzoth.FromData());
                        barrage.Azoth.CastFrom = barrage;
                        provision.ActiveProjection = unit.AddAbility(ShiroProjection.FromData());
                        provision.ActiveProjection.CastFrom = provision;
                    }
                    unit.MasterUpgraded = MasterCore.IsUpgradedByDefault(unit.Loadout);
                    unit.MasterMaxMana = MasterCore.MaxManaForRound(unit.Loadout, 1, masterUpgraded: unit.MasterUpgraded);
                    return;
                case HeraclesSummon:
                    unit.AddAbility(new HeraclesDashAbility());
                    return;
                case HeroDecoy:
                case WardObserver:
                case WardSentry:
                    return;
                case StrashilkaMine:
                    unit.AddAbility(new StrashilkaMineAbility());
                    return;
                case StrashilkaHunter:
                    unit.AddAbility(new StrashilkaHunterAbility());
                    return;
                case Squash:
                    unit.AddAbility(new SquashAbility());
                    return;
                case HitogamiRat:
                    unit.AddAbility(new HitogamiRatAbility());
                    return;
                case Pepsiman:
                    return;
                case BigPepsiCanVehicle:
                    unit.AddAbility(new BigPepsiCanDetonateAbility());
                    unit.AddAbility(new BigPepsiCanShrinkAbility());
                    unit.AddAbility(new BigPepsiCanGrowAbility());
                    return;
                case PepsiVending:
                case ColaVending:
                    unit.AddAbility(new PepsimanVendingAbility());
                    return;
                default:
                    throw new ArgumentException($"Unknown loadout '{unit.Loadout}'.");
            }
        }
    }
}
