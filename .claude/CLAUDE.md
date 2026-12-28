# CommerceLab (Libraries.Platform)

A small shop on .NET 10 used to try out libraries in a realistic setting. See `README.md` for how to run it.

## Layout

Dependencies point inward: hosts → Infrastructure → Application → Domain.

- `src/CommerceLab.Domain`: entities, no dependencies.
- `src/CommerceLab.Application`: use cases and the interfaces they need. No vendor SDKs here.
- `src/CommerceLab.Infrastructure`: database, vendor adapters, local stand-ins. `Integrations/IntegrationRegistration.cs` chooses between them.
- `src/CommerceLab.{Api,Web,Worker,Functions,DataGenerator}`: hosts.
- `tests/`: unit and integration tests (xunit v3 on Microsoft.Testing.Platform, Moq).
- `benchmarks/`: BenchmarkDotNet.

## Commands

```powershell
dotnet build
dotnet test
dotnet test --project tests/CommerceLab.UnitTests --filter-class "*PrismicTests"
dotnet run -c Release --project benchmarks/CommerceLab.Benchmarks -- --filter "*"
docker compose up -d
```

## Rules

- Warnings are errors. A change is done when `dotnet build` and `dotnet test` pass.
- Package versions live only in `Directory.Packages.props`. A `.csproj` has `PackageReference` without `Version`.
- Commit the changed `packages.lock.json` files together with a package change.
- Every capability has a real provider and a local stand-in. The solution must run and test without any account.
- API endpoints are closed by default. A new public one must be added to the list in `ApiAccessTests`.
- Secrets go in user secrets or environment variables, never in `appsettings*.json`, code, tests or chat.
- Never call a live or production account. Payments use sandbox only.

## Who does what

The main session coordinates. It delegates to these agents in `.claude/agents/`:

| Agent | Use it for |
|---|---|
| `feature-developer` | Implementing a feature or wiring in a library |
| `code-reviewer` | Reviewing a diff. Read-only |
| `test-engineer` | Writing and running tests |

Use `/feature <description>` for work that spans several files or layers. Make small edits directly: a three-line fix does not need agents.

## Library skills

| Skill | What it does |
|---|---|
| `/vet-library <package>` | Licence, maintenance, vulnerabilities, before adding anything |
| `/try-library <package>` | The whole trial: vet, wire in, test, give a verdict |
| `/test-library <name>` | Tests for a library without needing an account |
| `/benchmark-library <name>` | Compare speed and allocations with the current choice |
