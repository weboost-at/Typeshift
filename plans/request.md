# The request: 1.0.0-beta.1

The owner's words, verbatim, from the planning session of 2026-12-16. Summaries paraphrase and drift; this file
does not.

## The message

> A new agent is meant to implement the plan that you cook up here with sub-agents which each work on every detail
> in more detail again.
>
> My skills repo was extended: https://github.com/Maxi10022/agent-skills
> I want this repo to use the updated and new skills when working.
> This should make long-horizon work much more sustainable, I hope to test this out for the next release
> development.
>
> Dependabot PRs are now all closed, they were new ones, none of those you knew existed anymore. I also accept all
> the known-gaps and how you want to resolve them, without looking further into it for now.
> The v8 was released.
>
> Three things I want to add to the agent work for the next milestone:
>
> 1. Allow configuring a runtime-resolved `ChatProvider` as the default provider, so agents automatically use the
>    dynamically configured provider without requiring explicit `.WithProvider()` calls.
> 2. "Providers your customers brings" is the wrong frame but the right feature, it should be documented in a more
>    techincal manner. In general, a more technical oriented docs page.
> 3. Actual performance tests with a real provider, I'll provide an API key and URL later on (the agent should
>    prompt me immediately at the start of the next run so it can test later on, it gets 5 EUR of credits on that
>    key)

## The owner's answers to the planning questions

| Question | Answer |
|---|---|
| Besides your three items, what else should 1.0.0-beta.1 include? | Three + small extras: DecisionRequestContent registered with Microsoft.Extensions.AI's JSON options, AG-UI's own approval payload, and WithConsoleTrace(). The new packages come in later betas, one per beta. |
| What kind of endpoint will the performance-test key be for? | OpenAI-compatible: chat completions at a base URL with a Bearer key. |
| At the end of each phase, may the orchestrator start its own successor cloud session? | Yes, it starts successors: same branch, a prompt that points to `plans/RESUME.md`. |
| Where should the build's ledger live? | `plans/` in this repository, committed with the work; the owner may delete it from main after the release. |

## Standing rules from earlier rounds

These came from the alpha.8 build. They are recorded in `AGENTS.md` and `docs/contributing/decisions.md`, which are
the source; this list only points at them.

- The owner's library vision overrides earlier owner decisions. A decision that fits the vision the agent may make
  itself, and says so in its report.
- From the first beta every release only adds (D91): no removed or changed public member, the stamp version stays
  25, interfaces grow only by members with a default body, stored documents keep reading. `[Experimental]` APIs may
  still change.
- Models: provider selection and model selection are two different things; support the whole range, from a local
  model to providers the customer owns; fallback and timeout are typed, inline like Polly, and overridable at run
  time. The agent names its provider by key only. A missing default provider or model throws, and so does an
  unknown provider. A run's provider and policy serve the whole run; each sub-agent keeps its model.
- Keep the samples up to date, always. `README.md` is the owner's text: propose changes, never edit it.
- Ask before merging, removing or rewriting a whole docs page. The rewrite of `docs/guide/models.md` is asked for
  by item 2 above.
- Never weaken or skip a test to get green. No pull request unless the owner asks. Push only to the session's branch.
- Stop and ask before anything destructive or outside this repository: GitHub settings, other repositories,
  packages, tags, and calls to a real provider beyond what the live-provider plan budgets.
- In text to the owner, never name a recorded decision by its number alone; say in a few words what it is.
- The known gaps of `docs/contributing/status.md#known-gaps` are accepted for 1.0 as they stand.

## The owner, 2026-12-17, after phase 6 (verbatim)

> You have my go for editing the AGENTS.md file.
> Also help me with the complete beta deployment once we are ready.
> You may start a successor session.
>
> Performance tests should be plain M.E.AI vs Typeshift and can use much more tokens then you'd expect.
> Note that the performance tests should be documented in the repository and be made available in the docs as well.
> For the default QWEN model:
> Input: 0,066 EUR / 1 Mio. Tokens
> Cached Input: 0,012 EUR / 1 Mio. Tokens
> Output: 0,396 EUR / 1 Mio. Tokens
>
> GLM 5.3 Flash:
> Input: 0,12 EUR / 1 Mio. Tokens
> Cached Input: 0,03 EUR / 1 Mio. Tokens
> Output: 0,48 EUR / 1 Mio. Tokens
