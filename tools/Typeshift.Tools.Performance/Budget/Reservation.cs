using Typeshift.Tools.Performance.Configuration;

namespace Typeshift.Tools.Performance.Budget;

// The worst case of one request, held against the caps from before it is sent until its usage settles it at the
// prices of the model it names
internal sealed class Reservation(long inputTokens, long outputTokens, decimal eur, Prices? prices)
{
    public Prices? Prices => prices;

    public long InputTokens => inputTokens;

    public long OutputTokens => outputTokens;

    public decimal Eur => eur;

    // Set under the account's lock
    public bool Entered { get; set; }

    public bool Settled { get; set; }
}
