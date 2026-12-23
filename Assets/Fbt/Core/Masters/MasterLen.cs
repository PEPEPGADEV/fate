using System;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    /// <summary>
    /// Permanent Master Len passive on the paired Hero: raises move speed cap to 700
    /// and grants +25 move speed (+50 with Master Upgrade).
    /// </summary>
    public sealed class LenPassiveModifier : Modifier
    {
        public const float BaseMoveSpeedBonus = 25f;
        public const float UpgradedMoveSpeedBonus = 50f;
        public const float HeroMoveSpeedCap = 700f;

        public bool MasterUpgraded { get; internal set; }

        public override bool InfiniteDuration => true;
        public override bool SurvivesDeath => true;
        public override float MoveSpeedBonus => MasterUpgraded ? UpgradedMoveSpeedBonus : BaseMoveSpeedBonus;
        public override float MoveSpeedCap => HeroMoveSpeedCap;

        public static LenPassiveModifier Of(Unit unit)
        {
            if (unit != null)
                for (int i = 0; i < unit.modifiers.Count; i++)
                    if (unit.modifiers[i] is LenPassiveModifier m) return m;
            return null;
        }

        internal override void Write(BinaryWriter w) => w.Write(MasterUpgraded);
        internal override void Read(BinaryReader r) => MasterUpgraded = r.ReadBoolean();
    }

    /// <summary>Synchronizes Master Len's permanent move-speed and speed-cap passive on the paired Hero.</summary>
    public static class LenPassive
    {
        public static void Sync(Simulation sim, Unit master)
        {
            if (sim == null || !sim.IsAuthority || master == null || master.Kind != UnitKind.Master) return;
            var hero = sim.GetHero(master);
            if (hero == null) return;
            if (master.Loadout != Loadouts.Len)
            {
                hero.modifiers.RemoveAll(m => m is LenPassiveModifier);
                return;
            }
            var mod = LenPassiveModifier.Of(hero);
            if (mod == null)
            {
                mod = new LenPassiveModifier
                {
                    Parent = hero,
                    Caster = master,
                    Remaining = 1f,
                };
                hero.modifiers.Add(mod);
            }
            mod.Caster = master;
            mod.MasterUpgraded = master.MasterUpgraded;
        }
    }

    public enum LenDashStage : byte
    {
        None,
        CatDash,
        Pause,
        CarryDash,
        Linger,
    }

    /// <summary>
    /// Len F: Len's Dream (player_support_len_master_ability) — summons invisible controllable cat for 15/25 s;
    /// while upgraded cat is out, F swaps to <see cref="LenSwap"/>.
    /// </summary>
    public sealed class LenDream : MasterAbilityBase
    {
        public const string Name = "player_support_len_master_ability";

        public int CombatLevel { get; set; } = 1;
        public int SecondDashCombatLevel { get; set; } = 2;
        public float ManifestDuration { get; set; }
        public float UpgradedManifestDuration { get; set; }
        public float SpawnDistance { get; set; }
        public float DashAgiMultiplier { get; set; }
        public float CloneAgiMultiplier { get; set; }
        public float DashDistance { get; set; }
        public float CarryDistance { get; set; }
        public float DashSpeed { get; set; }
        public float CarrySpeed { get; set; }
        public float DashRadius { get; set; }
        public float DashStunDuration { get; set; }
        public float TrapRadius { get; set; }
        public float TrapStunDuration { get; set; }

        public LenSwap Swap { get; internal set; }
        public int SummonEvent { get; private set; }

        public override bool RequiresHeroUnstunned => true;
        public override int BaseCombatLevel => CombatLevel;
        public override DamageKind DamageKind => DamageKind.Magical;
        internal override bool GrantsTrueSightInVision(Unit owner) =>
            owner != null && owner.MasterState == MasterState.Active && owner.MasterIsLenCat;

        protected internal override Ability ActiveForm(Simulation sim, Unit caster) =>
            caster != null && caster.MasterUpgraded && caster.MasterState == MasterState.Active && caster.MasterIsLenCat && Swap != null ? (Ability)Swap : this;

        public static LenDream FromData()
        {
            var kv = HeroData.Ability(Name);
            return new LenDream
            {
                CombatLevel = (int)Kv1.Float(kv, "CombatLevel", 1f),
                Cooldown = HeroData.Value(Name, "custom_cooldown"),
                ManifestDuration = HeroData.Value(Name, "len_manifest_duration"),
                UpgradedManifestDuration = HeroData.Value(Name, "upgraded_manifest_duration"),
                SpawnDistance = HeroData.Value(Name, "len_spawn_distance"),
                DashAgiMultiplier = HeroData.Value(Name, "dash_agi_multiplier"),
                CloneAgiMultiplier = HeroData.Value(Name, "clone_agi_multiplier"),
                SecondDashCombatLevel = (int)HeroData.Value(Name, "second_dash_combat_level"),
                DashDistance = HeroData.Value(Name, "dash_distance"),
                CarryDistance = HeroData.Value(Name, "carry_distance"),
                DashSpeed = HeroData.Value(Name, "dash_speed"),
                CarrySpeed = HeroData.Value(Name, "carry_speed"),
                DashRadius = HeroData.Value(Name, "dash_radius"),
                DashStunDuration = HeroData.Value(Name, "dash_stun_duration"),
                TrapRadius = HeroData.Value(Name, "trap_radius"),
                TrapStunDuration = HeroData.Value(Name, "trap_stun_duration"),
            };
        }

        public static LenDream Of(Unit master)
        {
            if (master != null)
                for (int i = 0; i < master.Abilities.Count; i++)
                    if (master.Abilities[i] is LenDream d) return d;
            return null;
        }

        protected override bool ExtraCanCast(Simulation sim, Unit caster, Unit hero) =>
            caster.MasterState == MasterState.Parked;

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            var hero = sim.GetMasterTargetHero(caster);
            if (hero == null || !hero.IsAlive) return;
            float duration = caster.MasterUpgraded ? UpgradedManifestDuration : ManifestDuration;
            var forward = MasterCore.SafeForward(hero);
            if (!MasterCore.Activate(sim, caster, duration, hero.Position + forward * SpawnDistance)) return;

            StartMasterCooldown(sim, caster);
            Simulation.Face(caster, forward, instant: true);
            caster.MasterIsLenCat = true;
            // Apply on both authority and mirror so local prediction hides the summoned cat immediately.
            caster.modifiers.RemoveAll(m => m is InvisibleModifier);
            int dreamIdx = caster.abilities.IndexOf(this);
            caster.modifiers.Add(new InvisibleModifier
            {
                Parent = caster,
                Caster = caster,
                Remaining = duration + 10f,
                SourceKind = dreamIdx >= 0 ? ModifierSourceKind.MasterAbility : ModifierSourceKind.None,
                SourceIndex = (short)dreamIdx,
            });
            SummonEvent++;
        }

        internal override bool HasSnapshotState => SummonEvent != 0;
        internal override void WriteState(BinaryWriter w) => w.Write(SummonEvent);
        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            SummonEvent = r.ReadInt32();
            if (SummonEvent < 0) throw new InvalidDataException("Bad Len summon event.");
        }
        internal override void ResetSnapshotState() => SummonEvent = 0;
    }

    /// <summary>
    /// Hidden point ability triggered by AttackMove on Len's cat: LVL 1 pounce -> 0.5 s human spell1 ->
    /// upgraded LVL 2 carry dash leaving up to 3 stationary clone traps that juggle victims along the line.
    /// </summary>
    public sealed class LenCatDash : MasterAbilityBase
    {
        public const string Name = "player_support_len_cat_dash";
        public const float CarryDelay = 0.5f;
        public const float CarryLinger = 0.7f;
        public const float TrapDelay = 0.1f;
        public const float TrapLifetime = 1.5f;
        public const float JuggleSpeed = 1000f / 2.17f;
        public const float JuggleTime = 0.9f;
        public const float JuggleHeight = 130f;

        public LenDashStage Stage { get; private set; }
        public float StageRemaining { get; private set; }
        public Vector2 Direction { get; private set; } = Vector2.UnitX;
        public Vector2 DashStartPosition { get; private set; }
        public bool FirstHit { get; private set; }
        public float CarryClockScale { get; private set; } = 1f;

        public bool Trap1Pending { get; private set; }
        public float Trap1Timer { get; private set; }
        public Vector2 Trap1Center { get; private set; }
        public int Trap1ProjectileId { get; private set; } = -1;
        public bool FirstTrapLifted { get; private set; }

        public bool Trap2Pending { get; private set; }
        public float Trap2Timer { get; private set; }
        public Vector2 Trap2Position { get; private set; }

        public bool Trap3Pending { get; private set; }
        public float Trap3Timer { get; private set; }
        public Vector2 Trap3Position { get; private set; }

        public int CatDashEvent { get; private set; }
        public int CatHitEvent { get; private set; }
        public int PauseEvent { get; private set; }
        public int CarryDashEvent { get; private set; }
        public int TrapHitEvent { get; private set; }
        public int LastTrapHitUnitId { get; private set; } = -1;

        public static LenCatDash Of(Unit master)
        {
            if (master != null)
                for (int i = 0; i < master.Abilities.Count; i++)
                    if (master.Abilities[i] is LenCatDash d) return d;
            return null;
        }

        public override bool AppliesDuelTeamLockout => false;

        protected override bool ExtraCanCast(Simulation sim, Unit caster, Unit hero) =>
            caster.MasterState == MasterState.Active && caster.MasterIsLenCat && Stage == LenDashStage.None;

        internal override bool BlocksActions(Unit caster) => Stage != LenDashStage.None && Stage != LenDashStage.Linger;

        internal override void CancelActive(Simulation sim, Unit caster) => ResetCombo();

        internal void ResetCombo()
        {
            Stage = LenDashStage.None;
            StageRemaining = 0f;
            FirstHit = false;
            CarryClockScale = 1f;
            Trap1Pending = Trap2Pending = Trap3Pending = FirstTrapLifted = false;
            Trap1Timer = Trap2Timer = Trap3Timer = 0f;
            Trap1ProjectileId = -1;
        }

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            var dream = LenDream.Of(caster);
            var hero = sim.GetMasterTargetHero(caster);
            if (dream == null || hero == null || !hero.IsAlive) return;

            Direction = MasterCore.SafeDirection(caster.Position, target.Point, MasterCore.SafeForward(caster));
            DashStartPosition = caster.Position;
            FirstHit = false;
            CarryClockScale = 1f;
            Trap1Pending = Trap2Pending = Trap3Pending = FirstTrapLifted = false;
            Trap1ProjectileId = -1;

            Stage = LenDashStage.CatDash;
            caster.LockRemaining = 10f;
            CatDashEvent++;

            sim.StartDash(caster, this, caster.Position + Direction * dream.DashDistance, dream.DashSpeed, new DashParams
            {
                Duration = dream.DashDistance / dream.DashSpeed + 0.5f,
                HitRadius = dream.DashRadius,
                ForwardRadius = -1f,
                FrontOnly = true,
                CollisionRadius = dream.DashRadius,
                Level = Simulation.BoostCombatLevel(hero, dream.CombatLevel),
                StopOnHit = true,
                TerrainMode = DashTerrainMode.Slide,
            });
            if (caster.Dash == null)
            {
                if (!caster.PreventsMasterReturn) MasterCore.ReturnToHolding(sim, caster);
                else { caster.MasterIsLenCat = false; Stage = LenDashStage.Linger; StageRemaining = 0f; }
            }
        }

        protected internal override float EstimateDashHitDamage(Simulation sim, Unit caster, DashState dash, Unit target)
        {
            if (Stage != LenDashStage.CatDash || FirstHit) return 0f;
            var dream = LenDream.Of(caster);
            var hero = sim.GetMasterTargetHero(caster);
            return dream != null && hero != null
                ? sim.EstimateHitDamage(hero, target, hero.Agility * dream.DashAgiMultiplier, magical: true)
                : 0f;
        }

        protected internal override void OnDashHit(Simulation sim, Unit caster, Unit target)
        {
            if (Stage != LenDashStage.CatDash || FirstHit) return;
            var dream = LenDream.Of(caster);
            var hero = sim.GetMasterTargetHero(caster);
            if (dream == null || hero == null) return;
            if (!sim.CanHitEnemy(hero, target, isDirect: false)) return;

            FirstHit = true;
            CatHitEvent++;
            using (sim.BeginDamageSourceScope(DamageSourceKind.Master))
                sim.ApplyMagicalDamage(hero, target, hero.Agility * dream.DashAgiMultiplier);
            if (target.IsAlive && target.IsTargetable)
                sim.ApplyModifier<StunModifier>(target, hero, dream.DashStunDuration);
        }

        internal override void OnOwnerStunned(Simulation sim, Unit caster, bool subTick)
        {
            Trap1Pending = false;
            Trap1Timer = 0f;
            if (Stage == LenDashStage.Pause) FirstHit = false;
        }

        protected internal override void OnDashFinish(Simulation sim, Unit caster, DashState dash, DashEnd reason)
        {
            var hero = sim.GetMasterTargetHero(caster);
            if (hero == null || !hero.IsAlive || !caster.IsAlive || caster.MasterState != MasterState.Active)
            {
                if (caster.MasterState != MasterState.Downed)
                    MasterCore.ReturnToHolding(sim, caster);
                return;
            }
            if (Stage == LenDashStage.CatDash)
            {
                if (reason == DashEnd.Stunned) FirstHit = false;
                caster.MasterIsLenCat = false;
                Stage = LenDashStage.Pause;
                StageRemaining = CarryDelay;
                PauseEvent++;
            }
            else if (Stage == LenDashStage.CarryDash)
            {
                CarryClockScale = dash.Clock.Scale;
                Stage = LenDashStage.Linger;
                StageRemaining = CarryLinger;
            }
        }

        internal override void StepAbility(Simulation sim, Unit master, float masterDt, float heroDt)
        {
            var dream = LenDream.Of(master);
            var hero = sim.GetMasterTargetHero(master);
            if (dream == null) return;

            float trapDt = masterDt * (Stage == LenDashStage.CarryDash && master.Dash != null ? master.Dash.Clock.Scale : CarryClockScale);
            if (Trap1Pending)
            {
                if (master.IsStunned)
                {
                    Trap1Pending = false;
                    Trap1Timer = 0f;
                }
                else
                {
                    Trap1Timer -= trapDt;
                    if (Trap1Timer <= 1e-4f)
                    {
                        Trap1Pending = false;
                        if (hero != null && hero.IsAlive)
                        {
                            Trap1Center = master.Position;
                            var proj = SpawnTrap(sim, master, dream, Trap1Center);
                            Trap1ProjectileId = proj?.Id ?? -1;
                        }
                    }
                }
            }
            if (Trap2Pending)
            {
                Trap2Timer -= trapDt;
                if (Trap2Timer <= 1e-4f)
                {
                    Trap2Pending = false;
                    if (hero != null && hero.IsAlive) SpawnTrap(sim, master, dream, Trap2Position);
                }
            }
            if (Trap3Pending)
            {
                Trap3Timer -= trapDt;
                if (Trap3Timer <= 1e-4f)
                {
                    Trap3Pending = false;
                    if (hero != null && hero.IsAlive) SpawnTrap(sim, master, dream, Trap3Position);
                }
            }

            if (Stage == LenDashStage.Pause)
            {
                StageRemaining = Math.Max(0f, StageRemaining - masterDt);
                if (master.IsStunned)
                {
                    FirstHit = false;
                    return;
                }
                if (StageRemaining <= 1e-4f)
                {
                    if (FirstHit && master.MasterUpgraded && hero != null && hero.IsAlive)
                    {
                        Stage = LenDashStage.CarryDash;
                        StageRemaining = 0f;
                        Trap1Pending = true;
                        Trap1Timer = TrapDelay;
                        FirstTrapLifted = false;
                        CarryDashEvent++;
                        sim.StartDash(master, this, master.Position + Direction * dream.CarryDistance, dream.CarrySpeed, new DashParams
                        {
                            Duration = dream.CarryDistance / dream.CarrySpeed + 0.5f,
                            HitRadius = dream.DashRadius,
                            ForwardRadius = -1f,
                            FrontOnly = true,
                            CollisionRadius = dream.DashRadius,
                            Level = Simulation.BoostCombatLevel(hero, dream.SecondDashCombatLevel),
                            StopOnHit = false,
                            TerrainMode = DashTerrainMode.Slide,
                        });
                        if (master.Dash != null) CarryClockScale = master.Dash.Clock.Scale;
                        else if (!master.PreventsMasterReturn) MasterCore.ReturnToHolding(sim, master);
                        else { Stage = LenDashStage.Linger; StageRemaining = 0f; }
                    }
                    else
                    {
                        if (!master.PreventsMasterReturn) MasterCore.ReturnToHolding(sim, master);
                        else { Stage = LenDashStage.Linger; StageRemaining = 0f; }
                    }
                }
            }
            else if (Stage == LenDashStage.Linger)
            {
                StageRemaining = Math.Max(0f, StageRemaining - masterDt);
                if (StageRemaining <= 1e-4f && master.Casting == null && !master.IsStunned && !master.PreventsMasterReturn)
                    MasterCore.ReturnToHolding(sim, master);
            }
        }

        Projectile SpawnTrap(Simulation sim, Unit master, LenDream dream, Vector2 position)
        {
            var hero = sim.GetMasterTargetHero(master);
            var p = new ProjectileParams
            {
                Radius = dream.TrapRadius,
                ForwardRadius = -1f,
                CollisionRadius = dream.TrapRadius,
                Level = hero != null ? Simulation.BoostCombatLevel(hero, dream.CombatLevel) : dream.CombatLevel,
                CollideWithAttacks = false,
                HitUnits = true,
                DestroyOnHit = false,
                RehitDelay = -1f,
                TargetUnitId = -1,
            };
            return sim.LaunchProjectile(master, this, Direction, 0f, 99999f, TrapLifetime, p, origin: position);
        }

        protected internal override float EstimateProjectileHitDamage(Simulation sim, Unit source, Projectile projectile, Unit target)
        {
            var dream = LenDream.Of(source);
            var hero = sim.GetMasterTargetHero(source);
            return dream != null && hero != null
                ? sim.EstimateHitDamage(hero, target, hero.Agility * dream.CloneAgiMultiplier, magical: true)
                : 0f;
        }

        protected internal override void OnProjectileHit(Simulation sim, Unit source, Projectile projectile, Unit target)
        {
            var dream = LenDream.Of(source);
            var hero = sim.GetMasterTargetHero(source);
            if (dream == null || hero == null) return;

            var attacker = sim.EffectiveProjectileAttacker(projectile, hero);
            if (!sim.CanHitEnemy(attacker, target, isDirect: false)) return;
            LastTrapHitUnitId = target.Id;
            TrapHitEvent++;

            using (sim.BeginDamageSourceScope(DamageSourceKind.Master))
                sim.ApplyMagicalDamage(attacker, target, hero.Agility * dream.CloneAgiMultiplier);
            if (!target.IsAlive || !target.IsTargetable) return;

            if (target.IsAnchored || Simulation.IgnoresActiveStun(target))
            {
                sim.ApplyModifier<StunModifier>(target, attacker, dream.TrapStunDuration);
                return;
            }

            if (sim.IsAuthority)
            {
                var juggle = LenJuggleModifier.Of(target);
                if (juggle != null && juggle.Caster == attacker)
                {
                    juggle.AddHit();
                }
                else
                {
                    float curHeight = sim.UnitHeight(target);
                    sim.DisplaceUnit(target, this);
                    sim.EndDash(target, DashEnd.Interrupted);
                    target.Knockback = null;
                    target.MoveTarget = null;
                    juggle = sim.ApplyModifier<LenJuggleModifier>(target, attacker, 10f);
                    if (juggle != null)
                    {
                        juggle.Direction = Direction;
                        juggle.StartPosition = target.Position;
                        juggle.BaseHeight = curHeight;
                        juggle.TotalElapsed = 0f;
                        juggle.ArcElapsed = 0f;
                        juggle.ClockOwnerId = source.Id;
                        juggle.ClockScale = CarryClockScale;
                    }
                }
                sim.ApplyModifier<StunModifier>(target, attacker, dream.TrapStunDuration);
            }

            if (!projectile.Parried && !FirstTrapLifted && projectile.Id == Trap1ProjectileId)
            {
                FirstTrapLifted = true;
                float interval = dream.CarryDistance / dream.CarrySpeed * 0.5f;
                float ahead = Vector2.Dot(target.Position - Trap1Center, Direction);
                float trapStep = JuggleSpeed * interval;
                Trap2Pending = true;
                Trap2Timer = Math.Max(0f, interval - ahead / JuggleSpeed);
                Trap2Position = Simulation.SlidePath(sim.Nav, Trap1Center, Direction, trapStep);
                Trap3Pending = true;
                Trap3Timer = Math.Max(0f, interval * 2f - ahead / JuggleSpeed);
                Trap3Position = Simulation.SlidePath(sim.Nav, Trap2Position, Direction, trapStep);
            }
        }

        internal override bool HasSnapshotState => Stage != LenDashStage.None || StageRemaining != 0f
            || Direction != Vector2.UnitX || DashStartPosition != default || FirstHit || CarryClockScale != 1f
            || Trap1Pending || Trap1Timer != 0f || Trap1Center != default || Trap1ProjectileId != -1 || FirstTrapLifted
            || Trap2Pending || Trap2Timer != 0f || Trap2Position != default
            || Trap3Pending || Trap3Timer != 0f || Trap3Position != default
            || CatDashEvent != 0 || CatHitEvent != 0 || PauseEvent != 0 || CarryDashEvent != 0
            || TrapHitEvent != 0 || LastTrapHitUnitId != -1;

        internal override void WriteState(BinaryWriter w)
        {
            w.Write((byte)Stage);
            w.Write(StageRemaining);
            w.Write(Direction.X); w.Write(Direction.Y);
            w.Write(DashStartPosition.X); w.Write(DashStartPosition.Y);
            w.Write(FirstHit);
            w.Write(CarryClockScale);
            w.Write(Trap1Pending); w.Write(Trap1Timer); w.Write(Trap1Center.X); w.Write(Trap1Center.Y); w.Write(Trap1ProjectileId); w.Write(FirstTrapLifted);
            w.Write(Trap2Pending); w.Write(Trap2Timer); w.Write(Trap2Position.X); w.Write(Trap2Position.Y);
            w.Write(Trap3Pending); w.Write(Trap3Timer); w.Write(Trap3Position.X); w.Write(Trap3Position.Y);
            w.Write(CatDashEvent); w.Write(CatHitEvent); w.Write(PauseEvent); w.Write(CarryDashEvent);
            w.Write(TrapHitEvent); w.Write(LastTrapHitUnitId);
        }

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            Stage = (LenDashStage)r.ReadByte();
            StageRemaining = r.ReadSingle();
            Direction = new Vector2(r.ReadSingle(), r.ReadSingle());
            DashStartPosition = new Vector2(r.ReadSingle(), r.ReadSingle());
            FirstHit = r.ReadBoolean();
            CarryClockScale = r.ReadSingle();
            Trap1Pending = r.ReadBoolean(); Trap1Timer = r.ReadSingle(); Trap1Center = new Vector2(r.ReadSingle(), r.ReadSingle()); Trap1ProjectileId = r.ReadInt32(); FirstTrapLifted = r.ReadBoolean();
            Trap2Pending = r.ReadBoolean(); Trap2Timer = r.ReadSingle(); Trap2Position = new Vector2(r.ReadSingle(), r.ReadSingle());
            Trap3Pending = r.ReadBoolean(); Trap3Timer = r.ReadSingle(); Trap3Position = new Vector2(r.ReadSingle(), r.ReadSingle());
            CatDashEvent = r.ReadInt32(); CatHitEvent = r.ReadInt32(); PauseEvent = r.ReadInt32(); CarryDashEvent = r.ReadInt32();
            TrapHitEvent = r.ReadInt32(); LastTrapHitUnitId = r.ReadInt32();
            if (Stage > LenDashStage.Linger || !float.IsFinite(StageRemaining) || !(CarryClockScale > 0f) || float.IsInfinity(CarryClockScale)
                || !Simulation.IsFinite(Direction) || !Simulation.IsFinite(DashStartPosition)
                || !float.IsFinite(Trap1Timer) || !Simulation.IsFinite(Trap1Center)
                || !float.IsFinite(Trap2Timer) || !Simulation.IsFinite(Trap2Position)
                || !float.IsFinite(Trap3Timer) || !Simulation.IsFinite(Trap3Position)
                || (LastTrapHitUnitId != -1 && sim.GetUnit(LastTrapHitUnitId) == null)
                || CatDashEvent < 0 || CatHitEvent < 0 || PauseEvent < 0 || CarryDashEvent < 0 || TrapHitEvent < 0)
                throw new InvalidDataException("Bad Len cat dash state.");
        }

        internal override void ResetSnapshotState()
        {
            ResetCombo();
            Direction = Vector2.UnitX;
            DashStartPosition = Trap1Center = Trap2Position = Trap3Position = default;
            CatDashEvent = CatHitEvent = PauseEvent = CarryDashEvent = TrapHitEvent = 0;
            LastTrapHitUnitId = -1;
        }
    }

    /// <summary>
    /// Len Upgraded F while cat is active: Len's Swap (player_support_len_swap) — leaves a 3 s Hero Decoy,
    /// cancels hero cast with cooldown, teleports hero to cat with 1.5 s invisibility, and manifests Len in Last Dream when decoy expires alive.
    /// </summary>
    public sealed class LenSwap : MasterAbilityBase
    {
        public const string Name = "player_support_len_swap";
        public const float DecoyMoveDistance = 2000f;
        public const float DefaultMaxRange = 2000f;

        public float DecoyDuration { get; set; }
        public float InvisibilityDuration { get; set; }
        public float MaxRange { get; set; } = DefaultMaxRange;

        public int DecoyUnitId { get; private set; } = -1;
        public float DecoyRemaining { get; private set; }
        public int DecoyCastAbilityIndex { get; private set; } = -1;
        public float DecoyCastElapsed { get; private set; }
        public int SwapEvent { get; private set; }

        public override bool RequiresHeroUnstunned => true;
        public override bool CenterRangeOnOwnerHero => true;
        public override float RangeHint => MaxRange;

        public bool IsWithinRange(Unit caster, Unit hero) =>
            MaxRange <= 0f || (caster != null && hero != null
                && Vector2.DistanceSquared(hero.Position, caster.Position) <= MaxRange * MaxRange);

        public static LenSwap FromData() => new LenSwap
        {
            Cooldown = HeroData.Value(Name, "custom_cooldown"),
            DecoyDuration = HeroData.Value(Name, "decoy_duration"),
            InvisibilityDuration = HeroData.Value(Name, "invisibility_duration"),
            MaxRange = HeroData.Value(Name, "max_range"),
        };

        public static LenSwap Of(Unit master)
        {
            if (master != null)
                for (int i = 0; i < master.Abilities.Count; i++)
                    if (master.Abilities[i] is LenSwap s) return s;
            return null;
        }

        protected override bool ExtraCanCast(Simulation sim, Unit caster, Unit hero) =>
            caster.MasterUpgraded && caster.MasterState == MasterState.Active && caster.MasterIsLenCat
            && !caster.PreventsMasterReturn
            && IsWithinRange(caster, hero)
            && !hero.IsStunned && hero.Dash == null && hero.LockRemaining <= 0f
            && !hero.IsComboAnchored && !hero.IsComboProtected
            && !hero.IsAnchored && !hero.IsTeleportLocked
            && !hero.HasActionBlocker && !hero.HasOrderBlockingAbility;

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            var hero = sim.GetMasterTargetHero(caster);
            if (hero == null || !hero.IsAlive) return;

            StartMasterCooldown(sim, caster);
            var catPos = caster.Position;
            var heroPos = hero.Position;
            var heroForward = MasterCore.SafeForward(hero);
            bool heroWasMoving = hero.MoveTarget.HasValue;

            var decoy = sim.SpawnOrReuseCompanion(caster, UnitKind.Decoy, Loadouts.HeroDecoy, hero.MaxHealth, hero.CurrentMoveSpeed);
            if (decoy != null)
            {
                DecoyUnitId = decoy.Id;
                decoy.MaxHealth = hero.MaxHealth;
                decoy.Health = hero.Health;
                decoy.MoveSpeed = hero.CurrentMoveSpeed;
                MasterCore.SnapUnit(sim, decoy, heroPos);
                Simulation.Face(decoy, heroForward, instant: true);
                DecoyRemaining = DecoyDuration;

                if (hero.Casting != null && !hero.Casting.IsCombo)
                {
                    DecoyCastAbilityIndex = hero.abilities.IndexOf(hero.Casting);
                    DecoyCastElapsed = Math.Max(0f, hero.Casting.CastTimeFor(hero) - hero.CastRemaining);
                    decoy.MoveTarget = null;
                }
                else
                {
                    DecoyCastAbilityIndex = -1;
                    DecoyCastElapsed = 0f;
                    if (heroWasMoving)
                        sim.IssueMove(decoy, heroPos + heroForward * DecoyMoveDistance);
                    else
                        decoy.MoveTarget = null;
                }
            }

            sim.InterruptHeroForSupportTeleport(hero);
            MasterCore.ReturnToHolding(sim, caster);
            MasterCore.TryTeleportHero(sim, hero, catPos);
            hero.modifiers.RemoveAll(m => m is InvisibleModifier);
            int swapIdx = caster.abilities.IndexOf(this);
            hero.modifiers.Add(new InvisibleModifier
            {
                Parent = hero,
                Caster = caster,
                Remaining = InvisibilityDuration,
                SourceKind = swapIdx >= 0 ? ModifierSourceKind.MasterAbility : ModifierSourceKind.None,
                SourceIndex = (short)swapIdx,
            });

            SwapEvent++;
        }

        internal override void CancelActive(Simulation sim, Unit caster)
        {
            if (DecoyUnitId >= 0 && sim.GetUnit(DecoyUnitId) is Unit decoy)
            {
                decoy.MoveTarget = null;
                decoy.Health = 0f;
            }
            DecoyRemaining = 0f;
            DecoyCastAbilityIndex = -1;
        }

        internal override void StepAbility(Simulation sim, Unit master, float masterDt, float heroDt)
        {
            if (DecoyRemaining <= 0f) return;
            var decoy = sim.GetUnit(DecoyUnitId);
            if (decoy == null || !decoy.IsAlive)
            {
                DecoyRemaining = 0f;
                DecoyCastAbilityIndex = -1;
                return;
            }
            DecoyRemaining -= heroDt;
            if (DecoyRemaining > 1e-4f) return;

            var endPos = decoy.Position;
            var endForward = MasterCore.SafeForward(decoy);
            decoy.Health = 0f;
            decoy.MoveTarget = null;
            DecoyRemaining = 0f;
            DecoyCastAbilityIndex = -1;
            MasterCore.StartLenLastStandAt(sim, master, endPos, endForward);
        }

        internal override bool HasSnapshotState => DecoyUnitId != -1 || DecoyRemaining != 0f
            || DecoyCastAbilityIndex != -1 || DecoyCastElapsed != 0f || SwapEvent != 0;

        internal override void WriteState(BinaryWriter w)
        {
            w.Write(DecoyUnitId);
            w.Write(DecoyRemaining);
            w.Write(DecoyCastAbilityIndex);
            w.Write(DecoyCastElapsed);
            w.Write(SwapEvent);
        }

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            DecoyUnitId = r.ReadInt32();
            DecoyRemaining = r.ReadSingle();
            DecoyCastAbilityIndex = r.ReadInt32();
            DecoyCastElapsed = r.ReadSingle();
            SwapEvent = r.ReadInt32();
            if ((DecoyUnitId != -1 && sim.GetUnit(DecoyUnitId) == null)
                || !(DecoyRemaining >= 0f && DecoyRemaining <= DecoyDuration + 0.1f)
                || DecoyCastAbilityIndex < -1 || DecoyCastAbilityIndex > 32
                || !(DecoyCastElapsed >= 0f) || float.IsInfinity(DecoyCastElapsed)
                || SwapEvent < 0)
                throw new InvalidDataException("Bad Len swap state.");
        }

        internal override void ResetSnapshotState()
        {
            DecoyUnitId = DecoyCastAbilityIndex = -1;
            DecoyRemaining = DecoyCastElapsed = 0f;
            SwapEvent = 0;
        }
    }
}
