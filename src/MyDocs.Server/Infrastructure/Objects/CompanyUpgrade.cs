using Microsoft.EntityFrameworkCore;
using MyCommon.Catalog;
using MyDocs.Server.Data;
using MyDocs.Shared.Objects;

namespace MyDocs.Server.Infrastructure.Objects;

/// <summary>
/// Legt beim ersten Start mit Firmen (284) aus den Namen in Firmenfeldern Firmen an und verknüpft sie: Versicherer, Bank,
/// Anbieter, Kartenherausgeber, die Firma beim Kontakt; beim Kredit nur, wenn ich ihn schulde. Gleiche Namen ohne Rücksicht
/// auf Groß-/Kleinschreibung werden eine Firma. Läuft einmal (Merker in den Systemeinstellungen), damit später bewusst
/// freier Text frei bleibt; eine eingespielte alte Sicherung bringt den Merker nicht mit und wird ebenso umgestellt.
/// </summary>
internal static class CompanyUpgrade
{
    public const string DoneKey = "upgrade.companies";

    public static async Task RunAsync(IServiceProvider services, CancellationToken ct = default)
    {
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<MyDocsDbContext>();
        if (await db.SystemSettings.AnyAsync(s => s.Key == DoneKey, ct))
        {
            return;
        }

        var now = scope.ServiceProvider.GetRequiredService<TimeProvider>().GetUtcNow();
        var fallback = await db.Persons.Where(p => p.UserId != null).OrderBy(p => p.Id).Select(p => (Guid?)p.Id).FirstOrDefaultAsync(ct);
        var companies = await db.Objects.Where(o => !o.IsDeleted && o.TypeKey == ObjectCatalog.CompanyType).ToListAsync(ct);
        var created = Link(await db.Objects.Where(o => !o.IsDeleted).OrderBy(o => o.CreatedAt).ToListAsync(ct), companies, fallback, now);
        db.Objects.AddRange(created);
        db.SystemSettings.Add(new SystemSetting { Key = DoneKey, Value = created.Count.ToString(System.Globalization.CultureInfo.InvariantCulture), UpdatedAt = now });
        await db.SaveChangesAsync(ct);
    }

    /// <summary>
    /// Verknüpft die Firmenfelder der Einträge mit <paramref name="companies"/> und legt fehlende Firmen an (auch in der Liste);
    /// liefert die neuen Firmen, noch nicht in der Datenbank. <paramref name="notes"/> kennzeichnet sie etwa als Testdaten.
    /// </summary>
    internal static List<DocObject> Link(IEnumerable<DocObject> items, List<DocObject> companies, Guid? fallback, DateTimeOffset now, string? notes = null)
    {
        var companyType = ObjectCatalog.Find(ObjectCatalog.CompanyType)!;
        var created = new List<DocObject>();
        foreach (var item in items.ToList())
        {
            if (MyDocsCatalog.Lookup(item.TypeKey) is not { } type)
            {
                continue;
            }

            var links = new Dictionary<string, Guid>(item.Locations, StringComparer.Ordinal);
            foreach (var field in type.Fields.Where(f => f.Type == FieldType.Company && !links.ContainsKey(f.Key)))
            {
                var name = item.Fields.GetValueOrDefault(field.Key)?.Trim();
                if (string.IsNullOrEmpty(name) || !Applies(type, field, item.Fields))
                {
                    continue;
                }

                var company = companies.FirstOrDefault(c => CompanyLinks.Same(c.Title, name));
                if (company is null)
                {
                    company = new DocObject
                    {
                        Id = Guid.CreateVersion7(),
                        TypeKey = ObjectCatalog.CompanyType,
                        SchemaVersion = companyType.SchemaVersion,
                        Title = name,
                        Fields = field.Industry is { } industry ? new() { ["industry"] = industry } : [],
                        Notes = notes,
                        CreatedAt = now,
                        CreatedBy = Guid.Empty,
                        UpdatedAt = now,
                        ResponsiblePersonId = item.ResponsiblePersonId ?? item.OwnerPersonId ?? fallback,
                        LifecycleState = Lifecycle.InitialState(ObjectCatalog.CompanyType),
                        MyLifeSync = companyType.MyLifeRelevant,
                    };
                    Search.SearchIndex.Update(company);
                    companies.Add(company);
                    created.Add(company);
                }

                links[field.Key] = company.Id;
            }

            if (links.Count != item.Locations.Count)
            {
                item.Locations = links;
            }
        }

        return created;
    }

    /// <summary>Beim Kredit ist das Gegenüber nur eine Firma, wenn ich den Kredit schulde; sonst meist eine Person.</summary>
    private static bool Applies(ObjectTypeDefinition type, FieldDefinition field, Dictionary<string, string> fields) =>
        !(type.Key == "loan" && field.Key == "counterparty" && fields.GetValueOrDefault("loanDirection") != "iOwe");
}
