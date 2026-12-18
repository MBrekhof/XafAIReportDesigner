# RPT-017, RPT-024, RPT-020, round 1 (implementation): decisions

- Reviewer: Codex, effort high, read-only sandbox
- Wall time 3.9 minutes. Input 517,471 tokens, output 11,749.
- Counts: BLOCKING 0, SHOULD-FIX 3, ACCEPTED-RISK 0. No earlier rounds.

| Finding | Decision | Reasoning | Where |
|---|---|---|---|
| 1. `Iif([ProductId] Is Null, ...)` is reported as a raw id | TAKEN | The rule looked at every path outside an aggregate. The path walk now knows which paths are only tested (comparison, Is Null, In, the condition of an aggregate) | `FieldPathRewriter.Compared`; `poc/translator-check.cs` section 8 |
| 2. `[Relation].Max([ID])` is not reported | TAKEN | Follows from the same change: an aggregated id is printed, an id in a condition is not. Whether DevExpress can take the Max of a GUID was not measured; the report is right either way | same |
| 3. The benchmark does not check that a product is on the row of its own amount | TAKEN | A report with one product name on every row would have passed. A row now counts only with its product and line total on one line. All 50 saved reports were checked again, with the same verdicts; a control report with a fixed product name scores 5 of 135 | `poc/dx-benchmark.cs`, `recheck` mode |

Not taken from finding 3: totals are still matched by value over the whole report, not by place. A total in the wrong place with the right amounts has not been seen.

## Fixed after the review

- The first version of the row check gave 149 of 150 on every customers report: a row claimed another row of the same product whose unit price equals its total. It now matches the largest amounts first.
