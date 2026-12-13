using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    /// <summary>The active reserve refill and the passive follow-up for charged dash hits.</summary>
    public sealed class ZenitsuD : Ability, IRewindableResourceAbility, IPassiveStatsAbility, ISameTickStunGuardAbility, IGroundZoneInteractAbility, IRightClickToggleAbility, IUniqueResourceRefillAbility
    {
        public const float FinisherDelay = 0.4f;
        public const float FinisherRate = 1.5f;
        public const float MoveSpeedPerCharge = 5f;
        public const float BasePassiveChargePerSecond = 0.1f;
        public const float MarkBurstSlowPercent = 80f;
        public const float MarkBurstSlowDuration = 1.0f;
        public const short CueRetaliationLightningBase = 10;
        public const short CueEndlessTeleportOrigin = 20;
        public const short CueEndlessTeleportDest = 21;
        public const short CueEndlessMarkLightning = 30;

        public float ChargeGain { get; private set; }
        public float MaxCharge { get; private set; }
        public float MarkMinCharge { get; private set; }
        public float DamageMultiplier { get; private set; }
        public float StunDuration { get; private set; }
        public float StoredCharge { get; internal set; }
        public int ChargeStacks => (int)MathF.Floor(StoredCharge + 1e-4f);
        public bool Used { get; internal set; }
        public bool Finishing { get; private set; }
        public float FinishDuration { get; private set; } = FinisherDelay;
        public long LastFinisherTick { get; private set; } = -1;
        public long LastBurstTick { get; private set; } = -1;
        public long LastRetaliationTick { get; private set; } = -1;
        public float RetaliationCooldownRemaining => retaliationCooldown;
        public bool BeaconActive { get; private set; }
        public Vector2 BeaconPosition { get; private set; }
        public float BeaconRemaining { get; private set; }
        public float BeaconCooldownRemaining { get; private set; }
        /// <summary>When false (default), Red 2 thunder beacon teleports on Attack-Move; when true (toggled via RMB on D), teleports on RMB move click.</summary>
        public bool BeaconRightClick { get; internal set; }
        public IReadOnlyList<int> MarkedTargets => marks;
        public IReadOnlyList<int> BurstTargets => burstTargets;

        internal float markChargeGain;
        bool oncePerRound;
        bool finishNoStun;
        float activeBreathCastTime;
        float activeBreathHealRemaining;
        float activeBreathChargeGranted;
        float retaliationCooldown;
        uint beaconRng;
        readonly List<int> marks = new List<int>();
        readonly List<int> burstTargets = new List<int>();
        readonly List<int> finisherScratch = new List<int>();
        readonly Vector2[] retaliationBolts = new Vector2[ZenitsuTalents.RetaliationLightningCount];

        public static ZenitsuD Of(Unit unit) => unit?.FindAbility<ZenitsuD>();

        float IRewindableResourceAbility.CaptureClockResource() => StoredCharge;
        void IRewindableResourceAbility.RestoreClockResource(float saved) =>
            StoredCharge = Math.Clamp(saved, 0f, MaxCharge + ZenitsuTalents.CapacityMaxChargeBonus);

        float IPassiveStatsAbility.AgilityBonus(Unit owner) =>
            ZenitsuTalents.HasLightningAgility(owner) ? ZenitsuTalents.LightningAgilityBonus : 0f;
        float IPassiveStatsAbility.MaxHealthBonus(Unit owner) =>
            ZenitsuTalents.HasStormFortitude(owner) ? ZenitsuTalents.StormFortitudeMaxHealthBonus : 0f;
        float IPassiveStatsAbility.MoveSpeedBonus(Unit owner) =>
            (ZenitsuTalents.HasGaleStep(owner) ? ZenitsuTalents.GaleStepMoveSpeedBonus : 0f)
            + (owner != null && !owner.ArePassivesDisabled ? ChargeStacks * MoveSpeedPerCharge : 0f);

        bool IUniqueResourceRefillAbility.RefillUniqueResource(Simulation sim, Unit owner)
        {
            if (owner == null || !owner.IsAlive) return false;
            StoredCharge = EffectiveMaxCharge(owner);
            return true;
        }

        public static ZenitsuD FromData()
        {
            var values = Kv1.Block(HeroData.Ability("zenitsu_d_passive"), "AbilityValues");
            return new ZenitsuD
            {
                CastTime = Kv1.Float(values, "custom_cast_time"),
                ChargeGain = Kv1.Float(values, "charge_gain"),
                MaxCharge = Kv1.Float(values, "max_stored_charge"),
                MarkMinCharge = Kv1.Float(values, "mark_min_start_charge"),
                DamageMultiplier = Kv1.Float(values, "finisher_damage_multiplier"),
                StunDuration = Kv1.Float(values, "finisher_stun_duration"),
                markChargeGain = Kv1.Float(values, "mark_charge_gain"),
                oncePerRound = Kv1.Float(values, "once_per_round") > 0f,
            };
        }

        public float EffectiveMaxCharge(Unit caster) =>
            MaxCharge + (ZenitsuTalents.HasThunderCapacity(caster) ? ZenitsuTalents.CapacityMaxChargeBonus : 0f);

        public float EffectiveChargeGain(Unit caster) =>
            ChargeGain + (ZenitsuTalents.HasThunderCapacity(caster) ? ZenitsuTalents.CapacityGainBonus : 0f);

        public float EffectiveDamageMultiplier(Unit caster) =>
            DamageMultiplier + (ZenitsuTalents.HasThunderclapFinisher(caster) ? ZenitsuTalents.FinisherDamageBonus : 0f);

        public float EffectiveStunDuration(Unit caster) =>
            StunDuration + (ZenitsuTalents.HasThunderclapFinisher(caster) ? ZenitsuTalents.FinisherStunBonus : 0f);

        public float EffectiveMarkChargeGain(Unit caster) =>
            ZenitsuTalents.HasOverchargedMarks(caster) ? ZenitsuTalents.MarkBurstChargeGain : markChargeGain;

        public float EffectivePassiveChargePerSecond(Unit caster) =>
            BasePassiveChargePerSecond + (ZenitsuTalents.HasEndlessThunder(caster) ? ZenitsuTalents.PassiveChargePerSecond : 0f);

        public float BreathMissingHp(Unit caster) =>
            caster == null || !ZenitsuTalents.HasThunderBreathing(caster)
                ? 0f
                : Math.Clamp(caster.MaxHealth - caster.Health, 0f, MaxCharge * ZenitsuTalents.BreathHpPerCharge);

        public override float CastTimeFor(Unit caster)
        {
            if (caster?.Casting == this && activeBreathCastTime > 0f)
                return activeBreathCastTime;
            if (!ZenitsuTalents.HasThunderBreathing(caster))
                return CastTime;
            float missing = BreathMissingHp(caster);
            return Math.Max(CastTime, missing / ZenitsuTalents.BreathHealPerSecond);
        }

        public override float CastAnimationRateScale(Unit caster)
        {
            float eff = CastTimeFor(caster);
            return eff > CastTime + 1e-4f ? CastTime / eff : 1f;
        }

        public override float EffectiveCooldown(Unit caster) =>
            ZenitsuTalents.HasThunderBreathing(caster)
                ? ZenitsuTalents.BreathCooldown * (caster?.CooldownMultiplier ?? 1f)
                : base.EffectiveCooldown(caster);

        bool ISameTickStunGuardAbility.BlocksSameTickStun(Simulation sim, Unit target, Modifier stun) =>
            stun != null && stun.CanDispel(strong: true, buffs: false, debuffs: true)
            && sim != null && LastRetaliationTick == sim.Tick;

        public bool IsAvailable(bool wtf) => !Used || wtf;
        public bool IsAvailable(Unit caster, bool wtf) => wtf || ZenitsuTalents.HasThunderBreathing(caster) || !Used;
        protected internal override bool CanCast(Simulation sim, Unit caster) => IsAvailable(caster, sim.Wtf);
        internal override bool CancelsOnMoveOrOtherCastFor(Unit caster) => ZenitsuTalents.HasThunderBreathing(caster);

        protected internal override bool TryInterceptCast(Simulation sim, Unit caster, CastTarget target, out bool handled)
        {
            if (caster.Casting != this || !ZenitsuTalents.HasThunderBreathing(caster)) { handled = false; return false; }
            sim.CancelCast(caster, startCooldown: true);
            handled = true;
            return true;
        }

        // Hero trait: interrupting Zenitsu's casts does not put them on cooldown (except Thunder Breathing after healing already ticked).
        protected internal override void ApplyInterruptCooldown(Simulation sim, Unit caster, bool startCooldown, bool beforeCastStart = false)
        {
            if (ZenitsuTalents.HasThunderBreathing(caster) && activeBreathChargeGranted > 0f)
                CooldownRemaining = sim.Wtf ? 0f : EffectiveCooldown(caster);
        }

        protected internal override void OnCastStart(Simulation sim, Unit caster)
        {
            activeBreathChargeGranted = 0f;
            if (ZenitsuTalents.HasThunderBreathing(caster))
            {
                activeBreathHealRemaining = BreathMissingHp(caster);
                activeBreathCastTime = Math.Max(CastTime, activeBreathHealRemaining / ZenitsuTalents.BreathHealPerSecond);
            }
            else
            {
                activeBreathHealRemaining = 0f;
                activeBreathCastTime = 0f;
            }
        }

        protected internal override void OnCastInterrupted(Simulation sim, Unit caster)
        {
            activeBreathHealRemaining = 0f;
            activeBreathCastTime = 0f;
            activeBreathChargeGranted = 0f;
        }

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            float remHeal = activeBreathHealRemaining;
            activeBreathHealRemaining = 0f;
            activeBreathCastTime = 0f;
            activeBreathChargeGranted = 0f;
            bool breathTalent = ZenitsuTalents.HasThunderBreathing(caster);
            if (!breathTalent && oncePerRound && !sim.Wtf) Used = true;
            if (caster.IsStunned) return;
            if (breathTalent && remHeal > 0f)
            {
                sim.Heal(caster, remHeal);
                float rawCharge = remHeal / ZenitsuTalents.BreathHpPerCharge;
                AddChargeFor(caster, rawCharge * caster.ResourceGainMultiplier);
            }
            AddChargeFor(caster, EffectiveChargeGain(caster) * caster.ResourceGainMultiplier);
        }

        internal void ClearRetaliationCooldown() => retaliationCooldown = 0f;

        internal void ClearBeaconState()
        {
            BeaconActive = false;
            BeaconPosition = default;
            BeaconRemaining = 0f;
            BeaconCooldownRemaining = 0f;
        }

        float NextBeaconRandom()
        {
            if (beaconRng == 0u) beaconRng = 1u;
            beaconRng = unchecked(beaconRng * 1664525u + 1013904223u);
            return (beaconRng >> 8) * (1f / 16777216f);
        }

        void SpawnBeacon(Simulation sim, Unit caster)
        {
            if (beaconRng == 0u)
                beaconRng = unchecked((uint)sim.Tick * 747796405u + (uint)caster.Id * 2891336453u + 1337u);
            var origin = caster.Position;
            bool hasNav = sim.Nav != null && sim.Nav.IsLoaded;
            byte zone = MapNavGrid.ZoneArena;
            ushort comp = 0;
            if (hasNav)
            {
                sim.Nav.ResolveZoneAndComponent(origin, out zone, out comp);
                if (zone == MapNavGrid.ZoneOutside)
                {
                    zone = MapNavGrid.ZoneArena;
                    var snapped = sim.Nav.NearestFree(origin, zone);
                    comp = sim.Nav.ComponentId(snapped.X, snapped.Y);
                }
            }

            Vector2 chosen = origin;
            bool found = false;
            float minR = ZenitsuTalents.EndlessBeaconMinSpawnRadius;
            float maxR = ZenitsuTalents.EndlessBeaconSpawnRadius;
            float minR2 = minR * minR;
            float maxR2 = maxR * maxR;
            for (int attempt = 0; attempt < 16; attempt++)
            {
                float angle = NextBeaconRandom() * MathF.PI * 2f;
                float radius = MathF.Sqrt(minR2 + (maxR2 - minR2) * NextBeaconRandom());
                var cand = origin + new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * radius;
                if (hasNav)
                {
                    if (sim.Nav.IsWalkablePoint(cand.X, cand.Y) && (comp == 0 || sim.Nav.ComponentId(cand.X, cand.Y) == comp))
                    {
                        chosen = cand;
                        found = true;
                        break;
                    }
                    chosen = cand;
                }
                else
                {
                    float half = Simulation.DefaultArenaHalfSize;
                    chosen = Vector2.Clamp(cand, new Vector2(-half), new Vector2(half));
                    found = true;
                    break;
                }
            }
            if (!found && hasNav)
                chosen = sim.Nav.NearestFree(chosen, zone, comp);

            BeaconPosition = chosen;
            BeaconActive = true;
            BeaconRemaining = ZenitsuTalents.EndlessBeaconDuration;
            BeaconCooldownRemaining = sim.Wtf ? 0f : ZenitsuTalents.EndlessBeaconCooldown;
        }

        public override bool IsToggleOn(Unit caster) => ZenitsuTalents.HasEndlessThunder(caster) && BeaconRightClick;
        public bool CanRightClickToggle(Unit caster) => ZenitsuTalents.HasEndlessThunder(caster);
        public bool ToggleRightClickMode(Simulation sim, Unit caster)
        {
            if (!ZenitsuTalents.HasEndlessThunder(caster)) return false;
            BeaconRightClick = !BeaconRightClick;
            return true;
        }

        bool IGroundZoneInteractAbility.UsesAttackMoveInteract(Unit owner) => !BeaconRightClick;

        bool IGroundZoneInteractAbility.TryGetInteractiveZone(Unit owner, out Vector2 center, out float radius, out float maxClickRange)
        {
            if (owner != null && owner.IsAlive && !owner.ArePassivesDisabled
                && BeaconActive && ZenitsuTalents.HasEndlessThunder(owner) && !Finishing
                && Simulation.CanAct(owner) && !owner.IsAnchored && !owner.IsHiddenByItem && !owner.IsComboProtected)
            {
                center = BeaconPosition;
                radius = ZenitsuTalents.EndlessBeaconRadius;
                maxClickRange = ZenitsuTalents.EndlessBeaconInteractRange;
                return true;
            }
            center = default;
            radius = 0f;
            maxClickRange = 0f;
            return false;
        }

        bool IGroundZoneInteractAbility.TryInteractGroundZone(Simulation sim, Unit owner, Vector2 point)
        {
            if (sim == null || owner == null || !BeaconActive || owner.ArePassivesDisabled
                || !ZenitsuTalents.HasEndlessThunder(owner) || Finishing)
                return false;
            if (!Simulation.CanAct(owner) || owner.IsAnchored || owner.IsHiddenByItem || owner.IsComboProtected)
                return false;
            float hitR = ZenitsuTalents.EndlessBeaconRadius + 4f;
            if (Vector2.DistanceSquared(point, BeaconPosition) > hitR * hitR)
                return false;
            float maxRange = ZenitsuTalents.EndlessBeaconInteractRange + 4f;
            if (Vector2.DistanceSquared(owner.Position, point) > maxRange * maxRange)
                return false;

            var from = owner.Position;
            var dest = point;
            if (sim.Nav != null && sim.Nav.IsLoaded)
            {
                sim.Nav.ResolveZoneAndComponent(from, out byte zone, out ushort comp);
                if (zone == MapNavGrid.ZoneOutside)
                {
                    zone = MapNavGrid.ZoneArena;
                    var snapped = sim.Nav.NearestFree(from, zone);
                    comp = sim.Nav.ComponentId(snapped.X, snapped.Y);
                }
                dest = sim.SettleOnNav(dest, zone, comp);
            }

            BeaconActive = false;
            BeaconRemaining = 0f;

            owner.MoveTarget = null;
            owner.Knockback = null;
            owner.AttackWardId = -1;
            owner.AttackSwingRemaining = 0f;
            owner.ClearPendingCast();
            owner.ClearPendingItem();
            owner.ClearBufferedOrders();

            sim.DisplaceUnit(owner, this);
            sim.RecordBlink(owner, from);
            owner.Position = dest;
            if (Simulation.TryDirection(from, dest, out var dir, out _))
                Simulation.Face(owner, dir, instant: true);

            AddChargeFor(owner, ZenitsuTalents.EndlessBeaconTeleportChargeGain * owner.ResourceGainMultiplier);
            for (int i = 0; i < owner.abilities.Count; i++)
            {
                var ab = owner.abilities[i];
                if (!ab.IsCombo && ab.CooldownRemaining > 0f)
                    ab.CooldownRemaining = Math.Max(0f, ab.CooldownRemaining - ZenitsuTalents.EndlessBeaconTeleportCdr);
            }

            int myIdx = owner.abilities.IndexOf(this);
            if (myIdx >= 0)
            {
                sim.EmitEvent(owner.Id, SimEventKind.AbilityCue, myIdx, position: from, secondaryId: CueEndlessTeleportOrigin);
                sim.EmitEvent(owner.Id, SimEventKind.AbilityCue, myIdx, position: dest, secondaryId: CueEndlessTeleportDest);
            }
            return true;
        }

        internal override void OnOwnerTookDamage(Simulation sim, Unit owner, Unit source, float amount)
        {
            if (owner == null || !owner.IsAlive || owner.ArePassivesDisabled || owner.IsComboProtected
                || amount <= 0f || !ZenitsuTalents.HasThunderRetaliation(owner))
                return;
            float maxCharge = EffectiveMaxCharge(owner);
            AddChargeFor(owner, (amount / ZenitsuTalents.RetaliationDamagePerCharge) * owner.ResourceGainMultiplier);
            if (StoredCharge >= maxCharge - 1e-4f && (sim.Wtf || retaliationCooldown <= 1e-4f))
                TriggerRetaliation(sim, owner);
        }

        void TriggerRetaliation(Simulation sim, Unit owner)
        {
            retaliationCooldown = sim.Wtf ? 0f : ZenitsuTalents.RetaliationCooldown;
            LastRetaliationTick = sim.Tick;
            sim.Dispel(owner, strong: true, buffs: false, debuffs: true);

            var combo = ZenitsuCombo.Of(owner);
            float radius = combo?.LightningRadius ?? 172f;
            float dmgMult = combo?.LightningDamage ?? 3.75f;
            float stunDur = ZenitsuTalents.RetaliationStunDuration;
            float baseAngle = MathF.Atan2(owner.Facing.Y, owner.Facing.X);
            int myIdx = owner.abilities.IndexOf(this);

            for (int i = 0; i < ZenitsuTalents.RetaliationLightningCount; i++)
            {
                float a = baseAngle + i * (MathF.PI * 2f / ZenitsuTalents.RetaliationLightningCount);
                var pos = owner.Position + new Vector2(MathF.Cos(a), MathF.Sin(a)) * ZenitsuTalents.RetaliationRingRadius;
                retaliationBolts[i] = pos;
                if (myIdx >= 0)
                    sim.EmitEvent(owner.Id, SimEventKind.AbilityCue, myIdx, position: pos, secondaryId: (short)(CueRetaliationLightningBase + i));
            }

            float radiusSq = radius * radius;
            float ringSq = ZenitsuTalents.RetaliationRingRadius * ZenitsuTalents.RetaliationRingRadius;
            var units = sim.Units;
            for (int u = 0; u < units.Count; u++)
            {
                var enemy = units[u];
                if (!sim.CanHitEnemy(owner, enemy, isDirect: false)) continue;
                bool hit = Vector2.DistanceSquared(enemy.Position, owner.Position) <= ringSq;
                if (!hit)
                {
                    for (int i = 0; i < ZenitsuTalents.RetaliationLightningCount; i++)
                    {
                        if (Vector2.DistanceSquared(enemy.Position, retaliationBolts[i]) <= radiusSq)
                        {
                            hit = true;
                            break;
                        }
                    }
                }
                if (!hit) continue;
                float retDealt = sim.ApplyMagicalDamage(owner, enemy, owner.Agility * dmgMult);
                if (!sim.WasHitCountered(owner, enemy, retDealt) && stunDur > 0f)
                    sim.ApplyModifier<StunModifier>(enemy, owner, stunDur);
            }
        }

        internal void AddCharge(float charge) => StoredCharge = Math.Min(MaxCharge, StoredCharge + charge);
        internal void AddChargeFor(Unit caster, float charge) => StoredCharge = Math.Min(EffectiveMaxCharge(caster), StoredCharge + charge);

        internal float TakeCharge(float maximum)
        {
            float spent = Math.Min(StoredCharge, maximum);
            StoredCharge -= spent;
            return spent;
        }

        public bool HasMark(int targetId) => marks.Contains(targetId);

        internal void RemoveMark(Unit caster, int targetId)
        {
            if (marks.Remove(targetId) && marks.Count == 0 && Finishing)
            {
                Finishing = false;
                finishNoStun = false;
                if (caster != null && ZenitsuE.Of(caster)?.Airborne != true)
                    caster.LockRemaining = 0f;
            }
        }

        internal void MarkTarget(Unit caster, Unit target, float charge)
        {
            if (caster != null && caster.ArePassivesDisabled) return;
            if (target == null || target.IsProtected || target.IsComboProtected) return;
            if (charge >= MarkMinCharge - 1e-4f && !marks.Contains(target.Id)) marks.Add(target.Id);
        }

        internal void FinishDash(Simulation sim, Unit caster, DashEnd reason, float delay = -1f, bool suppressStun = false)
        {
            if (marks.Count == 0) return;
            if (reason != DashEnd.Completed || !caster.IsAlive || caster.IsStunned || caster.ArePassivesDisabled)
            {
                marks.Clear();
                finishNoStun = false;
                return;
            }
            float actualDelay = delay < 0f ? FinisherDelay : delay;
            Finishing = true;
            finishNoStun = suppressStun;
            LastFinisherTick = sim.Tick;
            FinishDuration = actualDelay;
            caster.LockRemaining = actualDelay;
        }

        internal bool StepFinisher(Simulation sim, Unit caster)
        {
            if (!Finishing || caster.LockRemaining > 0f) return false;
            Finishing = false;
            bool suppressStun = finishNoStun;
            finishNoStun = false;
            if (caster.ArePassivesDisabled) { marks.Clear(); return false; }
            burstTargets.Clear();
            finisherScratch.Clear();
            finisherScratch.AddRange(marks);
            marks.Clear();
            LastBurstTick = sim.Tick;
            bool endless = ZenitsuTalents.HasEndlessThunder(caster);
            int myIdx = endless ? caster.abilities.IndexOf(this) : -1;
            for (int i = 0; i < finisherScratch.Count; i++)
            {
                int id = finisherScratch[i];
                var target = sim.GetUnit(id);
                if (target == null || !target.IsTargetable || target.IsProtected || target.IsComboProtected || sim.IsDirectOnlyFrom(target, caster.Team)) continue;
                burstTargets.Add(id);
                float rawDamage = caster.Agility * EffectiveDamageMultiplier(caster);
                float damage = rawDamage * (1f - target.MagicResistance);
                float gain = EffectiveMarkChargeGain(caster) * caster.ResourceGainMultiplier;
                bool landed = sim.PredictDamageHit(caster, target, damage, preResistanceAmount: rawDamage);
                if (landed)
                {
                    if (ZenitsuCombo.Of(caster)?.AddFlightCharge(gain) != true) AddChargeFor(caster, gain);
                    float stunDur = EffectiveStunDuration(caster);
                    if (!suppressStun && stunDur > 0f)
                        sim.ApplyModifier<StunModifier>(target, caster, stunDur);
                    if (target.IsAlive)
                    {
                        var slow = sim.ApplyModifier<ZenitsuMarkSlowModifier>(target, caster, MarkBurstSlowDuration);
                        if (slow != null)
                        {
                            slow.SlowPercent = MarkBurstSlowPercent;
                            slow.TotalDuration = MarkBurstSlowDuration;
                        }
                    }
                    if (endless)
                    {
                        float extraGain = ZenitsuTalents.EndlessMarkLightningChargeGain * caster.ResourceGainMultiplier;
                        if (ZenitsuCombo.Of(caster)?.AddFlightCharge(extraGain) != true) AddChargeFor(caster, extraGain);
                        if (BeaconCooldownRemaining > 0f)
                            BeaconCooldownRemaining = Math.Max(0f, BeaconCooldownRemaining - ZenitsuTalents.EndlessBeaconCooldownReductionOnMark);
                        if (myIdx >= 0)
                            sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, myIdx, position: target.Position,
                                secondaryId: (short)(CueEndlessMarkLightning + (target.Id & 63)));
                        if (target.IsAlive)
                        {
                            float boltDmg = target.MaxHealth * ZenitsuTalents.EndlessMarkLightningMaxHpPct;
                            float boltDealt = boltDmg > 0f ? sim.ApplyDamage(caster, target, boltDmg) : 0f;
                            if (ZenitsuTalents.EndlessMarkLightningStun > 0f && !sim.WasHitCountered(caster, target, boltDealt) && target.IsAlive)
                                sim.ApplyModifier<StunModifier>(target, caster, ZenitsuTalents.EndlessMarkLightningStun);
                        }
                    }
                }
            }
            finisherScratch.Clear();
            return false;
        }

        internal void CancelFinisher(Unit caster)
        {
            if (Finishing) caster.LockRemaining = 0f;
            Finishing = false;
            finishNoStun = false;
            caster.ClearBufferedOrders();
            marks.Clear();
        }

        internal override void StepWhileDead(Simulation sim, Unit caster, float dt)
        {
            if (retaliationCooldown > 0f)
                retaliationCooldown = sim.Wtf || retaliationCooldown - dt <= 1e-4f
                    ? 0f : retaliationCooldown - dt;
            BeaconActive = false;
            BeaconRemaining = 0f;
            if (BeaconCooldownRemaining > 0f && (!sim.Rounds.Enabled || (sim.Rounds.Active && !sim.Rounds.InBuyPhase)))
                BeaconCooldownRemaining = sim.Wtf || BeaconCooldownRemaining - dt <= 1e-4f
                    ? 0f : BeaconCooldownRemaining - dt;
        }

        internal override void StepAbility(Simulation sim, Unit caster, float dt, float cdDt)
        {
            if (retaliationCooldown > 0f)
                retaliationCooldown = sim.Wtf || retaliationCooldown - cdDt <= 1e-4f
                    ? 0f : retaliationCooldown - cdDt;
            if (caster.Casting == this && caster.IsAlive && !Simulation.IsEffectivelyStunned(caster) && activeBreathHealRemaining > 0f)
            {
                float castDt = Simulation.TickDt * caster.TimeScaleFor(TimeChannel.Cast);
                float stepHeal = Math.Min(activeBreathHealRemaining, ZenitsuTalents.BreathHealPerSecond * castDt);
                if (stepHeal > 0f)
                {
                    sim.Heal(caster, stepHeal);
                    activeBreathHealRemaining = Math.Max(0f, activeBreathHealRemaining - stepHeal);
                    float rawCharge = stepHeal / ZenitsuTalents.BreathHpPerCharge;
                    activeBreathChargeGranted += rawCharge;
                    AddChargeFor(caster, rawCharge * caster.ResourceGainMultiplier);
                }
            }
            bool roundCombat = !sim.Rounds.Enabled || (sim.Rounds.Active && !sim.Rounds.InBuyPhase);
            if (caster.IsAlive && !caster.ArePassivesDisabled && roundCombat)
                AddChargeFor(caster, EffectivePassiveChargePerSecond(caster) * dt * caster.ResourceGainMultiplier);
            if (ZenitsuTalents.HasEndlessThunder(caster))
            {
                bool combatReady = caster.IsAlive && !caster.ArePassivesDisabled
                    && roundCombat
                    && ZenitsuCombo.Of(caster)?.InFlight != true;
                if (BeaconActive)
                {
                    BeaconRemaining = Math.Max(0f, BeaconRemaining - dt);
                    if (BeaconRemaining <= 1e-4f || !combatReady)
                    {
                        BeaconActive = false;
                        BeaconRemaining = 0f;
                    }
                }
                if (BeaconCooldownRemaining > 0f && roundCombat)
                    BeaconCooldownRemaining = sim.Wtf || BeaconCooldownRemaining - cdDt <= 1e-4f
                        ? 0f : BeaconCooldownRemaining - cdDt;
                if (sim.IsAuthority && combatReady && !BeaconActive && BeaconCooldownRemaining <= 1e-4f)
                    SpawnBeacon(sim, caster);
            }
            else if (BeaconActive || BeaconCooldownRemaining > 0f)
            {
                ClearBeaconState();
            }
        }

        internal override void OnRoundStarted(Simulation sim, Unit caster)
        {
            if (ZenitsuTalents.HasEndlessThunder(caster))
                StoredCharge = EffectiveMaxCharge(caster);
        }

        internal override void OnRoundReset(Simulation sim, Unit caster)
        {
            StoredCharge = 0f;
            Used = false;
            CancelFinisher(caster);
            activeBreathCastTime = activeBreathHealRemaining = activeBreathChargeGranted = retaliationCooldown = 0f;
            LastRetaliationTick = -1;
            ClearBeaconState();
        }

        internal override bool StepPostTurn(Simulation sim, Unit caster, float dt) => StepFinisher(sim, caster);
        internal override void OnOwnerStunned(Simulation sim, Unit caster, bool subTick)
        {
            if (Finishing) CancelFinisher(caster);
        }
        internal override void CancelActive(Simulation sim, Unit caster) => CancelFinisher(caster);
        internal override void ResetRoundUsage()
        {
            Used = false;
            retaliationCooldown = 0f;
            BeaconCooldownRemaining = 0f;
        }
        internal override float ResetRoundUsageCooldown()
        {
            float rem = retaliationCooldown > 0f ? retaliationCooldown : BeaconCooldownRemaining;
            ResetRoundUsage();
            return rem;
        }
        internal override void OnEnemyDispelled(Simulation sim, Unit owner, Unit dispelledTarget, bool strong) =>
            RemoveMark(owner, dispelledTarget.Id);
        internal override void OnOwnerKilled(Simulation sim, Unit caster)
        {
            CancelFinisher(caster);
            activeBreathCastTime = activeBreathHealRemaining = activeBreathChargeGranted = 0f;
            BeaconActive = false;
            BeaconRemaining = 0f;
        }
        public override DamageKind DamageKind => DamageKind.Magical;
        public override bool IsExhausted(Simulation sim, Unit caster) => !IsAvailable(caster, sim.Wtf);
        public override (float remaining, float total) ChargeCooldown =>
            retaliationCooldown > 0f
                ? (retaliationCooldown, ZenitsuTalents.RetaliationCooldown)
                : (!BeaconActive && BeaconCooldownRemaining > 0f)
                    ? (BeaconCooldownRemaining, ZenitsuTalents.EndlessBeaconCooldown)
                    : (0f, 0f);
        public override float ActiveWindowFraction(Simulation sim, Unit caster, out float remainingSeconds)
        {
            if (BeaconActive && ZenitsuTalents.EndlessBeaconDuration > 0f)
            {
                remainingSeconds = Math.Max(0f, BeaconRemaining);
                return Math.Clamp(remainingSeconds / ZenitsuTalents.EndlessBeaconDuration, 0f, 1f);
            }
            remainingSeconds = 0f;
            return -1f;
        }
        public override bool HasTargetMark(Unit owner, int targetId, out float remainingSeconds)
        {
            if (!HasMark(targetId)) { remainingSeconds = 0f; return false; }
            remainingSeconds = Finishing && owner != null ? owner.LockRemaining : -1f;
            return true;
        }
        public override bool TryGetResourceBar(Unit caster, out ResourceBarState state)
        {
            float maxCharge = EffectiveMaxCharge(caster);
            float value = StoredCharge;
            float scale = ZenitsuTalents.ChargeScale(caster);
            float t1 = 0f, t2 = 3f * scale, t3 = 6f * scale;
            if (caster.Casting is ZenitsuChargedDash cd)
            {
                float maxCast = cd.CastTimeFor(caster);
                value += maxCast - caster.CastRemaining;
                t1 = MarkMinCharge * scale;
                t2 = maxCast * 0.5f;
                t3 = maxCast;
            }
            else if (caster.Casting is ZenitsuF f)
            {
                value += f.GatheredCharge(caster);
                t2 = 0f;
                t3 = f.EffectiveMaxCharge(caster);
            }
            state = new ResourceBarState(ResourceBarStyle.Charge, Math.Min(maxCharge, value), StoredCharge, maxCharge, t1, t2, t3, 1f);
            return true;
        }

        internal override bool HasSnapshotState => StoredCharge != 0f || Used || Finishing || finishNoStun
            || FinishDuration != FinisherDelay || LastFinisherTick != -1 || LastBurstTick != -1
            || LastRetaliationTick != -1
            || activeBreathCastTime != 0f || activeBreathHealRemaining != 0f || activeBreathChargeGranted != 0f
            || retaliationCooldown != 0f
            || BeaconActive || BeaconPosition != default || BeaconRemaining != 0f || BeaconCooldownRemaining != 0f || beaconRng != 0u || BeaconRightClick
            || marks.Count != 0 || burstTargets.Count != 0;
        internal override void WriteState(BinaryWriter w) => Write(w);
        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster) => Read(r, sim, caster);
        internal override void ResetSnapshotState()
        {
            StoredCharge = 0f; Used = false; Finishing = false; finishNoStun = false; FinishDuration = FinisherDelay;
            LastFinisherTick = LastBurstTick = LastRetaliationTick = -1;
            activeBreathCastTime = activeBreathHealRemaining = activeBreathChargeGranted = retaliationCooldown = 0f;
            ClearBeaconState();
            BeaconRightClick = false;
            beaconRng = 0u;
            marks.Clear(); burstTargets.Clear();
        }
        internal override void ValidateSnapshotState(Unit caster) => ValidateDash(caster);

        internal void Write(BinaryWriter w)
        {
            w.Write(StoredCharge); w.Write(Used); w.Write(Finishing); w.Write(finishNoStun);
            w.Write(FinishDuration);
            w.Write(LastFinisherTick); w.Write(LastBurstTick);
            w.Write(LastRetaliationTick);
            w.Write(activeBreathCastTime); w.Write(activeBreathHealRemaining); w.Write(activeBreathChargeGranted);
            w.Write(retaliationCooldown);
            w.Write(BeaconActive); w.Write(BeaconPosition.X); w.Write(BeaconPosition.Y);
            w.Write(BeaconRemaining); w.Write(BeaconCooldownRemaining); w.Write(beaconRng); w.Write(BeaconRightClick);
            Simulation.WriteTargetIds(w, marks); Simulation.WriteTargetIds(w, burstTargets);
        }

        internal void Read(BinaryReader r, Simulation sim, Unit caster)
        {
            StoredCharge = r.ReadSingle(); Used = r.ReadBoolean(); Finishing = r.ReadBoolean(); finishNoStun = r.ReadBoolean();
            FinishDuration = r.ReadSingle();
            if (FinishDuration != FinisherDelay && FinishDuration != ZenitsuE.AirDuration)
                throw new InvalidDataException("Bad Zenitsu finisher duration.");
            LastFinisherTick = r.ReadInt64(); LastBurstTick = r.ReadInt64();
            LastRetaliationTick = r.ReadInt64();
            activeBreathCastTime = r.ReadSingle();
            activeBreathHealRemaining = r.ReadSingle();
            activeBreathChargeGranted = r.ReadSingle();
            retaliationCooldown = r.ReadSingle();
            BeaconActive = r.ReadBoolean();
            BeaconPosition = new Vector2(r.ReadSingle(), r.ReadSingle());
            BeaconRemaining = r.ReadSingle();
            BeaconCooldownRemaining = r.ReadSingle();
            beaconRng = r.ReadUInt32();
            BeaconRightClick = r.ReadBoolean();
            float maxStored = MaxCharge + ZenitsuTalents.CapacityMaxChargeBonus;
            float maxBreathCast = Math.Max(CastTime, (MaxCharge * ZenitsuTalents.BreathHpPerCharge) / ZenitsuTalents.BreathHealPerSecond) + 0.01f;
            float maxBreathHeal = MaxCharge * ZenitsuTalents.BreathHpPerCharge + 0.1f;
            if (!(StoredCharge >= 0f && StoredCharge <= maxStored)
                || (finishNoStun && !Finishing)
                || LastFinisherTick < -1 || LastFinisherTick > sim.Tick
                || LastBurstTick < -1 || LastBurstTick > sim.Tick
                || LastRetaliationTick < -1 || LastRetaliationTick > sim.Tick
                || !(activeBreathCastTime == 0f || (activeBreathCastTime >= CastTime - 1e-4f && activeBreathCastTime <= maxBreathCast))
                || !(activeBreathHealRemaining >= 0f && activeBreathHealRemaining <= maxBreathHeal)
                || !(activeBreathChargeGranted >= 0f && activeBreathChargeGranted <= MaxCharge + 0.01f)
                || !(retaliationCooldown >= 0f && retaliationCooldown <= ZenitsuTalents.RetaliationCooldown + 0.01f)
                || !Simulation.IsFinite(BeaconPosition)
                || !(BeaconRemaining >= 0f && BeaconRemaining <= ZenitsuTalents.EndlessBeaconDuration + 0.01f)
                || !(BeaconCooldownRemaining >= 0f && BeaconCooldownRemaining <= ZenitsuTalents.EndlessBeaconCooldown + 0.01f)
                || (Finishing && (LastFinisherTick < 0 || !(caster.LockRemaining > 0f && caster.LockRemaining <= FinishDuration))))
                throw new InvalidDataException("Bad Zenitsu reserve or finisher.");
            Simulation.ReadTargetIds(r, sim, marks, forbidId: caster.Id, unique: true, strictLessThanUnitCount: true, errMsg: "Bad Zenitsu mark target.");
            Simulation.ReadTargetIds(r, sim, burstTargets, forbidId: caster.Id, unique: true, strictLessThanUnitCount: true, errMsg: "Bad Zenitsu mark target.");
            if ((Finishing && marks.Count == 0) || (burstTargets.Count > 0 && LastBurstTick < 0))
                throw new InvalidDataException("Bad Zenitsu mark state.");
        }

        internal void ValidateDash(Unit caster)
        {
            bool markingDash = caster.Dash is DashState dash && dash.AbilityIndex >= 0
                && (caster.Abilities[dash.AbilityIndex] is ZenitsuChargedDash || caster.Abilities[dash.AbilityIndex] is ZenitsuF
                    || caster.Abilities[dash.AbilityIndex] is ZenitsuComboDash);
            if ((Finishing && (caster.Dash != null || caster.Casting != null || !caster.IsAlive))
                || (!Finishing && marks.Count > 0 && !markingDash)
                || (caster.Casting != this && (activeBreathCastTime != 0f || activeBreathHealRemaining != 0f || activeBreathChargeGranted != 0f)))
                throw new InvalidDataException("Zenitsu marks without an active dash or finisher.");
        }
    }

    public sealed class ZenitsuMarkSlowModifier : Modifier
    {
        public float SlowPercent { get; internal set; } = ZenitsuD.MarkBurstSlowPercent;
        public float TotalDuration { get; internal set; } = ZenitsuD.MarkBurstSlowDuration;

        public static ZenitsuMarkSlowModifier Of(Unit unit) => unit?.FindModifier<ZenitsuMarkSlowModifier>();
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
            if (!(SlowPercent >= 0f && SlowPercent <= 100f) || !(TotalDuration >= 0f && TotalDuration <= 30f))
                throw new InvalidDataException("Bad Zenitsu mark slow modifier.");
        }
    }
}
