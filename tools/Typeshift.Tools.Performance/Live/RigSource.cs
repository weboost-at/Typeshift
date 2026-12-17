using Typeshift.Tools.Performance.Loopback;
using Typeshift.Tools.Performance.Scenarios;

namespace Typeshift.Tools.Performance.Live;

// Where a row runs: the one rig over the provider, shared by every row since its client counts what is sent, or a
// loopback rig of the row's own that answers the same requests for nothing
internal sealed class RigSource(string name, TimeProvider time, Rig? live)
{
    public string Name { get; } = name;

    public async Task<Lease> LeaseAsync(int toolRounds = 1, string toolArguments = ScenarioContext.OrderArguments) =>
        live is not null
            ? new Lease(live, Owned: false)
            : new Lease(
                await Rig.CreateAsync(new LoopbackProvider(time)
                {
                    ToolRounds = toolRounds,
                    DefaultToolArguments = toolArguments
                }),
                Owned: true);

    internal sealed record Lease(Rig Rig, bool Owned) : IAsyncDisposable
    {
        public ValueTask DisposeAsync() => Owned ? Rig.DisposeAsync() : ValueTask.CompletedTask;
    }
}
