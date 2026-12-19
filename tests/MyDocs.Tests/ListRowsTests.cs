using System.Net;
using System.Net.Http.Json;
using System.Text.RegularExpressions;
using MyDocs.Shared.Auth;
using MyDocs.Shared.Household;

namespace MyDocs.Tests;

/// <summary>Zeilen je Seite (296): Vorgabe je Konto, eigener Wert je Liste, beides bleibt auf dem Server.</summary>
public sealed class ListRowsServerTests(ServerFixture server) : IClassFixture<ServerFixture>
{
    private static CancellationToken Ct => Xunit.TestContext.Current.CancellationToken;

    [Fact]
    public async Task ListsRememberTheirRowsAndTheDefaultAppliesToAll()
    {
        using var admin = await TestAccounts.AdminAsync(server);
        using var member = await TestAccounts.CreateAsync(server, admin, $"rows-{Guid.NewGuid():N}@example.test", "Rosa", HouseholdRoles.Member);
        var me = await TestAccounts.MeAsync(member);
        Assert.Equal(ListRows.Default, me.RowsPerPage);
        Assert.Empty(me.ListRows);

        Assert.True((await PutAsync(member, "/area-4", 100)).IsSuccessStatusCode);
        Assert.True((await PutAsync(member, "/audit", ListRows.All)).IsSuccessStatusCode);
        me = await TestAccounts.MeAsync(member);
        Assert.Equal((100, ListRows.All, ListRows.Default), (me.ListRows["area-4"], me.ListRows["audit"], me.RowsPerPage));

        // Eine neue Vorgabe gilt für alle Listen, auch für die mit eigenem Wert; die anderer Konten bleibt.
        Assert.True((await PutAsync(member, "", ListRows.All)).IsSuccessStatusCode);
        me = await TestAccounts.MeAsync(member);
        Assert.Equal(ListRows.All, me.RowsPerPage);
        Assert.Empty(me.ListRows);
        Assert.Equal(ListRows.Default, (await TestAccounts.MeAsync(admin)).RowsPerPage);

        foreach (var (path, rows) in new[] { ("", 7), ("", -1), ("/area-4", 33), ("/B%C3%B6se", 25) })
        {
            Assert.Equal(HttpStatusCode.BadRequest, (await PutAsync(member, path, rows)).StatusCode);
        }

        using var anonymous = server.CreateClient();
        Assert.False((await PutAsync(anonymous, "", 25)).IsSuccessStatusCode);
    }

    private static Task<HttpResponseMessage> PutAsync(HttpClient client, string path, int rows) =>
        client.PutAsJsonAsync($"/api/account/list-rows{path}", new ListRowsRequest(rows), Ct);
}

/// <summary>Einheitliche Listen und Knöpfe (294, 295): hält fest, dass neue Tabellen und Knöpfe dem Muster folgen.</summary>
public sealed partial class ListDesignTests
{
    private static readonly List<(string File, string Text)> Sources =
        [.. Directory.GetFiles(Path.Combine(ResourceParityTests.FindRepositoryRoot(), "src"), "*.razor", SearchOption.AllDirectories)
            .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal))
            .Select(f => (Path.GetFileName(f), File.ReadAllText(f)))];

    [Fact]
    public void ListsAreBanded()
    {
        var tables = Sources.SelectMany(s => Table().Matches(s.Text).Select(m => (s.File, Tag: m.Value))).ToList();

        Assert.NotEmpty(tables);
        Assert.DoesNotContain(tables, t => !t.Tag.Contains("Striped", StringComparison.Ordinal) || !t.Tag.Contains("Dense", StringComparison.Ordinal));
    }

    [Fact]
    public void PagersRememberTheirRows() =>
        Assert.Equal(["ListPager.razor"], Sources.Where(s => s.Text.Contains("<MudTablePager", StringComparison.Ordinal)).Select(s => s.File));

    /// <summary>Wer etwas anlegt, drückt überall „Neu“; was, sagt die Vorlesehilfe.</summary>
    [Fact]
    public void ButtonsThatCreateAreCalledNew()
    {
        string[] ids = ["new-object", "document-new", "inbox-new", "task-create", "object-task-new", "kind-create", "rule-create", "user-create", "person-create"];

        Assert.All(ids, id => Assert.Contains(Sources, s => s.Text.Contains($"data-testid=\"{id}\">@L[\"New\"]", StringComparison.Ordinal)));
        Assert.All(ids, id => Assert.Contains(Sources, s => Regex.IsMatch(s.Text, $"aria-label=\"@L\\[.*\" data-testid=\"{id}\"")));
    }

    [GeneratedRegex(@"<MudTable\s[^>]*")]
    private static partial Regex Table();
}
