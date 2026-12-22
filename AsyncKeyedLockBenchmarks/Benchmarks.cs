using BenchmarkDotNet.Attributes;

namespace AsyncKeyedLockBenchmarks
{
    [MemoryDiagnoser]
    [JsonExporterAttribute.Full]
    [JsonExporterAttribute.FullCompressed]
    public abstract class Benchmarks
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

        private protected BenchmarkWorkload Workload { get; set; } = null!;

        protected static ValueTask<T> AsValueTask<T>(Task<T> task) => new(task);
    }
}
