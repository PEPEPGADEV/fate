using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    /// <summary>
    /// Kishibe Rohan E ground cast («Пачка бумаги», rohan_e_stack): places a stack of manga sheets on the ground
    /// for up to 20 s on its own independent cooldown (never putting unit-targeted E on cooldown).
    /// When an enemy touches the stack, it bursts into flying Q-like sheets in all directions:
    /// - Simple contact: at most 1 sheet hit (1× Q damage) and 1 Q mark stack per burst.
    /// - Hostile knockback / throw into the stack: 3× Q sheet damage + rips a random QWER skill page.
    /// </summary>
    public sealed class RohanPaperStack : Ability
    {
        public const string Name = "rohan_e_stack";
        public const int CuePlaced = 0;
        public const int CueBurstNormal = 1;
        public const int CueBurstKnockback = 2;
        public const int CueSheetHit = 3;
        public const int CueBurstDetonation = 4;
        public const int CueBurstKnockbackDetonation = 5;

        const int MaxHardStacks = 8;
        const int MaxBurstHitEntries = 64;

        public struct StackEntry
        {
            public int Id;
            public Vector2 Position;
            public float Remaining;
            public float Duration;
            public float FacingAngle;
            public float ChainRemaining;
        }

        struct BurstHitEntry
        {
            public byte BurstId;
            public int UnitId;
        }

        public static int EncodeCue(int cueKind, int victimId, int hudSlot) =>
            ((victimId + 1) << 8) | ((hudSlot & 0xF) << 4) | (cueKind & 0xF);

        public static void DecodeCue(int secondaryId, out int cueKind, out int victimId, out int hudSlot)
        {
            cueKind = secondaryId & 0xF;
            hudSlot = (secondaryId >> 4) & 0xF;
            victimId = (secondaryId >> 8) - 1;
        }

        public int CombatLevel { get; set; } = 1;
        public float CastRange { get; private set; } = 650f;
        public float StackDuration { get; private set; } = 20f;
        public float TriggerRadius { get; private set; } = 75f;
        public float MinStackSpacing { get; private set; } = 200f;
        public int SheetCount { get; private set; } = 8;
        public float SheetRange { get; private set; } = 1050f;
        public float KnockbackDamageMultiplier { get; private set; } = 3f;
        public int KnockbackMarkStacks { get; private set; } = 1;
        public int MaxStacks { get; private set; } = 3;

        readonly List<StackEntry> stacks = new List<StackEntry>(4);
        readonly List<BurstHitEntry> burstHits = new List<BurstHitEntry>(16);
        readonly List<StackEntry> scratchStacks = new List<StackEntry>(4);
        readonly List<BurstHitEntry> scratchBurstHits = new List<BurstHitEntry>(16);
        int nextStackId;
        byte nextBurstId;

        public IReadOnlyList<StackEntry> ActiveStacks => stacks;

        public static RohanPaperStack Of(Unit owner) => owner?.FindAbility<RohanPaperStack>();

        public static RohanPaperStack FromData()
        {
            var kv = HeroData.Ability(Name);
            var values = Kv1.Block(kv, "AbilityValues");
            return new RohanPaperStack
            {
                CombatLevel = Math.Max(0, (int)Kv1.Float(kv, "CombatLevel", 1f)),
                CastTime = Kv1.Float(values, "custom_cast_time", 0.16f),
                Cooldown = Kv1.Float(values, "custom_cooldown", 10f),
                CastRange = Math.Max(60f, Kv1.Float(values, "cast_range", 650f)),
                StackDuration = Math.Max(1f, Kv1.Float(values, "duration", 20f)),
                TriggerRadius = Math.Max(20f, Kv1.Float(values, "trigger_radius", 75f)),
                MinStackSpacing = Math.Max(0f, Kv1.Float(values, "min_stack_spacing", 200f)),
                SheetCount = Math.Clamp((int)Kv1.Float(values, "sheet_count", 8f), 1, 16),
                SheetRange = Math.Max(100f, Kv1.Float(values, "sheet_range", 1050f)),
                KnockbackDamageMultiplier = Math.Max(1f, Kv1.Float(values, "knockback_damage_multiplier", 3f)),
                KnockbackMarkStacks = Math.Clamp((int)Kv1.Float(values, "knockback_mark_stacks", 1f), 0, 3),
                MaxStacks = Math.Clamp((int)Kv1.Float(values, "max_stacks", 3f), 1, MaxHardStacks),
            };
        }

        public override DamageKind DamageKind => DamageKind.Magical;
        internal override AbilityMimicKind MimicKind => AbilityMimicKind.WindBlade;
        public override DamageKind DamageKindFor(Unit caster) => RohanCombo.RohanDamageKindFor(caster);
        public override int BaseCombatLevel => CombatLevel;
        public override int EffectiveCombatLevel(Unit caster) => Simulation.BoostCombatLevel(caster, CombatLevel);
        public int EffectiveMaxStacks(Unit caster) =>
            Math.Clamp(MaxStacks + (RohanTalents.HasManuscriptDetonation(caster) ? RohanTalents.ManuscriptBonusMaxStacks : 0), 1, MaxHardStacks);
        public float EffectiveSheetDamageMultiplier(Unit caster, RohanQ q = null) =>
            ((q ?? RohanQ.Of(caster))?.DamageMultiplier ?? 1.0f) + RohanTalents.PaperStackIntBonusFor(caster);
        public float EffectiveDetonationDamageMultiplier(Unit caster) =>
            RohanTalents.ManuscriptDamageMultiplier + RohanTalents.ManuscriptIntBonusFor(caster);
        public float EffectiveStackDuration(Unit caster) =>
            StackDuration + (RohanTalents.HasManuscriptDetonation(caster) ? RohanTalents.ManuscriptDurationBonus : 0f);
        public override float EffectiveCooldown(Unit caster)
        {
            float baseCd = RohanTalents.HasManuscriptDetonation(caster)
                ? Math.Max(0.5f, Cooldown - RohanTalents.ManuscriptCooldownReduction)
                : Cooldown;
            return baseCd * (caster?.CooldownMultiplier ?? 1f);
        }
        public override float RangeHint => CastRange;
        public override bool AimOnHudClick => true;
        internal override bool IsHiddenSlot(Unit caster) => true;
        public override Ability AltSlotAbility(Simulation sim, Unit caster) => CastFrom;

        public Vector2 ResolvePlacementPoint(Simulation sim, Unit caster, Vector2 aimPoint)
        {
            if (caster == null) return aimPoint;
            var dir = Simulation.SafeDirection(caster.Position, aimPoint, caster.Facing, out double rawDist);
            float dist = (float)Math.Min(rawDist, CastRange);
            var rawPos = dist > 1e-3f ? caster.Position + dir * dist : caster.Position;
            if (sim != null && sim.Nav != null && sim.Nav.IsLoaded)
            {
                byte zone = sim.Nav.ZoneId(caster.Position.X, caster.Position.Y);
                return sim.SettleOnNav(rawPos, zone);
            }
            return rawPos;
        }

        public bool IsTooCloseToExistingStack(Vector2 point)
        {
            if (!(MinStackSpacing > 0f)) return false;
            float minSq = MinStackSpacing * MinStackSpacing;
            for (int i = 0; i < stacks.Count; i++)
                if (Vector2.DistanceSquared(stacks[i].Position, point) < minSq)
                    return true;
            return false;
        }

        protected internal override bool CanTarget(Simulation sim, Unit caster, CastTarget target) =>
            target.Unit == null && !target.IsVector
            && !IsTooCloseToExistingStack(ResolvePlacementPoint(sim, caster, target.Point));

        protected internal override bool CanCompleteCast(Simulation sim, Unit caster, CastTarget target) =>
            CanTarget(sim, caster, target);

        protected internal override void OnCastStart(Simulation sim, Unit caster)
        {
            var dir = Simulation.SafeDirection(caster.Position, caster.CastTarget.Point, caster.Facing, out _);
            Simulation.Face(caster, dir, instant: true);
        }

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            var dir = Simulation.SafeDirection(caster.Position, target.Point, caster.Facing, out _);
            Simulation.Face(caster, dir, instant: true);

            var pos = ResolvePlacementPoint(sim, caster, target.Point);
            if (IsTooCloseToExistingStack(pos)) return;

            int maxStacks = EffectiveMaxStacks(caster);
            while (stacks.Count >= maxStacks)
                stacks.RemoveAt(0);

            float dur = EffectiveStackDuration(caster);
            nextStackId = nextStackId >= 0xFFFF ? 1 : nextStackId + 1;
            stacks.Add(new StackEntry
            {
                Id = nextStackId,
                Position = pos,
                Remaining = dur,
                Duration = dur,
                FacingAngle = MathF.Atan2(dir.Y, dir.X),
            });

            EmitCue(sim, caster, pos, EncodeCue(CuePlaced, -1, 0xF));
        }

        internal override void StepAlways(Simulation sim, Unit caster)
        {
            float dt = Simulation.TickDt;
            for (int i = stacks.Count - 1; i >= 0; i--)
            {
                var st = stacks[i];
                st.Remaining -= dt;
                if (st.Remaining <= Simulation.Epsilon)
                    stacks.RemoveAt(i);
                else
                    stacks[i] = st;
            }

            if (burstHits.Count > 0 && !HasLiveOwnProjectiles(sim, caster))
                burstHits.Clear();
        }

        internal override void ClearInSnowSlot(Simulation sim, Unit caster, int slot)
        {
            for (int i = stacks.Count - 1; i >= 0; i--)
                if (MapNavGrid.SnowArenaSlotOf(stacks[i].Position.X, stacks[i].Position.Y) == slot)
                    stacks.RemoveAt(i);
        }

        internal void OnManuscriptDetonationRemoved()
        {
            for (int i = 0; i < stacks.Count; i++)
            {
                var st = stacks[i];
                if (st.ChainRemaining > 0f)
                {
                    st.ChainRemaining = 0f;
                    stacks[i] = st;
                }
            }
            while (stacks.Count > MaxStacks)
                stacks.RemoveAt(0);
        }

        internal void TryDetonateStacksAlongSegment(
            Simulation sim, Unit caster, Vector2 from, Vector2 to, float projRadius, Vector2 aimDir)
        {
            if (stacks.Count == 0 || sim == null || caster == null || !RohanTalents.HasManuscriptDetonation(caster))
                return;
            float hitReach = TriggerRadius + Math.Max(0f, projRadius);
            for (int i = stacks.Count - 1; i >= 0; i--)
            {
                var st = stacks[i];
                if (Simulation.DistanceToSegment(st.Position, from, to) > hitReach)
                    continue;
                stacks.RemoveAt(i);
                DetonateManuscript(sim, caster, st, knockedVictim: null, aimDir: aimDir);
            }
        }

        internal override void FollowAfterDashes(Simulation sim, Unit caster)
        {
            if (stacks.Count == 0 || sim == null || caster == null) return;

            bool hasDetonation = RohanTalents.HasManuscriptDetonation(caster);

            // 1. Advance armed chain-detonation timers from previous bursts before igniting new chains.
            if (hasDetonation)
            {
                scratchStacks.Clear();
                for (int i = stacks.Count - 1; i >= 0; i--)
                {
                    var st = stacks[i];
                    if (st.ChainRemaining <= 0f) continue;
                    st.ChainRemaining -= Simulation.TickDt;
                    if (st.ChainRemaining <= Simulation.Epsilon)
                    {
                        stacks.RemoveAt(i);
                        scratchStacks.Add(st);
                    }
                    else
                    {
                        stacks[i] = st;
                    }
                }
                for (int i = 0; i < scratchStacks.Count; i++)
                {
                    var st = scratchStacks[i];
                    DetonateManuscript(sim, caster, st, knockedVictim: null,
                        aimDir: new Vector2(MathF.Cos(st.FacingAngle), MathF.Sin(st.FacingAngle)));
                }
                scratchStacks.Clear();
                if (stacks.Count == 0) return;
            }

            // 2. Enemy physical contact / hostile knockback into remaining stacks.
            float reach = TriggerRadius + Simulation.HullRadius;
            float reachSq = reach * reach;

            for (int i = stacks.Count - 1; i >= 0; i--)
            {
                var stack = stacks[i];
                Unit trigger = null;
                bool triggerKnocked = false;
                float bestDistSq = float.MaxValue;

                var units = sim.Units;
                for (int uIdx = 0; uIdx < units.Count; uIdx++)
                {
                    var enemy = units[uIdx];
                    if (enemy == null || !enemy.IsAlive || enemy.Kind == UnitKind.Ward) continue;
                    float dSq = Vector2.DistanceSquared(stack.Position, enemy.Position);
                    if (dSq > reachSq) continue;
                    if (!sim.CanHitEnemy(caster, enemy, isDirect: false)) continue;
                    if (RohanThrowCarryModifier.Of(enemy) is RohanThrowCarryModifier carry
                        && carry.Phase == RohanThrowCarryModifier.ThrowPhase.GrabHold)
                        continue;

                    bool knocked = enemy.LastHostileForcedMoveTick == sim.Tick;
                    if (triggerKnocked && !knocked) continue;
                    if (knocked == triggerKnocked && dSq >= bestDistSq) continue;

                    trigger = enemy;
                    triggerKnocked = knocked;
                    bestDistSq = dSq;
                }

                if (trigger == null) continue;

                stacks.RemoveAt(i);
                if (triggerKnocked && hasDetonation)
                {
                    var hitDir = Simulation.SafeDirection(stack.Position, trigger.Position,
                        new Vector2(MathF.Cos(stack.FacingAngle), MathF.Sin(stack.FacingAngle)), out _);
                    DetonateManuscript(sim, caster, stack, knockedVictim: trigger, aimDir: hitDir);
                }
                else
                {
                    BurstStack(sim, caster, stack, trigger, triggerKnocked);
                }
            }
        }

        static bool IsOverpoweredByDash(Simulation sim, Unit caster, Unit victim, int effLevel, Vector2 origin)
        {
            if (victim.Dash is not DashState td || !(td.Params.Level > 0 || td.Params.ClashesAtZeroLevel)
                || td.PendingEnd != null || Simulation.IsEffectivelyStunned(victim) || victim.IsHiddenFromMap)
                return false;
            int stackLvl = Simulation.BoostLevelAgainst(caster, victim, effLevel, 0, minLevel: effLevel == 0 ? 0 : 1);
            int dashLvl = Simulation.BoostLevelAgainst(victim, caster, td.Params.Level, td.Params.LevelClampDelta,
                minLevel: td.Params.ClashesAtZeroLevel ? 0 : 1);
            bool deflects = td.AbilityIndex >= 0 && td.AbilityIndex < victim.abilities.Count
                && victim.abilities[td.AbilityIndex].DeflectsClashingAttacks(victim, td);
            if (dashLvl > stackLvl || (dashLvl == stackLvl && deflects))
            {
                sim.EmitEvent(victim.Id, deflects ? SimEventKind.DefenseParried : SimEventKind.DefensePierced, position: origin);
                return true;
            }
            return false;
        }

        void DetonateManuscript(Simulation sim, Unit caster, StackEntry stack, Unit knockedVictim, Vector2 aimDir)
        {
            var q = RohanQ.Of(caster);
            var e = CastFrom as RohanE ?? RohanE.Of(caster);
            int effLevel = EffectiveCombatLevel(caster);
            float sheetMult = EffectiveSheetDamageMultiplier(caster, q);
            float explosionRawDmg = caster.Intelligence * EffectiveDetonationDamageMultiplier(caster);
            float knockedRawDmg = caster.Intelligence * sheetMult * KnockbackDamageMultiplier;
            float radius = RohanTalents.ManuscriptExplosionRadius;
            float radiusSq = radius * radius;
            var fallbackDir = Simulation.SafeForwardOr(aimDir,
                new Vector2(MathF.Cos(stack.FacingAngle), MathF.Sin(stack.FacingAngle)));

            byte burstId = AllocateBurstId();

            // Arm neighboring stacks within explosion radius for chained detonation.
            float chainDelay = RohanTalents.ManuscriptChainDelay;
            for (int i = 0; i < stacks.Count; i++)
            {
                var other = stacks[i];
                if (Vector2.DistanceSquared(stack.Position, other.Position) > radiusSq) continue;
                if (other.ChainRemaining <= 0f || other.ChainRemaining > chainDelay)
                {
                    other.ChainRemaining = chainDelay;
                    stacks[i] = other;
                }
            }

            int pickedHudSlot = 0xF;
            bool knockedHitLanded = false;
            using (sim.BeginAbilityDamageScope(caster, this))
            {
                if (knockedVictim != null)
                {
                    RecordBurstHit(burstId, knockedVictim.Id);
                    var hitDir = Simulation.SafeDirection(stack.Position, knockedVictim.Position, fallbackDir, out _);
                    if (!IsOverpoweredByDash(sim, caster, knockedVictim, effLevel, stack.Position))
                    {
                        float estDmg = sim.EstimateHitDamage(caster, knockedVictim, knockedRawDmg, magical: !RohanCombo.IsAwakened(caster));
                        var defense = sim.ResolveDefense(
                            knockedVictim, effLevel, hitDir, stack.Position,
                            canParry: false, out _, knockedVictim.Position,
                            blockedDamage: estDmg, attackerAbility: this, attacker: caster, isUnitTargeted: false);
                        knockedHitLanded = defense != DefenseResult.Blocked && defense != DefenseResult.Parried;
                        if (knockedHitLanded)
                        {
                            float dealt = knockedRawDmg > 0f ? RohanCombo.ApplyRohanDamage(sim, caster, knockedVictim, knockedRawDmg, isDirect: false) : 0f;
                            if (!sim.WasHitCountered(caster, knockedVictim, dealt))
                            {
                                if (knockedVictim.IsAlive)
                                {
                                    if (q != null)
                                        q.ApplyPaperMark(sim, caster, knockedVictim, RohanTalents.ManuscriptMarkStacks);
                                    if (sim.IsAuthority && e != null)
                                        RohanE.TryRipRandomSkill(sim, caster, knockedVictim, e.EffectiveDisableDuration(caster),
                                            (stack.Id << 4) ^ burstId, out pickedHudSlot, this);
                                }
                                else if (sim.IsAuthority)
                                {
                                    RohanTalents.RecordRippedPage(sim, caster, knockedVictim, this);
                                }
                            }
                        }
                    }
                }

                var units = sim.Units;
                for (int uIdx = 0; uIdx < units.Count; uIdx++)
                {
                    var enemy = units[uIdx];
                    if (enemy == null || !enemy.IsAlive || enemy.Kind == UnitKind.Ward || enemy == knockedVictim)
                        continue;
                    if (!sim.CanHitEnemy(caster, enemy, isDirect: false)) continue;
                    if (Vector2.DistanceSquared(stack.Position, enemy.Position) > radiusSq) continue;

                    RecordBurstHit(burstId, enemy.Id);
                    var hitDir = Simulation.SafeDirection(stack.Position, enemy.Position, fallbackDir, out _);
                    if (IsOverpoweredByDash(sim, caster, enemy, effLevel, stack.Position)) continue;

                    float estDmg = sim.EstimateHitDamage(caster, enemy, explosionRawDmg, magical: !RohanCombo.IsAwakened(caster));
                    var defense = sim.ResolveDefense(
                        enemy, effLevel, hitDir, stack.Position,
                        canParry: false, out _, enemy.Position,
                        blockedDamage: estDmg, attackerAbility: this, attacker: caster, isUnitTargeted: false);
                    if (defense == DefenseResult.Blocked || defense == DefenseResult.Parried) continue;

                    float dealt = explosionRawDmg > 0f ? RohanCombo.ApplyRohanDamage(sim, caster, enemy, explosionRawDmg, isDirect: false) : 0f;
                    if (sim.WasHitCountered(caster, enemy, dealt) || !enemy.IsAlive) continue;

                    if (q != null)
                        q.ApplyPaperMark(sim, caster, enemy, RohanTalents.ManuscriptMarkStacks);

                    if (Simulation.CanGrabEnemy(sim, caster, enemy, effLevel))
                        sim.ApplyKnockback(enemy, caster, hitDir,
                            RohanTalents.ManuscriptKnockbackDistance,
                            RohanTalents.ManuscriptKnockbackDuration,
                            height: RohanTalents.ManuscriptKnockbackHeight,
                            isDirect: false, source: this);
                }
            }

            EmitCue(sim, caster, stack.Position,
                knockedVictim != null && knockedHitLanded
                    ? EncodeCue(CueBurstKnockbackDetonation, knockedVictim.Id, pickedHudSlot)
                    : EncodeCue(CueBurstDetonation, -1, 0xF));

            LaunchBurstSheets(sim, caster, q, stack.Position, fallbackDir, effLevel, burstId);
        }

        void BurstStack(Simulation sim, Unit caster, StackEntry stack, Unit victim, bool knockedIn)
        {
            var q = RohanQ.Of(caster);
            var e = CastFrom as RohanE ?? RohanE.Of(caster);
            int effLevel = EffectiveCombatLevel(caster);
            float baseDmg = caster.Intelligence * EffectiveSheetDamageMultiplier(caster, q);
            float rawDmg = knockedIn ? baseDmg * KnockbackDamageMultiplier : baseDmg;
            var hitDir = Simulation.SafeDirection(stack.Position, victim.Position,
                new Vector2(MathF.Cos(stack.FacingAngle), MathF.Sin(stack.FacingAngle)), out _);

            byte burstId = AllocateBurstId();
            RecordBurstHit(burstId, victim.Id);

            int pickedHudSlot = 0xF;
            bool hitLanded = false;
            using (sim.BeginAbilityDamageScope(caster, this))
            {
                if (!IsOverpoweredByDash(sim, caster, victim, effLevel, stack.Position))
                {
                    float estDmg = sim.EstimateHitDamage(caster, victim, rawDmg, magical: !RohanCombo.IsAwakened(caster));
                    var defense = sim.ResolveDefense(
                        victim, effLevel, hitDir, stack.Position,
                        canParry: false, out _, victim.Position,
                        blockedDamage: estDmg, attackerAbility: this, attacker: caster, isUnitTargeted: false);

                    hitLanded = defense != DefenseResult.Blocked && defense != DefenseResult.Parried;
                    if (hitLanded)
                    {
                        float dealt = rawDmg > 0f ? RohanCombo.ApplyRohanDamage(sim, caster, victim, rawDmg, isDirect: false) : 0f;
                        bool countered = sim.WasHitCountered(caster, victim, dealt);
                        if (!countered)
                        {
                            if (victim.IsAlive)
                            {
                                int markStacks = knockedIn ? KnockbackMarkStacks : 1;
                                if (markStacks > 0 && q != null)
                                    q.ApplyPaperMark(sim, caster, victim, markStacks);

                                if (knockedIn && sim.IsAuthority && e != null)
                                    RohanE.TryRipRandomSkill(sim, caster, victim, e.EffectiveDisableDuration(caster), (stack.Id << 4) ^ burstId, out pickedHudSlot, this);
                            }
                            else if (knockedIn && sim.IsAuthority)
                            {
                                RohanTalents.RecordRippedPage(sim, caster, victim, this);
                            }
                        }
                    }
                }
            }

            EmitCue(sim, caster, stack.Position,
                EncodeCue(knockedIn && hitLanded ? CueBurstKnockback : CueBurstNormal, victim.Id, pickedHudSlot));

            LaunchBurstSheets(sim, caster, q, stack.Position, hitDir, effLevel, burstId);
        }

        void LaunchBurstSheets(Simulation sim, Unit caster, RohanQ q, Vector2 origin, Vector2 baseDir, int effLevel, byte burstId)
        {
            float speed = q != null ? q.Speed : 1500f;
            float hitRadius = q != null ? q.HitRadius : 65f;
            float range = SheetRange > 0f ? SheetRange : (q != null ? q.Range : 1050f);
            float baseAngle = MathF.Atan2(baseDir.Y, baseDir.X);
            float stepAngle = MathF.PI * 2f / Math.Max(1, SheetCount);
            var shot = ProjectileParams.Linear(hitRadius, effLevel);
            float duration = speed > 1e-3f ? range / speed + Simulation.TickDt : Simulation.TickDt;

            for (int k = 0; k < SheetCount; k++)
            {
                float ang = baseAngle + stepAngle * k;
                var dir = new Vector2(MathF.Cos(ang), MathF.Sin(ang));
                var proj = sim.LaunchProjectile(caster, this, dir, speed, range, duration, shot, origin: origin);
                if (proj != null) proj.Variant = burstId;
            }
        }

        static bool IsAlliedBurstSheet(Simulation sim, Unit source, Projectile projectile) =>
            projectile != null && source != null && projectile.Variant != 0
            && (!projectile.Parried || (sim?.GetUnit(projectile.SenderId) is Unit sender && sim.AreAllies(sender, source)));

        internal override bool CanProjectileHitTarget(Simulation sim, Unit source, Projectile projectile, Unit target)
        {
            if (target != null && IsAlliedBurstSheet(sim, source, projectile)
                && HasBurstHit(projectile.Variant, target.Id))
                return false;
            return true;
        }

        protected internal override float EstimateProjectileHitDamage(Simulation sim, Unit source, Projectile projectile, Unit target)
        {
            var attacker = sim.EffectiveProjectileAttacker(projectile, source);
            float mult = EffectiveSheetDamageMultiplier(source);
            return sim.EstimateHitDamage(attacker, target, attacker.Intelligence * mult, magical: !RohanCombo.IsAwakened(attacker));
        }

        protected internal override void OnProjectileHit(Simulation sim, Unit source, Projectile projectile, Unit target)
        {
            if (IsAlliedBurstSheet(sim, source, projectile))
            {
                if (HasBurstHit(projectile.Variant, target.Id)) return;
                RecordBurstHit(projectile.Variant, target.Id);
            }

            var q = RohanQ.Of(source);
            var attacker = sim.EffectiveProjectileAttacker(projectile, source);
            float mult = EffectiveSheetDamageMultiplier(source, q);
            float dealt = RohanCombo.ApplyRohanDamage(sim, attacker, target, attacker.Intelligence * mult, isDirect: false);
            if (sim.WasHitCountered(attacker, target, dealt)) return;

            sim.EmitEvent(source.Id, SimEventKind.AbilityCue, projectile.AbilityIndex,
                position: target.Position, secondaryId: EncodeCue(CueSheetHit, target.Id, 0xF));

            if (!sim.IsAuthority || attacker != source || !target.IsAlive || !source.IsAlive) return;
            q?.ApplyPaperMark(sim, source, target, 1);
        }

        byte AllocateBurstId()
        {
            nextBurstId = nextBurstId >= 255 ? (byte)1 : (byte)(nextBurstId + 1);
            for (int i = burstHits.Count - 1; i >= 0; i--)
                if (burstHits[i].BurstId == nextBurstId)
                    burstHits.RemoveAt(i);
            return nextBurstId;
        }

        bool HasBurstHit(byte burstId, int unitId)
        {
            for (int i = 0; i < burstHits.Count; i++)
                if (burstHits[i].BurstId == burstId && burstHits[i].UnitId == unitId)
                    return true;
            return false;
        }

        void RecordBurstHit(byte burstId, int unitId)
        {
            if (HasBurstHit(burstId, unitId)) return;
            while (burstHits.Count >= MaxBurstHitEntries)
                burstHits.RemoveAt(0);
            burstHits.Add(new BurstHitEntry { BurstId = burstId, UnitId = unitId });
        }

        bool HasLiveOwnProjectiles(Simulation sim, Unit caster)
        {
            int idx = caster.abilities.IndexOf(this);
            if (idx < 0) return false;
            var projs = sim.Projectiles;
            for (int i = 0; i < projs.Count; i++)
                if (projs[i].SourceId == caster.Id && projs[i].AbilityIndex == idx)
                    return true;
            return false;
        }

        void EmitCue(Simulation sim, Unit caster, Vector2 pos, int secondaryId) =>
            base.EmitCue(sim, caster, secondaryId, position: pos);

        internal override bool HasSnapshotState =>
            stacks.Count > 0 || burstHits.Count > 0 || nextStackId != 0 || nextBurstId != 0;

        internal override void WriteState(BinaryWriter w)
        {
            w.Write((ushort)nextStackId);
            w.Write(nextBurstId);
            w.Write((byte)stacks.Count);
            for (int i = 0; i < stacks.Count; i++)
            {
                var s = stacks[i];
                w.Write((ushort)s.Id);
                w.Write(s.Position.X);
                w.Write(s.Position.Y);
                w.Write(s.Remaining);
                w.Write(s.Duration);
                w.Write(s.FacingAngle);
                w.Write(s.ChainRemaining);
            }
            w.Write((byte)burstHits.Count);
            for (int i = 0; i < burstHits.Count; i++)
            {
                w.Write(burstHits[i].BurstId);
                w.Write(burstHits[i].UnitId);
            }
        }

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            int stackSeq = r.ReadUInt16();
            byte burstSeq = r.ReadByte();
            int stackCount = r.ReadByte();
            if (stackCount > MaxHardStacks)
                throw new InvalidDataException("Bad RohanPaperStack stack count.");

            scratchStacks.Clear();
            for (int i = 0; i < stackCount; i++)
            {
                int id = r.ReadUInt16();
                float px = r.ReadSingle();
                float py = r.ReadSingle();
                float rem = r.ReadSingle();
                float dur = r.ReadSingle();
                float ang = r.ReadSingle();
                float chain = r.ReadSingle();
                if (id <= 0 || !float.IsFinite(px) || !float.IsFinite(py)
                    || !(rem > 0f && rem <= 120f) || !(dur > 0f && dur <= 120f) || rem > dur + 1e-3f
                    || !float.IsFinite(ang) || !(chain >= 0f && chain <= 10f))
                    throw new InvalidDataException("Bad RohanPaperStack entry.");
                scratchStacks.Add(new StackEntry
                {
                    Id = id,
                    Position = new Vector2(px, py),
                    Remaining = rem,
                    Duration = dur,
                    FacingAngle = ang,
                    ChainRemaining = chain,
                });
            }

            int hitCount = r.ReadByte();
            if (hitCount > MaxBurstHitEntries)
                throw new InvalidDataException("Bad RohanPaperStack burst hit count.");

            scratchBurstHits.Clear();
            for (int i = 0; i < hitCount; i++)
            {
                byte bid = r.ReadByte();
                int uid = r.ReadInt32();
                if (bid == 0 || uid < 0 || uid >= sim.Units.Count)
                    throw new InvalidDataException("Bad RohanPaperStack burst hit entry.");
                scratchBurstHits.Add(new BurstHitEntry { BurstId = bid, UnitId = uid });
            }

            nextStackId = stackSeq;
            nextBurstId = burstSeq;
            stacks.Clear();
            for (int i = 0; i < scratchStacks.Count; i++) stacks.Add(scratchStacks[i]);
            scratchStacks.Clear();
            burstHits.Clear();
            for (int i = 0; i < scratchBurstHits.Count; i++) burstHits.Add(scratchBurstHits[i]);
            scratchBurstHits.Clear();
        }

        internal override void ResetSnapshotState()
        {
            stacks.Clear();
            burstHits.Clear();
            nextStackId = 0;
            nextBurstId = 0;
        }
    }
}
