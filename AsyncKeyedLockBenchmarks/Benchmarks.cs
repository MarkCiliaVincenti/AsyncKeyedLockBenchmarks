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
            (100_000, 1),
            (10_000, 10),
            (1_000, 100),
            (100, 1_000)
        };

        [Params(0, 1, 5)] public int GuidReversals { get; set; }

        private protected BenchmarkWorkload Workload { get; set; } = null!;
    }
}
