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

        /// <summary>
        /// Có <see cref="PlacedX"/> / <see cref="PlacedY"/>: góc trái dưới mà module sở hữu hình đặt khung lần gần nhất (bộ triển khai, mặt bằng… — <c>ISheetPlacer</c>). Khung đang
        /// nằm chỗ khác = người dùng đã dời → module đặt lại thì GIỮ độ lệch đó (người dùng 24/11: tự do dời khung, tool không kéo về). Trường THÊM, tùy chọn: dữ liệu cũ đọc ra
        /// false; vẫn schema 1 — tăng lên 2 thì bản TP-Arch đã cài (chưa cập nhật) không đọc được khung nữa.
        /// </summary>
        [DataMember(Name = "placed", Order = 10, EmitDefaultValue = false)]
        public bool Placed { get; set; }

        [DataMember(Name = "placedX", Order = 11, EmitDefaultValue = false)]
        public double PlacedX { get; set; }

        [DataMember(Name = "placedY", Order = 12, EmitDefaultValue = false)]
        public double PlacedY { get; set; }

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

        /// <summary>Chủ trì (kiểu C 15/12).</summary>
        public string Lead { get; set; } = string.Empty;

        /// <summary>Kiểm tra.</summary>
        public string Checker { get; set; } = string.Empty;

        /// <summary>Giai đoạn thiết kế.</summary>
        public string Phase { get; set; } = string.Empty;

        /// <summary>Ngày chung mọi khung (tab Dự án); khung có ngày riêng thì dùng ngày riêng.</summary>
        public string Date { get; set; } = string.Empty;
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

    /// <summary>Một khung trên bản vẽ để sắp xếp: góc trái dưới + cỡ (đơn vị bản vẽ).</summary>
    public sealed class SheetBox
    {
        public SheetBox(long handle, Vector2 min, double width, double height)
        {
            Handle = handle;
            Min = min;
            Width = width;
            Height = height;
        }

        public long Handle { get; }

        public Vector2 Min { get; }

        public double Width { get; }

        public double Height { get; }
    }

    /// <summary>Quy tắc bộ bản vẽ (thuần, có test <c>SheetRulesTests</c>).</summary>
    public static class SheetRules
    {
        /// <summary>Khe mặc định giữa hai khung khi chưa đặt "Khoảng cách khung": 20 mm giấy × tỷ lệ lớn nhất của hàng (như lúc tạo bộ triển khai).</summary>
        public const double DefaultGapPaper = 20;

        /// <summary>
        /// Xếp các khung thành MỘT hàng ngang (người dùng chốt 27/11, spec room-deploy "Sắp xếp khung tên thẳng hàng"): thứ tự theo chỗ hiện tại trái → phải, khung trái nhất
        /// đứng yên làm mốc, các khung sau THẲNG ĐÁY với khung mốc, khe giữa hai khung = <paramref name="gap"/> (mm thật). Trả độ dời từng khung (khung không dời → không có).
        /// </summary>
        public static List<(long Handle, Vector2 Shift)> ArrangeRow(IEnumerable<SheetBox> boxes, double gap)
        {
            var result = new List<(long, Vector2)>();
            List<SheetBox> row = (boxes ?? Enumerable.Empty<SheetBox>()).OrderBy(b => b.Min.X).ThenBy(b => b.Min.Y).ToList();
            if (row.Count < 2)
            {
                return result;
            }

            double space = Math.Max(0, gap);
            double bottom = row[0].Min.Y;
            double cursor = row[0].Min.X + row[0].Width + space;
            foreach (SheetBox box in row.Skip(1))
            {
                Vector2 shift = new Vector2(cursor, bottom) - box.Min;
                if (shift.Length > Tolerance.Length)
                {
                    result.Add((box.Handle, shift));
                }

                cursor += box.Width + space;
            }

            return result;
        }

        /// <summary>Khe mặc định cho các khung có tỷ lệ <paramref name="scales"/> (<see cref="DefaultGapPaper"/> × tỷ lệ lớn nhất).</summary>
        public static double DefaultGap(IEnumerable<double> scales)
        {
            double largest = (scales ?? Enumerable.Empty<double>()).DefaultIfEmpty(100).Max();
            return DefaultGapPaper * (largest > 0 ? largest : 100);
        }

        /// <summary>
        /// Chỗ đặt khung khi module sở hữu hình muốn khung ở <paramref name="want"/> (người dùng 24/11: "tự do move … kể cả khung tên, không được khóa hoặc tự phục hồi"; "move cả
        /// mặt bằng trích đoạn thì khung bản vẽ tự động move theo" — không muốn):
        /// <list type="bullet">
        /// <item>khung KHÔNG đổi cỡ (<paramref name="resized"/> = false — cùng khổ / hướng / tỷ lệ): khung ĐỨNG YÊN, dù hình đã dời hay khung đã bị người dùng dời;</item>
        /// <item>khung đổi cỡ: đặt theo hình, giữ độ lệch người dùng đã tạo so với chỗ module đặt lần trước (<see cref="SheetFrame.PlacedX"/> / <see cref="SheetFrame.PlacedY"/>);
        /// chưa ghi chỗ đặt (bản vẽ trước 24/11) → đúng chỗ muốn.</item>
        /// </list>
        /// Luôn ghi <paramref name="want"/> làm chỗ đặt mới (lệch dưới 0,5 coi như không dời).
        /// </summary>
        public static Vector2 PlaceKeepingUserOffset(SheetFrame frame, Vector2 current, Vector2 want, bool resized = true)
        {
            if (frame is null)
            {
                throw new ArgumentNullException(nameof(frame));
            }

            Vector2 target = want;
            if (!resized)
            {
                target = current;
            }
            else if (frame.Placed)
            {
                Vector2 offset = current - new Vector2(frame.PlacedX, frame.PlacedY);
                if (offset.Length >= 0.5)
                {
                    target = want + offset;
                }
            }

            frame.Placed = true;
            frame.PlacedX = want.X;
            frame.PlacedY = want.Y;
            return target;
        }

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
        /// Khung + khung tên vẽ CỠ GIẤY (mm, tỷ lệ 1) — hình của block khung dùng chung (bản chèn Scale = tỷ lệ, 23/11). Hình <see cref="Frame"/> ở tỷ lệ s = hình này × s
        /// (mọi kích thước tỉ lệ thuận với tỷ lệ). Giá trị ô (TY_LE…) lấy từ <see cref="Frame"/> của khung thật, không từ hình này.
        /// </summary>
        public static SheetDrawing PaperFrame(SheetFrame sheet, TitleInfo info)
        {
            if (sheet is null)
            {
                throw new ArgumentNullException(nameof(sheet));
            }

            SheetFrame paper = JsonCodec.Deserialize<SheetFrame>(JsonCodec.Serialize(sheet));
            paper.Scale = 1;
            return Frame(paper, info);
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
            double[] rows = { 10, 8, 8, 12, 8, 8 }; // từ dưới lên: số hiệu | đơn vị TK, thiết kế | chủ trì, kiểm tra, giai đoạn | tên bản vẽ | chủ đầu tư | công trình (kiểu C 15/12)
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
            Cell(d, x0 + (2 * third), lines[0], lines[1], "NGÀY", string.IsNullOrWhiteSpace(sheet.Date) ? info.Date : sheet.Date, label, value, pad, SheetAttributeTags.Date);

            // Hàng 2: đơn vị thiết kế | thiết kế (người).
            d.Thin.Add(new Segment2(new Vector2(half, lines[1]), new Vector2(half, lines[2])));
            Cell(d, x0, lines[1], lines[2], "ĐƠN VỊ THIẾT KẾ", info.Company, label, value, pad, SheetAttributeTags.Company);
            Cell(d, half, lines[1], lines[2], "THIẾT KẾ", info.Author, label, value, pad, SheetAttributeTags.Author);

            // Hàng 3: chủ trì | kiểm tra | giai đoạn (kiểu C 15/12).
            d.Thin.Add(new Segment2(new Vector2(x0 + third, lines[2]), new Vector2(x0 + third, lines[3])));
            d.Thin.Add(new Segment2(new Vector2(x0 + (2 * third), lines[2]), new Vector2(x0 + (2 * third), lines[3])));
            Cell(d, x0, lines[2], lines[3], "CHỦ TRÌ", info.Lead, label, value, pad, SheetAttributeTags.Lead);
            Cell(d, x0 + third, lines[2], lines[3], "KIỂM TRA", info.Checker, label, value, pad, SheetAttributeTags.Checker);
            Cell(d, x0 + (2 * third), lines[2], lines[3], "GIAI ĐOẠN", info.Phase, label, value, pad, SheetAttributeTags.Phase);

            // Hàng 4: tên bản vẽ (chữ lớn).
            Cell(d, x0, lines[3], lines[4], "TÊN BẢN VẼ", sheet.Name.ToUpper(CultureInfo.InvariantCulture), label, 4 * s, pad, SheetAttributeTags.Name);

            // Hàng 5: chủ đầu tư | địa điểm.
            d.Thin.Add(new Segment2(new Vector2(half, lines[4]), new Vector2(half, lines[5])));
            Cell(d, x0, lines[4], lines[5], "CHỦ ĐẦU TƯ", info.Owner, label, value, pad, SheetAttributeTags.Owner);
            Cell(d, half, lines[4], lines[5], "ĐỊA ĐIỂM", info.Address, label, value, pad, SheetAttributeTags.Address);

            // Hàng 6: công trình.
            Cell(d, x0, lines[5], lines[6], "CÔNG TRÌNH", info.Project.ToUpper(CultureInfo.InvariantCulture), label, value * 1.2, pad, SheetAttributeTags.Project);
            return d;
        }

        /// <summary>Đầu cột bảng danh mục bản vẽ.</summary>
        public static readonly IReadOnlyList<string> IndexHeads = new[] { "STT", "SỐ HIỆU", "TÊN BẢN VẼ", "KHỔ", "TỶ LỆ" };

        /// <summary>Khóa cột (ADR-0011 I7d) — ô số hiệu chỉ ra khung, ô tên bản vẽ đối tác sửa được.</summary>
        public const string IndexNumberColumn = "SO_HIEU";

        public const string IndexNameColumn = "TEN_BAN_VE";

        public const string IndexTitle = "DANH MỤC BẢN VẼ";

        private static readonly double[] IndexWidths = { 12, 24, 90, 14, 18 };

        /// <summary>
        /// Bảng danh mục bản vẽ: STT | Số hiệu | Tên bản vẽ | Khổ | Tỷ lệ. <paramref name="scale"/> = tỷ lệ của tờ giấy chứa bảng (chữ 2,5 mm giấy).
        /// </summary>
        public static TableSpec IndexTable(IEnumerable<SheetFrame> sheets, double scale)
        {
            List<SheetFrame> ordered = Ordered(sheets);
            var rows = ordered.Select((sheet, i) => (IReadOnlyList<string>)new[]
            {
                (i + 1).ToString(CultureInfo.InvariantCulture),
                sheet.Number,
                sheet.Name,
                sheet.Paper,
                "1:" + sheet.Scale.ToString("0.##", CultureInfo.InvariantCulture),
            }).ToList();
            return new TableSpec(IndexTitle, IndexHeads, IndexWidths, rows, scale, new[] { 2 }, rowKeys: ordered.Select(IndexKey).ToList(),
                without: gone => IndexTable(ordered.Where(s => !gone.Contains(IndexKey(s))), scale));
        }

        /// <summary>Khóa dòng của khung trên bảng danh mục: đổi số hiệu, đổi tên vẫn là dòng ấy.</summary>
        public static string IndexKey(SheetFrame sheet) => "sheet:" + sheet.Id;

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
