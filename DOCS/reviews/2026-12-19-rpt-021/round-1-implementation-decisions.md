# RPT-021, RPT-022, RPT-020, round 1 (implementation): decisions

- Reviewer: Codex, effort high, read-only sandbox
- Wall time 6.3 minutes. Input 2,980,219 tokens, output 16,140.
- Counts: BLOCKING 2, SHOULD-FIX 2, ACCEPTED-RISK 1. Earlier round: `DOCS/reviews/2026-12-18-rpt-022/`.

| Finding | Decision | Reasoning | Where |
|---|---|---|---|
| 1. Changed values in a static pick list are not seen as an edit | REJECTED | The fingerprint is taken only when the pipeline makes the report, and it always makes a dynamic list. A report with a static list was edited and already reads as edited, whatever its values | `AttachSpec`, its only caller is `SpecPipeline`; `SelectMasterRows` |
| 2. On Customers, Orders, Customers, Orders, `per: "Customers"` goes to the master rows | REJECTED | The name of the master view means the master row, by rule. The inner level can still be named by its relation. A report that goes back to its own master view is not a shape anyone asks for | `OwnerLevel` |
| 3. A report from before this change with a parameter or filter reads as edited | REJECTED | Such reports came from `bdeab57` only, an earlier commit of this branch that was never pushed. None of the 10 reports in the database has a parameter. Without a filter and parameter the fingerprint is unchanged | `LayoutFingerprint` |
| 4. `RebuildResultSchema` returns false and the failure is not shown | REJECTED | The method used here returns nothing and throws. Measured: database unreachable and wrong password both show the status text, and the report is still delivered | `SqlDataSource.cs` line 570 of the installed source |
| 5. Two web users share one chat client | TAKEN | One word: the client is now made per request. Two fixes at the same time in the browser both worked | web `Program.cs` |

## Found after the review, in the browser test

The list of omitted parts came back in German for an English request, because the prompt said "in the user's language". It now asks for a quote from the request. That change alone moved most invoice totals to the orders, which led to the larger fix described in `DOCS/RPT-020-benchmark.md`. Round 2 covers it.
