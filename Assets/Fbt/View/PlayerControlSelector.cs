using Fbt.Core;

namespace Fbt.View
{
    /// <summary>
    /// Owns local unit-control selection state for <see cref="PlayerInput"/>:
    /// Hero vs paired Master vs active controllable companion (e.g. Dark Sakura's Corrupted Servant)
    /// and inspected foreign unit, including auto-selection on fresh companion spawn and auto-return on death.
    /// </summary>
    internal sealed class PlayerControlSelector
    {
        public bool ControllingMaster;
        public bool ControllingCompanion;
        public int InspectedUnitId = -1;
        public int LastAutoSelectedCompanionId = -1;

        public bool CanCommandInspected { get; private set; }
        public int CommandHeroId { get; private set; } = -1;
        public bool IsCommandingMaster { get; private set; }
        public bool IsCommandingCompanion { get; private set; }

        public void SetTriadState(bool canCommandInspected, int commandHeroId, bool commandingMaster)
        {
            CanCommandInspected = canCommandInspected;
            CommandHeroId = commandHeroId;
            IsCommandingMaster = commandingMaster;
            IsCommandingCompanion = false;
        }

        public void Sync(
            Simulation world,
            Unit own,
            Unit master,
            bool canCommandForeign,
            Unit inspectedUnit,
            out Unit commandHero,
            out Unit controlled)
        {
            commandHero = own;
            var possessed = own != null && world != null ? world.GetPossessedUnit(own) : null;
            if (possessed != null && possessed.IsAlive)
            {
                ControllingMaster = false;
                ControllingCompanion = false;
                InspectedUnitId = -1;
                commandHero = possessed;
                controlled = possessed;
                CanCommandInspected = false;
                CommandHeroId = possessed.Id;
                IsCommandingMaster = false;
                IsCommandingCompanion = false;
                return;
            }
            var companion = own != null && world != null ? world.GetControlledCompanion(own) : null;
            if (companion == null || !companion.IsAlive)
            {
                ControllingCompanion = false;
                LastAutoSelectedCompanionId = -1;
            }
            else if (!canCommandForeign && !world.Rounds.Duel.IsTriadArena && companion.Id != LastAutoSelectedCompanionId)
            {
                LastAutoSelectedCompanionId = companion.Id;
                if (own == null || !own.IsComboProtected)
                {
                    ControllingCompanion = true;
                    ControllingMaster = false;
                    InspectedUnitId = -1;
                }
            }

            controlled = ControllingCompanion && companion != null && companion.IsAlive
                ? companion
                : (ControllingMaster && master != null ? master : own);

            if (canCommandForeign && inspectedUnit != null)
            {
                if (inspectedUnit.Kind == UnitKind.Master)
                {
                    commandHero = world?.GetHero(inspectedUnit) ?? own;
                    controlled = inspectedUnit;
                }
                else
                {
                    commandHero = inspectedUnit;
                    controlled = inspectedUnit;
                }
            }

            if (world != null && commandHero != null && !(canCommandForeign && inspectedUnit?.Kind == UnitKind.Master)
                && world.GetDrivenVehicle(commandHero) is Unit drivenVehicle)
                controlled = drivenVehicle;

            CanCommandInspected = canCommandForeign;
            CommandHeroId = commandHero?.Id ?? -1;
            IsCommandingMaster = controlled != null && controlled.Kind == UnitKind.Master;
            IsCommandingCompanion = !canCommandForeign && controlled != null && companion != null && controlled.Id == companion.Id;
        }

        public Unit ResolveControlled(Simulation world, Unit commandHero)
        {
            if (world == null || commandHero == null) return null;
            if (world.GetPossessedUnit(commandHero) is Unit possessed && possessed.IsAlive)
                return possessed;
            if (CanCommandInspected && InspectedUnitId >= 0 && world.GetUnit(InspectedUnitId) is Unit insp)
                return world.GetDrivenVehicle(insp) ?? insp;
            if (world.GetDrivenVehicle(commandHero) is Unit driven) return driven;
            if (ControllingCompanion && world.GetControlledCompanion(commandHero) is Unit comp && comp.IsAlive)
                return comp;
            return ControllingMaster ? world.GetMaster(commandHero) ?? commandHero : commandHero;
        }

        public bool TrySetMaster(bool value, out bool clearedInspect, out bool clearedCompanion)
        {
            clearedInspect = InspectedUnitId >= 0;
            clearedCompanion = ControllingCompanion;
            InspectedUnitId = -1;
            ControllingCompanion = false;
            if (ControllingMaster == value && !clearedInspect && !clearedCompanion) return false;
            ControllingMaster = value;
            return true;
        }

        public bool TrySetCompanion(bool value)
        {
            bool clearedInspect = InspectedUnitId >= 0;
            InspectedUnitId = -1;
            if (value) ControllingMaster = false;
            if (ControllingCompanion == value && !clearedInspect) return false;
            ControllingCompanion = value;
            return true;
        }

        public bool TryToggleControl(Simulation world, Unit own, TriadRole triadRole, out int newInspectId)
        {
            newInspectId = -2;
            if (world != null && own != null && world.GetPossessedUnit(own) != null)
                return false;
            if (world != null && world.Rounds.Duel.IsTriadArena)
            {
                if (triadRole != TriadRole.Hands) return false;
                ControllingMaster = !ControllingMaster;
                return true;
            }
            if (CanCommandInspected)
            {
                if (world != null)
                {
                    var sel = world.GetUnit(InspectedUnitId);
                    if (sel?.Kind == UnitKind.Hero && world.GetMaster(sel) is Unit foreignMaster)
                        newInspectId = foreignMaster.Id;
                    else if (sel?.Kind == UnitKind.Master && world.GetHero(sel) is Unit foreignHero)
                        newInspectId = foreignHero.Id;
                }
                return false;
            }
            var companion = own != null && world != null ? world.GetControlledCompanion(own) : null;
            if (companion != null && companion.IsAlive)
            {
                if (!ControllingMaster && !ControllingCompanion) return TrySetCompanion(true);
                if (ControllingCompanion) return TrySetMaster(true, out _, out _);
                return TrySetMaster(false, out _, out _);
            }
            return TrySetMaster(!ControllingMaster, out _, out _);
        }

        public void ResetAll()
        {
            InspectedUnitId = -1;
            ControllingMaster = false;
            ControllingCompanion = false;
            LastAutoSelectedCompanionId = -1;
        }
    }
}
