using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Runtime.Serialization;
using TPArch.Core.Geometry;
using TPArch.Core.Persistence;

namespace TPArch.Core.Sheets
{
    /// <summary>
    /// Khung bản vẽ trên Model (R1b, ADR-0007 mục 4, spec docs/specs/ui/README.md mục 4): khung giấy khổ A0–A4 × tỷ lệ + khung tên.
    /// Lưu trên BlockReference của khung; gốc khung = góc trái dưới tờ giấy.
    /// </summary>
    [DataContract]
    public sealed class SheetFrame
    {
        public SheetFrame()
        {
            SetDefaults();
        }

        [DataMember(Name = "id", Order = 1)]
        public string Id { get; set; } = null!;

        /// <summary>Số hiệu: "KT-01" (đánh lại khi sắp xếp).</summary>
        [DataMember(Name = "number", Order = 2)]
        public string Number { get; set; } = null!;

        /// <summary>Tên bản vẽ: "Mặt bằng tầng 1".</summary>
        [DataMember(Name = "name", Order = 3)]
        public string Name { get; set; } = null!;

        /// <summary>Nhóm: "Kiến trúc", "Nội thất"… (<see cref="SheetRules.Groups"/>).</summary>
        [DataMember(Name = "group", Order = 4)]
        public string Group { get; set; } = null!;

        /// <summary>Khổ giấy: "A0" … "A4".</summary>
        [DataMember(Name = "paper", Order = 5)]
        public string Paper { get; set; } = null!;

        /// <summary>Đặt giấy nằm ngang (mặc định) hay dọc.</summary>
        [DataMember(Name = "landscape", Order = 6)]
        public bool Landscape { get; set; }

        /// <summary>Tỷ lệ 1:n.</summary>
        [DataMember(Name = "scale", Order = 7)]
        public double Scale { get; set; }

        /// <summary>Thứ tự trong nhóm (đánh số theo thứ tự này).</summary>
        [DataMember(Name = "sortIndex", Order = 8)]
        public int SortIndex { get; set; }

        /// <summary>Ngày (dd/MM/yyyy) ghi ở khung tên.</summary>
        [DataMember(Name = "date", Order = 9)]
        public string Date { get; set; } = null!;

        public SheetFrame Clone() => (SheetFrame)MemberwiseClone();

        [OnDeserializing]
        private void OnDeserializing(StreamingContext context) => SetDefaults();

        private void SetDefaults()
        {
            Id = Guid.NewGuid().ToString("D");
            Number = string.Empty;
            Name = string.Empty;
            Group = SheetRules.Groups[0].Name;
            Paper = "A1";
            Landscape = true;
            Scale = 100;
            Date = string.Empty;
        }
    }

    /// <summary>Thông tin dự án điền vào khung tên.</summary>
    public sealed class TitleInfo
    {
        public string Project { get; set; } = string.Empty;

        public string Owner { get; set; } = string.Empty;

        public string Address { get; set; } = string.Empty;

        public string Company { get; set; } = string.Empty;

        public string Author { get; set; } = string.Empty;
    }

    /// <summary>Một dòng chữ trong khung (toạ độ cục bộ khung: gốc = góc trái dưới tờ giấy, đơn vị bản vẽ).</summary>
    public sealed class SheetText
    {
        public SheetText(Vector2 position, double height, string text, bool centered = false, string key = "")
        {
            Position = position;
            Height = height;
            Text = text ?? string.Empty;
            Centered = centered;
            Key = key ?? string.Empty;
        }

        /// <summary>Tên thuộc tính (khung tên, ADR-0011 I7) — khác rỗng: chữ này là thuộc tính đối tác sửa được, không phải chữ cố định.</summary>
        public string Key { get; }

        /// <summary>Chân trái chữ (hoặc tâm khi <see cref="Centered"/>).</summary>
        public Vector2 Position { get; }

        public double Height { get; }

        public string Text { get; }

        public bool Centered { get; }
    }

    /// <summary>Hình vẽ (nét mảnh / nét đậm + chữ) — khung tên, bảng danh mục.</summary>
    public sealed class SheetDrawing
    {
        public List<Segment2> Thin { get; } = new List<Segment2>();

        public List<Segment2> Thick { get; } = new List<Segment2>();

        public List<SheetText> Texts { get; } = new List<SheetText>();

        public double Width { get; set; }

        public double Height { get; set; }
    }

    /// <summary>Quy tắc bộ bản vẽ (thuần, có test <c>SheetRulesTests</c>).</summary>
    public static class SheetRules
    {
        /// <summary>Nhóm bản vẽ theo thứ tự đánh số, kèm tiền tố số hiệu.</summary>
        public static readonly IReadOnlyList<(string Name, string Prefix)> Groups = new[]
        {
            ("Kiến trúc", "KT"),
            ("Nội thất", "NT"),
            ("Kết cấu", "KC"),
            ("Điện nước", "ĐN"),
            ("Khác", "BV"),
        };

        /// <summary>Khổ ISO A (mm, cạnh dài × cạnh ngắn).</summary>
        public static readonly IReadOnlyList<(string Name, double Long, double Short)> Papers = new[]
        {
            ("A0", 1189.0, 841.0),
            ("A1", 841.0, 594.0),
            ("A2", 594.0, 420.0),
            ("A3", 420.0, 297.0),
            ("A4", 297.0, 210.0),
        };

        /// <summary>Lề khung bản vẽ (mm giấy): trái 25 (đóng tập), còn lại 10 — A4 dọc dùng 20 / 5.</summary>
        public const double MarginBinding = 25;

        public const double Margin = 10;

        /// <summary>Kích thước tờ giấy trên Model = khổ (mm) × tỷ lệ.</summary>
        public static (double Width, double Height) Size(SheetFrame sheet)
        {
            var paper = Papers.FirstOrDefault(p => string.Equals(p.Name, sheet.Paper, StringComparison.OrdinalIgnoreCase));
            double lng = paper.Long > 0 ? paper.Long : Papers[1].Long;
            double sht = paper.Long > 0 ? paper.Short : Papers[1].Short;

            double s = sheet.Scale > 0 ? sheet.Scale : 1;
            return sheet.Landscape ? (lng * s, sht * s) : (sht * s, lng * s);
        }

        public static string Prefix(string group) =>
            Groups.FirstOrDefault(g => string.Equals(g.Name, group, StringComparison.OrdinalIgnoreCase)).Prefix ?? "BV";

        /// <summary>Thứ tự nhóm (nhóm lạ xếp cuối).</summary>
        public static int GroupOrder(string group)
        {
            for (int i = 0; i < Groups.Count; i++)
            {
                if (string.Equals(Groups[i].Name, group, StringComparison.OrdinalIgnoreCase))
                {
                    return i;
                }
            }

            return Groups.Count;
        }

        /// <summary>Sắp xếp: theo nhóm rồi theo thứ tự trong nhóm, rồi số hiệu.</summary>
        public static List<SheetFrame> Ordered(IEnumerable<SheetFrame> sheets) =>
            (sheets ?? Enumerable.Empty<SheetFrame>())
                .OrderBy(s => GroupOrder(s.Group)).ThenBy(s => s.SortIndex).ThenBy(s => s.Number, StringComparer.Ordinal).ToList();

        /// <summary>Đánh số lại: mỗi nhóm "TIỀN-TỐ-01, 02…" theo thứ tự; SortIndex = 1, 2, … trong nhóm. Trả về số khung đổi số hiệu.</summary>
        public static int Renumber(IEnumerable<SheetFrame> sheets)
        {
            int changed = 0;
            foreach (IGrouping<string, SheetFrame> group in Ordered(sheets).GroupBy(s => s.Group))
            {
                int i = 0;
                foreach (SheetFrame sheet in group)
                {
                    i++;
                    string number = Prefix(group.Key) + "-" + i.ToString("00", CultureInfo.InvariantCulture);
                    if (!string.Equals(sheet.Number, number, StringComparison.Ordinal))
                    {
                        changed++;
                    }

                    sheet.Number = number;
                    sheet.SortIndex = i;
                }
            }

            return changed;
        }

        /// <summary>SortIndex cho khung mới: cuối nhóm.</summary>
        public static int NextSortIndex(IEnumerable<SheetFrame> sheets, string group) =>
            (sheets ?? Enumerable.Empty<SheetFrame>()).Where(s => string.Equals(s.Group, group, StringComparison.OrdinalIgnoreCase))
                .Select(s => s.SortIndex).DefaultIfEmpty(0).Max() + 1;

        /// <summary>
        /// Dời một khung lên (-1) / xuống (+1) trong nhóm: đổi SortIndex với khung kề. Trả về false nếu đã ở đầu / cuối.
        /// Gọi <see cref="Renumber"/> sau đó để số hiệu theo thứ tự mới.
        /// </summary>
        public static bool Move(IList<SheetFrame> sheets, string id, int direction)
        {
            SheetFrame? sheet = sheets.FirstOrDefault(s => s.Id == id);
            if (sheet is null || direction == 0)
            {
                return false;
            }

            List<SheetFrame> group = Ordered(sheets.Where(s => s.Group == sheet.Group));
            int index = group.IndexOf(sheet);
            int target = index + Math.Sign(direction);
            if (target < 0 || target >= group.Count)
            {
                return false;
            }

            for (int i = 0; i < group.Count; i++)
            {
                group[i].SortIndex = i + 1;
            }

            (group[index].SortIndex, group[target].SortIndex) = (group[target].SortIndex, group[index].SortIndex);
            return true;
        }

        /// <summary>
        /// Khung giấy + khung tên mẫu của tool (toạ độ cục bộ, đơn vị bản vẽ): viền tờ giấy (mảnh), khung trong lề 25 / 10 (đậm),
        /// khung tên 170 × 46 mm góc phải dưới: Công trình · Chủ đầu tư | Địa điểm · Tên bản vẽ · Thiết kế | Người vẽ · Số hiệu | Tỷ lệ | Ngày.
        /// </summary>
        public static SheetDrawing Frame(SheetFrame sheet, TitleInfo info)
        {
            (double w, double h) = Size(sheet);
            double s = sheet.Scale > 0 ? sheet.Scale : 1;
            bool small = string.Equals(sheet.Paper, "A4", StringComparison.OrdinalIgnoreCase);
            double left = (small ? 20 : MarginBinding) * s;
            double margin = (small ? 5 : Margin) * s;
            var d = new SheetDrawing { Width = w, Height = h };
            Rect(d.Thin, 0, 0, w, h);
            Rect(d.Thick, left, margin, w - margin, h - margin);

            // Khung tên: góc phải dưới khung trong.
            double tbW = Math.Min(170 * s, (w - left - margin) * 0.6);
            double x1 = w - margin;
            double x0 = x1 - tbW;
            double y0 = margin;
            double[] rows = { 10, 8, 12, 8, 8 }; // từ dưới lên: số hiệu | thiết kế | tên bản vẽ | chủ đầu tư | công trình
            double y = y0;
            var lines = new List<double> { y0 };
            foreach (double r in rows)
            {
                y += r * s;
                lines.Add(y);
            }

            double top = y;
            d.Thick.Add(new Segment2(new Vector2(x0, y0), new Vector2(x0, top)));
            d.Thick.Add(new Segment2(new Vector2(x0, top), new Vector2(x1, top)));
            for (int i = 1; i < lines.Count - 1; i++)
            {
                d.Thin.Add(new Segment2(new Vector2(x0, lines[i]), new Vector2(x1, lines[i])));
            }

            double label = 1.8 * s;
            double value = 2.5 * s;
            double pad = 1.5 * s;
            double half = x0 + (tbW / 2);
            double third = tbW / 3;

            // Hàng 1 (dưới cùng): số hiệu | tỷ lệ | ngày.
            d.Thin.Add(new Segment2(new Vector2(x0 + third, lines[0]), new Vector2(x0 + third, lines[1])));
            d.Thin.Add(new Segment2(new Vector2(x0 + (2 * third), lines[0]), new Vector2(x0 + (2 * third), lines[1])));
            Cell(d, x0, lines[0], lines[1], "SỐ HIỆU", sheet.Number, label, 4 * s, pad, SheetAttributeTags.Number);
            Cell(d, x0 + third, lines[0], lines[1], "TỶ LỆ", "1:" + s.ToString("0.##", CultureInfo.InvariantCulture), label, value, pad, SheetAttributeTags.Scale);
            Cell(d, x0 + (2 * third), lines[0], lines[1], "NGÀY", sheet.Date, label, value, pad, SheetAttributeTags.Date);

            // Hàng 2: thiết kế | người vẽ.
            d.Thin.Add(new Segment2(new Vector2(half, lines[1]), new Vector2(half, lines[2])));
            Cell(d, x0, lines[1], lines[2], "THIẾT KẾ", info.Company, label, value, pad, SheetAttributeTags.Company);
            Cell(d, half, lines[1], lines[2], "NGƯỜI VẼ", info.Author, label, value, pad, SheetAttributeTags.Author);

            // Hàng 3: tên bản vẽ (chữ lớn).
            Cell(d, x0, lines[2], lines[3], "TÊN BẢN VẼ", sheet.Name.ToUpper(CultureInfo.InvariantCulture), label, 4 * s, pad, SheetAttributeTags.Name);

            // Hàng 4: chủ đầu tư | địa điểm.
            d.Thin.Add(new Segment2(new Vector2(half, lines[3]), new Vector2(half, lines[4])));
            Cell(d, x0, lines[3], lines[4], "CHỦ ĐẦU TƯ", info.Owner, label, value, pad, SheetAttributeTags.Owner);
            Cell(d, half, lines[3], lines[4], "ĐỊA ĐIỂM", info.Address, label, value, pad, SheetAttributeTags.Address);

            // Hàng 5: công trình.
            Cell(d, x0, lines[4], lines[5], "CÔNG TRÌNH", info.Project.ToUpper(CultureInfo.InvariantCulture), label, value * 1.2, pad, SheetAttributeTags.Project);
            return d;
        }

        /// <summary>
        /// Bảng danh mục bản vẽ (toạ độ cục bộ: gốc = góc trái TRÊN bảng, bảng kéo xuống dưới): STT | Số hiệu | Tên bản vẽ | Khổ | Tỷ lệ.
        /// <paramref name="scale"/> = tỷ lệ của tờ giấy chứa bảng (chữ 2,5 mm giấy).
        /// </summary>
        public static SheetDrawing IndexTable(IEnumerable<SheetFrame> sheets, double scale)
        {
            double s = scale > 0 ? scale : 1;
            double[] widths = { 12, 24, 90, 14, 18 };
            string[] heads = { "STT", "SỐ HIỆU", "TÊN BẢN VẼ", "KHỔ", "TỶ LỆ" };
            double rowH = 7 * s;
            double text = 2.5 * s;
            List<SheetFrame> ordered = Ordered(sheets);
            double width = widths.Sum() * s;
            double height = rowH * (ordered.Count + 2);
            var d = new SheetDrawing { Width = width, Height = height };

            d.Texts.Add(new SheetText(new Vector2(width / 2, -rowH / 2), 3.5 * s, "DANH MỤC BẢN VẼ", centered: true));
            double y = -rowH;
            Rect(d.Thick, 0, -height, width, y);
            for (int r = 0; r <= ordered.Count; r++)
            {
                double rowTop = y - (r * rowH);
                if (r > 0)
                {
                    d.Thin.Add(new Segment2(new Vector2(0, rowTop), new Vector2(width, rowTop)));
                }

                string[] cells = r == 0
                    ? heads
                    : new[]
                    {
                        r.ToString(CultureInfo.InvariantCulture),
                        ordered[r - 1].Number,
                        ordered[r - 1].Name,
                        ordered[r - 1].Paper,
                        "1:" + ordered[r - 1].Scale.ToString("0.##", CultureInfo.InvariantCulture),
                    };
                double x = 0;
                for (int c = 0; c < widths.Length; c++)
                {
                    double cw = widths[c] * s;
                    bool center = c != 2;
                    var at = center ? new Vector2(x + (cw / 2), rowTop - (rowH / 2)) : new Vector2(x + (1.5 * s), rowTop - (rowH / 2) - (text / 2));
                    d.Texts.Add(new SheetText(at, text, cells[c], centered: center));
                    x += cw;
                }
            }

            double cx = 0;
            for (int c = 0; c < widths.Length - 1; c++)
            {
                cx += widths[c] * s;
                d.Thin.Add(new Segment2(new Vector2(cx, y), new Vector2(cx, -height)));
            }

            d.Thick.Add(new Segment2(new Vector2(0, y - rowH), new Vector2(width, y - rowH)));
            return d;
        }

        private static void Cell(SheetDrawing d, double x, double yBottom, double yTop, string label, string value, double labelH, double valueH, double pad,
            string key = "")
        {
            d.Texts.Add(new SheetText(new Vector2(x + pad, yTop - pad - labelH), labelH, label));
            if (key.Length > 0 || !string.IsNullOrWhiteSpace(value))
            {
                d.Texts.Add(new SheetText(new Vector2(x + pad, yBottom + pad), valueH, value, key: key));
            }
        }

        private static void Rect(List<Segment2> into, double x0, double y0, double x1, double y1)
        {
            into.Add(new Segment2(new Vector2(x0, y0), new Vector2(x1, y0)));
            into.Add(new Segment2(new Vector2(x1, y0), new Vector2(x1, y1)));
            into.Add(new Segment2(new Vector2(x1, y1), new Vector2(x0, y1)));
            into.Add(new Segment2(new Vector2(x0, y1), new Vector2(x0, y0)));
        }
    }

    /// <summary>Bảng danh mục bản vẽ đặt trên Model (tự cập nhật khi đánh số / ⟳).</summary>
    [DataContract]
    public sealed class SheetIndex
    {
        /// <summary>Tỷ lệ tờ giấy chứa bảng (cỡ chữ 2,5 mm giấy × tỷ lệ).</summary>
        [DataMember(Name = "scale", Order = 1)]
        public double Scale { get; set; } = 100;
    }

    /// <summary>Serializer bộ bản vẽ — khai báo ở MỘT chỗ (rule data-schema).</summary>
    public static class SheetStorage
    {
        public const string SheetType = "tpa.sheet";

        public const string IndexType = "tpa.sheetindex";

        public static readonly EnvelopeSerializer<SheetFrame> Sheets = new EnvelopeSerializer<SheetFrame>(SheetType, 1);

        public static readonly EnvelopeSerializer<SheetIndex> Indexes = new EnvelopeSerializer<SheetIndex>(IndexType, 1);

        public static bool IsSheet(DataEnvelope? envelope) =>
            envelope != null && string.Equals(envelope.Type, SheetType, StringComparison.Ordinal);

        public static bool IsIndex(DataEnvelope? envelope) =>
            envelope != null && string.Equals(envelope.Type, IndexType, StringComparison.Ordinal);
    }
}
