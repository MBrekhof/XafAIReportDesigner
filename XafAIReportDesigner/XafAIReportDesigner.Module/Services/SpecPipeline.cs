#nullable enable
using DevExpress.DataAccess.ConnectionParameters;
using DevExpress.DataAccess.Sql;
using DevExpress.XtraReports.UI;
using Microsoft.Extensions.AI;

namespace XafAIReportDesigner.Module.Services
{
    /// <param name="Omitted">What the model says it could not build of the request: show it, the report looks complete without it.</param>
    public record SpecPipelineResult(XtraReport? Report, string? SpecJson, IReadOnlyList<string>? Issues, IReadOnlyList<string>? Omitted = null);

    /// <summary>
    /// Host-agnostic own-pipeline loop shared by the WinForms and Web designers:
    /// up to 3 LLM rolls, translate + validate each, keep the best, embed the
    /// winning spec in the report.
    /// </summary>
    public static class SpecPipeline
    {
        public static async Task<SpecPipelineResult> RollBestAsync(
            IChatClient chatClient, SchemaInfo schema, string systemPrompt, string userPrompt,
            string promptToEmbed, string connectionName, DataConnectionParametersBase connectionParameters,
            Action<string>? setStatus = null, CancellationToken cancellationToken = default)
        {
            XtraReport? best = null;
            ReportSpec? bestSpec = null;
            IReadOnlyList<string>? bestIssues = null;
            string? feedback = null; // what was wrong with the last roll, for the next one
            Exception? lastError = null;
            for (int attempt = 1; attempt <= 3; attempt++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                // One bad roll (provider hiccup, translator throwing on an odd spec) must not
                // discard a good roll already in hand — it counts as a failed attempt (RPT-013).
                XtraReport? report = null;
                try
                {
                    setStatus?.Invoke($"Attempt {attempt}: requesting report spec…");
                    var response = await chatClient.GetResponseAsync(new List<ChatMessage>
                    {
                        new(ChatRole.System, systemPrompt),
                        new(ChatRole.User, userPrompt + feedback),
                    }, cancellationToken: cancellationToken);
                    cancellationToken.ThrowIfCancellationRequested();
                    var spec = ReportSpecTranslator.ParseSpec(response.Text);
                    if (spec == null)
                    {
                        feedback = "\n\nYour previous response was not valid JSON for the required shape. Output ONLY the JSON object.";
                        continue;
                    }

                    setStatus?.Invoke($"Attempt {attempt}: translating spec…");
                    // Off the UI thread: a cross tab counts its columns in the database.
                    report = await Task.Run(() => ReportSpecTranslator.BuildReport(spec, schema, connectionName, connectionParameters), cancellationToken);
                    var issues = SchemaSqlDataSourceFactory.ValidateBindings(report, schema);
                    feedback = "\n\nYour previous spec for this request had these problems, avoid them:\n- " + string.Join("\n- ", issues);
                    if (bestIssues == null || issues.Count < bestIssues.Count)
                    {
                        best?.Dispose();
                        best = report;
                        bestSpec = spec;
                        bestIssues = issues;
                    }
                    else
                    {
                        report.Dispose();
                    }
                    report = null; // owned by best, or already disposed
                    if (bestIssues.Count == 0) break;
                }
                catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                {
                    report?.Dispose();
                    best?.Dispose();
                    throw;
                }
                catch (Exception ex)
                {
                    report?.Dispose();
                    lastError = ex;
                    if (ex is InvalidOperationException) // the translator refused the spec
                        feedback = "\n\nYour previous spec for this request was refused, avoid this: " + ex.Message;
                    setStatus?.Invoke($"Attempt {attempt} failed: {ex.Message}");
                }
            }

            cancellationToken.ThrowIfCancellationRequested();

            if (best == null || bestSpec == null)
            {
                if (lastError != null) throw new InvalidOperationException(
                    $"All attempts failed; last error: {lastError.Message}", lastError);
                return new SpecPipelineResult(null, null, bestIssues);
            }

            var specJson = System.Text.Json.JsonSerializer.Serialize(bestSpec);
            ReportSpecTranslator.AttachSpec(best, specJson, promptToEmbed);

            // The designers check bindings against the result schema in the layout. Without it every
            // correct binding shows as an error, which "Fix Issues with AI" then works on (RPT-021).
            // The report prints without it, so a database that is down does not fail the generation.
            try { await Task.Run(((SqlDataSource)best.DataSource).RebuildResultSchema, cancellationToken); }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { best.Dispose(); throw; }
            catch (Exception ex) { setStatus?.Invoke($"Reading the result schema failed: {ex.Message}"); }
            return new SpecPipelineResult(best, specJson, bestIssues, bestSpec.Omitted);
        }
    }
}
