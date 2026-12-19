using System.Net;
using System.Net.Http.Json;
using Bunit;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.Extensions.DependencyInjection;
using MyDocs.ApiClient;
using MyDocs.Shared.Auth;
using MyDocs.Shared.Household;
using MyDocs.UI;
using MyDocs.UI.Services;

namespace MyDocs.Tests;

/// <summary>Neu laden der Anmeldung, während eine Seite offen ist.</summary>
public sealed class SessionServiceTests : BunitContext
{
    private readonly SlowApi _api = new();

    public SessionServiceTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        Services.AddMyDocsUi();
        // bUnit stellt sonst einen Platzhalter vor; hier soll AuthorizeView wirklich prüfen.
        Services.AddSingleton<IAuthorizationService, DefaultAuthorizationService>();
        Services.AddMyDocsApi(new Uri("http://localhost/"));
        Services.AddScoped(_ => new HttpClient(_api) { BaseAddress = new Uri("http://localhost/") });
    }

    /// <summary>
    /// Eine Seite, die beim Öffnen die Anmeldung neu lädt (Sicherheit), bleibt dabei stehen. Früher wurde sie währenddessen
    /// abgebaut und neu geöffnet, lud wieder neu und flackerte endlos.
    /// </summary>
    [Fact]
    public async Task APageThatRefreshesTheSessionStaysOpen()
    {
        RefreshingPage.Opened = 0;
        var view = Render(builder =>
        {
            builder.OpenComponent<CascadingAuthenticationState>(0);
            builder.AddAttribute(1, "ChildContent", (RenderFragment)(content =>
            {
                content.OpenComponent<AuthorizeView>(0);
                content.AddAttribute(1, "Authorized", (RenderFragment<AuthenticationState>)(_ => page =>
                {
                    page.OpenComponent<RefreshingPage>(0);
                    page.CloseComponent();
                }));
                content.CloseComponent();
            }));
            builder.CloseComponent();
        });

        await _api.AnswerAsync("Pia");
        view.WaitForAssertion(() => Assert.Equal(1, RefreshingPage.Opened));
        await _api.AnswerAsync("Pia Neu");

        view.WaitForAssertion(() => Assert.Equal("Pia Neu", view.Find("p").TextContent));
        Assert.Equal(1, RefreshingPage.Opened);
        Assert.False(_api.IsWaiting);
    }

    private sealed class RefreshingPage : ComponentBase
    {
        public static int Opened { get; set; }

        [Inject] private SessionService Session { get; set; } = null!;

        protected override Task OnInitializedAsync()
        {
            Opened++;
            return Session.RefreshAsync();
        }

        protected override void BuildRenderTree(Microsoft.AspNetCore.Components.Rendering.RenderTreeBuilder builder)
        {
            builder.OpenElement(0, "p");
            builder.AddContent(1, Session.Me?.DisplayName);
            builder.CloseElement();
        }
    }

    /// <summary>Beantwortet <c>/api/auth/me</c> erst, wenn der Test es will; so ist die Anfrage wie im Browser eine Weile unterwegs.</summary>
    private sealed class SlowApi : HttpMessageHandler
    {
        private readonly System.Threading.Channels.Channel<TaskCompletionSource<HttpResponseMessage>> _requests =
            System.Threading.Channels.Channel.CreateUnbounded<TaskCompletionSource<HttpResponseMessage>>();

        public bool IsWaiting => _requests.Reader.TryPeek(out _);

        public async Task AnswerAsync(string name)
        {
            var request = await _requests.Reader.ReadAsync(Xunit.TestContext.Current.CancellationToken).AsTask()
                .WaitAsync(TimeSpan.FromSeconds(10), Xunit.TestContext.Current.CancellationToken);
            request.SetResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = JsonContent.Create(new MeDto(Guid.NewGuid(), "pia@example.test", name, false, HouseholdRoles.Member, Guid.NewGuid(), 7)),
            });
        }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var answer = new TaskCompletionSource<HttpResponseMessage>(TaskCreationOptions.RunContinuationsAsynchronously);
            _requests.Writer.TryWrite(answer);
            return answer.Task;
        }
    }
}
