using System.Globalization;
using Microsoft.Extensions.AI;
using Typeshift.Tools.Performance.Configuration;

namespace Typeshift.Tools.Performance.Budget;

// The caps of one invocation over what the ledger holds already. A request reserves its worst case under the lock
// before it waits for a slot, so concurrent reservations never sum past a cap, and its settle replaces the
// reservation with the usage the provider reported, or charges the reservation when there is none
internal sealed class BudgetAccount(Caps caps, LedgerTotals lifetime, Action<BudgetTotals>? onSettled = null)
{
    private readonly Lock _gate = new();
    private readonly SemaphoreSlim _inFlight = new(caps.Concurrency, caps.Concurrency);
    private long _reservedInput;
    private long _reservedOutput;
    private decimal _reservedEur;
    private int _reservedRequests;
    private BudgetTotals _spent = new(0, 0, 0, 0, 0, caps.Prices is null ? null : 0m);
    private int _sent;
    private int _cancelled;
    private Exception? _recordFailure;

    public Caps Caps => caps;

    public int FreeSlots => _inFlight.CurrentCount;

    // The requests that got a slot and went to the client, which the guards' count must equal at the end
    public int Sent => Volatile.Read(ref _sent);

    // Requests that held a slot and were cancelled before the guard let them through: they never reached the network
    public int Cancelled => Volatile.Read(ref _cancelled);

    public BudgetTotals Spent
    {
        get
        {
            lock (_gate) return _spent;
        }
    }

    // A failed write of the ledger never hides the outcome of the request that settled it; it stops every later
    // request, since spending that nothing records would lift the lifetime caps, and the command reports it at its end
    public Exception? RecordFailure
    {
        get
        {
            lock (_gate) return _recordFailure;
        }
    }

    public (long Input, long Output) Reserved
    {
        get
        {
            lock (_gate) return (_reservedInput, _reservedOutput);
        }
    }

    public async Task<Reservation> EnterAsync(long worstInput, long outputCap, string? model, CancellationToken ct)
    {
        var reservation = Reserve(worstInput, outputCap, model);

        try
        {
            await _inFlight.WaitAsync(ct);
        }
        catch
        {
            Release(reservation);
            throw;
        }

        lock (_gate) reservation.Entered = true;
        Interlocked.Increment(ref _sent);

        return reservation;
    }

    // Charges the usage when the provider reported it, else the whole reservation: a request that failed, timed out,
    // was cancelled or abandoned may still be billed. A second settle of the same reservation does nothing
    public void Cancel(Reservation reservation, UsageDetails? usage, bool sent)
    {
        if (!sent) Interlocked.Increment(ref _cancelled);
        Settle(reservation, usage);
    }

    public void Settle(Reservation reservation, UsageDetails? usage)
    {
        lock (_gate)
        {
            if (reservation.Settled) return;
            reservation.Settled = true;
            Unreserve(reservation);

            var (inputTokens, cachedTokens, outputTokens, reported) =
                usage is { InputTokenCount: { } input, OutputTokenCount: { } output }
                    ? (input, usage.CachedInputTokenCount ?? 0, output, true)
                    : (reservation.InputTokens, 0L, reservation.OutputTokens, false);

            _spent = _spent with
            {
                Requests = _spent.Requests + 1,
                InputTokens = _spent.InputTokens + inputTokens,
                CachedInputTokens = _spent.CachedInputTokens + cachedTokens,
                OutputTokens = _spent.OutputTokens + outputTokens,
                ChargedAtWorstCase = _spent.ChargedAtWorstCase + (reported ? 0 : 1),
                Eur = _spent.Eur + reservation.Prices?.Cost(inputTokens, cachedTokens, outputTokens)
            };

            try
            {
                onSettled?.Invoke(_spent);
            }
            catch (Exception exception)
            {
                _recordFailure ??= exception;
            }
        }

        if (reservation.Entered) _inFlight.Release();
    }

    // With prices, a request is priced at its model's, and one to a model without them never leaves
    private Reservation Reserve(long worstInput, long outputCap, string? model)
    {
        var prices = caps.Prices is { } book
            ? book.For(model) ?? throw new BudgetExhaustedException(
                $"The budget stops here: model {model ?? "(none named)"} has no prices, so nothing is sent to it.")
            : null;
        var eur = prices?.Cost(worstInput, 0, outputCap) ?? 0m;

        lock (_gate)
        {
            if (_recordFailure is not null)
                throw new BudgetExhaustedException(
                    "The budget stops here: the ledger could not be written, so nothing more is spent.");

            var requests = _spent.Requests + _reservedRequests;
            if (requests + 1 > caps.Requests)
                throw new BudgetExhaustedException(
                    Invariant($"The budget stops here: the run has used its {caps.Requests:N0} requests."));

            var input = _spent.InputTokens + _reservedInput;
            var output = _spent.OutputTokens + _reservedOutput;
            Check("input", worstInput, "run", caps.InputTokens - input, caps.InputTokens);
            Check("input", worstInput, "ledger", caps.LifetimeInputTokens - lifetime.InputTokens - input,
                caps.LifetimeInputTokens);
            Check("output", outputCap, "run", caps.OutputTokens - output, caps.OutputTokens);
            Check("output", outputCap, "ledger", caps.LifetimeOutputTokens - lifetime.OutputTokens - output,
                caps.LifetimeOutputTokens);

            if (caps.Prices is not null)
            {
                var euros = (_spent.Eur ?? 0m) + _reservedEur;
                CheckEur(eur, "run", caps.RunEur - euros, caps.RunEur);
                CheckEur(eur, "ledger", caps.BudgetEur - lifetime.Eur - euros, caps.BudgetEur);
            }

            _reservedInput += worstInput;
            _reservedOutput += outputCap;
            _reservedEur += eur;
            _reservedRequests++;
        }

        return new Reservation(worstInput, outputCap, eur, prices);
    }

    // A reservation whose request never got a slot: nothing was sent, so nothing is charged
    private void Release(Reservation reservation)
    {
        lock (_gate)
        {
            if (reservation.Settled) return;
            reservation.Settled = true;
            Unreserve(reservation);
        }
    }

    private void Unreserve(Reservation reservation)
    {
        _reservedInput -= reservation.InputTokens;
        _reservedOutput -= reservation.OutputTokens;
        _reservedEur -= reservation.Eur;
        _reservedRequests--;
    }

    private static void Check(string kind, long worst, string scope, long left, long cap)
    {
        if (worst > left)
            throw new BudgetExhaustedException(Invariant(
                $"The budget stops here: this request may use {worst:N0} {kind} tokens, and {Math.Max(0, left):N0} ")
                + Invariant($"of the {scope} cap of {cap:N0} are left."));
    }

    private static void CheckEur(decimal worst, string scope, decimal left, decimal cap)
    {
        if (worst > left)
            throw new BudgetExhaustedException(Invariant(
                $"The budget stops here: this request may cost {worst:0.0000} EUR, and {Math.Max(0, left):0.0000} ")
                + Invariant($"of the {scope} cap of {cap:0.00} EUR are left."));
    }

    private static string Invariant(FormattableString text) => text.ToString(CultureInfo.InvariantCulture);
}
