using AsyncKeyedLock;
using AsyncUtilities;
using BenchmarkDotNet.Attributes;
using KeyedSemaphores;
using System.Runtime.CompilerServices;

namespace AsyncKeyedLockBenchmarks
{
    public class StripingBenchmarks : Benchmarks
    {
        private StripedAsyncKeyedLocker<string> _stripedLocker = null!;
        private KeyedSemaphoresCollection<string> _semaphores = null!;
        private StripedAsyncLock<string> _stripedAsyncLock = null!;

        [GlobalSetup(Target = nameof(StripedAsyncKeyedLock))]
        public void SetupStripedAsyncKeyedLock()
        {
            Workload = new(Setting, GuidReversals, RunStripedWorker);
            _stripedLocker = new StripedAsyncKeyedLocker<string>(Setting.NumberOfLocks, 1);
        }

        [Benchmark(Baseline = true, Description = "StripedAsyncKeyedLocker")]
        public ValueTask StripedAsyncKeyedLock() => Workload.Run();

        [AsyncMethodBuilder(typeof(PoolingAsyncValueTaskMethodBuilder))]
        private async ValueTask RunStripedWorker(string[] keys, Task start)
        {
            for (int i = 0; i < keys.Length; i++)
            {
                var key = Workload.GetKey(keys[i]);
                using var releaser = await _stripedLocker.LockAsync(key).ConfigureAwait(false);
                if (i == 0)
                {
                    await start.ConfigureAwait(false);
                }
                Workload.Operation();
            }
        }

        [GlobalSetup(Target = nameof(KeyedSemaphores))]
        public void SetupKeyedSemaphores()
        {
            Workload = new(Setting, GuidReversals, RunKeyedSemaphoresWorker);
            _semaphores = new(Setting.NumberOfLocks);
        }

        [Benchmark(Description = "KeyedSemaphoresCollection from Keyed Semaphores")]
        public ValueTask KeyedSemaphores() => Workload.Run();

        [AsyncMethodBuilder(typeof(PoolingAsyncValueTaskMethodBuilder))]
        private async ValueTask RunKeyedSemaphoresWorker(string[] keys, Task start)
        {
            for (int i = 0; i < keys.Length; i++)
            {
                var key = Workload.GetKey(keys[i]);
                using var releaser = await _semaphores.LockAsync(key).ConfigureAwait(false);
                if (i == 0)
                {
                    await start.ConfigureAwait(false);
                }
                Workload.Operation();
            }
        }

        [GlobalSetup(Target = nameof(StripedAsyncLock))]
        public void SetupStripedAsyncLock()
        {
            Workload = new(Setting, GuidReversals, RunStripedAsyncLockWorker);
            _stripedAsyncLock = new(Setting.NumberOfLocks);
        }

        [Benchmark(Description = "StripedAsyncLock from AsyncUtilities")]
        public ValueTask StripedAsyncLock() => Workload.Run();

        [AsyncMethodBuilder(typeof(PoolingAsyncValueTaskMethodBuilder))]
        private async ValueTask RunStripedAsyncLockWorker(string[] keys, Task start)
        {
            for (int i = 0; i < keys.Length; i++)
            {
                var key = Workload.GetKey(keys[i]);
                using var releaser = await _stripedAsyncLock.LockAsync(key).ConfigureAwait(false);
                if (i == 0)
                {
                    await start.ConfigureAwait(false);
                }
                Workload.Operation();
            }
        }

        [GlobalCleanup]
        public void Cleanup() => _stripedLocker?.Dispose();
    }
}
