using System.Diagnostics;
using System.Globalization;
using Microsoft.Extensions.AI;
using Typeshift.Tools.Performance.Budget;
using Typeshift.Tools.Performance.Configuration;
using Typeshift.Tools.Performance.Live;
using Typeshift.Tools.Performance.Loopback;
using Typeshift.Tools.Performance.Measuring;
using Typeshift.Tools.Performance.Smoke;

namespace Typeshift.Tools.Performance.Checks;

// The checks of what a live invocation may spend: the caps of phase 7, prices per model with cached input, the
// refusal of a model without prices and of a spend without them, and the usage of each run read apart
internal sealed partial class SelfCheck
{
    private const string Qwen = "qwen/qwen4-35b-a3b";
    private const string Glm = "z-ai/glm-5.3-flash";

    private static readonly Prices Cheap = new(Input: 1m, Output: 10m, Cached: 0.5m);
    private static readonly Prices Dear = new(Input: 2m, Output: 20m, Cached: 1m);

    private (string Name, Func<Task> Check)[] BudgetChecks() =>
    [
        (nameof(Given_A_Reply_With_Cached_Tokens_The_Usage_Reads_Them),
            Given_A_Reply_With_Cached_Tokens_The_Usage_Reads_Them),
        (nameof(Given_Two_Models_Each_Request_Is_Priced_At_Its_Own_Model),
            Given_Two_Models_Each_Request_Is_Priced_At_Its_Own_Model),
        (nameof(Given_An_Unpriced_Model_The_Request_Never_Leaves), Given_An_Unpriced_Model_The_Request_Never_Leaves),
        (nameof(Given_A_Eur_Cap_Each_Request_Reserves_At_Its_Own_Model),
            Given_A_Eur_Cap_Each_Request_Reserves_At_Its_Own_Model),
        (nameof(Given_Two_Runs_At_Once_Each_Sample_Holds_Its_Own_Usage),
            Given_Two_Runs_At_Once_Each_Sample_Holds_Its_Own_Usage),
        (nameof(Given_Known_Samples_The_Ci_Ranks_Match_For_15_20_40_60_Pairs),
            Given_Known_Samples_The_Ci_Ranks_Match_For_15_20_40_60_Pairs),
        (nameof(Given_Variables_Above_The_Defaults_The_Defaults_Of_Phase_7_Hold),
            Given_Variables_Above_The_Defaults_The_Defaults_Of_Phase_7_Hold),
        (nameof(Given_Prices_Under_A_Culture_With_A_Decimal_Comma_They_Read_With_A_Point),
            Given_Prices_Under_A_Culture_With_A_Decimal_Comma_They_Read_With_A_Point),
        (nameof(Given_No_Prices_For_The_Selected_Model_Spend_Refuses_Before_Sending),
            Given_No_Prices_For_The_Selected_Model_Spend_Refuses_Before_Sending),
        (nameof(Given_The_Caps_Of_Phase_7_A_Plan_Over_5_Eur_Is_Refused_By_Dry_Run),
            Given_The_Caps_Of_Phase_7_A_Plan_Over_5_Eur_Is_Refused_By_Dry_Run),
        (nameof(Given_Model_2_Dry_Run_Prices_The_Plan_At_The_Second_Model),
            Given_Model_2_Dry_Run_Prices_The_Plan_At_The_Second_Model),
        (nameof(Given_Caps_Under_The_Plan_Measure_Live_Refuses_Before_Sending),
            Given_Caps_Under_The_Plan_Measure_Live_Refuses_Before_Sending),
        (nameof(Given_Caps_Under_The_Plan_Smoke_Spend_Refuses_Before_Sending),
            Given_Caps_Under_The_Plan_Smoke_Spend_Refuses_Before_Sending)
    ];

    // loopback-cached reports half of each prompt as cached, which the OpenAI adapter maps for a stream as for a reply
    private async Task Given_A_Reply_With_Cached_Tokens_The_Usage_Reads_Them()
    {
        await using var rig = await Rig.StartAsync(
            time,
            new Caps(OutputPerRequest: 64),
            model: LoopbackProvider.CachedModel);

        var answered = (await rig.Client.GetResponseAsync(Question)).Usage!;
        var streamed = (await rig.Client.GetStreamingResponseAsync(Question).ToChatResponseAsync()).Usage!;

        Expect(
            answered.CachedInputTokenCount > 0 && answered.CachedInputTokenCount == answered.InputTokenCount / 2,
            $"a reply reads {answered.CachedInputTokenCount} cached of {answered.InputTokenCount} input tokens");
        Expect(
            streamed.CachedInputTokenCount > 0 && streamed.CachedInputTokenCount == streamed.InputTokenCount / 2,
            $"a stream reads {streamed.CachedInputTokenCount} cached of {streamed.InputTokenCount} input tokens");
        Expect(
            rig.Account.Spent.CachedInputTokens == answered.CachedInputTokenCount + streamed.CachedInputTokenCount,
            $"the budget counts {rig.Account.Spent.CachedInputTokens} cached tokens");
    }

    // The client's own model, and another one a request names in its options, with cached input priced apart
    private async Task Given_Two_Models_Each_Request_Is_Priced_At_Its_Own_Model()
    {
        var prices = new PriceBook([(LoopbackProvider.DefaultModel, Cheap), (LoopbackProvider.CachedModel, Dear)]);
        await using var rig = await Rig.StartAsync(time, new Caps(OutputPerRequest: 64, Prices: prices));

        var cheap = (await rig.Client.GetResponseAsync(Question)).Usage!;
        var dear = (await rig.Client.GetResponseAsync(
            Question,
            new ChatOptions { ModelId = LoopbackProvider.CachedModel })).Usage!;

        var expected = Cost(Cheap, cheap) + Cost(Dear, dear);
        Expect(dear.CachedInputTokenCount > 0, "the second model's reply reported no cached tokens");
        Expect(rig.Account.Spent.Eur == expected, $"the budget counts {rig.Account.Spent.Eur} EUR, not {expected}");
    }

    private async Task Given_An_Unpriced_Model_The_Request_Never_Leaves()
    {
        var prices = new PriceBook([(LoopbackProvider.DefaultModel, Cheap)]);
        await using var rig = await Rig.StartAsync(time, new Caps(OutputPerRequest: 64, Prices: prices));

        var refused = await Throws<BudgetExhaustedException>(() => rig.Client.GetResponseAsync(
            Question,
            new ChatOptions { ModelId = LoopbackProvider.CachedModel }));

        Expect(refused.Message.Contains("has no prices", StringComparison.Ordinal), refused.Message);
        Expect(rig.Loopback.Requests == 0, $"the loopback got {rig.Loopback.Requests} requests");
        Expect(rig.Account.Reserved == (0, 0), $"{rig.Account.Reserved} stays reserved");
    }

    // A million EUR per million tokens makes the worst case of one request pass 5 EUR on that model alone
    private async Task Given_A_Eur_Cap_Each_Request_Reserves_At_Its_Own_Model()
    {
        var ruinous = new Prices(Input: 1_000_000m, Output: 1_000_000m, Cached: 1_000_000m);
        var prices = new PriceBook([(LoopbackProvider.DefaultModel, Cheap), (LoopbackProvider.CachedModel, ruinous)]);
        await using var rig = await Rig.StartAsync(time, new Caps(OutputPerRequest: 64, Prices: prices));

        await rig.Client.GetResponseAsync(Question);
        var refused = await Throws<BudgetExhaustedException>(() => rig.Client.GetResponseAsync(
            Question,
            new ChatOptions { ModelId = LoopbackProvider.CachedModel }));

        Expect(refused.Message.Contains("of the run cap of 5.00 EUR", StringComparison.Ordinal), refused.Message);
        Expect(rig.Loopback.Requests == 1, $"the loopback got {rig.Loopback.Requests} requests");
    }

    // Two runs overlap, one asking twice and one streaming a longer question: each trace sums its own requests
    private async Task Given_Two_Runs_At_Once_Each_Sample_Holds_Its_Own_Usage()
    {
        await using var rig = await Rig.StartAsync(
            time,
            new Caps(OutputPerRequest: 64),
            model: LoopbackProvider.CachedModel);
        rig.Loopback.Delay = TimeSpan.FromMilliseconds(20);
        var tap = new UsageTap(rig.Client);
        using var spans = new SpanClock();
        using var source = new ActivitySource(SpanClock.RunSource);

        var runs = await Task.WhenAll(
            Task.Run(async () =>
            {
                using var run = source.StartActivity("perf.run", ActivityKind.Internal, parentContext: default);
                var first = (await tap.GetResponseAsync(Question)).Usage!;
                var second = (await tap.GetResponseAsync(Question)).Usage!;
                return (run!.TraceId, Usage: RunUsage.Of(first) + RunUsage.Of(second));
            }),
            Task.Run(async () =>
            {
                using var run = source.StartActivity("perf.run", ActivityKind.Internal, parentContext: default);
                var updates = tap.GetStreamingResponseAsync($"{Question} {new string('x', 2_000)}");
                return (run!.TraceId, Usage: RunUsage.Of((await updates.ToChatResponseAsync()).Usage!));
            }));

        foreach (var (trace, usage) in runs)
        {
            var taken = tap.Take(trace);
            Expect(taken == usage, $"the run of trace {trace} holds {taken}, not its own {usage}");
        }

        Expect(runs[0].Usage.Input != runs[1].Usage.Input, "both runs used as many input tokens");
        Expect(runs[1].Usage.Cached > 0, "the stream's usage holds no cached tokens");
    }

    // The interval of the median at the live numbers of pairs, against the ranks of the binomial tables (1-based)
    private static Task Given_Known_Samples_The_Ci_Ranks_Match_For_15_20_40_60_Pairs()
    {
        (int Pairs, int Low, int High)[] tables = [(15, 4, 12), (20, 6, 15), (40, 14, 27), (60, 22, 39)];

        foreach (var (pairs, low, high) in tables)
        {
            double[] samples = [.. Enumerable.Range(1, pairs).Reverse().Select(value => (double)value)];

            var interval = Statistics.MedianInterval(samples);

            Expect(interval == (low, high), $"the interval of n = {pairs} is {interval}, not ({low}, {high})");
        }

        return Task.CompletedTask;
    }

    private static Task Given_Variables_Above_The_Defaults_The_Defaults_Of_Phase_7_Hold()
    {
        var above = Caps.Read(Variables(
            ("TYPESHIFT_LIVE_RUN_CAP_EUR", "50.00"),
            ("TYPESHIFT_LIVE_BUDGET_EUR", "100.00"),
            ("TYPESHIFT_LIVE_MAX_REQUESTS", "99999"),
            ("TYPESHIFT_LIVE_MAX_INPUT_TOKENS", "999999999")));
        var below = Caps.Read(Variables(("TYPESHIFT_LIVE_RUN_CAP_EUR", "0.40"), ("TYPESHIFT_LIVE_BUDGET_EUR", "2.5")));

        Expect(above is { RunEur: 5.00m, BudgetEur: 21.00m }, $"the EUR caps read {above.RunEur}, {above.BudgetEur}");
        Expect(above is { Requests: 5_000, InputTokens: 40_000_000 }, $"the caps read {above.Describe()}");
        Expect(below is { RunEur: 0.40m, BudgetEur: 2.5m }, $"lower EUR caps read {below.RunEur}, {below.BudgetEur}");
        return Task.CompletedTask;
    }

    private static Task Given_Prices_Under_A_Culture_With_A_Decimal_Comma_They_Read_With_A_Point()
    {
        var culture = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("da-DK");
        try
        {
            var prices = Caps.Read(OwnersPrices()).Prices;
            var comma = Throws<ConfigurationException>(() => Caps.Read(Variables(
                ("TYPESHIFT_LIVE_MODEL", Qwen),
                ("TYPESHIFT_LIVE_PRICE_INPUT", "0,066"),
                ("TYPESHIFT_LIVE_PRICE_OUTPUT", "0,396"))));

            Expect(prices?.For(Qwen) == new Prices(0.066m, 0.396m, 0.012m), $"qwen reads {prices?.For(Qwen)}");
            Expect(prices?.For(Glm) == new Prices(0.12m, 0.48m, 0.03m), $"glm reads {prices?.For(Glm)}");
            Expect(comma.Message.Contains("decimal point", StringComparison.Ordinal), comma.Message);
        }
        finally
        {
            CultureInfo.CurrentCulture = culture;
        }

        return Task.CompletedTask;
    }

    // Each refusal comes from the configuration, which the program turns into exit 2, before a client is made
    private async Task Given_No_Prices_For_The_Selected_Model_Spend_Refuses_Before_Sending()
    {
        var path = Path.Combine(Path.GetTempPath(), $"typeshift-ledger-{Guid.NewGuid():N}.json");
        string[] priced = ["TYPESHIFT_LIVE_PRICE_INPUT", "TYPESHIFT_LIVE_PRICE_OUTPUT"];
        var firstOnly = Without(OwnersPrices(path), [.. priced.Select(name => $"{name}_2")]);
        var secondOnly = Without(OwnersPrices(path), priced);
        try
        {
            File.WriteAllText(path, Json([]));
            using var output = new StringWriter();

            var unpriced = Variables(
                ("TYPESHIFT_LIVE_ENDPOINT", Configured.ToString()),
                ("TYPESHIFT_LIVE_MODEL", Qwen));

            var none = await Throws<ConfigurationException>(() => new LiveMeasureCommand(time, output: output)
                .RunAsync(unpriced));
            var second = await Throws<ConfigurationException>(() => new LiveMeasureCommand(time, output: output)
                .RunAsync(firstOnly, model: 2));
            var first = await Throws<ConfigurationException>(() => new LiveMeasureCommand(time, output: output)
                .RunAsync(secondOnly));

            Expect(none.Message.Contains($"prices of model {Qwen}", StringComparison.Ordinal), none.Message);
            Expect(second.Message.Contains($"prices of model {Glm}", StringComparison.Ordinal), second.Message);
            Expect(first.Message.Contains($"prices of model {Qwen}", StringComparison.Ordinal), first.Message);
            Expect(output.ToString().Length == 0, $"the command wrote {output}");
        }
        finally
        {
            File.Delete(path);
        }
    }

    // 40 million input and one million output tokens are 5.28 EUR at glm's prices: over the run cap, within the token
    // caps. The plan of measure live passes
    private static Task Given_The_Caps_Of_Phase_7_A_Plan_Over_5_Eur_Is_Refused_By_Dry_Run()
    {
        var path = Path.Combine(Path.GetTempPath(), $"typeshift-ledger-{Guid.NewGuid():N}.json");
        try
        {
            File.WriteAllText(path, Json([]));
            using var output = new StringWriter();
            using var error = new StringWriter();

            var over = DryRunCommand.Run(
                new Plan("measure live", 1, 40_000_000, 1_000_000),
                2,
                OwnersPrices(path),
                output,
                error);
            var planned = DryRunCommand.Run(Plan.MeasureLive, 1, OwnersPrices(path), output, TextWriter.Null);

            var worst = Plan.MeasureLive.Eur(Caps.Read(OwnersPrices(path)).Prices, Qwen);
            Expect(over == 1, $"dry-run exited {over} on a plan of 5.28 EUR");
            var refusal = "5.2800 EUR at worst passes the run cap of 5.00 EUR";
            Expect(error.ToString().Contains(refusal, StringComparison.Ordinal), $"the refusal reads {error}");
            Expect(planned == 0, $"dry-run exited {planned} on the plan of measure live");
            var eur = Invariant($"{worst:0.0000} EUR at the prices of {Qwen}");
            Expect(output.ToString().Contains(eur, StringComparison.Ordinal), $"dry-run printed {output}");
        }
        finally
        {
            File.Delete(path);
        }

        return Task.CompletedTask;
    }

    private static Task Given_Model_2_Dry_Run_Prices_The_Plan_At_The_Second_Model()
    {
        var path = Path.Combine(Path.GetTempPath(), $"typeshift-ledger-{Guid.NewGuid():N}.json");
        try
        {
            File.WriteAllText(path, Json([Entry(requests: 1) with { Eur = null, Models = [Qwen, Glm] }]));
            using var output = new StringWriter();

            var exit = DryRunCommand.Run(Plan.MeasureLive, 2, OwnersPrices(path), output, TextWriter.Null);

            var printed = output.ToString();
            var glm = Plan.MeasureLive.Eur(Caps.Read(OwnersPrices(path)).Prices, Glm);
            var before = new Prices(0.12m, 0.48m, 0.03m).Cost(1_000, 0, 100);
            Expect(exit == 0, $"dry-run --model 2 exited {exit}");
            Expect(printed.Contains($"model {Glm}", StringComparison.Ordinal), $"dry-run printed {printed}");
            var measured = printed.Split('\n').Where(line => line.StartsWith("Target:", StringComparison.Ordinal)
                || line.StartsWith("This plan", StringComparison.Ordinal));
            Expect(
                !measured.Any(line => line.Contains(Qwen, StringComparison.Ordinal)),
                $"dry-run --model 2 measures qwen: {printed}");
            Expect(
                printed.Contains(Invariant($"{glm:0.0000} EUR at the prices of {Glm}"), StringComparison.Ordinal),
                $"dry-run printed {printed}");
            Expect(
                printed.Contains(Invariant($"{before:0.0000} EUR at known prices"), StringComparison.Ordinal),
                $"the old entry is not priced at the dearer model: {printed}");
        }
        finally
        {
            File.Delete(path);
        }

        return Task.CompletedTask;
    }

    // A cap of requests, of tokens or of EUR that the plan of measure live passes refuses the command before it writes
    // or sends anything, as dry-run fails on the same plan. The ledger's caps count the entry already in it, so each
    // of them passes without it
    private async Task Given_Caps_Under_The_Plan_Measure_Live_Refuses_Before_Sending()
    {
        var path = Path.Combine(Path.GetTempPath(), $"typeshift-ledger-{Guid.NewGuid():N}.json");
        var plan = Plan.MeasureLive;
        var spent = Entry(requests: 1);
        var worst = plan.Eur(Caps.Read(OwnersPrices(path)).Prices, Qwen)!.Value;
        (string Name, string Value, string Refusal)[] caps =
        [
            ("TYPESHIFT_LIVE_MAX_REQUESTS", Invariant($"{plan.Requests - 1}"), "requests pass the cap of"),
            ("TYPESHIFT_LIVE_MAX_INPUT_TOKENS", Invariant($"{plan.InputTokens - 1}"), "input tokens at worst pass"),
            ("TYPESHIFT_LIVE_MAX_OUTPUT_TOKENS", Invariant($"{plan.OutputTokens - 1}"), "output tokens at worst pass"),
            ("TYPESHIFT_LIVE_LIFETIME_INPUT_TOKENS",
                Invariant($"{plan.InputTokens + spent.InputTokens - 1}"),
                "input tokens at worst pass the"),
            ("TYPESHIFT_LIVE_LIFETIME_OUTPUT_TOKENS",
                Invariant($"{plan.OutputTokens + spent.OutputTokens - 1}"),
                "output tokens at worst pass the"),
            ("TYPESHIFT_LIVE_RUN_CAP_EUR", Invariant($"{worst - 0.01m:0.00}"), "EUR at worst passes the run cap"),
            ("TYPESHIFT_LIVE_BUDGET_EUR", Invariant($"{worst + spent.Eur - 0.0001m}"), "EUR the ledger has left")
        ];
        try
        {
            File.WriteAllText(path, Json([spent]));

            foreach (var (name, value, refusal) in caps)
            {
                using var output = new StringWriter();
                var lowered = With(OwnersPrices(path), name, value);

                var refused = await Throws<ConfigurationException>(() => new LiveMeasureCommand(time, output: output)
                    .RunAsync(lowered));
                var dryRun = DryRunCommand.Run(plan, 1, lowered, TextWriter.Null, TextWriter.Null);

                Expect(refused.Message.Contains(refusal, StringComparison.Ordinal), $"{name}: {refused.Message}");
                Expect(output.ToString().Length == 0, $"{name}: the command wrote {output}");
                Expect(dryRun == 1, $"{name}: dry-run exited {dryRun}");
            }
        }
        finally
        {
            File.Delete(path);
        }
    }

    // smoke --spend refuses a plan its caps cannot hold as dry-run smoke does, before it sends anything
    private async Task Given_Caps_Under_The_Plan_Smoke_Spend_Refuses_Before_Sending()
    {
        var path = Path.Combine(Path.GetTempPath(), $"typeshift-ledger-{Guid.NewGuid():N}.json");
        var requests = Invariant($"{SmokeCatalog.WorstCase.Requests - 1}");
        try
        {
            File.WriteAllText(path, Json([]));
            var lowered = With(OwnersPrices(path), "TYPESHIFT_LIVE_MAX_REQUESTS", requests);

            var refused = await Throws<ConfigurationException>(() => new SmokeCommand(time)
                .RunSpendAsync(lowered));

            Expect(refused.Message.Contains("requests pass the cap of", StringComparison.Ordinal), refused.Message);
        }
        finally
        {
            File.Delete(path);
        }
    }

    // The owner's prices of both models and the variables a live command reads, without a key
    private static Func<string, string?> OwnersPrices(string? ledger = null) =>
        Variables(
            ("TYPESHIFT_LIVE_ENDPOINT", Configured.ToString()),
            ("TYPESHIFT_LIVE_MODEL", Qwen),
            ("TYPESHIFT_LIVE_MODEL_2", Glm),
            ("TYPESHIFT_LIVE_LEDGER", ledger),
            ("TYPESHIFT_LIVE_PRICE_INPUT", "0.066"),
            ("TYPESHIFT_LIVE_PRICE_OUTPUT", "0.396"),
            ("TYPESHIFT_LIVE_PRICE_CACHED", "0.012"),
            ("TYPESHIFT_LIVE_PRICE_INPUT_2", "0.12"),
            ("TYPESHIFT_LIVE_PRICE_OUTPUT_2", "0.48"),
            ("TYPESHIFT_LIVE_PRICE_CACHED_2", "0.03"));

    private static Func<string, string?> With(Func<string, string?> variable, string name, string value) =>
        each => each == name ? value : variable(each);

    private static Func<string, string?> Without(Func<string, string?> variable, IReadOnlyList<string> names) =>
        name => names.Contains(name) ? null : variable(name);

    private static decimal Cost(Prices prices, UsageDetails usage) =>
        prices.Cost(usage.InputTokenCount ?? 0, usage.CachedInputTokenCount ?? 0, usage.OutputTokenCount ?? 0);

    private static string Invariant(FormattableString text) => text.ToString(CultureInfo.InvariantCulture);
}
