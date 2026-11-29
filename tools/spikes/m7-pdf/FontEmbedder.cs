using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;

namespace M7Spike;

/// <summary>
/// Schrift in ein DOCX einbetten, wie Word es mit „Schriftarten in der Datei einbetten“ tut (203): Teil
/// <c>word/fonts/*.odttf</c>, die ersten 32 Byte mit dem Schlüssel aus <c>w:fontKey</c> verknüpft (ECMA-376 Teil 1,
/// 17.8.1: die 16 Byte der GUID in umgekehrter Reihenfolge der Hex-Ziffern). Im Spike prüft das, ob LibreOffice
/// eingebettete Schriften nutzt; im Produkt bettet der Nutzer in Word ein.
/// </summary>
public static class FontEmbedder
{
    public static void Embed(MainDocumentPart main, string family, string variant, string path)
    {
        var tablePart = main.FontTablePart ?? main.AddNewPart<FontTablePart>();
        tablePart.Fonts ??= new Fonts();
        var font = tablePart.Fonts.Elements<Font>().FirstOrDefault(f => f.Name?.Value == family);
        if (font is null)
        {
            font = new Font { Name = family };
            tablePart.Fonts.Append(font);
        }

        var key = "{" + Guid.NewGuid().ToString().ToUpperInvariant() + "}";
        var data = File.ReadAllBytes(path);
        Obfuscate(data, key);
        var part = tablePart.AddFontPart(FontPartType.FontOdttf);
        using (var s = new MemoryStream(data))
        {
            part.FeedData(s);
        }

        var id = tablePart.GetIdOfPart(part);
        switch (variant)
        {
            case "bold": font.Append(new EmbedBoldFont { Id = id, FontKey = key }); break;
            case "italic": font.Append(new EmbedItalicFont { Id = id, FontKey = key }); break;
            case "boldItalic": font.Append(new EmbedBoldItalicFont { Id = id, FontKey = key }); break;
            default: font.Append(new EmbedRegularFont { Id = id, FontKey = key }); break;
        }

        tablePart.Fonts.Save();
    }

    public static void EnableInSettings(Settings settings)
    {
        if (settings.GetFirstChild<EmbedTrueTypeFonts>() is not null)
        {
            return;
        }

        var zoom = settings.GetFirstChild<Zoom>();
        if (zoom is not null)
        {
            settings.InsertAfter(new EmbedTrueTypeFonts(), zoom);
        }
        else
        {
            settings.PrependChild(new EmbedTrueTypeFonts());
        }
    }

    public static void Obfuscate(byte[] data, string fontKey)
    {
        var hex = fontKey.Replace("{", string.Empty).Replace("}", string.Empty).Replace("-", string.Empty);
        var key = new byte[16];
        for (var i = 0; i < 16; i++)
        {
            key[i] = Convert.ToByte(hex.Substring(30 - (2 * i), 2), 16);
        }

        for (var i = 0; i < 32 && i < data.Length; i++)
        {
            data[i] ^= key[i % 16];
        }
    }
}
