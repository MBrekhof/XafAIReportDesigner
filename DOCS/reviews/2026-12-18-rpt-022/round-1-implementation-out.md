**Finding**

- **BLOCKING — [ReportSpecTranslator.cs](/C:/Projects/XafAIReportDesigner/XafAIReportDesigner/XafAIReportDesigner.Module/Services/ReportSpecTranslator.cs:118) — VERIFIED.** Change a generated parameter’s `Type` or lookup `ValueMember` in the designer, then use Modify via AI. `LayoutFingerprint` includes only the parameter’s `Name` and `Description`, so it reports no manual edit; Modify rebuilds the report and discards the parameter change. Include the parameter’s type and lookup settings, plus the choice query definition, in the fingerprint. The Modify paths consult `HasManualEdits` in both hosts.

**Answers and assumptions**

- **Q1:** No earlier findings to revisit.
- **Q2:** I found no likely valid spec that silently selects the wrong rows. Invalid related-view filter paths are reported; an invalid parameter column fails the build roll. The parameter-path check could silently use a same-named master column if one exists, but I found no such collision in the shipped schema.
- **Q3:** I found no missing view or relation used by the generated report: `Use` tracks expression paths, levels add their views, and parent-row paths retain all views. The checks cover pruning and the parent-row case. They don’t verify adding a new relation-dependent expression later in the designer.
- **Q4:** No. The filter is parsed as DevExpress Criteria Language and assigned to `SelectQuery.FilterString`; the criteria syntax is not raw SQL. [Criteria Language Syntax](https://docs.devexpress.com/CoreLibraries/4928) and [SelectQuery.FilterString](https://docs.devexpress.com/CoreLibraries/DevExpress.DataAccess.Sql.SelectQuery.FilterString).
- **Q5:** I found no demonstrated false positive: the save/load fingerprint check passes. A save through the actual web designer is not specifically verified by that check.
- **Q6:** I found no text that is wrong after this change.
- **Q7:** Assumptions and checks:
  - Filter and parameter criteria select the intended rows, including after layout save/load: `poc/nesting-check.cs` verifies the described filter forms and one filter/parameter case against PostgreSQL.
  - The parameter’s query binding and choice list work in the host: the supplied web-app run verifies one generated report; DevExpress docs corroborate query-parameter binding.
  - Pruning retains every view needed by generated expressions: `poc/translator-check.cs` section 9 checks a representative dependency set and the parent-row fallback; this is not exhaustive.
  - An untouched actual web-designer save preserves the fingerprint: **no direct check identified**.

BLOCKING: 1, SHOULD-FIX: 0, ACCEPTED-RISK: 0
exit code 0, 2.9 minutes, events C:\Users\marti\AppData\Local\Temp\codex-runs\round-1-implementation-out-20261218-234822.jsonl
