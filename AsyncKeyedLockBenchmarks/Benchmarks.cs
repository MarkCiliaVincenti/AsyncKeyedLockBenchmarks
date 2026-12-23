using AsyncKeyedLock;
using BenchmarkDotNet.Attributes;
using BenchmarkDotNet.Configs;
using BenchmarkDotNet.Jobs;
using System.Runtime.CompilerServices;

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

        private BenchmarkWorkload Workload { get; set; } = null!;
        private AsyncKeyedLocker<string> _locker = null!;
        private StripedAsyncKeyedLocker<string> _stripedLocker = null!;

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

        [GlobalSetup(Target = nameof(AsyncKeyedLock))]
        public void SetupAsyncKeyedLock()
        {
            Workload = new(Setting, GuidReversals, RunKeyedWorker, NewStringPerLock);
            _locker = new AsyncKeyedLocker<string>(o =>
            {
                o.PoolSize = Setting.NumberOfLocks;
                o.PoolInitialFill = Math.Min(Environment.ProcessorCount * 2, o.PoolSize);
            }, Environment.ProcessorCount, Setting.NumberOfLocks);
        }

        [Benchmark(Description = "AsyncKeyedLocker with pooling")]
        public ValueTask AsyncKeyedLock() => Workload.Run();

        [GlobalSetup(Target = nameof(AsyncKeyedLockDefaultSettings))]
        public void SetupAsyncKeyedLockDefaultSettings()
        {
            Workload = new(Setting, GuidReversals, RunKeyedWorker, NewStringPerLock);
            _locker = new AsyncKeyedLocker<string>();
        }

        //[Benchmark(Description = "AsyncKeyedLocker with default settings")]
        public ValueTask AsyncKeyedLockDefaultSettings() => Workload.Run();

        [GlobalSetup(Target = nameof(AsyncKeyedLockNoPooling))]
        public void SetupAsyncKeyedLockNoPooling()
        {
            Workload = new(Setting, GuidReversals, RunKeyedWorker, NewStringPerLock);
            _locker = new AsyncKeyedLocker<string>(o => o.PoolSize = 0,
                Environment.ProcessorCount, Setting.NumberOfLocks);
        }

        //[Benchmark(Description = "AsyncKeyedLocker without pooling")]
        public ValueTask AsyncKeyedLockNoPooling() => Workload.Run();

        [GlobalSetup(Target = nameof(StripedAsyncKeyedLock))]
        public void SetupStripedAsyncKeyedLock()
        {
            Workload = new(Setting, GuidReversals, RunStripedWorker, NewStringPerLock);
            _stripedLocker = new StripedAsyncKeyedLocker<string>(Setting.NumberOfLocks, 1);
        }

        [Benchmark(Description = "StripedAsyncKeyedLocker")]
        public ValueTask StripedAsyncKeyedLock() => Workload.Run();

        [GlobalCleanup]
        public void Cleanup()
        {
            _locker?.Dispose();
            _stripedLocker?.Dispose();
        }
    }
}
