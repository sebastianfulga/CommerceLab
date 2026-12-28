using System.ComponentModel.DataAnnotations;
using System.Security.Cryptography;
using CommerceLab.Application.Catalog;
using CommerceLab.Application.Integrations;
using CommerceLab.Infrastructure.Persistence;
using Microsoft.AspNetCore.Http.HttpResults;

namespace CommerceLab.Api.Endpoints;

public sealed record MigrationResponse(IReadOnlyList<string> AppliedMigrations);

internal static class AdministrationEndpoints
{
    private const string CodeCharacters = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";

    public static void MapAdministrationEndpoints(this RouteGroupBuilder api)
    {
        RouteGroupBuilder administration = api.MapGroup("/admin").WithTags("Administration");

        administration.MapGet("/integrations", (IReadOnlyList<IntegrationStatus> integrations) => TypedResults.Ok(integrations))
            .WithSummary("Show which integrations are live and which are local stand-ins");

        administration.MapPost("/catalog/refresh", RefreshAsync)
            .WithSummary("Clear the product cache and rebuild the search index");

        administration.MapPost("/database/migrate", MigrateAsync).WithSummary("Apply pending database migrations");

        administration.MapGet("/random-code", ([Range(4, 64)] int length = 10) =>
                TypedResults.Ok(RandomNumberGenerator.GetString(CodeCharacters, length)))
            .WithSummary("Create a random code from a cryptographic source");
    }

    private static async Task<Ok<CatalogRefreshResult>> RefreshAsync(CatalogService catalog, CancellationToken cancellationToken) =>
        TypedResults.Ok(await catalog.RefreshAsync(cancellationToken));

    private static async Task<Ok<MigrationResponse>> MigrateAsync(
        DatabaseInitializer database, CancellationToken cancellationToken) =>
        TypedResults.Ok(new MigrationResponse(await database.MigrateAsync(cancellationToken)));
}
