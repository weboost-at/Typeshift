using Microsoft.Extensions.AI;
using Typeshift.Tools.Performance.Budget;
using Typeshift.Tools.Performance.Configuration;
using Typeshift.Tools.Performance.Live;
using Typeshift.Tools.Performance.Loopback;
using Typeshift.Tools.Performance.Measuring;
using Typeshift.Tools.Performance.Scenarios;
using Typeshift.Tools.Performance.Smoke;

namespace Typeshift.Tools.Performance.Checks;

// The checks of the prices a spend trusts: a price that cannot bind the caps is refused, the smoke's check of an
// unknown model is charged, the dry run is as strict as the spend, and an old entry is never undercounted
internal sealed partial class SelfCheck
{
    private (string Name, Func<Task> Check)[] PriceChecks() =>
    [
        (nameof(Given_A_Price_Of_Zero_Or_Per_Token_The_Caps_Refuse_It),
            Given_A_Price_Of_Zero_Or_Per_Token_The_Caps_Refuse_It),
        (nameof(Given_Two_Model_Variables_Naming_One_Model_The_Caps_Refuse_Them),
            Given_Two_Model_Variables_Naming_One_Model_The_Caps_Refuse_Them),
        (nameof(Given_The_Unknown_Model_Of_The_Smoke_It_Is_Reserved_At_The_Dearest_Price),
            Given_The_Unknown_Model_Of_The_Smoke_It_Is_Reserved_At_The_Dearest_Price),
        (nameof(Given_Prices_The_Fallback_Check_Of_The_Smoke_Is_Reserved_And_Not_Skipped),
            Given_Prices_The_Fallback_Check_Of_The_Smoke_Is_Reserved_And_Not_Skipped),
        (nameof(Given_Prices_Missing_For_The_Model_A_Dry_Run_Is_Refused_As_A_Spend_Is),
            Given_Prices_Missing_For_The_Model_A_Dry_Run_Is_Refused_As_A_Spend_Is),
        (nameof(Given_The_Smoke_Its_Dry_Run_Counts_The_Retries_In_The_Worst_Case),
            Given_The_Smoke_Its_Dry_Run_Counts_The_Retries_In_The_Worst_Case),
        (nameof(Given_An_Entry_Without_Eur_Naming_An_Unpriced_Model_It_Is_Charged_At_The_Ceiling),
            Given_An_Entry_Without_Eur_Naming_An_Unpriced_Model_It_Is_Charged_At_The_Ceiling),
        (nameof(Given_An_Entry_Without_Eur_Naming_No_Model_It_Is_Charged_At_The_Ceiling),
            Given_An_Entry_Without_Eur_Naming_No_Model_It_Is_Charged_At_The_Ceiling),
        (nameof(Given_A_Stream_Disposed_Early_The_Usage_Seen_Is_Still_Taken),
            Given_A_Stream_Disposed_Early_The_Usage_Seen_Is_Still_Taken),
        (nameof(Given_Cached_Tokens_On_Each_Side_Typeshift_s_Input_Is_Priced_With_Each_Side_s_Split),
            Given_Cached_Tokens_On_Each_Side_Typeshift_s_Input_Is_Priced_With_Each_Side_s_Split)
    ];

    // 1,000 input tokens with 800 cached against 1,500 with 1,000 cached, at 0.066 and 0.012 EUR per million: 0.0228
    // and 0.0450 EUR per 1,000 runs, so Typeshift's input adds 0.0222, where the uncached rate would say 0.0330
    private static Task Given_Cached_Tokens_On_Each_Side_Typeshift_s_Input_Is_Priced_With_Each_Side_s_Split()
    {
        var prices = new Prices(Input: 0.066m, Output: 0.396m, Cached: 0.012m);
        var plain = new Summary(1, 0, 0, 0, 0, null, null, null, 1_000, 800, 10);
        var typeshift = plain with { InputTokensMedian = 1_500, CachedTokensMedian = 1_000 };

        var added = Report.Added(prices, plain, typeshift);

        Expect(added is { } eur && Math.Abs(eur - 0.0222) < 1e-9, $"Typeshift's input adds {added} EUR");
        return Task.CompletedTask;
    }

    private static Task Given_A_Price_Of_Zero_Or_Per_Token_The_Caps_Refuse_It()
    {
        (string Name, string Value)[] refused =
        [
            ("TYPESHIFT_LIVE_PRICE_INPUT", "0"),
            ("TYPESHIFT_LIVE_PRICE_OUTPUT", "0.0005"),
            ("TYPESHIFT_LIVE_PRICE_CACHED", "0"),
            ("TYPESHIFT_LIVE_PRICE_CACHED", "0.0005")
        ];

        foreach (var (name, value) in refused)
        {
            var variables = Variables(
                ("TYPESHIFT_LIVE_MODEL", Qwen),
                ("TYPESHIFT_LIVE_PRICE_INPUT", "0.066"),
                ("TYPESHIFT_LIVE_PRICE_OUTPUT", "0.396"),
                ("TYPESHIFT_LIVE_PRICE_CACHED", "0.012"));

            var failure = Throws<ConfigurationException>(() => Caps.Read(
                variable => variable == name ? value : variables(variable)));

            Expect(failure.Message.StartsWith(name, StringComparison.Ordinal), failure.Message);
        }

        var floor = Caps.Read(Variables(
            ("TYPESHIFT_LIVE_MODEL", Qwen),
            ("TYPESHIFT_LIVE_PRICE_INPUT", "0.001"),
            ("TYPESHIFT_LIVE_PRICE_OUTPUT", "0.001"))).Prices?.For(Qwen);
        Expect(floor == new Prices(0.001m, 0.001m, 0.001m), $"the floor reads {floor}");

        return Task.CompletedTask;
    }

    private static Task Given_Two_Model_Variables_Naming_One_Model_The_Caps_Refuse_Them()
    {
        var variables = OwnersPrices();

        var failure = Throws<ConfigurationException>(() => Caps.Read(
            variable => variable == "TYPESHIFT_LIVE_MODEL_2" ? Qwen : variables(variable)));

        Expect(failure.Message.Contains($"both name {Qwen}", StringComparison.Ordinal), failure.Message);
        return Task.CompletedTask;
    }

    // The loopback never sees the unknown model: the account reserves and settles the request as a spend would
    private async Task Given_The_Unknown_Model_Of_The_Smoke_It_Is_Reserved_At_The_Dearest_Price()
    {
        var prices = new PriceBook([("cheap", Cheap), ("dear", Dear)]);
        var account = new BudgetAccount(new Caps(Prices: prices), LedgerTotals.None);

        var reservation = await account.EnterAsync(1_000, 100, SmokeEnvironment.UnknownModel, CancellationToken.None);
        account.Settle(reservation, new UsageDetails { InputTokenCount = 1_000, OutputTokenCount = 100 });

        Expect(reservation.Prices == Dear, $"the unknown model reserved at {reservation.Prices}");
        Expect(account.Spent.Eur == Dear.Cost(1_000, 0, 100), $"the check was charged {account.Spent.Eur} EUR");
        Expect(prices.For("other") is null, "a model that is neither priced nor the unknown one has prices");
        Expect(
            SmokeCatalog.All.Any(check => check.Name == "fallback-unknown-model"),
            "the smoke has no check of an unknown model");
    }

    private async Task Given_Prices_The_Fallback_Check_Of_The_Smoke_Is_Reserved_And_Not_Skipped()
    {
        using var output = new StringWriter();
        var prices = new PriceBook([(LoopbackProvider.DefaultModel, Cheap)]);

        var exit = await new SmokeCommand(time).RunOfflineAsync(output: output, caps: new Caps(Prices: prices));

        var row = output.ToString().Split('\n').First(line => line.Contains("fallback-unknown-model"));
        Expect(exit == 0, $"smoke --offline with prices exited {exit}: {output}");
        Expect(row.StartsWith("pass", StringComparison.Ordinal), $"the fallback check reads: {row}");
    }

    private static Task Given_Prices_Missing_For_The_Model_A_Dry_Run_Is_Refused_As_A_Spend_Is()
    {
        using var output = new StringWriter();

        var failure = Throws<ConfigurationException>(() => DryRunCommand.Run(
            Plan.MeasureLive,
            1,
            Variables(("TYPESHIFT_LIVE_ENDPOINT", Configured.ToString()), ("TYPESHIFT_LIVE_MODEL", Qwen)),
            output,
            TextWriter.Null));

        Expect(failure.Message.Contains($"prices of model {Qwen}", StringComparison.Ordinal), failure.Message);
        return Task.CompletedTask;
    }

    // Prices of 1 EUR per million tokens put the smoke's worst case at its tokens in millions; a retry adds to it
    private static Task Given_The_Smoke_Its_Dry_Run_Counts_The_Retries_In_The_Worst_Case()
    {
        var path = Path.Combine(Path.GetTempPath(), $"typeshift-ledger-{Guid.NewGuid():N}.json");
        try
        {
            File.WriteAllText(path, Json([]));
            using var error = new StringWriter();
            var plain = SmokeCatalog.Plan.Eur(new PriceBook([(Qwen, new Prices(1m, 1m, 1m))]), Qwen);
            var worst = SmokeCatalog.WorstCase.Eur(new PriceBook([(Qwen, new Prices(1m, 1m, 1m))]), Qwen);
            var cap = (plain + worst) / 2;

            var exit = DryRunCommand.Run(
                SmokeCatalog.Plan,
                1,
                name => name switch
                {
                    "TYPESHIFT_LIVE_RUN_CAP_EUR" => Invariant($"{cap:0.000000}"),
                    "TYPESHIFT_LIVE_PRICE_INPUT" or "TYPESHIFT_LIVE_PRICE_OUTPUT" or "TYPESHIFT_LIVE_PRICE_CACHED" =>
                        "1",
                    _ => OwnersPrices(path)(name)
                },
                TextWriter.Null,
                error);

            Expect(worst > plain, $"the retries add {worst - plain} EUR to the worst case");
            Expect(exit == 1, $"dry-run exited {exit} with the run cap between the plan and its worst case");
        }
        finally
        {
            File.Delete(path);
        }

        return Task.CompletedTask;
    }

    private Task Given_An_Entry_Without_Eur_Naming_An_Unpriced_Model_It_Is_Charged_At_The_Ceiling()
    {
        var path = Path.Combine(Path.GetTempPath(), $"typeshift-ledger-{Guid.NewGuid():N}.json");
        try
        {
            File.WriteAllText(path, Json([Entry(requests: 1) with { Eur = null, Models = ["gone"] }]));

            var charged = Ledger.Read(path, new PriceBook([("cheap", Cheap), ("dear", Dear)]));

            Expect(charged.Before.Eur == 0.0014m, $"the entry counts {charged.Before.Eur} EUR, not 0.0014");
        }
        finally
        {
            File.Delete(path);
        }

        return Task.CompletedTask;
    }

    private Task Given_An_Entry_Without_Eur_Naming_No_Model_It_Is_Charged_At_The_Ceiling()
    {
        var path = Path.Combine(Path.GetTempPath(), $"typeshift-ledger-{Guid.NewGuid():N}.json");
        try
        {
            File.WriteAllText(path, Json([Entry(requests: 1) with { Eur = null, Models = [] }]));

            var charged = Ledger.Read(path, new PriceBook([("cheap", Cheap), ("dear", Dear)]));

            Expect(charged.Before.Eur == 0.0014m, $"the entry counts {charged.Before.Eur} EUR, not 0.0014");
        }
        finally
        {
            File.Delete(path);
        }

        return Task.CompletedTask;
    }

    private async Task Given_A_Stream_Disposed_Early_The_Usage_Seen_Is_Still_Taken()
    {
        await using var rig = await Rig.StartAsync(
            time,
            new Caps(OutputPerRequest: 64),
            model: LoopbackProvider.CachedModel);
        var tap = new UsageTap(rig.Client);

        await using (var updates = tap.GetStreamingResponseAsync(Question).GetAsyncEnumerator())
        {
            while (await updates.MoveNextAsync())
            {
                if (updates.Current.Contents.OfType<UsageContent>().Any()) break;
            }
        }

        Expect(tap.Take().Count == 1, "the early disposal left the request unseen");
    }
}
