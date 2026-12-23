using System;
using ProtoHarness.ChainRush;
using ProtoHarness.ChainRush.Control;

namespace ProtoHarness.Net
{
    // The server's input source: the controls clients sent, by tick. The server runs at its own pace, so a tick whose
    // input has not arrived when it is due runs on what the player was holding the tick before (HeldOnly, counted in
    // Missed), and the input is thrown away when it does arrive (Late). The server's word is final, so the client
    // finds out through the state the server sends. After each tick the caller calls AfterTick, which hands
    // out the state that tick left behind (StateReady): what the clients compare their predictions with. The
    // tick that ends the run (a fall or a finish) leaves no state; AfterTick raises RunEnded for it instead, once.
    // Inputs come over an unreliable channel, every one of them in several messages, so the same tick arriving again is
    // ordinary and changes nothing. What a client can make this class remember is fixed: Window ticks ahead, no more.
    public sealed class ServerInputBuffer : IInputSource
    {
        // How many ticks past the last one run an input may be for. Until the race starts by the clock (M7 batch 4) the
        // server waits for every client, and one that runs ahead meanwhile stays that far ahead for the whole run. Its
        // predictor stops it short of ClientPredictor.Window ticks past the newest server state, so with the same window
        // here no input of an honest client is ever outside.
        public const int Window = ClientPredictor.Window;

        private readonly ChainRushGame game;
        // Tick t's input sits at t % Window, and pendingTicks says which tick that is (0: none).
        private readonly TickInput[] pending = new TickInput[Window];
        private readonly int[] pendingTicks = new int[Window];
        // The missed ticks whose input has not come yet, by the same index (0: none). A miss is forgotten when the tick a
        // multiple of Window later is missed too; an input that late is ignored like a repeated one.
        private readonly int[] missedTicks = new int[Window];
        // The input Consume handed out last (for consumedTick), whether it arrived or was made up (HeldOnly).
        private TickInput last;
        private int consumedTick;
        private int newestTick;
        private bool endRaised;

        public ServerInputBuffer(ChainRushGame game)
        {
            this.game = game != null ? game : throw new ArgumentNullException(nameof(game));
            // The state after each tick is handed out by the game's own tick-completed event.
            game.TickCompleted += OnTickCompleted;
        }

        // Stops listening to the game. Call it when the buffer is replaced.
        public void Detach() => game.TickCompleted -= OnTickCompleted;

        private void OnTickCompleted(int tick) => AfterTick();

        // The encoded state after the tick that just ran (tick 0 is the state right after StartRun).
        public event Action<byte[]> StateReady;

        // Raised once, after the tick that ended the run, with that tick, why it ended, and the controls the tick ran on
        // (the made-up ones when its own input was missed): what a client needs to play the same ending.
        public event Action<int, RaceWire.EndReason, TickInput> RunEnded;

        // The ticks whose input arrived, each counted once: those in time and those that came Late.
        public int Received { get; private set; }
        // The ticks that ran without their input.
        public int Missed { get; private set; }
        // The missed ticks whose input came after all.
        public int Late { get; private set; }
        // The inputs waiting for their tick.
        public int Buffered { get; private set; }

        // What a missed tick runs on: what was held the tick before goes on being held, but a press happened once and is not
        // pressed again.
        public static TickInput HeldOnly(in TickInput input) =>
            new TickInput(input.Steer, false, false, swingHeld: input.SwingHeld, coasting: input.Coasting, reversing: input.Reversing);

        // Takes a tick's input. The first one for a tick stays, whatever a later one says. False when the tick is more than
        // Window past the last one run: the input is dropped, and the caller decides what that says about the client.
        public bool Receive(int tick, in TickInput input)
        {
            if (tick < 1) throw new ArgumentOutOfRangeException(nameof(tick), tick, "Ticks count from 1.");
            // As long: the last ticks an int can hold must not wrap around.
            if (tick > (long)consumedTick + Window) return false;
            int at = tick % Window;
            if (tick <= consumedTick)
            {
                if (missedTicks[at] != tick) return true;
                missedTicks[at] = 0;
                Received++;
                Late++;
                return true;
            }
            if (pendingTicks[at] == tick) return true;
            if (pendingTicks[at] == 0) Buffered++;
            pendingTicks[at] = tick;
            pending[at] = input;
            Received++;
            if (tick > newestTick) newestTick = tick;
            return true;
        }

        // True once the input for tick `ticks` or a later one is here: the run can start with that much slack against late
        // inputs. The ones before it may be lost for good (the channel is unreliable), so they are not waited for.
        public bool HasBuffered(int ticks) => newestTick >= ticks;

        public void Poll() { }

        // StartRun calls this: the inputs already received stay, the run's own bookkeeping starts over.
        public void Clear()
        {
            last = default;
            consumedTick = 0;
            endRaised = false;
            Missed = 0;
            Late = 0;
            Array.Clear(missedTicks, 0, missedTicks.Length);
        }

        // Hands out the state the game is in after the tick that just ran. TickCompleted calls it after every tick; call it
        // once yourself after StartRun, for tick 0. A run that has just ended has no state to hand out: the first call after
        // a fall or a finish raises RunEnded instead, and later calls do nothing.
        public void AfterTick()
        {
            if (game.IsRunning)
            {
                StateReady?.Invoke(SimSnapshotCodec.Encode(game.CaptureSnapshot()));
                return;
            }
            if (endRaised || !(game.HasFailed || game.HasFinished)) return;
            if (consumedTick != game.Tick)
                throw new InvalidOperationException($"ServerInputBuffer: the run ended at tick {game.Tick}, but the last input this buffer handed out was for tick {consumedTick}.");
            endRaised = true;
            RunEnded?.Invoke(game.Tick, game.HasFailed ? RaceWire.EndReason.Failed : RaceWire.EndReason.Finished, last);
        }

        public TickInput Consume()
        {
            int tick = game.Tick;
            consumedTick = tick;
            int at = tick % Window;
            if (pendingTicks[at] == tick)
            {
                pendingTicks[at] = 0;
                Buffered--;
                last = pending[at];
                return last;
            }
            missedTicks[at] = tick;
            Missed++;
            last = HeldOnly(last);
            return last;
        }
    }
}
