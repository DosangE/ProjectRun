using System;

namespace ProtoHarness.ChainRush.Control
{
    // Everything the simulation may know about the player's controls for one tick.
    // Sources (keyboard, touch, replay, network) all reduce to this; the simulation never reads a device.
    public readonly struct TickInput
    {
        public float Steer { get; }
        public bool PrimaryPressed { get; }
        public bool ReleasePressed { get; }
        // Held: the swing key is down. A corner pole swing lasts while it is (NEXT_REQUESTS.md R4b).
        public bool SwingHeld { get; }
        // Edge: spend a gauge slot on the chain action that fits the moment.
        public bool ChainActionPressed { get; }
        // Edge: the swing key went down. Only a press hooks a pole; holding the key into reach does not.
        public bool SwingPressed { get; }
        // Held: the throttle (up arrow) is let go. Running on the ground and boosters need the throttle (KartRider style,
        // 2026-10-19). Stored inverted so every source that predates it (bots, scripted input, replay logs, the network)
        // keeps reading as full throttle; a source that reads a device must set it.
        public bool Coasting { get; }
        // Held: the down arrow is, without the throttle. A grounded runner brakes and then backs up (user 2026-10-22).
        // The throttle wins when both are held, so a source sets it only while Coasting is set.
        public bool Reversing { get; }

        public TickInput(float steer, bool primaryPressed, bool releasePressed,
            bool swingHeld = false, bool chainActionPressed = false, bool swingPressed = false, bool coasting = false,
            bool reversing = false)
        {
            // NaN fails both comparisons, so it is rejected here too.
            if (!(steer >= -1f && steer <= 1f))
                throw new ArgumentOutOfRangeException(nameof(steer), steer, "Steer must be within [-1, 1].");
            Steer = steer;
            PrimaryPressed = primaryPressed;
            ReleasePressed = releasePressed;
            SwingHeld = swingHeld;
            ChainActionPressed = chainActionPressed;
            SwingPressed = swingPressed;
            Coasting = coasting;
            Reversing = reversing;
        }
    }
}
