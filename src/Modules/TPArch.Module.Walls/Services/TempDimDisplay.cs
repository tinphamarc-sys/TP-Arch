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

        /// <summary>Bộ dim đang hiện là của module khác (<see cref="TempDimEditorService"/>): gõ số → hàm này thay cho panel tường / cửa.</summary>
        public static Action<int, double>? External { get; private set; }

        public static void Show(IReadOnlyList<TempDim> dims, double textHeight)
        {
            Clear();
            _dims = dims?.ToList() ?? new List<TempDim>();
            _textHeight = textHeight > 0 ? textHeight : 250;
            Draw(Preview, _dims, _textHeight, _active);
        }

        /// <summary>Bộ dim của module khác (nét trần…) — gõ số gọi <paramref name="commit"/>.</summary>
        public static void ShowExternal(IReadOnlyList<TempDim> dims, double textHeight, Action<int, double> commit)
        {
            Show(dims, textHeight);
            External = commit;
        }

        /// <summary>Panel tường / cửa ẩn: xóa bộ dim CỦA NÓ — bộ dim của module khác giữ nguyên.</summary>
        public static void ClearOwn()
        {
            if (External is null)
            {
                Clear();
            }
        }

        /// <summary>Module khác ẩn bộ dim của nó (bộ dim tường / cửa giữ nguyên).</summary>
        public static void ClearExternal()
        {
            if (External != null)
            {
                Clear();
            }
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
            External = null;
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
                        entity.ColorIndex = color; // Geometry.Draw vẽ theo màu của chính entity (ByLayer → màu layer — lỗi 29/10: dim xanh lơ)
                        draw.Geometry.Draw(entity);
                    }
                },
                dims,
                textHeight,
                active);

        /// <summary>
        /// Chiều cao chữ dim tạm theo cài đặt chữ + tỷ lệ TẦNG (B6c2): <paramref name="levelId"/> = tầng của tường / cửa đang sửa; null = tầng đang vẽ.
        /// </summary>
        public static double DefaultTextHeight(string? levelId = null)
        {
            try
            {
                TPArch.Core.Settings.ProjectSettings settings = WallsRuntime.Settings is LevelAwareSettings levels
                    ? levels.ForAnnotation(levelId)
                    : WallsRuntime.Settings.GetCurrent();
                double height = TPArch.Core.Settings.SettingsRules.TextHeight(settings);
                return height > 0 ? height : 250;
            }
            catch (System.Exception)
            {
                return 250;
            }
        }

        private static void Draw(Action<Entity, short> add, IEnumerable<TempDim> dims, double textHeight, int active)
        {
            int index = -1;
            foreach (TempDim dim in dims)
            {
                index++;
                Vector2 along = dim.To - dim.From;
                if (!(along.Length >= TPArch.Core.Geometry.Tolerance.Length)) // = ngưỡng của Normalized (1e-6 cũ lọt dim 1e-6..1e-4 → lỗi khi chọn tường có cửa sát mép, log 10/12); NaN cũng bỏ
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

                // MText căn giữa theo điểm đặt (không cần AdjustAlignment — DBText vẽ ngoài bản vẽ có lúc không căn được, số lệch sang phải: lỗi 29/10).
                Vector2 at = LabelPoint(dim, textHeight);
                var text = new MText();
                text.SetDatabaseDefaults(HostApplicationServices.WorkingDatabase); // kiểu chữ hiện hành (trước khi đặt cỡ / vị trí); màu đặt lại khi thêm vào hình tạm
                text.Contents = dim.Text;
                text.TextHeight = textHeight * 0.85;
                text.Rotation = angle;
                text.Attachment = AttachmentPoint.MiddleCenter;
                text.Location = at.ToPoint3d();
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
        public static Vector2 LabelPoint(TempDim dim, double textHeight) => dim.LabelPoint(textHeight);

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
