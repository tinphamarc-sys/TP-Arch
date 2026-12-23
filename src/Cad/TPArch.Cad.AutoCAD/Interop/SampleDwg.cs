using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using TPArch.Core.Geometry;
using TPArch.Core.Persistence;
using TPArch.Core.Walls;

namespace TPArch.Cad.AutoCAD.Interop
{
    /// <summary>Một hình trong file mẫu: tên block, chữ ghi dưới hình, nét.</summary>
    public sealed class SampleFigure
    {
        public SampleFigure(string block, string label, IReadOnlyList<DoorSampleShape> shapes, double width, double height)
        {
            Block = block;
            Label = label;
            Shapes = shapes;
            Width = width;
            Height = height;
        }

        public string Block { get; }

        public string Label { get; }

        public IReadOnlyList<DoorSampleShape> Shapes { get; }

        /// <summary>Cỡ dùng khi không đo được từ nét (hình chỉ có chữ).</summary>
        public double Width { get; }

        public double Height { get; }
    }

    /// <summary>
    /// File .dwg của một mẫu trong thư viện (cửa, đồ nội thất): dữ liệu trong NOD (nguồn chuẩn) + các hình trong Model để mở bằng AutoCAD thường / INSERT tay. Ghi / đọc bằng database phụ — không
    /// mở tài liệu, không đụng bản vẽ đang mở.
    /// </summary>
    public static class SampleDwg
    {
        private const double Gap = 600;

        /// <summary>Đọc file bằng database phụ. File hỏng / đang khóa → <see cref="IOException"/> (người gọi chỉ cần bắt lỗi file).</summary>
        public static T Read<T>(string path, Func<Transaction, Database, T> read)
        {
            if (read is null)
            {
                throw new ArgumentNullException(nameof(read));
            }

            try
            {
                using (var db = new Database(false, true))
                {
                    db.ReadDwgFile(path, FileOpenMode.OpenForReadAndAllShare, true, string.Empty);
                    db.CloseInput(true);
                    using (Transaction tr = db.TransactionManager.StartOpenCloseTransaction())
                    {
                        T result = read(tr, db);
                        tr.Commit();
                        return result;
                    }
                }
            }
            catch (Autodesk.AutoCAD.Runtime.Exception ex)
            {
                throw new IOException($"{ex.ErrorStatus} — {Path.GetFileName(path)}", ex);
            }
        }

        /// <summary>
        /// Ghi mẫu ra <paramref name="path"/> (tạo thư mục nếu thiếu). Ghi file tạm ngoài thư mục thư viện rồi chép đè — Google Drive không đồng bộ file dở dang.
        /// File đang mở trong AutoCAD (khóa) → <see cref="IOException"/>.
        /// </summary>
        public static void Write(string path, string key, DataEnvelope envelope, IReadOnlyList<SampleFigure> figures, string title)
        {
            string temp = Path.Combine(Path.GetTempPath(), "tpa-lib-" + Guid.NewGuid().ToString("N") + ".dwg");
            try
            {
                try
                {
                    WriteTemp(temp, key, envelope, figures, title);
                }
                catch (Autodesk.AutoCAD.Runtime.Exception ex)
                {
                    throw new IOException($"{ex.ErrorStatus} — {Path.GetFileName(path)}", ex);
                }

                string? folder = Path.GetDirectoryName(path);
                if (!string.IsNullOrEmpty(folder))
                {
                    Directory.CreateDirectory(folder);
                }

                File.Copy(temp, path, true);
            }
            finally
            {
                try
                {
                    File.Delete(temp);
                }
                catch (IOException)
                {
                    // file tạm còn khóa — hệ thống tự dọn
                }
                catch (UnauthorizedAccessException)
                {
                    // như trên
                }
            }
        }

        /// <summary>
        /// Vẽ nét mẫu vào một định nghĩa block: vùng tô trước (nằm dưới), rồi nét, chữ. <paramref name="byBlock"/> = nét trên layer 0, màu / kiểu nét theo bản chèn (đồ đặt trên bản vẽ); false = file thư viện.
        /// </summary>
        public static void AddShapes(Transaction tr, Database db, BlockTableRecord record, IEnumerable<DoorSampleShape> shapes, bool byBlock = false)
        {
            List<DoorSampleShape> all = (shapes ?? Enumerable.Empty<DoorSampleShape>()).ToList();
            foreach (DoorSampleShape shape in all.Where(s => s.IsHatch))
            {
                List<IReadOnlyList<Vector2>> loops = shape.Points().Select(l => (IReadOnlyList<Vector2>)DoorSamples.Flatten(l, true)).Where(l => l.Count >= 3).ToList();
                if (loops.Count == 0 || string.IsNullOrWhiteSpace(shape.Pattern))
                {
                    continue;
                }

                try
                {
                    Hatch hatch = tr.AppendHatch(record, loops, shape.Pattern, shape.Scale > 0 ? shape.Scale : 1, db.LayerZero, shape.Angle);
                    hatch.ColorIndex = 8;
                }
                catch (Autodesk.AutoCAD.Runtime.Exception)
                {
                    // mẫu hatch không có trên máy — chỉ nét (dữ liệu vẫn giữ tên mẫu)
                }
            }

            foreach (DoorSampleShape shape in all.Where(s => !s.IsHatch))
            {
                if (shape.IsText)
                {
                    List<BulgePoint>? at = shape.Points().FirstOrDefault();
                    if (at != null && at.Count > 0 && shape.TextHeight > 0)
                    {
                        Label(tr, db, record, shape.Text, at[0].Point, shape.TextHeight, shape.Angle);
                    }

                    continue;
                }

                foreach (List<BulgePoint> loop in shape.Points().Where(l => l.Count >= 2))
                {
                    var polyline = new Polyline();
                    for (int i = 0; i < loop.Count; i++)
                    {
                        polyline.AddVertexAt(i, new Point2d(loop[i].Point.X, loop[i].Point.Y), loop[i].Bulge, 0, 0);
                    }

                    polyline.Closed = shape.Closed;
                    if (byBlock)
                    {
                        polyline.SetDatabaseDefaults(db);
                        polyline.Layer = "0";
                    }

                    tr.AppendTo(record, polyline);
                    if (byBlock)
                    {
                        polyline.ColorIndex = 0;
                        polyline.Linetype = "ByBlock";
                        polyline.LineWeight = LineWeight.ByBlock;
                    }

                    if (shape.Hidden)
                    {
                        polyline.ColorIndex = 8; // nét khuất: màu xám
                    }
                }
            }
        }

        private static void WriteTemp(string temp, string key, DataEnvelope envelope, IReadOnlyList<SampleFigure> figures, string title)
        {
            using (var db = new Database(true, true))
            {
                Database previous = HostApplicationServices.WorkingDatabase;
                HostApplicationServices.WorkingDatabase = db; // hatch / chữ của database phụ lấy mặc định từ database đang làm việc
                try
                {
                    db.Measurement = MeasurementValue.Metric;
                    db.Insunits = UnitsValue.Millimeters;
                    using (Transaction tr = db.TransactionManager.StartTransaction())
                    {
                        Draw(tr, db, figures, title);
                        EnvelopeStore.WriteNamed(tr, db, key, envelope);
                        tr.Commit();
                    }
                }
                finally
                {
                    HostApplicationServices.WorkingDatabase = previous;
                }

                db.SaveAs(temp, DwgVersion.AC1027); // định dạng 2013: đối tác AutoCAD cũ vẫn mở được
            }
        }

        /// <summary>Hình trong Model: mỗi mặt một block chèn tại chỗ, xếp ngang, tên phần dưới mỗi hình + tên mẫu phía trên.</summary>
        private static void Draw(Transaction tr, Database db, IReadOnlyList<SampleFigure> figures, string title)
        {
            var table = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForWrite);
            var model = (BlockTableRecord)tr.GetObject(table[BlockTableRecord.ModelSpace], OpenMode.ForWrite);
            double x = 0, top = 0, text = 0;
            var placed = new List<(Vector2 At, string Label, (Vector2 Min, Vector2 Max) Box)>();
            foreach (SampleFigure figure in figures)
            {
                (Vector2 min, Vector2 max) = Bounds(figure);
                var record = new BlockTableRecord { Name = figure.Block, Origin = Point3d.Origin };
                table.Add(record);
                tr.AddNewlyCreatedDBObject(record, true);
                AddShapes(tr, db, record, figure.Shapes);
                var at = new Vector2(x - min.X, 0);
                tr.AppendTo(model, new BlockReference(at.ToPoint3d(), record.ObjectId));
                placed.Add((at, figure.Label, (min, max)));
                x += (max.X - min.X) + Gap;
                top = Math.Max(top, max.Y);
                text = Math.Max(text, Math.Max(max.X - min.X, max.Y - min.Y));
            }

            double height = Math.Max(40, Math.Round(text * 0.05 / 10) * 10);
            foreach ((Vector2 at, string label, (Vector2 Min, Vector2 Max) box) in placed)
            {
                Label(tr, db, model, label, new Vector2(at.X + ((box.Min.X + box.Max.X) / 2), box.Min.Y - (height * 2)), height);
            }

            if (placed.Count > 0)
            {
                Label(tr, db, model, title, new Vector2(Math.Max(0, x - Gap) / 2, top + (height * 2.5)), height * 1.4);
            }
        }

        private static void Label(Transaction tr, Database db, BlockTableRecord owner, string value, Vector2 center, double height, double angle = 0)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                return;
            }

            if (value.IndexOf('\n') >= 0)
            {
                var paragraph = new MText
                {
                    Contents = value.Replace("\r", string.Empty).Replace("\n", "\\P"),
                    TextHeight = height,
                    Attachment = AttachmentPoint.MiddleCenter,
                    Location = center.ToPoint3d(),
                    Rotation = angle,
                };
                tr.AppendTo(owner, paragraph);
                return;
            }

            var text = new DBText
            {
                TextString = value,
                Height = height,
                Rotation = angle,
                HorizontalMode = TextHorizontalMode.TextCenter,
                VerticalMode = TextVerticalMode.TextVerticalMid,
            };
            tr.AppendTo(owner, text);
            text.AlignmentPoint = center.ToPoint3d();
            text.AdjustAlignment(db);
        }

        private static (Vector2 Min, Vector2 Max) Bounds(SampleFigure figure)
        {
            List<Vector2> points = figure.Shapes.Where(s => !s.IsText).SelectMany(s => s.Points().SelectMany(l => DoorSamples.Flatten(l, s.Closed))).ToList();
            return points.Count == 0
                ? (Vector2.Zero, new Vector2(Math.Max(1, figure.Width), Math.Max(1, figure.Height)))
                : (new Vector2(points.Min(p => p.X), points.Min(p => p.Y)), new Vector2(points.Max(p => p.X), points.Max(p => p.Y)));
        }
    }
}
