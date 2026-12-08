using System;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    /// <summary>
    /// Metal Bat W (metal_bat_w — Street Toss / «Использование окружения»):
    /// Steerable 0.20 s cast (accelerated by Fighting Spirit), 2 charges (3 w/ White 6 Pitch King), 6.0 s recharge.
    /// Pops an urban street object straight up in front of Metal Bat for 1.0 s (or a cast-iron manhole cover when
    /// cast on a Fuyuki road!). By default the airborne object has no shield; with Pitch King it acts as a LVL 1
    /// shield blocking incoming projectiles, dashes, and skills. Batting it turns it into a fast projectile that
    /// shatters on hitting an enemy or stays permanently where it lands if it misses.
    /// </summary>
    public sealed class MetalBatW : Ability, IChargeAbility
    {
        public const string Name = "metal_bat_w";
        public const int CueToss = 1;

        static readonly MapPropKind[] TossPool =
        {
            MapPropKind.TrashBin,
            MapPropKind.Tire,
            MapPropKind.Crate,
            MapPropKind.Hydrant,
            MapPropKind.Cone,
            MapPropKind.VendingMachine,
        };

        public int ShieldLevel { get; private set; } = 0;
        public int MaxCharges { get; private set; } = 2;
        public float ChargeRestoreTime { get; private set; } = 6.0f;
        public float TossForwardOffset { get; private set; } = 135f;
        public float AirDuration { get; private set; } = 1.0f;
        public float PeakHeight { get; private set; } = 195f;

        public int Charges { get; private set; } = 2;
        public float ChargeRestoreRemaining { get; private set; }
        public byte TossVariant { get; private set; }
        float lastChargeRestoreTotal = 6.0f;

        public static MetalBatW Of(Unit unit) => unit?.FindAbility<MetalBatW>();

        public static MetalBatW FromData()
        {
            var kv = HeroData.Ability(Name);
            var v = Kv1.Block(kv, "AbilityValues");
            int maxCharges = Math.Clamp((int)Kv1.Float(v, "max_charges", 2f), 1, 8);
            float restore = Math.Max(0.5f, Kv1.Float(v, "charge_restore_time", 6.0f));
            return new MetalBatW
            {
                ShieldLevel = Math.Clamp((int)Kv1.Float(kv, "CombatLevel", 0f), 0, 5),
                CastTime = Kv1.Float(v, "custom_cast_time", 0.20f),
                Cooldown = Kv1.Float(v, "custom_cooldown", 0.25f),
                MaxCharges = maxCharges,
                Charges = maxCharges,
                ChargeRestoreTime = restore,
                lastChargeRestoreTotal = restore,
                TossForwardOffset = Math.Max(60f, Kv1.Float(v, "toss_forward_offset", 135f)),
                AirDuration = Math.Max(0.25f, Kv1.Float(v, "air_duration", 1.0f)),
                PeakHeight = Math.Max(40f, Kv1.Float(v, "peak_height", 195f)),
            };
        }

        public static MapPropKind PickTossKind(byte index) => TossPool[index % TossPool.Length];

        /// <summary>Returns <see cref="MapPropKind.Manhole"/> when cast on a Fuyuki road; otherwise picks from the street clutter pool.</summary>
        public static MapPropKind ResolveTossKindForSurface(Simulation sim, Vector2 spawnPos, Vector2 casterPos, ref byte variant)
        {
            if (sim?.Nav != null && sim.Nav.IsLoaded
                && (sim.Nav.IsRoadPoint(spawnPos.X, spawnPos.Y) || sim.Nav.IsRoadPoint(casterPos.X, casterPos.Y)))
            {
                return MapPropKind.Manhole;
            }
            var kind = PickTossKind(variant);
            variant = (byte)((variant + 1) % TossPool.Length);
            return kind;
        }

        public int EffectiveMaxCharges(Unit caster) =>
            MaxCharges + (MetalBatTalents.HasPitchKing(caster) ? MetalBatTalents.PitchKingBonusCharges : 0);

        public float EffectiveChargeRestoreTime(Unit caster) =>
            Math.Max(1.0f, ChargeRestoreTime) * (caster?.CooldownMultiplier ?? 1f);

        public static int ResolveAirborneShieldLevel(Unit caster, int baseShieldLevel = 0)
        {
            int raw = baseShieldLevel + (MetalBatTalents.HasPitchKing(caster) ? MetalBatTalents.PitchKingShieldLevel : 0);
            return raw > 0 ? Simulation.BoostDefenseLevel(caster, raw) : 0;
        }

        public int EffectiveShieldLevel(Unit caster) => ResolveAirborneShieldLevel(caster, ShieldLevel);

        protected override float MinCastTime => CastTime * MetalBatD.MinCastSpeedScale;
        public override float CastTimeFor(Unit caster) => CastTime * MetalBatD.CastTimeScaleFor(caster);
        public override float CastAnimationRateScale(Unit caster) => MetalBatD.CastSpeedMultiplierFor(caster);

        public override int BaseCombatLevel => ShieldLevel;
        public override int EffectiveCombatLevel(Unit caster) => EffectiveShieldLevel(caster);
        public override DamageKind DamageKind => DamageKind.Magical;
        public override float RangeHint => TossForwardOffset;
        public override bool AimOnHudClick => true;
        public override bool CanSteerCast => true;
        public override (int current, int max) SlotCounter(Unit caster) => (Charges, EffectiveMaxCharges(caster));
        public override (float remaining, float total) ChargeCooldown =>
            ChargeRestoreRemaining > 0f ? (ChargeRestoreRemaining, lastChargeRestoreTotal) : (0f, 0f);

        protected internal override bool CanCast(Simulation sim, Unit caster) => Charges > 0;

        protected internal override void OnCastStart(Simulation sim, Unit caster)
        {
            if (Simulation.TryDirection(caster.Position, caster.CastTarget.Point, out var dir, out _))
                Simulation.Face(caster, dir, instant: true);
        }

        protected internal override bool OnCastAim(Simulation sim, Unit caster, Vector2 point)
        {
            if (!Simulation.TryDirection(caster.Position, point, out var dir, out _)) return false;
            Simulation.Face(caster, dir, instant: false);
            caster.CastTarget = CastTarget.At(point);
            return true;
        }

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            int max = EffectiveMaxCharges(caster);
            float restoreTotal = EffectiveChargeRestoreTime(caster);
            lastChargeRestoreTotal = restoreTotal;
            if (sim.Wtf)
            {
                Charges = max;
                ChargeRestoreRemaining = 0f;
            }
            else
            {
                if (Charges >= max) ChargeRestoreRemaining = restoreTotal;
                Charges = Math.Max(0, Charges - 1);
            }

            var dir = Simulation.SafeDirection(caster.Position, target.Point, caster.Facing, out _);
            Simulation.Face(caster, dir, instant: true);

            var spawnPos = caster.Position + dir * TossForwardOffset;
            byte variant = TossVariant;
            var kind = ResolveTossKindForSurface(sim, spawnPos, caster.Position, ref variant);
            TossVariant = variant;

            float yaw = MathF.Atan2(dir.Y, dir.X);
            byte shieldLvl = (byte)Math.Clamp(EffectiveShieldLevel(caster), 0, 5);
            sim.SpawnAirborneProp(caster, kind, spawnPos, yaw, AirDuration, PeakHeight, shieldLvl);

            sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, caster.abilities.IndexOf(this),
                position: spawnPos, secondaryId: CueToss);
        }

        internal void SyncTalents(Unit caster, bool grantBonusCharge)
        {
            int max = EffectiveMaxCharges(caster);
            float total = EffectiveChargeRestoreTime(caster);
            lastChargeRestoreTotal = total;
            if (grantBonusCharge)
                Charges = Math.Min(max, Charges + MetalBatTalents.PitchKingBonusCharges);
            else if (Charges > max)
                Charges = max;

            if (Charges >= max) ChargeRestoreRemaining = 0f;
            else if (ChargeRestoreRemaining <= 0f) ChargeRestoreRemaining = total;
            else if (ChargeRestoreRemaining > total) ChargeRestoreRemaining = total;
        }

        public float RefillCharges(Unit caster = null)
        {
            int max = EffectiveMaxCharges(caster);
            float total = EffectiveChargeRestoreTime(caster);
            lastChargeRestoreTotal = total;
            int missing = Math.Max(0, max - Charges);
            float restored = missing > 0
                ? (ChargeRestoreRemaining > 0f ? ChargeRestoreRemaining : total) + Math.Max(0, missing - 1) * total
                : 0f;
            Charges = max;
            ChargeRestoreRemaining = 0f;
            return restored;
        }

        void StepCharges(Simulation sim, Unit caster, float cdDt)
        {
            int max = EffectiveMaxCharges(caster);
            float total = EffectiveChargeRestoreTime(caster);
            lastChargeRestoreTotal = total;
            if (sim.Wtf)
            {
                Charges = max;
                ChargeRestoreRemaining = 0f;
                return;
            }
            if (Charges >= max)
            {
                Charges = max;
                ChargeRestoreRemaining = 0f;
                return;
            }
            if (ChargeRestoreRemaining <= 0f) ChargeRestoreRemaining = total;
            ChargeRestoreRemaining -= cdDt;
            while (Charges < max && ChargeRestoreRemaining <= 1e-4f)
            {
                Charges++;
                if (Charges < max) ChargeRestoreRemaining += total;
                else ChargeRestoreRemaining = 0f;
            }
        }

        internal override void StepWhileDead(Simulation sim, Unit caster, float dt) =>
            StepCharges(sim, caster, Simulation.TickDt * caster.TimeScaleFor(TimeChannel.Cooldown));

        internal override void StepAbility(Simulation sim, Unit caster, float dt, float cdDt) =>
            StepCharges(sim, caster, cdDt);

        internal override void CancelActive(Simulation sim, Unit caster)
        {
            if (caster?.Casting == this) sim?.CancelCast(caster, startCooldown: false);
        }

        internal override void OnRoundReset(Simulation sim, Unit caster)
        {
            CancelActive(sim, caster);
            Charges = EffectiveMaxCharges(caster);
            ChargeRestoreRemaining = 0f;
            TossVariant = 0;
        }

        internal override bool HasSnapshotState =>
            Charges != MaxCharges || ChargeRestoreRemaining > 0f || TossVariant != 0;

        internal override void WriteState(BinaryWriter w)
        {
            w.Write(Charges);
            w.Write(ChargeRestoreRemaining);
            w.Write(TossVariant);
        }

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            Charges = r.ReadInt32();
            ChargeRestoreRemaining = r.ReadSingle();
            TossVariant = r.ReadByte();
            if (Charges < 0 || Charges > 10 || !(ChargeRestoreRemaining >= 0f && ChargeRestoreRemaining <= 60f))
                throw new InvalidDataException("Bad MetalBatW snapshot state.");
        }

        internal override void ResetSnapshotState()
        {
            Charges = MaxCharges;
            ChargeRestoreRemaining = 0f;
            TossVariant = 0;
        }
    }
}
