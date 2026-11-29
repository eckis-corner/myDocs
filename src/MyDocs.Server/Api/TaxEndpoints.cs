using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using MyDocs.Server.Data;
using MyDocs.Server.Infrastructure.Objects;
using MyDocs.Server.Infrastructure.Processing;
using MyDocs.Shared.Documents;
using MyCommon.Catalog;

namespace MyDocs.Server.Api;

/// <summary>
/// Seite „Steuern“ (180): alle steuerlich relevanten Dokumente eines Jahres aus allen Bereichen. Steuerlich relevant
/// ist ein Dokument mit eigenem Steuerjahr, oder ohne eigenes, wenn es an einer Rechnung oder Arztrechnung hängt, die für
/// das Jahr als steuerlich relevant markiert ist, oder am Eintrag „Steuerjahr“ selbst. Die Rechte stecken in der Abfrage.
/// </summary>
internal static class TaxEndpoints
{
    /// <summary>Typen, deren Einträge selbst ein Steuerjahr tragen.</summary>
    private static readonly string[] EntryTypes = ["invoice", "medicalBill", "taxYear"];

    public static IEndpointRouteBuilder MapTaxEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/taxes", OverviewAsync).RequireAuthorization();
        return app;
    }

    private static async Task<IResult> OverviewAsync(int? year, ClaimsPrincipal principal, ObjectAccess access, MyDocsDbContext db, CancellationToken ct)
    {
        var caller = await access.CallerAsync(principal, ct);
        var today = access.Today;
        var visibleIds = access.Visible(caller).Select(o => o.Id);
        // Über einen sichtbaren Eintrag oder im eigenen Posteingang (142), wie in der Suche.
        var person = caller.PersonId;
        var member = caller.IsMember;
        var visibleDocuments = db.Documents.Where(d => !d.IsDeleted
            && (db.DocumentObjects.Any(l => l.DocumentId == d.Id && visibleIds.Contains(l.ObjectId))
                || (d.InInbox && member && (d.InboxPersonId == null || (person != null && d.InboxPersonId == person)))));

        var entries = (await access.Visible(caller).Where(o => EntryTypes.Contains(o.TypeKey)).ToListAsync(ct))
            .Select(o => (Entry: o, Year: YearOf(o))).Where(e => e.Year is not null).ToList();
        var ownYears = await visibleDocuments.Where(d => d.TaxYear != null).Select(d => d.TaxYear!.Value).Distinct().ToListAsync(ct);
        var years = ownYears.Concat(entries.Select(e => e.Year!.Value)).Append(today.Year).Append(today.Year - 1)
            .Distinct().OrderDescending().ToList();
        var selected = year ?? today.Year - 1;
        if (!years.Contains(selected))
        {
            years = [.. years.Append(selected).OrderDescending()];
        }

        var yearEntries = entries.Where(e => e.Year == selected).Select(e => e.Entry).ToList();
        var entryIds = yearEntries.Select(e => e.Id).ToList();
        var own = await visibleDocuments.Where(d => d.TaxYear == selected).ToListAsync(ct);
        var viaLinks = await (from l in db.DocumentObjects
                              join d in db.Documents on l.DocumentId equals d.Id
                              where entryIds.Contains(l.ObjectId) && !d.IsDeleted && d.TaxYear == null
                              select new { l.ObjectId, Document = d }).ToListAsync(ct);

        var documentIds = own.Select(d => d.Id).Concat(viaLinks.Select(v => v.Document.Id)).Distinct().ToList();
        var linked = (await (from l in db.DocumentObjects
                             join o in db.Objects on l.ObjectId equals o.Id
                             where documentIds.Contains(l.DocumentId) && visibleIds.Contains(o.Id)
                             select new { l.DocumentId, o.Id, o.Title, o.TypeKey }).ToListAsync(ct))
            .GroupBy(x => x.DocumentId).ToDictionary(g => g.Key, g => g.OrderBy(x => x.Title, StringComparer.CurrentCultureIgnoreCase).First());
        var versions = (await db.DocumentVersions.Where(v => documentIds.Contains(v.DocumentId))
                .Select(v => new { v.DocumentId, v.Number, v.FileName, v.ContentType, v.BlobHash }).ToListAsync(ct))
            .GroupBy(v => v.DocumentId).ToDictionary(g => g.Key, g => g.MaxBy(v => v.Number)!);
        var hashes = versions.Values.Select(v => v.BlobHash).ToList();
        var pdfs = (await db.BlobDerivatives.Where(d => hashes.Contains(d.SourceHash) && d.Kind == DerivativeKinds.Pdf).Select(d => d.SourceHash).ToListAsync(ct)).ToHashSet();

        TaxDocumentDto Row(Document document, string category, bool viaEntry, Guid? entryId)
        {
            var version = versions[document.Id];
            var link = entryId is { } id && yearEntries.FirstOrDefault(e => e.Id == id) is { } entry
                ? new { DocumentId = document.Id, entry.Id, entry.Title, entry.TypeKey }
                : linked.GetValueOrDefault(document.Id);
            var preview = pdfs.Contains(version.BlobHash) ? "application/pdf" : Previews.InlineTypes.Contains(version.ContentType) ? version.ContentType : null;
            return new TaxDocumentDto(document.Id, document.Title, document.Kind, document.DocumentDate, category, link?.Id, link?.Title, link?.TypeKey,
                version.FileName, version.ContentType, preview, viaEntry);
        }

        var rows = own.Where(d => versions.ContainsKey(d.Id)).Select(d => Row(d, d.TaxCategory ?? TaxCategories.Other, false, null))
            .Concat(viaLinks.Where(v => versions.ContainsKey(v.Document.Id)).DistinctBy(v => v.Document.Id).Select(v =>
                Row(v.Document, TaxCategories.ForEntry(yearEntries.First(e => e.Id == v.ObjectId).TypeKey, yearEntries.First(e => e.Id == v.ObjectId).Fields), true, v.ObjectId)))
            .OrderBy(r => TaxCategories.All.ToList().IndexOf(r.Category)).ThenBy(r => r.DocumentDate ?? DateOnly.MaxValue).ThenBy(r => r.Title, StringComparer.CurrentCultureIgnoreCase)
            .ToList();
        var entryRows = yearEntries
            .Select(e => new TaxEntryDto(e.Id, e.Title, e.TypeKey, TaxCategories.ForEntry(e.TypeKey, e.Fields), Amount(e)))
            .OrderBy(e => TaxCategories.All.ToList().IndexOf(e.Category)).ThenBy(e => e.Title, StringComparer.CurrentCultureIgnoreCase).ToList();

        if (caller.AdminView)
        {
            var touched = rows.Where(r => r.ObjectId is not null).Select(r => r.ObjectId!.Value).Concat(entryIds).Distinct().ToList();
            await access.RecordForeignAccessAsync(caller, await db.Objects.Where(o => touched.Contains(o.Id)).ToListAsync(ct), "taxes", ct);
        }

        return TypedResults.Ok(new TaxOverviewDto(selected, years, rows, entryRows));
    }

    /// <summary>Steuerjahr eines Eintrags: das Jahr eines Eintrags „Steuerjahr“, sonst das Steuerjahr, wenn er steuerlich relevant ist.</summary>
    internal static int? YearOf(DocObject item) => item.TypeKey == "taxYear"
        ? TaxYears.Parse(item.Fields.GetValueOrDefault("year"))
        : item.Fields.GetValueOrDefault("taxRelevant") == "true" ? TaxYears.Parse(item.Fields.GetValueOrDefault("taxYear")) : null;

    private static decimal? Amount(DocObject item) =>
        FieldValues.TryNumber(item.Fields.GetValueOrDefault(item.TypeKey == "taxYear" ? "taxResult" : "amount"), out var amount) ? amount : null;
}
