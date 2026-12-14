using System;
using System.Threading;
using System.Threading.Tasks;

namespace S7.Net.Internal
{
    internal class TaskQueue
    {
        private static readonly object Sentinel = new object();

        // True while this thread completes an action, which can run the next action inline.
        [ThreadStatic]
        private static bool completingInline;

        private Task prev = Task.FromResult(Sentinel);

        public async Task<T> Enqueue<T>(Func<Task<T>> action)
        {
            var tcs = new TaskCompletionSource<object>();
            await Interlocked.Exchange(ref prev, tcs.Task).ConfigureAwait(false);

            try
            {
                return await action.Invoke().ConfigureAwait(false);
            }
            finally
            {
                Complete(tcs);
            }
        }

        /// <summary>
        /// Completes <paramref name="tcs"/>, which lets the next action run.
        /// </summary>
        /// <remarks>
        /// Completing inline runs the next action on this thread, so it does not have to wait for a thread-pool
        /// thread, which may take long to come when the pool is busy. But if this thread is already completing an
        /// action, the action that just ended ran inline in that completion, and completing it inline as well would
        /// nest the next action on this stack. When many queued actions fail right away, for example after the
        /// connection was closed, they would nest until the stack overflows on .NET Framework, which unlike .NET Core
        /// does not check the stack before it runs a continuation inline. Such an action is completed on the thread
        /// pool instead.
        /// </remarks>
        private static void Complete(TaskCompletionSource<object> tcs)
        {
            if (completingInline)
            {
                _ = Task.Run(() => tcs.SetResult(Sentinel));
                return;
            }

            completingInline = true;
            try
            {
                tcs.SetResult(Sentinel);
            }
            finally
            {
                completingInline = false;
            }
        }
    }
}