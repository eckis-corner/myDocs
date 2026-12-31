using System.Collections.Concurrent;
using System.Text;
using MyDocs.Server.Infrastructure.Processing;

namespace MyDocs.Tests;

/// <summary>
/// Attrappe des Workers: „OCR“ setzt eine Kennung vor den Inhalt, „Text“ liefert den Inhalt nach der Kennung zurück.
/// Inhalte mit SCAN haben keine Textebene, Inhalte mit REJECT lehnt die PDF-Erzeugung ab.
/// </summary>
public sealed class FakeWorker : IDocumentWorker
{
    public const string OcrMarker = "%PDF-1.7 OCR\n";

    public static readonly byte[] PngSignature = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];

    public bool IsConfigured { get; set; } = true;

    /// <summary>Wie ein gestoppter Container: Jede Anfrage scheitert.</summary>
    public bool Unavailable { get; set; }

    public ConcurrentQueue<string> Calls { get; } = new();

    private volatile TaskCompletionSource _released = CompletedRelease();

    private static TaskCompletionSource CompletedRelease()
    {
        var released = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        released.SetResult();
        return released;
    }

    /// <summary>
    /// Hält jede Anfrage an, bis das Ergebnis verworfen wird. Der Verarbeitungsdienst des Servers läuft gleich nach dem
    /// Hochladen los; so prüfen Tests verlässlich den Zustand vor der Verarbeitung.
    /// </summary>
    public IDisposable Hold()
    {
        var released = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _released = released;
        return new Release(() =>
        {
            _released = CompletedRelease();
            released.TrySetResult();
        });
    }

    private sealed class Release(Action release) : IDisposable
    {
        public void Dispose() => release();
    }

    public async Task<T> PdfAsync<T>(WorkerInput input, string source, string extension, Func<Stream, Task<T>> consume, CancellationToken ct)
    {
        var text = await EnterAsync($"pdf:{source}:{extension}", input, ct);
        if (text.Contains("REJECT", StringComparison.Ordinal))
        {
            throw new WorkerRejectedException("ocrmypdf (2): kaputt");
        }

        return await consume(new MemoryStream(Encoding.UTF8.GetBytes(OcrMarker + text.Replace("SCAN", string.Empty, StringComparison.Ordinal))));
    }

    public async Task<string> TextAsync(WorkerInput pdf, CancellationToken ct)
    {
        var text = await EnterAsync("text", pdf, ct);
        return text.StartsWith(OcrMarker, StringComparison.Ordinal) ? text[OcrMarker.Length..] + "\f"
            : text.Contains("SCAN", StringComparison.Ordinal) ? "\f"
            : text + "\f";
    }

    public async Task<T> ThumbnailAsync<T>(WorkerInput pdf, Func<Stream, Task<T>> consume, CancellationToken ct)
    {
        var text = await EnterAsync("thumbnail", pdf, ct);
        return await consume(new MemoryStream([.. PngSignature, .. Encoding.UTF8.GetBytes(text[..Math.Min(text.Length, 40)])]));
    }

    public const string StampMarker = "\n[ENTWURF]";

    /// <summary>„Stempel“: hängt eine Kennung an.</summary>
    public async Task<T> StampAsync<T>(WorkerInput pdf, Func<Stream, Task<T>> consume, CancellationToken ct) =>
        await consume(new MemoryStream(Encoding.UTF8.GetBytes(await EnterAsync("stamp", pdf, ct) + StampMarker)));

    /// <summary>„PDF“ aus einem DOCX: die Kennung und der Text aller Absätze, Kopf- und Fußzeilen; so prüfen Tests den Inhalt.</summary>
    public async Task<T> DocxToPdfAsync<T>(WorkerInput docx, Func<Stream, Task<T>> consume, CancellationToken ct)
    {
        Calls.Enqueue("docx-pdf");
        await _released.Task.WaitAsync(ct);
        if (Unavailable)
        {
            throw new WorkerUnavailableException("Worker nicht erreichbar");
        }

        using var buffer = new MemoryStream();
        await docx.WriteAsync(buffer, ct);
        LastDocx = buffer.ToArray();
        return await consume(new MemoryStream(Encoding.UTF8.GetBytes(OcrMarker + DocxText(LastDocx))));
    }

    /// <summary>Das zuletzt umgewandelte DOCX.</summary>
    public byte[]? LastDocx { get; private set; }

    public Task<IReadOnlyList<string>> FontsAsync(WorkerInput pdf, CancellationToken ct) => Task.FromResult<IReadOnlyList<string>>(Fonts);

    /// <summary>Was <see cref="FontsAsync"/> meldet.</summary>
    public List<string> Fonts { get; } = ["Carlito", "Carlito-Bold", "LiberationMono"];

    public static string DocxText(byte[] docx)
    {
        using var doc = DocumentFormat.OpenXml.Packaging.WordprocessingDocument.Open(new MemoryStream(docx), false);
        var main = doc.MainDocumentPart!;
        IEnumerable<DocumentFormat.OpenXml.OpenXmlElement> roots = [main.Document!, .. main.HeaderParts.Select(h => h.Header!), .. main.FooterParts.Select(f => f.Footer!)];
        return string.Join("\n", roots.SelectMany(r => r.Descendants<DocumentFormat.OpenXml.Wordprocessing.Paragraph>())
            .Select(p => string.Concat(p.Descendants<DocumentFormat.OpenXml.Wordprocessing.Text>().Select(t => t.Text))));
    }

    public Task<bool> IsHealthyAsync(CancellationToken ct) => Task.FromResult(IsConfigured && !Unavailable);

    private async Task<string> EnterAsync(string call, WorkerInput input, CancellationToken ct)
    {
        Calls.Enqueue(call);
        await _released.Task.WaitAsync(ct);
        if (Unavailable)
        {
            throw new WorkerUnavailableException("Worker nicht erreichbar");
        }

        using var buffer = new MemoryStream();
        await input.WriteAsync(buffer, ct);
        Assert.Equal(input.Length, buffer.Length);
        return Encoding.UTF8.GetString(buffer.ToArray());
    }
}
