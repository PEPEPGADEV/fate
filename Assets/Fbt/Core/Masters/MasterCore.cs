using System;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    public enum UnitKind : byte
    {
        Hero,
        Master,
        Summon,
        Decoy,
        Ward,
        Objective,
    }

    public enum MasterState : byte
    {
        Parked,
        Active,
        Downed,
        LenLastStand,
    }

    /// <summary>Shared rules and lifecycle for a hero's paired Master support unit (player_support_unit.lua).</summary>
    public static class MasterCore
    {
        public const string UnitKey = "master_unit";
        public const string ManaRestoreKey = "player_support_mana_restore";
        public const float LenLastStandDuration = 1.5f;
        public const float LenLastStandRate = 0.6f;

        public static bool IsUpgradedByDefault(string loadout) => loadout == Loadouts.DarkSakura;

        public static bool DevoursOwnGrailShards(string loadout) => loadout == Loadouts.DarkSakura;

        public static int DefaultMaxMana(string loadout) => loadout switch
        {
            Loadouts.Rin => 7,
            Loadouts.Kiritsugu => 5,
            Loadouts.Ilyasviel => 10,
            Loadouts.Len => 5,
            Loadouts.Shiro => 3,
            Loadouts.DarkSakura => 5,
            _ => 5,
        };

        public static int RawMaxManaForRound(string loadout, int roundNumber)
        {
            int baseMax = DefaultMaxMana(loadout);
            if (loadout != Loadouts.Shiro) return baseMax;
            int rounds = Math.Max(0, roundNumber - 1);
            float perRound = HeroData.HasAbility(ShiroProjection.PassiveName)
                ? HeroData.Value(ShiroProjection.PassiveName, "mana_per_round")
                : 0.2f;
            int cap = HeroData.HasAbility(ShiroProjection.PassiveName)
                ? (int)HeroData.Value(ShiroProjection.PassiveName, "max_mana_cap")
                : 6;
            return Math.Min(cap, (int)MathF.Floor(baseMax + perRound * rounds + 1e-4f));
        }

        public static int MaxManaForRound(string loadout, int roundNumber, bool masterUpgraded = false, int bonusMaxMana = 0)
        {
            int raw = RawMaxManaForRound(loadout, roundNumber);
            int bonus = Math.Max(0, bonusMaxMana);
            if (loadout != Loadouts.Shiro) return Math.Max(1, raw + bonus);
            return Math.Max(1, raw - (masterUpgraded ? 0 : 1) + bonus);
        }

        internal static void SpendMana(Unit master, int amount, bool wtf)
        {
            if (master == null || amount <= 0) return;
            if (!wtf) master.MasterMana = Math.Max(0, master.MasterMana - amount);
            if (MasterCoreAbility.Of(master) is MasterCoreAbility core)
                core.TotalManaSpent = Math.Min(100000, core.TotalManaSpent + amount);
        }

        public static float ManaInterval(string loadout) =>
            loadout == Loadouts.Ilyasviel ? 45f : HeroData.HasAbility(ManaRestoreKey) ? HeroData.Value(ManaRestoreKey, "interval") : 90f;

        public static Vector2 HoldingOrigin(int slot, int team) =>
            new Vector2(-2400f + (slot % 5) * 64f, (team == 0 ? -2400f : 2400f) + (slot / 5) * 64f);

        public static Vector2 SafeDirection(Vector2 from, Vector2 to, Vector2 fallback) =>
            Simulation.SafeDirection(from, to, fallback, out _);

        public static Vector2 SafeForward(Unit unit) =>
            Simulation.SafeForward(unit);

        public static Vector2 ClampTeleportLocation(Unit hero, Vector2 target, float maxDistance) =>
            Simulation.ClampPointInRange(hero.Position, target, SafeForward(hero), maxDistance);

        public static bool TryTeleportHero(Simulation sim, Unit hero, Vector2 destination)
        {
            if (hero == null || !hero.IsAlive || hero.IsComboProtected || hero.IsAnchored || hero.IsTeleportLocked) return false;
            if (hero.Dash != null) sim.EndDash(hero, DashEnd.Interrupted);
            hero.Knockback = null;
            destination = sim.FindClearSpace(hero, sim.ClampBlink(hero.Position, destination));
            sim.DisplaceUnit(hero);
            hero.LastTeleportTick = sim.Tick;
            hero.Position = destination;
            hero.MoveTarget = null;
            return true;
        }

        static Vector2 ClampDestinationForHeroZone(Simulation sim, Unit hero, Vector2 destination)
        {
            bool sameZoneDest = sim.Nav != null && sim.Nav.IsLoaded
                && sim.Nav.IsWalkablePoint(destination.X, destination.Y)
                && sim.Nav.ZoneId(destination.X, destination.Y) == sim.Nav.ZoneId(hero.Position.X, hero.Position.Y);
            var anchor = sameZoneDest ? destination : hero.Position;
            return sim.ClampBlink(anchor, destination);
        }

        public static bool IsPermanentlyDead(Unit master) =>
            master != null && master.Kind == UnitKind.Master && MasterCoreAbility.Of(master)?.PermanentlyDead == true;

        public static bool IsExecutionLocked(Unit master) =>
            master != null && master.Kind == UnitKind.Master && MasterCoreAbility.Of(master)?.ExecutionLocked == true;

        public static bool Activate(Simulation sim, Unit master, float? duration, Vector2 destination)
        {
            if (sim == null || sim.IsMasterBlockedInMansionEvent(master)) return false;
            if (master == null || master.Kind != UnitKind.Master || master.MasterState != MasterState.Parked || IsPermanentlyDead(master)) return false;
            var hero = sim.GetMasterTargetHero(master);
            if (hero == null || !hero.IsAlive) return false;

            var core = MasterCoreAbility.Of(master);
            if (core == null) return false;

            destination = ClampDestinationForHeroZone(sim, hero, destination);

            master.MasterState = MasterState.Active;
            master.MasterCastFacingLocked = false;
            master.MoveTarget = null;
            SnapUnit(sim, master, destination);
            core.SetReturnTimer(duration);
            return true;
        }

        public static bool Manifest(Simulation sim, Unit master, float duration, Vector2 destination)
        {
            if (sim == null || sim.IsMasterBlockedInMansionEvent(master)) return false;
            if (master == null || master.Kind != UnitKind.Master || IsPermanentlyDead(master) || IsExecutionLocked(master)) return false;
            if (master.MasterState == MasterState.Downed || master.MasterState == MasterState.LenLastStand) return false;
            var hero = sim.GetMasterTargetHero(master);
            if (hero == null || !hero.IsAlive) return false;

            if (master.MasterState == MasterState.Parked)
                return Activate(sim, master, duration, destination);

            SnapUnit(sim, master, ClampDestinationForHeroZone(sim, hero, destination));
            var core = MasterCoreAbility.Of(master);
            if (core != null && core.HasReturnTimer)
                core.ExtendReturnTimer(duration);
            return true;
        }

        public static void ReturnWhenFree(Unit master)
        {
            var core = MasterCoreAbility.Of(master);
            if (master == null || master.MasterState != MasterState.Active || core == null || !core.HasReturnTimer) return;
            core.ExpireReturnNow();
        }

        public static bool ReturnToHolding(Simulation sim, Unit master)
        {
            if (master == null || master.Kind != UnitKind.Master || master.MasterState == MasterState.Downed || IsPermanentlyDead(master) || IsExecutionLocked(master)) return false;
            var core = MasterCoreAbility.Of(master);
            if (core == null) return false;

            if (master.Casting != null) sim.CancelCast(master, startCooldown: true);
            core.ClearTimers();
            StopMasterActions(sim, master);
            if (sim.IsAuthority)
            {
                sim.Dispel(master, strong: true, buffs: true, debuffs: true);
                master.modifiers.RemoveAll(m => m.RemovedOnMasterReturn);
            }
            else
            {
                master.modifiers.RemoveAll(m => m is InvisibleModifier || m.RemovedOnMasterReturn);
            }
            master.MasterState = MasterState.Parked;
            master.BaseTimeScale = 1f;
            sim.SyncTimeScales();
            SnapUnit(sim, master, core.HoldingPosition);
            return true;
        }

        public static void DownMaster(Simulation sim, Unit master)
        {
            if (master == null || master.Kind != UnitKind.Master) return;
            var core = MasterCoreAbility.Of(master);
            core?.ClearTimers();
            master.Health = 1f;
            master.MasterState = MasterState.Downed;
            if (master.Casting != null) sim.CancelCast(master, startCooldown: true);
            StopMasterActions(sim, master);
            if (sim.IsAuthority)
            {
                sim.Dispel(master, strong: true, buffs: true, debuffs: true);
                master.modifiers.Clear();
            }
            master.BaseTimeScale = 1f;
            sim.SyncTimeScales();
            core?.RecordFall(sim.Tick);
        }

        public static bool PrepareForExecution(Simulation sim, Unit master, Vector2 position, Vector2 facing)
        {
            if (sim == null || master == null || master.Kind != UnitKind.Master || IsPermanentlyDead(master)) return false;
            var core = MasterCoreAbility.Of(master);
            if (core == null) return false;

            if (master.Casting != null) sim.CancelCast(master, startCooldown: false);
            core.ClearTimers();
            StopMasterActions(sim, master);
            if (sim.IsAuthority)
            {
                sim.Dispel(master, strong: true, buffs: true, debuffs: true);
                master.modifiers.Clear();
            }
            master.MasterState = MasterState.Active;
            master.MasterIsLenCat = false;
            master.MasterCastFacingLocked = false;
            master.BaseTimeScale = 1f;
            core.ExecutionLocked = true;
            sim.SyncTimeScales();
            SnapUnit(sim, master, position);
            Simulation.Face(master, facing, instant: true);
            return true;
        }

        public static void ReleaseExecutionLock(Unit master)
        {
            if (master != null && master.Kind == UnitKind.Master && MasterCoreAbility.Of(master) is MasterCoreAbility core)
                core.ExecutionLocked = false;
        }

        public static void KillMasterPermanently(Simulation sim, Unit master)
        {
            if (sim == null || master == null || master.Kind != UnitKind.Master) return;
            DownMaster(sim, master);
            master.MasterMana = 0;
            if (MasterCoreAbility.Of(master) is MasterCoreAbility core)
            {
                core.ExecutionLocked = false;
                core.PermanentlyDead = true;
                SnapUnit(sim, master, core.HoldingPosition);
            }
        }

        public static void RevivePermanentDeath(Simulation sim, Unit master)
        {
            if (sim == null || master == null || master.Kind != UnitKind.Master) return;
            if (MasterCoreAbility.Of(master) is MasterCoreAbility core)
            {
                core.PermanentlyDead = false;
                core.ExecutionLocked = false;
                core.ClearTimers();
                master.MasterState = MasterState.Parked;
                master.Health = master.MaxHealth;
                master.MasterMana = master.MasterMaxMana;
                SnapUnit(sim, master, core.HoldingPosition);
            }
        }

        public static void StartLenLastStand(Simulation sim, Unit master, bool keepsHealth)
        {
            if (master == null || master.Kind != UnitKind.Master) return;
            var core = MasterCoreAbility.Of(master);
            if (core == null) return;

            if (master.Casting != null) sim.CancelCast(master, startCooldown: true);
            StopMasterActions(sim, master);
            if (sim.IsAuthority) sim.Dispel(master, strong: true, buffs: true, debuffs: true);
            master.MasterState = MasterState.LenLastStand;
            core.BeginLastStand(LenLastStandDuration, keepsHealth, sim.Tick);
        }

        public static bool StartLenLastStandAt(Simulation sim, Unit master, Vector2 position, Vector2 forward)
        {
            if (!Activate(sim, master, null, position)) return false;
            Simulation.Face(master, forward, instant: true);
            StartLenLastStand(sim, master, keepsHealth: true);
            return true;
        }

        public static void StopMasterActions(Simulation sim, Unit master)
        {
            if (master.Dash != null) sim.EndDash(master, DashEnd.Interrupted);
            LenCatDash.Of(master)?.ResetCombo();
            master.MoveTarget = null;
            master.Knockback = null;
            master.LockRemaining = 0f;
            master.MasterIsLenCat = false;
            master.MasterCastFacingLocked = false;
            master.MasterDirectFacingMove = false;
            master.ClearBufferedOrders();
            master.ClearPendingCast();
            master.modifiers.RemoveAll(m => m is InvisibleModifier);
        }

        internal static void SnapUnit(Simulation sim, Unit unit, Vector2 position)
        {
            sim.DisplaceUnit(unit);
            unit.SnapPosition(position, sim.Tick);
        }
    }

    /// <summary>Base class for Master abilities and Command Seals.</summary>
    public abstract class MasterAbilityBase : Ability
    {
        public int BaseManaCost { get; set; }
        public virtual bool IsCommonSeal => false;
        public virtual bool RequiresHeroUnstunned => false;
        public virtual bool BypassesMasterBusy => false;
        public virtual bool AppliesDuelTeamLockout => true;
        public override bool CenterRangeOnOwnerHero => false;

        public int ManaCost(Unit master) =>
            IsCommonSeal && master != null && master.MasterEmpowered ? Math.Max(0, BaseManaCost - 1) : BaseManaCost;

        /// <summary>Effective seal mana cost in the current match state (0 for Q/W/E/D during Classic Round 8/16 Duel).</summary>
        public int EffectiveManaCost(Simulation sim, Unit master) =>
            IsCommonSeal && sim != null && sim.Rounds.Duel.IsClassicFighting ? 0 : ManaCost(master);

        public override float EffectiveCooldown(Unit master)
        {
            float cd = IsCommonSeal && master?.Loadout == Loadouts.Ilyasviel ? Cooldown * 0.5f : Cooldown;
            return master != null ? cd * master.CooldownMultiplier : cd;
        }

        public override bool IsReadyFor(Simulation sim, Unit caster)
        {
            if (sim != null && caster != null && caster.Kind == UnitKind.Master)
            {
                if (sim.IsMasterAbilityLockedInDuel(caster, this)) return false;
                if (sim.Rounds.Duel.IsClassicFighting && MasterCoreAbility.Of(caster) is MasterCoreAbility core)
                {
                    if (AppliesDuelTeamLockout && core.DuelLockoutRemaining > Simulation.Epsilon) return false;
                    if (IsCommonSeal) return !core.IsDuelSealUsed(caster, this);
                }
            }
            return IsReady;
        }

        public override bool IsExhausted(Simulation sim, Unit caster) =>
            IsCommonSeal && sim != null && sim.Rounds.Duel.IsClassicFighting
            && MasterCoreAbility.Of(caster) is MasterCoreAbility core
            && core.IsDuelSealUsed(caster, this);

        public override void GetDisplayedCooldown(Simulation sim, Unit caster, out float remaining, out float total)
        {
            if (sim != null && sim.Rounds.Duel.IsClassicFighting && caster != null && caster.Kind == UnitKind.Master
                && MasterCoreAbility.Of(caster) is MasterCoreAbility core)
            {
                if (IsCommonSeal)
                {
                    if (!core.IsDuelSealUsed(caster, this) && core.DuelLockoutRemaining > Simulation.Epsilon)
                    {
                        remaining = core.DuelLockoutRemaining;
                        total = DuelState.AllyMasterLockoutDuration;
                        return;
                    }
                    remaining = 0f;
                    total = 0f;
                    return;
                }
                float cd = CooldownRemaining;
                float eff = EffectiveCooldown(caster);
                if (AppliesDuelTeamLockout && core.DuelLockoutRemaining > cd)
                {
                    remaining = core.DuelLockoutRemaining;
                    total = Math.Max(DuelState.AllyMasterLockoutDuration, cd > 0f ? eff : DuelState.AllyMasterLockoutDuration);
                    return;
                }
                remaining = cd;
                total = eff;
                return;
            }
            base.GetDisplayedCooldown(sim, caster, out remaining, out total);
        }

        internal void StartMasterCooldown(Simulation sim, Unit master, float elapsed = 0f)
        {
            if (IsCommonSeal && sim != null && sim.Rounds.Duel.IsClassicFighting)
            {
                if (!sim.Wtf) MasterCoreAbility.Of(master)?.MarkDuelSealUsed(master, this);
                return;
            }
            CooldownRemaining = sim.Wtf ? 0f : Math.Max(0f, EffectiveCooldown(master) - elapsed);
        }

        protected internal override void ApplyCompleteCooldown(Simulation sim, Unit caster) { }

        protected internal override void ApplyInterruptCooldown(Simulation sim, Unit caster, bool startCooldown, bool beforeCastStart = false)
        {
            if (startCooldown) StartMasterCooldown(sim, caster);
        }

        protected internal override bool CanCast(Simulation sim, Unit caster)
        {
            if (caster == null || caster.Kind != UnitKind.Master) return false;
            if (sim.IsMasterAbilityLockedInDuel(caster, this)) return false;
            if (caster.MasterState == MasterState.Downed || caster.IsSilenced) return false;
            if (!IsCommonSeal && caster.MasterState == MasterState.LenLastStand) return false;
            if (sim.Rounds.Duel.IsClassicFighting && MasterCoreAbility.Of(caster) is MasterCoreAbility duelCore)
            {
                if (AppliesDuelTeamLockout && duelCore.DuelLockoutRemaining > Simulation.Epsilon) return false;
                if (IsCommonSeal && duelCore.IsDuelSealUsed(caster, this)) return false;
            }
            var hero = sim.GetMasterTargetHero(caster);
            if (hero == null || !hero.IsAlive) return false;
            if (IsCommonSeal ? hero.AreSealsRevoked : hero.AreMasterAbilitiesRevoked) return false;
            if (RequiresHeroUnstunned && hero.IsStunned) return false;
            if (!sim.Wtf && caster.MasterMana < EffectiveManaCost(sim, caster)) return false;
            return ExtraCanCast(sim, caster, hero);
        }

        protected virtual bool ExtraCanCast(Simulation sim, Unit caster, Unit hero) => true;

        public override bool CanUseInCurrentState(Simulation sim, Unit caster)
        {
            if (caster == null || !IsReadyFor(sim, caster) || !CanCast(sim, caster)) return false;
            if (caster.IsStunned || caster.HasModifierActionBlocker) return false;
            if (BypassesMasterBusy) return true;
            return Simulation.CanAct(caster);
        }
    }

    /// <summary>Shared base for F-slot Master abilities with a cast timeline and immediate cooldown on start.</summary>
    public abstract class MasterCastAbility : MasterAbilityBase
    {
        protected internal override void OnCastStart(Simulation sim, Unit caster) =>
            base.StartMasterCooldown(sim, caster);

        internal new void StartMasterCooldown(Simulation sim, Unit master, float elapsed) =>
            CooldownRemaining = sim.Wtf ? 0f : Math.Min(CooldownRemaining, Math.Max(0f, EffectiveCooldown(master) - elapsed));

        protected internal override void ApplyInterruptCooldown(Simulation sim, Unit caster, bool startCooldown, bool beforeCastStart = false)
        {
            if (!startCooldown) CooldownRemaining = 0f;
            else if (beforeCastStart) base.StartMasterCooldown(sim, caster);
        }

        protected internal override void OnCastInterrupted(Simulation sim, Unit caster) =>
            MasterCore.ReturnWhenFree(caster);
    }

    /// <summary>Provision slot (passive) that also exposes the Master's Command Seal mana bar to the HUD.</summary>
    public class MasterProvisionPassive : Ability
    {
        public string MasterType { get; }
        public ShiroProjection ActiveProjection { get; internal set; }
        /// <summary>Rin upgrade toggle: when true, upgraded Zelretch skips combo (G) cooldown/usage refresh.</summary>
        public bool DisableZelretchComboRefresh { get; internal set; }
        public override bool IsPassive => true;
        internal override bool HasActiveForm => ActiveProjection != null;

        public MasterProvisionPassive(string masterType)
        {
            MasterType = masterType;
        }

        public static MasterProvisionPassive Of(Unit master)
        {
            if (master != null)
                for (int i = 0; i < master.Abilities.Count; i++)
                    if (master.Abilities[i] is MasterProvisionPassive p) return p;
            return null;
        }

        protected internal override Ability ActiveForm(Simulation sim, Unit caster) =>
            ActiveProjection != null && ActiveProjection.IsUnlocked(caster) ? (Ability)ActiveProjection : this;

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target) { }

        public override bool TryGetResourceBar(Unit caster, out ResourceBarState state)
        {
            if (caster == null || caster.Kind != UnitKind.Master || caster.MasterMaxMana <= 0)
            {
                state = default;
                return false;
            }
            state = new ResourceBarState(ResourceBarStyle.Seals, caster.MasterMana, caster.MasterMana, caster.MasterMaxMana, stepTick: 1f);
            return true;
        }

        internal override bool HasSnapshotState => DisableZelretchComboRefresh;
        internal override void WriteState(BinaryWriter w) => w.Write(DisableZelretchComboRefresh);
        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster) => DisableZelretchComboRefresh = r.ReadBoolean();
        internal override void ResetSnapshotState() => DisableZelretchComboRefresh = false;
    }

    /// <summary>Periodic +1 Command Seal mana timer on the hero's clock; exempt from WTF mode.</summary>
    public sealed class ManaRestoreAbility : Ability
    {
        public override bool IsPassive => true;
        internal override bool TicksOrdinaryCooldown => false;

        public static ManaRestoreAbility FromData(string masterLoadout)
        {
            float interval = MasterCore.ManaInterval(masterLoadout);
            return new ManaRestoreAbility { Cooldown = interval, CooldownRemaining = interval };
        }

        public static ManaRestoreAbility Of(Unit master)
        {
            if (master != null)
                for (int i = 0; i < master.Abilities.Count; i++)
                    if (master.Abilities[i] is ManaRestoreAbility mr) return mr;
            return null;
        }

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target) { }

        internal override void StepAbility(Simulation sim, Unit master, float masterDt, float heroDt)
        {
            if (Cooldown <= 0f || MasterCore.IsPermanentlyDead(master)) return;
            if (CooldownRemaining <= 0f) CooldownRemaining = Cooldown;
            CooldownRemaining -= heroDt;
            while (CooldownRemaining <= 1e-4f)
            {
                if (master.MasterMana < master.MasterMaxMana)
                    master.MasterMana = Math.Min(master.MasterMaxMana, master.MasterMana + 1);
                CooldownRemaining += Cooldown;
            }
        }
    }

    /// <summary>Hidden state holder on a Master unit: parking origin, active return timer, and Len's Last Dream.</summary>
    public sealed class MasterCoreAbility : Ability
    {
        public override bool IsPassive => true;
        public Vector2 HoldingPosition { get; internal set; }
        public bool HasReturnTimer { get; private set; }
        public float ReturnRemaining { get; private set; }
        public float LastStandRemaining { get; private set; }
        public bool KeepsHealth { get; private set; }
        public long LastFallTick { get; private set; } = -1;
        public int TotalManaSpent { get; internal set; }
        /// <summary>Bitmask of common seals (bits 0..3 = Q/W/E/D) already used by this Master during the current Round 8 Duel.</summary>
        public byte DuelSealUsedMask { get; internal set; }
        /// <summary>Remaining seconds of the 1 s anti-overlap lockout triggered when another allied Master acts during the Round 8 Duel.</summary>
        public float DuelLockoutRemaining { get; internal set; }
        /// <summary>True once this Master has been permanently killed for the rest of the match (never revives on round reset).</summary>
        public bool PermanentlyDead { get; internal set; }
        /// <summary>True while this Master is locked and invulnerable inside a scripted execution sequence.</summary>
        public bool ExecutionLocked { get; internal set; }
        /// <summary>Holy Grail shards devoured by this Master (e.g. Dark Sakura: +1 permanent max Seal per shard).</summary>
        public int DevouredGrailShards { get; internal set; }

        internal override bool BlocksActions(Unit caster) => ExecutionLocked;
        internal override bool BlocksOrder(Unit caster, Order order) => ExecutionLocked && order.Kind != OrderKind.Aim;
        internal override bool IsComboProtectedActive(Unit caster) => ExecutionLocked;
        internal override bool IgnoresStunDuringActive(Unit caster) => ExecutionLocked;
        internal override bool IsComboAnchoredActive(Unit caster) => ExecutionLocked;

        public bool IsDuelSealUsed(Unit master, Ability ability)
        {
            if (master == null || ability == null) return false;
            int idx = master.abilities.IndexOf(ability);
            return (uint)idx < 4u && (DuelSealUsedMask & (1 << idx)) != 0;
        }

        internal void MarkDuelSealUsed(Unit master, Ability ability)
        {
            if (master == null || ability == null) return;
            int idx = master.abilities.IndexOf(ability);
            if ((uint)idx < 4u) DuelSealUsedMask |= (byte)(1 << idx);
        }

        internal void ApplyDuelLockout(float duration)
        {
            if (duration > DuelLockoutRemaining) DuelLockoutRemaining = duration;
        }

        internal void ClearDuelState()
        {
            DuelSealUsedMask = 0;
            DuelLockoutRemaining = 0f;
        }

        public static MasterCoreAbility Of(Unit master)
        {
            if (master != null)
                for (int i = 0; i < master.Abilities.Count; i++)
                    if (master.Abilities[i] is MasterCoreAbility c) return c;
            return null;
        }

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target) { }

        internal void SetReturnTimer(float? duration)
        {
            HasReturnTimer = duration.HasValue;
            ReturnRemaining = duration ?? 0f;
        }

        internal void ExtendReturnTimer(float duration) =>
            ReturnRemaining = Math.Max(ReturnRemaining, duration);

        internal void ExpireReturnNow() => ReturnRemaining = 0f;

        internal void BeginLastStand(float duration, bool keepsHealth, long tick)
        {
            HasReturnTimer = false;
            ReturnRemaining = 0f;
            LastStandRemaining = duration;
            KeepsHealth = keepsHealth;
            LastFallTick = tick;
        }

        internal void RecordFall(long tick) => LastFallTick = tick;

        internal void ClearTimers()
        {
            HasReturnTimer = false;
            ReturnRemaining = 0f;
            LastStandRemaining = 0f;
            KeepsHealth = false;
        }

        internal void OnMasterDamaged(Simulation sim, Unit master)
        {
            if (master.MasterState == MasterState.LenLastStand)
            {
                if (!KeepsHealth || master.Health <= 1.0001f)
                    MasterCore.DownMaster(sim, master);
            }
            else if (master.MasterState == MasterState.Active && master.Health <= 1.0001f)
            {
                if (master.Loadout == Loadouts.Len)
                    MasterCore.StartLenLastStand(sim, master, keepsHealth: false);
                else
                    MasterCore.DownMaster(sim, master);
            }
        }

        internal override void StepAbility(Simulation sim, Unit master, float masterDt, float heroDt)
        {
            if (DuelLockoutRemaining > 0f)
            {
                float lockDt = Simulation.TickDt * sim.GlobalTimeScale;
                DuelLockoutRemaining = DuelLockoutRemaining - lockDt <= Simulation.Epsilon
                    ? 0f
                    : DuelLockoutRemaining - lockDt;
            }
            if (master.Loadout == Loadouts.Shiro) ShiroEvolution.Sync(sim, master);
            else if (master.Loadout == Loadouts.Len) LenPassive.Sync(sim, master);
            else if (master.Loadout == Loadouts.DarkSakura && sim.Rounds.UniversalShop
                && sim.Rounds.AngraMainyu.SakuraStage < AngraMainyuEventState.SandboxInitialStage)
                sim.SyncSakuraCount();
            if (PermanentlyDead || ExecutionLocked) return;
            if (master.MasterState == MasterState.LenLastStand)
            {
                LastStandRemaining = Math.Max(0f, LastStandRemaining - masterDt);
                if (LastStandRemaining <= 1e-4f && !master.PreventsMasterReturn)
                    MasterCore.ReturnToHolding(sim, master);
                return;
            }

            if (master.MasterState == MasterState.Active && HasReturnTimer)
            {
                ReturnRemaining = Math.Max(0f, ReturnRemaining - masterDt);
                if (ReturnRemaining <= 1e-4f && master.Casting == null && master.Dash == null
                    && master.LockRemaining <= 1e-4f && master.bufferedOrders.Count == 0
                    && !master.HasActionBlocker && !master.IsStunned && !master.PreventsMasterReturn)
                    MasterCore.ReturnToHolding(sim, master);
            }
        }

        internal override void OnRoundReset(Simulation sim, Unit master) => OnRoundStart(sim, master);

        internal void OnRoundStart(Simulation sim, Unit master)
        {
            ClearDuelState();
            ExecutionLocked = false;
            if (PermanentlyDead)
            {
                ClearTimers();
                master.MasterState = MasterState.Downed;
                master.Health = 1f;
                master.MasterMana = 0;
                MasterCore.SnapUnit(sim, master, HoldingPosition);
                return;
            }
            int extraMax = DevouredGrailShards + (master.Loadout == Loadouts.DarkSakura ? sim.Rounds.AngraMainyu.CurrentSealBonus : 0);
            int targetMax = MasterCore.MaxManaForRound(master.Loadout, sim.Rounds.RoundNumber, master.MasterUpgraded, extraMax);
            if (master.Loadout == Loadouts.Shiro)
            {
                if (!sim.Rounds.UniversalShop)
                    master.MasterMaxMana = targetMax;
                ShiroEvolution.Sync(sim, master);
                if (master.MasterMana > master.MasterMaxMana) master.MasterMana = master.MasterMaxMana;
            }
            else if (targetMax > 0 && targetMax != master.MasterMaxMana)
            {
                master.MasterMaxMana = targetMax;
                if (master.MasterMana > master.MasterMaxMana) master.MasterMana = master.MasterMaxMana;
            }
            if (master.Loadout == Loadouts.Len) LenPassive.Sync(sim, master);
            if (master.MasterState == MasterState.Downed)
            {
                master.MasterState = MasterState.Parked;
                ClearTimers();
                MasterCore.SnapUnit(sim, master, HoldingPosition);
            }
            else if (master.MasterState == MasterState.Active || master.MasterState == MasterState.LenLastStand)
            {
                if (master.Casting != null) sim.CancelCast(master, startCooldown: false);
                MasterCore.ReturnToHolding(sim, master);
            }
            master.Health = Math.Min(master.MaxHealth, master.Health + master.MaxHealth * 0.5f);
            master.MasterMana = Math.Min(master.MasterMaxMana, master.MasterMana + 1);
        }

        internal override bool HasSnapshotState => HoldingPosition != default || HasReturnTimer || ReturnRemaining != 0f
            || LastStandRemaining != 0f || KeepsHealth || LastFallTick != -1 || TotalManaSpent != 0
            || DuelSealUsedMask != 0 || DuelLockoutRemaining != 0f || PermanentlyDead || ExecutionLocked
            || DevouredGrailShards != 0;

        internal override void WriteState(BinaryWriter w)
        {
            w.Write(HoldingPosition.X);
            w.Write(HoldingPosition.Y);
            w.Write(HasReturnTimer);
            w.Write(ReturnRemaining);
            w.Write(LastStandRemaining);
            w.Write(KeepsHealth);
            w.Write(LastFallTick);
            w.Write(TotalManaSpent);
            w.Write(DuelSealUsedMask);
            w.Write(DuelLockoutRemaining);
            w.Write(PermanentlyDead);
            w.Write(ExecutionLocked);
            w.Write((ushort)Math.Clamp(DevouredGrailShards, 0, ushort.MaxValue));
        }

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            HoldingPosition = new Vector2(r.ReadSingle(), r.ReadSingle());
            HasReturnTimer = r.ReadBoolean();
            ReturnRemaining = r.ReadSingle();
            LastStandRemaining = r.ReadSingle();
            KeepsHealth = r.ReadBoolean();
            LastFallTick = r.ReadInt64();
            TotalManaSpent = r.ReadInt32();
            DuelSealUsedMask = r.ReadByte();
            DuelLockoutRemaining = r.ReadSingle();
            PermanentlyDead = r.ReadBoolean();
            ExecutionLocked = r.ReadBoolean();
            DevouredGrailShards = r.ReadUInt16();
            if (!Simulation.IsFinite(HoldingPosition)
                || !(ReturnRemaining >= 0f) || float.IsInfinity(ReturnRemaining)
                || !(LastStandRemaining >= 0f && LastStandRemaining <= MasterCore.LenLastStandDuration + 0.1f)
                || LastFallTick < -1 || LastFallTick > sim.Tick
                || TotalManaSpent < 0 || TotalManaSpent > 100000
                || (DuelSealUsedMask & ~0x0F) != 0
                || !(DuelLockoutRemaining >= 0f && DuelLockoutRemaining <= 10f) || float.IsNaN(DuelLockoutRemaining)
                || DevouredGrailShards > 100)
                throw new InvalidDataException("Bad master core state.");
        }

        internal override void ResetSnapshotState()
        {
            HoldingPosition = default;
            HasReturnTimer = false;
            ReturnRemaining = 0f;
            LastStandRemaining = 0f;
            KeepsHealth = false;
            LastFallTick = -1;
            TotalManaSpent = 0;
            DuelSealUsedMask = 0;
            DuelLockoutRemaining = 0f;
            PermanentlyDead = false;
            ExecutionLocked = false;
            DevouredGrailShards = 0;
        }
    }
}
