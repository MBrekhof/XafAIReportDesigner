# Session handoff, 2026-12-18 (third session)

## State

RPT-023 (CARD-3625) is finished in bb4d68d, on branch `rpt-023-one-to-many-columns` (from master, pushed, not merged). Invoice reports now print every item and one set of totals per invoice. The result and the benchmark are in the card's conclusion.

| Our pipeline | Before | After |
|---|---|---|
| invoice, fully correct | 0 of 7 | 11 of 13 |
| customers, fully correct | 6 of 7 | 13 of 13 |

It takes 2-9 seconds and about 2,900 tokens per report.

RPT-020 (CARD-3621) is still half done, on branch `rpt-020-dx-benchmark`. The DevExpress measurements are in that branch: `git show rpt-020-dx-benchmark:SESSION_HANDOFF.md`. Its "Ours" rows are from before RPT-023; use the table above.

## Next, in this order

1. Martin: merge `rpt-023-one-to-many-columns` to master.
2. RPT-020: rebase its branch on master, do the DevExpress customers runs with the stronger model, then the table and the keep/switch conclusion in DOCS/DONE.md.
3. RPT-021 (CARD-3622): read the note on the card about false analyzer errors first. Then RPT-022 (CARD-3623). RPT-024 (CARD-3630, product ids printed instead of names) is in Backlog.

## Open question for Martin

Which stronger model should RPT-020 use? gpt-5.2 is the only one that completed under DevExpress 26.1, so the timings compare. The key also offers gpt-5.4, gpt-5.5, gpt-5.6, and gpt-6 up to gpt-6.3-astra.

## Watch out

- An entry in DOCS/DONE.md closes the card at the next sync. Add it only after Martin has confirmed the card. RPT-018, RPT-019 and RPT-023 still need theirs.
- RPT-023 went to Done that way by accident. Agents cannot move it back to Review.
- `poc/dx-benchmark.cs` exists only on the RPT-020 branch. It costs OpenAI credit and needs the `xaf-postgres` container.
- `poc/translator-check.cs` needs nothing; `poc/nesting-check.cs` and `poc/store-check.cs` need the `xaf-postgres` container.
- The design analyzer reports "The data member is invalid" on generated reports that preview correctly, in both hosts. 26.1.3 did the same.
- Saved reports keep their old layout until they are generated or modified again.
