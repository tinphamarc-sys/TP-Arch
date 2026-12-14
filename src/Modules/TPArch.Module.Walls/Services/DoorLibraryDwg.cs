using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using TPArch.Cad.AutoCAD;
using TPArch.Core.Geometry;
using TPArch.Core.Persistence;
using TPArch.Core.Project;
using TPArch.Core.Walls;

namespace TPArch.Module.Walls.Services
{
    /// <summary>
    /// File .dwg của một mẫu trong thư viện TP_Doors (spec walls/door-folder-library.md): dữ liệu trong NOD XRecord <c>TPA_DOORLIB</c> (nguồn chuẩn) + hình trong Model và
    /// block <c>TPA_LIB_&lt;tên&gt;_MB/MD/MC</c> để mở bằng AutoCAD thường / INSERT tay. Ghi / đọc bằng database phụ — không mở tài liệu, không đụng bản vẽ đang mở.
    /// </summary>
    internal static class DoorLibraryDwg
    {
        private const double Gap = 600;

        /// <summary>Dữ liệu mẫu trong file; null = file không có dữ liệu TP-Arch. Lỗi đọc (file hỏng / đang khóa) → ném lỗi cho người gọi.</summary>
        public static DoorLibraryRecord? Read(string path)
        {
            try
            {
                return ReadCore(path);
            }
            catch (Autodesk.AutoCAD.Runtime.Exception ex)
            {
                throw new IOException($"{ex.ErrorStatus} — {Path.GetFileName(path)}", ex); // người gọi (kho / bảng) chỉ cần bắt lỗi file
            }
        }

        private static DoorLibraryRecord? ReadCore(string path)
        {
            using (var db = new Database(false, true))
            {
                db.ReadDwgFile(path, FileOpenMode.OpenForReadAndAllShare, true, string.Empty);
                db.CloseInput(true);
                using (Transaction tr = db.TransactionManager.StartOpenCloseTransaction())
                {
                    DataEnvelope? envelope = EnvelopeStore.ReadNamed(tr, db, DoorLibraryRecordStorage.Key);
                    tr.Commit();
                    return envelope is null ? null : DoorLibraryRecordStorage.Serializer.Unwrap(envelope);
                }
            }
        }

        /// <summary>
        /// Ghi mẫu ra <paramref name="path"/> (tạo thư mục nếu thiếu). Ghi file tạm ngoài thư mục thư viện rồi chép đè — Google Drive không đồng bộ file dở dang.
        /// File đang mở trong AutoCAD (khóa) → ném <see cref="IOException"/>.
        /// </summary>
        public static void Write(string path, DoorLibraryRecord entry)
        {
            if (entry is null)
            {
                throw new ArgumentNullException(nameof(entry));
            }

            string temp = Path.Combine(Path.GetTempPath(), "tpa-doorlib-" + Guid.NewGuid().ToString("N") + ".dwg");
            try
            {
                try
                {
                    WriteTemp(temp, entry, Path.GetFileNameWithoutExtension(path));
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

        private static void WriteTemp(string temp, DoorLibraryRecord entry, string title)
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
                        Draw(tr, db, entry, title);
                        EnvelopeStore.WriteNamed(tr, db, DoorLibraryRecordStorage.Key, DoorLibraryRecordStorage.Serializer.Wrap(entry));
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
        private static void Draw(Transaction tr, Database db, DoorLibraryRecord entry, string title)
        {
            var table = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForWrite);
            var model = (BlockTableRecord)tr.GetObject(table[BlockTableRecord.ModelSpace], OpenMode.ForWrite);
            IEnumerable<string> views = entry.IsSet ? DoorViewKind.All : new[] { entry.Kind };
            double x = 0;
            double top = 0;
            double text = 0;
            var placed = new List<(Vector2 At, string View, (Vector2 Min, Vector2 Max) Box)>();
            foreach (string view in views)
            {
                DoorSample? sample = entry.SampleOf(view);
                if (sample is null || sample.Shapes.Count == 0)
                {
                    continue;
                }

                (Vector2 min, Vector2 max) = Bounds(sample);
                string name = "TPA_LIB_" + Clip(GroupBlockNames.Clean(title)) + "_" + DoorViewKind.Suffix(view);
                ObjectId blockId = Block(tr, table, name, sample);
                var at = new Vector2(x - min.X, 0);
                var reference = new BlockReference(at.ToPoint3d(), blockId);
                tr.AppendTo(model, reference);
                placed.Add((at, view, (min, max)));
                x += (max.X - min.X) + Gap;
                top = Math.Max(top, max.Y);
                text = Math.Max(text, Math.Max(max.X - min.X, max.Y - min.Y));
            }

            double height = Math.Max(40, Math.Round(text * 0.05 / 10) * 10);
            foreach ((Vector2 at, string view, (Vector2 Min, Vector2 Max) box) in placed)
            {
                var center = new Vector2(at.X + ((box.Min.X + box.Max.X) / 2), box.Min.Y - (height * 2));
                Label(tr, db, model, DoorLibrarySection.Label(view).ToUpperInvariant(), center, height);
            }

            if (placed.Count > 0)
            {
                Label(tr, db, model, title, new Vector2(Math.Max(0, x - Gap) / 2, top + (height * 2.5)), height * 1.4);
            }
        }

        private static ObjectId Block(Transaction tr, BlockTable table, string name, DoorSample sample)
        {
            var record = new BlockTableRecord { Name = name, Origin = Point3d.Origin };
            table.Add(record);
            tr.AddNewlyCreatedDBObject(record, true);
            Database db = table.Database;
            foreach (DoorSampleShape shape in sample.Shapes.Where(s => s.IsHatch))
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

            foreach (DoorSampleShape shape in sample.Shapes.Where(s => !s.IsHatch))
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
                    tr.AppendTo(record, polyline);
                    if (shape.Hidden)
                    {
                        polyline.ColorIndex = 8; // nét khuất: màu xám (file thư viện không có layer ⚙)
                    }
                }
            }

            return record.ObjectId;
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

        private static (Vector2 Min, Vector2 Max) Bounds(DoorSample sample)
        {
            List<Vector2> points = sample.Shapes.Where(s => !s.IsText)
                .SelectMany(s => s.Points().SelectMany(l => DoorSamples.Flatten(l, s.Closed))).ToList();
            if (points.Count == 0)
            {
                return (Vector2.Zero, new Vector2(Math.Max(1, sample.Width), Math.Max(1, sample.Height)));
            }

            return (new Vector2(points.Min(p => p.X), points.Min(p => p.Y)), new Vector2(points.Max(p => p.X), points.Max(p => p.Y)));
        }

        private static string Clip(string name)
        {
            string clean = name.Length == 0 ? "MAU" : name;
            return clean.Length > 60 ? clean.Substring(0, 60) : clean;
        }
    }
}
