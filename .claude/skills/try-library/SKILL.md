---
name: try-library
description: Trials a new library or provider in this shop end to end - vet, add the package, wire it behind an interface with a local stand-in, test it and give a keep or drop verdict. Use when the user wants to try, evaluate or add a library.
argument-hint: "<package id> [what to use it for]"
---

Trial: $ARGUMENTS

## 1. Decide what it is for
Name the capability it serves and what does that job today. If the purpose is not clear from the request or the code, ask.

## 2. Vet
Run the `vet-library` skill. Stop and ask on **avoid**, or on a licence the user has to accept.

## 3. Isolate
Run `git status` and tell the user what is already uncommitted. Suggest a branch `try/<library>` and create it if they agree. A trial must be easy to throw away.

## 4. Add the package
- Add `<PackageVersion Include="..." Version="..." />` to the matching group in `Directory.Packages.props`.
- Add `<PackageReference Include="..." />`, with no version, to the one project that needs it. A vendor SDK belongs in `CommerceLab.Infrastructure`; a tool used only to compare belongs in `benchmarks/`.
- Run `dotnet restore`, then `dotnet package list --vulnerable --include-transitive`.

Restore updates the `packages.lock.json` files. Keep them.

## 5. Wire it in
Read the current API of this version (its README or docs) before writing code. Do not rely on memory of an older major.

A **provider** (something with an account or a server) goes behind an interface:

| Step | Where |
|---|---|
| Interface and records | `src/CommerceLab.Application/<Area>/` (reuse the existing one if it fits) |
| Adapter | `src/CommerceLab.Infrastructure/Integrations/<Vendor>/` |
| Local stand-in | `src/CommerceLab.Infrastructure/Integrations/Local/` |
| Options | `Integrations/IntegrationOptions.cs` |
| Selection | `Integrations/IntegrationRegistration.cs`, `integrations.Add(...)` with every required key |
| Docs | the provider table in `README.md` |

Replacing a provider: keep the old one until the user has seen the verdict.

A new **capability** also changes the status count in `IntegrationSelectionTests` and needs its keys in `Every_provider_can_be_configured_without_contacting_it`.

A **plain library** (mapping, validation, fake data) needs no stand-in: use it in one place, not everywhere.

## 6. Test
Run the `test-library` skill. Where speed matters, run `benchmark-library`.

## 7. Verdict
Report: keep or drop; what was easier and harder than the current choice; licence; new dependencies; test totals; what was never run against the real service. If the user drops it, list the files and branch to remove and wait for a yes before removing them.
