# RPT-032, round 1 (implementation): decisions

- Reviewer: an Anthropic subagent in the session. Mistral Vibe was started first and stopped at once: its included usage for the month was used up until 2027-01-01.
- Wall time 2.5 minutes, 22 tool calls, 168,863 tokens. Cost: not priced.
- Counts: BLOCKING 0, SHOULD-FIX 5, ACCEPTED-RISK 1. No earlier rounds.
- `change.diff` is the change as it was reviewed, before the fixes below.

| Finding | Decision | Reasoning | Where |
|---|---|---|---|
| 1. A name held by a soft-deleted row passes the check, then fails after the AI run | ACCEPTED | The unique index covers those rows. `Exists` now counts them, and Save gives a clear message. No database change | `ReportDataV2Store.cs`, `store-check.cs` |
| 2. Saving in the web designer erases an existing `DataTypeName` | ACCEPTED | An empty type now keeps the stored one, in both hosts | `ReportDataV2Store.cs`, `store-check.cs` |
| 3. `set-api-key.ps1` can print the settings file with its keys, and then writes it unchecked | ACCEPTED | The parser's error is caught and not shown; the file stays as it was. Tested on copies with dummy keys | `poc/set-api-key.ps1` |
| 4. The CI log can show the feed key when a restore fails | ACCEPTED | The key part of the address is now masked on its own. Not run: the secret is not set | `ci.yml` |
| 5. CLAUDE.md claims a tool test on Gemini 4 that the benchmark does not record | ACCEPTED | Measured afterwards: gemini-4-neon fails at the second call in all 6 variants. The benchmark now says so | `RPT-020-benchmark.md` |
| 6. With two foreign keys to one table, a chart can use the other relation than its list | ACCEPTED RISK | No entity has two foreign keys to the same other table | `ReportSpecTranslator.cs` |

Also removed: `KeyColumn`, which nothing used any more.

Answers to "None listed" in the reviewer's table: Generate and Modify were run in WinForms with only a Google key, and leaving the web page during a run was tested (nothing was saved). Still without a check: how DevExpress writes the spec marker that the AI badge looks for (only seen working in the web app), and a table created by XAF instead of the seed file.

After the fixes: the solution builds without warnings; translator-, store-, nesting-, chart- and crosstab-check passed; Generate and Modify worked in the web app on claude-opus-5-5.
