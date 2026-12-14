using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    /// <summary>
    /// Red talent "The Family" active D (ricardo_d_family — «БРАТАААН!»):
    /// targets an allied hero within 1200 u and places a 1 s <see cref="RicardoFamilyGuardModifier"/> on them.
    /// On the next enemy damage hit to that ally, Ricardo teleports beside them, pushes them back toward his
    /// old position, absorbs the hit himself, and triggers a free F counter if at 10 Vengeance stacks.
    /// </summary>
    public sealed class RicardoDFamily : Ability
    {
        public const string Name = "ricardo_d_family";
        public const int CueCast = 1;

        public float GuardRange { get; set; } = RicardoTalents.TheFamilyGuardRange;
        public float GuardDuration { get; set; } = RicardoTalents.TheFamilyGuardDuration;
        public float PushDistance { get; set; } = RicardoTalents.TheFamilyPushDistance;
        public float PushDuration { get; set; } = RicardoTalents.TheFamilyPushDuration;

        public static RicardoDFamily Of(Unit unit) => unit?.FindAbility<RicardoDFamily>();

        public static RicardoDFamily FromData()
        {
            if (!HeroData.HasAbility(Name))
            {
                return new RicardoDFamily
                {
                    CastTime = 0.05f,
                    Cooldown = RicardoTalents.TheFamilyGuardCooldown,
                    GuardRange = RicardoTalents.TheFamilyGuardRange,
                    GuardDuration = RicardoTalents.TheFamilyGuardDuration,
                    PushDistance = RicardoTalents.TheFamilyPushDistance,
                    PushDuration = RicardoTalents.TheFamilyPushDuration,
                };
            }
            var v = Kv1.Block(HeroData.Ability(Name), "AbilityValues");
            return new RicardoDFamily
            {
                CastTime = Math.Max(0.02f, Kv1.Float(v, "custom_cast_time", 0.05f)),
                Cooldown = Math.Max(1f, Kv1.Float(v, "custom_cooldown", RicardoTalents.TheFamilyGuardCooldown)),
                GuardRange = Math.Max(200f, Kv1.Float(v, "cast_range", RicardoTalents.TheFamilyGuardRange)),
                GuardDuration = Math.Max(0.25f, Kv1.Float(v, "guard_duration", RicardoTalents.TheFamilyGuardDuration)),
                PushDistance = Math.Max(50f, Kv1.Float(v, "push_distance", RicardoTalents.TheFamilyPushDistance)),
                PushDuration = Math.Max(0.05f, Kv1.Float(v, "push_duration", RicardoTalents.TheFamilyPushDuration)),
            };
        }

        public override bool RequiresUnitTarget => true;
        public override bool PrefersAllyTarget(Unit caster) => true;
        public override bool AllowsSelfTarget(Unit caster) => false;
        public override float UnitCastRange => GuardRange;
        public override float RangeHint => GuardRange;

        protected internal override bool CanCast(Simulation sim, Unit caster) =>
            RicardoTalents.HasTheFamily(caster);

        protected internal override bool CanTarget(Simulation sim, Unit caster, CastTarget target) =>
            target.Unit != null
            && target.Unit != caster
            && target.Unit.Kind == UnitKind.Hero
            && target.Unit.Team == caster.Team
            && target.Unit.IsAlive;

        protected internal override bool CanCompleteCast(Simulation sim, Unit caster, CastTarget target) =>
            CanTarget(sim, caster, target);

        public override float ActiveWindowFraction(Simulation sim, Unit caster, out float remainingSeconds)
        {
            if (sim != null && caster != null)
            {
                for (int i = 0; i < sim.Units.Count; i++)
                {
                    var u = sim.Units[i];
                    if (u == caster || u.Team != caster.Team || !u.IsAlive) continue;
                    var guard = RicardoFamilyGuardModifier.Of(u, caster);
                    if (guard != null && guard.TotalDuration > 1e-4f)
                    {
                        remainingSeconds = Math.Max(0f, guard.Remaining);
                        return Math.Clamp(remainingSeconds / guard.TotalDuration, 0f, 1f);
                    }
                }
            }
            remainingSeconds = 0f;
            return -1f;
        }

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            var ally = target.Unit;
            if (!CanTarget(sim, caster, target)) return;

            if (sim.IsAuthority)
            {
                for (int i = 0; i < sim.Units.Count; i++)
                {
                    var u = sim.Units[i];
                    for (int m = u.modifiers.Count - 1; m >= 0; m--)
                        if (u.modifiers[m] is RicardoFamilyGuardModifier g && g.Caster == caster)
                            u.modifiers.RemoveAt(m);
                }
                ally.modifiers.Add(new RicardoFamilyGuardModifier
                {
                    Parent = ally,
                    Caster = caster,
                    Remaining = GuardDuration,
                    TotalDuration = GuardDuration,
                });
            }

            int idx = caster.abilities.IndexOf(this);
            if (idx >= 0)
                sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, idx, position: ally.Position, secondaryId: ally.Id);
        }
    }

    /// <summary>
    /// Red talent "The Middle" active D (ricardo_d_middle — «Tatoos Overload»):
    /// immediately grants max Vengeance stacks (10) and applies an 8 s <see cref="RicardoTattooOverloadModifier"/>
    /// (+15 percentage points of magic resistance, 2× cooldown recovery), followed by
    /// <see cref="RicardoTattooCrashModifier"/> on expiry.
    /// </summary>
    public sealed class RicardoDMiddle : Ability
    {
        public const string Name = "ricardo_d_middle";
        public const int CueCast = 1;

        public float OverloadDuration { get; set; } = RicardoTalents.TheMiddleOverloadDuration;
        public float MagicResistBonus { get; set; } = RicardoTalents.TheMiddleOverloadMrBonus;
        public float CooldownRate { get; set; } = RicardoTalents.TheMiddleOverloadCdRate;

        public static RicardoDMiddle Of(Unit unit) => unit?.FindAbility<RicardoDMiddle>();

        public static RicardoDMiddle FromData()
        {
            if (!HeroData.HasAbility(Name))
            {
                return new RicardoDMiddle
                {
                    CastTime = 0.05f,
                    Cooldown = RicardoTalents.TheMiddleOverloadCooldown,
                    OverloadDuration = RicardoTalents.TheMiddleOverloadDuration,
                    MagicResistBonus = RicardoTalents.TheMiddleOverloadMrBonus,
                    CooldownRate = RicardoTalents.TheMiddleOverloadCdRate,
                };
            }
            var v = Kv1.Block(HeroData.Ability(Name), "AbilityValues");
            return new RicardoDMiddle
            {
                CastTime = Math.Max(0.02f, Kv1.Float(v, "custom_cast_time", 0.05f)),
                Cooldown = Math.Max(1f, Kv1.Float(v, "custom_cooldown", RicardoTalents.TheMiddleOverloadCooldown)),
                OverloadDuration = Math.Max(1f, Kv1.Float(v, "overload_duration", RicardoTalents.TheMiddleOverloadDuration)),
                MagicResistBonus = Math.Clamp(Kv1.Float(v, "magic_resist_bonus", RicardoTalents.TheMiddleOverloadMrBonus), 0f, 1f),
                CooldownRate = Math.Clamp(Kv1.Float(v, "cooldown_rate", RicardoTalents.TheMiddleOverloadCdRate), 1f, 5f),
            };
        }

        protected internal override bool CanCast(Simulation sim, Unit caster) =>
            RicardoTalents.HasTheMiddle(caster);

        public override float ActiveWindowFraction(Simulation sim, Unit caster, out float remainingSeconds)
        {
            var mod = RicardoTattooOverloadModifier.Of(caster);
            if (mod != null && mod.TotalDuration > 1e-4f)
            {
                remainingSeconds = Math.Max(0f, mod.Remaining);
                return Math.Clamp(remainingSeconds / mod.TotalDuration, 0f, 1f);
            }
            remainingSeconds = 0f;
            return -1f;
        }

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            var d = RicardoD.Of(caster);
            if (sim.IsAuthority)
            {
                for (int i = caster.modifiers.Count - 1; i >= 0; i--)
                    if (caster.modifiers[i] is RicardoTattooCrashModifier)
                        caster.modifiers.RemoveAt(i);

                d?.GrantStacks(sim, caster, d.MaxStacks);
                var mod = sim.ApplyModifier<RicardoTattooOverloadModifier>(caster, caster, OverloadDuration, isDirect: true);
                if (mod != null)
                {
                    mod.TotalDuration = OverloadDuration;
                    mod.Remaining = OverloadDuration;
                    mod.MagicResistAdd = MagicResistBonus;
                    mod.CooldownRate = CooldownRate;
                }
            }

            if (d != null)
            {
                int dIdx = caster.abilities.IndexOf(d);
                if (dIdx >= 0)
                    sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, dIdx, position: caster.Position, secondaryId: RicardoD.CueTattooOverload);
            }
        }
    }

    /// <summary>
    /// Yellow talent "Strict Rules" per-round rule scheduler, violation detector, penalty applicator,
    /// and snapshot serializer owned by <see cref="RicardoD"/>.
    /// </summary>
    internal sealed class RicardoStrictRules
    {
        int selectedRule;
        int activationSeconds;
        int nextRoundRule;
        int nextRoundActivationSeconds;
        float roundElapsed;
        float activeRemaining;
        bool violated;
        bool expired;
        int violatorUnitId = -1;
        int violatorTeam = -1;
        bool violatorIsOwner;
        float bannerRemaining;
        float sandboxResetRemaining;
        readonly List<(int unitId, Vector2 lastPos, float stillSeconds)> stillTrackers = new List<(int, Vector2, float)>(8);

        public bool HasSnapshotState =>
            selectedRule != RicardoTalents.RuleNone
            || activationSeconds != 0
            || nextRoundRule != RicardoTalents.RuleNone
            || nextRoundActivationSeconds != 0
            || roundElapsed > 0f
            || activeRemaining > 0f
            || violated
            || expired
            || violatorUnitId >= 0
            || violatorTeam != -1
            || violatorIsOwner
            || bannerRemaining > 0f
            || sandboxResetRemaining > 0f
            || stillTrackers.Count > 0;

        public void Reset()
        {
            roundElapsed = 0f;
            ClearRuleKeepRoundElapsed();
        }

        public void ResetAll()
        {
            Reset();
            nextRoundRule = RicardoTalents.RuleNone;
            nextRoundActivationSeconds = 0;
        }

        public void PromoteNextRoundRule(Unit owner)
        {
            if (nextRoundRule >= 1 && nextRoundRule <= RicardoTalents.RuleCount && RicardoTalents.HasStrictRules(owner))
            {
                selectedRule = nextRoundRule;
                activationSeconds = Math.Clamp(nextRoundActivationSeconds,
                    RicardoTalents.StrictRuleMinActivationSeconds, RicardoTalents.StrictRuleMaxActivationSeconds);
                bannerRemaining = 2.5f;
            }
            nextRoundRule = RicardoTalents.RuleNone;
            nextRoundActivationSeconds = 0;
        }

        public void ClearRuleKeepRoundElapsed()
        {
            selectedRule = RicardoTalents.RuleNone;
            activationSeconds = 0;
            activeRemaining = bannerRemaining = sandboxResetRemaining = 0f;
            violated = expired = violatorIsOwner = false;
            violatorUnitId = violatorTeam = -1;
            stillTrackers.Clear();
        }

        bool IsPickWindowOpen(Simulation sim) =>
            sim == null || !sim.Rounds.Enabled
            || (sim.Rounds.Active && (sim.Rounds.InBuyPhase || roundElapsed <= RicardoTalents.StrictRulePickWindow + 1e-4f));

        static bool CanQueueNextRound(Simulation sim, Unit owner) =>
            sim != null && sim.Rounds.Enabled && !sim.Rounds.MatchEnded
            && owner != null && !owner.IsAlive && RicardoTalents.HasStrictRules(owner);

        int MinActivationSecondsForUi(Simulation sim, bool pickingNext)
        {
            if (pickingNext || sim == null || !sim.Rounds.Enabled || sim.Rounds.InBuyPhase || roundElapsed <= 1e-4f)
                return RicardoTalents.StrictRuleMinActivationSeconds;
            return Math.Min(RicardoTalents.StrictRuleMaxActivationSeconds,
                (int)MathF.Ceiling(roundElapsed) + RicardoTalents.StrictRuleMinActivationSeconds);
        }

        int MinActivationSecondsForAuthority(Simulation sim, bool pickingNext)
        {
            if (pickingNext || sim == null || !sim.Rounds.Enabled || sim.Rounds.InBuyPhase || roundElapsed <= 1e-4f)
                return RicardoTalents.StrictRuleMinActivationSeconds;
            return Math.Min(RicardoTalents.StrictRuleMaxActivationSeconds,
                (int)MathF.Floor(roundElapsed) + RicardoTalents.StrictRuleMinActivationSeconds);
        }

        public bool TrySelect(Simulation sim, Unit owner, int ruleId, int activationSeconds)
        {
            if (sim == null || !sim.IsAuthority || owner == null || !RicardoTalents.HasStrictRules(owner)) return false;
            if (ruleId < 1 || ruleId > RicardoTalents.RuleCount) return false;
            if (activationSeconds < RicardoTalents.StrictRuleMinActivationSeconds
                || activationSeconds > RicardoTalents.StrictRuleMaxActivationSeconds) return false;

            if (CanQueueNextRound(sim, owner))
            {
                nextRoundRule = ruleId;
                nextRoundActivationSeconds = activationSeconds;
                return true;
            }

            if (selectedRule != RicardoTalents.RuleNone || violated || expired) return false;
            if (!IsPickWindowOpen(sim)) return false;
            if (activationSeconds < MinActivationSecondsForAuthority(sim, pickingNext: false)) return false;

            float elapsedNow = sim.Rounds.Enabled ? roundElapsed : 0f;
            ClearRuleKeepRoundElapsed();
            roundElapsed = elapsedNow;
            selectedRule = ruleId;
            this.activationSeconds = activationSeconds;
            bannerRemaining = 2.5f;
            return true;
        }

        public bool TryGetViewState(Simulation sim, Unit owner, out RoundRuleViewState state)
        {
            bool unlocked = RicardoTalents.HasStrictRules(owner);
            bool inBuy = sim != null && sim.Rounds.InBuyPhase;
            bool pickingNext = CanQueueNextRound(sim, owner);
            bool canPick = pickingNext || (unlocked && selectedRule == RicardoTalents.RuleNone && !violated && !expired
                && IsPickWindowOpen(sim));
            float pickWindowRem = !pickingNext && sim != null && sim.Rounds.Enabled && sim.Rounds.Active && !inBuy
                ? Math.Max(0f, RicardoTalents.StrictRulePickWindow - roundElapsed)
                : -1f;
            int minActSec = MinActivationSecondsForUi(sim, pickingNext);
            state = new RoundRuleViewState(
                unlocked, canPick, owner?.Id ?? -1, owner?.Team ?? -1,
                selectedRule, activationSeconds, RicardoTalents.StrictRuleActiveDuration, roundElapsed,
                activeRemaining > 0f && !violated && !expired, activeRemaining,
                violated, expired, violatorUnitId, violatorTeam, violatorIsOwner,
                bannerRemaining, inBuy, pickWindowRem,
                pickingNext, nextRoundRule, nextRoundActivationSeconds, minActSec);
            return unlocked || bannerRemaining > 0f;
        }

        public void StepAlways(Simulation sim, Unit owner, RicardoD passive)
        {
            float dt = Simulation.TickDt * sim.GlobalTimeScale;
            if (bannerRemaining > 0f)
                bannerRemaining = Math.Max(0f, bannerRemaining - dt);

            bool roundCombat = sim.Rounds.Enabled && sim.Rounds.Active && !sim.Rounds.InBuyPhase;
            if (roundCombat)
                roundElapsed = Math.Min(3600f, roundElapsed + dt);

            if (!sim.IsAuthority || !RicardoTalents.HasStrictRules(owner)) return;

            if (!sim.Rounds.Enabled && sandboxResetRemaining > 0f)
            {
                sandboxResetRemaining = Math.Max(0f, sandboxResetRemaining - dt);
                if (sandboxResetRemaining <= 1e-4f) Reset();
            }

            if (selectedRule == RicardoTalents.RuleNone || violated || expired) return;
            if (sim.Rounds.Enabled && !roundCombat) return;

            if (activeRemaining <= 0f)
            {
                if (!sim.Rounds.Enabled)
                    roundElapsed = Math.Min(3600f, roundElapsed + dt);
                if (roundElapsed + 1e-4f >= activationSeconds)
                {
                    activeRemaining = RicardoTalents.StrictRuleActiveDuration;
                    bannerRemaining = 3.5f;
                    stillTrackers.Clear();
                    if (selectedRule == RicardoTalents.RuleNoSlacking) SeedStillTrackers(sim);
                    passive.EmitCue(sim, owner, owner.Position, RicardoD.EncodeStrictRuleActivatedCue(selectedRule));
                }
                return;
            }

            if (selectedRule == RicardoTalents.RuleNoSlacking && StepNoSlackingRule(sim, owner, passive))
                return;

            activeRemaining -= dt;
            if (activeRemaining <= 1e-4f)
            {
                activeRemaining = 0f;
                expired = true;
                stillTrackers.Clear();
                if (!sim.Rounds.Enabled) sandboxResetRemaining = 3.0f;
            }
        }

        public void OnAbilityCastStarted(Simulation sim, Unit owner, Unit caster, Ability ability, RicardoD passive)
        {
            if (!sim.IsAuthority || owner == null || caster == null || ability == null) return;
            if (activeRemaining <= 0f || violated || expired || !RicardoTalents.HasStrictRules(owner)) return;
            var hero = caster.Kind == UnitKind.Hero ? caster : sim.GetHero(caster);
            if (hero == null || hero.Kind != UnitKind.Hero) return;

            if ((selectedRule == RicardoTalents.RuleNoMaster && ability is MasterAbilityBase)
                || (selectedRule == RicardoTalents.RuleNoCombo && ability.IsCombo))
                TriggerViolation(sim, owner, hero, passive);
        }

        public void OnItemUsed(Simulation sim, Unit owner, Unit user, ItemId itemId, RicardoD passive)
        {
            if (!sim.IsAuthority || owner == null || user == null) return;
            if (activeRemaining <= 0f || violated || expired || !RicardoTalents.HasStrictRules(owner)) return;
            var hero = user.Kind == UnitKind.Hero ? user : sim.GetHero(user);
            if (hero == null || hero.Kind != UnitKind.Hero) return;

            if ((selectedRule == RicardoTalents.RuleNoBeer && (itemId == ItemId.CraftBeer || itemId == ItemId.TeterivBeer))
                || (selectedRule == RicardoTalents.RuleHaram && (itemId == ItemId.PigBrick || itemId == ItemId.PigBrickPoint || itemId == ItemId.FatePig || itemId == ItemId.MegaPigShroom)))
                TriggerViolation(sim, owner, hero, passive);
        }

        void SeedStillTrackers(Simulation sim)
        {
            for (int i = 0; i < sim.Units.Count && stillTrackers.Count < RicardoD.MaxTrackedUnits; i++)
                if (sim.Units[i].Kind == UnitKind.Hero)
                    stillTrackers.Add((sim.Units[i].Id, sim.Units[i].Position, 0f));
        }

        bool StepNoSlackingRule(Simulation sim, Unit owner, RicardoD passive)
        {
            for (int i = 0; i < sim.Units.Count; i++)
            {
                var u = sim.Units[i];
                if (u.Kind != UnitKind.Hero) continue;

                int idx = -1;
                for (int j = 0; j < stillTrackers.Count; j++)
                    if (stillTrackers[j].unitId == u.Id) { idx = j; break; }

                if (!u.IsAlive || u.IsHiddenByItem || u.IsComboProtected || u.IsProtected || idx < 0)
                {
                    if (idx >= 0) stillTrackers[idx] = (u.Id, u.Position, 0f);
                    else if (stillTrackers.Count < RicardoD.MaxTrackedUnits) stillTrackers.Add((u.Id, u.Position, 0f));
                    continue;
                }

                var entry = stillTrackers[idx];
                if (Vector2.DistanceSquared(u.Position, entry.lastPos) > 1e-2f)
                {
                    stillTrackers[idx] = (u.Id, u.Position, 0f);
                    continue;
                }

                // Stunned, locked, casting, or displaced time does not count toward standing still.
                if (u.IsStunned || Simulation.IsEffectivelyStunned(u) || u.IsAnchored || u.HasModifierActionBlocker
                    || u.LockRemaining > 0f || u.Casting != null || u.Knockback != null || u.Dash != null)
                    continue;

                float nextStill = entry.stillSeconds + Simulation.TickDt * u.TimeScale;
                stillTrackers[idx] = (u.Id, u.Position, nextStill);
                if (nextStill >= RicardoTalents.StrictRuleStillThreshold - 1e-4f)
                {
                    TriggerViolation(sim, owner, u, passive);
                    return true;
                }
            }
            return false;
        }

        void TriggerViolation(Simulation sim, Unit owner, Unit violatorHero, RicardoD passive)
        {
            bool isSelf = violatorHero == owner;
            bool isAlly = !isSelf && violatorHero.Team == owner.Team;
            bool hasStrictMark = !isSelf && !isAlly;
            bool revealsToEnemies = !isSelf;

            violated = true;
            activeRemaining = 0f;
            violatorUnitId = violatorHero.Id;
            violatorTeam = violatorHero.Team;
            violatorIsOwner = isSelf;
            bannerRemaining = 4.5f;
            stillTrackers.Clear();
            if (!sim.Rounds.Enabled) sandboxResetRemaining = 5.0f;

            var penalty = RicardoStrictRulePenaltyModifier.Of(violatorHero);
            if (penalty == null)
            {
                violatorHero.modifiers.Add(new RicardoStrictRulePenaltyModifier
                {
                    Parent = violatorHero,
                    Caster = owner,
                    Remaining = RicardoTalents.StrictRulePenaltyDuration,
                    TotalDuration = RicardoTalents.StrictRulePenaltyDuration,
                    HasStrictMark = hasStrictMark,
                    RevealsToEnemies = revealsToEnemies,
                    BlinkAvailable = hasStrictMark,
                });
            }
            else
            {
                penalty.Caster = owner;
                penalty.TotalDuration = RicardoTalents.StrictRulePenaltyDuration;
                penalty.Remaining = Math.Max(penalty.Remaining, RicardoTalents.StrictRulePenaltyDuration);
                penalty.HasStrictMark |= hasStrictMark;
                penalty.RevealsToEnemies |= revealsToEnemies;
                penalty.BlinkAvailable |= hasStrictMark;
            }

            if (isSelf)
            {
                passive.ClearStacksFromSelfViolation();
                var stun = sim.ApplyModifier<StunModifier>(owner, owner, RicardoTalents.StrictRuleSelfStunDuration,
                    isDirect: true, bypassInvulnerability: true);
                if (stun == null && owner.IsAlive && !owner.IsAnchored && !owner.IsComboProtected)
                {
                    owner.modifiers.Add(new StunModifier
                    {
                        Parent = owner,
                        Caster = owner,
                        Remaining = RicardoTalents.StrictRuleSelfStunDuration,
                        CreatedTick = sim.Tick,
                    });
                    for (int i = 0; i < owner.abilities.Count; i++)
                        owner.abilities[i].OnOwnerStunned(sim, owner, subTick: true);
                }
            }

            passive.EmitCue(sim, owner, violatorHero.Position, RicardoD.EncodeStrictRuleViolatedCue(violatorHero.Id));
            if (hasStrictMark) passive.RefreshMarkedEnemies(sim, owner);
        }

        public void Write(BinaryWriter w)
        {
            w.Write((byte)selectedRule);
            w.Write(activationSeconds);
            w.Write((byte)nextRoundRule);
            w.Write(nextRoundActivationSeconds);
            w.Write(roundElapsed);
            w.Write(activeRemaining);
            w.Write(violated);
            w.Write(expired);
            w.Write(violatorUnitId);
            w.Write((sbyte)violatorTeam);
            w.Write(violatorIsOwner);
            w.Write(bannerRemaining);
            w.Write(sandboxResetRemaining);

            int count = Math.Min(stillTrackers.Count, RicardoD.MaxTrackedUnits);
            w.Write((byte)count);
            for (int i = 0; i < count; i++)
            {
                w.Write(stillTrackers[i].unitId);
                w.Write(stillTrackers[i].lastPos.X);
                w.Write(stillTrackers[i].lastPos.Y);
                w.Write(stillTrackers[i].stillSeconds);
            }
        }

        public void Read(BinaryReader r)
        {
            selectedRule = r.ReadByte();
            activationSeconds = r.ReadInt32();
            nextRoundRule = r.ReadByte();
            nextRoundActivationSeconds = r.ReadInt32();
            roundElapsed = r.ReadSingle();
            activeRemaining = r.ReadSingle();
            violated = r.ReadBoolean();
            expired = r.ReadBoolean();
            violatorUnitId = r.ReadInt32();
            violatorTeam = r.ReadSByte();
            violatorIsOwner = r.ReadBoolean();
            bannerRemaining = r.ReadSingle();
            sandboxResetRemaining = r.ReadSingle();

            if (selectedRule > RicardoTalents.RuleCount
                || activationSeconds < 0 || activationSeconds > RicardoTalents.StrictRuleMaxActivationSeconds
                || nextRoundRule > RicardoTalents.RuleCount
                || nextRoundActivationSeconds < 0 || nextRoundActivationSeconds > RicardoTalents.StrictRuleMaxActivationSeconds
                || !(roundElapsed >= 0f && roundElapsed <= 3600f)
                || !(activeRemaining >= 0f && activeRemaining <= 60f)
                || violatorUnitId < -1 || violatorUnitId > 10_000
                || violatorTeam < -1 || violatorTeam > 1
                || !(bannerRemaining >= 0f && bannerRemaining <= 30f)
                || !(sandboxResetRemaining >= 0f && sandboxResetRemaining <= 30f))
                throw new InvalidDataException("Bad Ricardo D strict rule state.");

            int count = r.ReadByte();
            if (count > RicardoD.MaxTrackedUnits)
                throw new InvalidDataException("Bad Ricardo D still tracker count.");
            stillTrackers.Clear();
            for (int i = 0; i < count; i++)
            {
                int uid = r.ReadInt32();
                float px = r.ReadSingle();
                float py = r.ReadSingle();
                float sec = r.ReadSingle();
                if (uid < 0 || !float.IsFinite(px) || !float.IsFinite(py) || !(sec >= 0f && sec <= 60f))
                    throw new InvalidDataException("Bad Ricardo D still tracker entry.");
                stillTrackers.Add((uid, new Vector2(px, py), sec));
            }
        }
    }
}
