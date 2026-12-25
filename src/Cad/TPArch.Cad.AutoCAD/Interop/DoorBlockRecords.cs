using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using TPArch.Core.Persistence;
using TPArch.Core.Project;
using TPArch.Core.Walls;

namespace TPArch.Cad.AutoCAD.Interop
{
    /// <summary>
    /// Định nghĩa block cửa theo mẫu <c>&lt;Mã&gt;_CUA_&lt;mã&gt;_MB/MD/MC</c> (spec walls/door-views.md, DV4 — "đối tác sửa block bằng BEDIT → đọc lại"): lúc tool vẽ nội dung, ghi
    /// <see cref="DoorBlockInfo"/> (mặt, cửa nguồn, cỡ, vân tay nội dung) vào Extension Dictionary của định nghĩa; sau đó vân tay hiện tại khác vân tay đã ghi = có người sửa
    /// block (BEDIT / REFEDIT / file đối tác gửi lại) → <see cref="Edited"/> liệt kê để đọc lại thành mẫu. Vân tay: loại + layer + khung bao (0,1 mm) từng nét; bản chèn lồng
    /// (block động của mẫu) chỉ tính tên + tư thế — đối tác sửa chính block động thì AutoCAD tự cập nhật, không phải sửa block cửa.
    /// </summary>
    public static class DoorBlockRecords
    {
        public const string Key = "TPA_DOORBLOCK";

        /// <summary>Vân tay nội dung hiện tại của định nghĩa (chỉ đọc).</summary>
        public static string Print(Transaction tr, BlockTableRecord record)
        {
            var items = new List<string>();
            foreach (ObjectId id in record)
            {
                if (id.IsErased || !(tr.GetObject(id, OpenMode.ForRead) is Entity entity) || entity is AttributeDefinition)
                {
                    continue;
                }

                var numbers = new List<double>();
                string type = entity.GetType().Name;
                if (entity is BlockReference reference)
                {
                    string name = reference.IsDynamicBlock && tr.GetObject(reference.DynamicBlockTableRecord, OpenMode.ForRead) is BlockTableRecord dynamic
                        ? dynamic.Name
                        : reference.Name;
                    type += ":" + name;
                    numbers.AddRange(new[] { reference.Position.X, reference.Position.Y, reference.Rotation * 1000, reference.ScaleFactors.X * 1000, reference.ScaleFactors.Y * 1000 });
                }
                else
                {
                    try
                    {
                        Extents3d box = entity.GeometricExtents;
                        numbers.AddRange(new[] { box.MinPoint.X, box.MinPoint.Y, box.MaxPoint.X, box.MaxPoint.Y });
                    }
                    catch (Autodesk.AutoCAD.Runtime.Exception)
                    {
                        // Không có khung bao (nét rỗng) — chỉ loại + layer.
                    }

                    if (entity is Polyline polyline)
                    {
                        numbers.Add(polyline.NumberOfVertices);
                    }
                    else if (entity is Hatch hatch)
                    {
                        type += ":" + hatch.PatternName;
                        numbers.Add(hatch.PatternAngle * 1000);
                        numbers.Add(hatch.NumberOfLoops);
                    }
                }

                items.Add(DeployFingerprint.Of(type, entity.Layer, numbers));
            }

            items.Sort(StringComparer.Ordinal);
            return DeployFingerprint.Hash(string.Join(";", items));
        }

        /// <summary>Ghi thông tin + vân tay nội dung VỪA vẽ (gọi ngay sau khi tool vẽ nội dung định nghĩa, trong cùng giao dịch).</summary>
        public static void Write(Transaction tr, BlockTableRecord record, DoorBlockInfo info)
        {
            if (tr is null || record is null || info is null)
            {
                return;
            }

            info.Print = Print(tr, record);
            EnvelopeStore.WriteKey(tr, record, Key, new DataEnvelope(DoorBlockInfo.Type, 1, JsonCodec.Serialize(info)));
        }

        /// <summary>
        /// Block đã có thông tin nhưng chưa biết cửa nguồn (vd. block mẫu do bảng cửa dựng trước) → ghi mã cửa <paramref name="openingId"/>, GIỮ vân tay cũ (sửa BEDIT chưa đọc vẫn còn
        /// là sửa). Đã có nguồn / không có thông tin → không đổi.
        /// </summary>
        public static void SetSource(Transaction tr, BlockTableRecord record, string openingId)
        {
            if (tr is null || record is null || string.IsNullOrEmpty(openingId) || !(Read(tr, record) is DoorBlockInfo info) || info.OpeningId.Length > 0)
            {
                return;
            }

            info.OpeningId = openingId;
            if (!record.IsWriteEnabled)
            {
                record.UpgradeOpen();
            }

            EnvelopeStore.WriteKey(tr, record, Key, new DataEnvelope(DoorBlockInfo.Type, 1, JsonCodec.Serialize(info)));
        }

        /// <summary>Thông tin tool đã ghi; block cũ (trước DV4) / block khác → null.</summary>
        public static DoorBlockInfo? Read(Transaction tr, BlockTableRecord record)
        {
            try
            {
                DataEnvelope? envelope = record is null ? null : EnvelopeStore.ReadKey(tr, record, Key);
                return envelope is null || envelope.Type != DoorBlockInfo.Type ? null : JsonCodec.Deserialize<DoorBlockInfo>(envelope.Payload);
            }
            catch (Exception)
            {
                return null; // dữ liệu hỏng — coi như block thường
            }
        }

        /// <summary>
        /// Định nghĩa block cửa có nội dung khác lúc tool vẽ (chỉ đọc): (định nghĩa, tên, thông tin, nét đọc được trong toạ độ block). Nhanh — chỉ duyệt block có
        /// dữ liệu cửa của tool.
        /// </summary>
        public static List<(ObjectId Id, string Name, DoorBlockInfo Info, List<DoorSampleShape> Shapes)> Edited(Transaction tr, Database db)
        {
            var result = new List<(ObjectId, string, DoorBlockInfo, List<DoorSampleShape>)>();
            var table = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead);
            foreach (ObjectId id in table)
            {
                if (!(tr.GetObject(id, OpenMode.ForRead) is BlockTableRecord record) || record.IsLayout || record.IsAnonymous || record.IsFromExternalReference
                    || record.ExtensionDictionary.IsNull || !(Read(tr, record) is DoorBlockInfo info) || info.Print.Length == 0)
                {
                    continue;
                }

                if (Print(tr, record) == info.Print)
                {
                    continue;
                }

                var ids = new List<ObjectId>();
                foreach (ObjectId entity in record)
                {
                    ids.Add(entity);
                }

                result.Add((id, record.Name, info, DoorSampleReader.Read(tr, ids, notes: true))); // chữ trong block giữ qua BEDIT
            }

            return result;
        }

        /// <summary>Ghi lại vân tay hiện tại (đã đọc lại sửa của block này — lần sau không đọc lại nữa nếu tool chưa vẽ lại).</summary>
        public static void Accept(Transaction tr, BlockTableRecord record)
        {
            if (Read(tr, record) is DoorBlockInfo info)
            {
                Write(tr, record, info);
            }
        }

        /// <summary>Số → chuỗi bất biến (tên thông báo).</summary>
        public static string Size(DoorBlockInfo info) =>
            info.View == DoorViewKind.Plan
                ? Math.Round(info.Width).ToString(CultureInfo.InvariantCulture)
                : Math.Round(info.Width).ToString(CultureInfo.InvariantCulture) + " × " + Math.Round(info.Height).ToString(CultureInfo.InvariantCulture);
    }

    /// <summary>
    /// Nơi ghi mẫu cho CỬA TOOL VẼ (module Tường đăng ký) — module Công trình đọc ngược block cửa sửa bằng BEDIT không biết dữ liệu tường. Trả nhãn ngắn ("D1") nếu đã ghi, null
    /// nếu mã cửa không phải của module đó. <c>block</c> = định nghĩa block vừa sửa: cửa nguồn đã bị xóa → module tìm cửa khác còn dùng block đó (14/12). Gọi trong lệnh (document
    /// đã khóa), mỗi lần một giao dịch riêng.
    /// </summary>
    public static class DoorSampleWriters
    {
        private static readonly List<Func<Database, string, string, DoorSample, ObjectId, string?>> Writers = new List<Func<Database, string, string, DoorSample, ObjectId, string?>>();

        public static void Register(Func<Database, string, string, DoorSample, ObjectId, string?> writer)
        {
            if (writer != null && !Writers.Contains(writer))
            {
                Writers.Add(writer);
            }
        }

        public static string? Write(Database db, string openingId, string view, DoorSample sample, ObjectId block)
        {
            foreach (Func<Database, string, string, DoorSample, ObjectId, string?> writer in Writers.ToList())
            {
                if (writer(db, openingId, view, sample, block) is string label)
                {
                    return label;
                }
            }

            return null;
        }
    }
}

namespace TPArch.Cad.AutoCAD.Interop
{
    /// <summary>Yêu cầu định nghĩa block mẫu MỘT mặt của cửa (<see cref="DoorViewBlocks"/>).</summary>
    public sealed class DoorViewBlockRequest
    {
        /// <summary>Mã cửa (tên block <c>&lt;Mã&gt;_CUA_&lt;mã&gt;_MD/MC</c>).</summary>
        public string Code { get; set; } = string.Empty;

        /// <summary>Mặt (<see cref="DoorViewKind"/>).</summary>
        public string View { get; set; } = DoorViewKind.Elevation;

        public DoorSample Sample { get; set; } = new DoorSample();

        public double Width { get; set; }

        public double Height { get; set; }

        /// <summary>Mặt cắt: bề sâu theo tường; null = đúng bề sâu mẫu.</summary>
        public double? SectionDepth { get; set; }

        /// <summary>Nét cắt (cửa trên mặt cắt) thay vì nét thấy.</summary>
        public bool Cut { get; set; }

        /// <summary>Bản chèn sẽ bị lật.</summary>
        public bool Mirror { get; set; }

        /// <summary>Kết quả: mẫu có chữ nên block đã lật sẵn nét → chèn thẳng, không lật nữa.</summary>
        public bool MirroredContent { get; set; }

        /// <summary>Mã ô cửa nguồn — ghi vào định nghĩa để đọc ngược sửa BEDIT (DV4).</summary>
        public string OpeningId { get; set; } = string.Empty;

        public List<string> Warnings { get; } = new List<string>();
    }

    /// <summary>
    /// Định nghĩa block mẫu MẶT ĐỨNG / MẶT CẮT của cửa — CÙNG block với hình triển khai / bảng cửa (<c>&lt;Mã&gt;_CUA_&lt;mã&gt;_MD/MC</c>, module Công trình dựng, đăng ký ở đây) —
    /// cho cửa kéo ra từ ô mẫu trên mini panel cửa (module Tường, 14/12). Chưa đăng ký / không dựng được → Null. Gọi trong giao dịch đang mở của lệnh.
    /// </summary>
    public static class DoorViewBlocks
    {
        private static Func<Transaction, Database, DoorViewBlockRequest, ObjectId>? _maker;

        public static void Register(Func<Transaction, Database, DoorViewBlockRequest, ObjectId> maker) => _maker = maker;

        public static ObjectId Ensure(Transaction tr, Database db, DoorViewBlockRequest request) =>
            _maker is null || tr is null || db is null || request is null ? ObjectId.Null : _maker(tr, db, request);
    }
}
