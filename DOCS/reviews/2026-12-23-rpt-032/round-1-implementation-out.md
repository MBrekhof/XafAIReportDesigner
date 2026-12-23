**Review: branch `review-hardening-and-google` plus the uncommitted change, against `master`**

No blocking problems. There are five things to fix and one latent gap.

I ran nothing in the repo. My only execution was two in-memory PowerShell 5.1 snippets with dummy keys, for finding 3. I did not open `round-1-implementation-out.md`, so this review is independent of it.

Short paths: `Module/`, `Web/` and `ReportDesigner/` stand for `XafAIReportDesigner/XafAIReportDesigner.<name>/`.

## Findings

### 1. SHOULD-FIX, VERIFIED (code and seed file): a name held by a soft-deleted row passes the check, then fails after the paid AI run
- **Where:** `Module/Services/ReportDataV2Store.cs:93-99` (`Find`/`Exists`) and `Insert`; `Web/Services/AIReportService.cs` (`GenerateAsync`, `NextFreeName`); `seed-postgres.sql:168`.
- **Cause:** `Exists` now ignores rows with `GCRecord` set. The unique index on `DisplayName` still covers them.
- **Generate:** a soft-deleted row is named "Sales". The user generates "Sales". `Exists` says false, the model runs, `Insert` fails with Postgres error 23505, and the finished report is lost. On `master` the name was refused before the model call.
- **Modify:** "X" has hand edits and a soft-deleted "X (AI)" exists. `NextFreeName` returns "X (AI)" every time, so every Modify of X loses its result.
- **Save:** `Save` under such a name also fails, with a raw Postgres error. The report stays open in the designer, so nothing is lost there.
- **Fix:** either make the index partial (`... ("DisplayName") WHERE "GCRecord" IS NULL`, which also needs a change on existing databases), or let `Exists` count soft-deleted rows so that the name is refused or skipped up front. The second is smaller and needs no database change.
- **Not proven:** whether this database ever gets soft-deleted rows. The app itself deletes for real, so only an XAF app on the same table would create them.

### 2. SHOULD-FIX, VERIFIED (code path): saving in the web designer now erases an existing `DataTypeName`
- **Where:** `Web/Services/ReportDataV2Storage.cs:29-35`, with `SchemaSqlDataSourceFactory.cs:36-41`.
- **Cause:** on `master`, `SetData` passed no data type, so `COALESCE(@dataType, "DataTypeName")` kept the stored value. Now it passes `ExtractDataTypeName(...)`, which returns `""` when the root member is not one of our views. `COALESCE` treats `""` as a value.
- **Input:** a non-predefined report made in XAF, with an object data source or an empty `DataMember`. Open it in the web designer and save: its `DataTypeName` becomes `""`.
- **Fix:** use `COALESCE(NULLIF(@dataType, ''), "DataTypeName")` in both UPDATE statements. That also fixes the WinForms save, which already did this on `master`.
- **ASSUMPTION:** what XAF then does with the empty type. The loss of the column value itself follows from the code.

### 3. SHOULD-FIX, VERIFIED (reproduced with dummy data): `set-api-key.ps1` can print the settings file, keys included, and then writes the file unchecked
- **Where:** `poc/set-api-key.ps1:23-24`.
- **Input:** an `appsettings.Development.json` with a `//` comment. .NET configuration accepts that; `ConvertFrom-Json` in PowerShell 5.1 does not.
- **Result 1:** the error text was `Invalid object passed in, ':' or '}' expected. (3): { ...the whole JSON... }`. With a real file that shows every key in the console, including the one just typed as hidden input.
- **Result 2:** the error ends only the `if` statement, not the script. The next line, `WriteAllText`, still runs, so the "would not be valid, not changed" guard does not work when parsing fails. A trailing comma also gets past the guard, but its error did not print the file.
- **Older than this branch:** the flaw is on `master` too, but the branch extends the script to OpenAI and Google keys.
- **Fix:** `try { $saved = ($text | ConvertFrom-Json).$Provider.ApiKey } catch { $saved = $null }`, compare `$saved`, and never print the exception.

### 4. SHOULD-FIX, ASSUMPTION: the CI log can show the feed key when a restore fails
- **Where:** `.github/workflows/ci.yml:12-13, 35-42`.
- **Cause:** GitHub masks the exact secret value. If the secret is a feed URL with the key in its path (`https://nuget.devexpress.com/<key>/api/v3/index.json`), NuGet retry and download errors can name other URLs under the same key. Those do not match the masked string.
- **Input:** a package download that times out during `dotnet build`.
- **Fix:** before adding the source, mask the key part on its own with `::add-mask::`. Or store only the key as the secret and pass it as `--username`/`--password` to a feed URL without a key.
- **Not confirmed:** the form of the secret, and what NuGet prints for this feed. It must be settled before the secret is set; until then nothing can leak.

### 5. SHOULD-FIX (small), VERIFIED as a mismatch between documents: CLAUDE.md claims a Gemini test that the benchmark does not record
- **Where:** `CLAUDE.md:105-107` against `DOCS/RPT-020-benchmark.md:120`.
- **Mismatch:** CLAUDE.md says tool conversations fail with "Gemini 3.8 and 4". The benchmark names gemini-helium and gemini-3.8-flash for the simple tool test, and records none on gemini-4-neon. CLAUDE.md does not name gemini-helium, the one model we offer, as tested.
- **Fix:** name the same models in both, or add the gemini-4-neon result to the benchmark if it was measured.

### 6. ACCEPTED-RISK, VERIFIED (code), not reachable today: the new relation names are not used everywhere
- **Where:** `Module/Services/ReportSpecTranslator.cs:550` (`LookupTo`), used at lines 525 and 585 and in `ViewQuery.PathToMaster`.
- **Cause:** `LookupTo` finds a relation by its two tables and takes the first match. With two foreign keys to one table, it cannot tell which one the list uses.
- **Input:** the People/Tickets schema of `translator-check.cs`, a list over `PeopleTicketsAssignee`, and a chart per person. The chart joins through `TicketsCreator`, so it shows other tickets than the list, without a warning.
- **Why accepted:** no entity in the current model has two foreign keys to the same other table.
- **Fix when one appears:** carry the relation name along instead of looking it up by table.

## Answers to the questions

**1. Store.** No path silently overwrites or deletes a soft-deleted row. The problem is losing a new result (finding 1). The index is created only in the seed file; the store has no index code. `Save` now updates the existing row after losing an insert race, where `master` gave an error. That is the same result as an ordinary `Save` on an existing name.

**2. Relation names.**
- Single foreign keys keep their names, so saved reports are unaffected; their layouts also carry their own queries and relations.
- The data source, prompt, validation and `ViewQuery` joins all take their names from `ForeignKeys()`, so they agree. The exception is the choice of relation in finding 6.
- Nobody uses `KeyColumn` any more; it can be deleted.
- Hiding `Employee.ReportsTo` removes `ReportsToId` from new queries only.

**3. Cancellation.**
- **Saved after leaving:** the token is checked directly before the save, and the save is synchronous. Only leaving during the save itself still stores the report.
- **Dropped connection:** I expect Blazor to keep the page alive for a while after a lost connection, so a run can still finish and save then (ASSUMPTION, framework default).
- **Good result lost while the user is there:** not through cancellation. A provider timeout counts as a failed attempt and keeps the best roll. Finding 1 is the case that does lose a result.
- **Double dispose:** the token source and the timer can be disposed twice, which is harmless.

**4. `FixIssuesModel` is null.** I found nothing that breaks. In the web host, nothing outside the skipped block asks for `IChatClient`. In WinForms, only the registration and the behavior are skipped. The web case was run with only a Google key; the listed checks include no such run for WinForms.

**5. CI.** Pull requests from forks do not receive the secret, because the workflow uses `pull_request` and not `pull_request_target`. The remaining risk is finding 4.

**6. `set-api-key.ps1`.** Yes to both, see finding 3. A provider section whose first entry is not `ApiKey` is safe: the script refuses and leaves the file alone.

**7. Documents.** Only finding 5. The README's Google figures match the benchmark, and its text on cancellation and on when "Fix Issues with AI" is off matches the code. `DOCS/DONE.md:248` still names the deleted `poc/dump-layout.cs`, but as history.

**8. Assumptions and their checks.**

| Assumption | Check |
|---|---|
| gemini-helium works in our own pipeline | Benchmark and `prompt-check.cs` |
| Fix Issues never picks Gemini, and is off with only a Google key | `translator-check.cs` |
| WinForms starts and works with Fix Issues off | None listed |
| Two foreign keys get distinct names and key columns | `translator-check.cs`, for the maps only; none for a built report, chart or total |
| The AI badge text search matches a real saved layout | `store-check.cs` uses a handmade layout; none listed for one saved by DevExpress |
| Soft-deleted rows are ignored, and their names can be reused | None; reuse fails (finding 1) |
| The table has a `GCRecord` column | The seed file creates it; none for a table created by XAF |
| Leaving the page drops the result | None listed |
| Disposing the chat client does not break the next run | Generate and Modify in the web app, if both ran in one session |
| The feed key stays out of the CI log | None (finding 4) |

BLOCKING: 0, SHOULD-FIX: 5, ACCEPTED-RISK: 1
