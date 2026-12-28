using System;
using Unity.Collections;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;

namespace ProtoHarness.Net.Protocol
{
    // Builds the one NetworkManager a process uses, from code: no prefabs, no scene objects, no scene changes. The
    // message names are the whole protocol: a client first sends a reliable hello for a place, then asks for the clock
    // throughout the race. The server answers once the client has a place, and tells everyone who has one who is in the
    // waiting room each time that changes; a client answers with its choice, the runner it wants and whether it is ready.
    // Once every racer has a client and all are ready, or their time to choose is up, it sends each the race's setup, and each says it is ready when it has assembled that; once all are, or their time is up, the server tells
    // those that run to go, and when; the client counts down, starts and sends inputs; the server sends each racer its own
    // states, then, once that racer's run is
    // over, how it ended and in what state; it sends every racer the other racers' positions; and, each time they change, it
    // sends every racer the standings and the order of the racers still running. Inputs, states, positions and the clock go
    // unreliably (a newer one makes a lost one good), the rest reliably and in order. For tests a server can be told to send
    // each racer its state for one tick reliably as well (the checkpoint). A message is its RaceWire bytes and nothing else:
    // Netcode already hands each one over with its own length, so no length is written in front, and none is believed.
    internal static class RaceNetwork
    {
        public const string HelloMessage = "race.hello";
        public const string RoomMessage = "race.room";
        public const string ChoiceMessage = "race.choice";
        public const string SetupMessage = "race.setup";
        public const string ReadyMessage = "race.ready";
        public const string InputMessage = "race.input";
        public const string TimeMessage = "race.time";
        public const string StateMessage = "race.state";
        public const string FieldMessage = "race.field";
        public const string EndMessage = "race.end";
        public const string RemoteMessage = "race.remote";
        public const string StandingsMessage = "race.standings";
        public const string OrderMessage = "race.order";
        public const string GoMessage = "race.go";
        public const string CheckpointMessage = "race.checkpoint";

        // The manager lives on its own root object (NetworkManager refuses to be nested), created inactive so its
        // settings are in place before its Awake and OnEnable run. It is kept across scene loads, so whoever calls
        // Create destroys manager.gameObject when done (Destroy).
        public static NetworkManager Create(string address, ushort port, string listenAddress = null)
        {
            var host = new GameObject("RaceNetworkManager");
            host.SetActive(false);
            var transport = host.AddComponent<UnityTransport>();
            transport.SetConnectionData(address, port, listenAddress ?? address);
            // A client asks until the server's yes arrives, and has to ask again before the server's first heartbeat does: Unity
            // Transport 2.7.4 takes that for a yes as well, but then never reports the connection (SimpleConnectionLayer). With
            // its own times, 1 s and 0.5 s, a lost yes meant a client that never got in. It still asks for a minute in all.
            transport.ConnectTimeoutMS = 200;
            transport.MaxConnectAttempts = 300;
            transport.HeartbeatTimeoutMS = 2000;
            var manager = host.AddComponent<NetworkManager>();
            manager.NetworkConfig = new NetworkConfig
            {
                NetworkTransport = transport,
                EnableSceneManagement = false,
                ProtocolVersion = RaceWire.ProtocolVersion,
                EnableNetworkLogs = false,
                ConnectionApproval = false,
            };
            // Application.runInBackground is a project-wide setting. RaceClient and RaceServer turn it on for the race and put
            // it back as they found it; Netcode would only turn it on.
            manager.RunInBackground = false;
            host.SetActive(true);
            UnityEngine.Object.DontDestroyOnLoad(host);
            return manager;
        }

        public static void Send(NetworkManager manager, string name, ulong clientId, bool reliable, byte[] bytes)
        {
            using var writer = new FastBufferWriter(bytes.Length, Allocator.Temp);
            writer.WriteBytesSafe(bytes);
            manager.CustomMessagingManager.SendNamedMessage(name, clientId, writer, reliable ? NetworkDelivery.ReliableSequenced : NetworkDelivery.Unreliable);
        }

        // Reads the rest of the message into `buffer`, which the caller reuses. When it does not fit nothing is read and the
        // answer is false; `length` is how long it is either way.
        public static bool TryRead(FastBufferReader reader, byte[] buffer, out int length)
        {
            length = reader.Length - reader.Position;
            if (length > buffer.Length) return false;
            if (length > 0) reader.ReadBytesSafe(ref buffer, length);
            return true;
        }

        // The rest of the message as an array of its own, for a receiver that keeps it. Its size is what really arrived, never
        // a number the message states.
        public static byte[] Read(FastBufferReader reader)
        {
            int length = reader.Length - reader.Position;
            if (length == 0) return Array.Empty<byte>();
            var bytes = new byte[length];
            reader.ReadBytesSafe(ref bytes, length);
            return bytes;
        }

        public static void Destroy(NetworkManager manager)
        {
            if (manager == null) return;
            if (manager.IsListening) manager.Shutdown();
            UnityEngine.Object.Destroy(manager.gameObject);
        }
    }
}
