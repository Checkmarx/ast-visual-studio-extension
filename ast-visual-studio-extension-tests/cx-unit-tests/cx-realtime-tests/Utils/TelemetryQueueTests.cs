using ast_visual_studio_extension.CxExtension.CxAssist.Core;
using System.Collections.Generic;
using System.Threading.Tasks;
using Xunit;

namespace ast_visual_studio_extension_tests.cx_unit_tests.cx_realtime_tests.Utils
{
    public class TelemetryQueueTests
    {
        [Fact]
        public async Task Enqueue_RunsJobsInTheOrderTheyWereQueued_EvenWhenAnEarlierJobIsSlower()
        {
            var order = new List<string>();
            var gate = new TaskCompletionSource<bool>();

            Task<bool> login = TelemetryService.Enqueue(async () =>
            {
                await gate.Task;
                lock (order) order.Add("login");
                return true;
            });
            Task<bool> scan = TelemetryService.Enqueue(() =>
            {
                lock (order) order.Add("scan");
                return Task.FromResult(true);
            });

            await Task.Delay(50);
            lock (order) Assert.Empty(order);

            gate.SetResult(true);
            await Task.WhenAll(login, scan);

            Assert.Equal(new[] { "login", "scan" }, order);
        }

        [Fact]
        public async Task Enqueue_AFailingJobDoesNotBlockLaterJobs()
        {
            Task<bool> failing = TelemetryService.Enqueue(() => Task.FromResult(false));
            Task<bool> next = TelemetryService.Enqueue(() => Task.FromResult(true));

            Assert.False(await failing);
            Assert.True(await next);
        }

        [Fact]
        public async Task SendAsync_NullEvent_ReturnsFalse()
        {
            Assert.False(await TelemetryService.SendAsync(null));
        }
    }
}
