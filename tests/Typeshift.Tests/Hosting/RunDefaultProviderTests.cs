using Typeshift.Tests.Hosting.Support;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;

namespace Typeshift.Tests.Hosting;

// D92: a run asks the app's resolver at most once, however many of its agents take the default at the same time, and
// keeps no resolution that failed or was cancelled
public class RunDefaultProviderTests : UnitTestBase
{
    private readonly ResolvedProviders _provided = new();

    private readonly RunDefaultProvider _defaults = new(new ModelOnlyAgent(), settingsId: null);

    [Fact]
    public async Task Given_Two_Asks_At_Once_The_Resolver_Is_Asked_Once()
    {
        // Arrange
        using var services = Services(typeshift => typeshift.WithDefaultProviderResolver<GatedResolver>());
        var first = _defaults.GetAsync(services, Ct).AsTask();
        var second = _defaults.GetAsync(services, Ct).AsTask();

        // Act
        _provided.Gate.SetResult(Document());
        await Task.WhenAll(first, second).WaitAsync(Ct);

        // Assert
        _provided.Asks.Should().Be(1);
    }

    [Fact]
    public async Task Given_A_Resolution_That_Failed_The_Next_Ask_Asks_Again()
    {
        // Arrange
        using var services = Services(typeshift => typeshift.WithDefaultProviderResolver<GatedResolver>());
        _provided.Gate.SetException(new InvalidOperationException(FailingResolver.Reason));
        await Record.ExceptionAsync(() => _defaults.GetAsync(services, Ct).AsTask());
        _provided.Gate = Answered(Document());

        // Act
        var provider = await _defaults.GetAsync(services, Ct);

        // Assert
        provider.Should().Be(new ProviderDocument(Document()));
    }

    [Fact]
    public async Task Given_A_Resolution_That_Was_Cancelled_The_Next_Ask_Asks_Again()
    {
        // Arrange
        using var services = Services(typeshift => typeshift.WithDefaultProviderResolver<GatedResolver>());
        using var cancelled = new CancellationTokenSource();
        var first = _defaults.GetAsync(services, cancelled.Token).AsTask();
        await cancelled.CancelAsync();
        await Record.ExceptionAsync(() => first);
        _provided.Gate = Answered(Document());

        // Act
        var provider = await _defaults.GetAsync(services, Ct);

        // Assert
        provider.Should().Be(new ProviderDocument(Document()));
    }

    [Fact]
    public async Task Given_A_Waiter_Whose_Starter_Was_Cancelled_It_Asks_Again()
    {
        // Arrange
        using var services = Services(typeshift => typeshift.WithDefaultProviderResolver<GatedResolver>());
        using var cancelled = new CancellationTokenSource();
        var starter = _defaults.GetAsync(services, cancelled.Token).AsTask();
        var waiter = _defaults.GetAsync(services, Ct).AsTask();
        await cancelled.CancelAsync();
        await Record.ExceptionAsync(() => starter);

        // Act
        _provided.Gate.SetResult(Document());
        var provider = await waiter.WaitAsync(Ct);

        // Assert
        provider.Should().Be(new ProviderDocument(Document()));
        _provided.Asks.Should().Be(2);
    }

    [Fact]
    public async Task Given_No_Resolver_It_Returns_The_Default_Provider()
    {
        // Arrange
        using var services = Services(typeshift => typeshift.WithDefaultProvider(Vendor.Other));

        // Act
        var provider = await _defaults.GetAsync(services, Ct);

        // Assert
        provider.Should().Be(new ProviderId<Vendor>(Vendor.Other));
    }

    private ServiceProvider Services(Action<TypeshiftBuilder> register)
    {
        var services = new ServiceCollection();
        services.AddSingleton(_provided);
        register(services.AddTypeshift());

        return services.BuildServiceProvider();
    }

    private ChatProvider Document() => new() { Kind = "scripted", ApiKey = Data.Agent.Provider };

    private static TaskCompletionSource<ChatProvider?> Answered(ChatProvider document)
    {
        var gate = new TaskCompletionSource<ChatProvider?>(TaskCreationOptions.RunContinuationsAsynchronously);
        gate.SetResult(document);
        return gate;
    }
}
