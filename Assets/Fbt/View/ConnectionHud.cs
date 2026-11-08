using Fbt.Net;
using UnityEngine;

namespace Fbt.View
{
    // shortcut: IMGUI buttons for the network test; a UI Toolkit menu replaces it later.
    public sealed class ConnectionHud : MonoBehaviour
    {
        [SerializeField] GameNet net;
        string address = "localhost";

        UnitViews views;

        void Awake()
        {
            if (net == null) net = FindFirstObjectByType<GameNet>();
            views = FindFirstObjectByType<UnitViews>();
        }

        void OnGUI()
        {
            var nm = net.Network;
            GUILayout.BeginArea(new Rect(10, 10, 260, 200), GUI.skin.box);
            if (!nm.ServerManager.Started && !nm.ClientManager.Started)
            {
                if (GUILayout.Button("Host"))
                {
                    nm.ServerManager.StartConnection();
                    nm.ClientManager.StartConnection();
                }
                address = GUILayout.TextField(address);
                if (GUILayout.Button("Join")) nm.ClientManager.StartConnection(address);
            }
            else
            {
                var client = net.Client;
                GUILayout.Label(nm.ServerManager.Started ? "Hosting" : $"Client of {address}");
                if (client != null)
                {
                    GUILayout.Label($"Unit {client.OwnUnitId}, pending inputs {client.PendingCount} (≈ RTT in ticks)");
                    GUILayout.Label($"Resim {client.LastResimMs:0.00} ms, others delay {(views != null ? views.RemoteDelayMs : 0):0} ms");
                }
                GUILayout.Label("RMB move, Q dash");
                if (GUILayout.Button("Stop"))
                {
                    nm.ClientManager.StopConnection();
                    if (nm.ServerManager.Started) nm.ServerManager.StopConnection(true);
                }
            }
            GUILayout.EndArea();
        }
    }
}
