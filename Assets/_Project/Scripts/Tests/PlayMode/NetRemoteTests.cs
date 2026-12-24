using System;
using System.Collections;
using System.IO;
using NUnit.Framework;
using ProtoHarness.ChainRush.Control;
using ProtoHarness.Net;
using UnityEngine;
using UnityEngine.TestTools;

namespace ProtoHarness.Tests.PlayMode
{
    // The parts of the two-racer race that need neither a scene nor a connection (DESIGN.md P3 C1): drawing another racer
    // from late positions, the position and go messages, and the input log file the player processes read.
    [Category("Net")]
    public sealed class NetRemoteTests
    {
        private const float TicksPerSecond = 50f;

        // ---- drawing another racer ----------------------------------------------------------------

        [Test]
        public void Remote_DrawsBetweenPositions_ThreeTicksBehindTheNewest()
        {
            var remote = new RemoteInterpolator(delayTicks: 4f, maxLagTicks: 25f);
            Assert.That(remote.TryEvaluate(out _), Is.False, "Nothing to draw before a position arrives.");
            for (int tick = 1; tick <= 10; tick++) remote.Add(tick, new Vector3(tick * 2f, 0f, 0f));

            remote.Advance(0f, TicksPerSecond);
            Assert.That(remote.DisplayTick, Is.EqualTo(6f), "The clock starts the delay behind the newest position.");
            Assert.That(remote.TryEvaluate(out Vector3 p), Is.True);
            Assert.That(p.x, Is.EqualTo(12f).Within(1e-4f));

            // A new position lets the clock run on at the tick rate, and it interpolates between the two around it.
            remote.Add(11, new Vector3(22f, 0f, 0f));
            remote.Advance(0.01f, TicksPerSecond);
            Assert.That(remote.DisplayTick, Is.EqualTo(6.5f).Within(1e-4f));
            Assert.That(remote.TryEvaluate(out p), Is.True);
            Assert.That(p.x, Is.EqualTo(13f).Within(1e-4f), "Half way between tick 6 (x 12) and tick 7 (x 14).");
        }

        [Test]
        public void Remote_WhenNothingNewArrives_WaitsOnTheLastPositionInsteadOfRunningOn()
        {
            var remote = new RemoteInterpolator(delayTicks: 4f, maxLagTicks: 25f);
            for (int tick = 1; tick <= 10; tick++) remote.Add(tick, new Vector3(tick, 0f, 0f));
            remote.Advance(0f, TicksPerSecond);
            // Two seconds pass and no message comes: the clock must stop at the newest position minus the delay, not extrapolate.
            for (int i = 0; i < 100; i++) remote.Advance(0.02f, TicksPerSecond);
            Assert.That(remote.DisplayTick, Is.EqualTo(6f));
            Assert.That(remote.TryEvaluate(out Vector3 p), Is.True);
            Assert.That(p.x, Is.EqualTo(6f).Within(1e-4f));
        }

        [Test]
        public void Remote_AfterALongSilence_CatchesUpInOneStepToTheLongestLag()
        {
            var remote = new RemoteInterpolator(delayTicks: 4f, maxLagTicks: 25f);
            for (int tick = 1; tick <= 10; tick++) remote.Add(tick, new Vector3(tick, 0f, 0f));
            remote.Advance(0f, TicksPerSecond);
            Assert.That(remote.DisplayTick, Is.EqualTo(6f));

            // The next message is for tick 100: the clock cannot lag more than 25 ticks behind it.
            remote.Add(100, new Vector3(100f, 0f, 0f));
            remote.Advance(0.02f, TicksPerSecond);
            Assert.That(remote.DisplayTick, Is.EqualTo(75f), "Pulled up to newest - maxLag.");
            Assert.That(remote.TryEvaluate(out Vector3 p), Is.True);
            Assert.That(p.x, Is.InRange(10f, 100f));
        }

        // The channel is unreliable: a late or repeated position is ordinary. It is dropped, and drawing goes on as if it had
        // never come.
        [Test]
        public void Remote_DropsPositionsThatComeLateOrTwice_AndRefusesBadSettings()
        {
            var remote = new RemoteInterpolator(delayTicks: 4f, maxLagTicks: 25f);
            Assert.That(remote.Add(5, new Vector3(5f, 0f, 0f)), Is.True);
            Assert.That(remote.Add(5, new Vector3(-1f, 0f, 0f)), Is.False, "The same tick twice.");
            Assert.That(remote.Add(4, new Vector3(-1f, 0f, 0f)), Is.False, "An older tick.");
            Assert.That((remote.Count, remote.NewestTick), Is.EqualTo((1, 5)));
            Assert.That(remote.Add(9, new Vector3(9f, 0f, 0f)), Is.True, "Ticks 6 to 8 were lost.");
            Assert.That(remote.Add(7, new Vector3(-1f, 0f, 0f)), Is.False, "One of the missing ticks, too late.");
            Assert.That(remote.Add(11, new Vector3(11f, 0f, 0f)), Is.True);
            remote.Advance(0f, TicksPerSecond);
            Assert.That(remote.DisplayTick, Is.EqualTo(7f));
            Assert.That(remote.TryEvaluate(out Vector3 p), Is.True);
            Assert.That(p.x, Is.EqualTo(7f).Within(1e-4f), "Drawn across the gap from tick 5 to tick 9, not where the dropped position was.");
            Assert.Throws<ArgumentOutOfRangeException>(() => new RemoteInterpolator(-1f, 25f));
            Assert.Throws<ArgumentOutOfRangeException>(() => new RemoteInterpolator(float.NaN, 25f));
            Assert.Throws<ArgumentOutOfRangeException>(() => new RemoteInterpolator(10f, 5f), "The longest lag cannot be shorter than the delay.");
        }

        [Test]
        public void Remote_KeepsOnlyWhatTheClockCanStillReach()
        {
            var remote = new RemoteInterpolator(delayTicks: 2f, maxLagTicks: 10f);
            for (int tick = 1; tick <= 500; tick++)
            {
                remote.Add(tick, new Vector3(tick, 0f, 0f));
                remote.Advance(0.02f, TicksPerSecond);
            }
            Assert.That(remote.Count, Is.LessThan(40), "Old positions must be dropped as the clock moves on.");
            Assert.That(remote.TryEvaluate(out Vector3 p), Is.True);
            Assert.That(p.x, Is.EqualTo(498f).Within(1e-3f));
        }

        [UnityTest]
        public IEnumerator Ghost_CopiesTheLocalModelWithoutColliders_AndFollowsTheRacer()
        {
            var runner = new GameObject("Runner");
            var host = new GameObject("Ghost host");
            try
            {
                // Like the scenes' Armored Runner: primitives under one model, their colliders already off.
                Transform model = new GameObject("Armored Runner").transform;
                model.SetParent(runner.transform, false);
                model.localPosition = new Vector3(0f, 0.1f, 0f);
                model.rotation = Quaternion.Euler(0f, 70f, 0f);
                foreach (string part in new[] { "Helmet", "Boot" })
                {
                    GameObject cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    cube.name = part;
                    cube.transform.SetParent(model, false);
                    cube.GetComponent<Collider>().enabled = false;
                }

                var remote = new RemoteInterpolator(delayTicks: 1f, maxLagTicks: 25f);
                var ghost = host.AddComponent<RemoteGhost>();
                ghost.Initialize(remote, model);
                Assert.Throws<ArgumentNullException>(() => host.AddComponent<RemoteGhost>().Initialize(remote, null));

                Transform copy = host.transform.Find("Remote racer/Armored Runner");
                Assert.That(copy, Is.Not.Null, "The copy sits under the root that follows the racer.");
                Assert.That(copy.Find("Helmet"), Is.Not.Null);
                Assert.That(copy.Find("Boot"), Is.Not.Null);
                Assert.That(copy.localPosition, Is.EqualTo(model.localPosition));
                Assert.That(copy.localRotation, Is.EqualTo(Quaternion.identity), "The local runner's facing is not copied.");
                MeshFilter[] source = model.GetComponentsInChildren<MeshFilter>();
                MeshFilter[] copied = copy.GetComponentsInChildren<MeshFilter>();
                Assert.That(copied.Length, Is.EqualTo(source.Length));
                for (int i = 0; i < source.Length; i++)
                {
                    Assert.That(copied[i].sharedMesh, Is.SameAs(source[i].sharedMesh));
                    Assert.That(copied[i].GetComponent<MeshRenderer>().sharedMaterial, Is.SameAs(source[i].GetComponent<MeshRenderer>().sharedMaterial));
                }
                foreach (Collider collider in copy.GetComponentsInChildren<Collider>(true))
                    Assert.That(collider.enabled, Is.False, "No collider may be on, even before it is destroyed.");

                remote.Add(1, new Vector3(3f, 0f, 4f));
                remote.Add(2, new Vector3(3f, 0f, 6f));
                yield return null;
                yield return null;
                Assert.That(copy.GetComponentsInChildren<Collider>(true), Is.Empty, "The copy's colliders are destroyed.");
                Assert.That(model.GetComponentsInChildren<Collider>(true).Length, Is.EqualTo(2), "The local model is left as it was.");
                Assert.That(ghost.HasPosition, Is.True);
                Assert.That(ghost.Position, Is.EqualTo(new Vector3(3f, 0f, 4f)), "One tick behind the newest, waiting there.");
                Assert.That(ghost.Visible, Is.True);
            }
            finally
            {
                UnityEngine.Object.Destroy(runner);
                UnityEngine.Object.Destroy(host);
            }
        }

        // ---- the position message ----------------------------------------------------------------

        [Test]
        public void Wire_RemotePositionRoundTripsAndABadLengthThrows()
        {
            byte[] bytes = RaceWire.EncodeRemote(321, new Vector3(1.5f, -2.25f, 3000.125f));
            Vector3 back = RaceWire.DecodeRemote(bytes, out int tick);
            Assert.That(tick, Is.EqualTo(321));
            Assert.That(back, Is.EqualTo(new Vector3(1.5f, -2.25f, 3000.125f)));
            var shortBytes = new byte[bytes.Length - 1];
            Array.Copy(bytes, shortBytes, shortBytes.Length);
            Assert.Throws<EndOfStreamException>(() => RaceWire.DecodeRemote(shortBytes, out _));
            var longBytes = new byte[bytes.Length + 1];
            Array.Copy(bytes, longBytes, bytes.Length);
            Assert.Throws<InvalidDataException>(() => RaceWire.DecodeRemote(longBytes, out _));
        }

        [Test]
        public void Wire_GoRoundTrips_AndAnythingElseThrows()
        {
            Assert.That(RaceWire.DecodeGo(RaceWire.EncodeGo(2)), Is.EqualTo(2));
            Assert.That(RaceWire.DecodeGo(RaceWire.EncodeGo(255)), Is.EqualTo(255));
            Assert.That(RaceWire.EncodeGo(2), Is.EqualTo(new byte[] { 2 }));
            Assert.Throws<InvalidDataException>(() => RaceWire.DecodeGo(new byte[0]), "Empty.");
            Assert.Throws<InvalidDataException>(() => RaceWire.DecodeGo(new byte[] { 2, 0 }), "Too long.");
            Assert.Throws<InvalidDataException>(() => RaceWire.DecodeGo(new byte[] { 0 }), "No racers.");
            Assert.Throws<ArgumentNullException>(() => RaceWire.DecodeGo(null));
            Assert.Throws<ArgumentOutOfRangeException>(() => RaceWire.EncodeGo(0));
            Assert.Throws<ArgumentOutOfRangeException>(() => RaceWire.EncodeGo(256));
        }

        // ---- the input codec and the input log file -------------------------------------------

        // Seven active buttons (bit 2 = 4 is the retired attack bit, kept reserved and refused by FromFlags).
        [Test]
        public void InputCodec_EveryCombinationOfTheSevenButtonsRoundTripsAndRefusesReservedBit()
        {
            for (int bits = 0; bits < 256; bits++)
            {
                if ((bits & 4) != 0)
                {
                    int reserved = bits;
                    Assert.Throws<InvalidDataException>(() => TickInputCodec.FromFlags(-0.5f, (byte)reserved), $"reserved bit 2 in 0x{reserved:X2}");
                    continue;
                }
                var input = new TickInput(-0.5f, (bits & 1) != 0, (bits & 2) != 0, (bits & 8) != 0, (bits & 16) != 0, (bits & 32) != 0,
                    (bits & 64) != 0, (bits & 128) != 0);
                byte flags = TickInputCodec.ToFlags(input);
                Assert.That(flags, Is.EqualTo((byte)bits));
                TickInput back = TickInputCodec.FromFlags(-0.5f, flags);
                Assert.That(TickInputCodec.ToFlags(back), Is.EqualTo(flags));
                Assert.That(back.Steer, Is.EqualTo(-0.5f));
            }
            Assert.That(TickInputCodec.FromFlags(0f, 0).Coasting, Is.False, "Bytes from before coasting existed read as full throttle.");
            Assert.That(TickInputCodec.FromFlags(0f, 64).Reversing, Is.False, "Bytes from before reversing existed read as not backing up.");
            Assert.Throws<ArgumentOutOfRangeException>(() => TickInputCodec.FromFlags(1.5f, 0), "A steer outside [-1, 1] is refused.");
            Assert.Throws<ArgumentOutOfRangeException>(() => TickInputCodec.FromFlags(float.NaN, 0));
        }

        [Test]
        public void InputLogFile_RoundTripsALogAndRefusesAnythingElse()
        {
            var log = new InputLog();
            for (int i = 0; i < 300; i++)
                log.Add(new TickInput(Mathf.Sin(i * 0.1f), i % 7 == 0, i % 11 == 0, i % 3 == 0, i % 5 == 0, i % 2 == 0, i % 4 == 1));
            byte[] bytes = InputLogFile.Encode(log);
            Assert.That(bytes.Length, Is.EqualTo(12 + 300 * 5));
            InputLog back = InputLogFile.Decode(bytes);
            Assert.That(back.Count, Is.EqualTo(300));
            for (int i = 0; i < 300; i++)
            {
                Assert.That(BitConverter.SingleToInt32Bits(back[i].Steer), Is.EqualTo(BitConverter.SingleToInt32Bits(log[i].Steer)), $"steer of tick {i + 1}");
                Assert.That(TickInputCodec.ToFlags(back[i]), Is.EqualTo(TickInputCodec.ToFlags(log[i])), $"buttons of tick {i + 1}");
            }
            Assert.That(InputLogFile.Decode(InputLogFile.Encode(new InputLog())).Count, Is.EqualTo(0), "An empty log is a valid file.");

            Assert.Throws<InvalidDataException>(() => InputLogFile.Decode(new byte[5]), "Shorter than the header.");
            byte[] wrongMagic = (byte[])bytes.Clone();
            wrongMagic[0] = (byte)'X';
            Assert.Throws<InvalidDataException>(() => InputLogFile.Decode(wrongMagic));
            byte[] wrongVersion = (byte[])bytes.Clone();
            wrongVersion[4] = 9;
            Assert.Throws<InvalidDataException>(() => InputLogFile.Decode(wrongVersion));
            var truncated = new byte[bytes.Length - 1];
            Array.Copy(bytes, truncated, truncated.Length);
            Assert.Throws<InvalidDataException>(() => InputLogFile.Decode(truncated));
            var padded = new byte[bytes.Length + 1];
            Array.Copy(bytes, padded, bytes.Length);
            Assert.Throws<InvalidDataException>(() => InputLogFile.Decode(padded));
            // No button byte is refused any more: since reversing (2026-10-22) all eight bits are known.
            byte[] nanSteer = (byte[])bytes.Clone();
            BitConverter.GetBytes(float.NaN).CopyTo(nanSteer, 12);
            Assert.Throws<ArgumentOutOfRangeException>(() => InputLogFile.Decode(nanSteer));
        }

        [Test]
        public void InputLogFile_SavesToDiskAndLoadsBack()
        {
            string path = Path.Combine(Path.GetTempPath(), "ProtoHarness-InputLogFile-test.bin");
            try
            {
                var log = new InputLog();
                for (int i = 0; i < 50; i++) log.Add(new TickInput(i / 50f, i % 2 == 0, false));
                InputLogFile.Save(path, log);
                InputLog back = InputLogFile.Load(path);
                Assert.That(back.Count, Is.EqualTo(50));
                Assert.That(back[49].Steer, Is.EqualTo(49 / 50f));
                Assert.Throws<FileNotFoundException>(() => InputLogFile.Load(path + ".missing"));
            }
            finally
            {
                if (File.Exists(path)) File.Delete(path);
            }
        }
    }
}
