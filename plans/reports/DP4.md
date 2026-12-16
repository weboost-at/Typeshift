# DP4 report

Commits: b775974 DP2 review fixes (items 18, 19, 20); 0f0fb9e DefaultProviders scenario, samples, models.md section;
be1aa6a the other guide pages and architecture.md.
Checks: check.sh full FULL GREEN, summary "be1aa6a full, 0 uncommitted"; suite 2648/0, three runs and da-DK.
Samples: Hosting/StoredProviderResolver.cs (StoredProviderResolver, SettingsProviderResolver), Scenarios/DefaultProviders.cs
(registration region in ShowRegistration, scenario with a private RecordingConnector), Program.cs calls it after NoContainer.
Pages: models.md (`### A default provider per run`, two table rows, failure row, warning, BYOK bullet), registration,
glossary (new row), observability, what-is-typeshift, settings-and-stores, how-a-run-works, multi-agent, architecture.
Slip: subject of b775974's sibling 0f0fb9e is 75 characters (lint warned, I committed anyway); history not rewritten.
Deviations: the scenario checks `answer.Text` non-empty (ResearchAgent's canned answer differs from `Answer`); the
resolver proof is the connector log. No CHANGELOG line (docs and samples only). Links point at `#the-default-provider`
and `#a-default-provider-per-run`; MP1 rewrites models.md.
README proposal: none. Not changed: status.md (DP2 did).
