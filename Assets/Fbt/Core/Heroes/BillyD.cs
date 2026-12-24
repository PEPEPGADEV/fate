using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    /// <summary>
    /// Billy D — Bullets to Spare: 6-chamber revolver cylinder toggle for empowering Q/W/E/R + ranged basic attack.
    /// Zero-interrupt toggle: toggling D never breaks movement, casts, invisibility, Highnoon, or Thunderer.
    /// Basic attacks never spend D bullets.
    /// Also hosts Yellow 4 (<see cref="BillyTalents.Wanted"/>) bounty target selection, periodic fog sense pings,
    /// and kill/assist bounty rewards (<see cref="IBountyHunterAbility"/>, <see cref="IHeroKillListener"/>).
    /// </summary>
    public sealed partial class BillyD : Ability, IPassiveStatsAbility, IRangedBasicAttackAbility, IAmmoDrumAbility, IRewindableResourceAbility, IUniqueResourceRefillAbility, IChargeAbility, IBountyHunterAbility, IHeroKillListener, IFirstPersonModeAbility
    {
        public const string Name = "billy_bullets_to_spare";
        public const short CueArmedOn = 1;
        public const short CueArmedOff = 2;
        public const short CueAttackFire = 3;
        public const short CueAttackHit = 5;
        public const short CueWantedPicked = 6;
        public const short CueWantedClaimed = 7;
        public const short CueWantedPing = 8;
        public const short CueJump = 9;
        public const short CueKnifeSwitch = 10;
        public const short CueKnifeHolster = 11;
        public const short CueKnifeLightSwing = 12;
        public const short CueKnifeHeavySwing = 13;
        public const short CueKnifeHit = 14;
        public const short CueKnifeHitHeavy = 15;
        public const short CueKnifeBackstab = 16;
        public const byte VariantNormal = 0;

        public int MaxBullets { get; set; } = 6;
        public float AttackRange { get; set; } = 700f;
        public float AttackRate { get; set; } = 2f;
        public float AttackPoint { get; set; } = 0.3f;
        public float ProjectileSpeed { get; set; } = 3500f;

        public int Bullets { get; private set; } = 6;
        public bool Armed { get; private set; }
        public int SpentSeq { get; private set; }
        public int ReloadSeq { get; private set; }
        public int SpentStep { get; private set; }

        // Yellow 4 (Wanted) state
        public int WantedTargetId { get; private set; } = -1;
        public bool WantedClaimed { get; private set; }
        public bool WantedPickOpen { get; private set; }
        public float WantedPickRemaining { get; private set; }
        public float WantedSenseCooldown { get; private set; }
        public bool WantedPingActive { get; private set; }
        public Vector2 WantedPingPos { get; private set; }
        public float WantedPingRemaining { get; private set; }

        int IAmmoDrumAbility.Ammo => Bullets;
        int IAmmoDrumAbility.MaxAmmo => MaxBullets;
        bool IAmmoDrumAbility.IsArmed => Armed;
        int IAmmoDrumAbility.SpentSeq => SpentSeq;
        int IAmmoDrumAbility.ReloadSeq => ReloadSeq;
        int IAmmoDrumAbility.SpentStep => SpentStep;

        float IPassiveStatsAbility.MaxHealthBonus(Unit owner) =>
            BillyTalents.HasLuckyCoin(owner) ? BillyTalents.LuckyCoinMaxHealthBonus : 0f;
        float IPassiveStatsAbility.AgilityBonus(Unit owner) =>
            BillyTalents.HasQuickHands(owner) ? BillyTalents.QuickHandsAgilityBonus : 0f;
        float IPassiveStatsAbility.MoveSpeedBonus(Unit owner)
        {
            float lucky = BillyTalents.HasLuckyCoin(owner) ? BillyTalents.LuckyCoinMoveSpeedBonus : 0f;
            if (!BillyTalents.HasFirstPerson(owner)) return lucky;
            float knife = KnifeEquipped ? BillyTalents.FirstPersonKnifeMoveSpeedBonus : 0f;
            float bhopCap = KnifeEquipped
                ? BillyTalents.FirstPersonKnifeBhopMaxMoveSpeed
                : BillyTalents.FirstPersonBhopMaxMoveSpeed;
            float maxBhopForOwner = MathF.Max(0f, bhopCap - owner.MoveSpeed - lucky - knife);
            return lucky + knife + MathF.Min(BhopSpeedBonus, maxBhopForOwner);
        }
        float IPassiveStatsAbility.MoveSpeedCap(Unit owner) =>
            !BillyTalents.HasFirstPerson(owner) ? 0f
            : KnifeEquipped ? BillyTalents.FirstPersonKnifeBhopMaxMoveSpeed
            : BhopSpeedBonus > 0f ? BillyTalents.FirstPersonBhopMaxMoveSpeed
            : 0f;
        float IPassiveStatsAbility.VisionRadiusBonus(Unit owner) =>
            BillyTalents.HasEagleEye(owner) ? BillyTalents.EagleEyeVisionBonus : 0f;

        bool IBountyHunterAbility.IsBountyActive(Unit owner) => BillyTalents.HasWanted(owner);
        int IBountyHunterAbility.BountyTargetUnitId => WantedTargetId;
        bool IBountyHunterAbility.BountyClaimed => WantedClaimed;
        bool IBountyHunterAbility.IsBountyPickOpen => WantedPickOpen;
        float IBountyHunterAbility.BountyPickRemaining => WantedPickRemaining;
        int IBountyHunterAbility.BountyGoldReward => BillyTalents.WantedGoldBilly;

        bool IBountyHunterAbility.CanPickBountyTarget(Simulation sim, Unit owner, Unit target) =>
            CanPickWantedTarget(owner, target);

        bool IBountyHunterAbility.TryPickBountyTarget(Simulation sim, Unit owner, Unit target) =>
            TryPickWantedTarget(sim, owner, target);

        bool IBountyHunterAbility.TryGetBountyPing(out Vector2 position, out float remaining)
        {
            if (WantedPingActive && WantedPingRemaining > 0f)
            {
                position = WantedPingPos;
                remaining = WantedPingRemaining;
                return true;
            }
            position = default;
            remaining = 0f;
            return false;
        }

        public override bool IsPassiveFor(Unit caster) => BillyTalents.HasFirstPerson(caster);
        public override bool IsInstantToggle => true;
        public override bool IsToggleOn(Unit caster) => Armed || BillyTalents.HasFirstPerson(caster);
        public override (int current, int max) SlotCounter(Unit caster) => (Bullets, MaxBullets);
        public override bool CanUseInCurrentState(Simulation sim, Unit caster) =>
            !BillyTalents.HasFirstPerson(caster)
            && caster != null && caster.IsAlive && !caster.IsStunned && !caster.IsSilenced && !caster.IsHiddenByItem;

        public static BillyD FromData()
        {
            int max = Math.Max(1, (int)HeroData.Value(Name, "max_bullets"));
            return new BillyD
            {
                MaxBullets = max,
                Bullets = max,
                AttackRange = HeroData.Value(Name, "attack_range"),
                AttackRate = HeroData.Value(Name, "attack_rate"),
                AttackPoint = HeroData.Value(Name, "attack_point"),
                ProjectileSpeed = HeroData.Value(Name, "projectile_speed"),
            };
        }

        public static BillyD Of(Unit unit)
        {
            if (unit == null) return null;
            var list = unit.Abilities;
            if (unit.Loadout == Loadouts.Billy)
                return list.Count > 3 ? list[3] as BillyD : null;
            for (int i = 0; i < list.Count; i++)
                if (list[i] is BillyD d) return d;
            return null;
        }

        protected internal override bool TryInterceptCast(Simulation sim, Unit caster, CastTarget target, out bool handled)
        {
            if (BillyTalents.HasFirstPerson(caster)
                || !caster.IsAlive || caster.IsStunned || caster.IsSilenced || caster.IsHiddenByItem)
            {
                handled = false;
                return true;
            }
            Armed = !Armed;
            int idx = caster.abilities.IndexOf(this);
            sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, idx, position: caster.Position,
                secondaryId: Armed ? CueArmedOn : CueArmedOff);
            handled = true;
            return true;
        }

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target) { }

        public bool TrySpend(Simulation sim, Unit caster, int count = 1, bool requireArmed = true)
        {
            if (count <= 0) return false;
            if (requireArmed && !Armed && !BillyTalents.HasFirstPerson(caster)) return false;
            if (Bullets < count) return false;
            Bullets -= count;
            SpentStep = count;
            SpentSeq++;
            return true;
        }

        public void Refill(Simulation sim, Unit caster, bool animate = true)
        {
            Bullets = MaxBullets;
            SpentStep = 0;
            if (animate) ReloadSeq++;
        }

        public float BasicAttackRange(Unit caster) => AttackRange;
        public float BasicAttackInterval(Unit caster) => AttackRate;
        public float BasicAttackPoint(Unit caster) => AttackPoint;

        public bool TryFireRangedBasicAttack(Simulation sim, Unit caster, Unit target)
        {
            if (target == null || !target.IsAlive) return false;
            int idx = caster.abilities.IndexOf(this);
            sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, idx, position: target.Position,
                secondaryId: CueAttackFire);

            var p = ProjectileParams.Tracking(target.Id, radius: 36f, level: 0);
            p.CollideWithAttacks = false;
            p.CanHitWards = true;
            var main = sim.LaunchTrackingProjectile(caster, this, target, ProjectileSpeed, 3f, p);
            if (main != null)
            {
                main.Variant = VariantNormal;
                main.DamageScale = 1f;
            }
            return true;
        }

        protected internal override void OnProjectileHit(Simulation sim, Unit source, Projectile projectile, Unit target)
        {
            var attacker = sim.EffectiveProjectileAttacker(projectile, source);
            if (target.Kind == UnitKind.Ward)
            {
                sim.DamageWardHit(attacker, target);
                int wIdx = source.abilities.IndexOf(this);
                sim.EmitEvent(source.Id, SimEventKind.AbilityCue, wIdx, position: target.Position,
                    secondaryId: CueAttackHit);
                return;
            }

            float raw = attacker.Agility * projectile.DamageScale;
            var prevSource = sim.activeDamageSource;
            sim.activeDamageSource = DamageSourceKind.BasicAttack;
            try { sim.ApplyDamage(attacker, target, raw, isDirect: true); }
            finally { sim.activeDamageSource = prevSource; }

            int idx = source.abilities.IndexOf(this);
            sim.EmitEvent(source.Id, SimEventKind.AbilityCue, idx, position: target.Position,
                secondaryId: CueAttackHit);

            if (!target.IsAlive && attacker.AttackWardId == target.Id)
                attacker.AttackWardId = -1;
        }

        bool IUniqueResourceRefillAbility.RefillUniqueResource(Simulation sim, Unit owner, float fraction)
        {
            if (owner == null || !owner.IsAlive || !(fraction > 0f)) return false;
            float f = Math.Clamp(fraction, 0f, 1f);
            if (f >= 1f - 1e-4f)
            {
                Refill(sim, owner, animate: true);
                return true;
            }
            int add = Math.Max(1, (int)MathF.Ceiling(MaxBullets * f - 1e-4f));
            Bullets = Math.Min(MaxBullets, Bullets + add);
            SpentStep = 0;
            ReloadSeq++;
            return true;
        }

        public float RefillCharges(Unit caster)
        {
            int missing = Math.Max(0, MaxBullets - Bullets);
            Refill(null, caster, animate: missing > 0);
            return 0f;
        }

        public float CaptureClockResource() => Bullets;

        public void RestoreClockResource(float saved)
        {
            Bullets = Math.Clamp((int)MathF.Round(saved), 0, MaxBullets);
            SpentStep = 0;
        }

        // ── Yellow 4: Wanted (Young Outlaw Leader) ───────────────────────────

        public bool CanPickWantedTarget(Unit owner, Unit target) =>
            owner != null && BillyTalents.HasWanted(owner) && WantedPickOpen
            && target != null && target.Kind == UnitKind.Hero && owner.IsHostile(target)
            && (target.Id != WantedTargetId || WantedClaimed);

        public bool TryPickWantedTarget(Simulation sim, Unit owner, Unit target)
        {
            if (sim == null || !sim.IsAuthority || !CanPickWantedTarget(owner, target)) return false;
            SetWantedTarget(sim, owner, target, emitCue: true);
            return true;
        }

        internal void SyncWantedTalent(Simulation sim, Unit caster, int unlockedNodeIndex)
        {
            if (!BillyTalents.HasWanted(caster))
            {
                ClearWantedState();
                return;
            }
            if (sim == null || !sim.IsAuthority || unlockedNodeIndex != BillyTalents.Wanted) return;
            if (WantedTargetId >= 0 && !WantedClaimed) return;
            if (WantedPickOpen) return;

            if (sim.Rounds.Enabled)
            {
                if (!sim.Rounds.Active) return;
                if (sim.Rounds.InBuyPhase)
                {
                    WantedPickOpen = true;
                    WantedPickRemaining = BillyTalents.WantedPickDuration;
                }
                else
                {
                    PickRandomWantedTarget(sim, caster, emitCue: true);
                }
            }
            else
            {
                PickRandomWantedTarget(sim, caster, emitCue: true);
            }
        }

        void SetWantedTarget(Simulation sim, Unit owner, Unit target, bool emitCue)
        {
            WantedTargetId = target.Id;
            WantedClaimed = false;
            WantedPickOpen = false;
            WantedPickRemaining = 0f;
            WantedSenseCooldown = 0f;
            ClearWantedPing();
            if (emitCue)
            {
                int idx = owner.abilities.IndexOf(this);
                sim.EmitEvent(owner.Id, SimEventKind.AbilityCue, idx, position: target.Position, secondaryId: CueWantedPicked);
            }
        }

        void PickRandomWantedTarget(Simulation sim, Unit owner, bool emitCue)
        {
            Unit fallback = null;
            int aliveCount = 0;
            int anyCount = 0;
            for (int i = 0; i < sim.Units.Count; i++)
            {
                var u = sim.Units[i];
                if (u.Kind != UnitKind.Hero || !sim.AreHostile(owner, u) || string.IsNullOrEmpty(u.Loadout)) continue;
                if (u.Id == WantedTargetId) { fallback = u; continue; }
                anyCount++;
                if (u.IsAlive) aliveCount++;
            }
            bool preferAlive = aliveCount > 0;
            int poolSize = preferAlive ? aliveCount : anyCount;
            if (poolSize == 0)
            {
                if (fallback != null) SetWantedTarget(sim, owner, fallback, emitCue);
                return;
            }

            uint seed = unchecked((uint)(sim.Tick * 2654435761L) ^ (uint)(owner.Id * 40503) ^ (uint)(sim.Rounds.RoundNumber * 2246822519u));
            seed ^= seed >> 13;
            seed *= 1274126177u;
            seed ^= seed >> 16;
            int pickIdx = (int)(seed % (uint)poolSize);

            int seen = 0;
            for (int i = 0; i < sim.Units.Count; i++)
            {
                var u = sim.Units[i];
                if (u.Kind != UnitKind.Hero || !sim.AreHostile(owner, u) || string.IsNullOrEmpty(u.Loadout) || u.Id == WantedTargetId)
                    continue;
                if (preferAlive && !u.IsAlive) continue;
                if (seen++ == pickIdx)
                {
                    SetWantedTarget(sim, owner, u, emitCue);
                    return;
                }
            }
        }

        void ClearWantedPing()
        {
            WantedPingActive = false;
            WantedPingPos = default;
            WantedPingRemaining = 0f;
        }

        void ClearWantedState()
        {
            WantedTargetId = -1;
            WantedClaimed = false;
            WantedPickOpen = false;
            WantedPickRemaining = 0f;
            WantedSenseCooldown = 0f;
            ClearWantedPing();
        }

        internal override void StepAlways(Simulation sim, Unit caster)
        {
            if (!BillyTalents.HasWanted(caster)) return;
            float globalDt = Simulation.TickDt * sim.GlobalTimeScale;

            if (WantedPickOpen)
            {
                if (sim.Rounds.Enabled && !sim.Rounds.Active)
                {
                    WantedPickOpen = false;
                    WantedPickRemaining = 0f;
                }
                else if (!(sim.Rounds.Enabled && sim.Rounds.InBuyPhase))
                {
                    WantedPickRemaining = Math.Max(0f, WantedPickRemaining - globalDt);
                    if (WantedPickRemaining <= 1e-4f)
                    {
                        WantedPickOpen = false;
                        WantedPickRemaining = 0f;
                    }
                }
            }

            var target = sim.GetUnit(WantedTargetId);
            bool validActive = !WantedClaimed && caster.IsAlive
                && target != null && target.IsAlive && target.Kind == UnitKind.Hero && sim.AreHostile(caster, target);

            if (WantedPingActive)
            {
                WantedPingRemaining = Math.Max(0f, WantedPingRemaining - globalDt);
                if (!validActive || WantedPingRemaining <= 1e-4f || sim.IsVisibleTo(target, caster))
                    ClearWantedPing();
            }

            if (WantedSenseCooldown > 0f)
                WantedSenseCooldown = Math.Max(0f, WantedSenseCooldown - globalDt);

            if (sim.IsAuthority && validActive && !WantedPingActive && WantedSenseCooldown <= 1e-4f
                && !(sim.Rounds.Enabled && sim.Rounds.InBuyPhase))
            {
                float maxDistSq = BillyTalents.WantedSenseRadius * BillyTalents.WantedSenseRadius;
                if (Vector2.DistanceSquared(caster.Position, target.Position) <= maxDistSq
                    && !sim.IsVisibleTo(target, caster))
                {
                    WantedPingActive = true;
                    WantedPingPos = target.Position;
                    WantedPingRemaining = BillyTalents.WantedSenseShowDuration;
                    WantedSenseCooldown = BillyTalents.WantedSenseInterval;
                    int idx = caster.abilities.IndexOf(this);
                    sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, idx, position: target.Position, secondaryId: CueWantedPing);
                }
            }
        }

        void IHeroKillListener.OnAnyHeroKilled(Simulation sim, Unit owner, Unit victim, Unit killer, IReadOnlyList<int> assisterIds)
        {
            if (!sim.IsAuthority || !BillyTalents.HasWanted(owner) || WantedClaimed || victim == null || victim.Id != WantedTargetId)
                return;

            bool participated = killer == owner;
            if (!participated && assisterIds != null)
            {
                for (int i = 0; i < assisterIds.Count; i++)
                    if (assisterIds[i] == owner.Id) { participated = true; break; }
            }
            if (!participated) return;

            WantedClaimed = true;
            ClearWantedPing();

            // Bonus gold: 1500 to Billy, 750 to each participating ally (killer or assister)
            owner.Gold = Math.Min(10_000_000, owner.Gold + sim.ComputeGoldGain(owner, BillyTalents.WantedGoldBilly));
            if (killer != null && killer != owner && killer.Kind == UnitKind.Hero && sim.AreAllies(owner, killer))
                killer.Gold = Math.Min(10_000_000, killer.Gold + sim.ComputeGoldGain(killer, BillyTalents.WantedGoldAlly));
            if (assisterIds != null)
            {
                for (int i = 0; i < assisterIds.Count; i++)
                {
                    int aid = assisterIds[i];
                    if (aid == owner.Id || (killer != null && aid == killer.Id)) continue;
                    var ally = sim.GetUnit(aid);
                    if (ally != null && ally.Kind == UnitKind.Hero && sim.AreAllies(owner, ally))
                        ally.Gold = Math.Min(10_000_000, ally.Gold + sim.ComputeGoldGain(ally, BillyTalents.WantedGoldAlly));
                }
            }

            // 500 barrier + +30% MS for 10 s to Billy and all living allied heroes within 1500 u of Billy
            float rewardRadiusSq = BillyTalents.WantedRewardRadius * BillyTalents.WantedRewardRadius;
            for (int i = 0; i < sim.Units.Count; i++)
            {
                var u = sim.Units[i];
                if (u.Kind != UnitKind.Hero || !u.IsAlive || !sim.AreAllies(owner, u)) continue;
                if (u != owner && Vector2.DistanceSquared(u.Position, owner.Position) > rewardRadiusSq) continue;
                var reward = sim.ApplyModifier<BillyWantedRewardModifier>(u, owner, BillyTalents.WantedRewardDuration, isDirect: true, bypassInvulnerability: true);
                if (reward != null)
                {
                    reward.CurrentBarrier = BillyTalents.WantedBarrierAmount;
                    reward.MaxBarrier = BillyTalents.WantedBarrierAmount;
                    reward.MoveSpeedPct = BillyTalents.WantedMoveSpeedPct;
                    reward.TotalDuration = BillyTalents.WantedRewardDuration;
                }
            }

            int idx = owner.abilities.IndexOf(this);
            sim.EmitEvent(owner.Id, SimEventKind.AbilityCue, idx, position: victim.Position, secondaryId: CueWantedClaimed);
        }

        internal override void StepWhileDead(Simulation sim, Unit caster, float dt)
        {
            ClearJumpBhopState();
            ClearKnifeState();
        }

        internal override void OnRoundReset(Simulation sim, Unit caster)
        {
            Bullets = MaxBullets;
            Armed = BillyTalents.HasFirstPerson(caster);
            SpentStep = 0;
            ClearJumpBhopState();
            ClearKnifeState();
            WantedPickOpen = false;
            WantedPickRemaining = 0f;
            WantedSenseCooldown = 0f;
            ClearWantedPing();
            if (sim != null && sim.IsAuthority && !sim.Rounds.Enabled && BillyTalents.HasWanted(caster) && WantedTargetId < 0)
                PickRandomWantedTarget(sim, caster, emitCue: false);
        }

        internal override void OnRoundStarted(Simulation sim, Unit caster)
        {
            if (!BillyTalents.HasWanted(caster)) return;
            var cur = sim.GetUnit(WantedTargetId);
            if (WantedClaimed || cur == null || cur.Kind != UnitKind.Hero || !sim.AreHostile(caster, cur))
            {
                WantedTargetId = -1;
                WantedClaimed = false;
            }
            WantedPickOpen = true;
            WantedPickRemaining = BillyTalents.WantedPickDuration;
            WantedSenseCooldown = 0f;
            ClearWantedPing();
        }

        bool HasWantedSnapshotState =>
            WantedTargetId != -1 || WantedClaimed || WantedPickOpen
            || WantedPickRemaining > 0f || WantedSenseCooldown > 0f
            || WantedPingActive || WantedPingRemaining > 0f;

        internal override bool HasSnapshotState =>
            Bullets != MaxBullets || Armed || SpentSeq != 0 || ReloadSeq != 0 || SpentStep != 0
            || HasWantedSnapshotState || HasJumpBhopSnapshotState
            || KnifeEquipped || KnifeAttackCooldown > 0f;

        internal override void ResetSnapshotState()
        {
            Bullets = MaxBullets;
            Armed = false;
            SpentSeq = 0;
            ReloadSeq = 0;
            SpentStep = 0;
            ClearWantedState();
            ClearJumpBhopState();
            ClearKnifeState();
        }

        const byte AirborneStateBit = 1 << 7;
        const byte SafeAnchorStateBit = 1 << 6;

        internal override void WriteState(BinaryWriter w)
        {
            w.Write((byte)Math.Clamp(Bullets, 0, MaxBullets));
            w.Write(Armed);
            w.Write(SpentSeq);
            w.Write(ReloadSeq);
            bool hasAnchor = HasElevatedNavState;
            w.Write((byte)(Math.Clamp(SpentStep, 0, MaxBullets)
                | (IsAirborne ? AirborneStateBit : 0)
                | (hasAnchor ? SafeAnchorStateBit : 0)));
            bool hasWanted = HasWantedSnapshotState;
            bool hasJumpBhop = HasJumpBhopSnapshotState;
            bool hasKnifeCd = KnifeAttackCooldown > 0f;
            byte flags = (byte)((hasWanted ? 1 : 0)
                | (WantedClaimed ? 2 : 0)
                | (WantedPickOpen ? 4 : 0)
                | (WantedPingActive ? 8 : 0)
                | (hasJumpBhop ? 16 : 0)
                | (JumpWasMoving ? 32 : 0)
                | (KnifeEquipped ? 64 : 0)
                | (hasKnifeCd ? 128 : 0));
            w.Write(flags);
            if (hasWanted)
            {
                w.Write(WantedTargetId);
                w.Write(WantedPickRemaining);
                w.Write(WantedSenseCooldown);
                w.Write(WantedPingRemaining);
                if (WantedPingActive)
                {
                    w.Write(WantedPingPos.X);
                    w.Write(WantedPingPos.Y);
                }
            }
            if (hasJumpBhop)
            {
                w.Write(JumpHeight);
                w.Write(JumpVelocity);
                w.Write(JumpBuffer);
                w.Write(BhopSpeedBonus);
                w.Write(BhopGraceRemaining);
                w.Write(JumpStrafeAccum);
                w.Write(PrevAirFacing.X);
                w.Write(PrevAirFacing.Y);
                if (hasAnchor)
                {
                    w.Write(safeGroundPos.X);
                    w.Write(safeGroundPos.Y);
                    w.Write(airCarryVel.X);
                    w.Write(airCarryVel.Y);
                }
            }
            if (hasKnifeCd)
                w.Write(KnifeAttackCooldown);
        }

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            int b = r.ReadByte();
            bool armed = r.ReadBoolean();
            int spentSeq = r.ReadInt32();
            int reloadSeq = r.ReadInt32();
            byte spentFlags = r.ReadByte();
            bool isAirborne = (spentFlags & AirborneStateBit) != 0;
            bool hasAnchor = (spentFlags & SafeAnchorStateBit) != 0;
            int spentStep = spentFlags & ~(AirborneStateBit | SafeAnchorStateBit);
            byte flags = r.ReadByte();
            if (b > MaxBullets || spentSeq < 0 || reloadSeq < 0 || spentStep > MaxBullets)
                throw new InvalidDataException("Bad BillyD state.");

            int wantedTarget = -1;
            bool wantedClaimed = (flags & 2) != 0;
            bool wantedPickOpen = (flags & 4) != 0;
            bool wantedPingActive = (flags & 8) != 0;
            bool hasJumpBhop = (flags & 16) != 0;
            bool jumpWasMoving = (flags & 32) != 0;
            bool knifeEquipped = (flags & 64) != 0;
            bool hasKnifeCd = (flags & 128) != 0;
            float pickRem = 0f, senseCd = 0f, pingRem = 0f;
            Vector2 pingPos = default;

            if ((flags & 1) != 0)
            {
                wantedTarget = r.ReadInt32();
                pickRem = r.ReadSingle();
                senseCd = r.ReadSingle();
                pingRem = r.ReadSingle();
                if (wantedPingActive)
                    pingPos = new Vector2(r.ReadSingle(), r.ReadSingle());
                if ((wantedTarget != -1 && sim.GetUnit(wantedTarget) == null)
                    || !(pickRem >= 0f && pickRem <= 60f)
                    || !(senseCd >= 0f && senseCd <= 60f)
                    || !(pingRem >= 0f && pingRem <= 30f)
                    || (wantedPingActive && !Simulation.IsFinite(pingPos)))
                    throw new InvalidDataException("Bad BillyD wanted state.");
            }
            else if (wantedClaimed || wantedPickOpen || wantedPingActive)
            {
                throw new InvalidDataException("Bad BillyD wanted flags.");
            }

            float jumpHeight = 0f, jumpVel = 0f, jumpBuf = 0f, bhopBonus = 0f, bhopGrace = 0f, strafeAccum = 0f;
            Vector2 prevAirFacing = Vector2.UnitX;
            Vector2 savedAnchor = default;
            Vector2 savedCarry = Vector2.Zero;
            if (hasJumpBhop)
            {
                jumpHeight = r.ReadSingle();
                jumpVel = r.ReadSingle();
                jumpBuf = r.ReadSingle();
                bhopBonus = r.ReadSingle();
                bhopGrace = r.ReadSingle();
                strafeAccum = r.ReadSingle();
                prevAirFacing = new Vector2(r.ReadSingle(), r.ReadSingle());
                if (hasAnchor)
                {
                    savedAnchor = new Vector2(r.ReadSingle(), r.ReadSingle());
                    savedCarry = new Vector2(r.ReadSingle(), r.ReadSingle());
                }
                if (!(jumpHeight >= 0f && jumpHeight <= 10000f)
                    || !(MathF.Abs(jumpVel) <= 5000f)
                    || (isAirborne && !hasAnchor)
                    || !Simulation.IsFinite(savedAnchor)
                    || !Simulation.IsFinite(savedCarry) || savedCarry.LengthSquared() > 2500f * 2500f
                    || !(jumpBuf >= 0f && jumpBuf <= 2f)
                    || !(bhopBonus >= 0f && bhopBonus <= 500f)
                    || !(bhopGrace >= 0f && bhopGrace <= 2f)
                    || !(strafeAccum >= 0f && strafeAccum <= 20f)
                    || !Simulation.IsFinite(prevAirFacing))
                    throw new InvalidDataException("Bad BillyD jump/bhop state.");
            }
            else if (jumpWasMoving || isAirborne || hasAnchor)
            {
                throw new InvalidDataException("Bad BillyD jump flags.");
            }

            float knifeCd = 0f;
            if (hasKnifeCd)
            {
                knifeCd = r.ReadSingle();
                if (!(knifeCd >= 0f && knifeCd <= 10f))
                    throw new InvalidDataException("Bad BillyD knife cooldown.");
            }

            Bullets = b;
            Armed = armed;
            SpentSeq = spentSeq;
            ReloadSeq = reloadSeq;
            SpentStep = spentStep;
            WantedTargetId = wantedTarget;
            WantedClaimed = wantedClaimed;
            WantedPickOpen = wantedPickOpen;
            WantedPickRemaining = pickRem;
            WantedSenseCooldown = senseCd;
            WantedPingActive = wantedPingActive;
            WantedPingPos = pingPos;
            WantedPingRemaining = pingRem;
            IsAirborne = isAirborne;
            JumpHeight = jumpHeight;
            JumpVelocity = jumpVel;
            JumpBuffer = jumpBuf;
            BhopSpeedBonus = bhopBonus;
            BhopGraceRemaining = bhopGrace;
            JumpWasMoving = jumpWasMoving;
            JumpStrafeAccum = strafeAccum;
            PrevAirFacing = prevAirFacing;
            safeGroundPos = savedAnchor;
            airCarryVel = savedCarry;
            KnifeEquipped = knifeEquipped;
            KnifeAttackCooldown = knifeCd;
        }
    }
}
