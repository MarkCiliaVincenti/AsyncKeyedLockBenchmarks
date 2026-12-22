# Benchmarks for the AsyncKeyedLock library

[Latest results](https://markciliavincenti.github.io/AsyncKeyedLockBenchmarks/) | [Previous HTML reports](https://markciliavincenti.github.io/AsyncKeyedLockBenchmarks/history/) | [GitHub Actions runs](https://github.com/MarkCiliaVincenti/AsyncKeyedLockBenchmarks/actions/workflows/dotnet.yml)

Each worker acquires every key once. Workers start in pairs on the same key and visit the remaining keys in a reproducible shuffled order. The three workloads use 200 keys with 100 or 10,000 workers and 10,000 keys with 100 workers.

Nine parallel jobs cover these workloads with 0, 1 or 5 GUID reversals per acquisition. Each job tests reused key strings and newly allocated strings separately. The three AsyncKeyedLock implementations run first in each group, followed by the other implementations in alphabetical order.

Each table highlights all three AsyncKeyedLock implementations in blue. Time and allocation ratios use AsyncKeyedLocker with pooling as the baseline (1.00). The Version column links to the resolved NuGet package. The two Stack Overflow implementations use local source. Compare results within a table because runner performance varies.

## Solutions tested

1. [AsyncKeyedLocker with pooling](https://github.com/MarkCiliaVincenti/AsyncKeyedLock)
2. [AsyncKeyedLocker without pooling](https://github.com/MarkCiliaVincenti/AsyncKeyedLock)
3. [StripedAsyncKeyedLocker](https://github.com/MarkCiliaVincenti/AsyncKeyedLock)
4. [AsyncDuplicateLock, Stephen Cleary's SO solution](https://stackoverflow.com/a/31194647)
5. [AsyncDuplicateLock, Theodor Zoulias' SO solution](https://stackoverflow.com/a/65256155)
6. [AsyncKeyLock by usercode](https://github.com/usercode/AsyncKeyLock)
7. [AsyncKeyLock from ImageSharp.Web](https://github.com/SixLabors/ImageSharp.Web)
8. [Dao.IndividualLock](https://github.com/OscarKoo/IndividualLock)
9. [KeyedSemaphoresCollection from Keyed Semaphores](https://github.com/amoerie/keyed-semaphores)
10. [KeyedSemaphoresDictionary from Keyed Semaphores](https://github.com/amoerie/keyed-semaphores)
11. [NeoSmart.Synchronization](https://github.com/neosmart/synchronization)
12. [Stl.Fusion.AsyncLockSet](https://github.com/servicetitan/Stl.Fusion)
13. [StripedAsyncLock from AsyncUtilities](https://github.com/i3arnon/AsyncUtilities)
