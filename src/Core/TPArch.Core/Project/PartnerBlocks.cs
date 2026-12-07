using System;
using System.Runtime.Serialization;
using TPArch.Core.Geometry;
using TPArch.Core.Interop;

namespace TPArch.Core.Project
{
    /// <summary>
    /// Phiên mở tại chỗ của một block đối tác (V7c, spec <c>docs/specs/project/normalize.md</c> mục 4): mốc handle lúc mở (đối tượng có handle từ mốc trở lên = vẽ trong
    /// phiên) + khung bao nội dung block lúc mở (đã nới <see cref="PartnerBlockRules.Margin"/>).
    /// </summary>
    [DataContract]
    public sealed class PartnerBlockEdit
    {
        [DataMember(Name = "seed", Order = 1)]
        public long Seed { get; set; }

        [DataMember(Name = "minX", Order = 2)]
        public double MinX { get; set; }

        [DataMember(Name = "minY", Order = 3)]
        public double MinY { get; set; }

        [DataMember(Name = "maxX", Order = 4)]
        public double MaxX { get; set; }

        [DataMember(Name = "maxY", Order = 5)]
        public double MaxY { get; set; }

        public bool Contains(Vector2 p) => p.X >= MinX && p.X <= MaxX && p.Y >= MinY && p.Y <= MaxY;
    }

    /// <summary>Bản chèn block người dùng bấm để mở tại chỗ — lớp Cad đọc, <see cref="PartnerBlockRules.Problem"/> xét.</summary>
    public sealed class PartnerBlockInsert
    {
        /// <summary>Bản chèn nằm thẳng ở Model (không lồng trong block khác, không ở layout giấy).</summary>
        public bool InModel { get; set; }

        /// <summary>Block động (kể cả bản chèn đã đổi tham số — định nghĩa <c>*U</c>) hoặc block không tên.</summary>
        public bool Dynamic { get; set; }

        public bool HasAttributes { get; set; }

        /// <summary>Bản chèn là đối tượng của tool (tường, cửa, cột, ký hiệu…).</summary>
        public bool ToolObject { get; set; }

        /// <summary>Dữ liệu block nhóm đã có trên định nghĩa (block tầng, mặt cắt phòng, block đối tác đã chuẩn hóa); chưa có → null.</summary>
        public GroupBlockData? Group { get; set; }

        /// <summary>Góc xoay (radian).</summary>
        public double Rotation { get; set; }

        public double ScaleX { get; set; } = 1;

        public double ScaleY { get; set; } = 1;

        public double ScaleZ { get; set; } = 1;

        /// <summary>Bản chèn nằm trên mặt phẳng XY (pháp tuyến = trục Z).</summary>
        public bool Flat { get; set; } = true;

        /// <summary>Độ lệch điểm chèn so với điểm gốc định nghĩa (mm) — block đã chuẩn hóa: 0 = còn ở chỗ lúc chuẩn hóa.</summary>
        public double Shift { get; set; }

        /// <summary>Định nghĩa đang chứa đối tượng tool (tường, cửa…) — toạ độ trong dữ liệu của chúng không dời theo được.</summary>
        public bool HasToolObjects { get; set; }

        /// <summary>Số đối tượng trong định nghĩa.</summary>
        public int Count { get; set; }
    }

    /// <summary>Luật mở / đóng block đối tác tại chỗ (V7c).</summary>
    public static class PartnerBlockRules
    {
        /// <summary>Nới khung bao block lúc mở (mm): tường / cửa dựng sát mép mặt bằng vẫn tính là "trong block".</summary>
        public const double Margin = 1000;

        private const double AngleTolerance = 1e-6;

        private const double ScaleTolerance = 1e-6;

        /// <summary>Block đối tác đã / đang chuẩn hóa tại chỗ (không phải block tầng, không phải mặt cắt phòng).</summary>
        public static bool IsPartner(GroupBlockData? data) =>
            data != null && !data.IsSection && string.Equals(data.Group, GroupBlockGroups.Partner, StringComparison.Ordinal);

        /// <summary>Lý do bản chèn KHÔNG mở tại chỗ được (câu ngắn cho dòng lệnh, không dấu chấm cuối); mở được → null.</summary>
        public static string? Problem(PartnerBlockInsert insert)
        {
            if (insert is null)
            {
                throw new ArgumentNullException(nameof(insert));
            }

            if (insert.ToolObject)
            {
                return "đó là đối tượng của TP-Arch, không cần chuẩn hóa";
            }

            if (insert.Group != null && !IsPartner(insert.Group))
            {
                return insert.Group.IsSection ? "đó là block mặt cắt phòng của TP-Arch" : "đó là block tầng — bấm Mở block tầng";
            }

            if (insert.Group != null && insert.Group.Editing)
            {
                return "block này đang mở — chuẩn hóa xong bấm ✓ Xong ở đầu palette";
            }

            if (!insert.InModel)
            {
                return "block nằm trong block khác hoặc ở layout — mở block ngoài cùng ở Model, hoặc EXPLODE rồi chuẩn hóa như nét CAD";
            }

            if (insert.Dynamic)
            {
                return "block động chưa mở tại chỗ được — EXPLODE rồi chuẩn hóa như nét CAD";
            }

            if (insert.HasAttributes)
            {
                return "block có thuộc tính chưa mở tại chỗ được — EXPLODE rồi chuẩn hóa như nét CAD";
            }

            if (insert.Count == 0)
            {
                return "block trống";
            }

            if (!insert.Flat || !IsZeroAngle(insert.Rotation) || Math.Abs(insert.ScaleX - 1) > ScaleTolerance || Math.Abs(insert.ScaleY - 1) > ScaleTolerance
                || Math.Abs(insert.ScaleZ - 1) > ScaleTolerance)
            {
                return "bản chèn đang xoay / phóng / lật — đưa về góc 0, tỷ lệ 1 (hoặc EXPLODE) rồi chuẩn hóa";
            }

            if (insert.HasToolObjects && insert.Shift > Tolerance.Length)
            {
                return "block đã có tường / cửa tool nhưng bản chèn này không ở chỗ lúc chuẩn hóa — bấm bản chèn gốc, hoặc đưa block về chỗ cũ";
            }

            return null;
        }

        /// <summary>Phiên mở: mốc handle + khung bao nội dung nới <see cref="Margin"/>.</summary>
        public static PartnerBlockEdit Session(long seed, Vector2 min, Vector2 max) => new PartnerBlockEdit
        {
            Seed = seed,
            MinX = Math.Min(min.X, max.X) - Margin,
            MinY = Math.Min(min.Y, max.Y) - Margin,
            MaxX = Math.Max(min.X, max.X) + Margin,
            MaxY = Math.Max(min.Y, max.Y) + Margin,
        };

        /// <summary>
        /// Đối tượng ở Model có về block khi bấm Xong không (ngoài các đối tượng lấy ra lúc mở — luôn về): phải VẼ TRONG PHIÊN (handle từ mốc trở lên), tâm nằm trong vùng
        /// của block, và là nét CAD thường (không vân tay) / vùng tường / cấu kiện mô hình (tường, cửa, cột, dầm, sàn, đồ, nét thấy). Chú thích (tag, dim, cos, ký hiệu,
        /// khung, bảng), phòng, lưới trục (đối tượng chung của mặt bằng — ở Model) và hình triển khai ở NGOÀI.
        /// </summary>
        public static bool Joins(PartnerBlockEdit? edit, long handle, Vector2? center, string? kind, bool wallRegion, bool deployRepresentation)
        {
            if (edit is null || handle < edit.Seed || deployRepresentation || !(center is Vector2 at) || !edit.Contains(at))
            {
                return false;
            }

            if (wallRegion || string.IsNullOrEmpty(kind))
            {
                return true;
            }

            string? group = GroupBlockGroups.Of(kind);
            return group == GroupBlockGroups.Walls || group == GroupBlockGroups.Furniture || kind == BimKinds.SeenLine;
        }

        /// <summary>Tên hiện trên thanh "Đang chuẩn hóa" khi mở nhiều block: tên đầu + số còn lại.</summary>
        public static string Describe(System.Collections.Generic.IReadOnlyList<string> names)
        {
            if (names is null || names.Count == 0)
            {
                return string.Empty;
            }

            return names.Count == 1 ? names[0] : names[0] + " +" + (names.Count - 1).ToString(System.Globalization.CultureInfo.InvariantCulture);
        }

        private static bool IsZeroAngle(double angle)
        {
            double turn = 2 * Math.PI;
            double rest = Math.Abs(angle % turn);
            return rest < AngleTolerance || turn - rest < AngleTolerance;
        }
    }
}
