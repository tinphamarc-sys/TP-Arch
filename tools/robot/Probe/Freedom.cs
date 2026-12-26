using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.Colors;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

namespace TPArch.Robot.Probe
{
    /// <summary>
    /// Chụp những gì người dùng THẤY trên bản vẽ (mỗi nét một dòng, block bung tới nét cuối) rồi so các lần chụp: lệnh của người dùng đổi gì, sau đó tool có trả về / vẽ lại khác đi không
    /// (AGENTS mục 37, bước <c>tudo</c> của kịch bản). Block vẽ lại dưới tên / handle khác mà hình y hệt thì coi là như nhau. Chỉ đọc.
    /// </summary>
    internal static class Freedom
    {
        private const int MaxDepth = 8;
        private const int MaxShown = 4;

        /// <summary>Sai số so hai nét: khung bao, chiều dài (mm).</summary>
        private const double Close = 0.6;

        private static readonly Regex Computed = new Regex(@"^\d[\d.,]* m²$");

        private sealed class Mark
        {
            public Mark(string key, double[] size)
            {
                Key = key;
                Size = size;
            }

            /// <summary>Loại, layer, màu, chữ… — phải giống hệt.</summary>
            public string Key { get; }

            /// <summary>Khung bao, rồi chiều dài / số đo — so có sai số.</summary>
            public double[] Size { get; }

            public bool Near(Mark other) => Size.Length == other.Size.Length && Size.Zip(other.Size, (a, b) => Math.Abs(a - b) <= Close + Math.Abs(a) * 1e-6).All(same => same);

            public override string ToString() => Key.Replace("|", " ").Trim() + " [" + string.Join(",", Size.Take(4).Select(v => Math.Round(v).ToString(CultureInfo.InvariantCulture))) + "]";
        }

        private static readonly Dictionary<string, List<Mark>> Shots = new Dictionary<string, List<Mark>>();
        private static readonly HashSet<Document> Watched = new HashSet<Document>();
        private static bool _listening;
        private static string? _armed;
        private static bool _ended;

        public static string Answer(Document doc, string verb, string rest)
        {
            string[] w = rest.Split(' ');
            switch (verb)
            {
                case "fshot": // fshot TEN: chụp ngay
                    return (Shots[w[0]] = Take(doc)).Count.ToString(CultureInfo.InvariantCulture);
                case "farm": // farm TEN: chụp ngay khi lệnh kế tiếp của người dùng xong, TRƯỚC khi lệnh theo sau của tool chạy
                    Arm(doc, w[0]);
                    return "ok";
                case "ftaken":
                    return Shots.ContainsKey(w[0]) ? "1" : "0";
                case "fdiff": // fdiff A B: B khác A thế nào (rỗng = như nhau)
                    return Difference(Shots[w[0]], Shots[w[1]]);
                case "fjudge": // fjudge TRUOC SAU CUOI
                    return Judge(Shots[w[0]], Shots[w[1]], Shots[w[2]]);
                case "fkinds":
                    return Kinds(doc);
                case "fbox": // khung bao mọi thứ đang thấy
                    List<double[]> boxes = Take(doc).Where(m => m.Size.Length >= 4).Select(m => m.Size).ToList();
                    return boxes.Count == 0 ? string.Empty : string.Join(",", new[] { boxes.Min(b => b[0]), boxes.Min(b => b[1]), boxes.Max(b => b[2]), boxes.Max(b => b[3]) }
                        .Select(v => Math.Round(v, 1).ToString(CultureInfo.InvariantCulture)));
                default:
                    return "!không hiểu: " + verb;
            }
        }

        private static void Arm(Document doc, string name)
        {
            if (Watched.Add(doc))
            {
                doc.CommandEnded += (s, e) => _ended |= _armed != null && !Own(e.GlobalCommandName);
                doc.CommandCancelled += (s, e) => _ended |= _armed != null && !Own(e.GlobalCommandName);
            }

            if (!_listening)
            {
                _listening = true;
                AcApp.Idle += OnIdle;
            }

            Shots.Remove(name);
            _armed = name;
            _ended = false;
        }

        private static bool Own(string? command) => command?.StartsWith("TPA_", StringComparison.OrdinalIgnoreCase) == true;

        /// <summary>Lúc rảnh đầu tiên sau lệnh: AutoCAD đã cập nhật xong hatch liên kết; lệnh theo sau của tool mới xếp hàng, chưa chạy.</summary>
        private static void OnIdle(object? sender, EventArgs e)
        {
            Document? doc = AcApp.DocumentManager.MdiActiveDocument;
            if (_armed is null || !_ended || doc is null || !string.IsNullOrEmpty(doc.CommandInProgress))
            {
                return;
            }

            string name = _armed;
            _armed = null;
            _ended = false;
            Shots[name] = Take(doc);
        }

        private static List<Mark> Take(Document doc)
        {
            var marks = new List<Mark>();
            using (Transaction tr = doc.TransactionManager.StartOpenCloseTransaction())
            {
                foreach (ObjectId id in (BlockTableRecord)tr.GetObject(doc.Database.CurrentSpaceId, OpenMode.ForRead))
                {
                    if (tr.GetObject(id, OpenMode.ForRead) is Entity entity)
                    {
                        Add(tr, entity, Matrix3d.Identity, entity.Layer, string.Empty, 0, marks);
                    }
                }

                tr.Commit();
            }

            return marks;
        }

        private static void Add(Transaction tr, Entity entity, Matrix3d place, string layerAbove, string colorAbove, int depth, List<Mark> marks)
        {
            if (!entity.Visible || depth > MaxDepth)
            {
                return;
            }

            string layer = depth > 0 && entity.Layer == "0" ? layerAbove : entity.Layer;
            string color = entity.Color.ColorMethod == ColorMethod.ByBlock ? colorAbove : entity.Color.ColorMethod == ColorMethod.ByLayer ? string.Empty : "màu " + entity.Color;
            string look = layer + "|" + color + "|" + (entity.Linetype == "ByLayer" || entity.Linetype == "ByBlock" ? string.Empty : entity.Linetype);
            if (entity is BlockReference block)
            {
                marks.Add(new Mark("Khối|" + look, Array.Empty<double>())); // màu / layer đặt cho cả khối
                foreach (ObjectId id in (BlockTableRecord)tr.GetObject(block.BlockTableRecord, OpenMode.ForRead))
                {
                    if (tr.GetObject(id, OpenMode.ForRead) is Entity inner && !(inner is AttributeDefinition { Constant: false }))
                    {
                        Add(tr, inner, place * block.BlockTransform, layer, color, depth + 1, marks);
                    }
                }

                foreach (ObjectId id in block.AttributeCollection)
                {
                    if (!id.IsErased && tr.GetObject(id, OpenMode.ForRead) is AttributeReference { Invisible: false } text)
                    {
                        Add(tr, text, place, layer, color, depth + 1, marks);
                    }
                }

                return;
            }

            string words = entity switch
            {
                DBText text => text.TextString,
                MText text => text.Contents,
                Dimension dim => dim.DimensionText,
                Hatch hatch => hatch.PatternName,
                _ => string.Empty,
            };
            if (entity is DBText or MText && string.IsNullOrWhiteSpace(words))
            {
                return; // ô chữ trống: không ai thấy
            }

            double[] size = Measure(entity, place);
            if (entity is AttributeReference && Computed.IsMatch(words) && size.Length >= 4)
            {
                // Số do tool tính (diện tích phòng): kéo tường thì phải đổi theo — chỉ so chỗ đặt chữ. Số đúng hay sai: kịch bản riêng (tu-do-dien-tich).
                words = "… m²";
                double x = (size[0] + size[2]) / 2, y = (size[1] + size[3]) / 2;
                size = new[] { x, y, x, y };
            }

            marks.Add(new Mark(entity.GetType().Name + "|" + look + "|" + words, size));
        }

        private static double[] Measure(Entity entity, Matrix3d place)
        {
            Entity? copy = null;
            try
            {
                Entity seen = entity;
                if (entity is DBText word && Mirrors(place))
                {
                    seen = copy = Upright(word, place);
                }
                else if (!place.IsEqualTo(Matrix3d.Identity))
                {
                    try
                    {
                        seen = copy = entity.GetTransformedCopy(place);
                    }
                    catch (System.Exception)
                    {
                        if (entity is Curve curve && !(curve is Ray || curve is Xline))
                        {
                            return Along(curve, place); // hai chiều phóng khác nhau: AutoCAD không cho biến đổi polyline, cung — tự đo theo điểm
                        }

                        Extents3d flat = entity.GeometricExtents;
                        flat.TransformBy(place);
                        return Corners(flat);
                    }
                }

                double[] box = Corners(seen.GeometricExtents);
                double? length = seen switch
                {
                    Ray or Xline => null,
                    Curve curve => curve.GetDistanceAtParameter(curve.EndParam) - curve.GetDistanceAtParameter(curve.StartParam),
                    Dimension dim => dim.Measurement,
                    _ => null,
                };
                return length is double more ? box.Concat(new[] { more }).ToArray() : box;
            }
            catch (System.Exception)
            {
                return Array.Empty<double>(); // không có khung
            }
            finally
            {
                copy?.Dispose();
            }
        }

        /// <summary>Khung bao + chiều dài của nét sau phép <paramref name="place"/>, lấy điểm dọc nét (mỗi đoạn polyline chia 32).</summary>
        private static double[] Along(Curve curve, Matrix3d place)
        {
            double from = curve.StartParam, to = curve.EndParam;
            int steps = 32 * Math.Max(1, (int)Math.Ceiling(to - from));
            var points = Enumerable.Range(0, steps + 1).Select(i => curve.GetPointAtParameter(i == steps ? to : from + ((to - from) * i / steps)).TransformBy(place)).ToList();
            double length = points.Zip(points.Skip(1), (a, b) => a.DistanceTo(b)).Sum();
            return new[] { points.Min(p => p.X), points.Min(p => p.Y), points.Max(p => p.X), points.Max(p => p.Y), length };
        }

        private static bool Mirrors(Matrix3d place) => place.CoordinateSystem3d.Xaxis.CrossProduct(place.CoordinateSystem3d.Yaxis).Z < 0;

        /// <summary>
        /// Chữ trong khối bị lật hiện ngược gương; tool viết lại cho đọc được (như MIRRTEXT 0) là đúng ý người dùng → đo như chữ xuôi nằm đúng chỗ đó: cùng điểm căn, cùng cỡ, góc quy về nửa vòng
        /// thuận.
        /// </summary>
        private static Entity Upright(DBText word, Matrix3d place)
        {
            Vector3d x = place.CoordinateSystem3d.Xaxis;
            Point3d at = word.HorizontalMode == TextHorizontalMode.TextLeft && word.VerticalMode == TextVerticalMode.TextBase ? word.Position : word.AlignmentPoint;
            double rotation = Math.Atan2(x.Y, x.X) - word.Rotation;
            rotation -= Math.Round(rotation / Math.PI) * Math.PI;
            return word.GetTransformedCopy(Matrix3d.Displacement(at.TransformBy(place) - at) * Matrix3d.Rotation(rotation - word.Rotation, Vector3d.ZAxis, at) * Matrix3d.Scaling(x.Length, at));
        }

        private static double[] Corners(Extents3d e) => new[] { e.MinPoint.X, e.MinPoint.Y, e.MaxPoint.X, e.MaxPoint.Y };

        /// <summary>Nét của <paramref name="from"/> không có trong <paramref name="take"/> (mỗi nét chỉ trừ một lần).</summary>
        private static List<Mark> Minus(IEnumerable<Mark> from, IEnumerable<Mark> take)
        {
            Dictionary<string, List<Mark>> pool = take.GroupBy(m => m.Key).ToDictionary(g => g.Key, g => g.ToList());
            var left = new List<Mark>();
            foreach (Mark mark in from)
            {
                int at = pool.TryGetValue(mark.Key, out List<Mark>? same) ? same.FindIndex(mark.Near) : -1;
                if (at >= 0)
                {
                    same!.RemoveAt(at);
                }
                else
                {
                    left.Add(mark);
                }
            }

            return left;
        }

        private static string Difference(List<Mark> a, List<Mark> b)
        {
            List<Mark> missing = Minus(a, b), extra = Minus(b, a);
            return missing.Count + extra.Count == 0 ? string.Empty : "thiếu " + Some(missing) + "; thừa " + Some(extra);
        }

        /// <summary>
        /// Dòng đầu: số nét lệnh của người dùng thêm / bỏ ; số nét người dùng làm mà cuối cùng không còn ; số nét người dùng bỏ mà tool đưa lại ; số nét tool thêm / bỏ sau lệnh. Các dòng sau: vài nét
        /// của từng nhóm.
        /// </summary>
        private static string Judge(List<Mark> before, List<Mark> after, List<Mark> last)
        {
            List<Mark> made = Minus(after, before), removed = Minus(before, after);
            List<Mark> added = Minus(last, after), dropped = Minus(after, last);
            List<Mark> lost = Minus(made, last);
            var still = new HashSet<Mark>(Minus(removed, added));
            List<Mark> back = removed.Where(m => !still.Contains(m)).ToList();
            var text = new StringBuilder();
            text.AppendLine(string.Join(";", new[] { made.Count, removed.Count, lost.Count, back.Count, added.Count, dropped.Count }.Select(n => n.ToString(CultureInfo.InvariantCulture))));
            text.AppendLine("mất " + Some(lost));
            text.AppendLine("trả lại " + Some(back));
            text.AppendLine("tool thêm " + Some(added));
            text.AppendLine("tool bỏ " + Some(dropped));
            return text.ToString();
        }

        private static string Some(List<Mark> marks) => marks.Count + (marks.Count == 0 ? string.Empty
            : " (" + string.Join(" · ", marks.Take(MaxShown)) + (marks.Count > MaxShown ? " …" : string.Empty) + ")");

        /// <summary>Mỗi loại đối tượng trên bản vẽ (loại + layer + các ô thuộc tính) lấy món mới nhất: handle ¦ tên gọi ¦ khung bao.</summary>
        private static string Kinds(Document doc)
        {
            var kinds = new Dictionary<string, string>();
            using (Transaction tr = doc.TransactionManager.StartOpenCloseTransaction())
            {
                foreach (ObjectId id in (BlockTableRecord)tr.GetObject(doc.Database.CurrentSpaceId, OpenMode.ForRead))
                {
                    if (!(tr.GetObject(id, OpenMode.ForRead) is Entity { Visible: true } entity) || entity is Viewport)
                    {
                        continue;
                    }

                    string kind = entity.GetType().Name + " " + entity.Layer;
                    if (entity is BlockReference block)
                    {
                        kind += " " + string.Join("+", block.AttributeCollection.Cast<ObjectId>().Where(a => !a.IsErased).Select(a => tr.GetObject(a, OpenMode.ForRead)).OfType<AttributeReference>()
                            .Select(a => a.Tag).Take(2));
                    }

                    double[] box = Measure(entity, Matrix3d.Identity);
                    if (box.Length >= 4)
                    {
                        kinds[kind] = entity.Handle + "¦" + kind.Trim() + "¦" + string.Join(",", box.Take(4).Select(v => Math.Round(v, 1).ToString(CultureInfo.InvariantCulture)));
                    }
                }

                tr.Commit();
            }

            return string.Join("\n", kinds.Values);
        }
    }
}
