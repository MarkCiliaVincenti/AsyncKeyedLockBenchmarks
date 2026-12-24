# Benchmarks for the AsyncKeyedLock library

[Latest results](https://markciliavincenti.github.io/AsyncKeyedLockBenchmarks/) | [Previous HTML reports](https://markciliavincenti.github.io/AsyncKeyedLockBenchmarks/history/) | [GitHub Actions runs](https://github.com/MarkCiliaVincenti/AsyncKeyedLockBenchmarks/actions/workflows/dotnet.yml)

**Dictionary-based locks** &mdash; Each active key has its own lock, so unrelated keys can proceed independently. Tracking entries and cleaning them up costs time and memory, especially when many keys are active. Pooling can reduce allocations.

**Lock striping** &mdash; A key hashes to one of a fixed number of locks. This bounds lock storage and avoids managing per-key entries. Different keys can share a stripe and block one another. More stripes reduce collisions at the cost of more memory.

## How the benchmarks run

Each worker acquires every key once, for a total of 100,000 acquisitions per batch. With one worker there is no contention. With multiple workers, pairs start on the same key and visit the remaining keys in a reproducible shuffled order. The first lock holders wait until every worker has attempted its first acquisition.

| Distinct keys | Concurrent workers | Total acquisitions |
| ---: | ---: | ---: |
| 100,000 | 1 | 100,000 |
| 10,000 | 10 | 100,000 |
| 1,000 | 100 | 100,000 |
| 100 | 1,000 | 100,000 |

Each worker awaits the library's native lock method directly and uses `PoolingAsyncValueTaskMethodBuilder` to reduce allocations from the benchmark itself. BenchmarkDotNet measures the full batch, including starting the workers and waiting for them to finish. Setup prepares the key sequences and allocates the worker array once.

Twelve parallel GitHub Actions jobs cover these workloads with 0, 1 or 5 GUID reversals per acquisition. Each job runs the two strategies sequentially on the same VM. Dictionary benchmarks test both reused and newly allocated key strings. Striped benchmarks always reuse key strings. Each job runs 22 dictionary cases followed by 4 striped-suite cases. A thirteenth job runs the uncontended benchmarks.

Each table uses its first row as the time and allocation baseline (1.00). Compare ratios within a table because each strategy has its own baseline. Blue rows identify AsyncKeyedLock implementations. The Version column links to the resolved NuGet package. The two Stack Overflow implementations use local source.

## Uncontended

A single caller repeatedly acquires and releases one key that nobody else holds, with no work under the lock. This isolates the cost of the lock itself. The table covers every implementation listed below, both dictionary-based and striped, and reports time and allocations per acquire and release. The baseline is **AsyncKeyedLocker with pooling**.

## Dictionary-based locks

The baseline is **AsyncKeyedLocker with pooling**.

1. [AsyncKeyedLocker with pooling](https://github.com/MarkCiliaVincenti/AsyncKeyedLock)
2. [AsyncKeyedLocker without pooling](https://github.com/MarkCiliaVincenti/AsyncKeyedLock)
3. [AsyncDuplicateLock, Stephen Cleary's SO solution](https://stackoverflow.com/a/31194647)
4. [AsyncDuplicateLock, Theodor Zoulias' SO solution](https://stackoverflow.com/a/65256155)
5. [AsyncKeyedLock from CryptoHives.Threading](https://github.com/CryptoHives/Foundation)
6. [AsyncKeyLock by usercode](https://github.com/usercode/AsyncKeyLock)
7. [AsyncKeyLock from ImageSharp.Web](https://github.com/SixLabors/ImageSharp.Web)
8. [Dao.IndividualLock](https://github.com/OscarKoo/IndividualLock)
9. [KeyedSemaphoresDictionary from Keyed Semaphores](https://github.com/amoerie/keyed-semaphores)
10. [NeoSmart.Synchronization](https://github.com/neosmart/synchronization)
11. [Stl.Fusion.AsyncLockSet](https://github.com/servicetitan/Stl.Fusion)

## Lock striping

The baseline is **StripedAsyncKeyedLocker**.

1. [StripedAsyncKeyedLocker](https://github.com/MarkCiliaVincenti/AsyncKeyedLock)
2. [KeyedSemaphoresCollection from Keyed Semaphores](https://github.com/amoerie/keyed-semaphores)
3. [StripedAsyncLock from AsyncUtilities](https://github.com/i3arnon/AsyncUtilities)
4. [AsyncKeyedLock from CryptoHives.Threading](https://github.com/CryptoHives/Foundation) (per-key, not striped; included for comparison)
