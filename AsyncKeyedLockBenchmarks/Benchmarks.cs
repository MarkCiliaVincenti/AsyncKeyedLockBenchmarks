using AsyncKeyedLock;
using BenchmarkDotNet.Attributes;
using BenchmarkDotNet.Configs;
using BenchmarkDotNet.Jobs;
using DeterministicGuids;

namespace AsyncKeyedLockBenchmarks
{
    [Config(typeof(Config))]
    [MemoryDiagnoser]
    [JsonExporterAttribute.Full]
    [JsonExporterAttribute.FullCompressed]
    public class Benchmarks
    {
        private class Config : ManualConfig
        {
            public Config()
            {
                if (Environment.GetEnvironmentVariable("GITHUB_ACTIONS") == "true" &&
                    Environment.GetEnvironmentVariable("BENCHMARK_FILTER") is string filter)
                {
                    AddFilter(new BenchmarkDotNet.Filters.GlobFilter([filter]));
                }

                string[] targetVersions = [
                    "9.0.0",
                    "9.0.1-alpha.1",
                    "9.0.1-alpha.2",
                ];

                AddJob(Job.MediumRun
                    .WithMsBuildArguments($"/p:AsyncKeyedLockVersion={targetVersions[0]}")
                    .WithId($"v{targetVersions[0]}")
                    .WithBaseline(true) // Set the first target version as the baseline
                );

                for (int i = 1; i < targetVersions.Length; i++)
                {
                    AddJob(Job.MediumRun
                        .WithMsBuildArguments($"/p:AsyncKeyedLockVersion={targetVersions[i]}")
                        .WithId($"v{targetVersions[i]}")
                    );
                }
            }
        }


        [ParamsSource(nameof(Configurations))]
        public (int NumberOfLocks, int Contention) Setting { get; set; }
        public (int NumberOfLocks, int Contention)[] Configurations { get; } =
        {
            (200, 100),
            (200, 10_000),
            (10_000, 100),
            (100_000, 1)
        };

        [Params(0, 1, 5)] public int GuidReversals { get; set; }
        [Params(false, true)] public bool NewStringPerLock { get; set; }

        private string[][] _workerKeys = null!;
        private AsyncKeyedLocker<string> _locker = null!;
        private StripedAsyncKeyedLocker<string> _stripedLocker = null!;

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

        [Benchmark(Description = "AsyncKeyedLocker with pooling")]
        public Task AsyncKeyedLock() => RunTests(key => _locker.LockAsync(key));

        [GlobalSetup(Target = nameof(AsyncKeyedLockDefaultSettings))]
        public void SetupAsyncKeyedLockDefaultSettings()
        {
            PrepareKeys();
            _locker = new AsyncKeyedLocker<string>();
        }

        //[Benchmark(Description = "AsyncKeyedLocker with default settings")]
        public Task AsyncKeyedLockDefaultSettings() => RunTests(key => _locker.LockAsync(key));

        [GlobalSetup(Target = nameof(AsyncKeyedLockNoPooling))]
        public void SetupAsyncKeyedLockNoPooling()
        {
            PrepareKeys();
            _locker = new AsyncKeyedLocker<string>(o => o.PoolSize = 0,
                Environment.ProcessorCount, Setting.NumberOfLocks);
        }

        //[Benchmark(Description = "AsyncKeyedLocker without pooling")]
        public Task AsyncKeyedLockNoPooling() => RunTests(key => _locker.LockAsync(key));

        [GlobalSetup(Target = nameof(StripedAsyncKeyedLock))]
        public void SetupStripedAsyncKeyedLock()
        {
            PrepareKeys();
            _stripedLocker = new StripedAsyncKeyedLocker<string>(Setting.NumberOfLocks, 1);
        }

        [Benchmark(Description = "StripedAsyncKeyedLocker")]
        public Task StripedAsyncKeyedLock() => RunTests(key => _stripedLocker.LockAsync(key));

        [GlobalCleanup]
        public void Cleanup()
        {
            _locker?.Dispose();
            _stripedLocker?.Dispose();
        }
    }
}
