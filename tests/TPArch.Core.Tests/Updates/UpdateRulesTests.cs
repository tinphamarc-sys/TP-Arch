using TPArch.Core.Updates;
using Xunit;

namespace TPArch.Core.Tests.Updates
{
    /// <summary>Cập nhật tool (ADR-0014, 02/11): so phiên bản, đọc JSON GitHub Releases, ghi chú.</summary>
    public class UpdateRulesTests
    {
        private const string Release030 = @"{
  ""url"": ""https://api.github.com/repos/a/b/releases/1"",
  ""html_url"": ""https://github.com/a/b/releases/tag/v0.3.0"",
  ""tag_name"": ""v0.3.0"",
  ""name"": ""TP-Arch 0.3.0"",
  ""draft"": false,
  ""prerelease"": false,
  ""author"": { ""login"": ""x"", ""id"": 1 },
  ""body"": ""## Có gì mới\r\n- **Tab Tiêu chuẩn** làm lại\r\n- Nhớ thiết lập `trên máy`\r\n\r\n\r\n* Sửa lỗi nối tường\r\n\r\n---\r\nCài mới: tải zip"",
  ""assets"": [
    { ""name"": ""other.txt"", ""size"": 5, ""browser_download_url"": ""https://github.com/a/b/releases/download/v0.3.0/other.txt"" },
    { ""name"": ""TPArch-0.3.0.zip"", ""size"": 123456, ""digest"": ""sha256:ABCDEF0123456789abcdef0123456789abcdef0123456789abcdef0123456789"",
      ""browser_download_url"": ""https://github.com/a/b/releases/download/v0.3.0/TPArch-0.3.0.zip"" }
  ]
}";

        private static ReleaseVersion V(string text)
        {
            Assert.True(ReleaseVersion.TryParse(text, out ReleaseVersion v));
            return v;
        }

        [Theory]
        [InlineData("0.3.0", 0, 3, 0)]
        [InlineData("v1.12.4", 1, 12, 4)]
        [InlineData("0.2", 0, 2, 0)]
        [InlineData("0.4.1-beta", 0, 4, 1)]
        [InlineData("0.1.0.0", 0, 1, 0)]
        public void Parses_Versions(string text, int major, int minor, int patch)
        {
            ReleaseVersion v = V(text);

            Assert.Equal(major, v.Major);
            Assert.Equal(minor, v.Minor);
            Assert.Equal(patch, v.Patch);
        }

        [Theory]
        [InlineData("")]
        [InlineData("abc")]
        [InlineData("1")]
        [InlineData("1.x.0")]
        public void Rejects_Bad_Versions(string text)
        {
            Assert.False(ReleaseVersion.TryParse(text, out _));
        }

        [Fact]
        public void Compares_Numerically_Not_As_Text()
        {
            Assert.True(V("0.10.0").CompareTo(V("0.9.9")) > 0);
            Assert.True(V("1.0.0").CompareTo(V("0.99.99")) > 0);
            Assert.Equal(0, V("v0.3.0").CompareTo(V("0.3.0")));
        }

        [Fact]
        public void Finds_Newer_Release_With_Zip_Notes_And_Hash()
        {
            UpdateInfo? info = UpdateRules.FindNewer(Release030, V("0.2.0"));

            Assert.NotNull(info);
            Assert.Equal("0.3.0", info!.Version.ToString());
            Assert.Equal("https://github.com/a/b/releases/download/v0.3.0/TPArch-0.3.0.zip", info.ZipUrl);
            Assert.Equal(123456, info.ZipSize);
            Assert.Equal("abcdef0123456789abcdef0123456789abcdef0123456789abcdef0123456789", info.Sha256);
            Assert.Equal("Có gì mới\n• Tab Tiêu chuẩn làm lại\n• Nhớ thiết lập trên máy\n\n• Sửa lỗi nối tường", info.Notes);
        }

        [Fact]
        public void Same_Or_Older_Release_Is_Not_An_Update()
        {
            Assert.Null(UpdateRules.FindNewer(Release030, V("0.3.0")));
            Assert.Null(UpdateRules.FindNewer(Release030, V("0.4.0")));
        }

        [Fact]
        public void Release_Without_Matching_Zip_Is_Ignored()
        {
            string json = Release030.Replace("TPArch-0.3.0.zip", "TPArch-9.9.9.zip");

            Assert.Null(UpdateRules.FindNewer(json, V("0.2.0")));
        }

        [Fact]
        public void Draft_Or_Prerelease_Is_Ignored()
        {
            Assert.Null(UpdateRules.FindNewer(Release030.Replace("\"draft\": false", "\"draft\": true"), V("0.2.0")));
            Assert.Null(UpdateRules.FindNewer(Release030.Replace("\"prerelease\": false", "\"prerelease\": true"), V("0.2.0")));
        }

        [Fact]
        public void Broken_Json_Or_Bad_Hash_Is_Handled()
        {
            Assert.Null(UpdateRules.FindNewer("{oops", V("0.2.0")));
            Assert.Null(UpdateRules.FindNewer(null, V("0.2.0")));

            UpdateInfo? info = UpdateRules.FindNewer(Release030.Replace("sha256:ABCDEF", "md5:ABCDEF"), V("0.2.0"));
            Assert.NotNull(info);
            Assert.Equal(string.Empty, info!.Sha256);
        }

        [Fact]
        public void Non_Https_Download_Is_Refused()
        {
            string json = Release030.Replace("https://github.com/a/b/releases/download/v0.3.0/TPArch-0.3.0.zip", "http://evil/TPArch-0.3.0.zip");

            Assert.Null(UpdateRules.FindNewer(json, V("0.2.0")));
        }

        [Fact]
        public void Unreleased_Section_Is_Extracted_From_Changelog()
        {
            const string changelog = "# Nhật ký\n\n## Chưa phát hành\n\n- Mới A\n- Mới B\n\n## 0.2.0 — 2026-10-30\n\n- Cũ\n";

            Assert.Equal("- Mới A\n- Mới B", UpdateRules.UnreleasedSection(changelog));
            Assert.Equal(string.Empty, UpdateRules.UnreleasedSection("# Nhật ký\n\n## 0.2.0\n- Cũ"));
        }

        [Fact]
        public void Asset_And_Bundle_Names_Follow_Pack_Release()
        {
            Assert.Equal("TPArch-0.3.0.zip", UpdateRules.AssetName(V("0.3.0")));
            Assert.Equal("TPArch-0.3.0/TPArch.bundle", UpdateRules.BundleFolder(V("0.3.0")));
        }
    }
}
