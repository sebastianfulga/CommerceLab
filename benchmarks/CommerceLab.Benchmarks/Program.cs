using BenchmarkDotNet.Running;

// All benchmarks:  dotnet run -c Release --project benchmarks/CommerceLab.Benchmarks -- --filter "*"
BenchmarkSwitcher.FromAssembly(typeof(Program).Assembly).Run(args);
