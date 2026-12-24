using System;
using ProtoHarness.ChainRush.Race;
using System.Collections;
using System.Collections.Generic;
using ProtoHarness.ChainRush;
using ProtoHarness.ChainRush.Control;
using ProtoHarness.ChainRush.Race;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ProtoHarness.Net
{
    // The authoritative side: one racer per client, each in a world of its own (RaceWorld, DESIGN.md P3 C1). Once every
    // racer has a client, each is told to go (race.go); a client counts down and then sends its inputs, which go to its
    // racer's ServerInputBuffer. Nothing a client sends is trusted: its ClientGuard counts messages that come too fast or
    // make no sense, and too many of those, or one that cannot be decoded, get the client sent away (Update).
    // Every racer starts in the same frame, once each one with a client has enough inputs
    // buffered, so the worlds step together and the same tick of two runs is the same moment. After every
    // tick its state goes back to its owner (to reconcile with) and its position to every other client (to draw it),
    // both unreliably through a DelayedSender: a newer one makes a lost one good. The tick that ends a racer's run sends its
    // owner the end (race.end: the reason and the ended state) instead of a state, reliably; it may overtake the last states,
    // which the owner then has no more use for. The server keeps the standings
    // (RaceStandings: starts, states, ends) and each time they change sends them to every racer, reliably, through that racer's own
    // DelayedSender, so a racer always hears of its own end before the standings that hold it. It also keeps the order of
    // the racers still running (RaceOrder: progress on the same tick of each run) and sends it the same way, behind the
    // standings, each time it changes. For tests, the state after one tick (checkpointTick) also goes to its owner reliably
    // (race.checkpoint), so that a client whose last states were lost still knows where it stood. Racers do not touch each other, so each world simply runs on its own.
    public sealed class RaceServer : MonoBehaviour
    {
        // How far one running racer has to get ahead of another to swap places with it (DECISIONS P3 C1c-3).
        private const double OrderMarginMetres = 1d;

        private sealed class Slot
        {
            public RaceWorld World;
            public ServerInputBuffer Buffer;
            public DelayedSender ToOwner;
            public DelayedSender[] ToOthers;
            public ulong ClientId;
            public bool HasClient;
            public bool Running;
            public bool EndReported;
            // What this racer's client did wrong, from when it took the racer; a new client gets a new one.
            public ClientGuard Guard;
            // The client has been told to leave; Netcode closes its connection later in the same frame.
            public bool SentAway;
            // Messages for this racer's client that had nowhere to go (it was not connected, or had left).
            public int Dropped;
        }

        private Slot[] slots;
        private RaceStandings standings;
        private int sentStandings;
        private RaceOrder order;
        private int sentOrder;
        private ushort port;
        private int bufferTicks;
        private double delaySeconds;
        private double jitterSeconds;
        private double lossRate;
        private int checkpointTick;
        private int seed;
        private float connectTimeoutSeconds;
        private NetworkManager manager;
        private bool began;
        private bool anyClientEver;
        private int connectedClients;
        private float startedAt;
        private bool goSent;
        private bool racersStarted;
        // Every input message is read into these, so taking one allocates nothing.
        private readonly byte[] inputBytes = new byte[RaceWire.MaxInputBytes];
        private readonly TickInput[] inputs = new TickInput[RaceWire.MaxInputs];
        // Inputs from clients with no racer: the first is logged, all are counted.
        private long strayInputs;

        public int SlotCount => slots == null ? 0 : slots.Length;
        public ServerInputBuffer BufferOf(int slot) => slots[slot].Buffer;
        public bool IsRunning(int slot) => slots[slot].Running;
        public RaceStandings Standings => standings;
        public RaceOrder Order => order;

        // lossRate: for tests, the share of the unreliable messages (states and positions) that is lost (0 to 1).
        // checkpointTick: for tests, the tick whose state each racer's client is also sent reliably (0 = none).
        public void Configure(IReadOnlyList<RaceWorld> worlds, ushort port, int bufferTicks, double delaySeconds, double jitterSeconds, int seed, float connectTimeoutSeconds, double lossRate = 0d, int checkpointTick = 0)
        {
            if (worlds == null || worlds.Count == 0) throw new ArgumentException("The server needs at least one world.", nameof(worlds));
            if (bufferTicks < 1) throw new ArgumentOutOfRangeException(nameof(bufferTicks), bufferTicks, "The server needs at least one buffered input.");
            if (bufferTicks > ServerInputBuffer.Window) throw new ArgumentOutOfRangeException(nameof(bufferTicks), bufferTicks, $"The server takes inputs up to {ServerInputBuffer.Window} ticks ahead; it would never start.");
            if (checkpointTick < 0) throw new ArgumentOutOfRangeException(nameof(checkpointTick), checkpointTick, "The checkpoint is a tick, or 0 for none.");
            slots = new Slot[worlds.Count];
            for (int i = 0; i < slots.Length; i++)
            {
                if (worlds[i] == null) throw new ArgumentException($"World {i} is missing.", nameof(worlds));
                slots[i] = new Slot { World = worlds[i] };
            }
            this.port = port;
            this.bufferTicks = bufferTicks;
            this.delaySeconds = delaySeconds;
            this.jitterSeconds = jitterSeconds;
            this.lossRate = lossRate;
            this.checkpointTick = checkpointTick;
            this.seed = seed;
            this.connectTimeoutSeconds = connectTimeoutSeconds;
        }

        // For a player started on one circuit scene: loads the other racers' worlds as isolated copies of it, then begins.
        // A failure here is logged and ends the process, so a half-set-up server never sits waiting.
        public void Launch(int racers, ushort port, int bufferTicks, double delaySeconds, double jitterSeconds, int seed, float connectTimeoutSeconds, double lossRate = 0d, int checkpointTick = 0)
        {
            if (racers < 1) throw new ArgumentOutOfRangeException(nameof(racers), racers, "At least one racer.");
            StartCoroutine(LaunchRoutine(racers, port, bufferTicks, delaySeconds, jitterSeconds, seed, connectTimeoutSeconds, lossRate, checkpointTick));
        }

        private IEnumerator LaunchRoutine(int racers, ushort port, int bufferTicks, double delaySeconds, double jitterSeconds, int seed, float connectTimeoutSeconds, double lossRate, int checkpointTick)
        {
            Scene firstScene = SceneManager.GetActiveScene();
            var worlds = new List<RaceWorld>(racers);
            bool ok = TryAdd(worlds, firstScene);
            // Each copy brings its own camera and AudioListener, and Unity logs every frame that there are two. A server has no use for either.
            if (ok) SwitchOffViews(firstScene);
            for (int i = 1; i < racers && ok; i++)
            {
                AsyncOperation load = SceneManager.LoadSceneAsync(firstScene.name, RaceWorld.IsolatedLoad);
                if (load == null)
                {
                    Debug.LogError($"RaceServer: could not load a copy of scene '{firstScene.name}' (is it in the build?).", this);
                    ok = false;
                    break;
                }
                yield return load;
                Scene copy = SceneManager.GetSceneAt(SceneManager.sceneCount - 1);
                ok = TryAdd(worlds, copy);
                if (ok) SwitchOffViews(copy);
            }
            if (ok)
            {
                try
                {
                    Configure(worlds, port, bufferTicks, delaySeconds, jitterSeconds, seed, connectTimeoutSeconds, lossRate, checkpointTick);
                    Begin();
                }
                catch (Exception e)
                {
                    Debug.LogException(e, this);
                    ok = false;
                }
            }
            if (!ok) Application.Quit(1);
        }

        private bool TryAdd(List<RaceWorld> worlds, Scene scene)
        {
            try
            {
                worlds.Add(RaceWorld.FromScene(scene));
                return true;
            }
            catch (Exception e)
            {
                Debug.LogException(e, this);
                return false;
            }
        }

        private static void SwitchOffViews(Scene scene)
        {
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                foreach (AudioListener listener in root.GetComponentsInChildren<AudioListener>(true)) listener.enabled = false;
                foreach (Camera camera in root.GetComponentsInChildren<Camera>(true)) camera.enabled = false;
            }
        }

        public void Begin()
        {
            if (slots == null) throw new InvalidOperationException("RaceServer: call Configure before Begin.");
            standings = new RaceStandings(slots.Length);
            sentStandings = standings.Version;
            order = new RaceOrder(slots.Length, OrderMarginMetres);
            sentOrder = order.Version;
            for (int i = 0; i < slots.Length; i++)
            {
                int index = i;
                Slot slot = slots[i];
                slot.Buffer = new ServerInputBuffer(slot.World.Game);
                slot.ToOwner = new DelayedSender((name, reliable, bytes) => SendTo(name, reliable, index, bytes), delaySeconds, jitterSeconds, lossRate, seed + i * 101);
                slot.ToOthers = new DelayedSender[slots.Length];
                for (int j = 0; j < slots.Length; j++)
                {
                    if (j == i) continue;
                    int target = j;
                    slot.ToOthers[j] = new DelayedSender((name, reliable, bytes) => SendTo(name, reliable, target, bytes), delaySeconds, jitterSeconds, lossRate, seed + i * 101 + j * 7 + 1);
                }
                slot.Buffer.StateReady += bytes => OnState(index, bytes);
                slot.Buffer.RunEnded += (endedState, reason) => OnRunEnded(index, endedState, reason);
            }
            manager = RaceNetwork.Create("127.0.0.1", port);
            manager.OnClientConnectedCallback += OnClientConnected;
            manager.OnClientDisconnectCallback += OnClientDisconnected;
            if (!manager.StartServer()) throw new InvalidOperationException($"RaceServer: could not listen on port {port}.");
            manager.CustomMessagingManager.RegisterNamedMessageHandler(RaceNetwork.InputMessage, OnInput);
            startedAt = Time.realtimeSinceStartup;
            began = true;
            Debug.Log($"RACE-SERVER listening on {port}: {slots.Length} racers, buffer {bufferTicks} ticks, delay {delaySeconds * 1000d:F0} ms + jitter {jitterSeconds * 1000d:F0} ms, loss {lossRate * 100d:F0} %, checkpoint {(checkpointTick > 0 ? $"tick {checkpointTick}" : "none")}.");
        }

        private int SlotOfClient(ulong id)
        {
            for (int i = 0; i < slots.Length; i++) if (slots[i].HasClient && slots[i].ClientId == id) return i;
            return -1;
        }

        private void OnClientConnected(ulong id)
        {
            if (SlotOfClient(id) >= 0) return;
            if (goSent)
            {
                // The go has gone out; a client taking a place now would never hear it, and its racer would hold every start.
                Debug.LogError($"RaceServer: client {id} connected after the race was told to go; sending it away.", this);
                manager.DisconnectClient(id);
                return;
            }
            for (int i = 0; i < slots.Length; i++)
            {
                if (slots[i].HasClient) continue;
                slots[i].ClientId = id;
                slots[i].HasClient = true;
                slots[i].Guard = new ClientGuard();
                slots[i].SentAway = false;
                anyClientEver = true;
                connectedClients++;
                Debug.Log($"RACE-SERVER client {id} is racer {i}.");
                return;
            }
            Debug.LogError($"RaceServer: client {id} connected but all {slots.Length} racers have a client; sending it away.", this);
            manager.DisconnectClient(id);
        }

        private void OnClientDisconnected(ulong id)
        {
            int slot = SlotOfClient(id);
            if (slot < 0) return;
            slots[slot].HasClient = false;
            connectedClients--;
            Debug.Log($"RACE-SERVER client {id} (racer {slot}) disconnected.");
            Report(slot);
            if (connectedClients == 0) Application.Quit();
        }

        // Takes a client's inputs. The cheap questions come first, so a flood is dropped unread. Nothing here disconnects
        // anyone: Netcode is in the middle of its messages, so Update does it.
        private void OnInput(ulong sender, FastBufferReader reader)
        {
            int index = SlotOfClient(sender);
            if (index < 0)
            {
                strayInputs++;
                if (strayInputs == 1) Debug.LogError($"RACE-SERVER-GUARD input from client {sender}, who has no racer; dropped. Any more like it are only counted.", this);
                return;
            }
            Slot slot = slots[index];
            // It is being sent away: nothing more is taken from it.
            if (slot.Guard.ShouldDisconnect) return;
            // The time this frame began, so that everything taken in one frame has the same (ClientGuard).
            double now = Time.unscaledTimeAsDouble;
            if (!slot.Guard.TryTake(now))
            {
                CountViolation(index, now, ClientGuard.Violation.TooFast, 0);
                return;
            }
            if (!goSent)
            {
                CountViolation(index, now, ClientGuard.Violation.BeforeGo, 0);
                return;
            }
            if (!RaceNetwork.TryRead(reader, inputBytes, out int length))
            {
                RefuseMalformed(index, $"{length} bytes are more than the {RaceWire.MaxInputBytes} inputs can take");
                return;
            }
            if (!RaceWire.TryDecodeInputs(inputBytes, length, inputs, out int newestTick, out int count, out string problem))
            {
                RefuseMalformed(index, problem);
                return;
            }
            // Inputs still under way when the run ended are nobody's fault. Only here: a client whose run is over may no more
            // flood the server or send nonsense than any other.
            ChainRushGame game = slot.World.Game;
            if (slot.Running && (game.HasFailed || game.HasFinished)) return;
            bool outside = false;
            for (int i = 0; i < count; i++) if (!slot.Buffer.Receive(newestTick - count + 1 + i, inputs[i])) outside = true;
            // Until the runs start the window stands still while an honest client may already be running, so only then does it count.
            if (outside && slot.Running) CountViolation(index, now, ClientGuard.Violation.OutsideWindow, newestTick);
        }

        // newestTick: the message's newest tick, or 0 when it was not read.
        private void CountViolation(int index, double now, ClientGuard.Violation kind, int newestTick)
        {
            Slot slot = slots[index];
            if (!slot.Guard.Violate(now, kind)) return;
            string where = newestTick > 0 ? $" (inputs up to tick {newestTick}, the racer is at tick {slot.World.Game.Tick})" : "";
            Debug.LogWarning($"RACE-SERVER-GUARD client {slot.ClientId} (racer {index}): first violation, {kind}{where}. Later ones are only counted.", this);
        }

        private void RefuseMalformed(int index, string problem)
        {
            Slot slot = slots[index];
            if (slot.Guard.Malformed(problem)) Debug.LogWarning($"RACE-SERVER-GUARD client {slot.ClientId} (racer {index}): first violation, an input message that cannot be read: {problem}.", this);
        }

        // Closes the connections of the clients whose guard has had enough; true when there was one. DisconnectClient sends the
        // client a reason first and closes the connection at the end of this frame, which raises OnClientDisconnected like
        // any other leaving, so the racer is given up there and only there.
        private bool SendAwayOffenders()
        {
            bool any = false;
            for (int i = 0; i < slots.Length; i++)
            {
                Slot slot = slots[i];
                if (!slot.HasClient || slot.SentAway || !slot.Guard.ShouldDisconnect) continue;
                slot.SentAway = true;
                any = true;
                Debug.LogWarning($"RACE-SERVER-GUARD client {slot.ClientId} (racer {i}) is sent away: {slot.Guard.DisconnectReason}. {slot.Guard.Summary()}.", this);
                manager.DisconnectClient(slot.ClientId);
            }
            return any;
        }

        // A racer's state after a tick: to its owner whole, to the others as a position, both unreliably. The racer has run past that tick,
        // which can make another racer's place final, and how far it had got can change the order.
        private void OnState(int index, byte[] bytes)
        {
            double now = Time.realtimeSinceStartupAsDouble;
            Slot slot = slots[index];
            slot.ToOwner.Send(RaceNetwork.StateMessage, false, bytes, now);
            SimSnapshot snapshot = SimSnapshotCodec.Decode(bytes);
            if (checkpointTick > 0 && snapshot.Tick == checkpointTick) SendToOwner(slot, RaceNetwork.CheckpointMessage, bytes, now);
            byte[] remote = RaceWire.EncodeRemote(snapshot.Tick, snapshot.Position);
            for (int j = 0; j < slots.Length; j++) if (j != index) slot.ToOthers[j].Send(RaceNetwork.RemoteMessage, false, remote, now);
            standings.Advance(index, snapshot.Tick);
            order.Advance(index, snapshot.Tick, snapshot.Circuit.Laps.Progress);
            SendStandingsIfChanged(now);
            SendOrderIfChanged(now);
        }

        // A racer's run ended: its owner is told how, with the state the last tick left. Every racer then hears of it in the
        // standings.
        private void OnRunEnded(int index, byte[] endedState, RaceWire.EndReason reason)
        {
            int tick = SimSnapshotCodec.TickOf(endedState);
            Debug.Log($"RACE-SERVER-END racer={index} reason={reason} tick={tick}");
            double now = Time.realtimeSinceStartupAsDouble;
            SendToOwner(slots[index], RaceNetwork.EndMessage, RaceWire.EncodeEnd(reason, endedState), now);
            standings.End(index, tick, reason);
            order.End(index);
            SendStandingsIfChanged(now);
            SendOrderIfChanged(now);
        }

        // Every racer gets the standings, with which of them it is, behind whatever its own sender already holds. A racer
        // with no client drops them (counted in Dropped) and hears the next ones.
        private void SendStandingsIfChanged(double now)
        {
            if (standings.Version == sentStandings) return;
            sentStandings = standings.Version;
            RaceStandings.Entry[] entries = standings.ToArray();
            Debug.Log($"RACE-SERVER-STANDINGS v={standings.Version} {RaceStandings.Describe(entries)}");
            for (int k = 0; k < slots.Length; k++) SendToOwner(slots[k], RaceNetwork.StandingsMessage, RaceWire.EncodeStandings(k, entries), now);
        }

        // Every racer gets the order of the racers still running, the same way, after any standings sent for the same event.
        private void SendOrderIfChanged(double now)
        {
            if (order.Version == sentOrder) return;
            sentOrder = order.Version;
            int[] places = order.ToArray();
            Debug.Log($"RACE-SERVER-ORDER v={order.Version} tick={order.ComparedTick} {RaceOrder.Describe(places)}");
            byte[] bytes = RaceWire.EncodeOrder(order.ComparedTick, places);
            for (int k = 0; k < slots.Length; k++) SendToOwner(slots[k], RaceNetwork.OrderMessage, bytes, now);
        }

        // Everything for the owner but its states shares one reliable queue, so it arrives in the order it was sent.
        private static void SendToOwner(Slot slot, string name, byte[] bytes, double now) => slot.ToOwner.Send(name, true, bytes, now);

        private void SendTo(string name, bool reliable, int slotIndex, byte[] bytes)
        {
            Slot target = slots[slotIndex];
            if (!target.HasClient)
            {
                // Nobody to send to (not connected yet, or gone): the message is dropped, and counted for the report.
                target.Dropped++;
                return;
            }
            RaceNetwork.Send(manager, name, target.ClientId, reliable, bytes);
        }

        private void Update()
        {
            if (!began) return;
            bool leaving = SendAwayOffenders();
            double now = Time.realtimeSinceStartupAsDouble;
            for (int i = 0; i < slots.Length; i++)
            {
                Slot slot = slots[i];
                slot.ToOwner.Pump(now);
                for (int j = 0; j < slots.Length; j++) if (j != i) slot.ToOthers[j].Pump(now);
            }
            if (!anyClientEver && connectTimeoutSeconds > 0f && Time.realtimeSinceStartup - startedAt > connectTimeoutSeconds)
            {
                Debug.LogError($"RaceServer: no client within {connectTimeoutSeconds:F0} s; quitting.", this);
                Application.Quit(2);
                return;
            }
            // A client on its way out still has its racer until this frame ends; it is neither told to go nor started with.
            if (!goSent && !leaving && connectedClients == slots.Length) SendGo(now);
            if (goSent && !racersStarted && !leaving && EveryClientBuffered()) StartRacers(now);
            for (int i = 0; i < slots.Length; i++)
            {
                Slot slot = slots[i];
                if (slot.Running && !slot.EndReported && !slot.World.Game.IsRunning)
                {
                    slot.EndReported = true;
                    ChainRushGame game = slot.World.Game;
                    Debug.Log($"RACE-SERVER racer {i}: the run is no longer going at tick {game.Tick} (failed {game.HasFailed}, finished {game.HasFinished}).");
                }
            }
        }

        // Every racer has a client: each is told to go (race.go), behind whatever its sender already holds.
        private void SendGo(double now)
        {
            goSent = true;
            Debug.Log($"RACE-SERVER-GO {slots.Length} racers have clients.");
            byte[] bytes = RaceWire.EncodeGo(slots.Length);
            for (int k = 0; k < slots.Length; k++) SendToOwner(slots[k], RaceNetwork.GoMessage, bytes, now);
        }

        // Whether every racer that still has a client has enough inputs buffered to start. A racer whose client left after the
        // go does not hold the others back.
        private bool EveryClientBuffered()
        {
            bool any = false;
            for (int i = 0; i < slots.Length; i++)
            {
                if (!slots[i].HasClient) continue;
                if (!slots[i].Buffer.HasBuffered(bufferTicks)) return false;
                any = true;
            }
            return any;
        }

        // Starts every racer that has a client in this one frame, so the worlds step together from here and a tick of one
        // run is the same moment as that tick of every other. A racer without a client is not started (it stays waiting).
        private void StartRacers(double now)
        {
            racersStarted = true;
            for (int i = 0; i < slots.Length; i++)
            {
                Slot slot = slots[i];
                if (!slot.HasClient) continue;
                ChainRushGame game = slot.World.Game;
                game.SetInputSource(slot.Buffer);
                game.StartRun();
                // Netcode would only refuse it in a debug build (RaceWire.MaxStateBytes). Its size does not change during a run.
                int stateBytes = SimSnapshotCodec.Encode(game.CaptureSnapshot()).Length;
                if (stateBytes <= RaceWire.MaxStateBytes) continue;
                for (int j = 0; j <= i; j++) if (slots[j].HasClient) slots[j].World.Game.ReturnToStart();
                throw new InvalidOperationException($"RaceServer: racer {i}'s state is {stateBytes} bytes, more than the {RaceWire.MaxStateBytes} one unreliable message may have; the race does not start.");
            }
            for (int i = 0; i < slots.Length; i++)
            {
                Slot slot = slots[i];
                if (!slot.HasClient) continue;
                slot.Running = true;
                Debug.Log($"RACE-SERVER racer {i} started on frame {Time.frameCount} with {slot.Buffer.Buffered} inputs buffered.");
                standings.Start(i);
                order.Start(i);
            }
            // The starts go out together, before any state for tick 0 (AfterTick), which advances a racer in the standings and
            // places it in the order.
            SendStandingsIfChanged(now);
            for (int i = 0; i < slots.Length; i++) if (slots[i].Running) slots[i].Buffer.AfterTick();
        }

        private void Report(int i)
        {
            Slot slot = slots[i];
            if (slot.Buffer == null) return;
            // The messages about this racer that were lost on purpose: its states and its positions (Configure's lossRate).
            int lost = slot.ToOwner.Lost;
            for (int j = 0; j < slots.Length; j++) if (j != i) lost += slot.ToOthers[j].Lost;
            Debug.Log($"RACE-SERVER-DONE racer={i} ticks={slot.World.Game.Tick} received={slot.Buffer.Received} missed={slot.Buffer.Missed} late={slot.Buffer.Late} buffered={slot.Buffer.Buffered} dropped={slot.Dropped} violations={slot.Guard.Violations} lost={lost}");
        }

        private void OnDestroy()
        {
            if (strayInputs > 0) Debug.LogWarning($"RACE-SERVER-GUARD {strayInputs} input messages in all came from clients with no racer.", this);
            if (slots != null)
                for (int i = 0; i < slots.Length; i++) slots[i].Buffer?.Detach();
            RaceNetwork.Destroy(manager);
        }
    }
}
