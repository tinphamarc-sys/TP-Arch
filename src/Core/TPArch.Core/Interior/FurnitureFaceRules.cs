using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;
using TPArch.Core.Walls;

namespace TPArch.Core.Interior
{
    /// <summary>
    /// Hình một mặt của món đúng như NHÌN THẤY trên bản vẽ (spec ui/draw-any-view.md mục 11): mặt đứng nhìn từ trong phòng nên trái ↔ phải ngược với khối mặt bằng; mặt bên lưng ở trái. Đáy món ở y = 0.
    /// Thuần — test <c>FurnitureFaceRulesTests</c>.
    /// </summary>
    public static class FurnitureFaceRules
    {
        public const string Prefix = "TPA_DO_";

        /// <summary>Món chưa biết cao, mẫu cũng không có hình mặt đứng (mm).</summary>
        public const double UnknownHeight = 750;

        /// <summary>Cao để vẽ mặt đứng / mặt bên: số của món → cao của mẫu → cao của hình trong mẫu → <see cref="UnknownHeight"/>.</summary>
        public static double HeightOf(double height, FurnitureModel? model) => height > 0 ? height : model is null ? UnknownHeight
            : model.Height > 0 ? model.Height : new[] { model.Front?.Height ?? 0, model.Side?.Height ?? 0, 0 }.Max() is double own && own > 0 ? own : UnknownHeight;

        /// <summary>Mặt kế tiếp khi xoay 90° quanh trục đứng (phím R) hoặc bấm đổi mặt (E).</summary>
        public static FurnitureView Turned(FurnitureView view) => view == FurnitureView.Front ? FurnitureView.Side : FurnitureView.Front;

        /// <summary>Hình của đồ dựng sẵn.</summary>
        public static FurnitureShape Shape(string? kind, FurnitureView view, double width, double depth, double height)
        {
            FurnitureShape shape = FurnitureFigures.Of(kind, view, width, depth, height);
            return view == FurnitureView.Front ? shape.Mirrored() : shape;
        }

        /// <summary>Hình của mẫu ba mặt; mặt chưa có → khung bao.</summary>
        public static List<DoorSampleShape> Figure(FurnitureModel model, FurnitureView view, double width, double depth, double height)
        {
            List<DoorSampleShape> shapes = FurnitureModelRules.Figure(model, view, width, depth, height);
            return view == FurnitureView.Front ? DoorSamples.MirrorAboutY(shapes) : shapes;
        }

        /// <summary>Nét của một mặt thành chuỗi điểm (hình tạm, ô hình). Đồ dựng sẵn: <paramref name="kind"/>; món khác: <paramref name="model"/>, chưa có hình → khung bao.</summary>
        public static List<(IReadOnlyList<Vector2> Points, bool Closed)> Strokes(string? kind, FurnitureModel? model, FurnitureView view, double width, double depth, double height)
        {
            if (!string.IsNullOrEmpty(kind))
            {
                return Shape(kind, view, width, depth, height).Strokes().ToList();
            }

            List<(IReadOnlyList<Vector2> Points, bool Closed)> strokes = FurnitureModelRules.Strokes(model ?? new FurnitureModel(), view, width, depth, height);
            return view != FurnitureView.Front ? strokes
                : strokes.Select(s => ((IReadOnlyList<Vector2>)s.Points.Select(p => new Vector2(-p.X, p.Y)).ToList(), s.Closed)).ToList();
        }

        /// <summary>
        /// Tên gốc block của một mặt: <c>TPA_DO_&lt;LOẠI&gt;_&lt;R&gt;x&lt;S&gt;x&lt;C&gt;_TRUOC | _BEN</c>; mẫu thư viện thêm dấu nội dung ở cuối — mẫu sửa hình thì ra block khác, đồ đã đặt giữ hình cũ.
        /// </summary>
        public static string BlockName(Furniture item, FurnitureView view, FurnitureModel? model)
        {
            if (item is null)
            {
                throw new ArgumentNullException(nameof(item));
            }

            string size = FurnitureRules.Mm(item.Width) + "x" + FurnitureRules.Mm(item.Depth) + "x" + FurnitureRules.Mm(HeightOf(item.Height, model));
            string stem = model is null ? item.Key.ToUpperInvariant() : FurnitureAdoption.FileBlock(item.Key).Substring(FurnitureAdoption.FilePrefix.Length);
            return Prefix + stem + "_" + size + (view == FurnitureView.Side ? "_BEN" : "_TRUOC") + (model is null ? string.Empty : "_" + FurnitureModelRules.Mark(model.Face(view), model.Fixed));
        }
    }
}
