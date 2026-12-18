REVIEW ONLY. No file changes, no state-changing git, no processes, no builds. Never open `appsettings.Development.json` or `appsettings.Local.json`.

## What is reviewed

The last commit on branch `board-fixes` (RPT-022). Diff: `DOCS/reviews/2026-12-18-rpt-022/change.diff`. Key files, in `XafAIReportDesigner/XafAIReportDesigner.Module/Services/`: `SchemaSqlDataSourceFactory.cs` (`KeepOnly`, `MasterQuery`, `SelectMasterRows`, the filter part of `ValidateBindings`), `ReportSpecTranslator.cs` (`BuildReport`, `Use`, `ParseSpec`, `LayoutFingerprint`, the prompt text), `SpecPipeline.cs`.

Checks that pass: `poc/translator-check.cs` (offline, section 9 is new) and `poc/nesting-check.cs` (prints against a database and compares with SQL: filter, parameter, the same after save and load, five filter forms). In the web app, gpt-5.4-mini made a report with a filter and a parameter; the pick list and the pages matched the database, and the unsupported parts of the request were listed. The WinForms message box was only compiled. Your sandbox cannot build; do not try.

## The design

An LLM fills a report spec (JSON); `BuildReport` turns it into a DevExpress XtraReport; `ValidateBindings` lists problems, and the pipeline rolls again (up to 3 times, keeping the best) when there are any. An exception in `BuildReport` fails the roll.

1. `filter`: a condition on the master view's own columns, put in the master query's `FilterString` with the column names qualified. A path to another view or an aggregate is reported as an issue.
2. `parameter`: one column of the master view. It becomes a query parameter bound to a report parameter, with a pick list from an extra query (`<view>Choices`, distinct, with the filter, without the parameter).
3. `omitted`: what the model could not deliver. Shown by both hosts.
4. The data source keeps only the queries and relations of views that the report reads. An expression with `^` (parent row) keeps them all.
5. `ParseSpec` takes everything from the first `{` to the last `}`.
6. The manual-edit fingerprint includes the master filter and the parameters, only when present, so older reports keep their fingerprint.

## Earlier rounds

None for this card. `DOCS/reviews/2026-12-18-rpt-017-024/` is the round before it, on other cards.

## Accepted, do not report

- Related views are loaded whole; only the master query is filtered.
- An enum parameter shows numbers in its pick list.
- One filter and one parameter, equality only.
- Saved reports keep their old layout until they are generated or modified again.

## Scope

Correctness of this change only. Not wanted: style, naming, praise, redesigns, features for later cards. This is a single-user tool. An empty findings list is the right answer when the change is sound; do not pad.

## Questions

1. Earlier findings: none, skip.
2. Is there a spec a model is likely to write for which the filter or the parameter selects the wrong rows, or is ignored, with no issue reported?
3. Can `KeepOnly` remove a view or relation that the report needs, or can a report designer edit afterwards break on the missing ones in a way that loses data?
4. Can the query filter be a way to run SQL of the model's choosing? `FilterString` goes through DevExpress's criteria parser.
5. Can the fingerprint change for a report nobody edited, for example after the web designer saves it?
6. Is any text in the repo (README, CLAUDE.md, code comments, the prompt) wrong after this change?
7. Every ASSUMPTION the design depends on: name the check that proves it, or say none exists.

## Finding format

For each finding: a severity (BLOCKING = data loss in the output, or a wrong claim the design rests on; SHOULD-FIX; ACCEPTED-RISK), the file and line, the concrete input that goes wrong, a fix, and VERIFIED or ASSUMPTION.

Write findings as soon as you have them; be economical with tool calls.

The last line exactly:
BLOCKING: n, SHOULD-FIX: n, ACCEPTED-RISK: n
