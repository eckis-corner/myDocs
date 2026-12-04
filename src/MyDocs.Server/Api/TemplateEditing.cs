using System.Globalization;
using System.Security.Claims;
using System.Text;
using Microsoft.EntityFrameworkCore;
using MyDocs.Server.Data;
using MyDocs.Server.Infrastructure;
using MyDocs.Server.Infrastructure.Audit;
using MyDocs.Server.Infrastructure.Files;
using MyDocs.Server.Infrastructure.Objects;
using MyDocs.Server.Infrastructure.Processing;
using MyDocs.Server.Infrastructure.Templates;
using MyDocs.Shared.Audit;
using MyDocs.Shared.Documents;
using MyDocs.Shared.Markdown;
using MyDocs.Shared.Templates;

namespace MyDocs.Server.Api;

/// <summary>Vorlagen bearbeiten (264): Versionen ansehen und wiederherstellen, Inhalt im Editor, mitgelieferte zurücksetzen.</summary>
internal static partial class TemplateEndpoints
{
    private static void MapEditEndpoints(RouteGroupBuilder group)
    {
        group.MapGet("/{id:guid}/versions", VersionsAsync);
        group.MapPost("/{id:guid}/versions/{number:int}/restore", RestoreVersionAsync).RequireAuthorization(PersonEndpoints.MemberPolicy);
        group.MapGet("/{id:guid}/editor", EditorAsync).RequireAuthorization(PersonEndpoints.MemberPolicy);
        group.MapPut("/{id:guid}/editor", SaveEditorAsync).RequireAuthorization(PersonEndpoints.MemberPolicy);
        group.MapPost("/{id:guid}/reset", ResetAsync).RequireAuthorization(PersonEndpoints.MemberPolicy);
    }

    private static async Task<IResult> VersionsAsync(Guid id, ClaimsPrincipal principal, ObjectAccess access, MyDocsDbContext db, CancellationToken ct)
    {
        var caller = await access.CallerAsync(principal, ct);
        if (!await TemplateAccess.Visible(db, caller).AnyAsync(t => t.Id == id, ct))
        {
            return NotFound();
        }

        return TypedResults.Ok(await (from v in db.TemplateVersions
                                      join u in db.Users on v.CreatedBy equals u.Id into users
                                      from user in users.DefaultIfEmpty()
                                      where v.TemplateId == id
                                      orderby v.Number descending
                                      select new TemplateVersionDto(v.Number, v.FileName, v.Size, v.CreatedAt, user != null ? user.DisplayName : null)).ToListAsync(ct));
    }

    /// <summary>Eine frühere Version wird zur neuesten; die dazwischen bleiben.</summary>
    private static async Task<IResult> RestoreVersionAsync(Guid id, int number, ClaimsPrincipal principal, ObjectAccess access, MyDocsDbContext db, BlobStore blobs,
        IDocumentWorker worker, AuditLog audit, CancellationToken ct)
    {
        var caller = await access.CallerAsync(principal, ct);
        var (template, problem) = await EditableAsync(id, caller, db, ct);
        if (template is null)
        {
            return problem!;
        }

        if (await db.TemplateVersions.AsNoTracking().FirstOrDefaultAsync(v => v.TemplateId == id && v.Number == number, ct) is not { } old)
        {
            return NotFound();
        }

        using var content = new MemoryStream();
        await blobs.CopyToAsync(old.BlobHash, content, ct);
        await AppendAsync(template, await StoreAsync(content.ToArray(), old.FileName, blobs, ct), caller.UserId, db, blobs, worker, audit, access.Now, ct);
        await db.SaveChangesAsync(ct);
        return TypedResults.Ok((await ToDtosAsync([template], caller, db, ct))[0]);
    }

    private static async Task<IResult> EditorAsync(Guid id, ClaimsPrincipal principal, ObjectAccess access, MyDocsDbContext db, BlobStore blobs, CancellationToken ct)
    {
        var caller = await access.CallerAsync(principal, ct);
        var (template, problem) = await EditableAsync(id, caller, db, ct);
        if (template is null)
        {
            return problem!;
        }

        var version = (await CurrentAsync(db, id, ct))!;
        return DocumentEndpoints.EditModeOf(version.FileName) is EditModes.Chapters or EditModes.Text
            ? TypedResults.Ok(await ContentDtoAsync(template, version, blobs, ct))
            : ApiProblems.Of(TemplateErrors.NotEditable);
    }

    /// <summary>Inhalt aus dem Editor als neue Version. Hat inzwischen jemand gespeichert, meldet der Server das einmal.</summary>
    private static async Task<IResult> SaveEditorAsync(Guid id, TemplateContentDto request, ClaimsPrincipal principal, ObjectAccess access, MyDocsDbContext db,
        BlobStore blobs, IDocumentWorker worker, AuditLog audit, CancellationToken ct)
    {
        var caller = await access.CallerAsync(principal, ct);
        var (template, problem) = await EditableAsync(id, caller, db, ct);
        if (template is null)
        {
            return problem!;
        }

        var current = (await CurrentAsync(db, id, ct))!;
        string text;
        switch (DocumentEndpoints.EditModeOf(current.FileName))
        {
            case EditModes.Chapters when request.Chapters is { } chapters:
                if (ChapterEndpoints.Validate(new ChapterSaveRequest(request.Title, request.Front, chapters)) is { } invalid)
                {
                    return invalid;
                }

                text = ChapterMarkdown.Write(request.Title.Trim(), request.Front, chapters);
                break;
            case EditModes.Text when request.Text is not null:
                if (request.Text.Length > ChapterRules.MaxTextLength)
                {
                    return ApiProblems.Of(ChapterErrors.TooLong);
                }

                text = request.Text;
                break;
            default:
                return ApiProblems.Of(TemplateErrors.NotEditable);
        }

        if (request.Version != current.Number)
        {
            return ApiProblems.Of(TemplateErrors.Changed, StatusCodes.Status409Conflict);
        }

        var upload = await StoreAsync(Encoding.UTF8.GetBytes(text), current.FileName, blobs, ct);
        if (upload.Hash == current.BlobHash)
        {
            await DiscardAsync(db, blobs, upload.Hash, ct);
            return TypedResults.Ok(await ContentDtoAsync(template, current, blobs, ct));
        }

        var version = await AppendAsync(template, upload, caller.UserId, db, blobs, worker, audit, access.Now, ct);
        await db.SaveChangesAsync(ct);
        return TypedResults.Ok(await ContentDtoAsync(template, version, blobs, ct));
    }

    /// <summary>Mitgelieferte Vorlage auf den aktuellen Stand von myDocs: Inhalt als neue Version, Name und Angaben wie am Anfang.</summary>
    private static async Task<IResult> ResetAsync(Guid id, ClaimsPrincipal principal, ObjectAccess access, MyDocsDbContext db, BlobStore blobs, IDocumentWorker worker,
        AuditLog audit, CancellationToken ct)
    {
        var caller = await access.CallerAsync(principal, ct);
        var (template, problem) = await EditableAsync(id, caller, db, ct);
        if (template is null)
        {
            return problem!;
        }

        if (BuiltInTemplates.Find(template.BuiltInKey) is not { } definition)
        {
            return NotFound();
        }

        template.Name = Path.GetFileNameWithoutExtension(definition.FileName);
        template.Renamed = false;
        template.Customized = false;
        template.Description = null;
        template.DocumentKind = definition.DocumentKind;
        template.PdfSettings = null;
        template.BuiltInRevision = definition.Revision;
        template.LayoutTemplateId = definition.LayoutKey is { } key ? await db.Templates.Where(t => t.BuiltInKey == key).Select(t => (Guid?)t.Id).FirstOrDefaultAsync(ct) : null;
        // Ohne Person: die Version gilt als mitgeliefert, spätere Revisionen kommen wieder von selbst.
        var upload = await StoreAsync(definition.Content(), definition.FileName, blobs, ct);
        await AppendAsync(template, upload, Guid.Empty, db, blobs, worker, audit, access.Now, ct, caller.UserId);
        await db.SaveChangesAsync(ct);
        return TypedResults.Ok((await ToDtosAsync([template], caller, db, ct))[0]);
    }

    private static async Task<(DocTemplate? Template, IResult? Problem)> EditableAsync(Guid id, Caller caller, MyDocsDbContext db, CancellationToken ct) =>
        await TemplateAccess.Visible(db, caller).FirstOrDefaultAsync(t => t.Id == id, ct) is not { } template ? (null, NotFound())
        : TemplateAccess.CanEdit(template, caller) ? (template, null)
        : (null, Forbidden());

    private static async Task<TemplateContentDto> ContentDtoAsync(DocTemplate template, DocTemplateVersion version, BlobStore blobs, CancellationToken ct)
    {
        var text = await ChapterEndpoints.ReadTextAsync(blobs, version.BlobHash, ct);
        if (DocumentEndpoints.EditModeOf(version.FileName) != EditModes.Chapters)
        {
            return new TemplateContentDto(version.Number, template.Name, text);
        }

        var file = ChapterMarkdown.Read(text, template.Name);
        return new TemplateContentDto(version.Number, file.Title, null) { Front = file.Front, Chapters = file.Chapters, Warnings = file.Warnings };
    }

    private static async Task<DocumentEndpoints.Upload> StoreAsync(byte[] content, string fileName, BlobStore blobs, CancellationToken ct)
    {
        var (hash, size) = await blobs.StoreAsync(new MemoryStream(content), long.MaxValue, ct);
        return new DocumentEndpoints.Upload(fileName, "application/octet-stream", hash, size, null);
    }

    /// <summary>Nächste Version einer Vorlage samt Prüfung des Layouts und Eintrag im Protokoll; speichern muss der Aufrufer.</summary>
    internal static async Task<DocTemplateVersion> AppendAsync(DocTemplate template, DocumentEndpoints.Upload upload, Guid author, MyDocsDbContext db, BlobStore blobs,
        IDocumentWorker worker, AuditLog audit, DateTimeOffset now, CancellationToken ct, Guid? actor = null)
    {
        var number = await db.TemplateVersions.Where(v => v.TemplateId == template.Id).MaxAsync(v => v.Number, ct) + 1;
        var version = await NewVersionAsync(db, blobs, template.Id, number, upload, author, now, ct);
        await CheckLayoutAsync(template, version, worker, blobs, now, ct);
        template.UpdatedAt = now;
        audit.Add(AuditActions.TemplateChanged, actor ?? author, template.OwnerPersonId, title: template.Name,
            details: $"{number.ToString(CultureInfo.InvariantCulture)}: {upload.FileName}");
        return version;
    }
}
