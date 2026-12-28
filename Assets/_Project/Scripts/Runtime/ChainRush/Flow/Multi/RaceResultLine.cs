namespace ProtoHarness.ChainRush.Flow.Multi
{
    // One racer's line of a multi race's results, as the race's HUD shows it. ProtoHarness.Net makes it from the server's
    // standings, which this assembly does not know.
    public readonly struct RaceResultLine
    {
        // "1", or "–" for a racer with no place.
        public readonly string Place;
        public readonly string Name;
        // The race time and whether the place is final, or what became of the racer.
        public readonly string Status;
        public readonly bool IsYou;
        // Its run is not over: the line may still change, and the race goes on for it.
        public readonly bool IsRacing;
        // It fell or left, and has no place.
        public readonly bool IsOut;

        public RaceResultLine(string place, string name, string status, bool isYou, bool isRacing, bool isOut)
        {
            Place = place;
            Name = name;
            Status = status;
            IsYou = isYou;
            IsRacing = isRacing;
            IsOut = isOut;
        }

        public override string ToString() => Place + " " + Name + " " + Status;
    }
}
