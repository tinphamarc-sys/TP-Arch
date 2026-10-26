using System;
using System.Runtime.Serialization;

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

        public bool HasBlock => BlockName.Length > 0 && BlockBaseWidth > 0;

        /// <summary>Cửa vẽ bằng block động (có block + bảng ánh xạ bật).</summary>
        public bool IsDynamic => HasBlock && Dynamic.Enabled;

        public bool HasModel => ModelId.Length > 0;

        public OpeningStyle Clone()
        {
            var copy = (OpeningStyle)MemberwiseClone();
            copy.Dynamic = (Dynamic ?? new DoorBlockMap()).Clone();
            return copy;
        }

        /// <summary>Kẹp giá trị về khoảng hợp lệ (dữ liệu cũ / nhập tay).</summary>
        public OpeningStyle Normalize()
        {
            ModelId ??= string.Empty;
            ModelName ??= string.Empty;
            BlockName ??= string.Empty;
            Dynamic = (Dynamic ?? new DoorBlockMap()).Normalize();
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
            && (Dynamic ?? new DoorBlockMap()).SameAs(other.Dynamic);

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
        }
    }
}
