using System;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    /// <summary>
    /// Balance Stance-Cancel buff from <see cref="TohnoShikiD"/>: grants bonus outgoing damage on the
    /// next damaging hit after performing a Stance-Cancel while Tohno and Nanaya stacks are in balance.
    /// Must be registered append-only in <see cref="ModifierTypes"/>.
    /// </summary>
    public sealed class TohnoResonanceModifier : Modifier
    {
        public float OutgoingDamagePct { get; internal set; } = 12f;
        public float TotalDuration { get; internal set; } = 2.5f;

        public static TohnoResonanceModifier Of(Unit unit) => unit?.FindModifier<TohnoResonanceModifier>();

        public override float OutgoingDamagePercent => OutgoingDamagePct;
        internal override bool RemovedOnDealDamage => true;
        public override bool CanDispel(bool strong, bool buffs, bool debuffs) => buffs;
        internal override bool RemovedOnCasterLoadoutChange => true;

        internal override void Write(BinaryWriter w)
        {
            w.Write(OutgoingDamagePct);
            w.Write(TotalDuration);
        }

        internal override void Read(BinaryReader r)
        {
            float dmgPct = r.ReadSingle();
            float totalDur = r.ReadSingle();
            if (!float.IsFinite(dmgPct) || dmgPct < 0f || dmgPct > 200f
                || !float.IsFinite(totalDur) || !(totalDur > 0f && totalDur <= 30f))
                throw new InvalidDataException("Bad TohnoResonanceModifier.");
            OutgoingDamagePct = dmgPct;
            TotalDuration = totalDur;
        }
    }

    /// <summary>
    /// Post-Mystic-Eyes overload debuff from <see cref="TohnoShikiD"/> (Tohno-dominant mind state):
    /// after keeping Mystic Eyes (G) open continuously past the anemia threshold and putting glasses
    /// back on, briefly slows Tohno and increases incoming damage taken.
    /// Must be registered append-only in <see cref="ModifierTypes"/>.
    /// </summary>
    public sealed class TohnoAnemiaModifier : Modifier
    {
        public float MoveSpeedSlowPct { get; internal set; } = 20f;
        public float IncomingDamageAmpPct { get; internal set; } = 15f;
        public float TotalDuration { get; internal set; } = 2.0f;

        public static TohnoAnemiaModifier Of(Unit unit) => unit?.FindModifier<TohnoAnemiaModifier>();

        public override float MoveSpeedPercent => -MoveSpeedSlowPct;
        public override float IncomingDamageAmpPercent => IncomingDamageAmpPct;
        public override bool CanDispel(bool strong, bool buffs, bool debuffs) => debuffs;
        internal override bool RemovedOnCasterLoadoutChange => true;

        internal override void Write(BinaryWriter w)
        {
            w.Write(MoveSpeedSlowPct);
            w.Write(IncomingDamageAmpPct);
            w.Write(TotalDuration);
        }

        internal override void Read(BinaryReader r)
        {
            float slow = r.ReadSingle();
            float amp = r.ReadSingle();
            float totalDur = r.ReadSingle();
            if (!float.IsFinite(slow) || slow < 0f || slow > 100f
                || !float.IsFinite(amp) || amp < 0f || amp > 200f
                || !float.IsFinite(totalDur) || !(totalDur > 0f && totalDur <= 30f))
                throw new InvalidDataException("Bad TohnoAnemiaModifier.");
            MoveSpeedSlowPct = slow;
            IncomingDamageAmpPct = amp;
            TotalDuration = totalDur;
        }
    }

    /// <summary>
    /// Death Fissure void banish &amp; sky-drop state from <see cref="SatsujinkiF"/> (exact <c>jo_fbt YY_F2</c>):
    /// Phase 0 banishes and hides the victim inside the Death Fissure for <see cref="BanishDuration"/>;
    /// Phase 1 reappears the victim high above <see cref="DropPos"/> and plummets straight down over
    /// <see cref="DropDuration"/>, slamming into the ground for magical damage and a stun.
    /// Must be registered append-only in <see cref="ModifierTypes"/>.
    /// </summary>
    public sealed class TohnoVoidBanishModifier : Modifier
    {
        public const byte StageBanished = 0;
        public const byte StageFalling = 1;

        public byte Stage { get; internal set; } = StageBanished;
        public float BanishDuration { get; internal set; } = 5.0f;
        public float DropDuration { get; internal set; } = 0.50f;
        public float DropStartHeight { get; internal set; } = 1600f;
        public float SlamDamageRaw { get; internal set; }
        public float SlamStunDuration { get; internal set; } = 2.00f;
        public Vector2 DropPos { get; internal set; }

        public static TohnoVoidBanishModifier Of(Unit unit) => unit?.FindModifier<TohnoVoidBanishModifier>();

        public override bool Stuns => true;
        public override bool BlocksActions => true;
        public override bool HidesFromMap => Stage == StageBanished;
        public override bool GrantsComboProtection => Stage == StageBanished;
        public override bool Anchors => true;
        internal override bool RemovedOnCasterLoadoutChange => true;

        public override float VerticalOffset
        {
            get
            {
                if (Stage != StageFalling || DropDuration <= 1e-4f) return 0f;
                float u = Math.Clamp(Remaining / DropDuration, 0f, 1f);
                return Math.Max(0f, DropStartHeight * u);
            }
        }

        internal override int DamageRecapAbilityIndex(Unit caster) =>
            caster != null && SatsujinkiF.Of(caster) is SatsujinkiF f ? caster.abilities.IndexOf(f) : -1;

        internal override bool StepModifier(Simulation sim, Unit unit, float dt, ref bool syncTime)
        {
            Remaining -= dt;

            if (Stage == StageBanished)
            {
                if (Remaining <= DropDuration + 1e-5f)
                {
                    Stage = StageFalling;
                    Remaining = Math.Max(Simulation.TickDt, DropDuration);
                    if (unit != null && unit.IsAlive)
                    {
                        var landed = sim != null
                            ? (sim.Nav != null && sim.Nav.IsLoaded && sim.Nav.IsWalkablePoint(DropPos.X, DropPos.Y)
                                ? DropPos
                                : sim.SettleOnNav(DropPos))
                            : DropPos;
                        unit.Position = landed;
                        unit.MoveTarget = null;
                        unit.Knockback = null;
                        if (sim != null)
                        {
                            EmitSatsujinkiCue(sim, Caster, SatsujinkiF.CueSkyReappear, landed, unit.Id);
                        }
                    }
                }
                return false;
            }

            if (Remaining > 1e-5f)
                return false;

            if (sim != null && unit != null && unit.IsAlive)
            {
                // Remove self before applying post-landing slam/stun so our own Anchors flag cannot block SlamStunDuration.
                unit.modifiers.Remove(this);
                unit.Position = sim.SettleOnNav(unit.Position);
                if (sim.IsAuthority && Caster != null)
                {
                    bool countered = false;
                    if (SlamDamageRaw > 0f)
                    {
                        float dealt = sim.ApplyMagicalDamage(Caster, unit, SlamDamageRaw, isDirect: false);
                        countered = sim.WasHitCountered(Caster, unit, dealt);
                    }
                    if (unit.IsAlive && !countered && SlamStunDuration > 0f)
                        sim.ApplyModifier<StunModifier>(unit, Caster, SlamStunDuration, isDirect: false);
                }
                EmitSatsujinkiCue(sim, Caster, SatsujinkiF.CueSkySlam, unit.Position, unit.Id);
            }
            return true;
        }

        static void EmitSatsujinkiCue(Simulation sim, Unit caster, int cueId, Vector2 pos, int victimId)
        {
            if (sim == null || caster == null) return;
            var ab = SatsujinkiF.Of(caster);
            int idx = ab != null ? caster.abilities.IndexOf(ab) : -1;
            if (idx >= 0)
                sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, idx, position: pos, secondaryId: cueId);
        }

        internal override void Write(BinaryWriter w)
        {
            w.Write(Stage);
            w.Write(BanishDuration);
            w.Write(DropDuration);
            w.Write(DropStartHeight);
            w.Write(SlamDamageRaw);
            w.Write(SlamStunDuration);
            w.Write(DropPos.X);
            w.Write(DropPos.Y);
        }

        internal override void Read(BinaryReader r)
        {
            byte stage = r.ReadByte();
            float banishDur = r.ReadSingle();
            float dropDur = r.ReadSingle();
            float dropH = r.ReadSingle();
            float dmg = r.ReadSingle();
            float stun = r.ReadSingle();
            var dropPos = new Vector2(r.ReadSingle(), r.ReadSingle());
            if (stage > StageFalling
                || !float.IsFinite(banishDur) || banishDur < 0f || banishDur > 60f
                || !float.IsFinite(dropDur) || !(dropDur > 0f && dropDur <= 10f)
                || !float.IsFinite(dropH) || dropH < 0f || dropH > 10000f
                || !float.IsFinite(dmg) || dmg < 0f || dmg > 100000f
                || !float.IsFinite(stun) || stun < 0f || stun > 30f
                || !Simulation.IsFinite(dropPos))
                throw new InvalidDataException("Bad TohnoVoidBanishModifier.");

            Stage = stage;
            BanishDuration = banishDur;
            DropDuration = dropDur;
            DropStartHeight = dropH;
            SlamDamageRaw = dmg;
            SlamStunDuration = stun;
            DropPos = dropPos;
        }
    }
}
