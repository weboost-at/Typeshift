using Typeshift.Tools.Performance.Loopback;
using Typeshift.Tools.Performance.Measuring;

namespace Typeshift.Tools.Performance.Scenarios;

// What every scenario gets: the clock, the sampler of the effort chosen, and the report to add its rows to
internal sealed record ScenarioContext(TimeProvider Time, Sampler Sampler, Report Report, SpanClock Spans)
{
    public const string Prompt = "Where is my order A-1001?";

    public const string OrderArguments = """{"orderId":"A-1001"}""";

    public Effort Effort => Sampler.Effort;

    public Task<Rig> RigAsync(LoopbackProvider? loopback = null) => Rig.CreateAsync(loopback ?? new(Time));

    // The same scenario under another effort, such as one with fewer pairs
    public ScenarioContext With(Effort effort) => this with { Sampler = new Sampler(Time, Spans, effort) };
}
