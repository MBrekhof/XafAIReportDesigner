Review complete. All code paths traced, docs cross-checked, script statically analyzed. One finding.

## Finding

**SHOULD-FIX — the documents contradict each other on whether gpt-6 models accept tool calls on Chat Completions.** VERIFIED (all four passages read in the current files).

- `DOCS/RPT-020-benchmark.md:63` (new): "gpt-6.1-terra and gpt-6-luna **accept tool calls there** with reasoning effort 'none'"
- vs `README.md:56-57` (new): "a model that accepts tool calls on the Chat Completions API, **which gpt-6 models do not**"
- vs `CLAUDE.md:84` (new): "**gpt-6 models refuse** those on Chat Completions"
- vs `DOCS/RPT-020-benchmark.md:78` (pre-existing Details): "**gpt-6 models refuse** tool calls on the Chat Completions API" — the new bullet contradicts the same document's own Details section.

Concrete input that goes wrong: a reader or a later session acts on either statement — e.g., removes the gpt-5.4-mini pin for luna because the benchmark doc says it accepts tool calls, or trusts the README and never re-tests the assumption. Fix: qualify the blanket statements ("refuse by default; terra/luna accept only with reasoning effort 'none'") and state why the apps still pin anyway (presumably LLMTornado cannot send reasoning effort — say so if that is the reason), or drop the terra/luna sentence. The pin itself is safe either way, so this is not blocking. Note: the terra/luna claim itself has no check anywhere in the repo (ASSUMPTION).

## Answers to the questions

1. **Earlier rounds:** none, so nothing to mark FIXED / NOT FIXED / OBSOLETE.

2. **Any path where a gpt-6 model reaches "Fix Issues with AI":** No, in either host. Web: the single `IChatClient` registration is pinned (`Program.cs:52`); no component or service injects `IChatClient` or registers another one (grep clean); `Ui.Model` flows only into `AiRunPanel` → `GenerateAsync`/`ModifyAsync`, which build their own client inside `RunAsync` (`AIReportService.cs:83`). WinForms: the single `RegisterChatClient` call is pinned (`AIReportDesignerForm.cs:72`); the own-pipeline client at `:209` is local and never registered; only `ReportDesignTroubleshooterBehavior` is attached. Caveat: in WinForms this was verified by code reading only — see Q7.

3. **Old default / old setting name left over:** No live code, setting, or doc. No `OpenAI:Model` read exists anywhere in `.cs`; both `appsettings.json` files now carry `GenerateModel: gpt-6-luna`, matching the code fallbacks. Only dated archive docs mention the old names (`DOCS/DONE.md` card logs, `TODO.md` PARKED entry, `RPT-010-concept.md` mockups) — they read as history, not current fact. Not findings.

4. **`poc/set-anthropic-key.ps1` damage or key leak:** None found, by static analysis (I did not execute it; your copy-tests with dummy/first/replaced key cover execution). Guards: key format regex before any edit; the JSON round-trip check (`ConvertFrom-Json` + key comparison) runs before `WriteAllText`, so a bad edit is never written; the key is read with `-AsSecureString` and never echoed. The escaped-quote and case-sensitivity edge cases I traced all end in "nothing changed", not corruption. Minor, non-damaging observations: a missing file crashes with an unhandled `ArgumentNullException` after a `Resolve-Path` error; a file with JSON comments may crash `ConvertFrom-Json` on PS7 before the write; a file with an empty `OpenAI:ApiKey` is refused. None of these damage a file or show the key.

5. **Does the workaround change anything for OpenAI models:** No. VERIFIED in `poc/dx-benchmark.cs`: client construction branches are unchanged for non-claude models, and `MeteredClient.WithTemperature` only touches `ToolMode`/`Instructions` when `claude` is true — for OpenAI models it is the same clone-plus-`Temperature = 1f` as before. The workaround also cannot fire on "ours" runs even for claude: `SpecPipeline.cs:37` calls `GetResponseAsync` with messages only, no options, so `ToolMode` is never `RequiredChatToolMode`. Earlier results still compare.

6. **Contradictions in docs:** the finding above. One minor additional note, not a finding: `DOCS/RPT-020-benchmark.md:3` still says our pipeline "is the only one that delivered a correct invoice report" in present tense, superseded only by the "Update, RPT-025" paragraph two lines below — acceptable as an update pattern, but the README was cleaned up and this line was not. All other cross-checks pass: 80 runs = 8 ours-rows × 10; "20 benchmark runs" for luna = 2 rows × 10; "about 215 seconds" matches 207-225; README's "always on gpt-5.4-mini" and "default gpt-6-luna" match the code; the 47/48 and 0-of-48 figures agree between README and the doc.

7. **ASSUMPTIONS the change depends on, and the check that proves each:**
   - gpt-6-luna works on the owner's key as benchmarked — check: the benchmark results recorded in `DOCS/RPT-020-benchmark.md` plus your web Generate/Modify click-through (user-stated; I did not run them).
   - Web "Fix Issues with AI" uses the pinned client and DevExpress does not override the model per request — check: your click-through with the new default, plus the doc's record that pre-pin it failed with gpt-6.2-sol (which shows the model flows from the registered client).
   - WinForms "Fix Issues with AI" works with the pinned client — **no check exists**; only "the WinForms app starts" was exercised. This gap pre-dates the change (`DONE.md` RPT-021: "In WinForms only the start of the app was tested"), and the changed line restores the exact configuration that shipped before, so the risk is unchanged rather than introduced — but it is unverified.
   - Pricing claims ($0.10/$0.50 vs $0.75/$4.50 per M tokens; $1.80 vs $0.04 per report) — **no check exists**; external pricing.
   - The Modify "40 of 40 runs" claim — **no check exists** among the listed passing checks; stated measurement only.
   - terra/luna accepting tool calls with reasoning effort "none" — **no check exists** (and it is the contradicted claim in the finding).
   - `set-anthropic-key.ps1` safety — static analysis from my side; execution covered by your copy-tests.

BLOCKING: 0, SHOULD-FIX: 1, ACCEPTED-RISK: 0
exit code 0, 3.9 minutes, run dir C:\Users\marti\AppData\Local\Temp\vibe-runs\round-1-implementation-out-20261219-090729
