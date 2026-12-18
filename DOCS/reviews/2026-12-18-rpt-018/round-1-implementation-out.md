Review complete. I read the diff, the full `ReportSpecTranslator.cs`, `SchemaSqlDataSourceFactory.cs`, both pocs, and grepped the repo for stale shape descriptions and other consumers of the band structure. Review-only: I executed no builds/pocs, so runtime claims rest on the poc assertions shipped in the change plus code reading.

## Answers to the questions

**2. Specs ParseSpec accepts that print wrong rows/totals or throw where old code did not — none found.**
- Zero levels: loop is skipped, `lastBand == null`, totals dropped — identical to old. PageBreak moved to `rootDetail` (BeforeBandExceptFirstEntry vs AfterBand) is equivalent for page-per-master.
- One level: same shape as old, plus `PrintOnEmptyDataSource=false` — the intended fix, not a regression.
- Three levels: the loop nests band i inside band i-1 uniformly; totals land in the innermost band. No code path differs between 2 and 3 levels.
- Unknown relation name: no throw in either version; the band's `DataMember` is invalid and `ValidateBindings` flags it ("not a relation of the preceding view"), so the roll is rejected. `deepEntity` goes stale in both old and new code (both use `TryGetValue` without failing).
- Intermediate level with no headerFields: `FieldsBand([])` yields a zero-height DetailBand; the band still iterates on its own DataMember. No throw.
- Chains written from the master view: `RepairChains` BFS from the level entity resolves them to the same columns (e.g. `[InvoiceNumber]` on the Orders level → `[OrdersInvoices].[InvoiceNumber]`), and repairs some the old code left broken (e.g. `[CompanyName]` on the Orders level → `[OrdersCustomers].[CompanyName]`), which is strictly better.

**3. Does RepairChains bind an intermediate field to a different column? No.** When relation names are valid, the old prefix (`[Rel1].[Rel2]…`) landed resolution exactly on the level's entity, so the old prefixed chain and the new unprefixed chain walk the same segments from the same entity — same column. The only divergence is the bare-column fallback context (old: master entity, new: level entity) for chains that don't resolve from the level, and there the level's column is the correct one for a field that now prints per level row. Verified by the translator-check assertion `'Customer: ' + [OrdersCustomers].[CompanyName]`, the same column the old prefixed form bound.

**4. ValidateBindings covers the nested shape.** `ValidateBands` recurses into `DetailReportBand.Bands` with the context resolved from each band's absolute `DataMember` (`SchemaSqlDataSourceFactory.cs:96-112`), so fields bands, the columns table, and the totals footer are each validated against their own level's entity. translator-check asserts 0 issues on the nested report (no false positives); issue *detection* is asserted for root-level controls, and the recursion is shape-generic.

**5. AttachSpec / HasManualEdits work for both layouts.** The fingerprint walks `AllControls<XRControl>()`, which includes nested bands — proven by the translator-check assertion that a `FilterString` edit on the *nested* deep band is detected. The digest is shape-agnostic, so an old-layout report saved unchanged still matches its fingerprint (covered by the "accepted" list anyway).

**6. Stale text.** One code comment still describes the old shape: `AIReportDesignerForm.cs:410` ("own-pipeline reports have one" DetailReportBand — now one per level). `DONE.md:148` mentions the old rule but with an explicit inline "wrong, corrected by RPT-018" marker (historical entry, acceptable). `CODEX-REVIEW-2026-09-09.md` is a dated historical review. README, CLAUDE.md, the spec prompt, and `DescribeDataMembers` all describe the new shape.

**7. Assumptions and their checks:**
- Nested absolute-DataMember bands iterate every row of each level — checked by `poc/nesting-check.cs` (row counts vs SQL: 20/50/150 and 20/45/135).
- `PrintOnEmptyDataSource=false` suppresses the whole subtree (fields + totals) for childless rows — checked by the Invoices case (5 invoices without orders; MIDDLEROW/ITEMROW counts and page count).
- Totals footer aggregates innermost rows per row of the level above — checked by the TOTAL sum assertion in nesting-check.
- Page break on the master detail band gives exactly one page per master row — checked (`Pages.Count == masters`, 20).
- Fingerprint reaches nested bands — checked by translator-check.
- NOT checked: page break on a **zero-height** root DetailBand (spec with `pagePerMasterRow:true` and empty `masterFields` — `FieldsBand` gives HeightF=0, `ReportSpecTranslator.cs:198,284`). Old code put the break on the deep band in that case. No poc covers empty masterFields. ASSUMPTION, no check exists.
- NOT checked: three levels end-to-end (nesting-check uses two). Mechanics are loop-uniform, so risk is low. ASSUMPTION.

## Findings

**Finding 1 — SHOULD-FIX — `XafAIReportDesigner/XafAIReportDesigner.ReportDesigner/AIReportDesignerForm.cs:410`** — Comment "referenced only by DetailReportBands (own-pipeline reports have one)" describes the old single-band shape; RPT-018 reports have one DetailReportBand per level, nested. Concrete input: any 2+ level report read by a future maintainer of `RestoreAppConnection`. The code itself is unaffected (all bands share the one `SqlDataSource`, which `DataSourceManager.GetDataSources` collects regardless of band count). Fix: reword to "own-pipeline reports reference it from their DetailReportBands". VERIFIED (by reading the new `BuildReport`).

**Finding 2 — ACCEPTED-RISK — `ReportSpecTranslator.cs:198` + `:284`** — `ParseSpec` accepts `{"masterView":"Customers","pagePerMasterRow":true}` with no `masterFields`; then `rootDetail` has `HeightF = 0` and carries `PageBreak.BeforeBandExceptFirstEntry`. If DX does not honor a page break on a zero-height detail band, page-per-master silently stops working for that spec, where the old code put the break on the (non-empty) deep band. Fix: give `FieldsBand` a minimum height of e.g. 1 when it carries a page break, or assert rendering in a poc. No check in the repo covers empty `masterFields` with levels. ASSUMPTION.

BLOCKING: 0, SHOULD-FIX: 1, ACCEPTED-RISK: 1
exit code 0, 3.4 minutes, run dir C:\Users\marti\AppData\Local\Temp\vibe-runs\round-1-implementation-out-20261218-070517
