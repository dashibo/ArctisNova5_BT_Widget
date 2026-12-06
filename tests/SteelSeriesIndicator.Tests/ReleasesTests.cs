using SteelSeriesIndicator;
using Xunit;

public class ReleasesTests
{
    [Theory]
    [InlineData("v0.4.0", "0.4.0")]
    [InlineData("V1.2", "1.2.0")]
    [InlineData("1.10.3-beta.1", "1.10.3")]
    [InlineData("v2.0.1+build5", "2.0.1")]
    public void ParseTag_reads_versions(string tag, string expected) =>
        Assert.Equal(Version.Parse(expected), Releases.ParseTag(tag));

    [Theory]
    [InlineData("release-1")]
    [InlineData("")]
    [InlineData(null)]
    public void ParseTag_rejects_non_versions(string tag) => Assert.Null(Releases.ParseTag(tag));

    [Fact]
    public void IsNewer_compares_major_minor_build_only()
    {
        Assert.True(Releases.IsNewer(new Version(0, 5, 0), new Version(0, 4, 0, 0)));
        Assert.False(Releases.IsNewer(new Version(0, 4, 0), new Version(0, 4, 0, 7)));
        Assert.True(Releases.IsNewer(new Version(0, 10, 0), new Version(0, 9, 9)));
        Assert.False(Releases.IsNewer(new Version(1, 0, 1), new Version(1, 1, 0)));
    }

    const string Sample = """
    {
      "tag_name": "v1.2.0", "draft": false, "prerelease": false,
      "html_url": "https://github.com/o/r/releases/tag/v1.2.0", "body": "## What's changed",
      "assets": [
        { "name": "SteelSeriesIndicator.exe", "size": 264596, "browser_download_url": "https://x/fd.exe" },
        { "name": "SteelSeriesIndicator.exe.sha256", "size": 90, "browser_download_url": "https://x/fd.sha256" },
        { "name": "SteelSeriesIndicator-standalone.exe", "size": 49385448, "browser_download_url": "https://x/sc.exe" },
        { "name": "SteelSeriesIndicator-standalone.exe.sha256", "size": 100, "browser_download_url": "https://x/sc.sha256" }
      ]
    }
    """;

    [Fact]
    public void Parse_picks_the_assets_of_the_requested_flavor()
    {
        var fd = Releases.Parse(Sample, Releases.FrameworkExe);
        Assert.Equal(new Version(1, 2, 0), fd.Version);
        Assert.Equal("https://x/fd.exe", fd.ExeUrl);
        Assert.Equal("https://x/fd.sha256", fd.ShaUrl);
        Assert.Equal(264596, fd.ExeSize);

        var sc = Releases.Parse(Sample, Releases.StandaloneExe);
        Assert.Equal("https://x/sc.exe", sc.ExeUrl);
        Assert.Equal("https://x/sc.sha256", sc.ShaUrl);
    }

    [Fact]
    public void Parse_without_checksum_has_no_sha_url()
    {
        var json = Sample.Replace("SteelSeriesIndicator.exe.sha256", "other.txt");
        Assert.Null(Releases.Parse(json, Releases.FrameworkExe).ShaUrl);
    }

    [Theory]
    [InlineData("\"draft\": false", "\"draft\": true")]
    [InlineData("\"prerelease\": false", "\"prerelease\": true")]
    [InlineData("\"v1.2.0\"", "\"nightly\"")]
    public void Parse_ignores_drafts_prereleases_and_odd_tags(string from, string to) =>
        Assert.Null(Releases.Parse(Sample.Replace(from, to), Releases.FrameworkExe));

    [Fact]
    public void Parse_not_found_is_null() => Assert.Null(Releases.Parse("{\"message\":\"Not Found\"}", Releases.FrameworkExe));

    const string Hash = "9f86d081884c7d659a2feaa0c55ad015a3bf4f1b2b0b822cd15d6c15b0f00a08";

    [Theory]
    [InlineData(Hash + "  SteelSeriesIndicator.exe")]
    [InlineData(Hash + "\r\n")]
    [InlineData(Hash + " *SteelSeriesIndicator.exe")]
    [InlineData("9F86D081884C7D659A2FEAA0C55AD015A3BF4F1B2B0B822CD15D6C15B0F00A08")]
    public void ParseChecksum_reads_common_formats(string text) => Assert.Equal(Hash, Releases.ParseChecksum(text));

    [Theory]
    [InlineData("not a hash")]
    [InlineData("")]
    [InlineData("9f86d0818")]
    public void ParseChecksum_rejects_junk(string text) => Assert.Null(Releases.ParseChecksum(text));

    [Theory]
    [InlineData("https://github.com/o/r/releases/tag/v1", true)]
    [InlineData("http://github.com/o/r", false)]
    [InlineData("https://github.com.evil.example/x", false)]
    [InlineData("javascript:alert(1)", false)]
    public void IsSafePage_only_allows_github(string url, bool ok) => Assert.Equal(ok, Releases.IsSafePage(url));
}
