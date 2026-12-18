// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Collections.Generic;

namespace System.Threading
{
    public partial class SynchronizationContext
    {
        private bool _requireWaitNotification;
        private bool _allowContinuationInlining;

        public SynchronizationContext()
        {
        }

        public static SynchronizationContext? Current => Thread.CurrentThread._synchronizationContext;

        protected void SetWaitNotificationRequired() => _requireWaitNotification = true;

        public bool IsWaitNotificationRequired() => _requireWaitNotification;

        /// <summary>
        /// Declares that continuations which do not need a context (awaits with <c>ConfigureAwait(false)</c>) may run inline on a thread
        /// where this context is current, as they do on a thread without context, instead of being queued to the thread pool.
        /// </summary>
        /// <remarks>
        /// Meant for contexts which are not bound to a UI thread, e.g. a single-threaded scheduler running code it drives on its own
        /// thread: queuing such a continuation to the thread pool makes it run concurrently with the code of the context.
        /// </remarks>
        protected void SetContinuationInliningAllowed() => _allowContinuationInlining = true;

        /// <summary>Gets whether <see cref="SetContinuationInliningAllowed"/> was called on this context.</summary>
        public bool IsContinuationInliningAllowed() => _allowContinuationInlining;

        /// <summary>
        /// Whether a continuation which does not need a context may run inline on a thread where <paramref name="context"/> is current:
        /// true without context, for the base <see cref="SynchronizationContext"/> type, and for contexts which allowed it.
        /// </summary>
        internal static bool AllowsContextFreeInlining(SynchronizationContext? context) =>
            context is null || context._allowContinuationInlining || context.GetType() == typeof(SynchronizationContext);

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
