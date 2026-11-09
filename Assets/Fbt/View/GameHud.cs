using Fbt.Net;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace Fbt.View
{
    /// <summary>
    /// The UI Toolkit HUD (layout and styles in Resources/Hud): owns the document and the top row, and
    /// drives its parts each frame: <see cref="MatchMenu"/> (lobby, menu), <see cref="HeroPanel"/> (own
    /// hero and its slots), <see cref="UnitBars"/> (health over units).
    /// </summary>
    public sealed class GameHud : MonoBehaviour
    {
        [SerializeField] GameNet net;
        UIDocument document;
        UnitViews views;
        VisualElement root;
        Label clock, connection, speedBadge;
        MatchMenu menu;
        HeroPanel hero;
        UnitBars bars;
        long shownSeconds = -1;

        void Awake()
        {
            if (net == null) net = FindFirstObjectByType<GameNet>();
            views = FindFirstObjectByType<UnitViews>();
            document = gameObject.AddComponent<UIDocument>();
            document.panelSettings = Resources.Load<PanelSettings>("Hud/Panel");
            document.visualTreeAsset = Resources.Load<VisualTreeAsset>("Hud/GameHud");
        }

        void OnEnable()
        {
            document.enabled = true;
            root = document.rootVisualElement;
            root.pickingMode = PickingMode.Ignore;
            clock = root.Q<Label>("clock");
            connection = root.Q<Label>("connection");
            speedBadge = root.Q<Label>("speed-badge");
            menu = new MatchMenu(root, net, views);
            hero = new HeroPanel(root);
            bars = new UnitBars(root.Q("unit-bars"));
            root.Q<Button>("menu-button").clicked += () => menu.Show(!menu.IsOpen);
            root.RegisterCallback<AttachToPanelEvent>(e => e.destinationPanel.visualTree
                .RegisterCallback<NavigationMoveEvent>(OnNavigationMove, TrickleDown.TrickleDown));
            root.RegisterCallback<DetachFromPanelEvent>(e => e.originPanel.visualTree
                .UnregisterCallback<NavigationMoveEvent>(OnNavigationMove, TrickleDown.TrickleDown));
            if (root.panel != null) root.panel.visualTree
                .RegisterCallback<NavigationMoveEvent>(OnNavigationMove, TrickleDown.TrickleDown);
        }

        void OnDisable()
        {
            if (document != null) document.enabled = false;
        }

        // UI Toolkit's WASD navigation would open tooltips during combat; menus and Tab keep it.
        void OnNavigationMove(NavigationMoveEvent e)
        {
            if (menu.Blocking || e.direction == NavigationMoveEvent.Direction.Next
                || e.direction == NavigationMoveEvent.Direction.Previous) return;
            // With nothing focused, WASD events target the panel root, above the UIDocument.
            root.focusController.IgnoreEvent(e);
            e.StopPropagation();
        }

        /// <summary>True when the screen point is over the HUD or a menu covers the world.</summary>
        public bool BlocksWorldInput(Vector2 screenPosition)
        {
            if (!isActiveAndEnabled || root?.panel == null) return false;
            if (menu.Blocking) return true;
            var point = RuntimePanelUtils.ScreenToPanel(root.panel,
                new Vector2(screenPosition.x, Screen.height - screenPosition.y));
            var picked = root.panel.Pick(point);
            return picked != null && picked != root;
        }

        void Update()
        {
            if (Keyboard.current?.f10Key.wasPressedThisFrame == true) menu.Show(!menu.IsOpen);
            var nm = net.Network;
            menu.Update();
            connection.text = nm.IsHostStarted ? "HOST  /  " + nm.ServerManager.Clients.Count + " ИГР."
                : nm.ClientManager.Started ? "ПОДКЛЮЧЕНО" : nm.ServerManager.Started ? "ПОДКЛЮЧЕНИЕ…" : "НЕ В СЕТИ";
            speedBadge.text = net.PreviewSpeed == 1f ? "" : $"ПРОСМОТР  {net.PreviewSpeed:0.##}x";

            var world = net.Client?.World;
            long seconds = world != null ? (long)(world.Tick * (double)Fbt.Core.Simulation.TickDt) : 0;
            if (seconds != shownSeconds)
            {
                shownSeconds = seconds;
                clock.text = $"{seconds / 60:00}:{seconds % 60:00}";
            }
            var own = world?.GetUnit(net.Client.OwnUnitId);
            hero.Update(world, own);
            bars.Update(root.panel, world, own, views);
        }
    }
}
