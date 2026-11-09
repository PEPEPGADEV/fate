using Fbt.Core;
using Fbt.Net;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace Fbt.View
{
    // Keeps the scene's network reference; layout and art live in Resources/Hud.
    public sealed class ConnectionHud : MonoBehaviour
    {
        [SerializeField] GameNet net;
        UIDocument document;
        UnitViews views;
        VisualElement root, lobby, menu, deck, healthFill, tooltip;
        Label health, state, clock, connection, stats, tooltipTitle, tooltipBody, diagnostics, speedLabel;
        TextField address;
        Toggle wtf;
        readonly VisualElement[] slots = new VisualElement[3];
        readonly AbilityProgress[] progress = new AbilityProgress[3];
        readonly Label[] cooldowns = new Label[3], slotNames = new Label[3];
        float previewSpeed = 1f;
        bool menuOpen;

        // shortcut: Ikki is the only loadout in the scene; move HUD metadata to hero data with hero selection.
        static readonly string[] Keys = { "Q", "W", "E" };
        static readonly string[] Names = { "Удар", "Рывок", "Метка" };
        static readonly string[] Descriptions = {
            "Удар перед Икки: урон, оглушение и отталкивание. Направление — по взгляду героя.",
            "Защитная стойка, затем рывок вперёд. Парирование меняет направление рывка.",
            "Отправляет метку к курсору и даёт невидимость. Нажмите E ещё раз, чтобы прыгнуть к метке и ударить."
        };

        bool CanPreview => net != null && net.Network != null && net.Network.IsHostStarted
            && net.Network.ServerManager.Clients.Count == 1;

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
            lobby = root.Q("lobby"); menu = root.Q("menu"); deck = root.Q("deck");
            healthFill = root.Q("health-fill"); health = root.Q<Label>("health");
            state = root.Q<Label>("hero-state"); clock = root.Q<Label>("clock");
            connection = root.Q<Label>("connection"); stats = root.Q<Label>("stats");
            tooltip = root.Q("ability-tooltip"); tooltipTitle = root.Q<Label>("tooltip-title");
            tooltipBody = root.Q<Label>("tooltip-body"); diagnostics = root.Q<Label>("diagnostics");
            speedLabel = root.Q<Label>("speed-label"); address = root.Q<TextField>("address");
            wtf = root.Q<Toggle>("wtf");
            root.RegisterCallback<AttachToPanelEvent>(e => e.destinationPanel.visualTree
                .RegisterCallback<NavigationMoveEvent>(OnNavigationMove, TrickleDown.TrickleDown));
            root.RegisterCallback<DetachFromPanelEvent>(e => e.originPanel.visualTree
                .UnregisterCallback<NavigationMoveEvent>(OnNavigationMove, TrickleDown.TrickleDown));
            if (root.panel != null) root.panel.visualTree
                .RegisterCallback<NavigationMoveEvent>(OnNavigationMove, TrickleDown.TrickleDown);
            root.Q<Button>("host").clicked += () => {
                if (net.Network.ServerManager.StartConnection()) net.Network.ClientManager.StartConnection();
            };
            root.Q<Button>("join").clicked += () => net.Network.ClientManager.StartConnection(address.value.Trim());
            root.Q<Button>("menu-button").clicked += () => ShowMenu(!menuOpen);
            root.Q<Button>("close-menu").clicked += () => ShowMenu(false);
            root.Q<Button>("disconnect").clicked += () => {
                net.Network.ClientManager.StopConnection();
                if (net.Network.ServerManager.Started) net.Network.ServerManager.StopConnection(true);
                SetPreviewSpeed(1f);
                ShowMenu(false);
            };
            wtf.RegisterValueChangedCallback(e => net.Wtf = e.newValue);
            BindSpeed("speed-10", 0.1f); BindSpeed("speed-25", 0.25f);
            BindSpeed("speed-50", 0.5f); BindSpeed("speed-100", 1f);
            for (int i = 0; i < slots.Length; i++)
            {
                int index = i;
                slots[i] = root.Q("slot-" + Keys[i]);
                progress[i] = new AbilityProgress();
                slots[i].Q(className: "ability-image").Insert(0, progress[i]);
                cooldowns[i] = slots[i].Q<Label>("cooldown");
                slotNames[i] = slots[i].Q<Label>("name");
                slots[i].RegisterCallback<PointerEnterEvent>(_ => ShowTooltip(index));
                slots[i].RegisterCallback<PointerLeaveEvent>(_ => tooltip.style.display = DisplayStyle.None);
                slots[i].RegisterCallback<FocusInEvent>(_ => ShowTooltip(index));
                slots[i].RegisterCallback<FocusOutEvent>(_ => tooltip.style.display = DisplayStyle.None);
            }
            ShowMenu(false);
        }

        void BindSpeed(string name, float speed) => root.Q<Button>(name).clicked += () => SetPreviewSpeed(speed);

        void OnNavigationMove(NavigationMoveEvent e)
        {
            if (menuOpen || lobby.resolvedStyle.display != DisplayStyle.None
                || e.direction == NavigationMoveEvent.Direction.Next
                || e.direction == NavigationMoveEvent.Direction.Previous) return;
            // With nothing focused, WASD events target the panel root, above the UIDocument.
            root.focusController.IgnoreEvent(e);
            e.StopPropagation();
        }

        void ShowMenu(bool show)
        {
            menuOpen = show;
            menu.style.display = show ? DisplayStyle.Flex : DisplayStyle.None;
            tooltip.style.display = DisplayStyle.None;
        }

        public bool BlocksWorldInput(Vector2 screenPosition)
        {
            if (!isActiveAndEnabled || root?.panel == null) return false;
            if (menuOpen || lobby.resolvedStyle.display != DisplayStyle.None) return true;
            var point = RuntimePanelUtils.ScreenToPanel(root.panel,
                new Vector2(screenPosition.x, Screen.height - screenPosition.y));
            var picked = root.panel.Pick(point);
            return picked != null && picked != root;
        }

        void OnDisable()
        {
            if (previewSpeed != 1f) SetPreviewSpeed(1f);
            if (document != null) document.enabled = false;
        }

        void SetPreviewSpeed(float speed)
        {
            previewSpeed = speed;
            Time.timeScale = speed;
            // FishNet ticks use unscaled time; slow both clocks to preserve the effect's motion.
            // shortcut: local Host only; synchronize rates before supporting multiplayer previews.
            if (net != null && net.Network != null)
                net.Network.TimeManager.SetTickRate((ushort)Mathf.RoundToInt(Simulation.TickRate * speed));
        }

        void Update()
        {
            if (previewSpeed != 1f && !CanPreview) SetPreviewSpeed(1f);
            if (Keyboard.current?.f10Key.wasPressedThisFrame == true) ShowMenu(!menuOpen);
            var nm = net.Network;
            bool started = nm.ServerManager.Started || nm.ClientManager.Started;
            lobby.style.display = started ? DisplayStyle.None : DisplayStyle.Flex;
            connection.text = nm.IsHostStarted ? "HOST  /  " + nm.ServerManager.Clients.Count + " ИГР."
                : nm.ClientManager.Started ? "ПОДКЛЮЧЕНО" : started ? "ПОДКЛЮЧЕНИЕ…" : "НЕ В СЕТИ";
            root.Q("host-options").style.display = nm.ServerManager.Started ? DisplayStyle.Flex : DisplayStyle.None;
            root.Q("preview-options").style.display = CanPreview ? DisplayStyle.Flex : DisplayStyle.None;
            wtf.SetValueWithoutNotify(net.Wtf);
            speedLabel.text = $"Скорость просмотра  ·  {previewSpeed:0.##}x";
            root.Q<Label>("speed-badge").text = previewSpeed == 1f ? "" : $"ПРОСМОТР  {previewSpeed:0.##}x";
            diagnostics.text = net.Client == null ? "Соединение не установлено" :
                $"Очередь: {net.Client.PendingCount}  ·  Ресимуляция: {net.Client.LastResimMs:0.00} мс\n" +
                $"Задержка отображения: {(views != null ? views.RemoteDelayMs : 0):0} мс";

            var world = net.Client?.World;
            var unit = world?.GetUnit(net.Client.OwnUnitId);
            deck.EnableInClassList("unavailable", unit == null || !unit.IsAlive || unit.IsStunned);
            float hp = unit?.Health ?? 0f, max = unit?.MaxHealth ?? 0f;
            health.text = unit == null ? "ОЖИДАНИЕ ГЕРОЯ" : $"{Mathf.CeilToInt(hp)} / {Mathf.CeilToInt(max)}";
            healthFill.style.width = Length.Percent(max > 0 ? Mathf.Clamp01(hp / max) * 100f : 0f);
            healthFill.EnableInClassList("low-health", max > 0 && hp / max <= 0.3f);
            state.text = unit == null ? "НЕ ПОДКЛЮЧЁН" : !unit.IsAlive ? "ПОГИБ" : unit.IsStunned ? "ОГЛУШЕНИЕ"
                : unit.IsInvisible ? "НЕВИДИМОСТЬ" : unit.Casting != null ? "ПРИМЕНЕНИЕ" : unit.Dash != null ? "РЫВОК" : "ГОТОВ К БОЮ";
            stats.text = unit == null ? "ЛОВКОСТЬ   —     СКОРОСТЬ   —" : $"ЛОВКОСТЬ   {unit.Agility:0}     СКОРОСТЬ   {unit.MoveSpeed:0}";
            long seconds = world != null ? (long)(world.Tick * (double)Simulation.TickDt) : 0;
            clock.text = $"{seconds / 60:00}:{seconds % 60:00}";
            for (int i = 0; i < slots.Length; i++)
            {
                var ability = unit != null && i < unit.Abilities.Count ? unit.Abilities[i] : null;
                bool recast = ability is IkkiE marker && marker.Recast != null
                    && (world.ProjectileOf(unit, marker) != null || unit.Casting == marker.Recast);
                if (recast) ability = ((IkkiE)ability).Recast;
                float remaining = ability?.CooldownRemaining ?? 0f;
                bool casting = ability != null && unit.Casting == ability;
                progress[i].SetProgress(ability != null && ability.Cooldown > 0f
                    ? remaining / ability.Cooldown : 0f,
                    casting && ability.CastTime > 0f ? 1f - unit.CastRemaining / ability.CastTime : -1f);
                cooldowns[i].text = casting ? unit.CastRemaining.ToString("0.0")
                    : remaining > 0f ? (remaining >= 1f ? Mathf.CeilToInt(remaining).ToString() : remaining.ToString("0.0")) : "";
                slotNames[i].text = recast ? "Прыжок · E" : Names[i];
                slots[i].EnableInClassList("recast", recast);
                slots[i].EnableInClassList("casting", casting);
                slots[i].EnableInClassList("cooling", remaining > 0f);
            }
        }

        sealed class AbilityProgress : VisualElement
        {
            float cooldown, cast = -1f;

            public AbilityProgress()
            {
                AddToClassList("ability-progress");
                pickingMode = PickingMode.Ignore;
                generateVisualContent += Draw;
            }

            public void SetProgress(float cooldownFraction, float castFraction)
            {
                cooldownFraction = Mathf.Clamp01(cooldownFraction);
                castFraction = castFraction < 0f ? -1f : Mathf.Clamp01(castFraction);
                if (cooldown == cooldownFraction && cast == castFraction) return;
                cooldown = cooldownFraction;
                cast = castFraction;
                MarkDirtyRepaint();
            }

            void Draw(MeshGenerationContext context)
            {
                var rect = contentRect;
                if (rect.width <= 0f || rect.height <= 0f) return;
                var p = context.painter2D;
                float radius = rect.size.magnitude * 0.5f;
                if (cooldown > 0f)
                    FillSector(p, rect.center, radius,
                        -90f + (1f - cooldown) * 360f, 270f, new Color(0.01f, 0.03f, 0.05f, 0.83f));
                if (cast >= 0f && cast < 1f)
                    FillSector(p, rect.center, radius,
                        -90f + cast * 360f, 270f, new Color(0.15f, 0.85f, 0.25f, 0.5f));
            }

            static void FillSector(Painter2D p, Vector2 center, float radius, float start, float end, Color color)
            {
                float angle = start * Mathf.Deg2Rad;
                p.fillColor = color;
                p.BeginPath();
                p.MoveTo(center);
                p.LineTo(center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius);
                p.Arc(center, radius, Angle.Degrees(start), Angle.Degrees(end));
                p.ClosePath();
                p.Fill();
            }
        }

        void ShowTooltip(int index)
        {
            tooltipTitle.text = Keys[index] + "  /  " + Names[index];
            var unit = net.Client?.World.GetUnit(net.Client.OwnUnitId);
            var ability = unit != null && index < unit.Abilities.Count ? unit.Abilities[index] : null;
            tooltipBody.text = Descriptions[index] + (ability != null ? $"\n\nПерезарядка: {ability.Cooldown:0.#} с" : "");
            tooltip.style.display = DisplayStyle.Flex;
        }
    }
}
