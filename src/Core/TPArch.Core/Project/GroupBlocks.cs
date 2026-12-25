using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Runtime.Serialization;
using System.Text;
using TPArch.Core.Geometry;
using TPArch.Core.Grids;
using TPArch.Core.Interop;
using TPArch.Core.Persistence;

namespace TPArch.Core.Project
{
    /// <summary>Nhóm của block nhóm (ADR-0022, spec room-deploy "Workflow v3"): mỗi tầng 3 block.</summary>
    public static class GroupBlockGroups
    {
        /// <summary>Tường, cửa, cột, dầm, sàn.</summary>
        public const string Walls = "TUONG";

        /// <summary>Hệ trục (lưới trục, trục, bóng trục).</summary>
        public const string Grid = "TRUC";

        /// <summary>Vật dụng (đồ nội thất).</summary>
        public const string Furniture = "VATDUNG";

        public static readonly IReadOnlyList<string> All = new[] { Walls, Grid, Furniture };

        /// <summary>Nền đối tác (27/11, spec partner-base): bản chép nét đối tác đổi layer chuẩn — KHÔNG phải block nhóm của tầng (không nằm trong <see cref="All"/>).</summary>
        public const string PartnerBase = "NEN";

        /// <summary>Đồ đạc của nền đối tác (spec deploy-components C1a — tách khỏi block tường + cột + cửa <see cref="PartnerBase"/>, như TUONG / VATDUNG của mô hình).</summary>
        public const string PartnerFurniture = "NEN_VATDUNG";

        /// <summary>
        /// Bản chèn XREF đã chuẩn hóa (X5, spec xref-normalize "Triển khai trên file tổng"): mặt bằng triển khai trên file tổng = bản chèn xref cắt theo đường bao, như block
        /// nhóm. Mã nhóm = tiền tố + tên block xref (mỗi xref một bản chèn).
        /// </summary>
        public const string XrefPrefix = "XREF:";

        /// <summary>
        /// Block ĐỐI TÁC mở tại chỗ để chuẩn hóa (V7c, spec normalize mục 4): block của đối tác giữ nguyên tên, nội dung đổi sang toạ độ thật → tường / cửa tool dựng bên trong
        /// đọc như block nhóm. KHÔNG thuộc tầng / lưới nào (không nằm trong <see cref="All"/>) — mọi đường "block tầng" bỏ qua (<see cref="PartnerBlockRules.IsPartner"/>).
        /// </summary>
        public const string Partner = "DOITAC";

        /// <summary>Mã nhóm của xref <paramref name="block"/>.</summary>
        public static string Xref(string block) => XrefPrefix + (block ?? string.Empty);

        /// <summary>Tên block xref của mã nhóm; không phải nhóm xref → null.</summary>
        public static string? XrefName(string? group) =>
            group != null && group.StartsWith(XrefPrefix, StringComparison.Ordinal) && group.Length > XrefPrefix.Length ? group.Substring(XrefPrefix.Length) : null;

        /// <summary>Hạng mục kịch bản bản vẽ (<see cref="ViewCategories"/>) của cả block nhóm — bản vẽ kịch bản chép NGUYÊN bản chèn block nhóm.</summary>
        public static string? ViewCategory(string? group) => group switch
        {
            Walls => ViewCategories.Walls,
            Grid => ViewCategories.Grid,
            Furniture => ViewCategories.Furniture,
            _ => null,
        };

        /// <summary>
        /// Nhóm của một đối tượng BIM theo loại vân tay (<see cref="BimKinds"/>); null = chú thích / khung nhìn → ở NGOÀI block (dim, tag, cos, ký hiệu, khung, bảng…).
        /// </summary>
        public static string? Of(string? kind)
        {
            switch (kind)
            {
                case BimKinds.Wall:
                case BimKinds.WallLine:
                case BimKinds.WallRegion:
                case BimKinds.Door:
                case BimKinds.Column:
                case BimKinds.Beam:
                case BimKinds.Slab:
                    return Walls;
                case BimKinds.Grid:
                case BimKinds.GridAxis:
                case BimKinds.GridBubble:
                case BimKinds.GridAxisPiece:
                    return Grid;
                case BimKinds.Furniture:
                    return Furniture;
                default:
                    return null;
            }
        }
    }

    /// <summary>
    /// Tên block nhóm (người dùng chốt 11/11): mẫu chỉnh được ở ⚙ Đặt tên, mặc định <see cref="DefaultPattern"/> → KIMTON-MBT1-TUONG. Chữ không dấu, hoa, chỉ chữ số
    /// và <c>-</c> <c>_</c> <c>.</c> (tên block AutoCAD đọc được mọi máy).
    /// </summary>
    public static class GroupBlockNames
    {
        public const string DefaultPattern = "{DA}-{VITRI}-{NHOM}";

        /// <summary>Mã dự án khi không có tên lẫn mã.</summary>
        public const string FallbackCode = "DA";

        private const int MaxCodeLength = 12;

        /// <summary>Mã dự án: ô "Mã dự án" nếu có, không thì rút từ tên (bỏ dấu, hoa, bỏ khoảng trắng, tối đa 12 ký tự), trống → <see cref="FallbackCode"/>.</summary>
        public static string ProjectCode(ProjectInfo? info)
        {
            string code = Clean(info?.Code);
            if (code.Length > 0)
            {
                return code;
            }

            code = Clean(info?.Name);
            if (code.Length > MaxCodeLength)
            {
                code = code.Substring(0, MaxCodeLength);
            }

            return code.Length > 0 ? code : FallbackCode;
        }

        /// <summary>
        /// Vị trí của mặt bằng tầng: "MB" + mã tầng. Tên tầng bắt đầu bằng "Tầng" → "T" + phần sau (số giữ nguyên, chữ lấy chữ đầu): Tầng 1 → MBT1, Tầng hầm 1 → MBTH1,
        /// Tầng lửng → MBTL; tên khác → bỏ dấu, viết liền: Mái → MBMAI, Tum → MBTUM.
        /// </summary>
        public static string LevelLocation(string? levelName) => "MB" + LevelCode(levelName);

        /// <summary>Vị trí của mặt cắt / mặt đứng phòng: "MC" + hướng (A, B…) + "-" + mã phòng → MCA-P1.</summary>
        public static string SectionLocation(string? viewKey, string? roomCode)
        {
            string key = Clean(viewKey);
            string room = Clean(roomCode);
            return "MC" + key + (room.Length > 0 ? "-" + room : string.Empty);
        }

        /// <summary>
        /// Vị trí của mặt cắt sau khi đổi tên (A → 1): MCA-P1 → MC1-P1, phần mã phòng giữ nguyên. Vị trí không phải của mặt cắt <paramref name="oldKey"/> / tên bỏ dấu như nhau → null.
        /// </summary>
        public static string? RenameSection(string? location, string? oldKey, string? newKey)
        {
            string text = Clean(location), from = SectionLocation(oldKey, null), to = SectionLocation(newKey, null);
            return from != to && text.StartsWith(from, StringComparison.Ordinal) && (text.Length == from.Length || text[from.Length] == '-') ? to + text.Substring(from.Length) : null;
        }

        /// <summary>Mẫu tên thiếu phần phân biệt → câu báo ngắn (3 block / các tầng sẽ trùng tên, tool phải thêm hậu tố); mẫu trống (= mặc định) hoặc đủ → null.</summary>
        public static string? PatternProblem(string? pattern)
        {
            if (string.IsNullOrWhiteSpace(pattern))
            {
                return null;
            }

            if (pattern!.IndexOf("{NHOM}", StringComparison.OrdinalIgnoreCase) < 0)
            {
                return "Thiếu {NHOM} — 3 block sẽ trùng tên";
            }

            return pattern.IndexOf("{VITRI}", StringComparison.OrdinalIgnoreCase) < 0 ? "Thiếu {VITRI} — các tầng sẽ trùng tên" : null;
        }

        /// <summary>Ghép tên theo mẫu; mẫu trống → mặc định. Ký tự cấm trong tên block bị bỏ, dấu nối thừa (phần trống) bị gộp.</summary>
        public static string Compose(string? pattern, string code, string location, string group)
        {
            string text = string.IsNullOrWhiteSpace(pattern) ? DefaultPattern : pattern!;
            text = Replace(text, "{DA}", Clean(code));
            text = Replace(text, "{VITRI}", Clean(location));
            text = Replace(text, "{NHOM}", Clean(group));
            string name = Clean(text);
            while (name.Contains("--") || name.Contains("__"))
            {
                name = name.Replace("--", "-").Replace("__", "_");
            }

            name = name.Trim('-', '_', '.');
            return name.Length > 0 ? name : FallbackCode + "-" + Clean(group);
        }

        /// <summary>
        /// Tên block nhóm sau khi đổi Mã dự án (người dùng 27/11: tự đổi tên hết khi đổi Mã dự án): thay đoạn mã cũ đứng riêng (giữa đầu / cuối tên hoặc dấu <c>- _ .</c>) bằng
        /// mã mới. Không thấy mã cũ / hai mã như nhau → null.
        /// </summary>
        public static string? RenameCode(string? name, string? oldCode, string? newCode)
        {
            string from = Clean(oldCode), to = Clean(newCode);
            if (string.IsNullOrEmpty(name) || from.Length == 0 || to.Length == 0 || string.Equals(from, to, StringComparison.Ordinal))
            {
                return null;
            }

            bool Edge(int i) => i < 0 || i >= name!.Length || name[i] == '-' || name[i] == '_' || name[i] == '.';
            for (int at = name!.IndexOf(from, StringComparison.OrdinalIgnoreCase); at >= 0; at = name.IndexOf(from, at + 1, StringComparison.OrdinalIgnoreCase))
            {
                if (Edge(at - 1) && Edge(at + from.Length))
                {
                    return name.Substring(0, at) + to + name.Substring(at + from.Length);
                }
            }

            return null;
        }

        /// <summary>Bỏ dấu tiếng Việt, viết hoa, chỉ giữ chữ / số và <c>- _ .</c> (khoảng trắng và ký tự khác bị bỏ).</summary>
        public static string Clean(string? text)
        {
            if (string.IsNullOrEmpty(text))
            {
                return string.Empty;
            }

            var builder = new StringBuilder();
            foreach (char raw in text!.Replace('đ', 'd').Replace('Đ', 'D').Normalize(NormalizationForm.FormD))
            {
                if (CharUnicodeInfo.GetUnicodeCategory(raw) == UnicodeCategory.NonSpacingMark)
                {
                    continue;
                }

                char c = char.ToUpperInvariant(raw);
                if ((c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9') || c == '-' || c == '_' || c == '.')
                {
                    builder.Append(c);
                }
            }

            return builder.ToString();
        }

        private static string LevelCode(string? levelName)
        {
            string[] words = Words(levelName);
            if (words.Length == 0)
            {
                return string.Empty;
            }

            if (words[0] != "TANG")
            {
                return string.Concat(words);
            }

            var builder = new StringBuilder("T");
            foreach (string word in words.Skip(1))
            {
                builder.Append(char.IsDigit(word[0]) ? word : word.Substring(0, 1));
            }

            return builder.ToString();
        }

        private static string[] Words(string? text)
        {
            if (string.IsNullOrWhiteSpace(text))
            {
                return Array.Empty<string>();
            }

            return text!.Split(new[] { ' ', '\t', '-', '_', '.' }, StringSplitOptions.RemoveEmptyEntries)
                .Select(Clean)
                .Where(w => w.Length > 0)
                .ToArray();
        }

        private static string Replace(string text, string token, string value)
        {
            int index;
            while ((index = text.IndexOf(token, StringComparison.OrdinalIgnoreCase)) >= 0)
            {
                text = text.Substring(0, index) + value + text.Substring(index + token.Length);
            }

            return text;
        }
    }

    /// <summary>Chọn thành viên khi đóng block tầng (ADR-0022).</summary>
    public static class GroupBlockMembers
    {
        private static readonly System.Text.RegularExpressions.Regex LevelPattern =
            new System.Text.RegularExpressions.Regex("\"levelId\"\\s*:\\s*\"([^\"]*)\"", System.Text.RegularExpressions.RegexOptions.CultureInvariant);

        /// <summary>Mã tầng ghi trong dữ liệu JSON của đối tượng (trường <c>levelId</c> đầu tiên); không có / trống → null (không lọc theo tầng).</summary>
        public static string? LevelIdOf(string? payload)
        {
            if (string.IsNullOrEmpty(payload))
            {
                return null;
            }

            System.Text.RegularExpressions.Match match = LevelPattern.Match(payload);
            return match.Success && match.Groups[1].Value.Length > 0 ? match.Groups[1].Value : null;
        }

        private static readonly System.Text.RegularExpressions.Regex HostPattern =
            new System.Text.RegularExpressions.Regex("\"wallHandle\"\\s*:\\s*(\\d+)", System.Text.RegularExpressions.RegexOptions.CultureInvariant);

        /// <summary>Handle tường chủ ghi trong dữ liệu cửa (<c>wallHandle</c>); không có → 0. Cửa đi theo tường chủ khi đóng block (không theo vị trí riêng).</summary>
        public static long HostHandleOf(string? payload)
        {
            if (string.IsNullOrEmpty(payload))
            {
                return 0;
            }

            System.Text.RegularExpressions.Match match = HostPattern.Match(payload);
            return match.Success && long.TryParse(match.Groups[1].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out long handle) ? handle : 0;
        }

        /// <summary>Đối tượng thuộc tầng đang đóng: không ghi tầng (đồ, cửa, lưới) → theo vị trí; có ghi → phải đúng tầng.</summary>
        public static bool OnLevel(string? payload, string levelId)
        {
            string? own = LevelIdOf(payload);
            return own is null || string.Equals(own, levelId, StringComparison.Ordinal);
        }
    }

    /// <summary>Gốc block nhóm (ADR-0022): giao trục đầu của hai nhóm trục đầu tiên (vd. 1-A).</summary>
    public static class GroupBlockOrigin
    {
        /// <summary>
        /// Điểm (toạ độ thật) giao của trục ĐẦU nhóm thứ nhất với trục ĐẦU nhóm đầu tiên cắt nó; không có nút đó (lưới một nhóm, trục lẻ) → góc trái dưới khung bao
        /// lưới; lưới trống → gốc đặt lưới.
        /// </summary>
        public static Vector2 Of(PlacedGrid placed)
        {
            if (placed is null)
            {
                throw new ArgumentNullException(nameof(placed));
            }

            return placed.FirstNode();
        }
    }

    /// <summary>
    /// Dữ liệu một block nhóm (ADR-0022) — envelope <c>tpa.groupblock</c> trên ĐỊNH NGHĨA block (khóa <see cref="GroupBlockStorage.Key"/>). Nội dung định nghĩa giữ
    /// TOẠ ĐỘ THẬT (điểm gốc block = <see cref="OriginX"/>, <see cref="OriginY"/>; bản chèn gốc đặt đúng điểm đó) → bộ đọc mô hình đọc thẳng, không cần biến đổi.
    /// </summary>
    [DataContract]
    public sealed class GroupBlockData
    {
        public GroupBlockData()
        {
            SetDefaults();
        }

        [DataMember(Name = "levelId", Order = 1)]
        public string LevelId { get; set; } = null!;

        /// <summary><see cref="GroupBlockGroups"/>: TUONG / TRUC / VATDUNG.</summary>
        [DataMember(Name = "group", Order = 2)]
        public string Group { get; set; } = null!;

        /// <summary>Vị trí trong tên (MBT1…), để đặt lại tên khi đổi mã dự án / mẫu tên.</summary>
        [DataMember(Name = "location", Order = 3)]
        public string Location { get; set; } = null!;

        /// <summary>Handle block lưới (neo TPA_LUOI_) của mặt bằng lúc đóng — 0 = không có lưới.</summary>
        [DataMember(Name = "gridHandle", Order = 4)]
        public long GridHandle { get; set; }

        [DataMember(Name = "originX", Order = 5)]
        public double OriginX { get; set; }

        [DataMember(Name = "originY", Order = 6)]
        public double OriginY { get; set; }

        /// <summary>Handle bản chèn GỐC ở Model (mặt bằng gốc) — 0 = block đóng trước khi có trường này (tìm bản chèn ở Model đặt tại gốc).</summary>
        [DataMember(Name = "sourceHandle", Order = 7)]
        public long SourceHandle { get; set; }

        /// <summary>Đang mở để sửa bằng tool (B3): nội dung tạm ở Model (giữ handle), định nghĩa trống; trích đoạn trỏ tạm sang bản chụp <see cref="Snapshot"/>.</summary>
        [DataMember(Name = "editing", Order = 8)]
        public bool Editing { get; set; }

        /// <summary>Tên block bản chụp hình cũ lúc mở sửa (trích đoạn hiện tạm) — trống khi không sửa.</summary>
        [DataMember(Name = "snapshot", Order = 9)]
        public string Snapshot { get; set; } = null!;

        /// <summary>
        /// Handle các đối tượng của block lúc Mở để sửa (B3) — Lưu gom lại ĐỦ các đối tượng này (còn sống ở Model) + đối tượng mới theo quy tắc chọn; nét người dùng / đối
        /// tác vẽ thêm trong block, tường bị dời ra ngoài khung lưới không bị rơi ra ngoài.
        /// </summary>
        [DataMember(Name = "members", Order = 10)]
        public List<long> Members { get; set; } = null!;

        /// <summary>
        /// Loại block nhóm: rỗng = mặt bằng tầng (B1–B4, nội dung là MÔ HÌNH, toạ độ thật); <see cref="SectionBlockRules.Kind"/> = mặt cắt phòng (B5 — hình vẽ của một bộ
        /// triển khai, toạ độ = hình − gốc; bộ đọc mô hình bỏ qua). Thêm trường có mặc định → không tăng phiên bản.
        /// </summary>
        [DataMember(Name = "viewKind", Order = 11, EmitDefaultValue = false)]
        public string ViewKind { get; set; } = null!;

        /// <summary>Mặt cắt phòng: mã bộ triển khai + tên hình (A, B…).</summary>
        [DataMember(Name = "deployId", Order = 12, EmitDefaultValue = false)]
        public string DeployId { get; set; } = null!;

        [DataMember(Name = "viewKey", Order = 13, EmitDefaultValue = false)]
        public string ViewKey { get; set; } = null!;

        /// <summary>Mặt cắt phòng: băm vân tay nội dung lúc tool vẽ — khác = bị sửa tay.</summary>
        [DataMember(Name = "contentHash", Order = 14, EmitDefaultValue = false)]
        public string ContentHash { get; set; } = null!;

        /// <summary>Mặt cắt phòng: băm hình sinh từ mô hình lúc vẽ (<see cref="SectionBlockRules.GeneratedHash"/>) — khác = mô hình đã đổi.</summary>
        [DataMember(Name = "modelHash", Order = 15, EmitDefaultValue = false)]
        public string ModelHash { get; set; } = null!;

        /// <summary>Mặt cắt phòng bị sửa tay: băm nội dung đã báo "không khớp"; khối Hệ trục: đã báo khối bị kéo méo (không báo lặp sau mỗi lệnh).</summary>
        [DataMember(Name = "seenHash", Order = 16, EmitDefaultValue = false)]
        public string SeenHash { get; set; } = null!;

        /// <summary>Mặt cắt phòng: ánh xạ hình ↔ mô hình lúc vẽ (đọc ngược vị trí cửa).</summary>
        [DataMember(Name = "mapping", Order = 17, EmitDefaultValue = false)]
        public SectionMapping? Mapping { get; set; }

        /// <summary>Block đối tác đang mở tại chỗ (V7c): mốc handle + vùng của block lúc mở — Xong gom đối tượng vẽ thêm. null khi không mở. Trường có mặc định → không tăng phiên bản.</summary>
        [DataMember(Name = "partnerEdit", Order = 18, EmitDefaultValue = false)]
        public PartnerBlockEdit? PartnerEdit { get; set; }

        public bool IsSection => string.Equals(ViewKind, SectionBlockRules.Kind, StringComparison.Ordinal);

        public Vector2 Origin => new Vector2(OriginX, OriginY);

        /// <summary>Tên block bản chụp cho định nghĩa <paramref name="name"/> (ký tự <c>$</c> — không trùng tên block nhóm).</summary>
        public static string SnapshotName(string name) => name + "$TAM";

        [OnDeserializing]
        private void OnDeserializing(StreamingContext context) => SetDefaults();

        [OnDeserialized]
        private void OnDeserialized(StreamingContext context)
        {
            LevelId ??= string.Empty;
            Group ??= string.Empty;
            Location ??= string.Empty;
            Snapshot ??= string.Empty;
            Members ??= new List<long>();
            ViewKind ??= string.Empty;
            DeployId ??= string.Empty;
            ViewKey ??= string.Empty;
            ContentHash ??= string.Empty;
            ModelHash ??= string.Empty;
            SeenHash ??= string.Empty;
        }

        private void SetDefaults()
        {
            LevelId = string.Empty;
            Group = string.Empty;
            Location = string.Empty;
            Snapshot = string.Empty;
            Members = new List<long>();
            ViewKind = string.Empty;
            DeployId = string.Empty;
            ViewKey = string.Empty;
            ContentHash = string.Empty;
            ModelHash = string.Empty;
            SeenHash = string.Empty;
        }
    }

    /// <summary>
    /// Tầng / lưới người dùng đã TÁCH block (Trả block tầng) — Triển khai phòng không tự đóng lại (câu chốt 8: chỉ "lần đầu"). Lưu trong NOD (khóa
    /// <see cref="GroupBlockStorage.OptOutKey"/>); Đóng block tầng bằng tay xóa khỏi danh sách.
    /// </summary>
    [DataContract]
    public sealed class GroupBlockOptOut
    {
        [DataMember(Name = "keys", Order = 1)]
        public List<string> Keys { get; set; } = new List<string>();

        /// <summary>Khóa một mặt bằng: mã tầng + handle block lưới.</summary>
        public static string KeyOf(string levelId, long gridHandle) =>
            (levelId ?? string.Empty) + "|" + gridHandle.ToString(CultureInfo.InvariantCulture);

        public bool Contains(string levelId, long gridHandle) => Keys.Contains(KeyOf(levelId, gridHandle));

        /// <summary>Thêm (<paramref name="off"/>) / bỏ khóa; trả true khi danh sách đổi.</summary>
        public bool Set(string levelId, long gridHandle, bool off)
        {
            string key = KeyOf(levelId, gridHandle);
            if (off)
            {
                if (Keys.Contains(key))
                {
                    return false;
                }

                Keys.Add(key);
                return true;
            }

            return Keys.Remove(key);
        }

        [OnDeserialized]
        private void OnDeserialized(StreamingContext context) => Keys ??= new List<string>();
    }

    public static class GroupBlockStorage
    {
        public const string DataType = "tpa.groupblock";

        /// <summary>Khóa XRecord trên định nghĩa block (riêng, không lẫn TPA_DATA của đối tượng).</summary>
        public const string Key = "TPA_GROUPBLOCK";

        public static readonly EnvelopeSerializer<GroupBlockData> Serializer = new EnvelopeSerializer<GroupBlockData>(DataType, 1);

        /// <summary>Khóa NOD danh sách mặt bằng đã tách block (<see cref="GroupBlockOptOut"/>).</summary>
        public const string OptOutKey = "TPA_GROUPBLOCK_OFF";

        public static readonly EnvelopeSerializer<GroupBlockOptOut> OptOut = new EnvelopeSerializer<GroupBlockOptOut>("tpa.groupblock.off", 1);

        public static bool IsGroupBlock(DataEnvelope? envelope) =>
            envelope != null && string.Equals(envelope.Type, DataType, StringComparison.Ordinal);
    }
}
