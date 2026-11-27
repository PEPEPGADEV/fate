using System.Collections.Generic;
using Fbt.Core;
using Fbt.Net;
using UnityEngine;
using UnityEngine.UIElements;

namespace Fbt.View
{
    /// <summary>The lobby (Host / Join) and the match menu with local settings and training controls.</summary>
    public sealed class MatchMenu
    {
        readonly GameNet net;
        readonly UnitViews views;
        readonly VisualElement lobby, menu, hostOptions, previewOptions, tooltip;
        // Created by ChatGPT/Codex.
        readonly VisualElement menuPanel, previewSpeed;
        readonly Button menuButton;
        readonly Label diagnostics, speedLabel;
        readonly Toggle wtf;
        readonly TextField address;
        // Created by ChatGPT/Codex: one button per training hero, with the selected one marked.
        readonly VisualElement testHeroes;
        readonly List<Button> heroButtons = new List<Button>();
        // Created by ChatGPT/Codex.
        const string MasterVolumeKey = "Fbt.MasterVolumePercent";
        // Created by ChatGPT/Codex.
        readonly FollowCamera followCamera;
        readonly SliderInt cameraDistance;
        // Created by ChatGPT/Codex: the panel focus controller reports the enclosing slider.
        readonly TextField volumeInput, cameraInput;

        public bool IsOpen { get; private set; }
        public bool LobbyShown { get; private set; } = true;
        // Created by ChatGPT/Codex: navigation belongs to the drawer only while one of its controls has focus.
        internal VisualElement FocusedPanelElement =>
            IsOpen && menuPanel.panel?.focusController.focusedElement is VisualElement focused && menuPanel.Contains(focused)
                ? focused : null;
        // Created by ChatGPT/Codex.
        internal bool EditingText => IsOpen && (volumeInput?.hasFocusPseudoState == true || cameraInput?.hasFocusPseudoState == true);

        public MatchMenu(VisualElement root, GameNet net, UnitViews views, FollowCamera followCamera)
        {
            this.net = net;
            this.views = views;
            lobby = root.Q("lobby");
            menu = root.Q("menu");
            // Created by ChatGPT/Codex.
            menuPanel = root.Q("menu-panel");
            menuButton = root.Q<Button>("menu-button");
            previewSpeed = root.Q("preview-speed");
            menuButton.clicked += () => Show(!IsOpen);
            menuPanel.RegisterCallback<GeometryChangedEvent>(e =>
            {
                if (IsOpen && e.newRect.height > 0f) menuButton.style.top = e.newRect.height * 0.5f;
            });
            hostOptions = root.Q("host-options");
            previewOptions = root.Q("preview-options");
            tooltip = root.Q("ability-tooltip");
            diagnostics = root.Q<Label>("diagnostics");
            speedLabel = root.Q<Label>("speed-label");
            wtf = root.Q<Toggle>("wtf");
            address = root.Q<TextField>("address");
            testHeroes = root.Q("test-heroes");
            // Created by ChatGPT/Codex: host and joining player choose independently.
            var lobbyHero = HeroPicker(root, "lobby-hero");
            var enemyHero = HeroPicker(root, "enemy-hero");
            root.Q<Button>("spawn-test-enemy").clicked += () => net.SpawnTestEnemy(HeroChoices[enemyHero.index]);

            // Created by ChatGPT/Codex: capture the choice before starting either connection.
            root.Q<Button>("host").clicked += () => {
                net.SelectedHero = HeroChoices[lobbyHero.index];
                if (net.Network.ServerManager.StartConnection()) net.Network.ClientManager.StartConnection();
            };
            root.Q<Button>("join").clicked += () => {
                net.SelectedHero = HeroChoices[lobbyHero.index];
                net.Network.ClientManager.StartConnection(address.value.Trim());
            };
            // Created by ChatGPT/Codex: volume belongs to the local listener, including in multiplayer.
            var volume = root.Q<SliderInt>("master-volume");
            volumeInput = volume.Q<TextField>();
            volume.SetValueWithoutNotify(Mathf.Clamp(PlayerPrefs.GetInt(MasterVolumeKey, 100), 0, 100));
            AudioListener.volume = volume.value / 100f;
            volume.RegisterValueChangedCallback(e =>
            {
                AudioListener.volume = e.newValue / 100f;
                PlayerPrefs.SetInt(MasterVolumeKey, e.newValue);
            });
            // Created by ChatGPT/Codex.
            this.followCamera = followCamera;
            cameraDistance = root.Q<SliderInt>("camera-distance");
            cameraInput = cameraDistance.Q<TextField>();
            cameraDistance.lowValue = FollowCamera.MinDistancePercent;
            cameraDistance.highValue = FollowCamera.MaxDistancePercent;
            cameraDistance.SetEnabled(followCamera != null);
            cameraDistance.RegisterValueChangedCallback(e =>
            {
                if (followCamera != null) followCamera.DistancePercent = e.newValue;
            });
            root.Q<Button>("disconnect").clicked += () => {
                net.Network.ClientManager.StopConnection();
                if (net.Network.ServerManager.Started) net.Network.ServerManager.StopConnection(true);
                net.PreviewSpeed = 1f;
                Show(false);
            };
            wtf.RegisterValueChangedCallback(e => net.Wtf = e.newValue);
            foreach (var (name, speed) in new[] { ("speed-10", 0.1f), ("speed-25", 0.25f), ("speed-50", 0.5f), ("speed-100", 1f) })
                root.Q<Button>(name).clicked += () => net.PreviewSpeed = speed;
            Show(false);
        }

        // Created by ChatGPT/Codex.
        static readonly string[] HeroChoices = { Loadouts.Ikki, Loadouts.Zenitsu };

        // Created by ChatGPT/Codex.
        static DropdownField HeroPicker(VisualElement root, string name)
        {
            var field = root.Q<DropdownField>(name);
            field.choices = new List<string>();
            foreach (var hero in HeroChoices) field.choices.Add(HeroVisual.For(hero).Name);
            field.index = 0;
            return field;
        }

        public void Show(bool show)
        {
            // Created by ChatGPT/Codex: commit any focused setting before hiding its field.
            bool closing = IsOpen && !show;
            if (closing && FocusedPanelElement != null) menuButton.Focus();
            // Created by ChatGPT/Codex: refresh the value after the wheel has been used in combat.
            if (show && followCamera != null) cameraDistance.SetValueWithoutNotify(followCamera.DistancePercent);
            IsOpen = show;
            // Created by ChatGPT/Codex: only the card collapses, leaving the edge tab available.
            menu.EnableInClassList("expanded", show);
            menuButton.text = show ? "‹" : "›";
            menuButton.tooltip = show ? "Свернуть меню (F10)" : "Открыть меню (F10)";
            if (closing) PlayerPrefs.Save();
            tooltip.style.display = DisplayStyle.None;
        }

        public void Update()
        {
            var nm = net.Network;
            LobbyShown = !(nm.ServerManager.Started || nm.ClientManager.Started);
            lobby.style.display = LobbyShown ? DisplayStyle.Flex : DisplayStyle.None;
            if (!IsOpen) return;
            hostOptions.style.display = nm.ServerManager.Started ? DisplayStyle.Flex : DisplayStyle.None;
            // Created by ChatGPT/Codex.
            var previewDisplay = net.CanPreview ? DisplayStyle.Flex : DisplayStyle.None;
            previewOptions.style.display = previewDisplay;
            previewSpeed.style.display = previewDisplay;
            speedLabel.style.display = previewDisplay;
            wtf.SetValueWithoutNotify(net.Wtf);
            speedLabel.text = $"Время · {net.PreviewSpeed:0.##}x";
            if (net.CanPreview) UpdateTestHeroes();
            diagnostics.text = net.Client == null ? "Соединение не установлено" :
                $"Очередь: {net.Client.PendingCount}  ·  Ресимуляция: {net.Client.LastResimMs:0.00} мс\n" +
                $"Задержка отображения: {(views != null ? views.RemoteDelayMs : 0):0} мс";
        }

        // Created by ChatGPT/Codex: the menu can select invisible heroes too, for local skill testing.
        void UpdateTestHeroes()
        {
            if (net.Client == null) return;
            var world = net.Client.World;
            while (heroButtons.Count < world.Units.Count)
            {
                int id = heroButtons.Count;
                var button = new Button(() => net.SelectTestHero(id));
                heroButtons.Add(button);
                testHeroes.Add(button);
            }
            for (int i = 0; i < heroButtons.Count; i++)
            {
                var unit = world.GetUnit(i);
                var button = heroButtons[i];
                button.style.display = unit != null ? DisplayStyle.Flex : DisplayStyle.None;
                if (unit == null) continue;
                bool selected = unit.Id == net.Client.OwnUnitId;
                button.text = $"{(selected ? "▶ " : "")}{HeroVisual.For(unit.Loadout).Name} #{unit.Id + 1} · команда {unit.Team + 1}";
                button.EnableInClassList("selected", selected);
                button.SetEnabled(unit.IsAlive && !selected);
            }
        }
    }
}
