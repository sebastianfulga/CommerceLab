using CommerceLab.Application.Integrations;
using CommerceLab.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace CommerceLab.UnitTests;

public sealed class IntegrationSelectionTests
{
    [Fact]
    public void Missing_settings_stop_the_start_and_are_all_named()
    {
        var exception = Assert.Throws<InvalidOperationException>(() => Build([]));

        Assert.Contains("Algolia:ApiKey", exception.Message, StringComparison.Ordinal);
        Assert.Contains("Braintree:MerchantId", exception.Message, StringComparison.Ordinal);
        Assert.Contains("ServiceBus:ConnectionString", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Stand_ins_are_used_only_when_allowed()
    {
        IReadOnlyList<IntegrationStatus> statuses = Build(new() { ["Integrations:AllowLocalFallbacks"] = "true" });

        Assert.Equal(8, statuses.Count);
        Assert.All(statuses, status => Assert.False(status.IsLive));
    }

    [Fact]
    public void Half_a_configuration_fails_even_when_stand_ins_are_allowed()
    {
        var exception = Assert.Throws<InvalidOperationException>(() => Build(new()
        {
            ["Integrations:AllowLocalFallbacks"] = "true",
            ["Algolia:ApplicationId"] = "app",
        }));

        Assert.Contains("Algolia:ApiKey", exception.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("Payments", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Storage_queues_are_used_when_there_is_no_service_bus()
    {
        IReadOnlyList<IntegrationStatus> statuses = Build(new()
        {
            ["Integrations:AllowLocalFallbacks"] = "true",
            ["Storage:ConnectionString"] = "UseDevelopmentStorage=true",
        });

        Assert.Contains(new IntegrationStatus("Messaging", "Azure Storage Queues", true), statuses);
        Assert.Contains(new IntegrationStatus("Files", "Azure Blob Storage", true), statuses);
    }

    [Fact]
    public void Every_provider_can_be_configured_without_contacting_it()
    {
        IReadOnlyList<IntegrationStatus> statuses = Build(new()
        {
            ["Algolia:ApplicationId"] = "app",
            ["Algolia:ApiKey"] = "key",
            ["Braintree:Environment"] = "sandbox",
            ["Braintree:MerchantId"] = "merchant",
            ["Braintree:PublicKey"] = "public",
            ["Braintree:PrivateKey"] = "private",
            ["Avalara:Environment"] = "Sandbox",
            ["Avalara:AccountId"] = "123",
            ["Avalara:LicenseKey"] = "license",
            ["Prismic:Repository"] = "sample",
            ["Redis:ConnectionString"] = "localhost:1",
            ["ServiceBus:Namespace"] = "sample.servicebus.windows.net",
            ["Storage:AccountName"] = "sample",
            ["EventHubs:ConnectionString"] = "Endpoint=sb://sample.servicebus.windows.net/;SharedAccessKeyName=x;SharedAccessKey=eA==",
            ["EventHubs:Name"] = "readings",
        });

        Assert.Equal(8, statuses.Count);
        Assert.All(statuses, status => Assert.True(status.IsLive));
    }

    private static IReadOnlyList<IntegrationStatus> Build(Dictionary<string, string?> settings)
    {
        HostApplicationBuilder builder = Host.CreateEmptyApplicationBuilder(new HostApplicationBuilderSettings
        {
            Args = [.. settings.Select(setting => $"--{setting.Key}={setting.Value}"), "--ConnectionStrings:CommerceLab=Data Source=:memory:"],
        });
        builder.AddCommerceLab();

        // ValidateOnBuild constructs nothing, but proves that every service can be resolved.
        using var provider = builder.Services.BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true, ValidateScopes = true });
        return provider.GetRequiredService<IReadOnlyList<IntegrationStatus>>();
    }
}
