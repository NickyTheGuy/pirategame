using System;
using System.Net;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;

namespace PirateGame
{
    public sealed class VoyageConnection : MonoBehaviour
    {
        NetworkManager network;
        string status;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Launch()
        {
            var root = new GameObject("Voyage Connection");
            root.SetActive(false);
            var transport = root.AddComponent<UnityTransport>();
            var manager = root.AddComponent<NetworkManager>();
            manager.NetworkConfig = new NetworkConfig { NetworkTransport = transport, ProtocolVersion = 1, EnableSceneManagement = false };
            root.AddComponent<VoyageConnection>().network = manager;
            root.SetActive(true);
        }

        void Start()
        {
            Application.runInBackground = true;
            var args = Environment.GetCommandLineArgs();
            bool server = Array.Exists(args, arg => arg == "-server");
#if UNITY_SERVER && !UNITY_EDITOR
            server = true;
#endif
            string address = Option(args, server ? "-bind" : "-connect", "127.0.0.1");
            if (!IPAddress.TryParse(address, out var ip) ||
                ip.AddressFamily != System.Net.Sockets.AddressFamily.InterNetwork ||
                !ushort.TryParse(Option(args, "-port", "7777"), out ushort port) || port == 0)
            {
                Fail("Expected IPv4 address and port 1-65535");
                return;
            }

            var transport = (UnityTransport)network.NetworkConfig.NetworkTransport;
            transport.SetConnectionData(address, port, server ? address : null);
            network.OnTransportFailure += () => Fail("Transport failed");
            network.OnConnectionEvent += OnConnection;
            status = $"Connecting to {address}:{port}";
            if (server)
            {
                Application.targetFrameRate = 60;
                if (network.StartServer())
                    Debug.Log($"Voyage listening on {address}:{port}");
                else
                    Fail("Unable to start server");
            }
            else if (!network.StartClient())
                Fail("Unable to start client");

            if (network.IsListening) gameObject.AddComponent<DeckSession>().Begin(network);
        }

        static string Option(string[] args, string key, string fallback)
        {
            int index = Array.IndexOf(args, key);
            if (index < 0) return fallback;
            return index + 1 < args.Length ? args[index + 1] : "";
        }

        void OnConnection(NetworkManager manager, ConnectionEventData data)
        {
            Debug.Log($"Voyage {data.EventType} id={data.ClientId}");
            if (manager.IsServer) return;
            if (data.EventType == ConnectionEvent.ClientConnected)
                status = $"Connected as crew member {data.ClientId}";
            else if (data.EventType == ConnectionEvent.ClientDisconnected)
                status = "Disconnected. Start the server and relaunch the client.";
        }

        void Fail(string message)
        {
            status = message;
            Debug.LogError(message);
            Application.Quit(1);
        }

#if !UNITY_SERVER || UNITY_EDITOR
        void OnGUI()
        {
            if (network != null && !network.IsServer && !network.IsConnectedClient)
                GUI.Box(new Rect(16, 16, 370, 32), status);
        }
#endif
    }
}
