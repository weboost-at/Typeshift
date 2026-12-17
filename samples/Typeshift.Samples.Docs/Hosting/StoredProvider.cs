namespace Typeshift.Samples.Hosting;

// begin-snippet: provider-document
// A provider document: a record your app keeps in its own storage, with the members it needs
internal sealed record StoredProvider(Guid Id, int Owner) : ChatProvider;
// end-snippet

// Your app's own storage of provider documents, such as a table whose keys are encrypted at rest
internal interface IStoredProviders
{
    Task<StoredProvider> LoadAsync(int owner, CancellationToken ct);
}

// The document of the sample's owner, whose key is no key: a client built with it calls nobody until a run does
internal sealed class SampleStoredProviders : IStoredProviders
{
    public Task<StoredProvider> LoadAsync(int owner, CancellationToken ct) =>
        Task.FromResult(new StoredProvider(Guid.Parse("01965f2e-7a3c-7d40-9b1e-6c2f4a8d0e51"), owner)
        {
            Kind = "openai",
            Name = $"OpenAI of owner {owner}",
            ApiKey = $"sk-not-a-key-of-owner-{owner}",
            Model = "gpt-5-mini"
        });
}
