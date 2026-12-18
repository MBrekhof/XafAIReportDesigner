# Session handoff, 2026-12-19

## State

Branch `board-fixes` has RPT-017, RPT-020, RPT-021, RPT-022 and RPT-024. It is pushed and not merged to `master`. Codex reviewed it in four rounds; the records are in `DOCS/reviews/`.

- **RPT-017:** a list without details prints as one table, with its totals at the end.
- **RPT-020:** we keep our own pipeline. Numbers and reasons: `DOCS/RPT-020-benchmark.md`.
- **RPT-021:** "Fix Issues with AI" is in the error list of both designers. Reports now carry the result schema; without it the designers flag every correct field.
- **RPT-022:** a report can have a filter and one value to pick, and both hosts list what the model left out.
- **RPT-024:** a report that prints a raw id gets a warning.

## Next

1. Merge `board-fixes` to `master` when Martin agrees.
2. Martin confirms the cards in Review. Each confirmed card then gets its entry in `DOCS/DONE.md`, and RPT-017 leaves `TODO.md`. RPT-023 is Done and still needs its entry.

## Not tested

In the WinForms app only the start was tested. The message box with omitted parts and the "Fix Issues with AI" button were not clicked there. Both were tested in the web app.

## Watch out

- Any change to the system prompt (`SpecInstructions`) can move totals to the wrong level without a warning. Run `dotnet run poc/prompt-check.cs -- 8` and the benchmark afterwards. Both cost OpenAI credit and need the `xaf-postgres` container.
- "0 validation issues" does not prove that a report is right.
- Text such as "snabbköp" in the development database is stored with broken accents. `seed-postgres.sql` itself is fine, so the import went wrong, probably by piping the file through PowerShell.
