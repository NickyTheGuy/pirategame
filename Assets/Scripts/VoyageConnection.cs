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
        DeckSession deck;
        UnityTransport transport;
        bool server, multiplayer;
        float retryAt;
        string address;
        ushort port;
        public bool Waiting => multiplayer && !deck.Playing;
        public string Endpoint => $"{address}:{port}";
        internal string Address => address;
        public DeckSession Deck => deck;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Launch()
        {
            var root = new GameObject("Voyage Connection");
            root.SetActive(false);
            var transport = root.AddComponent<UnityTransport>();
            // One voyage update spans many patrol packets per peer. Allow
            // headroom for a busy frame on either end, including scene setup.
            if(!DeckSession.DuelLaunch) transport.MaxPacketQueueSize=1024;
            var manager = root.AddComponent<NetworkManager>();
            // The duel has its own snapshots. Voyages include equipment and commissioned patrols.
            manager.NetworkConfig = new NetworkConfig { NetworkTransport = transport,
                ProtocolVersion = DeckSession.DuelLaunch ? Duel.Revision : (ushort)52, EnableSceneManagement = false };
            root.AddComponent<VoyageConnection>().network = manager;
            root.SetActive(true);
        }

        System.Collections.IEnumerator Start()
        {
            Application.runInBackground = true;
            var args = Environment.GetCommandLineArgs();
            server = Array.Exists(args, arg => arg == "-server");
#if UNITY_SERVER && !UNITY_EDITOR
            server = true;
#endif
            address = Option(args, server ? "-bind" : "-connect", "127.0.0.1");
            if (!IPAddress.TryParse(address, out var ip) ||
                ip.AddressFamily != System.Net.Sockets.AddressFamily.InterNetwork ||
                !ushort.TryParse(Option(args, "-port", "7777"), out port) || port == 0)
            {
                Fail("Expected IPv4 address and port 1-65535");
                yield break;
            }

            transport = (UnityTransport)network.NetworkConfig.NetworkTransport;
            network.OnTransportFailure += TransportFailed;
            network.OnConnectionEvent += OnConnection;
            deck = gameObject.AddComponent<DeckSession>();
            if (server)
            {
                transport.SetConnectionData(address, port, address);
                Application.targetFrameRate = 60;
                if (!network.StartServer())
                {
                    Fail("Unable to start server");
                    yield break;
                }
            }

            bool solo = Array.IndexOf(args, "-solo") >= 0;
            // The settings test starts on the title page even in a windowless player.
            bool connect = Array.IndexOf(args, "-connect") >= 0 ||
                (Application.isBatchMode && Array.IndexOf(args, "-settingsTest") < 0);
            bool graphical = !server && SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null;
            bool opening = graphical && !solo && !connect && !Application.isEditor;
            VoyageMenu menu = null;
            if (opening)
            {
                menu = gameObject.AddComponent<VoyageMenu>();
                menu.Initialize(this, true);
            }

            // Only a normal title launch yields. Direct launches and servers
            // finish the exact same setup before their first simulation tick.
            const double frameBudget = .007;
            double deadline = Time.realtimeSinceStartupAsDouble + frameBudget;
            foreach (var step in deck.Begin(network, opening))
            {
                if (!opening || (step == null && Time.realtimeSinceStartupAsDouble < deadline)) continue;
                yield return step;
                deadline = Time.realtimeSinceStartupAsDouble + frameBudget;
            }
            if (server)
            {
                deck.RegisterMessages();
                Debug.Log($"Voyage listening on {Endpoint}");
                yield break;
            }

            transport.ConnectTimeoutMS = 500;
            transport.MaxConnectAttempts = 8;
            if (opening)
            {
                while (!menu.InkReady) yield return null;
                menu.FinishOpening();
            }
            else if (graphical)
                gameObject.AddComponent<VoyageMenu>().Initialize(this);
            if (solo) deck.Play(true);
            else if (connect) Join();
        }

        public void Join()
        {
            multiplayer = true;
            retryAt = 0;
        }

        void Update()
        {
            if (!Waiting || network.IsListening || network.ShutdownInProgress || Time.unscaledTime < retryAt) return;
            Debug.Log($"Waiting for crew server at {Endpoint}");
            transport.SetConnectionData(address, port);
            retryAt = Time.unscaledTime + 2;
            if (network.StartClient()) deck.RegisterMessages();
        }

        public void ReturnToMenu()
        {
            multiplayer = false;
            deck.Leave();
            if (network.IsListening) network.Shutdown(true);
        }

        void TransportFailed()
        {
            if (server) Fail("Transport failed");
            else if (multiplayer) Retry();
        }

        void Retry()
        {
            deck.Leave();
            retryAt = Time.unscaledTime + 1;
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
            if (!multiplayer) return;
            if (data.EventType == ConnectionEvent.ClientConnected) deck.Play(false);
            if (data.EventType == ConnectionEvent.ClientDisconnected) Retry();
        }

        void Fail(string message)
        {
            Debug.LogError(message);
            enabled = false;
            Application.Quit(1);
        }
    }
}
