using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    /// <summary>
    /// Yoshikage Kira W (kira_w — 100-Yen Coin Bomb / Pocket Change):
    /// Instant 0 s cast-while-moving coin toss with 3 charges (4 with <see cref="KiraTalents.PocketChange"/>).
    /// Remains usable even during Bites the Dust (<see cref="KiraCombo"/>) because Kira flicks coins with his own thumb.
    /// Exposes airborne flights via <see cref="CopyActiveFlights"/> for 3D parabolic View rendering, ricochets once off
    /// solid walls into a crisp secondary hop, and arms as a <see cref="KiraMineKind.Coin"/> anchor in <see cref="KiraD"/>.
    /// </summary>
    public sealed class KiraW : Ability, IChargeAbility, IPlacementLinkPreviewAbility
    {
        public const string Name = "kira_w";
        public const int MaxCoinsInFlight = 4;
        public const float TossSpawnOffset = 45f;

        struct CoinFlight
        {
            public Vector2 StartPosition;
            public Vector2 Position;
            public Vector2 Direction;
            public float Speed;
            public float TotalDistance;
            public float RemainingDistance;
            public bool Ricocheted;
        }

        public int CombatLevel { get; set; } = 1;
        public int MaxCharges { get; set; } = 3;
        public float ChargeRestoreTime { get; set; } = 7.0f;
        public float CastRange { get; set; } = 950f;
        public float FlightSpeed { get; set; } = 1450f;
        public float ArmDelay { get; set; } = 0.30f;
        public float CoinKnockbackDelay { get; set; } = KiraD.DefaultCoinKnockbackDelay;
        public float CoinDuration { get; set; } = 16.0f;
        public float CoinAlertRadius { get; set; } = 140f;
        public float CoinHitRadius { get; set; } = 56f;

        ChargePool charges = new ChargePool(3, 7.0f);
        readonly List<CoinFlight> flights = new List<CoinFlight>(MaxCoinsInFlight);
        bool pocketChangeSynced;
        int cachedMaxCharges = 3;

        public int Charges => charges.Charges;
        public float ChargeRestoreRemaining => charges.RestoreRemaining;
        public int InFlightCount => flights.Count;
        public int ActiveFlightCount => flights.Count;

        public static KiraW Of(Unit owner) => owner?.FindAbility<KiraW>();

        public static KiraW FromData()
        {
            int maxCharges = 3;
            float restore = 7.0f;
            var w = new KiraW
            {
                CombatLevel = 1,
                CastTime = 0f,
                Cooldown = 0.14f,
            };
            if (HeroData.HasAbility(Name))
            {
                var kv = HeroData.Ability(Name);
                var v = Kv1.Block(kv, "AbilityValues");
                maxCharges = Math.Clamp((int)Kv1.Float(v, "max_charges", 3f), 1, 8);
                restore = Math.Max(0.5f, Kv1.Float(v, "charge_restore_time", 7.0f));
                w.CombatLevel = (int)Kv1.Float(kv, "CombatLevel", 1f);
                w.CastTime = Kv1.Float(v, "custom_cast_time", 0f);
                w.Cooldown = Kv1.Float(v, "custom_cooldown", 0.14f);
                w.CastRange = Math.Max(150f, Kv1.Float(v, "cast_range", 950f));
                w.FlightSpeed = Math.Max(300f, Kv1.Float(v, "flight_speed", 1450f));
                w.ArmDelay = Math.Max(0f, Kv1.Float(v, "arm_delay", 0.30f));
                w.CoinKnockbackDelay = Math.Max(0f, Kv1.Float(v, "coin_knockback_delay", KiraD.DefaultCoinKnockbackDelay));
                w.CoinDuration = Math.Max(1f, Kv1.Float(v, "coin_duration", 16.0f));
                w.CoinAlertRadius = Math.Max(30f, Kv1.Float(v, "coin_alert_radius", 140f));
                w.CoinHitRadius = Math.Max(20f, Kv1.Float(v, "coin_hit_radius", 56f));
            }
            w.MaxCharges = maxCharges;
            w.ChargeRestoreTime = restore;
            w.charges = new ChargePool(maxCharges, restore);
            w.cachedMaxCharges = maxCharges;
            return w;
        }

        public int EffectiveMaxCharges(Unit caster) =>
            MaxCharges + (caster != null && caster.HasTalent(KiraTalents.PocketChange) ? KiraTalents.PocketChangeExtraCharges : 0);

        public float EffectiveChargeRestoreTime(Unit caster) =>
            Math.Max(0.5f, ChargeRestoreTime) * (caster?.CooldownMultiplier ?? 1f);

        public float EffectiveCastRange(Unit caster) =>
            CastRange + (caster != null && caster.HasTalent(KiraTalents.PocketChange) ? KiraTalents.PocketChangeBonusRange : 0f);

        public float EffectiveFlightSpeed(Unit caster) => FlightSpeed;

        public override int BaseCombatLevel => CombatLevel;
        public override int EffectiveCombatLevel(Unit caster) => Simulation.BoostWeakCombatLevel(caster, CombatLevel);
        public override DamageKind DamageKind => DamageKind.Magical;
        internal override AbilityMimicKind MimicKind => AbilityMimicKind.DelayedCut;
        public override float RangeHint => CastRange;
        public override float RangeHintFor(Unit caster) => EffectiveCastRange(caster);
        public override bool AimOnHudClick => true;
        internal override bool PreservesMoveOnCast => true;
        internal override bool AllowsMovementDuringCast => true;
        public override bool SuppressesDefaultCastClip(Unit caster) => caster != null && caster.MoveTarget.HasValue;

        public override (int current, int max) SlotCounter(Unit caster) =>
            charges.SlotCounter(EffectiveMaxCharges(caster));

        public override (float remaining, float total) ChargeCooldown =>
            charges.ChargeCooldown(MaxCharges);

        // Intentionally NOT locked during Bites the Dust (KiraCombo.LocksStand).
        protected internal override bool CanCast(Simulation sim, Unit caster) => charges.Charges > 0;

        public void RefundCharge(int count, Unit caster = null)
        {
            if (count <= 0) return;
            int max = caster != null ? EffectiveMaxCharges(caster) : Math.Max(MaxCharges, cachedMaxCharges);
            for (int i = 0; i < count; i++)
                charges.RestoreOne(max);
        }

        public float RefillCharges(Unit caster = null)
        {
            int max = EffectiveMaxCharges(caster);
            cachedMaxCharges = max;
            return charges.Refill(max, MaxCharges, EffectiveChargeRestoreTime(caster));
        }

        public int CopyActiveFlights(Span<KiraCoinFlightView> buffer)
        {
            int count = Math.Min(flights.Count, buffer.Length);
            for (int i = 0; i < count; i++)
            {
                var c = flights[i];
                buffer[i] = new KiraCoinFlightView
                {
                    StartPosition = c.StartPosition,
                    Position = c.Position,
                    Direction = c.Direction,
                    TotalDistance = c.TotalDistance,
                    RemainingDistance = c.RemainingDistance,
                    Ricocheted = c.Ricocheted,
                };
            }
            return count;
        }

        public int GetPlacementLinkAnchors(Unit caster, Span<PlacementLinkAnchor> anchors) =>
            KiraD.Of(caster)?.GetPlacementLinkAnchors(caster, anchors) ?? 0;

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            if (sim == null || caster == null || !caster.IsAlive) return;
            SyncTalentCap(caster);

            int max = EffectiveMaxCharges(caster);
            cachedMaxCharges = max;
            charges.SpendCharge(max, EffectiveChargeRestoreTime(caster), sim.Wtf);

            float maxRange = EffectiveCastRange(caster);
            var dir = Simulation.SafeDirection(caster.Position, target.Point, Simulation.SafeForward(caster), out double rawDist);
            float aimDist = rawDist <= 1e-3 ? Math.Min(200f, maxRange) : Math.Clamp((float)rawDist, 45f, maxRange);
            float speed = EffectiveFlightSpeed(caster);

            if (!caster.MoveTarget.HasValue)
            {
                caster.Facing = dir;
                caster.FacingGoal = dir;
            }

            float spawnAdvance = Math.Min(TossSpawnOffset, Math.Max(0f, aimDist - 25f));
            Vector2 startPos = caster.Position + dir * spawnAdvance;
            float travelDist = Math.Max(20f, aimDist - spawnAdvance);
            if (spawnAdvance > 1e-3f && sim.Nav != null && sim.Nav.IsLoaded
                && !sim.Nav.TraceDashSegment(caster.Position, startPos, out _))
            {
                startPos = caster.Position;
                travelDist = aimDist;
            }

            if (flights.Count >= MaxCoinsInFlight)
            {
                var oldest = flights[0];
                flights.RemoveAt(0);
                LandCoin(sim, caster, oldest);
            }

            flights.Add(new CoinFlight
            {
                StartPosition = startPos,
                Position = startPos,
                Direction = dir,
                Speed = speed,
                TotalDistance = travelDist,
                RemainingDistance = travelDist,
                Ricocheted = false,
            });
            EmitCue(sim, caster, KiraCue.CoinToss, caster.Position + dir * TossSpawnOffset);
        }

        void SyncTalentCap(Unit caster)
        {
            if (caster == null) return;
            bool hasPocket = caster.HasTalent(KiraTalents.PocketChange);
            int max = EffectiveMaxCharges(caster);
            cachedMaxCharges = max;
            if (hasPocket != pocketChangeSynced)
            {
                pocketChangeSynced = hasPocket;
                float unusedCd = 0f;
                charges.SyncTalents(
                    max,
                    MaxCharges,
                    EffectiveChargeRestoreTime(caster),
                    ref unusedCd,
                    hasPocket ? KiraTalents.PocketChangeExtraCharges : 0);
            }
        }

        internal override void StepWhileDead(Simulation sim, Unit caster, float dt)
        {
            flights.Clear();
            SyncTalentCap(caster);
            float cdDt = Simulation.TickDt * (caster != null ? caster.TimeScaleFor(TimeChannel.Cooldown) : 1f);
            charges.Step(EffectiveMaxCharges(caster), MaxCharges, EffectiveChargeRestoreTime(caster), cdDt, sim != null && sim.Wtf);
        }

        internal override void StepAbility(Simulation sim, Unit caster, float dt, float cdDt)
        {
            SyncTalentCap(caster);
            charges.Step(EffectiveMaxCharges(caster), MaxCharges, EffectiveChargeRestoreTime(caster), cdDt, sim != null && sim.Wtf);
        }

        internal override void StepAlways(Simulation sim, Unit caster)
        {
            if (sim == null || caster == null || flights.Count == 0) return;
            if (!caster.IsAlive)
            {
                flights.Clear();
                return;
            }

            float dt = Simulation.TickDt * caster.TimeScaleFor(TimeChannel.Projectile);
            for (int i = 0; i < flights.Count;)
            {
                var coin = flights[i];
                float step = Math.Min(coin.RemainingDistance, coin.Speed * dt);
                var from = coin.Position;
                var desired = from + coin.Direction * step;

                if (sim.Nav != null && sim.Nav.IsLoaded
                    && !sim.Nav.TraceDashSegmentWithNormal(from, desired, out var lastFree, out var wallNormal))
                {
                    if (!coin.Ricocheted)
                    {
                        var n = Simulation.SafeForwardOr(wallNormal, -coin.Direction);
                        var refl = coin.Direction - 2f * Vector2.Dot(coin.Direction, n) * n;
                        refl = Simulation.SafeForwardOr(refl, -coin.Direction);

                        float toWall = Vector2.Distance(from, lastFree);
                        float leftover = Math.Max(0f, step - toWall);
                        float postBounceRemaining = Math.Max(0f, coin.RemainingDistance - toWall);
                        coin.Ricocheted = true;
                        coin.StartPosition = lastFree;
                        coin.Direction = refl;
                        coin.TotalDistance = Math.Max(1f, postBounceRemaining);
                        coin.RemainingDistance = postBounceRemaining;

                        float bounceStep = Math.Min(leftover, coin.RemainingDistance);
                        var afterBounce = lastFree + refl * bounceStep;
                        if (bounceStep > 1e-4f && sim.Nav.TraceDashSegment(lastFree, afterBounce, out var bounceFree))
                        {
                            coin.Position = bounceFree;
                            coin.RemainingDistance = Math.Max(0f, coin.RemainingDistance - Vector2.Distance(lastFree, bounceFree));
                        }
                        else
                        {
                            coin.Position = lastFree;
                            if (bounceStep > 1e-4f) coin.RemainingDistance = 0f;
                        }
                        EmitCue(sim, caster, KiraCue.CoinRicochet, lastFree);
                    }
                    else
                    {
                        coin.Position = lastFree;
                        coin.RemainingDistance = 0f;
                    }
                }
                else
                {
                    coin.Position = desired;
                    coin.RemainingDistance = Math.Max(0f, coin.RemainingDistance - step);
                }

                if (coin.RemainingDistance <= 1e-3f)
                {
                    flights.RemoveAt(i);
                    LandCoin(sim, caster, coin);
                }
                else
                {
                    flights[i] = coin;
                    i++;
                }
            }
        }

        void LandCoin(Simulation sim, Unit caster, in CoinFlight coin)
        {
            var landPos = sim.Nav != null && sim.Nav.IsLoaded ? sim.SettleOnNav(coin.Position) : coin.Position;
            float arm = coin.Ricocheted && caster.HasTalent(KiraTalents.PocketChange) ? 0f : ArmDelay;
            var kiraD = KiraD.Of(caster);
            if (kiraD != null && kiraD.TryAddMine(sim, caster, KiraMineKind.Coin, landPos, CoinDuration, out var placedPos, armDelay: arm) >= 0)
                EmitCue(sim, caster, KiraCue.CoinLand, placedPos);
        }

        internal override void CancelActive(Simulation sim, Unit caster) => flights.Clear();
        internal override void OnOwnerKilled(Simulation sim, Unit caster) => flights.Clear();

        internal override void OnRoundReset(Simulation sim, Unit caster)
        {
            flights.Clear();
            ResetSnapshotState();
            SyncTalentCap(caster);
            RefillCharges(caster);
        }

        internal override bool HasSnapshotState =>
            charges.HasNonDefaultState(MaxCharges) || flights.Count > 0 || pocketChangeSynced;

        internal override void WriteState(BinaryWriter w)
        {
            charges.WriteState(w);
            w.Write(pocketChangeSynced);
            w.Write((byte)flights.Count);
            for (int i = 0; i < flights.Count; i++)
            {
                var c = flights[i];
                w.Write(c.StartPosition.X);
                w.Write(c.StartPosition.Y);
                w.Write(c.Position.X);
                w.Write(c.Position.Y);
                w.Write(c.Direction.X);
                w.Write(c.Direction.Y);
                w.Write(c.Speed);
                w.Write(c.TotalDistance);
                w.Write(c.RemainingDistance);
                w.Write(c.Ricocheted);
            }
        }

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            int maxAllowed = MaxCharges + KiraTalents.PocketChangeExtraCharges;
            var nextCharges = charges;
            nextCharges.ReadState(r, maxAllowed, nameof(KiraW));
            bool synced = r.ReadBoolean();
            byte count = r.ReadByte();
            if (nextCharges.RestoreRemaining > 60f || count > MaxCoinsInFlight)
                throw new InvalidDataException("Bad KiraW header.");

            var nextFlights = new List<CoinFlight>(count);
            for (int i = 0; i < count; i++)
            {
                float sx = r.ReadSingle();
                float sy = r.ReadSingle();
                float px = r.ReadSingle();
                float py = r.ReadSingle();
                float dx = r.ReadSingle();
                float dy = r.ReadSingle();
                float spd = r.ReadSingle();
                float tot = r.ReadSingle();
                float rem = r.ReadSingle();
                bool ric = r.ReadBoolean();
                if (!float.IsFinite(sx) || !float.IsFinite(sy)
                    || !float.IsFinite(px) || !float.IsFinite(py)
                    || !float.IsFinite(dx) || !float.IsFinite(dy)
                    || !(spd > 0f && spd <= 10000f)
                    || !(tot >= 0f && tot <= 5000f)
                    || !(rem >= 0f && rem <= 5000f))
                    throw new InvalidDataException("Bad KiraW coin flight.");
                var rawDir = new Vector2(dx, dy);
                float dirLenSq = rawDir.LengthSquared();
                var safeDir = MathF.Abs(dirLenSq - 1f) < 1e-3f
                    ? rawDir
                    : Simulation.SafeForwardOr(rawDir, Vector2.UnitX);
                nextFlights.Add(new CoinFlight
                {
                    StartPosition = new Vector2(sx, sy),
                    Position = new Vector2(px, py),
                    Direction = safeDir,
                    Speed = spd,
                    TotalDistance = tot,
                    RemainingDistance = rem,
                    Ricocheted = ric,
                });
            }

            nextCharges.LastRestoreTotal = EffectiveChargeRestoreTime(caster);
            charges = nextCharges;
            pocketChangeSynced = synced;
            cachedMaxCharges = EffectiveMaxCharges(caster);
            flights.Clear();
            flights.AddRange(nextFlights);
        }

        internal override void ResetSnapshotState()
        {
            charges.Reset(MaxCharges, ChargeRestoreTime);
            pocketChangeSynced = false;
            cachedMaxCharges = MaxCharges;
            flights.Clear();
        }
    }
}
