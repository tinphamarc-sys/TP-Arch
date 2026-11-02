using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Runtime.Serialization;
using System.Text;
using TPArch.Core.Persistence;

namespace TPArch.Core.Updates
{
    /// <summary>Phiên bản dạng "0.3.0" (tag "v0.3.0" cũng nhận). Bất biến.</summary>
    public sealed class ReleaseVersion : IComparable<ReleaseVersion>
    {
        public ReleaseVersion(int major, int minor, int patch)
        {
            Major = major;
            Minor = minor;
            Patch = patch;
        }

        public int Major { get; }

        public int Minor { get; }

        public int Patch { get; }

        public static bool TryParse(string? text, out ReleaseVersion version)
        {
            version = new ReleaseVersion(0, 0, 0);
            string s = (text ?? string.Empty).Trim();
            if (s.StartsWith("v", StringComparison.OrdinalIgnoreCase))
            {
                s = s.Substring(1);
            }

            int dash = s.IndexOfAny(new[] { '-', '+', ' ' });
            if (dash >= 0)
            {
                s = s.Substring(0, dash);
            }

            string[] parts = s.Split('.');
            if (parts.Length < 2 || parts.Length > 4)
            {
                return false;
            }

            var numbers = new int[3];
            for (int i = 0; i < Math.Min(3, parts.Length); i++)
            {
                if (!int.TryParse(parts[i], NumberStyles.None, CultureInfo.InvariantCulture, out numbers[i]))
                {
                    return false;
                }
            }

            version = new ReleaseVersion(numbers[0], numbers[1], numbers[2]);
            return true;
        }

        public int CompareTo(ReleaseVersion? other)
        {
            if (other is null)
            {
                return 1;
            }

            int c = Major.CompareTo(other.Major);
            if (c == 0)
            {
                c = Minor.CompareTo(other.Minor);
            }

            return c != 0 ? c : Patch.CompareTo(other.Patch);
        }

        public bool IsZero => Major == 0 && Minor == 0 && Patch == 0;

        public override string ToString() => $"{Major}.{Minor}.{Patch}";
    }

    /// <summary>Bản phát hành mới tìm được: phiên bản, ghi chú "có gì mới", file zip để tải.</summary>
    public sealed class UpdateInfo
    {
        public UpdateInfo(ReleaseVersion version, string notes, string zipUrl, long zipSize, string sha256, string pageUrl)
        {
            Version = version;
            Notes = notes;
            ZipUrl = zipUrl;
            ZipSize = zipSize;
            Sha256 = sha256;
            PageUrl = pageUrl;
        }

        public ReleaseVersion Version { get; }

        /// <summary>Ghi chú đã làm gọn cho người dùng (gạch đầu dòng "•").</summary>
        public string Notes { get; }

        public string ZipUrl { get; }

        /// <summary>Số byte (0 = không biết).</summary>
        public long ZipSize { get; }

        /// <summary>Mã băm SHA-256 chữ thường (rỗng = GitHub không cấp).</summary>
        public string Sha256 { get; }

        public string PageUrl { get; }
    }

    /// <summary>
    /// Cập nhật tool (ADR-0014, người dùng chốt 02/11): đọc bản mới nhất ở GitHub Releases của repo công khai, so phiên bản, lấy zip <c>TPArch-&lt;v&gt;.zip</c> + ghi chú.
    /// Thuần (không mạng) — Host tải JSON rồi gọi đây. Test <c>UpdateRulesTests</c>.
    /// </summary>
    public static class UpdateRules
    {
        /// <summary>Tên file zip phát hành (tools/pack-release.ps1).</summary>
        public static string AssetName(ReleaseVersion version) => $"TPArch-{version}.zip";

        /// <summary>Thư mục gói trong zip: TPArch-&lt;v&gt;\TPArch.bundle.</summary>
        public static string BundleFolder(ReleaseVersion version) => $"TPArch-{version}/TPArch.bundle";

        /// <summary>
        /// JSON của <c>GET /repos/{owner}/{repo}/releases/latest</c> → bản mới hơn <paramref name="current"/>; không mới hơn / bản nháp / thiếu zip / JSON hỏng → null.
        /// </summary>
        public static UpdateInfo? FindNewer(string? json, ReleaseVersion current)
        {
            GitHubRelease? release = ParseRelease(json);
            if (release is null || release.Draft || release.Prerelease
                || !ReleaseVersion.TryParse(release.TagName, out ReleaseVersion version) || version.CompareTo(current) <= 0)
            {
                return null;
            }

            string wanted = AssetName(version);
            GitHubAsset? asset = (release.Assets ?? new List<GitHubAsset>())
                .FirstOrDefault(a => string.Equals(a.Name, wanted, StringComparison.OrdinalIgnoreCase));
            if (asset is null || string.IsNullOrWhiteSpace(asset.DownloadUrl)
                || !asset.DownloadUrl!.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
            {
                return null;
            }

            return new UpdateInfo(version, FormatNotes(release.Body), asset.DownloadUrl!, Math.Max(0, asset.Size), Sha256Of(asset.Digest), release.PageUrl ?? string.Empty);
        }

        /// <summary>
        /// Ghi chú markdown → chữ thường: bỏ dấu tiêu đề "#", "**", "`"; gạch đầu dòng "-" / "*" → "•"; bỏ dòng trống thừa; từ dòng "---" trở đi (hướng dẫn cài
        /// chỉ cho trang GitHub — release.yml) bỏ hết.
        /// </summary>
        public static string FormatNotes(string? body)
        {
            if (string.IsNullOrWhiteSpace(body))
            {
                return string.Empty;
            }

            var lines = new List<string>();
            foreach (string raw in body!.Replace("\r\n", "\n").Split('\n'))
            {
                string line = raw.TrimEnd();
                if (line.Trim() == "---")
                {
                    break;
                }

                string trimmed = line.TrimStart();
                int indent = line.Length - trimmed.Length;
                if (trimmed.StartsWith("#", StringComparison.Ordinal))
                {
                    trimmed = trimmed.TrimStart('#').Trim();
                    indent = 0;
                }
                else if (trimmed.StartsWith("- ", StringComparison.Ordinal) || trimmed.StartsWith("* ", StringComparison.Ordinal))
                {
                    trimmed = "• " + trimmed.Substring(2).TrimStart();
                }

                trimmed = trimmed.Replace("**", string.Empty).Replace("`", string.Empty);
                if (trimmed.Length == 0 && (lines.Count == 0 || lines[lines.Count - 1].Length == 0))
                {
                    continue;
                }

                lines.Add(new string(' ', Math.Min(indent, 6)) + trimmed);
            }

            while (lines.Count > 0 && lines[lines.Count - 1].Length == 0)
            {
                lines.RemoveAt(lines.Count - 1);
            }

            return string.Join("\n", lines);
        }

        /// <summary>
        /// Mục "## Chưa phát hành" của docs/CHANGELOG.md (ghi chú cho bản sắp phát hành); không có → rỗng. Release workflow cũng tách y hệt (bằng PowerShell).
        /// </summary>
        public static string UnreleasedSection(string? changelog, string heading = "## Chưa phát hành")
        {
            if (string.IsNullOrEmpty(changelog))
            {
                return string.Empty;
            }

            var result = new StringBuilder();
            bool inside = false;
            foreach (string raw in changelog!.Replace("\r\n", "\n").Split('\n'))
            {
                if (raw.StartsWith("## ", StringComparison.Ordinal))
                {
                    if (inside)
                    {
                        break;
                    }

                    inside = string.Equals(raw.Trim(), heading, StringComparison.Ordinal);
                    continue;
                }

                if (inside)
                {
                    result.Append(raw).Append('\n');
                }
            }

            return result.ToString().Trim();
        }

        private static string Sha256Of(string? digest)
        {
            string d = (digest ?? string.Empty).Trim();
            const string prefix = "sha256:";
            if (!d.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            {
                return string.Empty;
            }

            string hex = d.Substring(prefix.Length).ToLowerInvariant();
            return hex.Length == 64 && hex.All(c => (c >= '0' && c <= '9') || (c >= 'a' && c <= 'f')) ? hex : string.Empty;
        }

        private static GitHubRelease? ParseRelease(string? json)
        {
            if (string.IsNullOrWhiteSpace(json))
            {
                return null;
            }

            try
            {
                return JsonCodec.Deserialize<GitHubRelease>(json!);
            }
            catch (Exception)
            {
                return null;
            }
        }

        [DataContract]
        private sealed class GitHubRelease
        {
            [DataMember(Name = "tag_name")]
            public string? TagName { get; set; }

            [DataMember(Name = "body")]
            public string? Body { get; set; }

            [DataMember(Name = "html_url")]
            public string? PageUrl { get; set; }

            [DataMember(Name = "draft")]
            public bool Draft { get; set; }

            [DataMember(Name = "prerelease")]
            public bool Prerelease { get; set; }

            [DataMember(Name = "assets")]
            public List<GitHubAsset>? Assets { get; set; }
        }

        [DataContract]
        private sealed class GitHubAsset
        {
            [DataMember(Name = "name")]
            public string? Name { get; set; }

            [DataMember(Name = "browser_download_url")]
            public string? DownloadUrl { get; set; }

            [DataMember(Name = "size")]
            public long Size { get; set; }

            [DataMember(Name = "digest")]
            public string? Digest { get; set; }
        }
    }
}
