REVIEW ONLY. No file changes, no state-changing git, no processes, no builds. Never open `appsettings.Development.json` or `appsettings.Local.json`.

## What is reviewed

The uncommitted change for card RPT-023 in this repo, as a diff: `DOCS/reviews/2026-12-18-rpt-023/change.diff`. Key files, all in `XafAIReportDesigner/XafAIReportDesigner.Module/Services/`:
- `FieldPathRewriter.cs` (new)
- `ReportSpecTranslator.cs` (`BuildReport`, `ResolveLevels`, `OwnerLevel`, `TotalExpression`, `RepairChains`, the prompt text)
- `SchemaSqlDataSourceFactory.cs` (`ValidateBindings`, `BuildCollectionRelations`)

Checks: `poc/translator-check.cs` (offline), `poc/nesting-check.cs` (printed rows and amounts against a database). Both pass. DevExpress sources, for `ClientCriteriaLazyPatcherBase`: `C:\Program Files\DevExpress 26.2\Components\Sources\Win\DevExpress.Data\Filtering\FilterHelpers.cs`.

## The design

An LLM fills a report spec (JSON); `BuildReport` turns it into a DevExpress XtraReport; `ValidateBindings` lists problems, and the pipeline rolls again (up to 3 times, keeping the best) when there are any. Invoice reports (Invoices -> Orders -> OrderItems) printed a third of the items and wrong totals with 0 issues.

1. Field paths are read from the parsed expression with the entity they are evaluated on, not with a regex.
2. A table column that steps through one one-to-many relation gives the table that extra level (`ResolveLevels`). Other columns of the level become lookups from the new level; totals move along.
3. Trailing levels without columns are dropped when an earlier level has columns.
4. `TotalSpec.Per` names the master view or a level's relation: one total per row of it. Null keeps the old meaning (the level above the innermost one). An unknown value throws, which fails the roll.
5. `TotalExpression` nests aggregates over the levels in between: `Sum(x)` becomes `Sum([OrdersOrderItems].Sum(x))`. When every field of an aggregate belongs to the row above (`Sum([OrderItemsOrders].[Freight])`), it aggregates over those rows instead, so freight counts once per order. When that row is the total's own row, Sum becomes Max (one value).
6. The table header moves above intermediate levels that have no header fields.
7. The validator reports a one-to-many step in a table cell or an aggregate, except as the last step of an aggregate's own path.

Measured on DevExpress 26.2.3: `[OrdersOrderItems].Count()` is 3 and `[OrdersOrderItems.OrderItemsProducts].Count()` is 1 on an order with 3 items.

## Earlier rounds

None for this card. There is no assumption register in this repo.

## Accepted, do not report

- Single labels (master fields, header fields) that step through a one-to-many relation are not reported: an invoice has no customer of its own.
- The model choosing the wrong `per` for what the user asked: no check can see that.
- Raw id columns in a report (RPT-024).
- Master-only specs render as stacked labels, and their totals are dropped (RPT-017).
- Saved reports keep their old layout until they are generated or modified again.
- Two different one-to-many relations in one table: reported by the validator, not repaired.

## Scope

Correctness of this change only. Not wanted: style, naming, praise, features deferred to later cards. An empty findings list is the right answer when the change is sound; do not pad.

## Questions

1. Earlier findings: none, skip.
2. Is there a spec that `ParseSpec` accepts for which the report prints missing, double or wrong rows or totals while `ValidateBindings` returns no issues? Give the spec.
3. Is there a spec that worked before this change and now prints something else, throws, or gets a false issue? Consider specs saved before this change (no `per`) that go through Modify.
4. `RepairChains` now works on the parsed expression and returns `CriteriaOperator.ToString()` when it changed something. Is there an expression whose meaning changes in that round trip, or that was repaired before and is not any more?
5. In `TotalExpression`: are the conditions, Avg, Count with an operand, Min/Max and the "row above" step right at every combination of owner and number of levels? Can an index go out of range?
6. Does `FieldPathRewriter` track the entity correctly for nested aggregates, conditions, `Exists`, custom aggregates and `^` paths?
7. Is any text in the repo (README, CLAUDE.md, DOCS/DONE.md, code comments, the prompt) wrong after this change?
8. Every ASSUMPTION the design depends on: name the check that proves it, or say none exists.

## Finding format

For each finding: a severity (BLOCKING = data loss in the output, or a wrong claim the design rests on; SHOULD-FIX; ACCEPTED-RISK), the file and line, the concrete input that goes wrong, a fix, and VERIFIED or ASSUMPTION.

Write findings as soon as you have them; be economical with tool calls.

The last line exactly:
BLOCKING: n, SHOULD-FIX: n, ACCEPTED-RISK: n
