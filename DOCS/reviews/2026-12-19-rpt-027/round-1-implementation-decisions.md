# RPT-027, round 1 (implementation): decisions

- Reviewer: Mistral Vibe. Session 4a10fbd9-967f-1aba-7fdc-a132e2461465
- Wall time 13.6 minutes, 17 steps. Input 1,357,915 tokens (1,276,928 cached), output 70,625. Cost: not priced by the tool.
- Counts: BLOCKING 0, SHOULD-FIX 2, ACCEPTED-RISK 2. No earlier rounds.

| Finding | Decision | Reasoning | Where |
|---|---|---|---|
| 1. `Count([field])` ignores its field and counts every row | REJECTED | Tested: `Count([Quantity])` does not parse in the criteria language, so the spec is refused and the model tries again. Kept as a check | `poc/chart-check.cs` |
| 2. An order's freight mixed into a sum over order items counts once per item | TAKEN, narrower | Every term of a sum or difference is now checked, so "amount + freight" is refused. A product such as quantity times the price of the product stays allowed: that is a normal question | `ChartBuilder` |
| 3. A chart per customer over customers has one row each | TAKEN | Refused | `ChartBuilder` |
| 4. README: "Other" does not apply to periods | TAKEN | Said so | `README.md` |
| Answer 7: no check for rows without a date or without a related row | TAKEN | Two checks added: orders by shipping date, orders by invoice status | `poc/chart-check.cs` |

Fixed after the review: findings 2 and 3 in `ChartBuilder`, not reviewed again. Covered by `poc/chart-check.cs`; `poc/prompt-check.cs` was run again with the same result.
