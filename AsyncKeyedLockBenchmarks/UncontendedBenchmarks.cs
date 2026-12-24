using AsyncKeyedLock;
using AsyncUtilities;
using BenchmarkDotNet.Attributes;
using BenchmarkDotNet.Configs;
using BenchmarkDotNet.Diagnosers;
using CryptoHives.Foundation.Threading.Async.Pooled;
using Dao.IndividualLock;
using KeyedSemaphores;
using NeoSmart.Synchronization;
using Stl.Locking;

namespace AsyncKeyedLockBenchmarks
{
    /// <summary>
    /// Measures the uncontended, single-thread, single-key fast path of each keyed-lock implementation:
    /// no parallelism, no PLINQ/Task.WhenAll fan-out, no simulated CPU work under the lock. Every
    /// acquisition here completes synchronously (nothing else ever holds the key), so what's measured
    /// is purely the per-implementation cost of the lookup/acquire/release machinery itself - the thing
    /// that <see cref="Benchmarks"/> tends to bury under thread-pool scheduling and GC noise at scale.
    /// </summary>
    [Config(typeof(MemoryConfig))]
    [MemoryDiagnoser]
    [JsonExporterAttribute.Full]
    [JsonExporterAttribute.FullCompressed]
    public class UncontendedBenchmarks
    {
        private class MemoryConfig : ManualConfig
        {
            public MemoryConfig()
            {
                AddDiagnoser(MemoryDiagnoser.Default);
            }
        }

        private const string Key = "key";

        #region AsyncKeyedLock
        private AsyncKeyedLocker<string>? _asyncKeyedLocker;

        [GlobalSetup(Target = nameof(AsyncKeyedLock))]
        public void SetupAsyncKeyedLock() => _asyncKeyedLocker = new AsyncKeyedLocker<string>();

        [Benchmark(Baseline = true, Description = "AsyncKeyedLocker with pooling")]
        public async Task AsyncKeyedLock()
        {
            using (await _asyncKeyedLocker!.LockAsync(Key).ConfigureAwait(false)) { }
        }
        #endregion AsyncKeyedLock

        #region AsyncKeyedLockNoPooling
        private AsyncKeyedLocker<string>? _asyncKeyedLockerNoPooling;

        [GlobalSetup(Target = nameof(AsyncKeyedLockNoPooling))]
        public void SetupAsyncKeyedLockNoPooling() =>
            _asyncKeyedLockerNoPooling = new AsyncKeyedLocker<string>(o => { o.PoolSize = 0; });

        [Benchmark(Description = "AsyncKeyedLocker without pooling")]
        public async Task AsyncKeyedLockNoPooling()
        {
            using (await _asyncKeyedLockerNoPooling!.LockAsync(Key).ConfigureAwait(false)) { }
        }
        #endregion AsyncKeyedLockNoPooling

        #region CryptoHives.Threading.AsyncKeyedLock
        private AsyncKeyedLock<string>? _cryptoHivesAsyncKeyedLocker;

        [GlobalSetup(Target = nameof(CryptoHivesAsyncKeyedLock))]
        public void SetupCryptoHivesAsyncKeyedLock() => _cryptoHivesAsyncKeyedLocker = new AsyncKeyedLock<string>();

        [Benchmark(Description = "AsyncKeyedLock from CryptoHives.Threading")]
        public async Task CryptoHivesAsyncKeyedLock()
        {
            using (await _cryptoHivesAsyncKeyedLocker!.LockAsync(Key).ConfigureAwait(false)) { }
        }
        #endregion CryptoHives.Threading.AsyncKeyedLock

        #region StripedAsyncKeyedLocker
        private StripedAsyncKeyedLocker<string>? _stripedAsyncKeyedLocker;

        [GlobalSetup(Target = nameof(StripedAsyncKeyedLock))]
        public void SetupStripedAsyncKeyedLock() => _stripedAsyncKeyedLocker = new StripedAsyncKeyedLocker<string>(1);

        [Benchmark(Description = "StripedAsyncKeyedLocker")]
        public async Task StripedAsyncKeyedLock()
        {
            using (await _stripedAsyncKeyedLocker!.LockAsync(Key).ConfigureAwait(false)) { }
        }
        #endregion StripedAsyncKeyedLocker

        #region AsyncKeyLockFromImageSharpWeb
        private SixLabors.ImageSharp.Web.Synchronization.AsyncKeyLock<string>? _asyncKeyLockerFromImageSharpWeb;

        [GlobalSetup(Target = nameof(AsyncKeyLockFromImageSharpWeb))]
        public void SetupAsyncKeyLockFromImageSharpWeb() =>
            _asyncKeyLockerFromImageSharpWeb = new SixLabors.ImageSharp.Web.Synchronization.AsyncKeyLock<string>(1);

        [Benchmark(Description = "AsyncKeyLock from ImageSharp.Web")]
        public async Task AsyncKeyLockFromImageSharpWeb()
        {
            using (await _asyncKeyLockerFromImageSharpWeb!.LockAsync(Key).ConfigureAwait(false)) { }
        }
        #endregion AsyncKeyLockFromImageSharpWeb

        #region AsyncKeyLock
        private AsyncKeyLock.AsyncLock<string>? _asyncKeyLocker;

        [GlobalSetup(Target = nameof(AsyncKeyLock))]
        public void SetupAsyncKeyLock() => _asyncKeyLocker = new AsyncKeyLock.AsyncLock<string>(1);

        [Benchmark(Description = "AsyncKeyLock by usercode")]
        public async Task AsyncKeyLock()
        {
            using (await _asyncKeyLocker!.WriterLockAsync(Key).ConfigureAwait(false)) { }
        }
        #endregion AsyncKeyLock

        #region KeyedSemaphores
        private KeyedSemaphoresCollection<string>? _keyedSemaphoresCollection;

        [GlobalSetup(Target = nameof(KeyedSemaphores))]
        public void SetupKeyedSemaphores() => _keyedSemaphoresCollection = new KeyedSemaphoresCollection<string>(1);

        [Benchmark(Description = "KeyedSemaphoresCollection from Keyed Semaphores")]
        public async Task KeyedSemaphores()
        {
            using (await _keyedSemaphoresCollection!.LockAsync(Key).ConfigureAwait(false)) { }
        }
        #endregion KeyedSemaphores

        #region KeyedSemaphoresDictionary
        private KeyedSemaphoresDictionary<string>? _keyedSemaphoresDictionary;

        [GlobalSetup(Target = nameof(KeyedSemaphoresDictionary))]
        public void SetupKeyedSemaphoresDictionary() =>
            _keyedSemaphoresDictionary = new KeyedSemaphoresDictionary<string>(1, 1, EqualityComparer<string>.Default, TimeSpan.FromMilliseconds(10));

        [Benchmark(Description = "KeyedSemaphoresDictionary from Keyed Semaphores")]
        public async Task KeyedSemaphoresDictionary()
        {
            using (await _keyedSemaphoresDictionary!.LockAsync(Key).ConfigureAwait(false)) { }
        }
        #endregion KeyedSemaphoresDictionary

        #region AsyncDuplicateLock
        private AsyncDuplicateLock? _asyncDuplicateLock;

        [GlobalSetup(Target = nameof(AsyncDuplicateLock))]
        public void SetupAsyncDuplicateLock() => _asyncDuplicateLock = new();

        [Benchmark(Description = "AsyncDuplicateLock, Stephen Cleary's SO solution")]
        public async Task AsyncDuplicateLock()
        {
            using (await _asyncDuplicateLock!.LockAsync(Key).ConfigureAwait(false)) { }
        }
        #endregion AsyncDuplicateLock

        #region TheodorZoulias
        private TheodorZoulias? _theodorZoulias;

        [GlobalSetup(Target = nameof(TheodorZoulias))]
        public void SetupTheodorZoulias() => _theodorZoulias = new();

        [Benchmark(Description = "AsyncDuplicateLock, Theodor Zoulias' SO solution")]
        public async Task TheodorZoulias()
        {
            using (await _theodorZoulias!.LockAsync(Key).ConfigureAwait(false)) { }
        }
        #endregion TheodorZoulias

        #region StripedAsyncLock
        private StripedAsyncLock<string>? _stripedAsyncLocker;

        [GlobalSetup(Target = nameof(StripedAsyncLock))]
        public void SetupStripedAsyncLock() => _stripedAsyncLocker = new StripedAsyncLock<string>(1);

        [Benchmark(Description = "StripedAsyncLock from AsyncUtilities")]
        public async Task StripedAsyncLock()
        {
            using (await _stripedAsyncLocker!.LockAsync(Key).ConfigureAwait(false)) { }
        }
        #endregion StripedAsyncLock

        #region NeoSmart.Synchronization
        [Benchmark(Description = "NeoSmart.Synchronization")]
        public async Task NeoSmart()
        {
            using (await ScopedMutex.CreateAsync(Key).ConfigureAwait(false)) { }
        }
        #endregion NeoSmart.Synchronization

        #region Dao.IndividualLock
        private IndividualLocks<string>? _daoIndividualLocks;

        [GlobalSetup(Target = nameof(DaoIndividualLock))]
        public void SetupDaoIndividualLock() => _daoIndividualLocks = new IndividualLocks<string>();

        [Benchmark(Description = "Dao.IndividualLock")]
        public async Task DaoIndividualLock()
        {
            using (await _daoIndividualLocks!.LockAsync(Key).ConfigureAwait(false)) { }
        }
        #endregion Dao.IndividualLock

        #region Stl.Fusion.AsyncLockSet
        private AsyncLockSet<string>? _asyncLockSetLocks;

        [GlobalSetup(Target = nameof(StlFusionAsyncLockSet))]
        public void SetupAsyncLockSet() => _asyncLockSetLocks = new AsyncLockSet<string>(LockReentryMode.Unchecked, 1, 1);

        [Benchmark(Description = "Stl.Fusion.AsyncLockSet")]
        public async Task StlFusionAsyncLockSet()
        {
            using (await _asyncLockSetLocks!.Lock(Key).ConfigureAwait(false)) { }
        }
        #endregion Stl.Fusion.AsyncLockSet
    }
}
