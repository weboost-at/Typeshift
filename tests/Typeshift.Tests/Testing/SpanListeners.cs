namespace Typeshift.Tests.Testing;

// Every listener of a source samples each of its spans, so a test that reads how a span was sampled runs beside no
// other test, whose listener would record it
public static class SpanListeners
{
    public const string Collection = "SpanListeners";
}

[CollectionDefinition(SpanListeners.Collection, DisableParallelization = true)]
public sealed class SpanListenersCollection;
