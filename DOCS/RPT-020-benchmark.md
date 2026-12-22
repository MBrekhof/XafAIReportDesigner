# RPT-020: DevExpress report generation against our pipeline

**Conclusion: keep our own pipeline.** It is about 20 times faster on the same model, uses about 35 times fewer tokens, and was the only one that delivered a correct invoice report. DevExpress needed gpt-6.3-astra to get the amounts right. What DevExpress does better is the look: with gpt-6.3-astra its invoice is the nicer document.

**Update, RPT-025:** with newer models we still keep our own pipeline, but the gap in correctness closes at the top. With Claude Opus 5.5 DevExpress also delivered correct invoices, after a workaround. See "The same test with newer models".

Measured on 2026-12-18 and 19 with `poc/dx-benchmark.cs`: DevExpress 26.2.3, temperature 1, and the same prompt, schema, database and model for both pipelines. "Correct" means every item row, line total and total in the PDF matches the database, and every invoice or customer starts on its own page.

| Pipeline | Model | Report | Seconds | Tokens | Correct |
|---|---|---|---|---|---|
| Ours | gpt-5.4-mini | invoice | 2-8 | 3,100-10,200 | 29 of 30 |
| Ours | gpt-5.4-mini | customers | 2-5 | 3,000-6,300 | 30 of 30 |
| Ours | gpt-5.2 | invoice | 7-8 | about 3,400 | 3 of 3 |
| Ours | gpt-5.2 | customers | 5-6 | about 3,200 | 3 of 3 |
| Ours | gpt-6.3-astra | invoice | 9-10 | about 3,300 | 3 of 3 |
| Ours | gpt-6.3-astra | customers | 7-8 | about 3,200 | 3 of 3 |
| DevExpress | gpt-5.4-mini | invoice | 43-95 | 93,000-256,000 | 0 of 3: one empty report, two with a third of the items |
| DevExpress | gpt-5.4-mini | customers | 58-81 | 129,000-225,000 | 0 of 3: the preview fails with "Invalid data member" |
| DevExpress | gpt-5.2 | invoice | 182-281 | 161,000-177,000 | 0 of 3: all items, no invoice totals |
| DevExpress | gpt-5.2 | customers | not run | | |
| DevExpress | gpt-6.3-astra | invoice | 179-206 | 117,000-142,000 | 0 of 3: all amounts right, but the invoices run on over 14 to 18 pages instead of 20 |
| DevExpress | gpt-6.3-astra | customers | 148-171 | 91,000-120,000 | 3 of 3 |

The one wrong report printed product ids instead of names and came with a warning.

## The same test with newer models (RPT-025)

**We keep our own pipeline.** It was right in all 80 runs, with every model, in 3 to 10 seconds. DevExpress got the invoice right only with Claude Opus 5.5: in about 215 seconds and for about $1.80 per report, against 7 seconds and $0.04 for ours on the same model. Measured on 2026-12-19 with the same script, prompts and database.

| Pipeline | Model | Report | Seconds | Tokens | Correct |
|---|---|---|---|---|---|
| Ours | gpt-6.2-sol | invoice | 7-8 | about 3,300 | 10 of 10 |
| Ours | gpt-6.2-sol | customers | about 6 | about 3,100 | 10 of 10 |
| Ours | gpt-6.1-terra | invoice | 8-10 | about 3,400 | 10 of 10 |
| Ours | gpt-6.1-terra | customers | 6-7 | about 3,200 | 10 of 10 |
| Ours | gpt-6-luna | invoice | 5-7 | 3,800-4,200 | 10 of 10 |
| Ours | gpt-6-luna | customers | 3-4 | about 3,400 | 10 of 10 |
| Ours | claude-opus-5-5 | invoice | 7-8 | about 5,500 | 10 of 10 |
| Ours | claude-opus-5-5 | customers | about 4 | about 5,000 | 10 of 10 |
| DevExpress | gpt-6.2-sol | invoice | 126-146 | 87,000-101,000 | 0 of 3: no invoice totals, two invoices per page |
| DevExpress | gpt-6.2-sol | customers | 110-121 | 82,000-94,000 | 3 of 3 |
| DevExpress | gpt-6.1-terra | invoice | 19-164 | 10,000-121,000 | 0 of 3: two gave no report, one has no invoice totals |
| DevExpress | gpt-6.1-terra | customers | 124-152 | 78,000-91,000 | 2 of 3: the other run stopped at the 12-minute limit, after three calls |
| DevExpress | gpt-6-luna | invoice | 101-160 | 167,000-285,000 | 0 of 3: the invoice totals are wrong ($0.00 in the one read by eye) |
| DevExpress | gpt-6-luna | customers | 91-136 | 158,000-354,000 | 2 of 3: the other has all amounts right, but 21 pages instead of 20 |
| DevExpress | claude-opus-5-5, as shipped | both | 11-16 | about 15,500 | 0 of 6: no report |
| DevExpress | claude-opus-5-5, with a workaround | invoice | 207-225 | 334,000-346,000 | 3 of 3 |
| DevExpress | claude-opus-5-5, with a workaround | customers | 247 | about 400,000 | 1 of 1 |

The seconds and tokens of gpt-6.1-terra on the customers report leave out the run that stopped. DevExpress now handles the customers report, also with cheaper models.

**The workaround.** DevExpress forces the model to call a tool. Claude Opus 5.5 does not accept that and answers with an error, so DevExpress as shipped gives no report. The benchmark script replaces the forced call with an instruction to call the tool. The apps have no such workaround.

**Read by eye, one Opus invoice of each pipeline.** DevExpress's is the nicer document, with a "Bill to" block and a styled table, but its dates print a time ("1/15/2024 12:00:00 AM"). The test data has invoices with orders of several customers. DevExpress printed only the first customer above all items; ours printed each customer with their own items. The script does not check this: "correct" covers rows, amounts and pages.

Totals at the right level (`poc/prompt-check.cs`, 8 runs of six prompts): 48 of 48 for each of the three gpt-6 models. gpt-5.4-mini had 47 of 48. claude-opus-5-5 also had 48 of 48 (RPT-026).

### The default model: gpt-6-luna, then claude-opus-5-5

**RPT-026, later the same day:** the default is now claude-opus-5-5, because the app will run on Anthropic keys. It was as good as gpt-6-luna in every test: 20 of 20 in the benchmark (table above), 48 of 48 totals and 20 of 20 changes with Modify. It costs about $0.03 to $0.04 per report; gpt-6-luna stays well under a cent. "Fix Issues with AI" runs on claude-opus-5-5 too, and on gpt-5.4-mini only without an Anthropic key. The rest of this section is about gpt-6-luna, which is in the dropdown when there is an OpenAI key.

It was right in all 20 benchmark runs, is about as fast as gpt-5.4-mini, and costs $0.10 / $0.50 per million input / output tokens instead of $0.75 / $4.50.

- **Modify:** five kinds of change, 8 runs each: the change was made and the rest left alone in 40 of 40 runs, the same as gpt-5.4-mini.
- **"Fix Issues with AI"** stays on gpt-5.4-mini, fixed in the code of both hosts. It calls tools, which OpenAI refuses for gpt-6 models on the Chat Completions API at their default settings: with gpt-6.2-sol the web designer showed "Internal Server Error". A separate test call showed that gpt-6.1-terra and gpt-6-luna accept tools there with reasoning effort "none"; gpt-6.2-sol has no such setting. The apps do not set it, and whether the feature works well that way was not tested.

## Mistral (RPT-030)

**Mistral is good enough, and mistral-5-flash is the one to use.** The question was whether Mistral can serve customers who want an EU provider. The bar was the score of claude-opus-5-5: 20 of 20 reports and 48 of 48 reports with the total that was asked for at the right level. All three models reached it. Measured on 2026-12-20, our pipeline only, with the default settings (the benchmark sets the temperature to 1, as for the other models), through the chat client of the apps (`AIModels`).

| Model | Report | Seconds | Tokens | Cost per report | Correct |
|---|---|---|---|---|---|
| mistral-large-4 | invoice | 15-50 | 5,600-7,600 | $0.009 | 10 of 10 |
| mistral-large-4 | customers | 8-26 | 5,000-6,200 | $0.007 | 10 of 10 |
| mistral-5-flash | invoice | 7-18 | 5,300-6,800 | $0.002 | 10 of 10 |
| mistral-5-flash | customers | 4-5 | 4,600-4,900 | $0.001 | 10 of 10 |
| mistral-5-nano | invoice | 6-18 | 5,300-8,200 | $0.001 | 10 of 10 |
| mistral-5-nano | customers | 3-6 | 4,700-5,300 | $0.001 | 10 of 10 |

The costs are calculated from the tokens and Mistral's list prices of that day plus 10% for the EU address.

**The other prompts of `poc/prompt-check.cs`** (charts, cross tabs, several lists; 13 prompts, 8 runs each, read by hand). claude-opus-5-5 had every prompt as expected in 8 of 8 runs (RPT-029). The Mistral models differed here:

- **mistral-5-flash:** nothing wrong or missing without saying so. Once it drew a plain line chart where it should have left out a chart that compares two years; it did say that the comparison was left out.
- **mistral-5-nano:** once it split the revenue by the country of shipment instead of the country of the customer, without a warning. It left out a list of suppliers in 2 of 8 runs and a cross tab in 2 of 8, and said so. In 11 of the 104 runs the first attempt had a wrong relation name and it needed a second one.
- **mistral-large-4:** in 3 of 8 runs it put the suppliers under each product instead of in their own list. In 3 of 8 runs it made a second list per customer instead of per order without saying so. In 4 of 8 runs it drew the plain line chart described above. Once it split by shipping date instead of order date, without a warning. One of the 48 reports with totals also had a subtotal per product that was not asked for; the total that was asked for was right, so it counts as right.

When asked for quantity and revenue side by side, all three often made two cross tabs below each other. That is fine: nothing is missing.

**EU processing.** Mistral's documentation says that its standard address, `api.mistral.ai`, does not commit to a location. `api.eu.mistral.ai` does, for requests and answers, at 10% extra. Account data, usage figures and other operational data may still be handled elsewhere. `AIModels` always uses the EU address, and all three models are available there.

**Modify and "Fix Issues with AI" (RPT-031, the same day, mistral-5-flash, on the development database).**

- **Modify:** the five kinds of change that were used for the other models, 8 runs each: the change was made and the rest left alone in 40 of 40 runs.
- **"Fix Issues with AI", a misspelled field:** the right repair in 10 of 10 runs, in 5 to 8 seconds, and the error was gone after Apply. claude-opus-5-5: 4 of 4, 10 to 11 seconds.
- **"Fix Issues with AI", a misspelled relation:** advice without a change to apply, on mistral-5-flash and on claude-opus-5-5 (4 of 4, 12 to 15 seconds). On Mistral the time varies a lot: usually 9 to 36 seconds, once 89. In a first series of 10 runs, 4 had no answer within the 40 seconds that the test waited; in a second series of 8, with a longer wait, all 8 answered.
- It needed two corrections in `AIModels`. Mistral refuses an answer schema next to a forced tool call, and it sometimes comments on a tool call, which DevExpress then puts in front of the JSON answer and cannot read.

**Not tested:** lower reasoning settings. Answers were not cut off without an output limit, as Claude's were: a test answer of 3,773 tokens came back whole.

## Google (RPT-032)

**gemini-helium is good enough for our own pipeline; "Fix Issues with AI" does not work on Gemini.** Measured on 2026-12-22 in the same way as Mistral, through `AIModels`. Prices are those of Google's pricing page that day.

| Model | Report | Seconds | Tokens | Cost per report | Correct |
|---|---|---|---|---|---|
| gemini-helium | invoice | 8-15 | 6,000-6,600 | $0.026 | 10 of 10 |
| gemini-helium | customers | 5-7 | 5,000-5,400 | $0.017 | 10 of 10 |
| gemini-3.5-flash-lite | invoice | 2-5 | 4,500-14,500 | $0.003-0.010 | 10 of 10, but see below |
| gemini-3.5-flash-lite | customers | 1-2 | 4,300 | $0.003 | 10 of 10 |
| gemini-3.8-flash | invoice | 21-54 | 7,400-12,900 | $0.02 | 10 of 10 |
| gemini-3.8-flash | customers | 8-11 | 4,800-5,400 | $0.008 | 10 of 10 |
| gemini-4-neon | invoice | 26-47 | 7,900-10,800 | $0.09 | 10 of 10 |
| gemini-4-neon | customers | 11-15 | 5,200-5,400 | $0.04 | 10 of 10 |

- **gemini-helium:** 48 of 48 totals at the right level, every other prompt of `poc/prompt-check.cs` as expected in 8 of 8 runs, and *Modify* right in 40 of 40.
- **gemini-3.5-flash-lite is out.** 21 of its 40 runs with a cross tab gave no report at all, because of invented relation names. In 5 of the 10 invoice runs the expressions for the customer's name, city and country were invalid, with a warning. The benchmark does not check those fields, so it counts these reports as correct.
- **gemini-3.8-flash and gemini-4-neon** were slower and no better, so `poc/prompt-check.cs` was not run on them. The price of gemini-3.8-flash doubles on 2027-01-01.
- **gemini-2.5-flash and gemini-2.5-pro** were retired on 2026-12-01. A key that had not used them before gets a 404.
- **"Fix Issues with AI":** no answer in any run. Gemini wants the "thought signature" of a tool call back, and LLMTornado's adapter drops it. With the stand-in that LLMTornado has for this, Google refuses the call as invalid. A test with one simple tool, with and without an answer schema, failed the same way on gemini-helium and gemini-3.8-flash. On gemini-4-neon it failed too, tested without the stand-in.
- **EU:** Google's pages for this API show no EU address and no promise about where data is processed.

claude-opus-5-5 was measured again that day, because the schema text changed (`Employee.ReportsTo` is hidden from the AI): 20 of 20, 48 of 48, and the other prompts as before.

## The risk in our pipeline: totals at the wrong level

The benchmark also showed how much the model depends on the exact text of our system prompt. A new wording of one unrelated line made gpt-5.4-mini print the invoice totals per order in 12 of 15 runs, with no warning. Other prompts already failed before that: on six prompts that resemble no example in the system prompt (`poc/prompt-check.cs`), a total for the main record was right in 1 of 24 runs.

Two changes fixed this:

- `per` of a total is now the name of a view, taken from the user's words ("one total for each what?"). The same six prompts then gave the right level in 47 of 48 runs.
- A total for a row that prints nothing about itself is now a validation issue, so the model gets another try and the user a warning.

A total at the wrong level under a row that does print something is still not detected. Run `poc/prompt-check.cs` after every change of the system prompt.

## Details

- gpt-6 models refuse tool calls on the Chat Completions API at their default settings. DevExpress needs tool calls, so those runs use the Responses API. Our pipeline uses no tools.
- The DevExpress invoices run on because the page break sits in the footer of the nested report with `AfterBandExceptLastEntry`, and that footer prints once per invoice, so it is always the last entry.
- The first benchmark round, before RPT-018 and RPT-023, had our invoice report at 0 of 4. Those two fixes made the difference, not the model.
