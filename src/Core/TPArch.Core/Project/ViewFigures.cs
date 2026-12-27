using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Figures;
using TPArch.Core.Geometry;

namespace TPArch.Core.Project
{
    /// <summary>Số và chữ gõ thẳng trên hình của bảng nhỏ "Khung nhìn".</summary>
    public static class ViewFigureKeys
    {
        public const string Length = "length";
        public const string Width = "width";
        public const string Height = "height";
        public const string Start = "start";
        public const string End = "end";
        public const string Name = "name";
    }

    /// <summary>
    /// Hình của bảng nhỏ "Khung nhìn" (spec docs/specs/project/view-panel.md): đường cắt đúng hướng, đúng chỗ gãy, đúng phía nhìn như trên mặt bằng; vùng trích đúng tỷ lệ cạnh. Nhà chỉ là hình tượng
    /// trưng: bấm chọn đường cắt không đọc mô hình. Thuần, test <c>ViewFigureTests</c>.
    /// </summary>
    public static class ViewFigures
    {
        private const double LineAcross = 150; // chỗ cho đường cắt, đơn vị hình
        private const double LineUp = 60;
        private const double BoxAcross = 104;
        private const double BoxUp = 54;
        private const double House = 22; // nhà thò ra mỗi bên đường cắt
        private const double Wall = 4;
        private const double Arrow = 20;
        private const double Letter = 13; // đầu mũi tên → tâm chữ
        private const double Ring = 14; // vừa ba chữ ("TĐ1")
        private const double WideRing = 17; // bốn chữ trở lên ("TĐ10")

        private static readonly Vector2 Right = new Vector2(1, 0);
        private static readonly Vector2 Up = new Vector2(0, 1);

        /// <param name="path">Các đỉnh trên bản vẽ (≥ 2).</param>
        /// <param name="lookLeft">Nhìn về phía trái của chiều đầu → cuối.</param>
        /// <param name="elevation">Đường nhìn của mặt đứng: nhà đứng hẳn về phía nhìn, không có nét cắt đậm.</param>
        /// <param name="resizable">Đường cắt còn trên bản vẽ nên gõ được độ dài (đường gãy thì không: kéo tay nắm).</param>
        public static Figure Cut(IReadOnlyList<Vector2> path, bool lookLeft, bool elevation, string start, string end, bool resizable = true)
        {
            var shapes = new List<FigureShape>();
            if (path is null || path.Count < 2 || SectionPaths.Length(path) < 1)
            {
                return new Figure(shapes, new List<FigureNumber>());
            }

            double x0 = path.Min(p => p.X), x1 = path.Max(p => p.X), y0 = path.Min(p => p.Y), y1 = path.Max(p => p.Y);
            double fit = Math.Min(LineAcross / Math.Max(x1 - x0, 1), LineUp / Math.Max(y1 - y0, 1));
            var middle = new Vector2((x0 + x1) / 2, (y0 + y1) / 2);
            List<Vector2> line = path.Select(p => (p - middle) * fit).ToList();
            Vector2 first = line[0], last = line[line.Count - 1], u = SectionPaths.Direction(path), look = lookLeft ? u.PerpendicularLeft() : u.PerpendicularLeft() * -1;
            double length = SectionPaths.Length(path) * fit, low = line.Min(p => (p - first).Dot(look)), high = line.Max(p => (p - first).Dot(look));
            Vector2 At(double along, double across) => first + (u * along) + (look * across);

            double near = elevation ? high + 13 : low - House, far = elevation ? near + (House * 1.4) : high + House, inset = length * 0.14;
            shapes.Add(Outline(At(inset, near), At(length - inset, near), At(length - inset, far), At(inset, far)));
            shapes.Add(Outline(At(inset + Wall, near + Wall), At(length - inset - Wall, near + Wall), At(length - inset - Wall, far - Wall), At(inset + Wall, far - Wall)));
            shapes.Add(new FigureShape(FigureTone.Axis, false, line));
            if (!elevation)
            {
                double thick = Math.Min(16, length / 4);
                shapes.Add(new FigureShape(FigureTone.Main, false, new[] { first, first + (u * thick) }));
                shapes.Add(new FigureShape(FigureTone.Main, false, new[] { last - (u * thick), last }));
            }

            foreach (Vector2 at in new[] { first, last })
            {
                Vector2 tip = at + (look * Arrow);
                shapes.Add(new FigureShape(FigureTone.Main, false, new[] { at, tip }));
                shapes.Add(new FigureShape(FigureTone.Main, true, new[] { tip, tip - (look * 7) + (u * 3), tip - (look * 7) - (u * 3) }));
            }

            var numbers = new[]
            {
                new FigureNumber(ViewFigureKeys.Length, At(0, low), At(length, low), look * -1, elevation ? 18 : House + 13, SectionPaths.Length(path), "Dài đường cắt",
                    editable: resizable && !SectionPaths.IsStepped(path)),
            };
            return new Figure(shapes, numbers, new[]
            {
                new FigureLabel(ViewFigureKeys.Start, first + (look * (Arrow + Letter)), start, "Chữ ở đầu"),
                new FigureLabel(ViewFigureKeys.End, last + (look * (Arrow + Letter)), end, "Chữ ở cuối"),
            });
        }

        /// <param name="width">Rộng thật trên bản vẽ (mm).</param>
        public static Figure Callout(double width, double height, string name)
        {
            var shapes = new List<FigureShape>();
            if (!(width > 0) || !(height > 0))
            {
                return new Figure(shapes, new List<FigureNumber>());
            }

            double fit = Math.Min(BoxAcross / width, BoxUp / height), w = Math.Max(width * fit, 20) / 2, h = Math.Max(height * fit, 20) / 2;
            double x = -w * 0.3, y = -h * 0.2;
            shapes.Add(new FigureShape(FigureTone.Around, true, new[] // một góc tường của mặt bằng nằm trong vùng
            {
                new Vector2(x, h + 10), new Vector2(x, y), new Vector2(w + 18, y), new Vector2(w + 18, y + 5), new Vector2(x + 5, y + 5), new Vector2(x + 5, h + 10),
            }));
            shapes.Add(new FigureShape(FigureTone.Main, true, new[] { new Vector2(-w, -h), new Vector2(w, -h), new Vector2(w, h), new Vector2(-w, h) }));
            double radius = (name?.Length ?? 0) > 3 ? WideRing : Ring;
            Vector2 ring = DetailRules.LabelCenter(2 * w, 2 * h, radius);
            shapes.Add(new FigureShape(FigureTone.Main, true, Enumerable.Range(0, 32).Select(i => ring + (Angles.Direction(i * Math.PI / 16) * radius)).ToList()));
            return new Figure(shapes, new[]
            {
                new FigureNumber(ViewFigureKeys.Width, new Vector2(-w, -h), new Vector2(w, -h), Up * -1, 17, width, "Rộng"),
                new FigureNumber(ViewFigureKeys.Height, new Vector2(-w, -h), new Vector2(-w, h), Right * -1, 28, height, "Cao"),
            }, new[] { new FigureLabel(ViewFigureKeys.Name, ring, name, "Ký hiệu trích đoạn", ringed: true) });
        }

        private static FigureShape Outline(params Vector2[] corners) => new FigureShape(FigureTone.Around, false, corners.Concat(new[] { corners[0] }).ToList());
    }
}
