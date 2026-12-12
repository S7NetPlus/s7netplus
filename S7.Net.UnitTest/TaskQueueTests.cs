using Microsoft.VisualStudio.TestTools.UnitTesting;
using S7.Net.Internal;
using System;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;

namespace S7.Net.UnitTest
{
    [TestClass]
    public class TaskQueueTests
    {
        [TestMethod, Timeout(10000)]
        public async Task Enqueue_ActionsThatFailRightAway_RunInOrderWithoutNesting()
        {
            var queue = new TaskQueue();
            var release = new TaskCompletionSource<bool>();
            var blocking = queue.Enqueue(async () =>
            {
                await release.Task;
                return 0;
            });

            // Like requests that fail at once because the request ahead of them closed the connection.
            const int count = 100;
            var stackDepths = new int[count];
            var order = new ConcurrentQueue<int>();
            var failing = Enumerable.Range(0, count).Select(i => queue.Enqueue<int>(() =>
            {
                stackDepths[i] = new StackTrace().FrameCount;
                order.Enqueue(i);
                throw new InvalidOperationException();
            })).ToArray();

            Assert.AreEqual(0, order.Count, "An action ran before the action ahead of it completed.");

            release.SetResult(true);
            await blocking;
            foreach (var task in failing)
            {
                await Assert.ThrowsExceptionAsync<InvalidOperationException>(() => task);
            }

            CollectionAssert.AreEqual(Enumerable.Range(0, count).ToArray(), order.ToArray());
            // The stack must not grow from one action to the next: nested on one stack, enough of them overflow the
            // stack on .NET Framework.
            Assert.IsTrue(stackDepths.Max() - stackDepths[0] < 50,
                $"The stack grew from {stackDepths[0]} to {stackDepths.Max()} frames.");
        }

        [TestMethod, Timeout(10000)]
        public async Task Enqueue_ActionAheadCompletes_NextActionStartsOnTheCompletingThread()
        {
            var queue = new TaskQueue();
            var release = new TaskCompletionSource<int>();
            var first = queue.Enqueue(() => release.Task);
            var secondStarted = false;
            var second = queue.Enqueue(() =>
            {
                secondStarted = true;
                return Task.FromResult(0);
            });

            // Like a response that arrives on an I/O thread: the next request must start right there, and not wait
            // for a thread-pool thread, which may take long to come when the pool is busy.
            release.SetResult(0);

            Assert.IsTrue(secondStarted, "The next action did not start on the thread that completed the action ahead of it.");
            await Task.WhenAll(first, second);
        }
    }
}
