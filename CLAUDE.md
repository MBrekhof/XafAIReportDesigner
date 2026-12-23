# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## Git Rules

- Only push to `origin` (MBrekhof/XafAIReportDesigner).
- Always create feature branches off `master` — do not commit directly to `master`.

## Project Overview

AI-powered report designer on DevExpress XtraReports 26.2 in two hosts — a **WinForms desktop designer**
and a **Blazor Server web designer** — sharing one engine. All AI runs through the **own pipeline**
(Generate from Prompt / Modify via AI) — any LLM via LLMTornado (Anthropic, OpenAI, Mistral, Google)
fills a report-spec JSON, the deterministic `ReportSpecTranslator` (Module) builds the XtraReport; ~4s
per generation. DevExpress's report generation (wizard/chat behaviors) was REMOVED 2026-07-19 and
measured again on 26.2 (`DOCS/RPT-020-benchmark.md`): keep ours. Its "Fix Issues with AI" in the error
list IS used, in both hosts (RPT-021). Entity metadata is discovered via reflection from a shared Module
assembly containing Northwind-style business objects.

## Build & Run Commands

```bash
# Build the entire solution
dotnet build XafAIReportDesigner.slnx

# Run the Report Designer app (Windows only)
dotnet run --project XafAIReportDesigner/XafAIReportDesigner.ReportDesigner

# Build a specific project
dotnet build XafAIReportDesigner/XafAIReportDesigner.Module/XafAIReportDesigner.Module.csproj
```

There is no formal test suite.

## Architecture

### Solution Structure (3 projects)

- **`XafAIReportDesigner.Module/`** — Shared library: EF Core entity definitions (Northwind domain), custom attributes (`[AIVisible]`, `[AIDescription]`), and `ReflectionSchemaDiscoveryService` for runtime entity discovery.
- **`XafAIReportDesigner.ReportDesigner/`** — WinForms app (net10.0-windows). Entry point: `Program.cs`. Main form: `AIReportDesignerForm` extends `XRDesignRibbonForm`.
- **`XafAIReportDesigner.Web/`** — Blazor Server app (net10.0) hosting `DxReportDesigner` +
  the own pipeline (`AIReportService` → shared `SpecPipeline`). `ReportDataV2Storage`
  (ReportStorageWebExtension) shares the WinForms DB storage. Web gotchas (verified):
  `UseStaticWebAssets()` required outside Development; name-only connections resolve ONLY via
  `IConnectionProviderFactory`/`IConnectionProviderService` in DI (DefaultConnectionStringProvider
  is not consulted by the web preview). Run: `dotnet run --project XafAIReportDesigner/XafAIReportDesigner.Web` → http://localhost:5210.

### Key Components

- **`ReflectionSchemaDiscoveryService`** (Module) — Scans the Module assembly for `[AIVisible]`
  entities; `GenerateDataSourceSchema()` emits factual PostgreSQL schema text (tables, columns,
  enums, FK graph) for the AI spec prompt. Skips computed get-only properties (no DB column).
- **`SchemaSqlDataSourceFactory`** (Module) — Builds the `SqlDataSource` matching the schema
  (query per table + named `MasterDetailInfo` relations in both FK directions, self-FKs skipped);
  `DescribeDataMembers()` emits the expression rules + relation list the AI must follow (band
  layout is the translator's job, not the model's); `ValidateBindings()` parses every expression
  (criteria grammar) and resolves every field path against the schema/relation graph.
- **`ReportSpecTranslator`** (Module) — the own pipeline's deterministic half: spec records +
  `BuildSystemPrompt()` + `ParseSpec()` + `BuildReport()`. Encodes the proven band shapes (one
  DetailReportBand PER LEVEL, nested, each with its absolute path and EXPLICIT DataSource; one
  deep band drops every intermediate row but the first, RPT-018, `poc/nesting-check.cs`; totals as
  top-level `Sum()` with `TextFormatString`, over nested levels as `Sum([OrdersOrderItems].Sum(x))`;
  a table column behind a one-to-many relation prints only the first related row, so the table gets
  that level instead, RPT-023; several lists per master row are sibling bands built by `AddList`, the report's
  own `levels` being the first list, RPT-029; a title or header above a level that prints nothing needs
  `KeepTogetherWithDetailReports` on that level, or it stands alone at the bottom of a page; charts by `ChartBuilder`, RPT-027; cross tabs by `CrossTabBuilder`, RPT-028) and `RepairChains()` (BFS over the relation graph
  repairs under-/over-qualified and wrong-direction field chains). `poc/generate-poc.cs` is the
  headless harness driving this exact code; `poc/nesting-check.cs` compares printed rows and totals with the
  database: run it after any change here.
- **`ViewQuery`** (Module) — what charts and cross tabs share: one joined query each (`Chart1`, `CrossTab1`)
  instead of the report's relations, refusing what would show wrong numbers, and the bands they go in.
  Run both checks below after any change here.
- **`ChartBuilder`** (Module) — charts of the spec, over a `ViewQuery` (columns Owner/Argument/Value).
  A chart per master row sits in its own `DetailReportBand` and needs its OWN DataMember, without it
  it stays empty; set chart properties between `BeginInit` and `EndInit`; a pie needs
  `UseAxisMeasureUnit = false` or it draws a slice per day. `poc/chart-check.cs` checks every point
  against the database: run it after any change here.
- **`CrossTabBuilder`** (Module) — cross tabs of the spec (`XRCrossTab`), over a `ViewQuery` (columns
  Owner/Row1/Row2/Column/Value). `GenerateLayout()` does nothing between `BeginInit` and `EndInit`. Set the
  control's size to the sum of its cells, or loading a saved layout stretches them. `BuildReport` first
  builds a portrait trial and counts the columns in the database; too wide makes the report landscape.
  `poc/crosstab-check.cs` reads every cell off the printed pages and compares it with the database.
- **`AIReportDesignerForm`** — Report Designer shell: Database ribbon (Load/Save to
  PostgreSQL, Generate from Prompt + Modify via AI — shared RunSpecPipelineAsync, model
  dropdown, up to 3 rolls keep-best; the spec JSON rides in XtraReport.Extensions),
  `AppConnectionStorageService` (wizard connection list + name-only serialization +
  load-time credential restore).
- **`ReportDataV2Store`** (Module) — Shared raw Npgsql persistence to PostgreSQL `ReportDataV2` (create-only `Insert`, atomic `SaveIfUnchanged`, `ListSummaries`, `GCRecord IS NULL` guard, predefined-row protection).

### Hard-won constraints (verified, do not regress)

- The own pipeline has no model restriction (default claude-opus-5-5, `AI:GenerateModel`). Both
  hosts get their models and chat clients from `AIModels` (Module, RPT-026); a provider takes part
  when its key is set.
- Claude through LLMTornado needs two corrections, both in `AIModels`: an output limit (without one
  it asks for 1024 tokens, which cuts off a larger spec), and the answer schema as an instruction
  (Claude refuses the schema of "Fix Issues with AI").
  Historical: the removed DX CTP workflow ran ONLY on gpt-5.2 at Temperature 1 — if the DX AI
  integration is ever revisited, start from the DONE.md recipes, not from scratch.
- Mistral (RPT-030, RPT-031): mistral-5-flash, in both hosts. Always `api.eu.mistral.ai`: the standard
  address does not promise processing in the EU, the reason to use Mistral. Two corrections in `AIModels`, both
  for "Fix Issues with AI": no answer schema next to a forced tool call (Mistral answers 400), and no text
  next to a tool call (DevExpress puts it in front of the JSON answer and cannot read that).
- Google (RPT-032): gemini-helium, own pipeline only. Tool conversations with Gemini 3.8 and 4 fail at the second
  call through LLMTornado 3.8.87: the adapter drops the "thought signature", and its stand-in for that is refused
  too. gemini-2.5-flash and -pro are retired; check that a model still exists before offering it.
- ANY edit of `SpecInstructions` can shift unrelated output: one reworded comment moved 12 of 15
  invoice totals to the orders. Run `poc/prompt-check.cs -- 8` and `poc/dx-benchmark.cs` (ours,
  both reports, 10+ runs) after every edit. Naming a language in the prompt makes the model use one.
- `SpecPipeline` stores the result schema in the layout (`RebuildResultSchema`). Without it the
  designers flag every correct binding, and "Fix Issues with AI" works on those (RPT-021).
- "Fix Issues with AI" calls tools; gpt-6 models refuse those on Chat Completions, which LLMTornado
  uses here (terra and luna accept them only with reasoning effort "none"). So it runs on
  claude-opus-5-5, or on gpt-5.4-mini without an Anthropic key, whatever the default model is. Only a
  Mistral default model runs it itself, so that nothing goes to a provider outside the EU.
  Without a Claude, OpenAI or default Mistral model it is off (`AIModels.FixIssuesModel`).
  Our own pipeline uses no tools.
- The web designer adds empty margin bands on every save; `LayoutFingerprint` skips them.
  It also saves the cells of a cross tab in another order; the fingerprint reads them by position.
- Repair-style requests (`PromptToReportRequest` with an existing report) regenerate broadly AND
  mutate the passed instance — use fresh-roll + keep-best instead.
- Full recipes and gotchas: `DOCS/DONE.md` (RPT-001…RPT-004 entries).

### Database

- PostgreSQL for report storage and data queries
- 13 Northwind-style entities: Order, OrderItem, Customer, Product, Category, Supplier, Employee, EmployeeTerritory, Territory, Region, Shipper, Invoice, Enums
- Connection configured via `appsettings.json` or `appsettings.Development.json`

## Tech Stack

- .NET 10.0 (net10.0 / net10.0-windows)
- DevExpress XtraReports 26.2.3 + LLMTornado (any-provider IChatClient)
- DevExpress Persistent Base/BaseImpl.EFCore 26.2.3, DevExpress.Reporting.Core 26.2.3 (Module)
- EF Core 10.0.16 + PostgreSQL (Npgsql 10) (DevExpress 26.2.3 needs EF Core >= 10.0.16)
- Microsoft.Extensions.AI abstractions (via LlmTornado.Microsoft.Extensions.AI)

## Configuration

Create `appsettings.Development.json` in the ReportDesigner project:
```json
{
  "AI": {
    "GenerateModel": "claude-opus-5-5"
  },
  "Anthropic": {
    "ApiKey": "sk-ant-..."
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

The key of the default model's provider is required; without it the app does not start and says which
setting is missing. Another key only adds that provider's models to the dropdown.
