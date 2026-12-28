using System;

namespace ProtoHarness.ChainRush.Flow.Multi
{
    // The waiting room of a race server as it last told it (race.room): the race to come, and in every seat who is there,
    // the runner they chose and whether they are ready. It never changes; a change comes as a new one. Runners and the
    // track are RaceCatalog ids.
    public sealed class RaceRoom
    {
        public const int MaxSeats = 8;

        public readonly struct Seat
        {
            public Seat(bool taken, bool ready, string runnerId)
            {
                Taken = taken;
                Ready = ready;
                RunnerId = runnerId;
            }

            public bool Taken { get; }
            public bool Ready { get; }
            // Of an empty seat: the runner the server gives whoever comes and chooses none.
            public string RunnerId { get; }
        }

        private readonly Seat[] seats;

        // secondsLeft: until the room is given up (not everyone is there) or the race begins as it is (everyone is),
        // -1 for no limit.
        public RaceRoom(string trackId, SpeedClass speed, Seat[] seats, int you, int secondsLeft)
        {
            if (string.IsNullOrEmpty(trackId)) throw new ArgumentException("A room needs its track's id.", nameof(trackId));
            if (seats == null || seats.Length < 1 || seats.Length > MaxSeats) throw new ArgumentException("A room has one to eight seats.", nameof(seats));
            if (you < 0 || you >= seats.Length) throw new ArgumentOutOfRangeException(nameof(you));
            if (!seats[you].Taken) throw new ArgumentException("Your own seat is empty.", nameof(seats));
            if (secondsLeft < -1) throw new ArgumentOutOfRangeException(nameof(secondsLeft));
            foreach (Seat seat in seats)
            {
                if (string.IsNullOrEmpty(seat.RunnerId)) throw new ArgumentException("A seat needs its runner's id.", nameof(seats));
                if (seat.Ready && !seat.Taken) throw new ArgumentException("An empty seat is ready.", nameof(seats));
                if (seat.Taken) Taken++;
            }
            TrackId = trackId;
            Speed = speed;
            this.seats = (Seat[])seats.Clone();
            You = you;
            SecondsLeft = secondsLeft;
        }

        public string TrackId { get; }
        public SpeedClass Speed { get; }
        public int Count => seats.Length;
        public int Taken { get; }
        public bool IsFull => Taken == Count;
        public int You { get; }
        // When the server sent it.
        public int SecondsLeft { get; }
        public Seat this[int seat] => seats[seat];
    }
}
