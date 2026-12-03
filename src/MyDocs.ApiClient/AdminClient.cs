using MyDocs.Shared.Admin;

namespace MyDocs.ApiClient;

/// <summary>Benutzerverwaltung (nur Administrator).</summary>
public sealed class AdminClient(HttpClient http)
{
    public Task<List<AdminUserDto>> GetUsersAsync(CancellationToken ct = default) => http.GetAsync<List<AdminUserDto>>("api/admin/users", ct);

    public Task<ActivationLinkDto> CreateUserAsync(CreateUserRequest request, CancellationToken ct = default) =>
        http.SendAsync<CreateUserRequest, ActivationLinkDto>(HttpMethod.Post, "api/admin/users", request, ct);

    public Task<AdminUserDto> UpdateUserAsync(Guid id, UpdateUserRequest request, CancellationToken ct = default) =>
        http.SendAsync<UpdateUserRequest, AdminUserDto>(HttpMethod.Put, $"api/admin/users/{id}", request, ct);

    public Task LockAsync(Guid id, CancellationToken ct = default) => http.SendAsync(HttpMethod.Post, $"api/admin/users/{id}/lock", ct);

    public Task UnlockAsync(Guid id, CancellationToken ct = default) => http.SendAsync(HttpMethod.Post, $"api/admin/users/{id}/unlock", ct);

    public Task<ActivationLinkDto> ResetAsync(Guid id, CancellationToken ct = default) => http.PostForAsync<ActivationLinkDto>($"api/admin/users/{id}/reset", ct);

    public Task<BackupStatusDto> BackupStatusAsync(CancellationToken ct = default) => http.GetAsync<BackupStatusDto>("api/admin/backup", ct);

    public Task<BackupItemDto> BackupNowAsync(CancellationToken ct = default) => http.PostForAsync<BackupItemDto>("api/admin/backup", ct);

    public Task<MasterKeyDto> MasterKeyAsync(string code, CancellationToken ct = default) =>
        http.SendAsync<MasterKeyRequest, MasterKeyDto>(HttpMethod.Post, "api/admin/master-key", new MasterKeyRequest(code), ct);

    public Task<AdminSettingsDto> GetSettingsAsync(CancellationToken ct = default) => http.GetAsync<AdminSettingsDto>("api/admin/settings", ct);

    public Task<AdminSettingsDto> SaveSettingsAsync(AdminSettingsDto settings, CancellationToken ct = default) =>
        http.SendAsync<AdminSettingsDto, AdminSettingsDto>(HttpMethod.Put, "api/admin/settings", settings, ct);

    public Task TestMailAsync(CancellationToken ct = default) => http.SendAsync(HttpMethod.Post, "api/admin/settings/test-mail", ct);

    public Task TestNtfyAsync(string topic, CancellationToken ct = default) =>
        http.SendAsync<NtfyTestRequest>(HttpMethod.Post, "api/admin/settings/test-ntfy", new NtfyTestRequest(topic), ct);

    /// <summary>Öffnet das IMAP-Postfach einmal; liefert die Zahl wartender Mails.</summary>
    public Task<int> TestImapAsync(CancellationToken ct = default) => http.PostForAsync<int>("api/admin/settings/test-imap", ct);

    /// <summary>Was das Ausdünnen alter Versionen (250) mit diesen Fristen jetzt entfernen würde.</summary>
    public Task<VersionThinningPreviewDto> ThinningPreviewAsync(VersionThinningDto rule, CancellationToken ct = default) =>
        http.SendAsync<VersionThinningDto, VersionThinningPreviewDto>(HttpMethod.Post, "api/admin/settings/thinning-preview", rule, ct);

    public Task<ProcessingStatusDto> ProcessingStatusAsync(CancellationToken ct = default) => http.GetAsync<ProcessingStatusDto>("api/admin/processing", ct);

    public Task<int> RetryProcessingAsync(CancellationToken ct = default) => http.PostForAsync<int>("api/admin/processing/retry", ct);

    /// <summary>Regeln für den Posteingang (254) in ihrer Reihenfolge.</summary>
    public Task<InboxRuleSettingsDto> InboxRulesAsync(CancellationToken ct = default) => http.GetAsync<InboxRuleSettingsDto>("api/admin/inbox-rules", ct);

    /// <summary>Speichert alle Regeln auf einmal; die Reihenfolge der Liste gilt.</summary>
    public Task<InboxRuleSettingsDto> SaveInboxRulesAsync(InboxRuleSettingsDto rules, CancellationToken ct = default) =>
        http.SendAsync<InboxRuleSettingsDto, InboxRuleSettingsDto>(HttpMethod.Put, "api/admin/inbox-rules", rules, ct);

    /// <summary>Wendet die Regeln auf die eigenen und die Dokumente im Posteingang des Haushalts an (258).</summary>
    public Task<InboxRulesAppliedDto> ApplyInboxRulesAsync(CancellationToken ct = default) => http.PostForAsync<InboxRulesAppliedDto>("api/admin/inbox-rules/apply", ct);

    /// <summary>Bestehende Probleme (Meldungen an Administratoren, 238).</summary>
    public Task<List<AdminAlertDto>> AlertsAsync(CancellationToken ct = default) => http.GetAsync<List<AdminAlertDto>>("api/admin/alerts", ct);
}
