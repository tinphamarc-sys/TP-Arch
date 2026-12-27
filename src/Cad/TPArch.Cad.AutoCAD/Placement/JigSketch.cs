using System;
using System.Globalization;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.GraphicsInterface;
using TPArch.Core.Geometry;

namespace TPArch.Cad.AutoCAD.Placement
{
    /// <summary>
    /// Nơi vẽ hình tạm khi rê (cửa, đồ nội thất): khung jig (<see cref="WorldJigSketch"/>) hoặc hình đứng yên khi ô gõ số đang mở (<see cref="FrozenJigSketch"/>) — cùng một đoạn vẽ
    /// chạy cho cả hai. Chuyển từ jig cửa 23/12 để dùng chung.
    /// </summary>
    public interface IJigSketch
    {
        void Color(short color);

        void Line(Point3d a, Point3d b);

        void Polyline(Point3dCollection points);

        void Arc(Point3d center, double radius, double startAngle, double sweep);

        void Text(Point3d position, Vector3d direction, double height, string text);

        /// <summary>Bản chèn tạm (chưa vào bản vẽ) — nơi vẽ giữ và tự giải phóng.</summary>
        void Block(BlockReference reference);
    }

    /// <summary>Bản chèn tạm của jig: vẽ lại liên tục thì giữ MỘT bản, thay ở lần vẽ sau.</summary>
    public sealed class JigBlock : IDisposable
    {
        public BlockReference? Current { get; private set; }

        public void Swap(BlockReference reference)
        {
            Current?.Dispose();
            Current = reference;
        }

        public void Dispose()
        {
            Current?.Dispose();
            Current = null;
        }
    }

    public sealed class WorldJigSketch : IJigSketch
    {
        private readonly WorldDraw _draw;
        private readonly JigBlock _block;

        public WorldJigSketch(WorldDraw draw, JigBlock block)
        {
            _draw = draw ?? throw new ArgumentNullException(nameof(draw));
            _block = block ?? throw new ArgumentNullException(nameof(block));
        }

        public void Color(short color) => _draw.SubEntityTraits.Color = color;

        public void Line(Point3d a, Point3d b) => _draw.Geometry.WorldLine(a, b);

        public void Polyline(Point3dCollection points) => _draw.Geometry.Polyline(points, Vector3d.ZAxis, IntPtr.Zero);

        public void Arc(Point3d center, double radius, double startAngle, double sweep) =>
            _draw.Geometry.CircularArc(
                center, radius, Vector3d.ZAxis, new Vector3d(Math.Cos(startAngle), Math.Sin(startAngle), 0), sweep, ArcType.ArcSimple);

        public void Text(Point3d position, Vector3d direction, double height, string text) =>
            _draw.Geometry.Text(position, Vector3d.ZAxis, direction, height, 1.0, 0.0, text);

        public void Block(BlockReference reference)
        {
            _block.Swap(reference);
            _draw.Geometry.Draw(reference);
        }
    }

    /// <summary>Hình đứng yên bằng entity tạm (không vào bản vẽ, không vào UNDO) — <see cref="TransientPreview"/> giữ và tự xóa.</summary>
    public sealed class FrozenJigSketch : IJigSketch
    {
        private readonly TransientPreview _preview;
        private short _color;

        public FrozenJigSketch(TransientPreview preview, short color)
        {
            _preview = preview ?? throw new ArgumentNullException(nameof(preview));
            _color = color;
        }

        public void Color(short color) => _color = color;

        public void Line(Point3d a, Point3d b) => _preview.Add(new Line(a, b), _color);

        public void Polyline(Point3dCollection points)
        {
            var polyline = new Autodesk.AutoCAD.DatabaseServices.Polyline();
            for (int i = 0; i < points.Count; i++)
            {
                polyline.AddVertexAt(i, new Point2d(points[i].X, points[i].Y), 0, 0, 0);
            }

            _preview.Add(polyline, _color);
        }

        public void Arc(Point3d center, double radius, double startAngle, double sweep) =>
            _preview.Add(new Arc(center, Vector3d.ZAxis, radius, startAngle, startAngle + sweep), _color);

        public void Text(Point3d position, Vector3d direction, double height, string text) =>
            _preview.Add(
                new DBText { Position = position, Height = height, Rotation = Math.Atan2(direction.Y, direction.X), TextString = text },
                _color);

        public void Block(BlockReference reference) => _preview.Add(reference, _color);
    }

    /// <summary>Dim tạm khi rê: đường kích thước, gióng ngắn về phía hình, gạch chéo 45° và số (không lộn ngược).</summary>
    public static class JigDims
    {
        /// <param name="u">Hướng đường kích thước (đơn vị).</param>
        /// <param name="n">Hướng ra xa hình (đơn vị).</param>
        /// <param name="equal">Hai bên bằng nhau → thêm "EQ".</param>
        /// <param name="at">Tâm số trên đường kích thước (null = giữa) — né số của dim khác.</param>
        public static void Draw(IJigSketch g, Vector2 a, Vector2 b, double length, Vector2 u, Vector2 n, double textHeight, bool equal, Vector2? at = null)
        {
            if (g is null)
            {
                throw new ArgumentNullException(nameof(g));
            }

            if (length < 1)
            {
                return;
            }

            g.Line(a.ToPoint3d(), b.ToPoint3d());
            double tick = textHeight * 0.35;
            foreach (Vector2 p in new[] { a, b })
            {
                g.Line((p - (n * textHeight * 1.2)).ToPoint3d(), (p + (n * tick)).ToPoint3d());
                g.Line((p - ((u + n) * tick)).ToPoint3d(), (p + ((u + n) * tick)).ToPoint3d());
            }

            // Chữ: đọc được từ dưới lên / từ phải sang (không lộn ngược).
            string text = (equal ? "EQ " : string.Empty) + length.ToString("0", CultureInfo.InvariantCulture);
            Vector2 direction = u.X < -1e-9 || (Math.Abs(u.X) <= 1e-9 && u.Y < 0) ? u * -1 : u;
            var up = new Vector2(-direction.Y, direction.X);
            double textWidth = text.Length * textHeight * 0.8;
            Vector2 middle = at ?? ((a + b) * 0.5);
            Vector2 position = middle - (direction * (textWidth / 2)) + (up * (textHeight * 0.3)) * (up.Dot(n) >= 0 ? 1 : -3.3);
            g.Text(position.ToPoint3d(), new Vector3d(direction.X, direction.Y, 0), textHeight, text);
        }
    }
}
