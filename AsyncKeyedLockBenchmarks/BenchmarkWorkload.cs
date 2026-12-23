using DeterministicGuids;
using System.Runtime.CompilerServices;

namespace AsyncKeyedLockBenchmarks
{
    internal sealed class BenchmarkWorkload
    {
        private readonly string[][] _workerKeys;
        private readonly ValueTask[] _workers;
        private readonly Func<string[], Task, ValueTask> _runWorker;
        private readonly int _guidReversals;
        private readonly bool _newStringPerLock;

        public BenchmarkWorkload((int NumberOfLocks, int Contention) setting, int guidReversals,
            Func<string[], Task, ValueTask> runWorker, bool newStringPerLock = false)
        {
            _guidReversals = guidReversals;
            _newStringPerLock = newStringPerLock;
            var (numberOfLocks, contention) = setting;
            var keys = Enumerable.Range(0, numberOfLocks).Select(i => i.ToString()).ToArray();
            var random = new Random(42);
            _runWorker = runWorker;
            _workers = new ValueTask[contention];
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

        public string GetKey(string key) => _newStringPerLock ? new string(key.AsSpan()) : key;

        public void Operation()
        {
            for (int i = 0; i < _guidReversals; i++)
            {
                var guid = DeterministicGuid.Create(DeterministicGuid.Namespaces.Events, i.ToString());
                var reversed = new string(guid.ToString().Reverse().ToArray());
                GC.KeepAlive(reversed);
            }
        }

        public ValueTask Run()
        {
            if (_workers.Length == 1)
            {
                return _runWorker(_workerKeys[0], Task.CompletedTask);
            }

            var start = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            for (int i = 0; i < _workers.Length; i++)
            {
                _workers[i] = _runWorker(_workerKeys[i], start.Task);
            }

            // Every worker has attempted its first lock. Release the holders together.
            start.SetResult();
            return WaitForWorkersAsync();
        }

        [AsyncMethodBuilder(typeof(PoolingAsyncValueTaskMethodBuilder))]
        private async ValueTask WaitForWorkersAsync()
        {
            // All workers are already running. Consume each ValueTask once, even on failure.
            List<Exception>? failures = null;
            for (int i = 0; i < _workers.Length; i++)
            {
                try
                {
                    await _workers[i].ConfigureAwait(false);
                }
                catch (Exception ex)
                {
                    (failures ??= []).Add(ex);
                }
                _workers[i] = default;
            }

            if (failures is not null)
            {
                throw new AggregateException(failures);
            }
        }
    }
}
