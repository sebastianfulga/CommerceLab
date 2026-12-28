---
name: benchmark-library
description: Compares a library's speed and memory allocations with the current choice or hand-written code using BenchmarkDotNet. Use when the user asks which library is faster or lighter.
argument-hint: "<library> [against what]"
---

Benchmark: $ARGUMENTS

1. Add a class in `benchmarks/CommerceLab.Benchmarks/`, following `MapperBenchmarks.cs`: `[MemoryDiagnoser]`, one `Baseline = true` per category, setup outside the measured method, return the result so it is not optimised away.
2. Make the comparison fair: same input, same output, each library configured as its documentation recommends. Add a check that all candidates produce the same result.
3. Smoke run first. Its numbers mean nothing:

   ```powershell
   dotnet run -c Release --project benchmarks/CommerceLab.Benchmarks -- --filter "*<Name>*" --job Dry
   ```

4. Real run, in the background because it takes minutes. Ask the user to leave the machine idle:

   ```powershell
   dotnet run -c Release --project benchmarks/CommerceLab.Benchmarks -- --filter "*<Name>*"
   ```

5. Report the table as printed (mean, error, ratio, allocated), the machine and runtime from its header, and whether the difference matters for this shop. A few nanoseconds rarely do next to a database or network call.

Results land in `BenchmarkDotNet.Artifacts/`, which git ignores.

Do not benchmark calls to a remote service with this: it measures the network and can run up a bill or hit rate limits.
