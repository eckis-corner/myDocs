using System.Globalization;
using Microsoft.Extensions.Localization;
using MyDocs.ApiClient;
using MyDocs.Shared.Documents;
using MyDocs.UI.Resources;

namespace MyDocs.UI.Services;

/// <summary>
/// Die Dokumentarten für Auswahllisten und Anzeigen (253): einmal vom Server geladen und gehalten; ohne Server (etwa
/// offline im Desktop-Client) der zuletzt geladene Stand, sonst der Grundbestand. Sortiert nach Namen, „Sonstiges“ am Ende.
/// </summary>
public sealed class DocumentKindDirectory(DocumentKindClient client, IStringLocalizer<SharedResource> texts)
{
    private List<DocumentKindDto>? _kinds;
    private Task? _loading;

    public IReadOnlyList<DocumentKindDto> All => _kinds ?? [.. DocumentKindCatalog.Default.All];

    /// <summary>Lädt beim ersten Aufruf; gleichzeitige Aufrufe teilen sich die Anfrage.</summary>
    public Task LoadAsync(CancellationToken ct = default) => _kinds is not null ? Task.CompletedTask : _loading ??= FetchAsync(ct);

    /// <summary>Nach Änderungen in der Verwaltung neu laden.</summary>
    public Task ReloadAsync(CancellationToken ct = default)
    {
        _loading = FetchAsync(ct);
        return _loading;
    }

    public DocumentKindDto? Find(string? key) => key is null ? null : All.FirstOrDefault(k => k.Key == key);

    /// <summary>Angezeigter Name: eigener Name oder die Übersetzung; leer ohne Art.</summary>
    public string Name(string? key) => key is null ? string.Empty : Name(Find(key) ?? new DocumentKindDto(key, null, DocumentKinds.IsBuiltIn(key), true, null, 0));

    public string Name(DocumentKindDto kind) =>
        kind.Name ?? (kind.BuiltIn ? texts[$"DocumentKind_{kind.Key}"].Value : kind.Key);

    /// <summary>Zum Zuweisen: aktive Arten und die bisherige, auch wenn sie deaktiviert ist.</summary>
    public IEnumerable<DocumentKindDto> Selectable(string? current = null) => Sorted(All.Where(k => k.Active || k.Key == current));

    /// <summary>Für den Suchfilter: aktive und deaktivierte, die noch an Dokumenten hängen.</summary>
    public IEnumerable<DocumentKindDto> Filterable(string? current = null) => Sorted(All.Where(k => k.Active || k.Documents > 0 || k.Key == current));

    public IEnumerable<DocumentKindDto> Sorted(IEnumerable<DocumentKindDto> kinds) =>
        kinds.OrderBy(k => k.Key == DocumentKinds.Other).ThenBy(Name, StringComparer.Create(CultureInfo.CurrentCulture, ignoreCase: true));

    private async Task FetchAsync(CancellationToken ct)
    {
        try
        {
            _kinds = await client.ListAsync(ct);
        }
        catch (Exception exception) when (exception is ApiException or HttpRequestException or TaskCanceledException)
        {
            // Bleibt beim letzten Stand bzw. beim Grundbestand; beim nächsten Aufruf neu versuchen.
            _loading = null;
        }
    }
}
