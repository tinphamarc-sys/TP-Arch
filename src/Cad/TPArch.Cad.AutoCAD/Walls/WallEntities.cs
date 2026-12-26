using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using TPArch.Core.Geometry;
using TPArch.Core.Interop;
using TPArch.Core.Persistence;
using TPArch.Core.Walls;

namespace TPArch.Cad.AutoCAD.Walls
{
    /// <summary>
    /// Đối tượng tường trên bản vẽ (ADR-0021 — tường nét rời): <b>nét tim</b> (Polyline, layer tim) mang dữ liệu <c>tpa.wall</c> + vân tay; <b>vùng gộp</b> (polyline kín biên
    /// ngoài / lỗ + hatch liên kết) có XData <see cref="RegionApp"/>. Đọc được cả tường block cũ (I4, <c>TPA_TUONG_…</c> / <c>*U</c>) — mọi module đọc tường qua đây.
    /// MOVE / ROTATE / MIRROR / SCALE nét tim bằng lệnh AutoCAD: 3 điểm mốc XData kiểu "world position" (1011) đi theo đối tượng, so với điểm gốc (1010) → phép biến đổi,
    /// gộp vào đường vẽ khi đọc (như BlockTransform của block tường cũ).
    /// </summary>
    public static class WallEntities
    {
        /// <summary>XData mốc biến đổi trên nét tim.</summary>
        public const string CarrierApp = "TPA_TUONG";

        /// <summary>XData trên nét / hatch của vùng gộp và nét trát rời: phiên bản, tầng, khóa nhóm, vai trò, mã tường (nét trát).</summary>
        public const string RegionApp = "TPA_VUNG_TUONG";

        public const string RoleOuter = "outer";

        public const string RoleHole = "hole";

        public const string RoleHatch = "hatch";

        /// <summary>Nét trát / nắp trát rời của một tường (vẽ lại cùng vùng).</summary>
        public const string RoleFinish = "finish";

        private const string Version = "1";

        private const double MarkLength = 1000;

        /// <summary>Đối tượng mang dữ liệu tường (nét tim mới hoặc block tường cũ) — không giải mã JSON.</summary>
        public static bool IsWall(Transaction tr, DBObject obj) =>
            (obj is BlockReference || obj is Curve) && !obj.ExtensionDictionary.IsNull && WallStorage.IsWall(EnvelopeStore.Read(tr, obj));

        /// <summary>Nét tim của tường nét rời (không phải block cũ).</summary>
        public static bool IsCarrier(Transaction tr, DBObject obj) => obj is Curve && IsWall(tr, obj);

        /// <summary>
        /// Đọc tường (đường vẽ đã gộp phép dời / xoay / lật của đối tượng). False nếu không phải tường. Ném <see cref="System.IO.InvalidDataException"/> nếu dữ liệu hỏng.
        /// </summary>
        public static bool TryRead(Transaction tr, DBObject obj, out Wall wall)
        {
            wall = null!;
            if (!(obj is BlockReference || obj is Curve) || obj.ExtensionDictionary.IsNull)
            {
                return false;
            }

            DataEnvelope? envelope = EnvelopeStore.Read(tr, obj);
            if (!WallStorage.IsWall(envelope))
            {
                return false;
            }

            wall = WallStorage.Serializer.Unwrap(envelope!);
            if (obj is BlockReference reference)
            {
                Matrix3d transform = reference.BlockTransform;
                if (!transform.IsEqualTo(Matrix3d.Identity))
                {
                    CoordinateSystem3d cs = transform.CoordinateSystem3d;
                    bool mirrored = cs.Xaxis.CrossProduct(cs.Yaxis).DotProduct(Vector3d.ZAxis) < 0;
                    WallTransform.Apply(wall, p => new Point3d(p.X, p.Y, 0).TransformBy(transform).ToVector2(), mirrored);
                }
            }
            else if (CarrierMap(obj) is { } map)
            {
                WallTransform.Apply(wall, map.Map, map.Mirrored);
            }

            return true;
        }

        private static readonly Autodesk.AutoCAD.Runtime.RXClass ReferenceClass = Autodesk.AutoCAD.Runtime.RXObject.GetClass(typeof(BlockReference));

        private static readonly Autodesk.AutoCAD.Runtime.RXClass CurveClass = Autodesk.AutoCAD.Runtime.RXObject.GetClass(typeof(Curve));

        /// <summary>
        /// Mọi tường trong một không gian (nét tim mới + block cũ), đường vẽ đã gộp phép dời / xoay / lật; tường hỏng dữ liệu bị bỏ qua. Dùng cho mọi module đọc tường.
        /// </summary>
        public static List<(ObjectId Id, Wall Wall)> InSpace(Transaction tr, ObjectId spaceId)
        {
            var result = new List<(ObjectId, Wall)>();
            foreach (ObjectId id in GroupBlockSpaces.SpaceEntities(tr, spaceId.Database, spaceId)) // Model → + block nhóm (ADR-0022)
            {
                if (id.IsErased || !(id.ObjectClass.IsDerivedFrom(ReferenceClass) || id.ObjectClass.IsDerivedFrom(CurveClass)))
                {
                    continue;
                }

                try
                {
                    if (TryRead(tr, tr.GetObject(id, OpenMode.ForRead), out Wall wall))
                    {
                        result.Add((id, wall));
                    }
                }
                catch (System.Exception)
                {
                    // Tường hỏng dữ liệu: bỏ qua.
                }
            }

            return result;
        }

        /// <summary>
        /// Đỉnh + bulge của nét tim (polyline phẳng trên mặt XY; pháp tuyến −Z → đổi dấu bulge) — so với đường tim tool vẽ để biết bị sửa đỉnh (W5a). Null nếu không
        /// phải polyline 2D.
        /// </summary>
        public static List<BulgePoint>? CarrierVertices(DBObject obj, out bool closed)
        {
            closed = false;
            if (!(obj is Polyline polyline) || !polyline.Normal.IsParallelTo(Vector3d.ZAxis))
            {
                return null;
            }

            closed = polyline.Closed;
            bool flipped = polyline.Normal.Z < 0;
            var points = new List<BulgePoint>();
            for (int i = 0; i < polyline.NumberOfVertices; i++)
            {
                Point3d point = polyline.GetPoint3dAt(i);
                double bulge = polyline.GetBulgeAt(i);
                points.Add(new BulgePoint(new Vector2(point.X, point.Y), flipped ? -bulge : bulge));
            }

            return points;
        }

        /// <summary>
        /// Nét tim polyline bị SỬA ĐỈNH (grip / PEDIT / Properties / STRETCH một phần) hoặc bị SCALE (W5a) — so với nét tim tool vẽ từ dữ liệu gốc qua phép dời / xoay /
        /// lật của mốc (<see cref="WallAxisEdits.Matches"/>: MOVE / ROTATE / MIRROR / REVERSE không tính). Null = không phải nét tim / chưa bị sửa đỉnh.
        /// </summary>
        public static CarrierVertexEdit? VertexEdit(Transaction tr, DBObject obj)
        {
            if (!(obj is Polyline) || !(ReadRaw(tr, obj) is Wall raw) || !(CarrierVertices(obj, out bool closed) is List<BulgePoint> vertices))
            {
                return null;
            }

            double? scale = CarrierScale(obj);
            (Func<Vector2, Vector2> Map, bool Mirrored)? map = CarrierMap(obj);
            if (scale is null)
            {
                try
                {
                    if (WallAxisEdits.Matches(raw, vertices, closed, map?.Map, map?.Mirrored ?? false))
                    {
                        return null;
                    }
                }
                catch (ArgumentException)
                {
                    return null; // dữ liệu tường không hợp lệ — vẽ lại sẽ báo
                }
            }

            return new CarrierVertexEdit(raw, vertices, closed, scale, map != null);
        }

        /// <summary>Dữ liệu tường trên nét tim như tool ghi (CHƯA gộp phép dời của mốc) — null nếu không phải tường / dữ liệu hỏng.</summary>
        public static Wall? ReadRaw(Transaction tr, DBObject obj) => !(obj is Curve) || obj.ExtensionDictionary.IsNull ? null : Decode(EnvelopeStore.Read(tr, obj));

        /// <summary>Như trên cho nét tim VỪA BỊ XÓA (mở openErased).</summary>
        public static Wall? ReadErased(Transaction tr, DBObject obj) => obj is Curve ? Decode(EnvelopeStore.ReadErased(tr, obj)) : null;

        private static Wall? Decode(DataEnvelope? envelope)
        {
            if (!WallStorage.IsWall(envelope))
            {
                return null;
            }

            try
            {
                return WallStorage.Serializer.Unwrap(envelope!);
            }
            catch (System.IO.InvalidDataException)
            {
                return null;
            }
        }

        /// <summary>Nét tim bị SCALE (mốc vẫn vuông góc, cùng tỷ lệ khác 1) → tỷ lệ; tường không co giãn được (W5a). Null = không bị SCALE.</summary>
        public static double? CarrierScale(DBObject obj)
        {
            using (ResultBuffer? data = obj.GetXDataForApplication(CarrierApp))
            {
                if (data is null)
                {
                    return null;
                }

                List<Point3d> current = data.AsArray().Where(v => v.TypeCode == (short)DxfCode.ExtendedDataWorldXCoordinate).Select(v => (Point3d)v.Value).ToList();
                if (current.Count < 3)
                {
                    return null;
                }

                Vector2 c = current[0].ToVector2();
                Vector2 x = (current[1].ToVector2() - c) / MarkLength;
                Vector2 y = (current[2].ToVector2() - c) / MarkLength;
                bool uniform = Math.Abs(x.Length - y.Length) <= 1e-3 * Math.Max(x.Length, 1) && Math.Abs(x.Dot(y)) <= 1e-3 * Math.Max(x.Length * y.Length, 1);
                return uniform && Math.Abs(x.Length - 1) > 1e-3 && x.Length > 1e-6 ? x.Length : (double?)null;
            }
        }

        /// <summary>Phép biến đổi đã áp lên nét tim từ lần tool vẽ (null = chưa đổi / không có mốc).</summary>
        public static (Func<Vector2, Vector2> Map, bool Mirrored)? CarrierMap(DBObject obj)
        {
            using (ResultBuffer? data = obj.GetXDataForApplication(CarrierApp))
            {
                if (data is null)
                {
                    return null;
                }

                List<Point3d> original = data.AsArray().Where(v => v.TypeCode == (short)DxfCode.ExtendedDataXCoordinate).Select(v => (Point3d)v.Value).ToList();
                List<Point3d> current = data.AsArray().Where(v => v.TypeCode == (short)DxfCode.ExtendedDataWorldXCoordinate).Select(v => (Point3d)v.Value).ToList();
                if (original.Count < 3 || current.Count < 3)
                {
                    return null;
                }

                if (original.Zip(current, (a, b) => a.DistanceTo(b)).All(d => d <= 1e-6))
                {
                    return null;
                }

                Vector2 o = original[0].ToVector2();
                Vector2 c = current[0].ToVector2();
                Vector2 x = (current[1].ToVector2() - c) / MarkLength;
                Vector2 y = (current[2].ToVector2() - c) / MarkLength;
                if (Math.Abs(x.Length - 1) > 1e-3 || Math.Abs(y.Length - 1) > 1e-3 || Math.Abs(x.Dot(y)) > 1e-3)
                {
                    // Không cứng: STRETCH bắt một phần mốc (XData 1011 đi theo STRETCH) hoặc SCALE → coi như không dời (tường không co giãn;
                    // vùng gộp bị kéo theo thì đọc theo vùng — W4). Tool vẽ lại sẽ đặt lại mốc.
                    return null;
                }

                Vector2 Map(Vector2 p) => c + (x * (p.X - o.X)) + (y * (p.Y - o.Y));
                return (Map, x.Cross(y) < 0);
            }
        }

        /// <summary>Đặt lại mốc biến đổi trên nét tim (sau mỗi lần tool vẽ — đường vẽ trong dữ liệu đã đúng chỗ).</summary>
        public static void Mark(Transaction tr, Entity carrier, Vector2 origin)
        {
            SymbolTables.EnsureRegApp(tr, carrier.Database, CarrierApp);
            var o = new Point3d(origin.X, origin.Y, 0);
            var ox = new Point3d(origin.X + MarkLength, origin.Y, 0);
            var oy = new Point3d(origin.X, origin.Y + MarkLength, 0);
            using (var buffer = new ResultBuffer(
                new TypedValue((int)DxfCode.ExtendedDataRegAppName, CarrierApp),
                new TypedValue((int)DxfCode.ExtendedDataAsciiString, Version),
                new TypedValue((int)DxfCode.ExtendedDataXCoordinate, o),
                new TypedValue((int)DxfCode.ExtendedDataXCoordinate, ox),
                new TypedValue((int)DxfCode.ExtendedDataXCoordinate, oy),
                new TypedValue((int)DxfCode.ExtendedDataWorldXCoordinate, o),
                new TypedValue((int)DxfCode.ExtendedDataWorldXCoordinate, ox),
                new TypedValue((int)DxfCode.ExtendedDataWorldXCoordinate, oy)))
            {
                carrier.XData = buffer;
            }
        }

        /// <summary>Thẻ vùng gộp / nét trát rời: (tầng, khóa nhóm, vai trò, mã tường); null nếu không phải.</summary>
        public static (string Level, string Key, string Role, string WallId)? RegionTag(DBObject obj)
        {
            using (ResultBuffer? data = obj.GetXDataForApplication(RegionApp))
            {
                if (data is null)
                {
                    return null;
                }

                List<string> values = data.AsArray().Where(v => v.TypeCode == (short)DxfCode.ExtendedDataAsciiString).Select(v => v.Value as string ?? string.Empty).ToList();
                return values.Count >= 4 && values[0] == Version
                    ? (values[1], values[2], values[3], values.Count > 4 ? values[4] : string.Empty)
                    : ((string, string, string, string)?)null;
            }
        }

        /// <param name="outer">Vòng vùng gộp (outer / hole): handle polyline biên ngoài (chính nó nếu là biên ngoài) — để tìm dữ liệu vùng.</param>
        /// <param name="index">Vòng thứ mấy trong <see cref="WallRegionData.Loops"/> (0 = biên ngoài); −1 = không phải vòng.</param>
        /// <param name="drawn">Tool vẽ đối tượng này ra sao (<see cref="RegionDrawn"/>; <see cref="RegionDrawn.Self"/> ghi ở đây) — để lần sau biết người dùng tự đổi gì.</param>
        public static void TagRegion(Transaction tr, Entity entity, string level, string key, string role, string wallId = "", long outer = 0, int index = -1, RegionDrawn? drawn = null)
        {
            SymbolTables.EnsureRegApp(tr, entity.Database, RegionApp);
            var values = new List<TypedValue>
            {
                new TypedValue((int)DxfCode.ExtendedDataRegAppName, RegionApp),
                new TypedValue((int)DxfCode.ExtendedDataAsciiString, Version),
                new TypedValue((int)DxfCode.ExtendedDataAsciiString, level ?? string.Empty),
                new TypedValue((int)DxfCode.ExtendedDataAsciiString, key ?? string.Empty),
                new TypedValue((int)DxfCode.ExtendedDataAsciiString, role ?? string.Empty),
                new TypedValue((int)DxfCode.ExtendedDataAsciiString, wallId ?? string.Empty),
            };
            if (index >= 0)
            {
                // Handle lúc vẽ ghi bằng chữ (COPY giữ nguyên chữ → nhận ra bản sao), handle biên ngoài, số thứ tự vòng (W4).
                values.Add(new TypedValue((int)DxfCode.ExtendedDataAsciiString, entity.Handle.Value.ToString("X", CultureInfo.InvariantCulture)));
                values.Add(new TypedValue((int)DxfCode.ExtendedDataAsciiString, outer.ToString("X", CultureInfo.InvariantCulture)));
                values.Add(new TypedValue((int)DxfCode.ExtendedDataAsciiString, index.ToString(CultureInfo.InvariantCulture)));
            }

            if (drawn != null)
            {
                drawn.Self = entity.Handle.Value;
                values.AddRange(drawn.Write().Select(text => new TypedValue((int)DxfCode.ExtendedDataAsciiString, text)));
            }

            using (var buffer = new ResultBuffer(values.ToArray()))
            {
                entity.XData = buffer;
            }
        }

        /// <summary>Tool đã vẽ đối tượng vùng này ra sao; null = không phải / vẽ trước 25/12 (chưa ghi).</summary>
        public static RegionDrawn? Drawn(DBObject obj)
        {
            using (ResultBuffer? data = obj.GetXDataForApplication(RegionApp))
            {
                return data is null
                    ? null
                    : RegionDrawn.Read(data.AsArray().Where(v => v.TypeCode == (short)DxfCode.ExtendedDataAsciiString).Select(v => v.Value as string ?? string.Empty).ToList());
            }
        }

        /// <summary>Nguyên thẻ vùng của <paramref name="obj"/> (<see cref="Retag"/>); null = không có thẻ.</summary>
        public static TypedValue[]? RawTag(DBObject obj)
        {
            using (ResultBuffer? data = obj.GetXDataForApplication(RegionApp))
            {
                return data?.AsArray();
            }
        }

        /// <summary>Gắn lại thẻ vùng đã gỡ (<see cref="Untag"/>).</summary>
        public static void Retag(Transaction tr, Entity entity, TypedValue[] tag)
        {
            SymbolTables.EnsureRegApp(tr, entity.Database, RegionApp);
            using (var buffer = new ResultBuffer(tag))
            {
                tr.ForWriting(entity).XData = buffer;
            }
        }

        /// <summary>Handle ghi trong thẻ vùng (chính nó, biên ngoài) đổi theo <paramref name="moved"/>; mọi phần khác của thẻ giữ nguyên.</summary>
        public static void Relink(Transaction tr, Entity entity, HandleMap moved)
        {
            if (!(RawTag(entity) is TypedValue[] tag))
            {
                return;
            }

            bool loop = RegionLoopTag(entity) != null, changed = false;
            int at = -1; // chuỗi thứ mấy của thẻ: 5 = chính nó, 6 = biên ngoài (chỉ ở nét vòng)
            for (int i = 0; i < tag.Length; i++)
            {
                if (tag[i].TypeCode != (short)DxfCode.ExtendedDataAsciiString)
                {
                    continue;
                }

                at++;
                var text = tag[i].Value as string;
                string? now = loop && (at == 5 || at == 6) ? moved.Rename(text) : at < 5 ? null : moved.Rename(text, RegionDrawn.SelfName) ?? moved.Rename(text, RegionDrawn.OuterName);
                if (now != null)
                {
                    tag[i] = new TypedValue(tag[i].TypeCode, now);
                    changed = true;
                }
            }

            if (changed)
            {
                Retag(tr, entity, tag);
            }
        }

        /// <summary>Gỡ thẻ vùng + dữ liệu tool: nét người dùng chép / sửa riêng thành nét AutoCAD thường (02/12 — không xóa bản chép của người dùng).</summary>
        public static void Untag(Transaction tr, Entity entity)
        {
            entity = tr.ForWriting(entity);
            using (var buffer = new ResultBuffer(new TypedValue((int)DxfCode.ExtendedDataRegAppName, RegionApp)))
            {
                entity.XData = buffer; // chỉ tên ứng dụng = gỡ XData của ứng dụng đó
            }

            EnvelopeStore.StripData(tr, entity);
        }

        /// <summary>Vòng vùng gộp: (handle lúc vẽ, handle biên ngoài, số thứ tự vòng); null nếu không phải / vẽ trước W4.</summary>
        public static (long Self, long Outer, int Index)? RegionLoopTag(DBObject obj)
        {
            using (ResultBuffer? data = obj.GetXDataForApplication(RegionApp))
            {
                if (data is null)
                {
                    return null;
                }

                List<string> values = data.AsArray().Where(v => v.TypeCode == (short)DxfCode.ExtendedDataAsciiString).Select(v => v.Value as string ?? string.Empty).ToList();
                return values.Count >= 8 && values[0] == Version
                    && long.TryParse(values[5], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out long self)
                    && long.TryParse(values[6], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out long outer)
                    && int.TryParse(values[7], NumberStyles.Integer, CultureInfo.InvariantCulture, out int index)
                    ? (self, outer, index)
                    : ((long, long, int)?)null;
            }
        }

        /// <summary>Dữ liệu vùng gộp trên polyline biên ngoài (null nếu không có / hỏng); đọc được cả nét vừa bị xóa (mở openErased).</summary>
        public static WallRegionData? ReadRegion(Transaction tr, DBObject obj)
        {
            if (obj.ExtensionDictionary.IsNull)
            {
                return null;
            }

            DataEnvelope? envelope = obj.IsErased ? EnvelopeStore.ReadErased(tr, obj) : EnvelopeStore.Read(tr, obj);
            if (!WallRegionStorage.IsRegion(envelope))
            {
                return null;
            }

            try
            {
                return WallRegionStorage.Serializer.Unwrap(envelope!);
            }
            catch (System.Exception)
            {
                return null;
            }
        }
    }

    /// <summary>
    /// Tool đã vẽ một nét / hatch của vùng gộp RA SAO — ghi cuối thẻ vùng sau dấu <see cref="Mark"/> dạng "tên=giá trị" (25/12). Đang khác đi = người dùng tự đổi bằng lệnh AutoCAD → lần vẽ
    /// lại giữ nguyên thứ người dùng đổi (AGENTS mục 29, 37), chỉ đổi thứ do chính tool đặt.
    /// </summary>
    public sealed class RegionDrawn
    {
        /// <summary>Hết phần thẻ cũ, bắt đầu phần ghi này.</summary>
        public const string Mark = "@";

        internal const string SelfName = "self=", OuterName = "outer=";

        /// <summary>XData chứa mỗi chuỗi tối đa 255 ký tự.</summary>
        private const int MaxText = 255;

        /// <summary>Handle lúc vẽ (<see cref="WallEntities.TagRegion"/> tự ghi) — khác handle thật = bản chép / mảnh do EXPLODE.</summary>
        public long Self { get; set; }

        /// <summary>Hatch: handle polyline biên ngoài của vùng nó tô.</summary>
        public long Outer { get; set; }

        /// <summary>Layer tool đặt; đối tượng đang ở layer khác = người dùng tự đổi.</summary>
        public string Layer { get; set; } = string.Empty;

        /// <summary>Biên ngoài: vùng này tool có vẽ hatch — giờ không còn = người dùng đã xóa.</summary>
        public bool Hatched { get; set; }

        /// <summary>Biên ngoài: hatch của vùng đang tô riêng, không liên kết nét (nét biên bị cắt hở / bị xóa nét trong) — nét đủ lại thì nối liên kết lại.</summary>
        public bool Loose { get; set; }

        /// <summary>Hatch: mẫu, tỷ lệ, góc (radian) tool đặt.</summary>
        public string Pattern { get; set; } = string.Empty;

        public double Scale { get; set; }

        public double Angle { get; set; }

        /// <summary>Khung bao lúc vẽ (x nhỏ, y nhỏ, x lớn, y lớn); null = không ghi. Khác đi = người dùng đã dời riêng nó.</summary>
        public double[]? Box { get; set; }

        /// <summary>Đối tượng đang ở layer khác layer tool đặt.</summary>
        public bool MovedLayer(Entity entity) => Layer.Length > 0 && !string.Equals(entity.Layer, Layer, StringComparison.OrdinalIgnoreCase);

        /// <summary>Khung bao đang lệch khung bao lúc vẽ quá 1 mm.</summary>
        public bool MovedBox(double[]? now) => Box != null && now != null && Box.Zip(now, (a, b) => Math.Abs(a - b)).Any(d => d > 1);

        internal IEnumerable<string> Write()
        {
            yield return Mark;
            yield return SelfName + Self.ToString("X", CultureInfo.InvariantCulture);
            if (Outer != 0)
            {
                yield return OuterName + Outer.ToString("X", CultureInfo.InvariantCulture);
            }

            if (Layer.Length > 0 && Layer.Length + 6 <= MaxText)
            {
                yield return "layer=" + Layer;
            }

            if (Hatched)
            {
                yield return "hatched=1";
            }

            if (Loose)
            {
                yield return "loose=1";
            }

            if (Pattern.Length > 0)
            {
                yield return "pattern=" + Pattern;
                yield return "scale=" + Scale.ToString("R", CultureInfo.InvariantCulture);
                yield return "angle=" + Angle.ToString("R", CultureInfo.InvariantCulture);
            }

            if (Box != null)
            {
                yield return "box=" + string.Join(" ", Box.Select(v => v.ToString("0.###", CultureInfo.InvariantCulture)));
            }
        }

        internal static RegionDrawn? Read(IReadOnlyList<string> values)
        {
            int at = -1;
            for (int i = 4; i < values.Count && at < 0; i++)
            {
                at = values[i] == Mark ? i : -1;
            }

            if (at < 0)
            {
                return null;
            }

            var drawn = new RegionDrawn();
            foreach (string text in values.Skip(at + 1))
            {
                int equal = text.IndexOf('=');
                string value = text.Substring(equal + 1);
                switch (equal < 0 ? string.Empty : text.Substring(0, equal))
                {
                    case "self":
                        drawn.Self = Hex(value);
                        break;
                    case "outer":
                        drawn.Outer = Hex(value);
                        break;
                    case "layer":
                        drawn.Layer = value;
                        break;
                    case "hatched":
                        drawn.Hatched = value == "1";
                        break;
                    case "loose":
                        drawn.Loose = value == "1";
                        break;
                    case "pattern":
                        drawn.Pattern = value;
                        break;
                    case "scale":
                        drawn.Scale = Number(value);
                        break;
                    case "angle":
                        drawn.Angle = Number(value);
                        break;
                    case "box":
                        double[] box = value.Split(' ').Select(Number).ToArray();
                        drawn.Box = box.Length == 4 ? box : null;
                        break;
                }
            }

            return drawn;
        }

        private static long Hex(string text) => long.TryParse(text, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out long value) ? value : 0;

        private static double Number(string text) => double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out double value) ? value : 0;
    }

    /// <summary>Nét tim bị sửa đỉnh / SCALE (<see cref="WallEntities.VertexEdit"/>).</summary>
    public sealed class CarrierVertexEdit
    {
        public CarrierVertexEdit(Wall raw, List<BulgePoint> vertices, bool closed, double? scale, bool moved)
        {
            Raw = raw;
            Vertices = vertices;
            Closed = closed;
            Scale = scale;
            Moved = moved;
        }

        /// <summary>Dữ liệu tường như tool ghi (chưa gộp phép dời) — nền để đọc nét tim mới (cửa ở chỗ cũ trên bản vẽ).</summary>
        public Wall Raw { get; }

        public List<BulgePoint> Vertices { get; }

        public bool Closed { get; }

        /// <summary>Bị SCALE (tỷ lệ) → không áp: tường không co giãn được.</summary>
        public double? Scale { get; }

        /// <summary>Mốc cũng bị dời (STRETCH bắt cả mốc / MOVE rồi sửa đỉnh).</summary>
        public bool Moved { get; }
    }
}
