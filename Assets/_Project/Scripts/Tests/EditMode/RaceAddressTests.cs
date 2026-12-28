using NUnit.Framework;
using ProtoHarness.ChainRush.Flow.Multi;

namespace ProtoHarness.Tests.EditMode
{
    // The race server's address as the player types it on the lobby's multi page (docs/PROPOSAL_M7_MULTIPLAYER.md 8-19).
    public sealed class RaceAddressTests
    {
        [TestCase("127.0.0.1", "127.0.0.1", RaceAddress.DefaultPort)]
        [TestCase("192.168.0.10:7791", "192.168.0.10", 7791)]
        [TestCase("  10.0.0.1:1  ", "10.0.0.1", 1)]
        [TestCase("255.255.255.255:65535", "255.255.255.255", 65535)]
        public void TryParse_AnAddressWithOrWithoutAPort_Reads(string text, string host, int port)
        {
            Assert.That(RaceAddress.TryParse(text, out RaceAddress address, out string problem), Is.True, problem);
            Assert.That((address.Host, (int)address.Port, problem), Is.EqualTo((host, port, "")));
            Assert.That(address.ToString(), Is.EqualTo(host + ":" + port));
        }

        // "1", "10.1" and "010.0.0.1" are addresses to System.Net.IPAddress, of machines the player did not mean.
        [TestCase(null)]
        [TestCase("")]
        [TestCase("   ")]
        [TestCase("1")]
        [TestCase("10.1")]
        [TestCase("010.0.0.1")]
        [TestCase("00.0.0.1")]
        [TestCase("1.2.3")]
        [TestCase("1.2.3.4.5")]
        [TestCase("1.2.3.")]
        [TestCase("1..3.4")]
        [TestCase("256.0.0.1")]
        [TestCase("1.2.3.-4")]
        [TestCase("1.2.3.+4")]
        [TestCase("1.2.3. 4")]
        [TestCase("１.2.3.4")]
        [TestCase("localhost")]
        [TestCase("example.com:7790")]
        [TestCase("::1")]
        [TestCase(":7790")]
        public void TryParse_NoIpv4Address_IsRefusedWithAReason(string text)
        {
            Assert.That(RaceAddress.TryParse(text, out RaceAddress address, out string problem), Is.False);
            Assert.That((address.Host, (int)address.Port), Is.EqualTo(((string)null, 0)));
            Assert.That(problem, Does.Contain("IP 주소"));
        }

        [TestCase("127.0.0.1:")]
        [TestCase("127.0.0.1:0")]
        [TestCase("127.0.0.1:65536")]
        [TestCase("127.0.0.1:99999999999")]
        [TestCase("127.0.0.1:-1")]
        [TestCase("127.0.0.1:port")]
        [TestCase("127.0.0.1:77 90")]
        [TestCase("127.0.0.1:7790:1")]
        public void TryParse_NoPortAfterTheColon_IsRefusedWithItsOwnReason(string text)
        {
            Assert.That(RaceAddress.TryParse(text, out _, out string problem), Is.False);
            Assert.That(problem, Does.StartWith("포트는"));
        }
    }
}
