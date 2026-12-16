using Typeshift.Tests.Hosting.Support;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;

namespace Typeshift.Tests.Registration;

// D63, D88, D92: the default provider, the connector and the resolver are each one choice of the app's, so a second
// call that names another throws, as a second store for one interface does
public class ProviderRegistrationTests : UnitTestBase
{
    [Fact]
    public void Given_A_Second_Default_Provider_Of_Another_Key_The_Chain_Throws_Naming_Both()
    {
        // Arrange
        var typeshift = new ServiceCollection().AddTypeshift().WithDefaultProvider(Data.Agent.Provider);

        // Act
        var register = () => typeshift.WithDefaultProvider(Vendor.Other);

        // Assert
        register.Should().Throw<InvalidOperationException>().WithMessage(
            "WithDefaultProvider('Other') names a second default provider, and "
            + $"'{Data.Agent.Provider}' is the default provider already: the default serves every run that names no "
            + "provider, so name it once.");
    }

    [Fact]
    public void Given_The_Same_Default_Provider_Twice_The_Chain_Keeps_It()
    {
        // Arrange
        var typeshift = new ServiceCollection().AddTypeshift().WithDefaultProvider(Data.Agent.Provider);

        // Act
        var register = () => typeshift.WithDefaultProvider(Data.Agent.Provider);

        // Assert
        register.Should().NotThrow();
    }

    [Fact]
    public void Given_A_Second_Provider_Connector_Of_Another_Type_The_Chain_Throws_Naming_Both()
    {
        // Arrange
        var typeshift = new ServiceCollection().AddTypeshift().WithProviderConnector<CountingConnector>();

        // Act
        var register = () => typeshift.WithProviderConnector<FailingConnector>();

        // Assert
        register.Should().Throw<InvalidOperationException>().WithMessage(
            "WithProviderConnector<FailingConnector>() names a second provider connector, and CountingConnector is "
            + "registered as the IChatProviderConnector already: an app has one connector, which may switch on the "
            + "document's Kind. Register one of them.");
    }

    [Fact]
    public void Given_A_Connector_The_App_Registered_Itself_The_Chains_Other_Connector_Throws()
    {
        // Arrange
        var services = new ServiceCollection();
        services.AddScoped<IChatProviderConnector, CountingConnector>();

        // Act
        var register = () => services.AddTypeshift().WithProviderConnector<FailingConnector>();

        // Assert
        register.Should().Throw<InvalidOperationException>().WithMessage("*and CountingConnector is registered*");
    }

    [Fact]
    public void Given_The_Same_Provider_Connector_Twice_It_Is_Registered_Once()
    {
        // Arrange
        var services = new ServiceCollection();

        // Act
        services.AddTypeshift().WithProviderConnector<CountingConnector>().WithProviderConnector<CountingConnector>();

        // Assert
        services.Where(service => service.ServiceType == typeof(IChatProviderConnector)).Should().ContainSingle();
    }

    [Fact]
    public void Given_A_Second_Default_Provider_Resolver_Of_Another_Type_The_Chain_Throws_Naming_Both()
    {
        // Arrange
        var typeshift = new ServiceCollection().AddTypeshift().WithDefaultProviderResolver<DocumentResolver>();

        // Act
        var register = () => typeshift.WithDefaultProviderResolver<NoneResolver>();

        // Assert
        register.Should().Throw<InvalidOperationException>().WithMessage(
            "WithDefaultProviderResolver<NoneResolver>() names a second default provider resolver, and "
            + "DocumentResolver is registered as the IDefaultProviderResolver already: an app has one resolver. "
            + "Register one of them.");
    }

    [Fact]
    public void Given_A_Resolver_The_App_Registered_Itself_The_Chains_Other_Resolver_Throws()
    {
        // Arrange
        var services = new ServiceCollection();
        services.AddScoped<IDefaultProviderResolver, DocumentResolver>();

        // Act
        var register = () => services.AddTypeshift().WithDefaultProviderResolver<NoneResolver>();

        // Assert
        register.Should().Throw<InvalidOperationException>().WithMessage("*and DocumentResolver is registered*");
    }

    [Fact]
    public void Given_The_Same_Default_Provider_Resolver_Twice_It_Is_Registered_Once()
    {
        // Arrange
        var services = new ServiceCollection();

        // Act
        services.AddTypeshift()
            .WithDefaultProviderResolver<DocumentResolver>()
            .WithDefaultProviderResolver<DocumentResolver>();

        // Assert
        services.Where(service => service.ServiceType == typeof(IDefaultProviderResolver)).Should().ContainSingle();
    }

    [Fact]
    public void Given_A_Default_Provider_Resolver_It_Is_Registered_Scoped()
    {
        // Arrange
        var services = new ServiceCollection();

        // Act
        services.AddTypeshift().WithDefaultProviderResolver<DocumentResolver>();

        // Assert
        services.Single(service => service.ServiceType == typeof(IDefaultProviderResolver))
            .Lifetime
            .Should()
            .Be(ServiceLifetime.Scoped);
    }

    [Fact]
    public void Given_A_Default_Provider_And_A_Resolver_The_Chain_Keeps_Both()
    {
        // Arrange
        var services = new ServiceCollection();

        // Act
        services.AddTypeshift().WithDefaultProvider(Data.Agent.Provider).WithDefaultProviderResolver<NoneResolver>();

        // Assert
        services.Should().Contain(service => service.ServiceType == typeof(IDefaultProviderResolver));
        services.Select(service => service.ImplementationInstance)
            .OfType<TypeshiftOptions>()
            .Single()
            .DefaultProvider
            .Should()
            .Be(new ProviderId<string>(Data.Agent.Provider));
    }
}
