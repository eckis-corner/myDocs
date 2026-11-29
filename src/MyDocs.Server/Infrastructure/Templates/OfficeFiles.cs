using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;
using MyDocs.Shared.Templates;

namespace MyDocs.Server.Infrastructure.Templates;

/// <summary>
/// Vorlagendateien in Dokumente verwandeln und Platzhalter <c>{{Name}}</c> füllen (201). Word zerteilt Text beim
/// Tippen oder Formatieren in mehrere Läufe (<c>{{Ti</c> | <c>tel}}</c>); deshalb wird je Absatz über alle Texte gesucht
/// und der Wert in den ersten Teil geschrieben. Unbekannte Platzhalter bleiben stehen.
/// </summary>
public static partial class OfficeFiles
{
    [GeneratedRegex(@"\{\{\s*([^{}\r\n]+?)\s*\}\}")]
    private static partial Regex Pattern();

    /// <summary>Endungen, deren Platzhalter myDocs füllt.</summary>
    /// <summary>Kapiteldokumente (.md) füllt erst jede Fassung im PDF (201); hier nur Office-Dateien und Text.</summary>
    public static bool SupportsPlaceholders(string extension) => extension is "docx" or "dotx" or "odt" or "ott" or "txt";

    /// <summary>Aus einer Vorlage (.dotx, .xltx, .ott …) ein normales Dokument des Formats machen.</summary>
    public static byte[] ToDocument(byte[] template, string templateExtension)
    {
        switch (templateExtension)
        {
            case "dotx":
            {
                using var stream = Expandable(template);
                using (var doc = WordprocessingDocument.Open(stream, true))
                {
                    doc.ChangeDocumentType(WordprocessingDocumentType.Document);
                }

                return stream.ToArray();
            }

            case "xltx":
            {
                using var stream = Expandable(template);
                using (var doc = SpreadsheetDocument.Open(stream, true))
                {
                    doc.ChangeDocumentType(SpreadsheetDocumentType.Workbook);
                }

                return stream.ToArray();
            }

            case "potx":
            {
                using var stream = Expandable(template);
                using (var doc = PresentationDocument.Open(stream, true))
                {
                    doc.ChangeDocumentType(PresentationDocumentType.Presentation);
                }

                return stream.ToArray();
            }

            case "ott" or "ots" or "otp":
                return OdfTemplateToDocument(template);
            default:
                return template;
        }
    }

    /// <summary>Alle Platzhalter einer Datei, in der Reihenfolge ihres ersten Auftretens.</summary>
    public static IReadOnlyList<string> FindPlaceholders(byte[] file, string extension)
    {
        var found = new List<string>();
        void Collect(string text)
        {
            foreach (Match m in Pattern().Matches(text))
            {
                if (!found.Contains(m.Groups[1].Value, StringComparer.Ordinal))
                {
                    found.Add(m.Groups[1].Value);
                }
            }
        }

        try
        {
            switch (extension)
            {
                case "docx" or "dotx":
                    using (var doc = WordprocessingDocument.Open(new MemoryStream(file, false), false))
                    {
                        foreach (var root in WordRoots(doc))
                        {
                            foreach (var p in root.Descendants<Paragraph>())
                            {
                                Collect(string.Concat(p.Descendants<Text>().Select(t => t.Text)));
                            }
                        }
                    }

                    break;
                case "odt" or "ott":
                    foreach (var (_, xml) in OdfXmlParts(file))
                    {
                        foreach (var p in OdfParagraphs(xml))
                        {
                            Collect(string.Concat(OdfTexts(p).Select(t => t.Value)));
                        }
                    }

                    break;
                case "md" or "txt":
                    Collect(Encoding.UTF8.GetString(file));
                    break;
            }
        }
        catch (Exception exception) when (exception is OpenXmlPackageException or InvalidDataException or System.Xml.XmlException or IOException)
        {
            // Defekte Datei: keine Platzhalter; das Anlegen kopiert sie unverändert.
        }

        return found;
    }

    /// <summary>Platzhalter füllen; liefert die geänderte Datei (oder dieselbe, wenn das Format keine Platzhalter kennt).</summary>
    public static byte[] FillPlaceholders(byte[] file, string extension, Func<string, string?> resolve)
    {
        switch (extension)
        {
            case "docx":
            {
                using var stream = Expandable(file);
                using (var doc = WordprocessingDocument.Open(stream, true))
                {
                    foreach (var root in WordRoots(doc))
                    {
                        foreach (var p in root.Descendants<Paragraph>().ToList())
                        {
                            ReplaceInParagraph(p, resolve);
                        }

                        root.Save();
                    }
                }

                return stream.ToArray();
            }

            case "odt":
                return FillOdf(file, resolve);
            case "md" or "txt":
                return Encoding.UTF8.GetBytes(Pattern().Replace(Encoding.UTF8.GetString(file), m => resolve(m.Groups[1].Value) ?? m.Value));
            default:
                return file;
        }
    }

    /// <summary>Text eines Word-Absatzes über alle Läufe.</summary>
    public static string TextOf(Paragraph paragraph) => string.Concat(paragraph.Descendants<Text>().Select(t => t.Text));

    /// <summary>Platzhalter in einem Text ersetzen (für Werte, die selbst Platzhalter enthalten, und für Markdown).</summary>
    public static string ReplaceInText(string text, Func<string, string?> resolve) => Pattern().Replace(text, m => resolve(m.Groups[1].Value) ?? m.Value);

    // ----- Word -----

    internal static IEnumerable<OpenXmlPartRootElement> WordRoots(WordprocessingDocument doc)
    {
        if (doc.MainDocumentPart is not { } main)
        {
            yield break;
        }

        yield return main.Document!;
        foreach (var header in main.HeaderParts)
        {
            yield return header.Header!;
        }

        foreach (var footer in main.FooterParts)
        {
            yield return footer.Footer!;
        }
    }

    /// <summary>Platzhalter in einem Word-Absatz über alle Läufe hinweg ersetzen; mehrzeilige Werte als Zeilenumbrüche.</summary>
    public static void ReplaceInParagraph(Paragraph paragraph, Func<string, string?> resolve)
    {
        var searchFrom = 0;
        for (var guard = 0; guard < 200; guard++)
        {
            var texts = paragraph.Descendants<Text>().ToList();
            var full = string.Concat(texts.Select(t => t.Text));
            var match = Pattern().Match(full, Math.Min(searchFrom, full.Length));
            if (!match.Success)
            {
                return;
            }

            if (resolve(match.Groups[1].Value) is not { } value)
            {
                searchFrom = match.Index + match.Length;
                continue;
            }

            var (startNode, startOffset, endNode, endOffset) = Locate(texts.Select(t => t.Text.Length).ToList(), match.Index, match.Index + match.Length);
            var first = texts[startNode];
            var suffix = texts[endNode].Text[endOffset..];
            first.Text = first.Text[..startOffset] + value + (startNode == endNode ? suffix : string.Empty);
            first.Space = SpaceProcessingModeValues.Preserve;
            for (var i = startNode + 1; i <= endNode; i++)
            {
                texts[i].Text = i == endNode ? suffix : string.Empty;
            }

            // Der eingesetzte Wert darf selbst Platzhalter enthalten (Betreff mit Versicherungsnummer).
            searchFrom = match.Index;
            if (value.Contains('\n', StringComparison.Ordinal))
            {
                SplitWordLines(first);
                searchFrom = match.Index + value.Length;
            }
        }
    }

    private static void SplitWordLines(Text text)
    {
        var run = text.Parent!;
        var parts = text.Text.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n');
        text.Text = parts[0];
        OpenXmlElement after = text;
        foreach (var part in parts.Skip(1))
        {
            var br = new Break();
            run.InsertAfter(br, after);
            var t = new Text(part) { Space = SpaceProcessingModeValues.Preserve };
            run.InsertAfter(t, br);
            after = t;
        }
    }

    private static (int StartNode, int StartOffset, int EndNode, int EndOffset) Locate(List<int> lengths, int start, int end)
    {
        int pos = 0, startNode = -1, startOffset = 0;
        for (var i = 0; i < lengths.Count; i++)
        {
            if (startNode < 0 && start < pos + lengths[i])
            {
                startNode = i;
                startOffset = start - pos;
            }

            if (startNode >= 0 && end <= pos + lengths[i])
            {
                return (startNode, startOffset, i, end - pos);
            }

            pos += lengths[i];
        }

        return (Math.Max(startNode, 0), startOffset, lengths.Count - 1, lengths.Count == 0 ? 0 : lengths[^1]);
    }

    private static MemoryStream Expandable(byte[] content)
    {
        var stream = new MemoryStream();
        stream.Write(content);
        stream.Position = 0;
        return stream;
    }

    // ----- OpenDocument -----

    private static readonly XNamespace TextNs = "urn:oasis:names:tc:opendocument:xmlns:text:1.0";
    private static readonly XNamespace ManifestNs = "urn:oasis:names:tc:opendocument:xmlns:manifest:1.0";

    private static IEnumerable<(string Name, XDocument Xml)> OdfXmlParts(byte[] file)
    {
        using var zip = new ZipArchive(new MemoryStream(file, false), ZipArchiveMode.Read);
        foreach (var name in new[] { "content.xml", "styles.xml" })
        {
            if (zip.GetEntry(name) is { } entry)
            {
                using var s = entry.Open();
                yield return (name, XDocument.Load(s, LoadOptions.PreserveWhitespace));
            }
        }
    }

    private static List<XElement> OdfParagraphs(XDocument xml) =>
        xml.Descendants().Where(e => e.Name == TextNs + "p" || e.Name == TextNs + "h").ToList();

    /// <summary>Texte eines Absatzes ohne die verschachtelter Absätze (Fußnoten, Rahmen), die einzeln drankommen.</summary>
    private static List<XText> OdfTexts(XElement paragraph) =>
        paragraph.DescendantNodes().OfType<XText>()
            .Where(t => t.Parent!.AncestorsAndSelf().First(a => a.Name == TextNs + "p" || a.Name == TextNs + "h") == paragraph)
            .ToList();

    private static byte[] FillOdf(byte[] file, Func<string, string?> resolve)
    {
        var parts = OdfXmlParts(file).ToList();
        foreach (var (_, xml) in parts)
        {
            foreach (var p in OdfParagraphs(xml))
            {
                ReplaceInOdfParagraph(p, resolve);
            }
        }

        return RewriteZip(file, name => parts.FirstOrDefault(p => p.Name == name).Xml is { } xml
            ? Encoding.UTF8.GetBytes(xml.Declaration + xml.ToString(SaveOptions.DisableFormatting))
            : null);
    }

    private static void ReplaceInOdfParagraph(XElement paragraph, Func<string, string?> resolve)
    {
        var searchFrom = 0;
        for (var guard = 0; guard < 200; guard++)
        {
            var texts = OdfTexts(paragraph);
            var full = string.Concat(texts.Select(t => t.Value));
            var match = Pattern().Match(full, Math.Min(searchFrom, full.Length));
            if (!match.Success)
            {
                return;
            }

            if (resolve(match.Groups[1].Value) is not { } value)
            {
                searchFrom = match.Index + match.Length;
                continue;
            }

            var (startNode, startOffset, endNode, endOffset) = Locate(texts.Select(t => t.Value.Length).ToList(), match.Index, match.Index + match.Length);
            var first = texts[startNode];
            var suffix = texts[endNode].Value[endOffset..];
            first.Value = first.Value[..startOffset] + value + (startNode == endNode ? suffix : string.Empty);
            for (var i = startNode + 1; i <= endNode; i++)
            {
                texts[i].Value = i == endNode ? suffix : string.Empty;
            }

            searchFrom = match.Index;
            if (value.Contains('\n', StringComparison.Ordinal))
            {
                var lines = first.Value.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n');
                first.Value = lines[0];
                XNode after = first;
                foreach (var line in lines.Skip(1))
                {
                    var br = new XElement(TextNs + "line-break");
                    after.AddAfterSelf(br);
                    var t = new XText(line);
                    br.AddAfterSelf(t);
                    after = t;
                }

                searchFrom = match.Index + value.Length;
            }
        }
    }

    /// <summary>.ott/.ots/.otp: Medientyp in <c>mimetype</c> und Manifest auf das Dokument umstellen.</summary>
    private static byte[] OdfTemplateToDocument(byte[] template) =>
        RewriteZip(template, name =>
        {
            if (name == "mimetype")
            {
                using var zip = new ZipArchive(new MemoryStream(template, false), ZipArchiveMode.Read);
                using var reader = new StreamReader(zip.GetEntry("mimetype")!.Open());
                return Encoding.ASCII.GetBytes(reader.ReadToEnd().Replace("-template", string.Empty, StringComparison.Ordinal));
            }

            if (name == "META-INF/manifest.xml")
            {
                using var zip = new ZipArchive(new MemoryStream(template, false), ZipArchiveMode.Read);
                using var s = zip.GetEntry(name)!.Open();
                var xml = XDocument.Load(s, LoadOptions.PreserveWhitespace);
                foreach (var entry in xml.Descendants(ManifestNs + "file-entry").Where(e => (string?)e.Attribute(ManifestNs + "full-path") == "/"))
                {
                    var type = entry.Attribute(ManifestNs + "media-type");
                    type?.SetValue(type.Value.Replace("-template", string.Empty, StringComparison.Ordinal));
                }

                return Encoding.UTF8.GetBytes(xml.Declaration + xml.ToString(SaveOptions.DisableFormatting));
            }

            return null;
        });

    /// <summary>Zip neu schreiben; <c>mimetype</c> bleibt vorn und unkomprimiert, wie ODF es verlangt.</summary>
    private static byte[] RewriteZip(byte[] source, Func<string, byte[]?> replace)
    {
        using var input = new ZipArchive(new MemoryStream(source, false), ZipArchiveMode.Read);
        using var output = new MemoryStream();
        using (var zip = new ZipArchive(output, ZipArchiveMode.Create, leaveOpen: true))
        {
            foreach (var entry in input.Entries.OrderBy(e => e.FullName == "mimetype" ? 0 : 1))
            {
                var level = entry.FullName == "mimetype" ? CompressionLevel.NoCompression : CompressionLevel.Optimal;
                var target = zip.CreateEntry(entry.FullName, level);
                target.LastWriteTime = entry.LastWriteTime;
                using var write = target.Open();
                if (replace(entry.FullName) is { } bytes)
                {
                    write.Write(bytes);
                }
                else
                {
                    using var read = entry.Open();
                    read.CopyTo(write);
                }
            }
        }

        return output.ToArray();
    }
}
