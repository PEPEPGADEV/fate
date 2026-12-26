using Fbt.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Fbt.View
{
    public sealed partial class PlayerInput
    {
        const float StoryWallSampleSpacing = 34f;
        const float StoryEraseSampleSpacing = 38f;

        bool storyDrawActive;
        int storyBrushMode; // 0 = none, 1 = LMB wall, 2 = RMB eraser
        readonly int[] storySkillSlotMap = new int[GameSettings.SlotCount];
        readonly int[] storyItemSlotMap = new int[GameSettings.ItemSlotCount];
        System.Numerics.Vector2 lastStorySendPos;
        bool hasLastStorySendPos;
        System.Numerics.Vector2 storyCursorSimPos;
        bool hasStoryCursorPos;
        float mangaShaderBlend;

        public bool IsStoryDrawingActive => storyDrawActive;
        public int ActiveStoryBrush => storyBrushMode;
        public System.Numerics.Vector2 StoryCursorSimPos => storyCursorSimPos;
        public bool HasStoryCursorPos => hasStoryCursorPos;

        public bool CancelStoryDrawingMode()
        {
            if (!storyDrawActive && storyBrushMode == 0) return false;
            ExitStoryDrawingMode(sendLift: true);
            return true;
        }

        static bool TryFindInkDrawer(Unit unit, out IInkDrawingAbility drawer)
        {
            if (unit != null)
            {
                for (int i = 0; i < unit.Abilities.Count; i++)
                {
                    if (unit.Abilities[i] is IInkDrawingAbility d)
                    {
                        drawer = d;
                        return true;
                    }
                }
            }
            drawer = null;
            return false;
        }

        void ExitStoryDrawingMode(bool sendLift)
        {
            if (sendLift && storyBrushMode != 0 && net != null && net.Client != null)
                QueueCommandOrder(Order.DrawStroke(default, 0));
            storyDrawActive = false;
            storyBrushMode = 0;
            hasLastStorySendPos = false;
            hasStoryCursorPos = false;
        }

        void UpdateMangaDrawVisuals()
        {
            float target = storyDrawActive ? 1f : 0f;
            float speed = storyDrawActive ? (1f / 0.18f) : (1f / 0.14f);
            mangaShaderBlend = Mathf.MoveTowards(mangaShaderBlend, target, Time.unscaledDeltaTime * speed);
            if (mangaShaderBlend > 0.001f)
                HoverOutlineRenderFeature.SetMangaDraw(mangaShaderBlend, storyBrushMode, Time.unscaledTime);
            else
                HoverOutlineRenderFeature.ClearMangaDraw();
        }

        void ClearMangaDrawOnDisable()
        {
            mangaShaderBlend = 0f;
            storyDrawActive = false;
            storyBrushMode = 0;
            HoverOutlineRenderFeature.ClearMangaDraw();
        }

        bool HandleStoryDrawingMode(Simulation world, Unit commandHero, Unit controlled, System.Collections.Generic.IReadOnlyList<int> slots,
            bool combatActive, bool forMaster, GameSettings settings, Keyboard keyboard, Mouse mouse, bool pointerOverUi,
            int[] skillSlotMap, int[] itemSlotMap)
        {
            var actor = controlled ?? commandHero;
            if (!combatActive || forMaster || !TryFindInkDrawer(actor, out var drawer) || !drawer.CanDrawStory(world, actor))
            {
                if (storyDrawActive || storyBrushMode != 0)
                    ExitStoryDrawingMode(sendLift: true);
                UpdateMangaDrawVisuals();
                return false;
            }

            var drawBind = settings.GetActionBind(ActionBinding.DrawStory);
            if (!drawBind.IsEmpty && drawBind.WasPressedThisFrame(keyboard, mouse))
            {
                if (drawBind.UsesWheel) ConsumedWheelThisFrame = true;
                if (storyDrawActive)
                {
                    ExitStoryDrawingMode(sendLift: true);
                }
                else
                {
                    ClearAimAndHoverState();
                    ClearHoldChargeState();
                    storyDrawActive = true;
                    storyBrushMode = 0;
                    hasLastStorySendPos = false;
                }
                UpdateMangaDrawVisuals();
                return true;
            }

            if (!storyDrawActive)
            {
                UpdateMangaDrawVisuals();
                return false;
            }

            // Escape exits drawing mode cleanly.
            if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame)
            {
                ExitStoryDrawingMode(sendLift: true);
                UpdateMangaDrawVisuals();
                return true;
            }

            // Pressing any ability or item key exits drawing mode and lets that cast run immediately.
            for (int keySlot = 0; keySlot < GameSettings.SlotCount; keySlot++)
            {
                var bind = settings.GetSlotBind(keySlot);
                if (bind.IsEmpty) continue;
                bool pressed = bind.WasPressedThisFrame(keyboard, mouse);
                bool altPressed = !pressed && !bind.Alt && bind.WithAlt().WasPressedThisFrame(keyboard, mouse);
                if (!pressed && !altPressed) continue;

                int actualSlot = skillSlotMap != null && keySlot < skillSlotMap.Length ? skillSlotMap[keySlot] : keySlot;
                if (actualSlot < 0 || actualSlot >= slots.Count || slots[actualSlot] < 0) continue;
                int abilityIndex = slots[actualSlot];
                if (altPressed)
                {
                    if (!(world.IsSlotVisible(actor, abilityIndex)
                        && world.ActiveForm(actor, abilityIndex) is ICommandBookAbility cmdBook
                        && cmdBook.TryGetCommandBookState(world, actor, out var cbState)
                        && cbState.ReadySlotCount >= 2))
                        continue;
                }
                else if (!HasDirectSlotInterceptModifier(actor, actualSlot))
                {
                    if (!world.IsSlotVisible(actor, abilityIndex)
                        || world.ActiveForm(actor, abilityIndex).IsPassiveFor(actor))
                        continue;
                }

                ExitStoryDrawingMode(sendLift: true);
                UpdateMangaDrawVisuals();
                return false;
            }
            if (commandHero != null && commandHero.IsAlive)
            for (int keySlot = 0; keySlot < GameSettings.ItemSlotCount; keySlot++)
            {
                var itemBind = settings.GetItemBind(keySlot);
                if (itemBind.IsEmpty || !settings.IsBindPressed(itemBind, keyboard, mouse)) continue;
                int actualItemSlot = itemSlotMap != null && keySlot < itemSlotMap.Length ? itemSlotMap[keySlot] : keySlot;
                if (actualItemSlot < 0 || actualItemSlot >= ItemCatalog.MainSlotCount) continue;
                var item = commandHero.Inventory[actualItemSlot];
                if (item.IsEmpty || !ItemCatalog.IsActive(item.Id)) continue;
                if (ItemCatalog.TargetKindOf(item.Id) == ItemTargetKind.NoTarget)
                {
                    TriggerItemSlot(actualItemSlot, fromHudClick: false, default, default, itemBind, keySlot);
                    continue;
                }

                ExitStoryDrawingMode(sendLift: true);
                UpdateMangaDrawVisuals();
                return false;
            }

            UpdateMangaDrawVisuals();

            // Stop key (S) still stops unit movement without closing drawing mode.
            var stopBind = settings.GetActionBind(ActionBinding.Stop);
            if (!stopBind.IsEmpty && stopBind.WasPressedThisFrame(keyboard, mouse))
                QueueCommandOrder(Order.Stop());

            System.Numerics.Vector2 simPos = default;
            bool cursorValid = !pointerOverUi && CursorOnGround(mouse, out simPos);
            hasStoryCursorPos = cursorValid;
            if (cursorValid) storyCursorSimPos = simPos;

            if (mouse == null)
                return true;

            bool lmbDown = mouse.leftButton.wasPressedThisFrame;
            bool lmbHeld = mouse.leftButton.isPressed;
            bool rmbDown = mouse.rightButton.wasPressedThisFrame;
            bool rmbHeld = mouse.rightButton.isPressed;

            if (!cursorValid)
            {
                if (storyBrushMode != 0 && ((storyBrushMode == 1 && !lmbHeld) || (storyBrushMode == 2 && !rmbHeld)))
                {
                    QueueCommandOrder(Order.DrawStroke(default, 0));
                    storyBrushMode = 0;
                    hasLastStorySendPos = false;
                }
                return true;
            }

            if (lmbDown)
            {
                if (storyBrushMode == 2)
                    QueueCommandOrder(Order.DrawStroke(default, 0));
                storyBrushMode = 1;
                lastStorySendPos = simPos;
                hasLastStorySendPos = true;
                QueueCommandOrder(Order.DrawStroke(simPos, 1));
                return true;
            }

            if (rmbDown)
            {
                if (storyBrushMode == 1)
                    QueueCommandOrder(Order.DrawStroke(default, 0));
                storyBrushMode = 2;
                lastStorySendPos = simPos;
                hasLastStorySendPos = true;
                QueueCommandOrder(Order.DrawStroke(simPos, 3));
                return true;
            }

            if (storyBrushMode == 1)
            {
                if (!lmbHeld)
                {
                    QueueCommandOrder(Order.DrawStroke(simPos, 0));
                    storyBrushMode = 0;
                    hasLastStorySendPos = false;
                }
                else if (!hasLastStorySendPos
                    || System.Numerics.Vector2.DistanceSquared(lastStorySendPos, simPos) >= StoryWallSampleSpacing * StoryWallSampleSpacing)
                {
                    lastStorySendPos = simPos;
                    hasLastStorySendPos = true;
                    QueueCommandOrder(Order.DrawStroke(simPos, 2));
                }
                return true;
            }

            if (storyBrushMode == 2)
            {
                if (!rmbHeld)
                {
                    QueueCommandOrder(Order.DrawStroke(simPos, 0));
                    storyBrushMode = 0;
                    hasLastStorySendPos = false;
                }
                else if (!hasLastStorySendPos
                    || System.Numerics.Vector2.DistanceSquared(lastStorySendPos, simPos) >= StoryEraseSampleSpacing * StoryEraseSampleSpacing)
                {
                    lastStorySendPos = simPos;
                    hasLastStorySendPos = true;
                    QueueCommandOrder(Order.DrawStroke(simPos, 4));
                }
                return true;
            }

            return true;
        }
    }
}
