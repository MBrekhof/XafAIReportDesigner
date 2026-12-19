Review complete. All seven questions investigated; two library behaviors verified by decompiling the exact resolved assemblies (Microsoft.Extensions.AI 10.3.0, DevExpress 26.2), one PowerShell behavior tested directly.

## Findings

**1. SHOULD-FIX — `ReportSpecTranslator.cs:136` (consumed at `AIReportDesignerForm.cs:157`): the forced band height hides a manual edit that was detected before.**
`LayoutFingerprint` now overwrites `b.Height = 100` for every `DetailReportBand`, on both the attach side and the compare side. The WinForms Modify warning runs against the **live** report in the designer, where a manual resize is in memory. Concrete input: generate a report with an orders level; in the WinForms designer drag the `DetailReportBand`'s bottom edge taller; click Modify via AI — no warning appears (before this change the real height was fingerprinted, so the warning appeared), the rebuilt report silently drops the height edit, and saving over the original loses it. The web path (`AIReportService.cs:54`) always loads from store, so it is only affected if band heights survive save/load — which the measured bug says they don't. Fix: keep the real height in the fingerprint at attach time and have `HasManualEdits` accept a current height that equals either the attach-time value or the post-load default (100), e.g. by storing the attach-time height in the extension. VERIFIED (both code versions read; the designer resize itself not executed).

**2. SHOULD-FIX — `README.md:55`: "always on claude-opus-5-5" contradicts line 57 and the code.**
The same bullet says "Without an Anthropic key it runs on gpt-5.4-mini" two lines later; `AIModels.CreateFixIssuesClient` (`AIModels.cs:55-56`) does exactly that. Fix: drop "always". VERIFIED.

**3. SHOULD-FIX — `DOCS/RPT-020-benchmark.md:60`: "gpt-6-luna, which stays in the dropdown" is false under the target configuration.**
The design states the app will run on Anthropic keys; `Available` filters by key (`AIModels.cs:23`), so with only an Anthropic key gpt-6-luna is not in the dropdown. Fix: "stays in the dropdown when an OpenAI key is set". VERIFIED.

**4. SHOULD-FIX — `DOCS/RPT-020-benchmark.md:60`: "20 of 20 in the benchmark" for claude-opus-5-5 has no supporting check.**
The listed passing checks cover prompt-check 48/48 and Modify 20/20 with claude-opus-5-5, but no benchmark run with it. If it wasn't run, the doc states a test result that doesn't exist. Fix: run `poc/dx-benchmark.cs` with claude-opus-5-5 or remove the claim. ASSUMPTION (no check listed proves it either way).

**5. ACCEPTED-RISK — `AIReportDesignerForm.cs:107`: the WinForms Model combo accepts free-typed text, bypassing the key filter.**
`RepositoryItemComboBox` defaults to `TextEditStyle = Standard` (verified in the DevExpress 26.2 assembly: inherited getter returns `fTextEditStyle ?? TextEditStyles.Standard`, no override in the ComboBox chain). With only an Anthropic key, typing `gpt-6-luna` and clicking Generate fails with the caught `InvalidOperationException` ("The model gpt-6-luna needs an API key…") — graceful, clear, user error. The web dropdown is closed (`DxComboBox.AllowUserInput` default false, verified in `DevExpress.Blazor.v26.2.dll`). Fix if wanted: `modelCombo.TextEditStyle = TextEditStyles.DisableTextEditor`. VERIFIED.

**6. ACCEPTED-RISK — `SESSION_HANDOFF.md:7-10` still assumes the old world.**
States gpt-6-luna as default, `OpenAI:GenerateModel` as the setting, and "The apps themselves still only use OpenAI". It is a dated handoff for RPT-025, but it is the first thing a next session reads. Fix: add a "superseded by RPT-026" line. VERIFIED.

## Answers to the questions

1. **No key/`AI:GenerateModel` combination starts and then fails.** The constructor throws whenever the default model's provider key is missing (WinForms: caught + MessageBox; web: exception at startup carrying the same message). Every model in `Available` has a key by construction, `Default` is always in `Available`, the web combo can only yield `Available` values, and `CreateFixIssuesClient` resolves to a keyed model in every post-start case (Anthropic key → claude-opus-5-5; else OpenAI key must exist or the host never started → gpt-5.4-mini). Residual paths, both graceful and caught: free-typed text in the WinForms combo (finding 5) and an invalid/typo'd model name in `AI:GenerateModel` (the constructor checks key presence, not model validity — note `IsClaude` is case-insensitive while provider model names are case-sensitive, so `Claude-Opus-5-5` starts and fails at the API; same class as any typo, pre-existing behavior).

2. **No.** Decompiled `ConfigureOptionsChatClient.Configure` from the resolved Microsoft.Extensions.AI 10.3.0: `options = options?.Clone() ?? new ChatOptions()` before invoking the delegate. The caller's `ChatOptions` is never mutated; each request — including each tool-loop iteration — configures a fresh clone, so the schema instruction is added exactly once per request. `AsBuilder()` is MEAI's own `ChatClientBuilder` extension (verified), so this is the code path actually used.

3. **Yes, on the WinForms live-report path** — finding 1. On the web path, no regression as long as band height is not persisted through save/load.

4. Code and settings are clean: no `OpenAI:GenerateModel` anywhere in code or appsettings; both `appsettings.json` templates use `AI:GenerateModel`. Documents: finding 6 (`SESSION_HANDOFF.md`); `DOCS/DONE.md` / `RPT-010-concept.md` are historical archives of old cards. `poc/tornado-probe.cs` is still OpenAI-only but untouched by this change and not broken by it.

5. **No damage, no key display.** Input is hidden (`Read-Host -AsSecureString`), nothing echoes the key, the key format is validated, missing files are skipped, and the result is JSON-validated before writing. I tested the one edge — a pre-existing `"Anthropic"` section without a leading `"ApiKey"` causes the else-branch to insert a duplicate key — on Windows PowerShell 5.1: `ConvertFrom-Json` takes the *last* duplicate, and the insert lands at the top, so the guard compares the old value and refuses to write ("Not changed"). Safe failure.

6. Findings 2, 3, 4. Otherwise consistent: CLAUDE.md's statements match the code; README prerequisites/quick-start match; benchmark line 65 ("stays on gpt-5.4-mini") is present-tense but sits inside the section the new paragraph declares historical — borderline, covered by the disclaimer.

7. Assumptions and their checks:
   - *LLMTornado defaults Claude to 1024 output tokens* — author measurement; no repo check reproduces it. Indirect evidence the 16000 mitigation works: prompt-check 48/48 and Modify 20/20 with claude-opus-5-5 yield complete, valid specs.
   - *16000 tokens suffices for the largest spec* — no check proves the ceiling; same indirect evidence only.
   - *Claude 400s on the DevExpress Fix-Issues schema* — author measurement; the workaround is proven end-to-end by the listed web test (dialog opens with a suggestion, Anthropic key only).
   - *DetailReportBand height returns to 100 after loading* — `poc/translator-check.cs:111-118` proves fingerprints match after round-trip but never asserts the loaded height; the exact value 100 rests on the author's measurement. (The fix works for any post-load value since both sides are forced; the web-path safety in Q3 and the code comment do depend on it.)
   - *Benchmark 20/20 with claude-opus-5-5* — no check exists (finding 4).
   - *WinForms host with an Anthropic key* — only start was tested; Generate/Modify/Fix Issues there rest on the shared `AIModels` path, no check listed.
   - *The WinForms designer allows resizing a DetailReportBand* (finding 1's input) — standard designer capability, not executed here.

BLOCKING: 0, SHOULD-FIX: 4, ACCEPTED-RISK: 2
exit code 0, 10.5 minutes, run dir C:\Users\marti\AppData\Local\Temp\vibe-runs\round-1-implementation-out-20261219-094321
