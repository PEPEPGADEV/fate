using System;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    /// <summary>
    /// Local-only vanish modifier placed on the hidden possessor inside a victim's forked
    /// <see cref="DelusionIllusionWorld"/> so the possessor never appears alive on screen during the hallucination
    /// while remaining alive on the top bar.
    /// </summary>
    internal sealed class DelusionPhantomBanishModifier : Modifier
    {
        public override bool HidesFromMap => true;
        public override bool GrantsUncancelableInvisibility => true;
        public override bool IgnoresTrueSight => true;
        public override bool CanDispel(bool strong, bool buffs, bool debuffs) => false;
    }

    /// <summary>
    /// Client-side forked authoritative <see cref="Simulation"/> sandbox for a hero trapped inside a local
    /// delusion illusion (<see cref="Modifier.GrantsLocalDelusionIllusion"/>):
    /// forks exact world state on entry, strips possession state so the victim seamlessly continues moving,
    /// casting skills, and seeing combat locally at 60 Hz while real inputs are ignored by the server;
    /// shatters back to the authoritative world the instant possession ends.
    /// </summary>
    public sealed class DelusionIllusionWorld
    {
        Simulation illusionSim = new Simulation(isAuthority: true);
        readonly MemoryStream forkBuffer = new MemoryStream(4096);
        BinaryWriter forkWriter;
        BinaryReader forkReader;
        bool active;
        int targetUnitId = -1;
        int possessorUnitId = -1;
        byte sessionId;
        int lastSourceRound = -1;
        uint transitionVersion;
        bool lastEntered;
        float decayRemaining = float.PositiveInfinity;
        float decayLeadTime;
        long lastAuthSyncTick = -1;

        public bool Active => active;
        public Simulation World => illusionSim;
        public uint TransitionVersion => transitionVersion;
        public bool LastTransitionEntered => lastEntered;
        public int TargetUnitId => targetUnitId;
        public int PossessorUnitId => possessorUnitId;
        /// <summary>0..1 decay intensity during the final lead window before the delusion illusion shatters.</summary>
        public float CollapseProgress
        {
            get
            {
                if (!active || decayLeadTime <= 1e-4f || decayRemaining >= decayLeadTime)
                    return 0f;
                return Math.Clamp(1f - decayRemaining / decayLeadTime, 0f, 1f);
            }
        }

        public MapNavGrid Nav
        {
            get => illusionSim.Nav;
            set
            {
                var unwrapped = value?.BaseGrid;
                if (!ReferenceEquals(illusionSim.Nav?.BaseGrid, unwrapped))
                    illusionSim.ReleaseDynamicOverlay();
                illusionSim.Nav = value;
            }
        }

        public void ReleaseDynamicOverlay() => illusionSim.ReleaseDynamicOverlay();

        public void Clear()
        {
            if (active)
            {
                active = false;
                lastEntered = false;
                transitionVersion++;
            }
            targetUnitId = -1;
            possessorUnitId = -1;
            sessionId = 0;
            lastSourceRound = -1;
            decayRemaining = float.PositiveInfinity;
            decayLeadTime = 0f;
            lastAuthSyncTick = -1;
            var nav = illusionSim.Nav;
            illusionSim.ReleaseDynamicOverlay();
            illusionSim = new Simulation(isAuthority: true) { Nav = nav };
        }

        /// <summary>
        /// Synchronizes illusion lifetime against <paramref name="authoritativeWorld"/> for <paramref name="ownUnitId"/>.
        /// Returns true whenever illusion active state starts, restarts, or exits.
        /// </summary>
        public bool Sync(Simulation authoritativeWorld, int ownUnitId)
        {
            if (authoritativeWorld == null || ownUnitId < 0
                || (authoritativeWorld.Rounds.Enabled && authoritativeWorld.Rounds.MatchEnded))
            {
                if (!active) return false;
                Clear();
                return true;
            }

            var realOwn = authoritativeWorld.GetUnit(ownUnitId);
            int realPossessorId = -1;
            byte realSessionId = 0;
            float realDecayRemaining = float.PositiveInfinity;
            float realDecayLead = 0f;
            bool wantIllusion = realOwn != null
                && realOwn.IsAlive
                && realOwn.TryGetLocalDelusionIllusion(out realPossessorId, out realSessionId, out realDecayRemaining, out realDecayLead);

            if (!wantIllusion)
            {
                if (!active) return false;
                Clear();
                return true;
            }

            int roundNum = authoritativeWorld.Rounds.Enabled ? authoritativeWorld.Rounds.RoundNumber : 0;
            bool needFork = !active
                || targetUnitId != ownUnitId
                || possessorUnitId != realPossessorId
                || sessionId != realSessionId
                || lastSourceRound != roundNum;

            if (needFork)
            {
                ForkFrom(authoritativeWorld, ownUnitId, realPossessorId, realSessionId, roundNum);
                decayRemaining = realDecayRemaining;
                decayLeadTime = realDecayLead;
                lastAuthSyncTick = authoritativeWorld.Tick;
                return true;
            }

            decayLeadTime = realDecayLead;
            if (authoritativeWorld.Tick != lastAuthSyncTick || float.IsInfinity(decayRemaining))
            {
                decayRemaining = float.IsInfinity(decayRemaining)
                    ? realDecayRemaining
                    : Math.Min(decayRemaining, realDecayRemaining);
                lastAuthSyncTick = authoritativeWorld.Tick;
            }
            illusionSim.Paused = authoritativeWorld.Paused;
            illusionSim.PauseTeam = authoritativeWorld.PauseTeam;
            return false;
        }

        void ForkFrom(Simulation authoritativeWorld, int ownUnitId, int realPossessorId, byte realSessionId, int roundNum)
        {
            forkWriter ??= new BinaryWriter(forkBuffer, System.Text.Encoding.UTF8, leaveOpen: true);
            forkReader ??= new BinaryReader(forkBuffer, System.Text.Encoding.UTF8, leaveOpen: true);

            forkBuffer.SetLength(0);
            forkBuffer.Position = 0;
            authoritativeWorld.WriteState(forkWriter, includeHistory: false, includeDeathRecap: false, includeInterpTrailer: false);
            forkWriter.Flush();

            forkBuffer.Position = 0;
            if (!ReferenceEquals(illusionSim.Nav?.BaseGrid, authoritativeWorld.Nav?.BaseGrid))
                illusionSim.Nav = authoritativeWorld.Nav;
            illusionSim.ReadState(forkReader);
            illusionSim.Paused = authoritativeWorld.Paused;
            illusionSim.PauseTeam = authoritativeWorld.PauseTeam;

            // Strip possession/illusion state on the victim inside the local sandbox so everything works seamlessly.
            var illOwn = illusionSim.GetUnit(ownUnitId);
            if (illOwn != null)
            {
                for (int i = illOwn.modifiers.Count - 1; i >= 0; i--)
                    if (illOwn.modifiers[i].GrantsLocalDelusionIllusion || illOwn.modifiers[i].PossessorHeroId >= 0)
                        illOwn.modifiers.RemoveAt(i);
            }

            // Keep the possessor hidden inside the illusion so they never materialize prematurely in front of the victim.
            var illPossessor = illusionSim.GetUnit(realPossessorId);
            if (illPossessor != null)
            {
                illusionSim.ForceEndHeroCombos(illPossessor);
                illusionSim.IssueStop(illPossessor);
                illPossessor.ClearBufferedOrders();
                illusionSim.CancelCast(illPossessor, startCooldown: false);
                if (illPossessor.Dash != null)
                    illusionSim.EndDash(illPossessor, DashEnd.Interrupted);
                illPossessor.modifiers.Add(new DelusionPhantomBanishModifier
                {
                    Parent = illPossessor,
                    Caster = illPossessor,
                    Remaining = 30f,
                });
            }

            active = true;
            targetUnitId = ownUnitId;
            possessorUnitId = realPossessorId;
            sessionId = realSessionId;
            lastSourceRound = roundNum;
            lastEntered = true;
            transitionVersion++;
        }

        /// <summary>
        /// Steps the local illusion simulation by one 60 Hz tick with the victim's own input order while
        /// mirroring free movement of other real-world heroes so the fight keeps looking alive.
        /// </summary>
        public void StepTick(Simulation authoritativeWorld, Order localOrder)
        {
            if (!active || authoritativeWorld == null || authoritativeWorld.IsSimulationPaused)
                return;

            illusionSim.Paused = authoritativeWorld.Paused;
            illusionSim.PauseTeam = authoritativeWorld.PauseTeam;

            var illOwn = illusionSim.GetUnit(targetUnitId);
            if (illOwn != null && localOrder.Kind != OrderKind.None)
                illusionSim.Apply(illOwn, localOrder);

            MirrorOtherUnitMovement(authoritativeWorld);
            illusionSim.Step();
            if (!float.IsInfinity(decayRemaining))
                decayRemaining = Math.Max(0f, decayRemaining - Simulation.TickDt);
        }

        void MirrorOtherUnitMovement(Simulation realWorld)
        {
            var illUnits = illusionSim.Units;
            int count = illUnits.Count;
            for (int i = 0; i < count; i++)
            {
                var u = illUnits[i];
                if (u.Id == targetUnitId || u.Id == possessorUnitId) continue;
                if (u.Kind != UnitKind.Hero || !u.IsAlive || u.IsHiddenFromMap) continue;
                if (u.Casting != null || u.Dash != null || u.Knockback != null || u.LockRemaining > 0f
                    || Simulation.IsEffectivelyStunned(u) || u.IsRooted || u.HasActionBlocker)
                    continue;

                var realU = realWorld.GetUnit(u.Id);
                if (realU == null || !realU.IsAlive || realU.IsHiddenFromMap) continue;

                if (realU.MoveTarget.HasValue)
                {
                    Vector2 goal = realU.MoveTarget.Value;
                    if (!u.MoveTarget.HasValue || Vector2.DistanceSquared(u.MoveTarget.Value, goal) > 48f * 48f)
                        illusionSim.IssueMove(u, goal);
                }
                else if (Vector2.DistanceSquared(u.Position, realU.Position) > 90f * 90f)
                {
                    illusionSim.IssueMove(u, realU.Position);
                }
            }
        }
    }
}
