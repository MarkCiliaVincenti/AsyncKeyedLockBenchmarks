using BenchmarkDotNet.Running;

var benchmarks = BenchmarkSwitcher.FromAssembly(typeof(Program).Assembly);
if (args.Length == 0)
    benchmarks.RunAll();
else
    benchmarks.Run(args);
