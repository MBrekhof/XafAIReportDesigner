# Session handoff, 2026-12-18 (second session)

## State

RPT-020 (CARD-3621) is half done, on branch `rpt-020-dx-benchmark`. Martin stopped the session during the last DevExpress runs.

Measured with `poc/dx-benchmark.cs` (temperature 1, same prompt, schema, database and OpenAI client for both pipelines). "Correct" means every item row, line total and total matches the database.

| Pipeline | Model | Report | Seconds | Tokens in + out | Correct |
|---|---|---|---|---|---|
| Ours | gpt-5.4-mini | invoice | 2-5 | about 2,800 | 0 of 4: a third of the items, wrong totals |
| Ours | gpt-5.4-mini | customers | 2-3 | about 2,600 | 3 of 4: one run printed a third of the items |
| Ours | gpt-5.2 | invoice | 6-7 | about 2,900 | 0 of 3: two runs with a third of the items, one with all items; no run had the invoice totals |
| Ours | gpt-5.2 | customers | 5-6 | about 2,700 | 3 of 3 |
| DevExpress | gpt-5.4-mini | invoice | 43-95 | 93,000-256,000 | 0 of 3: one empty report, two with a third of the items |
| DevExpress | gpt-5.4-mini | customers | 58-81 | 129,000-225,000 | 0 of 3: the preview fails with "Invalid data member" |
| DevExpress | gpt-5.2 | invoice | 182-281 | 161,000-177,000 | 0 of 3: all items, but no invoice totals; one run also had no customer and only the first invoice number |
| DevExpress | gpt-5.2 | customers | not finished | | |

LLMTornado works on the 26.2.3 packages (`poc/generate-poc.cs`: generate, save, reload, modify).

## Next, in this order

1. RPT-023 (CARD-3625), recommended first: our invoice report loses rows and has wrong totals without a warning.
2. Finish RPT-020: the gpt-5.2 customers runs of DevExpress, then the table and the keep/switch conclusion in DOCS/DONE.md. So far the numbers point to keeping our own pipeline.
3. RPT-021 (CARD-3622), then RPT-022 (CARD-3623).

## Open question for Martin

Which stronger model should RPT-020 use? gpt-5.2 was chosen because it is the only one that completed under DevExpress 26.1, so the timings compare. It is not the latest: the key also offers gpt-5.4, gpt-5.5, gpt-5.6, and gpt-6 up to gpt-6.3-astra.

## Watch out

- `poc/dx-benchmark.cs` costs OpenAI credit and needs the `xaf-postgres` container. It has not had an external review.
- "20 pages" and "0 validation issues" do not prove a report is right: the broken invoice report has both.
- RPT-018 and RPT-019 are in Review, waiting for Martin.
