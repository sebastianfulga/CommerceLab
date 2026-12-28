using System.Reflection;
using Algolia.Search.Clients;
using Azure.Core;
using Azure.Identity;
using Azure.Messaging.EventHubs.Producer;
using Azure.Messaging.ServiceBus;
using Azure.Messaging.ServiceBus.Administration;
using Azure.Storage.Blobs;
using Azure.Storage.Queues;
using Braintree;
using CommerceLab.Application.Checkout;
using CommerceLab.Application.Content;
using CommerceLab.Application.Files;
using CommerceLab.Application.Integrations;
using CommerceLab.Application.Messaging;
using CommerceLab.Application.Payments;
using CommerceLab.Application.Search;
using CommerceLab.Application.Telemetry;
using CommerceLab.Infrastructure.Integrations.Algolia;
using CommerceLab.Infrastructure.Integrations.Avalara;
using CommerceLab.Infrastructure.Integrations.Azure;
using CommerceLab.Infrastructure.Integrations.Braintree;
using CommerceLab.Infrastructure.Integrations.Local;
using CommerceLab.Infrastructure.Integrations.Prismic;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace CommerceLab.Infrastructure.Integrations;

public static class IntegrationRegistration
{
    // One credential for the process: it caches its tokens.
    private static readonly Lazy<TokenCredential> AzureCredential = new(() => new DefaultAzureCredential());

    /// <summary>Loads secrets from Azure Key Vault when <c>KeyVault:Url</c> is set. "Algolia--ApiKey" maps to "Algolia:ApiKey".</summary>
    public static void AddKeyVaultWhenConfigured(this IConfigurationManager configuration)
    {
        if (configuration["KeyVault:Url"] is { Length: > 0 } url)
        {
            configuration.AddAzureKeyVault(new Uri(url), AzureCredential.Value);
        }
    }

    internal static void AddCommerceIntegrations(this IServiceCollection services, IConfiguration configuration)
    {
        var integrations = new IntegrationSet(services, configuration);

        AddSearch(integrations);
        AddPayments(integrations);
        AddAddressValidation(integrations);
        AddContent(integrations);
        AddCache(integrations);
        AddMessaging(integrations);
        AddFiles(integrations);
        AddTelemetry(integrations);

        integrations.Complete();
    }

    private static void AddSearch(IntegrationSet integrations) => integrations.Add(
        "Search", "Algolia", ["Algolia:ApplicationId", "Algolia:ApiKey"],
        services =>
        {
            services.AddSingleton(integrations.Bind<AlgoliaOptions>("Algolia"));
            services.AddSingleton<ISearchClient>(provider =>
            {
                var options = provider.GetRequiredService<AlgoliaOptions>();
                return new SearchClient(options.ApplicationId, options.ApiKey);
            });
            services.AddScoped<IProductSearch, AlgoliaProductSearch>();
            services.AddScoped<ICustomerSearch, AlgoliaCustomerSearch>();
        },
        services =>
        {
            services.AddScoped<IProductSearch, LocalProductSearch>();
            services.AddScoped<ICustomerSearch, LocalCustomerSearch>();
        });

    private static void AddPayments(IntegrationSet integrations) => integrations.Add(
        "Payments", "Braintree",
        ["Braintree:Environment", "Braintree:MerchantId", "Braintree:PublicKey", "Braintree:PrivateKey"],
        services =>
        {
            var options = integrations.Bind<BraintreeOptions>("Braintree");
            services.AddSingleton<IBraintreeGateway>(
                new BraintreeGateway(options.Environment, options.MerchantId, options.PublicKey, options.PrivateKey));
            services.AddSingleton<IPaymentGateway, BraintreePaymentGateway>();
        },
        services => services.AddSingleton<IPaymentGateway, LocalPaymentGateway>());

    private static void AddAddressValidation(IntegrationSet integrations) => integrations.Add(
        "Address validation", "Avalara AvaTax",
        ["Avalara:Environment", "Avalara:AccountId", "Avalara:LicenseKey"],
        services =>
        {
            services.AddSingleton(AvalaraAddressValidator.CreateClient(integrations.Bind<AvalaraOptions>("Avalara")));
            services.AddSingleton<IAddressValidator, AvalaraAddressValidator>();
        },
        services => services.AddSingleton<IAddressValidator, LocalAddressValidator>());

    private static void AddContent(IntegrationSet integrations) => integrations.Add(
        "Content", "Prismic", ["Prismic:Repository"],
        services =>
        {
            var options = integrations.Bind<PrismicOptions>("Prismic");
            if (!ContentIdentifier.IsValid(options.Repository))
            {
                throw new InvalidOperationException("Prismic:Repository must be the repository name, not a URL.");
            }

            services.AddSingleton(options);
            services.AddHttpClient<IContentClient, PrismicContentClient>(client =>
                    client.BaseAddress = new Uri($"https://{options.Repository}.cdn.prismic.io/api/v2/"))
                .AddStandardResilienceHandler();
        },
        services => services.AddSingleton<IContentClient, LocalContentClient>());

    private static void AddCache(IntegrationSet integrations) => integrations.Add(
        "Cache", "Redis", ["Redis:ConnectionString"],
        services => services.AddStackExchangeRedisCache(options =>
        {
            options.Configuration = integrations.Configuration["Redis:ConnectionString"];
            options.InstanceName = "commercelab:";
        }),
        services => services.AddDistributedMemoryCache(),
        localProvider: "Process memory");

    private static void AddMessaging(IntegrationSet integrations)
    {
        // Storage queues are the second choice: they work with the Azurite emulator.
        if (!integrations.IsServiceBusConfigured && integrations.IsStorageConfigured)
        {
            integrations.AddLive("Messaging", "Azure Storage Queues", services =>
            {
                var options = new QueueClientOptions { MessageEncoding = QueueMessageEncoding.Base64 };
                services.AddSingleton(integrations.Configuration["Storage:ConnectionString"] is { Length: > 0 } connectionString
                    ? new QueueServiceClient(connectionString, options)
                    : new QueueServiceClient(integrations.StorageUri("queue"), AzureCredential.Value, options));
                services.AddSingleton<IMessageBus, StorageQueueMessageBus>();
            });
            return;
        }

        integrations.Add(
            "Messaging", "Azure Service Bus", ["ServiceBus:ConnectionString"],
            services =>
            {
                if (integrations.Configuration["ServiceBus:ConnectionString"] is { Length: > 0 } connectionString)
                {
                    services.AddSingleton(_ => new ServiceBusClient(connectionString));
                    services.AddSingleton(_ => new ServiceBusAdministrationClient(connectionString));
                }
                else
                {
                    string host = integrations.Configuration["ServiceBus:Namespace"]!;
                    services.AddSingleton(_ => new ServiceBusClient(host, AzureCredential.Value));
                    services.AddSingleton(_ => new ServiceBusAdministrationClient(host, AzureCredential.Value));
                }

                services.AddSingleton<IMessageBus, ServiceBusMessageBus>();
            },
            services => services.AddSingleton<IMessageBus, LocalMessageBus>(),
            alternativeKey: "ServiceBus:Namespace");
    }

    private static void AddFiles(IntegrationSet integrations) => integrations.Add(
        "Files", "Azure Blob Storage", ["Storage:ConnectionString"],
        services =>
        {
            services.AddSingleton(integrations.Configuration["Storage:ConnectionString"] is { Length: > 0 } connectionString
                ? new BlobServiceClient(connectionString)
                : new BlobServiceClient(integrations.StorageUri("blob"), AzureCredential.Value));
            services.AddSingleton<IFileStorage, BlobFileStorage>();
        },
        services => services.AddSingleton<IFileStorage, LocalFileStorage>(),
        alternativeKey: "Storage:AccountName");

    private static void AddTelemetry(IntegrationSet integrations) => integrations.Add(
        "Telemetry", "Azure Event Hubs", ["EventHubs:ConnectionString", "EventHubs:Name"],
        services =>
        {
            string name = integrations.Configuration["EventHubs:Name"]!;
            string connectionString = integrations.Configuration["EventHubs:ConnectionString"]!;
            services.AddSingleton(_ => new EventHubProducerClient(connectionString, name));
            services.AddSingleton<ISensorPublisher, EventHubSensorPublisher>();
        },
        services => services.AddSingleton<ISensorPublisher, LocalSensorPublisher>());

    /// <summary>Collects the choice made for each capability and reports everything that is missing at once.</summary>
    private sealed class IntegrationSet(IServiceCollection services, IConfiguration configuration)
    {
        private readonly bool _allowLocal = configuration.GetValue<bool>("Integrations:AllowLocalFallbacks");
        private readonly List<IntegrationStatus> _statuses = [];
        private readonly List<string> _problems = [];

        public IConfiguration Configuration => configuration;

        public bool IsServiceBusConfigured => IsSet("ServiceBus:ConnectionString") || IsSet("ServiceBus:Namespace");

        public bool IsStorageConfigured => IsSet("Storage:ConnectionString") || IsSet("Storage:AccountName");

        public TOptions Bind<TOptions>(string section) => configuration.GetRequiredSection(section).Get<TOptions>()!;

        public Uri StorageUri(string service) =>
            new($"https://{configuration["Storage:AccountName"]}.{service}.core.windows.net");

        public void AddLive(string capability, string provider, Action<IServiceCollection> register)
        {
            register(services);
            _statuses.Add(new IntegrationStatus(capability, provider, IsLive: true));
        }

        /// <param name="alternativeKey">A setting that is enough on its own, such as a namespace used with a managed identity.</param>
        public void Add(
            string capability, string provider, string[] requiredKeys,
            Action<IServiceCollection> live, Action<IServiceCollection> local,
            string? alternativeKey = null, string localProvider = "Local stand-in")
        {
            string[] missing = [.. requiredKeys.Where(key => !IsSet(key))];

            if (missing.Length == 0 || (alternativeKey is not null && IsSet(alternativeKey)))
            {
                AddLive(capability, provider, live);
            }
            else if (missing.Length < requiredKeys.Length)
            {
                // Half a configuration is a mistake. A stand-in would hide it.
                _problems.Add($"{capability}: {string.Join(", ", missing)} missing, while other {provider} settings are present");
            }
            else if (_allowLocal)
            {
                local(services);
                _statuses.Add(new IntegrationStatus(capability, localProvider, IsLive: false));
            }
            else
            {
                string alternative = alternativeKey is null ? "" : $" (or {alternativeKey})";
                _problems.Add($"{capability}: set {string.Join(", ", missing)}{alternative}");
            }
        }

        /// <summary>Publishes the choices, or stops the start-up with the full list of what is missing.</summary>
        public void Complete()
        {
            if (_problems.Count > 0)
            {
                throw new InvalidOperationException(string.Join(
                    System.Environment.NewLine,
                    [
                        "Integrations are not configured.",
                        .. _problems.Select(problem => "  - " + problem),
                        "Set Integrations:AllowLocalFallbacks to true to use local stand-ins instead. Never do that in "
                        + "production: the payment stand-in accepts orders without charging anyone.",
                    ]));
            }

            services.AddSingleton<IReadOnlyList<IntegrationStatus>>(_statuses.AsReadOnly());
        }

        private bool IsSet(string key) => !string.IsNullOrWhiteSpace(configuration[key]);
    }

    /// <summary>Version sent to vendors that ask for a client name.</summary>
    internal static string ClientVersion { get; } =
        Assembly.GetExecutingAssembly().GetName().Version?.ToString(3) ?? "1.0.0";
}
