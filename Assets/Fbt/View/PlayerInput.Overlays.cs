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
        static readonly Color NeutralHoverOutline = new Color(0.84f, 0.86f, 0.90f, 0.88f);
        static readonly Color OptionalTargetHoverOutline = new Color(1.00f, 0.80f, 0.22f, 1.00f);
        static readonly Color EnemyHoverRing = new Color(0.98f, 0.30f, 0.26f, 0.90f);
        static readonly Color AllyHoverRing = new Color(0.34f, 0.92f, 0.48f, 0.88f);
        static readonly Color NeutralHoverRing = new Color(0.84f, 0.86f, 0.90f, 0.82f);
        static readonly Color OptionalTargetHoverRing = new Color(1.00f, 0.82f, 0.26f, 0.98f);
        readonly System.Collections.Generic.List<System.Numerics.Vector2> wPreviewRoute = new System.Collections.Generic.List<System.Numerics.Vector2>(24);
        readonly System.Numerics.Vector4[] wallChainNodesScratch = new System.Numerics.Vector4[8];
        readonly GameHud.ElevatedStrikeLock[] wallChainLocksScratch = new GameHud.ElevatedStrikeLock[8];
        readonly int[] wallChainLockIdsScratch = new int[8];

        void UpdateOverlays(Simulation world, Unit commandHero, Unit caster, System.Collections.Generic.IReadOnlyList<int> slots,
            GameSettings settings, Vector2 mousePos, bool overWorld, bool worldInput, System.Numerics.Vector2 point)
        {
            if (hud == null)
            {
                TriadHandsScopeTargetLocked = false;
                if (views != null) views.ClearHoveredUnit();
                GameCursor.Apply(CursorState.Default);
                return;
            }
            if (storyDrawActive || (views != null && views.ActiveFirstPersonCamera.Active))
            {
                TriadHandsScopeTargetLocked = false;
                hud.ClearAimOverlays();
                ClearGrapplePreview();
                if (views != null) views.ClearHoveredUnit();
                if (storyDrawActive) GameCursor.Apply(CursorState.Default);
                return;
            }
            bool actorAlive = caster != null && caster.IsAlive
                && (caster.Kind != UnitKind.Master || ((world.GetMasterTargetHero(caster) ?? commandHero)?.IsAlive == true));
            if (world == null || commandHero == null || !actorAlive || hud.LobbyBlocking)
            {
                TriadHandsScopeTargetLocked = false;
                hud.ClearAimOverlays();
                ClearGrapplePreview();
                if (views != null) views.ClearHoveredUnit();
                GameCursor.Apply(CursorState.Default);
                return;
            }
            if (IsTriadOwnCursorHidden(world, hudAlive: true))
            {
                TriadHandsScopeTargetLocked = false;
                hud.ClearAimOverlays();
                ClearGrapplePreview();
                if (views != null) views.ClearHoveredUnit();
                return;
            }

            int aimSlot = armedSlot >= 0 ? armedSlot : (releaseAimSlot >= 0 && releaseAimForMaster == (caster.Kind == UnitKind.Master) ? releaseAimSlot : vectorSlot);
            int aimItemSlot = armedItemSlot >= 0 ? armedItemSlot : releaseAimItemSlot;
            var localOwn = net != null ? net.Client?.OwnUnit : commandHero;
            bool circlesActive = Perception.Find(localOwn, PerceptionEffect.Circles) != null;
            bool inventoryHidden = Perception.Find(localOwn, PerceptionEffect.Inventory) != null;

            int hoveredId = overWorld ? HoverUnitUnderCursor(world, commandHero, mousePos) : -1;
            bool aimed = aimSlot >= 0 || aimItemSlot >= 0;
            var layout = hud.cursorIllusions;
            if (layout.Active)
            {
                // This pass is presentation-only. Orders always use the physical mouse position.
                // The outline pass has one target, so prefer a hovered enemy from any pointer.
                int highlight = -1;
                bool enemyHighlighted = false;
                for (int i = 0; i < CursorIllusions.Count; i++)
                {
                    var pos = layout.ScreenPoint(mousePos, i);
                    bool live = i == layout.LiveIndex;
                    bool inWorld = live ? overWorld : !hud.BlocksWorldInput(pos);
                    int id = live ? hoveredId : inWorld ? HoverUnitUnderCursor(world, commandHero, pos) : -1;
                    bool enemy = id >= 0 && world.GetUnit(id) is Unit cursorUnit
                        && (commandHero.IsSkillOpponent(cursorUnit) || UnitViews.TryGetLocalHostileDisguise(commandHero, cursorUnit, out _));
                    // Keep the same pointer/reticle hotspot on every copy, even while crossing the HUD.
                    layout.States[i] = GameCursor.ResolveState(true, false, overWorld && IsAttackArmed,
                        overWorld && aimed, !circlesActive && id >= 0, !circlesActive && enemy);
                    if (id >= 0 && (highlight < 0 || (!circlesActive && enemy && !enemyHighlighted)))
                    {
                        highlight = id;
                        enemyHighlighted = enemy;
                    }
                }
                GameCursor.ApplyCopies(layout);
                hoveredId = highlight;
            }
            if (!layout.Active && overWorld && hoveredId < 0 && !circlesActive
                && aimSlot >= 0 && aimSlot < slots.Count && slots[aimSlot] >= 0)
            {
                var aimAb = world.ActiveForm(caster, slots[aimSlot]);
                if (aimAb is ICommandBookAbility aimBook && aimBook.CursorSnapRadius > 0f
                    && !aimBook.CastsAroundOwner(caster) && aimAb.CanUseInCurrentState(world, caster))
                {
                    hoveredId = PickCommandBookTargetNearCursor(world, commandHero, caster, aimAb, aimBook, point, validOnly: true);
                }
            }
            Unit hoveredUnit = hoveredId >= 0 ? world.GetUnit(hoveredId) : null;
            Unit hoveredShown = null;
            bool hoveredEnemy = false;
            if (hoveredUnit != null)
            {
                hoveredShown = HudChrome.ResolveDrawnUnit(world, net != null ? net.Client?.RemoteWorld : null, localOwn, hoveredUnit, out _);
                hoveredEnemy = commandHero.IsSkillOpponent(hoveredUnit) || UnitViews.TryGetLocalHostileDisguise(commandHero, hoveredUnit, out _);
            }

            Ability optionalTargetAb = null;
            if (aimSlot >= 0 && aimSlot < slots.Count && slots[aimSlot] >= 0)
            {
                var activeAim = world.ActiveForm(caster, slots[aimSlot]);
                if ((activeAim.AllowsOptionalUnitTarget(caster) || activeAim.RequiresUnitTargetFor(caster))
                    && activeAim.CanUseInCurrentState(world, caster))
                    optionalTargetAb = activeAim;
            }
            else if (aimSlot < 0 && aimItemSlot < 0 && !IsAttackArmed)
            {
                for (int i = 0; i < slots.Count; i++)
                {
                    if (slots[i] < 0) continue;
                    var ab = world.ActiveForm(caster, slots[i]);
                    if (ab.AllowsOptionalUnitTarget(caster) && ab.AmbientRangeHintFor(caster) > 0f
                        && ab.CanUseInCurrentState(world, caster))
                    {
                        optionalTargetAb = ab;
                        break;
                    }
                }
            }
            bool optionalTargetLocked = false;
            if (optionalTargetAb != null && hoveredUnit != null && hoveredShown != null
                && (hoveredId != caster.Id || optionalTargetAb.AllowsSelfTarget(caster))
                && (hoveredId == caster.Id || (!hoveredUnit.IsProtected && !hoveredUnit.IsComboProtected))
                && optionalTargetAb.IsValidTarget(world, caster, CastTarget.On(hoveredUnit)))
            {
                float optRange = optionalTargetAb.UnitCastRangeFor(caster) > 0f
                    ? optionalTargetAb.UnitCastRangeFor(world, caster, hoveredUnit)
                    : optionalTargetAb.RangeHintFor(caster);
                var optHero = caster.Kind == UnitKind.Master ? (world.GetMasterTargetHero(caster) ?? commandHero) : caster;
                var optOrigin = optionalTargetAb.CenterRangeOnOwnerHero || (caster.Kind == UnitKind.Master && caster.MasterState == MasterState.Parked)
                    ? optHero.Position : caster.Position;
                if (!caster.IsSkillOpponent(hoveredUnit) || optRange <= 0f
                    || System.Numerics.Vector2.Distance(optOrigin, hoveredUnit.Position) <= optRange)
                {
                    optionalTargetLocked = true;
                }
            }

            bool aimingBuildingItem = commandHero.IsAlive && aimItemSlot >= 0 && aimItemSlot < ItemCatalog.MainSlotCount
                && !commandHero.Inventory[aimItemSlot].IsEmpty
                && ItemCatalog.TargetKindOf(commandHero.Inventory[aimItemSlot].Id) == ItemTargetKind.Building;
            IWallChainPreviewAbility activeWallChain = FindActiveWallChain(caster);
            Ability aimedAbility = !aimingBuildingItem && aimSlot >= 0 && aimSlot < slots.Count && slots[aimSlot] >= 0
                && world.IsSlotVisible(caster, slots[aimSlot])
                ? world.ActiveForm(caster, slots[aimSlot])
                : null;
            bool aimingWallChainRelease = activeWallChain != null && aimedAbility != null
                && activeWallChain.IsWallChainReleaseAbility(caster, aimedAbility);

            IBuildingTargetAbility aimingBuildingAbility = null;
            if (aimedAbility is IBuildingTargetAbility btAim && btAim.ShouldHighlightBuildings(world, caster))
                aimingBuildingAbility = btAim;

            if (!aimingBuildingItem && aimingBuildingAbility == null && aimSlot < 0
                && activeWallChain != null && !activeWallChain.IsWallChainClosed(caster)
                && activeWallChain.CanAddWallChainBounce(caster))
            {
                for (int i = 0; i < slots.Count; i++)
                {
                    if (slots[i] < 0 || !world.IsSlotVisible(caster, slots[i])) continue;
                    var ab = world.ActiveForm(caster, slots[i]);
                    if (ab is IBuildingTargetAbility bt && bt.BuildingPrefersWallKick(caster)
                        && bt.ShouldHighlightBuildings(world, caster)
                        && ab.CanUseInCurrentState(world, caster))
                    {
                        aimingBuildingAbility = bt;
                        break;
                    }
                }
            }
            Ray? buildingPickRay = overWorld && cam != null ? cam.ScreenPointToRay(mousePos) : (Ray?)null;
            int hoveredBuildingId = -1;
            Renderer[] hoveredBuildingRenderers = null;
            if ((aimingBuildingItem || aimingBuildingAbility != null) && buildingPickRay.HasValue && MapWorld.Current != null)
                MapWorld.Current.TryPickBuilding(buildingPickRay.Value, worldInput ? point : (aimingBuildingItem ? commandHero.Position : caster.Position), out hoveredBuildingId, out hoveredBuildingRenderers);

            bool triadHandsScoped = IsTriadHandsScopeActive && !hud.FreeCursorActive;
            TriadHandsScopeTargetLocked = triadHandsScoped && !circlesActive && hoveredShown != null && hoveredEnemy;

            if (!layout.Active && !triadHandsScoped)
                GameCursor.Apply(GameCursor.ResolveState(overWorld, false, IsAttackArmed, aimed,
                    !circlesActive && hoveredShown != null, !circlesActive && hoveredEnemy));

            hud.ClearBuildingHighlights();

            if (aimingBuildingItem)
            {
                hud.ClearHoverRing();
                if (hoveredBuildingId >= 0 && hoveredBuildingRenderers != null && hoveredBuildingRenderers.Length > 0 && world.Nav?.GetBuilding(hoveredBuildingId) is MapBuildingDef hb)
                {
                    var aimId = commandHero.Inventory[aimItemSlot].Id;
                    float castRange = ItemCatalog.CastRange(aimId);
                    byte heroZone = world.Nav.ZoneId(commandHero.Position.X, commandHero.Position.Y);
                    bool wrongZone = heroZone != MapNavGrid.ZoneOutside && hb.Zone != heroZone;
                    bool invalidTarget = aimId == ItemId.Nanatsuyoru
                        ? (!BuildingRiftGeometry.CanSliceBuildingDef(world, hb) || world.HasOwnBuildingRift(commandHero, hoveredBuildingId))
                        : world.HasTeamInfestedBuilding(commandHero, hoveredBuildingId);
                    bool inRange = castRange <= 0f || hb.DistanceToEdgeSq(commandHero.Position, world.Nav.Cell * 0.5f, out _) <= castRange * castRange;
                    Color readyCol = aimId == ItemId.Nanatsuyoru
                        ? new Color(1.00f, 0.24f, 0.36f, 1f)
                        : new Color(0.38f, 1.00f, 0.30f, 1f);
                    Color bOutline = (wrongZone || invalidTarget)
                        ? new Color(0.98f, 0.28f, 0.22f, 1f)
                        : inRange
                            ? readyCol
                            : new Color(1.00f, 0.78f, 0.24f, 1f);
                    views?.SetHoveredRenderers(hoveredBuildingRenderers, bOutline);
                }
                else
                {
                    views?.ClearHoveredUnit();
                }
            }
            else if (aimingBuildingAbility != null)
            {
                bool suppressWallKickMarker = activeWallChain != null && !activeWallChain.IsWallChainClosed(caster)
                    && aimingBuildingAbility.BuildingPrefersWallKick(caster);
                UpdateBuildingTargetHighlights(world, caster, aimingBuildingAbility,
                    suppressWallKickMarker, hoveredBuildingId, hoveredBuildingRenderers,
                    worldInput ? point : caster.Position, buildingPickRay);
            }
            else if (hoveredShown != null && (optionalTargetLocked || aimed || settings.HoverHighlight))
            {
                var outlineCol = optionalTargetLocked ? OptionalTargetHoverOutline
                    : circlesActive ? NeutralHoverOutline
                    : hoveredEnemy ? EnemyHoverOutline : AllyHoverOutline;
                var ringCol = optionalTargetLocked ? OptionalTargetHoverRing
                    : circlesActive ? NeutralHoverRing
                    : hoveredEnemy ? EnemyHoverRing : AllyHoverRing;
                if (views != null) views.SetHoveredUnit(hoveredId, outlineCol);
                var ringSimPos = views != null && views.TryGetHudAnchor(hoveredId, out var groundPos, out _)
                    ? WorldScale.ToSim(groundPos)
                    : hoveredShown.Position;
                float ringRadius = (hoveredShown.Kind == UnitKind.Ward ? 48f : 72f) + (optionalTargetLocked ? 16f : 0f);
                hud.ShowHoverRing(ringSimPos, ringRadius, ringCol);
            }
            else
            {
                if (views != null) views.ClearHoveredUnit();
                hud.ClearHoverRing();
            }

            // Range circle (anchored to smoothly drawn unit positions so reticles glide at monitor FPS).
            var commandHeroPos = DrawnSimPos(commandHero);
            var masterTargetHero = caster.Kind == UnitKind.Master ? (world.GetMasterTargetHero(caster) ?? commandHero) : caster;
            var masterTargetPos = DrawnSimPos(masterTargetHero);
            var casterPos = DrawnSimPos(caster);
            bool showedRange = false;
            bool showedInnerRange = false;
            if (commandHero.IsAlive && DraggingShareableItem && HasAllyRequiringTransferRange(world, commandHero))
            {
                hud.ShowRangeCircle(commandHeroPos, ItemCatalog.ItemTransferRange, new Color(0.32f, 0.94f, 0.62f, 0.68f));
                showedRange = true;
            }
            else if (commandHero.IsAlive && aimItemSlot >= 0 && aimItemSlot < ItemCatalog.MainSlotCount && !commandHero.Inventory[aimItemSlot].IsEmpty)
            {
                var itemId = commandHero.Inventory[aimItemSlot].Id;
                float range = ItemCatalog.CastRange(itemId);
                if (range > 0f && settings.RangeOnAim)
                {
                    var itemOrigin = world.TryGetItemCastOrigin(commandHero, itemId, point, out var portalOrigin)
                        ? portalOrigin : commandHeroPos;
                    hud.ShowRangeCircle(itemOrigin, range, new Color(0.45f, 0.86f, 1f, 0.55f));
                    showedRange = true;
                }
            }
            else if (IsAttackArmed && settings.RangeOnAim)
            {
                if (caster.IsHeroCombatant && TryGetAbilityAttackMoveBlinkRange(world, caster, out float blinkRange))
                {
                    hud.ShowRangeCircle(casterPos, blinkRange, new Color(1f, 0.72f, 0.25f, 0.65f));
                    showedRange = true;
                }
                else if (caster.IsHeroCombatant && TryFindGroundAttackAbility(world, caster, out var groundAtk))
                {
                    hud.ShowRangeCircle(casterPos, groundAtk.GroundAttackRange(caster), new Color(0.28f, 0.86f, 1.0f, 0.62f));
                    showedRange = true;
                }
                else if (caster.IsHeroCombatant && TryGetAttackUnitShadowRange(world, caster, out float shadowRange))
                {
                    hud.ShowRangeCircle(casterPos, shadowRange, new Color(1f, 0.84f, 0.28f, 0.68f));
                    showedRange = true;
                }
                else if (caster.Kind == UnitKind.Master && caster.Loadout == Loadouts.Len
                    && caster.MasterState == MasterState.Active && caster.MasterIsLenCat
                    && LenDream.Of(caster) is LenDream dream)
                {
                    hud.ShowRangeCircle(casterPos, dream.DashDistance, new Color(0.45f, 0.86f, 1f, 0.52f));
                    showedRange = true;
                }
            }
            else if (aimSlot < 0 && caster.Casting is Ability castingAb
                && castingAb.AmbientRangeHintFor(caster) is float castAmbient && castAmbient > 0f)
            {
                float castMax = castingAb.RangeHintFor(caster);
                hud.ShowRangeCircle(casterPos, castAmbient, new Color(1.00f, 0.78f, 0.32f, 0.88f),
                    castMax > castAmbient + 1f ? castMax : 0f, new Color(1.00f, 0.78f, 0.32f, 0.28f));
                showedRange = true;
            }
            else if (commandHero.IsAlive && aimSlot < 0 && settings.RangeOnHover && !inventoryHidden && HoveredItemSlot >= 0
                && HoveredItemSlot < ItemCatalog.MainSlotCount && !commandHero.Inventory[HoveredItemSlot].IsEmpty)
            {
                var hoverItemId = commandHero.Inventory[HoveredItemSlot].Id;
                float range = ItemCatalog.CastRange(hoverItemId);
                if (range > 0f)
                {
                    var itemOrigin = world.TryGetItemCastOrigin(commandHero, hoverItemId, point, out var portalOrigin)
                        ? portalOrigin : commandHeroPos;
                    hud.ShowRangeCircle(itemOrigin, range, new Color(0.45f, 0.86f, 1f, 0.55f));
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
                    if (aimSlot >= 0 && hoveredUnit != null && hoveredId != caster.Id
                        && active.UnitCastRangeFor(caster) > 0f
                        && active.IsValidTarget(world, caster, CastTarget.On(hoveredUnit)))
                    {
                        hint = active.UnitCastRangeFor(world, caster, hoveredUnit);
                    }
                    if (hint > 0f)
                    {
                        var origin = active is ZenitsuRouteOrder ro && ro.Owner.Points.Count > 0
                            ? ro.Owner.Points[ro.Owner.Points.Count - 1]
                            : active.TryGetRangeOrigin(world, caster, out var customOrigin)
                                ? customOrigin
                                : active.CenterRangeOnOwnerHero || (caster.Kind == UnitKind.Master && caster.MasterState == MasterState.Parked)
                                    ? masterTargetPos
                                    : casterPos;
                        hud.ShowRangeCircle(origin, hint, new Color(0.45f, 0.86f, 1f, 0.52f));
                        showedRange = true;
                        float innerHint = active.InnerRangeHintFor(caster);
                        if (innerHint > 0f && innerHint < hint)
                        {
                            hud.ShowInnerRangeCircle(origin, innerHint, new Color(1.00f, 0.72f, 0.28f, 0.82f));
                            showedInnerRange = true;
                        }
                    }
                }
            }
            // An aimed or inspected range goes first; without one, how far the empowered basic attack reaches.
            if (!showedRange && caster.IsHeroCombatant)
            {
                float reach = 0f;
                for (int i = 0; i < caster.Abilities.Count; i++) reach = Mathf.Max(reach, caster.Abilities[i].EmpoweredAttackRange);
                if (reach > 0f)
                {
                    hud.ShowRangeCircle(casterPos, reach, new Color(1f, 0.72f, 0.25f, 0.65f));
                    showedRange = true;
                }
            }
            if (!showedRange)
            {
                float ambientRange = 0f;
                for (int i = 0; i < caster.Abilities.Count; i++)
                {
                    float r = caster.Abilities[i].AmbientRangeHintFor(caster);
                    if (r > ambientRange) ambientRange = r;
                }
                if (ambientRange > 0f)
                {
                    hud.ShowRangeCircle(casterPos, ambientRange, new Color(0.38f, 0.90f, 0.80f, 0.48f));
                    showedRange = true;
                }
            }
            if (!showedRange && activeWallChain != null && !activeWallChain.IsWallChainClosed(caster))
            {
                int wcCount = activeWallChain.GetWallChainNodes(caster, wallChainNodesScratch);
                if (wcCount > 0)
                {
                    var last = wallChainNodesScratch[wcCount - 1];
                    var lastOrigin = new System.Numerics.Vector2(last.X, last.Y);
                    bool canBounce = activeWallChain.CanAddWallChainBounce(caster);
                    bool showBounceRange = canBounce && !aimingWallChainRelease && hoveredBuildingId >= 0;
                    float wcRange = showBounceRange
                        ? activeWallChain.WallChainBounceRange(caster)
                        : activeWallChain.WallChainFinalDiveRange(caster);
                    var wcColor = showBounceRange
                        ? new Color(1.00f, 0.28f, 0.48f, 0.44f)
                        : new Color(1.00f, 0.76f, 0.20f, 0.50f);
                    if (wcRange > 0f)
                    {
                        hud.ShowRangeCircle(lastOrigin, wcRange, wcColor);
                        showedRange = true;
                    }
                }
            }
            if (!showedRange) hud.ClearRangeCircle();
            if (!showedInnerRange) hud.ClearInnerRangeCircle();

            // Cursor AoE ring or frontal aim cone
            bool showedOuterCursor = false;
            bool showedAimCone = false;
            if (DraggingShareableItem)
            {
                hud.ClearCursorRing();
            }
            else if (commandHero.IsAlive && aimItemSlot >= 0 && aimItemSlot < ItemCatalog.MainSlotCount && !commandHero.Inventory[aimItemSlot].IsEmpty)
            {
                var aimItemId = commandHero.Inventory[aimItemSlot].Id;
                if (aimingBuildingItem)
                {
                    if (hoveredBuildingId >= 0 && world.Nav?.GetBuilding(hoveredBuildingId) is MapBuildingDef hb)
                    {
                        float area = settings.AoeOnAim ? ItemCatalog.AreaHint(aimItemId) : 0f;
                        bool blocked = world.HasTeamInfestedBuilding(commandHero, hoveredBuildingId);
                        var ringCol = blocked
                            ? new Color(0.98f, 0.28f, 0.22f, 0.85f)
                            : new Color(0.42f, 0.96f, 0.30f, 0.82f);
                        hud.ShowCursorRing(hb.Center, hb.ApproxRadius + area, ringCol);
                    }
                    else
                    {
                        hud.ClearCursorRing();
                    }
                }
                else
                {
                    float area = settings.AoeOnAim ? ItemCatalog.AreaHint(aimItemId) : 0f;
                    var ringCol = aimItemId == ItemId.DuelTomato
                        ? new Color(0.96f, 0.24f, 0.18f, 0.92f)
                        : new Color(0.35f, 0.85f, 1f, 0.9f);
                    if (worldInput && area > 0f) hud.ShowCursorRing(point, area, ringCol);
                    else hud.ClearCursorRing();
                }
            }
            else if (worldInput && IsAttackArmed)
            {
                if (caster.IsHeroCombatant && TryFindGroundAttackAbility(world, caster, out _))
                    hud.ClearCursorRing();
                else
                    hud.ShowCursorRing(point, 60f, new Color(0.95f, 0.25f, 0.2f, 0.9f));
            }
            else if (TryGetVectorBouncePoint(out var vectorBouncePt, out float vectorRingRadius))
            {
                hud.ShowCursorRing(vectorBouncePt, vectorRingRadius, new Color(1f, 0.86f, 0.24f, 0.95f));
            }
            else if (aimSlot >= 0 && aimSlot < slots.Count && slots[aimSlot] >= 0)
            {
                var active = world.ActiveForm(caster, slots[aimSlot]);
                float area = settings.AoeOnAim ? active.AreaHintFor(caster) : 0f;
                if (worldInput && area > 0f)
                {
                    float coneAngle = active.ConeAngleHintFor(caster);
                    if (coneAngle > 0f)
                    {
                        var dir = Simulation.SafeDirection(casterPos, point, caster.Facing, out _);
                        hud.ShowAimCone(casterPos, dir, area, coneAngle, new Color(1.00f, 0.56f, 0.34f, 0.92f));
                        hud.ClearCursorRing();
                        showedAimCone = true;
                    }
                    else
                    {
                        var center = active.ClampAreaCenter(world, caster, point);
                        hud.ShowCursorRing(center, area, new Color(0.95f, 0.45f, 0.4f, 0.9f));
                        float outerArea = active.OuterAreaHintFor(caster);
                        if (outerArea > area)
                        {
                            hud.ShowOuterCursorRing(center, outerArea, new Color(1.00f, 0.68f, 0.28f, 0.78f));
                            showedOuterCursor = true;
                        }
                    }
                }
                else hud.ClearCursorRing();
            }
            else
            {
                hud.ClearCursorRing();
            }
            if (!showedOuterCursor) hud.ClearOuterCursorRing();
            if (!showedAimCone) hud.ClearAimCone();
            UpdateGrapplePreviewOverlay(world, caster, slots, mousePos, overWorld, worldInput, point, aimSlot);
            UpdatePlacementLinkOverlays(world, caster, slots, settings, aimSlot, worldInput, point);
            UpdateWallChainPreviewOverlay(world, caster, slots, activeWallChain, aimingBuildingAbility, aimSlot,
                aimingWallChainRelease, hoveredBuildingId, overWorld, worldInput, point, buildingPickRay);
        }

        static IWallChainPreviewAbility FindActiveWallChain(Unit caster)
        {
            if (caster == null || !caster.IsAlive) return null;
            var abilities = caster.Abilities;
            for (int i = 0; i < abilities.Count; i++)
            {
                if (abilities[i] is IWallChainPreviewAbility wc && wc.IsWallChainPlanning(caster))
                    return wc;
            }
            return null;
        }

        void UpdateBuildingTargetHighlights(
            Simulation world,
            Unit caster,
            IBuildingTargetAbility bt,
            bool suppressWallKickMarker,
            int hoveredBuildingId,
            Renderer[] hoveredBuildingRenderers,
            System.Numerics.Vector2 cursorPoint,
            Ray? pickRay)
        {
            if (world?.Nav == null || !world.Nav.IsLoaded || hud == null || MapWorld.Current == null)
            {
                views?.ClearHoveredUnit();
                return;
            }

            var map = MapWorld.Current;
            var origin = bt.BuildingRangeOrigin(caster);
            float maxRange = bt.BuildingCastRange(caster);
            bool prefersWallKick = bt.BuildingPrefersWallKick(caster);

            // Subtle grounded curb highlights on reachable buildings (rendered front-face-culled so no X-ray boxes cross roofs).
            var roofAvailCol = new Color(0.76f, 0.48f, 1.00f, 0.68f);
            var wallAvailCol = new Color(0.96f, 0.34f, 0.56f, 0.62f);
            var buildings = world.Nav.Buildings;
            for (int i = 0; i < buildings.Length; i++)
            {
                var b = buildings[i];
                if (b.Id == hoveredBuildingId) continue;
                if (!bt.IsBuildingTargetValid(world, caster, b.Id, out _)) continue;
                bool hasBounds = map.TryGetBuildingBounds(b.Id, out var bounds);
                bool roofPerchable = !prefersWallKick && map.IsBuildingRoofPerchable(b.Id);
                hud.AddBuildingHighlight(
                    b.Min, b.Max,
                    roofPerchable ? roofAvailCol : wallAvailCol,
                    width: 1.7f,
                    hasWorldBounds: hasBounds,
                    worldBounds: bounds,
                    isHovered: false);
            }

            if (hoveredBuildingId >= 0 && world.Nav.GetBuilding(hoveredBuildingId) is MapBuildingDef hb)
            {
                bool valid = bt.IsBuildingTargetValid(world, caster, hoveredBuildingId, out string bReason);

                hud.ClearHoverRing();
                bool hasBounds = map.TryGetBuildingBounds(hoveredBuildingId, out var bounds);
                BuildingSurfaceSample sample = default;
                bool hasSample = valid && map.TrySampleBuildingSurface(
                    hoveredBuildingId, origin, cursorPoint, maxRange, prefersWallKick, out sample, pickRay);

                Color col = valid
                    ? (hasSample && !sample.IsWallCling
                        ? new Color(0.84f, 0.54f, 1.00f, 1.00f)
                        : new Color(1.00f, 0.30f, 0.54f, 1.00f))
                    : string.Equals(bReason, "СЛИШКОМ ДАЛЕКО", System.StringComparison.Ordinal)
                        ? new Color(1.00f, 0.78f, 0.24f, 0.96f)
                        : new Color(1.00f, 0.26f, 0.24f, 0.96f);

                if (hoveredBuildingRenderers != null && hoveredBuildingRenderers.Length > 0)
                    views?.SetHoveredRenderers(hoveredBuildingRenderers, col);
                else
                    views?.ClearHoveredUnit();

                var markerPos = hasSample
                    ? (sample.IsWallCling ? sample.SurfacePos : sample.Pos)
                    : default;
                bool showMarker = valid && hasSample && !(suppressWallKickMarker && sample.IsWallCling);
                hud.AddBuildingHighlight(
                    hb.Min, hb.Max,
                    col,
                    width: 2.5f,
                    hasWorldBounds: hasBounds,
                    worldBounds: bounds,
                    isHovered: true,
                    showMarker: showMarker,
                    markerPos: markerPos,
                    markerHeight: hasSample ? sample.HeightUnits : 0f,
                    markerIsWallCling: hasSample && sample.IsWallCling,
                    markerNormal: hasSample ? sample.OutwardNormal : default);
            }
            else
            {
                views?.ClearHoveredUnit();
            }
        }

        bool TryCastBuildingTargetAbility(
            Simulation world,
            Unit caster,
            int slot,
            int abilityIndex,
            IBuildingTargetAbility buildingTarget,
            System.Numerics.Vector2 groundPoint,
            Vector2 mousePos,
            bool forMaster)
        {
            bool allowGround = buildingTarget.BuildingAllowsGroundFallback(caster);
            Ray? pickRay = cam != null ? cam.ScreenPointToRay(mousePos) : (Ray?)null;
            int buildingId = -1;
            bool pickedBuilding = pickRay.HasValue && MapWorld.Current != null
                && MapWorld.Current.TryPickBuilding(pickRay.Value, groundPoint, out buildingId, out _);

            if (pickedBuilding && world.Nav?.GetBuilding(buildingId) is MapBuildingDef b)
            {
                if (buildingTarget.IsBuildingTargetValid(world, caster, buildingId, out string rejectReason))
                {
                    var origin = buildingTarget.BuildingRangeOrigin(caster);
                    float maxRange = buildingTarget.BuildingCastRange(caster);
                    bool forceWallCling = buildingTarget.BuildingPrefersWallKick(caster);
                    if (MapWorld.Current.TrySampleBuildingSurface(
                        buildingId, origin, groundPoint, maxRange, forceWallCling, out var sample, pickRay))
                    {
                        float packed = BuildingSurfacePacking.Pack(sample.HeightUnits, sample.IsWallCling, sample.OutwardNormal);
                        QueueCommandOrder(Order.CastVector(abilityIndex, sample.Pos, packed).WithMaster(forMaster));
                        return true;
                    }

                    float cellHalf = world.Nav.Cell * 0.5f;
                    b.DistanceToEdgeSq(groundPoint, cellHalf, out var wallClick);
                    b.DistanceToEdgeSq(origin, cellHalf, out var wallOrigin);
                    var chosenPoint = maxRange <= 0f || System.Numerics.Vector2.DistanceSquared(origin, wallClick) <= maxRange * maxRange
                        ? wallClick
                        : wallOrigin;
                    QueueCommandOrder(Order.Cast(abilityIndex, chosenPoint).WithMaster(forMaster));
                    return true;
                }

                if (!allowGround || !string.IsNullOrEmpty(rejectReason))
                {
                    NotifyRejected(slot, rejectReason ?? "НУЖНО ЗДАНИЕ");
                    return false;
                }
            }

            if (!allowGround)
            {
                NotifyRejected(slot, "НУЖНО ЗДАНИЕ");
                return false;
            }

            QueueCommandOrder(Order.Cast(abilityIndex, groundPoint).WithMaster(forMaster));
            return true;
        }

        void UpdateWallChainPreviewOverlay(
            Simulation world,
            Unit caster,
            System.Collections.Generic.IReadOnlyList<int> slots,
            IWallChainPreviewAbility chain,
            IBuildingTargetAbility activeBuildingTarget,
            int aimSlot,
            bool aimingWallChainRelease,
            int hoveredBuildingId,
            bool overWorld,
            bool worldInput,
            System.Numerics.Vector2 groundPoint,
            Ray? pickRay)
        {
            if (hud == null) return;
            if (chain == null || world == null || caster == null || !caster.IsAlive)
            {
                hud.ClearElevatedRoute();
                return;
            }

            var nodes = wallChainNodesScratch;
            var strikeLocks = wallChainLocksScratch;
            var lockUnitIds = wallChainLockIdsScratch;
            int count = chain.GetWallChainNodes(caster, nodes);
            if (count <= 0)
            {
                hud.ClearElevatedRoute();
                return;
            }
            int lockCount = 0;

            static void AddStrikeLock(
                Simulation sim,
                PlayerInput input,
                System.Span<GameHud.ElevatedStrikeLock> locks,
                System.Span<int> ids,
                ref int countRef,
                int unitId,
                System.Numerics.Vector2 fallbackPos,
                bool isFinal,
                bool isPreview)
            {
                if (unitId < 0) return;
                var u = sim.GetUnit(unitId);
                var simPos = u != null ? input.DrawnSimPos(u) : fallbackPos;
                for (int k = 0; k < countRef; k++)
                {
                    if (ids[k] == unitId)
                    {
                        var existing = locks[k];
                        existing.SimPos = simPos;
                        existing.IsFinal |= isFinal;
                        existing.IsPreview &= isPreview;
                        locks[k] = existing;
                        return;
                    }
                }
                if (countRef >= locks.Length) return;
                ids[countRef] = unitId;
                locks[countRef] = new GameHud.ElevatedStrikeLock
                {
                    SimPos = simPos,
                    IsFinal = isFinal,
                    IsPreview = isPreview,
                };
                countRef++;
            }

            // Highlight visible enemies already caught inside committed bounce corridors or a committed final dive.
            for (int i = 0; i < count - 1; i++)
            {
                var fromXY = new System.Numerics.Vector2(nodes[i].X, nodes[i].Y);
                var toXY = new System.Numerics.Vector2(nodes[i + 1].X, nodes[i + 1].Y);
                bool toWall = nodes[i + 1].W > 0.5f;
                if (chain.TryGetWallChainSegmentStrikeTarget(world, caster, fromXY, toXY, toWall, out int targetId, out var targetPos))
                    AddStrikeLock(world, this, strikeLocks, lockUnitIds, ref lockCount, targetId, targetPos, isFinal: !toWall, isPreview: false);
            }

            bool hasPreview = false;
            Vector4 previewTarget = default;
            Color previewColor = new Color(1.00f, 0.74f, 0.16f, 0.98f);

            // Hide the Q/W cursor leg if the player is explicitly aiming an unrelated ability (e.g. roof vault F or knife throw R).
            bool aimingWallKick = activeBuildingTarget != null && activeBuildingTarget.BuildingPrefersWallKick(caster);
            bool aimingOtherAbility = aimSlot >= 0 && !aimingWallChainRelease && !aimingWallKick;
            if (!chain.IsWallChainClosed(caster) && overWorld && !aimingOtherAbility)
            {
                var last = nodes[count - 1];
                var origin = new System.Numerics.Vector2(last.X, last.Y);
                float maxRange = chain.WallChainBounceRange(caster);

                IBuildingTargetAbility wallKickTarget = !aimingWallChainRelease && aimingWallKick
                    ? activeBuildingTarget
                    : null;
                if (!aimingWallChainRelease && wallKickTarget == null && chain.CanAddWallChainBounce(caster) && slots != null)
                {
                    for (int i = 0; i < slots.Count; i++)
                    {
                        if (slots[i] < 0 || !world.IsSlotVisible(caster, slots[i])) continue;
                        var ab = world.ActiveForm(caster, slots[i]);
                        if (ab is IBuildingTargetAbility bt && bt.BuildingPrefersWallKick(caster)
                            && bt.ShouldHighlightBuildings(world, caster)
                            && ab.CanUseInCurrentState(world, caster))
                        {
                            wallKickTarget = bt;
                            break;
                        }
                    }
                }

                if (!aimingWallChainRelease && hoveredBuildingId >= 0 && wallKickTarget != null)
                {
                    // Hovering a building while Q bounces remain: preview wall-kick if valid, or suppress bogus ground dive if invalid.
                    if (wallKickTarget.IsBuildingTargetValid(world, caster, hoveredBuildingId, out _)
                        && MapWorld.Current != null
                        && MapWorld.Current.TrySampleBuildingSurface(
                            hoveredBuildingId, origin, groundPoint, maxRange, forceWallCling: true, out var sample, pickRay))
                    {
                        previewTarget = new Vector4(sample.Pos.X, sample.Pos.Y, sample.HeightUnits, 1f);
                        previewColor = new Color(1.00f, 0.34f, 0.56f, 0.98f);
                        hasPreview = true;
                        if (chain.TryGetWallChainSegmentStrikeTarget(world, caster, origin, sample.Pos, toWall: true, out int bounceLockId, out var bounceLockPos))
                            AddStrikeLock(world, this, strikeLocks, lockUnitIds, ref lockCount, bounceLockId, bounceLockPos, isFinal: false, isPreview: true);
                    }
                }
                else if (worldInput && float.IsFinite(groundPoint.X) && float.IsFinite(groundPoint.Y))
                {
                    System.Numerics.Vector2 land;
                    if (!chain.TryResolveWallChainGroundLanding(world, caster, groundPoint, out land))
                    {
                        float diveRange = chain.WallChainFinalDiveRange(caster);
                        var delta = groundPoint - origin;
                        float dist = delta.Length();
                        land = diveRange > 0f && dist > diveRange && dist > 1e-4f
                            ? origin + (delta / dist) * diveRange
                            : groundPoint;
                    }

                    var finalEnd = land;
                    if (chain.TryGetWallChainSegmentStrikeTarget(world, caster, origin, land, toWall: false, out int diveLockId, out var diveLockPos))
                    {
                        var lockUnit = world.GetUnit(diveLockId);
                        finalEnd = lockUnit != null ? DrawnSimPos(lockUnit) : diveLockPos;
                        AddStrikeLock(world, this, strikeLocks, lockUnitIds, ref lockCount, diveLockId, diveLockPos, isFinal: true, isPreview: true);
                    }

                    previewTarget = new Vector4(finalEnd.X, finalEnd.Y, 0f, 0f);
                    previewColor = new Color(1.00f, 0.74f, 0.16f, 0.98f);
                    hasPreview = true;
                }
            }

            hud.ShowElevatedRoute(
                System.MemoryExtensions.AsSpan(nodes, 0, count),
                hasPreview,
                previewTarget,
                previewColor,
                System.MemoryExtensions.AsSpan(strikeLocks, 0, lockCount));
        }

        void UpdatePlacementLinkOverlays(
            Simulation world,
            Unit caster,
            System.Collections.Generic.IReadOnlyList<int> slots,
            GameSettings settings,
            int aimSlot,
            bool worldInput,
            System.Numerics.Vector2 groundPoint)
        {
            hud.ClearPlacementLinkCircles();
            if (world == null || caster == null || !caster.IsAlive || slots == null) return;

            bool activelyAiming = aimSlot >= 0;
            int inspectSlot = activelyAiming ? aimSlot : (settings.RangeOnHover ? HoveredSlot : -1);
            if (inspectSlot < 0 || inspectSlot >= slots.Count || slots[inspectSlot] < 0) return;

            var active = world.ActiveForm(caster, slots[inspectSlot]);
            if (!(active is IPlacementLinkPreviewAbility linkPreview)) return;

            System.Span<PlacementLinkAnchor> anchors = stackalloc PlacementLinkAnchor[8];
            int count = linkPreview.GetPlacementLinkAnchors(caster, anchors);
            if (count <= 0) return;

            bool hasCandidate = activelyAiming && worldInput;
            System.Numerics.Vector2 candidateSim = default;
            if (hasCandidate)
            {
                float range = active.RangeHintFor(caster);
                var origin = active.TryGetRangeOrigin(world, caster, out var customOrigin)
                    ? customOrigin
                    : caster.Position;
                var dir = Simulation.SafeDirection(origin, groundPoint, caster.Facing, out double rawDist);
                float dist = range > 0f ? (float)System.Math.Min(rawDist, range) : (float)rawDist;
                candidateSim = dist > 1e-3f ? origin + dir * dist : origin;
                hud.SetPlacementLinkCandidate(candidateSim);
            }

            var connectedCol = new Color(1.00f, 0.84f, 0.30f, 0.82f);
            var disconnectedCol = new Color(1.00f, 0.36f, 0.32f, 0.68f);
            var hoverNeutralCol = new Color(1.00f, 0.84f, 0.30f, 0.50f);
            var evictCol = new Color(1.00f, 0.44f, 0.24f, 0.82f);
            var minSpacingIdleCol = new Color(1.00f, 0.40f, 0.30f, 0.44f);
            var minSpacingBlockedCol = new Color(1.00f, 0.24f, 0.24f, 0.92f);

            bool anyTooClose = false;
            if (hasCandidate)
            {
                for (int i = 0; i < count; i++)
                {
                    float minR = anchors[i].MinSpacingRadius;
                    if (minR > 0f && System.Numerics.Vector2.DistanceSquared(anchors[i].Center, candidateSim) < minR * minR)
                    {
                        anyTooClose = true;
                        break;
                    }
                }
            }

            for (int i = 0; i < count; i++)
            {
                var a = anchors[i];
                if (a.MinSpacingRadius > 0f)
                {
                    bool blocked = hasCandidate
                        && System.Numerics.Vector2.DistanceSquared(a.Center, candidateSim) < a.MinSpacingRadius * a.MinSpacingRadius;
                    if (blocked)
                        hud.AddPlacementLinkCircle(a.Center, a.MinSpacingRadius, minSpacingBlockedCol, 2.4f, dashed: false, drawConnector: false);
                    else
                        hud.AddPlacementLinkCircle(a.Center, a.MinSpacingRadius, minSpacingIdleCol, 1.4f, dashed: true, drawConnector: false);
                }
                if (a.WillEvict)
                {
                    if (a.EvictMarkerRadius > 0f)
                        hud.AddPlacementLinkCircle(a.Center, a.EvictMarkerRadius, evictCol, 2.2f, dashed: true, drawConnector: false);
                    continue;
                }
                if (a.LinkRadius <= 0f) continue;

                if (!hasCandidate)
                {
                    hud.AddPlacementLinkCircle(a.Center, a.LinkRadius, hoverNeutralCol, 1.8f, dashed: true, drawConnector: false);
                }
                else
                {
                    bool inRange = System.Numerics.Vector2.DistanceSquared(a.Center, candidateSim) <= a.LinkRadius * a.LinkRadius;
                    if (inRange && !anyTooClose)
                        hud.AddPlacementLinkCircle(a.Center, a.LinkRadius, connectedCol, 2.2f, dashed: false, drawConnector: true);
                    else
                        hud.AddPlacementLinkCircle(a.Center, a.LinkRadius, disconnectedCol, 1.9f, dashed: true, drawConnector: false);
                }
            }
        }

        System.Numerics.Vector2 DrawnSimPos(Unit u) =>
            u != null && views != null && views.TryGetDrawnSimPosition(u.Id, out var p) ? p : (u?.Position ?? default);

        /// <summary>Cancels an armed attack-move, HUD/normal/release slot aim, or W aim on Escape; returns true if something was cancelled.</summary>
        internal bool TryCancelArmedOrder()
        {
            bool cancelled = attackArmed || attackReleaseArmed || armedSlot >= 0 || armedItemSlot >= 0
                || releaseAimSlot >= 0 || releaseAimItemSlot >= 0 || aimingW >= 0 || IsVectorAiming;
            attackArmed = false;
            attackReleaseArmed = false;
            armedSlot = -1;
            armedItemSlot = -1;
            releaseAimSlot = -1;
            releaseAimKeySlot = -1;
            releaseAimForMaster = false;
            releaseAimItemSlot = -1;
            releaseAimItemKeySlot = -1;
            CancelVectorAim();
            if (aimingW >= 0)
            {
                aimingW = -1;
                if (hud != null) hud.ClearDashRoute();
            }
            return cancelled;
        }

        void ClearTransientStateOnDisable()
        {
            inspectedUnitId = -1;
            CanCommandInspected = false;
            CommandHeroId = -1;
            IsCommandingMaster = false;
            if (net != null) net.SelectedTestUnitId = -1;
            TryCancelArmedOrder();
            ClearHoldChargeState();
            ClearRemoteCastGrace();
            suppressRmbMoveUntilRelease = false;
            cachedGroundCursorFrame = -1;
            cachedGroundCursorCam = null;
            ClearGrapplePreview();
            HoveredSlot = -1;
            HoveredItemSlot = -1;
            if (hud != null)
            {
                hud.ClearAimOverlays();
                hud.ClearGroundClicks();
                hud.cursorIllusions.Clear();
            }
            if (views != null) views.ClearHoveredUnit();
            GameCursor.Reset();
        }

        /// <summary>Keys of the ability slots, in <see cref="Loadouts.Slots"/> order.</summary>
        public static Key[] SlotKeys => GameSettings.Current.SlotKeys;

        int EnemyAttackTargetUnderCursor(Simulation world, Unit own, Vector2 cursor)
        {
            if (world == null || own == null) return -1;
            int id = PickUnitByRay(world, own, cursor, excludeUnitId: own.Id, includeTargetable: true, includeEnemyWardsOnly: true, includeAllWards: false);
            return id >= 0 && world.GetUnit(id) is Unit u && own.IsSkillOpponent(u) ? id : -1;
        }

        int HoverUnitUnderCursor(Simulation world, Unit own, Vector2 cursor) =>
            PickUnitByRay(world, own, cursor, excludeUnitId: -1, includeTargetable: true, includeEnemyWardsOnly: false, includeAllWards: true, includeProtected: true);

        int SelectUnitUnderCursor(Simulation world, Unit own, Vector2 cursor) =>
            PickUnitByRay(world, own, cursor, excludeUnitId: -1, includeTargetable: true, includeEnemyWardsOnly: false, includeAllWards: true, includeProtected: true, preferEnemy: false);

        /// <summary>Picks an allied hero under screen cursor for 3D-world item drag-and-drop transfer.</summary>
        internal int PickAllyHeroUnderScreenPos(Simulation world, Unit senderHero, Vector2 screenPos)
        {
            if (world == null || senderHero == null) return -1;
            int id = PickUnitByRay(world, senderHero, screenPos, excludeUnitId: senderHero.Id,
                includeTargetable: true, includeEnemyWardsOnly: false, includeAllWards: false, includeProtected: true, preferEnemy: false);
            if (id < 0) return -1;
            var u = world.GetUnit(id);
            return u != null && u.Kind == UnitKind.Hero && world.AreAllies(u, senderHero) && u.Id != senderHero.Id ? id : -1;
        }

        int TargetUnderCursor(Simulation world, Unit commandHero, Vector2 cursor, int excludeUnitId) =>
            PickUnitByRay(world, commandHero, cursor, excludeUnitId: excludeUnitId, includeTargetable: true, includeEnemyWardsOnly: false, includeAllWards: false);

        int TargetUnderCursorForAbility(Simulation world, Unit commandHero, Unit caster, Ability active, Vector2 cursor)
        {
            if (active == null) return TargetUnderCursor(world, commandHero, cursor, caster?.Id ?? -1);
            int exclude = active.AllowsSelfTarget(caster) ? -1 : (caster?.Id ?? -1);
            bool preferEnemy = !active.PrefersAllyTarget(caster);
            int picked = PickUnitByRay(world, commandHero, cursor, excludeUnitId: exclude, includeTargetable: true,
                includeEnemyWardsOnly: false, includeAllWards: false, includeProtected: false, preferEnemy: preferEnemy,
                filter: u => active.IsValidTarget(world, caster, CastTarget.On(u)));
            if (picked >= 0)
                return picked;
            if (active.PrefersAllyTarget(caster))
            {
                int allyProtected = PickUnitByRay(world, commandHero, cursor, excludeUnitId: exclude, includeTargetable: true,
                    includeEnemyWardsOnly: false, includeAllWards: false, includeProtected: true, preferEnemy: false,
                    filter: u => active.IsValidTarget(world, caster, CastTarget.On(u)));
                if (allyProtected >= 0) return allyProtected;
            }
            int fallback = PickUnitByRay(world, commandHero, cursor, excludeUnitId: exclude, includeTargetable: true,
                includeEnemyWardsOnly: false, includeAllWards: false, includeProtected: false, preferEnemy: preferEnemy);
            if (fallback < 0 && active.PrefersAllyTarget(caster))
            {
                fallback = PickUnitByRay(world, commandHero, cursor, excludeUnitId: exclude, includeTargetable: true,
                    includeEnemyWardsOnly: false, includeAllWards: false, includeProtected: true, preferEnemy: false);
            }
            return fallback;
        }

        int PickCommandBookTargetNearCursor(
            Simulation world, Unit commandHero, Unit caster, Ability active, ICommandBookAbility cmdBook,
            System.Numerics.Vector2 cursorPoint, bool validOnly)
        {
            if (world == null || caster == null || active == null || cmdBook == null) return -1;
            float snapRadius = cmdBook.CursorSnapRadius;
            if (snapRadius <= 0f) return -1;

            var remote = net != null && net.Client != null ? net.Client.RemoteWorld : null;
            int ownId = net != null && net.Client != null ? net.Client.OwnUnitId : -1;
            bool allowSelf = active.AllowsSelfTarget(caster);
            bool preferAlly = active.PrefersAllyTarget(caster);
            float maxDistSq = snapRadius * snapRadius;

            int bestId = -1;
            float bestDistSq = float.MaxValue;
            var units = world.Units;
            for (int i = 0; i < units.Count; i++)
            {
                var predicted = units[i];
                if (predicted == null || predicted.Kind != UnitKind.Hero || !predicted.IsAlive || predicted.IsHiddenFromMap)
                    continue;
                if (!allowSelf && predicted.Id == caster.Id)
                    continue;

                var shown = predicted.Id == ownId ? predicted : (remote?.GetUnit(predicted.Id) ?? predicted);
                if (!shown.IsAlive) continue;

                if (preferAlly)
                {
                    if (!world.AreAllies(predicted, caster)) continue;
                }
                else
                {
                    if (!world.AreHostile(caster, predicted)) continue;
                    if (!shown.IsTargetable || shown.IsProtected || predicted.IsComboProtected) continue;
                    if (!world.CanHitEnemy(caster, predicted, isDirect: true)) continue;
                    if (!world.IsVisibleTo(predicted, caster) || world.IsCamouflagedFrom(predicted, caster)) continue;
                }

                if (validOnly && !active.IsValidTarget(world, caster, CastTarget.On(predicted)))
                    continue;

                float dSq = System.Numerics.Vector2.DistanceSquared(cursorPoint, shown.Position);
                if (dSq <= maxDistSq && dSq < bestDistSq)
                {
                    bestDistSq = dSq;
                    bestId = predicted.Id;
                }
            }
            return bestId;
        }

        int PickUnitByRay(Simulation world, Unit own, Vector2 cursor, int excludeUnitId,
            bool includeTargetable, bool includeEnemyWardsOnly, bool includeAllWards,
            bool includeProtected = false, bool preferEnemy = true, System.Predicate<Unit> filter = null)
        {
            if (world == null || views == null || cam == null || net == null || net.Client == null) return -1;
            var ray = cam.ScreenPointToRay(cursor);
            var remote = net.Client.RemoteWorld;
            int ownTeam = own?.Team ?? -1;

            int bestEnemy = -1;
            int bestAlly = -1;
            float bestEnemyDist = float.MaxValue;
            float bestAllyDist = float.MaxValue;
            int bestAny = -1;
            float bestAnyDist = float.MaxValue;

            var units = world.Units;
            for (int i = 0; i < units.Count; i++)
            {
                var predicted = units[i];
                if (predicted.Id == excludeUnitId) continue;
                var unit = predicted.Id == net.Client.OwnUnitId ? predicted : (remote.GetUnit(predicted.Id) ?? predicted);
                bool isOpponent = own != null && own.IsSkillOpponent(predicted);
                bool matches = (includeTargetable && unit.IsTargetable && (includeProtected || !unit.IsProtected || (own != null && world.AreAllies(unit, own) && !isOpponent)))
                    || (includeAllWards && unit.Kind == UnitKind.Ward && unit.IsAlive)
                    || (includeEnemyWardsOnly && unit.Kind == UnitKind.Ward && unit.IsAlive && own != null && world.AreHostile(own, unit));
                if (!matches) continue;
                if (filter != null && !filter(predicted)) continue;

                if (!views.TryGetPickCapsule(unit.Id, unit, out var bottom, out var top, out float radius))
                    continue;
                if (!RayIntersectsVerticalCapsule(ray, bottom, top, radius, out float hitDist))
                    continue;

                if (!preferEnemy)
                {
                    if (hitDist < bestAnyDist) { bestAnyDist = hitDist; bestAny = unit.Id; }
                    continue;
                }
                bool enemy = includeEnemyWardsOnly
                    ? (unit.Kind == UnitKind.Ward ? (own != null && world.AreHostile(own, unit)) : isOpponent)
                    : isOpponent;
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

        void ShowWPreview(Simulation world, Unit own, ZenitsuW ability, System.Numerics.Vector2 target, bool charging)
        {
            float maxCast = ability.CastTimeFor(own);
            float progress = charging ? ability.Progress(own) : Mathf.Clamp01(ZenitsuD.Of(own).StoredCharge / Mathf.Max(1e-4f, maxCast));
            ability.BuildRoute(world, own, own.Position, target, own.Facing, progress, wPreviewRoute);
            int count = wPreviewRoute.Count;
            System.Span<System.Numerics.Vector2> route = stackalloc System.Numerics.Vector2[count];
            for (int i = 0; i < count; i++) route[i] = wPreviewRoute[i];
            hud.ShowDashRoute(own.Position, route);
        }

        // First W chooses the cursor on key-up; a second press releases the charge.
        bool UpdateWAim(Simulation world, Unit own, ZenitsuW ability, GameSettings settings, Keyboard keyboard, Mouse mouse, bool hasAimPoint, System.Numerics.Vector2 castPoint, int wKeySlot = 1)
        {
            bool keepVectorRoute = HasVectorRoutePreview || (own != null && own.Casting is IVectorBounceAbility && own.CastTarget.IsVector);
            if (ability == null || !own.IsAlive || IsHardStunned(own))
            {
                aimingW = -1;
                if (hud != null && !keepVectorRoute) hud.ClearDashRoute();
                return false;
            }
            var slotBind = settings.GetSlotBind(wKeySlot);
            bool charging = own.Casting == ability;
            bool normalArmed = armedSlot == 1;
            bool useReleaseAim = !slotBind.IsEmpty && !slotBind.UsesWheel && settings.GetEffectiveSlotCastMode(1) != CastMode.Normal;
            bool hudAlive = hud != null;

            if (!normalArmed && useReleaseAim)
            {
                if (settings.IsBindPressed(slotBind, keyboard, mouse) && !charging
                    && !settings.IsSelfCastActiveFor(slotBind, keyboard, mouse)
                    && ValidateSlotBeforeAim(world, own, own, Loadouts.Slots(own.Loadout)[1], ability, 1))
                {
                    ClearReadOnlyInspect();
                    aimingW = own.Id;
                    armedSlot = -1;
                    armedItemSlot = -1;
                    releaseAimSlot = -1;
                    releaseAimKeySlot = -1;
                    releaseAimForMaster = false;
                    releaseAimItemSlot = -1;
                    releaseAimItemKeySlot = -1;
                    attackArmed = false;
                    attackReleaseArmed = false;
                    CancelVectorAim();
                }
                bool release = slotBind.BaseWasReleasedThisFrame(keyboard, mouse) && aimingW == own.Id && !charging;
                if (release || !IsBaseBindHeld(slotBind, keyboard, mouse) || aimingW != own.Id || charging) aimingW = -1;
                if (hudAlive && (charging ? !hud.LobbyBlocking : hasAimPoint && aimingW == own.Id && ability.IsReady))
                    ShowWPreview(world, own, ability, charging ? own.CastTarget.Point : castPoint, charging);
                else if (hudAlive && !keepVectorRoute) hud.ClearDashRoute();
                return release;
            }

            aimingW = -1;
            if (hudAlive && (charging || (normalArmed && hasAimPoint && ability.IsReady)))
                ShowWPreview(world, own, ability, charging ? own.CastTarget.Point : castPoint, charging);
            else if (hudAlive && !keepVectorRoute) hud.ClearDashRoute();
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

        bool TryOpenProjectionPicker(Unit hero, Unit caster, int abilityIndex, Ability active)
        {
            if (!(active is IItemProjectionAbility)) return false;
            if (net?.Client?.World is Simulation w && w.IsMasterAbilityLockedInDuel(caster, active))
            {
                NotifyRejected(-1, w.Rounds.TohnoMansionEvent.Active ? "МАСТЕРА ЗАБЛОКИРОВАНЫ" : "ДО НАЧАЛА ДУЭЛИ");
                return true;
            }
            ClearReadOnlyInspect();
            OpenProjectionPicker(hero, caster, abilityIndex);
            return true;
        }

        internal void OpenProjectionPicker(Unit hero, Unit caster, int abilityIndex)
        {
            ClearReadOnlyInspect();
            armedSlot = armedItemSlot = releaseAimSlot = releaseAimKeySlot = releaseAimItemSlot = releaseAimItemKeySlot = -1;
            releaseAimForMaster = false;
            attackArmed = attackReleaseArmed = false;
            hud?.ToggleItemProjection(hero, caster, abilityIndex);
        }

        internal void QueueMasterProjectionCast(int abilityIndex, ItemId item)
        {
            if (item == ItemId.None) return;
            QueueCommandOrder(Order.CastLine(abilityIndex, default, (int)item).WithMaster(true));
        }

        internal void OpenContractPicker(Unit hero, int slot)
        {
            ClearReadOnlyInspect();
            armedSlot = armedItemSlot = releaseAimSlot = releaseAimKeySlot = releaseAimItemSlot = releaseAimItemKeySlot = -1;
            releaseAimForMaster = false;
            attackArmed = attackReleaseArmed = false;
            CancelVectorAim();
            hud?.ToggleContractPicker(hero, slot);
        }

        internal void QueueContractTarget(int slot, int targetUnitId)
        {
            if (slot < 0 || slot >= ItemCatalog.MainSlotCount || targetUnitId < 0) return;
            QueueCommandOrder(Order.UseItem(slot, default, targetUnitId));
        }

        bool TryCastTopBarCommandBook(
            Simulation world, Unit commandHero, Unit caster, int index, int slot,
            Ability active, ICommandBookAbility cmdBook, int targetUnitId, bool forMaster, out bool handled)
        {
            handled = false;
            if (world == null || commandHero == null || caster == null || active == null || cmdBook == null
                || targetUnitId < 0 || !cmdBook.CanCastViaTopBar(world, caster))
                return false;
            var target = world.GetUnit(targetUnitId);
            if (target == null || target.Kind != UnitKind.Hero)
                return false;

            bool targetsAllies = cmdBook.TargetsAllies(caster);
            if (targetsAllies)
            {
                if (!world.AreAllies(target, caster)) return false;
                if (target.Id == caster.Id && !active.AllowsSelfTarget(caster)) return false;
            }
            else
            {
                if (!world.AreHostile(caster, target)) return false;
            }

            handled = true;
            if (!target.IsAlive || target.IsHiddenFromMap)
            {
                NotifyRejected(slot, "НЕДОСТУПНАЯ ЦЕЛЬ");
                return false;
            }

            bool globalTopBar = cmdBook.CanCastGloballyViaTopBar(world, caster);
            if (!targetsAllies && !globalTopBar
                && (!world.IsVisibleTo(target, caster) || world.IsCamouflagedFrom(target, caster)))
            {
                NotifyRejected(slot, "НЕДОСТУПНАЯ ЦЕЛЬ");
                return false;
            }
            if (!globalTopBar && !cmdBook.IsTopBarTargetInRange(world, caster, target))
            {
                NotifyRejected(slot, "СЛИШКОМ ДАЛЕКО");
                return false;
            }

            float targetCd = world.Wtf ? 0f : cmdBook.TargetCooldownRemaining(target.Id);
            if (targetCd > 1e-4f)
            {
                NotifyRejected(slot, $"КД НА ЦЕЛЬ ({targetCd:0.0} с)");
                return false;
            }
            if (!ValidateSlotBeforeAim(world, commandHero, caster, index, active, slot))
                return false;
            if (!active.IsValidTarget(world, caster, CastTarget.On(target)))
            {
                NotifyRejected(slot, "НЕДОСТУПНАЯ ЦЕЛЬ");
                return false;
            }
            if (world.IsAbilityCastBlockedByModifiers(caster, active, CastTarget.On(target), out string blockReason))
            {
                NotifyRejected(slot, blockReason);
                return false;
            }

            QueueCommandOrder(Order.CastOn(index, target.Id, target.Position).WithMaster(forMaster));
            return true;
        }

        internal bool TryCastArmedTopBarAbility(int targetUnitId)
        {
            if (armedSlot < 0 || targetUnitId < 0 || net == null || net.Client == null) return false;
            var world = net.Client.World;
            var commandHero = ResolveCommandHero(world);
            if (world == null || commandHero == null) return false;
            var caster = ResolveControlledUnit(world, commandHero);
            if (caster == null || !caster.IsAlive || caster.Kind == UnitKind.Master) return false;
            var slots = Loadouts.Slots(caster.Loadout);
            if (armedSlot >= slots.Count || slots[armedSlot] < 0) return false;
            int index = slots[armedSlot];
            if (!world.IsSlotVisible(caster, index)) return false;
            var active = world.ActiveForm(caster, index);
            if (!(active is ICommandBookAbility cmdBook))
                return false;

            int slot = armedSlot;
            bool cast = TryCastTopBarCommandBook(world, commandHero, caster, index, slot,
                active, cmdBook, targetUnitId, forMaster: false, out bool handled);
            if (!handled) return false;
            if (cast) armedSlot = -1;
            return true;
        }

        static bool IsCommandBookOpenLocked(Simulation world, Unit hero, Ability active) =>
            GameSettings.Current.LockCommandBookWhenFull
            && active is ICommandBookAbility book
            && book.TryGetCommandBookState(world, hero, out var state)
            && state.AllSlotsConfigured;
        bool TryOpenCommandBook(Simulation world, Unit hero, Unit caster, Ability active)
        {
            if (world == null || hero == null || caster == null || caster.Kind != UnitKind.Hero) return false;
            if (!(active is ICommandBookAbility book) || !book.ShouldOpenCommandBookOnPress(world, caster)) return false;
            OpenCommandBook(world, hero);
            return true;
        }

        internal void OpenCommandBook(Simulation world, Unit hero)
        {
            if (world == null || hero == null) return;
            if (GameSettings.Current.LockCommandBookWhenFull && hud?.IsCommandBookOpen != true)
            {
                for (int i = 0; i < hero.Abilities.Count; i++)
                {
                    if (hero.Abilities[i] is ICommandBookAbility book
                        && book.TryGetCommandBookState(world, hero, out var state)
                        && state.AllSlotsConfigured)
                        return;
                }
            }
            ClearReadOnlyInspect();
            armedSlot = armedItemSlot = releaseAimSlot = releaseAimKeySlot = releaseAimItemSlot = releaseAimItemKeySlot = -1;
            attackArmed = attackReleaseArmed = false;
            CancelVectorAim();
            hud?.ToggleCommandBook(world, hero);
        }

        void NotifyRejected(int slot, string reason)
        {
            if (hud != null) hud.NotifySlotRejected(slot, reason);
        }

        static float MaxStunRemainingSeconds(Unit unit)
        {
            if (unit == null) return 0f;
            float max = 0f;
            var mods = unit.Modifiers;
            for (int i = 0; i < mods.Count; i++)
            {
                var m = mods[i];
                if (!m.Stuns) continue;
                if (m.InfiniteDuration) return float.PositiveInfinity;
                if (m.Remaining > max) max = m.Remaining;
            }
            return max;
        }

        static float MaxSilenceRemainingSeconds(Unit unit)
        {
            if (unit == null) return 0f;
            float max = 0f;
            var mods = unit.Modifiers;
            for (int i = 0; i < mods.Count; i++)
            {
                var m = mods[i];
                if (!m.Silences) continue;
                if (m.InfiniteDuration) return float.PositiveInfinity;
                if (m.Remaining > max) max = m.Remaining;
            }
            return max;
        }

        // An aimed strike that a stun does not prevent keeps its aim.
        bool StunBreaksAim(Simulation world, Unit unit)
        {
            if (!IsHardStunned(unit)) return false;
            int slot = armedSlot >= 0 ? armedSlot : releaseAimSlot;
            var slots = Loadouts.Slots(unit.Loadout);
            return world == null || slot < 0 || slot >= slots.Count || slots[slot] < 0
                || !Simulation.CanCastThroughControl(unit, world.ActiveForm(unit, slots[slot]));
        }

        bool ValidateSlotBeforeAim(Simulation world, Unit hero, Unit caster, int index, Ability active, int slot, bool selfCast = false)
        {
            var effectiveHero = caster.Kind == UnitKind.Master
                ? (world.GetMasterTargetHero(caster) ?? hero)
                : (caster ?? hero);
            if (effectiveHero == null || !effectiveHero.IsAlive) { NotifyRejected(slot, "ГЕРОЙ ПОГИБ"); return false; }
            float abilityCdLead = RemoteAbilityBufferLeadSeconds(caster);
            var vis = AbilityVisual.For(active);
            if (caster.Kind != UnitKind.Master)
            {
                if (world.IsAbilityBlockedInDuel(caster, active))
                {
                    NotifyRejected(slot, world.Rounds.TohnoMansionEvent.Active ? "КОМБО ЗАБЛОКИРОВАНО В ПОМЕСТЬЕ"
                        : "КОМБО ЗАБЛОКИРОВАНО В ДУЭЛИ");
                    return false;
                }
            }
            if (caster.Kind == UnitKind.Master)
            {
                if (world.Rounds.Duel.IsTriadArena && LocalTriadRole != TriadRole.Hands)
                {
                    NotifyRejected(slot, "МАСТЕР У РУК");
                    return false;
                }
                if (world.IsMasterBlockedInMansionEvent(caster)) { NotifyRejected(slot, "МАСТЕРА ЗАБЛОКИРОВАНЫ"); return false; }
                if (world.Rounds.Duel.IsPreFight) { NotifyRejected(slot, "ДО НАЧАЛА ДУЭЛИ"); return false; }
                if (world.IsCombatFrozenByRoundEvent) { NotifyRejected(slot, "ФИНАЛ РАУНДА"); return false; }
                if (world.Rounds.InBuyPhase) { NotifyRejected(slot, "ФАЗА ЗАКУПКИ"); return false; }
                if (world.IsMasterAbilityLockedInDuel(caster, active))
                {
                    NotifyRejected(slot, world.Rounds.Duel.IsPreFight ? "ДО НАЧАЛА ДУЭЛИ" : "ПЕЧАТИ ЗАБЛОКИРОВАНЫ");
                    return false;
                }
                if (caster.MasterState == MasterState.Downed)
                {
                    NotifyRejected(slot, MasterCore.IsPermanentlyDead(caster) ? "МАСТЕР МЁРТВ" : "МАСТЕР ПОВЕРЖЕН");
                    return false;
                }
                if (IsHardStunned(caster)) { NotifyRejected(slot, "ОГЛУШЕНИЕ"); return false; }
                if (IsHardSilenced(caster)) { NotifyRejected(slot, "БЕЗМОЛВИЕ"); return false; }
                if (caster.HasModifierActionBlocker) { NotifyRejected(slot, "КОНТРОЛЬ"); return false; }
                if (active is MasterAbilityBase mb)
                {
                    if (world.Rounds.Duel.IsClassicFighting && mb.AppliesDuelTeamLockout
                        && MasterCoreAbility.Of(caster) is MasterCoreAbility duelCore
                        && duelCore.DuelLockoutRemaining > Mathf.Max(1e-4f, abilityCdLead))
                    {
                        NotifyRejected(slot, "КД СОЮЗНИКА");
                        return false;
                    }
                    if (active.IsExhausted(world, caster))
                    {
                        NotifyRejected(slot, "ИСЧЕРПАНО");
                        return false;
                    }
                    if (mb.IsCommonSeal ? effectiveHero.AreSealsRevoked : effectiveHero.AreMasterAbilitiesRevoked)
                    {
                        NotifyRejected(slot, "ПЕЧАТИ БЛОКИРОВАНЫ");
                        return false;
                    }
                    if (!mb.IsCommonSeal && caster.MasterState == MasterState.LenLastStand)
                    {
                        NotifyRejected(slot, "НЕДОСТУПНО");
                        return false;
                    }
                    if (mb.RequiresHeroUnstunned && IsHardStunned(effectiveHero))
                    {
                        NotifyRejected(slot, "ГЕРОЙ ОГЛУШЁН");
                        return false;
                    }
                    if (!active.IsReadyFor(world, caster) && (abilityCdLead <= 0f || active.CooldownRemaining > abilityCdLead))
                    {
                        NotifyRejected(slot, "ПЕРЕЗАРЯДКА");
                        return false;
                    }
                    if (!world.Wtf && caster.MasterMana < mb.EffectiveManaCost(world, caster))
                    {
                        NotifyRejected(slot, "НЕТ ПЕЧАТЕЙ");
                        return false;
                    }
                    if (!mb.BypassesMasterBusy)
                    {
                        if (caster.Casting != null && caster.Casting != active
                            && !caster.Casting.CancelsOnMoveOrOtherCastFor(caster)
                            && (abilityCdLead <= 0f || caster.CastRemaining > abilityCdLead))
                        {
                            NotifyRejected(slot, "МАСТЕР ЗАНЯТ");
                            return false;
                        }
                        if (caster.HasActionBlocker)
                        {
                            NotifyRejected(slot, "МАСТЕР ЗАНЯТ");
                            return false;
                        }
                    }
                }
                string masterReason = vis?.RejectReason?.Invoke(world, effectiveHero, caster, active);
                if (masterReason != null) { NotifyRejected(slot, masterReason); return false; }
                return true;
            }

            var stateUnit = caster ?? hero;
            if (world.IsInVoidTrial(caster))
            {
                if (!world.AllowsAbilityInVoidTrial(caster, active))
                {
                    NotifyRejected(slot, "ПУСТОТА");
                    return false;
                }
            }
            else
            {
                if (world.Rounds.Duel.IsTriadArena && LocalTriadRole != TriadRole.Head) { NotifyRejected(slot, "СПОСОБНОСТИ У ГОЛОВЫ"); return false; }
                if (world.Rounds.Duel.IsPreFight) { NotifyRejected(slot, "ДО НАЧАЛА ДУЭЛИ"); return false; }
                if (world.IsCombatFrozenByRoundEvent) { NotifyRejected(slot, "ФИНАЛ РАУНДА"); return false; }
                if (world.IsBenchedInDuel(caster)) { NotifyRejected(slot, "ДУЭЛЬ 1×1"); return false; }
                if (world.Rounds.InBuyPhase && !active.UsableInBuyPhaseFor(caster)) { NotifyRejected(slot, "ФАЗА ЗАКУПКИ"); return false; }
            }
            bool throughControl = Simulation.CanCastThroughControl(stateUnit, active);
            if (!active.CanUseWhileStunned && !throughControl && IsHardStunned(stateUnit)) { NotifyRejected(slot, "ОГЛУШЕНИЕ"); return false; }
            if (!throughControl && IsHardSilenced(stateUnit)) { NotifyRejected(slot, "БЕЗМОЛВИЕ"); return false; }
            if (stateUnit.IsAbilityDisabled(index, active))
            {
                world.IsAbilityCastBlockedByModifiers(stateUnit, active, CastTarget.None, out string disableReason);
                NotifyRejected(slot, disableReason ?? "СТРАНИЦА ВЫРВАНА");
                return false;
            }
            if (active.IsLocked(world, stateUnit)) { NotifyRejected(slot, "НУЖНА РЕЛИКВИЯ"); return false; }
            if (active.IsExhausted(world, stateUnit)) { NotifyRejected(slot, "ИСЧЕРПАНО"); return false; }
            bool canBypassCd = selfCast ? active.CanBypassCooldownForSelfCast(stateUnit) : active.CanBypassCooldown(stateUnit);
            if (!active.IsReady && !canBypassCd && stateUnit.Casting != active
                && (abilityCdLead <= 0f || active.CooldownRemaining > abilityCdLead))
            {
                NotifyRejected(slot, "ПЕРЕЗАРЯДКА");
                return false;
            }
            string heroReason = vis?.RejectReason?.Invoke(world, stateUnit, caster, active);
            if (heroReason != null) { NotifyRejected(slot, heroReason); return false; }
            return true;
        }

        void ValidateInspectedUnit(Simulation world, Unit own, Unit master)
        {
            if (inspectedUnitId < 0) return;
            var ownVehicle = own != null && world != null ? world.GetDrivenVehicle(own) : null;
            if (world == null || (own != null && inspectedUnitId == own.Id) || (master != null && inspectedUnitId == master.Id)
                || (ownVehicle != null && inspectedUnitId == ownVehicle.Id))
            {
                SetInspectedUnit(-1);
                return;
            }
            var drawnSim = (net != null ? net.Client?.RemoteWorld : null) ?? world;
            if (drawnSim.GetUnit(inspectedUnitId) == null)
                SetInspectedUnit(-1);
        }

        static bool HasDirectSlotInterceptModifier(Unit unit, int slot)
        {
            if (unit == null) return false;
            var mods = unit.Modifiers;
            for (int i = 0; i < mods.Count; i++)
                if (mods[i].InterceptsDirectSlotCast(unit, slot)) return true;
            return false;
        }

        static bool TryFindGroundAttackAbility(Simulation world, Unit caster, out IAttackMoveGroundAbility found)
        {
            found = null;
            if (world == null || caster == null || caster.IsDisarmed) return false;
            var abs = caster.Abilities;
            for (int i = 0; i < abs.Count; i++)
            {
                if (abs[i] is IAttackMoveGroundAbility g && g.HasGroundAttackReady(world, caster))
                {
                    found = g;
                    return true;
                }
            }
            return false;
        }

        static bool TryGetAttackUnitShadowRange(Simulation world, Unit caster, out float range)
        {
            if (world != null && caster != null && !caster.IsDisarmed)
            {
                var abs = caster.Abilities;
                for (int i = 0; i < abs.Count; i++)
                {
                    if (abs[i] is IAttackUnitShadowAbility shadow && shadow.HasAttackUnitRange(world, caster, out range))
                        return true;
                }
            }
            range = 0f;
            return false;
        }

        int cachedGroundCursorFrame = -1;
        Camera cachedGroundCursorCam;
        Vector2 cachedGroundCursorMousePos;
        Vector3 cachedGroundCursorCamPos;
        Quaternion cachedGroundCursorCamRot;
        float cachedGroundCursorFov;
        bool cachedGroundCursorHit;
        System.Numerics.Vector2 cachedGroundCursorPoint;

        static bool SameCameraTransform(Transform camTr, Vector3 pos, Quaternion rot)
        {
            var p = camTr.position;
            var r = camTr.rotation;
            return p.x == pos.x && p.y == pos.y && p.z == pos.z
                && r.x == rot.x && r.y == rot.y && r.z == rot.z && r.w == rot.w;
        }

        bool TryGetCachedGroundCursor(Mouse mouse, Vector2 mousePos, out System.Numerics.Vector2 point)
        {
            if (mouse == null || cam == null)
            {
                point = default;
                return false;
            }
            int frame = Time.frameCount;
            var camTr = cam.transform;
            if (cachedGroundCursorFrame == frame
                && cachedGroundCursorCam == cam
                && cachedGroundCursorMousePos.x == mousePos.x
                && cachedGroundCursorMousePos.y == mousePos.y
                && cachedGroundCursorFov == cam.fieldOfView
                && SameCameraTransform(camTr, cachedGroundCursorCamPos, cachedGroundCursorCamRot))
            {
                point = cachedGroundCursorPoint;
                return cachedGroundCursorHit;
            }
            bool hit = CursorOnGround(mousePos, out point);
            cachedGroundCursorFrame = frame;
            cachedGroundCursorCam = cam;
            cachedGroundCursorMousePos = mousePos;
            cachedGroundCursorCamPos = camTr.position;
            cachedGroundCursorCamRot = camTr.rotation;
            cachedGroundCursorFov = cam.fieldOfView;
            cachedGroundCursorHit = hit;
            cachedGroundCursorPoint = point;
            return hit;
        }

        bool CursorOnGround(Mouse mouse, out System.Numerics.Vector2 point)
        {
            if (mouse == null) { point = default; return false; }
            return ScreenPointOnGround(mouse.position.ReadValue(), out point);
        }

        bool CursorOnGround(Vector2 mousePos, out System.Numerics.Vector2 point) =>
            ScreenPointOnGround(mousePos, out point);

        internal bool ScreenPointOnGround(Vector2 position, out System.Numerics.Vector2 point)
        {
            if (cam == null) { point = default; return false; }
            var ray = cam.ScreenPointToRay(position);
            if (views != null && views.IllusionCameraFocus.MansionFlashbackActive && views.ActiveOwnUnit != null)
            {
                var mPlane = new Plane(Vector3.up, new Vector3(0f, views.IllusionCameraFocus.MansionGroundY, 0f));
                if (mPlane.Raycast(ray, out float mDist))
                {
                    var mansionSim = WorldScale.ToSim(ray.GetPoint(mDist));
                    point = views.ActiveOwnUnit.Position + (mansionSim - views.IllusionCameraFocus.MansionSimPos);
                    return true;
                }
            }
            if (MapWorld.Current != null && MapWorld.Current.RayGround(ray, out point))
                return true;
            if (Ground.Raycast(ray, out float distance))
            {
                point = WorldScale.ToSim(ray.GetPoint(distance));
                return true;
            }
            point = default;
            return false;
        }

        internal System.Numerics.Vector2 ClampCursorRingPoint(Simulation world, System.Numerics.Vector2 point)
        {
            if (world == null || DraggingShareableItem || IsAttackArmed || TryGetVectorBouncePoint(out _, out _))
                return point;
            int aimItemSlot = armedItemSlot >= 0 ? armedItemSlot : releaseAimItemSlot;
            if (aimItemSlot >= 0) return point;
            int aimSlot = armedSlot >= 0 ? armedSlot : (releaseAimSlot >= 0 ? releaseAimSlot : vectorSlot);
            if (aimSlot < 0) return point;
            var commandHero = ResolveCommandHero(world);
            if (commandHero == null) return point;
            var caster = ResolveControlledUnit(world, commandHero);
            if (caster == null || !caster.IsAlive) return point;
            var slots = Loadouts.Slots(caster.Loadout);
            if (aimSlot >= slots.Count || slots[aimSlot] < 0) return point;
            var active = world.ActiveForm(caster, slots[aimSlot]);
            return active != null ? active.ClampAreaCenter(world, caster, point) : point;
        }

        void ShowPointerClick(Vector2 mousePos, System.Numerics.Vector2 point, GameHud.GroundClickKind kind, float scale)
        {
            if (hud == null) return;
            hud.ShowGroundClick(point, kind, scale);
            var layout = hud.cursorIllusions;
            if (!layout.Active) return;
            for (int i = 0; i < CursorIllusions.Count; i++)
                if (i != layout.LiveIndex && ScreenPointOnGround(layout.ScreenPoint(mousePos, i), out var decoy))
                    hud.ShowGroundClick(decoy, kind, scale);
        }

        static bool HasAllyRequiringTransferRange(Simulation world, Unit hero)
        {
            if (world == null || hero == null || hero.Kind != UnitKind.Hero) return false;
            bool heroInBase = world.IsPhysicallyInOwnBase(hero);
            for (int i = 0; i < world.Units.Count; i++)
            {
                var u = world.Units[i];
                if (u.Kind != UnitKind.Hero || !world.AreAllies(u, hero) || u.Id == hero.Id || !u.IsAlive) continue;
                if (!heroInBase || !world.IsPhysicallyInOwnBase(u))
                    return true;
            }
            return false;
        }

        void RefreshHoverAndAimOverlays()
        {
            var world = net != null ? net.Client?.World : null;
            var own = net != null ? net.Client?.OwnUnit : null;
            if (hud != null)
                hud.cursorIllusions.Update(own, !hud.isActiveAndEnabled || hud.LobbyBlocking || world == null
                    || world.Paused || (views != null && views.ActiveFirstPersonCamera.Active));
            var master = own != null && world != null ? world.GetMaster(own) : null;
            SyncCommandSelectionState(world, own, master, out var commandHero, out var controlled);
            var slots = Loadouts.Slots(controlled?.Loadout);
            var mouse = Mouse.current;
            bool hudAlive = hud != null;
            ResolveTriadCursorScreenPos(world, mouse, hudAlive, out var mousePos, out bool triadScopeOverWorld);
            var point = default(System.Numerics.Vector2);
            bool overWorld = net != null && net.Client != null && mouse != null
                && (triadScopeOverWorld || hud == null || !hud.BlocksWorldInput(mousePos));
            bool worldInput = overWorld && TryGetCachedGroundCursor(mouse, mousePos, out point);
            HasGroundCursor = worldInput;
            if (worldInput) GroundCursor = point;
            UpdateOverlays(world, commandHero, controlled, slots, GameSettings.Current, mousePos, overWorld, worldInput, point);
        }

        static bool ResolveGroundZoneWantsAttackMove(IGroundZoneInteractAbility zone, Unit unit, GameSettings settings) =>
            zone.UserInteractPreference(unit) switch
            {
                GroundZoneInteractPreference.Portal => settings.GroundZoneInteractByAttackClick,
                GroundZoneInteractPreference.Track => settings.GroundTrackInteractByAttackClick,
                _ => zone.UsesAttackMoveInteract(unit),
            };

        bool TryInteractGroundZone(Simulation world, Unit unit, System.Numerics.Vector2 point, Vector2 mousePos, bool fromAttackMove, bool allowAllyAttackMoveFallback = false)
        {
            if (unit == null) return false;
            System.Span<System.Numerics.Vector4> zones = stackalloc System.Numerics.Vector4[8];
            Ray? camRay = cam != null ? cam.ScreenPointToRay(mousePos) : (Ray?)null;
            var settings = GameSettings.Current;
            bool useAttackClickSetting = settings.GroundZoneInteractByAttackClick;

            bool hit2D = false;
            float best2DDistSq = float.PositiveInfinity;
            int best2DAbilityIndex = -1;
            bool hit3D = false;
            float best3DDist = float.MaxValue;
            System.Numerics.Vector2 best3DPoint = default;
            int best3DAbilityIndex = -1;

            if (!allowAllyAttackMoveFallback)
            {
                for (int i = 0; i < unit.Abilities.Count; i++)
                {
                    if (!(unit.Abilities[i] is IGroundZoneInteractAbility zone))
                        continue;
                    bool wantsAttackMove = ResolveGroundZoneWantsAttackMove(zone, unit, settings);
                    if (wantsAttackMove != fromAttackMove)
                        continue;
                    if (zone.MatchesInteractiveZone(unit, point))
                    {
                        float dSq = zone.InteractiveZoneDistanceSq(unit, point);
                        if (!hit2D || dSq < best2DDistSq)
                        {
                            hit2D = true;
                            best2DDistSq = dSq;
                            best2DAbilityIndex = i;
                        }
                        continue;
                    }
                    if (!hit2D && camRay.HasValue)
                    {
                        int zoneCount = zone.GetInteractiveZones(unit, zones);
                        for (int z = 0; z < zoneCount; z++)
                        {
                            var zv = zones[z];
                            var zSim = new System.Numerics.Vector2(zv.X, zv.Y);
                            var zWorld = WorldScale.ToWorld(zSim) + Vector3.up * (zv.Z * WorldScale.MetersPerUnit);
                            float radM = zv.W * WorldScale.MetersPerUnit;
                            if (RayIntersectsSphere(camRay.Value.origin, camRay.Value.direction, zWorld, radM * radM, out float d) && d < best3DDist)
                            {
                                best3DDist = d;
                                best3DPoint = zSim;
                                best3DAbilityIndex = i;
                                hit3D = true;
                            }
                        }
                    }
                }
            }

            if (!hit2D && !hit3D && world != null)
            {
                var units = world.Units;
                for (int u = 0; u < units.Count; u++)
                {
                    var owner = units[u];
                    if (owner == null || owner == unit || !owner.IsAlive || !world.AreAllies(owner, unit)) continue;
                    for (int a = 0; a < owner.Abilities.Count; a++)
                    {
                        if (!(owner.Abilities[a] is IAllyGroundZoneInteractAbility allyZone) || !allyZone.CanAllyInteract(world, owner, unit))
                            continue;
                        bool wantsAttackMove = allyZone.UsesUserInteractSettingForAlly(owner) && useAttackClickSetting;
                        bool allowHere = allowAllyAttackMoveFallback
                            ? (fromAttackMove && !wantsAttackMove && allyZone.AcceptsAllyAttackMoveFallback(owner))
                            : (wantsAttackMove == fromAttackMove);
                        if (!allowHere)
                            continue;
                        float dSq = allyZone.AllyInteractiveZoneDistanceSq(world, owner, unit, point);
                        if (dSq < best2DDistSq)
                        {
                            hit2D = true;
                            best2DDistSq = dSq;
                            best2DAbilityIndex = Order.InteractAllyAbilityIndex;
                            continue;
                        }
                        if (!hit2D && camRay.HasValue)
                        {
                            int zoneCount = allyZone.GetAllyInteractiveZones(world, owner, unit, zones);
                            for (int z = 0; z < zoneCount; z++)
                            {
                                var zv = zones[z];
                                var zSim = new System.Numerics.Vector2(zv.X, zv.Y);
                                var zWorld = WorldScale.ToWorld(zSim) + Vector3.up * (zv.Z * WorldScale.MetersPerUnit);
                                float radM = zv.W * WorldScale.MetersPerUnit;
                                if (RayIntersectsSphere(camRay.Value.origin, camRay.Value.direction, zWorld, radM * radM, out float d) && d < best3DDist)
                                {
                                    best3DDist = d;
                                    best3DPoint = zSim;
                                    best3DAbilityIndex = Order.InteractAllyAbilityIndex;
                                    hit3D = true;
                                }
                            }
                        }
                    }
                }
            }

            if (hit2D)
            {
                QueueCommandOrder(Order.Interact(point, best2DAbilityIndex));
                ShowPointerClick(mousePos, point, fromAttackMove ? GameHud.GroundClickKind.AttackMove : GameHud.GroundClickKind.Move, 0.9f);
                return true;
            }
            if (hit3D)
            {
                QueueCommandOrder(Order.Interact(best3DPoint, best3DAbilityIndex));
                ShowPointerClick(mousePos, best3DPoint, fromAttackMove ? GameHud.GroundClickKind.AttackMove : GameHud.GroundClickKind.Move, 0.9f);
                return true;
            }
            return false;
        }

        bool TryHandleRemoveZoneBind(
            Simulation world,
            Unit unit,
            System.Collections.Generic.IReadOnlyList<int> slots,
            bool combatActive,
            bool forMaster,
            GameSettings settings,
            Keyboard keyboard,
            Mouse mouse,
            bool worldInput,
            System.Numerics.Vector2 point,
            Vector2 mousePos)
        {
            if (!combatActive || forMaster || unit == null) return false;
            var removeBind = settings.GetActionBind(ActionBinding.RemovePortal);
            if (removeBind.IsEmpty || !settings.IsBindPressed(removeBind, keyboard, mouse))
                return false;

            bool hasRemovableAbility = false;
            bool anyCanRemove = false;
            string firstRejectReason = null;
            int firstRejectAbilityIdx = -1;

            System.Span<System.Numerics.Vector4> zones = stackalloc System.Numerics.Vector4[8];
            Ray? camRay = worldInput && cam != null ? cam.ScreenPointToRay(mousePos) : (Ray?)null;

            bool hit2D = false;
            float best2DDistSq = float.PositiveInfinity;
            bool hit3D = false;
            float best3DDist = float.MaxValue;
            System.Numerics.Vector2 best3DPoint = default;

            for (int i = 0; i < unit.Abilities.Count; i++)
            {
                if (!(unit.Abilities[i] is IGroundZoneRemoveAbility zone))
                    continue;
                hasRemovableAbility = true;

                if (!zone.CanRemoveZone(world, unit))
                {
                    if (firstRejectReason == null)
                    {
                        string reason = zone.RemoveZoneRejectReason(world, unit);
                        if (!string.IsNullOrEmpty(reason))
                        {
                            firstRejectReason = reason;
                            firstRejectAbilityIdx = i;
                        }
                    }
                    continue;
                }

                anyCanRemove = true;
                if (!worldInput) continue;

                if (zone.MatchesRemovableZone(unit, point))
                {
                    float dSq = zone.RemovableZoneDistanceSq(unit, point);
                    if (!hit2D || dSq < best2DDistSq)
                    {
                        hit2D = true;
                        best2DDistSq = dSq;
                    }
                    continue;
                }

                if (!hit2D && camRay.HasValue)
                {
                    int zoneCount = zone.GetRemovableZones(unit, zones);
                    for (int z = 0; z < zoneCount; z++)
                    {
                        var zv = zones[z];
                        var zSim = new System.Numerics.Vector2(zv.X, zv.Y);
                        var zWorld = WorldScale.ToWorld(zSim) + Vector3.up * (zv.Z * WorldScale.MetersPerUnit);
                        float radM = zv.W * WorldScale.MetersPerUnit;
                        if (RayIntersectsSphere(camRay.Value.origin, camRay.Value.direction, zWorld, radM * radM, out float d) && d < best3DDist)
                        {
                            best3DDist = d;
                            best3DPoint = zSim;
                            hit3D = true;
                        }
                    }
                }
            }

            if (!hasRemovableAbility) return false;
            if (removeBind.UsesWheel) ConsumedWheelThisFrame = true;

            if (!anyCanRemove)
            {
                if (!string.IsNullOrEmpty(firstRejectReason))
                {
                    int slotIdx = -1;
                    if (slots != null && firstRejectAbilityIdx >= 0)
                    {
                        for (int s = 0; s < slots.Count; s++)
                        {
                            if (slots[s] == firstRejectAbilityIdx)
                            {
                                slotIdx = s;
                                break;
                            }
                        }
                    }
                    NotifyRejected(slotIdx, firstRejectReason);
                }
                return true;
            }

            if (hit2D)
            {
                QueueCommandOrder(Order.RemoveZone(point));
                return true;
            }
            if (hit3D)
            {
                QueueCommandOrder(Order.RemoveZone(best3DPoint));
                return true;
            }
            return false;
        }

        bool TryHandleSpecialActionBind(
            Simulation world,
            Unit unit,
            bool combatActive,
            bool forMaster,
            GameSettings settings,
            Keyboard keyboard,
            Mouse mouse)
        {
            if (!combatActive || forMaster || unit == null) return false;
            var specialBind = settings.GetActionBind(ActionBinding.SeveredHand);
            if (specialBind.IsEmpty || !settings.IsBindPressed(specialBind, keyboard, mouse))
                return false;

            int specialIdx = -1;
            ISpecialActionAbility special = null;
            for (int i = 0; i < unit.Abilities.Count; i++)
            {
                if (unit.Abilities[i] is ISpecialActionAbility sa && sa.HasSpecialAction(unit))
                {
                    specialIdx = i;
                    special = sa;
                    break;
                }
            }
            if (special == null) return false;
            if (specialBind.UsesWheel) ConsumedWheelThisFrame = true;

            if (!special.CanTriggerSpecialAction(world, unit))
            {
                string reason = special.SpecialActionRejectReason(world, unit);
                if (!string.IsNullOrEmpty(reason))
                    NotifyRejected(-1, reason);
                return true;
            }

            QueueCommandOrder(Order.CastOn(specialIdx, unit.Id, unit.Position));
            if (views != null) views.FlashOrderRing(unit.Id, isEnemy: false);
            return true;
        }
    }
}
