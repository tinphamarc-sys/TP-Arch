using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Runtime.Serialization;
using TPArch.Core.Geometry;
using TPArch.Core.Persistence;
using TPArch.Core.Walls;

namespace TPArch.Core.Project
{
    /// <summary>Một cửa đã quét vào bảng cửa (B1: chỉ đếm cửa đã quét).</summary>
    [DataContract]
    public sealed class DoorBoardEntry
    {
        [DataMember(Name = "door", Order = 1)]
        public string DoorId { get; set; } = string.Empty;

        /// <summary>Handle tường tool chứa cửa; 0 = cửa xref.</summary>
        [DataMember(Name = "wall", Order = 2, EmitDefaultValue = false)]
        public long WallHandle { get; set; }
    }

    /// <summary>Một mục tool đã vẽ của bảng: handle + dấu hình lúc vẽ (đổi = người dùng sửa tay) + dấu nội dung (đổi = phải vẽ lại).</summary>
    [DataContract]
    public sealed class DoorBoardItem
    {
        [DataMember(Name = "h", Order = 1)]
        public long Handle { get; set; }

        [DataMember(Name = "shape", Order = 2)]
        public string Shape { get; set; } = string.Empty;

        [DataMember(Name = "content", Order = 3)]
        public string Content { get; set; } = string.Empty;

        /// <summary>
        /// Điểm mốc của đối tượng lúc tool vẽ / ghim lần cuối (toạ độ bản vẽ — điểm chèn block, đỉnh đầu polyline, chỗ đặt chữ, gốc gióng đầu dim). So với mốc hiện tại để biết
        /// người dùng chỉ DỜI mục (17/12). Trường thêm sau, tùy chọn: bảng cũ không có → lấy điểm đầu trong <see cref="Content"/>.
        /// </summary>
        [DataMember(Name = "at", Order = 4, EmitDefaultValue = false)]
        public DoorBoardShift? At { get; set; }

        /// <summary>
        /// Độ dời người dùng tự dời riêng mục này (17/12: "move sắp xếp lại tự do … đổi nội dung cấu tạo cửa thì chưa thấy cập nhật"): vẽ lại khi nội dung đổi → vẽ ở chỗ đã dời.
        /// Không vào dấu nội dung. Chưa dời → không ghi.
        /// </summary>
        [DataMember(Name = "offset", Order = 5, EmitDefaultValue = false)]
        public DoorBoardShift? Offset { get; set; }

        /// <summary>Độ dời riêng của mục (chưa dời → 0).</summary>
        public Vector2 OffsetOf() => Offset is null ? Vector2.Zero : new Vector2(Offset.X, Offset.Y);

        /// <summary>Cộng thêm độ dời riêng.</summary>
        public void AddOffset(Vector2 delta)
        {
            Vector2 total = OffsetOf() + delta;
            Offset = total.Length < 1e-9 ? null : new DoorBoardShift { X = total.X, Y = total.Y };
        }

        /// <summary>Ghi điểm mốc.</summary>
        public void Mark(Vector2? at) => At = at is Vector2 p ? new DoorBoardShift { X = p.X, Y = p.Y } : null;
    }

    /// <summary>Độ dời riêng của một khung bảng (người dùng MOVE riêng khung đó — mục 29, 11/12).</summary>
    [DataContract]
    public sealed class DoorBoardShift
    {
        [DataMember(Name = "x", Order = 1)]
        public double X { get; set; }

        [DataMember(Name = "y", Order = 2)]
        public double Y { get; set; }
    }

    /// <summary>
    /// Bảng cửa dạng hình (spec docs/specs/project/door-board.md): JSON trên khung khổ đầu tiên. Gốc = góc trái dưới khung đầu (toạ độ bản vẽ); các khung kế đặt sang phải.
    /// </summary>
    [DataContract]
    public sealed class DoorBoard
    {
        public DoorBoard()
        {
            SetDefaults();
        }

        [DataMember(Name = "id", Order = 1)]
        public string Id { get; set; } = null!;

        /// <summary>Mẫu số tỷ lệ (B5: mặc định 100).</summary>
        [DataMember(Name = "scale", Order = 2)]
        public double Scale { get; set; }

        [DataMember(Name = "x", Order = 3)]
        public double X { get; set; }

        [DataMember(Name = "y", Order = 4)]
        public double Y { get; set; }

        /// <summary>Số cột tối đa một khung (B5: 3).</summary>
        [DataMember(Name = "perSheet", Order = 5)]
        public int PerSheet { get; set; }

        [DataMember(Name = "doors", Order = 6)]
        public List<DoorBoardEntry> Doors { get; set; } = null!;

        [DataMember(Name = "items", Order = 7)]
        public Dictionary<string, DoorBoardItem> Items { get; set; } = null!;

        /// <summary>
        /// Độ dời riêng từng khung (khóa = số khung "0", "1"…) khi người dùng MOVE riêng vài khung (11/12 — ảnh: dời bảng xong chọn cấu tạo, chữ vẫn nằm chỗ ban đầu): mục mới / vẽ lại
        /// của khung đó theo chỗ mới; khung khác đứng yên. Dời cả bảng → gốc <see cref="X"/> / <see cref="Y"/>.
        /// </summary>
        [DataMember(Name = "sheetShifts", Order = 8, EmitDefaultValue = false)]
        public Dictionary<string, DoorBoardShift>? SheetShifts { get; set; }

        /// <summary>
        /// Khổ khung (16/12): "A4" (bảng 1/50) / "A3" (bảng 1/100). Trường thêm sau, tùy chọn: JSON cũ không có → A3 (đúng khổ đã vẽ) — không đổi phiên bản dữ liệu.
        /// </summary>
        [DataMember(Name = "paper", Order = 9, EmitDefaultValue = false)]
        public string Paper { get; set; } = null!;

        public Vector2 Origin => new Vector2(X, Y);

        /// <summary>Đặt tỷ lệ cho bảng MỚI kèm khổ đi theo (1/50 → A4, 1/100 → A3).</summary>
        public void UseScale(double scale)
        {
            Scale = scale > 0 ? scale : DoorBoardRules.NewBoardScale;
            Paper = DoorBoardRules.PaperFor(Scale);
        }

        /// <summary>Độ dời riêng của khung <paramref name="sheet"/> (chưa dời → 0).</summary>
        public Vector2 ShiftOf(int sheet) =>
            SheetShifts != null && SheetShifts.TryGetValue(sheet.ToString(CultureInfo.InvariantCulture), out DoorBoardShift? s) && s != null ? new Vector2(s.X, s.Y) : Vector2.Zero;

        /// <summary>Cộng thêm độ dời riêng cho khung <paramref name="sheet"/>.</summary>
        public void AddShift(int sheet, Vector2 delta)
        {
            Vector2 total = ShiftOf(sheet) + delta;
            SheetShifts ??= new Dictionary<string, DoorBoardShift>(StringComparer.Ordinal);
            SheetShifts[sheet.ToString(CultureInfo.InvariantCulture)] = new DoorBoardShift { X = total.X, Y = total.Y };
        }

        [OnDeserializing]
        private void OnDeserializing(StreamingContext context) => SetDefaults();

        [OnDeserialized]
        private void OnDeserialized(StreamingContext context)
        {
            Doors ??= new List<DoorBoardEntry>();
            Items = new Dictionary<string, DoorBoardItem>(Items ?? new Dictionary<string, DoorBoardItem>(), StringComparer.Ordinal);
            Scale = Scale > 0 ? Scale : DoorBoardRules.DefaultScale;
            PerSheet = PerSheet > 0 ? PerSheet : DoorBoardRules.DefaultPerSheet;
            Paper = string.IsNullOrWhiteSpace(Paper) ? DoorBoardRules.PaperA3 : Paper; // bảng trước 16/12: khổ A3
        }

        private void SetDefaults()
        {
            Id = Guid.NewGuid().ToString("N");
            Scale = DoorBoardRules.DefaultScale;
            PerSheet = DoorBoardRules.DefaultPerSheet;
            Paper = DoorBoardRules.PaperA3;
            Doors = new List<DoorBoardEntry>();
            Items = new Dictionary<string, DoorBoardItem>(StringComparer.Ordinal);
        }
    }

    /// <summary>Số liệu một cửa đã quét (đọc từ bản vẽ).</summary>
    public sealed class DoorBoardDoor
    {
        public string Code { get; set; } = string.Empty;

        /// <summary>Tên loại (B4: mô tả kiểu cửa).</summary>
        public string Name { get; set; } = string.Empty;

        /// <summary>Cấu tạo (B4: thuộc kiểu cửa).</summary>
        public string Construction { get; set; } = string.Empty;

        public double Width { get; set; }

        public double Height { get; set; }

        public double Sill { get; set; }

        /// <summary>Bề dày tường chứa cửa (mặt bằng mặc định).</summary>
        public double Depth { get; set; }

        /// <summary>Mẫu mặt đứng / mặt bằng (spec door-views.md); null = polyline mặc định.</summary>
        public DoorSample? Elevation { get; set; }

        public DoorSample? Plan { get; set; }
    }

    /// <summary>Một cột của bảng = một mã cửa.</summary>
    public sealed class DoorBoardColumn
    {
        public DoorBoardDoor Door { get; set; } = new DoorBoardDoor();

        public int Count { get; set; }

        public string Code => Door.Code;

        public bool IsWindow => Door.Sill > DoorBoardRules.WindowSill;
    }

    public static class DoorBoardPartKinds
    {
        public const string Polyline = "pline";
        public const string Text = "text";
        public const string Dim = "dim";
        public const string Tag = "tag";
        public const string Level = "level";
        public const string Sample = "sample";
    }

    /// <summary>Vai trò layer của một mục (lớp Cad đổi sang layer ⚙ Tiêu chuẩn).</summary>
    public static class DoorBoardRoles
    {
        public const string Sheet = "sheet";
        public const string Grid = "grid";
        public const string Floor = "floor";
        public const string Door = "door";
        public const string Text = "text";
        public const string Dim = "dim";
        public const string Tag = "tag";
        public const string Symbol = "symbol";
    }

    /// <summary>Một mục cần vẽ của bảng (toạ độ bản vẽ). <see cref="Content"/> = dấu nội dung để chỉ vẽ lại mục đổi (AGENTS mục 33).</summary>
    public sealed class DoorBoardPart
    {
        public string Key { get; set; } = string.Empty;

        public string Kind { get; set; } = DoorBoardPartKinds.Polyline;

        public string Role { get; set; } = DoorBoardRoles.Grid;

        public List<Vector2> Points { get; } = new List<Vector2>();

        public List<double> Bulges { get; } = new List<double>();

        public bool Closed { get; set; }

        public string Text { get; set; } = string.Empty;

        /// <summary>Cao chữ (bản vẽ).</summary>
        public double Height { get; set; }

        /// <summary>Chữ: căn giữa (true) hay trái-giữa; MText cấu tạo: căn trái-trên (<see cref="TopLeft"/>).</summary>
        public bool Centered { get; set; }

        public bool TopLeft { get; set; }

        /// <summary>Bề rộng khung chữ nhiều dòng (0 = không xuống dòng).</summary>
        public double Width { get; set; }

        /// <summary>Dim: điểm đường dim; góc (rad).</summary>
        public Vector2 DimLine { get; set; }

        /// <summary>Số khung chứa mục (không vào <see cref="Content"/> — dời khung không làm mục "đổi nội dung").</summary>
        public int Sheet { get; set; }

        /// <summary>Dời mục <paramref name="delta"/> (điểm + đường dim) — độ dời riêng của khung.</summary>
        public void Translate(Vector2 delta)
        {
            for (int i = 0; i < Points.Count; i++)
            {
                Points[i] += delta;
            }

            if (Kind == DoorBoardPartKinds.Dim)
            {
                DimLine += delta;
            }
        }

        public double Rotation { get; set; }

        /// <summary>Ký hiệu cửa / mẫu cửa / ký hiệu cos.</summary>
        public double Scale { get; set; }

        public DoorTagValues? Values { get; set; }

        public string View { get; set; } = string.Empty;

        public DoorSample? Sample { get; set; }

        public double DoorWidth { get; set; }

        public double DoorHeight { get; set; }

        public string Content => string.Join("|", new[]
        {
            Kind, Role, string.Join(";", Points.Select(P)), string.Join(";", Bulges.Select(N)), Closed ? "c" : string.Empty, Text, N(Height), Centered ? "m" : string.Empty,
            TopLeft ? "t" : string.Empty, N(Width), P(DimLine), N(Rotation), N(Scale),
            Values is null ? string.Empty : Values.Code + "/" + N(Values.Width) + "/" + N(Values.Height) + "/" + N(Values.Sill),
            View, Sample is null ? string.Empty : JsonCodec.Serialize(Sample), N(DoorWidth), N(DoorHeight),
        });

        private static string N(double v) => Math.Round(v, 2).ToString("0.##", CultureInfo.InvariantCulture);

        private static string P(Vector2 p) => N(p.X) + "," + N(p.Y);
    }

    /// <summary>
    /// Bảng cửa dạng hình (người dùng chốt 09/12, spec door-board.md B1–B6): cột theo mã, khung A3 polyline, hàng KÍ HIỆU · HÌNH · SỐ LƯỢNG · CẤU TẠO, mặt đứng + mặt bằng + dim,
    /// nét sàn + ký hiệu cos. Kích thước khung / chữ theo mm giấy × tỷ lệ; hình cửa kích thước thật.
    /// </summary>
    public static class DoorBoardRules
    {
        public const string DataType = "tpa.doorboard";

        /// <summary>Sổ các khung bảng cửa của bản vẽ (NOD) — ⟳ / tự theo không phải duyệt cả Model.</summary>
        public const string NodKey = "TPA_DOOR_BOARDS";

        public const string XDataApp = "TPA_DOORBOARD";

        /// <summary>Tỷ lệ của bảng cũ (JSON trước 16/12 không ghi khổ / tỷ lệ = 1/100 A3).</summary>
        public const double DefaultScale = 100;

        /// <summary>Tỷ lệ mở sẵn khi tạo bảng MỚI (người dùng 16/12: "tỷ lệ 1/50 để mặc định" — mỗi lần lệnh, không nhớ lần trước); gõ T ở dòng lệnh → 1/100 A3.</summary>
        public const double NewBoardScale = 50;

        /// <summary>Tỷ lệ thứ hai (A3) — từ khóa T của lệnh bảng cửa đổi qua lại.</summary>
        public const double AltScale = 100;

        public const int DefaultPerSheet = 3;

        /// <summary>Khổ A3 ngang (B5 — bảng 1/100).</summary>
        public const string PaperA3 = "A3";

        /// <summary>Khổ A4 ngang (16/12 — bảng 1/50).</summary>
        public const string PaperA4 = "A4";

        public const double PaperWidth = 420;

        public const double PaperHeight = 297;

        /// <summary>Bốn cạnh bảng cách đều mép khổ A3 (người dùng 10/12: "cách đều khổ a3 3000mm" ở 1/100 = 30 mm giấy).</summary>
        public const double Margin = 30;

        public const double PaperWidthA4 = 297;

        public const double PaperHeightA4 = 210;

        /// <summary>Lề bảng trong khổ A4 (người dùng chốt 16/12: 15 mm giấy — 30 mm như A3 thì cửa cao 2,4 m ở 1/50 chạm hàng KÍ HIỆU).</summary>
        public const double MarginA4 = 15;

        /// <summary>Khổ đi kèm tỷ lệ (người dùng 16/12): 1/50 → A4 ngang, còn lại → A3 ngang.</summary>
        public static string PaperFor(double scale) => Math.Abs(scale - NewBoardScale) < 0.5 ? PaperA4 : PaperA3;

        /// <summary>Khổ giấy (mm giấy, ngang) + lề bảng của <paramref name="paper"/>; khổ lạ / trống → A3 (bảng cũ).</summary>
        public static (double Width, double Height, double Margin) PaperSize(string? paper) =>
            string.Equals(paper, PaperA4, StringComparison.OrdinalIgnoreCase) ? (PaperWidthA4, PaperHeightA4, MarginA4) : (PaperWidth, PaperHeight, Margin);

        /// <summary>Chữ tỷ lệ + khổ cho dòng lệnh / thông báo: "1/50 A4".</summary>
        public static string ScaleLabel(double scale, string? paper) =>
            "1/" + scale.ToString("0.##", CultureInfo.InvariantCulture) + " " + (string.Equals(paper, PaperA4, StringComparison.OrdinalIgnoreCase) ? PaperA4 : PaperA3);

        /// <summary>Đổi tỷ lệ của bảng sắp tạo (từ khóa T): 1/50 A4 ↔ 1/100 A3.</summary>
        public static double ToggleScale(double scale) => Math.Abs(scale - NewBoardScale) < 0.5 ? AltScale : NewBoardScale;

        /// <summary>Cột nhãn đủ chứa ký hiệu cos sàn (10/12: cos dời ra cột nhãn).</summary>
        public const double LabelWidth = 28;

        /// <summary>Đầu ký hiệu cos sàn cách mép trái bảng (mm giấy) — ký hiệu nằm trong cột nhãn.</summary>
        public const double LevelInset = 3.5;

        /// <summary>Chữ "SÀN HOÀN THIỆN" trong bảng (người dùng 10/12, ảnh Enhanced Attribute Editor: cao 200 ở 1/100, hệ số rộng 0,7) — chỉ bản chèn trong bảng, block cos dùng chung giữ nguyên.</summary>
        public const double FloorNameHeight = 2.0;

        public const double FloorNameWidthFactor = 0.7;

        public const double HeadRow = 14;

        public const double CountRow = 7;

        public const double BuildRow = 24;

        public const double LabelText = 2.5;

        public const double BodyText = 2;

        /// <summary>Khoảng hàng dim (mm giấy — quy chuẩn dim mục 30).</summary>
        public const double DimSpace = 7;

        /// <summary>Khoảng giữa hai khung (mm giấy).</summary>
        public const double SheetGap = 20;

        /// <summary>Tỷ lệ nét trục (nét sàn gạch chấm, layer trục ⚙) = mẫu số tỷ lệ × hệ số này — như trục cao độ mặt cắt (DeployStroke.Axis).</summary>
        public const double AxisLinetypeFactor = 0.5;

        /// <summary>Lề hai bên hình cửa trong cột (mm giấy) — tính cột đủ rộng (17/12).</summary>
        public const double ColumnPad = 4;

        /// <summary>Chỗ cho số dim đứng bên trái đường dim (mm giấy).</summary>
        public const double DimTextRoom = 3;

        /// <summary>Lề trên / dưới vùng mặt bằng (mm giấy).</summary>
        public const double PlanPad = 4;

        /// <summary>Khoảng hở tối thiểu từ đỉnh cửa cao nhất tới hàng KÍ HIỆU (mm giấy).</summary>
        public const double ElevationHeadroom = 8;

        /// <summary>Nét sàn làm tròn theo bước này (mm giấy): sửa nhỏ một cửa không làm cả bảng dời theo (chỉ vẽ lại chỗ đổi — mục 33).</summary>
        public const double FloorStep = 5;

        /// <summary>Cánh mở mặt bằng / cao cửa giả định khi bảng chưa có cửa (mm).</summary>
        public const double DefaultSwing = 900;

        public const double DefaultHeight = 2400;

        /// <summary>Bậu trên mức này (mm) = cửa sổ (dim bậu + hàng tổng).</summary>
        public const double WindowSill = 1;

        public const double DefaultDepth = 200;

        public const string FloorName = "SÀN HOÀN THIỆN";

        public const string FloorLevel = "±0.000";

        public static readonly EnvelopeSerializer<DoorBoard> Boards = new EnvelopeSerializer<DoorBoard>(DataType, 1);

        public static bool IsBoard(DataEnvelope? envelope) => envelope != null && envelope.Type == DataType;

        /// <summary>"02 BỘ".</summary>
        public static string CountText(int count) => count.ToString("00", CultureInfo.InvariantCulture) + " BỘ";

        /// <summary>Tên loại hiện trong bảng (B4): mô tả kiểu, trống → CỬA ĐI / CỬA SỔ.</summary>
        public static string NameText(DoorBoardColumn column)
        {
            string name = (column.Door.Name ?? string.Empty).Trim();
            return (name.Length > 0 ? name : column.IsWindow ? "Cửa sổ" : "Cửa đi").ToUpperInvariant();
        }

        /// <summary>Cột theo mã (B1): mỗi mã một cột, số lượng = số cửa đã quét mang mã đó; số liệu hình lấy theo cửa đầu tiên của mã; xếp theo chữ rồi số tự nhiên.</summary>
        public static List<DoorBoardColumn> Columns(IEnumerable<DoorBoardDoor> doors)
        {
            var result = new List<DoorBoardColumn>();
            foreach (IGrouping<string, DoorBoardDoor> group in (doors ?? Enumerable.Empty<DoorBoardDoor>()).Where(d => d != null)
                .GroupBy(d => (d.Code ?? string.Empty).Trim(), StringComparer.OrdinalIgnoreCase))
            {
                result.Add(new DoorBoardColumn { Door = group.First(), Count = group.Count() });
            }

            return result.OrderBy(c => c.Code, NaturalComparer.Instance).ToList();
        }

        /// <summary>Số khung của bảng (theo cách xếp <see cref="Pack"/>).</summary>
        public static int Sheets(IReadOnlyList<DoorBoardColumn> columns, double scale, string? paper, int perSheet) => Pack(columns, scale, paper, perSheet).Count;

        /// <summary>Bề rộng cột cần cho cửa (mm giấy): hình cửa + hàng dim cao bên trái (cửa sổ 2 hàng) + chỗ số dim + lề hai bên.</summary>
        public static double NeedWidth(DoorBoardColumn column, double scale)
        {
            double k = scale > 0 ? scale : DefaultScale;
            int rows = column.IsWindow ? 2 : 1;
            return (Math.Max(1, column.Door.Width) / k) + (rows * DimSpace) + DimTextRoom + (2 * ColumnPad);
        }

        /// <summary>
        /// Chia cột vào các khung (người dùng chốt 17/12, spec door-board B10): xếp theo mã, khung hết bề ngang thì sang khung mới, tối đa <paramref name="perSheet"/> cột / khung. Cột
        /// thường = bề ngang bảng / <paramref name="perSheet"/> (như cũ); cửa rộng hơn → cột rộng theo cửa, và khung có cột rộng thì giãn đều các cột cho kín bề ngang bảng. Cửa rộng hơn
        /// cả bảng → một mình một khung, cột bằng bề ngang bảng (hình cửa vẫn đúng thước). Bảng trống → một khung không cột.
        /// </summary>
        public static List<List<(DoorBoardColumn Column, double Width)>> Pack(IReadOnlyList<DoorBoardColumn> columns, double scale, string? paper, int perSheet)
        {
            (double paperWidth, _, double margin) = PaperSize(paper);
            int per = Math.Max(1, perSheet);
            double avail = paperWidth - (2 * margin) - LabelWidth;
            double standard = avail / per;
            var sheets = new List<List<(DoorBoardColumn Column, double Width)>>();
            var current = new List<(DoorBoardColumn Column, double Width)>();
            double used = 0;
            foreach (DoorBoardColumn column in columns ?? Array.Empty<DoorBoardColumn>())
            {
                double width = Math.Min(avail, Math.Max(standard, NeedWidth(column, scale)));
                if (current.Count > 0 && (current.Count >= per || used + width > avail + Tolerance.Length))
                {
                    sheets.Add(current);
                    current = new List<(DoorBoardColumn Column, double Width)>();
                    used = 0;
                }

                current.Add((column, width));
                used += width;
            }

            sheets.Add(current);
            for (int s = 0; s < sheets.Count; s++)
            {
                List<(DoorBoardColumn Column, double Width)> sheet = sheets[s];
                if (sheet.Any(c => c.Width > standard + Tolerance.Length))
                {
                    double extra = (avail - sheet.Sum(c => c.Width)) / sheet.Count;
                    if (extra > 0)
                    {
                        sheets[s] = sheet.Select(c => (c.Column, c.Width + extra)).ToList();
                    }
                }
            }

            return sheets;
        }

        /// <summary>Phần mặt bằng nhô ra phía cửa mở (mm): mẫu MB → cao mẫu; mặc định cửa đi = cánh mở 90° (bằng rộng cửa), cửa sổ = 0.</summary>
        public static double PlanSwing(DoorBoardColumn column)
        {
            if (column.Door.Plan != null)
            {
                return Math.Max(0, column.Door.Plan.Height);
            }

            return column.IsWindow ? 0 : Math.Max(1, column.Door.Width);
        }

        /// <summary>
        /// Nét sàn + tâm dải tường mặt bằng (mm giấy, tính từ đáy khung) — chung cho mọi khung của bảng (các khung thẳng hàng). Người dùng chốt 17/12 (spec B10): vùng mặt bằng vừa đủ
        /// (lề + dim rộng + dày tường + cánh mở lớn nhất + dim rộng mặt đứng), vùng mặt đứng theo cửa cao nhất (+ khoảng hở); phần dư CHIA ĐÔI cho hai vùng; mặt bằng nằm giữa vùng của
        /// nó. Nét sàn làm tròn <see cref="FloorStep"/>. Không đủ chỗ (cửa quá cao / cánh mở quá lớn) → mặt đứng ưu tiên (hình chính), mặt bằng giữ chỗ tối thiểu cho tường + dim.
        /// </summary>
        public static (double Floor, double Plan) Levels(IReadOnlyList<DoorBoardColumn> columns, double scale, string? paper)
        {
            double k = scale > 0 ? scale : DefaultScale;
            (_, double paperHeight, double margin) = PaperSize(paper);
            double yHead = paperHeight - margin - HeadRow;
            double yCount = margin + BuildRow + CountRow;
            double picture = yHead - yCount;
            bool any = columns != null && columns.Count > 0;
            double depth = (any ? columns!.Max(c => c.Door.Depth > 0 ? c.Door.Depth : DefaultDepth) : DefaultDepth) / k;
            double swing = (any ? columns!.Max(PlanSwing) : DefaultSwing) / k;
            double tallest = (any ? columns!.Max(c => (c.IsWindow ? c.Door.Sill : 0) + Math.Max(1, c.Door.Height)) : DefaultHeight) / k;

            double planNeed = PlanPad + DimSpace + depth + swing + PlanPad + DimSpace;
            double elevationNeed = tallest + ElevationHeadroom;
            double slack = Math.Max(0, picture - planNeed - elevationNeed);
            double floor = yCount + planNeed + (slack / 2);
            floor = Math.Round((floor - yCount) / FloorStep) * FloorStep + yCount;
            double low = yCount + planNeed;
            double high = yHead - elevationNeed;
            floor = high >= low
                ? Math.Min(Math.Max(floor, low), high) // làm tròn không lấn chỗ tối thiểu
                : Math.Max(yCount + PlanPad + (2 * DimSpace) + depth + DimTextRoom, high); // không đủ chỗ: mặt đứng (hình chính, đúng thước) ưu tiên, cánh mở mặt bằng có thể chạm dim

            double zoneTop = floor - DimSpace - DimTextRoom; // dưới dim rộng mặt đứng
            double content = DimSpace + depth + swing;
            double wallBottom = yCount + Math.Max(PlanPad, (zoneTop - yCount - content) / 2) + DimSpace;
            return (floor, wallBottom + (depth / 2));
        }

        /// <summary>Điểm đầu đã ghi trong dấu nội dung <paramref name="content"/> (vẽ ở gốc 0) — mốc của mục bảng cũ chưa ghi <see cref="DoorBoardItem.At"/>; không đọc được → null.</summary>
        public static Vector2? ContentAnchor(string? content)
        {
            string[] fields = (content ?? string.Empty).Split('|');
            if (fields.Length < 3)
            {
                return null;
            }

            string[] xy = fields[2].Split(';')[0].Split(',');
            return xy.Length == 2 && double.TryParse(xy[0], NumberStyles.Float, CultureInfo.InvariantCulture, out double x)
                && double.TryParse(xy[1], NumberStyles.Float, CultureInfo.InvariantCulture, out double y)
                ? new Vector2(x, y)
                : (Vector2?)null;
        }

        /// <summary>Dời mục theo độ dời riêng người dùng đã dời từng mục (<see cref="DoorBoardItem.Offset"/>). Đổi tại chỗ.</summary>
        public static void ApplyItemOffsets(IEnumerable<DoorBoardPart> parts, DoorBoard board)
        {
            foreach (DoorBoardPart part in parts ?? Enumerable.Empty<DoorBoardPart>())
            {
                if (board?.Items != null && board.Items.TryGetValue(part.Key, out DoorBoardItem? item) && item?.Offset != null)
                {
                    part.Translate(item.OffsetOf());
                }
            }
        }

        /// <summary>Mọi mục cần vẽ của bảng, khóa ổn định theo khung / mã cửa (vẽ lại chỉ mục đổi).</summary>
        /// <param name="paper">Khổ khung (<see cref="PaperA3"/> / <see cref="PaperA4"/>; trống = A3 — bảng cũ). Khung / lề / chữ / ký hiệu theo mm giấy × tỷ lệ, hình cửa kích thước thật.</param>
        public static List<DoorBoardPart> Layout(IReadOnlyList<DoorBoardColumn> columns, double scale, Vector2 origin, int perSheet, double tagRadius = DoorTagRules.Radius,
            string? paper = null)
        {
            double k = scale > 0 ? scale : DefaultScale;
            (double paperWidth, double paperHeight, double margin) = PaperSize(paper);
            var parts = new List<DoorBoardPart>();
            List<List<(DoorBoardColumn Column, double Width)>> packed = Pack(columns, k, paper, perSheet);
            (double yFloor, double yPlan) = Levels(columns, k, paper);
            int sheets = packed.Count;
            for (int s = 0; s < sheets; s++)
            {
                int first = parts.Count;
                Vector2 o = origin + new Vector2(s * (paperWidth + SheetGap) * k, 0);
                Vector2 W(double x, double y) => o + new Vector2(x * k, y * k);
                List<(DoorBoardColumn Column, double Width)> here = packed[s];
                string sk = "s" + s.ToString(CultureInfo.InvariantCulture) + "/";

                parts.Add(Rect(sk + "frame", DoorBoardRoles.Sheet, W(0, 0), W(paperWidth, paperHeight)));

                double emptyWidth = (paperWidth - (2 * margin) - LabelWidth) / Math.Max(1, perSheet); // bảng trống: một ô cột thường
                double tableWidth = LabelWidth + (here.Count > 0 ? here.Sum(c => c.Width) : emptyWidth);
                double x0 = (paperWidth - tableWidth) / 2;
                double x1 = x0 + tableWidth;
                double yTop = paperHeight - margin;
                double yBottom = margin;
                double yHead = yTop - HeadRow;
                double yBuild = yBottom + BuildRow;
                double yCount = yBuild + CountRow;
                parts.Add(Rect(sk + "table", DoorBoardRoles.Grid, W(x0, yBottom), W(x1, yTop)));
                parts.Add(Line(sk + "row-head", DoorBoardRoles.Grid, W(x0, yHead), W(x1, yHead)));
                parts.Add(Line(sk + "row-count", DoorBoardRoles.Grid, W(x0, yCount), W(x1, yCount)));
                parts.Add(Line(sk + "row-build", DoorBoardRoles.Grid, W(x0, yBuild), W(x1, yBuild)));
                for (int c = 0; c < Math.Max(1, here.Count); c++)
                {
                    double x = x0 + LabelWidth + here.Take(c).Sum(h => h.Width);
                    parts.Add(Line(sk + "col-" + c.ToString(CultureInfo.InvariantCulture), DoorBoardRoles.Grid, W(x, yBottom), W(x, yTop)));
                }

                parts.Add(Label(sk + "label-head", "KÍ HIỆU", W(x0 + 2, (yHead + yTop) / 2), k));
                parts.Add(Label(sk + "label-count", "SỐ LƯỢNG", W(x0 + 2, (yCount + yBuild) / 2), k));
                parts.Add(Label(sk + "label-build", "CẤU TẠO", W(x0 + 2, (yBuild + yBottom) / 2), k));

                DoorBoardPart floorLine = Line(sk + "floor", DoorBoardRoles.Floor, W(x0, yFloor), W(x1, yFloor));
                floorLine.Scale = k; // nét trục gạch chấm: tỷ lệ nét theo tỷ lệ bảng (lớp Cad × AxisLinetypeFactor)
                parts.Add(floorLine);
                parts.Add(new DoorBoardPart
                {
                    Key = sk + "level", Kind = DoorBoardPartKinds.Level, Role = DoorBoardRoles.Symbol, Scale = k, Text = FloorLevel,
                    Points = { W(x0 + LevelInset, yFloor) }, // trong cột nhãn, mũi đúng nét sàn — chữ tên nằm trên nét nhờ mẫu cos tam giác (10/12, ảnh người dùng); hình cửa không bị đè
                });

                for (int c = 0; c < here.Count; c++)
                {
                    DoorBoardColumn column = here[c].Column;
                    double colWidth = here[c].Width;
                    string ck = "d/" + column.Code + "/";
                    double cx0 = x0 + LabelWidth + here.Take(c).Sum(h => h.Width);
                    double centerX = cx0 + (colWidth / 2) + ((((column.IsWindow ? 2 : 1) * DimSpace) + DimTextRoom) / 2); // cả cụm hình + dim cao bên trái nằm giữa cột (17/12)
                    DoorBoardDoor door = column.Door;

                    parts.Add(new DoorBoardPart
                    {
                        Key = ck + "tag", Kind = DoorBoardPartKinds.Tag, Role = DoorBoardRoles.Tag, Scale = k,
                        Values = new DoorTagValues(door.Code, door.Width, door.Height, door.Sill), Points = { W(cx0 + 2 + tagRadius, (yHead + yTop) / 2) },
                    });
                    parts.Add(new DoorBoardPart
                    {
                        Key = ck + "name", Kind = DoorBoardPartKinds.Text, Role = DoorBoardRoles.Text, Text = NameText(column), Height = BodyText * k,
                        Points = { W(cx0 + 4 + (2 * tagRadius), (yHead + yTop) / 2) },
                    });
                    parts.Add(new DoorBoardPart
                    {
                        Key = ck + "count", Kind = DoorBoardPartKinds.Text, Role = DoorBoardRoles.Text, Text = CountText(column.Count), Height = BodyText * k,
                        Points = { W(cx0 + 2, (yCount + yBuild) / 2) },
                    });
                    if (!string.IsNullOrWhiteSpace(door.Construction))
                    {
                        parts.Add(new DoorBoardPart
                        {
                            Key = ck + "build", Kind = DoorBoardPartKinds.Text, Role = DoorBoardRoles.Text, Text = door.Construction.Trim().ToUpperInvariant(), Height = BodyText * k,
                            TopLeft = true, Width = (colWidth - 4) * k, Points = { W(cx0 + 2, yBuild - 2) },
                        });
                    }

                    Vector2 floor = W(centerX, yFloor);
                    Vector2 plan = W(centerX, yPlan);
                    parts.AddRange(Elevation(ck, column, floor, k));
                    parts.AddRange(PlanView(ck, column, plan, k));
                }

                for (int i = first; i < parts.Count; i++)
                {
                    parts[i].Sheet = s;
                }
            }

            return parts;
        }

        /// <summary>Dời mục theo độ dời riêng của khung chứa nó (<see cref="DoorBoard.SheetShifts"/>). Đổi tại chỗ.</summary>
        public static void ApplySheetShifts(IEnumerable<DoorBoardPart> parts, DoorBoard board)
        {
            if (board?.SheetShifts is null || board.SheetShifts.Count == 0)
            {
                return;
            }

            foreach (DoorBoardPart part in parts ?? Enumerable.Empty<DoorBoardPart>())
            {
                Vector2 delta = board.ShiftOf(part.Sheet);
                if (delta.Length > 1e-9)
                {
                    part.Translate(delta);
                }
            }
        }

        /// <summary>Mặt đứng (B2 + B6): mẫu MD hoặc polyline kín ô cửa đứng trên sàn (cửa sổ từ bậu); dim rộng dưới sàn, dim cao bên trái (cửa sổ: bậu + cao, hàng tổng).</summary>
        public static List<DoorBoardPart> Elevation(string key, DoorBoardColumn column, Vector2 floorCenter, double k)
        {
            DoorBoardDoor door = column.Door;
            double w = Math.Max(1, door.Width);
            double h = Math.Max(1, door.Height);
            double sill = column.IsWindow ? door.Sill : 0;
            double left = floorCenter.X - (w / 2);
            double right = floorCenter.X + (w / 2);
            double floor = floorCenter.Y;
            double bottom = floor + sill;
            double top = bottom + h;
            var parts = new List<DoorBoardPart>();
            if (door.Elevation != null)
            {
                parts.Add(new DoorBoardPart
                {
                    Key = key + "md", Kind = DoorBoardPartKinds.Sample, Role = DoorBoardRoles.Door, View = DoorViewKind.Elevation, Sample = door.Elevation, DoorWidth = w, DoorHeight = h,
                    Points = { new Vector2(left, bottom) }, Scale = k,
                });
            }
            else
            {
                parts.Add(Rect(key + "md", DoorBoardRoles.Door, new Vector2(left, bottom), new Vector2(right, top)));
            }

            double space = DimSpace * k;
            parts.Add(Dim(key + "dim-w", new Vector2(left, floor), new Vector2(right, floor), new Vector2(left, floor - space), 0));
            if (sill > 0)
            {
                parts.Add(Dim(key + "dim-sill", new Vector2(left, floor), new Vector2(left, bottom), new Vector2(left - space, floor), Math.PI / 2));
                parts.Add(Dim(key + "dim-h", new Vector2(left, bottom), new Vector2(left, top), new Vector2(left - space, bottom), Math.PI / 2));
                parts.Add(Dim(key + "dim-total", new Vector2(left, floor), new Vector2(left, top), new Vector2(left - (2 * space), floor), Math.PI / 2));
            }
            else
            {
                parts.Add(Dim(key + "dim-h", new Vector2(left, bottom), new Vector2(left, top), new Vector2(left - space, bottom), Math.PI / 2));
            }

            return parts;
        }

        /// <summary>
        /// Mặt bằng (B2 + B6): dải tường dày bằng tường chứa cửa, tâm ở <paramref name="center"/>; mẫu MB (gốc mẫu = góc bản lề trên mặt tường phía mở, Y ra phía mở — spec
        /// door-views.md) đặt ở mép trên dải, hoặc polyline mặc định (ô tường + cánh mở / kính); dim rộng bên dưới.
        /// </summary>
        public static List<DoorBoardPart> PlanView(string key, DoorBoardColumn column, Vector2 center, double k)
        {
            DoorBoardDoor door = column.Door;
            double w = Math.Max(1, door.Width);
            DoorSample? sample = door.Plan;
            double depth = door.Depth > 0 ? door.Depth : DefaultDepth;
            double left = center.X - (w / 2);
            double right = center.X + (w / 2);
            double bottom = center.Y - (depth / 2);
            double top = center.Y + (depth / 2);
            var parts = new List<DoorBoardPart>();
            if (sample != null)
            {
                parts.Add(new DoorBoardPart
                {
                    Key = key + "mb", Kind = DoorBoardPartKinds.Sample, Role = DoorBoardRoles.Door, View = DoorViewKind.Plan, Sample = sample, DoorWidth = w, DoorHeight = sample.Height,
                    Points = { new Vector2(left, top) }, Scale = k,
                });
            }
            else
            {
                parts.Add(Rect(key + "mb", DoorBoardRoles.Door, new Vector2(left, bottom), new Vector2(right, top)));
                if (column.IsWindow)
                {
                    parts.Add(Line(key + "mb-glass", DoorBoardRoles.Door, new Vector2(left, center.Y), new Vector2(right, center.Y)));
                }
                else
                {
                    // Cánh mở 90° một polyline: bản lề góc trái trên → đầu cánh → cung về mép phải.
                    var leaf = new DoorBoardPart { Key = key + "mb-leaf", Kind = DoorBoardPartKinds.Polyline, Role = DoorBoardRoles.Door };
                    leaf.Points.Add(new Vector2(left, top));
                    leaf.Points.Add(new Vector2(left, top + w));
                    leaf.Points.Add(new Vector2(right, top));
                    leaf.Bulges.Add(0);
                    leaf.Bulges.Add(-Math.Tan(Math.PI / 8));
                    leaf.Bulges.Add(0);
                    parts.Add(leaf);
                }
            }

            parts.Add(Dim(key + "dim-p", new Vector2(left, bottom), new Vector2(right, bottom), new Vector2(left, bottom - (DimSpace * k)), 0));
            return parts;
        }

        private static DoorBoardPart Rect(string key, string role, Vector2 a, Vector2 b)
        {
            var part = new DoorBoardPart { Key = key, Kind = DoorBoardPartKinds.Polyline, Role = role, Closed = true };
            part.Points.AddRange(new[] { a, new Vector2(b.X, a.Y), b, new Vector2(a.X, b.Y) });
            return part;
        }

        private static DoorBoardPart Line(string key, string role, Vector2 a, Vector2 b)
        {
            var part = new DoorBoardPart { Key = key, Kind = DoorBoardPartKinds.Polyline, Role = role };
            part.Points.Add(a);
            part.Points.Add(b);
            return part;
        }

        private static DoorBoardPart Label(string key, string text, Vector2 at, double k) => new DoorBoardPart
        {
            Key = key, Kind = DoorBoardPartKinds.Text, Role = DoorBoardRoles.Text, Text = text, Height = LabelText * k, Points = { at },
        };

        private static DoorBoardPart Dim(string key, Vector2 a, Vector2 b, Vector2 line, double rotation)
        {
            var part = new DoorBoardPart { Key = key, Kind = DoorBoardPartKinds.Dim, Role = DoorBoardRoles.Dim, DimLine = line, Rotation = rotation };
            part.Points.Add(a);
            part.Points.Add(b);
            return part;
        }

        /// <summary>So mã kiểu D1 &lt; D2 &lt; D10 &lt; S1.</summary>
        private sealed class NaturalComparer : IComparer<string>
        {
            public static readonly NaturalComparer Instance = new NaturalComparer();

            public int Compare(string? x, string? y)
            {
                string a = x ?? string.Empty;
                string b = y ?? string.Empty;
                int i = 0;
                int j = 0;
                while (i < a.Length && j < b.Length)
                {
                    if (char.IsDigit(a[i]) && char.IsDigit(b[j]))
                    {
                        int si = i;
                        int sj = j;
                        while (i < a.Length && char.IsDigit(a[i]))
                        {
                            i++;
                        }

                        while (j < b.Length && char.IsDigit(b[j]))
                        {
                            j++;
                        }

                        int byNumber = decimal.Parse(a.Substring(si, i - si), CultureInfo.InvariantCulture).CompareTo(decimal.Parse(b.Substring(sj, j - sj), CultureInfo.InvariantCulture));
                        if (byNumber != 0)
                        {
                            return byNumber;
                        }

                        continue;
                    }

                    int byChar = char.ToUpperInvariant(a[i]).CompareTo(char.ToUpperInvariant(b[j]));
                    if (byChar != 0)
                    {
                        return byChar;
                    }

                    i++;
                    j++;
                }

                return (a.Length - i).CompareTo(b.Length - j);
            }
        }
    }
}
