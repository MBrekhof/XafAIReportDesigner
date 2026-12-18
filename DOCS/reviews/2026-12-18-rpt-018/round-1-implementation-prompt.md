REVIEW ONLY. No file changes, no state-changing git, no processes, no builds. Never open `appsettings.Development.json` or `appsettings.Local.json`.

## What is reviewed

The uncommitted change for card RPT-018 in this repo, as a diff: `DOCS/reviews/2026-12-18-rpt-018/change.diff`. Key files:
- `XafAIReportDesigner/XafAIReportDesigner.Module/Services/ReportSpecTranslator.cs` (`BuildReport`, `FieldsBand`, the prompt text)
- `XafAIReportDesigner/XafAIReportDesigner.Module/Services/SchemaSqlDataSourceFactory.cs` (`Create`, `ValidateBindings`; unchanged)
- `poc/nesting-check.cs` (new, against a database), `poc/translator-check.cs`

The working tree also holds an uncommitted DevExpress 26.1.3 to 26.1.6 version bump. It is not part of this change.

## The design

An LLM fills a report spec (JSON); `BuildReport` turns it into a DevExpress XtraReport. Until now all levels became ONE DetailReportBand with the full path. That band iterates only the first row of an intermediate level: Customers -> Orders -> OrderItems printed 60 of 150 items, and the totals matched the 60.

The change:
1. One DetailReportBand per level, nested, each with its absolute DataMember and an explicit DataSource.
2. Fields of an intermediate level print in that level's own band, once per row, instead of once per master row.
3. `PrintOnEmptyDataSource = false` on every level: a master row without children prints no blank child row.
4. The page break moved from the detail band to the master row (`BeforeBandExceptFirstEntry`), because a level that prints nothing cannot carry it.
5. Totals are per row of the level above the innermost table. There is no grand total across intermediate rows. This is documented in the README and in the prompt.

Measured on DevExpress 26.1.6: Customers 20 master / 50 orders / 150 items / 20 pages; Invoices 20 / 45 / 135 / 20 pages, 5 of them without orders.

## Earlier rounds

None. There is no assumption register in this repo.

## Accepted, do not report

- Reports saved before this change keep their old layout until they are generated or modified again.
- Master-only specs render as stacked labels (RPT-017).
- The fingerprint ignores font and colour edits.

## Scope

Correctness of this change only. Not wanted: style, naming, praise, features deferred to later cards. An empty findings list is the right answer when the change is sound; do not pad.

## Questions

1. Earlier findings: none, skip.
2. Is there a spec that `ParseSpec` accepts for which the new `BuildReport` prints fewer, more or wrong rows or totals, or throws, where the old code did not? Consider zero, one and three levels, an unknown relation name, an intermediate level with no headerFields, and field chains written from the master view.
3. Does `RepairChains`, now called with the level's own entity instead of a prefixed chain from the master, bind any intermediate field to a different column than before?
4. Does `ValidateBindings` still validate every band and expression in the nested shape?
5. Do `AttachSpec` / `HasManualEdits` still work for new reports and for reports saved with the old layout?
6. Is any text in the repo (README, CLAUDE.md, DOCS/DONE.md, code comments, prompts in `DescribeDataMembers`) still describing the old shape?
7. Every ASSUMPTION the design depends on: name the check that proves it, or say none exists.

## Finding format

For each finding: a severity (BLOCKING = data loss in the output, or a wrong claim the design rests on; SHOULD-FIX; ACCEPTED-RISK), the file and line, the concrete input that goes wrong, a fix, and VERIFIED or ASSUMPTION.

Write findings as soon as you have them; be economical with tool calls.

The last line exactly:
BLOCKING: n, SHOULD-FIX: n, ACCEPTED-RISK: n
