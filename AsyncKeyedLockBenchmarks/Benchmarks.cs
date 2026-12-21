using AsyncKeyedLock;
using BenchmarkDotNet.Attributes;
using DeterministicGuids;

namespace AsyncKeyedLockBenchmarks
{
    [MediumRunJob]
    [MemoryDiagnoser]
    [JsonExporterAttribute.Full]
    [JsonExporterAttribute.FullCompressed]
    public class Benchmarks
    {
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

        [GlobalSetup(Target = nameof(DefaultPool))]
        public void SetupDefaultPool()
        {
            PrepareKeys();
            _locker = new AsyncKeyedLocker<string>();
        }

        private void SetupFullPool(int multiplier)
        {
            PrepareKeys();
            _locker = new AsyncKeyedLocker<string>(options =>
            {
                options.PoolSize = multiplier * Environment.ProcessorCount;
                options.PoolInitialFill = -1;
            });
        }

        [GlobalSetup(Target = nameof(DoubleProcessorPool))]
        public void SetupDoubleProcessorPool() => SetupFullPool(2);

        [GlobalSetup(Target = nameof(QuadrupleProcessorPool))]
        public void SetupQuadrupleProcessorPool() => SetupFullPool(4);

        [Benchmark(Baseline = true, Description = "Default settings")]
        public Task DefaultPool() => RunTests(key => _locker.LockAsync(key));

        [Benchmark(Description = "Full pool, 2 x processor count")]
        public Task DoubleProcessorPool() => RunTests(key => _locker.LockAsync(key));

        [Benchmark(Description = "Full pool, 4 x processor count")]
        public Task QuadrupleProcessorPool() => RunTests(key => _locker.LockAsync(key));

        [GlobalCleanup]
        public void Cleanup() => _locker.Dispose();
    }
}
