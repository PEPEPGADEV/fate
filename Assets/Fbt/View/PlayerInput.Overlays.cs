using Fbt.Core;
using Fbt.Net;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Fbt.View
{
    public sealed partial class PlayerInput
    {
        static readonly Color EnemyHoverOutline = new Color(1.00f, 0.24f, 0.20f, 0.96f);
        static readonly Color AllyHoverOutline = new Color(0.28f, 0.94f, 0.48f, 0.94f);
        static readonly Color EnemyHoverRing = new Color(0.98f, 0.30f, 0.26f, 0.90f);
        static readonly Color AllyHoverRing = new Color(0.34f, 0.92f, 0.48f, 0.88f);

        void UpdateOverlays(Simulation world, Unit own, Unit caster, System.Collections.Generic.IReadOnlyList<int> slots,
            GameSettings settings, Vector2 mousePos, bool overWorld, bool worldInput, System.Numerics.Vector2 point)
        {
            if (hud == null)
            {
                views?.ClearHoveredUnit();
                GameCursor.Apply(CursorState.Default);
                return;
            }
            if (world == null || own == null || caster == null || !own.IsAlive || hud.LobbyBlocking)
            {
                hud.ClearRangeCircle();
                hud.ClearCursorRing();
                hud.ClearAimReticle();
                hud.ClearHoverRing();
                views?.ClearHoveredUnit();
                GameCursor.Apply(CursorState.Default);
                return;
            }

            int aimSlot = armedSlot >= 0 ? armedSlot : releaseAimSlot;
            int aimItemSlot = armedItemSlot >= 0 ? armedItemSlot : releaseAimItemSlot;

            // Hover unit picking (drives both hardware cursor state and MOBA silhouette/ring highlight).
            int hoveredId = overWorld ? HoverUnitUnderCursor(world, own, mousePos) : -1;
            Unit hoveredShown = null;
            bool hoveredEnemy = false;
            if (hoveredId >= 0 && world.GetUnit(hoveredId) is Unit hoveredUnit)
            {
                var remoteUnit = net.Client?.Remote.World.GetUnit(hoveredId);
                hoveredShown = hoveredUnit.Id == own.Id ? hoveredUnit : (remoteUnit ?? hoveredUnit);
                hoveredEnemy = hoveredShown.Team != own.Team;
            }

            GameCursor.Apply(GameCursor.ResolveState(
                overWorld: overWorld,
                lobbyBlocking: hud.LobbyBlocking,
                attackArmed: IsAttackArmed,
                abilityOrItemArmed: aimSlot >= 0 || aimItemSlot >= 0,
                hasHoveredUnit: hoveredShown != null,
                hoveredIsEnemy: hoveredEnemy));

            if (hoveredShown != null && settings.HoverHighlight)
            {
                views?.SetHoveredUnit(hoveredId, hoveredEnemy ? EnemyHoverOutline : AllyHoverOutline);
                var ringSimPos = views != null && views.TryGetHudAnchor(hoveredId, out var groundPos, out _)
                    ? WorldScale.ToSim(groundPos)
                    : hoveredShown.Position;
                float ringRadius = hoveredShown.Kind == UnitKind.Ward ? 48f : 72f;
                hud.ShowHoverRing(ringSimPos, ringRadius, hoveredEnemy ? EnemyHoverRing : AllyHoverRing);
            }
            else
            {
                views?.ClearHoveredUnit();
                hud.ClearHoverRing();
            }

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

        int EnemyAttackTargetUnderCursor(Simulation world, Unit own, Vector2 cursor)
        {
            if (world == null || own == null) return -1;
            int id = PickUnitByRay(world, own, cursor, excludeUnitId: own.Id, includeTargetable: true, includeEnemyWardsOnly: true, includeAllWards: false);
            return id >= 0 && world.GetUnit(id) is Unit u && u.Team != own.Team ? id : -1;
        }

        int EnemyWardUnderCursor(Simulation world, Unit own, Vector2 cursor) =>
            PickUnitByRay(world, own, cursor, excludeUnitId: -1, includeTargetable: false, includeEnemyWardsOnly: true, includeAllWards: false);

        int HoverUnitUnderCursor(Simulation world, Unit own, Vector2 cursor) =>
            PickUnitByRay(world, own, cursor, excludeUnitId: -1, includeTargetable: true, includeEnemyWardsOnly: false, includeAllWards: true, includeProtected: true);

        int SelectUnitUnderCursor(Simulation world, Unit own, Vector2 cursor) =>
            PickUnitByRay(world, own, cursor, excludeUnitId: -1, includeTargetable: true, includeEnemyWardsOnly: false, includeAllWards: true, includeProtected: true, preferEnemy: false);

        // Created by ChatGPT/Codex: use the drawn world, including remote interpolation and invisibility.
        int TargetUnderCursor(Vector2 cursor, int ownId) =>
            PickUnitByRay(net.Client?.World, net.Client?.OwnUnit, cursor, excludeUnitId: ownId, includeTargetable: true, includeEnemyWardsOnly: false, includeAllWards: false);

        int PickUnitByRay(Simulation world, Unit own, Vector2 cursor, int excludeUnitId,
            bool includeTargetable, bool includeEnemyWardsOnly, bool includeAllWards,
            bool includeProtected = false, bool preferEnemy = true)
        {
            if (world == null || views == null || cam == null || net.Client == null) return -1;
            var ray = cam.ScreenPointToRay(cursor);
            var remote = net.Client.Remote.World;
            int ownTeam = own?.Team ?? -1;

            int bestEnemy = -1;
            int bestAlly = -1;
            float bestEnemyDist = float.MaxValue;
            float bestAllyDist = float.MaxValue;
            int bestAny = -1;
            float bestAnyDist = float.MaxValue;

            foreach (var predicted in world.Units)
            {
                if (predicted.Id == excludeUnitId) continue;
                var unit = predicted.Id == net.Client.OwnUnitId ? predicted : (remote.GetUnit(predicted.Id) ?? predicted);
                bool matches = (includeTargetable && unit.IsTargetable && (includeProtected || !unit.IsProtected))
                    || (includeAllWards && unit.Kind == UnitKind.Ward && unit.IsAlive)
                    || (includeEnemyWardsOnly && unit.Kind == UnitKind.Ward && unit.IsAlive && own != null && unit.Team != own.Team);
                if (!matches) continue;

                if (!views.TryGetPickCapsule(unit.Id, unit, out var bottom, out var top, out float radius))
                    continue;
                if (!RayIntersectsVerticalCapsule(ray, bottom, top, radius, out float hitDist))
                    continue;

                if (!preferEnemy)
                {
                    if (hitDist < bestAnyDist) { bestAnyDist = hitDist; bestAny = unit.Id; }
                    continue;
                }
                bool enemy = ownTeam >= 0 && unit.Team != ownTeam;
                if (enemy)
                {
                    if (hitDist < bestEnemyDist) { bestEnemyDist = hitDist; bestEnemy = unit.Id; }
                }
                else
                {
                    if (hitDist < bestAllyDist) { bestAllyDist = hitDist; bestAlly = unit.Id; }
                }
            }
            return preferEnemy ? (bestEnemy >= 0 ? bestEnemy : bestAlly) : bestAny;
        }

        internal static bool RayIntersectsVerticalCapsule(Ray ray, Vector3 bottom, Vector3 top, float radius, out float hitDistance)
        {
            hitDistance = float.MaxValue;
            if (radius <= 0f) return false;
            var o = ray.origin;
            var d = ray.direction;
            float dLenSq = d.sqrMagnitude;
            if (dLenSq < 1e-8f) return false;
            if (Mathf.Abs(dLenSq - 1f) > 1e-4f) d /= Mathf.Sqrt(dLenSq);

            float r2 = radius * radius;
            float best = float.MaxValue;
            float yMin = Mathf.Min(bottom.y, top.y);
            float yMax = Mathf.Max(bottom.y, top.y);

            if (yMax > yMin + 1e-4f)
            {
                float ox = o.x - bottom.x;
                float oz = o.z - bottom.z;
                float a = d.x * d.x + d.z * d.z;
                if (a > 1e-8f)
                {
                    float b = ox * d.x + oz * d.z;
                    float c = ox * ox + oz * oz - r2;
                    float disc = b * b - a * c;
                    if (disc >= 0f)
                    {
                        float sqrtD = Mathf.Sqrt(disc);
                        float t0 = (-b - sqrtD) / a;
                        float t1 = (-b + sqrtD) / a;
                        if (t1 >= 0f)
                        {
                            float tEnter = t0 >= 0f ? t0 : 0f;
                            float yEnter = o.y + d.y * tEnter;
                            if (yEnter >= yMin && yEnter <= yMax && tEnter < best)
                                best = tEnter;
                        }
                    }
                }
            }

            if (RayIntersectsSphere(o, d, new Vector3(bottom.x, yMin, bottom.z), r2, out float tBot) && tBot < best)
                best = tBot;
            if (yMax > yMin + 1e-4f && RayIntersectsSphere(o, d, new Vector3(bottom.x, yMax, bottom.z), r2, out float tTop) && tTop < best)
                best = tTop;

            if (best < float.MaxValue)
            {
                hitDistance = best;
                return true;
            }
            return false;
        }

        static bool RayIntersectsSphere(Vector3 o, Vector3 d, Vector3 center, float r2, out float hitDistance)
        {
            var oc = o - center;
            float b = Vector3.Dot(oc, d);
            float c = Vector3.Dot(oc, oc) - r2;
            float disc = b * b - c;
            if (disc < 0f) { hitDistance = float.MaxValue; return false; }
            float sqrtD = Mathf.Sqrt(disc);
            float t1 = -b + sqrtD;
            if (t1 < 0f) { hitDistance = float.MaxValue; return false; }
            float t0 = -b - sqrtD;
            hitDistance = t0 >= 0f ? t0 : 0f;
            return true;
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
