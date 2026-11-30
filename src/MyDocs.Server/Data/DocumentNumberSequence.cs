using Microsoft.EntityFrameworkCore;

namespace MyDocs.Server.Data;

/// <summary>Dokumentnummer (234) im Voraus, wenn sie schon in die Datei muss; sonst vergibt sie die Datenbank beim Einfügen.</summary>
internal static class DocumentNumberSequence
{
    public static Task<long> NextAsync(MyDocsDbContext db, CancellationToken ct) =>
        db.Database.SqlQueryRaw<long>("SELECT nextval('document_numbers') AS \"Value\"").SingleAsync(ct);
}
