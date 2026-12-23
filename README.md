# XafAIReportDesigner

AI-powered report designer on DevExpress XtraReports 26.2, in two hosts — a **WinForms
desktop designer** and a **Blazor web designer** — sharing one engine. Reports are generated
and modified from natural-language prompts against a Northwind-style PostgreSQL data model
through an **own AI pipeline** (Claude by default, OpenAI, Mistral and Google models too, via LLMTornado; 4 to 8 seconds
per report with the default model) that handles master-detail correctly. DevExpress's own report
generation was measured again on 26.2: slower, far more tokens, and a correct invoice report
only with Claude Opus 5.5 and a workaround (`DOCS/RPT-020-benchmark.md`). One DevExpress AI feature is in use:
*Fix Issues with AI*.

## Projects

| Project | What it is |
| --- | --- |
| `XafAIReportDesigner.Module` | Shared engine: entity discovery, schema text, `SqlDataSource` factory + binding validation, `ReportSpecTranslator`, the builders for charts and cross tabs, `SpecPipeline` (the LLM roll loop), `AIModels` |
| `XafAIReportDesigner.ReportDesigner` | WinForms designer (`XRDesignRibbonForm`) — Generate/Modify in the Database ribbon |
| `XafAIReportDesigner.Web` | Blazor Server host — `DxReportDesigner` in the browser, Generate/Modify on the home page |

## Features

- **Own AI pipeline** (Database → AI → *Generate from Prompt*, with a model dropdown) — the LLM
  fills a small report-spec JSON; the deterministic `ReportSpecTranslator` builds the XtraReport.
  With the default model, claude-opus-5-5, a report takes about 4 to 8 seconds; DevExpress's pipeline
  needs minutes. `SpecPipeline` takes any `IChatClient`; the apps offer Anthropic, OpenAI, Mistral and Google
  models (`AIModels`), see *Which model*. Includes:
  - `ReflectionSchemaDiscoveryService` — discovers `[AIVisible]`/`[AIDescription]` entities and
    emits the schema text (tables, columns, enums, FK graph) for the spec prompt;
  - `SchemaSqlDataSourceFactory` — builds the matching `SqlDataSource` (query per table +
    named master-detail relations both FK directions) and validates every generated expression:
    criteria-language syntax (`CriteriaOperator.Parse`) plus every field path against the
    schema/relation graph;
  - `ReportSpecTranslator` — spec→layout translation encoding the band shapes proven against
    DX-generated layouts, plus deterministic chain repair (BFS over the relation graph fixes
    under-/over-qualified and wrong-direction field paths the LLM emits);
  - **validation + cheap retries** — up to 3 rolls, best result wins; each next roll is told
    what was wrong with the last one; a malformed or throwing roll counts as a miss and never
    discards an earlier good one; remaining issues are shown as a warning.
  - `poc/translator-check.cs` — offline self-check of the translator and validator (no LLM, no
    database): `dotnet run poc/translator-check.cs` from the repo root. `poc/store-check.cs`
    checks the report store against the dev database. Three more compare what is printed with that
    database: `poc/nesting-check.cs` the rows and totals of lists and levels, `poc/chart-check.cs`
    every bar, point and slice, and `poc/crosstab-check.cs` every cell and total of a cross tab.
    `poc/prompt-check.cs` runs prompts with a real model (it costs API credit); use it after a change
    of the system prompt.
- **What a report can hold:** fields of the main record, nested levels with a table and totals, a plain
  list, several lists below each other under each record, charts (bar, line, pie), cross tabs, one
  filter and one value to pick when the report opens. The limits of each are under *Known limitations*.
- **Modify via AI** (same ribbon group) — spec-level modification for own-pipeline reports: the
  spec JSON travels inside the layout (`XtraReport.Extensions`), the LLM edits the spec, the
  translator rebuilds. Structural edits ("move quantity to the first column") are array edits —
  reliable by construction. Replaces the DX CTP Modify chat for these reports.
  A layout fingerprint stored with the spec detects hand edits made in the designer since
  generation: WinForms asks before rebuilding, the web host saves the result beside the edited
  report as `<name> (AI)` instead of overwriting it.
- **Report persistence** — Load/Save to the XAF `ReportDataV2` table in PostgreSQL through one
  shared `ReportDataV2Store` (Module). Report names are identities: a unique index backs them,
  generating under an existing name is refused, predefined XAF rows are never overwritten, and
  names containing `/` or `\` are rejected up front (they double as web designer URLs). Saved
  layouts store the connection *name only* and credentials are restored on load.
- **Fix Issues with AI** — in the designer's error list (Report Design Analyzer), both hosts.
  DevExpress's feature, on claude-opus-5-5: it proposes a repair per error, for example a
  misspelled field, and you approve each change. It sends error texts, field names and
  expressions, no rows. When the default model (`AI:GenerateModel`) is a Mistral model, it runs on that
  model. Otherwise, without an Anthropic key, it runs on gpt-5.4-mini: it calls tools, which
  gpt-6 models refuse on the Chat Completions API at their default settings. Without either key it is
  switched off: it does not work on Gemini. An applied fix counts as a hand edit for Modify via AI.
- Full DevExpress Report Designer ribbon UI (WinForms).
- **Web designer** — the same pipeline + the browser Report Designer (`DxReportDesigner`).
  The home page (DevExpress Blazor) lists every report with search, an `AI` badge for
  pipeline-generated ones and a lock for predefined XAF rows; Generate and Modify run inline
  with progress, an elapsed timer and a result panel that keeps the binding warnings on screen
  until you choose *Open in designer*. Delete with confirm. The model is picked once in the top
  bar. Modify is available for AI reports only and never overwrites an edited or concurrently
  saved layout (compare-and-save; the result lands beside it as `<name> (AI)`). Shares the
  `ReportDataV2` storage with the WinForms app, so both hosts see the same reports. Name-only
  connections resolve via `IConnectionProviderFactory` (no credentials in layouts here either).

## Which model

Measured on our own pipeline: 20 benchmark reports per model, compared with the database, and six prompts
with totals, 8 runs each (does the total that was asked for stand at the right level). The cost is per benchmark report. Details: `DOCS/RPT-020-benchmark.md`.

| Model | Reports correct | Totals at the right level | Seconds | Cost per report |
| --- | --- | --- | --- | --- |
| claude-opus-5-5 (default) | 20 of 20 | 48 of 48 | 4-8 | $0.03-0.04 |
| gpt-6-luna | 20 of 20 | 48 of 48 | 3-7 | under $0.01 |
| gemini-helium | 20 of 20 | 48 of 48 | 5-15 | $0.02-0.03 |
| mistral-5-flash | 20 of 20 | 48 of 48 | 4-18 | about $0.002 |
| mistral-5-nano | 20 of 20 | 48 of 48 | 3-18 | about $0.001 |
| mistral-large-4 | 20 of 20 | 48 of 48 | 8-50 | under $0.01 |

**Mistral** is meant as an EU provider. With a Mistral key, both apps offer mistral-5-flash. It is the best
choice of the three: the larger model was slower and no better, and the smaller one more often left out a part
of the request. `AIModels` calls `api.eu.mistral.ai`, because Mistral's standard address does not promise where data is processed. That
costs 10% more, which is in the table. Mistral may still handle account data, usage figures and other
operational data outside the EU.

To use only Mistral, set `AI:GenerateModel` to `mistral-5-flash` and leave the other keys empty. Then
*Generate*, *Modify* and *Fix Issues with AI* all run on it. If another key is set too, the dropdown also offers
that provider's models.

On mistral-5-flash, *Modify* made the change and left the rest alone in 40 of 40 runs. *Fix Issues with AI*
repaired a misspelled field in 10 of 10 runs. For a misspelled relation it only gives advice, as Claude does, but
it takes longer: usually 9 to 36 seconds and once 89, against 12 to 15 on Claude. On Mistral it was tested in
the web app only.

**Google:** with a Google key, both apps offer gemini-helium. *Modify* made the change and left the rest alone
in 40 of 40 runs. gemini-3.5-flash-lite is faster and cheaper, but more than half of its cross tabs failed.
gemini-3.8-flash and gemini-4-neon were right too, but slower. gemini-2.5-flash and gemini-2.5-pro were retired on
2026-12-01. *Fix Issues with AI* does not work on Gemini through LLMTornado, so with only a Google key it is off.
Google's pages promise no processing in the EU for this API.

## Prerequisites

- .NET 10.0 SDK
- PostgreSQL (a `postgres:17` container works; seed with `seed-postgres.sql`)
- Anthropic API key (default model `claude-opus-5-5`, about $0.04 per report). OpenAI works too:
  set its key and, when it is the only one, `AI:GenerateModel` to for example `gpt-6-luna`. So does
  Mistral, with `mistral-5-flash`, and Google, with `gemini-helium`. The Model dropdown shows the models of every provider that has a key.
- DevExpress 26.2 license

## Quick Start

1. Create the database and seed it:
   ```bash
   docker run -d --name xaf-postgres -p 5432:5432 -e POSTGRES_USER=xaf -e POSTGRES_PASSWORD=xaf123 postgres:17
   docker exec xaf-postgres psql -U xaf -d postgres -c "CREATE DATABASE xafaireportdesigner OWNER xaf;"
   docker cp seed-postgres.sql xaf-postgres:tmp/seed.sql
   docker exec xaf-postgres psql -U xaf -d xafaireportdesigner -f tmp/seed.sql
   ```
   Copy the file like this; piping it through PowerShell breaks the accented names. The seed drops and
   recreates every table, `ReportDataV2` with your saved reports included.
2. Create `XafAIReportDesigner/XafAIReportDesigner.ReportDesigner/appsettings.Development.json`:
   ```json
   {
     "AI": {
       "GenerateModel": "claude-opus-5-5"
     },
     "Anthropic": {
       "ApiKey": "sk-ant-your-key-here"
     },
     "OpenAI": {
       "ApiKey": ""
     },
     "Mistral": {
       "ApiKey": ""
     },
     "Google": {
       "ApiKey": ""
     },
     "Database": {
       "ConnectionString": "Host=localhost;Port=5432;Database=xafaireportdesigner;Username=xaf;Password=xaf123",
       "XpoConnectionString": "XpoProvider=Postgres;Server=localhost;Port=5432;User ID=xaf;Password=xaf123;Database=xafaireportdesigner;Encoding=UNICODE"
     }
   }
   ```
   The web host reads the same file shape from
   `XafAIReportDesigner/XafAIReportDesigner.Web/appsettings.Development.json`.
   `poc/set-api-key.ps1` asks for the Anthropic key and writes it to both files; `poc/set-api-key.ps1 Mistral`
   does the same for a Mistral key, and so do `OpenAI` and `Google`.
3. Build and run:
   ```bash
   dotnet build XafAIReportDesigner.slnx

   # WinForms designer
   dotnet run --project XafAIReportDesigner/XafAIReportDesigner.ReportDesigner

   # Web designer -> http://localhost:5210
   dotnet run --project XafAIReportDesigner/XafAIReportDesigner.Web
   ```

## Known limitations

- The own pipeline's spec covers title/master fields/nested levels/columns/totals — the common
  report shapes, plus several lists per record, simple charts and cross tabs. Exotic layouts
  (side-by-side subreports) are not in the spec yet; extend `ReportSpec` + `ReportSpecTranslator` as needs appear. The model lists what it
  had to leave out, and both hosts show that after generating. Only the innermost
  level renders as a table; intermediate levels print their fields once per row. A total says
  which rows it is for (`per`: each invoice, or each order). Only a plain list has totals over the whole report.
- Several separate lists can stand below each other under each main record (an employee's orders, then
  the territories), each with a title, its own levels and its own totals. A list without rows for a
  record prints nothing there, its title included; only a list that goes through two levels (the items of
  an employee's orders) keeps its title and column headers when there are orders without items.
  Duplicates stay: "the suppliers of these products" names a supplier once per product. Separate lists
  under the rows of a list, or side by side, are listed as left out.
- A chart is a bar, line or pie of one value (sum, count or average), split by month, quarter, year
  or one field. It prints once per main record or once at the end of the report. Several series in one
  chart and other chart types are listed as left out. With more than 15 categories the rest becomes
  one "Other" bar or slice. Averages and periods are all shown.
- A cross tab shows one value (sum, count or average) with one or two fields down the side and one
  across the top, with totals. It prints in the same places as a chart, or is the whole report. When
  it is too wide for the page with the data at the moment of generating (all of it, when the user picks
  a value later), the whole report becomes landscape. What does not fit then, or later when there is
  more data, continues on the next page with the row names repeated. Several values side by side are listed as left out.
- Modify via AI rebuilds from the spec: designer edits are detected (see Features) but not
  merged back into the spec. Font/colour-only edits are not detected.
- A report can have one filter and one value to choose when it opens ("orders of a country I
  pick"). Both work on the report's main table only, and an enum shows its number in the pick
  list. The database applies them to that table; related tables are still loaded whole.
- Check the totals of a new report: a model can put a total at the wrong level (per order
  instead of per invoice; gpt-5.4-mini in 1 of 48 test runs, claude-opus-5-5, gemini-helium and the Mistral models in 0 of 48), and not
  every such case gives a warning.
- Reports saved before RPT-021 hold no result schema, so the designer's error list shows errors
  on correct fields. Generate or modify the report again before using *Fix Issues with AI*.
- Keep prompts free of data semantics that contradict the schema (e.g. discount formulas) —
  newer models refuse on contradictions, older ones silently pick a side.
- Web host: no authentication; Windows hosting only for now (report rendering uses
  System.Drawing fonts; Linux containers need the DevExpress Skia swap). Modify via AI is
  offered on the home page only, not inside the designer (unsaved designer edits would be
  invisible to it); a running LLM call cannot be cancelled (the LlmTornado adapter ignores the
  token), but leaving the page drops its result instead of saving it.
- A plain list ("one row per customer") is one table; more than about 8 columns gets cramped.

## Tech Stack

- .NET 10.0 (`net10.0` / `net10.0-windows`; Web host: Blazor Interactive Server)
- DevExpress XtraReports 26.2.3 (+ `DevExpress.Blazor` and `DevExpress.Blazor.Reporting.JSBasedControls` on the web)
- EF Core 10.0.16 (entity model) + PostgreSQL (Npgsql 10; report storage is raw Npgsql)
- LLMTornado + Microsoft.Extensions.AI — the pipeline talks to the model through `IChatClient`;
  `AIModels` sets up Anthropic, OpenAI, Mistral and Google

## License

[MIT](LICENSE) © 2026 Martin Brekhof. This covers the code in this repository only.

DevExpress is not included and is licensed separately: building or running the apps needs your own
DevExpress license. This project is not a DevExpress product and is not affiliated with or endorsed by
Developer Express Inc. The other NuGet packages keep their own licenses, and using the AI models is
subject to the terms of their providers.
