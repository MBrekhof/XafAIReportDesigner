# RPT-021, RPT-022, RPT-020, round 2 (implementation): decisions

- Reviewer: Codex, effort high, read-only sandbox
- Wall time 2.7 minutes. Input 386,058 tokens, output 8,055.
- Counts: BLOCKING 0, SHOULD-FIX 2, ACCEPTED-RISK 0. Round 1 was 2/2/1; the reviewer found no rejection reason of round 1 wrong.

| Finding | Decision | Reasoning | Where |
|---|---|---|---|
| 1. No warning for a total per master row when the master row itself prints nothing | REJECTED | The check is there to catch a total at the wrong level. Here the level is right and the amount is right; that the report names no customer is visible on the page | `ValidateBands` |
| 2. A warning although the item rows show the order's date | ACCEPTED-RISK | Possible, not seen in 108 runs. The result is at most two extra rolls and a warning over a correct report; telling an identifying column from any other lookup would be guesswork | `ValidateBands` |

The reviewer notes that nothing checks whether omitted parts are quoted from the request. That was read by hand: 24 of 24 English and 8 of 8 Dutch runs used the request's own words.

This closes the review: no finding led to a change.
