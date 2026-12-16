# Decisions: performance tests and a smoke against a real provider

Answers and rulings, newest section last. Never write the endpoint's URL, its host or the key into this file or any
other file of the repository.

## Owner answers and calls of the plan (ruled 2026-12-16, planning session)

1. **The API shape is OpenAI-compatible** (the owner's answer): Chat Completions at a base URL with
   `Authorization: Bearer`. The tool builds the `openai` shape only; `TYPESHIFT_LIVE_API` keeps its switch with that
   one value, so another shape is an addition later. The `request_credential` call takes no `header_name`.
2. **The first message of the first session** asks only for what is still open:

   > For the live performance checks I need three things before the key: 1. the API's base URL (for example
   > `https://api.example.com/v1`); 2. the model id to use, ideally a cheap one with tool calls and JSON-schema output,
   > not a reasoning model, and a second cheap model if there is one (for the policy's fallback check); 3. the price
   > per million input and output tokens, if you know it. Please don't paste the key here: once I know the host I'll
   > open a secure form for it. I'm building the offline parts meanwhile.

   Then the orchestrator keeps working. On the answer: `get_environment`, then `request_credential` for the host
   (`display_name` "Typeshift live tests"), then offer once to save `TYPESHIFT_LIVE_ENDPOINT`, `TYPESHIFT_LIVE_MODEL`
   (and the second model and prices) as environment variables with `update_environment`, so a successor session has
   them. The URL goes nowhere else: `plans/` is public with the repository. If the owner declines the variables, the
   orchestrator passes the URL to the live builder in its brief only and asks the owner again in a successor
   session, which cannot read the old one. The model ids and prices may go here (section "Endpoint" below), since the
   published numbers name the model.
3. **`TYPESHIFT001` stays on the model policy for 1.0.0-beta.1** (the plan's default): lift it in a later beta, after
   the smoke passed against two kinds of provider. F3.6 is not built; owner call listed.
4. **The spend ledger is committed**, `tools/Typeshift.Tools.Performance/ledger.json`, with dates, version, shape,
   model ids and token counts, no host, URL or key.
5. **Where users read the numbers:** `docs/contributing/status.md#measurements` holds the tables; a section
   `## What a run costs` in `docs/guide/how-a-run-works.md` states the facts a user acts on and links the table. It is a
   new section of an existing page, so it needs no owner call; its fact-map row of AGENTS.md is updated with it.
6. **Published numbers name the API shape and the model id**, never the URL or the vendor.
7. **Caps:** 4 EUR over the ledger, 1 EUR per invocation; the fifth euro stays for the release-time smoke.
8. **The smoke in the release checklist** runs "when a key is at hand"; it is required only before lifting an
   `[Experimental]` mark.

## Endpoint

Filled in by the session that receives the owner's answer: API shape, model ids, prices per million tokens, the date
the credential was saved, the probe's status code. No URL, no host.

- API shape: OpenAI-compatible Chat Completions (`TYPESHIFT_LIVE_API=openai`), Bearer key injected by the proxy.
- Models (orchestrator's default from the endpoint's model list; the owner named none): `qwen/qwen4-35b-a3b`
  (`TYPESHIFT_LIVE_MODEL`), fallback `z-ai/glm-5.3-flash` (`TYPESHIFT_LIVE_MODEL_2`). Overturn in `owner-calls.md` 1.
- Prices per million tokens: not given yet; LP5 asks nothing and records the token counts, the cost column stays
  empty until the owner gives them.
- Credential saved 2026-12-16 as a network secret of the session's environment; `TYPESHIFT_LIVE_ENDPOINT`,
  `_API`, `_MODEL`, `_MODEL_2` saved as environment variables (a session started after that reads them).
- Probe `GET <endpoint>/models`: 200 (2026-12-16).
- The owner pasted the key into the first session's chat; they were advised to rotate it and enter the new one in
  the form.

## Review of the ledger (ruled 2026-12-16, planning session)

9. **The host never enters a file.** Plan 2.12 step 2 "Record host, shape, model and prices in the progress notes"
   and "keep passing them on the command line from the progress notes" are void: `plans/progress/` and
   `plans/reports/` are committed and public. Model ids and prices go to "Endpoint" above; the URL lives only in the
   environment variable, or in the orchestrator's brief to the live builder.
10. **`check.sh full` covers the tool.** LP1 adds to `.claude/scripts/check.sh`, after the demos and only when
    `tools/Typeshift.Tools.Performance` exists: a build of it with `-warnaserror` and `dotnet run --project
    tools/Typeshift.Tools.Performance -c Release --no-build -- check`. LP4 adds `-- smoke --offline`. Both are free and
    offline, so FULL GREEN speaks for the tool too. These two slices may edit that file.
11. **The spend ledger is committed after every `--spend` run**, in a commit of its own, before anything else, so a
    builder cut off later loses no spend.
12. **The decision LP3 drafts (`D9x`) is D93**, with the status "In force" like its index row. The extras take D94 and
    D95 (`plans/extras-and-release/decisions.md` 7).
