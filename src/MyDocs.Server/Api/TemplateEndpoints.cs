using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.Net.Http.Headers;
using MyDocs.Server.Data;
using MyDocs.Server.Infrastructure;
using MyDocs.Server.Infrastructure.Audit;
using MyDocs.Server.Infrastructure.Files;
using MyDocs.Server.Infrastructure.Inbox;
using MyDocs.Server.Infrastructure.Objects;
using MyDocs.Server.Infrastructure.Processing;
using MyDocs.Server.Infrastructure.Search;
using MyDocs.Server.Infrastructure.Templates;
using MyDocs.Shared.Audit;
using System.Text;
using MyDocs.Shared.Documents;
using MyDocs.Shared.Markdown;
using MyDocs.Shared.Templates;

namespace MyDocs.Server.Api;

/// <summary>
/// Vorlagen (187–190), Formatkatalog (186) und „Neues Dokument“ (184). Vorlagen sehen alle Angemeldeten, die
/// Haushaltsvorlagen und ihre eigenen privaten; ändern dürfen Mitglieder (188).
/// </summary>
internal static partial class TemplateEndpoints
{
    public static IEndpointRouteBuilder MapTemplateEndpoints(this IEndpointRouteBuilder app, long maxRequestBytes)
    {
        app.MapGet("/api/formats", FormatsAsync).RequireAuthorization();
        app.MapGet("/api/admin/formats", async (MyDocsDbContext db, CancellationToken ct) => TypedResults.Ok(await DocumentSettingsStore.FormatsAsync(db, ct)))
            .RequireAuthorization(Roles.Admin);
        app.MapPut("/api/admin/formats", SaveFormatsAsync).RequireAuthorization(Roles.Admin);

        var group = app.MapGroup("/api/templates").RequireAuthorization();
        group.MapGet("", ListAsync);
        group.MapGet("/recipients", RecipientsAsync);
        group.MapGet("/{id:guid}", GetAsync);
        group.MapGet("/{id:guid}/content", ContentAsync);
        group.MapPost("", CreateAsync).RequireAuthorization(PersonEndpoints.MemberPolicy)
            .DisableAntiforgery().WithMetadata(new RequestSizeLimitAttribute(maxRequestBytes));
        group.MapPost("/{id:guid}/versions", AddVersionAsync).RequireAuthorization(PersonEndpoints.MemberPolicy)
            .DisableAntiforgery().WithMetadata(new RequestSizeLimitAttribute(maxRequestBytes));
        MapEditEndpoints(group);
        group.MapPut("/{id:guid}", UpdateAsync).RequireAuthorization(PersonEndpoints.MemberPolicy);
        group.MapPut("/{id:guid}/hidden", HideAsync).RequireAuthorization(PersonEndpoints.MemberPolicy);
        group.MapDelete("/{id:guid}", DeleteAsync).RequireAuthorization(PersonEndpoints.MemberPolicy);
        group.MapPost("/{id:guid}/restore", RestoreAsync).RequireAuthorization(PersonEndpoints.MemberPolicy);

        app.MapPost("/api/documents/new", NewDocumentAsync).RequireAuthorization(PersonEndpoints.MemberPolicy);
        return app;
    }

    // ----- Formate (186) -----

    private static async Task<IResult> FormatsAsync(ClaimsPrincipal principal, ObjectAccess access, MyDocsDbContext db, CancellationToken ct)
    {
        var caller = await access.CallerAsync(principal, ct);
        var settings = await DocumentSettingsStore.FormatsAsync(db, ct);
        var counts = await TemplateAccess.Visible(db, caller).Where(t => !t.Hidden && t.Kind != TemplateKinds.Layout)
            .GroupBy(t => t.Format).Select(g => new { g.Key, Count = g.Count() }).ToDictionaryAsync(g => g.Key, g => g.Count, ct);
        return TypedResults.Ok(FileFormats.All(settings).Select(f => new FormatDto(f.Extension, f.Name, f.Group, f.EditMode,
            FileFormats.IsVisible(f, settings), f.IsCustom, counts.GetValueOrDefault(f.Extension))).ToList());
    }

    private static async Task<IResult> SaveFormatsAsync(FormatSettingsDto request, ClaimsPrincipal principal, ObjectAccess access, MyDocsDbContext db, AuditLog audit,
        TimeProvider time, CancellationToken ct)
    {
        var custom = new List<CustomFormatDto>();
        foreach (var format in request.Custom)
        {
            var extension = format.Extension.Trim().TrimStart('.').ToLowerInvariant();
            if (!FileFormats.IsValidExtension(extension) || FileFormats.BuiltIn.Any(b => b.Extension == extension || b.TemplateExtensions.Contains(extension))
                || FileFormats.MacroExtensions.Contains(extension) || custom.Any(c => c.Extension == extension))
            {
                return ApiProblems.Of(TemplateErrors.InvalidExtension);
            }

            if (string.IsNullOrWhiteSpace(format.Name) || format.Name.Length > 60)
            {
                return ApiProblems.Of(TemplateErrors.NameRequired);
            }

            custom.Add(new CustomFormatDto(extension, format.Name.Trim(), string.IsNullOrWhiteSpace(format.ContentType) ? null : format.ContentType.Trim()[..Math.Min(format.ContentType.Trim().Length, 100)]));
        }

        // Ein eigenes Format mit Vorlagen bleibt, bis die Vorlagen weg sind.
        var current = await DocumentSettingsStore.FormatsAsync(db, ct);
        var removed = current.Custom.Select(c => c.Extension).Except(custom.Select(c => c.Extension)).ToList();
        if (removed.Count > 0 && await db.Templates.AnyAsync(t => !t.IsDeleted && removed.Contains(t.Format), ct))
        {
            return ApiProblems.Of(TemplateErrors.FormatInUse);
        }

        var visible = request.Visible.Where(v => FileFormats.IsValidExtension(v.Key)).ToDictionary(v => v.Key, v => v.Value);
        var saved = new FormatSettingsDto { Visible = visible, Custom = custom };
        await DocumentSettingsStore.SaveFormatsAsync(db, saved, time.GetUtcNow(), ct);
        await audit.WriteAsync(AuditActions.SettingsChanged, (await access.CallerAsync(principal, ct)).UserId, details: "Formate", ct: ct);
        return TypedResults.Ok(saved);
    }

    // ----- Vorlagen -----

    private static async Task<IResult> ListAsync(string? kind, bool? deleted, ClaimsPrincipal principal, ObjectAccess access, MyDocsDbContext db, CancellationToken ct)
    {
        var caller = await access.CallerAsync(principal, ct);
        var templates = await TemplateAccess.Visible(db, caller, deleted == true).Where(t => kind == null || t.Kind == kind)
            .OrderBy(t => t.BuiltInKey == null).ThenBy(t => t.Name).ToListAsync(ct);
        return TypedResults.Ok(await ToDtosAsync(templates, caller, db, ct));
    }

    private static async Task<IResult> GetAsync(Guid id, ClaimsPrincipal principal, ObjectAccess access, MyDocsDbContext db, CancellationToken ct)
    {
        var caller = await access.CallerAsync(principal, ct);
        return await TemplateAccess.Visible(db, caller).FirstOrDefaultAsync(t => t.Id == id, ct) is { } template
            ? TypedResults.Ok((await ToDtosAsync([template], caller, db, ct))[0])
            : NotFound();
    }

    private static async Task<IResult> ContentAsync(Guid id, int? version, ClaimsPrincipal principal, ObjectAccess access, MyDocsDbContext db, BlobStore blobs,
        HttpResponse response, CancellationToken ct)
    {
        var caller = await access.CallerAsync(principal, ct);
        if (await TemplateAccess.Visible(db, caller).FirstOrDefaultAsync(t => t.Id == id, ct) is null
            || await (version is { } number ? db.TemplateVersions.AsNoTracking().FirstOrDefaultAsync(v => v.TemplateId == id && v.Number == number, ct) : CurrentAsync(db, id, ct)) is not { } file)
        {
            return NotFound();
        }

        var disposition = new ContentDispositionHeaderValue("attachment");
        disposition.SetHttpFileName(file.FileName);
        response.Headers.ContentDisposition = disposition.ToString();
        response.Headers.CacheControl = "private, no-store";
        response.ContentLength = file.Size;
        return TypedResults.Stream(output => blobs.CopyToAsync(file.BlobHash, output, response.HttpContext.RequestAborted), "application/octet-stream");
    }

    /// <summary>Hochladen (Name aus dem Dateinamen). Art und Haushalt/privat kommen aus der Adresse.</summary>
    private static async Task<IResult> CreateAsync(string? kind, bool? household, HttpRequest request, ClaimsPrincipal principal, ObjectAccess access,
        MyDocsDbContext db, BlobStore blobs, IDocumentWorker worker, AuditLog audit, IOptions<MyDocsOptions> options, TimeProvider time, CancellationToken ct)
    {
        var caller = await access.CallerAsync(principal, ct);
        kind ??= TemplateKinds.File;
        if (!TemplateKinds.IsValid(kind))
        {
            return ApiProblems.Of(TemplateErrors.InvalidKind);
        }

        var upload = await DocumentEndpoints.ReadFileAsync(request, blobs, options.Value, ct);
        if (upload.Problem is { } uploadProblem)
        {
            return uploadProblem;
        }

        var settings = await DocumentSettingsStore.FormatsAsync(db, ct);
        var (format, problem) = await CheckUploadAsync(upload, kind, null, settings, blobs, ct);
        if (problem is not null)
        {
            await DiscardAsync(db, blobs, upload.Hash, ct);
            return problem;
        }

        var now = time.GetUtcNow();
        var template = new DocTemplate
        {
            Id = Guid.CreateVersion7(),
            Kind = kind,
            Name = DocumentEndpoints.TitleFrom(upload.FileName),
            Format = format!.Extension,
            OwnerPersonId = household == false ? caller.PersonId : null,
            CreatedAt = now,
            CreatedBy = caller.UserId,
            UpdatedAt = now,
        };
        db.Templates.Add(template);
        var version = await NewVersionAsync(db, blobs, template.Id, 1, upload, caller.UserId, now, ct);
        await CheckLayoutAsync(template, version, worker, blobs, now, ct);
        audit.Add(AuditActions.TemplateCreated, caller.UserId, template.OwnerPersonId, title: template.Name, details: upload.FileName);
        await db.SaveChangesAsync(ct);
        return TypedResults.Ok((await ToDtosAsync([template], caller, db, ct))[0]);
    }

    private static async Task<IResult> AddVersionAsync(Guid id, HttpRequest request, ClaimsPrincipal principal, ObjectAccess access,
        MyDocsDbContext db, BlobStore blobs, IDocumentWorker worker, AuditLog audit, IOptions<MyDocsOptions> options, TimeProvider time, CancellationToken ct)
    {
        var caller = await access.CallerAsync(principal, ct);
        if (await TemplateAccess.Visible(db, caller).FirstOrDefaultAsync(t => t.Id == id, ct) is not { } template)
        {
            return NotFound();
        }

        if (!TemplateAccess.CanEdit(template, caller))
        {
            return Forbidden();
        }

        var upload = await DocumentEndpoints.ReadFileAsync(request, blobs, options.Value, ct);
        if (upload.Problem is { } uploadProblem)
        {
            return uploadProblem;
        }

        var (_, problem) = await CheckUploadAsync(upload, template.Kind, template.Format, await DocumentSettingsStore.FormatsAsync(db, ct), blobs, ct);
        if (problem is not null)
        {
            await DiscardAsync(db, blobs, upload.Hash, ct);
            return problem;
        }

        await AppendAsync(template, upload, caller.UserId, db, blobs, worker, audit, time.GetUtcNow(), ct);
        await db.SaveChangesAsync(ct);
        return TypedResults.Ok((await ToDtosAsync([template], caller, db, ct))[0]);
    }

    private static async Task<IResult> UpdateAsync(Guid id, TemplateUpdateRequest request, ClaimsPrincipal principal, ObjectAccess access,
        MyDocsDbContext db, AuditLog audit, TimeProvider time, CancellationToken ct)
    {
        var caller = await access.CallerAsync(principal, ct);
        if (await TemplateAccess.Visible(db, caller).FirstOrDefaultAsync(t => t.Id == id, ct) is not { } template)
        {
            return NotFound();
        }

        if (!TemplateAccess.CanEdit(template, caller))
        {
            return Forbidden();
        }

        if (string.IsNullOrWhiteSpace(request.Name) || request.Name.Length > 200)
        {
            return ApiProblems.Of(TemplateErrors.NameRequired);
        }

        if (!(await DocumentSettingsStore.KindsAsync(db, ct)).CanAssign(request.DocumentKind, template.DocumentKind))
        {
            return ApiProblems.Of(TemplateErrors.InvalidKind);
        }

        if (request.LayoutTemplateId is { } layoutId
            && (template.Kind != TemplateKinds.Chapter || !await TemplateAccess.Visible(db, caller).AnyAsync(t => t.Id == layoutId && t.Kind == TemplateKinds.Layout, ct)))
        {
            return ApiProblems.Of(TemplateErrors.InvalidLayout);
        }

        // Von privat zu Haushalt und zurück: nur die eigene Vorlage; mitgelieferte gehören immer dem Haushalt.
        var owner = request.Household || template.BuiltInKey is not null ? null : caller.PersonId;
        if (owner != template.OwnerPersonId && template.OwnerPersonId is not null && template.OwnerPersonId != caller.PersonId)
        {
            return Forbidden();
        }

        if (template.BuiltInKey is null || !request.KeepBuiltInName)
        {
            template.Name = request.Name.Trim();
            template.Renamed = template.BuiltInKey is not null;
        }

        template.Description = string.IsNullOrWhiteSpace(request.Description) ? null : request.Description.Trim()[..Math.Min(request.Description.Trim().Length, 1000)];
        template.DocumentKind = request.DocumentKind;
        template.OwnerPersonId = owner;
        template.LayoutTemplateId = template.Kind == TemplateKinds.Chapter ? request.LayoutTemplateId : null;
        template.Customized |= template.BuiltInKey is not null && db.ChangeTracker.HasChanges();
        template.UpdatedAt = time.GetUtcNow();
        audit.Add(AuditActions.TemplateChanged, caller.UserId, template.OwnerPersonId, title: template.Name);
        await db.SaveChangesAsync(ct);
        return TypedResults.Ok((await ToDtosAsync([template], caller, db, ct))[0]);
    }

    private static async Task<IResult> HideAsync(Guid id, TemplateHiddenRequest request, ClaimsPrincipal principal, ObjectAccess access,
        MyDocsDbContext db, TimeProvider time, CancellationToken ct)
    {
        var caller = await access.CallerAsync(principal, ct);
        if (await TemplateAccess.Visible(db, caller).FirstOrDefaultAsync(t => t.Id == id, ct) is not { } template)
        {
            return NotFound();
        }

        if (!TemplateAccess.CanEdit(template, caller))
        {
            return Forbidden();
        }

        template.Hidden = request.Hidden;
        template.UpdatedAt = time.GetUtcNow();
        await db.SaveChangesAsync(ct);
        return TypedResults.Ok((await ToDtosAsync([template], caller, db, ct))[0]);
    }

    private static async Task<IResult> DeleteAsync(Guid id, ClaimsPrincipal principal, ObjectAccess access, MyDocsDbContext db, AuditLog audit,
        TimeProvider time, CancellationToken ct)
    {
        var caller = await access.CallerAsync(principal, ct);
        if (await TemplateAccess.Visible(db, caller).FirstOrDefaultAsync(t => t.Id == id, ct) is not { } template)
        {
            return NotFound();
        }

        if (!TemplateAccess.CanEdit(template, caller))
        {
            return Forbidden();
        }

        if (template.BuiltInKey is not null)
        {
            return ApiProblems.Of(TemplateErrors.BuiltIn);
        }

        // Gelöschte Vorlagen bleiben in der Datenbank: Fassungen von Kapiteldokumenten verweisen auf ihre Versionen (189).
        template.IsDeleted = true;
        template.DeletedAt = time.GetUtcNow();
        audit.Add(AuditActions.TemplateDeleted, caller.UserId, template.OwnerPersonId, title: template.Name);
        await db.SaveChangesAsync(ct);
        return TypedResults.NoContent();
    }

    /// <summary>Aus dem Papierkorb zurück (259).</summary>
    private static async Task<IResult> RestoreAsync(Guid id, ClaimsPrincipal principal, ObjectAccess access, MyDocsDbContext db, AuditLog audit, CancellationToken ct)
    {
        var caller = await access.CallerAsync(principal, ct);
        if (await TemplateAccess.Visible(db, caller, deleted: true).FirstOrDefaultAsync(t => t.Id == id, ct) is not { } template)
        {
            return NotFound();
        }

        if (!TemplateAccess.CanEdit(template, caller))
        {
            return Forbidden();
        }

        template.IsDeleted = false;
        template.DeletedAt = null;
        audit.Add(AuditActions.TemplateRestored, caller.UserId, template.OwnerPersonId, title: template.Name);
        await db.SaveChangesAsync(ct);
        return TypedResults.Ok((await ToDtosAsync([template], caller, db, ct))[0]);
    }

    /// <summary>Kontakte, die der Aufrufer sieht; vorgeschlagen sind die, auf die ein Verweisfeld des Eintrags zeigt (202).</summary>
    private static async Task<IResult> RecipientsAsync(Guid? objectId, ClaimsPrincipal principal, ObjectAccess access, MyDocsDbContext db, CancellationToken ct)
    {
        var caller = await access.CallerAsync(principal, ct);
        var suggested = new HashSet<Guid>();
        if (objectId is { } id && await access.Visible(caller).FirstOrDefaultAsync(o => o.Id == id, ct) is { } item)
        {
            foreach (var value in item.Fields.Values)
            {
                if (Guid.TryParse(value, out var reference))
                {
                    suggested.Add(reference);
                }
            }
        }

        var contacts = await access.Visible(caller).Where(o => o.TypeKey == "contact").ToListAsync(ct);
        return TypedResults.Ok(contacts
            .Select(c => new RecipientDto(c.Id, ContactName(c), c.Fields.GetValueOrDefault("address"), suggested.Contains(c.Id)))
            .OrderByDescending(r => r.Suggested).ThenBy(r => r.Name, StringComparer.CurrentCultureIgnoreCase).ToList());
    }

    private static string ContactName(DocObject contact)
    {
        var name = contact.Fields.GetValueOrDefault("name");
        var company = contact.Fields.GetValueOrDefault("company");
        return !string.IsNullOrWhiteSpace(company) && !string.IsNullOrWhiteSpace(name) && !string.Equals(company, name, StringComparison.OrdinalIgnoreCase)
            ? $"{company}, {name}"
            : !string.IsNullOrWhiteSpace(company) ? company : !string.IsNullOrWhiteSpace(name) ? name : contact.Title;
    }

    // ----- Neues Dokument (184) -----

    private static async Task<IResult> NewDocumentAsync(NewDocumentRequest request, ClaimsPrincipal principal, ObjectAccess access, MyDocsDbContext db,
        BlobStore blobs, ProcessingScheduler processing, AuditLog audit, TimeProvider time, CancellationToken ct)
    {
        var caller = await access.CallerAsync(principal, ct);
        if (string.IsNullOrWhiteSpace(request.Title) || request.Title.Trim().Length > 200)
        {
            return ApiProblems.Of(TemplateErrors.TitleRequired);
        }

        if (await TemplateAccess.Visible(db, caller).FirstOrDefaultAsync(t => t.Id == request.TemplateId && t.Kind != TemplateKinds.Layout, ct) is not { } template
            || await CurrentAsync(db, template.Id, ct) is not { } version)
        {
            return NotFound();
        }

        // Die Art der Vorlage setzt sie auch, wenn sie inzwischen deaktiviert ist (253).
        if (!(await DocumentSettingsStore.KindsAsync(db, ct)).CanAssign(request.Kind, template.DocumentKind))
        {
            return ApiProblems.Of(TemplateErrors.InvalidKind);
        }

        DocObject? item = null;
        if (request.ObjectId is { } objectId)
        {
            item = await access.Visible(caller).FirstOrDefaultAsync(o => o.Id == objectId, ct);
            if (item is null)
            {
                return ApiProblems.Of(DocumentErrors.NotFound, StatusCodes.Status404NotFound);
            }

            if (!await access.CanEditAsync(caller, item, ct))
            {
                return ApiProblems.Of(DocumentErrors.Forbidden, StatusCodes.Status403Forbidden);
            }
        }
        else if (caller.PersonId is null)
        {
            return ApiProblems.Of(DocumentErrors.NeedsObject);
        }

        var settings = await DocumentSettingsStore.FormatsAsync(db, ct);
        var format = FileFormats.Find(template.Format, settings) ?? FileFormats.ForTemplate(version.FileName, settings);
        if (format is null)
        {
            return ApiProblems.Of(TemplateErrors.UnknownFormat);
        }

        var title = request.Title.Trim();
        var now = time.GetUtcNow();
        var date = request.DocumentDate ?? DateOnly.FromDateTime(now.UtcDateTime);
        var values = await ValuesAsync(request, title, date, caller, item, access, db, ct);
        // Die Nummer (234) schon vor dem Anlegen, damit {{Dokumentnummer}} in der Datei steht.
        var number = await DocumentNumberSequence.NextAsync(db, ct);
        values["Dokumentnummer"] = DocumentNumbers.Format(number);

        using var buffer = new MemoryStream();
        await blobs.CopyToAsync(version.BlobHash, buffer, ct);
        var templateExtension = FileFormats.ExtensionOf(version.FileName);
        var content = OfficeFiles.ToDocument(buffer.ToArray(), templateExtension);
        if (format.Extension == "md")
        {
            content = Encoding.UTF8.GetBytes(ChapterDocument(content, title, template, request, values));
        }
        else if (OfficeFiles.SupportsPlaceholders(format.Extension))
        {
            content = OfficeFiles.FillPlaceholders(content, format.Extension, values.Resolve);
        }

        var fileName = $"{SafeFileName(title)}.{format.Extension}";
        var (hash, size) = await blobs.StoreAsync(new MemoryStream(content), long.MaxValue, ct);
        var document = new Document
        {
            Id = Guid.CreateVersion7(),
            Number = number,
            Title = title,
            Kind = request.Kind ?? template.DocumentKind,
            DocumentDate = request.DocumentDate,
            CreatedAt = now,
            CreatedBy = caller.UserId,
            UpdatedAt = now,
            Source = DocumentSources.Template,
            SourceDetail = template.BuiltInKey is null || template.Renamed ? template.Name : null,
            InInbox = item is null,
            InboxPersonId = item is null ? caller.PersonId : null,
        };
        db.Documents.Add(document);
        if (item is not null)
        {
            db.DocumentObjects.Add(new DocumentObject { DocumentId = document.Id, ObjectId = item.Id });
        }

        db.DocumentVersions.Add(DocumentEndpoints.Version(document.Id, 1, new DocumentEndpoints.Upload(fileName, format.ContentType, hash, size, null) { OriginalName = null }, caller.UserId, now));
        await processing.EnqueueAsync(hash, fileName, ct);
        document.ContentText = await processing.TextAsync(hash, ct);
        await SearchIndex.UpdateAsync(db, document, ct);
        audit.Add(AuditActions.DocumentCreated, caller.UserId, item?.OwnerPersonId ?? (item is null ? caller.PersonId : null), item?.Id, document.Id, document.Title,
            $"{template.Name} ({version.Number})");
        await db.SaveChangesAsync(ct);
        return TypedResults.Ok(await DocumentEndpoints.ToDtoAsync(document, caller, access, db, ct));
    }

    private static async Task<PlaceholderValues> ValuesAsync(NewDocumentRequest request, string title, DateOnly date, Caller caller, DocObject? item,
        ObjectAccess access, MyDocsDbContext db, CancellationToken ct)
    {
        var values = new PlaceholderValues
        {
            ["Titel"] = title,
            ["Datum"] = PlaceholderValues.FormatDate(date),
            ["Fassung"] = "1",
        };
        values["Autor"] = await db.Users.Where(u => u.Id == caller.UserId).Select(u => u.DisplayName).FirstOrDefaultAsync(ct);
        var sender = await db.Persons.FirstOrDefaultAsync(p => p.Id == (request.SenderPersonId ?? caller.PersonId), ct);
        values.SetSender(sender?.DisplayName, sender?.Address);

        string? recipientName = request.RecipientName?.Trim(), recipientAddress = request.RecipientAddress?.Trim();
        if (request.RecipientObjectId is { } recipientId && await access.Visible(caller).FirstOrDefaultAsync(o => o.Id == recipientId && o.TypeKey == "contact", ct) is { } contact)
        {
            recipientName = string.IsNullOrWhiteSpace(recipientName) ? ContactName(contact) : recipientName;
            recipientAddress = string.IsNullOrWhiteSpace(recipientAddress) ? contact.Fields.GetValueOrDefault("address") : recipientAddress;
        }

        values.SetRecipient(string.IsNullOrWhiteSpace(recipientName) ? null : recipientName, string.IsNullOrWhiteSpace(recipientAddress) ? null : recipientAddress);
        if (item is not null)
        {
            await values.SetEntryAsync(db, item, ct);
        }

        // Der Betreff darf selbst Platzhalter enthalten, etwa die Versicherungsnummer.
        values["Betreff"] = OfficeFiles.ReplaceInText(string.IsNullOrWhiteSpace(request.Subject) ? title : request.Subject.Trim(), values.Resolve);
        return values;
    }

    /// <summary>
    /// Kapiteldokument aus einer Kapitelvorlage (191): myDocs schreibt die Datei selbst, mit dem gewählten Titel, der
    /// Layoutvorlage der Kapitelvorlage und den Briefangaben. Platzhalter im Text bleiben stehen; sie füllt jede
    /// Fassung im PDF (201).
    /// </summary>
    private static string ChapterDocument(byte[] template, string title, DocTemplate source, NewDocumentRequest request, PlaceholderValues values)
    {
        var text = Encoding.UTF8.GetString(template);
        var file = ChapterMarkdown.Read(text, title);
        var letter = file.Front.Letter;
        if (file.Front.Settings?.LetterMode == true || letter is not null || text.Contains("{{Absender", StringComparison.Ordinal) || text.Contains("{{Empfänger", StringComparison.Ordinal)
            || request.RecipientObjectId is not null || !string.IsNullOrWhiteSpace(request.RecipientName) || !string.IsNullOrWhiteSpace(request.Subject))
        {
            letter = new LetterDto
            {
                SenderName = values["Absender.Name"],
                SenderAddress = values["Absender.Adresse"],
                RecipientName = values["Empfänger.Name"],
                RecipientAddress = values["Empfänger.Adresse"],
                Subject = string.IsNullOrWhiteSpace(request.Subject) ? letter?.Subject : request.Subject.Trim(),
            };
        }

        var front = file.Front with
        {
            LayoutTemplateId = file.Front.LayoutTemplateId ?? source.LayoutTemplateId,
            LayoutVersion = null,
            Letter = letter,
            History = [],
            Related = [],
        };
        return ChapterMarkdown.Write(title, front, file.Chapters);
    }

    // ----- Hilfen -----

    /// <summary>Format und Inhalt prüfen: passende Endung, keine Makros (189), Layoutvorlagen nur Word, Kapitelvorlagen nur Markdown.</summary>
    internal static async Task<(FileFormat? Format, IResult? Problem)> CheckUploadAsync(DocumentEndpoints.Upload upload, string kind, string? requiredFormat,
        FormatSettingsDto settings, BlobStore blobs, CancellationToken ct)
    {
        var extension = FileFormats.ExtensionOf(upload.FileName);
        if (FileFormats.MacroExtensions.Contains(extension))
        {
            return (null, ApiProblems.Of(TemplateErrors.Macros));
        }

        var format = FileFormats.ForTemplate(upload.FileName, settings);
        if (format is null)
        {
            return (null, ApiProblems.Of(TemplateErrors.UnknownFormat));
        }

        var allowed = kind switch
        {
            TemplateKinds.Layout => format.Extension == "docx",
            TemplateKinds.Chapter => format.Extension == "md",
            _ => true,
        };
        if (!allowed || (requiredFormat is not null && requiredFormat != format.Extension))
        {
            return (null, ApiProblems.Of(TemplateErrors.WrongFormat));
        }

        using var buffer = new MemoryStream();
        await blobs.CopyToAsync(upload.Hash, buffer, ct);
        return MacroCheck.HasMacros(buffer.ToArray(), upload.FileName) ? (null, ApiProblems.Of(TemplateErrors.Macros)) : (format, null);
    }

    private static async Task<DocTemplateVersion> NewVersionAsync(MyDocsDbContext db, BlobStore blobs, Guid templateId, int number, DocumentEndpoints.Upload upload,
        Guid user, DateTimeOffset now, CancellationToken ct)
    {
        using var buffer = new MemoryStream();
        await blobs.CopyToAsync(upload.Hash, buffer, ct);
        var version = new DocTemplateVersion
        {
            Id = Guid.CreateVersion7(),
            TemplateId = templateId,
            Number = number,
            BlobHash = upload.Hash,
            FileName = upload.FileName,
            Size = upload.Size,
            Placeholders = [.. OfficeFiles.FindPlaceholders(buffer.ToArray(), FileFormats.ExtensionOf(upload.FileName))],
            CreatedAt = now,
            CreatedBy = user,
        };
        db.TemplateVersions.Add(version);
        return version;
    }

    /// <summary>Layoutvorlage prüfen (203, 223): Probe-PDF und Schriften im Worker, fehlende Formatvorlagen, {{Inhalt}}, Rahmen.</summary>
    private static async Task CheckLayoutAsync(DocTemplate template, DocTemplateVersion version, IDocumentWorker worker, BlobStore blobs, DateTimeOffset now, CancellationToken ct)
    {
        if (template.Kind != TemplateKinds.Layout)
        {
            return;
        }

        using var buffer = new MemoryStream();
        await blobs.CopyToAsync(version.BlobHash, buffer, ct);
        version.Check = Infrastructure.Pdf.LayoutCheck.Serialize(await Infrastructure.Pdf.LayoutCheck.RunAsync(buffer.ToArray(), worker, blobs, now, ct));
    }

    /// <summary>Abgelehnte Datei: den Verweis auf den eben gespeicherten Blob zurücknehmen.</summary>
    internal static async Task DiscardAsync(MyDocsDbContext db, BlobStore blobs, string hash, CancellationToken ct)
    {
        var unused = await blobs.ReleaseAsync(new Dictionary<string, int> { [hash] = 1 }, ct);
        await db.SaveChangesAsync(ct);
        foreach (var file in unused)
        {
            blobs.Delete(file);
        }
    }

    internal static Task<DocTemplateVersion?> CurrentAsync(MyDocsDbContext db, Guid templateId, CancellationToken ct) =>
        db.TemplateVersions.AsNoTracking().Where(v => v.TemplateId == templateId).OrderByDescending(v => v.Number).FirstOrDefaultAsync(ct);

    private static async Task<List<TemplateDto>> ToDtosAsync(List<DocTemplate> templates, Caller caller, MyDocsDbContext db, CancellationToken ct)
    {
        var ids = templates.Select(t => t.Id).ToList();
        var versions = (await db.TemplateVersions.AsNoTracking().Where(v => ids.Contains(v.TemplateId)).ToListAsync(ct))
            .GroupBy(v => v.TemplateId).ToDictionary(g => g.Key, g => g.MaxBy(v => v.Number)!);
        var owners = templates.Where(t => t.OwnerPersonId is not null).Select(t => t.OwnerPersonId!.Value).Distinct().ToList();
        var names = await db.Persons.Where(p => owners.Contains(p.Id)).ToDictionaryAsync(p => p.Id, p => p.DisplayName, ct);
        var defaultLayout = (await DocumentSettingsStore.ReadAsync<PdfDefaultsDto>(db, Infrastructure.Pdf.RenditionService.DefaultsKey, ct))?.DefaultLayoutId;
        return [.. templates.Where(t => versions.ContainsKey(t.Id)).Select(t =>
            TemplateAccess.ToDto(t, versions[t.Id], caller, t.OwnerPersonId is { } owner ? names.GetValueOrDefault(owner) : null) with
            {
                IsDefaultLayout = t.Kind == TemplateKinds.Layout && (defaultLayout is { } d ? d == t.Id : t.BuiltInKey == Infrastructure.Pdf.RenditionService.StandardLayoutKey),
            })];
    }

    internal static string SafeFileName(string title) => FileFormats.SafeFileName(title);

    private static IResult NotFound() => ApiProblems.Of(TemplateErrors.NotFound, StatusCodes.Status404NotFound);

    private static IResult Forbidden() => ApiProblems.Of(TemplateErrors.Forbidden, StatusCodes.Status403Forbidden);
}
