namespace ProtoHarness.ChainRush.Flow.Multi
{
    // Where a race server is, as the player types it: an IPv4 address, or one with a port ("192.168.0.10:7790"). No host
    // names (docs/PROPOSAL_M7_MULTIPLAYER.md 8-19). The numbers are read strictly: a shortened address ("1") or one with
    // leading zeros ("010.0.0.1", octal to some readers) would quietly mean another machine, so it is refused.
    public readonly struct RaceAddress
    {
        // The port a server listens on unless it is told another (RaceBootstrap's -racePort).
        public const ushort DefaultPort = 7790;

        private const string AddressProblem = "IP 주소를 넣으세요. 예: 192.168.0.10 또는 192.168.0.10:7790";
        private const string PortProblem = "포트는 1 에서 65535 사이의 숫자입니다. 예: 192.168.0.10:7790";

        private RaceAddress(string host, ushort port)
        {
            Host = host;
            Port = port;
        }

        public string Host { get; }
        public ushort Port { get; }

        public override string ToString() => Host + ":" + Port;

        // False with the reason, for the player, when the text is no such address. Spaces around it do not count.
        public static bool TryParse(string text, out RaceAddress address, out string problem)
        {
            address = default;
            problem = AddressProblem;
            if (text == null) return false;
            text = text.Trim();
            int colon = text.IndexOf(':');
            string host = colon < 0 ? text : text.Substring(0, colon);
            if (!IsIpv4(host)) return false;
            int port = DefaultPort;
            if (colon >= 0 && (!TryReadNumber(text, colon + 1, text.Length, 5, ushort.MaxValue, out port) || port == 0))
            {
                problem = PortProblem;
                return false;
            }
            address = new RaceAddress(host, (ushort)port);
            problem = "";
            return true;
        }

        private static bool IsIpv4(string host)
        {
            int start = 0;
            for (int part = 0; part < 4; part++)
            {
                int end = part < 3 ? host.IndexOf('.', start) : host.Length;
                if (end < 0 || !TryReadNumber(host, start, end, 3, byte.MaxValue, out int value)) return false;
                if (value != 0 && host[start] == '0') return false;
                if (value == 0 && end - start > 1) return false;
                start = end + 1;
            }
            return true;
        }

        // ASCII digits only: char.IsDigit also takes the digits of other scripts.
        private static bool TryReadNumber(string text, int start, int end, int maxDigits, int max, out int value)
        {
            value = 0;
            if (end <= start || end - start > maxDigits) return false;
            for (int i = start; i < end; i++)
            {
                if (text[i] < '0' || text[i] > '9') return false;
                value = value * 10 + (text[i] - '0');
            }
            return value <= max;
        }
    }
}
