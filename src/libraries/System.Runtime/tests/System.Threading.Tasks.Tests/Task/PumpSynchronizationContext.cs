// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Collections.Concurrent;

namespace System.Threading.Tasks.Tests
{
    /// <summary>
    /// A single-threaded pump, the shape of a batching scheduler: the code it runs, and the IO results it hands out, run on its thread.
    /// </summary>
    internal sealed class PumpSynchronizationContext : SynchronizationContext
    {
        private readonly BlockingCollection<(SendOrPostCallback Callback, object? State)> _queue = new();

        public PumpSynchronizationContext(Action<PumpSynchronizationContext>? configure = null) => configure?.Invoke(this);

        public int ThreadId { get; private set; }

        public bool IsCurrentThread => Environment.CurrentManagedThreadId == ThreadId;

        public override void Post(SendOrPostCallback d, object? state) => _queue.Add((d, state));

        /// <summary>A task the pump completes on its thread, like a batcher handing out a result.</summary>
        public Task<int> CompleteOnPumpAsync()
        {
            var tcs = new TaskCompletionSource<int>();
            Post(static s => ((TaskCompletionSource<int>)s!).SetResult(1), tcs);
            return tcs.Task;
        }

        /// <summary>Runs <paramref name="root"/> on a new thread with this context current, pumping until it completed.</summary>
        public T Run<T>(Func<Task<T>> root)
        {
            T result = default!;
            Exception? exception = null;
            var thread = new Thread(() =>
            {
                ThreadId = Environment.CurrentManagedThreadId;
                SetSynchronizationContext(this);
                try
                {
                    Task<T> task = root();
                    task.ContinueWith(_ => _queue.CompleteAdding(), TaskScheduler.Default);
                    foreach ((SendOrPostCallback callback, object? state) in _queue.GetConsumingEnumerable())
                    {
                        callback(state);
                    }

                    result = task.GetAwaiter().GetResult();
                }
                catch (Exception e)
                {
                    exception = e;
                }
            });
            thread.Start();
            thread.Join();
            if (exception is not null)
            {
                throw exception;
            }

            return result;
        }

        public void KeepConfigureAwaitFalseContinuations() => SetCapturedByConfigureAwaitFalse();
    }
}
