namespace ProtoHarness.ChainRush.Flow.Multi
{
    // A player's connection to a race server, as the lobby and the race's HUD see it. This assembly does not know the
    // network one (ProtoHarness.Net); that one makes these and hands them over through MultiLaunch.
    public interface IRaceConnection
    {
        // The server has answered; until then the player is still trying to reach it.
        bool IsConnected { get; }
        // The server has said what the race is, and its worlds load: the lobby gives way to the race scene.
        bool HasSetup { get; }
        // Every racer's world stands on the start line; the race waits for the others.
        bool IsAssembled { get; }

        // Gives the race up and goes back to the lobby. Again, or once it is over, it does nothing.
        void Leave();
    }
}
