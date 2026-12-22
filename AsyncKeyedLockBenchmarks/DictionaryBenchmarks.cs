using AsyncKeyedLock;
using BenchmarkDotNet.Attributes;
using Dao.IndividualLock;
using KeyedSemaphores;
using NeoSmart.Synchronization;
using Stl.Locking;
using System.Collections;

namespace AsyncKeyedLockBenchmarks
{
    public class DictionaryBenchmarks : Benchmarks
    {
        [Params(false, true)] public bool NewStringPerLock { get; set; }

        private AsyncKeyedLocker<string> _locker = null!;
        private SixLabors.ImageSharp.Web.Synchronization.AsyncKeyLock<string> _imageSharp = null!;
        private AsyncKeyLock.AsyncLock<string> _asyncKeyLock = null!;
        private KeyedSemaphoresDictionary<string> _semaphoreDictionary = null!;
        private AsyncDuplicateLock _duplicateLock = null!;
        private TheodorZoulias _theodorZoulias = null!;
        private IndividualLocks<string> _individualLocks = null!;
        private AsyncLockSet<string> _lockSet = null!;

        [GlobalSetup(Target = nameof(AsyncKeyedLock))]
        public void SetupAsyncKeyedLock()
        {
            Workload = new(Setting, GuidReversals, NewStringPerLock);
            _locker = new AsyncKeyedLocker<string>(o =>
            {
                o.PoolSize = Setting.NumberOfLocks;
                o.PoolInitialFill = Math.Min(Environment.ProcessorCount * 2, o.PoolSize);
            }, Environment.ProcessorCount, HashHelpers.GetPrime(Setting.NumberOfLocks), EqualityComparer<string>.Default);
        }

        [Benchmark(Baseline = true, Description = "AsyncKeyedLocker with pooling")]
        public Task AsyncKeyedLock() => Workload.Run(key => _locker.LockAsync(key));

        [GlobalSetup(Target = nameof(AsyncKeyedLockNoPooling))]
        public void SetupAsyncKeyedLockNoPooling()
        {
            Workload = new(Setting, GuidReversals, NewStringPerLock);
            _locker = new AsyncKeyedLocker<string>(o => o.PoolSize = 0,
                Environment.ProcessorCount, HashHelpers.GetPrime(Setting.NumberOfLocks), EqualityComparer<string>.Default);
        }

        [Benchmark(Description = "AsyncKeyedLocker without pooling")]
        public Task AsyncKeyedLockNoPooling() => Workload.Run(key => _locker.LockAsync(key));

        [GlobalSetup(Target = nameof(AsyncDuplicateLock))]
        public void SetupAsyncDuplicateLock()
        {
            Workload = new(Setting, GuidReversals, NewStringPerLock);
            _duplicateLock = new();
        }

        [Benchmark(Description = "AsyncDuplicateLock, Stephen Cleary's SO solution")]
        public Task AsyncDuplicateLock() => Workload.Run(key => AsValueTask(_duplicateLock.LockAsync(key)));

        [GlobalSetup(Target = nameof(TheodorZoulias))]
        public void SetupTheodorZoulias()
        {
            Workload = new(Setting, GuidReversals, NewStringPerLock);
            _theodorZoulias = new();
        }

        [Benchmark(Description = "AsyncDuplicateLock, Theodor Zoulias' SO solution")]
        public Task TheodorZoulias() => Workload.Run(key => _theodorZoulias.LockAsync(key));

        [GlobalSetup(Target = nameof(AsyncKeyLock))]
        public void SetupAsyncKeyLock()
        {
            Workload = new(Setting, GuidReversals, NewStringPerLock);
            _asyncKeyLock = new(Setting.NumberOfLocks);
        }

        [Benchmark(Description = "AsyncKeyLock by usercode")]
        public Task AsyncKeyLock() => Workload.Run(key => AsValueTask(_asyncKeyLock.WriterLockAsync(key)));

        [GlobalSetup(Target = nameof(AsyncKeyLockFromImageSharpWeb))]
        public void SetupAsyncKeyLockFromImageSharpWeb()
        {
            Workload = new(Setting, GuidReversals, NewStringPerLock);
            _imageSharp = new(Setting.NumberOfLocks);
        }

        [Benchmark(Description = "AsyncKeyLock from ImageSharp.Web")]
        public Task AsyncKeyLockFromImageSharpWeb() => Workload.Run(key => AsValueTask(_imageSharp.LockAsync(key)));

        [GlobalSetup(Target = nameof(DaoIndividualLock))]
        public void SetupDaoIndividualLock()
        {
            Workload = new(Setting, GuidReversals, NewStringPerLock);
            _individualLocks = new();
        }

        [Benchmark(Description = "Dao.IndividualLock")]
        public Task DaoIndividualLock() => Workload.Run(key => AsValueTask(_individualLocks.LockAsync(key)));

        [GlobalSetup(Target = nameof(KeyedSemaphoresDictionary))]
        public void SetupKeyedSemaphoresDictionary()
        {
            Workload = new(Setting, GuidReversals, NewStringPerLock);
            _semaphoreDictionary = new(Environment.ProcessorCount, HashHelpers.GetPrime(Setting.NumberOfLocks),
                EqualityComparer<string>.Default, TimeSpan.Zero);
        }

        [Benchmark(Description = "KeyedSemaphoresDictionary from Keyed Semaphores")]
        public Task KeyedSemaphoresDictionary() => Workload.Run(key => _semaphoreDictionary.LockAsync(key));

        [GlobalSetup(Target = nameof(NeoSmart))]
        public void SetupNeoSmart()
        {
            Workload = new(Setting, GuidReversals, NewStringPerLock);
        }

        [Benchmark(Description = "NeoSmart.Synchronization")]
        public Task NeoSmart() => Workload.Run(key => AsValueTask(ScopedMutex.CreateAsync(key)));

        [GlobalSetup(Target = nameof(StlFusionAsyncLockSet))]
        public void SetupStlFusionAsyncLockSet()
        {
            Workload = new(Setting, GuidReversals, NewStringPerLock);
            _lockSet = new(LockReentryMode.Unchecked, Environment.ProcessorCount, Setting.NumberOfLocks);
        }

        [Benchmark(Description = "Stl.Fusion.AsyncLockSet")]
        public Task StlFusionAsyncLockSet() => Workload.Run(key => _lockSet.Lock(key));

        [GlobalCleanup]
        public void Cleanup()
        {
            _locker?.Dispose();
            _imageSharp?.Dispose();
        }
    }
}
