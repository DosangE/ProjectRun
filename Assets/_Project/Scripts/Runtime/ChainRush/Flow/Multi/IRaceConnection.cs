using System.Collections.Generic;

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
        // The runner the server lets this player race with, whatever they chose last; null until its worlds load.
        RunnerProfile OwnRunner { get; }
        // Every racer's world stands on the start line; the race waits for the others.
        bool IsAssembled { get; }

        // The runner this player wants, and whether they are ready to race with it. Once the server has said what the race
        // is it changes nothing: the two may cross on their way.
        void Choose(RunnerProfile runner, bool ready);

        // Every racer as the server has them, the best first; empty before it has said so. The same list until it changes.
        IReadOnlyList<RaceResultLine> Results { get; }
        // Why Results may never become final: the connection ended before the race was over for everybody. Empty otherwise.
        string ResultsNotice { get; }
        // This player has finished, and the connection is over: the server is free for another race, or it was lost.
        bool CanRaceAgain { get; }
        // Back to the lobby, which joins the same server again at once. Only while CanRaceAgain.
        void RaceAgain();

        // Gives the race up and goes back to the lobby. Again, or once it is over, it does nothing.
        void Leave();
    }
}
