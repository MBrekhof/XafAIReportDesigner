# RPT-028, round 1 (implementation): decisions

- Reviewer: Mistral Vibe. Session bd993ac7-ff8a-4200-5e86-5a69421eaae1
- Wall time 6.9 minutes, 12 steps. Input 788,721 tokens, output 49,223. Cost: not priced by the tool.
- Counts: BLOCKING 0, SHOULD-FIX 2, ACCEPTED-RISK 4. No earlier rounds.

| Finding | Decision | Reasoning | Where |
|---|---|---|---|
| 1. A joined name whose first part is missing becomes "(none)", merging such rows | TAKEN | Every part now counts as empty when missing; "(none)" only when all parts are. Check added with a field that is empty in the test data | `ViewQuery`, `poc/crosstab-check.cs` |
| 2. The prompt says "one field down the side" in one place and one or two in another | TAKEN | "One or two fields". The model already did it right in 8 of 8 runs | `ReportSpecTranslator` |
| 3. README: with a value to pick, the width is decided over all values | TAKEN | Said so | `README.md` |
| 4. The width count knows only `DateTime` | REJECTED | No entity has another date type, and the result would be landscape, not a wrong number | |
| 5. Cell formatting is proven only for the checked shapes | TAKEN as checks | The four shapes named were added: year above a field, quarter below a field, per customer with a filter and a picked value, under a list with a total. All passed without a code change | `poc/crosstab-check.cs` |
| 6. Building off the UI thread has no check for several users at once | ACCEPTED | Single-user tool; each build has its own report and data source | |

Found after the diff was made, by the test in the web designer, and not reviewed:

- A report with a cross tab counted as edited by hand after saving it untouched: the web designer saves the cells in another order. The fingerprint now reads them by position.
- Cells got an explicit border and background colour.

After the last change `poc/crosstab-check.cs`, `poc/chart-check.cs`, `poc/translator-check.cs`, `poc/nesting-check.cs`, the build, `poc/prompt-check.cs -- 8` and the benchmark (20 of 20) were run again.
