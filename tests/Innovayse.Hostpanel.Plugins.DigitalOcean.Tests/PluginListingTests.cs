using Innovayse.Hostpanel.Plugins.DigitalOcean.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.DigitalOcean.Tests;

/// <summary>
/// What the marketplace shows for the plugin: the tags in <c>plugin.json</c> and the cover image in the
/// <c>screenshots</c> folder that ships in the package. The marketplace refuses a package whose tags or images break
/// its rules, so these tests fail first, in this repository, instead of at publish time.
/// </summary>
public sealed class PluginListingTests
{
    /// <summary>
    /// The smallest side of the plugin icon the listing accepts, in pixels.
    /// </summary>
    private const int MinIconSide = 32;

    /// <summary>
    /// The most tags a manifest may list.
    /// </summary>
    private const int MaxTags = 10;

    /// <summary>
    /// The largest screenshot the marketplace accepts, in bytes (2 MiB).
    /// </summary>
    private const int MaxImageBytes = 2 * 1024 * 1024;

    /// <summary>
    /// The largest side of a screenshot the marketplace accepts, in pixels.
    /// </summary>
    private const int MaxSidePixels = 8000;

    /// <summary>
    /// The width every picture in the package is drawn at, in pixels.
    /// </summary>
    private const int ExpectedWidth = 1600;

    /// <summary>
    /// The height every picture in the package is drawn at, in pixels.
    /// </summary>
    private const int ExpectedHeight = 1000;

    /// <summary>
    /// The most screenshots the marketplace accepts.
    /// </summary>
    private const int MaxScreenshots = 10;

    /// <summary>
    /// The cover file name.
    /// </summary>
    private const string CoverFile = "digitalocean-cover.webp";

    /// <summary>
    /// Reads the tags of the manifest as written in the repository.
    /// </summary>
    /// <returns>The tags, or an empty list when the manifest lists none.</returns>
    private static List<string> ReadTags()
    {
        using var manifest = RepositoryFiles.ReadManifest();
        if (!manifest.RootElement.TryGetProperty("tags", out var tags))
        {
            return [];
        }

        return tags.EnumerateArray().Select(tag => tag.GetString() ?? string.Empty).ToList();
    }

    /// <summary>
    /// Checks that a picture is a real WebP inside the marketplace limits, drawn at the size every picture has.
    /// </summary>
    /// <param name="path">The file.</param>
    private static void AssertPicture(string path)
    {
        var bytes = File.ReadAllBytes(path);
        var size = RepositoryFiles.ReadWebpSize(bytes);

        Assert.InRange(bytes.Length, 1, MaxImageBytes);
        Assert.NotNull(size);
        Assert.InRange(size.Value.Width, 1, MaxSidePixels);
        Assert.InRange(size.Value.Height, 1, MaxSidePixels);
        Assert.Equal(ExpectedWidth, size.Value.Width);
        Assert.Equal(ExpectedHeight, size.Value.Height);
    }

    /// <summary>
    /// The manifest lists one to ten tags, each well formed, none twice.
    /// </summary>
    [Fact]
    public void Manifest_ListsWellFormedTags()
    {
        var tags = ReadTags();

        Assert.NotEmpty(tags);
        Assert.True(tags.Count <= MaxTags, "A manifest lists at most 10 tags.");
        Assert.Equal(tags.Count, tags.Distinct().Count());
        Assert.All(tags, tag => Assert.Matches("^[a-z0-9-]{2,30}$", tag));
    }

    /// <summary>
    /// The cover is a real WebP image of 1600 by 1000 inside the marketplace limits, in the folder that ships.
    /// </summary>
    [Fact]
    public void Cover_IsARealWebpImageOf1600By1000()
    {
        AssertPicture(Path.Combine(RepositoryFiles.Root(), "screenshots", CoverFile));
    }

    /// <summary>
    /// Every image in the screenshots folder is a real WebP of 1600 by 1000 inside the marketplace limits, there are at
    /// most ten, and each has its editable SVG source in the design folder.
    /// </summary>
    [Fact]
    public void Screenshots_AreOf1600By1000AndHaveSources()
    {
        var files = Directory.GetFiles(Path.Combine(RepositoryFiles.Root(), "screenshots"), "*.webp");

        Assert.InRange(files.Length, 2, MaxScreenshots);
        foreach (var file in files)
        {
            AssertPicture(file);
            var name = Path.GetFileNameWithoutExtension(file) + ".svg";
            var source = Path.Combine(RepositoryFiles.Root(), "design", name);
            Assert.True(File.Exists(source), file + " needs its SVG source");
        }
    }

    /// <summary>
    /// The editable source of the cover stays in the repository, so the picture can be changed without redrawing it.
    /// </summary>
    [Fact]
    public void Cover_HasItsSvgSource()
    {
        var path = Path.Combine(RepositoryFiles.Root(), "design", "digitalocean-cover.svg");

        Assert.True(File.Exists(path));
        Assert.Contains("<svg", File.ReadAllText(path), StringComparison.Ordinal);
    }

    /// <summary>
    /// The icon the manifest names is the official DigitalOcean app icon as a PNG, square and at least
    /// <see cref="MinIconSide"/> pixels on a side, so it stays readable at small sizes and on dark backgrounds.
    /// </summary>
    [Fact]
    public void Icon_IsTheOfficialSquareAppIconAsAPng()
    {
        var bytes = File.ReadAllBytes(RepositoryFiles.InPlugin("assets", "icon.png"));
        var size = RepositoryFiles.ReadPngSize(bytes);

        Assert.NotNull(size);
        Assert.Equal(size.Value.Width, size.Value.Height);
        Assert.True(size.Value.Width >= MinIconSide, "The icon must be at least " + MinIconSide + " pixels wide.");
    }

    /// <summary>
    /// The PNG reader takes the size from a signed image header and refuses a file that is not a PNG, so the icon
    /// test below cannot pass on the wrong kind of file.
    /// </summary>
    [Fact]
    public void ReadPngSize_ReadsASignedHeaderAndRefusesAnythingElse()
    {
        var png = new byte[24];
        new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A }.CopyTo(png, 0);
        "IHDR"u8.CopyTo(png.AsSpan(12));
        png[19] = 192;
        png[23] = 96;

        Assert.Equal((192, 96), RepositoryFiles.ReadPngSize(png));
        Assert.Null(RepositoryFiles.ReadPngSize(new byte[24]));
        Assert.Null(RepositoryFiles.ReadPngSize([1, 2, 3]));
    }

    /// <summary>
    /// The README names where the logo comes from, under a Brand assets heading.
    /// </summary>
    [Fact]
    public void Readme_NamesTheSourceOfTheLogo()
    {
        var text = File.ReadAllText(Path.Combine(RepositoryFiles.Root(), "README.md"));

        Assert.Contains("## Brand assets", text, StringComparison.Ordinal);
        Assert.Contains("https://www.digitalocean.com/press", text, StringComparison.Ordinal);
    }
}
