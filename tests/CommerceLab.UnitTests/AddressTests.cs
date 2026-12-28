using Avalara.AvaTax.RestClient;
using CommerceLab.Application.Checkout;
using CommerceLab.Domain;
using CommerceLab.Infrastructure.Integrations.Avalara;
using CommerceLab.Infrastructure.Integrations.Local;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace CommerceLab.UnitTests;

public sealed class AddressTests
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task The_same_address_is_looked_up_once()
    {
        Mock<IAddressValidator> validator = CreateValidator(AddressValidationResult.Valid);
        var verifier = new AddressVerifier(validator.Object, TestData.CreateCache());

        Assert.True((await verifier.VerifyAsync(TestData.Address, Token)).IsValid);
        Assert.True((await verifier.VerifyAsync(TestData.Address with { City = " New York ", CountryCode = "us" }, Token)).IsValid);

        validator.Verify(v => v.ValidateAsync(It.IsAny<Address>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task An_outage_is_not_remembered()
    {
        Mock<IAddressValidator> validator = CreateValidator(AddressValidationResult.Unavailable);
        var verifier = new AddressVerifier(validator.Object, TestData.CreateCache());

        await verifier.VerifyAsync(TestData.Address, Token);
        await verifier.VerifyAsync(TestData.Address, Token);

        validator.Verify(v => v.ValidateAsync(It.IsAny<Address>(), It.IsAny<CancellationToken>()), Times.Exactly(2));
    }

    [Fact]
    public void Cache_keys_differ_per_address_and_hide_it()
    {
        string key = AddressVerifier.CreateCacheKey(TestData.Address);

        Assert.NotEqual(key, AddressVerifier.CreateCacheKey(TestData.Address with { Line2 = "Apt 2" }));
        Assert.DoesNotContain("Main", key, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData("US", "10001", "NY", true)]
    [InlineData("US", "10001-1234", "NY", true)]
    [InlineData("US", "1000", "NY", false)]
    [InlineData("US", "10001", null, false)]
    [InlineData("US", "10001\n", "NY", false)]
    [InlineData("CA", "M5H 2N2", "ON", true)]
    [InlineData("GB", "EC1A 1BB", null, true)]
    [InlineData("RO", "010011", null, true)]
    [InlineData("RO", "10011", null, false)]
    [InlineData("XX", "10001", null, false)]
    public async Task The_local_validator_checks_the_shape(string country, string postalCode, string? state, bool isValid)
    {
        Address address = TestData.Address with { CountryCode = country, PostalCode = postalCode, State = state };

        Assert.Equal(isValid, (await new LocalAddressValidator().ValidateAsync(address, Token)).IsValid);
    }

    [Fact]
    public async Task Avalara_accepts_a_resolved_address() =>
        Assert.True((await ValidateWithAvalaraAsync(new AddressResolutionModel { validatedAddresses = [new ValidatedAddressInfo()] })).IsValid);

    [Fact]
    public async Task Avalara_errors_are_shown_to_the_customer()
    {
        AddressValidationResult result = await ValidateWithAvalaraAsync(new AddressResolutionModel
        {
            messages = [new AvaTaxMessage { severity = "Error", summary = "The address number is out of range" }],
            validatedAddresses = [new ValidatedAddressInfo()],
        });

        Assert.False(result.IsValid);
        Assert.Equal(["The address number is out of range"], result.Messages);
    }

    [Fact]
    public async Task Avalara_without_a_match_is_invalid()
    {
        AddressValidationResult result = await ValidateWithAvalaraAsync(new AddressResolutionModel { validatedAddresses = [] });

        Assert.False(result.IsValid);
        Assert.True(result.ServiceAvailable);
    }

    [Fact]
    public async Task Avalara_without_a_response_is_an_outage() =>
        Assert.False((await ValidateWithAvalaraAsync(null)).ServiceAvailable);

    [Fact]
    public async Task Avalara_failures_do_not_leak_details()
    {
        var client = new Mock<IAvaTaxClient>();
        client.Setup(c => c.ResolveAddressPostAsync(It.IsAny<AddressValidationInfo>()))
            .ThrowsAsync(new HttpRequestException("internal detail"));

        AddressValidationResult result = await new AvalaraAddressValidator(client.Object, NullLogger<AvalaraAddressValidator>.Instance)
            .ValidateAsync(TestData.Address, Token);

        Assert.False(result.ServiceAvailable);
        Assert.DoesNotContain("internal detail", string.Concat(result.Messages), StringComparison.Ordinal);
    }

    private static Mock<IAddressValidator> CreateValidator(AddressValidationResult result)
    {
        var validator = new Mock<IAddressValidator>();
        validator.Setup(v => v.ValidateAsync(It.IsAny<Address>(), It.IsAny<CancellationToken>())).ReturnsAsync(result);
        return validator;
    }

    private static Task<AddressValidationResult> ValidateWithAvalaraAsync(AddressResolutionModel? response)
    {
        var client = new Mock<IAvaTaxClient>();
        client.Setup(c => c.ResolveAddressPostAsync(It.IsAny<AddressValidationInfo>())).ReturnsAsync(response!);
        return new AvalaraAddressValidator(client.Object, NullLogger<AvalaraAddressValidator>.Instance)
            .ValidateAsync(TestData.Address, Token);
    }
}
