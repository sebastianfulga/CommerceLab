using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.Extensions.Options;
using Microsoft.OpenApi;

namespace CommerceLab.Api.Authentication;

public sealed class ApiKeyOptions : AuthenticationSchemeOptions
{
    public string ApiKey { get; set; } = "";
}

public static class ApiKeyAuthentication
{
    public const string SchemeName = "ApiKey";
    public const string HeaderName = "X-Api-Key";

    private const int MinimumKeyLength = 32;
    private const string DevelopmentKeyPrefix = "development-";

    public static void AddApiKeyAuthentication(this IHostApplicationBuilder builder)
    {
        bool isDevelopment = builder.Environment.IsDevelopment();

        builder.Services.AddAuthentication(SchemeName).AddScheme<ApiKeyOptions, ApiKeyHandler>(SchemeName, null);
        builder.Services.AddOptions<ApiKeyOptions>(SchemeName)
            .Configure<IConfiguration>((options, configuration) =>
                options.ApiKey = configuration["Authentication:ApiKey"] ?? "")
            .Validate(
                options => options.ApiKey.Length >= MinimumKeyLength,
                $"Authentication:ApiKey is missing or shorter than {MinimumKeyLength} characters.")
            .Validate(
                options => isDevelopment || !options.ApiKey.StartsWith(DevelopmentKeyPrefix, StringComparison.OrdinalIgnoreCase),
                "Authentication:ApiKey still holds the development key.")
            .ValidateOnStart();
    }
}

public sealed class ApiKeyHandler(IOptionsMonitor<ApiKeyOptions> options, ILoggerFactory logger, UrlEncoder encoder)
    : AuthenticationHandler<ApiKeyOptions>(options, logger, encoder)
{
    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (!Request.Headers.TryGetValue(ApiKeyAuthentication.HeaderName, out var provided))
        {
            return Task.FromResult(AuthenticateResult.NoResult());
        }

        // Hashing first gives both sides the same length, so the comparison takes the same time for every wrong key.
        bool isMatch = CryptographicOperations.FixedTimeEquals(Hash(provided.ToString()), Hash(Options.ApiKey));
        if (!isMatch)
        {
            return Task.FromResult(AuthenticateResult.Fail("The API key is not valid."));
        }

        var identity = new ClaimsIdentity([new Claim(ClaimTypes.Name, "api-client")], Scheme.Name);
        return Task.FromResult(AuthenticateResult.Success(
            new AuthenticationTicket(new ClaimsPrincipal(identity), Scheme.Name)));
    }

    private static byte[] Hash(string value) => SHA256.HashData(Encoding.UTF8.GetBytes(value));
}

/// <summary>Describes the API key in the OpenAPI document, so that the API reference can send it.</summary>
internal sealed class ApiKeySecurityTransformer : IOpenApiDocumentTransformer
{
    public Task TransformAsync(
        OpenApiDocument document, OpenApiDocumentTransformerContext context, CancellationToken cancellationToken)
    {
        document.Info.Title = "CommerceLab API";
        document.Components ??= new OpenApiComponents();
        document.Components.SecuritySchemes ??= new Dictionary<string, IOpenApiSecurityScheme>();
        document.Components.SecuritySchemes[ApiKeyAuthentication.SchemeName] = new OpenApiSecurityScheme
        {
            Type = SecuritySchemeType.ApiKey,
            In = ParameterLocation.Header,
            Name = ApiKeyAuthentication.HeaderName,
        };
        document.Security = [new OpenApiSecurityRequirement
        {
            [new OpenApiSecuritySchemeReference(ApiKeyAuthentication.SchemeName, document)] = [],
        }];
        return Task.CompletedTask;
    }
}
