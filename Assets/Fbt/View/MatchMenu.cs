using Fbt.Net;
using UnityEngine.UIElements;

namespace Fbt.View
{
    /// <summary>The lobby (Host / Join) and the match menu (WTF, preview speed, diagnostics, leave).</summary>
    public sealed class MatchMenu
    {
        readonly GameNet net;
        readonly UnitViews views;
        readonly VisualElement lobby, menu, hostOptions, previewOptions, tooltip;
        readonly Label diagnostics, speedLabel;
        readonly Toggle wtf;
        readonly TextField address;

        public bool IsOpen { get; private set; }
        public bool LobbyShown { get; private set; } = true;
        /// <summary>The lobby or the menu covers the world: no world input, no navigation suppression.</summary>
        public bool Blocking => IsOpen || LobbyShown;

        public MatchMenu(VisualElement root, GameNet net, UnitViews views)
        {
            this.net = net;
            this.views = views;
            lobby = root.Q("lobby");
            menu = root.Q("menu");
            hostOptions = root.Q("host-options");
            previewOptions = root.Q("preview-options");
            tooltip = root.Q("ability-tooltip");
            diagnostics = root.Q<Label>("diagnostics");
            speedLabel = root.Q<Label>("speed-label");
            wtf = root.Q<Toggle>("wtf");
            address = root.Q<TextField>("address");

            root.Q<Button>("host").clicked += () => {
                if (net.Network.ServerManager.StartConnection()) net.Network.ClientManager.StartConnection();
            };
            root.Q<Button>("join").clicked += () => net.Network.ClientManager.StartConnection(address.value.Trim());
            root.Q<Button>("close-menu").clicked += () => Show(false);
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

        public void Show(bool show)
        {
            IsOpen = show;
            menu.style.display = show ? DisplayStyle.Flex : DisplayStyle.None;
            tooltip.style.display = DisplayStyle.None;
        }

        public void Update()
        {
            var nm = net.Network;
            LobbyShown = !(nm.ServerManager.Started || nm.ClientManager.Started);
            lobby.style.display = LobbyShown ? DisplayStyle.Flex : DisplayStyle.None;
            if (!IsOpen) return;
            hostOptions.style.display = nm.ServerManager.Started ? DisplayStyle.Flex : DisplayStyle.None;
            previewOptions.style.display = net.CanPreview ? DisplayStyle.Flex : DisplayStyle.None;
            wtf.SetValueWithoutNotify(net.Wtf);
            speedLabel.text = $"Скорость просмотра  ·  {net.PreviewSpeed:0.##}x";
            diagnostics.text = net.Client == null ? "Соединение не установлено" :
                $"Очередь: {net.Client.PendingCount}  ·  Ресимуляция: {net.Client.LastResimMs:0.00} мс\n" +
                $"Задержка отображения: {(views != null ? views.RemoteDelayMs : 0):0} мс";
        }
    }
}
