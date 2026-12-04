using Microsoft.EntityFrameworkCore;
using MyCommon.Catalog;
using MyDocs.Server.Data;
using MyDocs.Shared.Objects;

namespace MyDocs.Server.Infrastructure.Objects;

/// <summary>
/// Stellt Kündigungsfristen im Freitext beim Start auf die Auswahlliste um (261), auch nach dem Einspielen einer alten
/// Sicherung. Was die Liste nicht abbildet, kommt in die Notizen; die Historie zeigt den alten Text.
/// </summary>
internal static class NoticeUpgrade
{
    public static async Task RunAsync(IServiceProvider services, CancellationToken ct = default)
    {
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<MyDocsDbContext>();
        var now = scope.ServiceProvider.GetRequiredService<TimeProvider>().GetUtcNow();
        foreach (var item in await db.Objects.Where(o => o.TypeKey == "contract" || o.TypeKey == "insurance").ToListAsync(ct))
        {
            var data = new ObjectData { Fields = new(item.Fields) };
            var old = data.Get(Periods.NoticeField);
            var text = Periods.UpgradeNotice(data);
            if (data.Get(Periods.NoticeField) == old)
            {
                continue;
            }

            item.Fields = data.Fields;
            if (text is not null)
            {
                item.Notes = string.IsNullOrWhiteSpace(item.Notes) ? $"Kündigungsfrist: {text}" : $"{item.Notes}\nKündigungsfrist: {text}";
            }

            db.ObjectHistory.Add(new ObjectHistoryEntry
            {
                ObjectId = item.Id, At = now, ActorId = Guid.Empty, Field = $"field:{Periods.NoticeField}", OldValue = old,
                NewValue = item.Fields.GetValueOrDefault(Periods.NoticeField),
            });
            Search.SearchIndex.Update(item);
        }

        await db.SaveChangesAsync(ct);
    }
}
