using DeterministicGuids;

namespace AsyncKeyedLockBenchmarks
{
    internal sealed class BenchmarkWorkload
    {
        private readonly string[][] _workerKeys;
        private readonly int _guidReversals;
        private readonly bool _newStringPerLock;

        public BenchmarkWorkload((int NumberOfLocks, int Contention) setting, int guidReversals, bool newStringPerLock = false)
        {
            _guidReversals = guidReversals;
            _newStringPerLock = newStringPerLock;
            var (numberOfLocks, contention) = setting;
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
            for (int i = 0; i < _guidReversals; i++)
            {
                var guid = DeterministicGuid.Create(DeterministicGuid.Namespaces.Events, i.ToString());
                var reversed = new string(guid.ToString().Reverse().ToArray());
                GC.KeepAlive(reversed);
            }
        }

        public Task Run<TReleaser>(Func<string, ValueTask<TReleaser>> acquire)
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
                    var key = _newStringPerLock ? new string(keys[i].AsSpan()) : keys[i];
                    using var releaser = await acquire(key).ConfigureAwait(false);
                    if (i == 0)
                    {
                        await start.Task.ConfigureAwait(false);
                    }
                    Operation();
                }
            }
        }
    }
}
