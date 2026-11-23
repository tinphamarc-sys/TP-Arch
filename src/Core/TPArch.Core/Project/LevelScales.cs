using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using TPArch.Core.Geometry;
using TPArch.Core.Settings;
using TPArch.Core.Sheets;

namespace TPArch.Core.Project
{
    /// <summary>
    /// Tỷ lệ riêng của tầng (B6c, người dùng chốt 17/11: "mỗi tầng tỷ lệ riêng" — spec room-deploy mục "B6c"): chú thích của mặt bằng tầng (tên bản vẽ, bóng trục, dim,
    /// tag…) vẽ theo tỷ lệ tầng; tầng chưa đặt riêng = tỷ lệ bản vẽ ở Cài đặt. Thuần — test <c>LevelScalesTests</c>.
    /// </summary>
    public static class LevelScales
    {
        private const double Fallback = 100;

        private static readonly ConditionalWeakTable<ProjectSettings, Dictionary<double, ProjectSettings>> Scaled =
            new ConditionalWeakTable<ProjectSettings, Dictionary<double, ProjectSettings>>();

        /// <summary>Tỷ lệ đặt riêng của tầng (0 = không đặt / không có tầng).</summary>
        public static double Own(ProjectModel? project, string? levelId)
        {
            if (project is null || string.IsNullOrEmpty(levelId))
            {
                return 0;
            }

            BuildingLevel? level = project.Levels.FirstOrDefault(l => l.Id == levelId);
            return level != null && level.Scale > 0 ? level.Scale : 0;
        }

        /// <summary>Tỷ lệ chú thích của tầng: riêng của tầng, không có → tỷ lệ bản vẽ ở Cài đặt (không có → 1:100).</summary>
        public static double Of(ProjectModel? project, ProjectSettings? settings, string? levelId)
        {
            double own = Own(project, levelId);
            return own > 0 ? own : Default(settings);
        }

        /// <summary>
        /// Tỷ lệ của mặt bằng tầng: riêng của tầng; tầng chưa đặt → tỷ lệ ghi riêng trên khung mặt bằng (bản vẽ trước B6c, <paramref name="viewScale"/>) → Cài đặt.
        /// </summary>
        public static double Plan(ProjectModel? project, ProjectSettings? settings, string? levelId, double viewScale)
        {
            double own = Own(project, levelId);
            return own > 0 ? own : viewScale > 0 ? viewScale : Default(settings);
        }

        /// <summary>Tỷ lệ ghi trên lưới của mặt bằng tầng (<see cref="TPArch.Core.Grids.PlacedGrid.Scale"/>): như <see cref="Plan"/> nhưng 0 khi theo Cài đặt.</summary>
        public static double PlanGrid(ProjectModel? project, string? levelId, double viewScale)
        {
            double own = Own(project, levelId);
            return own > 0 ? own : viewScale > 0 ? viewScale : 0;
        }

        /// <summary>
        /// Giữ tỷ lệ riêng của tầng đã lưu trong bản vẽ khi ghi danh sách tầng từ tab / bảng tầng (hai nơi đó không sửa tỷ lệ — bản nháp có thể cũ, vd. sau UNDO). Tầng mới
        /// (không có trong <paramref name="stored"/>) giữ nguyên.
        /// </summary>
        public static void KeepStored(IEnumerable<BuildingLevel> levels, IEnumerable<BuildingLevel> stored)
        {
            if (levels is null || stored is null)
            {
                throw new ArgumentNullException(levels is null ? nameof(levels) : nameof(stored));
            }

            Dictionary<string, double> scales = stored.Where(l => !string.IsNullOrEmpty(l.Id)).GroupBy(l => l.Id).ToDictionary(g => g.Key, g => g.First().Scale);
            foreach (BuildingLevel level in levels)
            {
                if (!string.IsNullOrEmpty(level.Id) && scales.TryGetValue(level.Id, out double scale))
                {
                    level.Scale = scale;
                }
            }
        }

        /// <summary>Cài đặt để vẽ chú thích của một đối tượng thuộc tầng <paramref name="levelId"/> (hatch, chữ, nét đứt — B6c2): tầng có tỷ lệ riêng → bản sao theo tỷ lệ đó.</summary>
        public static ProjectSettings ForLevel(ProjectSettings settings, ProjectModel? project, string? levelId) => With(settings, Own(project, levelId));

        /// <summary>Cài đặt theo tỷ lệ của TẦNG ĐANG VẼ (hình tạm, dim tạm lúc vẽ / sửa — B6c2).</summary>
        public static ProjectSettings Working(ProjectSettings settings, ProjectModel? project) => ForLevel(settings, project, project?.CurrentLevelId);

        /// <summary>Tỷ lệ bản vẽ ở Cài đặt (không có → 1:100).</summary>
        public static double Default(ProjectSettings? settings) => settings != null && settings.DrawingScale > 0 ? settings.DrawingScale : Fallback;

        /// <summary>
        /// Cài đặt với tỷ lệ bản vẽ = <paramref name="scale"/> (để bộ vẽ có sẵn — cao chữ, bóng trục, kiểu dim… — vẽ theo tỷ lệ riêng). Cùng tỷ lệ / không đặt → chính
        /// <paramref name="settings"/>; khác → bản sao (nhớ theo đối tượng cài đặt, không chép lại mỗi lần).
        /// </summary>
        public static ProjectSettings With(ProjectSettings settings, double scale)
        {
            if (settings is null)
            {
                throw new ArgumentNullException(nameof(settings));
            }

            if (!(scale > 0) || Math.Abs(scale - settings.DrawingScale) < 1e-9)
            {
                return settings;
            }

            Dictionary<double, ProjectSettings> cache = Scaled.GetValue(settings, _ => new Dictionary<double, ProjectSettings>());
            lock (cache)
            {
                if (!cache.TryGetValue(scale, out ProjectSettings? copy))
                {
                    copy = SettingsStorage.Clone(settings);
                    copy.DrawingScale = scale;
                    cache[scale] = copy;
                }

                return copy;
            }
        }

        /// <summary>
        /// Gợi ý khi hình (<paramref name="width"/> × <paramref name="height"/>, mm thật) không vừa khổ ở tỷ lệ (B6c câu 5 — không tự đổi): khổ nhỏ nhất vừa ở tỷ lệ này
        /// (cùng hướng) và tỷ lệ chi tiết nhất vừa khổ này. Vừa → (null, null). Không khổ / tỷ lệ chuẩn nào vừa → phần đó null.
        /// </summary>
        public static (string? Paper, double? Scale) Suggest(double width, double height, string paper, bool landscape, double scale)
        {
            if (Fits(width, height, paper, landscape, scale))
            {
                return (null, null);
            }

            string? bigger = SheetPapers.All.SkipWhile(p => !string.Equals(p, paper, StringComparison.OrdinalIgnoreCase)).Skip(1)
                .FirstOrDefault(p => Fits(width, height, p, landscape, scale));
            double? coarser = SheetScales.Where(s => s > scale).Cast<double?>().FirstOrDefault(s => Fits(width, height, paper, landscape, s!.Value));
            return (bigger, coarser);
        }

        /// <summary>Câu nhắc khi không vừa ("Không vừa khổ — chọn A2 hoặc 1:75"; ô Khổ / Tỷ lệ ngay trên đã ghi khổ / tỷ lệ đang chọn); vừa → rỗng.</summary>
        public static string FitHint(double width, double height, string paper, bool landscape, double scale)
        {
            (string? bigger, double? coarser) = Suggest(width, height, paper, landscape, scale);
            if (bigger is null && coarser is null)
            {
                return Fits(width, height, paper, landscape, scale) ? string.Empty : "Không vừa khổ nào ở tỷ lệ này";
            }

            var options = new List<string>();
            if (bigger != null)
            {
                options.Add(bigger);
            }

            if (coarser != null)
            {
                options.Add(Ratio(coarser.Value));
            }

            return $"Không vừa khổ — chọn {string.Join(" hoặc ", options)}";
        }

        /// <summary>Tỷ lệ chọn được ở bảng nhỏ khung (dãy chuẩn + 1:150, 1:200).</summary>
        public static readonly IReadOnlyList<double> SheetScales = RoomDeployRules.StandardScales.Concat(new[] { 150.0, 200.0 }).ToList();

        private static string Ratio(double scale) => "1:" + scale.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);

        private static bool Fits(double width, double height, string paper, bool landscape, double scale)
        {
            (Vector2 min, Vector2 max) = SheetFit.DrawingArea(paper, landscape, scale);
            return max.X - min.X + 1e-6 >= width && max.Y - min.Y + 1e-6 >= height;
        }
    }

    /// <summary>Một hình nằm trên Model mà khung bản vẽ có thể chứa (B6c câu 4).</summary>
    public sealed class SheetViewCandidate
    {
        public SheetViewCandidate(string kind, string id, Vector2 min, Vector2 max)
        {
            Kind = kind ?? string.Empty;
            Id = id ?? string.Empty;
            Min = min;
            Max = max;
        }

        /// <summary><see cref="SheetViewKinds"/>.</summary>
        public string Kind { get; }

        public string Id { get; }

        public Vector2 Min { get; }

        public Vector2 Max { get; }

        public Vector2 Center => (Min + Max) / 2;
    }

    /// <summary>Loại hình trong khung (thứ tự = ưu tiên làm hình chính).</summary>
    public static class SheetViewKinds
    {
        public const string Plan = "plan";
        public const string Scenario = "scenario";
        public const string Section = "section";
        public const string Detail = "detail";

        private static readonly string[] Order = { Plan, Scenario, Section, Detail };

        public static int Rank(string kind)
        {
            int at = Array.IndexOf(Order, kind);
            return at < 0 ? Order.Length : at;
        }
    }

    /// <summary>Khung ↔ hình (B6c câu 4): hình có tâm nằm trong khung; hình chính = mặt bằng tầng → kịch bản → mặt cắt (cùng loại → hình lớn hơn). Thuần.</summary>
    public static class SheetViews
    {
        /// <summary>Mọi hình có tâm trong khung <paramref name="min"/>–<paramref name="max"/>, hình chính đứng đầu (trích đoạn sau cùng).</summary>
        public static List<SheetViewCandidate> Inside(Vector2 min, Vector2 max, IEnumerable<SheetViewCandidate> candidates)
        {
            if (candidates is null)
            {
                throw new ArgumentNullException(nameof(candidates));
            }

            return candidates
                .Where(c => c.Center.X >= min.X && c.Center.X <= max.X && c.Center.Y >= min.Y && c.Center.Y <= max.Y)
                .OrderBy(c => SheetViewKinds.Rank(c.Kind))
                .ThenByDescending(c => (c.Max.X - c.Min.X) * (c.Max.Y - c.Min.Y))
                .ToList();
        }

        /// <summary>Hình chính trong khung (không có mặt bằng / kịch bản / mặt cắt → trích đoạn lớn nhất; không có gì → null).</summary>
        public static SheetViewCandidate? Main(Vector2 min, Vector2 max, IEnumerable<SheetViewCandidate> candidates) =>
            Inside(min, max, candidates).FirstOrDefault();

        /// <summary>Góc trái dưới khung để vùng vẽ của khổ / tỷ lệ mới nằm giữa hình chính (khung đổi cỡ quanh tâm hình — B6c câu 4).</summary>
        public static Vector2 CornerAround(SheetViewCandidate main, string paper, bool landscape, double scale)
        {
            if (main is null)
            {
                throw new ArgumentNullException(nameof(main));
            }

            (Vector2 areaMin, Vector2 areaMax) = SheetFit.DrawingArea(paper, landscape, scale);
            return main.Center - ((areaMin + areaMax) / 2);
        }
    }
}
