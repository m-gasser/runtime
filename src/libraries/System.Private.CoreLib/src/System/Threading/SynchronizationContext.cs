// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Collections.Generic;

namespace System.Threading
{
    public partial class SynchronizationContext
    {
        private bool _requireWaitNotification;
        private bool _capturedByConfigureAwaitFalse;

        public SynchronizationContext()
        {
        }

        public static SynchronizationContext? Current => Thread.CurrentThread._synchronizationContext;

        protected void SetWaitNotificationRequired() => _requireWaitNotification = true;

        public bool IsWaitNotificationRequired() => _requireWaitNotification;

        /// <summary>
        /// Declares that awaits with <c>ConfigureAwait(false)</c> on a thread where this context is current still continue on this context,
        /// like awaits with <c>ConfigureAwait(true)</c>, instead of on the thread pool or on the thread completing the awaited task.
        /// </summary>
        /// <remarks>
        /// <c>ConfigureAwait(false)</c> says that the code after the await does not need its context, not that it has to leave it.
        /// A context which does not stand for a specific thread with a reason to be left (e.g. a UI thread), but for an execution
        /// model the code has to stay in (e.g. a single-threaded scheduler batching the IO of the code it drives), keeps such
        /// continuations: library code using <c>ConfigureAwait(false)</c> then stays in the model, as code without it does.
        /// Code which really wants to leave the context does so explicitly, e.g. with <see cref="Task.Run(Action)"/>.
        /// </remarks>
        protected void SetCapturedByConfigureAwaitFalse() => _capturedByConfigureAwaitFalse = true;

        /// <summary>Gets whether <see cref="SetCapturedByConfigureAwaitFalse"/> was called on this context.</summary>
        public bool IsCapturedByConfigureAwaitFalse() => _capturedByConfigureAwaitFalse;

        /// <summary>
        /// Whether an await on the current thread continues on its captured context: when it asked to
        /// (<paramref name="continueOnCapturedContext"/>), or when the current context is captured by <c>ConfigureAwait(false)</c> too.
        /// </summary>
        internal static bool ContinueOnCapturedContext(bool continueOnCapturedContext) =>
            continueOnCapturedContext || Thread.CurrentThread._synchronizationContext is { _capturedByConfigureAwaitFalse: true };

        public virtual void Send(SendOrPostCallback d, object? state) => d(state);

        public virtual void Post(SendOrPostCallback d, object? state)
            => ThreadPool.QueueUserWorkItem(static s => s.Key(s.Value), new KeyValuePair<SendOrPostCallback, object?>(d, state), preferLocal: false);

        /// <summary>
        ///     Optional override for subclasses, for responding to notification that operation is starting.
        /// </summary>
        public virtual void OperationStarted()
        {
        }

        /// <summary>
        ///     Optional override for subclasses, for responding to notification that operation has completed.
        /// </summary>
        public virtual void OperationCompleted()
        {
        }

        [CLSCompliant(false)]
        public virtual int Wait(IntPtr[] waitHandles, bool waitAll, int millisecondsTimeout)
        {
            return WaitHelper(waitHandles, waitAll, millisecondsTimeout);
        }

        [CLSCompliant(false)]
        protected static int WaitHelper(IntPtr[] waitHandles, bool waitAll, int millisecondsTimeout)
        {
            ArgumentNullException.ThrowIfNull(waitHandles);

            return WaitHandle.WaitMultipleIgnoringSyncContext(waitHandles, waitAll, millisecondsTimeout);
        }

        public static void SetSynchronizationContext(SynchronizationContext? syncContext) => Thread.CurrentThread._synchronizationContext = syncContext;

        public virtual SynchronizationContext CreateCopy() => new SynchronizationContext();
    }
}
