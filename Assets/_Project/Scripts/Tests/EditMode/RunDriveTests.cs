using NUnit.Framework;
using ProtoHarness.ChainRush;
using ProtoHarness.ChainRush.Motion;
using UnityEngine;
using Object = UnityEngine.Object;

namespace ProtoHarness.Tests.EditMode
{
    public sealed class RunDriveTests
    {
        private RunRules rules;
        private RacerState racer;

        [SetUp]
        public void SetUp()
        {
            rules = ScriptableObject.CreateInstance<RunRules>();
            racer = new RacerState(rules);
        }

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(rules);

        private static float DegreesPerSecond(float speed, float radius) => speed / radius * Mathf.Rad2Deg;

        // User 2026-11-28 "가속했을때 조향이 확 꺾이는": a pad's carry (55 m/s), a booster just ended (32) and a swing let go (29)
        // turned up to 120, 73 and 66 degrees a second against a run's 46. Above the cap the turn rate holds at the cap's.
        [TestCase(55f)]
        [TestCase(32f)]
        [TestCase(29f)]
        public void TurnLimit_FasterThanTheCap_TurnsNoFasterThanAtTheCap(float speed)
        {
            RunDrive.Settings drive = Drive();
            float limit = RunDrive.TurnLimit(Vector3.forward * speed, RunDrive.TurnRadiusScale(racer, drive), drive);
            Assert.That(limit, Is.EqualTo(DegreesPerSecond(26f, 25f)).Within(0.001f));
        }

        // A run, a downhill run (slope scale 1.3) and a catch-up stay at or under the cap: they turn as before.
        [TestCase(20f)]
        [TestCase(26f)]
        public void TurnLimit_AtOrUnderTheCap_IsSpeedOverRadius(float speed)
        {
            RunDrive.Settings drive = Drive();
            float limit = RunDrive.TurnLimit(Vector3.forward * speed, RunDrive.TurnRadiusScale(racer, drive), drive);
            Assert.That(limit, Is.EqualTo(DegreesPerSecond(speed, 25f)).Within(0.001f));
        }

        // A running booster or draft's boost already turns under the cap on its wider radius: the cap leaves it alone.
        [TestCase(1, 0, 32f, 50f)]
        [TestCase(0, 1, 26f, 32.5f)]
        [TestCase(1, 1, 38f, 65f)]
        public void TurnLimit_BoosterOrDraftRunning_KeepsItsWiderRadius(int slingTicks, int draftTicks, float speed, float radius)
        {
            RunDrive.Settings drive = Drive();
            racer.SlingTicks = slingTicks;
            racer.DraftBoostTicks = draftTicks;
            float limit = RunDrive.TurnLimit(Vector3.forward * speed, RunDrive.TurnRadiusScale(racer, drive), drive);
            Assert.That(limit, Is.EqualTo(DegreesPerSecond(speed, radius)).Within(0.001f));
        }

        [Test]
        public void TurnLimit_NoCap_GrowsWithSpeedToTheMaxTurnRate()
        {
            RunDrive.Settings drive = Drive();
            drive.MaxTurnSpeed = 0f;
            Assert.That(RunDrive.TurnLimit(Vector3.forward * 29f, 1f, drive), Is.EqualTo(DegreesPerSecond(29f, 25f)).Within(0.001f));
            Assert.That(RunDrive.TurnLimit(Vector3.forward * 55f, 1f, drive), Is.EqualTo(120f).Within(0.001f));
        }

        // The circuit scene's turn values, and RunnerMotor's cap: run speed 20 times 1.3.
        private static RunDrive.Settings Drive() => new RunDrive.Settings
        {
            RunSpeed = 20f, MaxTurnRate = 120f, MinTurnRadius = 25f, BoostTurnRadiusScale = 2f, MaxTurnSpeed = 26f,
        };
    }
}
