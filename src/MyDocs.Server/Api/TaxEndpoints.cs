using System.Globalization;
using System.IO.Compression;
using System.Resources;
using System.Security.Claims;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Net.Http.Headers;
using MyCommon.Catalog;
using MyDocs.Server.Data;
using MyDocs.Server.Infrastructure.Audit;
using MyDocs.Server.Infrastructure.Documents;
using MyDocs.Server.Infrastructure.Files;
using MyDocs.Server.Infrastructure.Objects;
using MyDocs.Server.Infrastructure.Processing;
using MyDocs.Server.Infrastructure.Templates;
using MyDocs.Shared.Audit;
using MyDocs.Shared.Documents;

namespace MyDocs.Server.Api;

/// <summary>
/// Seite „Steuern“ (180, 181): alle steuerlich relevanten Dokumente eines Jahres aus allen Bereichen. Steuerlich relevant
/// ist ein Dokument mit eigenem Steuerjahr, oder ohne eigenes, wenn es an einer Rechnung oder Arztrechnung hängt, die für
/// das Jahr als steuerlich relevant markiert ist, oder am Eintrag „Steuerjahr“ selbst. Dazu die Vorschläge des Jahres
/// (207) und der ZIP-Export für die Steuerberatung (208). Die Rechte stecken in der Abfrage.
/// </summary>
internal static class TaxEndpoints
{
    /// <summary>Typen, deren Einträge selbst ein Steuerjahr tragen.</summary>
    internal static readonly string[] EntryTypes = ["invoice", "medicalBill", "taxYear"];

    private static readonly ResourceManager Texts = new(typeof(MyDocs.UI.Resources.SharedResource));

    public static IEndpointRouteBuilder MapTaxEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/taxes", OverviewAsync).RequireAuthorization();
        app.MapGet("/api/taxes/{year:int}/export", ExportAsync).RequireAuthorization();
        return app;
    }

    /// <summary>Datei der aktuellen Version eines Dokuments auf der Seite.</summary>
    private sealed record FileInfo(string BlobHash, long Size, int Number, string DownloadName);

    private sealed record Collected(TaxOverviewDto Overview, Dictionary<Guid, FileInfo> Files);

    private static async Task<IResult> OverviewAsync(int? year, ClaimsPrincipal principal, ObjectAccess access, MyDocsDbContext db, CancellationToken ct)
    {
        var caller = await access.CallerAsync(principal, ct);
        var collected = await CollectAsync(year, caller, access, db, ct);
        if (caller.AdminView)
        {
            await RecordAsync(caller, collected.Overview, access, db, "taxes", ct);
        }

        return TypedResults.Ok(collected.Overview);
    }

    /// <summary>
    /// ZIP mit allen Dokumenten des Jahres (208): je Kategorie ein Ordner, die Dateien mit dem Namen beim Herunterladen (299), dazu eine
    /// Übersicht als CSV mit den Einträgen und ihren Beträgen. Vorschläge gehören nicht dazu. Jedes Dokument steht wie ein
    /// Download im Protokoll. Die Dateien gehen entschlüsselt direkt in die Antwort, nie auf die Platte.
    /// </summary>
    private static async Task<IResult> ExportAsync(int year, string? lang, ClaimsPrincipal principal, ObjectAccess access, MyDocsDbContext db,
        BlobStore blobs, AuditLog audit, HttpResponse response, CancellationToken ct)
    {
        var caller = await access.CallerAsync(principal, ct);
        if (!TaxYears.IsValid(year, access.Today))
        {
            return ApiProblems.Of(DocumentErrors.InvalidTaxYear);
        }

        var collected = await CollectAsync(year, caller, access, db, ct);
        var overview = collected.Overview;
        await RecordAsync(caller, overview, access, db, "tax-export", ct);
        foreach (var document in overview.Documents)
        {
            var file = collected.Files[document.Id];
            audit.Add(AuditActions.DocumentDownloaded, caller.UserId, await DocumentEndpoints.OwnerAsync(db, document.Id, ct), documentId: document.Id,
                title: document.Title, details: $"{file.Number}: {document.FileName} (Steuer-Export {year.ToString(CultureInfo.InvariantCulture)})");
        }

        await db.SaveChangesAsync(ct);

        var culture = lang is "en" ? CultureInfo.GetCultureInfo("en") : CultureInfo.GetCultureInfo("de");
        var kinds = await DocumentSettingsStore.KindsAsync(db, ct);
        var name = $"{Text("TaxesTitle", culture)} {year.ToString(CultureInfo.InvariantCulture)}";
        var disposition = new ContentDispositionHeaderValue("attachment");
        disposition.SetHttpFileName($"{name}.zip");
        response.Headers.ContentDisposition = disposition.ToString();
        response.Headers.CacheControl = "private, no-store";
        return TypedResults.Stream(output => WriteZipAsync(output, overview, collected.Files, blobs, culture, kinds, response.HttpContext.RequestAborted), "application/zip");
    }

    private static async Task WriteZipAsync(Stream output, TaxOverviewDto overview, Dictionary<Guid, FileInfo> files, BlobStore blobs, CultureInfo culture,
        DocumentKindCatalog kinds, CancellationToken ct)
    {
        // ZipArchive schreibt Kopfzeilen teils synchron; Kestrel erlaubt das nicht. Der Puffer sammelt sie im Speicher.
        await using var buffered = new AsyncOnlyStream(output);
        await WriteEntriesAsync(buffered, overview, files, blobs, culture, kinds, ct);
        await buffered.FlushAsync(ct);
    }

    private static async Task WriteEntriesAsync(Stream output, TaxOverviewDto overview, Dictionary<Guid, FileInfo> files, BlobStore blobs, CultureInfo culture,
        DocumentKindCatalog kinds, CancellationToken ct)
    {
        await using var zip = await ZipArchive.CreateAsync(output, ZipArchiveMode.Create, leaveOpen: true, entryNameEncoding: Encoding.UTF8, ct);
        var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var rows = new List<string> { Csv(Text("TaxExportColumns", culture).Split('|')) };
        foreach (var document in overview.Documents)
        {
            var folder = Folder(document.Category, culture);
            var path = Unique($"{folder}/{files[document.Id].DownloadName}", used);
            var entry = zip.CreateEntry(path, CompressionLevel.Optimal);
            await using (var stream = await entry.OpenAsync(ct))
            {
                await blobs.CopyToAsync(files[document.Id].BlobHash, stream, ct);
            }

            rows.Add(Csv([Text($"TaxCategory_{document.Category}", culture), document.Title, document.DocumentDate?.ToString("d", culture) ?? string.Empty,
                document.Kind is { } kind ? kinds.CustomName(kind) ?? Text($"DocumentKind_{kind}", culture) : string.Empty, document.ObjectTitle ?? string.Empty, path, string.Empty]));
        }

        foreach (var item in overview.Entries)
        {
            rows.Add(Csv([Text($"TaxCategory_{item.Category}", culture), item.Title, string.Empty, CatalogTexts.Find($"Type_{item.TypeKey}", culture) ?? item.TypeKey,
                item.Title, string.Empty, item.Amount?.ToString("N2", culture) ?? string.Empty]));
        }

        // Mit BOM, damit Excel Umlaute richtig liest; Semikolon wie in deutschen Tabellen üblich.
        var index = zip.CreateEntry(Clean(Text("TaxExportIndex", culture)) + ".csv", CompressionLevel.Optimal);
        await using var indexStream = await index.OpenAsync(ct);
        await using var writer = new StreamWriter(indexStream, new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
        foreach (var row in rows)
        {
            await writer.WriteLineAsync(row.AsMemory(), ct);
        }
    }

    /// <summary>Ordner mit Nummer, damit die Reihenfolge der Kategorien im ZIP stimmt: „02 Arbeit &amp; Beruf“.</summary>
    private static string Folder(string category, CultureInfo culture) =>
        $"{(TaxCategories.All.ToList().IndexOf(category) + 1).ToString("00", CultureInfo.InvariantCulture)} {Clean(Text($"TaxCategory_{category}", culture))}";

    private static string Text(string key, CultureInfo culture) => Texts.GetString(key, culture) ?? key;

    /// <summary>Ohne Zeichen, die Windows, macOS oder ZIP-Programme in Namen nicht mögen, höchstens 120 Zeichen.</summary>
    private static string Clean(string name)
    {
        var invalid = new HashSet<char>(Path.GetInvalidFileNameChars().Concat(['/', '\\', ':', '*', '?', '"', '<', '>', '|']));
        var clean = new string([.. name.Select(c => invalid.Contains(c) || char.IsControl(c) ? '_' : c)]).Trim().TrimEnd('.');
        return clean.Length == 0 ? "_" : clean[..Math.Min(clean.Length, 120)];
    }

    private static string Unique(string path, HashSet<string> used)
    {
        var candidate = path;
        for (var n = 2; !used.Add(candidate); n++)
        {
            candidate = $"{Path.ChangeExtension(path, null)} ({n.ToString(CultureInfo.InvariantCulture)}){Path.GetExtension(path)}";
        }

        return candidate;
    }

    private static string Csv(IEnumerable<string> values) =>
        string.Join(';', values.Select(v => v.Contains(';') || v.Contains('"') || v.Contains('\n') ? $"\"{v.Replace("\"", "\"\"", StringComparison.Ordinal)}\"" : v));

    private static async Task RecordAsync(Caller caller, TaxOverviewDto overview, ObjectAccess access, MyDocsDbContext db, string context, CancellationToken ct)
    {
        var touched = overview.Documents.Concat(overview.Suggestions).Where(r => r.ObjectId is not null).Select(r => r.ObjectId!.Value)
            .Concat(overview.Entries.Select(e => e.Id)).Distinct().ToList();
        await access.RecordForeignAccessAsync(caller, await db.Objects.Where(o => touched.Contains(o.Id)).ToListAsync(ct), context, ct);
    }

    private static async Task<Collected> CollectAsync(int? year, Caller caller, ObjectAccess access, MyDocsDbContext db, CancellationToken ct)
    {
        var today = access.Today;
        var visibleIds = access.Visible(caller).Select(o => o.Id);
        // Über einen sichtbaren Eintrag oder im eigenen Posteingang (142), wie in der Suche.
        var person = caller.PersonId;
        var member = caller.IsMember;
        var visibleDocuments = db.Documents.Where(d => !d.IsDeleted
            && (db.DocumentObjects.Any(l => l.DocumentId == d.Id && visibleIds.Contains(l.ObjectId))
                || (d.InInbox && member && (d.InboxPersonId == null || (person != null && d.InboxPersonId == person)))));
        var suggested = visibleDocuments.Where(d => d.TaxYear == null && !d.TaxSuggestionDismissed && d.SuggestedTaxYear != null && d.SuggestedTaxCategory != null);

        var entries = (await access.Visible(caller).Where(o => EntryTypes.Contains(o.TypeKey)).ToListAsync(ct))
            .Select(o => (Entry: o, Year: YearOf(o))).Where(e => e.Year is not null).ToList();
        var ownYears = await visibleDocuments.Where(d => d.TaxYear != null).Select(d => d.TaxYear!.Value).Distinct().ToListAsync(ct);
        var suggestedYears = await suggested.Select(d => d.SuggestedTaxYear!.Value).Distinct().ToListAsync(ct);
        var selected = year ?? today.Year - 1;
        var years = ownYears.Concat(suggestedYears).Concat(entries.Select(e => e.Year!.Value)).Append(today.Year).Append(today.Year - 1).Append(selected)
            .Distinct().OrderDescending().ToList();

        var yearEntries = entries.Where(e => e.Year == selected).Select(e => e.Entry).ToList();
        var entryIds = yearEntries.Select(e => e.Id).ToList();
        var own = await visibleDocuments.Where(d => d.TaxYear == selected).ToListAsync(ct);
        var viaLinks = await (from l in db.DocumentObjects
                              join d in db.Documents on l.DocumentId equals d.Id
                              where entryIds.Contains(l.ObjectId) && !d.IsDeleted && d.TaxYear == null
                              select new { l.ObjectId, Document = d }).ToListAsync(ct);
        var viaIds = viaLinks.Select(v => v.Document.Id).ToHashSet();
        // Vorschläge nur für Dokumente, die nicht schon über einen Eintrag dazugehören.
        var proposals = (await suggested.Where(d => d.SuggestedTaxYear == selected).ToListAsync(ct)).Where(d => !viaIds.Contains(d.Id)).ToList();

        var documentIds = own.Select(d => d.Id).Concat(viaIds).Concat(proposals.Select(d => d.Id)).Distinct().ToList();
        var linked = (await (from l in db.DocumentObjects
                             join o in db.Objects on l.ObjectId equals o.Id
                             where documentIds.Contains(l.DocumentId) && visibleIds.Contains(o.Id)
                             select new { l.DocumentId, o.Id, o.Title, o.TypeKey }).ToListAsync(ct))
            .GroupBy(x => x.DocumentId).ToDictionary(g => g.Key, g => g.OrderBy(x => x.Title, StringComparer.CurrentCultureIgnoreCase).First());
        var versions = (await db.DocumentVersions.Where(v => documentIds.Contains(v.DocumentId))
                .AsNoTracking().ToListAsync(ct))
            .GroupBy(v => v.DocumentId).ToDictionary(g => g.Key, g => g.MaxBy(v => v.Number)!);
        var hashes = versions.Values.Select(v => v.BlobHash).ToList();
        var pdfs = (await db.BlobDerivatives.Where(d => hashes.Contains(d.SourceHash) && d.Kind == DerivativeKinds.Pdf).Select(d => d.SourceHash).ToListAsync(ct)).ToHashSet();

        var naming = await FileNaming.LoadAsync(db, ct);
        var names = new Dictionary<Guid, string>();
        TaxDocumentDto Row(Document document, string category, bool viaEntry, Guid? entryId)
        {
            var version = versions[document.Id];
            var link = entryId is { } id && yearEntries.FirstOrDefault(e => e.Id == id) is { } entry
                ? new { DocumentId = document.Id, entry.Id, entry.Title, entry.TypeKey }
                : linked.GetValueOrDefault(document.Id);
            var preview = pdfs.Contains(version.BlobHash) ? "application/pdf" : Previews.InlineTypes.Contains(version.ContentType) ? version.ContentType : null;
            names[document.Id] = naming.Download(document, version, version.Number, link is null ? null : new FileNaming.Entry(link.Id, link.Title, link.TypeKey));
            return new TaxDocumentDto(document.Id, document.Title, document.Kind, document.DocumentDate, category, link?.Id, link?.Title, link?.TypeKey,
                version.FileName, version.ContentType, preview, viaEntry)
            { Number = DocumentNumbers.Format(document.Number), Status = ReleaseRules.StateOf(version.FileName, version.IsDraft) };
        }

        var order = TaxCategories.All.ToList();
        var rows = own.Where(d => versions.ContainsKey(d.Id)).Select(d => Row(d, d.TaxCategory ?? TaxCategories.Other, false, null))
            .Concat(viaLinks.Where(v => versions.ContainsKey(v.Document.Id)).DistinctBy(v => v.Document.Id).Select(v =>
            {
                var entry = yearEntries.First(e => e.Id == v.ObjectId);
                return Row(v.Document, TaxCategories.ForEntry(entry.TypeKey, entry.Fields), true, v.ObjectId);
            }))
            .OrderBy(r => order.IndexOf(r.Category)).ThenBy(r => r.DocumentDate ?? DateOnly.MaxValue).ThenBy(r => r.Title, StringComparer.CurrentCultureIgnoreCase)
            .ToList();
        var suggestions = new List<TaxDocumentDto>();
        foreach (var document in proposals.Where(d => versions.ContainsKey(d.Id)))
        {
            suggestions.Add(Row(document, document.SuggestedTaxCategory!, false, null) with
            {
                Hint = document.SuggestedTaxHint,
                HintByRule = document.SuggestedTaxByRule,
                CanEdit = await DocumentEndpoints.CanEditAsync(document.Id, caller, access, db, ct),
            });
        }

        var entryRows = yearEntries
            .Select(e => new TaxEntryDto(e.Id, e.Title, e.TypeKey, TaxCategories.ForEntry(e.TypeKey, e.Fields), Amount(e)))
            .OrderBy(e => order.IndexOf(e.Category)).ThenBy(e => e.Title, StringComparer.CurrentCultureIgnoreCase).ToList();
        var files = versions.ToDictionary(v => v.Key, v => new FileInfo(v.Value.BlobHash, v.Value.Size, v.Value.Number, names.GetValueOrDefault(v.Key, v.Value.FileName)));
        var overview = new TaxOverviewDto(selected, years, rows, entryRows)
        {
            Suggestions = [.. suggestions.OrderBy(r => order.IndexOf(r.Category)).ThenBy(r => r.Title, StringComparer.CurrentCultureIgnoreCase)],
        };
        return new Collected(overview, files);
    }

    /// <summary>Steuerjahr eines Eintrags: das Jahr eines Eintrags „Steuerjahr“, sonst das Steuerjahr, wenn er steuerlich relevant ist.</summary>
    internal static int? YearOf(DocObject item) => item.TypeKey == "taxYear"
        ? TaxYears.Parse(item.Fields.GetValueOrDefault("year"))
        : item.Fields.GetValueOrDefault("taxRelevant") == "true" ? TaxYears.Parse(item.Fields.GetValueOrDefault("taxYear")) : null;

    private static decimal? Amount(DocObject item) =>
        FieldValues.TryNumber(item.Fields.GetValueOrDefault(item.TypeKey == "taxYear" ? "taxResult" : "amount"), out var amount) ? amount : null;

    /// <summary>
    /// Leitet in eine Antwort weiter, die nur asynchrones Schreiben erlaubt: Synchrones Schreiben landet im Speicher und
    /// geht beim nächsten asynchronen Aufruf mit hinaus.
    /// </summary>
    private sealed class AsyncOnlyStream(Stream inner) : Stream
    {
        private readonly MemoryStream _pending = new();
        private long _position;

        public override bool CanRead => false;

        public override bool CanSeek => false;

        public override bool CanWrite => true;

        public override long Length => throw new NotSupportedException();

        public override long Position { get => _position; set => throw new NotSupportedException(); }

        public override void Write(byte[] buffer, int offset, int count) => Write(buffer.AsSpan(offset, count));

        public override void Write(ReadOnlySpan<byte> buffer)
        {
            _pending.Write(buffer);
            _position += buffer.Length;
        }

        public override Task WriteAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) =>
            WriteAsync(buffer.AsMemory(offset, count), cancellationToken).AsTask();

        public override async ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default)
        {
            await DrainAsync(cancellationToken);
            await inner.WriteAsync(buffer, cancellationToken);
            _position += buffer.Length;
        }

        public override void Flush()
        {
            // Bleibt im Speicher bis zum nächsten asynchronen Aufruf.
        }

        public override async Task FlushAsync(CancellationToken cancellationToken)
        {
            await DrainAsync(cancellationToken);
            await inner.FlushAsync(cancellationToken);
        }

        public override async ValueTask DisposeAsync()
        {
            await DrainAsync(CancellationToken.None);
            await _pending.DisposeAsync();
            await base.DisposeAsync();
        }

        private async Task DrainAsync(CancellationToken ct)
        {
            if (_pending.Length > 0)
            {
                await inner.WriteAsync(_pending.GetBuffer().AsMemory(0, (int)_pending.Length), ct);
                _pending.SetLength(0);
            }
        }

        public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();

        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

        public override void SetLength(long value) => throw new NotSupportedException();
    }
}
