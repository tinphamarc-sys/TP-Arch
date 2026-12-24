using System;
using System.Collections.Generic;
using System.Globalization;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Runtime;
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

        /// <summary>Handle polyline lớp phụ theo mặt.</summary>
        public List<(string Side, long Handle)> Layers { get; } = new List<(string, long)>();
    }

    /// <summary>Dấu XData của hatch / lớp phụ: polyline chủ, mặt (hoặc <see cref="SectionEntities.HatchSide"/>), vân hình lúc tool ghi.</summary>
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
                || !(ReadMark(carrier) is SectionMark mark) || mark.Self != carrier.Handle.Value || Belongs(carrier, mark, obj) is null)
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
        public static SectionFollower? Belongs(Polyline carrier, SectionMark mark, DBObject? obj)
        {
            if (!(ReadFollower(obj) is SectionFollower follower) || follower.Owner != mark.Self)
            {
                return null;
            }

            bool ours = obj is Hatch hatch
                ? hatch.Associative || Covers(carrier, hatch)
                : obj is Polyline layer && (follower.Shape == PolylineShapes.Of(layer)
                    || (!PolylineShapes.HasArc(carrier) && SectionShapes.AttachedLayer(mark.Kind, PolylineShapes.Vertices(carrier), follower.Side, PolylineShapes.Vertices(layer)) != null));
            return ours ? follower : null;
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
                if (TryOpen(tr, carrier.Database, handle, out DBObject? obj) && Belongs(carrier, mark, obj) is SectionFollower follower)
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

            if (!alive.Contains(HatchSide))
            {
                part.MaterialId = string.Empty;
            }

            part.Layers.RemoveAll(l => !alive.Contains(l.Side));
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

        private static void AddShape(List<string> texts, string shape)
        {
            for (int i = 0; i < shape.Length; i += Chunk)
            {
                texts.Add("s:" + shape.Substring(i, Math.Min(Chunk, shape.Length - i)));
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
