REVIEW ONLY. No file changes, no state-changing git, no processes, no builds. Never open `appsettings.Development.json` or `appsettings.Local.json`.

## What is reviewed

The uncommitted change on branch `rpt-031-mistral-in-hosts`. Diff: `DOCS/reviews/2026-12-20-rpt-031/change.diff`. Key files: `XafAIReportDesigner/XafAIReportDesigner.Module/Services/AIModels.cs`, `Program.cs` and `appsettings.json` of both hosts, `poc/translator-check.cs`, `README.md`, `CLAUDE.md`, `DOCS/RPT-020-benchmark.md`, `SESSION_HANDOFF.md`.

Checks that pass: the solution build; `poc/translator-check.cs`, with three new assertions for `AIModels`; with only a Mistral key: Generate and Modify in the web app and in the WinForms app, and "Fix Issues with AI" in the web app (misspelled field 10 of 10 repaired; misspelled relation: advice only, the same as claude-opus-5-5); Modify 40 of 40 on mistral-5-flash; with all keys set and Claude as default: "Fix Issues with AI" in the web app, 8 runs.

## The design

1. Both hosts read `Mistral:ApiKey` and pass it to `AIModels`. The dropdown offers mistral-5-flash when that key is set.
2. "Fix Issues with AI" (a DevExpress feature that calls tools) runs on the default model when that is a Mistral model, so that nothing goes to a provider outside the EU. In every other case it runs on claude-opus-5-5, or on gpt-5.4-mini without an Anthropic key, as before.
3. Mistral gets two corrections in `AIModels`: no answer schema next to a forced tool call, because Mistral answers 400 to that; and text next to a tool call is dropped, because DevExpress puts all text of the conversation in front of the JSON answer and then cannot read it.
4. Our own pipeline uses no tools, so neither correction touches it.

## Earlier rounds

None for this card.

## Accepted, do not report

- When several keys are set, the dropdown offers the models of all those providers, also with a Mistral default (the README says so).
- "Fix Issues with AI" was not run in the WinForms app on Mistral (the handoff says so).
- API keys are plain text in a git-ignored settings file (the owner's rule).
- `LlmTornado` has version `*` (already so before this change).

## Scope

Correctness of this change only. Not wanted: style, naming, praise, redesigns, features for later cards. This is a single-user tool. An empty findings list is the right answer when the change is sound; do not pad.

## Questions

1. Does anything change for a user with only Anthropic or OpenAI keys?
2. The constructor of `AIModels` has a new order of parameters, all strings. Is every caller in the repository updated?
3. Can a request go to a provider outside the EU when the default model is a Mistral model and no other model is picked?
4. Can the two corrections lose an answer, for example with streaming, or when a response holds both a tool call and the final answer?
5. Does any statement in the README, CLAUDE.md, the benchmark document or the handoff contradict the code, another document or itself?
6. Every ASSUMPTION the change depends on: name the check that proves it, or say none exists.

## Finding format

For each finding: a severity (BLOCKING = data loss, a leaked key, or a wrong claim the design rests on; SHOULD-FIX; ACCEPTED-RISK), the file and line, the concrete input that goes wrong, a fix, and VERIFIED or ASSUMPTION.

Write findings as soon as you have them; be economical with tool calls.

The last line exactly:
BLOCKING: n, SHOULD-FIX: n, ACCEPTED-RISK: n
