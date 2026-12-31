using System.Buffers.Binary;
using System.Diagnostics;
using System.IO.Compression;
using System.Security.Cryptography;
using Kiln;

namespace KilnParty;

internal sealed class CustomAvatars(string dataDirectory) : IDisposable
{
    private const string Prefix = "custom-";
    private const int MaxBytes = 2 * 1024 * 1024;
    private const int MaxDimension = 512;
    private const int MaxImages = 64;
    private readonly Dictionary<string, UiImage?> _images = new(StringComparer.Ordinal);
    private Dictionary<string, string> _files = new(StringComparer.Ordinal);
    private Task<Scan>? _pending;

    private sealed record Scan(Dictionary<string, string> Files, SurvivorPortraits.AvatarFolder Folder, string Status);

    internal string DirectoryPath { get; } = Path.Combine(dataDirectory, "CustomAvatars");
    internal SurvivorPortraits.AvatarFolder Folder { get; private set; } = new("Custom Avatars");
    internal string? Status { get; private set; }

    internal static bool IsId(string? id) => id is { Length: 71 }
        && id.StartsWith(Prefix, StringComparison.Ordinal)
        && id.AsSpan(Prefix.Length).IndexOfAnyExcept("0123456789abcdef") < 0;

    internal static string Id(ReadOnlySpan<byte> bytes) => Prefix + Convert.ToHexStringLower(SHA256.HashData(bytes));

    internal Task Refresh()
    {
        if (_pending is not null)
            return _pending;

        Status = "Scanning local images…";
        return _pending = Task.Run(ScanFiles);
    }

    internal bool ApplyRefresh()
    {
        if (_pending is not { IsCompletedSuccessfully: true })
            return false;

        var scan = _pending.Result;
        _pending = null;
        foreach (string id in _images.Keys.ToArray())
        {
            if (!scan.Files.ContainsKey(id) || _images[id] is null)
            {
                _images[id]?.Dispose();
                _images.Remove(id);
            }
        }
        _files = scan.Files;
        scan.Folder.Open = Folder.Open;
        Folder = scan.Folder;
        Status = scan.Status;
        return true;
    }

    internal bool Contains(string id) => _files.ContainsKey(id);

    internal UiImage? Image(string id)
    {
        if (!_files.TryGetValue(id, out string? path))
            return null;
        if (!_images.TryGetValue(id, out var image))
        {
            byte[]? bytes = ReadPng(path);
            image = bytes is not null && Id(bytes) == id ? Ui.LoadImage(bytes) : null;
            _images[id] = image;
        }
        return image;
    }

    internal string? OpenDirectory()
    {
        try
        {
            EnsureDirectory();
            using var process = Process.Start(new ProcessStartInfo(DirectoryPath) { UseShellExecute = true });
            return null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException
            or System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            return "Could not open the custom avatar folder.";
        }
    }

    private void EnsureDirectory()
    {
        var directory = Directory.CreateDirectory(DirectoryPath);
        if ((directory.Attributes & FileAttributes.ReparsePoint) != 0)
            throw new IOException("The custom avatar directory is a link.");
    }

    private Scan ScanFiles()
    {
        var files = new Dictionary<string, string>(StringComparer.Ordinal);
        var folder = new SurvivorPortraits.AvatarFolder("Custom Avatars");
        int skipped = 0;
        int examined = 0;
        try
        {
            EnsureDirectory();
            var options = new EnumerationOptions
            {
                RecurseSubdirectories = true,
                MaxRecursionDepth = 12,
                IgnoreInaccessible = true,
                AttributesToSkip = FileAttributes.ReparsePoint
            };
            foreach (string path in Directory.EnumerateFiles(DirectoryPath, "*", options))
            {
                if (++examined > 256 || files.Count == MaxImages)
                    return new(files, folder, $"Loaded {files.Count} custom avatars. Scan limit reached.");
                if (!Path.GetExtension(path).Equals(".png", StringComparison.OrdinalIgnoreCase)
                    || ReadPng(path) is not { } bytes)
                {
                    skipped++;
                    continue;
                }

                string id = Id(bytes);
                if (!files.TryAdd(id, path))
                    continue;
                string relative = Path.GetRelativePath(DirectoryPath, path);
                string? category = Path.GetDirectoryName(relative)?.Replace(Path.DirectorySeparatorChar, '/');
                folder.Add(new(id, Path.GetFileNameWithoutExtension(relative), Folder: category));
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return new(files, folder, "Could not read all files in the custom avatar folder.");
        }

        return new(files, folder, $"Available custom avatars: {files.Count}. Unsupported or invalid files: {skipped}.");
    }

    internal static byte[]? ReadPng(string path)
    {
        try
        {
            if ((File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0)
                return null;
            using var file = File.OpenRead(path);
            if (file.Length is < 45 or > MaxBytes)
                return null;
            var bytes = new byte[(int)file.Length];
            file.ReadExactly(bytes);
            return file.ReadByte() == -1 && IsPng(bytes) ? bytes : null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    // Validate before sending bytes to Kiln's decoder, including a bounded inflation of the image data.
    private static bool IsPng(ReadOnlySpan<byte> png)
    {
        if (!png.StartsWith(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }))
            return false;

        var header = png.Slice(8, 25);
        if (BinaryPrimitives.ReadUInt32BigEndian(header) != 13 || !header.Slice(4, 4).SequenceEqual("IHDR"u8))
            return false;
        uint width = BinaryPrimitives.ReadUInt32BigEndian(header[8..]);
        uint height = BinaryPrimitives.ReadUInt32BigEndian(header[12..]);
        int channels = header[17] switch { 0 => 1, 2 => 3, 6 => 4, _ => 0 };
        if (width is 0 or > MaxDimension || height is 0 or > MaxDimension || channels == 0
            || header[16] != 8 || header[18] != 0 || header[19] != 0 || header[20] != 0)
            return false;

        using var compressed = new MemoryStream();
        bool dataEnded = false;
        for (int offset = 8; offset <= png.Length - 12;)
        {
            uint length = BinaryPrimitives.ReadUInt32BigEndian(png[offset..]);
            if (length > png.Length - offset - 12)
                return false;
            var chunk = png.Slice(offset + 4, (int)length + 4);
            var type = chunk[..4];
            offset += chunk.Length + 8;
            if (Crc(chunk) != BinaryPrimitives.ReadUInt32BigEndian(png[(offset - 4)..]))
                return false;
            if (type.SequenceEqual("IDAT"u8))
            {
                if (dataEnded)
                    return false;
                compressed.Write(chunk[4..]);
            }
            else if (type.SequenceEqual("IEND"u8))
            {
                return length == 0 && offset == png.Length && compressed.Length > 0
                    && VerifyRows(compressed, (int)width * channels + 1, (int)height);
            }
            else
            {
                if (offset != 33 && (type[0] & 32) == 0 && !type.SequenceEqual("PLTE"u8))
                    return false;
                dataEnded |= compressed.Length > 0;
            }
        }
        return false;
    }

    private static bool VerifyRows(MemoryStream compressed, int rowBytes, int height)
    {
        compressed.Position = 0;
        try
        {
            using var decoded = new ZLibStream(compressed, CompressionMode.Decompress);
            Span<byte> row = stackalloc byte[rowBytes];
            for (int y = 0; y < height; y++)
            {
                decoded.ReadExactly(row);
                if (row[0] > 4)
                    return false;
            }
            return decoded.ReadByte() == -1;
        }
        catch (Exception ex) when (ex is InvalidDataException or EndOfStreamException)
        {
            return false;
        }
    }

    private static uint Crc(ReadOnlySpan<byte> bytes)
    {
        uint crc = uint.MaxValue;
        foreach (byte value in bytes)
        {
            crc ^= value;
            for (int bit = 0; bit < 8; bit++)
                crc = (crc >> 1) ^ ((crc & 1) == 0 ? 0u : 0xedb88320u);
        }
        return ~crc;
    }

    public void Dispose()
    {
        foreach (var image in _images.Values)
            image?.Dispose();
        _images.Clear();
    }
}
