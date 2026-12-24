using System;
using System.IO;

namespace Fbt.Core
{
    /// <summary>Okada D — Manslayer («Убийца людей») stance buff: empowers Q/W/E/R and grants free unit pathing.</summary>
    public sealed class OkadaManslayerModifier : Modifier
    {
        public float TotalDuration { get; internal set; } = 4.5f;
        public bool EmpoweredHitokiri { get; internal set; }

        public override bool GrantsFreePathing => true;
        public override float AgilityBonus => EmpoweredHitokiri ? OkadaTalents.HitokiriManslayerBonusAgi : 0f;
        public override float MoveSpeedBonus => EmpoweredHitokiri ? OkadaTalents.HitokiriManslayerBonusMs : 0f;
        public override bool CanDispel(bool strong, bool buffs, bool debuffs) => buffs && !EmpoweredHitokiri;

        public static OkadaManslayerModifier Of(Unit u) => u?.FindModifier<OkadaManslayerModifier>();

        internal override void Write(BinaryWriter w)
        {
            w.Write(TotalDuration);
            w.Write(EmpoweredHitokiri);
        }

        internal override void Read(BinaryReader r)
        {
            TotalDuration = r.ReadSingle();
            EmpoweredHitokiri = r.ReadBoolean();
            if (!(TotalDuration > 0f && TotalDuration <= 60f))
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
    /// Okada G — Shimatsuken: Calm stealth state.
    /// During the 3 s arming delay: True Invisibility (<see cref="IgnoresTrueSight"/>), anchored against knockback,
    /// immobilized &amp; unable to act, -50% incoming damage.
    /// Afterward (Stalking): regular uncancelable stealth at fixed move speed, -50% incoming damage; broken by attacking/casting/items.
    /// </summary>
    public sealed class OkadaComboInvisModifier : Modifier
    {
        public bool IsArming { get; internal set; } = true;
        public float MoveSpeedOverride { get; internal set; } = 275f;
        public float DamageReduction { get; internal set; } = 50f;
        public float TotalDuration { get; internal set; } = 10.0f;

        public override bool GrantsUncancelableInvisibility => true;
        public override bool IgnoresTrueSight => IsArming;
        public override bool GrantsFreePathing => true;
        public override bool Anchors => IsArming;
        public override bool BlocksActions => IsArming;
        public override float MoveSpeedAbsolute => IsArming ? 1f : MoveSpeedOverride;
        public override bool IgnoresMoveSpeedSlows => true;
        public override float IncomingDamageReductionPercent => DamageReduction;
        public override bool CanDispel(bool strong, bool buffs, bool debuffs) => false;

        internal override void Write(BinaryWriter w)
        {
            w.Write(IsArming);
            w.Write(MoveSpeedOverride);
            w.Write(DamageReduction);
            w.Write(TotalDuration);
        }

        internal override void Read(BinaryReader r)
        {
            IsArming = r.ReadBoolean();
            MoveSpeedOverride = r.ReadSingle();
            DamageReduction = r.ReadSingle();
            TotalDuration = r.ReadSingle();
            if (!(MoveSpeedOverride >= 0f && MoveSpeedOverride <= 2000f)
                || !(DamageReduction >= 0f && DamageReduction <= 95f)
                || !(TotalDuration > 0f && TotalDuration <= 30f))
                throw new InvalidDataException("Bad OkadaComboInvisModifier.");
        }
    }

    /// <summary>Okada G — undispellable combo stun applied to the victim during the cinematic finisher.</summary>
    public sealed class OkadaComboHoldModifier : Modifier
    {
        public float TotalDuration { get; internal set; } = 1.3f;
        public override bool Stuns => true;
        public override bool Anchors => true;
        public override bool CanDispel(bool strong, bool buffs, bool debuffs) => false;

        internal override void Write(BinaryWriter w) => w.Write(TotalDuration);

        internal override void Read(BinaryReader r)
        {
            TotalDuration = r.ReadSingle();
            if (!(TotalDuration > 0f && TotalDuration <= 10f))
                throw new InvalidDataException("Bad OkadaComboHoldModifier.");
        }
    }

    /// <summary>Okada G — caster protection during the 1.9 s combo slash sequence (anchored, -50% incoming damage).</summary>
    public sealed class OkadaComboProtectModifier : Modifier
    {
        public float DamageReduction { get; internal set; } = 50f;
        public float TotalDuration { get; internal set; } = 1.9f;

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
}
