using Typeshift.Tools.Performance.Measuring;

namespace Typeshift.Tools.Performance.Live;

// A tag at the end of each pair's question, the same for both variants of the pair: the prefix of every request stays
// the same, so a provider may cache it, while the last message differs from the run before. The sampler prepares a
// variant before each of its runs, A and B in turn, so two preparations make a pair
internal sealed class PairNonce
{
    private int _prepared;

    public string Tag(string question) => $"{question} [ref {(_prepared - 1) / 2}]";

    public Variant Counting(Variant variant) =>
        variant with
        {
            Prepare = async () =>
            {
                Interlocked.Increment(ref _prepared);
                if (variant.Prepare is { } prepare) await prepare();
            }
        };
}
