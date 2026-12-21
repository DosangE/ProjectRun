using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace ProtoHarness.Tests.PlayMode
{
    // TearDown log check: LogAssert.NoUnexpectedReceived, except for two com.unity.ai.assistant warnings.
    // After a domain reload, the account API can take more than 30 s to become accessible (AccountApiWarning,
    // docs/DECISIONS.md 2026-11-18 "main v0.7", 1st gate run). Token refresh can also time out after 30 s
    // (TokenRefreshWarning, docs/DECISIONS.md 2026-12-10 "서킷 제작기 2-C 후속").
    // LogAssert matches expectations in order, so replay only these exact warnings from the current test
    // in the order they arrived. Every other log is checked as before.
    internal static class TestLogs
    {
        internal const string AccountApiWarning =
            "Account API did not become accessible within 30 seconds. This may be due to network issues or editor focus.";

        internal const string TokenRefreshWarning = "Token refresh timed out after 30 seconds.";

        private static string warnedTestId;
        private static readonly List<string> warnings = new List<string>();

        public static void AssertNoUnexpected()
        {
            Listen();
            if (warnings.Count > 0 && warnedTestId == TestContext.CurrentContext.Test.ID)
            {
                foreach (string warning in warnings)
                    LogAssert.Expect(LogType.Warning, warning);
            }
            warnings.Clear();
            warnedTestId = null;
            LogAssert.NoUnexpectedReceived();
        }

        // Play entry runs this after the domain reload and before the first test, so both warnings are seen
        // even in a test that has not called AssertNoUnexpected yet.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Listen()
        {
            Application.logMessageReceived -= Record;
            Application.logMessageReceived += Record;
        }

        private static void Record(string message, string stackTrace, LogType type)
        {
            if (type != LogType.Warning || (message != AccountApiWarning && message != TokenRefreshWarning)) return;
            string id = TestContext.CurrentContext.Test.ID;
            if (id != warnedTestId) warnings.Clear();
            warnedTestId = id;
            warnings.Add(message);
        }
    }
}
