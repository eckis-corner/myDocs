using System.Buffers.Binary;
using System.Security.Cryptography;

namespace MyDocs.Desktop.Core.Offline;

/// <summary>
/// Verschlüsselung des Offline-Stands (251): AES-256-GCM in Blöcken von 1 MiB, damit auch große Dateien nicht ganz in
/// den Speicher müssen. Aufbau: „MDO1“, 8 Byte Zufall, dann je Block ein Byte „letzter Block“, 4 Byte Länge, Geheimtext
/// und 16 Byte Tag. Die Nonce ist der Zufall plus die Blocknummer; das Byte „letzter Block“ ist mit authentifiziert, so
/// fallen vertauschte, fehlende und abgeschnittene Blöcke auf.
/// </summary>
public static class OfflineCrypto
{
    public const int KeySize = 32;
    private const int ChunkSize = 1024 * 1024;
    private const int TagSize = 16;
    private static readonly byte[] Magic = "MDO1"u8.ToArray();

    public static byte[] NewKey() => RandomNumberGenerator.GetBytes(KeySize);

    public static async Task EncryptAsync(byte[] key, Stream plain, Stream output, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(plain);
        ArgumentNullException.ThrowIfNull(output);
        using var aes = new AesGcm(key, TagSize);
        var prefix = RandomNumberGenerator.GetBytes(8);
        await output.WriteAsync(Magic, ct);
        await output.WriteAsync(prefix, ct);
        var current = new byte[ChunkSize];
        var next = new byte[ChunkSize];
        var currentLength = await FillAsync(plain, current, ct);
        var cipher = new byte[ChunkSize];
        var tag = new byte[TagSize];
        var header = new byte[5];
        for (uint counter = 0; ; counter++)
        {
            var nextLength = currentLength == ChunkSize ? await FillAsync(plain, next, ct) : 0;
            var last = nextLength == 0;
            header[0] = last ? (byte)1 : (byte)0;
            BinaryPrimitives.WriteInt32BigEndian(header.AsSpan(1), currentLength);
            aes.Encrypt(Nonce(prefix, counter), current.AsSpan(0, currentLength), cipher.AsSpan(0, currentLength), tag, header.AsSpan(0, 1));
            await output.WriteAsync(header, ct);
            await output.WriteAsync(cipher.AsMemory(0, currentLength), ct);
            await output.WriteAsync(tag, ct);
            if (last)
            {
                return;
            }

            (current, next) = (next, current);
            currentLength = nextLength;
        }
    }

    /// <summary>Entschlüsselt; ein verändertes oder abgeschnittenes Format wirft <see cref="CryptographicException"/>.</summary>
    public static async Task DecryptAsync(byte[] key, Stream input, Stream plain, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(input);
        ArgumentNullException.ThrowIfNull(plain);
        using var aes = new AesGcm(key, TagSize);
        var start = new byte[12];
        if (await FillAsync(input, start, ct) != start.Length || !start.AsSpan(0, 4).SequenceEqual(Magic))
        {
            throw new CryptographicException("Kein Offline-Format.");
        }

        var prefix = start[4..];
        var header = new byte[5];
        var cipher = new byte[ChunkSize];
        var clear = new byte[ChunkSize];
        var tag = new byte[TagSize];
        for (uint counter = 0; ; counter++)
        {
            if (await FillAsync(input, header, ct) != header.Length)
            {
                throw new CryptographicException("Offline-Datei abgeschnitten.");
            }

            var length = BinaryPrimitives.ReadInt32BigEndian(header.AsSpan(1));
            if (length is < 0 or > ChunkSize || header[0] > 1
                || await FillAsync(input, cipher.AsMemory(0, length), ct) != length || await FillAsync(input, tag, ct) != TagSize)
            {
                throw new CryptographicException("Offline-Datei abgeschnitten.");
            }

            aes.Decrypt(Nonce(prefix, counter), cipher.AsSpan(0, length), tag, clear.AsSpan(0, length), header.AsSpan(0, 1));
            await plain.WriteAsync(clear.AsMemory(0, length), ct);
            if (header[0] == 1)
            {
                return;
            }
        }
    }

    public static async Task<byte[]> EncryptAsync(byte[] key, byte[] plain, CancellationToken ct)
    {
        using var input = new MemoryStream(plain);
        using var output = new MemoryStream();
        await EncryptAsync(key, input, output, ct);
        return output.ToArray();
    }

    public static async Task<byte[]> DecryptAsync(byte[] key, byte[] data, CancellationToken ct)
    {
        using var input = new MemoryStream(data);
        using var output = new MemoryStream();
        await DecryptAsync(key, input, output, ct);
        return output.ToArray();
    }

    private static byte[] Nonce(byte[] prefix, uint counter)
    {
        var nonce = new byte[12];
        prefix.CopyTo(nonce, 0);
        BinaryPrimitives.WriteUInt32BigEndian(nonce.AsSpan(8), counter);
        return nonce;
    }

    private static Task<int> FillAsync(Stream stream, byte[] buffer, CancellationToken ct) => FillAsync(stream, buffer.AsMemory(), ct);

    private static async Task<int> FillAsync(Stream stream, Memory<byte> buffer, CancellationToken ct)
    {
        var total = 0;
        while (total < buffer.Length)
        {
            var read = await stream.ReadAsync(buffer[total..], ct);
            if (read == 0)
            {
                break;
            }

            total += read;
        }

        return total;
    }
}
