using System;
using NUnit.Framework;
using ProtoHarness.ChainRush;
using ProtoHarness.ChainRush.Flow;

namespace ProtoHarness.Tests.EditMode
{
    // Finish keep decision and result HUD message (security phase 2, docs/PROPOSAL_SECURITY_2.md 2-4): pure static
    // helpers extracted from RaceAssembler.KeepFinish and ChainRushHud.FinishMessage so unreachable-in-play branches
    // (below-minimum finish, best saved without ghost) are covered in EditMode without runtime test hooks.
    public sealed class FinishKeepTests
    {
        [Test]
        public void KeepDecision_TestDrive_NeverSubmitsEvenBelowMinimum()
        {
            Assert.That(RaceAssembler.KeepDecision(100, 500, keepRecord: false), Is.EqualTo(RaceAssembler.FinishKeepOutcome.TestDrive));
            Assert.That(RaceAssembler.KeepDecision(1000, 500, keepRecord: false), Is.EqualTo(RaceAssembler.FinishKeepOutcome.TestDrive));
        }

        [Test]
        public void KeepDecision_BelowMinimum_IsRefused_AndAtOrAboveMinimum_Submits()
        {
            Assert.That(RaceAssembler.KeepDecision(499, 500, keepRecord: true), Is.EqualTo(RaceAssembler.FinishKeepOutcome.BelowMinimum));
            Assert.That(RaceAssembler.KeepDecision(500, 500, keepRecord: true), Is.EqualTo(RaceAssembler.FinishKeepOutcome.Submit));
            Assert.That(RaceAssembler.KeepDecision(501, 500, keepRecord: true), Is.EqualTo(RaceAssembler.FinishKeepOutcome.Submit));
        }

        [Test]
        public void KeepDecision_InvalidMinTicks_Throws()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => RaceAssembler.KeepDecision(100, 0, keepRecord: true));
            Assert.Throws<ArgumentOutOfRangeException>(() => RaceAssembler.KeepDecision(100, -5, keepRecord: false));
        }

        [Test]
        public void FinishMessageFor_CoversAllFiveResultCases()
        {
            Assert.That(ChainRushHud.FinishMessageFor(compared: false, isNewBest: true, keepRecord: true, kept: true, ghostKept: true),
                Is.EqualTo("결승선 도착. 다음 기록에 도전하세요."));
            Assert.That(ChainRushHud.FinishMessageFor(compared: true, isNewBest: false, keepRecord: true, kept: false, ghostKept: false),
                Is.EqualTo("결승선 도착. 다음 기록에 도전하세요."));
            Assert.That(ChainRushHud.FinishMessageFor(compared: true, isNewBest: true, keepRecord: false, kept: false, ghostKept: false),
                Is.EqualTo("새 기록! (저장하지 않음)"));
            Assert.That(ChainRushHud.FinishMessageFor(compared: true, isNewBest: true, keepRecord: true, kept: false, ghostKept: false),
                Is.EqualTo("새 기록이지만 저장하지 않았습니다 (기록 검사 실패)."));
            Assert.That(ChainRushHud.FinishMessageFor(compared: true, isNewBest: true, keepRecord: true, kept: true, ghostKept: true),
                Is.EqualTo("새 기록! 고스트로 저장했습니다."));
            Assert.That(ChainRushHud.FinishMessageFor(compared: true, isNewBest: true, keepRecord: true, kept: true, ghostKept: false),
                Is.EqualTo("새 기록! (고스트는 저장하지 못했습니다)"));
        }
    }
}
