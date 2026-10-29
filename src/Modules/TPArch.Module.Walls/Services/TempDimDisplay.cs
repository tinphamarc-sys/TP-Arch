using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using TPArch.Cad.AutoCAD;
using TPArch.Core.Geometry;
using TPArch.Core.Walls;

namespace TPArch.Module.Walls.Services
{
    /// <summary>
    /// Vẽ kích thước tạm (dim ảo) bằng hình tạm thời (không vào bản vẽ, không UNDO) + dò điểm bấm trúng số (R2f).
    /// Nét đứt xám mờ; dim đang gõ số tô cam nét liền (góp ý 20/10).
    /// Một bộ dim cho đối tượng đang chọn; <see cref="Clear"/> khi bỏ chọn / bắt đầu lệnh khác.
    /// </summary>
    internal static class TempDimDisplay
    {
        private const short LineColor = 30;   // cam (màu nhấn) — nét đứt, đủ thấy mà không lấn bản vẽ
        private const short TextColor = 31;   // cam sáng — số dễ đọc trên nền tối
        private const short ActiveColor = 2;  // vàng nét liền — dim đang gõ số

        private static readonly TransientPreview Preview = new TransientPreview();
        private static List<TempDim> _dims = new List<TempDim>();
        private static double _textHeight = 250;
        private static int _active = -1;

        public static IReadOnlyList<TempDim> Dims => _dims;

        /// <summary>Dim đang gõ số (-1 = không).</summary>
        public static int Active => _active;

        public static double TextHeight => _textHeight;

        public static void Show(IReadOnlyList<TempDim> dims, double textHeight)
        {
            Clear();
            _dims = dims?.ToList() ?? new List<TempDim>();
            _textHeight = textHeight > 0 ? textHeight : 250;
            Draw(Preview, _dims, _textHeight, _active);
        }

        /// <summary>Tô nổi dim <paramref name="index"/> (nét liền cam) trong lúc gõ số; -1 = bỏ tô.</summary>
        public static void SetActive(int index)
        {
            _active = index;
            Preview.Clear();
            Draw(Preview, _dims, _textHeight, _active);
        }

        public static void Clear()
        {
            Preview.Clear();
            _dims = new List<TempDim>();
            _active = -1;
        }

        /// <summary>Vẽ một bộ dim vào <paramref name="preview"/> (dùng chung cho hình xem trước lúc kéo grip).</summary>
        public static void Draw(TransientPreview preview, IEnumerable<TempDim> dims, double textHeight, int active = -1) =>
            Draw((entity, color) => preview.Add(entity, color), dims, textHeight, active);

        /// <summary>
        /// Vẽ một bộ dim vào khung nhìn của bộ theo dõi con trỏ (đang vẽ tường — dim chạy theo con trỏ, tự xóa ở lần rê sau). Hình vẽ xong là bỏ (không vào bản vẽ).
        /// </summary>
        public static void Draw(Autodesk.AutoCAD.GraphicsInterface.ViewportDraw draw, IEnumerable<TempDim> dims, double textHeight, int active = -1) =>
            Draw(
                (entity, color) =>
                {
                    using (entity)
                    {
                        draw.SubEntityTraits.Color = color;
                        draw.Geometry.Draw(entity);
                    }
                },
                dims,
                textHeight,
                active);

        /// <summary>Chiều cao chữ dim tạm theo cài đặt chữ của bản vẽ (như dim tạm khi chọn tường).</summary>
        public static double DefaultTextHeight()
        {
            double height = TPArch.Core.Settings.SettingsRules.TextHeight(WallsRuntime.Settings.GetCurrent());
            return height > 0 ? height : 250;
        }

        private static void Draw(Action<Entity, short> add, IEnumerable<TempDim> dims, double textHeight, int active)
        {
            int index = -1;
            foreach (TempDim dim in dims)
            {
                index++;
                Vector2 along = dim.To - dim.From;
                if (along.Length < 1e-6)
                {
                    continue;
                }

                bool on = index == active;
                short lineColor = on ? ActiveColor : LineColor;
                Vector2 u = along.Normalized();
                Vector2 n = u.PerpendicularLeft();
                if (on)
                {
                    add(new Line(dim.From.ToPoint3d(), dim.To.ToPoint3d()), lineColor);
                }
                else
                {
                    Dashed(add, dim.From, dim.To, textHeight, lineColor);
                }

                double tick = textHeight * 0.4;
                foreach (Vector2 end in new[] { dim.From, dim.To })
                {
                    Vector2 t = (u + n).Normalized() * tick;
                    add(new Line((end - t).ToPoint3d(), (end + t).ToPoint3d()), lineColor);
                }

                if (on)
                {
                    continue; // ô nhập số nằm đè lên chỗ số
                }

                double angle = Math.Atan2(u.Y, u.X);
                if (angle > (Math.PI / 2) + 1e-6 || angle <= -(Math.PI / 2) + 1e-6)
                {
                    angle += Math.PI; // chữ không lộn ngược
                }

                Vector2 at = LabelPoint(dim, textHeight);
                var text = new DBText
                {
                    TextString = dim.Text,
                    Height = textHeight * 0.85,
                    Rotation = angle,
                    HorizontalMode = TextHorizontalMode.TextCenter,
                    VerticalMode = TextVerticalMode.TextVerticalMid,
                    AlignmentPoint = at.ToPoint3d(),
                    Position = at.ToPoint3d(),
                };
                try
                {
                    text.AdjustAlignment(HostApplicationServices.WorkingDatabase); // chữ chưa vào bản vẽ: tự tính Position theo căn giữa
                }
                catch (Autodesk.AutoCAD.Runtime.Exception)
                {
                    // Không căn được: chữ lệch nhẹ, vẫn đọc được.
                }

                add(text, TextColor);
            }
        }

        /// <summary>Chỉ số dim có số nằm dưới điểm (WCS); -1 nếu không trúng.</summary>
        public static int HitTest(Point3d point)
        {
            var p = new Vector2(point.X, point.Y);
            for (int i = 0; i < _dims.Count; i++)
            {
                Vector2 at = LabelPoint(_dims[i], _textHeight);
                double half = Math.Max(_textHeight * 1.2, _dims[i].Text.Length * _textHeight * 0.45);
                if (p.DistanceTo(at) <= half)
                {
                    return i;
                }
            }

            return -1;
        }

        /// <summary>Chỗ ghi số của dim (WCS) — cũng là chỗ đặt ô nhập số.</summary>
        public static Vector2 LabelPoint(TempDim dim, double textHeight) => dim.Mid + (UpNormal(dim) * textHeight * 0.9);

        /// <summary>Pháp tuyến của nét dim hướng LÊN (hoặc sang TRÁI khi dim đứng) — mọi số nằm cùng một phía, không lệch nhau.</summary>
        private static Vector2 UpNormal(TempDim dim)
        {
            Vector2 along = dim.To - dim.From;
            if (along.Length < 1e-6)
            {
                return Vector2.UnitY;
            }

            Vector2 n = along.Normalized().PerpendicularLeft();
            return n.Y < -1e-9 || (Math.Abs(n.Y) <= 1e-9 && n.X > 0) ? -n : n;
        }

        /// <summary>Nét đứt: gạch dài 0,6 × cao chữ, hở 0,4 × cao chữ.</summary>
        private static void Dashed(Action<Entity, short> add, Vector2 from, Vector2 to, double textHeight, short color)
        {
            double length = (to - from).Length;
            Vector2 u = (to - from) / length;
            double dash = textHeight * 0.6;
            double gap = textHeight * 0.4;
            for (double s = 0; s < length; s += dash + gap)
            {
                double e = Math.Min(length, s + dash);
                add(new Line((from + (u * s)).ToPoint3d(), (from + (u * e)).ToPoint3d()), color);
            }
        }
    }
}
