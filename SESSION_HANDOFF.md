# Session handoff, 2026-12-18

## Done

- RPT-018: reports with two or more levels print every row. Commit ccfba7a.
- RPT-019: DevExpress 26.2.3, EF Core 10.0.16, Npgsql 10. Commit 440e2dd. No source changes; both hosts checked.
- Decision (Martin): keep our own AI pipeline and try DevExpress's "Fix Issues with AI" next to it.

## Next, in this order

1. RPT-020 (CARD-3621): time DevExpress report generation against ours. This is also the first LLM run on the new packages.
2. RPT-021 (CARD-3622): try "Fix Issues with AI". Read the note on the card about false analyzer errors first.
3. RPT-022 (CARD-3623): filter, report parameter, omitted list, smaller data source.

## Watch out

- `poc/translator-check.cs` needs nothing; `poc/nesting-check.cs` and `poc/store-check.cs` need the `xaf-postgres` container.
- The design analyzer reports "The data member is invalid" on generated reports that preview correctly, in both hosts. 26.1.3 did the same.
- Reports saved before ccfba7a keep the old layout until they are generated or modified again.
