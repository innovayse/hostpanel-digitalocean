using System.Buffers.Binary;
using System.Text;
using System.Text.Json;

namespace Innovayse.Hostpanel.Plugins.DigitalOcean.Tests.Support;

/// <summary>
/// The files of the repository the tests read: the manifest, the changelog and the pictures of the listing. One place
/// finds the repository root, reads the manifest and measures a WebP picture, so no test repeats any of it.
/// </summary>
internal static class RepositoryFiles
{
    /// <summary>
    /// The folder of the plugin project below the repository root.
    /// </summary>
    private const string PluginFolder = "Innovayse.Hostpanel.Plugins.DigitalOcean";

    /// <summary>
    /// The shortest file a WebP picture can be and still carry its size.
    /// </summary>
    private const int MinWebpBytes = 30;

    /// <summary>
    /// The number of bytes a PNG file needs before its size can be read: the signature and the image header chunk.
    /// </summary>
    private const int MinimumPngBytes = 24;

    /// <summary>The eight bytes every PNG file starts with.</summary>
    private static readonly byte[] PngSignature = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];

    /// <summary>
    /// Finds the repository root: the nearest folder above the test output that holds a solution file.
    /// </summary>
    /// <returns>The repository root folder.</returns>
    public static string Root()
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (folder is not null && folder.GetFiles("*.sln").Length == 0)
        {
            folder = folder.Parent;
        }

        return folder?.FullName
            ?? throw new InvalidOperationException("The repository root was not found above the test output.");
    }

    /// <summary>
    /// Builds the path of a file inside the plugin project.
    /// </summary>
    /// <param name="parts">The folders and the file name below the project folder.</param>
    /// <returns>The path.</returns>
    public static string InPlugin(params string[] parts)
    {
        return Path.Combine([Root(), "src", PluginFolder, .. parts]);
    }

    /// <summary>
    /// Reads the text of the manifest as written in the repository, the one place any test reads it from.
    /// </summary>
    /// <returns>The text of <c>plugin.json</c>.</returns>
    public static string ReadManifestText()
    {
        return File.ReadAllText(InPlugin("plugin.json"));
    }

    /// <summary>
    /// Reads the manifest as written in the repository.
    /// </summary>
    /// <returns>The parsed manifest; the caller disposes it.</returns>
    public static JsonDocument ReadManifest()
    {
        return JsonDocument.Parse(ReadManifestText());
    }

    /// <summary>
    /// Reads the lines of the changelog as written in the repository.
    /// </summary>
    /// <returns>The lines of <c>CHANGELOG.md</c>.</returns>
    public static string[] ReadChangelogLines()
    {
        return File.ReadAllLines(Path.Combine(Root(), "CHANGELOG.md"));
    }

    /// <summary>
    /// Reads a text member of a manifest.
    /// </summary>
    /// <param name="manifest">The parsed manifest.</param>
    /// <param name="name">The member name.</param>
    /// <returns>The text, or <see langword="null"/> when the member is missing or is not text.</returns>
    public static string? Text(JsonDocument manifest, string name)
    {
        return manifest.RootElement.TryGetProperty(name, out var member) && member.ValueKind == JsonValueKind.String
            ? member.GetString()
            : null;
    }

    /// <summary>
    /// Reads the pixel size of a WebP picture from its header.
    /// </summary>
    /// <param name="bytes">The file content.</param>
    /// <returns>
    /// The width and height, or <see langword="null"/> when the content is not a lossy or lossless WebP picture.
    /// </returns>
    public static (int Width, int Height)? ReadWebpSize(byte[] bytes)
    {
        if (bytes.Length < MinWebpBytes
            || Encoding.ASCII.GetString(bytes, 0, 4) != "RIFF"
            || Encoding.ASCII.GetString(bytes, 8, 4) != "WEBP")
        {
            return null;
        }

        return Encoding.ASCII.GetString(bytes, 12, 4) switch
        {
            "VP8 " => (BitConverter.ToUInt16(bytes, 26) & 0x3FFF, BitConverter.ToUInt16(bytes, 28) & 0x3FFF),
            "VP8L" => LosslessSize(BitConverter.ToUInt32(bytes, 21)),
            "VP8X" => (ThreeBytes(bytes, 24) + 1, ThreeBytes(bytes, 27) + 1),
            _ => null,
        };
    }

    /// <summary>
    /// Reads the size packed into the first four bytes of a lossless picture.
    /// </summary>
    /// <param name="bits">The four bytes.</param>
    /// <returns>The width and height.</returns>
    private static (int Width, int Height) LosslessSize(uint bits)
    {
        return ((int)(bits & 0x3FFF) + 1, (int)((bits >> 14) & 0x3FFF) + 1);
    }

    /// <summary>
    /// Reads a 24 bit little endian number.
    /// </summary>
    /// <param name="bytes">The file content.</param>
    /// <param name="offset">Where the three bytes start.</param>
    /// <returns>The number.</returns>
    private static int ThreeBytes(byte[] bytes, int offset)
    {
        return bytes[offset] | (bytes[offset + 1] << 8) | (bytes[offset + 2] << 16);
    }

    /// <summary>Reads the pixel size of a PNG image from its header.</summary>
    /// <param name="bytes">The file content.</param>
    /// <returns>
    /// The width and height, or <see langword="null"/> when the content does not start with the PNG signature and an
    /// image header chunk.
    /// </returns>
    public static (int Width, int Height)? ReadPngSize(byte[] bytes)
    {
        if (bytes.Length < MinimumPngBytes
            || !bytes.AsSpan(0, PngSignature.Length).SequenceEqual(PngSignature)
            || Encoding.ASCII.GetString(bytes, 12, 4) != "IHDR")
        {
            return null;
        }

        return (
            BinaryPrimitives.ReadInt32BigEndian(bytes.AsSpan(16)),
            BinaryPrimitives.ReadInt32BigEndian(bytes.AsSpan(20)));
    }
}
