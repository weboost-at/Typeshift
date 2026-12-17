using System.Text;
using Typeshift.Tools.Performance.Clients;
using Typeshift.Tools.Performance.Measuring;

namespace Typeshift.Tools.Performance.Scenarios;

// M0: a raw POST of a 1 KB body to the loopback, the floor under every other row: the HTTP client and the server,
// without the SDK, Microsoft.Extensions.AI or Typeshift
internal static class HttpFloor
{
    public static async Task RunAsync(ScenarioContext context, CancellationToken ct)
    {
        await using var rig = await context.RigAsync();
        using var factory = new ClientFactory();

        var body = Encoding.UTF8.GetBytes(
            $$"""{"model":"loopback","messages":[{"role":"user","content":"{{new string('x', 1000)}}"}]}""");
        var address = new Uri(rig.Loopback.Endpoint, "chat/completions");

        var post = Variant.Of("POST", async token =>
        {
            using var content = new ByteArrayContent(body);
            content.Headers.ContentType = new("application/json");
            using var response = await factory.Loopback.PostAsync(address, content, token);
            await response.Content.ReadAsByteArrayAsync(token);
        });

        var result = await context.Sampler.SingleAsync(post, ct);
        context.Report.Single("M0", "HTTP floor", "POST of 1 KB", result);
    }
}
