# RPT-022, round 1 (implementation): decisions

- Reviewer: Codex, effort high, read-only sandbox
- Wall time 2.9 minutes. Input 626,700 tokens, output 8,445.
- Counts: BLOCKING 1, SHOULD-FIX 0, ACCEPTED-RISK 0. No earlier rounds.

| Finding | Decision | Reasoning | Where |
|---|---|---|---|
| 1. A changed parameter type or pick list is not seen as a manual edit, so Modify throws it away | TAKEN | The fingerprint now has every parameter setting the designer can change, the settings of its pick list, and the filter of every query | `ReportSpecTranslator.LayoutFingerprint`; `poc/translator-check.cs`, `ParameterEdit` |

## Found while closing the reviewer's open assumption

The reviewer noted that no check covers an untouched save from the real web designer. Tried in the browser: such a save did read as edited, since RPT-015. The web designer adds two empty margin bands. The fingerprint now skips the margin bands themselves; a control placed in one still counts.

## Fixed after the review, from runs with a real model

- With one detail level, a total "per" that level failed all three rolls. Only the master row can own such a total, so that is now what it means.
- A total "per" a view name (`Orders`) instead of the relation (`CustomersOrders`) is accepted.
- The next roll is told what was wrong with the last one. Before, it got the same prompt again. A report that printed product ids in 3 of 8 runs printed none in 8 runs after this and the next change.
- The model listed remarks about its own layout as "left out". The prompt now asks only for what the user asked for and will not find.
