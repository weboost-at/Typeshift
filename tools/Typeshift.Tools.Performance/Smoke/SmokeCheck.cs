namespace Typeshift.Tools.Performance.Smoke;

// What a check is handed: the environment, the evidence scope of its own trace, whether this is the retry with the
// blunter prompt, and the token that ends the invocation
internal sealed record SmokeRun(SmokeEnvironment Env, Evidence.Scope Scope, bool Blunt, CancellationToken Ct)
{
    public string Prompt(string plain, string blunt) => Blunt ? blunt : plain;
}

// One row of the smoke. Requests, InputTokens and OutputPerRequest are its plan: the most it may send, and what a
// request of it may reserve. Retries marks a check whose result depends on what the model chooses to do, which runs
// once more with the blunter prompt when it ends inconclusive
internal sealed record SmokeCheck(
    string Name,
    int Requests,
    long InputTokens,
    int OutputPerRequest,
    bool Retries,
    Func<SmokeRun, Task<SmokeOutcome>> Run)
{
    // The output of a request that asks for a word or a sentence: room for a model that reasons first, which spent
    // 16 and 64 tokens on reasoning alone and left no text
    public const int OneWordOutput = 256;

    public long OutputTokens => (long)Requests * OutputPerRequest;
}
