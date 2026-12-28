using CommerceLab.Api.Authentication;
using CommerceLab.Web;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;

namespace CommerceLab.IntegrationTests;

/// <summary>
/// Starts a host in Development with the local stand-ins and its own temporary database.
/// Both hosts have a class called Program, so each factory names another type of its assembly.
/// </summary>
public abstract class HostFactory<TMarker> : WebApplicationFactory<TMarker>
    where TMarker : class
{
    private readonly string _databasePath = Path.Combine(Path.GetTempPath(), $"commercelab-test-{Guid.NewGuid():N}.db");

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.UseSetting("Logging:LogLevel:Default", "Warning");
        builder.UseSetting("ConnectionStrings:CommerceLab", $"Data Source={_databasePath}");
    }

    public override async ValueTask DisposeAsync()
    {
        await base.DisposeAsync();
        SqliteConnection.ClearAllPools();
        foreach (string suffix in new[] { "", "-wal", "-shm" })
        {
            File.Delete(_databasePath + suffix);
        }

        GC.SuppressFinalize(this);
    }
}

public sealed class ApiFactory : HostFactory<ApiKeyOptions>
{
    public const string ApiKey = "integration-test-key-integration-test-key";

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        builder.UseSetting("Authentication:ApiKey", ApiKey);
    }

    public HttpClient CreateClientWithKey(string key = ApiKey)
    {
        HttpClient client = CreateClient();
        client.DefaultRequestHeaders.Add(ApiKeyAuthentication.HeaderName, key);
        return client;
    }
}

/// <summary>
/// The API with production settings. The stand-ins are allowed only to reach the check under test without real
/// accounts. A test passes one setting to override.
/// </summary>
public sealed class ProductionApiFactory(string? key = null, string? value = null) : HostFactory<ApiKeyOptions>
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        builder.UseEnvironment("Production");
        builder.UseSetting("Integrations:AllowLocalFallbacks", "true");
        builder.UseSetting("Authentication:ApiKey", ApiFactory.ApiKey);
        if (key is not null)
        {
            builder.UseSetting(key, value);
        }
    }
}

public sealed class WebFactory : HostFactory<CartCookie>;
