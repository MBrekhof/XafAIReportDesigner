REVIEW ONLY. No file changes, no state-changing git, no processes, no builds. Never open `appsettings.Development.json` or `appsettings.Local.json`.

## What is reviewed

The uncommitted change on branch `rpt-029-several-lists`. Diff: `DOCS/reviews/2026-12-19-rpt-029/change.diff`. Key files, under `XafAIReportDesigner/XafAIReportDesigner.Module/Services/`: `ReportSpecTranslator.cs` (`ListSpec`, `SpecInstructions`, `ParseSpec`, `Build` with its local function `AddList`), `ViewQuery.cs` (`PathToMaster`), `ChartBuilder.cs`, `CrossTabBuilder.cs`. Also `poc/nesting-check.cs`, `poc/translator-check.cs`, `poc/prompt-check.cs`, `README.md`, `CLAUDE.md`.

## The design

1. The owner asked for "several lists under each record, below each other". A report spec gets `lists`: each with a title, its own `levels` from the master view down and its own `totals`. A report with one list keeps using the report's own `levels` and `totals`.
2. `Build` treats the report's own levels as the first list, without a title. `AddList` builds the bands of one list: a chain of nested `DetailReportBand`s, as before. Several lists are sibling bands of the report.
3. A list title is a `GroupHeaderBand` with `Level = 1` above the column headers (level 0). With several lists, `GroupUnion.WithFirstDetail` and `KeepTogetherWithDetailReports` keep a title from standing alone at the bottom of a page.
4. A list without rows for a master row prints nothing there, its title included.
5. Refused with `InvalidOperationException`, after which `SpecPipeline` asks the model again with the reason: totals on the report itself when it has only `lists`; a list that prints nothing (no columns on any level and no header fields above the innermost one). The second refusal is new for the report's own `levels` too.
6. Separate lists under the rows of a level, and lists side by side, are out of scope; the model puts them in `omitted`.

## Earlier rounds

None for this card.

## Accepted, do not report

- With several lists, the rows of one intermediate row (the items of one order) stay together, which can leave white space at the bottom of a page.
- Header fields of the innermost level are dropped when another level has something to print (from before this change).
- When two lists reach the same view in different ways, a chart takes the way of the first list.
- The other views are loaded whole. `LayoutFingerprint` does not cover fonts, colours or page-break settings.

## Scope

Correctness of this change only. Not wanted: style, naming, praise, redesigns, features for later cards. This is a single-user tool. An empty findings list is the right answer when the change is sound; do not pad.

## Questions

1. Is there a spec the model can plausibly write that passes all checks and prints wrong rows or wrong totals (a total over another list's rows, rows missing or printed twice)?
2. Can a report without `lists` come out differently than before this change (layout, queries, fingerprint of existing reports)?
3. Does moving the code into `AddList` change the order in which views are collected, `KeepOnly` runs, or totals are resolved, in a way that matters?
4. Is `ParseSpec` complete for `lists` (missing or null collections, malformed entries), also for a stored spec that Modify sends back?
5. Does any statement in the README, CLAUDE.md or the system prompt contradict the code or itself?
6. Every ASSUMPTION the change depends on: name the check that proves it, or say none exists.

## Finding format

For each finding: a severity (BLOCKING = data loss, a leaked key, or a wrong claim the design rests on; SHOULD-FIX; ACCEPTED-RISK), the file and line, the concrete input that goes wrong, a fix, and VERIFIED or ASSUMPTION.

Write findings as soon as you have them; be economical with tool calls.

The last line exactly:
BLOCKING: n, SHOULD-FIX: n, ACCEPTED-RISK: n
