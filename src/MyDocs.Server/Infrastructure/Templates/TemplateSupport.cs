using System.Globalization;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using MyCommon.Catalog;
using MyDocs.Server.Data;
using MyDocs.Server.Infrastructure.Objects;
using MyDocs.Shared.Documents;
using MyDocs.Shared.Objects;
using MyDocs.Shared.Templates;

namespace MyDocs.Server.Infrastructure.Templates;

/// <summary>Einstellungen zu Formaten (186), PDF (199) und Dokumentarten (253) als JSON in <c>system_settings</c>.</summary>
public static class DocumentSettingsStore
{
    internal const string FormatsKey = "documents:formats";
    internal const string KindsKey = "documents:kinds";
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public static async Task<FormatSettingsDto> FormatsAsync(MyDocsDbContext db, CancellationToken ct) =>
        await ReadAsync<FormatSettingsDto>(db, FormatsKey, ct) ?? new FormatSettingsDto();

    public static Task SaveFormatsAsync(MyDocsDbContext db, FormatSettingsDto value, DateTimeOffset now, CancellationToken ct) =>
        WriteAsync(db, FormatsKey, value, now, ct);

    /// <summary>Die Dokumentarten, wie sie gelten (253).</summary>
    public static async Task<DocumentKindCatalog> KindsAsync(MyDocsDbContext db, CancellationToken ct) =>
        new(await KindSettingsAsync(db, ct));

    public static async Task<DocumentKindSettingsDto> KindSettingsAsync(MyDocsDbContext db, CancellationToken ct) =>
        await ReadAsync<DocumentKindSettingsDto>(db, KindsKey, ct) ?? new DocumentKindSettingsDto();

    public static Task SaveKindsAsync(MyDocsDbContext db, DocumentKindSettingsDto value, DateTimeOffset now, CancellationToken ct) =>
        WriteAsync(db, KindsKey, value, now, ct);

    internal static async Task<T?> ReadAsync<T>(MyDocsDbContext db, string key, CancellationToken ct)
    {
        var value = await db.SystemSettings.AsNoTracking().Where(s => s.Key == key).Select(s => s.Value).FirstOrDefaultAsync(ct);
        return value is null ? default : JsonSerializer.Deserialize<T>(value, Json);
    }

    internal static async Task WriteAsync<T>(MyDocsDbContext db, string key, T value, DateTimeOffset now, CancellationToken ct)
    {
        var json = JsonSerializer.Serialize(value, Json);
        if (await db.SystemSettings.FirstOrDefaultAsync(s => s.Key == key, ct) is { } setting)
        {
            setting.Value = json;
            setting.UpdatedAt = now;
        }
        else
        {
            db.SystemSettings.Add(new SystemSetting { Key = key, Value = json, UpdatedAt = now });
        }

        await db.SaveChangesAsync(ct);
    }
}

/// <summary>Wer welche Vorlage sieht und ändert (188).</summary>
public static class TemplateAccess
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    /// <summary>Haushaltsvorlagen, mitgelieferte und die eigenen privaten; gelöschte nur, wenn ausdrücklich verlangt.</summary>
    public static IQueryable<DocTemplate> Visible(MyDocsDbContext db, Caller caller, bool deleted = false) =>
        db.Templates.Where(t => t.IsDeleted == deleted && (t.OwnerPersonId == null || t.OwnerPersonId == caller.PersonId));

    /// <summary>Ändern und Ausblenden: Haushalt durch Mitglieder, auch mitgelieferte (264), privat durch die Person. Löschen geht nur bei eigenen.</summary>
    public static bool CanEdit(DocTemplate template, Caller caller) =>
        caller.IsMember && (template.OwnerPersonId is null || template.OwnerPersonId == caller.PersonId);

    public static TemplateDto ToDto(DocTemplate template, DocTemplateVersion version, Caller caller, string? ownerName)
    {
        var placeholders = version.Placeholders;
        return new TemplateDto(template.Id, template.Kind, template.Name, template.Description, template.Format, template.DocumentKind,
            template.OwnerPersonId is null, template.BuiltInKey is not null, template.Hidden, CanEdit(template, caller), version.Number, version.FileName, template.UpdatedAt)
        {
            BuiltInKey = template.Renamed ? null : template.BuiltInKey,
            EditMode = Api.DocumentEndpoints.EditModeOf(version.FileName),
            Customized = template.BuiltInKey is not null && (template.Customized || version.CreatedBy != Guid.Empty),
            UpdateAvailable = BuiltInTemplates.Find(template.BuiltInKey) is { } definition && definition.Revision > template.BuiltInRevision,
            OwnerName = ownerName,
            Placeholders = placeholders,
            UnknownPlaceholders = [.. placeholders.Where(p => !PlaceholderNames.IsKnown(p))],
            LayoutTemplateId = template.LayoutTemplateId,
            PdfSettings = template.PdfSettings is { } settings ? JsonSerializer.Deserialize<MyDocs.Shared.Documents.PdfSettingsDto>(settings, Json) : null,
            Check = Pdf.LayoutCheck.Deserialize(version.Check),
        };
    }
}

/// <summary>
/// Werte der Platzhalter (201) aus Dokument, Absender, Empfänger und Eintrag. Felder des Eintrags erscheinen wie im
/// Datenblatt: Auswahlwerte als Text, Datum als TT.MM.JJJJ, Verweise mit dem Titel des Ziels.
/// </summary>
public sealed class PlaceholderValues
{
    private static readonly CultureInfo German = CultureInfo.GetCultureInfo("de-DE");
    private readonly Dictionary<string, string> _values = new(StringComparer.OrdinalIgnoreCase);

    public string? this[string name]
    {
        get => _values.TryGetValue(Normalize(name), out var value) ? value : null;
        set
        {
            if (value is not null)
            {
                _values[Normalize(name)] = value;
            }
        }
    }

    /// <summary>Für <see cref="OfficeFiles"/>: unbekannte Namen bleiben stehen (null).</summary>
    public string? Resolve(string name) => this[name];

    public static string FormatDate(DateOnly date) => date.ToString("dd.MM.yyyy", CultureInfo.InvariantCulture);

    public void SetSender(string? name, string? address)
    {
        this["Absender.Name"] = name;
        this["Absender.Adresse"] = address;
        if (name is not null)
        {
            this["Absender.Zeile"] = string.Join(" · ", new[] { name }.Concat((address ?? string.Empty).Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)));
        }
    }

    public void SetRecipient(string? name, string? address)
    {
        this["Empfänger.Name"] = name;
        // Die Anschrift im Brief beginnt mit dem Namen, außer er steht schon in der ersten Zeile.
        var lines = (address ?? string.Empty).Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList();
        if (name is not null && (lines.Count == 0 || !string.Equals(lines[0], name, StringComparison.OrdinalIgnoreCase)))
        {
            lines.Insert(0, name);
        }

        this["Empfänger.Adresse"] = lines.Count > 0 ? string.Join('\n', lines) : null;
    }

    /// <summary>Titel und Felder des Eintrags als <c>Eintrag.Titel</c> und <c>Eintrag.&lt;Feldschlüssel&gt;</c>.</summary>
    public async Task SetEntryAsync(MyDocsDbContext db, DocObject item, CancellationToken ct)
    {
        this["Eintrag.Titel"] = item.Title;
        var type = MyDocsCatalog.Find(item.TypeKey);
        var references = item.Fields.Values.Select(v => Guid.TryParse(v, out var id) ? id : Guid.Empty).Where(id => id != Guid.Empty).ToList();
        var titles = references.Count == 0 ? [] : await db.Objects.Where(o => references.Contains(o.Id)).ToDictionaryAsync(o => o.Id.ToString(), o => o.Title, ct);
        foreach (var (key, raw) in item.Fields)
        {
            var field = type?.Field(key);
            this[$"Eintrag.{key}"] = field?.Type switch
            {
                FieldType.Choice when field.OptionSet is not null => CatalogTexts.Find($"Option_{field.OptionSet}_{raw}", German) ?? raw,
                FieldType.Date when FieldValues.TryDate(raw, out var date) => FormatDate(date),
                FieldType.YesNo => raw == "true" ? "Ja" : raw == "false" ? "Nein" : raw,
                FieldType.Reference => titles.GetValueOrDefault(raw, raw),
                _ => raw,
            };
        }
    }

    private static string Normalize(string name) => name.Trim().Replace("Empfaenger", "Empfänger", StringComparison.OrdinalIgnoreCase);
}
