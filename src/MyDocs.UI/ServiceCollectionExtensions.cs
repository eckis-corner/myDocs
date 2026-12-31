using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor.Services;
using MyCommon.Ui;
using MyDocs.UI.Services;

namespace MyDocs.UI;

public static class ServiceCollectionExtensions
{
    /// <summary>Dienste der Oberfläche, gleich für Browser und Desktop-Client. Die API richtet der Host ein.</summary>
    public static IServiceCollection AddMyDocsUi(this IServiceCollection services)
    {
        services.AddMudServices();
        services.AddLocalization();
        services.AddMyCommonUi();
        services.AddScoped<CultureService>();
        services.AddScoped<SessionService>();
        services.AddScoped<ListSettings>();
        services.AddScoped<ObjectDirectory>();
        services.AddScoped<DocumentKindDirectory>();
        services.AddScoped<BulkRunner>();
        services.AddScoped<ReminderEditor>();
        services.AddScoped<DocumentReleases>();
        services.AddScoped<DocumentAnalyzer>();
        services.AddScoped<AdminViewService>();
        services.AddScoped<Help.HelpState>();
        services.AddScoped<Help.FirstStepsProgress>();
        services.AddScoped<WebAuthnService>();
        services.AddScoped<DocumentLinks>();
        services.AddScoped<Downloader>();
        services.AddScoped<WebDavOpener>();
        services.AddScoped<DuplicateGuard>();
        services.AddScoped<AuthenticationStateProvider>(sp => sp.GetRequiredService<SessionService>());
        services.AddAuthorizationCore();
        services.AddCascadingAuthenticationState();
        return services;
    }
}
