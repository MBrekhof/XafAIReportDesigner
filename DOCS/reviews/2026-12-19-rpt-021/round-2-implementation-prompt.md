REVIEW ONLY. No file changes, no state-changing git, no processes, no builds. Never open `appsettings.Development.json` or `appsettings.Local.json`.

## What is reviewed

The last commit on branch `board-fixes`. Diff: `DOCS/reviews/2026-12-19-rpt-021/change-2.diff`. Key files: `ReportSpecTranslator.cs` (the prompt text of `per` and `omitted`; `OwnerLevel` is unchanged), `SchemaSqlDataSourceFactory.cs` (the new issue in `ValidateBands`), `poc/prompt-check.cs`, `DOCS/RPT-020-benchmark.md`.

Checks that pass: the solution build, `poc/translator-check.cs`, `poc/nesting-check.cs`, the benchmark and `poc/prompt-check.cs` with the results in the document. Your sandbox cannot build; do not try.

## The design

1. `per` of a total is a view name. `OwnerLevel` accepts the view or the relation that lists it, so saved specs keep working.
2. New validation issue: totals in the footer of a nested band whose owner row prints nothing. The pipeline tells the next roll, and the user sees a warning if it stays.
3. `omitted` asks for quotes from the request, because "the user's language" gave German text for an English request.
4. The web chat client is scoped.

## Earlier rounds

`round-1-implementation-decisions.md` in this folder. Four findings were rejected with reasons. Say so if a reason is wrong; do not repeat them otherwise.

## Accepted, do not report

- A total at the wrong level under a row that prints something is not detected (documented).
- The prompts in `poc/prompt-check.cs` are judged by reading the output.

## Scope

Correctness of this commit only. Not wanted: style, naming, praise, redesigns, features for later cards. This is a single-user tool. An empty findings list is the right answer when the change is sound; do not pad.

## Questions

1. Is any rejection reason of round 1 factually wrong?
2. Can the new issue fire for a report that is right, so that the pipeline wastes rolls or shows a wrong warning? Can it miss a total for a row that prints nothing?
3. Does the new `per` text contradict another line of the prompt, or the translator?
4. Does any statement in the benchmark document, README or CLAUDE.md contradict the code or itself?
5. Every ASSUMPTION the change depends on: name the check that proves it, or say none exists.

## Finding format

For each finding: a severity (BLOCKING = data loss in the output, or a wrong claim the design rests on; SHOULD-FIX; ACCEPTED-RISK), the file and line, the concrete input that goes wrong, a fix, and VERIFIED or ASSUMPTION.

Write findings as soon as you have them; be economical with tool calls.

The last line exactly:
BLOCKING: n, SHOULD-FIX: n, ACCEPTED-RISK: n
