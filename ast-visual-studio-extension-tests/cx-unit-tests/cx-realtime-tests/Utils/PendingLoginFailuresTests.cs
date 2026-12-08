using ast_visual_studio_extension.CxExtension.CxAssist.Core;
using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace ast_visual_studio_extension_tests.cx_unit_tests.cx_realtime_tests.Utils
{
    public class PendingLoginFailuresTests
    {
        private sealed class InMemoryStore : ITelemetryStore
        {
            private readonly Dictionary<string, string> _values = new Dictionary<string, string>();

            public string Get(string name) => _values.TryGetValue(name, out var value) ? value : null;

            public void Set(string name, string value) => _values[name] = value;
        }

        private static string Iso(DateTime time) => time.ToString("yyyy-MM-ddTHH:mm:ssZ");

        [Fact]
        public void Add_KeepsEntriesAcrossInstances_OldestFirst()
        {
            var store = new InMemoryStore();
            var now = DateTime.UtcNow;
            new PendingLoginFailures(store).Add(Iso(now.AddMinutes(-2)), "first");
            new PendingLoginFailures(store).Add(Iso(now.AddMinutes(-1)), "second");

            var all = new PendingLoginFailures(store).GetAll(now);

            Assert.Equal(new[] { "first", "second" }, all.Select(entry => entry.Value).ToArray());
        }

        [Fact]
        public void Add_KeepsOnlyNewestTen()
        {
            var pending = new PendingLoginFailures(new InMemoryStore());
            var now = DateTime.UtcNow;
            for (int i = 0; i < 12; i++) pending.Add(Iso(now.AddMinutes(-20 + i)), "failure " + i);

            var all = pending.GetAll(now);

            Assert.Equal(10, all.Count);
            Assert.Equal("failure 2", all.First().Value);
            Assert.Equal("failure 11", all.Last().Value);
        }

        [Fact]
        public void GetAll_DropsEntriesOlderThanThirtyDays()
        {
            var pending = new PendingLoginFailures(new InMemoryStore());
            var now = DateTime.UtcNow;
            pending.Add(Iso(now.AddDays(-31)), "too old");
            pending.Add(Iso(now.AddDays(-1)), "recent");

            var all = pending.GetAll(now);

            Assert.Single(all);
            Assert.Equal("recent", all[0].Value);
        }

        [Fact]
        public void RemoveOldest_RemovesTheFirstEntryOnly()
        {
            var pending = new PendingLoginFailures(new InMemoryStore());
            var now = DateTime.UtcNow;
            pending.Add(Iso(now.AddMinutes(-2)), "first");
            pending.Add(Iso(now.AddMinutes(-1)), "second");

            pending.RemoveOldest();

            Assert.Equal("second", pending.GetAll(now).Single().Value);
        }

        [Fact]
        public void Add_FlattensTabsAndLineBreaksInText()
        {
            var pending = new PendingLoginFailures(new InMemoryStore());
            var now = DateTime.UtcNow;
            pending.Add(Iso(now), "a\tb\r\nc");

            Assert.Equal("a b  c", pending.GetAll(now).Single().Value);
        }

        [Fact]
        public void BuildPendingFailureEvent_UsesOriginalAttemptTime()
        {
            var failureEvent = LoginTelemetry.BuildPendingFailureEvent("2026-01-02T03:04:05Z", "Authentication failed. Reason: x, Error Code: 2");

            Assert.Equal("Failure", failureEvent.Status);
            Assert.Equal("authentication", failureEvent.Type);
            Assert.Equal("2026-01-02T03:04:05Z", failureEvent.EventAttributes["loginTimestamp"]);
            Assert.Equal("Authentication failed. Reason: x, Error Code: 2", failureEvent.StatusResult);
        }
    }
}
