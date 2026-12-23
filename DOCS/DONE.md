# Done

#### RPT-032: Measure Google Gemini and review branch review-hardening-and-google before it lands (ID: 3678)

Completed 2026-12-23 (commit 51a7341, merged in b577602). gemini-helium reached the score of claude-opus-5-5:
20 of 20 reports and 48 of 48 totals. Both apps offer it as an extra choice when `Google:ApiKey` is set.
"Fix Issues with AI" does not work on Gemini: it runs on Claude or OpenAI, or is off without a key for those.
The older work on the branch was reviewed and merged with it. Leaving the web page during a run now drops the
result. Numbers: `DOCS/RPT-020-benchmark.md`. Martin confirmed it.

#### RPT-031: Offer Mistral in both hosts (ID: 3651)

Completed 2026-12-20 (commit adeafdd). Both apps offer mistral-5-flash when `Mistral:ApiKey` is set. With a
Mistral default model, "Fix Issues with AI" runs on it too; that needed two corrections in `AIModels`.
Generate and Modify were tested in both apps with only a Mistral key, "Fix Issues with AI" in the web app.
Martin confirmed it.

#### RPT-030: Measure Mistral through the API on our own pipeline (ID: 3650)

Completed 2026-12-20 (commit 9c3ba13). mistral-large-4, mistral-5-flash and mistral-5-nano all reached the
score of claude-opus-5-5: 20 of 20 reports and 48 of 48 totals. mistral-5-flash is the best choice. Always
through `api.eu.mistral.ai`. Numbers: `DOCS/RPT-020-benchmark.md`. Martin confirmed it.

#### RPT-029: Several lists under each record, below each other (ID: 3636)

Completed 2026-12-19 (commit 8e0ef96). A report can have several lists per main record, each with a title,
its own levels and its own totals, with Generate and with Modify via AI. One-list reports are built as
before, except that a list that would print nothing is refused. `poc/nesting-check.cs` compares the rows
and totals of every list with the database. Martin tested it.

#### RPT-028: Cross tabs in generated reports (ID: 3635)

Completed 2026-12-19 (commit 4b44b56). One sum, count or average, one or two fields down the side, one across
the top, with totals; per main record, once at the end, or as the whole report. Too wide makes the report
landscape, the rest continues on the next page. Charts and cross tabs share `ViewQuery`; `poc/crosstab-check.cs`
compares every printed cell and total with the database. Martin tested it.

#### RPT-027: Charts in generated reports (ID: 3634)

Completed 2026-12-19 (commit d527be3). Bar, line or pie of one sum, count or average, split by month, quarter,
year or one field, per main record or once at the end. Each chart has its own joined query (`ChartBuilder`);
`poc/chart-check.cs` compares every drawn point with the database. Martin tested the WinForms designer.

#### RPT-026: Anthropic as default provider, claude-opus-5-5 as default model (ID: 3633)

Completed 2026-12-19 (commit a0afa97). Both hosts get models and clients from `AIModels`; a provider takes
part when its key is set. Claude needs an output limit and the answer schema as an instruction. Reports with
five or more fields per order no longer read as edited by hand. Martin tested the WinForms designer.

#### RPT-025: Newer models in the benchmark, gpt-6-luna as default (ID: 3632)

Completed 2026-12-19 (commit fb4ea57). Our pipeline was right in 80 of 80 runs with gpt-6.2-sol, gpt-6.1-terra,
gpt-6-luna and claude-opus-5-5. DevExpress got the invoice right only with claude-opus-5-5, with a workaround, at
about 215 seconds and $1.80 per report, so we keep our own. Numbers: `DOCS/RPT-020-benchmark.md`. The default
model moved on to claude-opus-5-5 the same day (RPT-026).

#### RPT-022: Filter, report parameter, omitted list, smaller data source (ID: 3623)

Completed 2026-12-19 (commits bdeab57, bf0af1b, 8ffa77a). A report can have one filter and one value to
pick when it opens, both on the main table. It loads only the tables it uses, and both hosts list what the
model left out. A total names the view it is for (`per`), in the user's words: before that, totals for the
main record were right in 1 of 24 runs of `poc/prompt-check.cs`, after it in 24 of 24. An unchanged save
from the web designer no longer counts as a manual edit. The WinForms message box was only compiled.

#### RPT-021: DevExpress "Fix Issues with AI" in both designers (ID: 3622)

Completed 2026-12-19 (commits 5e2e757, 8ffa77a). Works through LLMTornado with gpt-5.4-mini; gpt-6 models
refuse tool calls on Chat Completions. It sends error texts, object paths, field names and expressions, no
rows. The false XRE023/XRE024 errors came from a missing result schema in the layout; `SpecPipeline` now
stores it. An applied fix counts as a manual edit. In WinForms only the start of the app was tested.

#### RPT-020: DevExpress 26.2.3 report generation against our own pipeline (ID: 3621)

Completed 2026-12-19 (commits 207700a, 786103e, 94311a6, 8ffa77a). We keep our own pipeline. The table and
the reasons are in `DOCS/RPT-020-benchmark.md`; `poc/dx-benchmark.cs` repeats the measurement.

#### RPT-024: Generated reports sometimes print an id instead of a name (ID: 3630)

Completed 2026-12-19 (commits a0ad051, 786103e, 5e2e757). A printed raw id is a validation issue: the next
roll is told, and the user gets a warning if it stays. An id that is only compared or counted is fine.

#### RPT-017: A list without detail levels is a table (ID: 1587)

Completed 2026-12-19 (commits fa16ec3, 786103e). Without levels and without a page per record, the master
fields are the columns of one table, with the header on every page and the totals in the report footer.
A page per record keeps the stacked labels. More than about 8 columns gets cramped.

#### CARD-3429: DevExpress 26.1.7 temperature default (ID: 3429)

Closed 2026-12-19 without a change: the RPT-020 benchmark sets temperature 1 for both pipelines, and our own
pipeline does not use the DevExpress text extensions.

#### RPT-023: Invoice reports printed a third of the items and wrong totals (ID: 3625)

Completed 2026-12-18 (commit bb4d68d). DevExpress prints only the first related row when a table column
steps through a one-to-many relation. The translator now gives the table the missing level, and
`ValidateBindings` reports every such step that is left. Totals got `per`, so an invoice with three orders
has one invoice total.

#### RPT-019: Upgrade to DevExpress 26.2.3 (ID: 3620)

Completed 2026-12-18 (commit 440e2dd). DevExpress 26.2.3, EF Core 10.0.16, Npgsql EF provider 10.0.4. No
source changes. Layouts made on 26.1.3 do not read as edited. The OpenTelemetry.Api 1.14.0 warning
(moderate) comes from LlmTornado and remains.

#### RPT-018: Two-level reports printed only the first intermediate row (ID: 3619)

Completed 2026-12-18 (commit ccfba7a). Each level is its own nested `DetailReportBand` with its absolute path
and an explicit `DataSource`. Before, the customers report printed 60 of 150 items and its totals agreed
with what was printed. `poc/nesting-check.cs` compares the printed rows with the database.

#### RPT-010: Web UI refinement (ID: 1063)

Completed 2026-09-09 (branch `rpt-010-web-ui`, commits 322a97f, 268eb53; concept
`DOCS/RPT-010-concept.md`, four Codex design rounds + two code rounds). Owner decisions:
DevExpress.Blazor components, model dropdown in the top bar, Modify from the home page only.
Home = `DxGrid` of reports (search box) with an `AI` badge filled by a background pass over
the layouts and a lock for predefined rows; Open / Modify (AI rows only) / Delete (`DxPopup`
confirm). `AiRunPanel` = Generate-or-Modify form → `DxLoadingPanel` + status line + elapsed
timer + failed-attempt lines → result panel that stays on screen with the binding warnings
and an explicit *Open in designer* (fixes Codex Web#5). Designer page: slim bar (back link +
name), `/designer` without a report redirects home, unknown report shows an error. Store:
`List`, `Delete` (guard in the statement), `SaveIfUnchanged` (atomic compare-and-save);
designer Save As is create-only. Modify never overwrites an edited or concurrently saved
layout: the result lands as `<name> (AI)` with a message saying why. Out on purpose:
in-designer Modify (unsaved designer edits are invisible to the fingerprint), Cancel
(LlmTornado 1.1.64 ignores the token), thumbnails, "edited" badge. Verified in the browser
with a live key: Generate → result → Close refreshes with badge; Modify in place; Modify on
an edited layout → "(AI)" copy, Open lands on it; guards, delete, redirect, not-found.
`poc/store-check.cs` proves `SaveIfUnchanged` with stale bytes writes nothing.

#### RPT-011: Report persistence — name-as-identity overwrites and Save-as bug (ID: 1581)

Completed 2026-09-09 (branch `rpt-011-012-codex-fixes`, commits 84d2c53, 2b61f1e, a12c812).
From the Codex review (`DOCS/CODEX-REVIEW-2026-09-09.md`, Web#1, ReportDesigner#1/#3, Web#2,
Cross-cutting#1). Unique index `IX_ReportDataV2_DisplayName` (seed, IF NOT EXISTS; applied to
the dev DB). Web Generate is create-only (`ReportDataV2Store.Insert`) and validates the name
before the LLM call; the store validates every write so the designer's Save-As path is covered.
WinForms Save writes the chosen name into the layout (Save-as no longer overwrites the
original on the next Save), refuses `IsPredefined` rows (DX EF source: their `Content` setter is
a no-op), and Load takes the row's name over the layout's. Not adopted: Codex's ID-keyed
persistence redesign — single-user tool. Web guards verified via Playwright; WinForms Save-as
path built but not driven in the UI.

#### RPT-012: ReportSpecTranslator drops innermost headerFields, mis-repairs chains, no literal escaping (ID: 1582)

Completed 2026-09-09 (commits 96db8fa, 2b61f1e). Codex Module#2/#4/#5/#6. `RepairChains`
order is now: drop a redundant prefix while the remainder still names a relation → wrong-
direction repair → bare column → BFS (the first pass had the wrong-direction repair first and
Codex caught the regression: a 3-segment chain got rewritten hop by hop into a parent round
trip). `Literal()` doubles apostrophes in labels/formats (DX criteria syntax). `PagePerMasterRow`
falls back to the root Detail band. The prompt forbids innermost `headerFields` (the translator
never rendered them). Known ceiling, documented in the code: a chain that doubles back through
a one-to-many hop inside a scalar expression is ambiguous by construction. `poc/translator-
check.cs` is the offline gate (no LLM, no DB) — grown to 24 assertions over the round.

#### RPT-013: SpecPipeline robustness — null spec collections, exception loses best roll, syntax check, disposal (ID: 1583)

Completed 2026-09-09 (commits 46be27e, d0181fa). Codex Module#1/#3/#7, Web#3. `ParseSpec`
rejects `{}`/missing masterView and fails the roll on a malformed supplied entry (Codex caught
the first pass silently dropping them); missing collections default to empty.
`SpecPipeline.RollBestAsync` treats a throwing attempt as a failed roll, keeps the best earlier
roll, disposes losers and reports built in a failed attempt, surfaces the last error only when
nothing succeeded. `ValidateBindings` gates syntax with `CriteriaOperator.Parse` and walks
field chains on the parsed form (bare identifiers get bracketed, so `Nope + 1` is caught),
reports empty expressions and an empty root DataMember. Web `AIReportService` disposes the
temporary and winning reports.

#### RPT-014: Strip stale DX-CTP guidance from prompts, dead helpers, junk DataTypeName (ID: 1584)

Completed 2026-09-09 (commit 38a9e1a). Codex Module#8, ReportDesigner#2. `DescribeDataMembers`
sends expression rules + relation list only (the band-layout rules were CTP-era and
contradicted the single-deep-band translator); `ValidateBindings` comment no longer recommends
repair requests; `SchemaSqlDataSourceFactory.Attach()` and `GenerateSystemPrompt()` deleted (no
callers; the Attach recipe stays in RPT-004 below); WinForms stores the master entity's CLR
`FullName` in `DataTypeName` (what XAF reads) instead of the first SQL query name.

#### RPT-015: Modify via AI discards manual designer edits (spec/layout divergence) (ID: 1585)

Completed 2026-09-09 (commits 6783894, 8b14059). Codex Cross-cutting#2 — a design trade-off of
RPT-008, now guarded: `AttachSpec` stores a structural fingerprint (control types, bounds,
text, expression bindings, band DataMember/FilterString; SHA256) in `Extensions`;
`HasManualEdits` compares. WinForms asks Yes/No before the roll (result opens as a new
document anyway); Web leaves an edited report untouched and saves the result as `<name> (AI)`
(create-only, counter on collision, length-capped). Control names are deliberately NOT hashed:
the translator leaves them empty and the web designer assigns them on load (Codex traced it in
the DX client source) — an untouched web save must not read as an edit. Font/colour-only edits
are not detected. Pre-existing reports without a fingerprint count as clean.

#### RPT-016: One ReportDataV2 store for both hosts + small host hygiene (ID: 1586)

Completed 2026-09-09 (commit a12c812). Codex Cross-cutting#3, ReportDesigner#4/#5, Web#4.
`ReportDataV2Store` lives in the Module (raw Npgsql); WinForms uses it and its private EF
`ReportDbContext` is gone; `Save` is one UPDATE (`AND NOT IsPredefined`, COALESCE on
DataTypeName) then `Find()` to tell predefined from absent before INSERT. WinForms Load lists
names and fetches only the chosen blob; Save sets `panel.ReportState = ReportState.Saved`
(documented DX pattern) so closing no longer prompts for a file. Web pages catch a DB failure
in `OnInitialized` and show it. Package refs now transitive via the Module removed from both
host csprojs. Chat-client creation + prompt assembly stay duplicated on purpose (6 lines each).
Verified: web home lists reports and the designer opens an existing report through the store.

#### RPT-005: Blazor/Web Report Designer variant with the OWN pipeline (ID: 1060)

Completed 2026-07-19 (branch `rpt-005-web-designer`). New `XafAIReportDesigner.Web` project:
Blazor Web App (Interactive Server, net10.0) hosting the mature (non-CTP) `DxReportDesigner`
with the own pipeline server-side. Home page = Generate (prompt + model + name) and Modify
(report picker + change) → `AIReportService` drives the shared `SpecPipeline.RollBestAsync`
(moved to the Module so WinForms + Web share one roll loop; Module gained
Microsoft.Extensions.AI.Abstractions) → saves to `ReportDataV2` → navigates to
`/designer?report=name`. `ReportDataV2Storage : ReportStorageWebExtension` = same DB storage
as WinForms, so both hosts see the same reports. Verified with C# Playwright E2E: home,
designer surface, browser Generate (~5s to open in designer), PREVIEW with live data
(20 pages, correct totals), browser Modify ("move quantity first" → verified in preview).
Web gotchas solved: `builder.WebHost.UseStaticWebAssets()` (Production runs 404
`_framework`/`_content` without it) and `IConnectionProviderFactory`/`IConnectionProviderService`
in DI — the web stack does NOT consult `DefaultConnectionStringProvider` for name-only
connections (preview NullReferenceException in `SqlDataSource.EndFillList` until registered).
Not yet done: DX toolbar/wizard customization, auth, Linux/Skia fonts (Windows hosting only).

#### RPT-009: Remove DevExpress AI CTP integration — own pipeline is the only AI path

Completed 2026-07-19, at the user's direction on merging to master. Removed
`ReportPromptToReportBehavior` (wizard AI), `ReportModifyBehavior` (chat panel),
`AIExtensionsContainerDesktop` client registration, `BuildPredefinedPrompts`, the
`DevExpress.AIIntegration.WinForms.Reporting` / `OpenAI` / `Microsoft.Extensions.AI.OpenAI`
packages, and the Razor SDK (only the Blazor chat WebView needed it — csproj is plain
`Microsoft.NET.Sdk` again). Config `OpenAI:Model` (gpt-5.2) is no longer read; only `ApiKey` +
`GenerateModel`. The DevExpress *designer platform* (shell, preview, Data Source Wizard,
`AppConnectionStorageService`, ReportDataV2 storage) is untouched. If DX de-CTPs their AI and
it's ever worth revisiting, the working recipes are in RPT-004/006/007 below.

#### RPT-008: Own modify path — spec-level edits + re-translate (ID: 1062)

Completed 2026-07-19. "Modify via AI" ribbon button replaces the DX CTP Modify chat for
own-pipeline reports: the report's spec JSON is embedded in the layout via
`XtraReport.Extensions` (DX's documented mechanism for custom data — survives save/load,
travels with the layout), a small LLM call edits the SPEC seeded by
`BuildModifySystemPrompt`, and `ReportSpecTranslator` re-translates deterministically —
structural edits are array edits, so the chat's "claimed success, no change" failure mode
cannot occur. Shared `RunSpecPipelineAsync` (3 rolls keep-best) backs both Generate and
Modify. Acceptance test = the exact case the chat failed on: "Move the Quantity column to
the first position" → 2.4s, 0 validation issues, PDF verified (Quantity first, all data
intact). Bonus: column width rule now gives the double-wide slot to the first TEXT column
instead of position 0, so reordered numeric-first tables stay readable. Harness verifies the
full loop: generate → save (name-only credentials) → reload → spec round trip → modify →
render.

#### RPT-007: Own AI pipeline — provider-agnostic prompt-to-report, productized

Completed 2026-07-19 (branch `poc-own-pipeline`). Replaced the DX CTP black box with a two-stage
pipeline: any LLM (via LLMTornado `AsChatClient`) fills a report-spec JSON; the deterministic
`ReportSpecTranslator` (Module) builds the XtraReport. Wired into the Database ribbon's
"Generate from Prompt" with a model dropdown (default gpt-5.4-mini, `OpenAI:GenerateModel`) and
up-to-3-rolls keep-best. Verified: 5 headless runs, 0 validation issues, PDFs arithmetically
checked (items, discounts, Subtotal/VAT/Grand Total); ~4s per generation vs 140–400s DX-CTP.
Hard-won translator rules (verified by diffing DX-generated layout XML via `poc/dump-layout.cs`):
ONE root-level DetailReportBand with full absolute relation path (nesting/intermediate bands
break iteration — *wrong, corrected by RPT-018: one band prints only the first intermediate row*), EXPLICIT DataSource on the band (else only first detail row prints while
footer aggregates still see all rows), totals as top-level `Sum()`/`Count()`/`Avg()` with
`TextFormatString` (a `FormatString()` wrapper silently defeats summary evaluation), and
`RepairChains()` — BFS over the relation graph deterministically fixing under-qualified,
over-qualified, and wrong-direction field chains. Harness: `poc/generate-poc.cs`.

#### RPT-006: Polish the headless generation path (ID: 1061)

Completed 2026-07-19. Binding validation (`ValidateBindings` resolves every expression path and
band DataMember against the schema/relation graph) + fresh-retry keep-best (repair-in-place
measured worse: regenerates broadly AND mutates the passed report), elapsed-time/roll status,
page-break + one-hop-per-band binding rules, Discount semantics fix verified. User click-through
of Generate from Prompt done (slow but working; 'overview' report's 2 validation errors were
real AI mistakes, repaired in place — two-hop band path and hallucinated column). Model
benchmark: gpt-5.2 is the only model completing the DX CTP workflow (2.5–4.5 min/roll);
gpt-5.4-mini and gpt-5.6 luna/terra break, refuse, or 400.

#### RPT-004: Wire ReflectionSchemaDiscoveryService into the 26.1 cross-platform API (ID: 1059)

Completed 2026-07-19, branch `rpt-004-headless-generation`. **The master-detail case the wizard
failed is solved**: headless generation produced a 21-page invoice run — one invoice per page,
each with its own customer, dates, line items and per-invoice totals (verified by rendering
against live PostgreSQL data; result saved to ReportDataV2 as "RPT004-Invoice").

The working recipe (all doc-verified/empirically tested):

- `PromptToReportRequest.DataSourceSchema` is a plain **string**. `GenerateDataSourceSchema()`
  (Module) emits factual PostgreSQL schema text — tables, columns, enum values, and the FK graph.
- **The API generates layout + bindings only — no data source component.** `SchemaSqlDataSourceFactory`
  (Module) builds the matching `SqlDataSource`: one query per entity + `MasterDetailInfo` relations
  for every FK in both directions (one-to-many "InvoicesOrders", lookup "OrdersCustomers";
  self-referencing FKs skipped). `DescribeDataMembers()` tells the AI the exact binding rules:
  root DataMember = master view, DetailReportBand paths are absolute relation-name paths
  ("Invoices.InvoicesOrders.OrdersOrderItems"), expressions reach related rows via relation names.
- **Gotcha:** assigning `XtraReport.DataSource` resets band DataMembers set without a source —
  `SchemaSqlDataSourceFactory.Attach()` snapshots members, attaches, reassigns (normalizing
  relative paths to absolute). *(Attach() removed 2026-09-09, RPT-014 — the translator sets the
  DataSource before any band exists, so the reset never bites; recipe kept here.)*
- `IAIReportGenerationHost` works: the multi-agent flow asked a real clarification question
  (page size, with choices) and resumed on answer. App has `WinFormsAIReportGenerationHost`
  (dialogs + status label) behind Database → AI → "Generate from Prompt"; the scratch console
  host auto-answers.
- Discovery fix: computed get-only properties (Employee.FullName) are skipped — they have no
  DB column and broke query validation.

#### RPT-003: Add AI "Modify Report" chat behavior (ID: 1058)

Completed 2026-07-19, branch `rpt-003-modify-report-chat`.

`ReportModifyBehavior` attached alongside the prompt-to-report behavior; project SDK switched to
`Microsoft.NET.Sdk.Razor` (chat panel is a Blazor WebView). Along the way: default model bumped
gpt-4o → gpt-5.2 with `Temperature = 1` on both behaviors (GPT-5 series rejects other values),
and saved-report reloads fixed (saving strips credentials from serialized connections;
`IConnectionProviderService` only covers name-only connections, so `RestoreAppConnection()`
reassigns full parameters after `LoadLayoutFromXml` — user-verified with FableOne).

**User-verified working:** chat executes precise layout commands (bands, styling); wizard
generates data-bound reports (FableOne/FableTwo).
**Known CTP limits (upstream, not ours):** generation quality varies run to run (occasional
fieldless layouts); chat handles layout operations only — data-source requests fail with
"modification failed", and questions crash the JSON parser ("'X' is an invalid start of a
value"); master-detail (invoice) layouts bind wrong because the wizard's multi-query data
sources carry no relations. The relationship-aware fix is RPT-004's headless path.

#### RPT-001: Upgrade DevExpress 25.2.3 → 26.1 (ID: 1056)

Completed 2026-07-19, branch `rpt-001-devexpress-26.1`.

All four DevExpress packages bumped to 26.1.3. `Microsoft.Extensions.AI.OpenAI` moved `9.*` → `10.*`
(the 9.* pin was already being lifted to 10.3.0 by the 26.1 dependency graph; transitive
`Microsoft.Extensions.AI` = 10.5.1, matching the docs). EF Core 8.0.18 / Npgsql 8.x unchanged —
exactly what 26.1.3's `Persistent.BaseImpl.EFCore` targets. Build clean; designer smoke-ran
(ribbon, custom Database tab, Design Analyzer 0 errors); the 26.1 multi-agent AI wizard confirmed
live (new "Select a Data Source Option" page, AI Prompt-to-Report entry). Note: clarification
questions only appear during generation when a prompt is ambiguous — not a fixed wizard step.

#### RPT-002: Remove schema-stuffed predefined prompts (ID: 1057)

Completed 2026-07-19, branch `rpt-001-devexpress-26.1`.

- Predefined prompts reduced to three intent-only templates (Order Summary, Product Catalog,
  Invoice); schema blob and `_schemaPrompt` plumbing deleted. 26.1's wizard attaches data-source
  metadata to the LLM prompt itself. `ReflectionSchemaDiscoveryService` retained for RPT-004.
- PromptAugmentation relocation (planned c) was N/A: the property doesn't exist on the WinForms
  prompt-to-report behavior in 26.1 (prompt-to-expression / WPF only), and the connection is picked
  in the wizard UI anyway — hint deleted outright.
- Real bug found + fixed: the wizard's existing-connections list reads only the app config file;
  the `DefaultConnectionStringProvider` registration (preview-time resolution) never fed it.
  Fixed with `AppConnectionStorageService : IConnectionStorageService` on the `DesignMdiController`.
- Infra: `xafaireportdesigner` DB was missing after the repo rename — created + seeded in the
  `xaf-postgres` container, which itself had to be recreated (same data volume) because its host
  port publish was silently inactive.
- User-verified in the running wizard: connection listed, tables show, slim prompts present.
