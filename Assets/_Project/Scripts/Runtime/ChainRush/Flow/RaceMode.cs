namespace ProtoHarness.ChainRush.Flow
{
    // Who a race is run with.
    public enum RaceMode
    {
        Single,
        // Assembled at the start line for a network start. Still locked in the lobby.
        Multi,
        // The mission map (Tutorial/TutorialCourse): no laps, records or ghost.
        Tutorial,
        // Race against bots; no records or ghost.
        Bots
    }
}
