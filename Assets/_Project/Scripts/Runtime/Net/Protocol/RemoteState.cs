using System;
using UnityEngine;

namespace ProtoHarness.Net.Protocol
{
    // One remote runner after a server tick. Only RaceWire quantizes these values.
    public readonly struct RemoteState
    {
        [Flags]
        public enum Flags : byte
        {
            None = 0, Grounded = 1, Swinging = 2, Grappling = 4, Boosting = 8,
            Respawning = 16, InsideRight = 32
        }

        public Vector3 Position { get; }
        public float Heading { get; }
        public float ForwardSpeed { get; }
        public float Steer { get; }
        public float VerticalSpeed { get; }
        public Flags Status { get; }
        public byte Bump { get; }

        public RemoteState(Vector3 position, float heading, float forwardSpeed, float steer,
            float verticalSpeed, Flags status, byte bump)
        {
            Position = position;
            Heading = heading;
            ForwardSpeed = forwardSpeed;
            Steer = steer;
            VerticalSpeed = verticalSpeed;
            Status = status;
            Bump = bump;
        }
    }
}
