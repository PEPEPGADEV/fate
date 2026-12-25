using Fbt.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Fbt.View
{
    public sealed partial class PlayerInput
    {
        TriadRole lastTriadRole = TriadRole.None;
        int lastTriadActorId = -1;
        System.Numerics.Vector2 lastTriadAimPoint;
        int lastTriadAimTarget = -2;
        float nextTriadAimSendTime;

        public TriadRole LocalTriadRole { get; private set; }
        public int LocalTriadActorHeroId { get; private set; } = -1;

        bool TrySyncTriadCommandSelection(
            Simulation world, Unit own, Unit inspectedUnit, bool canCommandForeign,
            out Unit commandHero, out Unit controlled)
        {
            commandHero = null;
            controlled = null;
            Unit actorHero = own;
            if (canCommandForeign)
                actorHero = inspectedUnit.Kind == UnitKind.Master ? (world.GetHero(inspectedUnit) ?? own) : inspectedUnit;

            if (world == null || !world.Rounds.Duel.IsTriadArena
                || actorHero == null || (actorHero.Team != 0 && actorHero.Team != 1))
            {
                LocalTriadRole = TriadRole.None;
                LocalTriadActorHeroId = -1;
                return false;
            }

            var role = world.GetTriadRole(actorHero);
            var triadDuelist = world.GetTriadControlledHero(actorHero) ?? actorHero;
            var triadMaster = world.GetTriadControlledMaster(actorHero);
            LocalTriadRole = role;
            LocalTriadActorHeroId = actorHero.Id;
            commandHero = triadDuelist;
            bool useMaster = role == TriadRole.Hands && triadMaster != null
                && (controllingMaster || (canCommandForeign && inspectedUnit?.Kind == UnitKind.Master));
            controlled = useMaster ? triadMaster : triadDuelist;
            CanCommandInspected = canCommandForeign;
            CommandHeroId = actorHero.Id;
            IsCommandingMaster = controlled != null && controlled.Kind == UnitKind.Master;
            if (net != null) net.SelectedTestUnitId = canCommandForeign ? CommandHeroId : -1;
            return true;
        }

        bool SyncTriadArenaMasterState(Simulation world, Unit own, ref Unit master)
        {
            bool inTriadArenaNow = world != null && world.Rounds.Duel.IsTriadArena
                && own != null && (own.Team == 0 || own.Team == 1);
            if (!inTriadArenaNow)
            {
                lastTriadRole = TriadRole.None;
                lastTriadActorId = -1;
                return false;
            }

            SyncCommandSelectionState(world, own, master, out _, out _);
            var actorUnit = world.GetUnit(LocalTriadActorHeroId) ?? own;
            var triadMaster = world.GetTriadControlledMaster(actorUnit);
            if (LocalTriadActorHeroId != lastTriadActorId || LocalTriadRole != lastTriadRole)
            {
                lastTriadActorId = LocalTriadActorHeroId;
                lastTriadRole = LocalTriadRole;
                bool shouldMaster = LocalTriadRole == TriadRole.Hands && triadMaster != null
                    && !MasterCore.IsPermanentlyDead(triadMaster);
                if (controllingMaster != shouldMaster)
                {
                    controllingMaster = shouldMaster;
                    ClearAimAndHoverState();
                }
            }
            if (LocalTriadRole != TriadRole.Hands || triadMaster == null || MasterCore.IsExecutionLocked(triadMaster))
                controllingMaster = false;
            master = triadMaster;
            return true;
        }

        void HandleTriadSelectHeroBind(Simulation world, Unit own)
        {
            var triadDuelist = world.GetTriadControlledHero(own);
            if (controllingMaster)
            {
                controllingMaster = false;
                ClearAimAndHoverState();
            }
            else if (triadDuelist != null && views != null && followCam != null
                && views.Drawn(triadDuelist.Id, out _) is Transform tdTr && tdTr != null)
            {
                followCam.CenterOn(tdTr.position);
            }
            if (views != null && triadDuelist != null) views.FlashOrderRing(triadDuelist.Id, isEnemy: false);
        }

        void HandleTriadSelectMasterBind(Simulation world, Unit own, Unit master)
        {
            if (!controllingMaster)
            {
                controllingMaster = true;
                ClearAimAndHoverState();
            }
            else if (master.MasterState == MasterState.Active && views != null && followCam != null
                && views.Drawn(master.Id, out _) is Transform mTr && mTr != null)
            {
                followCam.CenterOn(mTr.position);
            }
            else if (world.GetTriadControlledHero(own) is Unit td && views != null && followCam != null
                && views.Drawn(td.Id, out _) is Transform tdTr && tdTr != null)
            {
                followCam.CenterOn(tdTr.position);
            }
        }

        void StreamTriadHandsCursor(Simulation world, Unit commandHero, System.Numerics.Vector2 point, Vector2 mousePos, bool forMaster)
        {
            int triadHoverId = HoverUnitUnderCursor(world, commandHero, mousePos);
            if ((point - lastTriadAimPoint).LengthSquared() >= 16f
                || triadHoverId != lastTriadAimTarget
                || Time.unscaledTime >= nextTriadAimSendTime)
            {
                lastTriadAimPoint = point;
                lastTriadAimTarget = triadHoverId;
                nextTriadAimSendTime = Time.unscaledTime + 0.05f;
                QueueCommandOrder(Order.Aim(point, triadHoverId).WithMaster(forMaster), continuous: true);
            }
        }

        bool IsTriadStopAllowed(Simulation world, bool forMaster) =>
            !world.Rounds.Duel.IsTriadArena
            || LocalTriadRole == TriadRole.Head
            || LocalTriadRole == TriadRole.Legs
            || (LocalTriadRole == TriadRole.Hands && forMaster);

        bool IsTriadAttackMoveAllowed(Simulation world, Unit controlled, bool forMaster) =>
            !world.Rounds.Duel.IsTriadArena
            || (LocalTriadRole == TriadRole.Legs && !forMaster)
            || (LocalTriadRole == TriadRole.Hands && forMaster && controlled.MasterIsLenCat);

        bool IsTriadRmbBlocked(Simulation world, Unit controlled, bool forMaster) =>
            world.Rounds.Duel.IsTriadArena
            && !((LocalTriadRole == TriadRole.Legs && !forMaster)
                || (LocalTriadRole == TriadRole.Hands && forMaster && controlled.MasterState == MasterState.Active));

        bool TryResolveTriadCommandBookTarget(
            Simulation world, Unit commandHero, Unit caster, Ability active, ICommandBookAbility cmdBook,
            int slot, System.Numerics.Vector2 point, out Unit resolvedTarget)
        {
            resolvedTarget = null;
            if (cmdBook.CastsAroundOwner(caster))
            {
                if (!cmdBook.HasAnyAreaTargetInRange(world, caster))
                {
                    if (cmdBook.HasAnyAreaEnemyOnCooldownInRange(world, caster, out float minCd))
                        NotifyRejected(slot, $"КД НА ЦЕЛЬ ({minCd:0.0} с)");
                    else
                        NotifyRejected(slot, "НЕТ ЦЕЛЕЙ В РАДИУСЕ");
                    return false;
                }
                return true;
            }
            int hId = world.ResolveTriadCastTargetId(caster, active, point, world.Rounds.Duel.TriadHoverTargetOf(commandHero.Team));
            var hTarget = hId >= 0 ? world.GetUnit(hId) : null;
            if (hTarget == null || !active.IsValidTarget(world, caster, CastTarget.On(hTarget)))
            {
                NotifyRejected(slot, "НЕТ ЦЕЛИ У РУК");
                return false;
            }
            resolvedTarget = hTarget;
            return true;
        }

        bool TryCastTriadOptionalUnitTarget(
            Simulation world, Unit commandHero, Unit caster, Unit anchorHero, Ability active,
            int index, System.Numerics.Vector2 point, bool forMaster)
        {
            int target = world.ResolveTriadCastTargetId(caster, active, point, world.Rounds.Duel.TriadHoverTargetOf(commandHero.Team));
            var unitTarget = target >= 0 ? world.GetUnit(target) : null;
            float range = active.RangeHintFor(caster);
            var rangeHero = anchorHero ?? commandHero;
            var origin = active.CenterRangeOnOwnerHero || (forMaster && caster.MasterState == MasterState.Parked) ? rangeHero.Position : caster.Position;
            if (unitTarget != null && active.IsValidTarget(world, caster, CastTarget.On(unitTarget))
                && (!caster.IsSkillOpponent(unitTarget) || range <= 0f || System.Numerics.Vector2.Distance(origin, unitTarget.Position) <= range))
            {
                QueueCommandOrder(Order.CastOn(index, target, point).WithMaster(forMaster));
                if (views != null) views.FlashOrderRing(target, isEnemy: commandHero.IsSkillOpponent(unitTarget));
                return true;
            }
            return false;
        }
    }
}
