using System.Text.RegularExpressions;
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
    /// The cover is a real WebP image of 1600 by 1000 inside the marketplace limits, in the folder that ships in
    /// the package.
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
    /// The icon the manifest names exists, is an SVG and carries a title, so the marketplace and the host can show it.
    /// </summary>
    [Fact]
    public void Icon_ExistsAsATitledSvg()
    {
        var path = RepositoryFiles.InPlugin("assets", "icon.svg");

        Assert.True(File.Exists(path));
        var text = File.ReadAllText(path);
        Assert.Contains("<svg", text, StringComparison.Ordinal);
        Assert.Contains("<title>DigitalOcean</title>", text, StringComparison.Ordinal);
    }

    /// <summary>
    /// The icon is the stacked black RGB logo of the DigitalOcean press kit: its fifteen paths and three rectangles,
    /// its view box, no colour of our own, and nothing added but the role and the title.
    /// </summary>
    [Fact]
    public void Icon_IsThePressKitLogoWithOnlyARoleAndATitle()
    {
        var text = File.ReadAllText(RepositoryFiles.InPlugin("assets", "icon.svg"));

        Assert.Equal(15, Regex.Matches(text, "<path ").Count);
        Assert.Equal(3, Regex.Matches(text, "<rect ").Count);
        Assert.Contains("viewBox=\"0 0 1009.7 755.3\"", text, StringComparison.Ordinal);
        Assert.Contains("role=\"img\"", text, StringComparison.Ordinal);
        Assert.DoesNotContain(" fill=\"", text, StringComparison.Ordinal);
        Assert.DoesNotContain("<text", text, StringComparison.Ordinal);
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
