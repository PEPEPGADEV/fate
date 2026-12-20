using System;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    public enum RohanComboStage : byte
    {
        None = 0,
        Armed = 1,
        DeadDelay = 2,
        Reviving = 3,
        Awakened = 4,
    }

    /// <summary>
    /// Kishibe Rohan G combo («Daga Kotowaru» / «Но я отказываюсь!», rohan_combo):
    /// Silently arms for 3.0 s with zero sound, animation, or visual indication (300 s CD).
    /// If Rohan is not killed during those 3.0 s, nothing happens.
    /// If Rohan is killed within 3.0 s, after 1.5 s he refuses death and slowly rises in combo invulnerability
    /// up to 50% max HP while pushing all enemies within 600 u out to 600 u.
    /// Until round end, Rohan awakens: +1 Combat/Defense LVL to all skills, Pure damage on all skills,
    /// instant cooldown reset on all skills except G and F, T works 360 degrees around Rohan,
    /// and D applies to all enemies within 1000 u with up to 2 simultaneous written rules per enemy.
    /// </summary>
    public sealed class RohanCombo : Ability
    {
        public const string Name = "rohan_combo";
        public const int CueReviveStart = 1;
        public const int CueAwakened = 2;
        public const int CueTimeResume = 3;
        public const float BeneficialBookCastRange = 1600f;
        public const float BeneficialBookLeashRange = 1850f;
        public const float BeneficialInspirationRadius = 1200f;

        public float ArmWindow { get; private set; } = 1.5f;
        public float ReviveDelay { get; private set; } = 1.5f;
        public float TimeStopDuration { get; private set; } = 1.0f;
        public float ReviveDuration { get; private set; } = 2.0f;
        public float ReviveHealthPercent { get; private set; } = 50f;
        public float PushRadius { get; private set; } = 600f;
        public float PushInterval { get; private set; } = 0.12f;
        public int LevelBonus { get; private set; } = 1;
        public float MoveSpeedBonus { get; private set; } = 100f;

        public RohanComboStage Stage { get; private set; }
        public float StageRemaining { get; private set; }
        public float ReviveStartHealth { get; private set; }
        float pushTimer;
        bool timeStopEnded;

        public bool IsArmed => Stage == RohanComboStage.Armed;
        public bool IsDeadDelay => Stage == RohanComboStage.DeadDelay;
        public bool IsReviving => Stage == RohanComboStage.Reviving;
        public bool IsAwakenedStage => Stage == RohanComboStage.Awakened;
        public bool IsTimeStopped(Unit caster) =>
            Stage == RohanComboStage.Reviving && (!timeStopEnded || RohanComboTimeStopModifier.Of(caster) != null);

        public float ReviveProgress01 =>
            Stage == RohanComboStage.Reviving && ReviveDuration > 1e-4f
                ? Math.Clamp(1f - StageRemaining / ReviveDuration, 0f, 1f)
                : 0f;

        public static RohanCombo Of(Unit unit) => unit?.FindAbility<RohanCombo>();

        public static bool IsAwakened(Unit unit) =>
            unit != null && (RohanComboAwakenedModifier.Of(unit) != null || Of(unit)?.Stage == RohanComboStage.Awakened);

        public static bool IsBeneficialAwakened(Unit unit) =>
            IsAwakened(unit) && RohanTalents.HasBeneficialArt(unit);

        public static DamageKind RohanDamageKindFor(Unit caster) =>
            IsAwakened(caster) ? DamageKind.Pure : DamageKind.Magical;

        internal static float ApplyRohanDamage(Simulation sim, Unit source, Unit target, float rawAmount,
            bool isDirect = true, bool triggerReactions = true)
        {
            if (IsAwakened(source))
                return sim.ApplyDamage(source, target, rawAmount, preResistanceAmount: rawAmount,
                    isDirect: isDirect, triggerReactions: triggerReactions);
            return sim.ApplyMagicalDamage(source, target, rawAmount,
                isDirect: isDirect, triggerReactions: triggerReactions);
        }

        public static RohanCombo FromData()
        {
            var kv = HeroData.HasAbility(Name) ? HeroData.Ability(Name) : null;
            var values = kv != null ? Kv1.Block(kv, "AbilityValues") : null;
            float F(string key, float def) => values != null ? Kv1.Float(values, key, def) : def;
            return new RohanCombo
            {
                CastTime = Math.Max(0f, F("custom_cast_time", 0f)),
                Cooldown = Math.Max(1f, F("custom_cooldown", 300.0f)),
                ArmWindow = Math.Clamp(F("arm_window", 1.5f), 0.1f, 30f),
                ReviveDelay = Math.Clamp(F("revive_delay", 1.5f), 0.05f, 15f),
                TimeStopDuration = Math.Clamp(F("time_stop_duration", 1.0f), 0f, 5f),
                ReviveDuration = Math.Clamp(F("revive_duration", 2.0f), 0.1f, 15f),
                ReviveHealthPercent = Math.Clamp(F("revive_health_percent", 50f), 1f, 100f),
                PushRadius = Math.Clamp(F("push_radius", 600f), 100f, 2000f),
                PushInterval = Math.Clamp(F("push_interval", 0.12f), 0.04f, 1f),
                LevelBonus = Math.Clamp((int)F("level_bonus", 1f), 0, 5),
                MoveSpeedBonus = Math.Clamp(F("move_speed_bonus", 100f), 0f, 2000f),
            };
        }

        public override bool IsCombo => true;
        public override bool IsInstantToggle => true;
        public override bool AimOnHudClick => false;
        public override DamageKind DamageKind => DamageKind.None;
        public override float RangeHint => PushRadius;
        internal override bool PreservesMoveOnCast => true;
        internal override bool BreaksInvisibilityOnCast => false;
        internal override bool SuppressStartReaction(Unit caster, float castTime) => true;
        public override bool SuppressesDefaultCastClip(Unit caster) => true;

        public override bool IsLocked(Simulation sim, Unit caster)
        {
            if (sim == null || !sim.Rounds.Enabled) return false;
            var relic = ItemCatalog.RelicForHero(caster?.Loadout);
            return relic != ItemId.None && (caster == null || !caster.HasItem(relic));
        }

        protected internal override bool CanCast(Simulation sim, Unit caster) =>
            Stage == RohanComboStage.None && !IsLocked(sim, caster);

        public override float ActiveWindowFraction(Simulation sim, Unit caster, out float remainingSeconds)
        {
            // Intentionally return -1 while Armed so arming G gives zero HUD/world indication.
            if (Stage == RohanComboStage.Reviving && ReviveDuration > 1e-4f)
            {
                remainingSeconds = Math.Max(0f, StageRemaining);
                return Math.Clamp(remainingSeconds / ReviveDuration, 0f, 1f);
            }
            if (Stage == RohanComboStage.Awakened)
            {
                remainingSeconds = 0f;
                return 1f;
            }
            remainingSeconds = 0f;
            return -1f;
        }

        internal override bool IsComboProtectedActive(Unit caster) => Stage == RohanComboStage.Reviving;
        internal override bool PausesDefeatTimer(Unit caster) => BlocksRoundEnd(caster);
        internal override bool HasPendingRoundRevive(Unit caster) => Stage == RohanComboStage.DeadDelay;
        internal override bool BlocksRoundEnd(Unit caster) =>
            Stage == RohanComboStage.DeadDelay || (Stage == RohanComboStage.Reviving && caster != null && caster.IsAlive);
        internal override bool IgnoresStunDuringActive(Unit caster) => Stage == RohanComboStage.Reviving;
        internal override bool IsComboAnchoredActive(Unit caster) => Stage == RohanComboStage.Reviving;
        internal override bool BlocksActions(Unit caster) => Stage == RohanComboStage.Reviving;
        internal override bool BlocksOrder(Unit caster, Order order) =>
            Stage == RohanComboStage.Reviving && order.Kind != OrderKind.Aim;
        internal override bool AllowsOrderBuffering(Unit caster) => Stage != RohanComboStage.Reviving;

        void Arm()
        {
            Stage = RohanComboStage.Armed;
            StageRemaining = ArmWindow;
            ReviveStartHealth = 0f;
            pushTimer = 0f;
            timeStopEnded = false;
        }

        protected internal override void PrepareCast(Simulation sim, Unit caster, CastTarget target)
        {
            // Arm before start-of-cast listeners (such as skill-triggered Bleed) so dying
            // to bleed proc'd by pressing G still triggers Daga Kotowaru's resurrection.
            Arm();
        }

        protected internal override void OnCastInterrupted(Simulation sim, Unit caster)
        {
            if (caster != null && caster.IsAlive && Stage == RohanComboStage.Armed)
                ResetSnapshotState();
        }

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target) => Arm();

        internal override void OnOwnerKilled(Simulation sim, Unit caster)
        {
            if (caster == null) return;
            if (Stage == RohanComboStage.Reviving)
            {
                ResetSnapshotState();
                if (sim == null || sim.IsAuthority)
                    caster.SyncRoundRevivePending();
                return;
            }
            if (Stage == RohanComboStage.DeadDelay)
            {
                if (sim == null || sim.IsAuthority)
                    caster.SyncRoundRevivePending();
                return;
            }
            if (Stage != RohanComboStage.Armed) return;
            Stage = RohanComboStage.DeadDelay;
            StageRemaining = ReviveDelay;
            ReviveStartHealth = 0f;
            pushTimer = 0f;
            timeStopEnded = false;
            if (sim == null || sim.IsAuthority)
                caster.RoundRevivePending = true;
        }

        internal override void OnPreventRevive(Simulation sim, Unit caster)
        {
            if (Stage == RohanComboStage.Armed || Stage == RohanComboStage.DeadDelay || Stage == RohanComboStage.Reviving)
            {
                ResetSnapshotState();
                if (caster != null && (sim == null || sim.IsAuthority))
                    caster.SyncRoundRevivePending();
            }
        }

        internal override void StepWhileDead(Simulation sim, Unit caster, float dt)
        {
            if (Stage != RohanComboStage.DeadDelay || sim == null || caster == null) return;
            StageRemaining = Math.Max(0f, StageRemaining - dt);
            if (StageRemaining <= Simulation.Epsilon)
                BeginRevive(sim, caster);
        }

        internal override void StepAbility(Simulation sim, Unit caster, float dt, float cdDt)
        {
            if (sim == null || caster == null) return;

            if (Stage == RohanComboStage.Armed)
            {
                StageRemaining = Math.Max(0f, StageRemaining - dt);
                if (StageRemaining <= Simulation.Epsilon)
                {
                    Stage = RohanComboStage.None;
                    StageRemaining = 0f;
                }
                return;
            }

            if (Stage == RohanComboStage.DeadDelay)
            {
                // Fallback if another revive (e.g. Dante's Clock) brought Rohan back during DeadDelay.
                StageRemaining = Math.Max(0f, StageRemaining - dt);
                if (StageRemaining <= Simulation.Epsilon)
                    BeginRevive(sim, caster);
                return;
            }

            if (Stage != RohanComboStage.Reviving) return;

            StageRemaining = Math.Max(0f, StageRemaining - dt);
            float elapsed = Math.Max(0f, ReviveDuration - StageRemaining);
            float progress = ReviveDuration > 1e-4f
                ? Math.Clamp(elapsed / ReviveDuration, 0f, 1f)
                : 1f;
            float targetHp = Math.Max(1f, caster.MaxHealth * ReviveHealthPercent * 0.01f);
            float desiredHp = ReviveStartHealth + (targetHp - ReviveStartHealth) * progress;
            if (sim.IsAuthority && caster.Health < desiredHp)
            {
                caster.Health = Math.Min(caster.MaxHealth, desiredHp);
                sim.SyncSharedCompanionHealth(caster);
            }

            if (!timeStopEnded)
            {
                bool timeStopFinished = TimeStopDuration <= Simulation.Epsilon
                    || elapsed >= TimeStopDuration - Simulation.Epsilon
                    || (sim.IsAuthority && RohanComboTimeStopModifier.Of(caster) == null);
                if (timeStopFinished)
                {
                    timeStopEnded = true;
                    pushTimer = PushInterval;
                    if (sim.IsAuthority)
                    {
                        if (caster.modifiers.RemoveAll(m => m is RohanComboTimeStopModifier) > 0)
                            sim.SyncTimeScales();
                        PushEnemies(sim, caster, initialWave: true);
                    }
                    EmitCue(sim, caster, CueTimeResume);
                }
            }
            else
            {
                pushTimer -= dt;
                while (pushTimer <= 1e-4f && StageRemaining > dt + 1e-4f)
                {
                    pushTimer += PushInterval;
                    PushEnemies(sim, caster, initialWave: false);
                }
            }

            if (StageRemaining <= Simulation.Epsilon)
                FinishReviveAndAwaken(sim, caster);
        }

        void BeginRevive(Simulation sim, Unit caster)
        {
            bool wasDead = !caster.IsAlive;
            bool useTimeStop = TimeStopDuration > Simulation.Epsilon;
            Stage = RohanComboStage.Reviving;
            StageRemaining = ReviveDuration;
            pushTimer = PushInterval;
            timeStopEnded = !useTimeStop;
            ReviveStartHealth = wasDead ? 1f : Math.Max(1f, caster.Health);

            if (sim.IsAuthority)
            {
                caster.SyncRoundRevivePending();
                caster.Health = Math.Min(caster.MaxHealth, ReviveStartHealth);
                sim.SyncSharedCompanionHealth(caster);
                if (wasDead)
                {
                    var pos = sim.ResolveNearestInCurrentZone(caster.Position, caster.Position);
                    caster.Position = sim.FindClearSpace(caster, pos);
                    for (int h = 0; h < caster.history.Length; h++) caster.history[h] = caster.Position;
                    caster.LastTeleportTick = sim.Tick;
                }
                if (caster.Casting != null)
                    sim.CancelCast(caster, startCooldown: false);
                if (caster.Dash != null)
                    sim.EndDash(caster, DashEnd.Interrupted);
                sim.DisplaceUnit(caster);
                for (int i = 0; i < caster.abilities.Count; i++)
                    if (caster.abilities[i] != this)
                        caster.abilities[i].CancelActive(sim, caster);
                caster.Knockback = null;
                caster.MoveTarget = null;
                caster.AttackWardId = -1;
                caster.AttackSwingRemaining = 0f;
                caster.LockRemaining = 0f;
                caster.ClearBufferedOrders();
                caster.ClearPendingItem();
                caster.ClearPendingCast();

                caster.modifiers.RemoveAll(m => m is RohanComboTimeStopModifier);
                if (useTimeStop)
                {
                    caster.modifiers.Add(new RohanComboTimeStopModifier
                    {
                        Parent = caster,
                        Caster = caster,
                        Remaining = TimeStopDuration,
                        PinnedScale = Math.Max(1f, caster.BaseTimeScale),
                    });
                }
                sim.SyncTimeScales();
                if (!useTimeStop)
                    PushEnemies(sim, caster, initialWave: true);
            }

            EmitCue(sim, caster, CueReviveStart);
        }

        void FinishReviveAndAwaken(Simulation sim, Unit caster)
        {
            Stage = RohanComboStage.Awakened;
            StageRemaining = 0f;
            pushTimer = 0f;
            timeStopEnded = true;
            ReviveStartHealth = 0f;

            if (sim.IsAuthority)
            {
                if (caster.modifiers.RemoveAll(m => m is RohanComboTimeStopModifier) > 0)
                    sim.SyncTimeScales();
                float targetHp = Math.Max(1f, caster.MaxHealth * ReviveHealthPercent * 0.01f);
                if (caster.Health < targetHp)
                {
                    caster.Health = Math.Min(caster.MaxHealth, targetHp);
                    sim.SyncSharedCompanionHealth(caster);
                }

                caster.modifiers.RemoveAll(m => m is RohanComboAwakenedModifier);
                caster.modifiers.Add(new RohanComboAwakenedModifier
                {
                    Parent = caster,
                    Caster = caster,
                    Remaining = 1f,
                    LevelBonus = LevelBonus,
                    MoveSpeedBonusValue = MoveSpeedBonus,
                });
            }

            // Instantly reset cooldowns of all Rohan abilities except G (and F unless Beneficial Art is unlocked).
            bool resetF = RohanTalents.HasBeneficialArt(caster);
            for (int i = 0; i < caster.abilities.Count; i++)
            {
                var ab = caster.abilities[i];
                if (ab == this || ab.IsCombo)
                    continue;
                if (!resetF && (ab is RohanF || ab.CastFrom is RohanF))
                    continue;
                ab.CooldownRemaining = 0f;
            }
            RohanStandController.Of(caster)?.ClearTargetCooldowns();

            EmitCue(sim, caster, CueAwakened);
        }

        void PushEnemies(Simulation sim, Unit caster, bool initialWave)
        {
            if (sim == null || !sim.IsAuthority || caster == null) return;
            float rSq = PushRadius * PushRadius;
            var fallbackDir = Simulation.SafeForward(caster);
            int selfIdx = caster.abilities.IndexOf(this);
            var units = sim.Units;

            for (int i = 0; i < units.Count; i++)
            {
                var enemy = units[i];
                if (!sim.CanHitEnemy(caster, enemy, isDirect: false) || !CanPushEnemy(sim, caster, enemy))
                    continue;

                var delta = sim.SeenPosition(caster, enemy) - caster.Position;
                float dSq = delta.LengthSquared();
                if (dSq >= rSq) continue;

                if (!initialWave && enemy.Knockback != null && enemy.Knockback.SourceAbilityIndex == selfIdx)
                    continue;

                float dist = MathF.Sqrt(dSq);
                var dir = dist > 1e-3f ? delta / dist : fallbackDir;
                float remainingToEdge = Math.Max(0f, PushRadius - dist);
                if (remainingToEdge <= 4f) continue;

                float distPush = initialWave ? remainingToEdge : Math.Min(remainingToEdge, 160f);
                float kbDur = initialWave
                    ? Math.Clamp(distPush / 1150f, 0.16f, 0.48f)
                    : Math.Clamp(distPush / 900f, 0.12f, 0.22f);

                sim.ApplyKnockback(enemy, caster, dir, distPush, kbDur,
                    height: 0f, isDirect: false, source: this);
            }
        }

        static bool CanPushEnemy(Simulation sim, Unit caster, Unit enemy)
        {
            if (enemy == null || !enemy.IsAlive || enemy.IsHiddenFromMap) return false;
            if (enemy.IsComboProtected || enemy.IsComboAnchored || enemy.IsAnchored || enemy.IsProtected)
                return false;
            if (enemy.Casting != null && enemy.Casting.IsCombo)
                return false;
            if (Simulation.IgnoresActiveStun(enemy) || ReactionCharmModifier.IsStunGuarded(enemy))
                return false;
            if (sim.IsKnockbackBlocked(enemy, caster))
                return false;
            if (enemy.Dash != null)
            {
                var d = enemy.Dash;
                if (d.AbilityIndex >= 0 && d.AbilityIndex < enemy.abilities.Count)
                {
                    var dashAb = enemy.abilities[d.AbilityIndex];
                    if (dashAb.IsCombo || dashAb.IgnoresStunDuringDash(enemy, d) || dashAb.DeflectsClashingAttacks(enemy, d))
                        return false;
                }
            }
            return true;
        }

        internal override void OnRoundReset(Simulation sim, Unit caster)
        {
            ResetSnapshotState();
            if (caster == null) return;
            if (sim == null || sim.IsAuthority)
            {
                caster.SyncRoundRevivePending();
                bool removedTimeStop = caster.modifiers.RemoveAll(m => m is RohanComboTimeStopModifier) > 0;
                caster.modifiers.RemoveAll(m => m is RohanComboAwakenedModifier);
                if (removedTimeStop && sim != null)
                    sim.SyncTimeScales();
            }
        }

        void EmitCue(Simulation sim, Unit caster, int cueKind)
        {
            int idx = caster.abilities.IndexOf(this);
            if (idx >= 0)
                sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, idx, position: caster.Position, secondaryId: cueKind);
        }

        internal override bool HasSnapshotState =>
            Stage != RohanComboStage.None || StageRemaining > 0f || pushTimer != 0f || ReviveStartHealth > 0f || timeStopEnded;

        internal override void WriteState(BinaryWriter w)
        {
            w.Write((byte)Stage);
            w.Write(StageRemaining);
            w.Write(pushTimer);
            w.Write(ReviveStartHealth);
            w.Write(timeStopEnded);
        }

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            byte st = r.ReadByte();
            float rem = r.ReadSingle();
            float pt = r.ReadSingle();
            float startHp = r.ReadSingle();
            bool tsEnded = r.ReadBoolean();
            if (st > (byte)RohanComboStage.Awakened
                || !(rem >= 0f) || float.IsInfinity(rem) || rem > 60f
                || !float.IsFinite(pt) || pt < -1f || pt > 10f
                || !(startHp >= 0f) || float.IsInfinity(startHp) || startHp > 100000f)
                throw new InvalidDataException("Bad RohanCombo state.");
            Stage = (RohanComboStage)st;
            StageRemaining = rem;
            pushTimer = pt;
            ReviveStartHealth = startHp;
            timeStopEnded = tsEnded;
        }

        internal override void ResetSnapshotState()
        {
            Stage = RohanComboStage.None;
            StageRemaining = 0f;
            pushTimer = 0f;
            ReviveStartHealth = 0f;
            timeStopEnded = false;
        }
    }

    /// <summary>
    /// 1.0 s global time stop triggered when Kishibe Rohan's G («Daga Kotowaru») begins resurrection:
    /// freezes all other units, projectiles, and round clocks while pinning Rohan's own clock to 1.0x.
    /// </summary>
    public sealed class RohanComboTimeStopModifier : Modifier, IGlobalTimeSlowModifier
    {
        public float PinnedScale { get; internal set; } = 1f;

        float IGlobalTimeSlowModifier.GlobalTimeFactor => 0.0001f;
        float IGlobalTimeSlowModifier.PinnedOwnerTimeScale => PinnedScale;

        public override bool SurvivesDeath => false;
        public override bool SurvivesRoundReset => false;
        public override bool CanDispel(bool strong, bool buffs, bool debuffs) => false;
        internal override bool RemovedOnCasterLoadoutChange => true;

        public static RohanComboTimeStopModifier Of(Unit unit)
        {
            if (unit == null) return null;
            for (int i = 0; i < unit.modifiers.Count; i++)
                if (unit.modifiers[i] is RohanComboTimeStopModifier m)
                    return m;
            return null;
        }

        internal override bool StepModifier(Simulation sim, Unit unit, float dt, ref bool syncTime)
        {
            Remaining -= dt;
            if (Remaining <= 1e-4f)
            {
                syncTime = true;
                return true;
            }
            return false;
        }

        internal override void Write(BinaryWriter w)
        {
            w.Write(PinnedScale);
        }

        internal override void Read(BinaryReader r)
        {
            float scale = r.ReadSingle();
            if (!(scale > 0f && scale <= 100f))
                throw new InvalidDataException("Bad RohanComboTimeStopModifier state.");
            PinnedScale = scale;
        }
    }

    /// <summary>
    /// Round-long awakened buff granted when Kishibe Rohan's G («Daga Kotowaru») revives him:
    /// grants +1 Combat &amp; Defense LVL to all skills, Pure damage, 360-degree T, and AoE / 2-rule D.
    /// Undispellable; cleared on round reset or loadout swap.
    /// </summary>
    public sealed class RohanComboAwakenedModifier : Modifier
    {
        public int LevelBonus { get; internal set; } = 1;
        public float MoveSpeedBonusValue { get; internal set; } = 100f;

        public static RohanComboAwakenedModifier Of(Unit unit)
        {
            if (unit == null) return null;
            for (int i = 0; i < unit.modifiers.Count; i++)
                if (unit.modifiers[i] is RohanComboAwakenedModifier m)
                    return m;
            return null;
        }

        public override int CombatLevelBonus => LevelBonus;
        public override float MoveSpeedBonus => MoveSpeedBonusValue;
        public override bool SurvivesDeath => true;
        public override bool SurvivesRoundReset => false;
        public override bool InfiniteDuration => true;
        public override bool CanDispel(bool strong, bool buffs, bool debuffs) => false;
        internal override bool RemovedOnCasterLoadoutChange => true;

        internal override void Write(BinaryWriter w)
        {
            w.Write((byte)Math.Clamp(LevelBonus, 0, 5));
            w.Write(MoveSpeedBonusValue);
        }

        internal override void Read(BinaryReader r)
        {
            byte bonus = r.ReadByte();
            float ms = r.ReadSingle();
            if (bonus > 5 || !(ms >= 0f && ms <= 2000f))
                throw new InvalidDataException("Bad RohanComboAwakenedModifier state.");
            LevelBonus = bonus;
            MoveSpeedBonusValue = ms;
        }
    }
}
