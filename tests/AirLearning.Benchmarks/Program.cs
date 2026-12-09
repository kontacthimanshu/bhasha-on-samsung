using BenchmarkDotNet.Configs;
using BenchmarkDotNet.Jobs;
using BenchmarkDotNet.Running;
using BenchmarkDotNet.Toolchains.InProcess.Emit;

// T178: dotnet run -c Release --project tests/AirLearning.Benchmarks -- --filter *
// Pass "--quick" for a short smoke run (in-process, few iterations).
var switcher = BenchmarkSwitcher.FromAssembly(typeof(AirLearning.Benchmarks.PxrBenchmarks).Assembly);
if (args.Contains("--quick"))
{
    var config = ManualConfig.Create(DefaultConfig.Instance)
        .AddJob(Job.ShortRun.WithToolchain(InProcessEmitToolchain.Instance))
        .WithOptions(ConfigOptions.DisableOptimizationsValidator);
    switcher.Run(args.Where(a => a != "--quick").ToArray(), config);
}
else switcher.Run(args);
