using Fbt.Core;
using Fbt.Net;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Fbt.View
{
    public sealed partial class PlayerInput
    {
        void UpdateOverlays(Simulation world, Unit own, Unit caster, System.Collections.Generic.IReadOnlyList<int> slots,
            GameSettings settings, Vector2 mousePos, bool overWorld, bool worldInput, System.Numerics.Vector2 point)
        {
            if (hud == null) return;
            if (world == null || own == null || caster == null || !own.IsAlive || hud.LobbyBlocking)
            {
                hud.ClearRangeCircle();
                hud.ClearCursorRing();
                hud.ClearAimReticle();
                hud.ClearHoverRing();
                return;
            }

            // Hover unit highlight ring
            if (overWorld && settings.HoverHighlight)
            {
                int hoveredId = TargetUnderCursor(mousePos, -1);
                if (hoveredId >= 0 && world.GetUnit(hoveredId) is Unit hoveredUnit)
                {
                    var remoteUnit = net.Client?.Remote.World.GetUnit(hoveredId);
                    var shownUnit = hoveredUnit.Id == own.Id ? hoveredUnit : (remoteUnit ?? hoveredUnit);
                    bool enemy = shownUnit.Team != own.Team;
                    hud.ShowHoverRing(shownUnit.Position, 70f,
                        enemy ? new Color(0.9f, 0.35f, 0.3f, 0.9f) : new Color(0.4f, 0.85f, 0.45f, 0.9f));
                }
                else hud.ClearHoverRing();
            }
            else hud.ClearHoverRing();

            int aimSlot = armedSlot >= 0 ? armedSlot : releaseAimSlot;
            int aimItemSlot = armedItemSlot >= 0 ? armedItemSlot : releaseAimItemSlot;

            // Range circle
            bool showedRange = false;
            if (aimItemSlot >= 0 && aimItemSlot < ItemCatalog.MainSlotCount && !own.Inventory[aimItemSlot].IsEmpty)
            {
                var itemId = own.Inventory[aimItemSlot].Id;
                float range = ItemCatalog.CastRange(itemId);
                if (range > 0f && settings.RangeOnAim)
                {
                    hud.ShowRangeCircle(own.Position, range, new Color(0.45f, 0.86f, 1f, 0.55f));
                    showedRange = true;
                }
            }
            else if (IsAttackArmed && settings.RangeOnAim)
            {
                if (caster.Kind == UnitKind.Hero && CombatBoostModifier.Of(caster) is CombatBoostModifier boost && boost.BlinkReady)
                {
                    hud.ShowRangeCircle(caster.Position, boost.TeleportRange, new Color(1f, 0.72f, 0.25f, 0.65f));
                    showedRange = true;
                }
                else if (caster.Kind == UnitKind.Master && caster.Loadout == Loadouts.Len
                    && caster.MasterState == MasterState.Active && caster.MasterIsLenCat
                    && LenDream.Of(caster) is LenDream dream)
                {
                    hud.ShowRangeCircle(caster.Position, dream.DashDistance, new Color(0.45f, 0.86f, 1f, 0.52f));
                    showedRange = true;
                }
            }
            else if (aimSlot < 0 && settings.RangeOnHover && HoveredItemSlot >= 0
                && HoveredItemSlot < ItemCatalog.MainSlotCount && !own.Inventory[HoveredItemSlot].IsEmpty)
            {
                float range = ItemCatalog.CastRange(own.Inventory[HoveredItemSlot].Id);
                if (range > 0f)
                {
                    hud.ShowRangeCircle(own.Position, range, new Color(0.45f, 0.86f, 1f, 0.55f));
                    showedRange = true;
                }
            }
            else
            {
                int inspectSlot = aimSlot >= 0 ? aimSlot : HoveredSlot;
                bool allowRange = aimSlot >= 0 ? settings.RangeOnAim : settings.RangeOnHover;
                if (allowRange && inspectSlot >= 0 && inspectSlot < slots.Count && slots[inspectSlot] >= 0)
                {
                    var active = world.ActiveForm(caster, slots[inspectSlot]);
                    float hint = active.RangeHintFor(caster);
                    if (hint > 0f)
                    {
                        var origin = active is ZenitsuRouteOrder ro && ro.Owner.Points.Count > 0
                            ? ro.Owner.Points[ro.Owner.Points.Count - 1]
                            : active.CenterRangeOnOwnerHero || (caster.Kind == UnitKind.Master && caster.MasterState == MasterState.Parked)
                                ? own.Position
                                : caster.Position;
                        hud.ShowRangeCircle(origin, hint, new Color(0.45f, 0.86f, 1f, 0.52f));
                        showedRange = true;
                    }
                }
            }
            if (!showedRange) hud.ClearRangeCircle();

            // Cursor AoE ring or targeting reticle
            if (aimItemSlot >= 0 && aimItemSlot < ItemCatalog.MainSlotCount && !own.Inventory[aimItemSlot].IsEmpty)
            {
                float area = settings.AoeOnAim ? ItemCatalog.AreaHint(own.Inventory[aimItemSlot].Id) : 0f;
                if (worldInput && area > 0f)
                {
                    hud.ShowCursorRing(point, area, new Color(0.35f, 0.85f, 1f, 0.9f));
                    hud.ClearAimReticle();
                }
                else if (overWorld)
                {
                    hud.ClearCursorRing();
                    hud.ShowAimReticle(mousePos);
                }
                else
                {
                    hud.ClearCursorRing();
                    hud.ClearAimReticle();
                }
            }
            else if (worldInput && IsAttackArmed)
            {
                hud.ShowCursorRing(point, 60f, new Color(0.95f, 0.25f, 0.2f, 0.9f));
                hud.ClearAimReticle();
            }
            else if (aimSlot >= 0 && aimSlot < slots.Count && slots[aimSlot] >= 0)
            {
                var active = world.ActiveForm(caster, slots[aimSlot]);
                float area = settings.AoeOnAim ? active.AreaHint : 0f;
                if (worldInput && area > 0f)
                {
                    hud.ShowCursorRing(point, area, new Color(0.95f, 0.45f, 0.4f, 0.9f));
                    hud.ClearAimReticle();
                }
                else if (overWorld)
                {
                    hud.ClearCursorRing();
                    hud.ShowAimReticle(mousePos);
                }
                else
                {
                    hud.ClearCursorRing();
                    hud.ClearAimReticle();
                }
            }
            else
            {
                hud.ClearCursorRing();
                hud.ClearAimReticle();
            }
        }

        /// <summary>Cancels an armed attack-move, HUD/normal/release slot aim, or W aim on Escape; returns true if something was cancelled.</summary>
        internal bool TryCancelArmedOrder()
        {
            bool cancelled = attackArmed || attackReleaseArmed || armedSlot >= 0 || armedItemSlot >= 0
                || releaseAimSlot >= 0 || releaseAimItemSlot >= 0 || aimingW >= 0;
            attackArmed = false;
            attackReleaseArmed = false;
            armedSlot = -1;
            armedItemSlot = -1;
            releaseAimSlot = -1;
            releaseAimItemSlot = -1;
            if (aimingW >= 0)
            {
                aimingW = -1;
                hud?.ClearDashRoute();
            }
            return cancelled;
        }

        /// <summary>Keys of the ability slots, in <see cref="Loadouts.Slots"/> order.</summary>
        public static Key[] SlotKeys => GameSettings.Current.SlotKeys;

        int EnemyWardUnderCursor(Simulation world, Unit own, Vector2 cursor)
        {
            if (world == null || own == null || views == null || cam == null) return -1;
            int best = -1;
            float maxDist = Mathf.Max(28f, GameSettings.Current.PickRadius);
            float nearest = maxDist * maxDist;
            var remote = net.Client?.Remote.World;
            foreach (var predicted in world.Units)
            {
                if (predicted.Kind != UnitKind.Ward || !predicted.IsAlive || predicted.Team == own.Team) continue;
                var unit = remote?.GetUnit(predicted.Id) ?? predicted;
                if (!unit.IsAlive) continue;
                var drawn = views.Drawn(unit.Id, out bool hidden);
                if (drawn == null || hidden) continue;
                var foot = cam.WorldToScreenPoint(drawn.position + Vector3.up * 0.2f);
                var head = cam.WorldToScreenPoint(drawn.position + Vector3.up * 1.2f);
                if (foot.z <= 0f || head.z <= 0f) continue;
                float d = DistanceToSegmentSqr(cursor, foot, head);
                if (d < nearest) { nearest = d; best = unit.Id; }
            }
            return best;
        }

        // Created by ChatGPT/Codex: use the drawn world, including remote interpolation and invisibility.
        int TargetUnderCursor(Vector2 cursor, int ownId)
        {
            int target = -1;
            float maxDist = Mathf.Max(20f, GameSettings.Current.PickRadius);
            float nearest = maxDist * maxDist;
            if (views == null || net.Client == null) return target;
            var remote = net.Client.Remote.World;
            foreach (var predicted in net.Client.World.Units)
            {
                if (predicted.Id == ownId) continue;
                var unit = predicted.Id == net.Client.OwnUnitId ? predicted : (remote.GetUnit(predicted.Id) ?? predicted);
                if (!unit.IsTargetable || unit.IsProtected) continue;
                var drawn = views.Drawn(unit.Id, out bool hidden);
                if (drawn == null || hidden) continue;
                var foot = cam.WorldToScreenPoint(drawn.position + Vector3.up * 0.4f);
                var head = cam.WorldToScreenPoint(drawn.position + Vector3.up * 1.8f);
                if (foot.z <= 0f || head.z <= 0f) continue;
                float distance = DistanceToSegmentSqr(cursor, foot, head);
                if (distance >= nearest) continue;
                nearest = distance;
                target = unit.Id;
            }
            return target;
        }

        static float DistanceToSegmentSqr(Vector2 p, Vector2 a, Vector2 b)
        {
            var ab = b - a;
            float lenSqr = ab.sqrMagnitude;
            float t = lenSqr > 1e-4f ? Mathf.Clamp01(Vector2.Dot(p - a, ab) / lenSqr) : 0f;
            return (p - (a + ab * t)).sqrMagnitude;
        }

        // Created by ChatGPT/Codex: first W chooses the cursor on key-up; a second press releases the charge.
        bool UpdateWAim(Simulation world, Unit own, ZenitsuW ability, GameSettings settings, Keyboard keyboard, Mouse mouse, bool worldInput, System.Numerics.Vector2 point)
        {
            if (ability == null || !own.IsAlive || own.IsStunned)
            {
                aimingW = -1;
                hud?.ClearDashRoute();
                return false;
            }
            var slotBind = settings.GetSlotBind(1);
            bool charging = own.Casting == ability;
            bool normalArmed = armedSlot == 1;
            bool useReleaseAim = !slotBind.IsEmpty && !slotBind.UsesWheel && settings.GetEffectiveSlotCastMode(1) == CastMode.QuickRelease;

            if (!normalArmed && useReleaseAim)
            {
                if (worldInput && slotBind.WasPressedThisFrame(keyboard, mouse) && !charging
                    && ValidateSlotBeforeAim(world, own, own, Loadouts.Slots(own.Loadout)[1], ability, 1))
                {
                    aimingW = own.Id;
                    armedSlot = -1;
                    armedItemSlot = -1;
                    releaseAimSlot = -1;
                    releaseAimItemSlot = -1;
                    attackArmed = false;
                    attackReleaseArmed = false;
                }
                bool release = worldInput && slotBind.BaseWasReleasedThisFrame(keyboard, mouse) && aimingW == own.Id && !charging;
                if (release || !IsBaseBindHeld(slotBind, keyboard, mouse) || aimingW != own.Id || charging) aimingW = -1;
                if (hud != null && (charging ? !hud.LobbyBlocking : worldInput && aimingW == own.Id && ability.IsReady))
                {
                    float progress = charging ? ability.Progress(own) : Mathf.Clamp01(ZenitsuD.Of(own).StoredCharge / ability.CastTime);
                    System.Span<System.Numerics.Vector2> route = stackalloc System.Numerics.Vector2[ability.JumpCount(progress)];
                    ability.Route(own.Position, charging ? own.CastTarget.Point : point, own.Facing, route);
                    hud.ShowDashRoute(own.Position, route);
                }
                else hud?.ClearDashRoute();
                return release;
            }

            aimingW = -1;
            if (hud != null && (charging || (normalArmed && worldInput && ability.IsReady)))
            {
                float progress = charging ? ability.Progress(own) : Mathf.Clamp01(ZenitsuD.Of(own).StoredCharge / ability.CastTime);
                System.Span<System.Numerics.Vector2> route = stackalloc System.Numerics.Vector2[ability.JumpCount(progress)];
                ability.Route(own.Position, charging ? own.CastTarget.Point : point, own.Facing, route);
                hud.ShowDashRoute(own.Position, route);
            }
            else hud?.ClearDashRoute();
            return false;
        }

        static bool IsBaseBindHeld(InputBind bind, Keyboard kb, Mouse mouse)
        {
            if (bind.IsEmpty || bind.UsesWheel) return false;
            if (bind.Mouse != BindMouseButton.None)
            {
                if (mouse == null) return false;
                return bind.Mouse switch
                {
                    BindMouseButton.Middle => mouse.middleButton.isPressed,
                    BindMouseButton.Back => mouse.backButton.isPressed,
                    BindMouseButton.Forward => mouse.forwardButton.isPressed,
                    _ => false,
                };
            }
            if (kb == null || bind.Key == Key.None) return false;
            var control = kb[bind.Key];
            return control != null && control.isPressed;
        }

    }
}
