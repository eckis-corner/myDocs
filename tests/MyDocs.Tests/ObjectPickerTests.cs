using System.Globalization;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor;
using MyCommon.Ui;
using MyDocs.ApiClient;
using MyDocs.Shared.Objects;
using MyDocs.UI;
using MyDocs.UI.Components;

namespace MyDocs.Tests;

/// <summary>Auswahl eines Eintrags: erst die Art, darunter eingerückt ihre Einträge.</summary>
public sealed class ObjectPickerTests : BunitContext
{
    public ObjectPickerTests()
    {
        CultureInfo.CurrentCulture = CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("de-DE");
        JSInterop.Mode = JSRuntimeMode.Loose;
        Services.AddMyDocsUi();
        Services.AddMyDocsApi(new Uri("http://localhost/"));
    }

    private static ObjectSummaryDto Entry(string typeKey, string title) => new(Guid.NewGuid(), typeKey, title, null, null, null, default, []);

    [Fact]
    public async Task EntriesAreGroupedUnderTheirTypeAndHeadersCannotBeChosen()
    {
        IEnumerable<ObjectSummaryDto> entries = [Entry("techDevice", "Router"), Entry("network", "Heimnetz"), Entry("techDevice", "Laptop")];
        var picker = Render<ObjectPicker>(p => p.Add(c => c.Search, (_, _) => Task.FromResult(entries)));
        var autocomplete = picker.FindComponent<MudAutocomplete<ObjectSummaryDto>>().Instance;
        var catalog = Services.GetRequiredService<CatalogText>();

        var list = (await autocomplete.SearchFunc!(null, CancellationToken.None)!).ToList();

        var groups = new[] { catalog.Type("network"), catalog.Type("techDevice") }.Order(StringComparer.CurrentCultureIgnoreCase).ToList();
        var expected = groups.SelectMany(g => g == catalog.Type("network") ? new[] { g, "Heimnetz" } : [g, "Laptop", "Router"]);
        Assert.Equal(expected, list.Select(o => o.Title));
        Assert.Equal(2, list.Count(autocomplete.ItemDisabledFunc!));
        Assert.All(list.Where(autocomplete.ItemDisabledFunc!), o => Assert.Equal(Guid.Empty, o.Id));
        Assert.Equal($"Router ({catalog.Type("techDevice")})", autocomplete.ToStringFunc!(list.First(o => o.Title == "Router")));
    }

    [Fact]
    public async Task SeveralEntriesAreTickedInTheOpenList()
    {
        var router = Entry("techDevice", "Router");
        IEnumerable<ObjectSummaryDto> entries = [router, Entry("network", "Heimnetz"), Entry("techDevice", "Laptop")];
        IReadOnlyList<ObjectSummaryDto> selected = [];
        var popover = Render<MudPopoverProvider>();
        var picker = Render<ObjectMultiPicker>(p => p
            .Add(c => c.Search, (_, _) => Task.FromResult(entries))
            .Add(c => c.Selected, selected)
            .Add(c => c.SelectedChanged, value => selected = value));

        picker.Find(".mydocs-object-multipicker").Click();
        popover.WaitForAssertion(() => Assert.Equal(3, popover.FindAll("[data-testid=object-picker-option]").Count));
        Assert.Equal(2, popover.FindAll(".mydocs-object-picker-group").Count);

        // Erst weiter, wenn die Auswahl angekommen ist; sonst kreuzt der zweite Klick auf dem alten Stand an.
        await popover.FindAll("[data-testid=object-picker-option]").First(o => o.TextContent.Contains("Heimnetz", StringComparison.Ordinal)).ClickAsync(new());
        popover.WaitForAssertion(() => Assert.Single(selected));
        picker.Render(p => p.Add(c => c.Selected, selected));
        await popover.FindAll("[data-testid=object-picker-option]").First(o => o.TextContent.Contains("Router", StringComparison.Ordinal)).ClickAsync(new());
        popover.WaitForAssertion(() => Assert.Equal(2, selected.Count));

        Assert.Equal(["Heimnetz", "Router"], selected.Select(o => o.Title));
        Assert.Equal(3, popover.FindAll("[data-testid=object-picker-option]").Count);
    }
}
