using System;
using System.IO;
using Fbt.Core;
using UnityEngine;
using Vec2 = System.Numerics.Vector2;

namespace Fbt.Net
{
    public sealed partial class GameNet
    {
        bool CanRunSoloTest() => CanPreview && CurrentLobbyPhase == LobbyPhase.InMatch
            && server != null && Client != null && players.Count == 1 && players[0].Unit != null;

        public bool RunSoloTest(Func<Simulation, Unit, bool> action)
        {
            if (!CanRunSoloTest() || action == null) return false;
            SyncDummyControlledUnit();
            if (!action(server, players[0].Unit)) return false;
            if (players[0].Unit == players[0].HomeUnit)
            {
                if (players[0].Unit != null) players[0].HeroLoadout = players[0].Unit.Loadout;
                if (server.GetMaster(players[0].Unit) is Unit m) players[0].MasterLoadout = m.Loadout;
            }
            RefreshTestControl(players[0]);
            return true;
        }

        public bool RunSoloTest(Action<Simulation, Unit> action) =>
            action != null && RunSoloTest((sim, unit) => { action(sim, unit); return true; });

        public bool SpawnTestEnemy(string loadout, string masterLoadout = null)
        {
            if (!CanRunSoloTest() || Client.OwnUnit == null || Loadouts.HeroKey(loadout) == null) return false;
            var home = players[0].HomeUnit;
            if (home == null) return false;
            var position = home.Position + new Vec2(450f, 150f * Math.Max(0, CountHeroes() - 1));
            if (server.Nav != null && server.Nav.IsLoaded)
            {
                ushort comp = server.Nav.ComponentId(home.Position.X, home.Position.Y);
                byte zone = server.Nav.ZoneId(home.Position.X, home.Position.Y);
                position = server.Nav.NearestFreeInComponent(position, comp, zone);
            }
            string master = Loadouts.IsMaster(masterLoadout) ? masterLoadout : SelectedMaster;
            var enemy = SpawnHero(home.Team == 0 ? 1 : 0, position, loadout, master);
            if (server.Rounds.Enabled) enemy.Gold = RoundState.RoundGold;
            Simulation.Face(enemy, home.Position - position, instant: true);
            RefreshTestControl(players[0]);
            return true;
        }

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
            {
                var playable = Loadouts.PlayableHeroes;
                string enemyLoadout = playable.Count > 1 && players[0].HomeUnit.Loadout == playable[0] ? playable[1] : playable[0];
                SpawnTestEnemy(enemyLoadout, SelectedMaster);
            }
            server.Dummy.Enabled = enabled;
            RefreshTestControl(players[0]);
            return true;
        }

        void SyncDummyControlledUnit()
        {
            if (server != null && players.Count > 0 && players[0].Unit != null)
                server.Dummy.ControlledUnitId = players[0].Unit.Id;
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
            player.Unit = unit;
            SyncDummyControlledUnit();
            RefreshTestControl(player);
        }

        void RefreshTestControl(Player player)
        {
            queuedOrders.Clear();
            stateBuffer.SetLength(0);
            stateWriter ??= new BinaryWriter(stateBuffer, System.Text.Encoding.UTF8, leaveOpen: true);
            server.WriteState(stateWriter);
            stateWriter.Flush();
            int unitId = player.Unit != null ? player.Unit.Id : -1;
            uint discarded = Client.ResetControl(stateBuffer.ToArray(), unitId, Time.timeAsDouble);
            player.Inputs.DiscardThrough(discarded);
            clientMatchEpoch = serverMatchEpoch;
            hasClientMatchEpoch = true;
            lastServerSnapshotTick = server.Tick;
            SnapshotApplied?.Invoke();
        }
    }
}
