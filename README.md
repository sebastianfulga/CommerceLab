# CommerceLab (Libraries.Platform)

CommerceLab, also called Libraries.Platform, is a small shop built to try out libraries in a realistic setting. Search, address checks, payments, content, caching, messaging, files and telemetry each sit behind an interface with two implementations: the real provider and a local stand-in. The solution therefore runs without any account, and you can switch one capability at a time to the real thing.

## Run it

You need the [.NET SDK](https://dotnet.microsoft.com/download) 10 or later.

```powershell
dotnet run --project src/CommerceLab.Web
```

```powershell
dotnet run --project src/CommerceLab.Api
```

The shop opens at http://localhost:5031. The API reference opens at http://localhost:5186/scalar.

In Development each host creates and fills a SQLite database in `%LOCALAPPDATA%\CommerceLab` (`~/.local/share/CommerceLab` on Linux). Delete that folder to start over.

## Projects

| Project | What it is |
|---|---|
| `src/CommerceLab.Domain` | Products, carts, orders. No dependencies. |
| `src/CommerceLab.Application` | Use cases and the interfaces they need |
| `src/CommerceLab.Infrastructure` | Database, vendor SDKs, local stand-ins, and the choice between them |
| `src/CommerceLab.Api` | HTTP API (minimal APIs, API key, OpenAPI) |
| `src/CommerceLab.Web` | The shop (MVC, Bootstrap) |
| `src/CommerceLab.Worker` | Reads the order queue and syncs the search index |
| `src/CommerceLab.Functions` | Azure Functions, isolated worker |
| `src/CommerceLab.DataGenerator` | Sends invented sensor readings to the console, Table Storage or Event Hubs |
| `benchmarks/CommerceLab.Benchmarks` | Hand-written mapping, Mapster and AutoMapper compared |
| `tests/` | Unit tests, and integration tests that start the API and the shop |

Dependencies point inward: hosts → Infrastructure → Application → Domain.

## Switch a capability to the real provider

Set all of its keys. A stand-in is used only when none of them is set and `Integrations:AllowLocalFallbacks` is `true`, as it is in Development. Half a configuration stops the start with a message. The home page of the shop and `GET /api/admin/integrations` show what is in use.

| Capability | Provider | Settings |
|---|---|---|
| Search | Algolia | `Algolia:ApplicationId`, `Algolia:ApiKey`, optional `Algolia:IndexPrefix` |
| Payments | Braintree | `Braintree:Environment`, `Braintree:MerchantId`, `Braintree:PublicKey`, `Braintree:PrivateKey` |
| Address validation | Avalara AvaTax | `Avalara:Environment`, `Avalara:AccountId`, `Avalara:LicenseKey` |
| Content | Prismic | `Prismic:Repository`, optional `Prismic:AccessToken` |
| Cache | Redis | `Redis:ConnectionString` |
| Messaging | Azure Service Bus | `ServiceBus:Namespace` (managed identity) or `ServiceBus:ConnectionString` |
| Messaging | Azure Storage Queues | the storage settings below, when there is no Service Bus |
| Files | Azure Blob Storage | `Storage:AccountName` (managed identity) or `Storage:ConnectionString` |
| Telemetry | Azure Event Hubs | `EventHubs:ConnectionString`, `EventHubs:Name` |

Keep secrets out of `appsettings.json`. During development use user secrets:

```powershell
dotnet user-secrets --project src/CommerceLab.Api set "Algolia:ApiKey" "<key>"
```

On a server, use environment variables (`Algolia__ApiKey`), or set `KeyVault:Url` to load them from Azure Key Vault (`Algolia--ApiKey`).

After you configure Algolia, fill its indexes with `POST /api/admin/catalog/refresh` or by starting the worker.

### Redis and Azure Storage on your own machine

```powershell
docker compose up -d
```

```powershell
$env:Storage__ConnectionString = "UseDevelopmentStorage=true"; $env:Redis__ConnectionString = "localhost:6379"
```

Start the hosts from the same terminal. The worker then receives the orders you place in the shop. With the in-memory stand-ins it cannot, because every process has its own memory.

## API access

Endpoints are closed unless they are marked as public. Closed ones need the header `X-Api-Key`. The Development key is in `src/CommerceLab.Api/appsettings.Development.json`; other environments refuse it and need their own `Authentication:ApiKey` of at least 32 characters.

## Tests and benchmarks

```powershell
dotnet test
```

The Azure Storage tests are skipped unless `COMMERCELAB_TEST_STORAGE` is set to `UseDevelopmentStorage=true` while Azurite runs.

```powershell
dotnet run -c Release --project benchmarks/CommerceLab.Benchmarks -- --filter "*"
```

## Change the database

```powershell
dotnet tool restore
```

```powershell
dotnet ef migrations add <Name> --project src/CommerceLab.Infrastructure --startup-project src/CommerceLab.Infrastructure --output-dir Persistence/Migrations
```

Development applies migrations at start-up. Elsewhere, call `POST /api/admin/database/migrate` after deploying; `/health/ready` reports unhealthy until then.

## Containers

```powershell
docker build -f src/CommerceLab.Web/Dockerfile -t commercelab-web .
```

Images start in Production, so pass real settings, and mount a volume for the database: `ConnectionStrings__CommerceLab="Data Source=/data/commercelab.db"`.

## Before using this for a real shop

- SQLite suits one server. For more, switch `UseSqlite` to a server database and create new migrations.
- Behind a reverse proxy, set `ASPNETCORE_FORWARDEDHEADERS_ENABLED=true`. Otherwise the HTTPS redirect and the API's rate limit per client see only the proxy.
- More than one instance of the shop needs shared ASP.NET Core Data Protection keys, or forms fail on the other instance.
- Tax is one flat rate (`Checkout:TaxRate`).
- An order whose charge got no answer stays in `AwaitingPayment`. Someone has to compare it with the payment provider.
- The checkout page offers Braintree's test payments. Real cards need Braintree's Drop-in form in the browser.
- AutoMapper, used only in the benchmarks, has a dual licence: reciprocal open source or commercial. Read it before you use AutoMapper elsewhere.
