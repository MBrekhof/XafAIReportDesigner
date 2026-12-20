REVIEW ONLY. No file changes, no state-changing git, no processes, no builds. Never open `appsettings.Development.json` or `appsettings.Local.json`.

## What is reviewed

The uncommitted change on branch `rpt-030-mistral`. Diff: `DOCS/reviews/2026-12-20-rpt-030/change.diff`. Key files: `XafAIReportDesigner/XafAIReportDesigner.Module/Services/AIModels.cs`, `poc/dx-benchmark.cs`, `poc/prompt-check.cs`, `poc/set-api-key.ps1` (renamed from `poc/set-anthropic-key.ps1`), `README.md`, `CLAUDE.md`, `DOCS/RPT-020-benchmark.md`.

Checks that pass: the solution build; `poc/translator-check.cs`; the key script on a copy with dummy keys (too short, first key, replaced key, wrong Anthropic key, new Anthropic key; the other keys stayed as they were); the request of the Mistral client goes to `https://api.eu.mistral.ai/v1/chat/completions` (seen in the HTTP events); the benchmark and `poc/prompt-check.cs -- 8` with the three Mistral models, with the results in the documents.

## The design

1. This card measures whether Mistral is good enough as an EU provider. Offering it in the apps is RPT-031, a later card.
2. `AIModels` gets an optional Mistral key and creates a client for every model whose name starts with `mistral-`, always on the EU address.
3. Both hosts still call `AIModels` without a Mistral key, so nothing changes for a user of the apps.
4. `poc/dx-benchmark.cs` uses the chat client of `AIModels` for Mistral, so the route of the apps is measured.

## Earlier rounds

None for this card.

## Accepted, do not report

- The hosts do not read `Mistral:ApiKey` and the dropdown has no Mistral models (RPT-031).
- "Fix Issues with AI" ignores the default model (RPT-031).
- API keys are plain text in a git-ignored settings file (the owner's rule).
- `LlmTornado` has version `*` (already so before this change).

## Scope

Correctness of this change only. Not wanted: style, naming, praise, redesigns, features for later cards. This is a single-user tool. An empty findings list is the right answer when the change is sound; do not pad.

## Questions

1. Does anything change for a user with only Anthropic or OpenAI keys?
2. Can a request for a Mistral model go to another address than `api.eu.mistral.ai`?
3. Can `poc/set-api-key.ps1` damage a settings file, change the key of another provider, or show a key?
4. Does any statement in the README, CLAUDE.md or the benchmark document contradict the code, another document or itself?
5. Every ASSUMPTION the change depends on: name the check that proves it, or say none exists.

## Finding format

For each finding: a severity (BLOCKING = data loss, a leaked key, or a wrong claim the design rests on; SHOULD-FIX; ACCEPTED-RISK), the file and line, the concrete input that goes wrong, a fix, and VERIFIED or ASSUMPTION.

Write findings as soon as you have them; be economical with tool calls.

The last line exactly:
BLOCKING: n, SHOULD-FIX: n, ACCEPTED-RISK: n
