using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.Serialization;
using TPArch.Core.Persistence;

namespace TPArch.Core.Walls
{
    /// <summary>
    /// Chi tiết vẽ của một cửa (spec door-library.md): khuôn, cánh dày, góc mở, tỉ lệ cánh, block tự vẽ.
    /// Lưu NGAY TRONG cửa (WallOpening.Style) để bản vẽ tự đủ — mở trên máy không có thư viện vẫn vẽ đúng.
    /// <see cref="ModelId"/> / <see cref="ModelName"/> chỉ để biết cửa lấy từ model nào (thay / đồng bộ hàng loạt).
    /// Giá trị mặc định = ký hiệu gốc của tool (không khuôn, cánh là một nét, mở 90°, 2 cánh bằng nhau).
    /// </summary>
    [DataContract]
    public sealed class OpeningStyle
    {
        public const double MinSwingAngle = 15;
        public const double MaxSwingAngle = 180;

        public OpeningStyle()
        {
            SetDefaults();
        }

        /// <summary>Id model trong thư viện; rỗng = cửa thường của tool.</summary>
        [DataMember(Name = "modelId", Order = 1)]
        public string ModelId { get; set; } = null!;

        [DataMember(Name = "modelName", Order = 2)]
        public string ModelName { get; set; } = null!;

        /// <summary>Bề rộng khuôn cửa nhìn trên mặt bằng (mm), vẽ ở hai má; 0 = không vẽ khuôn.</summary>
        [DataMember(Name = "frameWidth", Order = 3)]
        public double FrameWidth { get; set; }

        /// <summary>Bề dày cánh (mm); 0 = cánh vẽ bằng một nét.</summary>
        [DataMember(Name = "leafThickness", Order = 4)]
        public double LeafThickness { get; set; }

        /// <summary>Góc mở vẽ trên mặt bằng (độ), 15–180.</summary>
        [DataMember(Name = "swingAngle", Order = 5)]
        public double SwingAngle { get; set; }

        /// <summary>Cửa 2 cánh: phần bề rộng của cánh phía bản lề (0,1–0,9); 0,5 = hai cánh bằng nhau.</summary>
        [DataMember(Name = "leafRatio", Order = 6)]
        public double LeafRatio { get; set; }

        /// <summary>Tên block tự vẽ (định nghĩa lưu ở thư viện, chèn vào bản vẽ khi dùng); rỗng = vẽ theo tham số.</summary>
        [DataMember(Name = "blockName", Order = 7)]
        public string BlockName { get; set; } = null!;

        /// <summary>Bề rộng ô cửa lúc vẽ block (mm) — block co giãn đều theo B / giá trị này.</summary>
        [DataMember(Name = "blockBaseWidth", Order = 8)]
        public double BlockBaseWidth { get; set; }

        /// <summary>
        /// Block là BLOCK ĐỘNG (vẽ bằng Block Editor — của người dùng / công ty, ADR-0011 I8): bảng ánh xạ tham số động / thuộc tính → thông số
        /// cửa. Bật thì cửa trong bản vẽ là CHÍNH block động đó ở cấp ngoài cùng (đối tác kéo tay nắm đổi rộng, lật bản lề…).
        /// </summary>
        [DataMember(Name = "dynamic", Order = 9, EmitDefaultValue = false)]
        public DoorBlockMap Dynamic { get; set; } = null!;

        /// <summary>Mẫu 3 mặt người dùng chọn trên bản vẽ (spec door-views.md); thiếu mặt nào → mặt đó vẽ hình mặc định.</summary>
        public List<DoorSample> Samples { get; set; } = null!;

        /// <summary>Vị trí mẫu trong bề dày tường (<see cref="DoorDepthPlacement"/>, câu 5).</summary>
        public string DepthPlacement { get; set; } = null!;

        // Chỉ ghi khi có mẫu / khác mặc định — JSON của cửa không dùng mẫu giữ y như trước (dấu dữ liệu, vân tay không đổi).
        [DataMember(Name = "samples", Order = 10, EmitDefaultValue = false)]
        private List<DoorSample>? SamplesData
        {
            get => Samples == null || Samples.Count == 0 ? null : Samples;
            set => Samples = value ?? new List<DoorSample>();
        }

        [DataMember(Name = "depthPlacement", Order = 11, EmitDefaultValue = false)]
        private string? DepthPlacementData
        {
            get => DoorDepthPlacement.Normalize(DepthPlacement) == DoorDepthPlacement.Open ? null : DepthPlacement;
            set => DepthPlacement = DoorDepthPlacement.Normalize(value);
        }

        /// <summary>Mẫu của một mặt (<see cref="DoorViewKind"/>); chưa chọn → null.</summary>
        public DoorSample? Sample(string view) => (Samples ?? new List<DoorSample>()).FirstOrDefault(x => x.View == view);

        /// <summary>Đặt / bỏ (null) mẫu của một mặt.</summary>
        public void SetSample(string view, DoorSample? sample)
        {
            Samples = (Samples ?? new List<DoorSample>()).Where(x => x.View != view).ToList();
            if (sample != null)
            {
                sample.View = view;
                Samples.Add(sample);
            }
        }

        public bool HasBlock => BlockName.Length > 0 && BlockBaseWidth > 0;

        /// <summary>Cửa vẽ bằng block động (có block + bảng ánh xạ bật).</summary>
        public bool IsDynamic => HasBlock && Dynamic.Enabled;

        public bool HasModel => ModelId.Length > 0;

        public OpeningStyle Clone()
        {
            var copy = (OpeningStyle)MemberwiseClone();
            copy.Dynamic = (Dynamic ?? new DoorBlockMap()).Clone();
            copy.Samples = (Samples ?? new List<DoorSample>()).Select(x => JsonCodec.Deserialize<DoorSample>(JsonCodec.Serialize(x))).ToList();
            return copy;
        }

        /// <summary>Kẹp giá trị về khoảng hợp lệ (dữ liệu cũ / nhập tay).</summary>
        public OpeningStyle Normalize()
        {
            ModelId ??= string.Empty;
            ModelName ??= string.Empty;
            BlockName ??= string.Empty;
            Dynamic = (Dynamic ?? new DoorBlockMap()).Normalize();
            Samples = (Samples ?? new List<DoorSample>()).Where(x => x != null && DoorViewKind.All.Contains(x.View)).GroupBy(x => x.View).Select(g => g.Last()).ToList();
            DepthPlacement = DoorDepthPlacement.Normalize(DepthPlacement);
            FrameWidth = Clean(FrameWidth, 0, 1000, 0);
            LeafThickness = Clean(LeafThickness, 0, 500, 0);
            SwingAngle = Clean(SwingAngle, MinSwingAngle, MaxSwingAngle, 90);
            LeafRatio = Clean(LeafRatio, 0.1, 0.9, 0.5);
            BlockBaseWidth = Clean(BlockBaseWidth, 0, 100000, 0);
            if (BlockBaseWidth <= 0)
            {
                BlockName = string.Empty;
            }

            return this;
        }

        /// <summary>Hai kiểu vẽ giống nhau (bỏ qua model) — để biết người dùng đã sửa chi tiết khác model chưa.</summary>
        public bool SameDrawing(OpeningStyle other) =>
            other != null
            && Math.Abs(FrameWidth - other.FrameWidth) < 1e-6
            && Math.Abs(LeafThickness - other.LeafThickness) < 1e-6
            && Math.Abs(SwingAngle - other.SwingAngle) < 1e-6
            && Math.Abs(LeafRatio - other.LeafRatio) < 1e-6
            && string.Equals(BlockName, other.BlockName, StringComparison.Ordinal)
            && Math.Abs(BlockBaseWidth - other.BlockBaseWidth) < 1e-6
            && (Dynamic ?? new DoorBlockMap()).SameAs(other.Dynamic)
            && DoorDepthPlacement.Normalize(DepthPlacement) == DoorDepthPlacement.Normalize(other.DepthPlacement)
            && JsonCodec.Serialize(Samples ?? new List<DoorSample>()) == JsonCodec.Serialize(other.Samples ?? new List<DoorSample>());

        private static double Clean(double value, double min, double max, double fallback)
        {
            if (double.IsNaN(value) || double.IsInfinity(value))
            {
                return fallback;
            }

            return Math.Min(Math.Max(value, min), max);
        }

        [OnDeserializing]
        private void OnDeserializing(StreamingContext context) => SetDefaults();

        [OnDeserialized]
        private void OnDeserialized(StreamingContext context) => Normalize();

        private void SetDefaults()
        {
            ModelId = string.Empty;
            ModelName = string.Empty;
            FrameWidth = 0;
            LeafThickness = 0;
            SwingAngle = 90;
            LeafRatio = 0.5;
            BlockName = string.Empty;
            BlockBaseWidth = 0;
            Dynamic = new DoorBlockMap();
            Samples = new List<DoorSample>();
            DepthPlacement = DoorDepthPlacement.Open;
        }
    }
}
