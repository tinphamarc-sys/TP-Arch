using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Runtime;
using TPArch.Core.Geometry;
using TPArch.Core.Persistence;
using TPArch.Core.Sections;

namespace TPArch.Cad.AutoCAD.Sections
{
    /// <summary>Dấu XData của polyline cấu kiện: handle lúc tool ghi (khác handle hiện tại → bản chép), mã, loại, vân hình, hatch và lớp phụ đi theo.</summary>
    public sealed class SectionMark
    {
        public long Self { get; set; }

        public string Id { get; set; } = string.Empty;

        /// <summary>Loại cấu kiện (<c>SolidKinds</c>) — đọc nhanh khi dò quanh con trỏ, khỏi mở dữ liệu.</summary>
        public string Kind { get; set; } = string.Empty;

        /// <summary>Vân hình lúc tool ghi (<see cref="PolylineShapes.Of"/>) — khác = người dùng vừa sửa.</summary>
        public string Shape { get; set; } = string.Empty;

        /// <summary>Handle hatch (0 = không có).</summary>
        public long Hatch { get; set; }

        /// <summary>Handle nét phụ theo tên: lớp vữa (<c>SectionLayer.Key</c>), khung cửa, lanh tô, vữa bọc, hatch của chúng (<c>SectionBit.Key</c>).</summary>
        public List<(string Side, long Handle)> Layers { get; } = new List<(string, long)>();

        /// <summary>Cửa, hốc: bản sao dữ liệu ngay trong dấu — nét đã bị xóa chỉ còn đọc được dấu, vẫn phải biết đã khoét tường thế nào để liền lại.</summary>
        public SectionPart? Hole { get; set; }
    }

    /// <summary>Dấu XData của hatch / lớp phụ / nét của cửa: polyline chủ, tên nét (hoặc <see cref="SectionEntities.HatchSide"/>), vân hình lúc tool ghi.</summary>
    public sealed class SectionFollower
    {
        public long Owner { get; set; }

        public string Side { get; set; } = string.Empty;

        public string Shape { get; set; } = string.Empty;
    }

    /// <summary>
    /// CẤU KIỆN VẼ RỜI trên mặt cắt / mặt đứng (spec docs/specs/ui/draw-any-view.md): polyline kín THƯỜNG mang dữ liệu <see cref="SectionPartStorage"/> + dấu <see cref="CarrierApp"/>; hatch liên
    /// kết và polyline lớp phụ (vữa, hoàn thiện) mang dấu <see cref="FollowerApp"/>. Không gộp GROUP, không khóa: người dùng sửa từng nét như nét AutoCAD thường. Chỉ đọc / ghi dấu — vẽ ở
    /// <see cref="SectionWriter"/>, nhận lại sửa tay ở <see cref="SectionSync"/>.
    /// </summary>
    public static class SectionEntities
    {
        public const string CarrierApp = "TPA_MC";

        public const string FollowerApp = "TPA_MC_NET";

        /// <summary>"Mặt" của hatch trong <see cref="SectionFollower.Side"/>.</summary>
        public const string HatchSide = "hatch";

        private const int Chunk = 200;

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

        /// <summary>Bản vẽ từng có cấu kiện vẽ rời chưa (tên dấu đã đăng ký) — hỏi trước khi quét.</summary>
        public static bool Any(Transaction tr, Database db) => ((RegAppTable)tr.GetObject(db.RegAppTableId, OpenMode.ForRead)).Has(CarrierApp);

        /// <summary>Dữ liệu cấu kiện; không phải / hỏng → null. Đối tượng đã xóa không đọc được dữ liệu (chỉ còn dấu).</summary>
        public static SectionPart? Read(Transaction tr, DBObject? obj)
        {
            if (!(obj is Polyline polyline) || polyline.ExtensionDictionary.IsNull || !IsCarrier(polyline))
            {
                return null;
            }

            try
            {
                DataEnvelope? envelope = EnvelopeStore.Read(tr, polyline);
                return SectionPartStorage.Is(envelope) ? SectionPartStorage.Serializer.Unwrap(envelope!) : null;
            }
            catch (System.Exception)
            {
                return null;
            }
        }

        public static SectionPart? Read(Transaction tr, ObjectId id) =>
            id.IsNull || id.IsErased || !id.ObjectClass.IsDerivedFrom(PolylineClass) ? null : Read(tr, tr.GetObject(id, OpenMode.ForRead));

        /// <summary>
        /// Polyline cấu kiện của món đang bấm: chính nó, hoặc chủ của hatch / lớp phụ (chỉ khi chủ còn đó và đúng là đang dùng món này — bản chép lẻ của lớp vữa không kéo theo cấu kiện gốc).
        /// </summary>
        public static ObjectId CarrierOf(Transaction tr, DBObject? obj)
        {
            if (obj is null)
            {
                return ObjectId.Null;
            }

            if (IsCarrier(obj))
            {
                return obj.ObjectId;
            }

            if (!(ReadFollower(obj) is SectionFollower follower) || !TryOpen(tr, obj.Database, follower.Owner, out DBObject? owner) || !(owner is Polyline carrier)
                || !(ReadMark(carrier) is SectionMark mark) || mark.Self != carrier.Handle.Value || Belongs(tr, carrier, mark, obj) is null)
            {
                return ObjectId.Null;
            }

            long handle = obj.Handle.Value;
            return mark.Hatch == handle || mark.Layers.Exists(l => l.Handle == handle) ? carrier.ObjectId : ObjectId.Null;
        }

        /// <summary>
        /// Món phụ còn thuộc về nét bao này → dấu của nó: tool vẽ và chưa ai đụng, hoặc đã sửa mà vẫn áp đúng mặt. Người dùng đã kéo riêng nó đi chỗ khác → null: từ đó là nét của người dùng, tool
        /// không dời về, không xóa theo (AGENTS.md mục 37).
        /// </summary>
        public static SectionFollower? Belongs(Transaction tr, Polyline carrier, SectionMark mark, DBObject? obj)
        {
            if (!(ReadFollower(obj) is SectionFollower follower) || follower.Owner != mark.Self)
            {
                return null;
            }

            if (obj is Hatch hatch)
            {
                return hatch.Associative || (BoundaryOf(tr, carrier, mark, follower.Side) is Polyline boundary && Covers(boundary, hatch)) ? follower : null;
            }

            if (!(obj is Polyline line))
            {
                return null;
            }

            if (follower.Shape == PolylineShapes.Of(line))
            {
                return follower;
            }

            if (PolylineShapes.HasArc(carrier))
            {
                return null;
            }

            List<Vector2> outline = PolylineShapes.Vertices(carrier), points = PolylineShapes.Vertices(line);
            bool ours = mark.Hole != null
                ? SectionShapes.Same(Expected(mark, outline).FirstOrDefault(b => b.Key == follower.Side)?.Points, points)
                : SectionShapes.AttachedLayer(mark.Kind, outline, SectionSides.Of(follower.Side), points) != null;
            return ours ? follower : null;
        }

        /// <summary>Nét của ô ở chỗ đang đứng (sau khi người dùng dời, xoay, lật, phóng, kéo giãn cả cụm) theo dữ liệu trong dấu.</summary>
        public static List<SectionBit> Expected(SectionMark mark, IReadOnlyList<Vector2> outline)
        {
            if (!(mark.Hole is SectionPart hole))
            {
                return new List<SectionBit>();
            }

            SectionPart part = hole.Clone();
            Rescale(part, PolylineShapes.Parse(mark.Shape), outline);
            return SectionHoles.Bits(part, outline);
        }

        /// <summary>Ô vừa SCALE đều → số đo trong dữ liệu nhân theo.</summary>
        public static bool Rescale(SectionPart part, IReadOnlyList<Vector2> before, IReadOnlyList<Vector2> now)
        {
            if (!part.IsHole || !(SectionFrame.Of(before) is SectionFrame a) || !(SectionFrame.Of(now) is SectionFrame b))
            {
                return false;
            }

            double x = b.Width / a.Width, y = b.Height / a.Height;
            if (Math.Abs(x - y) > 2e-3 || Math.Abs(x - 1) < 2e-3)
            {
                return false;
            }

            SectionHoles.Rescale(part, x);
            return true;
        }

        /// <summary>Nét bao của một hatch: chính cấu kiện, hoặc nét của cửa mà nó tô (lanh tô).</summary>
        private static Polyline? BoundaryOf(Transaction tr, Polyline carrier, SectionMark mark, string side)
        {
            if (!side.EndsWith(SectionHoles.HatchSuffix, StringComparison.Ordinal))
            {
                return carrier;
            }

            string key = side.Substring(0, side.Length - SectionHoles.HatchSuffix.Length);
            long handle = mark.Layers.Where(l => l.Side == key).Select(l => l.Handle).FirstOrDefault();
            return TryOpen(tr, carrier.Database, handle, out DBObject? obj) ? obj as Polyline : null;
        }

        /// <summary>Hatch và lớp phụ CÒN SỐNG của cấu kiện, kèm dấu của chúng (đã kiểm: dấu trỏ đúng về polyline này, chưa bị người dùng kéo đi riêng).</summary>
        public static List<(ObjectId Id, SectionFollower Mark)> Followers(Transaction tr, Polyline carrier, SectionMark? mark = null)
        {
            var result = new List<(ObjectId, SectionFollower)>();
            mark ??= ReadMark(carrier);
            if (mark is null)
            {
                return result;
            }

            foreach (long handle in Handles(mark))
            {
                if (TryOpen(tr, carrier.Database, handle, out DBObject? obj) && Belongs(tr, carrier, mark, obj) is SectionFollower follower)
                {
                    result.Add((obj!.ObjectId, follower));
                }
            }

            return result;
        }

        /// <summary>Bỏ khỏi dữ liệu thứ người dùng đã tự xóa trên bản vẽ (hatch, lớp vữa) — bảng nhỏ hiện đúng cái đang có, bật lại là vẽ lại.</summary>
        public static void TrimMissing(Transaction tr, Polyline carrier, SectionPart part)
        {
            var alive = new HashSet<string>(StringComparer.Ordinal);
            foreach ((ObjectId _, SectionFollower follower) in Followers(tr, carrier))
            {
                alive.Add(follower.Side);
            }

            if (part.IsHole)
            {
                MarkMissing(part, PolylineShapes.Vertices(carrier), alive);
                return;
            }

            if (!alive.Contains(HatchSide))
            {
                part.MaterialId = string.Empty;
            }

            part.Layers.RemoveAll(l => !alive.Contains(l.Key));
        }

        /// <summary>Cửa, hốc: nét đáng lẽ có mà không còn trên bản vẽ = người dùng đã xóa → ghi nhớ, không vẽ lại.</summary>
        public static void MarkMissing(SectionPart part, IReadOnlyList<Vector2> outline, ICollection<string> alive)
        {
            foreach (SectionBit bit in SectionHoles.Bits(part, outline))
            {
                if (!alive.Contains(bit.Key))
                {
                    part.Hole!.SetOff(bit.Key, true);
                }
                else if (bit.MaterialId.Length > 0 && !alive.Contains(bit.Key + SectionHoles.HatchSuffix))
                {
                    part.Hole!.SetOff(bit.Key + SectionHoles.HatchSuffix, true);
                }
            }
        }

        /// <summary>
        /// Dữ liệu ĐÚNG VỚI NÉT ĐANG CÓ: bỏ thứ người dùng đã xóa, bề dày và chiều dài lớp vữa đọc lại từ polyline vữa (người dùng có thể vừa kéo riêng nó). Dùng khi khoét / liền tường.
        /// </summary>
        public static SectionPart? ReadActual(Transaction tr, Polyline carrier)
        {
            if (!(Read(tr, carrier) is SectionPart part))
            {
                return null;
            }

            TrimMissing(tr, carrier, part);
            if (part.Layers.Count == 0 || PolylineShapes.HasArc(carrier))
            {
                return part;
            }

            List<Vector2> outline = PolylineShapes.Vertices(carrier);
            var layers = new List<SectionLayer>();
            foreach ((ObjectId id, SectionFollower follower) in Followers(tr, carrier))
            {
                if (tr.GetObject(id, OpenMode.ForRead) is Polyline line)
                {
                    SectionLayer? now = SectionShapes.AttachedLayer(part.Kind, outline, SectionSides.Of(follower.Side), PolylineShapes.Vertices(line)) ?? part.Layers.Find(l => l.Key == follower.Side);
                    if (now != null && !layers.Exists(l => l.Key == now.Key))
                    {
                        layers.Add(now);
                    }
                }
            }

            part.Layers = layers;
            return part;
        }

        public static IEnumerable<long> Handles(SectionMark mark)
        {
            if (mark.Hatch != 0)
            {
                yield return mark.Hatch;
            }

            foreach ((string _, long handle) in mark.Layers)
            {
                yield return handle;
            }
        }

        /// <summary>Mở đối tượng còn sống theo handle để đọc.</summary>
        public static bool TryOpen(Transaction tr, Database db, long handle, out DBObject? obj)
        {
            obj = null;
            if (handle == 0 || !db.TryGetObjectId(new Handle(handle), out ObjectId id) || id.IsNull || id.IsErased)
            {
                return false;
            }

            obj = tr.GetObject(id, OpenMode.ForRead);
            return obj != null;
        }

        public static SectionMark? ReadMark(DBObject? obj)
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

                var mark = new SectionMark();
                var hole = new StringBuilder();
                foreach (string text in Strings(data))
                {
                    int cut = text.IndexOf(':');
                    if (cut <= 0)
                    {
                        continue;
                    }

                    string value = text.Substring(cut + 1);
                    switch (text.Substring(0, cut))
                    {
                        case "h":
                            mark.Self = Parse(value);
                            break;
                        case "id":
                            mark.Id = value;
                            break;
                        case "k":
                            mark.Kind = value;
                            break;
                        case "s":
                            mark.Shape += value;
                            break;
                        case "d":
                            hole.Append(value);
                            break;
                        case "f":
                            mark.Hatch = Parse(value);
                            break;
                        case "l":
                            int equal = value.IndexOf('=');
                            if (equal > 0 && Parse(value.Substring(equal + 1)) is long layer && layer != 0)
                            {
                                mark.Layers.Add((value.Substring(0, equal), layer));
                            }

                            break;
                    }
                }

                mark.Hole = Unpack(hole.ToString());
                return mark;
            }
        }

        /// <summary>Ghi dấu lên polyline (đã mở ghi): handle + vân hình lấy theo hiện trạng.</summary>
        public static void WriteMark(Transaction tr, Polyline carrier, SectionMark mark)
        {
            SymbolTables.EnsureRegApp(tr, carrier.Database, CarrierApp);
            mark.Self = carrier.Handle.Value;
            mark.Shape = PolylineShapes.Of(carrier);
            var texts = new List<string> { "h:" + Hex(mark.Self), "id:" + mark.Id, "k:" + mark.Kind };
            AddShape(texts, mark.Shape);
            if (mark.Hatch != 0)
            {
                texts.Add("f:" + Hex(mark.Hatch));
            }

            foreach ((string side, long handle) in mark.Layers)
            {
                texts.Add("l:" + side + "=" + Hex(handle));
            }

            if (mark.Hole != null)
            {
                AddChunks(texts, "d:", Pack(mark.Hole));
            }

            Write(carrier, CarrierApp, texts);
        }

        public static SectionFollower? ReadFollower(DBObject? obj)
        {
            if (obj is null)
            {
                return null;
            }

            using (ResultBuffer? data = obj.GetXDataForApplication(FollowerApp))
            {
                if (data is null)
                {
                    return null;
                }

                var follower = new SectionFollower();
                foreach (string text in Strings(data))
                {
                    if (text.StartsWith("o:", StringComparison.Ordinal))
                    {
                        follower.Owner = Parse(text.Substring(2));
                    }
                    else if (text.StartsWith("e:", StringComparison.Ordinal))
                    {
                        follower.Side = text.Substring(2);
                    }
                    else if (text.StartsWith("s:", StringComparison.Ordinal))
                    {
                        follower.Shape += text.Substring(2);
                    }
                }

                return follower;
            }
        }

        /// <summary>Ghi dấu lên hatch / lớp phụ (đã mở ghi).</summary>
        public static void WriteFollower(Transaction tr, Entity entity, long owner, string side)
        {
            SymbolTables.EnsureRegApp(tr, entity.Database, FollowerApp);
            var texts = new List<string> { "o:" + Hex(owner), "e:" + side };
            if (entity is Polyline polyline)
            {
                AddShape(texts, PolylineShapes.Of(polyline));
            }

            Write(entity, FollowerApp, texts);
        }

        /// <summary>Bỏ dấu + dữ liệu của tool: từ đây là nét AutoCAD thường, giữ nguyên hình, màu, layer.</summary>
        public static void Release(Transaction tr, Entity entity)
        {
            if (!entity.IsWriteEnabled)
            {
                entity.UpgradeOpen();
            }

            foreach (string app in new[] { CarrierApp, FollowerApp })
            {
                bool has;
                using (ResultBuffer? data = entity.GetXDataForApplication(app))
                {
                    has = data != null;
                }

                if (has)
                {
                    using (var clear = new ResultBuffer(new TypedValue((int)DxfCode.ExtendedDataRegAppName, app)))
                    {
                        entity.XData = clear; // chỉ tên ứng dụng = gỡ XData của ứng dụng đó
                    }
                }
            }

            EnvelopeStore.StripData(tr, entity);
        }

        /// <summary>Hatch hết liên kết mà vẫn nằm đúng trong nét bao (lưu qua phần mềm khác…).</summary>
        private static bool Covers(Polyline carrier, Hatch hatch)
        {
            try
            {
                Extents3d a = carrier.GeometricExtents, b = hatch.GeometricExtents;
                return a.MinPoint.DistanceTo(b.MinPoint) <= 1 && a.MaxPoint.DistanceTo(b.MaxPoint) <= 1;
            }
            catch (Autodesk.AutoCAD.Runtime.Exception)
            {
                return true; // hatch chưa dựng được khung bao: coi như chưa ai đụng
            }
        }

        private static void Write(Entity entity, string app, List<string> texts)
        {
            var values = new List<TypedValue> { new TypedValue((int)DxfCode.ExtendedDataRegAppName, app) };
            foreach (string text in texts)
            {
                values.Add(new TypedValue((int)DxfCode.ExtendedDataAsciiString, text));
            }

            using (var buffer = new ResultBuffer(values.ToArray()))
            {
                entity.XData = buffer;
            }
        }

        private static void AddShape(List<string> texts, string shape) => AddChunks(texts, "s:", shape);

        private static void AddChunks(List<string> texts, string prefix, string value)
        {
            for (int i = 0; i < value.Length; i += Chunk)
            {
                texts.Add(prefix + value.Substring(i, Math.Min(Chunk, value.Length - i)));
            }
        }

        /// <summary>JSON chỉ chữ ASCII: một chuỗi XData tối đa 255 byte, chữ có dấu tính nhiều byte.</summary>
        private static string Pack(SectionPart part)
        {
            var text = new StringBuilder();
            foreach (char c in JsonCodec.Serialize(part))
            {
                text.Append(c < 128 ? c.ToString() : "\\u" + ((int)c).ToString("x4", CultureInfo.InvariantCulture));
            }

            return text.ToString();
        }

        private static SectionPart? Unpack(string text)
        {
            if (text.Length == 0)
            {
                return null;
            }

            try
            {
                return JsonCodec.Deserialize<SectionPart>(text);
            }
            catch (System.Exception)
            {
                return null; // dấu bị phần mềm khác cắt cụt
            }
        }

        private static IEnumerable<string> Strings(ResultBuffer data)
        {
            foreach (TypedValue value in data.AsArray())
            {
                if (value.TypeCode == (short)DxfCode.ExtendedDataAsciiString && value.Value is string text)
                {
                    yield return text;
                }
            }
        }

        private static string Hex(long handle) => handle.ToString("X", CultureInfo.InvariantCulture);

        private static long Parse(string text) =>
            long.TryParse(text, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out long value) ? value : 0;
    }
}
