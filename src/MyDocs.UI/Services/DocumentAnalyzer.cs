using Microsoft.Extensions.Localization;
using MyDocs.ApiClient;
using MyDocs.Shared.Documents;
using MyDocs.UI.Resources;

namespace MyDocs.UI.Services;

/// <summary>„Erneut analysieren“ (258) für ein oder mehrere Dokumente; die Meldung nennt, was daraus wurde.</summary>
public sealed class DocumentAnalyzer(DocumentClient documents, BulkRunner runner, IStringLocalizer<SharedResource> texts)
{
    private static readonly string[] Order =
        [DocumentAnalysisOutcomes.Assigned, DocumentAnalysisOutcomes.Changed, DocumentAnalysisOutcomes.Waiting, DocumentAnalysisOutcomes.Unchanged];

    public Task RunAsync(IEnumerable<Guid> ids)
    {
        var outcomes = new List<string>();
        return runner.RunAsync(ids, async id => outcomes.Add((await documents.AnalyzeAsync(id)).Outcome), "DocumentError",
            () => string.Join(" · ", Order.Select(o => (Outcome: o, Count: outcomes.Count(x => x == o))).Where(o => o.Count > 0)
                .Select(o => texts[$"DocumentAnalysis_{o.Outcome}", o.Count].Value)));
    }
}
