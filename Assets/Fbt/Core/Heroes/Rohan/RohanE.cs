using System;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    /// <summary>
    /// Kishibe Rohan E («Rip Page», rohan_e): melee unit-targeted LVL 1 magical grab-rip.
    /// After a brief 0.18 s reach, Rohan grabs the enemy's opened face-book and slowly rips out a page
    /// across the entire 0.50 s stun while staying planted in place. When the rip finishes, the page snaps
    /// free with burst damage, sharp backward knockback, and disables one random QWER basic skill for 8 s.
    /// </summary>
    public sealed class RohanE : Ability
    {
        public const string Name = "rohan_e";
        internal override AbilityMimicKind MimicKind => AbilityMimicKind.DelayedCut;
        public const int CueStart = 0;
        public const int CueFinish = 1;
        public const int CueAbort = 2;

        const float ContactDamageShare = 0.40f;
        static readonly int[] RippableHudSlots = { 0, 1, 2, 5 }; // Q, W, E, R

        public static int EncodeRipCue(int victimId, int hudSlot, int cueKind, int seq) =>
            (victimId << 10) | ((cueKind & 0x3) << 8) | ((seq & 0xF) << 4) | (hudSlot & 0xF);

        public static void DecodeRipCue(int secondaryId, out int victimId, out int hudSlot, out int cueKind)
        {
            victimId = secondaryId >> 10;
            cueKind = (secondaryId >> 8) & 0x3;
            hudSlot = secondaryId & 0xF;
        }

        public RohanPaperStack PaperStack { get; private set; }
        public int CombatLevel { get; set; } = 1;
        public float CastRange { get; private set; } = 185f;
        public float LeashRange { get; private set; } = 420f;
        public float MaxHealthPercent { get; private set; } = 10f;
        public float StunDuration { get; private set; } = 0.50f;
        public float KnockbackDistance { get; private set; } = 135f;
        public float KnockbackDuration { get; private set; } = 0.14f;
        public float DisableDuration { get; private set; } = 5.0f;

        public float RipRemaining { get; private set; }
        public float RipDuration { get; private set; }
        public int RipVictimId { get; private set; } = -1;
        public bool IsRipping => RipRemaining > 0f && RipVictimId >= 0;
        public bool RipFromMelee { get; private set; }

        int ripSeq;

        public static RohanE Of(Unit u) => u?.FindAbility<RohanE>();

        public float EffectivePageMaxHealthPercent(Unit caster) =>
            RohanTalents.HasHarmfulArt(caster) ? RohanTalents.HarmfulArtPageMaxHealthPercent : MaxHealthPercent;

        public float EffectiveEBonusIntMultiplier(Unit caster) =>
            RohanTalents.DamageEIntBonusFor(caster);

        internal float PageDamage(Unit caster, Unit victim, bool fromE = false)
        {
            float dmg = victim.MaxHealth * EffectivePageMaxHealthPercent(caster) * 0.01f;
            if (fromE && caster != null)
                dmg += caster.Intelligence * EffectiveEBonusIntMultiplier(caster);
            return dmg;
        }

        public float EffectiveDisableDuration(Unit caster) => RohanTalents.RippedPageDurationFor(caster, DisableDuration);

        public static RohanE FromData()
        {
            var kv = HeroData.Ability(Name);
            var values = Kv1.Block(kv, "AbilityValues");
            return new RohanE
            {
                PaperStack = RohanPaperStack.FromData(),
                CombatLevel = Math.Max(0, (int)Kv1.Float(kv, "CombatLevel", 1f)),
                CastTime = Kv1.Float(values, "custom_cast_time", 0.18f),
                Cooldown = Kv1.Float(values, "custom_cooldown", 12.0f),
                CastRange = Kv1.Float(values, "cast_range", 185f),
                LeashRange = Kv1.Float(values, "leash_range", 420f),
                MaxHealthPercent = Kv1.Float(values, "max_health_percent", 10f),
                StunDuration = Kv1.Float(values, "stun_duration", 0.50f),
                KnockbackDistance = Kv1.Float(values, "knockback_distance", 135f),
                KnockbackDuration = Kv1.Float(values, "knockback_duration", 0.14f),
                DisableDuration = Kv1.Float(values, "disable_duration", 5.0f),
            };
        }

        public override bool RequiresUnitTarget => true;
        public override bool AllowsPointTarget(Unit caster) => PaperStack != null;
        public override bool CanBypassCooldown(Unit caster) => PaperStack != null && PaperStack.IsReady;
        public override Ability AltSlotAbility(Simulation sim, Unit caster) => PaperStack;
        public override bool ShowsDualCooldownSlot(Simulation sim, Unit caster) => PaperStack != null;
        public override float UnitCastRange => CastRange;
        public override float RangeHint => CastRange;
        public override float RangeHintFor(Unit caster) =>
            !IsReady && PaperStack != null && PaperStack.IsReady ? PaperStack.CastRange : CastRange;
        public override bool AimOnHudClick => true;
        public override DamageKind DamageKind => DamageKind.Magical;
        public override DamageKind DamageKindFor(Unit caster) => RohanCombo.RohanDamageKindFor(caster);
        public override int BaseCombatLevel => CombatLevel;
        public override int EffectiveCombatLevel(Unit caster) => Simulation.BoostCombatLevel(caster, CombatLevel);

        public override bool CanUseInCurrentState(Simulation sim, Unit caster) =>
            Simulation.CanActForCast(caster)
            && ((IsReady && CanCast(sim, caster))
                || (PaperStack != null && PaperStack.IsReady && PaperStack.CanCast(sim, caster)));

        protected internal override Ability ResolveCastAbility(Simulation sim, Unit caster, CastTarget target) =>
            target.Unit == null && PaperStack != null ? PaperStack : this;

        internal override bool BlocksActions(Unit caster) => IsRipping;

        protected internal override bool CanTarget(Simulation sim, Unit caster, CastTarget target) =>
            target.Unit == null
                ? PaperStack != null && PaperStack.CanTarget(sim, caster, target)
                : sim.CanHitEnemy(caster, target.Unit, isDirect: true)
                    && sim.IsVisibleTo(target.Unit, caster)
                    && !sim.IsCamouflagedFrom(target.Unit, caster);

        protected internal override bool CanCompleteCast(Simulation sim, Unit caster, CastTarget target) =>
            target.Unit != null
            && sim.CanHitEnemy(caster, target.Unit, isDirect: true)
            && sim.IsVisibleTo(target.Unit, caster)
            && !sim.IsCamouflagedFrom(target.Unit, caster)
            && Vector2.DistanceSquared(caster.Position, sim.SeenPosition(caster, target.Unit)) <= LeashRange * LeashRange;

        protected internal override void OnCastStart(Simulation sim, Unit caster)
        {
            var target = caster.CastTarget.Unit;
            if (target == null) return;
            var seen = sim.SeenPosition(caster, target);
            var dir = Simulation.SafeDirection(caster.Position, seen, caster.Facing, out _);
            Simulation.Face(caster, dir, instant: true);

            // Heaven's Door darts in for ONE quick opening strike to pop the enemy's face open, then steps back so Rohan rips the page himself.
            if (RohanStandController.Of(caster) is RohanStandController standCtrl && !standCtrl.IsStandStunned(sim))
            {
                var right = new Vector2(dir.Y, -dir.X);
                var standPos = seen - dir * 64f + right * 38f;
                standCtrl.SummonOrCommandStand(sim, caster, standPos, dir, RohanStandAction.RipPage,
                    actionDuration: CastTime + 0.14f, holdDuration: CastTime + 0.08f, respectLeash: true);
            }
        }

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target) =>
            BeginRip(sim, caster, target.Unit, this);

        // Empowered melee uses the same interruptible tear without casting E or spending its cooldown.
        internal void BeginRip(Simulation sim, Unit caster, Unit victim, Ability source)
        {
            if (IsRipping || victim == null || !sim.CanHitEnemy(caster, victim, isDirect: source == this)) return;
            var seen = sim.SeenPosition(caster, victim);
            if (Vector2.DistanceSquared(caster.Position, seen) > LeashRange * LeashRange) return;

            var dir = Simulation.SafeDirection(caster.Position, seen, caster.Facing, out _);
            Simulation.Face(caster, dir, instant: true);

            float totalDmg = PageDamage(caster, victim, fromE: source == this);
            float estDmg = sim.EstimateHitDamage(caster, victim, totalDmg, magical: !RohanCombo.IsAwakened(caster));
            var defense = sim.ResolveDefense(
                victim, source.EffectiveCombatLevel(caster), dir, caster.Position,
                canParry: false, out _, seen, blockedDamage: estDmg,
                attackerAbility: source, attacker: caster, isUnitTargeted: source == this);
            if (defense == DefenseResult.Blocked || defense == DefenseResult.Parried) return;

            // Light initial grab hit so enemy counters trigger immediately on contact rather than mid-rip.
            float contactDmg = totalDmg * ContactDamageShare;
            float dealt = contactDmg > 0f ? RohanCombo.ApplyRohanDamage(sim, caster, victim, contactDmg, isDirect: source == this) : 0f;
            if (sim.WasHitCountered(caster, victim, dealt)) return;

            if (!caster.IsAlive || Simulation.IsEffectivelyStunned(caster) || !victim.IsAlive) return;

            bool holdGrab = StunDuration > 0f
                && Simulation.CanGrabEnemy(sim, caster, victim, source.EffectiveCombatLevel(caster))
                && (!sim.IsAuthority || (sim.ApplyModifier<StunModifier>(victim, caster, StunDuration) != null
                    && Simulation.IsEffectivelyStunned(victim)));
            if (!holdGrab)
            {
                // Stun immunity still allows damage and a torn page, but no forced movement.
                FinishRipSnap(sim, caster, victim, dir, source, displace: false);
                return;
            }

            RipDuration = StunDuration;
            RipRemaining = StunDuration;
            RipVictimId = victim.Id;
            RipFromMelee = source != this;
            caster.MoveTarget = null;
            caster.AttackWardId = -1;

            EmitRipCue(sim, caster, victim.Id, victim.Position, hudSlot: 0xF, CueStart);
        }

        internal override void StepAbility(Simulation sim, Unit caster, float dt, float cdDt)
        {
            if (!IsRipping) return;

            if (caster == null || !caster.IsAlive || Simulation.IsEffectivelyStunned(caster))
            {
                AbortRip(sim, caster);
                return;
            }

            var victim = sim.GetUnit(RipVictimId);
            if (victim == null || !victim.IsAlive || victim.IsHiddenFromMap
                || !sim.CanHitEnemy(caster, victim, isDirect: !RipFromMelee)
                || Vector2.DistanceSquared(caster.Position, victim.Position) > LeashRange * LeashRange)
            {
                AbortRip(sim, caster);
                return;
            }

            // If the victim's stun was dispelled early (e.g. Cleanse / Inspiration), abort the page rip cleanly.
            // Ignore the final 2-tick spawn-order boundary where the victim's stun ticks down one tick before caster's RipRemaining.
            if (sim.IsAuthority && RipRemaining > Simulation.TickDt * 2f && !Simulation.IsEffectivelyStunned(victim))
            {
                AbortRip(sim, caster);
                return;
            }

            var dir = Simulation.SafeDirection(caster.Position, victim.Position, caster.Facing, out _);
            Simulation.Face(caster, dir, instant: true);

            RipRemaining = Math.Max(0f, RipRemaining - dt);
            if (RipRemaining <= Simulation.Epsilon)
            {
                Ability source = RipFromMelee ? RohanQ.Of(caster).Melee : this;
                using (sim.BeginAbilityDamageScope(caster, source))
                    FinishRipSnap(sim, caster, victim, dir, source, displace: true);
            }
        }

        internal override bool StepPostTurn(Simulation sim, Unit caster, float dt) => IsRipping;

        internal override void OnEnemyDispelled(Simulation sim, Unit owner, Unit dispelledTarget, bool strong)
        {
            // Explicit cleansing also wins on the last tick, when a natural stun expiry is tolerated.
            if (IsRipping && RipVictimId == dispelledTarget.Id)
                AbortRip(sim, owner);
        }

        internal override void OnOwnerStunned(Simulation sim, Unit caster, bool subTick)
        {
            if (IsRipping) AbortRip(sim, caster);
        }

        internal override void CancelActive(Simulation sim, Unit caster)
        {
            if (IsRipping) AbortRip(sim, caster);
        }

        internal override void OnOwnerKilled(Simulation sim, Unit caster)
        {
            if (IsRipping) AbortRip(sim, caster);
        }

        void FinishRipSnap(Simulation sim, Unit caster, Unit victim, Vector2 dir, Ability source, bool displace)
        {
            float snapDmg = PageDamage(caster, victim, fromE: source == this) * (1f - ContactDamageShare);
            if (displace)
            {
                // Only a delayed snap can meet a new shield after the initial contact.
                var defense = sim.ResolveDefense(victim, source.EffectiveCombatLevel(caster), dir, caster.Position,
                    canParry: false, out _, victim.Position,
                    blockedDamage: sim.EstimateHitDamage(caster, victim, snapDmg, magical: !RohanCombo.IsAwakened(caster)),
                    attackerAbility: source, attacker: caster);
                if (defense == DefenseResult.Blocked || defense == DefenseResult.Parried)
                {
                    AbortRip(sim, caster);
                    return;
                }
                ClearRipState();
            }
            float dealt = snapDmg > 0f && victim.IsAlive
                ? RohanCombo.ApplyRohanDamage(sim, caster, victim, snapDmg, isDirect: source == this)
                : 0f;
            if (sim.WasHitCountered(caster, victim, dealt))
            {
                EmitRipCue(sim, caster, victim.Id, victim.Position, 0xF, CueAbort);
                return;
            }

            int chosenHudSlot = 0xF;
            if (victim.IsAlive)
            {
                if (displace && KnockbackDistance > 0f && KnockbackDuration > 0f
                    && Simulation.CanGrabEnemy(sim, caster, victim, source.EffectiveCombatLevel(caster)))
                    sim.ApplyKnockback(victim, caster, dir, KnockbackDistance, KnockbackDuration,
                        height: 0f, isDirect: source == this, source: source);

                if (sim.IsAuthority && TryRipRandomSkill(sim, caster, victim, EffectiveDisableDuration(caster), ripSeq, out int pickedHudSlot, source))
                    chosenHudSlot = pickedHudSlot;
            }
            else if (sim.IsAuthority)
            {
                RohanTalents.RecordRippedPage(sim, caster, victim, source);
            }

            EmitRipCue(sim, caster, victim.Id, victim.Position, chosenHudSlot, CueFinish);
        }

        /// <summary>
        /// Disables one random eligible QWER basic skill on <paramref name="victim"/> via <see cref="RohanRippedPageModifier"/>.
        /// Shared by Rohan E («Rip Page»), Empowered Q, Paper Stack knockback, and T («Immortal Art»).
        /// </summary>
        internal static bool TryRipRandomSkill(Simulation sim, Unit caster, Unit victim, float duration, int salt, out int pickedHudSlot, Ability source = null)
        {
            pickedHudSlot = 0xF;
            if (sim == null || !sim.IsAuthority || caster == null || victim == null || !victim.IsAlive || !(duration > 0f))
                return false;
            var ripTarget = victim.SharesOwnerHealth ? (sim.HealthPoolUnit(victim) ?? victim) : victim;
            if (!ripTarget.IsAlive) return false;
            if (!TryPickRippableSlot(sim, caster, ripTarget, salt, out int chosenAbIdx, out int hudSlot))
                return false;
            var mod = sim.ApplyModifier<RohanRippedPageModifier>(ripTarget, caster, duration);
            if (mod == null) return false;
            if (!mod.AddOrRefreshSlot(chosenAbIdx, hudSlot, duration)) return false;
            pickedHudSlot = hudSlot;
            RohanTalents.RecordRippedPage(sim, caster, ripTarget, source);
            return true;
        }

        void AbortRip(Simulation sim, Unit caster)
        {
            int victimId = RipVictimId;
            ClearRipState();
            if (sim != null && caster != null && victimId >= 0)
            {
                var victim = sim.GetUnit(victimId);
                EmitRipCue(sim, caster, victimId, victim != null ? victim.Position : caster.Position, hudSlot: 0xF, CueAbort);
            }
        }

        void ClearRipState()
        {
            RipRemaining = 0f;
            RipDuration = 0f;
            RipVictimId = -1;
            RipFromMelee = false;
        }

        void EmitRipCue(Simulation sim, Unit caster, int victimId, Vector2 pos, int hudSlot, int cueKind)
        {
            ripSeq = (ripSeq + 1) & 0xFFFF;
            EmitCue(sim, caster, EncodeRipCue(victimId, hudSlot, cueKind, ripSeq), position: pos);
        }

        static bool TryPickRippableSlot(Simulation sim, Unit caster, Unit victim, int seq, out int abilityIndex, out int hudSlot)
        {
            abilityIndex = -1;
            hudSlot = 0xF;

            var slots = Loadouts.Slots(victim.Loadout);
            if (slots == null || slots.Count == 0) return false;

            Span<int> unrippedAb = stackalloc int[4];
            Span<int> unrippedHud = stackalloc int[4];
            int unrippedCount = 0;

            Span<int> eligibleAb = stackalloc int[4];
            Span<int> eligibleHud = stackalloc int[4];
            int eligibleCount = 0;

            for (int i = 0; i < RippableHudSlots.Length; i++)
            {
                int h = RippableHudSlots[i];
                if (h < 0 || h >= slots.Count) continue;
                int abIdx = slots[h];
                if (abIdx < 0 || abIdx >= victim.Abilities.Count) continue;
                var ab = victim.Abilities[abIdx];
                if (ab.IsHiddenSlot(victim)) continue;
                if (ab.IsPassiveFor(victim) && !ab.HasActiveForm) continue;

                eligibleAb[eligibleCount] = abIdx;
                eligibleHud[eligibleCount] = h;
                eligibleCount++;

                if (!IsSlotAlreadyRipped(victim, abIdx))
                {
                    unrippedAb[unrippedCount] = abIdx;
                    unrippedHud[unrippedCount] = h;
                    unrippedCount++;
                }
            }

            if (eligibleCount == 0) return false;

            uint hash = unchecked(
                (uint)(sim.Tick * 2654435761L)
                ^ (uint)(caster.Id * 40503)
                ^ (uint)(victim.Id * 12289)
                ^ (uint)((seq + 1) * 7919)
                ^ (uint)(unrippedCount * 3571));
            hash ^= hash >> 16;
            hash *= 0x7feb352du;
            hash ^= hash >> 15;

            if (unrippedCount > 0)
            {
                int pick = (int)(hash % (uint)unrippedCount);
                abilityIndex = unrippedAb[pick];
                hudSlot = unrippedHud[pick];
                return true;
            }

            int fallback = (int)(hash % (uint)eligibleCount);
            abilityIndex = eligibleAb[fallback];
            hudSlot = eligibleHud[fallback];
            return true;
        }

        static bool IsSlotAlreadyRipped(Unit victim, int abilityIndex)
        {
            var mods = victim.Modifiers;
            for (int i = 0; i < mods.Count; i++)
                if (mods[i] is RohanRippedPageModifier rip && rip.HasAbilityDisabled(abilityIndex))
                    return true;
            return false;
        }

        internal override bool HasSnapshotState => ripSeq != 0 || IsRipping;

        internal override void WriteState(BinaryWriter w)
        {
            w.Write(ripSeq);
            w.Write(RipRemaining);
            w.Write(RipDuration);
            w.Write(RipVictimId);
            w.Write(RipFromMelee);
        }

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            int seq = r.ReadInt32();
            float rem = r.ReadSingle();
            float dur = r.ReadSingle();
            int victimId = r.ReadInt32();
            bool fromMelee = r.ReadBoolean();
            if (seq < 0 || seq > 0xFFFF
                || !(rem >= 0f) || float.IsInfinity(rem)
                || !(dur >= 0f) || float.IsInfinity(dur)
                || victimId < -1 || victimId >= sim.Units.Count
                || (fromMelee && (victimId < 0 || rem <= 0f || RohanQ.Of(caster) == null)))
                throw new InvalidDataException("Bad RohanE state.");
            ripSeq = seq;
            RipRemaining = rem;
            RipDuration = dur;
            RipVictimId = victimId;
            RipFromMelee = fromMelee;
        }

        internal override void ResetSnapshotState()
        {
            ripSeq = 0;
            ClearRipState();
        }
    }
}
