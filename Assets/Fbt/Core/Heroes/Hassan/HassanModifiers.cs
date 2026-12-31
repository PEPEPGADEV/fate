using System;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    /// <summary>
    /// Hassan's signature neurotoxin tainting an enemy's current HP pool (<see cref="PoisonedHp"/>):
    /// renders as purple poisoned health on overhead HP bars, is undispellable by both Basic and Strong Dispel,
    /// is cleansed 1:1 first by incoming heals (or natural decay after <see cref="TotalDecayDelay"/>),
    /// ticks non-lethal internal chip every 0.5 s without ever proccing <see cref="ReactionCharmModifier"/> or killing below 1 HP,
    /// and reveals Heartbreak-ready targets through Fog of War within <see cref="SenseRadius"/>.
    /// </summary>
    public sealed class HassanPoisonModifier : Modifier
    {
        public const float TickInterval = 0.5f;
        public const int MaxStacks = 99;

        public float PoisonedHp;
        public int Stacks = 1;
        public float DecayDelayRemaining;
        public float TotalDecayDelay = 4.5f;
        public float DecayPerSecond = 110f;
        public float TickDps = 5f;
        public float TickTimer = TickInterval;
        public float SenseRadius = 1600f;

        public float EffectiveTickDps =>
            TickDps
            * Math.Max(1, Stacks)
            * (HassanTalents.Has(Caster, HassanTalents.ShitCoatedKnives) ? HassanTalents.ShitKnivesTickDpsMult : 1f);

        public float EffectiveSlowPercent =>
            EffectivePoisonedHp > 0.5f && Stacks > 0 && HassanTalents.Has(Caster, HassanTalents.ShitCoatedKnives)
                ? Math.Min(HassanTalents.ShitKnivesMaxSlowPct, Stacks * HassanTalents.ShitKnivesSlowPerStackPct)
                : 0f;

        public override float MoveSpeedPercent => -EffectiveSlowPercent;

        public float EffectivePoisonedHp =>
            Parent != null && Parent.IsAlive ? Math.Clamp(PoisonedHp, 0f, Parent.Health) : 0f;

        public bool IsHeartbreakReady =>
            Parent != null && Parent.IsAlive && PoisonedHp >= Math.Max(1f, Parent.Health - 1f);

        public bool IsDebuff => true;
        public override float PoisonedHealthAmount => EffectivePoisonedHp;
        public override bool CanDispel(bool strong, bool buffs, bool debuffs) => false;
        internal override bool RemovedOnCasterLoadoutChange => true;

        internal override int DamageRecapAbilityIndex(Unit caster)
        {
            var hd = HassanD.Of(caster);
            return hd != null && caster != null ? caster.abilities.IndexOf(hd) : -1;
        }

        public static HassanPoisonModifier Of(Unit unit) => unit?.FindModifier<HassanPoisonModifier>();

        public override bool RevealsParentThroughFogToTeam(int viewerTeam) =>
            IsHeartbreakReady
            && Caster != null
            && Caster.IsAlive
            && Parent != null
            && Caster.Team == viewerTeam
            && Vector2.DistanceSquared(Caster.Position, Parent.Position) <= SenseRadius * SenseRadius;

        internal override float AbsorbIncomingHeal(Simulation sim, Unit target, float amount)
        {
            if (!(amount > 0f) || PoisonedHp <= 0f || target == null || !target.IsAlive)
                return 0f;

            PoisonedHp = Math.Min(PoisonedHp, target.Health);
            float cleanseRatio = HassanTalents.Has(Caster, HassanTalents.ShitCoatedKnives)
                ? HassanTalents.ShitKnivesHealCleanseEfficiency
                : 1.0f;
            float maxCleanse = amount * cleanseRatio;
            float cleansedPoison = Math.Min(PoisonedHp, maxCleanse);
            float consumedHeal = cleanseRatio > 1e-4f ? Math.Min(amount, cleansedPoison / cleanseRatio) : amount;
            PoisonedHp -= cleansedPoison;
            if (PoisonedHp <= 0.5f)
            {
                PoisonedHp = 0f;
                Stacks = 0;
                Remaining = 0f;
            }
            return consumedHeal;
        }

        internal override bool StepModifier(Simulation sim, Unit unit, float dt, ref bool syncTime)
        {
            if (unit == null || !unit.IsAlive)
            {
                PoisonedHp = 0f;
                Stacks = 0;
                Remaining = 0f;
                return true;
            }

            PoisonedHp = Math.Min(PoisonedHp, unit.Health);
            if (DecayDelayRemaining > 0f)
            {
                DecayDelayRemaining = Math.Max(0f, DecayDelayRemaining - dt);
            }
            else if (DecayPerSecond > 0f)
            {
                PoisonedHp = Math.Max(0f, PoisonedHp - DecayPerSecond * dt);
            }

            if (PoisonedHp <= 0.5f)
            {
                PoisonedHp = 0f;
                Stacks = 0;
                Remaining = 0f;
                return true;
            }

            Remaining = 999f;
            TickTimer -= dt;
            int guard = 0;
            while (TickTimer <= 1e-5f && guard++ < 8)
            {
                TickTimer += TickInterval;
                float effectiveDps = EffectiveTickDps;
                if (sim != null && sim.IsAuthority && effectiveDps > 0f && unit.IsAlive && unit.Health > 1f
                    && sim.CanAffect(Caster, unit, isDirect: false))
                {
                    float mr = Math.Clamp(unit.MagicResistance, -1f, 0.95f);
                    float rawChip = effectiveDps * TickInterval * (1f - mr);
                    float maxNonLethal = Math.Max(0f, unit.Health - 1f);
                    float chip = Math.Min(rawChip, maxNonLethal);
                    if (chip > 1e-4f)
                    {
                        int dIdx = DamageRecapAbilityIndex(Caster);
                        using (sim.BeginDamageScope(dIdx, DamageSourceKind.DamageOverTime))
                        {
                            sim.ApplyStoredDamage(Caster, unit, chip, bypassInvulnerability: false, isDirect: false,
                                breaksInvisibility: false, triggerReactions: false);
                        }
                        PoisonedHp = Math.Min(PoisonedHp, unit.Health);
                    }
                }
            }
            if (TickTimer < 0f) TickTimer = TickInterval;

            if (PoisonedHp <= 0.5f)
            {
                PoisonedHp = 0f;
                Stacks = 0;
                Remaining = 0f;
                return true;
            }
            return false;
        }

        internal override void Write(BinaryWriter w)
        {
            w.Write(PoisonedHp);
            w.Write((byte)Math.Clamp(Stacks, 0, MaxStacks));
            w.Write(DecayDelayRemaining);
            w.Write(TotalDecayDelay);
            w.Write(DecayPerSecond);
            w.Write(TickDps);
            w.Write(TickTimer);
            w.Write(SenseRadius);
        }

        internal override void Read(BinaryReader r)
        {
            PoisonedHp = r.ReadSingle();
            byte stacks = r.ReadByte();
            DecayDelayRemaining = r.ReadSingle();
            TotalDecayDelay = r.ReadSingle();
            DecayPerSecond = r.ReadSingle();
            TickDps = r.ReadSingle();
            TickTimer = r.ReadSingle();
            SenseRadius = r.ReadSingle();
            if (!(PoisonedHp >= 0f && PoisonedHp <= 100000f)
                || stacks > MaxStacks
                || !(DecayDelayRemaining >= 0f && DecayDelayRemaining <= 60f)
                || !(TotalDecayDelay >= 0f && TotalDecayDelay <= 60f)
                || !(DecayPerSecond >= 0f && DecayPerSecond <= 5000f)
                || !(TickDps >= 0f && TickDps <= 2000f)
                || !(TickTimer >= 0f && TickTimer <= 10f)
                || !(SenseRadius >= 0f && SenseRadius <= 15000f))
                throw new InvalidDataException("Bad HassanPoisonModifier.");
            Stacks = stacks;
        }
    }

    /// <summary>
    /// Hassan W / T — Wall Perch («Хватка за стену»): elevates Hassan onto a wall edge while allowing free Q throws,
    /// W2 rebounds, or walking off the wall (clearing automatically if Hassan moves > 80 u away or is stunned/displaced).
    /// </summary>
    public sealed class HassanWallPerchModifier : Modifier
    {
        public float TotalDuration = 3.0f;
        public float PerchHeight = 240f;
        public Vector2 PerchOrigin;

        public override float VerticalOffset => PerchHeight;
        public override bool Roots => false;
        public override bool CanDispel(bool strong, bool buffs, bool debuffs) => false;
        internal override bool RemovedOnDisplace(Ability source) => true;

        public override bool DisablesAbilitySlot(Unit parent, int abilityIndex, Ability activeAbility)
        {
            if (parent == null) return false;
            Ability ab = activeAbility;
            if (ab == null && (uint)abilityIndex < (uint)parent.Abilities.Count)
                ab = parent.Abilities[abilityIndex];
            if (ab is HassanWRecast)
                return false;
            if (ab is HassanW hw)
                return !(hw.RecastOpen && hw.RecastRemaining > 0f);
            if (ab is HassanQ)
                return HassanW.Of(parent)?.IsWallQExhausted(parent) == true;
            return true;
        }

        public override string CastBlockReason(Simulation sim, Unit parent, Ability ability, CastTarget target) =>
            ability is HassanQ ? "ВЕЕР ИСПОЛЬЗОВАН" : "НА СТЕНЕ";

        public static HassanWallPerchModifier Of(Unit unit) => unit?.FindModifier<HassanWallPerchModifier>();

        internal override bool StepModifier(Simulation sim, Unit unit, float dt, ref bool syncTime)
        {
            if (unit == null || !unit.IsAlive || Simulation.IsEffectivelyStunned(unit) || unit.Knockback != null
                || Vector2.DistanceSquared(unit.Position, PerchOrigin) > 80f * 80f)
                return true;
            return base.StepModifier(sim, unit, dt, ref syncTime);
        }

        internal override void Write(BinaryWriter w)
        {
            w.Write(TotalDuration);
            w.Write(PerchHeight);
            w.Write(PerchOrigin.X);
            w.Write(PerchOrigin.Y);
        }

        internal override void Read(BinaryReader r)
        {
            TotalDuration = r.ReadSingle();
            PerchHeight = r.ReadSingle();
            PerchOrigin = new Vector2(r.ReadSingle(), r.ReadSingle());
            if (!(TotalDuration > 0f && TotalDuration <= 30f)
                || !(PerchHeight >= 0f && PerchHeight <= 1000f)
                || !Simulation.IsFinite(PerchOrigin))
                throw new InvalidDataException("Bad HassanWallPerchModifier.");
        }
    }

    /// <summary>Short combat wind-camouflage buff (Zouken's Flesh survival, Cursed Transplant talent shroud, &amp; D2 decoy clone optical camouflage).</summary>
    public sealed class HassanWindCloakModifier : Modifier
    {
        public float TotalDuration = 2.0f;
        public bool BreakOnDamage = true;

        public override bool GrantsCamouflage => !HassanT.IsOwnerInCloud(Parent);
        public override bool GrantsCamouflageDirectOnly => BreakOnDamage && GrantsCamouflage;
        internal override bool RemovedOnDealDamage => false;
        internal override bool RemovedOnDamage(Unit source, float dealtDamage) => BreakOnDamage && dealtDamage > 0f;
        public override bool CanDispel(bool strong, bool buffs, bool debuffs) => buffs;

        public static HassanWindCloakModifier Of(Unit unit) => unit?.FindModifier<HassanWindCloakModifier>();

        internal override void Write(BinaryWriter w)
        {
            w.Write(TotalDuration);
            w.Write(BreakOnDamage);
        }

        internal override void Read(BinaryReader r)
        {
            TotalDuration = r.ReadSingle();
            BreakOnDamage = r.ReadBoolean();
            if (!(TotalDuration > 0f && TotalDuration <= 30f))
                throw new InvalidDataException("Bad HassanWindCloakModifier.");
        }
    }

    /// <summary>
    /// Hassan R — Zabaniya: Delusional Heartbeat ethereal mirror-heart mark applied on arm touch.
    /// Does not deal damage or slow on its own; marks the victim during the 1.0 s arming delay and
    /// unlimited-range recast window while revealing their heartbeat through Fog of War.
    /// Cannot be dispelled directly (Strong Dispel cleanses <see cref="HassanPoisonModifier"/> 100% instead).
    /// </summary>
    public sealed class HassanZabaniyaLinkModifier : Modifier
    {
        public float TotalDuration = 7.0f;
        public float ArmingRemaining = 1.0f;

        public bool IsArmed => ArmingRemaining <= Simulation.Epsilon;
        public bool IsDebuff => true;
        public override bool RevealsParentThroughFogToTeam(int viewerTeam) => Caster != null && Caster.Team == viewerTeam;
        public override bool CanDispel(bool strong, bool buffs, bool debuffs) => false;
        internal override bool RemovedOnCasterLoadoutChange => true;

        public static HassanZabaniyaLinkModifier Of(Unit unit) => unit?.FindModifier<HassanZabaniyaLinkModifier>();

        internal override bool StepModifier(Simulation sim, Unit unit, float dt, ref bool syncTime)
        {
            if (ArmingRemaining > 0f)
                ArmingRemaining = Math.Max(0f, ArmingRemaining - dt);
            return base.StepModifier(sim, unit, dt, ref syncTime);
        }

        internal override void Write(BinaryWriter w)
        {
            w.Write(TotalDuration);
            w.Write(ArmingRemaining);
        }

        internal override void Read(BinaryReader r)
        {
            TotalDuration = r.ReadSingle();
            ArmingRemaining = r.ReadSingle();
            if (!(TotalDuration > 0f && TotalDuration <= 30f)
                || !(ArmingRemaining >= 0f && ArmingRemaining <= 10f))
                throw new InvalidDataException("Bad HassanZabaniyaLinkModifier.");
        }
    }

    /// <summary>
    /// Hassan G Phase 1 — Delusional Illusion silent stalking: True Invisibility (ignores True Sight),
    /// +300 movement speed (raising the speed cap accordingly), slow immunity, and free pathing until touching a victim.
    /// </summary>
    public sealed class HassanDelusionStalkModifier : Modifier
    {
        public float TotalDuration = 5.0f;
        public float BonusMoveSpeed = 300f;

        public override bool GrantsUncancelableInvisibility => true;
        public override bool IgnoresTrueSight => true;
        public override bool GrantsFreePathing => true;
        public override float MoveSpeedBonus => BonusMoveSpeed;
        public override float MoveSpeedCap => Math.Max(900f, (Parent?.MoveSpeed ?? 350f) + BonusMoveSpeed + 100f);
        public override bool IgnoresMoveSpeedSlows => true;
        public override bool CanDispel(bool strong, bool buffs, bool debuffs) => false;

        public static HassanDelusionStalkModifier Of(Unit unit) => unit?.FindModifier<HassanDelusionStalkModifier>();

        internal override void Write(BinaryWriter w)
        {
            w.Write(TotalDuration);
            w.Write(BonusMoveSpeed);
        }

        internal override void Read(BinaryReader r)
        {
            TotalDuration = r.ReadSingle();
            BonusMoveSpeed = r.ReadSingle();
            if (!(TotalDuration > 0f && TotalDuration <= 30f)
                || !(BonusMoveSpeed >= 0f && BonusMoveSpeed <= 1500f))
                throw new InvalidDataException("Bad HassanDelusionStalkModifier.");
        }
    }

    /// <summary>
    /// Hassan G Phase 2 — Delusional Illusion mind possession: traps the victim player inside a seamless local
    /// hallucination (<see cref="GrantsLocalDelusionIllusion"/>) while Hassan pilots their real unit for 5 s,
    /// attacking only Hassan's enemies (the victim's own allies), blocking G combo and all items except
    /// shop pig bricks (<see cref="ItemId.PigBrick"/> / <see cref="ItemId.PigBrickPoint"/>).
    /// </summary>
    public sealed class HassanDelusionPossessionModifier : Modifier
    {
        public const float DecayLeadSeconds = 2.5f;
        internal const float RemainingGraceBuffer = 0.25f;

        public float TotalDuration = 5.0f;
        public int PossessorId = -1;
        public int PossessorTeam = -1;
        public byte SessionId = 1;

        public override int PossessorHeroId => PossessorId;
        public override int OutgoingHostileTeam => PossessorTeam;
        public override bool GrantsLocalDelusionIllusion => true;
        public override byte DelusionSessionId => SessionId;
        public override float DelusionDecayRemaining => Math.Max(0f, Remaining - RemainingGraceBuffer);
        public override float DelusionDecayLeadTime => DecayLeadSeconds;
        public override bool BlocksComboAbilities => true;
        public override bool BlocksItemUse(ItemId id) => id != ItemId.PigBrick && id != ItemId.PigBrickPoint;
        public override bool IgnoresGroundObjectTriggers => true;
        public override bool CanDispel(bool strong, bool buffs, bool debuffs) => false;
        internal override bool RemovedOnCasterLoadoutChange => true;

        public static HassanDelusionPossessionModifier Of(Unit unit) => unit?.FindModifier<HassanDelusionPossessionModifier>();

        internal override bool StepModifier(Simulation sim, Unit unit, float dt, ref bool syncTime)
        {
            if (unit == null || !unit.IsAlive)
                return true;
            var poss = sim?.GetUnit(PossessorId);
            var combo = HassanCombo.Of(poss);
            if (poss == null || !poss.IsAlive || combo == null
                || combo.Stage != HassanComboStage.Possessing
                || combo.TargetUnitId != unit.Id)
            {
                return true;
            }
            return base.StepModifier(sim, unit, dt, ref syncTime);
        }

        internal override void Write(BinaryWriter w)
        {
            w.Write(TotalDuration);
            w.Write((short)PossessorId);
            w.Write((sbyte)PossessorTeam);
            w.Write(SessionId);
        }

        internal override void Read(BinaryReader r)
        {
            TotalDuration = r.ReadSingle();
            int possId = r.ReadInt16();
            int possTeam = r.ReadSByte();
            byte sess = r.ReadByte();
            if (!(TotalDuration > 0f && TotalDuration <= 30f)
                || possId < -1 || possTeam < -1 || possTeam > 8)
                throw new InvalidDataException("Bad HassanDelusionPossessionModifier.");
            PossessorId = possId;
            PossessorTeam = possTeam;
            SessionId = sess;
        }
    }

    /// <summary>Hassan G Phase 3 — undispellable combo execution hold while Hassan emerges behind the victim and pierces their heart.</summary>
    public sealed class HassanComboHoldModifier : Modifier
    {
        public float TotalDuration = 0.75f;

        public bool IsDebuff => true;
        public override bool BlocksActions => true;
        public override bool Roots => true;
        public override bool Silences => true;
        public override bool Disarms => true;
        public override bool DisablesTeleport => true;
        public override bool Anchors => true;
        public override bool IgnoresGroundObjectTriggers => true;
        public override bool CanDispel(bool strong, bool buffs, bool debuffs) => false;

        public static HassanComboHoldModifier Of(Unit unit) => unit?.FindModifier<HassanComboHoldModifier>();

        internal override void Write(BinaryWriter w) => w.Write(TotalDuration);

        internal override void Read(BinaryReader r)
        {
            TotalDuration = r.ReadSingle();
            if (!(TotalDuration > 0f && TotalDuration <= 30f))
                throw new InvalidDataException("Bad HassanComboHoldModifier.");
        }
    }

    /// <summary>
    /// Hassan G post-combo safety recovery on the surviving victim:
    /// grants brief post-combo invulnerability (<see cref="InvulnRemaining"/>, default 0.5 s) and
    /// extended immunity to activating ground/world proximity objects (<see cref="TrapImmunityRemaining"/>,
    /// default 3.0 s) so victims walked onto Strashilkas, Squashes, or traps during possession can safely escape.
    /// </summary>
    public sealed class HassanComboRecoveryModifier : Modifier
    {
        public float InvulnRemaining = 0.5f;
        public float InvulnTotal = 0.5f;
        public float TrapImmunityRemaining = 3.0f;
        public float TrapImmunityTotal = 3.0f;

        public override bool GrantsProtection => InvulnRemaining > Simulation.Epsilon;
        public override bool IgnoresGroundObjectTriggers => TrapImmunityRemaining > Simulation.Epsilon;
        public override bool CanDispel(bool strong, bool buffs, bool debuffs) => false;

        public static HassanComboRecoveryModifier Of(Unit unit) => unit?.FindModifier<HassanComboRecoveryModifier>();

        internal override bool StepModifier(Simulation sim, Unit unit, float dt, ref bool syncTime)
        {
            if (InvulnRemaining > 0f)
                InvulnRemaining = Math.Max(0f, InvulnRemaining - dt);
            if (TrapImmunityRemaining > 0f)
                TrapImmunityRemaining = Math.Max(0f, TrapImmunityRemaining - dt);
            return base.StepModifier(sim, unit, dt, ref syncTime);
        }

        internal override void Write(BinaryWriter w)
        {
            w.Write(InvulnRemaining);
            w.Write(InvulnTotal);
            w.Write(TrapImmunityRemaining);
            w.Write(TrapImmunityTotal);
        }

        internal override void Read(BinaryReader r)
        {
            InvulnRemaining = r.ReadSingle();
            InvulnTotal = r.ReadSingle();
            TrapImmunityRemaining = r.ReadSingle();
            TrapImmunityTotal = r.ReadSingle();
            if (!(InvulnRemaining >= 0f && InvulnRemaining <= 30f)
                || !(InvulnTotal >= 0f && InvulnTotal <= 30f)
                || !(TrapImmunityRemaining >= 0f && TrapImmunityRemaining <= 30f)
                || !(TrapImmunityTotal >= 0f && TrapImmunityTotal <= 30f))
                throw new InvalidDataException("Bad HassanComboRecoveryModifier.");
        }
    }

    /// <summary>
    /// Hassan D2 — Hidden inside the dropped ground cloak: True Invisibility (ignores True Sight)
    /// and free pathing so passing enemies do not body-block against the hidden assassin.
    /// </summary>
    public sealed class HassanCloakHideModifier : Modifier
    {
        public float TotalDuration = 6.0f;

        public override bool GrantsUncancelableInvisibility => true;
        public override bool IgnoresTrueSight => true;
        public override bool GrantsFreePathing => true;
        public override bool CanDispel(bool strong, bool buffs, bool debuffs) => false;

        public static HassanCloakHideModifier Of(Unit unit) => unit?.FindModifier<HassanCloakHideModifier>();

        internal override void Write(BinaryWriter w) => w.Write(TotalDuration);

        internal override void Read(BinaryReader r)
        {
            TotalDuration = r.ReadSingle();
            if (!(TotalDuration > 0f && TotalDuration <= 30f))
                throw new InvalidDataException("Bad HassanCloakHideModifier.");
        }
    }

    /// <summary>
    /// Hassan D1 — Brief invulnerability window upon shedding the cloak and dashing away.
    /// Grants standard <see cref="Modifier.GrantsProtection"/> (blocks damage, CC, grabs, and projectiles;
    /// pierced only by <see cref="ProjectileParams.BypassInvulnerability"/>).
    /// </summary>
    public sealed class HassanCloakInvulnModifier : Modifier
    {
        public float TotalDuration = 1.0f;

        public override bool GrantsProtection => true;
        public override bool CanDispel(bool strong, bool buffs, bool debuffs) => buffs && strong;

        public static HassanCloakInvulnModifier Of(Unit unit) => unit?.FindModifier<HassanCloakInvulnModifier>();

        internal override void Write(BinaryWriter w) => w.Write(TotalDuration);

        internal override void Read(BinaryReader r)
        {
            TotalDuration = r.ReadSingle();
            if (!(TotalDuration > 0f && TotalDuration <= 30f))
                throw new InvalidDataException("Bad HassanCloakInvulnModifier.");
        }
    }

    /// <summary>
    /// Hassan R2 — Cardiac Collapse («Разрыв сердца»): severe post-detonation debuff inflicted when
    /// Hassan crushes the victim's Ethereal Mirror-Heart. Heavy slow, reduced outgoing damage,
    /// amplified incoming damage, severe healing reduction, and fog reveal (Strong Dispel only).
    /// </summary>
    public sealed class HassanZabaniyaCurseModifier : Modifier
    {
        public float TotalDuration = 4.0f;
        public float SlowPercent = 35f;
        public float OutgoingDamagePenaltyPercent = -25f;
        public float IncomingDamageAmp = 20f;
        public float HealReductionPercent = 75f;

        public bool IsDebuff => true;
        public override float MoveSpeedPercent => -SlowPercent;
        public override float OutgoingDamagePercent => OutgoingDamagePenaltyPercent;
        public override float IncomingDamageAmpPercent => IncomingDamageAmp;
        public override float IncomingHealingReductionPercent => HealReductionPercent;
        public override bool RevealsParentThroughFogToTeam(int viewerTeam) => Caster != null && Caster.Team == viewerTeam;
        public override bool CanDispel(bool strong, bool buffs, bool debuffs) => debuffs && strong;
        internal override bool RemovedOnCasterLoadoutChange => true;

        public static HassanZabaniyaCurseModifier Of(Unit unit) => unit?.FindModifier<HassanZabaniyaCurseModifier>();

        internal override void Write(BinaryWriter w)
        {
            w.Write(TotalDuration);
            w.Write(SlowPercent);
            w.Write(OutgoingDamagePenaltyPercent);
            w.Write(IncomingDamageAmp);
            w.Write(HealReductionPercent);
        }

        internal override void Read(BinaryReader r)
        {
            TotalDuration = r.ReadSingle();
            SlowPercent = r.ReadSingle();
            OutgoingDamagePenaltyPercent = r.ReadSingle();
            IncomingDamageAmp = r.ReadSingle();
            HealReductionPercent = r.ReadSingle();
            if (!(TotalDuration > 0f && TotalDuration <= 30f)
                || !(SlowPercent >= 0f && SlowPercent <= 100f)
                || !(OutgoingDamagePenaltyPercent >= -100f && OutgoingDamagePenaltyPercent <= 0f)
                || !(IncomingDamageAmp >= 0f && IncomingDamageAmp <= 200f)
                || !(HealReductionPercent >= 0f && HealReductionPercent <= 100f))
                throw new InvalidDataException("Bad HassanZabaniyaCurseModifier.");
        }
    }

    /// <summary>
    /// Hassan T — Sand Vortex Field («Песчаный вихрь») enemy aura debuff:
    /// reduces movement speed ONLY (no turn/dash/cast slow) and narrows vision radius while inside the sand cloud.
    /// </summary>
    public sealed class HassanSandCloudDebuffModifier : Modifier
    {
        public float SlowPercent = 20f;
        public float VisionReduction = 300f;

        public bool IsDebuff => true;
        public override float MoveSpeedPercent => -SlowPercent;
        public override float VisionRadiusBonus => -VisionReduction;
        public override bool CanDispel(bool strong, bool buffs, bool debuffs) => false;
        internal override bool RemovedOnCasterLoadoutChange => true;

        public static HassanSandCloudDebuffModifier Of(Unit unit) => unit?.FindModifier<HassanSandCloudDebuffModifier>();

        internal override void Write(BinaryWriter w)
        {
            w.Write(SlowPercent);
            w.Write(VisionReduction);
        }

        internal override void Read(BinaryReader r)
        {
            SlowPercent = r.ReadSingle();
            VisionReduction = r.ReadSingle();
            if (!(SlowPercent >= 0f && SlowPercent <= 100f)
                || !(VisionReduction >= 0f && VisionReduction <= 3000f))
                throw new InvalidDataException("Bad HassanSandCloudDebuffModifier.");
        }
    }
}
