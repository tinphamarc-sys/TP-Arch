using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Runtime.Serialization;
using TPArch.Core.Persistence;

namespace TPArch.Core.Interop
{
    /// <summary>
    /// Dấu vân tay của MỘT đối tượng tool vẽ (block reference cấp ngoài cùng) — trạng thái lúc tool ghi lần cuối (ADR-0011, spec
    /// docs/specs/interop/README.md). Cũng dùng làm "hiện trạng" khi quét: cùng các trường, đọc từ bản vẽ. So hai bản → biết đối tác sửa gì.
    /// </summary>
    [DataContract]
    public sealed class BimFingerprint
    {
        public BimFingerprint()
        {
            SetDefaults();
        }

        /// <summary>Mã BIM ổn định của đối tượng (không đổi khi tool vẽ lại; COPY của AutoCAD làm trùng mã → bản sao).</summary>
        [DataMember(Name = "id", Order = 1)]
        public string BimId { get; set; } = null!;

        /// <summary>Loại (<see cref="BimKinds"/>).</summary>
        [DataMember(Name = "kind", Order = 2)]
        public string Kind { get; set; } = null!;

        /// <summary>Handle lúc ghi — COPY giữ nguyên vân tay nhưng handle mới → nhận ra bản sao.</summary>
        [DataMember(Name = "handle", Order = 3)]
        public long Handle { get; set; }

        /// <summary>Tên block thật (block động: tên block gốc, không phải *U).</summary>
        [DataMember(Name = "block", Order = 4)]
        public string Block { get; set; } = null!;

        [DataMember(Name = "x", Order = 5)]
        public double X { get; set; }

        [DataMember(Name = "y", Order = 6)]
        public double Y { get; set; }

        /// <summary>Góc xoay (radian).</summary>
        [DataMember(Name = "rotation", Order = 7)]
        public double Rotation { get; set; }

        [DataMember(Name = "scaleX", Order = 8)]
        public double ScaleX { get; set; }

        [DataMember(Name = "scaleY", Order = 9)]
        public double ScaleY { get; set; }

        [DataMember(Name = "layer", Order = 10)]
        public string Layer { get; set; } = null!;

        /// <summary>Thuộc tính: tên (chữ HOA) → chữ.</summary>
        [DataMember(Name = "attributes", Order = 11)]
        public Dictionary<string, string> Attributes { get; set; } = null!;

        /// <summary>Tham số động: tên → giá trị (chuỗi, số theo InvariantCulture).</summary>
        [DataMember(Name = "dynamic", Order = 12)]
        public Dictionary<string, string> Dynamic { get; set; } = null!;

        /// <summary>Băm hình bên trong block (rỗng = không so).</summary>
        [DataMember(Name = "geometry", Order = 13, EmitDefaultValue = false)]
        public string Geometry { get; set; } = null!;

        /// <summary>Lúc tool ghi (UTC, ISO 8601).</summary>
        [DataMember(Name = "writtenAt", Order = 14, EmitDefaultValue = false)]
        public string WrittenAt { get; set; } = null!;

        /// <summary>
        /// Layer tool đã đặt cho đối tượng, chỉ ghi khi người dùng đã chuyển nó sang layer khác (<see cref="Layer"/> là layer của người dùng). Trống = lúc ghi đang ở đúng layer tool đặt.
        /// </summary>
        [DataMember(Name = "toolLayer", Order = 15, EmitDefaultValue = false)]
        public string? ToolLayer { get; set; }

        public bool Mirrored => (ScaleX * ScaleY) < 0;

        /// <summary>Người dùng đã chuyển đối tượng sang layer khác layer tool đặt → tool vẽ lại cũng để yên layer đó (AGENTS mục 29, 37).</summary>
        /// <param name="layer">Layer đối tượng đang nằm.</param>
        public bool MovedLayer(string layer)
        {
            string set = string.IsNullOrEmpty(ToolLayer) ? Layer : ToolLayer!;
            return set.Length > 0 && !string.Equals(set, layer, StringComparison.OrdinalIgnoreCase);
        }

        public BimFingerprint Clone()
        {
            var copy = (BimFingerprint)MemberwiseClone();
            copy.Attributes = new Dictionary<string, string>(Attributes ?? new Dictionary<string, string>(), StringComparer.OrdinalIgnoreCase);
            copy.Dynamic = new Dictionary<string, string>(Dynamic ?? new Dictionary<string, string>(), StringComparer.OrdinalIgnoreCase);
            return copy;
        }

        [OnDeserializing]
        private void OnDeserializing(StreamingContext context) => SetDefaults();

        [OnDeserialized]
        private void OnDeserialized(StreamingContext context)
        {
            BimId ??= string.Empty;
            Kind ??= string.Empty;
            Block ??= string.Empty;
            Layer ??= string.Empty;
            Geometry ??= string.Empty;
            WrittenAt ??= string.Empty;
            Attributes = new Dictionary<string, string>(Attributes ?? new Dictionary<string, string>(), StringComparer.OrdinalIgnoreCase);
            Dynamic = new Dictionary<string, string>(Dynamic ?? new Dictionary<string, string>(), StringComparer.OrdinalIgnoreCase);
        }

        private void SetDefaults()
        {
            BimId = string.Empty;
            Kind = string.Empty;
            Block = string.Empty;
            Layer = string.Empty;
            Geometry = string.Empty;
            WrittenAt = string.Empty;
            ScaleX = 1;
            ScaleY = 1;
            Attributes = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            Dynamic = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        }
    }

    /// <summary>Loại đối tượng BIM (khóa <see cref="BimFingerprint.Kind"/>) + tên hiển thị.</summary>
    public static class BimKinds
    {
        public const string Tag = "tag";
        public const string Wall = "wall";
        public const string Door = "door";

        /// <summary>Hốc tường (spec walls/niche.md): block hốc đứng riêng mang dữ liệu <c>tpa.niche</c> — chưa có bộ áp file đối tác (như nét thấy).</summary>
        public const string Niche = "niche";

        /// <summary>Chỉ trần (spec interior/ceiling-molding.md): polyline thường mang dữ liệu <c>tpa.molding</c> — chưa có bộ áp file đối tác (như nét thấy).</summary>
        public const string Molding = "molding";

        /// <summary>Dầm, sàn, tường, cột vẽ rời trên mặt cắt / mặt đứng (spec ui/draw-any-view.md): polyline kín mang dữ liệu <c>tpa.sectionpart</c> — chưa có bộ áp file đối tác.</summary>
        public const string SectionPart = "sectionpart";
        public const string Column = "column";
        public const string Beam = "beam";
        public const string Slab = "slab";
        public const string Room = "room";
        public const string Furniture = "furniture";
        public const string Symbol = "symbol";
        public const string LevelMark = "levelmark";

        /// <summary>Trục cos (V4 06/12): Polyline mang dữ liệu <c>tpa.levelaxis</c> + ký hiệu cos + chữ tên — không có bộ áp file đối tác (như nét thấy).</summary>
        public const string LevelAxis = "levelaxis";
        public const string PlanTitle = "plantitle";
        public const string Sheet = "sheet";
        public const string SectionCut = "sectioncut";
        public const string Section = "section";
        public const string Callout = "callout";
        public const string Detail = "detail";
        public const string Grid = "grid";

        /// <summary>Một trục của một chỗ đặt lưới — block riêng (ADR-0012).</summary>
        public const string GridAxis = "gridaxis";

        /// <summary>Một bóng tên trục — block riêng 1:1 Scale = tỷ lệ (ADR-0020); sửa chữ = đổi tên trục.</summary>
        public const string GridBubble = "gridbubble";

        /// <summary>Khúc thứ hai trở đi của nét trục bị cắt (BREAK / TRIM) — đi cùng nét trục, không thành dòng riêng khi quét file đối tác.</summary>
        public const string GridAxisPiece = "gridaxispiece";
        public const string Schedule = "schedule";
        public const string SheetIndex = "sheetindex";

        /// <summary>Nét CAD thường (line / polyline) trên layer tường — đề xuất chuyển thành tường (nhận nuôi, I8b). Không có vân tay.</summary>
        public const string WallLine = "wallline";

        /// <summary>Nét thấy / khuất / mảnh tool chuẩn hóa từ nét đối tác (polyline, layer theo loại — chuẩn hóa xref 01/12).</summary>
        public const string SeenLine = "seenline";

        /// <summary>
        /// Vùng gộp tường nét rời (ADR-0021) bị sửa kiểu tool chưa hiểu / bị xóa / bị chép — dòng riêng của bảng thay đổi (W4b); vùng sửa hiểu được thành dòng
        /// của từng tường. Không có vân tay (dữ liệu vùng nằm trên polyline biên ngoài).
        /// </summary>
        public const string WallRegion = "wallregion";

        /// <summary>
        /// Loại sinh ra từ mô hình (tag, bảng thống kê / danh mục): tool vẽ lại theo mô hình nên vân tay mới bên đối tác không có nghĩa là đối
        /// tác sửa tay — chỉ so chỗ sửa tay (vân tay ↔ hiện trạng).
        /// </summary>
        public static bool IsDerived(string? kind) =>
            string.Equals(kind, Tag, StringComparison.Ordinal) || string.Equals(kind, Schedule, StringComparison.Ordinal)
            || string.Equals(kind, SheetIndex, StringComparison.Ordinal);

        public static string DisplayName(string? kind)
        {
            switch (kind)
            {
                case Tag:
                    return "Tag";
                case Wall:
                    return "Tường";
                case Door:
                    return "Cửa";
                case Niche:
                    return "Hốc tường";
                case Molding:
                    return "Chỉ trần";
                case SectionPart:
                    return "Cấu kiện mặt cắt";
                case Column:
                    return "Cột";
                case Beam:
                    return "Dầm";
                case Slab:
                    return "Sàn";
                case Room:
                    return "Phòng";
                case Furniture:
                    return "Nội thất";
                case Symbol:
                    return "Ký hiệu";
                case LevelMark:
                    return "Ký hiệu cos";
                case PlanTitle:
                    return "Tên bản vẽ";
                case Sheet:
                    return "Khung tên";
                case SectionCut:
                    return "Đường cắt";
                case Section:
                    return "Khung mặt cắt";
                case Callout:
                    return "Khung vùng trích";
                case Detail:
                    return "Khung trích đoạn";
                case Grid:
                    return "Lưới trục";
                case GridAxis:
                case GridAxisPiece:
                    return "Trục lưới";
                case GridBubble:
                    return "Bóng trục";
                case Schedule:
                    return "Bảng thống kê";
                case SheetIndex:
                    return "Danh mục bản vẽ";
                case WallLine:
                    return "Nét tường";
                case WallRegion:
                    return "Vùng tường";
                default:
                    return "Đối tượng";
            }
        }
    }

    /// <summary>
    /// Mục lục các đối tượng tool vẽ, kèm vân tay — tool ghi vào NOD mỗi lần LƯU file. File đối tác lưu bằng AutoCAD thường không cập nhật
    /// mục lục → trong file đối tác, mục lục = danh sách lúc gửi → biết đối tác đã xóa gì.
    /// </summary>
    [DataContract]
    public sealed class BimIndex
    {
        public BimIndex()
        {
            Items = new List<BimFingerprint>();
            SavedAt = string.Empty;
        }

        [DataMember(Name = "savedAt", Order = 1)]
        public string SavedAt { get; set; }

        [DataMember(Name = "items", Order = 2)]
        public List<BimFingerprint> Items { get; set; }

        [OnDeserialized]
        private void OnDeserialized(StreamingContext context)
        {
            SavedAt ??= string.Empty;
            Items ??= new List<BimFingerprint>();
            Items.RemoveAll(i => i is null);
        }
    }

    /// <summary>Khóa lưu + serializer của dữ liệu tương thích đối tác — khai báo ở MỘT chỗ (rule data-schema).</summary>
    public static class InteropStorage
    {
        /// <summary>Khóa trong Extension Dictionary của đối tượng (bên cạnh TPA_DATA).</summary>
        public const string FingerprintKey = "TPA_FP";

        public const string FingerprintType = "tpa.fp";

        /// <summary>Khóa NOD của mục lục.</summary>
        public const string IndexKey = "TPA_INDEX";

        public const string IndexType = "tpa.index";

        public static readonly EnvelopeSerializer<BimFingerprint> Fingerprints = new EnvelopeSerializer<BimFingerprint>(FingerprintType, 1);

        public static readonly EnvelopeSerializer<BimIndex> Index = new EnvelopeSerializer<BimIndex>(IndexType, 1);

        public static bool IsFingerprint(DataEnvelope? envelope) =>
            envelope != null && string.Equals(envelope.Type, FingerprintType, StringComparison.Ordinal);

        public static bool IsIndex(DataEnvelope? envelope) =>
            envelope != null && string.Equals(envelope.Type, IndexType, StringComparison.Ordinal);

        /// <summary>Thời điểm cho <see cref="BimFingerprint.WrittenAt"/> / <see cref="BimIndex.SavedAt"/>.</summary>
        public static string Stamp(DateTime utc) => utc.ToUniversalTime().ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture);

        /// <summary>
        /// Mục lục mới từ các đối tượng có vân tay trong bản vẽ: chỉ bản GỐC (handle khớp vân tay — bỏ bản do COPY tạo), mỗi mã một mục.
        /// </summary>
        public static BimIndex BuildIndex(IEnumerable<ScannedObject> objects, DateTime utc)
        {
            var index = new BimIndex { SavedAt = Stamp(utc) };
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (ScannedObject o in (objects ?? Array.Empty<ScannedObject>()).Where(o => o != null && o.IsOriginal && o.BimId.Length > 0))
            {
                if (seen.Add(o.BimId))
                {
                    index.Items.Add(o.Stored!.Clone());
                }
            }

            return index;
        }
    }
}
