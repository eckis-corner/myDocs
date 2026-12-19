using Microsoft.EntityFrameworkCore;
using MyDocs.Server.Data;
using MyDocs.Shared.Documents;

namespace MyDocs.Server.Infrastructure.Search;

/// <summary>Hält den Suchtext, den internen Dateinamen (299) und den Steuer-Vorschlag (207) aktuell und berechnet beim Start fehlende Einträge nach (etwa nach einem Update).</summary>
internal static class SearchIndex
{
    public static void Update(DocObject item) => item.SearchText = SearchText.For(item);

    /// <param name="kinds">Dokumentarten (253), wenn schon geladen; sonst aus den Einstellungen.</param>
    /// <param name="rules">Posteingangsregeln (255), wenn schon geladen; sonst für Dokumente im Posteingang aus den Einstellungen.</param>
    public static async Task UpdateAsync(MyDocsDbContext db, Document document, CancellationToken ct, DocumentKindCatalog? kinds = null,
        IReadOnlyList<MyDocs.Shared.Admin.InboxRuleDto>? rules = null, Documents.FileNaming? naming = null)
    {
        await db.DocumentVersions.Where(v => v.DocumentId == document.Id).LoadAsync(ct);
        var versions = db.ChangeTracker.Entries<DocumentVersion>().Where(e => e.State != EntityState.Deleted && e.Entity.DocumentId == document.Id).Select(e => e.Entity).ToList();
        var names = versions.Select(v => v.OriginalName).OfType<string>().ToList();
        kinds ??= await Templates.DocumentSettingsStore.KindsAsync(db, ct);
        // Titel, Datum, Dokumentart und Versionen ändern sich immer zusammen mit dem Suchtext, also auch der Dateiname (299).
        naming ??= await Documents.FileNaming.LoadAsync(db, ct, kinds);
        await naming.ApplyAsync(db, document, versions, ct);

        document.SearchText = SearchText.For(document, names, kinds.CustomName(document.Kind));
        // Vorschlag „steuerlich relevant?“ (207) mit denselben Angaben und dem erkannten Text; im Posteingang geht eine
        // passende Regel mit Steuerkategorie vor (255).
        var today = DateOnly.FromDateTime((document.UpdatedAt > DateTimeOffset.UtcNow ? document.UpdatedAt : DateTimeOffset.UtcNow).UtcDateTime);
        if (document is { InInbox: true, IsDeleted: false })
        {
            rules ??= (await Inbox.InboxRules.LoadAsync(db, ct)).Rules;
        }

        Documents.TaxSuggestions.Update(document, names, today, rules is null ? null : Inbox.InboxRules.TaxRule(rules, document, names));
    }

    public static async Task BackfillAsync(IServiceProvider services, CancellationToken ct = default)
    {
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<MyDocsDbContext>();
        foreach (var item in await db.Objects.Where(o => o.SearchText == null).ToListAsync(ct))
        {
            Update(item);
        }

        var kinds = await Templates.DocumentSettingsStore.KindsAsync(db, ct);
        var rules = (await Inbox.InboxRules.LoadAsync(db, ct)).Rules;
        var naming = await Documents.FileNaming.LoadAsync(db, ct, kinds);
        foreach (var document in await db.Documents.Where(d => d.SearchText == null).ToListAsync(ct))
        {
            await UpdateAsync(db, document, ct, kinds, rules, naming);
        }

        await db.SaveChangesAsync(ct);
    }

    /// <summary>Nach einer Umbenennung (253): Suchtext aller Dokumente dieser Art neu, auch gelöschter (sie lassen sich wiederherstellen).</summary>
    public static async Task UpdateKindAsync(MyDocsDbContext db, string kind, DocumentKindCatalog kinds, CancellationToken ct)
    {
        var naming = await Documents.FileNaming.LoadAsync(db, ct, kinds);
        foreach (var document in await db.Documents.Where(d => d.Kind == kind).ToListAsync(ct))
        {
            await UpdateAsync(db, document, ct, kinds, naming: naming);
        }

        await db.SaveChangesAsync(ct);
    }
}
