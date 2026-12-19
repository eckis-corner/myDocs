using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using MyDocs.Shared.Auth;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.Extensions.DependencyInjection;

namespace MyDocs.Server.Data;

/// <summary>
/// Datenbank von myDocs (PostgreSQL, eigener Container, 42). Namen in snake_case (EFCore.NamingConventions), die
/// Tabellen von ASP.NET Core Identity ohne Präfix „AspNet“.
/// </summary>
public sealed class MyDocsDbContext(DbContextOptions<MyDocsDbContext> options)
    : IdentityDbContext<AppUser, IdentityRole<Guid>, Guid>(options)
{
    public DbSet<SystemSetting> SystemSettings => Set<SystemSetting>();

    public DbSet<MailOutboxEntry> MailOutbox => Set<MailOutboxEntry>();

    public DbSet<Person> Persons => Set<Person>();

    public DbSet<OneTimeToken> OneTimeTokens => Set<OneTimeToken>();

    public DbSet<DocObject> Objects => Set<DocObject>();

    public DbSet<ObjectShare> ObjectShares => Set<ObjectShare>();

    public DbSet<ObjectHistoryEntry> ObjectHistory => Set<ObjectHistoryEntry>();

    public DbSet<Blob> Blobs => Set<Blob>();

    public DbSet<Document> Documents => Set<Document>();

    public DbSet<DocumentVersion> DocumentVersions => Set<DocumentVersion>();

    public DbSet<DocumentObject> DocumentObjects => Set<DocumentObject>();

    public DbSet<ProcessingJob> ProcessingJobs => Set<ProcessingJob>();

    public DbSet<BlobDerivative> BlobDerivatives => Set<BlobDerivative>();

    public DbSet<BlobText> BlobTexts => Set<BlobText>();

    public DbSet<ProcessedMail> ProcessedMails => Set<ProcessedMail>();

    public DbSet<AdminAlert> AdminAlerts => Set<AdminAlert>();

    public DbSet<WebDavSession> WebDavSessions => Set<WebDavSession>();

    public DbSet<Device> Devices => Set<Device>();

    public DbSet<PasskeyUse> PasskeyUses => Set<PasskeyUse>();

    public DbSet<DeviceAuthorization> DeviceAuthorizations => Set<DeviceAuthorization>();

    public DbSet<MyLifeLink> MyLifeLinks => Set<MyLifeLink>();

    public DbSet<CalendarFeed> CalendarFeeds => Set<CalendarFeed>();

    public DbSet<AuditEntry> AuditLog => Set<AuditEntry>();

    public DbSet<TutorialMark> TutorialMarks => Set<TutorialMark>();

    public DbSet<WorkTask> Tasks => Set<WorkTask>();

    public DbSet<TaskObject> TaskObjects => Set<TaskObject>();

    public DbSet<Comment> Comments => Set<Comment>();

    public DbSet<DocTemplate> Templates => Set<DocTemplate>();

    public DbSet<DocTemplateVersion> TemplateVersions => Set<DocTemplateVersion>();

    public DbSet<DocumentDraft> DocumentDrafts => Set<DocumentDraft>();

    public DbSet<DocumentChapter> DocumentChapters => Set<DocumentChapter>();

    public DbSet<DocumentAttachment> DocumentAttachments => Set<DocumentAttachment>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);
        builder.HasPostgresExtension("pg_trgm");
        builder.HasSequence<long>("document_numbers");
        builder.HasDbFunction(typeof(Infrastructure.Search.SearchFunctions).GetMethod(nameof(Infrastructure.Search.SearchFunctions.WordSimilarity))!)
            .HasName("word_similarity").IsBuiltIn();
        builder.Entity<AppUser>(entity =>
        {
            entity.ToTable("users");
            entity.Property(x => x.DisplayName).HasMaxLength(200);
            entity.Property(x => x.LastName).HasMaxLength(PersonNames.MaxLength).HasDefaultValue(string.Empty);
            entity.Property(x => x.FirstName).HasMaxLength(PersonNames.MaxLength);
            entity.Property(x => x.Language).HasMaxLength(5).HasDefaultValue("de");
            entity.Property(x => x.NtfyTopic).HasMaxLength(64);
            entity.Property(x => x.PictureHash).HasMaxLength(64);
            entity.Property(x => x.PictureType).HasMaxLength(20);
            entity.Property(x => x.RowsPerPage).HasDefaultValue(ListRows.Default).HasSentinel(-1);
        });
        builder.Entity<IdentityRole<Guid>>().ToTable("roles");
        builder.Entity<IdentityUserRole<Guid>>().ToTable("user_roles");
        builder.Entity<IdentityUserClaim<Guid>>().ToTable("user_claims");
        builder.Entity<IdentityUserLogin<Guid>>().ToTable("user_logins");
        builder.Entity<IdentityUserToken<Guid>>().ToTable("user_tokens");
        builder.Entity<IdentityRoleClaim<Guid>>().ToTable("role_claims");
        // Passkeys (Schema-Version 3 von Identity, M1.2b)
        builder.Entity<IdentityUserPasskey<Guid>>().ToTable("user_passkeys");
        builder.Entity<PasskeyUse>(entity =>
        {
            entity.ToTable("passkey_uses");
            entity.HasKey(x => new { x.UserId, x.CredentialId });
            entity.Property(x => x.CredentialId).HasMaxLength(1024);
            entity.HasOne<AppUser>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<Person>(entity =>
        {
            entity.ToTable("persons");
            entity.Property(x => x.DisplayName).HasMaxLength(200);
            entity.Property(x => x.Note).HasMaxLength(2000);
            entity.Property(x => x.Address).HasMaxLength(500);
            entity.HasIndex(x => x.UserId).IsUnique().HasFilter("user_id IS NOT NULL");
            entity.HasOne<AppUser>().WithOne().HasForeignKey<Person>(x => x.UserId).OnDelete(DeleteBehavior.SetNull);
            entity.HasQueryFilter(x => !x.IsDeleted);
        });

        builder.Entity<OneTimeToken>(entity =>
        {
            entity.ToTable("one_time_tokens");
            entity.Property(x => x.Purpose).HasMaxLength(50);
            entity.HasIndex(x => x.TokenHash).IsUnique();
            entity.HasOne<AppUser>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<DocObject>(entity =>
        {
            entity.ToTable("objects");
            entity.Property(x => x.TypeKey).HasMaxLength(100);
            entity.Property(x => x.Title).HasMaxLength(200);
            entity.Property(x => x.Fields).HasColumnType("jsonb").HasConversion(Json<Dictionary<string, string>>(), JsonComparer<Dictionary<string, string>>());
            entity.Property(x => x.Locations).HasColumnType("jsonb").HasConversion(Json<Dictionary<string, Guid>>(), JsonComparer<Dictionary<string, Guid>>());
            entity.Property(x => x.Prices).HasColumnType("jsonb").HasConversion(Json<List<MyDocs.Shared.Objects.PriceEntry>>(), JsonComparer<List<MyDocs.Shared.Objects.PriceEntry>>());
            entity.Property(x => x.Version).IsRowVersion();
            SearchColumns(entity);
            entity.Property(x => x.LifecycleState).HasMaxLength(30);
            entity.Property(x => x.MyLifeSync).HasColumnName("mylife_sync");
            entity.HasOne<DocObject>().WithMany().HasForeignKey(x => x.ReplacedById).OnDelete(DeleteBehavior.SetNull);
            entity.HasIndex(x => x.TypeKey);
            entity.HasIndex(x => x.OwnerPersonId);
            entity.HasOne<Person>().WithMany().HasForeignKey(x => x.OwnerPersonId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<Person>().WithMany().HasForeignKey(x => x.ResponsiblePersonId).OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<ObjectShare>(entity =>
        {
            entity.ToTable("object_shares");
            entity.HasKey(x => new { x.ObjectId, x.UserId });
            entity.HasOne<DocObject>().WithMany().HasForeignKey(x => x.ObjectId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne<AppUser>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<ObjectHistoryEntry>(entity =>
        {
            entity.ToTable("object_history");
            entity.Property(x => x.Field).HasMaxLength(200);
            entity.HasIndex(x => new { x.ObjectId, x.At });
            entity.HasOne<DocObject>().WithMany().HasForeignKey(x => x.ObjectId).OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<Blob>(entity =>
        {
            entity.ToTable("blobs");
            entity.HasKey(x => x.Hash);
            entity.Property(x => x.Hash).HasMaxLength(64);
        });

        builder.Entity<Document>(entity =>
        {
            entity.ToTable("documents");
            // Dokumentnummer (234): eigene Sequenz, damit gelöschte Nummern nie wiederkommen.
            entity.Property(x => x.Number).HasDefaultValueSql("nextval('document_numbers')").ValueGeneratedOnAdd();
            entity.HasIndex(x => x.Number).IsUnique();
            entity.Property(x => x.ToMyLife).HasColumnName("to_mylife");
            entity.Property(x => x.Title).HasMaxLength(200);
            entity.Property(x => x.Note).HasMaxLength(2000);
            entity.Property(x => x.Kind).HasMaxLength(30);
            entity.Property(x => x.TaxCategory).HasMaxLength(30);
            entity.HasIndex(x => x.TaxYear).HasFilter("tax_year IS NOT NULL");
            entity.Property(x => x.SuggestedTaxCategory).HasMaxLength(30);
            entity.Property(x => x.SuggestedTaxHint).HasMaxLength(100);
            entity.Property(x => x.AutoAssignedRule).HasMaxLength(300);
            entity.HasIndex(x => x.AutoAssignedAt).HasFilter("auto_assigned_at IS NOT NULL");
            entity.HasIndex(x => x.SuggestedTaxYear).HasFilter("suggested_tax_year IS NOT NULL AND tax_year IS NULL AND NOT tax_suggestion_dismissed");
            entity.Property(x => x.Source).HasMaxLength(20);
            entity.Property(x => x.LockKind).HasMaxLength(20);
            entity.Property(x => x.SourceDetail).HasMaxLength(300);
            entity.HasIndex(x => new { x.InInbox, x.InboxPersonId }).HasFilter("in_inbox");
            entity.HasOne<Person>().WithMany().HasForeignKey(x => x.InboxPersonId).OnDelete(DeleteBehavior.SetNull);
            entity.Property(x => x.ReminderNote).HasMaxLength(200);
            entity.HasIndex(x => x.ReminderOn).HasFilter("reminder_on IS NOT NULL");
            entity.HasOne<Person>().WithMany().HasForeignKey(x => x.ReminderPersonId).OnDelete(DeleteBehavior.SetNull);
            SearchColumns(entity);
            // Erkannter Text der aktuellen Version (25, M3.2): eigener Volltextindex, Trigramme nur für Teilwörter.
            entity.Property<NpgsqlTypes.NpgsqlTsVector?>("ContentVector")
                .HasComputedColumnSql("to_tsvector('german', coalesce(content_text, ''))", stored: true);
            entity.HasIndex("ContentVector").HasMethod("gin");
            entity.HasIndex(x => x.ContentText).HasMethod("gin").HasOperators("gin_trgm_ops");
        });

        builder.Entity<DocumentVersion>(entity =>
        {
            entity.ToTable("document_versions");
            entity.Property(x => x.FileName).HasMaxLength(255);
            entity.Property(x => x.OriginalName).HasMaxLength(255);
            entity.Property(x => x.ContentType).HasMaxLength(200);
            entity.Property(x => x.Note).HasMaxLength(500);
            entity.HasIndex(x => new { x.DocumentId, x.Number }).IsUnique();
            entity.HasOne<Document>().WithMany().HasForeignKey(x => x.DocumentId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne<Blob>().WithMany().HasForeignKey(x => x.BlobHash).OnDelete(DeleteBehavior.Restrict);
        });

        // Kapiteldokumente (191–194)
        builder.Entity<DocumentDraft>(entity =>
        {
            entity.ToTable("document_drafts");
            entity.HasKey(x => x.DocumentId);
            entity.Property(x => x.Title).HasMaxLength(200);
            entity.Property(x => x.Front).HasColumnType("jsonb");
            entity.HasOne<Document>().WithOne().HasForeignKey<DocumentDraft>(x => x.DocumentId).OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<DocumentChapter>(entity =>
        {
            entity.ToTable("document_chapters");
            entity.Property(x => x.Key).HasMaxLength(80);
            entity.Property(x => x.Title).HasMaxLength(200);
            entity.HasIndex(x => new { x.DocumentId, x.SortOrder });
            entity.HasOne<DocumentDraft>().WithMany().HasForeignKey(x => x.DocumentId).OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<DocumentAttachment>(entity =>
        {
            entity.ToTable("document_attachments");
            entity.Property(x => x.Name).HasMaxLength(255);
            entity.Property(x => x.ContentType).HasMaxLength(50);
            entity.HasIndex(x => x.DocumentId);
            entity.HasOne<Document>().WithMany().HasForeignKey(x => x.DocumentId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne<Blob>().WithMany().HasForeignKey(x => x.BlobHash).OnDelete(DeleteBehavior.Restrict);
        });

        // Vorlagen (187–190)
        builder.Entity<DocTemplate>(entity =>
        {
            entity.ToTable("templates");
            entity.Property(x => x.Kind).HasMaxLength(20);
            entity.Property(x => x.Name).HasMaxLength(200);
            entity.Property(x => x.Description).HasMaxLength(1000);
            entity.Property(x => x.Format).HasMaxLength(10);
            entity.Property(x => x.DocumentKind).HasMaxLength(30);
            entity.Property(x => x.BuiltInKey).HasMaxLength(50);
            entity.Property(x => x.PdfSettings).HasColumnType("jsonb");
            entity.HasIndex(x => x.BuiltInKey).IsUnique().HasFilter("built_in_key IS NOT NULL");
            entity.HasIndex(x => x.OwnerPersonId);
            entity.HasOne<Person>().WithMany().HasForeignKey(x => x.OwnerPersonId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<DocTemplate>().WithMany().HasForeignKey(x => x.LayoutTemplateId).OnDelete(DeleteBehavior.SetNull);
        });

        builder.Entity<DocTemplateVersion>(entity =>
        {
            entity.ToTable("template_versions");
            entity.Property(x => x.FileName).HasMaxLength(255);
            entity.Property(x => x.Check).HasColumnType("jsonb");
            entity.HasIndex(x => new { x.TemplateId, x.Number }).IsUnique();
            entity.HasOne<DocTemplate>().WithMany().HasForeignKey(x => x.TemplateId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne<Blob>().WithMany().HasForeignKey(x => x.BlobHash).OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<DocumentObject>(entity =>
        {
            entity.ToTable("document_objects");
            entity.HasKey(x => new { x.DocumentId, x.ObjectId });
            entity.HasIndex(x => x.ObjectId);
            entity.HasOne<Document>().WithMany().HasForeignKey(x => x.DocumentId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne<DocObject>().WithMany().HasForeignKey(x => x.ObjectId).OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<ProcessingJob>(entity =>
        {
            entity.ToTable("processing_jobs");
            entity.HasKey(x => x.SourceHash);
            entity.Property(x => x.SourceHash).HasMaxLength(64);
            entity.Property(x => x.FileName).HasMaxLength(255);
            entity.Property(x => x.State).HasMaxLength(20);
            entity.Property(x => x.Kind).HasMaxLength(20);
            entity.Property(x => x.Error).HasMaxLength(500);
            entity.HasIndex(x => new { x.State, x.NextAttemptAt });
            entity.HasOne<Blob>().WithMany().HasForeignKey(x => x.SourceHash).OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<BlobDerivative>(entity =>
        {
            entity.ToTable("blob_derivatives");
            entity.HasKey(x => new { x.SourceHash, x.Kind });
            entity.Property(x => x.SourceHash).HasMaxLength(64);
            entity.Property(x => x.Kind).HasMaxLength(20);
            entity.Property(x => x.BlobHash).HasMaxLength(64);
            entity.Property(x => x.ContentType).HasMaxLength(100);
            entity.HasIndex(x => x.BlobHash);
            entity.HasOne<Blob>().WithMany().HasForeignKey(x => x.SourceHash).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne<Blob>().WithMany().HasForeignKey(x => x.BlobHash).OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<Device>(entity =>
        {
            entity.ToTable("devices");
            entity.Property(x => x.Name).HasMaxLength(100);
            entity.Property(x => x.SecurityStamp).HasMaxLength(200);
            entity.Property(x => x.LastIp).HasMaxLength(50);
            entity.HasIndex(x => x.RefreshTokenHash).IsUnique();
            entity.HasIndex(x => x.UserId);
            entity.HasOne<AppUser>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<MyLifeLink>(entity =>
        {
            entity.ToTable("mylife_links");
            entity.HasKey(x => x.UserId);
            entity.Property(x => x.SyncedFingerprint).HasMaxLength(64);
            entity.HasIndex(x => x.TokenHash).IsUnique();
            entity.HasOne<AppUser>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<TutorialMark>(entity =>
        {
            entity.ToTable("tutorial_marks");
            entity.HasKey(x => new { x.UserId, x.Key });
            entity.Property(x => x.Key).HasMaxLength(MyDocs.Shared.Tutorial.TutorialMarks.MaxKeyLength);
            entity.Property(x => x.State).HasMaxLength(10);
            entity.HasOne<AppUser>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<CalendarFeed>(entity =>
        {
            entity.ToTable("calendar_feeds");
            entity.HasKey(x => x.UserId);
            entity.HasIndex(x => x.TokenHash).IsUnique();
            entity.HasOne<AppUser>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<DeviceAuthorization>(entity =>
        {
            entity.ToTable("device_authorizations");
            entity.HasKey(x => x.CodeHash);
            entity.Property(x => x.DeviceName).HasMaxLength(100);
            entity.Property(x => x.RedirectUri).HasMaxLength(200);
            entity.Property(x => x.CodeChallenge).HasMaxLength(100);
            entity.HasOne<AppUser>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<ProcessedMail>(entity =>
        {
            entity.ToTable("processed_mails");
            entity.HasKey(x => x.Hash);
            entity.Property(x => x.Hash).HasMaxLength(64);
        });

        builder.Entity<WebDavSession>(entity =>
        {
            entity.ToTable("webdav_sessions");
            entity.Property(x => x.TokenHash).HasMaxLength(64);
            entity.Property(x => x.FileName).HasMaxLength(255);
            entity.HasIndex(x => x.TokenHash).IsUnique();
            entity.HasIndex(x => x.DocumentId);
            entity.HasOne<Document>().WithMany().HasForeignKey(x => x.DocumentId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne<DocTemplate>().WithMany().HasForeignKey(x => x.TemplateId).OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<AdminAlert>(entity =>
        {
            entity.ToTable("admin_alerts");
            entity.HasKey(x => x.Kind);
            entity.Property(x => x.Kind).HasMaxLength(32);
            entity.Property(x => x.Detail).HasMaxLength(300);
        });

        builder.Entity<BlobText>(entity =>
        {
            entity.ToTable("blob_texts");
            entity.HasKey(x => x.SourceHash);
            entity.Property(x => x.SourceHash).HasMaxLength(64);
            entity.HasOne<Blob>().WithMany().HasForeignKey(x => x.SourceHash).OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<WorkTask>(entity =>
        {
            entity.ToTable("tasks");
            entity.Property(x => x.Kind).HasMaxLength(30);
            entity.Property(x => x.Title).HasMaxLength(200);
            entity.Property(x => x.TitleKey).HasMaxLength(100);
            entity.Property(x => x.RuleKey).HasMaxLength(200);
            entity.Property(x => x.Note).HasMaxLength(4000);
            entity.Property(x => x.Priority).HasMaxLength(20);
            entity.Property(x => x.State).HasMaxLength(20);
            entity.Property(x => x.Outcome).HasMaxLength(30);
            entity.Property(x => x.OutcomeNote).HasMaxLength(2000);
            entity.Property(x => x.Version).IsRowVersion();
            entity.HasIndex(x => new { x.State, x.DueOn });
            entity.HasIndex(x => x.RuleKey);
            // Geht das Dokument endgültig, geht der Vorgang mit: Ohne Dokument wäre er für den ganzen Haushalt sichtbar.
            entity.HasOne<Document>().WithMany().HasForeignKey(x => x.DocumentId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne<Person>().WithMany().HasForeignKey(x => x.ResponsiblePersonId).OnDelete(DeleteBehavior.SetNull);
        });

        builder.Entity<TaskObject>(entity =>
        {
            entity.ToTable("task_objects");
            entity.HasKey(x => new { x.TaskId, x.ObjectId });
            entity.HasIndex(x => x.ObjectId);
            entity.HasOne<WorkTask>().WithMany().HasForeignKey(x => x.TaskId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne<DocObject>().WithMany().HasForeignKey(x => x.ObjectId).OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<Comment>(entity =>
        {
            entity.ToTable("comments");
            entity.Property(x => x.Text).HasMaxLength(4000);
            entity.HasIndex(x => x.TaskId);
            entity.HasIndex(x => x.ObjectId);
            entity.HasOne<WorkTask>().WithMany().HasForeignKey(x => x.TaskId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne<DocObject>().WithMany().HasForeignKey(x => x.ObjectId).OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<AuditEntry>(entity =>
        {
            entity.ToTable("audit_log");
            entity.Property(x => x.Action).HasMaxLength(50);
            entity.Property(x => x.Title).HasMaxLength(200);
            entity.Property(x => x.Ip).HasMaxLength(50);
            entity.Property(x => x.Details).HasMaxLength(500);
            entity.HasIndex(x => x.At);
            entity.HasIndex(x => x.ActorId);
            entity.HasIndex(x => x.OwnerPersonId);
        });

        builder.Entity<SystemSetting>(entity =>
        {
            entity.ToTable("system_settings");
            entity.HasKey(x => x.Key);
            entity.Property(x => x.Key).HasMaxLength(200);
        });

        builder.Entity<MailOutboxEntry>(entity =>
        {
            entity.ToTable("mail_outbox");
            entity.Property(x => x.Recipient).HasMaxLength(254);
            entity.Property(x => x.Language).HasMaxLength(5);
            entity.Property(x => x.Template).HasMaxLength(50);
            entity.Property(x => x.LastError).HasMaxLength(300);
            entity.HasIndex(x => x.NextAttemptAt).HasFilter("sent_at IS NULL AND failed_at IS NULL");
        });
    }

    /// <summary>Suchtext, Volltextindex (german) und Trigramm-Index (25).</summary>
    private static void SearchColumns<T>(Microsoft.EntityFrameworkCore.Metadata.Builders.EntityTypeBuilder<T> entity) where T : class
    {
        entity.Property<NpgsqlTypes.NpgsqlTsVector?>("SearchVector")
            .HasComputedColumnSql("to_tsvector('german', coalesce(search_text, ''))", stored: true);
        entity.HasIndex("SearchVector").HasMethod("gin");
        entity.HasIndex("SearchText").HasMethod("gin").HasOperators("gin_trgm_ops");
    }

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private static Microsoft.EntityFrameworkCore.Storage.ValueConversion.ValueConverter<T, string> Json<T>() where T : new() =>
        new(value => JsonSerializer.Serialize(value, JsonOptions), json => JsonSerializer.Deserialize<T>(json, JsonOptions) ?? new T());

    private static ValueComparer<T> JsonComparer<T>() => new(
        (a, b) => JsonSerializer.Serialize(a, JsonOptions) == JsonSerializer.Serialize(b, JsonOptions),
        value => JsonSerializer.Serialize(value, JsonOptions).GetHashCode(StringComparison.Ordinal),
        value => JsonSerializer.Deserialize<T>(JsonSerializer.Serialize(value, JsonOptions), JsonOptions)!);
}

/// <summary>
/// Kontext außerhalb der laufenden App, etwa für die Rücksicherung: mit denselben Einstellungen wie in Program.cs
/// (snake_case, Identity-Schema Version 3), sonst baut EF Core ein anderes Modell.
/// </summary>
public static class MyDocsDbContextFactory
{
    public static Microsoft.Extensions.DependencyInjection.ServiceProvider CreateServices(string connectionString)
    {
        var services = new Microsoft.Extensions.DependencyInjection.ServiceCollection();
        Microsoft.Extensions.DependencyInjection.LoggingServiceCollectionExtensions.AddLogging(services);
        Configure(services, connectionString);
        services.AddIdentityCore<AppUser>(identity => identity.Stores.SchemaVersion = IdentitySchemaVersions.Version3)
            .AddRoles<IdentityRole<Guid>>()
            .AddEntityFrameworkStores<MyDocsDbContext>();
        return Microsoft.Extensions.DependencyInjection.ServiceCollectionContainerBuilderExtensions.BuildServiceProvider(services);
    }

    /// <summary>Die Datenbank-Einstellungen, gemeinsam für App und Werkzeuge.</summary>
    public static void Configure(Microsoft.Extensions.DependencyInjection.IServiceCollection services, string? connectionString) =>
        Microsoft.Extensions.DependencyInjection.EntityFrameworkServiceCollectionExtensions.AddDbContext<MyDocsDbContext>(services,
            db => db.UseNpgsql(connectionString).UseSnakeCaseNamingConvention());
}
