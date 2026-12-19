REVIEW ONLY. No file changes, no state-changing git, no processes, no builds. Never open `appsettings.Development.json` or `appsettings.Local.json`.

## What is reviewed

The uncommitted change on branch `rpt-025-gpt6-benchmark`. Diff: `DOCS/reviews/2026-12-19-rpt-025/change.diff`. Key files: `XafAIReportDesigner/XafAIReportDesigner.Web/Program.cs`, `XafAIReportDesigner/XafAIReportDesigner.Web/Services/AIReportService.cs`, `XafAIReportDesigner/XafAIReportDesigner.ReportDesigner/AIReportDesignerForm.cs`, `XafAIReportDesigner/XafAIReportDesigner.ReportDesigner/Program.cs`, `poc/dx-benchmark.cs`, `poc/set-anthropic-key.ps1`, `DOCS/RPT-020-benchmark.md`, `README.md`, `CLAUDE.md`.

Checks that pass: the solution build; Generate, Modify and "Fix Issues with AI" clicked in the web app with the new default; the WinForms app starts; the benchmark and `poc/prompt-check.cs` with the results in the document; the key script on a copy with a dummy key (a bad key, a first key, a replaced key).

## The design

1. The default model for Generate and Modify is gpt-6-luna instead of gpt-5.4-mini. The unused setting `OpenAI:Model` is now `OpenAI:GenerateModel`, the name the code reads.
2. DevExpress's "Fix Issues with AI" calls tools, which OpenAI refuses for gpt-6 models on the Chat Completions API that LLMTornado uses here. Both hosts pin it to gpt-5.4-mini in the code.
3. The benchmark can run Claude models through the official Anthropic SDK. DevExpress forces tool calls (`RequiredChatToolMode`), which Claude Opus 5.5 refuses, so the benchmark replaces the forced call with an instruction, for `claude-*` models only.
4. `poc/set-anthropic-key.ps1` stores the key in the git-ignored `appsettings.Development.json`.

## Earlier rounds

None.

## Accepted, do not report

- The model names are literals in both hosts, and the pinned model is not a setting.
- The API keys are plain text in a git-ignored settings file (the owner's rule).
- `poc/dx-benchmark.cs` does not check the customer per invoice (documented).

## Scope

Correctness of this change only. Not wanted: style, naming, praise, redesigns, features for later cards. This is a single-user tool. An empty findings list is the right answer when the change is sound; do not pad.

## Questions

1. For each finding of earlier rounds: FIXED / NOT FIXED / OBSOLETE. (There are none.)
2. Is there any path left where a gpt-6 model reaches "Fix Issues with AI", in either host?
3. Does any other code, setting or document still assume the old default model or the old setting name?
4. Can `poc/set-anthropic-key.ps1` damage the settings file or show the key, for a settings file a person could really have?
5. Does the workaround in `poc/dx-benchmark.cs` change anything for the OpenAI models, so that the earlier results no longer compare?
6. Does any statement in the benchmark document, README or CLAUDE.md contradict the code or itself?
7. Every ASSUMPTION the change depends on: name the check that proves it, or say none exists.

## Finding format

For each finding: a severity (BLOCKING = data loss, a leaked key, or a wrong claim the design rests on; SHOULD-FIX; ACCEPTED-RISK), the file and line, the concrete input that goes wrong, a fix, and VERIFIED or ASSUMPTION.

Write findings as soon as you have them; be economical with tool calls.

The last line exactly:
BLOCKING: n, SHOULD-FIX: n, ACCEPTED-RISK: n
