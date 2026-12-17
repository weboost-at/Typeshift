using System.Diagnostics.CodeAnalysis;

namespace Typeshift;

/// <summary>
/// The run an <see cref="IDefaultProviderResolver"/> names a provider for.
/// </summary>
public sealed class DefaultProviderRequest
{
    private readonly StoreId? _settingsId;

    internal DefaultProviderRequest(Agent agent, StoreId? settingsId)
    {
        Agent = agent;
        _settingsId = settingsId;
    }

    /// <summary>
    /// The agent of the run that asks: the one your code runs, or the one that answers its conversation in its place.
    /// On the raw path it is always the host's agent, since <c>ResolveOptionsAsync</c> asks before the conversation is
    /// read. Its sub-agents and the agents it hands off to take the same answer.
    /// </summary>
    public Agent Agent { get; }

    /// <summary>
    /// Reads the settings id the run's host was given with <c>WithSettingsId</c>, the id of a customer for example.
    /// </summary>
    /// <param name="id">The id, when the run has one of <typeparamref name="TId"/>.</param>
    /// <typeparam name="TId">The id's type, as <c>WithSettingsId</c> was given it.</typeparam>
    /// <returns>Whether the run has a settings id of that type; false without one, or with another type.</returns>
    public bool TryGetSettingsId<TId>([MaybeNullWhen(false)] out TId id) where TId : notnull =>
        StoreId.TryRead(_settingsId, out id);
}
