using System;
using Fbt.Core;
using UnityEngine.UIElements;

namespace Fbt.View
{
    /// <summary>
    /// Non-blocking HUD controller for the Round 8 Duel Waiting Room Void Mirror:
    /// automatically opens <see cref="VoidMansionMapPanel"/> (in mirror mode) when an ally walks up to the
    /// Void Mirror while a teammate is inside the Void Mansion trial, closes automatically when walking away,
    /// supports manual dismiss/reopen (X, Escape, 3D mirror click, or top-right shortcut pill), and never
    /// blocks world movement clicks outside its panel bounds.
    /// </summary>
    internal sealed class DuelVoidMirrorHud
    {
        readonly VoidMansionMapPanel mapPanel;
        readonly Button shortcutPill;
        readonly Action onWalkOrOpenRequested;

        bool wasNearMirror;
        bool dismissedWhileNear;
        int lastVoidAllyId = -1;
        int shownPillMode = -1; // 0 = hidden, 1 = walk to mirror, 2 = reopen map

        public bool IsMapOpen => mapPanel.IsPanelVisible;

        public DuelVoidMirrorHud(VisualElement hudRoot, Action onWalkOrOpenRequested)
        {
            this.onWalkOrOpenRequested = onWalkOrOpenRequested;
            mapPanel = new VoidMansionMapPanel(
                hudRoot,
                eventsPane: null,
                onClosed: () => dismissedWhileNear = true,
                mirrorMode: true);

            shortcutPill = new Button(() =>
            {
                GameAudioManager.PlayUiClick();
                this.onWalkOrOpenRequested?.Invoke();
            })
            {
                name = "duel-void-mirror-shortcut",
                text = "ЗЕРКАЛО ПУСТОТЫ · ПОДОЙТИ К ЗЕРКАЛУ",
                tooltip = "Подойдите к Зеркалу Пустоты в комнате ожидания, чтобы видеть карту союзника в особняке и последовательность дверей",
                focusable = false,
            };
            shortcutPill.AddToClassList("void-mirror-pill-btn");
            shortcutPill.style.display = DisplayStyle.None;

            if (hudRoot != null)
            {
                var menuEl = hudRoot.Q("menu");
                var host = menuEl?.parent ?? hudRoot.Q("hud-root") ?? hudRoot;
                host.Add(shortcutPill);
            }
        }

        public bool TryCloseOnEscape()
        {
            if (!mapPanel.IsPanelVisible) return false;
            dismissedWhileNear = true;
            mapPanel.SetUserEnabled(false);
            mapPanel.Hide();
            return true;
        }

        public void ToggleFromMirrorClick()
        {
            if (mapPanel.IsPanelVisible)
            {
                dismissedWhileNear = true;
                mapPanel.SetUserEnabled(false);
                mapPanel.Hide();
            }
            else
            {
                dismissedWhileNear = false;
                mapPanel.SetUserEnabled(true);
            }
        }

        public void OpenIfNear()
        {
            dismissedWhileNear = false;
            mapPanel.SetUserEnabled(true);
        }

        public void Update(Simulation world, Unit own, bool suppressed)
        {
            bool duelActive = world != null && world.Rounds.Enabled && world.Rounds.Active
                && !world.Rounds.MatchEnded && world.Rounds.Duel.IsVoidMirrorActive && !world.IsEventBriefingPaused;

            bool validViewer = duelActive && own != null && own.IsAlive
                && !world.IsInVoidTrial(own)
                && (own.Team == 0 || own.Team == 1)
                && DuelState.IsInTeamLobby(own.Team, own.Position);

            Unit voidAlly = validViewer
                ? world.FindTeamVoidMansionHero(own.Team, excludeUnitId: own.Id)
                : null;

            if (voidAlly == null)
            {
                ResetState();
                return;
            }

            if (voidAlly.Id != lastVoidAllyId)
            {
                lastVoidAllyId = voidAlly.Id;
                mapPanel.InvalidateCaches();
            }

            float radius = wasNearMirror ? DuelState.VoidMirrorLeaveRadius : DuelState.VoidMirrorInteractRadius;
            bool nearMirror = DuelState.IsNearTeamVoidMirror(own.Team, own.Position, radius);

            if (nearMirror && !wasNearMirror)
            {
                dismissedWhileNear = false;
                mapPanel.SetUserEnabled(true);
                if (!suppressed) GameAudioManager.PlayUiClick();
            }
            else if (!nearMirror && wasNearMirror)
            {
                dismissedWhileNear = false;
            }
            wasNearMirror = nearMirror;

            bool showMap = nearMirror && !dismissedWhileNear && !suppressed;
            if (showMap && !mapPanel.IsEnabledByUser)
                mapPanel.SetUserEnabled(true);

            mapPanel.Update(world, voidAlly, showMap);

            int pillMode = suppressed || mapPanel.IsPanelVisible
                ? 0
                : (nearMirror ? 2 : 1);
            ApplyPillMode(pillMode);
        }

        void ResetState()
        {
            wasNearMirror = false;
            dismissedWhileNear = false;
            lastVoidAllyId = -1;
            mapPanel.Hide();
            ApplyPillMode(0);
        }

        void ApplyPillMode(int mode)
        {
            if (mode == shownPillMode) return;
            shownPillMode = mode;
            if (mode == 0)
            {
                shortcutPill.style.display = DisplayStyle.None;
                return;
            }
            shortcutPill.style.display = DisplayStyle.Flex;
            bool ready = mode == 2;
            shortcutPill.EnableInClassList("is-ready", ready);
            shortcutPill.text = ready
                ? "ЗЕРКАЛО ПУСТОТЫ · ОТКРЫТЬ КАРТУ"
                : "ЗЕРКАЛО ПУСТОТЫ · ПОДОЙТИ К ЗЕРКАЛУ";
            shortcutPill.tooltip = ready
                ? "Открыть карту союзника в особняке Пустоты"
                : "Подойти к Зеркалу Пустоты в комнате ожидания и смотреть карту союзника в особняке";
        }
    }
}
