using AsyncKeyedLock;
using AsyncUtilities;
using BenchmarkDotNet.Attributes;
using BenchmarkDotNet.Configs;
using BenchmarkDotNet.Diagnosers;
using Dao.IndividualLock;
using DeterministicGuids;
using KeyedSemaphores;
using NeoSmart.Synchronization;
using Stl.Locking;

namespace AsyncKeyedLockBenchmarks
{
    [Config(typeof(MemoryConfig))]
    [MemoryDiagnoser]
    [JsonExporterAttribute.Full]
    [JsonExporterAttribute.FullCompressed]
    public class Benchmarks
    {
        private class MemoryConfig : ManualConfig
        {
            public MemoryConfig()
            {
                AddDiagnoser(MemoryDiagnoser.Default);
                if (Environment.GetEnvironmentVariable("GITHUB_ACTIONS") == "true" &&
                    Environment.GetEnvironmentVariable("BENCHMARK_FILTER") is string filter)
                {
                    AddFilter(new BenchmarkDotNet.Filters.GlobFilter([filter]));
                }
            }
        }

        [ParamsSource(nameof(Configurations))]
        public (int NumberOfLocks, int Contention) Setting { get; set; }
        public (int NumberOfLocks, int Contention)[] Configurations { get; } =
        {
            (200, 100),
            (200, 10_000),
            (10_000, 100)
        };

        [Params(0, 1, 5)] public int GuidReversals { get; set; }
        [Params(false, true)] public bool NewStringPerLock { get; set; }

        private string[][] _workerKeys = null!;
        private AsyncKeyedLocker<string> _locker = null!;
        private StripedAsyncKeyedLocker<string> _stripedLocker = null!;
        private SixLabors.ImageSharp.Web.Synchronization.AsyncKeyLock<string> _imageSharp = null!;
        private AsyncKeyLock.AsyncLock<string> _asyncKeyLock = null!;
        private KeyedSemaphoresCollection<string> _semaphores = null!;
        private KeyedSemaphoresDictionary<string> _semaphoreDictionary = null!;
        private AsyncDuplicateLock _duplicateLock = null!;
        private TheodorZoulias _theodorZoulias = null!;
        private StripedAsyncLock<string> _stripedAsyncLock = null!;
        private IndividualLocks<string> _individualLocks = null!;
        private AsyncLockSet<string> _lockSet = null!;

        private void PrepareKeys()
        {
            var (numberOfLocks, contention) = Setting;
            var keys = Enumerable.Range(0, numberOfLocks).Select(i => i.ToString()).ToArray();
            var random = new Random(42);
            _workerKeys = new string[contention][];

            for (int worker = 0; worker < contention; worker++)
            {
                // Start in pairs on the same key, then visit every other key in a
                // reproducible order independent of the locker and package version.
                var order = (string[])keys.Clone();
                int first = worker / 2 % numberOfLocks;
                (order[0], order[first]) = (order[first], order[0]);
                random.Shuffle(order.AsSpan(1));
                _workerKeys[worker] = order;
            }
        }

        private void Operation()
        {
            for (int i = 0; i < GuidReversals; i++)
            {
                var guid = DeterministicGuid.Create(DeterministicGuid.Namespaces.Events, i.ToString());
                var reversed = new string(guid.ToString().Reverse().ToArray());
                GC.KeepAlive(reversed);
            }
        }

        private Task RunTests<TReleaser>(Func<string, ValueTask<TReleaser>> acquire)
            where TReleaser : IDisposable
        {
            var start = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var workers = new Task[_workerKeys.Length];
            for (int i = 0; i < workers.Length; i++)
            {
                workers[i] = RunWorker(_workerKeys[i]);
            }

            // Every worker has attempted its first lock. Release the holders together.
            start.SetResult();
            return Task.WhenAll(workers);

            async Task RunWorker(string[] keys)
            {
                for (int i = 0; i < keys.Length; i++)
                {
                    var key = NewStringPerLock ? new string(keys[i].AsSpan()) : keys[i];
                    using var releaser = await acquire(key).ConfigureAwait(false);
                    if (i == 0)
                    {
                        await start.Task.ConfigureAwait(false);
                    }
                    Operation();
                }
            }
        }

        private static ValueTask<T> AsValueTask<T>(Task<T> task) => new(task);

        [GlobalSetup(Target = nameof(AsyncKeyedLock))]
        public void SetupAsyncKeyedLock()
        {
            PrepareKeys();
            _locker = new AsyncKeyedLocker<string>(o =>
            {
                o.PoolSize = Setting.NumberOfLocks;
                o.PoolInitialFill = Math.Min(Environment.ProcessorCount * 2, o.PoolSize);
            }, Environment.ProcessorCount, Setting.NumberOfLocks);
        }

        [Benchmark(Baseline = true, Description = "AsyncKeyedLocker with pooling")]
        public Task AsyncKeyedLock() => RunTests(key => _locker.LockAsync(key));

        [GlobalSetup(Target = nameof(AsyncKeyedLockNoPooling))]
        public void SetupAsyncKeyedLockNoPooling()
        {
            PrepareKeys();
            _locker = new AsyncKeyedLocker<string>(o => o.PoolSize = 0,
                Environment.ProcessorCount, Setting.NumberOfLocks);
        }

        [Benchmark(Description = "AsyncKeyedLocker without pooling")]
        public Task AsyncKeyedLockNoPooling() => RunTests(key => _locker.LockAsync(key));

        [GlobalSetup(Target = nameof(StripedAsyncKeyedLock))]
        public void SetupStripedAsyncKeyedLock()
        {
            PrepareKeys();
            _stripedLocker = new StripedAsyncKeyedLocker<string>(Setting.NumberOfLocks, 1);
        }

        [Benchmark(Description = "StripedAsyncKeyedLocker")]
        public Task StripedAsyncKeyedLock() => RunTests(key => _stripedLocker.LockAsync(key));

        [GlobalSetup(Target = nameof(AsyncKeyLockFromImageSharpWeb))]
        public void SetupAsyncKeyLockFromImageSharpWeb()
        {
            PrepareKeys();
            _imageSharp = new(Setting.NumberOfLocks);
        }

        [Benchmark(Description = "AsyncKeyLock from ImageSharp.Web")]
        public Task AsyncKeyLockFromImageSharpWeb() => RunTests(key => AsValueTask(_imageSharp.LockAsync(key)));

        [GlobalSetup(Target = nameof(AsyncKeyLock))]
        public void SetupAsyncKeyLock()
        {
            PrepareKeys();
            _asyncKeyLock = new(Setting.NumberOfLocks);
        }

        [Benchmark(Description = "AsyncKeyLock by usercode")]
        public Task AsyncKeyLock() => RunTests(key => AsValueTask(_asyncKeyLock.WriterLockAsync(key)));

        [GlobalSetup(Target = nameof(KeyedSemaphores))]
        public void SetupKeyedSemaphores()
        {
            PrepareKeys();
            _semaphores = new(Setting.NumberOfLocks);
        }

        [Benchmark(Description = "KeyedSemaphoresCollection from Keyed Semaphores")]
        public Task KeyedSemaphores() => RunTests(key => _semaphores.LockAsync(key));

        [GlobalSetup(Target = nameof(KeyedSemaphoresDictionary))]
        public void SetupKeyedSemaphoresDictionary()
        {
            PrepareKeys();
            _semaphoreDictionary = new(Environment.ProcessorCount, Setting.NumberOfLocks,
                EqualityComparer<string>.Default, TimeSpan.Zero);
        }

        [Benchmark(Description = "KeyedSemaphoresDictionary from Keyed Semaphores")]
        public Task KeyedSemaphoresDictionary() => RunTests(key => _semaphoreDictionary.LockAsync(key));

        [GlobalSetup(Target = nameof(AsyncDuplicateLock))]
        public void SetupAsyncDuplicateLock()
        {
            PrepareKeys();
            _duplicateLock = new();
        }

        [Benchmark(Description = "AsyncDuplicateLock, Stephen Cleary's SO solution")]
        public Task AsyncDuplicateLock() => RunTests(key => AsValueTask(_duplicateLock.LockAsync(key)));

        [GlobalSetup(Target = nameof(TheodorZoulias))]
        public void SetupTheodorZoulias()
        {
            PrepareKeys();
            _theodorZoulias = new();
        }

        [Benchmark(Description = "AsyncDuplicateLock, Theodor Zoulias' SO solution")]
        public Task TheodorZoulias() => RunTests(key => _theodorZoulias.LockAsync(key));

        [GlobalSetup(Target = nameof(StripedAsyncLock))]
        public void SetupStripedAsyncLock()
        {
            PrepareKeys();
            _stripedAsyncLock = new(Setting.NumberOfLocks);
        }

        [Benchmark(Description = "StripedAsyncLock from AsyncUtilities")]
        public Task StripedAsyncLock() => RunTests(key => _stripedAsyncLock.LockAsync(key));

        [GlobalSetup(Target = nameof(NeoSmart))]
        public void SetupNeoSmart()
        {
            PrepareKeys();
        }

        [Benchmark(Description = "NeoSmart.Synchronization 1.0.0")]
        public Task NeoSmart() => RunTests(key => AsValueTask(ScopedMutex.CreateAsync(key)));

        [GlobalSetup(Target = nameof(DaoIndividualLock))]
        public void SetupDaoIndividualLock()
        {
            PrepareKeys();
            _individualLocks = new();
        }

        [Benchmark(Description = "Dao.IndividualLock")]
        public Task DaoIndividualLock() => RunTests(key => AsValueTask(_individualLocks.LockAsync(key)));

        [GlobalSetup(Target = nameof(StlFusionAsyncLockSet))]
        public void SetupStlFusionAsyncLockSet()
        {
            PrepareKeys();
            _lockSet = new(LockReentryMode.Unchecked, Environment.ProcessorCount, Setting.NumberOfLocks);
        }

        [Benchmark(Description = "Stl.Fusion.AsyncLockSet")]
        public Task StlFusionAsyncLockSet() => RunTests(key => _lockSet.Lock(key));

        [GlobalCleanup]
        public void Cleanup()
        {
            _locker?.Dispose();
            _stripedLocker?.Dispose();
            _imageSharp?.Dispose();
        }
    }
}
