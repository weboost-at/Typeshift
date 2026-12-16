namespace Typeshift;

// D92: the app's one class that names the provider of a run that names none, such as the account of the customer a
// request is for; asked once for a run, from its scope
/// <summary>
/// Names the provider document of each run that names no provider at its call site, in the agent's settings or in its
/// code, such as the account of the customer a request is for. Register yours with
/// <c>AddTypeshift().WithDefaultProviderResolver&lt;TResolver&gt;()</c>. Typeshift resolves it from the services of the
/// run, so it may read what the run's scope holds, and asks it at most once for a run: the run's sub-agents, the agents
/// it hands off to and its summary take the same answer where they name no provider. Your
/// <see cref="IChatProviderConnector"/> turns the document into a client, kept for every equal document.
/// More in the guide:
/// <see href="https://weboost-at.github.io/Typeshift/guide/models#a-default-provider-per-run">A default provider per
/// run</see>.
/// </summary>
public interface IDefaultProviderResolver
{
    /// <summary>
    /// Returns the provider document of the run, or null to leave the run to the default provider: the key
    /// <c>WithDefaultProvider</c> names, or else the client registered for every agent. An exception fails the run
    /// before it stores anything.
    /// </summary>
    /// <param name="request">The run that asks: its agent and its settings id.</param>
    /// <param name="cancellationToken">Cancels the run.</param>
    /// <returns>The document, or null for the default provider.</returns>
    ValueTask<ChatProvider?> ResolveAsync(DefaultProviderRequest request, CancellationToken cancellationToken);
}
