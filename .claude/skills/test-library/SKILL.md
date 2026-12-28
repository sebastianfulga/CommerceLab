---
name: test-library
description: Writes tests for a library or provider adapter in this repo without needing a real account - stubbed HTTP, mocked SDK interfaces, registration checks and emulators. Use when testing a new or changed integration.
argument-hint: "<library or adapter>"
---

Test: $ARGUMENTS

Read the adapter and the closest existing test first. Pick the lowest level that proves the behaviour, and copy its pattern.

| Situation | How | Example to copy |
|---|---|---|
| Adapter takes an `HttpClient` | Stub `HttpMessageHandler`, assert on the requests and the parsing | `tests/CommerceLab.UnitTests/PrismicTests.cs` |
| SDK exposes interfaces or virtual members | Moq, including the refused and not-found answers | `tests/CommerceLab.UnitTests/BraintreeTests.cs` |
| Registration and settings | All keys, no keys, half the keys | `tests/CommerceLab.UnitTests/IntegrationSelectionTests.cs` |
| Stand-in behaviour | Test it directly: it must behave like the provider | `tests/CommerceLab.UnitTests/LocalMessageBusTests.cs` |
| An emulator or container exists | Opt in with an environment variable, `Assert.SkipWhen` otherwise | `tests/CommerceLab.IntegrationTests/AzureStorageTests.cs` |
| New endpoint | `ApiFactory` or `WebFactory` | `tests/CommerceLab.IntegrationTests/ApiAccessTests.cs` |

If the SDK can be neither stubbed nor mocked, hand it an `HttpClient` or wrap the few calls you use, and say that you did.

## Cases to cover
Success; the provider refuses; not found; a failing or slow call; input that could change a query or path; cancellation where the adapter passes a token.

## Run
```powershell
dotnet test --project tests/CommerceLab.UnitTests --filter-class "*<Name>Tests"
dotnet test
```

For emulator tests:

```powershell
docker compose up -d
$env:COMMERCELAB_TEST_STORAGE = "UseDevelopmentStorage=true"; dotnet test
```

A new emulator goes into `compose.yaml`, bound to `127.0.0.1`.

## Real service
Only when the user asks and has set sandbox keys themselves in user secrets or environment variables. Never ask for a key in chat, print one or write one to a file. Never use production, and never make a real charge.

Report totals, what was skipped, and say plainly that mocked tests do not prove the real service accepts these calls.
