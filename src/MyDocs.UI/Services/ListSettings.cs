using MyDocs.ApiClient;
using MyDocs.Shared.Auth;

namespace MyDocs.UI.Services;

/// <summary>
/// Zeilen je Seite (296): Jede Liste behält den zuletzt gewählten Wert, sonst gilt die Vorgabe des Kontos (Konto → Details).
/// Beides liegt am Konto und kommt mit der Anmeldung, steht also schon fest, wenn eine Liste zum ersten Mal erscheint.
/// </summary>
public sealed class ListSettings(SessionService session, AuthClient auth)
{
    private readonly Dictionary<string, int> _chosen = new(StringComparer.Ordinal);
    private MeDto? _me;

    /// <summary>Die Vorgabe, <see cref="ListRows.All"/> für alle Zeilen.</summary>
    public int Default => session.Me?.RowsPerPage ?? ListRows.Default;

    /// <summary>Wert für <c>MudTable.RowsPerPage</c>; „Alle“ ist dort <see cref="int.MaxValue"/>.</summary>
    public int For(string list)
    {
        Sync();
        var rows = _chosen.TryGetValue(list, out var chosen) ? chosen
            : session.Me?.ListRows.TryGetValue(list, out var stored) == true ? stored
            : Default;
        return rows == ListRows.All ? int.MaxValue : rows;
    }

    /// <summary>Merkt sich die Wahl für diese Liste. Ohne Server (Desktop-Client offline) gilt sie bis zum Neustart.</summary>
    public async Task SetAsync(string list, int rows)
    {
        Sync();
        var value = rows == int.MaxValue ? ListRows.All : rows;
        if (For(list) == rows || !ListRows.Choices.Contains(value))
        {
            return;
        }

        _chosen[list] = value;
        try
        {
            await auth.SetListRowsAsync(list, value);
        }
        catch (Exception exception) when (exception is ApiException or HttpRequestException or TaskCanceledException)
        {
            // Nur eine Anzeigeeinstellung: Die Liste zeigt die gewählte Zahl trotzdem.
        }
    }

    /// <summary>Neue Vorgabe; sie gilt sofort für alle Listen.</summary>
    public async Task SetDefaultAsync(int rows)
    {
        await auth.SetDefaultListRowsAsync(rows);
        _chosen.Clear();
        await session.RefreshAsync();
    }

    /// <summary>Nach Abmeldung oder Kontowechsel gilt nichts mehr vom Vorgänger.</summary>
    private void Sync()
    {
        if (_me?.Id != session.Me?.Id)
        {
            _chosen.Clear();
        }

        _me = session.Me;
    }
}
