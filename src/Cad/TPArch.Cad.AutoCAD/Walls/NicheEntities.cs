using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Runtime;
using TPArch.Core.Persistence;
using TPArch.Core.Walls;
using Vector2 = TPArch.Core.Geometry.Vector2;

namespace TPArch.Cad.AutoCAD.Walls
{
    /// <summary>
    /// Dấu XData của một polyline hốc (đọc được cả khi polyline đã bị xóa — từ điển dữ liệu thì không): handle lúc tool ghi (khác handle hiện tại → bản COPY), mã hốc, chỗ gắn, và
    /// những gì tool đã làm trên nét CAD quanh hốc (chỗ cắt nét mặt tường, nét cắt / vùng che đã vẽ, hatch đã khoét + vòng khoét) — để dời / sửa / xóa hốc thì trả lại đúng như cũ.
    /// </summary>
    public sealed class NicheMark
    {
        public long Self { get; set; }

        public string Id { get; set; } = string.Empty;

        public string Host { get; set; } = NicheHosts.None;

        /// <summary>Chỗ đã cắt nét mặt tường CAD (hai đầu mỗi khoảng hở).</summary>
        public List<(Vector2 A, Vector2 B)> Gaps { get; } = new List<(Vector2 A, Vector2 B)>();

        /// <summary>Nét cắt quanh hốc / vùng che tool đã vẽ cho hốc này.</summary>
        public List<long> Parts { get; } = new List<long>();

        /// <summary>Hatch tường CAD đã khoét (handle).</summary>
        public List<long> Hatches { get; } = new List<long>();

        /// <summary>Vòng đã thêm vào các hatch đó (toạ độ bản vẽ).</summary>
        public List<Vector2> Loop { get; } = new List<Vector2>();
    }

    /// <summary>
    /// HỐC TƯỜNG trên bản vẽ (spec walls/niche.md, người dùng chốt 18/12 "hốc tường tool vẽ ra là nét polyline thường, không phải là block"): MỘT polyline kín layer nét thấy — đỉnh đầu →
    /// đỉnh cuối là mép miệng hốc, cạnh khép là miệng (<see cref="NicheRules.WorldOutline"/>) — mang dữ liệu <see cref="NicheStorage"/> + dấu XData <see cref="CarrierApp"/>. Người dùng
    /// MOVE / ROTATE / MIRROR / kéo grip polyline → hốc theo (<see cref="NicheRules.FromOutline"/>). Chỉ đọc — dùng chung cho module Tường (vẽ / mini panel) và module Dự án (mặt bằng /
    /// mặt cắt / mặt đứng triển khai).
    /// </summary>
    public static class NicheEntities
    {
        /// <summary>Dấu XData của polyline hốc (EditSync theo dõi grip / MOVE / COPY / ERASE).</summary>
        public const string CarrierApp = "TPA_HOC";

        /// <summary>Dấu XData của nét cắt quanh hốc / vùng che (mã hốc) — nét tool vẽ cho hốc, không phải nét người dùng.</summary>
        public const string PartApp = "TPA_HOC_CAT";

        private static readonly RXClass PolylineClass = RXObject.GetClass(typeof(Polyline));

        /// <summary>Polyline hốc (có dấu XData) — rẻ, không mở từ điển.</summary>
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

        /// <summary>Nét / vùng che tool vẽ quanh hốc.</summary>
        public static bool IsPart(DBObject? obj)
        {
            if (obj is null)
            {
                return false;
            }

            using (ResultBuffer? data = obj.GetXDataForApplication(PartApp))
            {
                return data != null;
            }
        }

        /// <summary>Dữ liệu hốc của đối tượng; không phải hốc → null.</summary>
        public static WallNiche? Read(Transaction tr, DBObject? obj)
        {
            if (!(obj is Polyline polyline) || polyline.ExtensionDictionary.IsNull || polyline.IsErased || !IsCarrier(polyline))
            {
                return null;
            }

            try
            {
                DataEnvelope? envelope = EnvelopeStore.Read(tr, polyline);
                return NicheStorage.IsNiche(envelope) ? NicheStorage.Serializer.Unwrap(envelope!) : null;
            }
            catch (System.Exception)
            {
                return null; // dữ liệu hỏng: coi như polyline thường
            }
        }

        public static WallNiche? Read(Transaction tr, ObjectId id) =>
            id.IsNull || id.IsErased || !id.ObjectClass.IsDerivedFrom(PolylineClass) ? null : Read(tr, tr.GetObject(id, OpenMode.ForRead));

        /// <summary>Đỉnh polyline (toạ độ bản vẽ, bỏ cung).</summary>
        public static List<Vector2> Vertices(Polyline polyline)
        {
            var points = new List<Vector2>(polyline.NumberOfVertices);
            for (int i = 0; i < polyline.NumberOfVertices; i++)
            {
                var p = polyline.GetPoint3dAt(i);
                points.Add(new Vector2(p.X, p.Y));
            }

            return points;
        }

        /// <summary>Hốc theo hình polyline hiện tại (người dùng có thể đã dời / xoay / soi gương / kéo grip); hình không còn là hốc → null.</summary>
        public static PlacedNiche? Placed(Polyline polyline, WallNiche data)
        {
            if (!(NicheRules.FromOutline(Vertices(polyline), data) is (Vector2 Origin, Vector2 Dir, WallNiche Niche) read))
            {
                return null;
            }

            return new PlacedNiche(read.Niche, read.Origin, read.Dir, polyline.Handle.Value);
        }

        public static PlacedNiche? Placed(Transaction tr, DBObject? obj) =>
            obj is Polyline polyline && Read(tr, polyline) is WallNiche niche ? Placed(polyline, niche) : null;

        /// <summary>Mọi hốc ở Model + trong block nhóm tầng (<see cref="GroupBlockSpaces.ModelEntities"/>, toạ độ thật).</summary>
        public static List<(ObjectId Id, WallNiche Niche)> All(Transaction tr, Database db) => Collect(tr, GroupBlockSpaces.ModelEntities(tr, db));

        /// <summary>Mọi hốc đặt theo hình polyline (cho dựng hình triển khai / mặt cắt — <see cref="NicheRules.Attach"/>).</summary>
        public static List<PlacedNiche> AllPlaced(Transaction tr, Database db) => Place(tr, All(tr, db));

        /// <summary>
        /// Đỉnh polyline + dữ liệu của mọi hốc ở Model + block nhóm của <paramref name="db"/> (toạ độ của chính file đó) — cho hốc trong XREF: file tổng dời đỉnh theo bản chèn rồi
        /// đọc lại bằng <see cref="NicheRules.FromOutline"/> (đúng cả khi bản chèn soi gương).
        /// </summary>
        public static List<(List<Vector2> Outline, WallNiche Niche)> Outlines(Transaction tr, Database db)
        {
            var result = new List<(List<Vector2>, WallNiche)>();
            foreach ((ObjectId id, WallNiche niche) in All(tr, db))
            {
                if (tr.GetObject(id, OpenMode.ForRead) is Polyline polyline && polyline.Visible)
                {
                    result.Add((Vertices(polyline), niche));
                }
            }

            return result;
        }

        /// <summary>Hốc trong một không gian (layout / block nhóm) — tường trong không gian đó tự khoét khi vẽ lại.</summary>
        public static List<PlacedNiche> InSpace(Transaction tr, ObjectId spaceId)
        {
            if (spaceId.IsNull || spaceId.IsErased)
            {
                return new List<PlacedNiche>();
            }

            var space = (BlockTableRecord)tr.GetObject(spaceId, OpenMode.ForRead);
            return Place(tr, Collect(tr, space.Cast<ObjectId>()));
        }

        private static List<(ObjectId Id, WallNiche Niche)> Collect(Transaction tr, IEnumerable<ObjectId> ids)
        {
            var result = new List<(ObjectId, WallNiche)>();
            foreach (ObjectId id in ids)
            {
                if (id.IsErased || !id.ObjectClass.IsDerivedFrom(PolylineClass))
                {
                    continue;
                }

                DBObject obj = tr.GetObject(id, OpenMode.ForRead);
                if (IsCarrier(obj) && Read(tr, obj) is WallNiche niche)
                {
                    result.Add((id, niche));
                }
            }

            return result;
        }

        private static List<PlacedNiche> Place(Transaction tr, List<(ObjectId Id, WallNiche Niche)> items)
        {
            var result = new List<PlacedNiche>();
            foreach ((ObjectId id, WallNiche niche) in items)
            {
                if (tr.GetObject(id, OpenMode.ForRead) is Polyline polyline && Placed(polyline, niche) is PlacedNiche placed)
                {
                    result.Add(placed);
                }
            }

            return result;
        }

        // ---------- Dấu XData ----------

        private const string GapTag = "gap";
        private const string PartTag = "part";
        private const string HatchTag = "hatch";
        private const string LoopTag = "loop";

        /// <summary>Đọc dấu XData (polyline đã xóa vẫn đọc được); không có → null.</summary>
        public static NicheMark? ReadMark(DBObject? obj)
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

                var mark = new NicheMark();
                TypedValue[] values = data.AsArray();
                int strings = 0;
                string section = string.Empty;
                Vector2? pending = null;
                foreach (TypedValue value in values)
                {
                    if (value.TypeCode == (short)DxfCode.ExtendedDataAsciiString && value.Value is string text)
                    {
                        switch (strings++)
                        {
                            case 0:
                                mark.Self = ParseHandle(text);
                                continue;
                            case 1:
                                mark.Id = text;
                                continue;
                            case 2:
                                mark.Host = NicheHosts.Of(text);
                                continue;
                        }

                        if (text == GapTag || text == PartTag || text == HatchTag || text == LoopTag)
                        {
                            section = text;
                            pending = null;
                        }
                        else if (section == PartTag)
                        {
                            mark.Parts.Add(ParseHandle(text));
                        }
                        else if (section == HatchTag)
                        {
                            mark.Hatches.Add(ParseHandle(text));
                        }
                    }
                    else if (value.TypeCode == (short)DxfCode.ExtendedDataXCoordinate && value.Value is Autodesk.AutoCAD.Geometry.Point3d p)
                    {
                        var point = new Vector2(p.X, p.Y);
                        if (section == GapTag)
                        {
                            if (pending is Vector2 a)
                            {
                                mark.Gaps.Add((a, point));
                                pending = null;
                            }
                            else
                            {
                                pending = point;
                            }
                        }
                        else if (section == LoopTag)
                        {
                            mark.Loop.Add(point);
                        }
                    }
                }

                return mark;
            }
        }

        /// <summary>Ghi dấu XData lên polyline hốc (handle hiện tại làm <see cref="NicheMark.Self"/>).</summary>
        public static void WriteMark(Transaction tr, Entity entity, NicheMark mark)
        {
            SymbolTables.EnsureRegApp(tr, entity.Database, CarrierApp);
            mark.Self = entity.Handle.Value;
            var values = new List<TypedValue>
            {
                new TypedValue((int)DxfCode.ExtendedDataRegAppName, CarrierApp),
                new TypedValue((int)DxfCode.ExtendedDataAsciiString, Hex(mark.Self)),
                new TypedValue((int)DxfCode.ExtendedDataAsciiString, mark.Id ?? string.Empty),
                new TypedValue((int)DxfCode.ExtendedDataAsciiString, mark.Host ?? string.Empty),
            };
            if (mark.Gaps.Count > 0)
            {
                values.Add(new TypedValue((int)DxfCode.ExtendedDataAsciiString, GapTag));
                foreach ((Vector2 a, Vector2 b) in mark.Gaps)
                {
                    values.Add(Point(a));
                    values.Add(Point(b));
                }
            }

            if (mark.Parts.Count > 0)
            {
                values.Add(new TypedValue((int)DxfCode.ExtendedDataAsciiString, PartTag));
                values.AddRange(mark.Parts.Select(h => new TypedValue((int)DxfCode.ExtendedDataAsciiString, Hex(h))));
            }

            if (mark.Hatches.Count > 0)
            {
                values.Add(new TypedValue((int)DxfCode.ExtendedDataAsciiString, HatchTag));
                values.AddRange(mark.Hatches.Select(h => new TypedValue((int)DxfCode.ExtendedDataAsciiString, Hex(h))));
                values.Add(new TypedValue((int)DxfCode.ExtendedDataAsciiString, LoopTag));
                values.AddRange(mark.Loop.Select(Point));
            }

            using (var buffer = new ResultBuffer(values.ToArray()))
            {
                entity.XData = buffer;
            }
        }

        /// <summary>Dấu nét cắt / vùng che của hốc <paramref name="id"/>.</summary>
        public static void MarkPart(Transaction tr, Entity entity, string id)
        {
            SymbolTables.EnsureRegApp(tr, entity.Database, PartApp);
            using (var buffer = new ResultBuffer(
                new TypedValue((int)DxfCode.ExtendedDataRegAppName, PartApp),
                new TypedValue((int)DxfCode.ExtendedDataAsciiString, id ?? string.Empty)))
            {
                entity.XData = buffer;
            }
        }

        private static TypedValue Point(Vector2 p) => new TypedValue((int)DxfCode.ExtendedDataXCoordinate, new Autodesk.AutoCAD.Geometry.Point3d(p.X, p.Y, 0));

        private static string Hex(long handle) => handle.ToString("X", CultureInfo.InvariantCulture);

        private static long ParseHandle(string text) =>
            long.TryParse(text, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out long handle) ? handle : 0;
    }
}
