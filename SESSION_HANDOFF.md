# Session handoff, 2026-12-18

## Done

- RPT-018: reports with two or more levels print every row. Commit ccfba7a on branch `rpt-018-nested-levels`, pushed, not merged to master.
- Decision (Martin): keep our own AI pipeline, move to DevExpress 26.2.3, and try DevExpress's "Fix Issues with AI" next to it.

## Next, in this order

1. RPT-019 (CARD-3620): upgrade to DevExpress 26.2.3 with EF Core 10 and Npgsql 10. Start from `rpt-018-nested-levels`, or from master once that is merged.
2. RPT-020 (CARD-3621): time DevExpress report generation against ours.
3. RPT-021 (CARD-3622): try "Fix Issues with AI".
4. RPT-022 (CARD-3623): filter, report parameter, omitted list, smaller data source.

## Watch out

- The working tree holds an uncommitted DevExpress 26.1.3 -> 26.1.6 bump (three csproj files, two poc files, CLAUDE.md). RPT-019 replaces it. Do not commit it.
- `poc/translator-check.cs` needs nothing; `poc/nesting-check.cs` and `poc/store-check.cs` need the `xaf-postgres` container.
- Reports saved before ccfba7a keep the old layout until they are generated or modified again.
