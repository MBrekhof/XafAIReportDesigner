REVIEW ONLY. No file changes, no state-changing git, no processes, no builds. Never open `appsettings.Development.json` or `appsettings.Local.json`.

## What is reviewed

The uncommitted change on branch `rpt-026-anthropic-default`. Diff: `DOCS/reviews/2026-12-19-rpt-026/change.diff`. Key files, all under `XafAIReportDesigner/`: `XafAIReportDesigner.Module/Services/AIModels.cs` (new), `XafAIReportDesigner.Module/Services/ReportSpecTranslator.cs` (`LayoutFingerprint`), `XafAIReportDesigner.Web/Program.cs`, `XafAIReportDesigner.Web/Services/AIReportService.cs`, `XafAIReportDesigner.Web/Components/Layout/MainLayout.razor`, `XafAIReportDesigner.ReportDesigner/Program.cs`, `XafAIReportDesigner.ReportDesigner/AIReportDesignerForm.cs`. Also `poc/set-anthropic-key.ps1`, `poc/prompt-check.cs`, `poc/generate-poc.cs`, `poc/translator-check.cs`, `README.md`, `CLAUDE.md`, `DOCS/RPT-020-benchmark.md`.

Checks that pass: the solution build; in the web app with only an Anthropic key: start, Generate, Modify and "Fix Issues with AI" (the dialog opens with a suggestion); start without any key is refused with a message; the WinForms app starts; `poc/translator-check.cs`; `poc/prompt-check.cs` with claude-opus-5-5 (48 of 48); a Modify test with claude-opus-5-5 (20 of 20); the key script on a dummy folder (no file, one file, both files, a bad key).

## The design

1. The app will run on Anthropic keys. The default model is claude-opus-5-5, setting `AI:GenerateModel`, keys `Anthropic:ApiKey` and `OpenAI:ApiKey`. A provider without a key is left out of the dropdown. The default model must have a key, else the app does not start.
2. `AIModels` in the shared Module replaces the two separate client factories and model lists.
3. LLMTornado asks Claude for 1024 output tokens when no limit is set (measured), so `AIModels` sets 16000.
4. "Fix Issues with AI" of DevExpress sends a JSON schema with free property names, which Claude refuses with a 400 (measured). For Claude the schema goes along as an instruction and the response format is removed.
5. Bug found on the way, older than this change: the height of a `DetailReportBand` follows from its content and is not saved, so a report with five or more fields per order read as "manually edited" after loading. The fingerprint now uses 100 for it, the value after loading, so fingerprints of existing reports stay valid.

## Earlier rounds

None for this card.

## Accepted, do not report

- Model names are literals in `AIModels`; the model of "Fix Issues with AI" is not a setting.
- API keys are plain text in a git-ignored settings file (the owner's rule).
- `LlmTornado` has version `*` (already so before this change).
- Reports made before this change with a tall order band still read as edited.

## Scope

Correctness of this change only. Not wanted: style, naming, praise, redesigns, features for later cards. This is a single-user tool. An empty findings list is the right answer when the change is sound; do not pad.

## Questions

1. Is there a combination of keys and `AI:GenerateModel` with which a host starts and then fails on Generate, Modify or "Fix Issues with AI"?
2. Does `ConfigureOptions` in `AIModels` change the caller's `ChatOptions`, so that the schema instruction is added more than once in a tool loop?
3. Does the fixed band height hide a manual edit that was detected before?
4. Does any code, setting or document still assume OpenAI, the old default or the old setting name `OpenAI:GenerateModel`?
5. Can `poc/set-anthropic-key.ps1` damage a settings file or show the key?
6. Does any statement in the README, CLAUDE.md or the benchmark document contradict the code or itself?
7. Every ASSUMPTION the change depends on: name the check that proves it, or say none exists.

## Finding format

For each finding: a severity (BLOCKING = data loss, a leaked key, or a wrong claim the design rests on; SHOULD-FIX; ACCEPTED-RISK), the file and line, the concrete input that goes wrong, a fix, and VERIFIED or ASSUMPTION.

Write findings as soon as you have them; be economical with tool calls.

The last line exactly:
BLOCKING: n, SHOULD-FIX: n, ACCEPTED-RISK: n
