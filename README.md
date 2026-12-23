# Comparing AsyncKeyedLock versions

The `comparison` branch benchmarks `AsyncKeyedLocker<string>` with pooling and `StripedAsyncKeyedLocker<string>` across multiple versions of [AsyncKeyedLock](https://github.com/MarkCiliaVincenti/AsyncKeyedLock). For comparisons with other libraries, see the [published benchmarks](https://markciliavincenti.github.io/AsyncKeyedLockBenchmarks/).

## How the benchmarks work

Each worker acquires every key once, for a total of 100,000 acquisitions per batch. With one worker there is no contention. With multiple workers, pairs start on the same key and visit the remaining keys in a reproducible shuffled order. The first lock holders wait until every worker has attempted its first acquisition.

| Distinct keys | Concurrent workers | Total acquisitions |
| ---: | ---: | ---: |
| 100,000 | 1 | 100,000 |
| 10,000 | 10 | 100,000 |
| 1,000 | 100 | 100,000 |
| 100 | 1,000 | 100,000 |

Each configuration runs with 0, 1 and 5 deterministic GUID string reversals inside each acquisition. With `NewStringPerLock` set to `false`, workers reuse the key strings. With it set to `true`, they allocate a new string with the same value before each acquisition.

Setup prepares the key sequences and allocates the worker array. BenchmarkDotNet measures the whole batch, including starting the workers and waiting for them to finish. Each worker calls its locker directly and uses `PoolingAsyncValueTaskMethodBuilder` to reduce allocations from the benchmark itself.

## Running the comparison

Set the package versions in [Benchmarks.cs](AsyncKeyedLockBenchmarks/Benchmarks.cs). The first version is the baseline. Keep the default version in [the project file](AsyncKeyedLockBenchmarks/AsyncKeyedLockBenchmarks.csproj) aligned with it.

Pushing to `comparison` runs the [comparison workflow](.github/workflows/comparison.yml). Each combination of GUID reversals and string allocation gets its own runner. Compare versions within the same workload because runners can differ. The reports are available as [workflow artifacts](https://github.com/MarkCiliaVincenti/AsyncKeyedLockBenchmarks/actions/workflows/comparison.yml).

To run the comparison locally with the .NET 11 SDK, run the following command from the repository root.

```sh
dotnet run --project AsyncKeyedLockBenchmarks -c Release
```
