using AsyncKeyedLock;
using AsyncUtilities;
using BenchmarkDotNet.Attributes;
using KeyedSemaphores;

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
            Workload = new(Setting, GuidReversals);
            _stripedLocker = new StripedAsyncKeyedLocker<string>(Setting.NumberOfLocks, 1);
        }

        [Benchmark(Baseline = true, Description = "StripedAsyncKeyedLocker")]
        public Task StripedAsyncKeyedLock() => Workload.Run(key => _stripedLocker.LockAsync(key));

        [GlobalSetup(Target = nameof(KeyedSemaphores))]
        public void SetupKeyedSemaphores()
        {
            Workload = new(Setting, GuidReversals);
            _semaphores = new(Setting.NumberOfLocks);
        }

        [Benchmark(Description = "KeyedSemaphoresCollection from Keyed Semaphores")]
        public Task KeyedSemaphores() => Workload.Run(key => _semaphores.LockAsync(key));

        [GlobalSetup(Target = nameof(StripedAsyncLock))]
        public void SetupStripedAsyncLock()
        {
            Workload = new(Setting, GuidReversals);
            _stripedAsyncLock = new(Setting.NumberOfLocks);
        }

        [Benchmark(Description = "StripedAsyncLock from AsyncUtilities")]
        public Task StripedAsyncLock() => Workload.Run(key => _stripedAsyncLock.LockAsync(key));

        [GlobalCleanup]
        public void Cleanup() => _stripedLocker?.Dispose();
    }
}
