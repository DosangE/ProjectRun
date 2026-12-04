using System;

namespace ProtoHarness.ChainRush.Control
{
    // Keeps button edges seen between two ticks so a press is never lost when no tick runs in that frame.
    // Steer is a level and always holds the latest value; edges are delivered once, then cleared.
    public sealed class InputLatch
    {
        private float steer;
        private bool primaryPressed;
        private bool releasePressed;
        private bool swingHeld;
        private bool chainActionPressed;
        private bool swingPressed;
        private bool coasting;
        private bool reversing;

        // The held swing key, coasting and reversing are levels like steer; the chain action and the swing press are edges like
        // the buttons.
        public void Record(float steer, bool primaryPressed, bool releasePressed,
            bool swingHeld = false, bool chainActionPressed = false, bool swingPressed = false, bool coasting = false,
            bool reversing = false)
        {
            if (!(steer >= -1f && steer <= 1f))
                throw new ArgumentOutOfRangeException(nameof(steer), steer, "Steer must be within [-1, 1].");
            this.steer = steer;
            this.primaryPressed |= primaryPressed;
            this.releasePressed |= releasePressed;
            this.swingHeld = swingHeld;
            this.chainActionPressed |= chainActionPressed;
            this.swingPressed |= swingPressed;
            this.coasting = coasting;
            this.reversing = reversing;
        }

        public TickInput Consume()
        {
            var input = new TickInput(steer, primaryPressed, releasePressed, swingHeld, chainActionPressed, swingPressed, coasting,
                reversing);
            primaryPressed = false;
            releasePressed = false;
            chainActionPressed = false;
            swingPressed = false;
            return input;
        }

        public void Clear()
        {
            steer = 0f;
            primaryPressed = false;
            releasePressed = false;
            swingHeld = false;
            chainActionPressed = false;
            swingPressed = false;
            coasting = false;
            reversing = false;
        }
    }
}
