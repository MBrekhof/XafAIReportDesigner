# Session handoff, 2026-12-18 (third session)

## State

RPT-023 (CARD-3625) is finished in bb4d68d, merged to master on 2026-12-18. Invoice reports now print every item and one set of totals per invoice. The result and the benchmark are in the card's conclusion.

| Our pipeline | Before | After |
|---|---|---|
| invoice, fully correct | 0 of 7 | 11 of 13 |
| customers, fully correct | 6 of 7 | 13 of 13 |

It takes 2-9 seconds and about 2,900 tokens per report.

RPT-020 (CARD-3621) is still half done, on branch `rpt-020-dx-benchmark`. The DevExpress measurements are in that branch: `git show rpt-020-dx-benchmark:SESSION_HANDOFF.md`. Its "Ours" rows are from before RPT-023; use the table above.

## Next, in this order

1. RPT-020: bring its branch up to date with master. Run both prompts with gpt-6.3-astra, for DevExpress and for ours, 3 runs each. Then the review, and the table and keep/switch conclusion in the card's conclusion.
2. RPT-021 (CARD-3622): read the note on the card about false analyzer errors first. Then RPT-022 (CARD-3623). RPT-024 (CARD-3630, product ids printed instead of names) is in Backlog.

## Decided

Martin, 2026-12-18: the stronger model for RPT-020 is a newer one instead of gpt-5.2. Claude reads that as gpt-6.3-astra, the newest on the key. The gpt-5.2 measurements stay in the table as they are; the missing DevExpress gpt-5.2 customers runs are not done.

## Watch out

- An entry in DOCS/DONE.md closes the card at the next sync. Add it only after Martin has confirmed the card. RPT-018, RPT-019 and RPT-023 still need theirs.
- RPT-023 went to Done that way by accident. Agents cannot move it back to Review.
- `poc/dx-benchmark.cs` exists only on the RPT-020 branch. It costs OpenAI credit and needs the `xaf-postgres` container.
- `poc/translator-check.cs` needs nothing; `poc/nesting-check.cs` and `poc/store-check.cs` need the `xaf-postgres` container.
- The design analyzer reports "The data member is invalid" on generated reports that preview correctly, in both hosts. 26.1.3 did the same.
- Saved reports keep their old layout until they are generated or modified again.
