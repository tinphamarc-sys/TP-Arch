using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;
using TPArch.Core.Geometry;
using TPArch.Core.Hatching;
using TPArch.UI.Hatching;

namespace TPArch.Module.Walls.Views
{
    /// <summary>
    /// Hình cấu tạo tường THU NHỎ cho danh sách kiểu (góp ý 27/10 + 28/10: nhìn hình phân biệt nhanh hơn đọc chữ, hình phải phản ánh ĐÚNG thiết lập):
    /// mặt bằng một đoạn tường — lõi hatch theo ĐÚNG mẫu hatch của vật liệu (đọc file .pat như bảng chọn hatch; SOLID tô đặc; kiểu tắt hatch / vật liệu
    /// không có mẫu → để trống), hai mép lõi nét đậm, lớp vữa mỗi mặt là dải nhạt có nét mặt ngoài mảnh (vữa ngoài nhà đậm hơn vữa trong). Khung bao đủ
    /// 4 cạnh. Bề dày lõi vẽ theo CÙNG tỷ lệ cho mọi kiểu (<see cref="FullScale"/> mm = cao ô) nên tường 220 dày gấp đôi tường 110; lớp vữa mỏng
    /// (15 mm ≈ 1 px) được nới tối thiểu <see cref="MinCoat"/> px để vẫn thấy có trát.
    /// </summary>
    public sealed class WallTypeSwatch : FrameworkElement
    {
        /// <summary>Bề dày (mm) ứng với cả chiều cao ô.</summary>
        public const double FullScale = 300;

        /// <summary>Lớp vữa hiện tối thiểu (px).</summary>
        public const double MinCoat = 2;

        /// <summary>Khoảng cách nét hatch điển hình trên hình (px) — mẫu nào cũng đọc ra được "hoa văn" ở cỡ ô nhỏ.</summary>
        private const double PatternSpacing = 4.5;

        private static readonly Dictionary<string, Geometry?> PatternCache = new Dictionary<string, Geometry?>(StringComparer.OrdinalIgnoreCase);

        public static readonly DependencyProperty CoreThicknessProperty = Register(nameof(CoreThickness), 110.0);
        public static readonly DependencyProperty LeftCoatProperty = Register(nameof(LeftCoat), 0.0);
        public static readonly DependencyProperty RightCoatProperty = Register(nameof(RightCoat), 0.0);
        public static readonly DependencyProperty LeftOuterProperty = RegisterBool(nameof(LeftOuter), false);
        public static readonly DependencyProperty RightOuterProperty = RegisterBool(nameof(RightOuter), false);
        public static readonly DependencyProperty HatchProperty = RegisterBool(nameof(Hatch), true);
        public static readonly DependencyProperty PatternProperty = DependencyProperty.Register(
            nameof(Pattern), typeof(string), typeof(WallTypeSwatch),
            new FrameworkPropertyMetadata(string.Empty, FrameworkPropertyMetadataOptions.AffectsRender));

        public double CoreThickness
        {
            get => (double)GetValue(CoreThicknessProperty);
            set => SetValue(CoreThicknessProperty, value);
        }

        public double LeftCoat
        {
            get => (double)GetValue(LeftCoatProperty);
            set => SetValue(LeftCoatProperty, value);
        }

        public double RightCoat
        {
            get => (double)GetValue(RightCoatProperty);
            set => SetValue(RightCoatProperty, value);
        }

        /// <summary>Mặt trái là vữa ngoài nhà (nét mặt đậm hơn vữa trong).</summary>
        public bool LeftOuter
        {
            get => (bool)GetValue(LeftOuterProperty);
            set => SetValue(LeftOuterProperty, value);
        }

        public bool RightOuter
        {
            get => (bool)GetValue(RightOuterProperty);
            set => SetValue(RightOuterProperty, value);
        }

        /// <summary>Kiểu bật hatch lõi.</summary>
        public bool Hatch
        {
            get => (bool)GetValue(HatchProperty);
            set => SetValue(HatchProperty, value);
        }

        /// <summary>Tên mẫu hatch của vật liệu (ANSI31, CROSS, NET3, SOLID…); rỗng = vật liệu không hatch.</summary>
        public string Pattern
        {
            get => (string)GetValue(PatternProperty);
            set => SetValue(PatternProperty, value);
        }

        protected override Size MeasureOverride(Size availableSize) => new Size(48, 22);

        protected override void OnRender(DrawingContext dc)
        {
            double w = ActualWidth;
            double h = ActualHeight;
            if (w < 8 || h < 6)
            {
                return;
            }

            // KHÔNG Freeze bút: brush Tpa.* dùng chung, freeze làm hỏng đổi sáng / tối (AGENTS.md mục 8).
            Brush line = TryFindResource("Tpa.Text") as Brush ?? Brushes.White;
            Brush muted = TryFindResource("Tpa.TextMuted") as Brush ?? Brushes.Gray;
            Brush coat = TryFindResource("Tpa.Border") as Brush ?? Brushes.DimGray;
            double scale = (h - 1) / FullScale;
            double core = Math.Max(CoreThickness, 1) * scale;
            double left = LeftCoat > 0 ? Math.Max(LeftCoat * scale, MinCoat) : 0;
            double right = RightCoat > 0 ? Math.Max(RightCoat * scale, MinCoat) : 0;
            double total = Math.Min(core + left + right, h - 1);

            // Toạ độ bám nửa điểm ảnh để nét 1 px sắc; khung bao đủ 4 cạnh (góp ý 27/10: "icon demo nên đủ viền").
            double x0 = 0.5;
            double x1 = Math.Floor(w) - 0.5;
            double top = Math.Round((h - total) / 2) + 0.5;
            double bottom = top + Math.Max(Math.Round(total), 2);
            double yCore = top + Math.Round(left);
            double yCoreEnd = bottom - Math.Round(right);

            if (yCore > top)
            {
                dc.DrawRectangle(coat, null, new Rect(x0, top, x1 - x0, yCore - top));
            }

            if (bottom > yCoreEnd)
            {
                dc.DrawRectangle(coat, null, new Rect(x0, yCoreEnd, x1 - x0, bottom - yCoreEnd));
            }

            var coreRect = new Rect(x0, yCore, x1 - x0, Math.Max(yCoreEnd - yCore, 1));
            if (Hatch && coreRect.Height >= 2)
            {
                DrawHatch(dc, coreRect, muted);
            }

            // Mặt ngoài lớp vữa: nét mảnh (vữa ngoài nhà đậm hơn); mép lõi + hai đầu: nét đậm như mép tường trên bản vẽ.
            var face = new Pen(muted, 1);
            var outerFace = new Pen(line, 1);
            var edge = new Pen(line, 1);
            dc.DrawRectangle(null, face, new Rect(x0, top, x1 - x0, bottom - top));
            if (yCore > top + 0.5)
            {
                dc.DrawLine(LeftOuter ? outerFace : face, new Point(x0, top), new Point(x1, top));
            }

            if (yCoreEnd < bottom - 0.5)
            {
                dc.DrawLine(RightOuter ? outerFace : face, new Point(x0, bottom), new Point(x1, bottom));
            }

            dc.DrawRectangle(null, edge, coreRect);
        }

        private static DependencyProperty Register(string name, double value) => DependencyProperty.Register(
            name, typeof(double), typeof(WallTypeSwatch), new FrameworkPropertyMetadata(value, FrameworkPropertyMetadataOptions.AffectsRender));

        private static DependencyProperty RegisterBool(string name, bool value) => DependencyProperty.Register(
            name, typeof(bool), typeof(WallTypeSwatch), new FrameworkPropertyMetadata(value, FrameworkPropertyMetadataOptions.AffectsRender));

        /// <summary>Nét hatch theo mẫu của vật liệu, cắt trong lõi (file .pat của AutoCAD, chưa đọc được thì mẫu dự phòng cùng tên); mẫu lạ → gạch chéo đơn.</summary>
        private void DrawHatch(DrawingContext dc, Rect coreRect, Brush ink)
        {
            string name = (Pattern ?? string.Empty).Trim();
            if (name.Length == 0)
            {
                return; // vật liệu không hatch (tấm tường, panel…)
            }

            if (string.Equals(name, "SOLID", StringComparison.OrdinalIgnoreCase))
            {
                dc.DrawRectangle(ink, null, coreRect);
                return;
            }

            int size = (int)Math.Ceiling(Math.Max(coreRect.Width, coreRect.Height)) + 1;
            Geometry? geometry = PatternGeometry(name, size);
            dc.PushClip(new RectangleGeometry(coreRect));
            var pen = new Pen(ink, 0.75);
            if (geometry is null)
            {
                for (double x = coreRect.Left - coreRect.Height; x < coreRect.Right; x += 4)
                {
                    dc.DrawLine(pen, new Point(x, coreRect.Bottom), new Point(x + coreRect.Height, coreRect.Top));
                }
            }
            else
            {
                dc.PushTransform(new TranslateTransform(coreRect.Left, coreRect.Top));
                dc.DrawGeometry(null, pen, geometry);
                dc.Pop();
            }

            dc.Pop();
        }

        /// <summary>Nét của mẫu trong ô vuông <paramref name="size"/> px (nhớ theo tên + cỡ); null nếu không có định nghĩa mẫu.</summary>
        private static Geometry? PatternGeometry(string name, int size)
        {
            bool loaded = HatchPreviewCache.IsLoaded;
            string key = name + "|" + size + "|" + loaded;
            if (PatternCache.TryGetValue(key, out Geometry? cached))
            {
                return cached;
            }

            Geometry? result = null;
            HatchPattern? pattern = HatchPreviewCache.Find(name);
            if (pattern != null && pattern.Families.Count > 0)
            {
                // Khoảng cách nét điển hình của mẫu → PatternSpacing px (giống bảng chọn hatch: thấy hoa văn, không theo tỷ lệ bản vẽ).
                double unit = HatchPreviewGeometry.SuggestWindow(pattern) / 8;
                double k = PatternSpacing / Math.Max(unit, Tolerance.Unit);
                List<Segment2> segments = HatchPreviewGeometry.Generate(pattern, size / k);
                var stream = new StreamGeometry();
                using (StreamGeometryContext context = stream.Open())
                {
                    foreach (Segment2 s in segments)
                    {
                        // Trục Y của WPF hướng xuống → lật Y để giống AutoCAD.
                        context.BeginFigure(new Point(s.Start.X * k, size - (s.Start.Y * k)), false, false);
                        context.LineTo(new Point(s.End.X * k, size - (s.End.Y * k)), true, false);
                    }
                }

                stream.Freeze();
                result = segments.Count > 0 ? stream : null;
            }

            PatternCache[key] = result;
            return result;
        }
    }
}
