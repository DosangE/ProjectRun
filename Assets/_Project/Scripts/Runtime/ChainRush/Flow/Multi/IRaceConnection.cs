namespace ProtoHarness.ChainRush.Flow.Multi
{
    // A player's connection to a race server, as the lobby and the race's HUD see it. This assembly does not know the
    // network one (ProtoHarness.Net); that one makes these and hands them over through MultiLaunch.
    public interface IRaceConnection
    {
        // The server's waiting room as last heard; null until this player has a seat in it.
        RaceRoom Room { get; }
        // How long the room has still (RaceRoom.SecondsLeft, counted on from when it was heard), below 0 for no limit.
        float RoomSecondsLeft { get; }
        // The server has said what the race is, and its worlds load: the lobby gives way to the race scene.
        bool HasSetup { get; }
        // Every racer's world stands on the start line; the race waits for the others.
        bool IsAssembled { get; }

        // The runner this player wants, and whether they are ready to race with it. Once the server has said what the race
        // is it changes nothing: the two may cross on their way.
        void Choose(RunnerProfile runner, bool ready);

        // Gives the race up and goes back to the lobby. Again, or once it is over, it does nothing.
        void Leave();
    }
}
