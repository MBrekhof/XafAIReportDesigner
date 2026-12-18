# RPT-020: DevExpress report generation against our pipeline

**Conclusion: keep our own pipeline.** It is about 20 times faster on the same model, uses about 35 times fewer tokens, and is the only one that delivered a correct invoice report. DevExpress needs its largest supported model to get the amounts right. What DevExpress does better is the look: with gpt-6.3-astra its invoice is the nicer document.

Measured on 2026-12-18 and 19 with `poc/dx-benchmark.cs`: DevExpress 26.2.3, temperature 1, and the same prompt, schema, database and model for both pipelines. "Correct" means every item row, line total and total in the PDF matches the database, and every invoice or customer starts on its own page.

| Pipeline | Model | Report | Seconds | Tokens | Correct |
|---|---|---|---|---|---|
| Ours | gpt-5.4-mini | invoice | 2-6 | 3,200-6,700 | 29 of 30 |
| Ours | gpt-5.4-mini | customers | 2-6 | 3,000-9,300 | 28 of 30 |
| Ours | gpt-5.2 | invoice | 8-9 | about 3,000 | 3 of 3 |
| Ours | gpt-5.2 | customers | 6-7 | about 2,900 | 3 of 3 |
| Ours | gpt-6.3-astra | invoice | 9-10 | about 3,400 | 3 of 3 |
| Ours | gpt-6.3-astra | customers | 7 | about 3,200 | 3 of 3 |
| DevExpress | gpt-5.4-mini | invoice | 43-95 | 93,000-256,000 | 0 of 3: one empty report, two with a third of the items |
| DevExpress | gpt-5.4-mini | customers | 58-81 | 129,000-225,000 | 0 of 3: the preview fails with "Invalid data member" |
| DevExpress | gpt-5.2 | invoice | 182-281 | 161,000-177,000 | 0 of 3: all items, no invoice totals |
| DevExpress | gpt-5.2 | customers | not run | | |
| DevExpress | gpt-6.3-astra | invoice | 179-206 | 117,000-142,000 | 0 of 3: all amounts right, but the invoices run on over 14 to 18 pages instead of 20 |
| DevExpress | gpt-6.3-astra | customers | 148-171 | 91,000-120,000 | 3 of 3 |

## Our three wrong reports

- Two had a total at the wrong level, without a warning: an "order total" per customer, and invoice totals per order. Check the totals of a new report.
- One printed product ids instead of names. The report came with a warning.

The gpt-5.2 rows were measured with a slightly shorter prompt, before the last changes of RPT-022.

## Details

- gpt-6 models refuse tool calls on the Chat Completions API. DevExpress needs tool calls, so those runs use the Responses API. Our pipeline uses no tools.
- The DevExpress invoices run on because the page break sits in the footer of the nested report with `AfterBandExceptLastEntry`, and that footer prints once per invoice, so it is always the last entry.
- The first benchmark round, before RPT-018 and RPT-023, had our invoice report at 0 of 4. Those two fixes made the difference, not the model.
