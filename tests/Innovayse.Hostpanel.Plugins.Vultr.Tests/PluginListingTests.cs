using System.Text.RegularExpressions;
using Innovayse.Hostpanel.Plugins.Vultr.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.Vultr.Tests;

/// <summary>
/// What the marketplace shows for the plugin: the tags in <c>plugin.json</c> and the cover image in the
/// <c>screenshots</c> folder that ships in the package. The marketplace refuses a package whose tags or images
/// break its rules, so these tests fail first, in this repository, instead of at publish time.
/// </summary>
public sealed partial class PluginListingTests
{
    /// <summary>
    /// The most tags a manifest may list.
    /// </summary>
    private const int MaxTags = 10;

    /// <summary>
    /// The most screenshots a package may carry.
    /// </summary>
    private const int MaxScreenshots = 10;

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
    /// The cover file name.
    /// </summary>
    private const string CoverFile = "vultr-cover.webp";

    /// <summary>
    /// A tag: 2 to 30 lowercase letters, digits or hyphens.
    /// </summary>
    /// <returns>The pattern.</returns>
    [GeneratedRegex("^[a-z0-9-]{2,30}$", RegexOptions.CultureInvariant)]
    private static partial Regex TagPattern();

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
    /// Checks that a picture is a real WebP image inside the marketplace limits, drawn at the size every picture has.
    /// </summary>
    /// <param name="path">The file.</param>
    private static void AssertIsAListingPicture(string path)
    {
        var bytes = File.ReadAllBytes(path);
        var size = RepositoryFiles.ReadWebpSize(bytes);

        Assert.InRange(bytes.Length, 1, MaxImageBytes);
        Assert.NotNull(size);
        var (width, height) = size.GetValueOrDefault();
        Assert.InRange(width, 1, MaxSidePixels);
        Assert.InRange(height, 1, MaxSidePixels);
        Assert.Equal(ExpectedWidth, width);
        Assert.Equal(ExpectedHeight, height);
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
        Assert.All(tags, tag => Assert.Matches(TagPattern(), tag));
    }

    /// <summary>
    /// The cover is a real WebP image inside the marketplace limits at 1600 by 1000, in the folder that ships in
    /// the package.
    /// </summary>
    [Fact]
    public void Cover_IsARealWebpImageOf1600By1000()
    {
        AssertIsAListingPicture(RepositoryFiles.FilePath("screenshots", CoverFile));
    }

    /// <summary>
    /// Every image in the screenshots folder is a real WebP of 1600 by 1000 inside the marketplace limits, there are at
    /// least two and at most ten, and each has its editable SVG source in the design folder.
    /// </summary>
    [Fact]
    public void Screenshots_AreWebpImagesOf1600By1000WithSources()
    {
        var files = Directory.GetFiles(RepositoryFiles.FilePath("screenshots"), "*.webp");

        Assert.InRange(files.Length, 2, MaxScreenshots);
        foreach (var file in files)
        {
            AssertIsAListingPicture(file);
            var source = RepositoryFiles.FilePath("design", Path.GetFileNameWithoutExtension(file) + ".svg");
            Assert.True(File.Exists(source), file + " needs its SVG source");
        }
    }

    /// <summary>
    /// The editable source of the cover stays in the repository, so the picture can be changed without redrawing it.
    /// </summary>
    [Fact]
    public void Cover_HasItsSvgSource()
    {
        var path = RepositoryFiles.FilePath("design", "vultr-cover.svg");

        Assert.True(File.Exists(path));
        Assert.Contains("<svg", File.ReadAllText(path), StringComparison.Ordinal);
    }

    /// <summary>
    /// The icon the manifest names exists, is an SVG and carries a title, so the marketplace and the host can show it.
    /// </summary>
    [Fact]
    public void Icon_ExistsAsATitledSvg()
    {
        var path = RepositoryFiles.ProjectFilePath("assets", "icon.svg");

        Assert.True(File.Exists(path));
        var text = File.ReadAllText(path);
        Assert.Contains("<svg", text, StringComparison.Ordinal);
        Assert.Contains("<title>Vultr</title>", text, StringComparison.Ordinal);
    }

    /// <summary>
    /// The icon is the logo of the brand assets page: its nine paths, its official colours and view box, and nothing
    /// added but the role and the title.
    /// </summary>
    [Fact]
    public void Icon_IsTheOfficialLogoWithOnlyARoleAndATitle()
    {
        var text = File.ReadAllText(RepositoryFiles.ProjectFilePath("assets", "icon.svg"));

        Assert.Equal(9, Regex.Matches(text, "<path ").Count);
        Assert.Contains(".cls-1{fill:#142149;}", text, StringComparison.Ordinal);
        Assert.Contains(".cls-4{fill:#007bfc;}", text, StringComparison.Ordinal);
        Assert.Contains("viewBox=\"0 0 348 83.2\"", text, StringComparison.Ordinal);
        Assert.Contains("role=\"img\"", text, StringComparison.Ordinal);
        Assert.DoesNotContain("<text", text, StringComparison.Ordinal);
    }

    /// <summary>
    /// The icon the package carries is the file the manifest names.
    /// </summary>
    [Fact]
    public void Manifest_NamesTheIconFile()
    {
        using var manifest = RepositoryFiles.ReadManifest();

        var icon = manifest.RootElement.GetProperty("icon").GetString();

        Assert.Equal("assets/icon.svg", icon);
        Assert.NotNull(icon);
        Assert.True(File.Exists(RepositoryFiles.ProjectFilePath(icon.Split('/'))));
    }
}
