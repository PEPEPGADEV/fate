using System;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    public enum HeraclesStage : byte
    {
        None,
        Appear,
        Roar,
        Charge,
        GrabDrag,
        FollowupSlam,
        StrikeWindup,
        Linger,
    }

    /// <summary>
    /// Ilyasviel F: Ilyasviel's Blessing (player_support_ilyasviel_master_ability) — usable while hero is stunned;
    /// grants 15 s / 25 s (upgraded) +10%/20% damage, +25%/35% resource gain, and upgraded +1 Combat LVL (up to 5) + strong dispel.
    /// </summary>
    public sealed class IlyasvielBlessing : MasterCastAbility
    {
        public const string Name = "player_support_ilyasviel_master_ability";
        public const float BaseBuffDuration = 15f;
        public const float UpgradedBuffDuration = 25f;

        public float Duration { get; set; } = BaseBuffDuration;
        public float UpgradedDuration { get; set; } = UpgradedBuffDuration;
        public float BonusDamagePct { get; set; }
        public float UpgradedBonusDamagePct { get; set; }
        public float GainPct { get; set; }
        public float UpgradedGainPct { get; set; }

        public bool CastFxActive { get; private set; }
        public int CastStartEvent { get; private set; }
        public int CompleteEvent { get; private set; }

        public static IlyasvielBlessing FromData()
        {
            var values = Kv1.Block(HeroData.Ability(Name), "AbilityValues");
            return new IlyasvielBlessing
            {
                CastTime = HeroData.Value(Name, "custom_cast_time"),
                Cooldown = HeroData.Value(Name, "custom_cooldown"),
                Duration = Kv1.Float(values, "duration", BaseBuffDuration),
                UpgradedDuration = Kv1.Float(values, "upgraded_duration", UpgradedBuffDuration),
                BonusDamagePct = HeroData.Value(Name, "bonus_damage_pct"),
                UpgradedBonusDamagePct = HeroData.Value(Name, "upgraded_bonus_damage_pct"),
                GainPct = HeroData.Value(Name, "gain_pct"),
                UpgradedGainPct = HeroData.Value(Name, "upgraded_gain_pct"),
            };
        }

        public static IlyasvielBlessing Of(Unit master)
        {
            if (master != null)
                for (int i = 0; i < master.Abilities.Count; i++)
                    if (master.Abilities[i] is IlyasvielBlessing b) return b;
            return null;
        }

        protected internal override void OnCastStart(Simulation sim, Unit caster)
        {
            base.OnCastStart(sim, caster);
            var hero = sim.GetMasterTargetHero(caster);
            if (hero == null || !hero.IsAlive) return;
            var facing = MasterCore.SafeForward(hero);
            MasterCore.Manifest(sim, caster, CastTime, hero.Position - facing * 200f);
            Simulation.Face(caster, facing, instant: true);
            caster.MasterCastFacingLocked = true;
            CastFxActive = true;
            CastStartEvent++;
        }

        protected internal override void OnCastInterrupted(Simulation sim, Unit caster)
        {
            CastFxActive = false;
            if (caster != null) caster.MasterCastFacingLocked = false;
            base.OnCastInterrupted(sim, caster);
        }

        internal override void CancelActive(Simulation sim, Unit caster)
        {
            CastFxActive = false;
            if (caster != null) caster.MasterCastFacingLocked = false;
        }

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            caster.MasterCastFacingLocked = false;
            StartMasterCooldown(sim, caster, CastTime);
            CastFxActive = false;
            var hero = sim.GetMasterTargetHero(caster);
            if (hero == null || !hero.IsAlive) return;

            bool upgraded = caster.MasterUpgraded;
            if (upgraded) sim.Dispel(hero, strong: true, buffs: false, debuffs: true);

            float duration = upgraded ? UpgradedDuration : Duration;
            var mod = sim.ApplyModifier<IlyasvielBlessingModifier>(hero, caster, duration, bypassInvulnerability: true);
            if (mod != null)
            {
                mod.DamagePct = upgraded ? UpgradedBonusDamagePct : BonusDamagePct;
                mod.GainPct = upgraded ? UpgradedGainPct : GainPct;
                mod.TotalDuration = duration;
                mod.LevelBonus = upgraded ? 1 : 0;
            }
            CompleteEvent++;
        }

        internal override bool HasSnapshotState => CastFxActive || CastStartEvent != 0 || CompleteEvent != 0;
        internal override void WriteState(BinaryWriter w)
        {
            w.Write(CastFxActive);
            w.Write(CastStartEvent);
            w.Write(CompleteEvent);
        }
        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            CastFxActive = r.ReadBoolean();
            CastStartEvent = r.ReadInt32();
            CompleteEvent = r.ReadInt32();
            if (CastStartEvent < 0 || CompleteEvent < 0 || CompleteEvent > CastStartEvent)
                throw new InvalidDataException("Bad Ilyasviel blessing state.");
        }
        internal override void ResetSnapshotState()
        {
            CastFxActive = false;
            CastStartEvent = CompleteEvent = 0;
        }
    }

    /// <summary>
    /// Ilyasviel Upgraded R: Heracles' Charge (player_support_ilyasviel_upgraded_q) — spawns invulnerable Heracles
    /// (0.75 s fire appear -> 1.0 s 10-pulse roar -> LVL 3 grab charge -> on grab, 0.50 s WC3 E drag -> E-W charged slam;
    /// on miss, WC3 R ground slam: 0.40 s windup + 0.40 s hitstop).
    /// </summary>
    public sealed class HeraclesCharge : MasterAbilityBase
    {
        public const string Name = "player_support_ilyasviel_upgraded_q";
        public const float RoarTime = 1.0f;
        public const float RoarAnimRate = 0.9f;
        // Plain (no-grab) ground slam matches WC3 Heracles R (Trig_YR_R_Duang):
        // spell_three @ 1.45x -> 0.40 s impact (+130 ahead) -> 0.10x hitstop until 0.80 s.
        public const float StrikeAnimRate = 1.45f;
        public const float PlainStrikeDelay = 0.40f;
        public const float HeraclesLinger = 0.80f;
        public const float IlyaSummonLinger = 1.2f;
        public const float HitOffset = 130f;

        // WC3 E drag (Trig_YR_E_Duang, 0.50 s) -> E-W charged slam (Trig_YR_W2_Duang).
        // Carry offset matches FollowupSnapDistance (185u) and berserker_car's forward reach (~1.48m)
        // so Heracles holds the victim cleanly in front without torso overlap or a transition teleport.
        public const float GrabCarryOffset = 185f;
        public const float ChargeForwardRadius = GrabCarryOffset - Simulation.HullRadius;
        public const float GrabDragMoveDuration = 0.50f;
        public const float GrabDragDuration = GrabDragMoveDuration;
        public const float GrabInitialStun = 1.00f;
        public const float GrabHitstopRate = 0.10f;
        public const float FollowupSnapDistance = 185f;
        public const float FollowupRealignTolerance = 25f;
        public const float FollowupMaxRealignRange = 600f;
        public const float FollowupEntryStun = 1.50f;
        public const float FollowupRingTime = 0.26f;
        public const float FollowupFreezeStart = 0.56f;
        public const float FollowupFreezeEnd = 0.76f;
        public const float FollowupFreezeRate = 0.01f;
        public const float FollowupSlamTime = 0.80f;
        public const float FollowupDuration = 1.40f;
        public const float SlamForwardOffset = 70f;

        public int CombatLevel { get; set; } = 3;
        public float HoldTime { get; set; }
        public float Speed { get; set; }
        public float MaxDistance { get; set; }
        public float AoeRadius { get; set; }
        public float StrMultiplier { get; set; }
        public float PulseStrMultiplier { get; set; }
        public float GrabBonusStrMultiplier { get; set; }
        public float GrabStunDuration { get; set; }
        public int PulseCount { get; set; }
        public float PulseRadius { get; set; }
        public float PulsePushDistance { get; set; }

        public HeraclesStage Stage { get; private set; }
        public float StageElapsed { get; private set; }
        public float StageRemaining { get; private set; }
        public float LingerRemaining { get; private set; }
        public float PulseTimer { get; private set; }
        public int PulsesDone { get; private set; }
        public bool StageSlamDone { get; private set; }
        public int HeraclesUnitId { get; private set; } = -1;
        public int GrabbedUnitId { get; private set; } = -1;
        public bool GrabOwned { get; private set; }
        public bool Carried { get; private set; }
        public Vector2 ChargeOrigin { get; private set; }
        public Vector2 ChargeDirection { get; private set; } = Vector2.UnitX;
        public float ChargeDistance { get; private set; }
        public Vector2 EndCenter { get; private set; }
        public Vector2 EndFacing { get; private set; } = Vector2.UnitX;
        public Vector2 HitPosition { get; private set; }
        public int SummonEvent { get; private set; }
        public int RoarEvent { get; private set; }
        public int ChargeEvent { get; private set; }
        public int GrabEvent { get; private set; }
        public int FollowupStartEvent { get; private set; }
        public int SlamEvent { get; private set; }

        public override bool RequiresHeroUnstunned => true;
        public override bool BypassesMasterBusy => true;
        public override bool AimOnHudClick => true;
        public override bool CenterRangeOnOwnerHero => true;
        public override int BaseCombatLevel => CombatLevel;
        public override DamageKind DamageKind => DamageKind.Magical;
        public override float RangeHint => MaxDistance;
        internal override bool IsHiddenSlot(Unit caster) => caster != null && !caster.MasterUpgraded;

        public static HeraclesCharge FromData()
        {
            var kv = HeroData.Ability(Name);
            return new HeraclesCharge
            {
                CombatLevel = (int)Kv1.Float(kv, "CombatLevel", 3f),
                BaseManaCost = (int)Kv1.Float(kv, "AbilityManaCost", 1f),
                Cooldown = HeroData.Value(Name, "custom_cooldown"),
                HoldTime = HeroData.Value(Name, "hold_time"),
                Speed = HeroData.Value(Name, "speed"),
                MaxDistance = HeroData.Value(Name, "distance"),
                AoeRadius = HeroData.Value(Name, "aoe_radius"),
                StrMultiplier = HeroData.Value(Name, "str_multiplier"),
                PulseStrMultiplier = HeroData.Value(Name, "pulse_str_multiplier"),
                GrabBonusStrMultiplier = HeroData.Value(Name, "grab_bonus_str_multiplier"),
                GrabStunDuration = HeroData.Value(Name, "grab_stun_duration"),
                PulseCount = (int)HeroData.Value(Name, "pulse_count"),
                PulseRadius = HeroData.Value(Name, "pulse_radius"),
                PulsePushDistance = HeroData.Value(Name, "pulse_push_distance"),
            };
        }

        public static HeraclesCharge Of(Unit master)
        {
            if (master != null)
                for (int i = 0; i < master.Abilities.Count; i++)
                    if (master.Abilities[i] is HeraclesCharge h) return h;
            return null;
        }

        protected override bool ExtraCanCast(Simulation sim, Unit caster, Unit hero) =>
            caster.MasterUpgraded && Stage == HeraclesStage.None;

        internal override void OnUnitDisplaced(Simulation sim, Unit owner, Unit unit, Ability source)
        {
            if (GrabOwned && unit.Id == GrabbedUnitId) GrabOwned = false;
        }

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            var hero = sim.GetMasterTargetHero(caster);
            if (hero == null || !hero.IsAlive) return;

            StartMasterCooldown(sim, caster);
            var facing = MasterCore.SafeDirection(hero.Position, target.Point, MasterCore.SafeForward(hero));
            if (MasterCore.Activate(sim, caster, HoldTime + IlyaSummonLinger, hero.Position - facing * 200f))
                Simulation.Face(caster, facing, instant: true);
            else if (caster.MasterState == MasterState.Active && caster.Casting == null)
                MasterCoreAbility.Of(caster)?.ExtendReturnTimer(HoldTime + IlyaSummonLinger);

            caster.LockRemaining = Math.Max(caster.LockRemaining, HoldTime + IlyaSummonLinger);
            var rawOrigin = caster.MasterState == MasterState.Active ? caster.Position + facing * 100f : hero.Position;
            var origin = sim.ClampBlink(hero.Position, rawOrigin);
            var dir = MasterCore.SafeDirection(origin, target.Point, facing);
            float dist = Math.Clamp(Vector2.Distance(origin, target.Point), 1f, MaxDistance);

            var heracles = sim.SpawnOrReuseCompanion(caster, UnitKind.Summon, Loadouts.HeraclesSummon, 1000f, 0f);
            if (heracles == null) return;
            HeraclesUnitId = heracles.Id;
            MasterCore.SnapUnit(sim, heracles, origin);
            Simulation.Face(heracles, dir, instant: true);

            ChargeOrigin = origin;
            ChargeDirection = dir;
            ChargeDistance = dist;
            GrabbedUnitId = -1;
            GrabOwned = false;
            Carried = false;
            StageSlamDone = false;
            PulsesDone = 0;
            PulseTimer = 0f;
            LingerRemaining = 0f;
            Stage = HeraclesStage.Appear;
            StageElapsed = 0f;
            StageRemaining = HoldTime;
            SummonEvent++;
        }

        internal override void CancelActive(Simulation sim, Unit caster) => Despawn(sim, sim.GetUnit(HeraclesUnitId));
        internal override void OnOwnerKilled(Simulation sim, Unit caster) => Despawn(sim, sim.GetUnit(HeraclesUnitId));

        internal override void StepAbility(Simulation sim, Unit master, float masterDt, float heroDt)
        {
            if (Stage == HeraclesStage.None) return;
            var heracles = sim.GetUnit(HeraclesUnitId);
            var hero = sim.GetMasterTargetHero(master);
            if (heracles == null || !heracles.IsAlive || hero == null || !hero.IsAlive)
            {
                Despawn(sim, heracles);
                return;
            }
            heracles.BaseTimeScale = master.BaseTimeScale;
            heracles.SetEffectiveTimeScale(master.TimeScale);

            if (Stage == HeraclesStage.Appear)
            {
                StageElapsed += masterDt;
                StageRemaining -= masterDt;
                if (StageRemaining <= 1e-4f)
                {
                    Stage = HeraclesStage.Roar;
                    StageElapsed = 0f;
                    StageRemaining = RoarTime;
                    PulsesDone = 0;
                    PulseTimer = 0f;
                    RoarEvent++;
                    StepRoarPulses(sim, master, hero, heracles, 0f);
                }
                return;
            }

            if (Stage == HeraclesStage.Roar)
            {
                StepRoarPulses(sim, master, hero, heracles, masterDt);
                StageElapsed += masterDt;
                StageRemaining -= masterDt;
                if (StageRemaining <= 1e-4f)
                {
                    Stage = HeraclesStage.Charge;
                    StageElapsed = 0f;
                    StageRemaining = 0f;
                    ChargeEvent++;
                    var dashAbility = heracles.Abilities[0];
                    var chargeDest = MovePassThroughWalls(sim, ChargeOrigin, ChargeOrigin + ChargeDirection * ChargeDistance, settle: false);
                    float dashDist = Vector2.Distance(ChargeOrigin, chargeDest);
                    sim.StartDash(heracles, dashAbility, chargeDest, Speed, new DashParams
                    {
                        Duration = dashDist / Speed + 0.5f,
                        HitRadius = 96f,
                        ForwardRadius = ChargeForwardRadius,
                        CollisionRadius = 96f,
                        Level = CombatLevel,
                        StopOnHit = true,
                        TerrainMode = DashTerrainMode.PassThroughAndSettle,
                    });
                    if (heracles.Dash == null) BeginPostCharge(sim, heracles);
                }
                return;
            }

            if (Stage == HeraclesStage.GrabDrag)
            {
                float prevElapsed = StageElapsed;
                StageElapsed += masterDt;
                StageRemaining = Math.Max(0f, GrabDragDuration - StageElapsed);

                if (prevElapsed < GrabDragMoveDuration - 1e-4f)
                {
                    float moveDt = Math.Min(masterDt, GrabDragMoveDuration - prevElapsed);
                    bool finishingMove = StageElapsed >= GrabDragMoveDuration - 1e-4f;
                    StepGrabDragPair(sim, heracles, Speed * moveDt, finishingMove);
                }

                if (StageElapsed >= GrabDragDuration - 1e-4f)
                {
                    SettleGrabbedVictimIfOwned(sim, heracles);
                    GrabOwned = false;
                    BeginFollowupOrDespawn(sim, hero, heracles);
                }
                return;
            }

            if (Stage == HeraclesStage.FollowupSlam)
            {
                StageElapsed += masterDt;
                StageRemaining = Math.Max(0f, FollowupDuration - StageElapsed);

                if (!StageSlamDone && StageElapsed >= FollowupSlamTime - 1e-4f)
                {
                    StageSlamDone = true;
                    ExecuteFollowupSlam(sim, hero, heracles);
                }

                if (StageElapsed >= FollowupDuration - 1e-4f)
                    Despawn(sim, heracles);
                return;
            }

            if (Stage == HeraclesStage.StrikeWindup)
            {
                StageElapsed += masterDt;
                LingerRemaining = Math.Max(0f, LingerRemaining - masterDt);
                StageRemaining -= masterDt;
                if (StageRemaining <= 1e-4f)
                {
                    ExecutePlainSlam(sim, hero);
                    Stage = HeraclesStage.Linger;
                    StageElapsed = 0f;
                    StageRemaining = 0f;
                }
                if (LingerRemaining <= 1e-4f) Despawn(sim, heracles);
                return;
            }

            if (Stage == HeraclesStage.Linger)
            {
                StageElapsed += masterDt;
                LingerRemaining -= masterDt;
                if (LingerRemaining <= 1e-4f) Despawn(sim, heracles);
            }
        }

        void StepRoarPulses(Simulation sim, Unit master, Unit hero, Unit heracles, float dt)
        {
            if (PulseCount <= 0) return;
            float interval = RoarTime / PulseCount;
            PulseTimer -= dt;
            while (PulsesDone < PulseCount && PulseTimer <= 1e-4f)
            {
                PulsesDone++;
                PulseTimer += interval;
                if (!hero.IsAlive) continue;
                float r2 = PulseRadius * PulseRadius;
                float dmgBase = hero.Strength * PulseStrMultiplier;
                var units = sim.Units;
                for (int i = 0; i < units.Count; i++)
                {
                    var enemy = units[i];
                    if (!sim.CanHitEnemy(hero, enemy, isDirect: false)) continue;
                    var delta = sim.SeenPosition(hero, enemy) - heracles.Position;
                    if (delta.LengthSquared() > r2) continue;
                    var prevSource = sim.activeDamageSource;
                    sim.activeDamageSource = DamageSourceKind.Master;
                    try { sim.ApplyMagicalDamage(hero, enemy, dmgBase); }
                    finally { sim.activeDamageSource = prevSource; }
                    if (enemy.IsAlive && enemy.IsTargetable)
                    {
                        bool stunned = sim.ApplyModifier<StunModifier>(enemy, hero, interval) != null;
                        if (stunned && !ReactionCharmModifier.IsStunGuarded(enemy) && !Simulation.IgnoresActiveStun(enemy))
                            sim.ApplyKnockback(enemy, hero, delta, PulsePushDistance, interval);
                    }
                }
            }
        }

        internal void OnHeraclesDashHit(Simulation sim, Unit heracles, Unit victim)
        {
            if (Stage != HeraclesStage.Charge || Carried) return;
            var master = sim.GetUnit(heracles.OwnerUnitId);
            var hero = sim.GetMasterTargetHero(master);
            if (master == null || hero == null || !hero.IsAlive || victim == null || !sim.CanHitEnemy(hero, victim, isDirect: false)) return;

            Carried = true;
            GrabbedUnitId = victim.Id;
            EndFacing = MasterCore.SafeForward(heracles);
            Simulation.Face(heracles, EndFacing, instant: true);
            bool stunned = !sim.IsAuthority || sim.ApplyModifier<StunModifier>(victim, hero, GrabInitialStun) != null;
            if (stunned && !victim.IsAnchored && !victim.IsProtected && !victim.IsComboProtected && !Simulation.IgnoresActiveStun(victim))
            {
                sim.EndDash(victim, DashEnd.Interrupted);
                sim.DisplaceUnit(victim, this);
                victim.Knockback = null;
                victim.MoveTarget = null;
                GrabOwned = true;
                SyncGrabbedVictimPosition(sim, heracles, settle: false, allowHeraclesBackoff: true);
            }

            Stage = HeraclesStage.GrabDrag;
            StageElapsed = 0f;
            StageRemaining = GrabDragDuration;
            StageSlamDone = false;
            LingerRemaining = 0f;
            GrabEvent++;
            heracles.Dash = null;
        }

        byte ResolveChargeZone(Simulation sim, Vector2 fallbackPos)
        {
            if (sim?.Nav == null || !sim.Nav.IsLoaded) return MapNavGrid.ZoneOutside;
            byte z = sim.Nav.ZoneId(ChargeOrigin.X, ChargeOrigin.Y);
            if (z == MapNavGrid.ZoneOutside) z = sim.Nav.ZoneId(fallbackPos.X, fallbackPos.Y);
            if (z == MapNavGrid.ZoneOutside)
            {
                var free = sim.Nav.NearestFree(fallbackPos, MapNavGrid.ZoneOutside);
                z = sim.Nav.ZoneId(free.X, free.Y);
            }
            return z;
        }

        static bool IsExteriorOrMargin(MapNavGrid nav, Vector2 pt, byte zone)
        {
            if (nav.IsExterior(pt.X, pt.Y, zone)) return true;
            float m = nav.WallMargin;
            return nav.IsExterior(pt.X + m, pt.Y, zone)
                || nav.IsExterior(pt.X - m, pt.Y, zone)
                || nav.IsExterior(pt.X, pt.Y + m, zone)
                || nav.IsExterior(pt.X, pt.Y - m, zone);
        }

        // Passes freely through interior walls/buildings/pillars while still respecting the outer zone border,
        // and settles cleanly onto walkable ground when settle=true.
        Vector2 MovePassThroughWalls(Simulation sim, Vector2 from, Vector2 desired, bool settle)
        {
            var nav = sim.Nav;
            if (nav == null || !nav.IsLoaded) return sim.ClampBlink(from, desired);
            byte zone = ResolveChargeZone(sim, from);
            if (zone == MapNavGrid.ZoneOutside) return sim.ClampBlink(from, desired);

            Vector2 reached = desired;
            var delta = desired - from;
            float dist = delta.Length();
            if (dist > 1e-4f)
            {
                float step = MathF.Max(8f, nav.Cell * 0.25f);
                int steps = Math.Max(1, (int)MathF.Ceiling(dist / step));
                float lastOkT = 0f;
                for (int i = 1; i <= steps; i++)
                {
                    float t = i == steps ? 1f : (float)i / steps;
                    if (IsExteriorOrMargin(nav, from + delta * t, zone))
                    {
                        float lo = lastOkT, hi = t;
                        for (int b = 0; b < 6; b++)
                        {
                            float mid = 0.5f * (lo + hi);
                            if (IsExteriorOrMargin(nav, from + delta * mid, zone)) hi = mid;
                            else lo = mid;
                        }
                        reached = from + delta * lo;
                        break;
                    }
                    lastOkT = t;
                }
            }
            return settle ? sim.SettleOnNav(reached, zone) : reached;
        }

        void StepGrabDragPair(Simulation sim, Unit heracles, float step, bool finishingMove)
        {
            var victim = ResolveOwnedGrabVictim(sim, heracles);
            if (victim == null)
            {
                var desired = heracles.Position + EndFacing * step;
                heracles.Position = MovePassThroughWalls(sim, heracles.Position, desired, settle: finishingMove);
                Simulation.Face(heracles, EndFacing, instant: true);
                return;
            }

            // Trace the victim's leading edge against the outer arena border so Heracles passes through
            // interior walls/buildings while still stopping cleanly at GrabCarryOffset inside the map edge.
            var frontDesired = heracles.Position + EndFacing * (GrabCarryOffset + step);
            var frontReached = MovePassThroughWalls(sim, heracles.Position, frontDesired, settle: false);
            float frontAdvance = MathF.Max(0f, Vector2.Dot(frontReached - heracles.Position, EndFacing) - GrabCarryOffset);
            float advance = MathF.Min(step, frontAdvance);
            if (advance > 1e-4f || finishingMove)
                heracles.Position = MovePassThroughWalls(sim, heracles.Position, heracles.Position + EndFacing * advance, settle: finishingMove);

            Simulation.Face(heracles, EndFacing, instant: true);
            SyncGrabbedVictimPosition(sim, heracles, settle: finishingMove, allowHeraclesBackoff: finishingMove);
        }

        void SettleGrabbedVictimIfOwned(Simulation sim, Unit heracles = null)
        {
            if (!GrabOwned || sim?.Nav == null || !sim.Nav.IsLoaded) return;
            var victim = sim.GetUnit(GrabbedUnitId);
            if (victim == null || !victim.IsAlive) return;
            var anchor = heracles ?? sim.GetUnit(HeraclesUnitId);
            byte zone = ResolveChargeZone(sim, anchor?.Position ?? victim.Position);
            victim.Position = sim.SettleOnNav(victim.Position, zone);
        }

        Unit ResolveOwnedGrabVictim(Simulation sim, Unit heracles = null)
        {
            if (!GrabOwned) return null;
            var victim = sim.GetUnit(GrabbedUnitId);
            if (victim == null || !victim.IsAlive || !victim.IsTargetable
                || victim.IsProtected || victim.IsComboProtected || victim.IsAnchored
                || (sim.IsAuthority && !victim.IsStunned))
            {
                SettleGrabbedVictimIfOwned(sim, heracles);
                GrabOwned = false;
                return null;
            }
            return victim;
        }

        void SyncGrabbedVictimPosition(Simulation sim, Unit heracles, bool settle = false, bool allowHeraclesBackoff = false)
        {
            var victim = ResolveOwnedGrabVictim(sim, heracles);
            if (victim == null) return;
            var victimPos = MovePassThroughWalls(sim, heracles.Position, heracles.Position + EndFacing * GrabCarryOffset, settle);
            victim.Position = victimPos;
            victim.LastHostileForcedMoveTick = sim.Tick;
            if (allowHeraclesBackoff && Vector2.Dot(victimPos - heracles.Position, EndFacing) < GrabCarryOffset - 5f)
                heracles.Position = MovePassThroughWalls(sim, victimPos, victimPos - EndFacing * GrabCarryOffset, settle);
        }

        internal override void FollowAfterDashes(Simulation sim, Unit master)
        {
            if ((Stage != HeraclesStage.Charge && Stage != HeraclesStage.GrabDrag) || !GrabOwned) return;
            if (Stage == HeraclesStage.GrabDrag && StageElapsed >= GrabDragMoveDuration - 1e-4f) return;
            var heracles = sim.GetUnit(HeraclesUnitId);
            if (heracles == null) return;
            SyncGrabbedVictimPosition(sim, heracles);
        }

        internal void OnHeraclesDashFinish(Simulation sim, Unit heracles)
        {
            if (Stage != HeraclesStage.Charge) return;
            BeginPostCharge(sim, heracles);
        }

        void BeginPostCharge(Simulation sim, Unit heracles)
        {
            SettleGrabbedVictimIfOwned(sim, heracles);
            GrabOwned = false;
            EndCenter = heracles.Position;
            EndFacing = MasterCore.SafeForward(heracles);
            Stage = HeraclesStage.StrikeWindup;
            StageElapsed = 0f;
            StageRemaining = PlainStrikeDelay;
            StageSlamDone = false;
            LingerRemaining = HeraclesLinger;
        }

        void RealignForFollowup(Simulation sim, Unit heracles, Unit victim)
        {
            var toVictim = victim.Position - heracles.Position;
            float dist = toVictim.Length();
            if (dist > 10f) EndFacing = toVictim / dist;
            Simulation.Face(heracles, EndFacing, instant: true);

            if (MathF.Abs(dist - FollowupSnapDistance) > FollowupRealignTolerance)
            {
                var snap = MovePassThroughWalls(sim, victim.Position, victim.Position - EndFacing * FollowupSnapDistance, settle: true);
                if (Vector2.DistanceSquared(heracles.Position, snap) > 1f)
                {
                    MasterCore.SnapUnit(sim, heracles, snap);
                    var after = victim.Position - heracles.Position;
                    if (after.LengthSquared() > 100f) EndFacing = Vector2.Normalize(after);
                    Simulation.Face(heracles, EndFacing, instant: true);
                }
            }
        }

        void BeginFollowupOrDespawn(Simulation sim, Unit hero, Unit heracles)
        {
            var victim = GrabbedUnitId >= 0 ? sim.GetUnit(GrabbedUnitId) : null;
            if (victim == null || !victim.IsAlive || !victim.IsTargetable
                || victim.IsProtected || victim.IsComboProtected
                || !sim.CanHitEnemy(hero, victim, isDirect: false)
                || Vector2.Distance(heracles.Position, victim.Position) > FollowupMaxRealignRange)
            {
                Despawn(sim, heracles);
                return;
            }

            RealignForFollowup(sim, heracles, victim);
            sim.ApplyModifier<StunModifier>(victim, hero, FollowupEntryStun);

            Stage = HeraclesStage.FollowupSlam;
            StageElapsed = 0f;
            StageRemaining = FollowupDuration;
            StageSlamDone = false;
            FollowupStartEvent++;
        }

        void ExecuteFollowupSlam(Simulation sim, Unit hero, Unit heracles)
        {
            var victim = GrabbedUnitId >= 0 ? sim.GetUnit(GrabbedUnitId) : null;
            if (victim != null && victim.IsAlive && victim.IsTargetable
                && sim.CanHitEnemy(hero, victim, isDirect: false)
                && Vector2.Distance(heracles.Position, victim.Position) <= FollowupMaxRealignRange)
            {
                RealignForFollowup(sim, heracles, victim);
            }

            HitPosition = heracles.Position + EndFacing * SlamForwardOffset;
            EndCenter = HitPosition;
            SlamEvent++;
            if (!hero.IsAlive) return;

            ApplySlamAoe(sim, hero, HitPosition, 1f, GrabStunDuration);
        }

        void ExecutePlainSlam(Simulation sim, Unit hero)
        {
            HitPosition = EndCenter + EndFacing * HitOffset;
            SlamEvent++;
            if (!hero.IsAlive) return;

            ApplySlamAoe(sim, hero, HitPosition, 1f, 0f);
        }

        void ApplySlamAoe(Simulation sim, Unit hero, Vector2 center, float share, float stunDuration)
        {
            float r2 = AoeRadius * AoeRadius;
            float str = hero.Strength;
            var units = sim.Units;
            for (int i = 0; i < units.Count; i++)
            {
                var enemy = units[i];
                if (!sim.CanHitEnemy(hero, enemy, isDirect: false)) continue;
                var seenPos = Carried && enemy.Id == GrabbedUnitId ? enemy.Position : sim.SeenPosition(hero, enemy);
                if (Vector2.DistanceSquared(seenPos, center) > r2) continue;
                float mult = (StrMultiplier + (Carried && enemy.Id == GrabbedUnitId ? GrabBonusStrMultiplier : 0f)) * share;
                var prevSource = sim.activeDamageSource;
                sim.activeDamageSource = DamageSourceKind.Master;
                try { sim.ApplyMagicalDamage(hero, enemy, str * mult); }
                finally { sim.activeDamageSource = prevSource; }
                if (stunDuration > 0f && enemy.IsAlive && enemy.IsTargetable)
                    sim.ApplyModifier<StunModifier>(enemy, hero, stunDuration);
            }
        }

        void Despawn(Simulation sim, Unit heracles)
        {
            SettleGrabbedVictimIfOwned(sim, heracles);
            if (heracles != null)
            {
                heracles.Dash = null;
                heracles.Health = 0f;
            }
            GrabOwned = false;
            Carried = false;
            StageSlamDone = false;
            GrabbedUnitId = -1;
            Stage = HeraclesStage.None;
            StageElapsed = StageRemaining = LingerRemaining = PulseTimer = 0f;
            PulsesDone = 0;
        }

        internal override bool HasSnapshotState => Stage != HeraclesStage.None || StageElapsed != 0f || StageRemaining != 0f || LingerRemaining != 0f
            || PulseTimer != 0f || PulsesDone != 0 || StageSlamDone || HeraclesUnitId != -1 || GrabbedUnitId != -1 || GrabOwned || Carried
            || ChargeOrigin != default || ChargeDirection != Vector2.UnitX || ChargeDistance != 0f
            || EndCenter != default || EndFacing != Vector2.UnitX || HitPosition != default
            || SummonEvent != 0 || RoarEvent != 0 || ChargeEvent != 0 || GrabEvent != 0
            || FollowupStartEvent != 0 || SlamEvent != 0;

        internal override void WriteState(BinaryWriter w)
        {
            w.Write((byte)Stage);
            w.Write(StageElapsed);
            w.Write(StageRemaining);
            w.Write(LingerRemaining);
            w.Write(PulseTimer);
            w.Write((byte)PulsesDone);
            w.Write(StageSlamDone);
            w.Write(HeraclesUnitId);
            w.Write(GrabbedUnitId);
            w.Write(GrabOwned);
            w.Write(Carried);
            w.Write(ChargeOrigin.X); w.Write(ChargeOrigin.Y);
            w.Write(ChargeDirection.X); w.Write(ChargeDirection.Y);
            w.Write(ChargeDistance);
            w.Write(EndCenter.X); w.Write(EndCenter.Y);
            w.Write(EndFacing.X); w.Write(EndFacing.Y);
            w.Write(HitPosition.X); w.Write(HitPosition.Y);
            w.Write(SummonEvent);
            w.Write(RoarEvent);
            w.Write(ChargeEvent);
            w.Write(GrabEvent);
            w.Write(FollowupStartEvent);
            w.Write(SlamEvent);
        }

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            Stage = (HeraclesStage)r.ReadByte();
            StageElapsed = r.ReadSingle();
            StageRemaining = r.ReadSingle();
            LingerRemaining = r.ReadSingle();
            PulseTimer = r.ReadSingle();
            PulsesDone = r.ReadByte();
            StageSlamDone = r.ReadBoolean();
            HeraclesUnitId = r.ReadInt32();
            GrabbedUnitId = r.ReadInt32();
            GrabOwned = r.ReadBoolean();
            Carried = r.ReadBoolean();
            ChargeOrigin = new Vector2(r.ReadSingle(), r.ReadSingle());
            ChargeDirection = new Vector2(r.ReadSingle(), r.ReadSingle());
            ChargeDistance = r.ReadSingle();
            EndCenter = new Vector2(r.ReadSingle(), r.ReadSingle());
            EndFacing = new Vector2(r.ReadSingle(), r.ReadSingle());
            HitPosition = new Vector2(r.ReadSingle(), r.ReadSingle());
            SummonEvent = r.ReadInt32();
            RoarEvent = r.ReadInt32();
            ChargeEvent = r.ReadInt32();
            GrabEvent = r.ReadInt32();
            FollowupStartEvent = r.ReadInt32();
            SlamEvent = r.ReadInt32();
            if (Stage > HeraclesStage.Linger || !float.IsFinite(StageElapsed) || StageElapsed < 0f
                || !float.IsFinite(StageRemaining) || StageRemaining < 0f
                || !float.IsFinite(LingerRemaining) || LingerRemaining < 0f
                || !float.IsFinite(PulseTimer) || PulsesDone > 32
                || (HeraclesUnitId != -1 && sim.GetUnit(HeraclesUnitId) == null)
                || (GrabbedUnitId != -1 && sim.GetUnit(GrabbedUnitId) == null)
                || !Simulation.IsFinite(ChargeOrigin) || !Simulation.IsFinite(ChargeDirection)
                || !float.IsFinite(ChargeDistance) || ChargeDistance < 0f
                || !Simulation.IsFinite(EndCenter) || !Simulation.IsFinite(EndFacing) || !Simulation.IsFinite(HitPosition)
                || SummonEvent < 0 || RoarEvent < 0 || ChargeEvent < 0 || GrabEvent < 0
                || FollowupStartEvent < 0 || SlamEvent < 0)
                throw new InvalidDataException("Bad Heracles charge state.");
        }

        internal override void ResetSnapshotState()
        {
            Stage = HeraclesStage.None;
            StageElapsed = StageRemaining = LingerRemaining = PulseTimer = ChargeDistance = 0f;
            PulsesDone = 0;
            StageSlamDone = false;
            HeraclesUnitId = GrabbedUnitId = -1;
            GrabOwned = Carried = false;
            ChargeOrigin = EndCenter = HitPosition = default;
            ChargeDirection = EndFacing = Vector2.UnitX;
            SummonEvent = RoarEvent = ChargeEvent = GrabEvent = FollowupStartEvent = SlamEvent = 0;
        }
    }

    /// <summary>Forwarding dash ability attached to the Heracles summon unit.</summary>
    public sealed class HeraclesDashAbility : Ability
    {
        public override bool IsPassive => true;
        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target) { }

        protected internal override float EstimateDashHitDamage(Simulation sim, Unit caster, DashState dash, Unit target)
        {
            var master = sim.GetUnit(caster.OwnerUnitId);
            var hero = sim.GetMasterTargetHero(master);
            var hc = HeraclesCharge.Of(master);
            if (hero == null || hc == null) return 0f;
            return sim.EstimateHitDamage(hero, target, hero.Strength * (hc.StrMultiplier + hc.GrabBonusStrMultiplier), magical: true);
        }

        protected internal override void OnDashHit(Simulation sim, Unit caster, Unit target) =>
            HeraclesCharge.Of(sim.GetUnit(caster.OwnerUnitId))?.OnHeraclesDashHit(sim, caster, target);

        protected internal override void OnDashFinish(Simulation sim, Unit caster, DashState dash, DashEnd reason) =>
            HeraclesCharge.Of(sim.GetUnit(caster.OwnerUnitId))?.OnHeraclesDashFinish(sim, caster);
    }
}
