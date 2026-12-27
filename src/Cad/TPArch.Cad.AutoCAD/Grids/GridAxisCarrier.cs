using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using TPArch.Core.Geometry;
using TPArch.Core.Grids;

namespace TPArch.Cad.AutoCAD.Grids
{
    /// <summary>
    /// Nét trục = Polyline mang dữ liệu BIM (người dùng chốt 27/11, spec grid-v2 "Trục = Polyline" — thay block trục của ADR-0012): dấu XData <see cref="App"/> để bộ theo
    /// dõi sửa nhận ra rẻ (không mở dictionary), đọc / ghi đỉnh có bulge.
    /// </summary>
    public static class GridAxisCarrier
    {
        public const string App = "TPA_TRUC";

        /// <summary>Dấu của đường gãy (bóng bị đẩy ra) — Polyline riêng đi kèm nét trục, không mang dữ liệu.</summary>
        public const string LeaderApp = "TPA_TRUC_GAY";

        /// <summary>Đối tượng mang dấu nét trục (chỉ đọc XData — dùng được trong sự kiện sửa).</summary>
        public static bool Is(DBObject? obj)
        {
            if (!(obj is Polyline))
            {
                return false;
            }

            using (ResultBuffer? data = obj.GetXDataForApplication(App))
            {
                return data != null;
            }
        }

        /// <summary>Đường gãy của trục (trích đoạn / kịch bản vẽ lại lưới riêng — không chép).</summary>
        public static bool IsLeader(DBObject? obj)
        {
            if (!(obj is Polyline))
            {
                return false;
            }

            using (ResultBuffer? data = obj.GetXDataForApplication(LeaderApp))
            {
                return data != null;
            }
        }

        /// <summary>
        /// Đóng dấu nét trục kèm handle của chính nó: BREAK / TRIM khoét giữa để lại khúc mới chỉ còn dấu này (không còn dữ liệu) → <see cref="SourceOf"/> cho biết nó được cắt ra từ nét nào.
        /// </summary>
        public static void Mark(Transaction tr, Entity entity)
        {
            if (entity is Polyline marked && Is(marked) && SourceOf(marked) == entity.Handle.Value)
            {
                return;
            }

            SymbolTables.EnsureRegApp(tr, entity.Database, App);
            using (var buffer = new ResultBuffer(
                new TypedValue((int)DxfCode.ExtendedDataRegAppName, App),
                new TypedValue((int)DxfCode.ExtendedDataInteger16, 1),
                new TypedValue((int)DxfCode.ExtendedDataAsciiString, entity.Handle.Value.ToString("X", CultureInfo.InvariantCulture))))
            {
                entity.XData = buffer;
            }
        }

        /// <summary>Handle nét trục mà dấu trên <paramref name="line"/> ghi (chính nó, hoặc nét gốc nếu là bản chép / khúc cắt ra); dấu của bản vẽ trước 25/12 → 0.</summary>
        public static long SourceOf(Polyline line)
        {
            using (ResultBuffer? data = line.GetXDataForApplication(App))
            {
                if (data is null)
                {
                    return 0;
                }

                foreach (TypedValue value in data)
                {
                    if (value.TypeCode == (short)DxfCode.ExtendedDataAsciiString && long.TryParse(value.Value as string, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out long handle))
                    {
                        return handle;
                    }
                }
            }

            return 0;
        }

        /// <summary>Nét thành polyline thường: bỏ dấu và dữ liệu trục (khúc thừa sau BREAK, bản chép không đọc được), hình giữ nguyên.</summary>
        public static void Release(Transaction tr, Polyline line)
        {
            foreach (string app in new[] { App, LeaderApp })
            {
                using (ResultBuffer? mark = line.GetXDataForApplication(app))
                {
                    if (mark is null)
                    {
                        continue;
                    }
                }

                using (var empty = new ResultBuffer(new TypedValue((int)DxfCode.ExtendedDataRegAppName, app)))
                {
                    line.XData = empty;
                }
            }

            EnvelopeStore.StripData(tr, line);
        }

        /// <summary>
        /// Dấu đường gãy: mã chỗ đặt lưới, mã trục, handle của chính nó (bản chép mang handle bản gốc), đầu trục nó đi với, chỗ lưới đặt đầu trục + bóng (<see cref="GridBubblePose.Pack"/> — hình đang
        /// có khác <see cref="GridBubblePose.Leader"/> = người dùng đã sửa) và hình lúc ghi (khác = vừa sửa sau lần ghi này).
        /// </summary>
        /// <param name="end">Đầu trục: <see cref="GridAxisObjects.NameTag"/> / <see cref="GridAxisObjects.EndNameTag"/>.</param>
        public static void MarkLeader(Transaction tr, Polyline leader, string gridBimId, string axisId, string end, GridBubblePose laid)
        {
            SymbolTables.EnsureRegApp(tr, leader.Database, LeaderApp);
            var values = new List<TypedValue>
            {
                new TypedValue((int)DxfCode.ExtendedDataRegAppName, LeaderApp),
                new TypedValue((int)DxfCode.ExtendedDataAsciiString, gridBimId ?? string.Empty),
                new TypedValue((int)DxfCode.ExtendedDataAsciiString, axisId ?? string.Empty),
                new TypedValue((int)DxfCode.ExtendedDataAsciiString, leader.Handle.Value.ToString("X", CultureInfo.InvariantCulture)),
                new TypedValue((int)DxfCode.ExtendedDataAsciiString, end),
            };
            foreach (double number in laid.Pack().Concat(Read(leader, out _).SelectMany(v => new[] { v.Point.X, v.Point.Y, v.Bulge })))
            {
                values.Add(new TypedValue((int)DxfCode.ExtendedDataReal, number));
            }

            using (var buffer = new ResultBuffer(values.ToArray()))
            {
                leader.XData = buffer;
            }
        }

        /// <summary>Đọc dấu đường gãy; không phải đường gãy → null.</summary>
        public static GridLeaderMark? ReadLeader(DBObject? obj)
        {
            if (!(obj is Polyline))
            {
                return null;
            }

            using (ResultBuffer? data = obj.GetXDataForApplication(LeaderApp))
            {
                if (data is null)
                {
                    return null;
                }

                var texts = new List<string>();
                var numbers = new List<double>();
                foreach (TypedValue value in data)
                {
                    if (value.TypeCode == (short)DxfCode.ExtendedDataAsciiString)
                    {
                        texts.Add(value.Value as string ?? string.Empty);
                    }
                    else if (value.TypeCode == (short)DxfCode.ExtendedDataReal && value.Value is double number)
                    {
                        numbers.Add(number);
                    }
                }

                long self = texts.Count > 2 && long.TryParse(texts[2], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out long handle) ? handle : 0;
                return new GridLeaderMark(texts.Count > 0 ? texts[0] : string.Empty, texts.Count > 1 ? texts[1] : string.Empty, texts.Count > 3 ? texts[3] : string.Empty,
                    self == 0 || self == obj.Handle.Value, GridBubblePose.Unpack(numbers),
                    Enumerable.Range(0, System.Math.Max(0, (numbers.Count - 6) / 3)).Select(i => new BulgePoint(new Vector2(numbers[6 + (i * 3)], numbers[7 + (i * 3)]), numbers[8 + (i * 3)])).ToList());
            }
        }

        public static List<BulgePoint> Read(Polyline polyline, out bool closed)
        {
            closed = polyline.Closed;
            var result = new List<BulgePoint>(polyline.NumberOfVertices);
            for (int i = 0; i < polyline.NumberOfVertices; i++)
            {
                Autodesk.AutoCAD.Geometry.Point2d p = polyline.GetPoint2dAt(i);
                result.Add(new BulgePoint(new Vector2(p.X, p.Y), polyline.GetBulgeAt(i)));
            }

            return result;
        }

        /// <summary>Thay toàn bộ đỉnh (giữ handle, layer, bề rộng nét người dùng đặt, dữ liệu). Polyline mở để ghi.</summary>
        public static void Write(Polyline polyline, IReadOnlyList<BulgePoint> vertices, bool closed)
        {
            if (Same(polyline, vertices, closed))
            {
                return; // không đổi → không đánh dấu sửa (UNDO / đồng bộ nhẹ)
            }

            polyline.Closed = false;
            int keep = polyline.NumberOfVertices;
            for (int i = 0; i < vertices.Count; i++)
            {
                var at = new Autodesk.AutoCAD.Geometry.Point2d(vertices[i].Point.X, vertices[i].Point.Y);
                if (i < keep)
                {
                    polyline.SetPointAt(i, at);
                    polyline.SetBulgeAt(i, vertices[i].Bulge);
                }
                else
                {
                    polyline.AddVertexAt(i, at, vertices[i].Bulge, 0, 0);
                }
            }

            for (int i = polyline.NumberOfVertices - 1; i >= vertices.Count; i--)
            {
                polyline.RemoveVertexAt(i);
            }

            polyline.Closed = closed;
            polyline.Plinegen = true;
        }

        private static bool Same(Polyline polyline, IReadOnlyList<BulgePoint> vertices, bool closed)
        {
            if (polyline.NumberOfVertices != vertices.Count || polyline.Closed != closed)
            {
                return false;
            }

            for (int i = 0; i < vertices.Count; i++)
            {
                Autodesk.AutoCAD.Geometry.Point2d p = polyline.GetPoint2dAt(i);
                if (new Vector2(p.X, p.Y).DistanceTo(vertices[i].Point) > 1e-6 || System.Math.Abs(polyline.GetBulgeAt(i) - vertices[i].Bulge) > 1e-9)
                {
                    return false;
                }
            }

            return true;
        }
    }

    /// <summary>Dấu trên một đường gãy nối đầu trục với bóng bị đẩy ra xa (<see cref="GridAxisCarrier.ReadLeader"/>).</summary>
    public sealed class GridLeaderMark
    {
        private readonly List<BulgePoint> _shape;

        internal GridLeaderMark(string grid, string axis, string end, bool original, GridBubblePose? laid, List<BulgePoint> shape)
        {
            Grid = grid;
            Axis = axis;
            End = end;
            Original = original;
            Laid = laid;
            _shape = shape;
        }

        /// <summary>Mã chỗ đặt lưới.</summary>
        public string Grid { get; }

        /// <summary>Mã trục; bản vẽ trước 25/12: trống.</summary>
        public string Axis { get; }

        /// <summary>Đầu trục (<see cref="GridAxisObjects.NameTag"/> / <see cref="GridAxisObjects.EndNameTag"/>); bản vẽ trước 25/12: trống.</summary>
        public string End { get; }

        /// <summary>Chính đường tool vẽ, không phải bản chép của người dùng.</summary>
        public bool Original { get; }

        /// <summary>Chỗ lưới đặt đầu trục + bóng lần gần nhất; bản vẽ trước 25/12: null.</summary>
        public GridBubblePose? Laid { get; }

        /// <summary>Đầu trong (chỗ nối đầu trục) lúc ghi dấu; bản vẽ trước 25/12: null.</summary>
        public Vector2? Tail => _shape.Count > 0 ? _shape[0].Point : (Vector2?)null;

        /// <summary>Người dùng đã dời / sửa đường gãy sau lần tool ghi dấu này; dấu cũ không ghi hình → false.</summary>
        public bool EditedSince(Polyline leader)
        {
            List<BulgePoint> now = GridAxisCarrier.Read(leader, out _);
            return _shape.Count > 0 && (now.Count != _shape.Count || now.Zip(_shape, (a, b) => a.Point.DistanceTo(b.Point) > Near || System.Math.Abs(a.Bulge - b.Bulge) > 1e-6).Any(moved => moved));
        }

        /// <summary>Hình đang có đúng là đoạn thẳng lưới đã đặt.</summary>
        public bool IsLaid(Polyline leader) => Laid?.Leader is Segment2 laid && GridAxisCarrier.Read(leader, out bool closed) is List<BulgePoint> now && !closed && now.Count == 2
            && System.Math.Abs(now[0].Bulge) < 1e-9 && now[0].Point.DistanceTo(laid.Start) <= Near && now[1].Point.DistanceTo(laid.End) <= Near;

        private const double Near = 0.01;
    }
}
