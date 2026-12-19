# RPT-026, round 1 (implementation): decisions

- Reviewer: Mistral Vibe. Session 84691303-d2aa-dc8b-06b5-cd2cf043cd4b
- Wall time 10.5 minutes, 51 steps. Input 3,905,768 tokens (3,814,912 cached), output 51,386. Cost: not priced by the tool.
- Counts: BLOCKING 0, SHOULD-FIX 4, ACCEPTED-RISK 2. No earlier rounds.

| Finding | Decision | Reasoning | Where |
|---|---|---|---|
| 1. The fixed band height hides a manual resize of a `DetailReportBand` | REJECTED | Tested: a height set to 300 is not written to the layout and reads 100 after loading, so there is no edit to lose. Resizing a band inside it, which is what changes the report, is still detected | `LayoutFingerprint` |
| 2. README: "always on claude-opus-5-5" contradicts the fallback two lines below | TAKEN | "always" removed | `README.md` |
| 3. "gpt-6-luna stays in the dropdown" is only true with an OpenAI key | TAKEN | Said so | `DOCS/RPT-020-benchmark.md` |
| 4. "20 of 20 in the benchmark" has no supporting check | REJECTED | It is in the table of the same document (RPT-025: 10 of 10 invoice, 10 of 10 customers). The sentence now points there | `DOCS/RPT-020-benchmark.md` |
| 5. The WinForms model box accepts typed text | ACCEPTED-RISK | Already so; it allows a model that is not in the list. Without a key it gives a clear message | `AIReportDesignerForm` |
| 6. `SESSION_HANDOFF.md` describes the old default | TAKEN | Rewritten | `SESSION_HANDOFF.md` |

Fixed after the last review: wording in the documents. No code changed after the review.
