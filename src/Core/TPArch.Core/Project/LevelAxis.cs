using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.Serialization;
using TPArch.Core.Geometry;
using TPArch.Core.Persistence;

namespace TPArch.Core.Project
{
    /// <summary>
    /// Một TRỤC COS vẽ trên mặt cắt / mặt đứng (V4 06/12, spec docs/specs/ui/free-drawing.md câu V4-4): nét ngang (Polyline mang dữ liệu này) + ký hiệu cos (block cos của
    /// tool, <see cref="LevelMark"/>) ở đầu phải + chữ tên dưới nét. Đồng bộ (<see cref="LevelId"/> có) = theo Bảng cao độ: đổi cos / tên tầng → nét dời theo, chữ đổi theo;
    /// Riêng (<see cref="LevelId"/> rỗng) = số cos / tên của riêng nét này.
    /// </summary>
    [DataContract]
    public sealed class LevelAxis
    {
        public LevelAxis()
        {
            SetDefaults();
        }

        /// <summary>Mã BIM ổn định (vân tay).</summary>
        [DataMember(Name = "id", Order = 1)]
        public string Id { get; set; } = null!;

        /// <summary>Tầng (Đồng bộ); rỗng = Riêng.</summary>
        [DataMember(Name = "levelId", Order = 2, EmitDefaultValue = false)]
        public string LevelId { get; set; } = null!;

        /// <summary>Cos ĐANG VẼ của nét (mm) — Đồng bộ: cos tầng lúc vẽ lần cuối (đổi cos tầng → nét dời đúng phần chênh, giữ chỗ người dùng đã dời); Riêng: cos của nét.</summary>
        [DataMember(Name = "cos", Order = 3)]
        public double Cos { get; set; }

        /// <summary>Tên dưới nét (Đồng bộ: tên tầng lúc vẽ lần cuối).</summary>
        [DataMember(Name = "name", Order = 4, EmitDefaultValue = false)]
        public string Name { get; set; } = null!;

        /// <summary>Handle ký hiệu cos đi kèm (0 = không có / đã xóa).</summary>
        [DataMember(Name = "mark", Order = 5, EmitDefaultValue = false)]
        public long Mark { get; set; }

        /// <summary>Handle chữ tên đi kèm (0 = không có).</summary>
        [DataMember(Name = "nameText", Order = 6, EmitDefaultValue = false)]
        public long NameText { get; set; }

        /// <summary>Góc trục X của UCS lúc vẽ (radian) — "lên" của nét = (−sin, cos): đổi cos dời nét theo hướng này.</summary>
        [DataMember(Name = "angle", Order = 7, EmitDefaultValue = false)]
        public double Angle { get; set; }

        /// <summary>Handle ký hiệu cos ở đầu đầu (điểm 1 lúc vẽ) — block dùng chung với triển khai (<see cref="LevelMarkTemplates"/>); 0 = không có.</summary>
        [DataMember(Name = "startMark", Order = 8, EmitDefaultValue = false)]
        public long StartMark { get; set; }

        /// <summary>Handle ký hiệu cos ở đầu cuối (điểm 2 lúc vẽ); 0 = không có.</summary>
        [DataMember(Name = "endMark", Order = 9, EmitDefaultValue = false)]
        public long EndMark { get; set; }

        /// <summary>Ký hiệu Riêng (true): bật / tắt hai đầu theo <see cref="ShowStart"/> / <see cref="ShowEnd"/> của riêng trục này; false = theo phía (<see cref="LevelAxisLook.Sides"/>).</summary>
        [DataMember(Name = "markOwn", Order = 10, EmitDefaultValue = false)]
        public bool MarkOwn { get; set; }

        [DataMember(Name = "showStart", Order = 11, EmitDefaultValue = false)]
        public bool ShowStart { get; set; }

        [DataMember(Name = "showEnd", Order = 12, EmitDefaultValue = false)]
        public bool ShowEnd { get; set; }

        /// <summary>Ẩn tên dưới vạch (thuộc tính TEN rỗng — vẫn còn để đối tác gõ).</summary>
        [DataMember(Name = "nameHidden", Order = 13, EmitDefaultValue = false)]
        public bool NameHidden { get; set; }

        /// <summary>Bỏ khóa gióng đầu đầu: kéo đầu này là kéo riêng; đầu khác kéo không kéo theo nó.</summary>
        [DataMember(Name = "startFree", Order = 14, EmitDefaultValue = false)]
        public bool StartFree { get; set; }

        [DataMember(Name = "endFree", Order = 15, EmitDefaultValue = false)]
        public bool EndFree { get; set; }

        /// <summary>Hai đầu nét lúc tool ghi lần cuối (x1, y1, x2, y2) — so với nét hiện tại để biết người dùng vừa kéo đầu nào; null = trục bản cũ (chưa chuyển).</summary>
        [DataMember(Name = "ends", Order = 16, EmitDefaultValue = false)]
        public List<double>? Ends { get; set; }

        /// <summary>
        /// Bản luật layer của nét lúc tool ghi (07/12): 0 = trục vẽ trước 07/12 (nét ±0.000 nằm trên layer CHỮ) — lần sửa / ⟳ kế chuyển nét đó về layer trục chuẩn (cùng layer trục
        /// cos của mặt cắt triển khai) MỘT lần rồi ghi <see cref="LevelAxisRules.LayerVersion"/>; từ đó người dùng đổi layer nào tool cũng giữ (AGENTS mục 29).
        /// </summary>
        [DataMember(Name = "layerV", Order = 17, EmitDefaultValue = false)]
        public int LayerVersion { get; set; }

        /// <summary>
        /// Tỷ lệ riêng của trục (13/12 — ô Tỷ lệ trên mini panel trục cos, như lưới): ký hiệu cos chèn theo tỷ lệ này; 0 = theo tỷ lệ bản vẽ (trục vẽ trước 13/12). Trường thêm,
        /// mặc định 0 — không tăng phiên bản.
        /// </summary>
        [DataMember(Name = "scale", Order = 18, EmitDefaultValue = false)]
        public double Scale { get; set; }

        /// <summary>
        /// Tự đánh tên (14/12 — ô "Tự đánh" cạnh ô Tên): tên các trục Riêng của bộ đánh lại theo cos sau mỗi lần thêm (COPY, Cos đơn), xóa, đổi cos — luật
        /// <see cref="LevelAutoNames"/>. Bộ mới (Vẽ cao độ, Quét, ★) bật sẵn; trục vẽ trước 14/12 = tắt. Trường thêm, mặc định false — không tăng phiên bản.
        /// </summary>
        [DataMember(Name = "autoName", Order = 19, EmitDefaultValue = false)]
        public bool AutoName { get; set; }

        /// <summary>
        /// Mẫu ký hiệu của RIÊNG trục này (23/12 — bỏ nút gạt: đổi mẫu chỉ đổi trục đang chọn); rỗng = theo mẫu chung (<see cref="LevelAxisLook.Template"/>). Trường thêm, mặc định
        /// rỗng — không tăng phiên bản.
        /// </summary>
        [DataMember(Name = "template", Order = 20, EmitDefaultValue = false)]
        public string? Template { get; set; }

        /// <summary>
        /// Tỷ lệ tool đã dùng cho ký hiệu lần gần nhất (25/12): khác tỷ lệ đang chọn → ký hiệu đổi cỡ theo; bằng → cỡ người dùng tự phóng / thu được giữ (AGENTS mục 37). Trường thêm, 0 = chưa ghi —
        /// không tăng phiên bản.
        /// </summary>
        [DataMember(Name = "markScale", Order = 21, EmitDefaultValue = false)]
        public double MarkScale { get; set; }

        /// <summary>
        /// Cả bộ trục cos đã xoay / lật bao nhiêu kể từ lúc vẽ (radian, 25/12 — <see cref="LevelFrames"/>): hướng "lên" của bộ quay theo; tên phía và chiều chữ ký hiệu vẫn theo <see cref="Angle"/>.
        /// Trường thêm, 0 = như lúc vẽ — không tăng phiên bản.
        /// </summary>
        [DataMember(Name = "turn", Order = 22, EmitDefaultValue = false)]
        public double Turn { get; set; }

        /// <summary>
        /// 1 mm cos vẽ dài mấy mm (25/12 — <see cref="LevelFrames"/>): người dùng SCALE cả bộ → chữ cos giữ nguyên, khoảng cách giãn theo. Trường thêm, 0 = vẽ đúng số — không tăng phiên bản.
        /// </summary>
        [DataMember(Name = "heightScale", Order = 23, EmitDefaultValue = false)]
        public double HeightScale { get; set; }

        /// <summary>1 mm cos = mấy mm trên bản vẽ.</summary>
        public double PerCos => HeightScale > 0 ? HeightScale : 1;

        /// <summary>Phương ngang của bộ trong toạ độ thật (radian).</summary>
        public double Frame => Angle + Turn;

        /// <summary>Mẫu đang dùng: của trục, không đặt → chung.</summary>
        public string TemplateOr(LevelAxisLook? look) => LevelMarkTemplates.Normalize(string.IsNullOrEmpty(Template) ? look?.Template : Template);

        /// <summary>Tỷ lệ ký hiệu: riêng của trục, không đặt → <paramref name="drawingScale"/> (không có → 1/100).</summary>
        public double ScaleOr(double drawingScale) => Scale > 0 ? Scale : drawingScale > 0 ? drawingScale : 100;

        /// <summary>Hướng "lên" (cos tăng) của nét trong toạ độ thật.</summary>
        public Vector2 Up => new Vector2(-Math.Sin(Frame), Math.Cos(Frame));

        public bool Synced => !string.IsNullOrEmpty(LevelId);

        /// <summary>Trục vẽ trước 06/12 (ký hiệu cos KHCOS + chữ tên rời, chưa ghi hai đầu) — chuyển sang ký hiệu dùng chung ở lần sửa / ⟳ kế.</summary>
        public bool Legacy => Ends is null || Mark != 0 || NameText != 0;

        public bool IsFree(bool end) => end ? EndFree : StartFree;

        public long MarkAt(bool end) => end ? EndMark : StartMark;

        public void SetMarkAt(bool end, long handle)
        {
            if (end)
            {
                EndMark = handle;
            }
            else
            {
                StartMark = handle;
            }
        }

        /// <summary>Hai đầu đã ghi (null = bản cũ).</summary>
        public Segment2? StoredLine => Ends != null && Ends.Count == 4 ? new Segment2(new Vector2(Ends[0], Ends[1]), new Vector2(Ends[2], Ends[3])) : (Segment2?)null;

        public void Store(Segment2 line) => Ends = new List<double> { line.Start.X, line.Start.Y, line.End.X, line.End.Y };

        public LevelAxis Clone()
        {
            var copy = (LevelAxis)MemberwiseClone();
            copy.Ends = Ends is null ? null : new List<double>(Ends);
            return copy;
        }

        [OnDeserializing]
        private void OnDeserializing(StreamingContext context) => SetDefaults();

        [OnDeserialized]
        private void OnDeserialized(StreamingContext context)
        {
            Id ??= string.Empty;
            LevelId ??= string.Empty;
            Name ??= string.Empty;
        }

        private void SetDefaults()
        {
            Id = string.Empty;
            LevelId = string.Empty;
            Name = string.Empty;
        }
    }

    /// <summary>Một trục cos sẽ vẽ (toạ độ thật).</summary>
    public sealed class LevelAxisDraft
    {
        public LevelAxis Axis { get; set; } = new LevelAxis();

        public Segment2 Line { get; set; }

        /// <summary>Mũi ký hiệu cos (chạm nét, đầu thứ hai).</summary>
        public Vector2 MarkAt { get; set; }

        /// <summary>Chân trái chữ tên (dưới nét, cạnh ký hiệu cos — như vạch cos mặt cắt).</summary>
        public Vector2 NameAt { get; set; }

        /// <summary>Cos ±0.000 (trước 07/12 nét này lên layer chữ; nay mọi trục cos cùng MỘT layer trục chuẩn — <see cref="LevelAxisRules.LineRole"/>).</summary>
        public bool IsZero { get; set; }
    }

    /// <summary>Luật trục cos (thuần — test <c>LevelAxisTests</c>).</summary>
    public static class LevelAxisRules
    {
        public const string DataType = "tpa.levelaxis";

        public const int CurrentVersion = 1;

        /// <summary>
        /// Bản luật nét hiện hành của nét trục cos (<see cref="LevelAxis.LayerVersion"/>): 1 = nét ±0.000 về layer trục chuẩn (07/12); 2 = tỷ lệ kiểu nét theo tỷ lệ trục như nét lưới trục
        /// (14/12 — <see cref="Grids.GridScales.LinetypeScale"/>). Mỗi bản chỉ áp MỘT lần cho trục cũ, sau đó người dùng đổi gì tool cũng giữ (AGENTS mục 29).
        /// </summary>
        public const int LayerVersion = 2;

        /// <summary>Bản luật đưa nét ±0.000 về layer trục chuẩn.</summary>
        public const int LayerFixVersion = 1;

        /// <summary>Trục ghi trước bản luật 2 (14/12): tỷ lệ kiểu nét chưa theo tỷ lệ trục (nét gạch chấm hiện như nét liền) — đặt MỘT lần.</summary>
        public static bool NeedsLinetypeFix(LevelAxis axis) => axis != null && axis.LayerVersion < LayerVersion;

        /// <summary>
        /// Vai trò layer của MỌI nét trục cos, kể cả ±0.000 (người dùng 07/12: "chưa chuẩn hóa layer" + "đồng bộ về mọi mặt … với trục cote triển khai phòng"): cùng vai trò nét trục
        /// của hình triển khai (<see cref="DeployStroke.Axis"/> → layer lưới trục bảng ⚙ Tiêu chuẩn) — trục cos tab Trục & Cos, mặt cắt phòng, mặt cắt / mặt đứng công trình.
        /// </summary>
        public static string LineRole => nameof(DeployStroke.Axis);

        /// <summary>
        /// Nét trục cos bản cũ còn nằm trên layer chữ do tool đặt (chỉ nét ±0.000 từng lên layer đó) → phải chuyển về layer trục chuẩn. <paramref name="onTextLayer"/> = nét
        /// đang ở đúng layer chữ của bảng ⚙ Tiêu chuẩn. Nét đã chuyển / vẽ sau 07/12 / người dùng đã đổi sang layer khác → false (giữ — mục 29).
        /// </summary>
        public static bool NeedsLayerFix(LevelAxis axis, bool onTextLayer) =>
            axis != null && axis.LayerVersion < LayerFixVersion && onTextLayer && Math.Abs(axis.Cos) < Tolerance.Length;

        /// <summary>Khóa từ điển bản vẽ: danh sách handle các nét trục cos (⟳ / đổi tầng không phải duyệt cả Model — AGENTS mục 33).</summary>
        public const string RegistryKey = "TPA_LEVEL_AXES";

        public static readonly EnvelopeSerializer<LevelAxis> Serializer = new EnvelopeSerializer<LevelAxis>(DataType, CurrentVersion);

        public static bool IsLevelAxis(DataEnvelope? envelope) =>
            envelope != null && string.Equals(envelope.Type, DataType, StringComparison.Ordinal);

        /// <summary>
        /// Trục cos cho các tầng <paramref name="levels"/>: <paramref name="zero"/> = điểm 1 (cos ±0.000, đầu trái), <paramref name="endX"/> = X của điểm 2 (đầu có ký hiệu cos;
        /// bấm lệch cao thấp không sao — chỉ lấy X). Mỗi tầng một nét ngang ở cao <c>zero.Y + cos</c>; tầng không có mã (tầng mặc định ⚙ khi bản vẽ chưa có tầng) → Riêng.
        /// Hai điểm trùng X → nét dài mặc định 10 × cao chữ về bên phải.
        /// </summary>
        public static List<LevelAxisDraft> Layout(IEnumerable<BuildingLevel> levels, Vector2 zero, double endX, double textHeight)
        {
            double t = textHeight > 0 ? textHeight : 250;
            if (Math.Abs(endX - zero.X) < Tolerance.Length)
            {
                endX = zero.X + (t * 10);
            }

            double towards = Math.Sign(endX - zero.X);
            var result = new List<LevelAxisDraft>();
            foreach (BuildingLevel level in ProjectRules.Sorted(levels ?? Enumerable.Empty<BuildingLevel>()))
            {
                double y = zero.Y + level.Elevation;
                var markAt = new Vector2(endX, y);
                result.Add(new LevelAxisDraft
                {
                    Axis = new LevelAxis
                    {
                        Id = Guid.NewGuid().ToString("D"),
                        LevelId = level.Id ?? string.Empty,
                        Cos = level.Elevation,
                        Name = level.Name ?? string.Empty,
                        LayerVersion = LayerVersion,
                    },
                    Line = new Segment2(new Vector2(zero.X, y), markAt),
                    MarkAt = markAt,
                    NameAt = new Vector2(markAt.X - (towards > 0 ? t * 0.6 : -t * 0.6) - (towards > 0 ? 0 : ViewRules.EstimateWidth(level.Name ?? string.Empty, t)), y - (t * 1.4)),
                    IsZero = Math.Abs(level.Elevation) < Tolerance.Length,
                });
            }

            return result;
        }

        /// <summary>
        /// Trục cos Đồng bộ khi Bảng cao độ đổi: số mm nét phải dời lên (dương) / xuống theo cos tầng mới (giữ chỗ người dùng đã dời — chỉ cộng phần chênh); tầng đã xóa /
        /// trục Riêng → 0. <paramref name="name"/> = tên tầng mới (null = không đổi).
        /// </summary>
        public static double Follow(LevelAxis axis, IEnumerable<BuildingLevel> levels, out string? name)
        {
            name = null;
            if (axis is null || !axis.Synced)
            {
                return 0;
            }

            BuildingLevel? level = (levels ?? Enumerable.Empty<BuildingLevel>()).FirstOrDefault(l => l.Id == axis.LevelId);
            if (level is null)
            {
                return 0;
            }

            if (!string.Equals(level.Name ?? string.Empty, axis.Name, StringComparison.Ordinal))
            {
                name = level.Name ?? string.Empty;
            }

            double shift = level.Elevation - axis.Cos;
            return Math.Abs(shift) < Tolerance.Length ? 0 : shift;
        }

        /// <summary>
        /// Tầng cho trục cos chuyển Riêng → Đồng bộ: cùng tên (không phân biệt hoa thường) trước, không có thì tầng có cos gần nhất; bản vẽ chưa có tầng → null.
        /// </summary>
        public static BuildingLevel? MatchLevel(LevelAxis axis, IEnumerable<BuildingLevel> levels)
        {
            List<BuildingLevel> list = (levels ?? Enumerable.Empty<BuildingLevel>()).Where(l => !string.IsNullOrEmpty(l.Id)).ToList();
            if (axis is null || list.Count == 0)
            {
                return null;
            }

            return list.FirstOrDefault(l => string.Equals((l.Name ?? string.Empty).Trim(), (axis.Name ?? string.Empty).Trim(), StringComparison.OrdinalIgnoreCase))
                ?? list.OrderBy(l => Math.Abs(l.Elevation - axis.Cos)).First();
        }

        /// <summary>
        /// Chọn tầng cho lệnh trục cos (phím T): số thứ tự 1…<paramref name="count"/> (dưới → trên), cách nhau dấu phẩy / khoảng trắng, đoạn "2-4"; rỗng / "*" = tất cả.
        /// Sai → null + câu lỗi. Kết quả tăng dần, không trùng (chỉ số 0).
        /// </summary>
        public static List<int>? ParsePick(string? text, int count, out string error)
        {
            error = string.Empty;
            string t = (text ?? string.Empty).Trim();
            if (t.Length == 0 || t == "*")
            {
                return Enumerable.Range(0, count).ToList();
            }

            var picked = new SortedSet<int>();
            foreach (string part in t.Split(new[] { ',', ';', ' ' }, StringSplitOptions.RemoveEmptyEntries))
            {
                string[] range = part.Split('-');
                if (range.Length > 2 || !int.TryParse(range[0], out int from) || !int.TryParse(range[range.Length - 1], out int to))
                {
                    error = $"\"{part}\" không phải số tầng (vd. 1,3-5).";
                    return null;
                }

                if (from > to)
                {
                    (from, to) = (to, from);
                }

                if (from < 1 || to > count)
                {
                    error = $"Số tầng phải từ 1 tới {count}.";
                    return null;
                }

                for (int i = from; i <= to; i++)
                {
                    picked.Add(i - 1);
                }
            }

            return picked.ToList();
        }

        /// <summary>Chữ cos của trục (Đồng bộ: cos tầng; Riêng / tầng đã xóa: cos đang vẽ).</summary>
        public static string CosText(LevelAxis axis, IEnumerable<BuildingLevel> levels)
        {
            BuildingLevel? level = axis.Synced ? (levels ?? Enumerable.Empty<BuildingLevel>()).FirstOrDefault(l => l.Id == axis.LevelId) : null;
            return ProjectRules.FormatCos(level?.Elevation ?? axis.Cos);
        }
    }
}
