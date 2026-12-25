using System;
using System.IO;

namespace Fbt.Core
{
    /// <summary>Okada D — Manslayer («Убийца людей») stance buff: empowers Q/W/E/R/F/T and grants free unit pathing (plus optional Yellow 11 haste burst).</summary>
    public sealed class OkadaManslayerModifier : Modifier
    {
        public float TotalDuration { get; internal set; } = 4.5f;
        public float HasteRemaining { get; internal set; }
        public float HastePercent { get; internal set; }

        public override bool GrantsFreePathing => true;
        public override float MoveSpeedPercent => HasteRemaining > 1e-4f ? HastePercent : 0f;
        public override bool CanDispel(bool strong, bool buffs, bool debuffs) => buffs;

        public static OkadaManslayerModifier Of(Unit u) => u?.FindModifier<OkadaManslayerModifier>();

        internal override void Write(BinaryWriter w)
        {
            w.Write(TotalDuration);
            w.Write(HasteRemaining);
            w.Write(HastePercent);
        }

        internal override void Read(BinaryReader r)
        {
            TotalDuration = r.ReadSingle();
            HasteRemaining = r.ReadSingle();
            HastePercent = r.ReadSingle();
            if (!(TotalDuration > 0f && TotalDuration <= 60f)
                || !(HasteRemaining >= 0f && HasteRemaining <= 30f)
                || !(HastePercent >= 0f && HastePercent <= 200f))
                throw new InvalidDataException("Bad OkadaManslayerModifier.");
        }
    }

    /// <summary>
    /// Okada E — Iaido Stance («Иайдо-стойка»): Okada crouches ready to unsheathe, visually matching the W decoy clone.
    /// Grants incoming damage reduction while holding stance; broken by stun, recast lunge, proximity auto-trigger, or movement/D.
    /// </summary>
    public sealed class OkadaIaidoStanceModifier : Modifier
    {
        public float DamageReduction { get; internal set; } = 35f;
        public float TotalDuration { get; internal set; } = 2.4f;

        public override float IncomingDamageReductionPercent => DamageReduction;
        public override bool CanDispel(bool strong, bool buffs, bool debuffs) => false;

        internal override void Write(BinaryWriter w)
        {
            w.Write(DamageReduction);
            w.Write(TotalDuration);
        }

        internal override void Read(BinaryReader r)
        {
            DamageReduction = r.ReadSingle();
            TotalDuration = r.ReadSingle();
            if (!(DamageReduction >= 0f && DamageReduction <= 95f) || !(TotalDuration > 0f && TotalDuration <= 20f))
                throw new InvalidDataException("Bad OkadaIaidoStanceModifier.");
        }
    }

    /// <summary>Yellow 9 (SA2) — The Sky on that Day enemy reveal mark (5 s vision &amp; True Sight).</summary>
    public sealed class OkadaSkyVisionModifier : Modifier
    {
        public float TotalDuration { get; internal set; } = 5.0f;

        public override bool RevealsParentThroughFogToTeam(int viewerTeam) =>
            Caster != null && Caster.Team == viewerTeam;

        public override bool RevealsParentWithTrueSightToTeam(int viewerTeam) =>
            Caster != null && Caster.Team == viewerTeam;

        public override bool CanDispel(bool strong, bool buffs, bool debuffs) => debuffs;

        internal override void Write(BinaryWriter w) => w.Write(TotalDuration);

        internal override void Read(BinaryReader r)
        {
            TotalDuration = r.ReadSingle();
            if (!(TotalDuration > 0f && TotalDuration <= 30f))
                throw new InvalidDataException("Bad OkadaSkyVisionModifier.");
        }
    }

    /// <summary>Okada T — Domain of Silence stealth &amp; damage reduction while Okada moves inside the domain (broken if stunned or leaving radius).</summary>
    public sealed class OkadaUltProtectModifier : Modifier
    {
        public float DamageReduction { get; internal set; } = 45f;
        public float TotalDuration { get; internal set; } = 2.0f;

        public override bool GrantsUncancelableInvisibility => true;
        public override float MoveSpeedBonus => 70f;
        public override float IncomingDamageReductionPercent => DamageReduction;
        public override bool GrantsFreePathing => true;
        public override bool CanDispel(bool strong, bool buffs, bool debuffs) => false;

        internal override void Write(BinaryWriter w)
        {
            w.Write(DamageReduction);
            w.Write(TotalDuration);
        }

        internal override void Read(BinaryReader r)
        {
            DamageReduction = r.ReadSingle();
            TotalDuration = r.ReadSingle();
            if (!(DamageReduction >= 0f && DamageReduction <= 95f) || !(TotalDuration > 0f && TotalDuration <= 20f))
                throw new InvalidDataException("Bad OkadaUltProtectModifier.");
        }
    }

    /// <summary>
    /// Okada G — undispellable standoff &amp; FGO finisher hold applied to the captured victim.
    /// During the standoff wait/flash (<see cref="InStandoff"/>), grants third-party damage reduction and
    /// routes <see cref="IStandoffDuelProvider"/> reaction inputs back to Okada's <see cref="OkadaCombo"/>.
    /// </summary>
    public sealed class OkadaComboHoldModifier : Modifier, IStandoffDuelProvider
    {
        public float TotalDuration { get; internal set; } = 4.5f;
        public bool InStandoff { get; internal set; }
        public float DamageReduction { get; internal set; } = 50f;

        public override bool Stuns => true;
        public override bool Anchors => true;
        public override float IncomingDamageReductionPercent => InStandoff ? DamageReduction : 0f;
        public override bool CanDispel(bool strong, bool buffs, bool debuffs) => false;

        OkadaCombo ResolveCombo() => Caster != null ? OkadaCombo.Of(Caster) : null;

        public bool IsStandoffDuelActive(Simulation sim, Unit unit)
        {
            var combo = ResolveCombo();
            return combo != null && Caster != null && unit != null
                && combo.TargetId == unit.Id
                && combo.IsStandoffDuelActive(sim, Caster);
        }

        public bool TryGetStandoffDuelState(Simulation sim, Unit unit, out StandoffDuelState state)
        {
            var combo = ResolveCombo();
            if (combo != null && Caster != null && unit != null && combo.TargetId == unit.Id)
                return combo.TryBuildStandoffStateFor(Caster, unit, isCaster: false, out state);
            state = default;
            return false;
        }

        public bool TryHandleStandoffInput(Simulation sim, Unit unit, QteKey key)
        {
            var combo = ResolveCombo();
            if (combo == null || Caster == null || unit == null || combo.TargetId != unit.Id) return false;
            return combo.HandleParticipantInput(sim, Caster, unit, isCaster: false, key);
        }

        internal override void Write(BinaryWriter w)
        {
            w.Write(TotalDuration);
            w.Write(InStandoff);
            w.Write(DamageReduction);
        }

        internal override void Read(BinaryReader r)
        {
            TotalDuration = r.ReadSingle();
            InStandoff = r.ReadBoolean();
            DamageReduction = r.ReadSingle();
            if (!(TotalDuration > 0f && TotalDuration <= 15f)
                || !(DamageReduction >= 0f && DamageReduction <= 95f))
                throw new InvalidDataException("Bad OkadaComboHoldModifier.");
        }
    }

    /// <summary>Okada G — caster protection during standoff duel and FGO combo execution (anchored, -50% incoming damage).</summary>
    public sealed class OkadaComboProtectModifier : Modifier
    {
        public float DamageReduction { get; internal set; } = 50f;
        public float TotalDuration { get; internal set; } = 4.5f;

        public override bool Anchors => true;
        public override bool GrantsFreePathing => true;
        public override bool BlocksActions => true;
        public override float IncomingDamageReductionPercent => DamageReduction;
        public override bool CanDispel(bool strong, bool buffs, bool debuffs) => false;

        internal override void Write(BinaryWriter w)
        {
            w.Write(DamageReduction);
            w.Write(TotalDuration);
        }

        internal override void Read(BinaryReader r)
        {
            DamageReduction = r.ReadSingle();
            TotalDuration = r.ReadSingle();
            if (!(DamageReduction >= 0f && DamageReduction <= 95f) || !(TotalDuration > 0f && TotalDuration <= 15f))
                throw new InvalidDataException("Bad OkadaComboProtectModifier.");
        }
    }

    /// <summary>Okada R (Shimatsuken: Delayed Cut) blood-scar mark detonated by pressing R again.</summary>
    public sealed class OkadaDelayedCutModifier : Modifier
    {
        public float DetonateDamage { get; internal set; } = 180f;
        public float StunDuration { get; internal set; } = 0.65f;
        public float TotalDuration { get; internal set; } = 4.0f;
        public int AttackLevel { get; internal set; } = 2;
        public bool PureDamage { get; internal set; } = true;

        public override bool CanDispel(bool strong, bool buffs, bool debuffs) => debuffs;

        internal override void Write(BinaryWriter w)
        {
            w.Write(DetonateDamage);
            w.Write(StunDuration);
            w.Write(TotalDuration);
            w.Write((byte)Math.Clamp(AttackLevel, 1, 6));
            w.Write(PureDamage);
        }

        internal override void Read(BinaryReader r)
        {
            DetonateDamage = r.ReadSingle();
            StunDuration = r.ReadSingle();
            TotalDuration = r.ReadSingle();
            AttackLevel = r.ReadByte();
            PureDamage = r.ReadBoolean();
            if (!(DetonateDamage >= 0f && DetonateDamage <= 20000f)
                || !(StunDuration >= 0f && StunDuration <= 10f)
                || !(TotalDuration > 0f && TotalDuration <= 30f)
                || AttackLevel < 1 || AttackLevel > 6)
                throw new InvalidDataException("Bad OkadaDelayedCutModifier.");
        }
    }

    /// <summary>
    /// Red 13 (SteelRhythm) — Sekiro Posture &amp; Deathblow mark on an enemy whose attacks Okada deflected.
    /// Accumulates 0..100 Posture; reaching 100 breaks posture (<see cref="IsBroken"/> = true) and opens a crimson Deathblow window.
    /// </summary>
    public sealed class OkadaPostureModifier : Modifier
    {
        public float Posture { get; internal set; }
        public bool IsBroken { get; internal set; }
        public float TotalDuration { get; internal set; } = OkadaTalents.SteelRhythmPostureDuration;

        public override bool CanDispel(bool strong, bool buffs, bool debuffs) => debuffs && (!IsBroken || strong);

        public static OkadaPostureModifier Of(Unit target, Unit okadaCaster = null)
        {
            if (target == null) return null;
            for (int i = 0; i < target.modifiers.Count; i++)
            {
                if (target.modifiers[i] is OkadaPostureModifier m
                    && (okadaCaster == null || (m.Caster != null && m.Caster.Id == okadaCaster.Id)))
                    return m;
            }
            return null;
        }

        internal override void Write(BinaryWriter w)
        {
            w.Write(Posture);
            w.Write(IsBroken);
            w.Write(TotalDuration);
        }

        internal override void Read(BinaryReader r)
        {
            Posture = r.ReadSingle();
            IsBroken = r.ReadBoolean();
            TotalDuration = r.ReadSingle();
            if (!(Posture >= 0f && Posture <= 100.1f)
                || !(TotalDuration > 0f && TotalDuration <= 30f))
                throw new InvalidDataException("Bad OkadaPostureModifier.");
        }
    }

    /// <summary>
    /// Yellow 10 (<see cref="OkadaTalents.SheathPoise"/>) — stored iaido charge retained for 1.5 s after cancelling E stance,
    /// empowering the next Q, W, F, or R strike by up to +40% damage.
    /// </summary>
    public sealed class OkadaSheathChargeModifier : Modifier
    {
        public float ChargeFraction { get; internal set; }
        public float TotalDuration { get; internal set; } = OkadaTalents.SheathPoiseCarryDuration;

        public override bool CanDispel(bool strong, bool buffs, bool debuffs) => buffs;

        public static OkadaSheathChargeModifier Of(Unit u) => u?.FindModifier<OkadaSheathChargeModifier>();

        internal override void Write(BinaryWriter w)
        {
            w.Write(ChargeFraction);
            w.Write(TotalDuration);
        }

        internal override void Read(BinaryReader r)
        {
            ChargeFraction = r.ReadSingle();
            TotalDuration = r.ReadSingle();
            if (!(ChargeFraction >= 0f && ChargeFraction <= 1.5f)
                || !(TotalDuration > 0f && TotalDuration <= 20f))
                throw new InvalidDataException("Bad OkadaSheathChargeModifier.");
        }
    }

    /// <summary>White 2 (<see cref="OkadaTalents.PhantomGlint"/>) — brief move-speed burst after swapping with a W iaido clone.</summary>
    public sealed class OkadaSwapHasteModifier : Modifier
    {
        public float HastePercent { get; internal set; } = OkadaTalents.PhantomGlintSwapHastePercent;
        public float TotalDuration { get; internal set; } = OkadaTalents.PhantomGlintSwapHasteDuration;

        public override float MoveSpeedPercent => HastePercent;
        public override bool CanDispel(bool strong, bool buffs, bool debuffs) => buffs;

        internal override void Write(BinaryWriter w)
        {
            w.Write(HastePercent);
            w.Write(TotalDuration);
        }

        internal override void Read(BinaryReader r)
        {
            HastePercent = r.ReadSingle();
            TotalDuration = r.ReadSingle();
            if (!(HastePercent >= 0f && HastePercent <= 200f)
                || !(TotalDuration > 0f && TotalDuration <= 20f))
                throw new InvalidDataException("Bad OkadaSwapHasteModifier.");
        }
    }

    /// <summary>White 3 (<see cref="OkadaTalents.ThroatNoose"/>) — dispellable magic-resistance reduction on enemies caught by F Pincers.</summary>
    public sealed class OkadaPincerShredModifier : Modifier
    {
        public float MagicResistReduction { get; internal set; } = OkadaTalents.ThroatNooseMagicResistReduction;
        public float TotalDuration { get; internal set; } = OkadaTalents.ThroatNooseShredDuration;

        public override float MagicResistanceBonus => -MagicResistReduction;
        public override bool CanDispel(bool strong, bool buffs, bool debuffs) => debuffs;

        internal override void Write(BinaryWriter w)
        {
            w.Write(MagicResistReduction);
            w.Write(TotalDuration);
        }

        internal override void Read(BinaryReader r)
        {
            MagicResistReduction = r.ReadSingle();
            TotalDuration = r.ReadSingle();
            if (!(MagicResistReduction >= 0f && MagicResistReduction <= 1f)
                || !(TotalDuration > 0f && TotalDuration <= 30f))
                throw new InvalidDataException("Bad OkadaPincerShredModifier.");
        }
    }

    /// <summary>White 7 (<see cref="OkadaTalents.SilenceBorder"/>) — brief move-speed slow applied by each T Domain of Silence slash tick.</summary>
    public sealed class OkadaDomainSlowModifier : Modifier
    {
        public float SlowPercent { get; internal set; } = OkadaTalents.SilenceBorderSlowPercent;
        public float TotalDuration { get; internal set; } = OkadaTalents.SilenceBorderSlowDuration;

        public override float MoveSpeedPercent => -SlowPercent;
        public override bool CanDispel(bool strong, bool buffs, bool debuffs) => debuffs;

        internal override void Write(BinaryWriter w)
        {
            w.Write(SlowPercent);
            w.Write(TotalDuration);
        }

        internal override void Read(BinaryReader r)
        {
            SlowPercent = r.ReadSingle();
            TotalDuration = r.ReadSingle();
            if (!(SlowPercent >= 0f && SlowPercent <= 99f)
                || !(TotalDuration > 0f && TotalDuration <= 15f))
                throw new InvalidDataException("Bad OkadaDomainSlowModifier.");
        }
    }
}
