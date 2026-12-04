using System;
using NUnit.Framework;
using ProtoHarness.ChainRush;
using UnityEngine;

namespace ProtoHarness.Tests.EditMode
{
    public sealed class RacerStateTests
    {
        private RacerState racer;

        [SetUp]
        public void SetUp()
        {
            racer = new RacerState();
        }

        [Test]
        public void Constructor_Created_StartsWithNoGrapples()
        {
            Assert.That(racer.Grapples, Is.Zero);
        }

        [Test]
        public void AddGrapple_Called_IncrementsCount()
        {
            racer.AddGrapple();
            racer.AddGrapple();
            Assert.That(racer.Grapples, Is.EqualTo(2));
        }

        [Test]
        public void Reset_AfterPlay_RestoresStartState()
        {
            racer.AddGrapple();
            racer.Reset();
            Assert.That(racer.Grapples, Is.Zero);
        }

        [Test]
        public void Constructor_Created_StartsAtRestWithoutAnchor()
        {
            Assert.That(racer.Velocity, Is.EqualTo(Vector3.zero));
            Assert.That(racer.Steer, Is.Zero);
            Assert.That(racer.Heading, Is.Zero);
            Assert.That(racer.TurnRate, Is.Zero);
            Assert.That(racer.JumpQueued, Is.False);
            Assert.That(racer.CoyoteTime, Is.Zero);
            Assert.That(racer.HasAnchor, Is.False);
            Assert.That(racer.AnchorIndex, Is.EqualTo(RacerState.NoAnchor));
            Assert.That(racer.MissUntilTick, Is.Zero);
        }

        [Test]
        public void Velocity_WrittenByRef_IsSeenThroughProperty()
        {
            ref Vector3 velocity = ref racer.Velocity;
            velocity.y = 4f;
            Assert.That(racer.Velocity.y, Is.EqualTo(4f));
        }

        [Test]
        public void AttachThenDetach_TracksAnchorAndRope()
        {
            racer.Attach(2, 7.5f);
            Assert.That(racer.HasAnchor, Is.True);
            Assert.That(racer.AnchorIndex, Is.EqualTo(2));
            Assert.That(racer.RopeLength, Is.EqualTo(7.5f));
            racer.Detach();
            Assert.That(racer.HasAnchor, Is.False);
            Assert.That(racer.AnchorIndex, Is.EqualTo(RacerState.NoAnchor));
        }

        [Test]
        public void Attach_InvalidArguments_Throw()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => racer.Attach(-1, 5f));
            Assert.Throws<ArgumentOutOfRangeException>(() => racer.Attach(0, 0f));
            Assert.Throws<ArgumentOutOfRangeException>(() => racer.Attach(0, float.NaN));
            Assert.That(racer.HasAnchor, Is.False);
        }

        [Test]
        public void MarkMissThenClear_TracksDeadline()
        {
            racer.MarkMiss(40);
            Assert.That(racer.MissUntilTick, Is.EqualTo(40));
            racer.ClearMiss();
            Assert.That(racer.MissUntilTick, Is.Zero);
            Assert.Throws<ArgumentOutOfRangeException>(() => racer.MarkMiss(-1));
        }

        [Test]
        public void Reset_AfterMotion_ClearsMotionAndAnchor()
        {
            racer.Velocity = new Vector3(1f, 2f, 3f);
            racer.Steer = -1f;
            racer.Heading = -35f;
            racer.TurnRate = -120f;
            racer.JumpQueued = true;
            racer.CoyoteTime = 0.1f;
            racer.Attach(1, 6f);
            racer.MarkMiss(30);
            racer.Reset();
            Assert.That(racer.Velocity, Is.EqualTo(Vector3.zero));
            Assert.That(racer.Steer, Is.Zero);
            Assert.That(racer.Heading, Is.Zero);
            Assert.That(racer.TurnRate, Is.Zero);
            Assert.That(racer.JumpQueued, Is.False);
            Assert.That(racer.CoyoteTime, Is.Zero);
            Assert.That(racer.HasAnchor, Is.False);
            Assert.That(racer.RopeLength, Is.Zero);
            Assert.That(racer.MissUntilTick, Is.Zero);
        }

        [Test]
        public void AddGauge_PastMax_ClampsAtTwoSlots()
        {
            racer.AddGauge(1.5f);
            racer.AddGauge(1.5f);
            Assert.That(racer.Gauge, Is.EqualTo(RacerState.MaxGauge));
        }

        [TestCase(-0.1f)]
        [TestCase(float.NaN)]
        [TestCase(float.PositiveInfinity)]
        public void AddGauge_InvalidAmount_Throws(float slots)
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => racer.AddGauge(slots));
        }

        [Test]
        public void TrySpendGaugeSlot_PartialSlot_SpendsNothing()
        {
            racer.AddGauge(0.9f);
            Assert.That(racer.TrySpendGaugeSlot(), Is.False);
            Assert.That(racer.Gauge, Is.EqualTo(0.9f));
            racer.AddGauge(0.3f);
            Assert.That(racer.TrySpendGaugeSlot(), Is.True);
            Assert.That(racer.Gauge, Is.EqualTo(0.2f).Within(1e-5f));
        }

        [Test]
        public void EmpowerGrapple_DetachedOrAfterDetach_IsRefusedOrCleared()
        {
            Assert.Throws<InvalidOperationException>(() => racer.EmpowerGrapple());
            racer.Attach(0, 8f);
            racer.EmpowerGrapple();
            Assert.That(racer.GrappleEmpowered, Is.True);
            racer.Detach();
            Assert.That(racer.GrappleEmpowered, Is.False);
        }

        [Test]
        public void AirGrapple_AttachThenDetach_StaysUsedUntilClearedOrReset()
        {
            Assert.That(racer.AirGrappleUsed, Is.False);
            racer.Attach(0, 8f);
            racer.Detach();
            Assert.That(racer.AirGrappleUsed, Is.True);
            racer.ClearAirGrapple();
            Assert.That(racer.AirGrappleUsed, Is.False);
            racer.Attach(0, 8f);
            racer.Reset();
            Assert.That(racer.AirGrappleUsed, Is.False);
        }

        [Test]
        public void Reset_AfterChainUse_ClearsGaugeSlingAndEmpower()
        {
            racer.AddGauge(2f);
            racer.SlingTicks = 30;
            racer.Attach(0, 8f);
            racer.EmpowerGrapple();
            racer.Reset();
            Assert.That(racer.Gauge, Is.Zero);
            Assert.That(racer.SlingTicks, Is.Zero);
            Assert.That(racer.GrappleEmpowered, Is.False);
        }
    }
}
