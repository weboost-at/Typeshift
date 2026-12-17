using System.ClientModel;
using System.Text.Json;
using Microsoft.Extensions.AI;
using Typeshift.Tools.Performance.Budget;
using Typeshift.Tools.Performance.Clients;
using Typeshift.Tools.Performance.Configuration;
using Typeshift.Tools.Performance.Guards;
using Typeshift.Tools.Performance.Loopback;
using Typeshift.Tools.Performance.Measuring;

namespace Typeshift.Tools.Performance.Checks;

// The `check` command: the tool's own guards, budget and loopback, offline, each check named for the rule it holds,
// so that a failure reads as the rule that broke. Nothing here reads TYPESHIFT_LIVE_* or leaves 127.0.0.1
internal sealed partial class SelfCheck(TimeProvider time)
{
    private const string Question = "Where is my refund?";
    private const string PlantedKey = "plantedKey0123456789";

    private static readonly Uri Configured = new("https://api.example.test/v1");

    public async Task<int> RunAsync()
    {
        (string Name, Func<Task> Check)[] checks =
        [
            (nameof(Given_A_Request_Over_The_Cap_It_Never_Reaches_The_Server),
                Given_A_Request_Over_The_Cap_It_Never_Reaches_The_Server),
            (nameof(Given_No_Usage_The_Request_Is_Charged_Its_Reservation),
                Given_No_Usage_The_Request_Is_Charged_Its_Reservation),
            (nameof(Given_A_Usage_Report_The_Request_Is_Charged_Its_Usage),
                Given_A_Usage_Report_The_Request_Is_Charged_Its_Usage),
            (nameof(Given_A_Stream_Read_Halfway_It_Is_Charged_Its_Reservation),
                Given_A_Stream_Read_Halfway_It_Is_Charged_Its_Reservation),
            (nameof(Given_A_Stream_Read_To_Its_End_It_Is_Charged_Its_Usage),
                Given_A_Stream_Read_To_Its_End_It_Is_Charged_Its_Usage),
            (nameof(Given_A_Stream_The_Server_Cuts_It_Is_Charged_Its_Reservation),
                Given_A_Stream_The_Server_Cuts_It_Is_Charged_Its_Reservation),
            (nameof(Given_A_Cancelled_Request_It_Is_Charged_Its_Reservation),
                Given_A_Cancelled_Request_It_Is_Charged_Its_Reservation),
            (nameof(Given_Concurrent_Requests_Their_Reservations_Stay_Within_The_Cap),
                Given_Concurrent_Requests_Their_Reservations_Stay_Within_The_Cap),
            (nameof(Given_More_Requests_Than_Slots_At_Most_The_Concurrency_Are_In_Flight),
                Given_More_Requests_Than_Slots_At_Most_The_Concurrency_Are_In_Flight),
            (nameof(Given_Options_Of_The_Caller_The_Output_Cap_Lands_On_A_Copy),
                Given_Options_Of_The_Caller_The_Output_Cap_Lands_On_A_Copy),
            (nameof(Given_Another_Host_The_Guard_Refuses_Before_Sending),
                Given_Another_Host_The_Guard_Refuses_Before_Sending),
            (nameof(Given_A_Redirect_To_Another_Host_No_Second_Request_Leaves),
                Given_A_Redirect_To_Another_Host_No_Second_Request_Leaves),
            (nameof(Given_Http_To_A_Remote_Host_The_Guard_Refuses_It),
                Given_Http_To_A_Remote_Host_The_Guard_Refuses_It),
            (nameof(Given_A_Key_In_An_Exception_Message_It_Is_Redacted),
                Given_A_Key_In_An_Exception_Message_It_Is_Redacted),
            (nameof(Given_The_Host_In_An_Inner_Exception_It_Is_Redacted),
                Given_The_Host_In_An_Inner_Exception_It_Is_Redacted),
            (nameof(Given_An_Idn_Host_On_Another_Port_Every_Spelling_Is_Hidden),
                Given_An_Idn_Host_On_Another_Port_Every_Spelling_Is_Hidden),
            (nameof(Given_A_Server_Error_The_Sdk_Sends_One_Request), Given_A_Server_Error_The_Sdk_Sends_One_Request),
            (nameof(Given_A_Ledger_It_Round_Trips), Given_A_Ledger_It_Round_Trips),
            (nameof(Given_A_Corrupt_Ledger_Live_Commands_Refuse), Given_A_Corrupt_Ledger_Live_Commands_Refuse),
            (nameof(Given_A_Missing_Ledger_Live_Commands_Refuse), Given_A_Missing_Ledger_Live_Commands_Refuse),
            (nameof(Given_An_Entry_Without_Eur_It_Is_Priced_At_The_Dearest_Model),
                Given_An_Entry_Without_Eur_It_Is_Priced_At_The_Dearest_Model),
            (nameof(Given_A_Ledger_Write_That_Throws_The_Request_Slot_Comes_Back),
                Given_A_Ledger_Write_That_Throws_The_Request_Slot_Comes_Back),
            (nameof(Given_A_Cancelled_Wait_For_A_Slot_Its_Reservation_Is_Released),
                Given_A_Cancelled_Wait_For_A_Slot_Its_Reservation_Is_Released),
            (nameof(Given_A_Temporary_Name_Already_Taken_The_Ledger_Is_Still_Written),
                Given_A_Temporary_Name_Already_Taken_The_Ledger_Is_Still_Written),
            (nameof(Given_A_Ledger_Move_That_Fails_No_Temporary_File_Stays),
                Given_A_Ledger_Move_That_Fails_No_Temporary_File_Stays),
            (nameof(Given_The_Loopback_The_Live_Guard_Refuses_It), Given_The_Loopback_The_Live_Guard_Refuses_It),
            (nameof(Given_Missing_Configuration_Each_Variable_Is_Named),
                Given_Missing_Configuration_Each_Variable_Is_Named),
            (nameof(Given_An_Endpoint_Without_Https_The_Configuration_Is_Refused),
                Given_An_Endpoint_Without_Https_The_Configuration_Is_Refused),
            (nameof(Given_An_Api_Other_Than_OpenAi_The_Configuration_Is_Refused),
                Given_An_Api_Other_Than_OpenAi_The_Configuration_Is_Refused),
            (nameof(Given_The_Loopback_Each_Reply_Shape_Parses_In_The_OpenAI_Client),
                Given_The_Loopback_Each_Reply_Shape_Parses_In_The_OpenAI_Client),
            .. BudgetChecks(),
            .. PriceChecks(),
            .. MeasureChecks(),
            .. SmokeSelfChecks()
        ];

        var failed = 0;
        foreach (var (name, check) in checks)
        {
            try
            {
                await check();
                Console.WriteLine($"pass  {name}");
            }
            catch (Exception exception)
            {
                failed++;
                Console.WriteLine($"FAIL  {name}: {Redaction.Describe(exception, null)}");
            }
        }

        Console.WriteLine(failed == 0
            ? $"check: all {checks.Length} passed"
            : $"check: {failed} of {checks.Length} failed");

        return failed == 0 ? 0 : 1;
    }

    private async Task Given_A_Request_Over_The_Cap_It_Never_Reaches_The_Server()
    {
        await using var rig = await Rig.StartAsync(time, new Caps(InputTokens: 1_000));

        var refused = await Throws<BudgetExhaustedException>(
            () => rig.Client.GetResponseAsync(new string('x', 6_000)));

        Expect(refused.Message.Contains("of the run cap of 1,000 are left", StringComparison.Ordinal), refused.Message);
        Expect(rig.Loopback.Requests == 0, $"the loopback got {rig.Loopback.Requests} requests");
    }

    private async Task Given_No_Usage_The_Request_Is_Charged_Its_Reservation()
    {
        await using var rig = await Rig.StartAsync(time, new Caps(OutputPerRequest: 64), model: "loopback-nousage");

        await rig.Client.GetResponseAsync(Question);

        ExpectChargedAtWorstCase(rig);
    }

    private async Task Given_A_Usage_Report_The_Request_Is_Charged_Its_Usage()
    {
        await using var rig = await Rig.StartAsync(time, new Caps(OutputPerRequest: 64));

        var response = await rig.Client.GetResponseAsync(Question);

        Expect(rig.Account.Spent.ChargedAtWorstCase == 0, "a request with usage was charged at its worst case");
        Expect(rig.Account.Spent.InputTokens == response.Usage?.InputTokenCount, "the input charged is not the usage");
    }

    private async Task Given_A_Stream_Read_Halfway_It_Is_Charged_Its_Reservation()
    {
        await using var rig = await Rig.StartAsync(time, new Caps(OutputPerRequest: 64, Concurrency: 1));

        var read = 0;
        await foreach (var _ in rig.Client.GetStreamingResponseAsync(Question))
            if (++read == 2) break;

        ExpectChargedAtWorstCase(rig);

        // The slot came back too: with one slot, a second request would wait for ever
        await rig.Client.GetResponseAsync(Question).WaitAsync(TimeSpan.FromSeconds(20), time);
    }

    private async Task Given_A_Stream_Read_To_Its_End_It_Is_Charged_Its_Usage()
    {
        await using var rig = await Rig.StartAsync(time, new Caps(OutputPerRequest: 64));

        var text = "";
        await foreach (var update in rig.Client.GetStreamingResponseAsync(Question))
            text += update.Text;

        Expect(text == LoopbackReply.DefaultText, $"the stream read '{text}'");
        Expect(rig.Account.Spent.ChargedAtWorstCase == 0, "a stream with usage was charged at its worst case");
        Expect(
            rig.Account.Spent.OutputTokens == LoopbackReplies.CompletionTokens(LoopbackReplies.Default),
            $"the stream was charged {rig.Account.Spent.OutputTokens} output tokens");
    }

    private async Task Given_A_Stream_The_Server_Cuts_It_Is_Charged_Its_Reservation()
    {
        await using var rig = await Rig.StartAsync(time, new Caps(OutputPerRequest: 64), model: "loopback-cut");

        await Throws<Exception>(async () =>
        {
            await foreach (var _ in rig.Client.GetStreamingResponseAsync(Question))
            {
            }
        });

        ExpectChargedAtWorstCase(rig);
    }

    private async Task Given_A_Cancelled_Request_It_Is_Charged_Its_Reservation()
    {
        await using var rig = await Rig.StartAsync(time, new Caps(OutputPerRequest: 64));
        rig.Loopback.Hold = new TaskCompletionSource().Task;
        using var leaving = new CancellationTokenSource(TimeSpan.FromMilliseconds(200), time);

        await Throws<OperationCanceledException>(() => rig.Client.GetResponseAsync(Question, null, leaving.Token));

        ExpectChargedAtWorstCase(rig);
    }

    private async Task Given_Concurrent_Requests_Their_Reservations_Stay_Within_The_Cap()
    {
        var worst = Plan.WorstInput([new ChatMessage(ChatRole.User, Question)], null);
        var caps = new Caps(OutputPerRequest: 64, Concurrency: 16, InputTokens: worst * 5 + worst / 2);
        await using var rig = await Rig.StartAsync(time, caps);
        var gate = new TaskCompletionSource();
        rig.Loopback.Hold = gate.Task;

        var calls = Enumerable.Range(0, 16)
            .Select(_ => rig.Client.GetResponseAsync(Question))
            .ToList();
        gate.SetResult();
        var outcomes = await Task.WhenAll(calls.Select(Outcome));

        Expect(outcomes.Count(outcome => outcome is null) == 5, "not 5 of the 16 requests were answered");
        Expect(outcomes.Count(outcome => outcome is BudgetExhaustedException) == 11, "not 11 requests were refused");
        Expect(rig.Loopback.Requests == 5, $"the loopback got {rig.Loopback.Requests} requests");
    }

    private async Task Given_More_Requests_Than_Slots_At_Most_The_Concurrency_Are_In_Flight()
    {
        await using var rig = await Rig.StartAsync(time, new Caps(OutputPerRequest: 64, Concurrency: 2));
        rig.Loopback.Delay = TimeSpan.FromMilliseconds(20);

        await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => rig.Client.GetResponseAsync(Question)));

        Expect(rig.Loopback.MostInFlight <= 2, $"{rig.Loopback.MostInFlight} requests were in flight at once");
        Expect(rig.Loopback.Requests == 8, $"the loopback got {rig.Loopback.Requests} requests");
    }

    private async Task Given_Options_Of_The_Caller_The_Output_Cap_Lands_On_A_Copy()
    {
        await using var rig = await Rig.StartAsync(time, new Caps(OutputPerRequest: 64));
        var options = new ChatOptions { MaxOutputTokens = 4_000 };

        await rig.Client.GetResponseAsync(Question, options);

        Expect(options.MaxOutputTokens == 4_000, $"the caller's options now cap at {options.MaxOutputTokens}");
        Expect(rig.Loopback.LastOutputCap == 64, $"the request capped its output at {rig.Loopback.LastOutputCap}");
    }

    private async Task Given_Another_Host_The_Guard_Refuses_Before_Sending()
    {
        using var factory = new ClientFactory(Target());

        var refused = await Throws<InvalidOperationException>(
            () => factory.Live.GetAsync(new Uri("https://other.example.test/v1/models")));

        Expect(refused.Message.StartsWith("Refused a request", StringComparison.Ordinal), refused.Message);
        Expect(!refused.Message.Contains(Configured.Host, StringComparison.Ordinal), "the refusal names the endpoint");
        Expect(factory.Sent == 0, $"the guard let {factory.Sent} requests through");
    }

    // The redirect goes to 127.0.0.1 on another path, which the loopback's own guard allows: with redirects on, the
    // client follows it and the request counts below are what fails
    private async Task Given_A_Redirect_To_Another_Host_No_Second_Request_Leaves()
    {
        await using var rig = await Rig.StartAsync(time, new Caps(OutputPerRequest: 64));
        rig.Loopback.RedirectTo = new Uri($"http://127.0.0.1:{rig.Loopback.Endpoint.Port}/v1/models");

        var failed = await Throws<ClientResultException>(() => rig.Client.GetResponseAsync(Question));

        Expect(failed.Status == 302, $"the client saw {failed.Status}");
        Expect(rig.Loopback.Requests == 1, $"the loopback got {rig.Loopback.Requests} requests");
        Expect(rig.Factory.Sent == 1, $"the guard let {rig.Factory.Sent} requests through");
    }

    private async Task Given_Http_To_A_Remote_Host_The_Guard_Refuses_It()
    {
        using var factory = new ClientFactory(Target());

        var refused = await Throws<InvalidOperationException>(
            () => factory.Live.GetAsync(new Uri($"http://{Configured.Host}/v1/models")));

        Expect(refused.Message.StartsWith("Refused a request", StringComparison.Ordinal), refused.Message);
        Expect(!refused.Message.Contains(Configured.Host, StringComparison.Ordinal), "the refusal names the endpoint");
        Expect(factory.Sent == 0, $"the guard let {factory.Sent} requests through");
    }

    private Task Given_A_Key_In_An_Exception_Message_It_Is_Redacted()
    {
        var target = Target(key: PlantedKey);
        var failure = new InvalidOperationException(
            $"401: Authorization: Bearer {PlantedKey}, x-api-key: plantedValue, key {PlantedKey}, sk-plantedOther12");

        string[] printed =
        [
            Redaction.Describe(failure, target),
            target.Describe(),
            target.ToString()
        ];

        foreach (var text in printed)
        {
            Expect(!text.Contains("planted", StringComparison.Ordinal), $"a printed text holds a secret: {text}");
            Expect(!text.Contains(Configured.Host, StringComparison.Ordinal), $"a printed text holds the host: {text}");
        }

        return Task.CompletedTask;
    }

    // A socket or DNS error, as SocketsHttpHandler words it, under the SDK's exception
    private Task Given_The_Host_In_An_Inner_Exception_It_Is_Redacted()
    {
        var target = Target();
        var host = Configured.Host.ToUpperInvariant();
        var failure = new InvalidOperationException(
            $"POST {Configured}/chat/completions failed.",
            new HttpRequestException(
                $"Name or service not known ({host}:443)",
                new IOException($"Connection refused {Configured.Authority}, plantedInner")));

        var described = Redaction.Describe(failure, target);

        Expect(!described.Contains(Configured.Host, StringComparison.OrdinalIgnoreCase),
            $"it holds the host: {described}");
        Expect(described.Contains("plantedInner", StringComparison.Ordinal), $"it skips the inner one: {described}");

        return Task.CompletedTask;
    }

    private Task Given_An_Idn_Host_On_Another_Port_Every_Spelling_Is_Hidden()
    {
        var endpoint = new Uri("https://b\u00fccher.example.test:8443/v1");
        var target = Target() with { Endpoint = endpoint };
        string[] spellings =
        [
            endpoint.Host,
            endpoint.IdnHost,
            endpoint.Authority,
            $"{endpoint.IdnHost}:8443",
            $"{endpoint.Host}:8443"
        ];

        foreach (var spelling in spellings)
        {
            var described = Redaction.Describe(new HttpRequestException($"failed ({spelling}) at {spelling}"), target);

            Expect(!described.Contains("example.test", StringComparison.OrdinalIgnoreCase), $"it holds {described}");
            Expect(!described.Contains("cher", StringComparison.OrdinalIgnoreCase), $"it holds {described}");
        }

        return Task.CompletedTask;
    }

    private async Task Given_A_Server_Error_The_Sdk_Sends_One_Request()
    {
        await using var rig = await Rig.StartAsync(time, new Caps(OutputPerRequest: 64));
        rig.Loopback.Failing = true;

        var failed = await Throws<ClientResultException>(() => rig.Client.GetResponseAsync(Question));

        Expect(failed.Status == 500, $"the client saw {failed.Status}");
        Expect(rig.Loopback.Requests == 1, $"the loopback got {rig.Loopback.Requests} requests");
        Expect(rig.Factory.Sent == rig.Account.Sent, $"{rig.Factory.Sent} sent against {rig.Account.Sent} budgeted");
    }

    private Task Given_A_Ledger_It_Round_Trips()
    {
        var path = Path.Combine(Path.GetTempPath(), $"typeshift-ledger-{Guid.NewGuid():N}.json");
        try
        {
            var ledger = Ledger.Empty(path);
            ledger.Record(Entry(requests: 1));
            ledger.Record(Entry(requests: 2));

            var read = Ledger.Read(path);

            Expect(read.Entries.Count == 1, $"the ledger holds {read.Entries.Count} entries");
            Expect(Json(read.Entries) == Json([Entry(requests: 2)]), "the entry read back differs");
            Expect(read.Before.Requests == 2, $"the ledger's totals hold {read.Before.Requests} requests");
            Expect(!File.Exists(path + ".tmp"), "the temporary file stayed");
        }
        finally
        {
            File.Delete(path);
        }

        return Task.CompletedTask;
    }

    private Task Given_A_Corrupt_Ledger_Live_Commands_Refuse()
    {
        var path = Path.Combine(Path.GetTempPath(), $"typeshift-ledger-{Guid.NewGuid():N}.json");
        try
        {
            foreach (var corrupt in new[] { "{ not json", "{}", "null", """{ "entries": [ { "at": 1 } ] }""" })
            {
                File.WriteAllText(path, corrupt);

                var refused = Throws<ConfigurationException>(() => Ledger.Read(path));

                Expect(
                    refused.Message
                        == $"The ledger at {path} cannot be read. Restore it from git before spending more.",
                    refused.Message);
            }
        }
        finally
        {
            File.Delete(path);
        }

        return Task.CompletedTask;
    }

    private Task Given_A_Missing_Ledger_Live_Commands_Refuse()
    {
        var path = Path.Combine(Path.GetTempPath(), $"typeshift-ledger-{Guid.NewGuid():N}.json");

        var refused = Throws<ConfigurationException>(() => Ledger.Read(path));

        Expect(
            refused.Message == $"The ledger at {path} is missing. Restore it from git before spending more.",
            refused.Message);

        return Task.CompletedTask;
    }

    private Task Given_An_Entry_Without_Eur_It_Is_Priced_At_The_Dearest_Model()
    {
        var path = Path.Combine(Path.GetTempPath(), $"typeshift-ledger-{Guid.NewGuid():N}.json");
        var prices = new PriceBook(
        [
            ("cheap", new Prices(Input: 1m, Output: 5m, Cached: 0.5m)),
            ("dear", new Prices(Input: 2m, Output: 10m, Cached: 1m))
        ]);
        try
        {
            File.WriteAllText(path, Json([Entry(requests: 1) with { Eur = null, Models = ["cheap", "dear"] }]));

            var priced = Ledger.Read(path, prices);
            var unpriced = Ledger.Read(path);

            Expect(priced.Before.Eur == 0.003m, $"the entry counts {priced.Before.Eur} EUR, not 0.003");
            Expect(unpriced.Before.Eur == 0m, $"without prices the entry counts {unpriced.Before.Eur} EUR");
        }
        finally
        {
            File.Delete(path);
        }

        return Task.CompletedTask;
    }

    private async Task Given_A_Ledger_Write_That_Throws_The_Request_Slot_Comes_Back()
    {
        var failure = new IOException("disk full");
        var account = new BudgetAccount(new Caps(Concurrency: 1), LedgerTotals.None, _ => throw failure);
        var reservation = await account.EnterAsync(100, 10, null, CancellationToken.None);

        account.Settle(reservation, usage: null);

        Expect(account.FreeSlots == 1, $"{account.FreeSlots} slots are free");
        Expect(account.Reserved == (0, 0), $"{account.Reserved} stays reserved");
        Expect(account.RecordFailure == failure, "the failed write was not kept");

        var refused = await Throws<BudgetExhaustedException>(
            () => account.EnterAsync(100, 10, null, CancellationToken.None));

        Expect(refused.Message.Contains("ledger could not be written", StringComparison.Ordinal), refused.Message);
    }

    private async Task Given_A_Cancelled_Wait_For_A_Slot_Its_Reservation_Is_Released()
    {
        var account = new BudgetAccount(new Caps(Concurrency: 1), LedgerTotals.None);
        var first = await account.EnterAsync(100, 10, null, CancellationToken.None);
        using var leaving = new CancellationTokenSource();
        var waiting = account.EnterAsync(100, 10, null, leaving.Token);
        leaving.Cancel();

        await Throws<OperationCanceledException>(() => waiting);

        Expect(account.Reserved == (100, 10), $"{account.Reserved} is reserved, not the first request's alone");
        Expect(account.Sent == 1, $"{account.Sent} requests were sent");
        Expect(account.Spent.Requests == 0, $"{account.Spent.Requests} requests were charged");

        account.Settle(first, usage: null);

        Expect(account.Reserved == (0, 0), $"{account.Reserved} stays reserved");
        Expect(account.FreeSlots == 1, $"{account.FreeSlots} slots are free");
    }

    // A directory at the ledger's path makes the move fail after the temporary file was written
    private Task Given_A_Ledger_Move_That_Fails_No_Temporary_File_Stays()
    {
        var path = Path.Combine(Path.GetTempPath(), $"typeshift-ledger-{Guid.NewGuid():N}.json");
        Directory.CreateDirectory(path);
        try
        {
            var ledger = Ledger.Empty(path);

            Throws<IOException>(() => ledger.Record(Entry(requests: 1)));

            Expect(Directory.GetFiles(Path.GetDirectoryName(path)!, Path.GetFileName(path) + ".*.tmp").Length == 0,
                "a temporary file stayed");
        }
        finally
        {
            Directory.Delete(path);
        }

        return Task.CompletedTask;
    }

    private Task Given_A_Temporary_Name_Already_Taken_The_Ledger_Is_Still_Written()
    {
        var path = Path.Combine(Path.GetTempPath(), $"typeshift-ledger-{Guid.NewGuid():N}.json");
        Directory.CreateDirectory(path + ".tmp");
        try
        {
            var ledger = Ledger.Empty(path);

            ledger.Record(Entry(requests: 1));

            Expect(File.Exists(path), "the ledger was not written");
            Expect(Directory.Exists(path + ".tmp"), "the name the old code used was touched");
            Expect(Directory.GetFiles(Path.GetDirectoryName(path)!, Path.GetFileName(path) + ".*.tmp").Length == 0,
                "a temporary file stayed");
        }
        finally
        {
            File.Delete(path);
            Directory.Delete(path + ".tmp");
        }

        return Task.CompletedTask;
    }

    private async Task Given_The_Loopback_The_Live_Guard_Refuses_It()
    {
        using var factory = new ClientFactory(Target());

        var refused = await Throws<InvalidOperationException>(
            () => factory.Live.GetAsync(new Uri("https://127.0.0.1/v1/models")));

        Expect(refused.Message.StartsWith("Refused a request", StringComparison.Ordinal), refused.Message);
        Expect(factory.Sent == 0, $"the guard let {factory.Sent} requests through");
    }

    private Task Given_Missing_Configuration_Each_Variable_Is_Named()
    {
        var none = Throws<ConfigurationException>(() => LiveTarget.Read(_ => null));
        var modelOnly = Throws<ConfigurationException>(() => LiveTarget.Read(Variables(("TYPESHIFT_LIVE_ENDPOINT",
            Configured.ToString()))));

        Expect(
            none.Message == "Missing configuration: set TYPESHIFT_LIVE_ENDPOINT and TYPESHIFT_LIVE_MODEL. "
                + "dry-run lists every variable.",
            none.Message);
        Expect(
            modelOnly.Message == "Missing configuration: set TYPESHIFT_LIVE_MODEL. dry-run lists every variable.",
            modelOnly.Message);

        return Task.CompletedTask;
    }

    private Task Given_An_Endpoint_Without_Https_The_Configuration_Is_Refused()
    {
        foreach (var endpoint in new[] { $"http://{Configured.Host}/v1", "api.example.test/v1" })
        {
            var refused = Throws<ConfigurationException>(() => LiveTarget.Read(Variables(
                ("TYPESHIFT_LIVE_ENDPOINT", endpoint),
                ("TYPESHIFT_LIVE_MODEL", "model"))));

            Expect(
                refused.Message == "TYPESHIFT_LIVE_ENDPOINT must be an https URL, such as https://api.example.com/v1.",
                refused.Message);
        }

        return Task.CompletedTask;
    }

    private Task Given_An_Api_Other_Than_OpenAi_The_Configuration_Is_Refused()
    {
        var refused = Throws<ConfigurationException>(() => LiveTarget.Read(Variables(
            ("TYPESHIFT_LIVE_ENDPOINT", Configured.ToString()),
            ("TYPESHIFT_LIVE_MODEL", "model"),
            ("TYPESHIFT_LIVE_API", "anthropic"))));

        Expect(refused.Message.StartsWith("TYPESHIFT_LIVE_API must be openai", StringComparison.Ordinal),
            refused.Message);

        return Task.CompletedTask;
    }

    private async Task Given_The_Loopback_Each_Reply_Shape_Parses_In_The_OpenAI_Client()
    {
        await using var rig = await Rig.StartAsync(time, new Caps(OutputPerRequest: 64));
        using var schema = JsonDocument.Parse("""{ "type": "object", "properties": {} }""");
        var tool = AIFunctionFactory.CreateDeclaration("lookup", "Looks the refund up.", schema.RootElement.Clone());

        var text = await rig.Client.GetResponseAsync(Question);
        var call = await rig.Client.GetResponseAsync(Question, new ChatOptions { Tools = [tool] });
        var streamed = await rig.Client.GetStreamingResponseAsync(Question).ToChatResponseAsync();
        await using var missing = await Rig.StartAsync(time, new Caps(OutputPerRequest: 64), model: "loopback-404");
        var notFound = await Throws<ClientResultException>(() => missing.Client.GetResponseAsync(Question));

        Expect(text.Text == LoopbackReply.DefaultText, $"the text read '{text.Text}'");
        Expect(text.Usage?.OutputTokenCount > 0, "the text came without usage");
        Expect(
            call.Messages.SelectMany(message => message.Contents).OfType<FunctionCallContent>().Single().Name
                == "lookup",
            "the tool call names another tool");
        Expect(streamed.Text == LoopbackReply.DefaultText, $"the stream read '{streamed.Text}'");
        Expect(streamed.Usage?.OutputTokenCount > 0, "the stream came without usage");
        Expect(notFound.Status == 404, $"the missing model answered {notFound.Status}");
    }

    private static void ExpectChargedAtWorstCase(Rig rig)
    {
        var worst = Plan.WorstInput([new ChatMessage(ChatRole.User, Question)], null);
        var spent = rig.Account.Spent;

        Expect(spent.ChargedAtWorstCase == 1, $"{spent.ChargedAtWorstCase} requests were charged at their worst case");
        Expect(spent.InputTokens == worst, $"{spent.InputTokens} input tokens charged, {worst} reserved");
        Expect(spent.OutputTokens == 64, $"{spent.OutputTokens} output tokens charged against a cap of 64");
        Expect(rig.Account.Reserved == (0, 0), $"{rig.Account.Reserved} stays reserved");
    }

    private static LiveTarget Target(string? key = null) =>
        LiveTarget.Read(Variables(
            ("TYPESHIFT_LIVE_ENDPOINT", Configured.ToString()),
            ("TYPESHIFT_LIVE_MODEL", "model"),
            ("TYPESHIFT_LIVE_KEY_SOURCE", key is null ? "proxy" : "env"),
            ("TYPESHIFT_LIVE_API_KEY", key)));

    private static Func<string, string?> Variables(params (string Name, string? Value)[] given) =>
        name => given.FirstOrDefault(variable => variable.Name == name).Value;

    private static LedgerEntry Entry(int requests) =>
        new(
            At: new DateTimeOffset(2026, 12, 16, 10, 0, 0, TimeSpan.Zero),
            Command: "smoke",
            Typeshift: "1.0.0-beta.1",
            Api: LiveTarget.OpenAi,
            Models: ["model"],
            Requests: requests,
            InputTokens: 1_000,
            CachedInputTokens: 0,
            OutputTokens: 100,
            ChargedAtWorstCase: 0,
            Eur: 0.01m);

    private static string Json(IReadOnlyList<LedgerEntry> entries) =>
        JsonSerializer.Serialize(new LedgerDocument(entries), ResultJsonContext.Default.LedgerDocument);

    private static async Task<Exception?> Outcome(Task task)
    {
        try
        {
            await task;
            return null;
        }
        catch (Exception exception)
        {
            return exception;
        }
    }

    private static async Task<T> Throws<T>(Func<Task> act) where T : Exception =>
        await Outcome(act()) switch
        {
            T expected => expected,
            null => throw new InvalidOperationException($"Expected {typeof(T).Name}, and nothing was thrown."),
            var other => throw new InvalidOperationException(
                $"Expected {typeof(T).Name}, got {Redaction.Describe(other, null)}")
        };

    private static T Throws<T>(Action act) where T : Exception
    {
        try
        {
            act();
        }
        catch (T expected)
        {
            return expected;
        }

        throw new InvalidOperationException($"Expected {typeof(T).Name}, and nothing was thrown.");
    }

    private static void Expect(bool holds, string otherwise)
    {
        if (!holds) throw new InvalidOperationException(otherwise);
    }

    // A loopback, the factory's client for it on a model, and the budget in front of that client
    private sealed class Rig(LoopbackProvider loopback, ClientFactory factory, BudgetAccount account, string model)
        : IAsyncDisposable
    {
        public LoopbackProvider Loopback => loopback;

        public ClientFactory Factory => factory;

        public BudgetAccount Account => account;

        public IChatClient Client { get; } =
            new BudgetChatClient(factory.CreateLoopback(loopback.Endpoint, model), account);

        public static async Task<Rig> StartAsync(
            TimeProvider time,
            Caps caps,
            string model = LoopbackProvider.DefaultModel)
        {
            var loopback = new LoopbackProvider(time);
            await loopback.StartAsync();

            return new Rig(loopback, new ClientFactory(), new BudgetAccount(caps, LedgerTotals.None), model);
        }

        public async ValueTask DisposeAsync()
        {
            factory.Dispose();
            await loopback.DisposeAsync();
        }
    }
}
