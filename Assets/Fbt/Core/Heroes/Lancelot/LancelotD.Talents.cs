using System;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    // What the talents keep next to the weapon in hand: landed buttons, the remembered trophy, the second stolen Q, empty hands.
    public sealed partial class LancelotD : IPassiveStatsAbility
    {
        const LancelotButton AllButtons = LancelotButton.Hit | LancelotButton.Move | LancelotButton.Throw;
        /// <summary>The circle of this weapon is already paid.</summary>
        const byte CircleClosed = 8;

        // Buttons that have landed: of the weapon in hand and of the one already thrown.
        byte landed, landedThrown, reserveLanded;
        bool throwPaid;

        /// <summary>Circles closed this round, up to <see cref="LancelotTalents.MasteryMax"/>.</summary>
        public int Mastery { get; private set; }
        int comboCuts;

        /// <summary>The last weapon caught by W this round, or -1. Kept for everyone, used by «Рыцарь-вор».</summary>
        public int StolenOwnerId { get; private set; } = -1;
        byte stolenLoadout;
        public string StolenLoadout => Loadouts.FromWireId(stolenLoadout);

        /// <summary>The stolen Q of this weapon has one more use after the first.</summary>
        public bool HasRepeat { get; private set; }
        public float RepeatPause { get; private set; }
        bool reserveRepeat;

        /// <summary>«Чёрный зверь»: resets these empty hands have already given, up to <see cref="LancelotTalents.BeastMaxResets"/>.</summary>
        public int BeastResets { get; private set; }
        /// <summary>«Чёрный зверь»: seconds until the weapon on the back comes to hand by itself.</summary>
        public float ReserveWait { get; private set; }

        public float PropRadiusFor(Unit caster) => PropRadius + LancelotTalents.Bonus(caster, LancelotTalents.LongCables, LancelotTalents.LongCablesProp);
        public float WeaponDurationFor(Unit caster) => WeaponDuration + LancelotTalents.Bonus(caster, LancelotTalents.LivingVeins, LancelotTalents.LivingVeinsTime);

        // ------------------------------------------------------------------ stats

        /// <summary>«Чёрный зверь» works: he has nothing in his hands. In Madness he holds Arondight.</summary>
        public bool IsBeast(Unit owner) =>
            Weapon == LancelotWeapon.None && LancelotTalents.Has(owner, LancelotTalents.BlackBeast) && LancelotMadness.FormOf(owner) == null;

        float IPassiveStatsAbility.StrengthBonus(Unit owner) => Mastery * LancelotTalents.MasteryStrength
            + LancelotTalents.Bonus(owner, LancelotTalents.HeavyHand, LancelotTalents.HeavyHandStrength) + (IsBeast(owner) ? LancelotTalents.BeastStrength : 0f);

        float IPassiveStatsAbility.AgilityBonus(Unit owner) => Mastery * LancelotTalents.MasteryAgility;

        float IPassiveStatsAbility.MaxHealthBonus(Unit owner) =>
            LancelotTalents.Bonus(owner, LancelotTalents.BlackPlate, LancelotTalents.BlackPlateHealth);

        float IPassiveStatsAbility.MoveSpeedBonus(Unit owner) =>
            LancelotTalents.Bonus(owner, LancelotTalents.BlackPlate, LancelotTalents.BlackPlateSpeed) + (IsBeast(owner) ? LancelotTalents.BeastSpeed : 0f);

        // ------------------------------------------------------------------ landed buttons

        /// <summary>A button landed on a hero. True when it was the last of the three for its weapon.</summary>
        internal bool Land(LancelotButton button, bool inHand)
        {
            ref byte mask = ref landedThrown;
            if (inHand) mask = ref landed;
            if ((mask & CircleClosed) != 0) return false;
            mask |= (byte)button;
            if ((mask & (byte)AllButtons) != (byte)AllButtons) return false;
            mask = CircleClosed;
            return true;
        }

        /// <summary>The weapon is leaving his hands as a throw: from now on its hits are counted apart.</summary>
        internal void GiveAway()
        {
            landedThrown = landed;
            Drop();
        }

        internal void BeginThrow() => throwPaid = false;

        /// <summary>One throw pays once, however many it hits.</summary>
        internal bool TakeThrowReward()
        {
            if (throwPaid) return false;
            return throwPaid = true;
        }

        /// <summary>One more closed circle. True when it also shortens the running cooldown of G.</summary>
        internal bool AddMastery(bool comboCoolsDown)
        {
            Mastery = Math.Min(Mastery + 1, LancelotTalents.MasteryMax);
            if (!comboCoolsDown || comboCuts >= LancelotTalents.MasteryMax) return false;
            comboCuts++;
            return true;
        }

        /// <summary>A new cooldown of G begins.</summary>
        internal void ResetComboCuts() => comboCuts = 0;

        // ------------------------------------------------------------------ «Рыцарь-вор»

        /// <summary>D can take the remembered weapon.</summary>
        public bool CanTakeStolen(Unit caster) => StolenOwnerId >= 0 && LancelotTalents.Has(caster, LancelotTalents.KnightThief);

        /// <summary>What D takes with this aim: the remembered weapon when he himself is closer to the cursor than any prop.</summary>
        public bool TakesStolen(Simulation sim, Unit caster, Vector2 aim) => CanTakeStolen(caster)
            && (!TryFindProp(sim, caster, aim, out _, out _, out var prop)
                || Vector2.DistanceSquared(aim, caster.Position) < Vector2.DistanceSquared(aim, prop));

        /// <summary>«Применение на себя» with nothing stolen does nothing and costs nothing.</summary>
        protected internal override bool CanTarget(Simulation sim, Unit caster, CastTarget target) => base.CanTarget(sim, caster, target)
            && (WaitsOnBack(caster) || CanTakeStolen(caster) || !LancelotTalents.Has(caster, LancelotTalents.KnightThief)
                || Vector2.DistanceSquared(target.Point, caster.Position) > 1f);

        /// <summary>The second stolen Q can be pressed now.</summary>
        bool IsRepeatOpen => HasRepeat && RepeatPause <= 0f;

        /// <summary>The button works no more, not even a second time.</summary>
        public bool IsUsedUp(LancelotButton button) => IsSpent(button) && !(button == LancelotButton.Hit && IsRepeatOpen);

        /// <summary>Uses the stolen Q has left when it has two, otherwise 0.</summary>
        public int RepeatUsesLeft => !HasRepeat ? 0 : IsSpent(LancelotButton.Hit) ? 1 : 2;

        void StepRepeat(Unit caster, float dt)
        {
            if (HasRepeat && RepeatPause > 0f && !IsTechniqueBusy(caster)) RepeatPause = RepeatPause - dt <= 1e-4f ? 0f : RepeatPause - dt;
        }

        // The first stolen Q goes on, or waits for its second press.
        static bool IsTechniqueBusy(Unit caster)
        {
            for (int i = 0; i < caster.abilities.Count; i++)
                if (caster.abilities[i] is LancelotTechnique move && move.Button == LancelotButton.Hit
                    && (move.IsRunning || caster.Casting == move || caster.Dash?.AbilityIndex == i || AwaitsSecond(caster, move))) return true;
            return false;
        }

        static bool AwaitsSecond(Unit caster, Ability form) => form is LancelotTwoPress move && move.AwaitsSecondPress(caster);

        /// <summary>Between the two stolen Q a press is dropped, not queued: a mashed button never wastes the second one.</summary>
        internal override bool BlocksOrder(Unit caster, Order order) => HasRepeat && RepeatPause > 0f && order.Kind == OrderKind.Cast
            && order.AbilityIndex >= 0 && order.AbilityIndex < caster.abilities.Count && caster.abilities[order.AbilityIndex] is LancelotQ q
            && !AwaitsSecond(caster, q.ActiveForm(null, caster));

        // ------------------------------------------------------------------ «Чёрный зверь»

        // The clock of the waiting weapon never cuts a bare skill in half.
        static bool IsBareBusy(Simulation sim, Unit caster) => caster.Casting is LancelotQ || caster.Casting is LancelotE
            || LancelotQ.Of(caster) is LancelotQ grab && (grab.IsHolding || sim.ProjectileOf(caster, grab) != null)
            || LancelotE.Of(caster) is LancelotE lunge && (lunge.IsDragging || caster.Dash != null && caster.Dash.AbilityIndex == caster.abilities.IndexOf(lunge));

        /// <summary>The weapon on the back waits, and D takes it at once and for free.</summary>
        public bool WaitsOnBack(Unit caster) =>
            Weapon == LancelotWeapon.None && HasReserve && ReserveWait > 0f && LancelotTalents.Has(caster, LancelotTalents.BlackBeast);

        public override bool CanBypassCooldown(Unit caster) => WaitsOnBack(caster);
        public override float CooldownRemainingFor(Unit caster) => WaitsOnBack(caster) ? 0f : CooldownRemaining;
        public override bool IsReadyFor(Unit caster) => WaitsOnBack(caster) || base.IsReadyFor(caster);

        protected internal override void ApplyCompleteCooldown(Simulation sim, Unit caster)
        {
            if (!WaitsOnBack(caster)) base.ApplyCompleteCooldown(sim, caster);
        }

        protected internal override void ApplyInterruptCooldown(Simulation sim, Unit caster, bool startCooldown, bool beforeCastStart = false) =>
            base.ApplyInterruptCooldown(sim, caster, startCooldown && !WaitsOnBack(caster), beforeCastStart);

        /// <summary>A bare blow landed on a hero: the other bare skill is ready again, a limited number of times until he takes a weapon.</summary>
        internal void Unleash(Simulation sim, Unit caster, Ability other)
        {
            if (BeastResets >= LancelotTalents.BeastMaxResets || other == null || other.CooldownRemaining <= 0f || !IsBeast(caster)) return;
            BeastResets++;
            other.CooldownRemaining = 0f;
            EmitCue(sim, caster, LancelotCues.Unleashed);
        }

        // ------------------------------------------------------------------ state

        internal void ForgetTalents()
        {
            Mastery = 0;
            HasRepeat = reserveRepeat = false;
            BeastResets = 0;
            RepeatPause = 0f;
        }

        /// <summary>Death takes the weapons and the memory of them, not the mastery of the round.</summary>
        void ForgetWeapons()
        {
            DropAll();
            StolenOwnerId = -1;
            stolenLoadout = 0;
            landed = landedThrown = 0;
            BeastResets = 0;
        }

        bool HasTalentState => (landed | landedThrown) != 0 || throwPaid || Mastery > 0 || comboCuts > 0 || StolenOwnerId >= 0 || HasRepeat
            || reserveRepeat || BeastResets > 0 || ReserveWait > 0f;

        void WriteTalents(BinaryWriter w)
        {
            w.Write(landed);
            w.Write(landedThrown);
            w.Write(reserveLanded);
            w.Write((byte)((throwPaid ? 1 : 0) | (HasRepeat ? 2 : 0) | (reserveRepeat ? 4 : 0) | (BeastResets << 3)));
            w.Write((byte)Mastery);
            w.Write((byte)comboCuts);
            w.Write(StolenOwnerId);
            w.Write(stolenLoadout);
            w.Write(RepeatPause);
            w.Write(ReserveWait);
        }

        void ReadTalents(BinaryReader r)
        {
            byte hand = r.ReadByte(), thrown = r.ReadByte(), back = r.ReadByte(), flags = r.ReadByte(), mastery = r.ReadByte(), cuts = r.ReadByte();
            int stolen = r.ReadInt32();
            byte loadout = r.ReadByte();
            float pause = r.ReadSingle(), wait = r.ReadSingle();
            if (hand > CircleClosed || thrown > CircleClosed || back > CircleClosed || flags >> 3 > LancelotTalents.BeastMaxResets || mastery > LancelotTalents.MasteryMax || cuts > LancelotTalents.MasteryMax
                || stolen < -1 || !(pause >= 0f && pause <= 10f) || !(wait >= 0f && wait <= 10f))
                throw new InvalidDataException("Bad LancelotD talent state.");
            landed = hand;
            landedThrown = thrown;
            reserveLanded = back;
            throwPaid = (flags & 1) != 0;
            HasRepeat = (flags & 2) != 0;
            reserveRepeat = (flags & 4) != 0;
            BeastResets = flags >> 3;
            Mastery = mastery;
            comboCuts = cuts;
            StolenOwnerId = stolen;
            stolenLoadout = loadout;
            RepeatPause = pause;
            ReserveWait = wait;
        }

        void ResetTalents()
        {
            ForgetWeapons();
            ForgetTalents();
            throwPaid = false;
            comboCuts = 0;
        }
    }
}
