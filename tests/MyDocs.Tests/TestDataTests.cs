using System.Net.Http.Json;
using MyDocs.Server.Infrastructure.Objects;
using MyDocs.Shared.Household;
using MyDocs.Shared.Objects;

namespace MyDocs.Tests;

/// <summary>Kommandozeile „testdata“: ein Eintrag zu jedem Objekttyp, den myDocs führt, und wieder weg in den Papierkorb.</summary>
public sealed class TestDataTests(ServerFixture server) : IClassFixture<ServerFixture>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task TestDataCoverEveryTypeAndGoToTheTrashAgain()
    {
        using var admin = await TestAccounts.AdminAsync(server);
        var email = $"testdata-{Guid.NewGuid():N}@example.test";
        using var member = await TestAccounts.CreateAsync(server, admin, email, "Tessa Test", HouseholdRoles.Member);
        var services = server.Services;

        // Ohne --confirm geschieht nichts, eine unbekannte Adresse scheitert.
        Assert.Equal(2, await TestDataCli.RunAsync(services, ["testdata", "create", email]));
        Assert.Equal(1, await TestDataCli.RunAsync(services, ["testdata", "create", "niemand@example.test", "--confirm"]));

        Assert.Equal(0, await TestDataCli.RunAsync(services, ["testdata", "create", email, "--confirm"]));
        var items = (await member.GetFromJsonAsync<List<ObjectSummaryDto>>("/api/objects", Ct))!;
        var expected = MyDocsCatalog.Areas.SelectMany(a => MyDocsCatalog.TypesIn(a.Number)).Select(t => t.Key).ToHashSet();
        Assert.Empty(expected.Except(items.Select(i => i.TypeKey)));

        // Verweise und Ablageorte zeigen auf angelegte Einträge.
        var ids = items.Select(i => i.Id.ToString()).ToHashSet();
        var car = (await member.GetFromJsonAsync<ObjectDto>($"/api/objects/{items.Single(i => i.Title == "VW Golf").Id}", Ct))!;
        Assert.Contains(car.Data.Fields["vehicleInsurance"], ids);
        Assert.Contains(car.Data.Locations["titleLocation"].ToString(), ids);
        Assert.Equal(LifecycleStates.Cancelled, items.Single(i => i.Title == "Fitnessstudio").LifecycleState);

        // Ein zweites Mal nicht; „remove“ legt alles in den Papierkorb.
        Assert.Equal(1, await TestDataCli.RunAsync(services, ["testdata", "create", email, "--confirm"]));
        Assert.Equal(0, await TestDataCli.RunAsync(services, ["testdata", "remove", email, "--confirm"]));
        var left = (await member.GetFromJsonAsync<List<ObjectSummaryDto>>("/api/objects", Ct))!;
        Assert.DoesNotContain(left, i => ids.Contains(i.Id.ToString()));
    }
}
