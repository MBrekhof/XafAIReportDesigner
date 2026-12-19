REVIEW ONLY. No file changes, no state-changing git, no processes, no builds. Never open `appsettings.Development.json` or `appsettings.Local.json`.

## What is reviewed

Commits fa16ec3 (RPT-017), a0ad051 (RPT-024), and the uncommitted edit of `poc/dx-benchmark.cs` together with that file as a whole (RPT-020), on branch `board-fixes`. Diff: `DOCS/reviews/2026-12-18-rpt-017-024/change.diff`. Key files, in `XafAIReportDesigner/XafAIReportDesigner.Module/Services/`: `ReportSpecTranslator.cs` (`BuildReport`, `AsColumn`, `TotalsBand`, the prompt text) and `SchemaSqlDataSourceFactory.cs` (`PathIssue`).

Checks that pass: `poc/translator-check.cs` (offline) and `poc/nesting-check.cs` (printed rows and amounts against a database). Your sandbox cannot build; do not try.

## The design

An LLM fills a report spec (JSON); `BuildReport` turns it into a DevExpress XtraReport; `ValidateBindings` lists problems, and the pipeline rolls again (up to 3 times, keeping the best) when there are any.

1. RPT-017: a spec without levels and without a page per record becomes one table: a group header repeated on every page, one row per master row. With a page per record it keeps the stacked labels. Totals of a spec without levels go into the report footer and cover all master rows; they were dropped before. A `per` other than null or the master view throws, which fails the roll.
2. RPT-024: `ValidateBindings` reports a field path that ends in `ID` or a foreign key, outside an aggregate.
3. RPT-020: `poc/dx-benchmark.cs` compares DevExpress's own report generation with ours on rows, line totals and totals from the database.

## Earlier rounds

None for these cards. RPT-023, which this builds on: `DOCS/reviews/2026-12-18-rpt-023/`.

## Accepted, do not report

- More than about 8 columns in a list gets cramped.
- A table cell that steps through a one-to-many relation is reported, also in a list of invoices with their customer: the warning is true, there is no single right answer.
- Saved reports keep their old layout until they are generated or modified again.
- The benchmark has hard-coded local paths and the local development password.

## Scope

Correctness of these changes only. Not wanted: style, naming, praise, redesigns, features for later cards. This is a single-user tool. An empty findings list is the right answer when the change is sound; do not pad.

## Questions

1. Earlier findings: none, skip.
2. Is there a spec that `ParseSpec` accepts for which the new list shape prints missing, double or wrong rows, headers or totals with no issues reported, or that printed correctly before and does not now?
3. Can the id rule report something that is not a printed id, in a spec a model is likely to write? Can a printed id get past it?
4. Does the benchmark treat both pipelines fairly, and can its check call a wrong report correct or a correct one wrong?
5. Is any text in the repo (README, CLAUDE.md, code comments, the prompt) wrong after this change?
6. Every ASSUMPTION the design depends on: name the check that proves it, or say none exists.

## Finding format

For each finding: a severity (BLOCKING = data loss in the output, or a wrong claim the design rests on; SHOULD-FIX; ACCEPTED-RISK), the file and line, the concrete input that goes wrong, a fix, and VERIFIED or ASSUMPTION.

Write findings as soon as you have them; be economical with tool calls.

The last line exactly:
BLOCKING: n, SHOULD-FIX: n, ACCEPTED-RISK: n
