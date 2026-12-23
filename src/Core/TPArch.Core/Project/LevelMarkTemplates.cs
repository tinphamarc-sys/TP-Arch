using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.Serialization;
using TPArch.Core.Geometry;

namespace TPArch.Core.Project
{
    /// <summary>
    /// Mẫu ký hiệu cao độ (cos) của tool (người dùng 25/11, ảnh block "level_elev"; chốt: mặt bằng = tròn chia 4, mặt cắt / mặt đứng = tam giác ▽ — spec room-deploy câu 22):
    /// block có thuộc tính COS (số cos, trên vạch) + TEN (tên, dưới vạch), vẽ theo mm GIẤY, chèn với Scale = tỷ lệ hình (như bóng trục / hướng nhìn). Phía trái = lật gương
    /// (vạch + chữ chạy sang trái, chữ canh phải).
    /// </summary>
    public static class LevelMarkTemplates
    {
        public const string Triangle = "triangle";

        public const string Circle = "circle";

        /// <summary>Thuộc tính số cos / tên dưới vạch.</summary>
        public const string CosTag = "COS";

        public const string NameTag = "TEN";

        /// <summary>
        /// Kích thước theo BẢN CHÈN mẫu của người dùng (25/11 — file thử, đọc bằng Core Console): level_elev chèn Scale 10 ở 1/100 (mm giấy = đơn vị block ÷ 10); level_sec1
        /// chèn Scale 1,736 ở 1/25 / 6,944 ở 1/100 (mm giấy = đơn vị block ÷ 14,4). Chữ (người dùng: "1/25 thì chữ là 62.5 factor 0.8, tên tầng size 50 factor 0.8"):
        /// cỡ chữ số cos / tên (mm giấy), hệ số rộng <see cref="TextWidthFactor"/>.
        /// </summary>
        public const double CosTextPaper = 2.5;

        public const double NameTextPaper = 2.5; // 25/11 lượt 3 (người dùng: "size chữ tên ... ở kí hiệu cao độ bằng với size chữ cote") — trước 2,0

        public const double TextWidthFactor = 0.8;

        /// <summary>Mặt bằng: vòng ngoài / vòng trong (tô 2 ô trên-trái + dưới-phải), gạch đứng ±, vạch ngang từ −<see cref="CircleTick"/> tới <see cref="CircleLineEnd"/>.</summary>
        public const double CircleRadius = 2.0;

        public const double CircleInner = 5.0 / 3;

        public const double CircleTick = 10.0 / 3;

        public const double CircleLineEnd = 11.689;

        /// <summary>
        /// Mặt cắt: tam giác ngược (mũi tại điểm đo) cao / nửa rộng, vạch cos ở cao <see cref="TriangleLine"/>, gạch đứng tới <see cref="TriangleStem"/>, vạch cao độ ngắn ±. Vạch cos
        /// + gạch đứng nâng theo mẫu người dùng sửa (10/12, ảnh block COS / TEN: "chỉnh model ký hiệu tương tự hình 1"): tên NẰM GIỮA vạch cos và mũi — không chạm nét cao độ đi qua
        /// mũi (nét sàn, trục cos); trước 2,778 / 6,046, tên thòng dưới mũi 0,39.
        /// </summary>
        public const double TriangleHeight = 1.634;

        public const double TriangleHalf = 2.451;

        public const double TriangleLine = 4.0;

        public const double TriangleLineEnd = 12.053;

        public const double TriangleStem = 7.25;

        public const double TriangleLevelTick = 1.225;

        /// <summary>Chân chữ tên (TEN) của mẫu tam giác: trên mũi 0,55 — chữ 2,5 đỉnh ở 3,05, dưới vạch cos 0,95 (10/12).</summary>
        public const double TriangleNameBase = 0.55;

        public static IReadOnlyList<string> All { get; } = new[] { Triangle, Circle };

        public static string Label(string template) => template == Circle ? "Tròn chia 4" : "Tam giác";

        /// <summary>Mẫu hợp lệ (rỗng / lạ → tam giác).</summary>
        public static string Normalize(string? template) => template == Circle ? Circle : Triangle;

        /// <summary>
        /// Ký hiệu cos theo mẫu, mũi / tâm tại <paramref name="at"/> (điểm đo cao độ). <paramref name="left"/> = lật sang trái. <paramref name="showName"/> = false → TEN rỗng (thuộc
        /// tính vẫn có — đối tác gõ được). Kind = <see cref="DeploySymbolKinds.Level"/>. Hình theo mm giấy (block 1:1, chèn Scale = tỷ lệ — như ký hiệu hướng nhìn).
        /// </summary>
        public static DeploySymbol Build(string template, Vector2 at, string cos, string name, bool showName, bool left, double scale)
        {
            var symbol = new DeploySymbol(DeploySymbolKinds.Level, at) { Scale = scale > 0 ? scale : 1 };
            double m = left ? -1 : 1;
            Vector2 P(double x, double y) => new Vector2(x * m, y);
            Vector2 cosAt;
            Vector2 nameAt;
            if (Normalize(template) == Circle)
            {
                // level_elev (Scale 10 ở 1/100): vòng R2 + vòng R1,667, gạch đứng ±3,333, vạch ngang −3,333 → 11,689; cos (3,0; 1,0), tên (3,0; −3,1); tô xám 2 ô.
                symbol.Circles.Add((Vector2.Zero, CircleRadius));
                symbol.Circles.Add((Vector2.Zero, CircleInner));
                symbol.Lines.Add(new Segment2(new Vector2(0, CircleTick), new Vector2(0, -CircleTick)));
                symbol.Lines.Add(new Segment2(P(-CircleTick, 0), P(CircleLineEnd, 0)));
                symbol.HatchLoops.Add(Sector(CircleInner, Math.PI / 2, Math.PI, m));        // ô trên-trái
                symbol.HatchLoops.Add(Sector(CircleInner, Math.PI * 1.5, Math.PI * 2, m));  // ô dưới-phải
                cosAt = P(3.0, 1.0);
                nameAt = P(3.0, -3.1);
            }
            else
            {
                // level_sec1 (Scale 1,736 ở 1/25): tam giác ngược mũi tại điểm đo (cao 1,634, rộng 4,902), tô xám nửa trái; vạch cao độ ngắn ±1,225; gạch đứng từ mũi lên
                // 7,25; vạch cos y = 4,0 từ −2,451 → 12,053; cos (3,24; 5,0) trên vạch, tên (3,24; 0,55) giữa vạch cos và mũi (10/12 — mẫu người dùng sửa).
                double h = TriangleHeight;
                double w = TriangleHalf;
                symbol.Lines.Add(new Segment2(Vector2.Zero, P(w, h)));
                symbol.Lines.Add(new Segment2(Vector2.Zero, P(-w, h)));
                symbol.Lines.Add(new Segment2(P(-w, h), P(w, h)));
                symbol.HatchLoops.Add(new List<Vector2> { Vector2.Zero, new Vector2(0, h), P(-w, h) });
                symbol.Lines.Add(new Segment2(Vector2.Zero, new Vector2(0, TriangleStem)));
                symbol.Lines.Add(new Segment2(P(-TriangleLevelTick, 0), P(TriangleLevelTick, 0)));
                symbol.Lines.Add(new Segment2(P(-w, TriangleLine), P(TriangleLineEnd, TriangleLine)));
                cosAt = P(3.24, TriangleLine + 1.0);
                nameAt = P(3.24, TriangleNameBase);
            }

            symbol.Attributes.Add(new DeployAttribute(CosTag, "Cao độ", cos, cosAt, CosTextPaper, centered: false, widthFactor: TextWidthFactor, textStyle: "Arial")
            {
                RightAligned = left,
            });
            symbol.Attributes.Add(new DeployAttribute(NameTag, "Tên (dưới vạch)", showName ? name : string.Empty, nameAt, NameTextPaper, centered: false,
                widthFactor: TextWidthFactor, textStyle: "Arial")
            {
                RightAligned = left,
            });
            return symbol;
        }

        /// <summary>
        /// Điểm đặt ký hiệu cos (dựng tại gốc: <paramref name="markAtOrigin"/>) để cả ký hiệu CĂN GIỮA dưới khối chữ tag tâm <paramref name="tagCenter"/>, cao <paramref name="tagHeight"/>,
        /// cách <paramref name="gap"/> (spec room-deploy câu 23: "dưới tên phòng căn giữa là kí hiệu cote mặt bằng").
        /// </summary>
        public static Vector2 UnderTag(DeploySymbol markAtOrigin, Vector2 tagCenter, double tagHeight, double gap)
        {
            (Vector2 min, Vector2 max) = markAtOrigin.ScaledBounds();
            double top = tagCenter.Y - (tagHeight / 2) - gap;
            // CHỮ số cos căn giữa dưới tag (người dùng 28/11: "tool dời kí hiệu cote qua trái chút để chữ căn giữa") — ký hiệu tròn nằm bên trái chữ; không có chữ → cả ký hiệu.
            double centerX = (min.X + max.X) / 2;
            if (markAtOrigin.Attributes.FirstOrDefault(a => a.Tag == CosTag && a.Value.Length > 0) is DeployAttribute cos)
            {
                double k = markAtOrigin.CustomBlock.Length == 0 && markAtOrigin.Scale > 0 ? markAtOrigin.Scale : 1;
                double width = TextWidth(cos.Value, cos.Height, cos.WidthFactor);
                double local = cos.Centered ? cos.Position.X : cos.RightAligned ? cos.Position.X - (width / 2) : cos.Position.X + (width / 2);
                centerX = local * k;
            }

            return new Vector2(tagCenter.X - centerX, top - max.Y);
        }

        /// <summary>
        /// Bề ngang chữ Arial ước theo độ rộng từng ký tự (em): số 0,556, dấu chấm / phẩy 0,278, ± / + 0,584, − 0,333; ký tự khác 0,6. Cao chữ AutoCAD (font TrueType) = cao
        /// chữ HOA = 0,716 em của Arial → em = cao / 0,716 (đo 28/11 trên bản vẽ thử: "±0.000" cao 62,5 hệ số 0,8 rộng ≈ 209 mm; ước 215).
        /// </summary>
        public static double TextWidth(string? text, double height, double widthFactor = 1)
        {
            double em = 0;
            foreach (char c in text ?? string.Empty)
            {
                em += char.IsDigit(c) ? 0.556 : c == '.' || c == ',' || c == ' ' ? 0.278 : c == '±' || c == '+' ? 0.584 : c == '-' ? 0.333 : 0.6;
            }

            return em * Math.Max(0, height) / ArialCapHeight * (widthFactor > 0 ? widthFactor : 1);
        }

        /// <summary>Cao chữ hoa của Arial theo em (AutoCAD đặt cao chữ TrueType = cao chữ hoa).</summary>
        private const double ArialCapHeight = 0.716;

        /// <summary>Bề ngang ký hiệu (mm thật) — chỗ cho cột ghi chú phía ngoài.</summary>
        public static double Width(string template, double scale) =>
            (Normalize(template) == Circle ? CircleTick + CircleLineEnd : TriangleHalf + TriangleLineEnd) * (scale > 0 ? scale : 1);

        /// <summary>Ô tròn (quạt) = vòng biên tâm → cung (dây cung đều — bộ vẽ hatch gộp lại thành cung thật), tô SOLID xám như hatch của mẫu (layer A_Hatch, màu 251).</summary>
        private static List<Vector2> Sector(double r, double a0, double a1, double mirror)
        {
            const int steps = 12;
            var loop = new List<Vector2> { Vector2.Zero };
            for (int i = 0; i <= steps; i++)
            {
                double a = a0 + ((a1 - a0) * i / steps);
                loop.Add(new Vector2(Math.Cos(a) * r * mirror, Math.Sin(a) * r));
            }

            return loop;
        }
    }

    /// <summary>Thiết lập ký hiệu cos trên mặt cắt phòng (mini panel cos, spec room-deploy câu 22).</summary>
    [DataContract]
    public sealed class DeployLevelMarkSetting
    {
        /// <summary>
        /// "*" = chung mọi mặt cắt (mẫu, phía); "lv:&lt;mm&gt;" = chung theo cao độ (tên, số cos); "&lt;hình&gt;/&lt;loại&gt;" = một ký hiệu người dùng đã sửa;
        /// "&lt;hình&gt;/*" = phía riêng của một hình (bản trước 23/12 — vẫn đọc).
        /// </summary>
        [DataMember(Name = "key", Order = 1)]
        public string Key { get; set; } = string.Empty;

        /// <summary>Mục "&lt;hình&gt;/…" đang dùng (ký hiệu đã sửa riêng).</summary>
        [DataMember(Name = "own", Order = 2, EmitDefaultValue = false)]
        public bool Own { get; set; }

        /// <summary><see cref="LevelMarkTemplates.Triangle"/> / <see cref="LevelMarkTemplates.Circle"/>; rỗng = mặc định.</summary>
        [DataMember(Name = "template", Order = 3, EmitDefaultValue = false)]
        public string Template { get; set; } = string.Empty;

        /// <summary>Tên dưới vạch gõ tay; null = tự (tên tầng).</summary>
        [DataMember(Name = "name", Order = 4, EmitDefaultValue = false)]
        public string? Name { get; set; }

        [DataMember(Name = "nameHidden", Order = 5, EmitDefaultValue = false)]
        public bool NameHidden { get; set; }

        /// <summary>Số cos gõ tay (vd. "+3.550 (TCN)"); null = tự theo mô hình.</summary>
        [DataMember(Name = "cos", Order = 6, EmitDefaultValue = false)]
        public string? Cos { get; set; }

        /// <summary>Phía trái (null = không đặt ở mục này).</summary>
        [DataMember(Name = "left", Order = 7, EmitDefaultValue = false)]
        public bool? Left { get; set; }

        public DeployLevelMarkSetting Clone() => (DeployLevelMarkSetting)MemberwiseClone();

        [OnDeserialized]
        private void OnDeserialized(StreamingContext context)
        {
            Key ??= string.Empty;
            Template ??= string.Empty;
        }
    }

    /// <summary>Một thay đổi trên mini panel cos (spec câu 22) — <see cref="LevelMarkRules.Apply"/>.</summary>
    public sealed class LevelMarkEdit
    {
        public string View { get; set; } = string.Empty;

        public string Kind { get; set; } = string.Empty;

        /// <summary>Cao độ thật của ký hiệu (mm) — khóa chung theo cao độ.</summary>
        public double Elevation { get; set; }

        public string? Template { get; set; }

        /// <summary>Tên gõ tay (trống = về tự); null = không đổi.</summary>
        public string? Name { get; set; }

        public bool AutoName { get; set; }

        public bool? NameHidden { get; set; }

        /// <summary>Số cos gõ tay (trống = về tự); null = không đổi.</summary>
        public string? Cos { get; set; }

        public bool AutoCos { get; set; }

        public bool? Left { get; set; }

        /// <summary>Đổi mẫu / phía (lan ra mọi ký hiệu cùng loại); false = tên / số cos (lan ra ký hiệu cùng cao độ).</summary>
        public bool ChangesLook => Template != null || Left.HasValue;

        public bool ChangesText => Name != null || AutoName || Cos != null || AutoCos || NameHidden.HasValue;
    }

    /// <summary>Ký hiệu cos đã giải theo thiết lập (của riêng nó / chung).</summary>
    public sealed class LevelMarkLook
    {
        public string Template { get; set; } = LevelMarkTemplates.Triangle;

        public string Cos { get; set; } = string.Empty;

        public string Name { get; set; } = string.Empty;

        public bool ShowName { get; set; } = true;

        public bool Own { get; set; }

        /// <summary>Tên / số cos đang là gõ tay (không theo mô hình).</summary>
        public bool NameManual { get; set; }

        public bool CosManual { get; set; }
    }

    /// <summary>Giải thiết lập ký hiệu cos của mặt cắt phòng (thuần — test được).</summary>
    public static class LevelMarkRules
    {
        public const string Shared = "*";

        /// <summary>Loại ký hiệu cos trên mặt cắt phòng: sàn phòng, cos tầng (khi hạ cos), sàn tầng trên.</summary>
        public const string Floor = "floor";

        public const string Level = "level";

        public const string Upper = "upper";

        /// <summary>Cos mặt bằng dưới tag phòng (spec room-deploy câu 23 — R2): mẫu mặc định tròn chia 4, mục chung riêng <see cref="SharedPlan"/> (đổi mẫu mặt bằng không đổi mặt cắt).</summary>
        public const string Plan = "plan";

        /// <summary>Mục chung của cos mặt bằng.</summary>
        public const string SharedPlan = "*mb";

        /// <summary>Mục chung theo loại ký hiệu: mặt bằng → <see cref="SharedPlan"/>, mặt cắt → <see cref="Shared"/>.</summary>
        public static string SharedKey(string? kind) => kind == Plan ? SharedPlan : Shared;

        /// <summary>Mẫu mặc định theo loại (chốt 25/11: mặt bằng tròn chia 4, mặt cắt tam giác).</summary>
        public static string DefaultTemplate(string? kind) => kind == Plan ? LevelMarkTemplates.Circle : LevelMarkTemplates.Triangle;

        /// <summary>
        /// Mẫu ký hiệu cos MẶT CẮT đang dùng chung trong thiết lập một bộ (mục "*"); chưa đặt → null (= mặc định tam giác). Dùng chung HAI CHIỀU với mẫu của trục cos tab
        /// Trục & Cos (<see cref="LevelAxisLook.Template"/>) — người dùng 07/12: "đồng bộ về mọi mặt trục cote này với trục cote triển khai phòng" (AGENTS mục 31).
        /// </summary>
        public static string? SharedSectionTemplate(IEnumerable<DeployLevelMarkSetting>? settings)
        {
            string? template = Find(settings, Shared)?.Template;
            return string.IsNullOrEmpty(template) ? null : LevelMarkTemplates.Normalize(template);
        }

        /// <summary>Đặt mẫu chung mặt cắt của một bộ theo <paramref name="template"/>. Trả true nếu mẫu đang dùng đổi (bộ phải vẽ lại); đã đúng mẫu → không ghi gì, false.</summary>
        public static bool SetSharedSectionTemplate(List<DeployLevelMarkSetting> settings, string? template)
        {
            string target = LevelMarkTemplates.Normalize(template);
            if ((SharedSectionTemplate(settings) ?? DefaultTemplate(Floor)) == target)
            {
                return false;
            }

            GetOrAdd(settings, Shared).Template = target;
            return true;
        }

        /// <summary>Thay đổi đang LAN (<see cref="Spread"/>) có đổi mẫu mặt cắt không (cos mặt bằng có mẫu riêng) → mẫu mới cho trục cos + mặt cắt công trình; không thì null.</summary>
        public static string? SpreadSectionTemplate(LevelMarkEdit? edit) =>
            edit?.Template != null && edit.Kind != Plan ? LevelMarkTemplates.Normalize(edit.Template) : null;

        public static string MarkKey(string view, string kind) => (view ?? string.Empty) + "/" + (kind ?? string.Empty);

        public static string ViewKey(string view) => (view ?? string.Empty) + "/*";

        /// <summary>Khóa chung theo cao độ (mm, làm tròn).</summary>
        public static string ElevationKey(double elevation) => "lv:" + Math.Round(elevation).ToString(System.Globalization.CultureInfo.InvariantCulture);

        public static DeployLevelMarkSetting? Find(IEnumerable<DeployLevelMarkSetting>? settings, string key) =>
            settings?.FirstOrDefault(s => string.Equals(s.Key, key, StringComparison.Ordinal));

        /// <summary>
        /// Giải một ký hiệu: đã sửa riêng (mục "&lt;hình&gt;/&lt;loại&gt;" có Own) → mục đó; không → mẫu chung "*", tên / cos chung theo cao độ. Tự: cos theo mô hình, tên = tên tầng.
        /// </summary>
        public static LevelMarkLook Resolve(IReadOnlyList<DeployLevelMarkSetting>? settings, string view, string kind, double elevation, string autoCos, string autoName)
        {
            DeployLevelMarkSetting? own = Find(settings, MarkKey(view, kind));
            bool isOwn = own != null && own.Own;
            DeployLevelMarkSetting? shared = Find(settings, SharedKey(kind));
            DeployLevelMarkSetting? level = Find(settings, ElevationKey(elevation));
            DeployLevelMarkSetting? text = isOwn ? own : level;
            string template = isOwn && own!.Template.Length > 0 ? own.Template : shared?.Template ?? string.Empty;
            return new LevelMarkLook
            {
                Template = template.Length == 0 ? DefaultTemplate(kind) : LevelMarkTemplates.Normalize(template),
                Cos = text?.Cos ?? autoCos ?? string.Empty,
                CosManual = text?.Cos != null,
                Name = text?.Name ?? autoName ?? string.Empty,
                NameManual = text?.Name != null,
                ShowName = !(text?.NameHidden ?? false),
                Own = isOwn,
            };
        }

        /// <summary>Phía của một ký hiệu cos: của chính nó → của hình ("&lt;hình&gt;/*" có Own, bản trước 23/12) → chung theo loại ("*" / "*mb") → phải.</summary>
        public static bool LeftSide(IReadOnlyList<DeployLevelMarkSetting>? settings, string view, string? kind = null)
        {
            DeployLevelMarkSetting? mark = kind is null ? null : Find(settings, MarkKey(view, kind));
            if (mark != null && mark.Own && mark.Left.HasValue)
            {
                return mark.Left.Value;
            }

            DeployLevelMarkSetting? own = Find(settings, ViewKey(view));
            if (own != null && own.Own && own.Left.HasValue)
            {
                return own.Left.Value;
            }

            return Find(settings, SharedKey(kind))?.Left ?? false;
        }

        /// <summary>
        /// Áp một thay đổi của mini panel cos vào ĐÚNG ký hiệu đang chọn (người dùng chốt 23/12: bỏ nút gạt — sửa chỉ đổi món đang chọn). Lần sửa đầu chép cách đang thấy vào mục
        /// của ký hiệu; số cos / tên chưa gõ tay vẫn tự theo mô hình.
        /// </summary>
        public static void ApplyToMark(List<DeployLevelMarkSetting> settings, LevelMarkEdit edit)
        {
            DeployLevelMarkSetting own = GetOrAdd(settings, MarkKey(edit.View, edit.Kind));
            if (!own.Own)
            {
                LevelMarkLook current = Resolve(settings, edit.View, edit.Kind, edit.Elevation, string.Empty, string.Empty);
                own.Left = LeftSide(settings, edit.View, edit.Kind);
                own.Template = current.Template;
                own.Name = current.NameManual ? current.Name : null;
                own.Cos = current.CosManual ? current.Cos : null;
                own.NameHidden = !current.ShowName;
                own.Own = true;
            }

            WriteLook(own, edit);
            WriteText(own, edit);
        }

        /// <summary>
        /// Nút "Áp cho N ký hiệu khác": lan thay đổi vào thiết lập MỘT bộ triển khai — mục chung + mọi ký hiệu đã sửa riêng, chỉ đúng thông số vừa đổi. Mẫu / phía: mọi ký hiệu cùng loại
        /// (mặt cắt / mặt bằng); tên / số cos: ký hiệu cùng cao độ (<paramref name="elevationOf"/> cho cao độ theo loại ở phòng của bộ). Trả true nếu có gì đổi.
        /// </summary>
        public static bool Spread(List<DeployLevelMarkSetting> settings, Func<string, double?> elevationOf, LevelMarkEdit edit)
        {
            List<DeployLevelMarkSetting> before = settings.Select(s => s.Clone()).ToList();
            bool plan = edit.Kind == Plan;
            if (edit.ChangesLook)
            {
                WriteLook(GetOrAdd(settings, SharedKey(edit.Kind)), edit);
                foreach (DeployLevelMarkSetting mark in settings.Where(s => IsMark(s) && (KindOf(s) == Plan) == plan).ToList())
                {
                    WriteLook(mark, edit);
                }

                foreach (DeployLevelMarkSetting side in settings.Where(s => s.Own && s.Left.HasValue && s.Key.EndsWith("/*", StringComparison.Ordinal)).ToList())
                {
                    string view = side.Key.Substring(0, side.Key.Length - 2);
                    if (edit.Left.HasValue && (Find(settings, MarkKey(view, Plan)) != null) == plan)
                    {
                        side.Left = edit.Left;
                    }
                }
            }

            if (edit.ChangesText)
            {
                WriteText(GetOrAdd(settings, ElevationKey(edit.Elevation)), edit);
                foreach (DeployLevelMarkSetting mark in settings.Where(IsMark).ToList())
                {
                    if (elevationOf(KindOf(mark)) is double at && ElevationKey(at) == ElevationKey(edit.Elevation))
                    {
                        WriteText(mark, edit);
                    }
                }
            }

            return settings.Any(s => !Same(Find(before, s.Key) ?? new DeployLevelMarkSetting { Key = s.Key }, s)); // mục mới mà vẫn như mặc định = không đổi gì
        }

        private static bool IsMark(DeployLevelMarkSetting setting) =>
            setting.Own && setting.Key.IndexOf('/') > 0 && !setting.Key.EndsWith("/*", StringComparison.Ordinal);

        private static string KindOf(DeployLevelMarkSetting mark) => mark.Key.Substring(mark.Key.LastIndexOf('/') + 1);

        private static void WriteLook(DeployLevelMarkSetting setting, LevelMarkEdit edit)
        {
            if (edit.Template != null)
            {
                setting.Template = LevelMarkTemplates.Normalize(edit.Template);
            }

            setting.Left = edit.Left ?? setting.Left;
        }

        private static void WriteText(DeployLevelMarkSetting setting, LevelMarkEdit edit)
        {
            if (edit.Name != null || edit.AutoName)
            {
                setting.Name = edit.AutoName || string.IsNullOrWhiteSpace(edit.Name) ? null : edit.Name!.Trim(); // tên trống = về tự
            }

            if (edit.Cos != null || edit.AutoCos)
            {
                setting.Cos = edit.AutoCos || string.IsNullOrWhiteSpace(edit.Cos) ? null : edit.Cos!.Trim();
            }

            setting.NameHidden = edit.NameHidden ?? setting.NameHidden;
        }

        private static bool Same(DeployLevelMarkSetting a, DeployLevelMarkSetting b) =>
            a.Own == b.Own && TemplateOf(a) == TemplateOf(b) && a.Name == b.Name && a.NameHidden == b.NameHidden && a.Cos == b.Cos && (a.Left ?? false) == (b.Left ?? false);

        private static string TemplateOf(DeployLevelMarkSetting setting) => setting.Template.Length > 0 ? LevelMarkTemplates.Normalize(setting.Template)
            : DefaultTemplate(setting.Key == SharedPlan || KindOf(setting) == Plan ? Plan : Floor);

        /// <summary>Mục thiết lập theo khóa (tạo nếu chưa có).</summary>
        public static DeployLevelMarkSetting GetOrAdd(List<DeployLevelMarkSetting> settings, string key)
        {
            DeployLevelMarkSetting? found = Find(settings, key);
            if (found != null)
            {
                return found;
            }

            var created = new DeployLevelMarkSetting { Key = key };
            settings.Add(created);
            return created;
        }
    }
}
