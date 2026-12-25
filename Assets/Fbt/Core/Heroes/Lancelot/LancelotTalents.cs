using System;

namespace Fbt.Core
{
    /// <summary>
    /// Lancelot's talents (<see cref="TalentCatalog.LancelotTree"/>): indices, tuning and what a landed blow pays.
    /// Whites are numbers, yellows reward blows that land, the two reds exclude each other. No red touches G.
    /// </summary>
    public static class LancelotTalents
    {
        /// <summary>White «Тяжёлая рука»: STR.</summary>
        public const int HeavyHand = 0;
        /// <summary>White «Чёрные латы»: health and speed.</summary>
        public const int BlackPlate = 1;
        /// <summary>White «Длинные тросы»: D and bare Q reach further.</summary>
        public const int LongCables = 2;
        /// <summary>White «Живые вены»: any weapon lives longer.</summary>
        public const int LivingVeins = 3;
        /// <summary>White «Холодный глаз»: a longer stance of W, a longer stagger.</summary>
        public const int ColdEye = 4;
        /// <summary>White «Звериная хватка»: bare Q more often, bare E stuns longer.</summary>
        public const int BeastGrip = 5;
        /// <summary>White «Чернее чёрного»: F more often, longer invisibility.</summary>
        public const int BlackerThanBlack = 6;
        /// <summary>White «Полный магазин»: T more often, a stronger Q of both guns.</summary>
        public const int FullMagazine = 7;

        /// <summary>Yellow «Долг вора»: a trophy thrown into its owner readies W and gives STR.</summary>
        public const int ThiefDebt = 8;
        /// <summary>Yellow «Вечное мастерство»: Q, E and R of one weapon all landed.</summary>
        public const int EternalMastery = 9;
        /// <summary>Yellow «Сорвался с цепи»: a landed R readies bare E and lengthens it.</summary>
        public const int Unchained = 10;
        /// <summary>Yellow «Швырнуть добычу»: after bare E the next bare Q throws that enemy to the cursor.</summary>
        public const int HurlPrey = 11;

        /// <summary>Red «Рыцарь-вор»: D takes the last caught weapon again, the Q of a caught weapon works twice.</summary>
        public const int KnightThief = 12;
        /// <summary>Red «Чёрный зверь»: stronger with empty hands, bare Q and E ready each other, a caught weapon waits on the cables.</summary>
        public const int BlackBeast = 13;

        public const float HeavyHandStrength = 10f;
        public const float BlackPlateHealth = 150f, BlackPlateSpeed = 25f;
        public const float LongCablesProp = 150f, LongCablesGrab = 100f;
        public const float LivingVeinsTime = 1.5f;
        public const float ColdEyeStance = 0.1f, ColdEyeStagger = 0.15f;
        public const float BeastGripCooldown = 1.5f, BeastGripStun = 0.2f;
        public const float BlackerCooldown = 4f, BlackerInvisible = 0.5f;
        public const float FullMagazineCooldown = 3f, FullMagazinePierce = 0.3f;
        public const int FullMagazineShots = 2;

        /// <summary>W never comes back sooner than this after the catch.</summary>
        public const float DebtCatchLock = 3f;
        public const float DebtStrength = 15f, DebtDuration = 6f;
        public const float MasteryStrength = 6f, MasteryAgility = 6f, MasteryComboCut = 12f, MasteryArmoryCut = 4f;
        /// <summary>Circles that give stats in one round, and circles that shorten one cooldown of G.</summary>
        public const int MasteryMax = 3;
        public const float UnchainedDistance = 900f, UnchainedDuration = 3f;
        public const float PreyDuration = 1.5f, PreyThrowDistance = 450f, PreyThrowTime = 0.42f, PreyThrowHeight = 170f;
        public const float PreyWallMultiplier = 0.8f, PreyWallStun = 0.7f;

        /// <summary>From the end of the first stolen Q to the second one; presses before that are dropped.</summary>
        public const float ThiefRepeatPause = 0.6f;
        public const float BeastStrength = 15f, BeastSpeed = 40f;
        /// <summary>Resets of bare Q and E together until he takes a weapon.</summary>
        public const int BeastMaxResets = 2;
        /// <summary>How long a weapon on the back waits for him to finish with bare hands.</summary>
        public const float BeastReserveWait = 4f;

        public static bool Has(Unit unit, int node) => unit != null && unit.Loadout == Loadouts.Lancelot && unit.HasTalent(node);

        /// <summary><paramref name="value"/> with the talent, 0 without it.</summary>
        internal static float Bonus(Unit unit, int node, float value) => Has(unit, node) ? value : 0f;

        internal static void OnTalentsChanged(Simulation sim, Unit hero, int unlockedNodeIndex)
        {
            if (hero == null || hero.Loadout != Loadouts.Lancelot || unlockedNodeIndex >= 0) return;
            LancelotD.Of(hero)?.ForgetTalents();
            LancelotE.Of(hero)?.ForgetTalents();
            for (int i = hero.modifiers.Count - 1; i >= 0; i--)
                if (hero.modifiers[i] is LancelotDebtModifier) hero.modifiers.RemoveAt(i);
        }

        /// <summary>
        /// Every blow of his own that landed comes here. <paramref name="ability"/> null = the one that acts now, which holds for
        /// dashes and projectiles too. Only heroes and Masters pay.
        /// </summary>
        internal static void OnLanded(Simulation sim, Unit caster, Ability ability, Unit enemy)
        {
            if (!sim.IsAuthority || caster.TalentMask == 0 || !caster.IsAlive || !LancelotMadness.Feeds(enemy) || !(LancelotD.Of(caster) is LancelotD d)) return;
            if (ability == null)
            {
                int index = sim.activeDamageAbilityCode;
                if (index < 0 || index >= caster.abilities.Count) return;
                ability = caster.abilities[index];
            }
            switch (ability)
            {
                case LancelotQ _:
                    d.Unleash(sim, caster, LancelotE.Of(caster));
                    break;
                case LancelotE _:
                    d.Unleash(sim, caster, LancelotQ.Of(caster));
                    break;
                case LancelotWeaponAbility move when move.Button != LancelotButton.None:
                    bool inHand = d.Weapon != LancelotWeapon.None && (caster.Casting == move || d.IsSpent(move.Button));
                    if (d.Land(move.Button, inHand)) CloseCircle(sim, caster, d);
                    // The turns before a full-circle throw are not the throw yet.
                    if (move.Button == LancelotButton.Throw && !(caster.Casting == move && move is LancelotR)) OnThrowLanded(sim, caster, d, move, enemy);
                    break;
            }
        }

        static void OnThrowLanded(Simulation sim, Unit caster, LancelotD d, Ability thrown, Unit enemy)
        {
            if (Has(caster, Unchained) && d.TakeThrowReward()) LancelotE.Of(caster)?.BreakLoose(sim, caster);
            if (Has(caster, ThiefDebt) && thrown is LancelotR r && r.FlyingWeapon == LancelotWeapon.Trophy && r.FlyingTrophyOwnerId == enemy.Id)
            {
                LancelotW.Of(caster)?.Settle();
                sim.ApplyModifier<LancelotDebtModifier>(caster, caster, DebtDuration);
            }
        }

        static void CloseCircle(Simulation sim, Unit caster, LancelotD d)
        {
            if (!Has(caster, EternalMastery)) return;
            bool cutsCombo = d.AddMastery(LancelotMadness.Of(caster)?.CooldownRemaining > 0f);
            if (cutsCombo) Cut(LancelotMadness.Of(caster), MasteryComboCut);
            Cut(LancelotArmory.Of(caster), MasteryArmoryCut);
            d.EmitCue(sim, caster, LancelotCues.Mastered);
        }

        static void Cut(Ability ability, float seconds)
        {
            if (ability != null) ability.CooldownRemaining = MathF.Max(0f, ability.CooldownRemaining - seconds);
        }
    }
}
