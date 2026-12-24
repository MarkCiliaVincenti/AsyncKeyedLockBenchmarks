using AsyncKeyedLock;
using BenchmarkDotNet.Attributes;
using CryptoHives.Foundation.Threading.Async.Pooled;
using Dao.IndividualLock;
using KeyedSemaphores;
using NeoSmart.Synchronization;
using Stl.Locking;
using System.Runtime.CompilerServices;

namespace AsyncKeyedLockBenchmarks
{
    public class DictionaryBenchmarks : Benchmarks
    {
        [Params(false, true)] public bool NewStringPerLock { get; set; }

        private AsyncKeyedLocker<string> _locker = null!;
        private SixLabors.ImageSharp.Web.Synchronization.AsyncKeyLock<string> _imageSharp = null!;
        private AsyncKeyLock.AsyncLock<string> _asyncKeyLock = null!;
        private AsyncKeyedLock<string> _cryptoHives = null!;
        private KeyedSemaphoresDictionary<string> _semaphoreDictionary = null!;
        private AsyncDuplicateLock _duplicateLock = null!;
        private TheodorZoulias _theodorZoulias = null!;
        private IndividualLocks<string> _individualLocks = null!;
        private AsyncLockSet<string> _lockSet = null!;

        [GlobalSetup(Target = nameof(AsyncKeyedLock))]
        public void SetupAsyncKeyedLock()
        {
            Workload = new(Setting, GuidReversals, RunKeyedWorker, NewStringPerLock);
            _locker = new AsyncKeyedLocker<string>(o =>
            {
                o.PoolSize = Setting.NumberOfLocks;
                o.PoolInitialFill = Math.Min(Environment.ProcessorCount * 2, o.PoolSize);
            }, Environment.ProcessorCount, Setting.NumberOfLocks, EqualityComparer<string>.Default);
        }

        [Benchmark(Baseline = true, Description = "AsyncKeyedLocker with pooling")]
        public ValueTask AsyncKeyedLock() => Workload.Run();

        [AsyncMethodBuilder(typeof(PoolingAsyncValueTaskMethodBuilder))]
        private async ValueTask RunKeyedWorker(string[] keys, Task start)
        {
            for (int i = 0; i < keys.Length; i++)
            {
                var key = Workload.GetKey(keys[i]);
                using var releaser = await _locker.LockAsync(key).ConfigureAwait(false);
                if (i == 0)
                {
                    await start.ConfigureAwait(false);
                }
                Workload.Operation();
            }
        }

        [GlobalSetup(Target = nameof(AsyncKeyedLockNoPooling))]
        public void SetupAsyncKeyedLockNoPooling()
        {
            Workload = new(Setting, GuidReversals, RunKeyedWorker, NewStringPerLock);
            _locker = new AsyncKeyedLocker<string>(o => o.PoolSize = 0,
                Environment.ProcessorCount, Setting.NumberOfLocks, EqualityComparer<string>.Default);
        }

        [Benchmark(Description = "AsyncKeyedLocker without pooling")]
        public ValueTask AsyncKeyedLockNoPooling() => Workload.Run();

        [GlobalSetup(Target = nameof(CryptoHivesAsyncKeyedLock))]
        public void SetupCryptoHivesAsyncKeyedLock()
        {
            Workload = new(Setting, GuidReversals, RunCryptoHivesWorker, NewStringPerLock);
            _cryptoHives = new(maxIdleEntries: Setting.NumberOfLocks);
        }

        [Benchmark(Description = "AsyncKeyedLock from CryptoHives.Threading")]
        public ValueTask CryptoHivesAsyncKeyedLock() => Workload.Run();

        [AsyncMethodBuilder(typeof(PoolingAsyncValueTaskMethodBuilder))]
        private async ValueTask RunCryptoHivesWorker(string[] keys, Task start)
        {
            for (int i = 0; i < keys.Length; i++)
            {
                var key = Workload.GetKey(keys[i]);
                using var releaser = await _cryptoHives.LockAsync(key).ConfigureAwait(false);
                if (i == 0)
                {
                    await start.ConfigureAwait(false);
                }
                Workload.Operation();
            }
        }

        [GlobalSetup(Target = nameof(AsyncDuplicateLock))]
        public void SetupAsyncDuplicateLock()
        {
            Workload = new(Setting, GuidReversals, RunAsyncDuplicateLockWorker, NewStringPerLock);
            _duplicateLock = new();
        }

        [Benchmark(Description = "AsyncDuplicateLock, Stephen Cleary's SO solution")]
        public ValueTask AsyncDuplicateLock() => Workload.Run();

        [AsyncMethodBuilder(typeof(PoolingAsyncValueTaskMethodBuilder))]
        private async ValueTask RunAsyncDuplicateLockWorker(string[] keys, Task start)
        {
            for (int i = 0; i < keys.Length; i++)
            {
                var key = Workload.GetKey(keys[i]);
                using var releaser = await _duplicateLock.LockAsync(key).ConfigureAwait(false);
                if (i == 0)
                {
                    await start.ConfigureAwait(false);
                }
                Workload.Operation();
            }
        }

        [GlobalSetup(Target = nameof(TheodorZoulias))]
        public void SetupTheodorZoulias()
        {
            Workload = new(Setting, GuidReversals, RunTheodorZouliasWorker, NewStringPerLock);
            _theodorZoulias = new();
        }

        [Benchmark(Description = "AsyncDuplicateLock, Theodor Zoulias' SO solution")]
        public ValueTask TheodorZoulias() => Workload.Run();

        [AsyncMethodBuilder(typeof(PoolingAsyncValueTaskMethodBuilder))]
        private async ValueTask RunTheodorZouliasWorker(string[] keys, Task start)
        {
            for (int i = 0; i < keys.Length; i++)
            {
                var key = Workload.GetKey(keys[i]);
                using var releaser = await _theodorZoulias.LockAsync(key).ConfigureAwait(false);
                if (i == 0)
                {
                    await start.ConfigureAwait(false);
                }
                Workload.Operation();
            }
        }

        [GlobalSetup(Target = nameof(AsyncKeyLock))]
        public void SetupAsyncKeyLock()
        {
            Workload = new(Setting, GuidReversals, RunAsyncKeyLockWorker, NewStringPerLock);
            _asyncKeyLock = new(Setting.NumberOfLocks);
        }

        [Benchmark(Description = "AsyncKeyLock by usercode")]
        public ValueTask AsyncKeyLock() => Workload.Run();

        [AsyncMethodBuilder(typeof(PoolingAsyncValueTaskMethodBuilder))]
        private async ValueTask RunAsyncKeyLockWorker(string[] keys, Task start)
        {
            for (int i = 0; i < keys.Length; i++)
            {
                var key = Workload.GetKey(keys[i]);
                using var releaser = await _asyncKeyLock.WriterLockAsync(key).ConfigureAwait(false);
                if (i == 0)
                {
                    await start.ConfigureAwait(false);
                }
                Workload.Operation();
            }
        }

        [GlobalSetup(Target = nameof(AsyncKeyLockFromImageSharpWeb))]
        public void SetupAsyncKeyLockFromImageSharpWeb()
        {
            Workload = new(Setting, GuidReversals, RunImageSharpWorker, NewStringPerLock);
            _imageSharp = new(Setting.NumberOfLocks);
        }

        [Benchmark(Description = "AsyncKeyLock from ImageSharp.Web")]
        public ValueTask AsyncKeyLockFromImageSharpWeb() => Workload.Run();

        [AsyncMethodBuilder(typeof(PoolingAsyncValueTaskMethodBuilder))]
        private async ValueTask RunImageSharpWorker(string[] keys, Task start)
        {
            for (int i = 0; i < keys.Length; i++)
            {
                var key = Workload.GetKey(keys[i]);
                using var releaser = await _imageSharp.LockAsync(key).ConfigureAwait(false);
                if (i == 0)
                {
                    await start.ConfigureAwait(false);
                }
                Workload.Operation();
            }
        }

        [GlobalSetup(Target = nameof(DaoIndividualLock))]
        public void SetupDaoIndividualLock()
        {
            Workload = new(Setting, GuidReversals, RunDaoIndividualLockWorker, NewStringPerLock);
            _individualLocks = new();
        }

        [Benchmark(Description = "Dao.IndividualLock")]
        public ValueTask DaoIndividualLock() => Workload.Run();

        [AsyncMethodBuilder(typeof(PoolingAsyncValueTaskMethodBuilder))]
        private async ValueTask RunDaoIndividualLockWorker(string[] keys, Task start)
        {
            for (int i = 0; i < keys.Length; i++)
            {
                var key = Workload.GetKey(keys[i]);
                using var releaser = await _individualLocks.LockAsync(key).ConfigureAwait(false);
                if (i == 0)
                {
                    await start.ConfigureAwait(false);
                }
                Workload.Operation();
            }
        }

        [GlobalSetup(Target = nameof(KeyedSemaphoresDictionary))]
        public void SetupKeyedSemaphoresDictionary()
        {
            Workload = new(Setting, GuidReversals, RunKeyedSemaphoresDictionaryWorker, NewStringPerLock);
            _semaphoreDictionary = new(Environment.ProcessorCount, Setting.NumberOfLocks,
                EqualityComparer<string>.Default, TimeSpan.Zero);
        }

        [Benchmark(Description = "KeyedSemaphoresDictionary from Keyed Semaphores")]
        public ValueTask KeyedSemaphoresDictionary() => Workload.Run();

        [AsyncMethodBuilder(typeof(PoolingAsyncValueTaskMethodBuilder))]
        private async ValueTask RunKeyedSemaphoresDictionaryWorker(string[] keys, Task start)
        {
            for (int i = 0; i < keys.Length; i++)
            {
                var key = Workload.GetKey(keys[i]);
                using var releaser = await _semaphoreDictionary.LockAsync(key).ConfigureAwait(false);
                if (i == 0)
                {
                    await start.ConfigureAwait(false);
                }
                Workload.Operation();
            }
        }

        [GlobalSetup(Target = nameof(NeoSmart))]
        public void SetupNeoSmart()
        {
            Workload = new(Setting, GuidReversals, RunNeoSmartWorker, NewStringPerLock);
        }

        [Benchmark(Description = "NeoSmart.Synchronization")]
        public ValueTask NeoSmart() => Workload.Run();

        [AsyncMethodBuilder(typeof(PoolingAsyncValueTaskMethodBuilder))]
        private async ValueTask RunNeoSmartWorker(string[] keys, Task start)
        {
            for (int i = 0; i < keys.Length; i++)
            {
                var key = Workload.GetKey(keys[i]);
                using var releaser = await ScopedMutex.CreateAsync(key).ConfigureAwait(false);
                if (i == 0)
                {
                    await start.ConfigureAwait(false);
                }
                Workload.Operation();
            }
        }

        [GlobalSetup(Target = nameof(StlFusionAsyncLockSet))]
        public void SetupStlFusionAsyncLockSet()
        {
            Workload = new(Setting, GuidReversals, RunStlFusionAsyncLockSetWorker, NewStringPerLock);
            _lockSet = new(LockReentryMode.Unchecked, Environment.ProcessorCount, Setting.NumberOfLocks);
        }

        [Benchmark(Description = "Stl.Fusion.AsyncLockSet")]
        public ValueTask StlFusionAsyncLockSet() => Workload.Run();

        [AsyncMethodBuilder(typeof(PoolingAsyncValueTaskMethodBuilder))]
        private async ValueTask RunStlFusionAsyncLockSetWorker(string[] keys, Task start)
        {
            for (int i = 0; i < keys.Length; i++)
            {
                var key = Workload.GetKey(keys[i]);
                using var releaser = await _lockSet.Lock(key).ConfigureAwait(false);
                if (i == 0)
                {
                    await start.ConfigureAwait(false);
                }
                Workload.Operation();
            }
        }

        [GlobalCleanup]
        public void Cleanup()
        {
            _locker?.Dispose();
            _imageSharp?.Dispose();
        }
    }
}
