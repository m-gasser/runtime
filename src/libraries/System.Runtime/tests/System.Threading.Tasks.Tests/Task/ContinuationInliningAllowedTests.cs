// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Runtime.CompilerServices;
using Xunit;

namespace System.Threading.Tasks.Tests
{
    public class ContinuationInliningAllowedTests
    {
        [Fact]
        public void IsContinuationInliningAllowed_DefaultsToFalse()
        {
            Assert.False(new SynchronizationContext().IsContinuationInliningAllowed());
            Assert.False(new PumpSynchronizationContext().IsContinuationInliningAllowed());
            Assert.True(new PumpSynchronizationContext(c => c.AllowContinuationInlining()).IsContinuationInliningAllowed());
        }

        // Library code (ConfigureAwait(false) everywhere) awaiting a task the pump completes on its own thread.
        // Today the continuation is queued to the thread pool and runs concurrently with the pump; with inlining allowed it stays on the pump.
        [ConditionalTheory(typeof(PlatformDetection), nameof(PlatformDetection.IsThreadingSupported))]
        [InlineData(false)]
        [InlineData(true)]
        public void ConfigureAwaitFalse_CompletedOnPump_Classic(bool allowInlining)
        {
            var pump = new PumpSynchronizationContext(c => { if (allowInlining) c.AllowContinuationInlining(); });
            Assert.Equal(allowInlining, pump.Run(() => ClassicLibraryAsync(pump)));

            [RuntimeAsyncMethodGeneration(false)]
            static async Task<bool> ClassicLibraryAsync(PumpSynchronizationContext pump)
            {
                await pump.CompleteOnPumpAsync().ConfigureAwait(false);
                return pump.IsCurrentThread;
            }
        }

        [ConditionalTheory(typeof(PlatformDetection), nameof(PlatformDetection.IsThreadingSupported))]
        [InlineData(false)]
        [InlineData(true)]
        public void ConfigureAwaitFalse_CompletedOnPump_RuntimeAsync(bool allowInlining)
        {
            var pump = new PumpSynchronizationContext(c => { if (allowInlining) c.AllowContinuationInlining(); });
            Assert.Equal(allowInlining, pump.Run(() => RuntimeAsyncLibraryAsync(pump)));

            [RuntimeAsyncMethodGeneration(true)]
            static async Task<bool> RuntimeAsyncLibraryAsync(PumpSynchronizationContext pump)
            {
                await pump.CompleteOnPumpAsync().ConfigureAwait(false);
                return pump.IsCurrentThread;
            }
        }

        // The limit of this hook: a task completed on another thread (an IO thread) still continues there.
        [ConditionalFact(typeof(PlatformDetection), nameof(PlatformDetection.IsThreadingSupported))]
        public void ConfigureAwaitFalse_CompletedOnIoThread_StillLeavesThePump()
        {
            var pump = new PumpSynchronizationContext(c => c.AllowContinuationInlining());
            Assert.False(pump.Run(async () =>
            {
                await Task.Delay(1).ConfigureAwait(false);
                return pump.IsCurrentThread;
            }));
        }
    }
}
