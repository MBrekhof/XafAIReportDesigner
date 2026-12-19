# RPT-029, round 1 (implementation): decisions

- Reviewer: Mistral Vibe. Session 03f69cb7-7f8e-9c9d-e87d-3dbe4b3fda30
- Wall time 7.4 minutes, 9 steps. Input 463,496 tokens (385,536 cached), output 58,475. Cost: not priced by the tool.
- Counts: BLOCKING 0, SHOULD-FIX 2, ACCEPTED-RISK 0. No earlier rounds.

| Finding | Decision | Reasoning | Where |
|---|---|---|---|
| 1. A list through two levels still prints its title and column headers when the upper level has rows and the table has none | TAKEN-DIFFERENTLY | Reproduced: employees with orders, with the items cut down by a query filter. A filter on the upper band (`[OrdersOrderItems].Count() > 0`) hides the title, but would also leave the freight of an order without items out of a total. An empty table under its title is no wrong number, so the README now says when it happens | `README.md` |
| 2. Nothing records that the checks were run | REJECTED | The prompt did not say so. They were run before the review and passed: see below | |

Run on this change: the build, `poc/translator-check.cs`, `poc/nesting-check.cs` (three lists per employee, compared with the database per employee, before and after save and load; invoices without orders; titles at 12 positions on the page), `poc/chart-check.cs`, `poc/crosstab-check.cs`, `poc/prompt-check.cs -- 8` with claude-opus-5-5 (every prompt as expected in 8 of 8 runs) and the benchmark (20 of 20). The layouts of 11 reports without `lists` were identical to those of `master`. In the web designer a report with three lists opened, previewed, and did not count as edited by hand after an unchanged "Save As".

Changed after the review: the one sentence in the README.
