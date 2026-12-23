# Review summary

| Card | Rounds | Findings per round (B/S/A) | Taken / rejected | Wall time, tokens | Blind round found something | Most valuable catch |
|---|---|---|---|---|---|---|
| RPT-018 | 1 implementation | 0/1/1 | 2 / 0 | 3.4 min, 293,450 | not run | The page break on an empty detail band had no check; it now has one |
| RPT-019 | 1 implementation | 0/1/1 | 2 / 0 | 5.1 min, 1,311,749 | not run | The one script that runs EF Core 10 had only been compiled; it has now been run |
| RPT-023 | 1 implementation | 0/1/2 | 0 / 1 (2 accepted) | 10.8 min, 1,796,017 | not run | None: the one should-fix was disproved by a test, which stays as a check |
| RPT-017, 024, 020 | 1 implementation | 0/3/0 | 3 / 0 | 3.9 min, 529,220 | not run | The benchmark would have passed a report with the wrong product on every row |
| RPT-022 | 1 implementation | 1/0/0 | 1 / 0 | 2.9 min, 635,145 | not run | Modify would have thrown away a changed parameter type or pick list |
| RPT-021, 022, 020 | 1 implementation | 2/2/1 | 1 / 4 | 6.3 min, 2,996,359 | not run | None of the four larger ones held; the small one (a chat client per request) was taken |
| RPT-021, 022, 020 | 2 implementation | 0/2/0 | 0 / 1 (1 accepted) | 2.7 min, 394,113 | not run | None |
| RPT-025 | 1 implementation | 0/1/0 | 1 / 0 | 3.9 min, 335,268 | not run | The documents contradicted each other on whether gpt-6 models accept tool calls |
| RPT-026 | 1 implementation | 0/4/2 | 3 / 2 (1 accepted) | 10.5 min, 3,957,154 | not run | Three sentences in the documents that did not match the code or the new default |
| RPT-027 | 1 implementation | 0/2/2 | 3 / 1 | 13.6 min, 1,428,540 | not run | A chart of "item amount + order freight" would have counted the freight once per item |
| RPT-028 | 1 implementation | 0/2/4 | 4 / 1 (1 accepted) | 6.9 min, 837,944 | not run | Two people without a first name would have shared one "(none)" row |
| RPT-029 | 1 implementation | 0/2/0 | 1 / 1 | 7.4 min, 521,971 | not run | The README said a list without rows never prints its title; through two levels it can |
| RPT-030 | 1 implementation | 0/1/1 | 1 / 0 (1 accepted) | 2.6 min, 216,787 | not run | The documents did not say how a report with an extra subtotal is counted |
| RPT-031 | 1 implementation | 0/0/1 | 0 / 1 | 5.7 min, 860,053 | not run | None: the one remark would have weakened the correction it was about |
| RPT-032 | 1 implementation (Anthropic subagent) | 0/5/1 | 5 / 0 (1 accepted) | 2.5 min, 168,863 | not run | The key script could print the settings file with all keys when it could not read it |
