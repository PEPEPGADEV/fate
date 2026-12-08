using System;
using System.Collections.Generic;
using System.IO;
using Fbt.Core;
using UnityEngine;
using Vec2 = System.Numerics.Vector2;

namespace Fbt.Net
{
    public sealed partial class GameNet
    {
        public int SelectedTestUnitId { get; set; } = -1;
        readonly List<(int UnitId, ClientOrderQueue Queue)> soloUnitOrders = new List<(int, ClientOrderQueue)>();

        bool CanRunSoloTest() => CanPreview && CurrentLobbyPhase == LobbyPhase.InMatch
            && server != null && Client != null && players.Count == 1 && players[0].Unit != null;

        void ResetSoloTestSelection()
        {
            soloUnitOrders.Clear();
            SelectedTestUnitId = -1;
        }

        bool TryQueueSoloUnitOrder(Order order, bool continuous, int commandUnitId)
        {
            if (commandUnitId < 0 || !CanRunSoloTest() || players[0].Unit == null || commandUnitId == players[0].Unit.Id)
                return false;
            for (int i = 0; i < soloUnitOrders.Count; i++)
            {
                if (soloUnitOrders[i].UnitId == commandUnitId)
                {
                    soloUnitOrders[i].Queue.Enqueue(order, continuous);
                    return true;
                }
            }
            var queue = new ClientOrderQueue();
            queue.Enqueue(order, continuous);
            soloUnitOrders.Add((commandUnitId, queue));
            return true;
        }

        void ApplySoloUnitOrders()
        {
            if (!CanRunSoloTest())
            {
                if (soloUnitOrders.Count > 0) soloUnitOrders.Clear();
                return;
            }
            for (int i = 0; i < soloUnitOrders.Count; i++)
            {
                var (unitId, queue) = soloUnitOrders[i];
                var ord = queue.DequeueTick();
                if (ord.Kind != OrderKind.None && server.GetUnit(unitId) is Unit targetUnit)
                    server.Apply(targetUnit, ord);
            }
        }

        Unit ResolveSoloActionUnit(Player player)
        {
            if (CanRunSoloTest() && SelectedTestUnitId >= 0 && server.GetUnit(SelectedTestUnitId) is Unit sel)
            {
                if (sel.Kind == UnitKind.Hero) return sel;
                if (sel.Kind == UnitKind.Master && server.GetHero(sel) is Unit selHero) return selHero;
            }
            return player.Unit;
        }

        public bool RunSoloTest(Func<Simulation, Unit, bool> action)
        {
            if (!CanRunSoloTest() || action == null) return false;
            SyncDummyControlledUnit();
            var target = ResolveSoloActionUnit(players[0]);
            if (!action(server, target)) return false;
            if (target == players[0].HomeUnit)
            {
                if (target != null) players[0].HeroLoadout = target.Loadout;
                if (server.GetMaster(target) is Unit m) players[0].MasterLoadout = m.Loadout;
            }
            RefreshTestControl(players[0]);
            return true;
        }

        public bool RunSoloTest(Action<Simulation, Unit> action) =>
            action != null && RunSoloTest((sim, unit) => { action(sim, unit); return true; });

        static string PickDefaultEnemyLoadout() => Loadouts.Zenitsu;

        Unit SpawnHeroInFrontOf(Unit home, int team, string loadout, string masterLoadout = null)
        {
            var forward = Simulation.SafeForward(home);
            var side = new Vec2(-forward.Y, forward.X);
            int extraIndex = Math.Max(0, CountHeroes() - 1);
            float sideOffset = extraIndex == 0 ? 0f : (((extraIndex & 1) == 1 ? 1f : -1f) * 150f * ((extraIndex + 1) / 2));
            bool ally = team == home.Team;
            var position = home.Position + forward * (ally ? 200f : 400f) + side * sideOffset;
            if (server.Nav != null && server.Nav.IsLoaded)
            {
                ushort comp = server.Nav.ComponentId(home.Position.X, home.Position.Y);
                byte zone = server.Nav.ZoneId(home.Position.X, home.Position.Y);
                position = server.Nav.NearestFreeInComponent(position, comp, zone);
            }
            string master = Loadouts.IsMaster(masterLoadout) ? masterLoadout : SelectedMaster;
            var spawned = SpawnHero(team, position, loadout, master);
            if (server.Rounds.Enabled) spawned.Gold = server.ComputeGoldGain(spawned, RoundState.RoundGold);
            Simulation.Face(spawned, ally ? forward : home.Position - position, instant: true);
            if (server.Dummy.EnemyCombatLevel != TrainingLevelMode.Auto)
                server.Dummy.SyncEnemyCombatLevels(server);
            return spawned;
        }

        Unit SpawnEnemyInFrontOf(Unit home, string loadout, string masterLoadout = null) =>
            SpawnHeroInFrontOf(home, home.Team == 0 ? 1 : 0, loadout, masterLoadout);

        void SetupDefaultSoloTraining()
        {
            if (server == null || !CanPreview || players.Count != 1 || players[0].HomeUnit == null) return;
            server.Rounds.NoTimeLimit = true;
            SyncDummyControlledUnit();
            if (CountHeroes() < 2)
                SpawnEnemyInFrontOf(players[0].HomeUnit, PickDefaultEnemyLoadout(), SelectedMaster);
            server.Dummy.Enabled = true;
            server.Dummy.InfiniteHp = true;
        }

        bool SpawnTestHero(string loadout, bool ally, string masterLoadout)
        {
            if (!CanRunSoloTest() || Client.OwnUnit == null || Loadouts.HeroKey(loadout) == null) return false;
            var home = players[0].HomeUnit;
            if (home == null) return false;
            int team = ally ? home.Team : (home.Team == 0 ? 1 : 0);
            SpawnHeroInFrontOf(home, team, loadout, masterLoadout);
            RefreshTestControl(players[0]);
            return true;
        }

        public bool SpawnTestEnemy(string loadout, string masterLoadout = null) =>
            SpawnTestHero(loadout, ally: false, masterLoadout);

        public bool SpawnTestAlly(string loadout, string masterLoadout = null) =>
            SpawnTestHero(loadout, ally: true, masterLoadout);

        public bool SelectTestHero(int unitId)
        {
            if (!CanRunSoloTest()) return false;
            var unit = server.GetUnit(unitId);
            if (unit == null || unit.Kind != UnitKind.Hero || !unit.IsAlive || unit.Loadout == null) return false;
            if (players[0].Unit != unit) SwitchTestHero(players[0], unit);
            return true;
        }

        public bool RestoreTestHeroes() => RunSoloTest((sim, _) => sim.RestoreTrainingUnits());

        public bool SetTestDummyEnabled(bool enabled)
        {
            if (!CanRunSoloTest()) return false;
            SyncDummyControlledUnit();
            if (enabled && CountHeroes() < 2 && players[0].HomeUnit != null)
                SpawnEnemyInFrontOf(players[0].HomeUnit, PickDefaultEnemyLoadout(), SelectedMaster);
            server.Dummy.Enabled = enabled;
            server.Dummy.SyncEnemyCombatLevels(server);
            RefreshTestControl(players[0]);
            return true;
        }

        void SyncDummyControlledUnit()
        {
            if (server != null && players.Count > 0 && (players[0].Unit ?? players[0].HomeUnit) is Unit controlled)
                server.Dummy.ControlledUnitId = controlled.Id;
        }

        public bool TestNoTimeLimit
        {
            get => server != null && server.Rounds.NoTimeLimit;
            set => RunSoloTest((sim, _) =>
            {
                if (sim.Rounds.NoTimeLimit == value) return false;
                sim.Rounds.NoTimeLimit = value;
                return true;
            });
        }

        int CountHeroes()
        {
            int count = 0;
            if (server != null)
                for (int i = 0; i < server.Units.Count; i++)
                    if (server.Units[i].Kind == UnitKind.Hero) count++;
            return count;
        }

        void SwitchTestHero(Player player, Unit unit)
        {
            SelectedTestUnitId = -1;
            player.Unit = unit;
            server.Dummy.ClearDummyDefense(unit);
            SyncDummyControlledUnit();
            server.Dummy.SyncEnemyCombatLevels(server);
            RefreshTestControl(player);
        }

        void RefreshTestControl(Player player)
        {
            if (Client == null || server == null || player == null) return;
            queuedOrders.Clear();
            soloUnitOrders.Clear();
            stateBuffer.SetLength(0);
            stateWriter ??= new BinaryWriter(stateBuffer, System.Text.Encoding.UTF8, leaveOpen: true);
            server.WriteState(stateWriter, includeHistory: false);
            stateWriter.Flush();
            int unitId = player.Unit != null ? player.Unit.Id : -1;
            uint discarded = Client.ResetControl(stateBuffer.ToArray(), unitId, NetNowSeconds);
            player.Inputs.DiscardThrough(discarded);
            clientMatchEpoch = serverMatchEpoch;
            hasClientMatchEpoch = true;
            lastServerSnapshotTick = server.Tick;
            try { SnapshotApplied?.Invoke(); }
            catch (Exception ex) { Debug.LogException(ex); }
        }
    }
}
