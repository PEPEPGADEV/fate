using System;
using System.Numerics;

namespace Fbt.Core
{
    public sealed partial class HeiW
    {
        public const int CueAirGrab = 10;
        public const int CueAirSlamStart = 11;
        public const int CueAirToss = 15;
        public const int CueDaggerVolley = 16;
        public const int CueDaggerBlink = 17;
        public const int CueElectricSlamLand = 18;
        public const int CueAirSlashBase = 20;

        static readonly float[] AirSlashAngleOffsets = { 0.78f, 3.92f, 2.35f, -0.78f };
        static readonly float[] AirSlashHeightOffsets = { -14f, 22f, -8f, 38f };

        public int AirComboTargetId { get; internal set; } = -1;
        public Vector2 AirComboTargetXY { get; internal set; }
        public float AirComboTargetZ { get; internal set; }
        public Vector2 AirComboCarryDir { get; internal set; }
        public float AirComboStartZ { get; internal set; }
        public int AirComboSlashesDone { get; internal set; }
        public float AirComboSlashTimer { get; internal set; }
        public bool AirComboUsedThisFlight { get; internal set; }

        public int DaggerDiveCount { get; private set; }
        public float DaggerDiveWaitRemaining { get; private set; }
        public Vector2 DaggerDiveCenter { get; private set; }
        public int DaggerVolleyThrown { get; internal set; }
        public float DaggerVolleyNextIn { get; internal set; }
        public float DaggerVolleyBaseAngle { get; internal set; }
        public bool DaggerVolleyThrowing => DaggerDiveCount > 0 && DaggerVolleyThrown < DaggerDiveCount;
        public bool DaggerDiveActive => DaggerVolleyThrowing || DaggerDiveWaitRemaining > 1e-4f;
        public bool AirTDropActive { get; private set; }
        public float AirTDropWindupRemaining { get; private set; }
        public bool IsAirTDropWindup => AirTDropActive && State == HeiGrappleState.Diving && AirTDropWindupRemaining > 1e-4f;
        public bool IsAirTDropPlunging => AirTDropActive && State == HeiGrappleState.Diving && AirTDropWindupRemaining <= 1e-4f;

        public bool IsAirComboActive =>
            State == HeiGrappleState.AirCarry
            || State == HeiGrappleState.AirSlash
            || State == HeiGrappleState.AirSlamDive;

        public bool IsAirComboTossing =>
            State == HeiGrappleState.AirCarry && PhaseTime >= HeiTalents.SkyReaperTossStartTime;

        public bool IsAirComboHolding(int unitId) => IsAirComboActive && AirComboTargetId == unitId;

        bool TryTriggerAirComboGrab(Simulation sim, Unit caster)
        {
            if (sim == null || caster == null || !caster.IsAlive) return false;
            if (!HeiTalents.HasSkyReaper(caster) || AirComboUsedThisFlight || TowSpinActive)
                return false;
            if (PhaseTime < 0.04f && AnchorUnitId < 0)
                return false;

            float curHeight = MathF.Max(0f, CurZ - GroundAt(sim, caster.Position));
            bool hasUnitAnchor = AnchorUnitId >= 0;
            if (!hasUnitAnchor && curHeight > HeiTalents.SkyReaperMaxGrabHeight)
                return false;

            int grabLevel = Simulation.BoostCombatLevel(caster, 2, out int clampDelta);
            float bestDistSq = HeiTalents.SkyReaperGrabRadius * HeiTalents.SkyReaperGrabRadius;
            Unit enemy = null;
            var all = sim.Units;
            for (int i = 0; i < all.Count; i++)
            {
                var u = all[i];
                if (u == null || u == caster || !u.IsAlive || u.Kind == UnitKind.Ward)
                    continue;
                bool validKind = u.Kind == UnitKind.Hero
                    || (u.Kind == UnitKind.Master && (u.MasterState == MasterState.Active || u.MasterState == MasterState.LenLastStand));
                if (!validKind) continue;
                if (IsAirComboTargetOnCooldown(u.Id)) continue;
                if (!sim.CanHitEnemy(caster, u, isDirect: false)
                    || sim.IsDirectOnlyFrom(u, caster.Team)
                    || !Simulation.CanGrabEnemy(sim, caster, u, grabLevel, clampDelta)) continue;
                float uHeight = sim.UnitHeight(u);
                if (u.Id == AnchorUnitId)
                {
                    if (MathF.Abs(curHeight - uHeight) > 220f) continue;
                }
                else if (curHeight > HeiTalents.SkyReaperMaxGrabHeight || MathF.Abs(curHeight - uHeight) > HeiTalents.SkyReaperMaxGrabHeight)
                {
                    continue;
                }

                float dSq = Vector2.DistanceSquared(caster.Position, u.Position);
                if (dSq <= bestDistSq)
                {
                    bestDistSq = dSq;
                    enemy = u;
                }
            }
            if (enemy == null) return false;

            bool grabbedAnchorEnemy = enemy.Id == AnchorUnitId;
            Vector2 travel = VelXY.LengthSquared() > 25f
                ? Vector2.Normalize(VelXY)
                : Simulation.SafeDirection(caster.Position, enemy.Position, Simulation.SafeForward(caster), out _);
            float estRaw = caster.Agility * (HeiTalents.SkyReaperSlashCount * HeiTalents.SkyReaperSlashAgiMult + HeiTalents.SkyReaperSlamVictimAgiMult);
            float estDmg = sim.EstimateHitDamage(caster, enemy, estRaw, magical: true);
            var def = sim.ResolveDefense(
                enemy, grabLevel, travel, caster.Position,
                canParry: true, out _, isProjectile: false, blockedDamage: estDmg,
                attackerAbility: this, attacker: caster, attackLevelClampDelta: clampDelta,
                isUnitTargeted: grabbedAnchorEnemy);
            if (def == DefenseResult.Blocked || def == DefenseResult.Parried || sim.IsCounterBlocked(caster, enemy))
            {
                AirComboUsedThisFlight = true;
                return false;
            }

            if (sim.IsAuthority)
            {
                var prevSource = sim.activeDamageSource;
                int prevStrikeLevel = strikeLevel;
                sim.activeDamageSource = DamageSourceKind.Ability;
                strikeLevel = grabLevel;
                bool intercepted;
                try { intercepted = sim.IsSkillControlIntercepted(caster, enemy, this); }
                finally { sim.activeDamageSource = prevSource; strikeLevel = prevStrikeLevel; }
                if (intercepted)
                {
                    AirComboUsedThisFlight = true;
                    return false;
                }
            }

            AirComboUsedThisFlight = true;
            SetAirComboTargetCooldown(enemy.Id, HeiTalents.SkyReaperTargetCooldown);
            AnchorUnitId = -1;
            if (IsTowing)
                ReleaseTow(sim, caster, launchBallistic: false);

            if (sim.IsAuthority)
            {
                for (int i = enemy.modifiers.Count - 1; i >= 0; i--)
                {
                    if (enemy.modifiers[i] is HeiWebTrapModifier webTrap)
                    {
                        enemy.modifiers.RemoveAt(i);
                        HeiF.Of(webTrap.Caster)?.AbortWeaveIfTargeting(sim, enemy.Id);
                    }
                    else if (enemy.modifiers[i] is HeiAirComboModifier)
                    {
                        enemy.modifiers.RemoveAt(i);
                    }
                }
            }

            sim.DisplaceUnit(enemy, source: this);
            if (enemy.Dash != null)
                sim.EndDash(enemy, DashEnd.Interrupted);
            if (enemy.Casting != null && !enemy.Casting.IgnoresStunDuringCast(enemy))
                sim.CancelCast(enemy, startCooldown: true);
            enemy.ClearBufferedOrders();
            enemy.MoveTarget = null;
            enemy.AttackWardId = -1;
            enemy.AttackSwingRemaining = 0f;
            enemy.Knockback = null;

            Vector2 carryDir = VelXY.LengthSquared() > 25f
                ? Vector2.Normalize(VelXY)
                : (caster.Facing.LengthSquared() > 1e-4f ? Vector2.Normalize(caster.Facing) : Vector2.UnitX);

            AirComboCarryDir = carryDir;
            AirComboTargetId = enemy.Id;
            AirComboTargetXY = enemy.Position;
            AirComboStartZ = MathF.Max(GroundAt(sim, enemy.Position), GroundAt(sim, caster.Position));
            AirComboTargetZ = AirComboStartZ + MathF.Max(45f, curHeight);
            AirComboSlashesDone = 0;
            AirComboSlashTimer = 0f;
            isGroundPull = false;
            WireTension = 0f;
            hasGlideSteer = false;
            stopTapRemaining = 0f;
            State = HeiGrappleState.AirCarry;
            PhaseTime = 0f;
            CurZ = MathF.Max(CurZ, AirComboStartZ + 35f);
            Simulation.Face(caster, carryDir, instant: true);

            if (sim.IsAuthority)
            {
                enemy.modifiers.Add(new HeiAirComboModifier
                {
                    Parent = enemy,
                    Caster = caster,
                    CasterId = caster.Id,
                    Remaining = 1f,
                });
            }

            int idx = caster.abilities.IndexOf(this);
            if (idx >= 0)
                sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, idx, position: enemy.Position, secondaryId: CueAirGrab);
            return true;
        }

        void StepAirCarry(Simulation sim, Unit caster, float dt)
        {
            if (!TryGetAirComboVictim(sim, out var victim))
            {
                AbortAirCombo(sim, caster, toGlide: true);
                return;
            }

            isGroundPull = false;
            Vector2 carryDir = SafeAirComboDir(caster);
            float tossStart = HeiTalents.SkyReaperTossStartTime;
            float prevT = PhaseTime - dt;

            if (prevT < tossStart && PhaseTime >= tossStart)
            {
                int abIdx = caster.abilities.IndexOf(this);
                if (abIdx >= 0)
                    sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, abIdx, position: AirComboTargetXY, secondaryId: CueAirToss);
            }

            if (PhaseTime < tossStart)
            {
                // Sub-phase A (0.00 -> 0.28 s): Snatch & soar skyward with Hei locked tightly behind the victim.
                float climbU = tossStart > 1e-4f ? Math.Clamp(PhaseTime / tossStart, 0f, 1f) : 1f;
                Vector2 desiredXY = AirComboTargetXY + carryDir * (820f * (1f - 0.25f * climbU) * dt);
                AirComboTargetXY = ClampAirComboXY(sim, AirComboTargetXY, desiredXY);

                float climbEase = 1f - (1f - climbU) * (1f - climbU);
                float climbZ = AirComboStartZ + 45f + (HeiTalents.SkyReaperCarryMidHeight - 45f) * climbEase;
                float floorZ = GroundAt(sim, AirComboTargetXY) + 45f;
                AirComboTargetZ = MathF.Max(MathF.Max(AirComboTargetZ, climbZ), floorZ);

                victim.Position = AirComboTargetXY;
                victim.MoveTarget = null;
                Simulation.Face(victim, -carryDir, instant: false);

                Vector2 casterPos = ClampAirComboXY(sim, AirComboTargetXY, AirComboTargetXY - carryDir * 82f);
                caster.Position = casterPos;
                CurZ = MathF.Max(GroundAt(sim, casterPos) + 30f, AirComboTargetZ - 26f);
                Simulation.Face(caster, carryDir, instant: true);
            }
            else
            {
                // Sub-phase B (0.28 -> 0.44 s): Launch victim upward into open sky while Hei brakes back & below.
                float tossDur = MathF.Max(1e-4f, HeiTalents.SkyReaperCarryDuration - tossStart);
                float tossU = Math.Clamp((PhaseTime - tossStart) / tossDur, 0f, 1f);
                float smoothTossU = tossU * tossU * (3f - 2f * tossU);
                float inv = 1f - tossU;
                float tossEase = 1f - inv * inv * inv;

                Vector2 desiredXY = AirComboTargetXY + carryDir * (380f * (1f - tossU) * dt);
                AirComboTargetXY = ClampAirComboXY(sim, AirComboTargetXY, desiredXY);

                float tossHeight = HeiTalents.SkyReaperCarryMidHeight
                    + (HeiTalents.SkyReaperPeakHeight - HeiTalents.SkyReaperCarryMidHeight) * tossEase;
                AirComboTargetZ = MathF.Max(GroundAt(sim, AirComboTargetXY) + 45f, AirComboStartZ + tossHeight);

                victim.Position = AirComboTargetXY;
                victim.MoveTarget = null;
                Simulation.Face(victim, -carryDir, instant: false);

                float offsetBack = 82f + (165f - 82f) * smoothTossU;
                Vector2 casterPos = ClampAirComboXY(sim, AirComboTargetXY, AirComboTargetXY - carryDir * offsetBack);
                caster.Position = casterPos;
                float heiHeight = 354f + (435f - 354f) * smoothTossU;
                CurZ = MathF.Max(GroundAt(sim, casterPos) + 35f, AirComboStartZ + heiHeight);
                Vector2 toVictim = Simulation.SafeDirection(casterPos, AirComboTargetXY, carryDir, out _);
                Simulation.Face(caster, toVictim, instant: true);
            }

            if (PhaseTime >= HeiTalents.SkyReaperCarryDuration)
            {
                State = HeiGrappleState.AirSlash;
                PhaseTime = 0f;
                AirComboSlashesDone = 0;
                AirComboSlashTimer = 0.02f;
            }
        }

        void StepAirSlash(Simulation sim, Unit caster, float dt)
        {
            if (!TryGetAirComboVictim(sim, out var victim))
            {
                AbortAirCombo(sim, caster, toGlide: true);
                return;
            }

            isGroundPull = false;
            float peakZ = MathF.Max(AirComboStartZ, GroundAt(sim, AirComboTargetXY)) + HeiTalents.SkyReaperPeakHeight;
            AirComboSlashTimer -= dt;
            float juggle = 0f;
            if (AirComboSlashesDone > 0 && HeiTalents.SkyReaperSlashInterval > 1e-4f)
            {
                float sinceSlash = Math.Clamp(1f - AirComboSlashTimer / HeiTalents.SkyReaperSlashInterval, 0f, 1f);
                juggle = 14f * MathF.Sin(sinceSlash * MathF.PI);
            }
            AirComboTargetZ = peakZ + juggle;
            victim.Position = AirComboTargetXY;
            victim.MoveTarget = null;

            int abIdx = caster.abilities.IndexOf(this);
            Vector2 carryDir = SafeAirComboDir(caster);
            float baseAngle = MathF.Atan2(carryDir.Y, carryDir.X);

            while (AirComboSlashesDone < HeiTalents.SkyReaperSlashCount && AirComboSlashTimer <= 0f)
            {
                int s = AirComboSlashesDone;
                float angle = baseAngle + AirSlashAngleOffsets[s % AirSlashAngleOffsets.Length];
                float zOff = AirSlashHeightOffsets[s % AirSlashHeightOffsets.Length];
                Vector2 offsetDir = new Vector2(MathF.Cos(angle), MathF.Sin(angle));
                Vector2 slashPos = ClampAirComboXY(sim, AirComboTargetXY, AirComboTargetXY + offsetDir * 136f);
                caster.Position = slashPos;
                CurZ = MathF.Max(GroundAt(sim, slashPos) + 40f, AirComboTargetZ + zOff);
                Vector2 toVictim = Simulation.SafeDirection(slashPos, AirComboTargetXY, -offsetDir, out _);
                Simulation.Face(caster, toVictim, instant: true);
                caster.LastTeleportTick = sim.Tick;
                Simulation.Face(victim, -toVictim, instant: false);

                if (sim.IsAuthority && sim.CanAffect(caster, victim, isDirect: true))
                {
                    float rawSlash = caster.Agility * HeiTalents.SkyReaperSlashAgiMult;
                    if (rawSlash > 0f)
                    {
                        int slashLvl = Simulation.BoostCombatLevel(caster, 2);
                        var prevSource = sim.activeDamageSource;
                        int prevStrikeLevel = strikeLevel;
                        sim.activeDamageSource = DamageSourceKind.Ability;
                        strikeLevel = slashLvl;
                        try { sim.ApplyMagicalDamage(caster, victim, rawSlash, isDirect: true); }
                        finally { sim.activeDamageSource = prevSource; strikeLevel = prevStrikeLevel; }
                    }
                }

                if (abIdx >= 0)
                    sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, abIdx, position: AirComboTargetXY, secondaryId: CueAirSlashBase + s);

                AirComboSlashesDone++;
                AirComboSlashTimer += HeiTalents.SkyReaperSlashInterval;

                if (!victim.IsAlive)
                {
                    AbortAirCombo(sim, caster, toGlide: true);
                    return;
                }
            }

            if (AirComboSlashesDone >= HeiTalents.SkyReaperSlashCount && AirComboSlashTimer <= -0.07f)
            {
                State = HeiGrappleState.AirSlamDive;
                PhaseTime = 0f;
                VelXY = Vector2.Zero;
                VelZ = -850f;
                Vector2 slamPos = ClampAirComboXY(sim, AirComboTargetXY, AirComboTargetXY - carryDir * 96f);
                caster.Position = slamPos;
                CurZ = MathF.Max(GroundAt(sim, slamPos) + 40f, AirComboTargetZ + 22f);
                Simulation.Face(caster, Simulation.SafeDirection(slamPos, AirComboTargetXY, carryDir, out _), instant: true);
                caster.LastTeleportTick = sim.Tick;
                if (abIdx >= 0)
                    sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, abIdx, position: AirComboTargetXY, secondaryId: CueAirSlamStart);
            }
        }

        void StepAirSlamDive(Simulation sim, Unit caster, float dt)
        {
            if (!TryGetAirComboVictim(sim, out var victim))
            {
                AbortAirCombo(sim, caster, toGlide: false, toDive: true);
                return;
            }

            isGroundPull = false;
            VelZ = MathF.Max(-1850f, VelZ - 1650f * dt);
            float drop = -VelZ * dt;
            float gZ = GroundAt(sim, AirComboTargetXY);
            AirComboTargetZ = MathF.Max(gZ, AirComboTargetZ - drop);
            float height = MathF.Max(0f, AirComboTargetZ - gZ);
            victim.Position = AirComboTargetXY;
            victim.MoveTarget = null;

            Vector2 carryDir = SafeAirComboDir(caster);
            Vector2 casterPos = ClampAirComboXY(sim, AirComboTargetXY, AirComboTargetXY - carryDir * 96f);
            caster.Position = casterPos;
            CurZ = MathF.Max(GroundAt(sim, casterPos), AirComboTargetZ);
            Simulation.Face(caster, Simulation.SafeDirection(casterPos, AirComboTargetXY, carryDir, out _), instant: true);

            if (height <= 1e-3f || PhaseTime >= MaxDiveDuration)
                CompleteAirSlam(sim, caster, victim);
        }

        void CompleteAirSlam(Simulation sim, Unit caster, Unit victim)
        {
            Vector2 slamCenter = AirComboTargetXY;
            int victimId = victim.Id;
            byte savedZone = StartZone;
            ushort savedComp = StartComponent;

            if (AirComboTargetId >= 0)
                SetAirComboTargetCooldown(AirComboTargetId, HeiTalents.SkyReaperTargetCooldown);

            RemoveAirComboModifier(sim, caster, victim);

            State = HeiGrappleState.Idle;
            ResetTransientFields();

            SettleUnitToWalkable(sim, victim, slamCenter, savedZone, savedComp);
            SettleUnitToWalkable(sim, caster, caster.Position, savedZone, savedComp);
            CurZ = GroundAt(sim, caster.Position);

            ApplyGroundSlam(sim, caster, slamCenter, baseCombatLevel: 2, primaryVictimId: victimId,
                primaryVictimAgiMult: HeiTalents.SkyReaperSlamVictimAgiMult,
                splashAgiMultOverride: HeiTalents.SkyReaperSlamVictimAgiMult);

            int abIdx = caster.abilities.IndexOf(this);
            if (abIdx >= 0)
                sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, abIdx, position: slamCenter, secondaryId: CueSlamLand);

            caster.LockRemaining = MathF.Max(caster.LockRemaining, 0.10f);
        }

        void AbortAirCombo(Simulation sim, Unit caster, bool toGlide, bool toDive = false)
        {
            if (!IsAirComboActive && AirComboTargetId < 0) return;

            int victimId = AirComboTargetId;
            if (victimId >= 0)
                SetAirComboTargetCooldown(victimId, HeiTalents.SkyReaperTargetCooldown);
            byte savedZone = StartZone;
            ushort savedComp = StartComponent;
            Vector2 carryDir = SafeAirComboDir(caster);

            if (victimId >= 0 && sim?.GetUnit(victimId) is Unit victim)
            {
                RemoveAirComboModifier(sim, caster, victim);
                if (victim.IsAlive)
                    SettleUnitToWalkable(sim, victim, victim.Position, savedZone, savedComp);
            }

            AirComboTargetId = -1;
            AirComboTargetXY = default;
            AirComboTargetZ = 0f;
            AirComboStartZ = 0f;
            AirComboSlashesDone = 0;
            AirComboSlashTimer = 0f;

            float curHeight = caster != null ? MathF.Max(0f, CurZ - GroundAt(sim, caster.Position)) : 0f;
            if (toDive && caster != null && caster.IsAlive && curHeight > 25f)
            {
                State = HeiGrappleState.Diving;
                PhaseTime = 0f;
                WireTension = 0f;
                VelXY = Vector2.Zero;
                VelZ = MathF.Min(VelZ, FastDropInitialVelZ);
                return;
            }
            if (toGlide && caster != null && caster.IsAlive && curHeight > 25f)
            {
                State = HeiGrappleState.Gliding;
                VelXY = carryDir * 520f;
                VelZ = 120f;
                PhaseTime = 0f;
                WireTension = 0f;
                return;
            }

            State = HeiGrappleState.Idle;
            ResetTransientFields();
            if (caster != null && caster.IsAlive)
            {
                SettleUnitToWalkable(sim, caster, caster.Position, savedZone, savedComp);
                CurZ = GroundAt(sim, caster.Position);
            }
            else
            {
                CurZ = 0f;
            }
        }

        internal bool CanStartDaggerVolleyDive(Simulation sim, Unit caster) =>
            sim != null && caster != null && caster.IsAlive && !caster.IsDisarmed && !Simulation.IsEffectivelyStunned(caster)
            && HeiTalents.HasAirVolley(caster) && IsAirborne && !isGroundPull
            && !IsAirComboActive && !TowSpinActive && !DaggerDiveActive && !AirTDropActive && DaggerDiveCount <= 0
            && HeiDaggerNetwork.Of(caster) is HeiDaggerNetwork net && (sim.Wtf || net.Charges > 0);

        internal bool CanStartAirTDrop(Unit caster) =>
            caster != null && caster.IsAlive && !Simulation.IsEffectivelyStunned(caster)
            && HeiTalents.HasAirVolley(caster) && IsAirborne && !isGroundPull
            && State != HeiGrappleState.StunFall
            && !IsAirComboActive && !TowSpinActive && !DaggerDiveActive && !AirTDropActive;

        internal bool TryStartAirTDrop(Simulation sim, Unit caster)
        {
            if (sim == null || !CanStartAirTDrop(caster))
                return false;

            ReleaseTow(sim, caster, launchBallistic: true);
            AnchorUnitId = -1;
            WireTension = 0f;
            hasGlideSteer = false;
            hasPostLandMove = false;
            stopTapRemaining = 0f;
            AirTDropActive = true;
            AirTDropWindupRemaining = HeiTalents.AirTDropWindupDuration;
            State = HeiGrappleState.Diving;
            PhaseTime = 0f;

            // Brief dramatic mid-air cock-back & electric palm charge before slamming down!
            float spd = VelXY.Length();
            if (spd > 1e-3f)
                VelXY = (VelXY / spd) * MathF.Min(spd * 0.25f, FastDropMaxHorizSpeed * 0.70f);
            VelZ = Math.Clamp(VelZ * 0.25f + 160f, 60f, 220f);

            var airDrop = HeiTAirDrop.Of(caster);
            int dropIdx = airDrop != null ? caster.abilities.IndexOf(airDrop) : -1;
            if (dropIdx >= 0)
                sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, dropIdx, position: caster.Position, secondaryId: HeiTAirDrop.CueDropStart);
            return true;
        }

        internal bool TryStartDaggerVolleyDive(Simulation sim, Unit caster, Vector2 targetPoint)
        {
            if (!CanStartDaggerVolleyDive(sim, caster) || !Simulation.IsFinite(targetPoint))
                return false;
            if (!(HeiDaggerNetwork.Of(caster) is HeiDaggerNetwork net))
                return false;

            int count = sim.Wtf ? net.EffectiveMaxCharges(caster) : net.Charges;
            if (count <= 0)
                return false;

            float maxRange = net.EffectiveRange(caster);
            Vector2 clamped = targetPoint;
            if (Simulation.TryDirection(caster.Position, targetPoint, out var aimDir, out double aimDist) && aimDist > maxRange)
                clamped = caster.Position + aimDir * maxRange;

            Vector2 center = ClampInsideZone(sim, caster.Position, clamped);
            if (sim.Nav != null && sim.Nav.IsLoaded && !sim.Nav.IsWalkablePoint(center.X, center.Y))
                center = sim.Nav.NearestFreeInComponent(center, StartComponent, ResolveZone(sim, caster.Position));

            var baseDir = Simulation.SafeDirection(caster.Position, center, caster.Facing, out _);
            float baseAngle = MathF.Atan2(baseDir.Y, baseDir.X);

            ReleaseTow(sim, caster, launchBallistic: true);
            AnchorUnitId = -1;
            WireTension = 0f;
            hasGlideSteer = false;
            hasPostLandMove = false;
            stopTapRemaining = 0f;
            State = HeiGrappleState.Gliding;
            PhaseTime = 0f;
            VelXY *= 0.22f;
            VelZ = Math.Clamp(VelZ * 0.25f + 95f, 45f, 180f);

            Simulation.Face(caster, baseDir, instant: true);
            DaggerDiveCount = count;
            DaggerVolleyThrown = 0;
            DaggerVolleyNextIn = 0f;
            DaggerVolleyBaseAngle = baseAngle;
            DaggerDiveCenter = center;
            DaggerDiveWaitRemaining = HeiTalents.DaggerVolleyWaitDuration;

            int idx = caster.abilities.IndexOf(this);
            if (idx >= 0)
                sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, idx, position: center, secondaryId: CueDaggerVolley);

            if (!net.LaunchAirVolleyDagger(sim, caster, center, 0, count, baseAngle))
            {
                ClearDaggerDiveFields();
                return false;
            }
            DaggerVolleyThrown = 1;
            DaggerVolleyNextIn = HeiTalents.DaggerVolleyThrowInterval;
            return true;
        }

        bool StepDaggerDiveWait(Simulation sim, Unit caster, float dt)
        {
            if (!DaggerDiveActive) return false;

            VelXY *= MathF.Exp(-5.5f * dt);
            VelZ = MathF.Max(HeiTalents.DaggerVolleyMaxFallSpeed, VelZ - GlideGravity * HeiTalents.DaggerVolleyGravityScale * dt);
            if (VelXY.LengthSquared() > 1f)
                caster.Position = ClampInsideZone(sim, caster.Position, caster.Position + VelXY * dt);
            float gZ = GroundAt(sim, caster.Position);
            CurZ = MathF.Max(gZ + HeiTalents.DaggerVolleyMinHeight, CurZ + VelZ * dt);
            if (Simulation.TryDirection(caster.Position, DaggerDiveCenter, out var toCenter, out _))
                Simulation.Face(caster, toCenter, instant: true);

            if (DaggerVolleyThrown < DaggerDiveCount)
            {
                DaggerVolleyNextIn -= dt;
                var net = HeiDaggerNetwork.Of(caster);
                while (DaggerVolleyThrown < DaggerDiveCount && DaggerVolleyNextIn <= 1e-4f)
                {
                    if (net != null && net.LaunchAirVolleyDagger(sim, caster, DaggerDiveCenter, DaggerVolleyThrown, DaggerDiveCount, DaggerVolleyBaseAngle))
                    {
                        DaggerVolleyThrown++;
                        DaggerVolleyNextIn += HeiTalents.DaggerVolleyThrowInterval;
                    }
                    else
                    {
                        DaggerDiveCount = Math.Max(1, DaggerVolleyThrown);
                        DaggerVolleyNextIn = 0f;
                        break;
                    }
                }
                return true;
            }

            DaggerDiveWaitRemaining = MathF.Max(0f, DaggerDiveWaitRemaining - dt);
            if (DaggerDiveWaitRemaining <= 1e-4f)
            {
                DaggerDiveWaitRemaining = 0f;
                int idx = caster.abilities.IndexOf(this);
                if (idx >= 0)
                    sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, idx, position: caster.Position, secondaryId: CueDaggerBlink);

                caster.Position = DaggerDiveCenter;
                CurZ = GroundAt(sim, DaggerDiveCenter) + HeiTalents.DaggerVolleyTeleportHeight;
                caster.LastTeleportTick = sim.Tick;
                VelXY = Vector2.Zero;
                VelZ = FastDropInitialVelZ * 1.15f;
                State = HeiGrappleState.Diving;
                PhaseTime = 0f;
                hasGlideSteer = false;
                hasPostLandMove = false;
                stopTapRemaining = 0f;

                if (idx >= 0)
                    sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, idx, position: DaggerDiveCenter, secondaryId: CueFastDrop);
            }
            return true;
        }

        void StartFastDrop(Simulation sim, Unit caster)
        {
            State = HeiGrappleState.Diving;
            AnchorUnitId = -1;
            PhaseTime = 0f;
            WireTension = 0f;
            stopTapRemaining = 0f;
            hasGlideSteer = false;
            hasPostLandMove = false;

            float spd = VelXY.Length();
            if (spd > 1e-3f)
                VelXY = (VelXY / spd) * MathF.Min(spd * 0.24f, FastDropMaxHorizSpeed);
            VelZ = MathF.Min(VelZ, FastDropInitialVelZ);

            int idx = caster.abilities.IndexOf(this);
            sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, idx, position: caster.Position, secondaryId: CueFastDrop);
        }

        void StepDiving(Simulation sim, Unit caster, float dt)
        {
            if (AirTDropActive && AirTDropWindupRemaining > 1e-4f)
            {
                AirTDropWindupRemaining = MathF.Max(0f, AirTDropWindupRemaining - dt);
                VelXY *= MathF.Exp(-8.0f * dt);
                VelZ = MathF.Max(-140f, VelZ - GlideGravity * 0.85f * dt);
                Vector2 hoverXY = StepHorizontalMove(sim, caster, caster.Position, caster.Position + VelXY * dt, out bool hoverWall);
                if (hoverWall) VelXY = Vector2.Zero;
                caster.Position = hoverXY;
                float hoverG = GroundAt(sim, hoverXY);
                CurZ = MathF.Max(hoverG + 65f, CurZ + VelZ * dt);
                PhaseTime = 0f;

                if (AirTDropWindupRemaining <= 1e-4f)
                {
                    AirTDropWindupRemaining = 0f;
                    VelXY *= 0.20f;
                    VelZ = FastDropInitialVelZ * 1.45f;
                    var airDrop = HeiTAirDrop.Of(caster);
                    int dropIdx = airDrop != null ? caster.abilities.IndexOf(airDrop) : -1;
                    if (dropIdx >= 0)
                        sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, dropIdx, position: caster.Position, secondaryId: HeiTAirDrop.CueDropPlunge);
                }
                return;
            }

            float grav = AirTDropActive ? FastDropGravity * 1.35f : FastDropGravity;
            float maxFall = AirTDropActive ? FastDropMaxVelZ * 1.25f : FastDropMaxVelZ;
            VelZ = MathF.Max(maxFall, VelZ - grav * dt);
            VelXY *= MathF.Exp(-4.5f * dt);

            Vector2 nextXY = StepHorizontalMove(sim, caster, caster.Position, caster.Position + VelXY * dt, out bool hitWall);
            if (hitWall) VelXY = Vector2.Zero;
            float nextZ = CurZ + VelZ * dt;
            float groundZ = GroundAt(sim, nextXY);

            bool walkable = sim.Nav == null || !sim.Nav.IsLoaded || sim.Nav.IsWalkablePoint(nextXY.X, nextXY.Y);
            if (!walkable && nextZ <= groundZ + 90f)
            {
                byte zone = ResolveZone(sim, caster.Position);
                var safe = sim.Nav.NearestFreeInComponent(nextXY, StartComponent, zone);
                if (Simulation.TryDirection(nextXY, safe, out var pushDir, out double pushDist))
                {
                    float slide = MathF.Min((float)pushDist, MathF.Max(900f, VelXY.Length()) * dt);
                    nextXY += pushDir * slide;
                    groundZ = GroundAt(sim, nextXY);
                    walkable = sim.Nav.IsWalkablePoint(nextXY.X, nextXY.Y);
                }
            }

            caster.Position = nextXY;
            CurZ = MathF.Max(groundZ, nextZ);
            if (IsTowing)
                StepTow(sim, caster, dt);
            else
                TryStartTow(sim, caster);

            if (!TowSpinActive && ((CurZ <= groundZ + 4f && walkable) || PhaseTime >= MaxDiveDuration))
                LandFromFastDrop(sim, caster);
        }

        void LandFromFastDrop(Simulation sim, Unit caster)
        {
            ReleaseTow(sim, caster, launchBallistic: true, clearQTether: false);
            byte savedZone = StartZone;
            ushort savedComp = StartComponent;
            SettleUnitToWalkable(sim, caster, caster.Position, savedZone, savedComp);
            CurZ = GroundAt(sim, caster.Position);
            VelXY = Vector2.Zero;
            VelZ = 0f;
            WireTension = 0f;
            PhaseTime = 0f;
            stopTapRemaining = 0f;
            hasGlideSteer = false;
            AnchorUnitId = -1;
            AirComboUsedThisFlight = false;
            if (hasPostLandMove)
            {
                caster.MoveTarget = postLandMovePoint;
                hasPostLandMove = false;
            }
            State = HeiGrappleState.Idle;

            int diveDaggers = DaggerDiveCount;
            bool wasAirTDrop = AirTDropActive;
            AirTDropActive = false;
            AirTDropWindupRemaining = 0f;
            ClearDaggerDiveFields();
            int idx = caster.abilities.IndexOf(this);
            if (wasAirTDrop)
            {
                if (HeiTalents.AirTDropLandLock > 0f)
                    caster.LockRemaining = MathF.Max(caster.LockRemaining, HeiTalents.AirTDropLandLock);
                HeiTAirDrop.Of(caster)?.OnAirDropLanded(sim, caster, caster.Position);
            }
            else if (diveDaggers > 0)
            {
                if (idx >= 0)
                    sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, idx, position: caster.Position, secondaryId: CueElectricSlamLand);
                ApplyGroundSlam(sim, caster, caster.Position, HeiTalents.DaggerVolleySlamCombatLevel,
                    primaryVictimId: -1, primaryVictimAgiMult: 0f,
                    radiusBonus: HeiTalents.DaggerVolleySlamRadiusBonus,
                    bonusSplashAgiMult: diveDaggers * HeiTalents.DaggerVolleySlamBonusAgiMultPerDagger,
                    splashAgiMultOverride: HeiTalents.DaggerVolleySlamBaseAgiMult);
            }
            else
            {
                if (idx >= 0)
                    sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, idx, position: caster.Position, secondaryId: CueSlamLand);
                ApplyGroundSlam(sim, caster, caster.Position, SlamCombatLevel, primaryVictimId: -1, primaryVictimAgiMult: 0f);
            }
        }

        void ApplyGroundSlam(Simulation sim, Unit caster, Vector2 center, int baseCombatLevel,
            int primaryVictimId, float primaryVictimAgiMult, float radiusBonus = 0f, float bonusSplashAgiMult = 0f,
            float splashAgiMultOverride = -1f)
        {
            float effRadius = SlamRadius + radiusBonus;
            if (sim == null || caster == null || !caster.IsAlive || effRadius <= 1f) return;
            float rSq = effRadius * effRadius;
            int level = Simulation.BoostCombatLevel(caster, baseCombatLevel, out int clampDelta);
            float baseSplashRaw = splashAgiMultOverride >= 0f
                ? caster.Agility * splashAgiMultOverride
                : RawSlamDamage(caster);
            float splashRawDmg = baseSplashRaw + caster.Agility * bonusSplashAgiMult;
            float victimRawDmg = caster.Agility * primaryVictimAgiMult;
            var fallbackDir = Simulation.SafeForward(caster);

            var all = sim.Units;
            for (int i = 0; i < all.Count; i++)
            {
                var u = all[i];
                if (u == null || u == caster || !u.IsAlive || u.Kind == UnitKind.Ward)
                    continue;
                bool isVictim = primaryVictimId >= 0 && u.Id == primaryVictimId;
                if (!isVictim && Vector2.DistanceSquared(center, u.Position) > rSq)
                    continue;
                if (!sim.CanHitEnemy(caster, u, isDirect: isVictim))
                    continue;

                float rawDmg = isVictim ? victimRawDmg : splashRawDmg;
                if (!isVictim)
                {
                    var hitDir = Simulation.SafeDirection(center, u.Position, fallbackDir, out _);
                    float estDmg = sim.EstimateHitDamage(caster, u, rawDmg, magical: true);
                    var def = sim.ResolveDefense(u, level, hitDir, center,
                        canParry: false, out _, isProjectile: false, blockedDamage: estDmg,
                        attackerAbility: this, attacker: caster, attackLevelClampDelta: clampDelta, isUnitTargeted: false);
                    if (def == DefenseResult.Blocked || def == DefenseResult.Parried)
                        continue;
                }

                if (sim.IsAuthority)
                {
                    float dealt = 0f;
                    if (rawDmg > 0f)
                    {
                        var prevSource = sim.activeDamageSource;
                        sim.activeDamageSource = DamageSourceKind.Ability;
                        strikeLevel = level;
                        try { dealt = sim.ApplyMagicalDamage(caster, u, rawDmg, isDirect: isVictim); }
                        finally { sim.activeDamageSource = prevSource; strikeLevel = 0; }
                    }
                    if (!sim.WasHitCountered(caster, u, dealt) && u.IsAlive && u.IsTargetable && SlamStunDuration > 0f)
                        sim.ApplyModifier<StunModifier>(u, caster, SlamStunDuration, isDirect: isVictim);
                }
            }
        }

        bool TryGetAirComboVictim(Simulation sim, out Unit victim)
        {
            victim = AirComboTargetId >= 0 ? sim?.GetUnit(AirComboTargetId) : null;
            return victim != null && victim.IsAlive && !victim.IsHiddenFromMap;
        }

        Vector2 SafeAirComboDir(Unit caster)
        {
            if (AirComboCarryDir.LengthSquared() > 1e-4f)
                return Vector2.Normalize(AirComboCarryDir);
            return caster != null ? Simulation.SafeForward(caster) : Vector2.UnitX;
        }

        Vector2 ClampAirComboXY(Simulation sim, Vector2 from, Vector2 desired)
        {
            desired = ClampInsideZone(sim, from, desired);
            var nav = sim?.Nav;
            if (nav == null || !nav.IsLoaded)
                return desired;

            Vector2 cand = nav.TraceDashSegment(from, desired, out var safe) ? desired : safe;
            if (IsTallBuildingWallCell(nav, cand))
            {
                if (!IsTallBuildingWallCell(nav, from))
                    return from;
                byte zone = ResolveZone(sim, from);
                var nearest = nav.NearestFreeInComponent(cand, StartComponent, zone);
                if (!IsTallBuildingWallCell(nav, nearest) && Vector2.DistanceSquared(from, nearest) <= 180f * 180f)
                    return nearest;
                return from;
            }
            return cand;
        }

        static void RemoveAirComboModifier(Simulation sim, Unit caster, Unit victim)
        {
            if (sim == null || !sim.IsAuthority || victim == null) return;
            for (int i = victim.modifiers.Count - 1; i >= 0; i--)
            {
                if (victim.modifiers[i] is HeiAirComboModifier m
                    && (caster == null || m.Caster == caster || m.CasterId == caster.Id))
                    victim.modifiers.RemoveAt(i);
            }
        }

        void SettleUnitToWalkable(Simulation sim, Unit unit, Vector2 desired, byte zoneHint, ushort compHint)
        {
            if (sim == null || unit == null || !unit.IsAlive) return;
            if (sim.Nav != null && sim.Nav.IsLoaded)
            {
                byte zone = zoneHint != MapNavGrid.ZoneOutside ? zoneHint : ResolveZone(sim, desired);
                unit.Position = sim.FindClearSpace(unit, sim.Nav.SettleDashPosition(desired, desired, zone, compHint));
            }
            else
            {
                unit.Position = sim.FindClearSpace(unit, desired);
            }
        }

        void StepGliding(Simulation sim, Unit caster, float dt)
        {
            if (TowSpinActive)
            {
                // Cinematic mid-air hang-time & smooth hover brake while whirling a towed enemy/prop around Hei.
                VelZ -= GlideGravity * 0.35f * dt;
                VelXY *= MathF.Exp(-2.8f * dt);
            }
            else
            {
                VelZ -= GlideGravity * dt;
                VelXY *= MathF.Exp(-0.36f * dt);
            }

            // Responsive aerodynamic RMB air-steering: smoothly curves flight heading toward mouse click while preserving speed!
            if (hasGlideSteer)
            {
                if (!Simulation.TryDirection(caster.Position, glideSteerPoint, out var steerDir, out double steerDist) || steerDist <= 45.0)
                {
                    hasGlideSteer = false;
                }
                else
                {
                    float speed = VelXY.Length();
                    if (speed > 40f)
                    {
                        Vector2 curDir = VelXY / speed;
                        Vector2 turned = RotateDirectionToward(curDir, steerDir, GlideTurnRateRad * dt);
                        VelXY = turned * speed;
                    }
                    else
                    {
                        VelXY = steerDir * MathF.Max(speed, caster.CurrentMoveSpeed);
                    }
                }
            }

            Vector2 nextXY = StepHorizontalMove(sim, caster, caster.Position, caster.Position + VelXY * dt, out bool hitWall);
            if (hitWall) VelXY = Vector2.Zero;
            float nextZ = CurZ + VelZ * dt;
            float groundZ = GroundAt(sim, nextXY);
            if (TowSpinActive && nextZ < groundZ + 115f)
            {
                nextZ = groundZ + 115f;
                if (VelZ < 0f) VelZ = 0f;
            }

            bool walkable = sim.Nav == null || !sim.Nav.IsLoaded || sim.Nav.IsWalkablePoint(nextXY.X, nextXY.Y);
            // Glide freely over/through buildings while airborne; only settle smoothly onto walkable street near touchdown.
            if (!walkable && nextZ <= groundZ + 65f)
            {
                byte zone = ResolveZone(sim, caster.Position);
                var safe = sim.Nav.NearestFreeInComponent(nextXY, StartComponent, zone);
                if (Simulation.TryDirection(nextXY, safe, out var pushDir, out double pushDist))
                {
                    float speed = MathF.Max(VelXY.Length(), 680f);
                    float slide = MathF.Min((float)pushDist, speed * dt);
                    nextXY += pushDir * slide;
                    VelXY = Vector2.Normalize(VelXY * 0.45f + pushDir * speed * 0.55f) * (speed * 0.90f);
                    nextZ = MathF.Max(nextZ, GroundAt(sim, nextXY) + 20f);
                    walkable = sim.Nav.IsWalkablePoint(nextXY.X, nextXY.Y);
                }
            }

            caster.Position = nextXY;
            CurZ = nextZ;
            if (VelXY.LengthSquared() > 25f)
                Simulation.Face(caster, Vector2.Normalize(VelXY), instant: true);
            if (TryTriggerAirComboGrab(sim, caster))
                return;
            if (IsTowing)
                StepTow(sim, caster, dt);
            else
                TryStartTow(sim, caster);

            groundZ = GroundAt(sim, caster.Position);
            if (!TowSpinActive && ((CurZ <= groundZ + 4f && VelZ <= 0f && walkable) || PhaseTime >= MaxGlideDuration))
                LandWithInertia(sim, caster);
        }

        void LandWithInertia(Simulation sim, Unit caster)
        {
            ReleaseTow(sim, caster, launchBallistic: true, clearQTether: false);
            if (sim.Nav != null && sim.Nav.IsLoaded)
            {
                byte zone = StartZone != MapNavGrid.ZoneOutside ? StartZone : ResolveZone(sim, caster.Position);
                caster.Position = sim.FindClearSpace(caster, sim.Nav.SettleDashPosition(caster.Position, caster.Position, zone, StartComponent));
            }
            CurZ = GroundAt(sim, caster.Position);
            VelZ = 0f;
            WireTension = 0f;
            PhaseTime = 0f;
            stopTapRemaining = 0f;
            hasGlideSteer = false;
            AnchorUnitId = -1;
            isGroundPull = false;
            AirComboUsedThisFlight = false;
            ClearDaggerDiveFields();

            if (hasPostLandMove)
            {
                caster.MoveTarget = postLandMovePoint;
                hasPostLandMove = false;
            }

            // Preserve 88% of touchdown horizontal speed as smooth grounded landing inertia.
            VelXY *= 0.88f;
            State = VelXY.LengthSquared() > 75f * 75f ? HeiGrappleState.Sliding : HeiGrappleState.Idle;
            if (State == HeiGrappleState.Idle) VelXY = Vector2.Zero;

            int idx = caster.abilities.IndexOf(this);
            sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, idx, position: caster.Position, secondaryId: CueLand);
        }

        void StepSliding(Simulation sim, Unit caster, float dt)
        {
            if (caster.Dash != null)
            {
                State = HeiGrappleState.Idle;
                VelXY = Vector2.Zero;
                return;
            }

            float drag = caster.Casting != null ? SlideDrag * 2.5f : SlideDrag;
            VelXY *= MathF.Exp(-drag * dt);
            float speed = VelXY.Length();

            if (caster.MoveTarget is Vector2 goal
                && Simulation.TryDirection(caster.Position, goal, out var moveDir, out _))
            {
                Vector2 targetVel = moveDir * speed;
                VelXY = Vector2.Lerp(VelXY, targetVel, MathF.Min(1f, 6.0f * dt));
                speed = VelXY.Length();
                float excess = speed - caster.CurrentMoveSpeed;
                if (excess <= 24f || PhaseTime >= MaxSlideDuration)
                {
                    State = HeiGrappleState.Idle;
                    VelXY = Vector2.Zero;
                    CurZ = GroundAt(sim, caster.Position);
                    return;
                }
                Vector2 excessDelta = (VelXY / speed) * (excess * dt);
                caster.Position = SlideGroundPosition(sim, caster.Position, excessDelta);
                CurZ = GroundAt(sim, caster.Position);
                return;
            }

            if (speed <= 45f || PhaseTime >= MaxSlideDuration)
            {
                State = HeiGrappleState.Idle;
                VelXY = Vector2.Zero;
                CurZ = GroundAt(sim, caster.Position);
                return;
            }

            Vector2 prevPos = caster.Position;
            caster.Position = SlideGroundPosition(sim, caster.Position, VelXY * dt);
            CurZ = GroundAt(sim, caster.Position);

            if (Vector2.DistanceSquared(prevPos, caster.Position) < 1f)
            {
                State = HeiGrappleState.Idle;
                VelXY = Vector2.Zero;
                return;
            }
            if (caster.Casting == null && VelXY.LengthSquared() > 25f)
                Simulation.Face(caster, Vector2.Normalize(VelXY), instant: true);
        }

        void ClearDaggerDiveFields()
        {
            DaggerDiveCount = 0;
            DaggerDiveWaitRemaining = 0f;
            DaggerDiveCenter = default;
            DaggerVolleyThrown = 0;
            DaggerVolleyNextIn = 0f;
            DaggerVolleyBaseAngle = 0f;
        }

        void ResetAirComboFields()
        {
            AirComboTargetId = -1;
            AirComboTargetXY = default;
            AirComboTargetZ = 0f;
            AirComboCarryDir = default;
            AirComboStartZ = 0f;
            AirComboSlashesDone = 0;
            AirComboSlashTimer = 0f;
            AirComboUsedThisFlight = false;
            ClearDaggerDiveFields();
        }
    }
}
