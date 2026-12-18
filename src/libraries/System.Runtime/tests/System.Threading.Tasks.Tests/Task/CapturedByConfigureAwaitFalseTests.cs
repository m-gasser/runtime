// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Runtime.CompilerServices;
using System.Threading.Tasks.Sources;
using Xunit;

namespace System.Threading.Tasks.Tests
{
    public class CapturedByConfigureAwaitFalseTests
    {
        [Fact]
        public void IsCapturedByConfigureAwaitFalse_DefaultsToFalse()
        {
            Assert.False(new SynchronizationContext().IsCapturedByConfigureAwaitFalse());
            Assert.False(new PumpSynchronizationContext().IsCapturedByConfigureAwaitFalse());
            Assert.True(new PumpSynchronizationContext(c => c.KeepConfigureAwaitFalseContinuations()).IsCapturedByConfigureAwaitFalse());
        }

        public static TheoryData<bool, bool> KeepAndOnIoThread => new() { { false, false }, { false, true }, { true, false }, { true, true } };

        // Library code (ConfigureAwait(false) everywhere) awaiting a task completed by the pump itself, or on an IO thread.
        // Today the continuation runs on the thread pool in both cases, concurrently with the pump; a context keeping them stays on the pump.
        [ConditionalTheory(typeof(PlatformDetection), nameof(PlatformDetection.IsThreadingSupported))]
        [MemberData(nameof(KeepAndOnIoThread))]
        public void ConfigureAwaitFalse_Task_Classic(bool keep, bool onIoThread)
        {
            var pump = new PumpSynchronizationContext(c => { if (keep) c.KeepConfigureAwaitFalseContinuations(); });
            Assert.Equal(keep, pump.Run(() => ClassicLibraryAsync(pump, onIoThread)));

            [RuntimeAsyncMethodGeneration(false)]
            static async Task<bool> ClassicLibraryAsync(PumpSynchronizationContext pump, bool onIoThread)
            {
                await (onIoThread ? Task.Delay(1) : pump.CompleteOnPumpAsync()).ConfigureAwait(false);
                return pump.IsCurrentThread;
            }
        }

        [ConditionalTheory(typeof(PlatformDetection), nameof(PlatformDetection.IsThreadingSupported))]
        [MemberData(nameof(KeepAndOnIoThread))]
        public void ConfigureAwaitFalse_Task_RuntimeAsync(bool keep, bool onIoThread)
        {
            var pump = new PumpSynchronizationContext(c => { if (keep) c.KeepConfigureAwaitFalseContinuations(); });
            Assert.Equal(keep, pump.Run(() => RuntimeAsyncLibraryAsync(pump, onIoThread)));

            [RuntimeAsyncMethodGeneration(true)]
            static async Task<bool> RuntimeAsyncLibraryAsync(PumpSynchronizationContext pump, bool onIoThread)
            {
                await (onIoThread ? Task.Delay(1) : pump.CompleteOnPumpAsync()).ConfigureAwait(false);
                return pump.IsCurrentThread;
            }
        }

        // A value task over an IValueTaskSource completed on another thread: the source is asked to use the scheduling context.
        [ConditionalTheory(typeof(PlatformDetection), nameof(PlatformDetection.IsThreadingSupported))]
        [InlineData(false)]
        [InlineData(true)]
        public void ConfigureAwaitFalse_ValueTaskSource_Classic(bool keep)
        {
            var pump = new PumpSynchronizationContext(c => { if (keep) c.KeepConfigureAwaitFalseContinuations(); });
            Assert.Equal(keep, pump.Run(() => ClassicLibraryAsync(pump)));

            [RuntimeAsyncMethodGeneration(false)]
            static async Task<bool> ClassicLibraryAsync(PumpSynchronizationContext pump)
            {
                var source = new ManualResetSource();
                ThreadPool.QueueUserWorkItem(static s => { Thread.Sleep(1); s.Core.SetResult(1); }, source, preferLocal: false);
                await new ValueTask<int>(source, source.Core.Version).ConfigureAwait(false);
                return pump.IsCurrentThread;
            }
        }

        // Code which wants to leave the context does so explicitly.
        [ConditionalFact(typeof(PlatformDetection), nameof(PlatformDetection.IsThreadingSupported))]
        public void TaskRun_StillLeavesThePump()
        {
            var pump = new PumpSynchronizationContext(c => c.KeepConfigureAwaitFalseContinuations());
            Assert.False(pump.Run(() => Task.Run(async () =>
            {
                await Task.Delay(1).ConfigureAwait(false);
                return pump.IsCurrentThread;
            })));
        }

        private sealed class ManualResetSource : IValueTaskSource<int>
        {
            public ManualResetValueTaskSourceCore<int> Core;
            public int GetResult(short token) => Core.GetResult(token);
            public ValueTaskSourceStatus GetStatus(short token) => Core.GetStatus(token);
            public void OnCompleted(Action<object?> continuation, object? state, short token, ValueTaskSourceOnCompletedFlags flags) =>
                Core.OnCompleted(continuation, state, token, flags);
        }
    }
}
