using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Runtime;
using TPArch.Core.Geometry;
using TPArch.Core.Interior;
using TPArch.Core.Persistence;
using Vector2 = TPArch.Core.Geometry.Vector2;

namespace TPArch.Cad.AutoCAD.Interior
{
    /// <summary>Dấu XData của polyline chỉ trần: handle lúc tool ghi (khác handle hiện tại → bản COPY), mã chỉ, vân hình lúc ghi, handle các nét gân / đầu chỉ tool vẽ theo.</summary>
    public sealed class MoldingMark
    {
        public long Self { get; set; }

        public string Id { get; set; } = string.Empty;

        /// <summary>Vân hình polyline lúc tool ghi (<see cref="MoldingEntities.Shape"/>) — khác = người dùng vừa sửa.</summary>
        public string Shape { get; set; } = string.Empty;

        /// <summary>Nét phụ tool đang lo, theo thứ tự <see cref="MoldingEditRules.PartsOf"/> (bỏ các vai trong <see cref="Gone"/>).</summary>
        public List<long> Parts { get; } = new List<long>();

        /// <summary>Vai (<see cref="MoldingRoles"/>) người dùng đã xóa hoặc đã sửa thành nét riêng → tool không vẽ lại.</summary>
        public HashSet<string> Gone { get; } = new HashSet<string>(StringComparer.Ordinal);

        /// <summary>Đời luật vẽ nét phụ lúc ghi (<see cref="MoldingEditRules.LineRules"/>); 0 = bản vẽ cũ.</summary>
        public int Rules { get; set; }

        /// <summary>Mép đã ghi là đường kín.</summary>
        public bool Closed => Shape.StartsWith("c", StringComparison.Ordinal);

        /// <summary>Nét CAD thường của người dùng chỉ nhiều điểm đã cắt ở đáy chỉ (xóa / sửa chỉ → trả lại).</summary>
        public List<MoldingTrim> Trims { get; } = new List<MoldingTrim>();
    }

    /// <summary>
    /// Một đầu nét CAD thường (Line / polyline hở) bị chỉ che: handle, đỉnh (Line: 0 đầu, 1 cuối; polyline: chỉ số đỉnh), toạ độ GỐC và toạ độ sau khi cắt. Trả lại chỉ khi đầu
    /// nét còn đúng ở chỗ cắt (người dùng tự sửa → giữ).
    /// </summary>
    public sealed class MoldingTrim
    {
        public long Handle { get; set; }

        public int Vertex { get; set; }

        public Vector2 Original { get; set; }

        public Vector2 Trimmed { get; set; }

        public string Encode() => string.Join(",", new[]
        {
            Handle.ToString("X", CultureInfo.InvariantCulture),
            Vertex.ToString(CultureInfo.InvariantCulture),
            N(Original.X), N(Original.Y), N(Trimmed.X), N(Trimmed.Y),
        });

        public static MoldingTrim? Decode(string text)
        {
            string[] parts = (text ?? string.Empty).Split(',');
            if (parts.Length != 6 || !long.TryParse(parts[0], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out long handle)
                || !int.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out int vertex))
            {
                return null;
            }

            var values = new double[4];
            for (int i = 0; i < 4; i++)
            {
                if (!double.TryParse(parts[i + 2], NumberStyles.Float, CultureInfo.InvariantCulture, out values[i]))
                {
                    return null;
                }
            }

            return new MoldingTrim { Handle = handle, Vertex = vertex, Original = new Vector2(values[0], values[1]), Trimmed = new Vector2(values[2], values[3]) };
        }

        private static string N(double v) => v.ToString("R", CultureInfo.InvariantCulture);
    }

    /// <summary>
    /// CHỈ TRẦN trên bản vẽ (spec interior/ceiling-molding.md): polyline THƯỜNG (mép chỉ trên mặt bằng / biên dạng kín trên mặt cắt) mang dữ liệu <see cref="MoldingStorage"/> + dấu XData
    /// <see cref="CarrierApp"/>; nét gân / đầu chỉ tool vẽ theo mang dấu <see cref="PartApp"/> (handle polyline chủ). Chỉ đọc / ghi dấu — vẽ ở module Nội thất.
    /// </summary>
    public static class MoldingEntities
    {
        public const string CarrierApp = "TPA_CT";

        public const string PartApp = "TPA_CT_NET";

        private static readonly RXClass PolylineClass = RXObject.GetClass(typeof(Polyline));

        public static bool IsCarrier(DBObject? obj)
        {
            if (!(obj is Polyline))
            {
                return false;
            }

            using (ResultBuffer? data = obj.GetXDataForApplication(CarrierApp))
            {
                return data != null;
            }
        }

        /// <summary>Handle polyline chủ của một nét gân / đầu chỉ; không phải nét chỉ → 0.</summary>
        public static long PartOwner(DBObject? obj)
        {
            if (obj is null)
            {
                return 0;
            }

            using (ResultBuffer? data = obj.GetXDataForApplication(PartApp))
            {
                TypedValue[]? values = data?.AsArray();
                return values != null && values.Length > 1 && values[1].Value is string text ? ParseHandle(text) : 0;
            }
        }

        /// <summary>Mã chỉ ghi trên một nét gân / đầu chỉ; không phải nét chỉ → rỗng.</summary>
        public static string PartMolding(DBObject? obj)
        {
            using (ResultBuffer? data = obj?.GetXDataForApplication(PartApp))
            {
                TypedValue[]? values = data?.AsArray();
                return values != null && values.Length > 2 && values[2].Value is string text ? text : string.Empty;
            }
        }

        /// <summary>
        /// Mọi nét của dải chỉ có <paramref name="id"/> (mép hoặc một nét tool vẽ theo mép): mép, rồi các nét theo nó đang thấy ở cùng không gian. Không phải nét chỉ, hoặc mép không còn → rỗng.
        /// </summary>
        public static List<ObjectId> Whole(Transaction tr, ObjectId id)
        {
            var result = new List<ObjectId>();
            if (id.IsNull || id.IsErased || !id.ObjectClass.IsDerivedFrom(PolylineClass))
            {
                return result;
            }

            DBObject obj = tr.GetObject(id, OpenMode.ForRead);
            Database db = obj.Database;
            ObjectId Find(long handle) => db.TryGetObjectId(new Handle(handle), out ObjectId found) && !found.IsNull && !found.IsErased ? found : ObjectId.Null;
            ObjectId owner = IsCarrier(obj) ? id : Find(PartOwner(obj));
            if (owner.IsNull || !(tr.GetObject(owner, OpenMode.ForRead) is Polyline carrier) || !(ReadMark(carrier) is MoldingMark mark))
            {
                return result;
            }

            result.Add(owner);
            foreach (ObjectId part in mark.Parts.Distinct().Select(Find).Where(p => !p.IsNull))
            {
                if (tr.GetObject(part, OpenMode.ForRead) is Entity { Visible: true } line && line.OwnerId == carrier.OwnerId && PartOwner(line) == owner.Handle.Value)
                {
                    result.Add(part);
                }
            }

            return result;
        }

        /// <summary>Số liệu chỉ trên polyline (kể cả polyline vừa bị xóa, mở openErased).</summary>
        public static CeilingMolding? Read(Transaction tr, DBObject? obj)
        {
            if (!(obj is Polyline polyline) || polyline.ExtensionDictionary.IsNull || !IsCarrier(polyline))
            {
                return null;
            }

            try
            {
                DataEnvelope? envelope = polyline.IsErased ? EnvelopeStore.ReadErased(tr, polyline) : EnvelopeStore.Read(tr, polyline);
                return MoldingStorage.IsMolding(envelope) ? MoldingStorage.Serializer.Unwrap(envelope!) : null;
            }
            catch (System.Exception)
            {
                return null;
            }
        }

        public static CeilingMolding? Read(Transaction tr, ObjectId id) =>
            id.IsNull || id.IsErased || !id.ObjectClass.IsDerivedFrom(PolylineClass) ? null : Read(tr, tr.GetObject(id, OpenMode.ForRead));

        /// <summary>Bản vẽ từng có chỉ / len nào chưa (tên dấu XData đã đăng ký) — hỏi trước khi quét Model: phần lớn bản vẽ không có, khỏi quét.</summary>
        public static bool Any(Transaction tr, Database db) => ((RegAppTable)tr.GetObject(db.RegAppTableId, OpenMode.ForRead)).Has(CarrierApp);

        /// <summary>Mọi polyline chỉ trần (mặt bằng + mặt cắt) đang hiện ở Model + dữ liệu. Chỉ đọc.</summary>
        public static List<(ObjectId Id, CeilingMolding Molding)> Carriers(Transaction tr, Database db)
        {
            var result = new List<(ObjectId, CeilingMolding)>();
            var model = (BlockTableRecord)tr.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(db), OpenMode.ForRead);
            foreach (ObjectId id in model)
            {
                if (id.IsErased || !id.ObjectClass.IsDerivedFrom(PolylineClass))
                {
                    continue;
                }

                if (tr.GetObject(id, OpenMode.ForRead) is Polyline polyline && polyline.Visible && Read(tr, polyline) is CeilingMolding molding)
                {
                    result.Add((id, molding));
                }
            }

            return result;
        }

        /// <summary>
        /// Mọi chỉ MẶT BẰNG ở Model: dữ liệu + đỉnh mép (toạ độ thật) — bộ triển khai phòng (chỉ gắn phòng thay phào, CT3) và bảng thống kê (CT4) đọc. Chỉ đọc.
        /// </summary>
        public static List<(CeilingMolding Molding, List<Vector2> Edge, bool Closed)> AllPlan(Transaction tr, Database db)
        {
            var result = new List<(CeilingMolding, List<Vector2>, bool)>();
            foreach ((ObjectId id, CeilingMolding molding) in Carriers(tr, db))
            {
                if (molding.IsPlan && tr.GetObject(id, OpenMode.ForRead) is Polyline polyline)
                {
                    result.Add((molding, Points(polyline), polyline.Closed));
                }
            }

            return result;
        }

        /// <summary>Đỉnh polyline đúng như trên bản vẽ (toạ độ bản vẽ, KHÔNG chia cung) — hệ toạ độ biên dạng mặt cắt, vân hình.</summary>
        public static List<Vector2> Vertices(Polyline polyline) => PolylineShapes.Vertices(polyline);

        /// <summary>Đỉnh + bulge (cung) của polyline.</summary>
        public static List<BulgePoint> Bulges(Polyline polyline) => PolylineShapes.Bulges(polyline);

        /// <summary>Đường polyline thành dãy điểm dày (cung chia mịn — Core <see cref="MoldingRules.Dense"/>): mép chỉ đi qua tường cong dời / gân vẫn là cung đồng tâm.</summary>
        public static List<Vector2> Points(Polyline polyline) => MoldingRules.Dense(Bulges(polyline), polyline.Closed);

        /// <summary>Vân hình: đỉnh làm tròn 0,01 mm (+ bulge nếu là cung) + kín / hở.</summary>
        public static string Shape(Polyline polyline) => PolylineShapes.Of(polyline);

        /// <summary>Người dùng vừa sửa (grip / MOVE / ROTATE…) hoặc là bản chép (handle khác) → true.</summary>
        public static bool Changed(Polyline polyline)
        {
            MoldingMark? mark = ReadMark(polyline);
            return mark is null || mark.Self != polyline.Handle.Value || !string.Equals(mark.Shape, Shape(polyline), StringComparison.Ordinal);
        }

        /// <summary>Bản COPY chưa nhận lại (dấu còn mang handle polyline gốc).</summary>
        public static bool IsCopy(Polyline polyline) => ReadMark(polyline) is MoldingMark mark && mark.Self != 0 && mark.Self != polyline.Handle.Value;

        public static MoldingMark? ReadMark(DBObject? obj)
        {
            if (obj is null)
            {
                return null;
            }

            using (ResultBuffer? data = obj.GetXDataForApplication(CarrierApp))
            {
                if (data is null)
                {
                    return null;
                }

                var mark = new MoldingMark();
                int strings = 0;
                foreach (TypedValue value in data.AsArray())
                {
                    if (value.TypeCode != (short)DxfCode.ExtendedDataAsciiString || !(value.Value is string text))
                    {
                        continue;
                    }

                    switch (strings++)
                    {
                        case 0:
                            mark.Self = ParseHandle(text);
                            break;
                        case 1:
                            mark.Id = text;
                            break;
                        default:
                            if (text.StartsWith("s:", StringComparison.Ordinal))
                            {
                                mark.Shape += text.Substring(2); // vân hình dài → nhiều chuỗi 250 ký tự
                            }
                            else if (text.StartsWith("x:", StringComparison.Ordinal))
                            {
                                mark.Gone.Add(text.Substring(2));
                            }
                            else if (text.StartsWith("n:", StringComparison.Ordinal))
                            {
                                mark.Rules = int.TryParse(text.Substring(2), NumberStyles.Integer, CultureInfo.InvariantCulture, out int rules) ? rules : 0;
                            }
                            else if (text.StartsWith("t:", StringComparison.Ordinal))
                            {
                                if (MoldingTrim.Decode(text.Substring(2)) is MoldingTrim trim)
                                {
                                    mark.Trims.Add(trim);
                                }
                            }
                            else if (ParseHandle(text) is long part && part != 0)
                            {
                                mark.Parts.Add(part);
                            }

                            break;
                    }
                }

                return mark;
            }
        }

        public static void WriteMark(Transaction tr, Polyline carrier, MoldingMark mark)
        {
            SymbolTables.EnsureRegApp(tr, carrier.Database, CarrierApp);
            mark.Self = carrier.Handle.Value;
            mark.Shape = Shape(carrier);
            var values = new List<TypedValue>
            {
                new TypedValue((int)DxfCode.ExtendedDataRegAppName, CarrierApp),
                new TypedValue((int)DxfCode.ExtendedDataAsciiString, Hex(mark.Self)),
                new TypedValue((int)DxfCode.ExtendedDataAsciiString, mark.Id ?? string.Empty),
            };
            for (int i = 0; i < mark.Shape.Length; i += 200)
            {
                values.Add(new TypedValue((int)DxfCode.ExtendedDataAsciiString, "s:" + mark.Shape.Substring(i, Math.Min(200, mark.Shape.Length - i))));
            }

            values.AddRange(mark.Parts.Select(h => new TypedValue((int)DxfCode.ExtendedDataAsciiString, Hex(h))));
            values.AddRange(mark.Trims.Select(t => new TypedValue((int)DxfCode.ExtendedDataAsciiString, "t:" + t.Encode())));
            values.AddRange(mark.Gone.OrderBy(r => r, StringComparer.Ordinal).Select(r => new TypedValue((int)DxfCode.ExtendedDataAsciiString, "x:" + r)));
            values.Add(new TypedValue((int)DxfCode.ExtendedDataAsciiString, "n:" + MoldingEditRules.LineRules.ToString(CultureInfo.InvariantCulture)));
            using (var rb = new ResultBuffer(values.ToArray()))
            {
                carrier.XData = rb;
            }
        }

        public static void MarkPart(Transaction tr, Entity part, long owner, string id)
        {
            SymbolTables.EnsureRegApp(tr, part.Database, PartApp);
            using (var rb = new ResultBuffer(
                new TypedValue((int)DxfCode.ExtendedDataRegAppName, PartApp),
                new TypedValue((int)DxfCode.ExtendedDataAsciiString, Hex(owner)),
                new TypedValue((int)DxfCode.ExtendedDataAsciiString, id ?? string.Empty)))
            {
                part.XData = rb;
            }
        }

        /// <summary>Nét <paramref name="entity"/> thôi thuộc chỉ nào: thành nét thường của người dùng (giữ nguyên hình, màu, layer).</summary>
        public static void Release(Transaction tr, DBObject entity) => EnvelopeStore.StripMarks(tr.ForWriting(entity));

        private static string Hex(long handle) => handle.ToString("X", CultureInfo.InvariantCulture);

        private static long ParseHandle(string text) =>
            long.TryParse(text, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out long value) ? value : 0;
    }
}
