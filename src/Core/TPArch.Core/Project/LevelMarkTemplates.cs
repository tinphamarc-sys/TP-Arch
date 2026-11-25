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

        /// <summary>Cỡ chữ (mm giấy).</summary>
        public const double TextPaper = 2.5;

        /// <summary>Dài vạch tính từ mép ký hiệu (mm giấy) — đủ "+12.345" / "TẦNG 12".</summary>
        public const double LinePaper = 12;

        /// <summary>Tam giác: cạnh (mm giấy).</summary>
        public const double TriangleSide = 2.4;

        /// <summary>Tròn: bán kính (mm giấy).</summary>
        public const double CircleRadius = 1.6;

        private const double Gap = 0.6;

        public static IReadOnlyList<string> All { get; } = new[] { Triangle, Circle };

        public static string Label(string template) => template == Circle ? "Tròn chia 4" : "Tam giác";

        /// <summary>Mẫu hợp lệ (rỗng / lạ → tam giác).</summary>
        public static string Normalize(string? template) => template == Circle ? Circle : Triangle;

        /// <summary>
        /// Ký hiệu cos theo mẫu, mũi / tâm tại <paramref name="at"/> (điểm đo cao độ). <paramref name="left"/> = lật sang trái. <paramref name="showName"/> = false → TEN rỗng (thuộc
        /// tính vẫn có — đối tác gõ được). Kind = <see cref="DeploySymbolKinds.Level"/>.
        /// </summary>
        public static DeploySymbol Build(string template, Vector2 at, string cos, string name, bool showName, bool left, double scale)
        {
            var symbol = new DeploySymbol(DeploySymbolKinds.Level, at) { Scale = scale > 0 ? scale : 1 };
            double m = left ? -1 : 1;
            Vector2 P(double x, double y) => new Vector2(x * m, y);
            double lineY;
            double edge;
            if (Normalize(template) == Circle)
            {
                double r = CircleRadius;
                lineY = 0;
                edge = r;
                symbol.Circles.Add((Vector2.Zero, r));
                symbol.Lines.Add(new Segment2(new Vector2(0, -r), new Vector2(0, r))); // gạch đứng chia 4 (gạch ngang = vạch cos)
                symbol.Fills.AddRange(Sector(r, 0, Math.PI / 2, m));                      // tô 2 ô đối nhau (chùm tam giác — vùng tô ký hiệu = Solid ≤ 4 đỉnh)
                symbol.Fills.AddRange(Sector(r, Math.PI, Math.PI * 1.5, m));
                symbol.Lines.Add(new Segment2(P(-r, 0), P(r + LinePaper, 0)));
            }
            else
            {
                double s = TriangleSide;
                double h = s * Math.Sqrt(3) / 2;
                lineY = h;
                edge = s / 2;
                symbol.Lines.Add(new Segment2(Vector2.Zero, P(s / 2, h)));
                symbol.Lines.Add(new Segment2(Vector2.Zero, P(-s / 2, h)));
                symbol.Fills.Add(new List<Vector2> { Vector2.Zero, new Vector2(0, h), P(-s / 2, h) }); // tô nửa tam giác phía ngoài vạch
                symbol.Lines.Add(new Segment2(P(-s / 2, h), P(s / 2 + LinePaper, h)));
            }

            var cosAttr = new DeployAttribute(CosTag, "Cao độ", cos, P(edge + Gap, lineY + Gap), TextPaper, centered: false) { RightAligned = left };
            var nameAttr = new DeployAttribute(NameTag, "Tên (dưới vạch)", showName ? name : string.Empty, P(edge + Gap, lineY - Gap - TextPaper), TextPaper, centered: false)
            {
                RightAligned = left,
            };
            symbol.Attributes.Add(cosAttr);
            symbol.Attributes.Add(nameAttr);
            return symbol;
        }

        /// <summary>Bề ngang ký hiệu (mm thật) — chỗ cho cột ghi chú phía ngoài.</summary>
        public static double Width(string template, double scale) => ((Normalize(template) == Circle ? CircleRadius : TriangleSide / 2) * 2 + LinePaper) * (scale > 0 ? scale : 1);

        /// <summary>Ô tròn (quạt) = chùm tam giác từ tâm.</summary>
        private static IEnumerable<List<Vector2>> Sector(double r, double a0, double a1, double mirror)
        {
            const int steps = 6;
            Vector2 At(int i)
            {
                double a = a0 + ((a1 - a0) * i / steps);
                return new Vector2(Math.Cos(a) * r * mirror, Math.Sin(a) * r);
            }

            for (int i = 0; i < steps; i++)
            {
                yield return new List<Vector2> { Vector2.Zero, At(i), At(i + 1) };
            }
        }
    }

    /// <summary>Thiết lập ký hiệu cos trên mặt cắt phòng (mini panel cos, spec room-deploy câu 22).</summary>
    [DataContract]
    public sealed class DeployLevelMarkSetting
    {
        /// <summary>
        /// "*" = chung mọi mặt cắt (mẫu, phía — Đồng bộ); "lv:&lt;mm&gt;" = chung theo cao độ (tên, số cos — Đồng bộ); "&lt;hình&gt;/&lt;loại&gt;" = riêng một ký hiệu;
        /// "&lt;hình&gt;/*" = phía riêng của một hình.
        /// </summary>
        [DataMember(Name = "key", Order = 1)]
        public string Key { get; set; } = string.Empty;

        /// <summary>Mục "&lt;hình&gt;/…" đang dùng (nút gạt Riêng).</summary>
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

        /// <summary>Nút gạt: true = Riêng; false = Đồng bộ; null = không đổi.</summary>
        public bool? Own { get; set; }

        /// <summary>Đang ở chế độ Riêng lúc đổi ô.</summary>
        public bool OwnMode { get; set; }
    }

    /// <summary>Ký hiệu cos đã giải theo thiết lập (Đồng bộ / Riêng).</summary>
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

        public static string MarkKey(string view, string kind) => (view ?? string.Empty) + "/" + (kind ?? string.Empty);

        public static string ViewKey(string view) => (view ?? string.Empty) + "/*";

        /// <summary>Khóa chung theo cao độ (mm, làm tròn).</summary>
        public static string ElevationKey(double elevation) => "lv:" + Math.Round(elevation).ToString(System.Globalization.CultureInfo.InvariantCulture);

        public static DeployLevelMarkSetting? Find(IEnumerable<DeployLevelMarkSetting>? settings, string key) =>
            settings?.FirstOrDefault(s => string.Equals(s.Key, key, StringComparison.Ordinal));

        /// <summary>
        /// Giải một ký hiệu: Riêng (mục "&lt;hình&gt;/&lt;loại&gt;" có Own) → mục riêng; không → mẫu chung "*", tên / cos chung theo cao độ. Tự: cos theo mô hình, tên = tên tầng.
        /// </summary>
        public static LevelMarkLook Resolve(IReadOnlyList<DeployLevelMarkSetting>? settings, string view, string kind, double elevation, string autoCos, string autoName)
        {
            DeployLevelMarkSetting? own = Find(settings, MarkKey(view, kind));
            bool isOwn = own != null && own.Own;
            DeployLevelMarkSetting? shared = Find(settings, Shared);
            DeployLevelMarkSetting? level = Find(settings, ElevationKey(elevation));
            DeployLevelMarkSetting? text = isOwn ? own : level;
            string template = isOwn && own!.Template.Length > 0 ? own.Template : shared?.Template ?? string.Empty;
            return new LevelMarkLook
            {
                Template = LevelMarkTemplates.Normalize(template),
                Cos = text?.Cos ?? autoCos ?? string.Empty,
                CosManual = text?.Cos != null,
                Name = text?.Name ?? autoName ?? string.Empty,
                NameManual = text?.Name != null,
                ShowName = !(text?.NameHidden ?? false),
                Own = isOwn,
            };
        }

        /// <summary>Phía các ký hiệu cos của một hình: riêng của hình ("&lt;hình&gt;/*" có Own) → chung "*" → phải.</summary>
        public static bool LeftSide(IReadOnlyList<DeployLevelMarkSetting>? settings, string view)
        {
            DeployLevelMarkSetting? own = Find(settings, ViewKey(view));
            if (own != null && own.Own && own.Left.HasValue)
            {
                return own.Left.Value;
            }

            return Find(settings, Shared)?.Left ?? false;
        }

        /// <summary>
        /// Áp một thay đổi của mini panel cos (spec câu 22) vào thiết lập của bộ đang sửa (<paramref name="target"/>) và mọi bộ của bản vẽ (<paramref name="all"/>, gồm cả target).
        /// Bật Riêng lần đầu: chép cách đang thấy vào mục riêng (bật lại giữ mục riêng cũ); phía của hình chỉ về chung khi không còn ký hiệu nào của hình đó đang Riêng.
        /// Đồng bộ: mẫu / phía → "*", tên / số cos → "lv:&lt;mm&gt;" ở MỌI bộ. Trả true = đổi mục chung (vẽ lại mọi bộ).
        /// </summary>
        public static bool Apply(List<DeployLevelMarkSetting> target, IEnumerable<List<DeployLevelMarkSetting>> all, LevelMarkEdit edit)
        {
            string markKey = MarkKey(edit.View, edit.Kind);
            string viewKey = ViewKey(edit.View);
            if (edit.Own is bool turnOwn)
            {
                LevelMarkLook current = Resolve(target, edit.View, edit.Kind, edit.Elevation, string.Empty, string.Empty);
                bool left = LeftSide(target, edit.View);
                DeployLevelMarkSetting own = GetOrAdd(target, markKey);
                DeployLevelMarkSetting side = GetOrAdd(target, viewKey);
                bool fresh = own.Template.Length == 0 && own.Name == null && own.Cos == null && !own.NameHidden;
                if (turnOwn && fresh)
                {
                    own.Template = current.Template;
                    own.Name = current.NameManual ? current.Name : null;
                    own.Cos = current.CosManual ? current.Cos : null;
                    own.NameHidden = !current.ShowName;
                }

                if (turnOwn && !side.Own)
                {
                    side.Left = left;
                }

                own.Own = turnOwn;
                string prefix = edit.View + "/";
                side.Own = turnOwn || target.Any(s => s.Own && s.Key.StartsWith(prefix, StringComparison.Ordinal) && s.Key != viewKey && s.Key != markKey);
                return false;
            }

            IEnumerable<List<DeployLevelMarkSetting>> scopes = edit.OwnMode ? new[] { target } : all;
            foreach (List<DeployLevelMarkSetting> settings in scopes)
            {
                if (edit.Template != null)
                {
                    GetOrAdd(settings, edit.OwnMode ? markKey : Shared).Template = LevelMarkTemplates.Normalize(edit.Template);
                }

                if (edit.Left is bool toLeft)
                {
                    GetOrAdd(settings, edit.OwnMode ? viewKey : Shared).Left = toLeft;
                }

                if (edit.Name == null && !edit.AutoName && edit.Cos == null && !edit.AutoCos && !edit.NameHidden.HasValue)
                {
                    continue;
                }

                DeployLevelMarkSetting text = GetOrAdd(settings, edit.OwnMode ? markKey : ElevationKey(edit.Elevation));
                if (edit.Name != null || edit.AutoName)
                {
                    text.Name = edit.AutoName || string.IsNullOrWhiteSpace(edit.Name) ? null : edit.Name!.Trim(); // tên trống = về tự
                }

                if (edit.Cos != null || edit.AutoCos)
                {
                    text.Cos = edit.AutoCos || string.IsNullOrWhiteSpace(edit.Cos) ? null : edit.Cos!.Trim();
                }

                if (edit.NameHidden is bool hidden)
                {
                    text.NameHidden = hidden;
                }
            }

            return !edit.OwnMode;
        }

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
