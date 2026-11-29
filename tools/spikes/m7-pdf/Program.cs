using System.IO.Compression;
using System.Text.Json;
using M7Spike;

// Spike M7.0 (197, 203)
//   templates <dir>                       Prototypen „myDocs Standard“ (en) und „Brief DIN 5008“ als .dotx
//   samples <dir>                         Beispielbild für die Abbildungen
//   build <vorlage> <md> <out.docx> [--font Familie|regular|pfad]... [--update-fields]
switch (args.FirstOrDefault())
{
    case "templates":
        Directory.CreateDirectory(args[1]);
        TemplateFactory.Standard(Path.Combine(args[1], "standard-en.dotx"));
        TemplateFactory.Letter(Path.Combine(args[1], "brief-din5008.dotx"));
        Console.WriteLine("ok");
        break;
    case "samples":
        Directory.CreateDirectory(args[1]);
        File.WriteAllBytes(Path.Combine(args[1], "verbrauch.png"), SamplePng.Bars(1200, 560));
        Console.WriteLine("ok");
        break;
    case "build":
        var fonts = new List<EmbeddedFont>();
        for (var i = 4; i < args.Length; i++)
        {
            if (args[i] == "--font")
            {
                var parts = args[++i].Split('|');
                fonts.Add(new EmbeddedFont(parts[0], parts[1], parts[2]));
            }
        }

        var result = DocxBuilder.Build(args[1], args[2], args[3], fonts, args.Contains("--update-fields"));
        Console.WriteLine(JsonSerializer.Serialize(result, new JsonSerializerOptions { WriteIndented = true }));
        break;
    case "validate":
        // Schema-Prüfung wie Word sie strenger als LibreOffice anlegt
        using (var doc = DocumentFormat.OpenXml.Packaging.WordprocessingDocument.Open(args[1], false))
        {
            var errors = new DocumentFormat.OpenXml.Validation.OpenXmlValidator(DocumentFormat.OpenXml.FileFormatVersions.Office2019).Validate(doc).ToList();
            Console.WriteLine($"{Path.GetFileName(args[1])}: {errors.Count} Fehler");
            foreach (var e in errors.GroupBy(e => e.Description).Take(12))
            {
                Console.WriteLine($"  {e.Count()}× {e.First().Part?.Uri} {e.First().Path?.XPath}: {e.Key[..Math.Min(e.Key.Length, 220)]}");
            }
        }

        break;
    default:
        Console.Error.WriteLine("templates <dir> | samples <dir> | build <vorlage> <md> <out.docx> [--font F|v|p] [--update-fields]");
        return 2;
}

return 0;

/// <summary>Balkendiagramm als PNG ohne Bibliothek (Spike).</summary>
internal static class SamplePng
{
    public static byte[] Bars(int width, int height)
    {
        var raw = new byte[height * ((width * 3) + 1)];
        int[] values = [62, 80, 71, 54, 40, 28, 22, 25, 38, 55, 70, 85];
        for (var y = 0; y < height; y++)
        {
            var row = y * ((width * 3) + 1);
            raw[row] = 0;
            for (var x = 0; x < width; x++)
            {
                var (r, g, b) = ((byte)255, (byte)255, (byte)255);
                var slot = x * 12 / width;
                var inBar = x % (width / 12) > 12 && x % (width / 12) < (width / 12) - 12;
                var barTop = height - 30 - (values[slot] * (height - 60) / 100);
                if (inBar && y > barTop && y < height - 30)
                {
                    (r, g, b) = slot % 2 == 0 ? ((byte)0x1F, (byte)0x9E, (byte)0x8F) : ((byte)0x0F, (byte)0x6B, (byte)0x60);
                }
                else if (y == height - 30 || (y % 100 == 0 && x % 6 < 3))
                {
                    (r, g, b) = (190, 190, 190);
                }

                raw[row + 1 + (x * 3)] = r;
                raw[row + 2 + (x * 3)] = g;
                raw[row + 3 + (x * 3)] = b;
            }
        }

        using var png = new MemoryStream();
        png.Write([0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A]);
        var ihdr = new byte[13];
        BE(ihdr, 0, width);
        BE(ihdr, 4, height);
        ihdr[8] = 8;
        ihdr[9] = 2;
        Chunk(png, "IHDR", ihdr);
        using (var z = new MemoryStream())
        {
            using (var zl = new ZLibStream(z, CompressionLevel.Optimal, true))
            {
                zl.Write(raw);
            }

            Chunk(png, "IDAT", z.ToArray());
        }

        Chunk(png, "IEND", []);
        return png.ToArray();
    }

    private static void Chunk(Stream s, string type, byte[] data)
    {
        var len = new byte[4];
        BE(len, 0, data.Length);
        s.Write(len);
        var td = System.Text.Encoding.ASCII.GetBytes(type).Concat(data).ToArray();
        s.Write(td);
        var crc = new byte[4];
        BE(crc, 0, (int)Crc32(td));
        s.Write(crc);
    }

    private static uint Crc32(byte[] data)
    {
        var crc = 0xFFFFFFFFu;
        foreach (var b in data)
        {
            crc ^= b;
            for (var k = 0; k < 8; k++)
            {
                crc = (crc & 1) != 0 ? (crc >> 1) ^ 0xEDB88320u : crc >> 1;
            }
        }

        return ~crc;
    }

    private static void BE(byte[] b, int o, int v)
    {
        b[o] = (byte)(v >> 24);
        b[o + 1] = (byte)(v >> 16);
        b[o + 2] = (byte)(v >> 8);
        b[o + 3] = (byte)v;
    }
}
