using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using System.Threading;

namespace ProtoHarness.Tests.PlayMode
{
    // A bad line between the clients and a server on this machine: it takes the clients' UDP packets on a port of its own (Port) and
    // passes them on, and the server's answers back, losing and delaying whole packets both ways. So unlike with
    // Net.Protocol.DelayedSender, which holds back messages before they are sent, the connecting itself and the resending of
    // reliable messages meet the losses too. The seed fixes the draws, but which packet meets which depends on the timing of
    // the run. It works on a thread of its own; Dispose ends that and closes the ports.
    internal sealed class LossyRelay : IDisposable
    {
        private struct Packet
        {
            public long Due;
            public byte[] Bytes;
            public Socket From;
            public EndPoint To;
        }

        // Windows reports a port that nobody listens on (yet, or any more) as an error of the next receive; off with this.
        private const int UdpConnectionReset = -1744830452;
        // How Unity Transport 2.7.4 closes a connection: a packet of this first byte and an 8 byte token (SimpleConnectionLayer).
        private const byte ClosingType = 2;
        private const int ClosingBytes = 9;

        private readonly Socket front;
        private readonly EndPoint server;
        private readonly double loss;
        private readonly int delayMs;
        private readonly int jitterMs;
        private readonly Random random;
        // One socket for each client, so that the server sees them as different ones.
        private readonly Dictionary<EndPoint, Socket> backs = new Dictionary<EndPoint, Socket>();
        private readonly Dictionary<Socket, EndPoint> clients = new Dictionary<Socket, EndPoint>();
        private readonly List<Packet> waiting = new List<Packet>();
        private readonly byte[] buffer = new byte[65536];
        private readonly Thread thread;
        private volatile bool stopping;
        private volatile Exception failure;
        private int lostToServer, lostToClients, passed, closingsLost;
        private volatile bool losesClosings, losesAllToClients;

        // serverPort: where the server listens. delayMs: each way, plus 0..jitterMs drawn for each packet, so packets overtake each other. loss: 0 to 1, each way.
        public LossyRelay(ushort serverPort, double loss, int delayMs, int jitterMs, int seed)
        {
            if (!(loss >= 0d && loss <= 1d)) throw new ArgumentOutOfRangeException(nameof(loss), loss, "The loss is 0 to 1.");
            if (delayMs < 0) throw new ArgumentOutOfRangeException(nameof(delayMs), delayMs, "Zero or more.");
            if (jitterMs < 0) throw new ArgumentOutOfRangeException(nameof(jitterMs), jitterMs, "Zero or more.");
            this.loss = loss;
            this.delayMs = delayMs;
            this.jitterMs = jitterMs;
            random = new Random(seed);
            server = new IPEndPoint(IPAddress.Loopback, serverPort);
            front = Open();
            Port = (ushort)((IPEndPoint)front.LocalEndPoint).Port;
            thread = new Thread(Run) { IsBackground = true, Name = nameof(LossyRelay) };
            thread.Start();
        }

        public ushort Port { get; }
        public int LostToServer => Volatile.Read(ref lostToServer);
        public int LostToClients => Volatile.Read(ref lostToClients);
        public int Passed => Volatile.Read(ref passed);
        // Whatever the draws say: the server's closing packets are lost, or from now on everything it sends.
        public bool LosesClosings { set => losesClosings = value; }
        public bool LosesAllToClients { set => losesAllToClients = value; }
        public int ClosingsLost => Volatile.Read(ref closingsLost);
        // What ended the thread before Dispose did; null while it works.
        public Exception Failure => failure;

        public void Dispose()
        {
            stopping = true;
            if (!thread.Join(5000)) throw new InvalidOperationException("LossyRelay: the thread does not end.");
        }

        private static Socket Open()
        {
            var socket = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
            try
            {
                socket.IOControl(UdpConnectionReset, new byte[] { 0 }, null);
                socket.Bind(new IPEndPoint(IPAddress.Loopback, 0));
                return socket;
            }
            catch
            {
                socket.Dispose();
                throw;
            }
        }

        private void Run()
        {
            try
            {
                while (!stopping)
                {
                    // Not Socket.Select: a socket that was given to it kept its port in this editor after Dispose (2026-12-29).
                    front.Poll(1000, SelectMode.SelectRead);
                    while (front.Available > 0) Take(front);
                    foreach (Socket back in backs.Values)
                        while (back.Available > 0) Take(back);
                    SendDue();
                }
            }
            catch (Exception e)
            {
                // Kept for the test, which asserts that there is none: nothing here may log off the main thread's test.
                failure = e;
            }
            finally
            {
                front.Dispose();
                foreach (Socket back in backs.Values) back.Dispose();
            }
        }

        private void Take(Socket socket)
        {
            EndPoint from = new IPEndPoint(IPAddress.Any, 0);
            int length = socket.ReceiveFrom(buffer, ref from);
            bool toServer = socket == front;
            Socket back = null;
            if (toServer && !backs.TryGetValue(from, out back))
            {
                back = Open();
                backs.Add(from, back);
                clients.Add(back, from);
            }
            int wait = delayMs + (jitterMs > 0 ? random.Next(jitterMs + 1) : 0);
            bool closing = !toServer && losesClosings && length == ClosingBytes && buffer[0] == ClosingType;
            if (closing) Interlocked.Increment(ref closingsLost);
            if (random.NextDouble() < loss || closing || (!toServer && losesAllToClients))
            {
                if (toServer) Interlocked.Increment(ref lostToServer);
                else Interlocked.Increment(ref lostToClients);
                return;
            }
            var bytes = new byte[length];
            Buffer.BlockCopy(buffer, 0, bytes, 0, length);
            waiting.Add(new Packet { Due = Now + wait, Bytes = bytes, From = toServer ? back : front, To = toServer ? server : clients[socket] });
        }

        private void SendDue()
        {
            long now = Now;
            for (int i = 0; i < waiting.Count;)
            {
                Packet packet = waiting[i];
                if (packet.Due > now)
                {
                    i++;
                    continue;
                }
                waiting.RemoveAt(i);
                packet.From.SendTo(packet.Bytes, packet.To);
                Interlocked.Increment(ref passed);
            }
        }

        // Milliseconds. A Stopwatch, since a thread may not ask Unity for the time.
        private static long Now => System.Diagnostics.Stopwatch.GetTimestamp() * 1000L / System.Diagnostics.Stopwatch.Frequency;
    }
}
