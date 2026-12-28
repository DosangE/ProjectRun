using System;
using UnityEngine;

namespace ProtoHarness.ChainRush.Flow.Multi
{
    // The hand-off between the lobby and the network code, as RaceLaunch is between the lobby and a race: how to connect
    // (ProtoHarness.Net sets it as play starts), the connection there is, and, once that is over, what the lobby shows for
    // it. It outlives the scenes, since a race's end is told in the race scene and shown in the lobby.
    public static class MultiLaunch
    {
        // The longest password the protocol's hello carries, in UTF-8 bytes (RaceWire.MaxHelloBytes; LobbyMultiTests holds
        // the two together).
        public const int MaxPasswordBytes = 32;

        private static bool returning;
        private static string reason = "";
        // The server the lobby is to join again, with its password; held only from the race's end until the lobby takes it.
        private static bool joinsAgain;
        private static RaceAddress againAddress;
        private static string againPassword;

        // Makes a connection from the catalog, the server's address and the room's password (null for none). Null until
        // the network assembly has set it.
        public static Func<RaceCatalog, RaceAddress, string, IRaceConnection> Connector { get; set; }

        // The connection there is, from Connect until its End; null for none.
        public static IRaceConnection Current { get; private set; }

        public static void Connect(RaceCatalog catalog, in RaceAddress address, string password)
        {
            if (catalog == null) throw new ArgumentNullException(nameof(catalog));
            if (string.IsNullOrEmpty(address.Host)) throw new ArgumentException("The address is empty; read it with RaceAddress.TryParse.", nameof(address));
            if (Connector == null) throw new InvalidOperationException("MultiLaunch: nothing can connect; ProtoHarness.Net has not set Connector.");
            if (Current != null) throw new InvalidOperationException("MultiLaunch: there is a connection already.");
            returning = false;
            reason = "";
            ForgetAgain();
            Current = Connector(catalog, address, password) ?? throw new InvalidOperationException("MultiLaunch: the connector made no connection.");
        }

        // The connection is over and its player is in the lobby, or about to be. why: what to tell the player, empty when
        // leaving was the player's own choice.
        public static void End(IRaceConnection ended, string why)
        {
            if (ended == null) throw new ArgumentNullException(nameof(ended));
            if (!ReferenceEquals(ended, Current)) throw new InvalidOperationException("MultiLaunch: that is not the connection there is.");
            reason = why ?? throw new ArgumentNullException(nameof(why));
            Current = null;
            returning = true;
        }

        // As End for a player who wants another race on the same server; password is null for none.
        public static void EndToJoinAgain(IRaceConnection ended, in RaceAddress address, string password)
        {
            if (string.IsNullOrEmpty(address.Host)) throw new ArgumentException("There is no server to join again.", nameof(address));
            End(ended, "");
            joinsAgain = true;
            againAddress = address;
            againPassword = password;
        }

        // True once after EndToJoinAgain. The password is the caller's from here on.
        public static bool TryTakeJoinAgain(out RaceAddress address, out string password)
        {
            address = againAddress;
            password = againPassword;
            bool again = joinsAgain;
            ForgetAgain();
            return again;
        }

        private static void ForgetAgain()
        {
            joinsAgain = false;
            againAddress = default;
            againPassword = null;
        }

        // True once after a connection's end, for the lobby that shows it.
        public static bool TryTakeReturn(out string why)
        {
            why = reason;
            if (!returning) return false;
            returning = false;
            reason = "";
            return true;
        }

        // Play mode can be entered without a domain reload, which would keep the last session's. ProtoHarness.Net sets
        // Connector again later in the same entry (BeforeSceneLoad).
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnPlay()
        {
            Connector = null;
            Current = null;
            returning = false;
            reason = "";
            ForgetAgain();
        }
    }
}
