using System;
using System.Collections.Generic;
using System.Globalization;
using System.Runtime.Serialization;
using TPArch.Core.Geometry;
using TPArch.Core.Persistence;

namespace TPArch.Core.Grids
{
    /// <summary>Dữ liệu trên block reference của MỘT bóng trục (ADR-0020): thuộc chỗ đặt lưới nào, trục nào, bóng đầu (TEN) hay cuối (TEN_2).</summary>
    [DataContract]
    public sealed class GridBubbleRef
    {
        [DataMember(Name = "grid", Order = 1)]
        public string Grid { get; set; } = string.Empty;

        [DataMember(Name = "axis", Order = 2)]
        public string Axis { get; set; } = string.Empty;

        /// <summary><see cref="GridAxisObjects.NameTag"/> (bóng đầu trục) / <see cref="GridAxisObjects.EndNameTag"/> (bóng cuối).</summary>
        [DataMember(Name = "end", Order = 3)]
        public string End { get; set; } = GridAxisObjects.NameTag;

        /// <summary>
        /// Chỗ LƯỚI đặt bóng ở lần vẽ gần nhất (<see cref="GridBubblePose.Pack"/>) — khác chỗ bóng đang nằm = người dùng đã dời, vẽ lại giữ độ lệch đó. null = bản vẽ cũ (bóng nằm đúng chỗ tool
        /// đặt). Thêm trường có mặc định → không tăng phiên bản.
        /// </summary>
        [DataMember(Name = "tool", Order = 4, EmitDefaultValue = false)]
        public List<double>? Tool { get; set; }

        /// <summary>Layer TOOL gán cho bóng; bóng đang ở layer khác = người dùng đã đổi → giữ.</summary>
        [DataMember(Name = "layer", Order = 5, EmitDefaultValue = false)]
        public string? Layer { get; set; }

        /// <summary>Tên trục tool ghi ở bóng lần gần nhất: tên trục không đổi thì chữ người dùng gõ ở bóng được giữ (vd. gõ trùng tên trục khác).</summary>
        [DataMember(Name = "named", Order = 6, EmitDefaultValue = false)]
        public string? Named { get; set; }

        [OnDeserialized]
        private void OnDeserialized(StreamingContext context)
        {
            Grid ??= string.Empty;
            Axis ??= string.Empty;
            End = string.Equals(End, GridAxisObjects.EndNameTag, StringComparison.OrdinalIgnoreCase) ? GridAxisObjects.EndNameTag : GridAxisObjects.NameTag;
        }
    }

    /// <summary>
    /// Ký hiệu bóng trục (người dùng chốt 09/11 theo mẫu block AXIS, ADR-0020) — cùng quy chuẩn ký hiệu hướng nhìn: block 1:1 kích thước mm GIẤY, Scale Uniformly,
    /// chèn với Scale X/Y/Z = tỷ lệ bản vẽ (1/100 → 100). Ở 1/100: vòng đậm Ø700 (vòng + chữ layer chữ), vòng mảnh Ø800 + 4 vạch ra tới R500 (layer ký hiệu),
    /// chữ cao 350 Arial, hệ số rộng 0,8, căn Middle. Mỗi bóng là MỘT block reference riêng (thuộc tính <see cref="GridAxisObjects.NameTag"/>), nét trục ở block
    /// trục (ADR-0012) dừng ở đầu vạch. Thuần — test <c>GridBubbleTests</c>.
    /// </summary>
    public static class GridBubble
    {
        /// <summary>Bán kính vòng đậm (mm giấy) — Ø700 ở 1/100.</summary>
        public const double InnerRadius = 3.5;

        /// <summary>Bề rộng nét vòng đậm (mm giấy, polyline width).</summary>
        public const double RingWidth = 0.2;

        /// <summary>Bán kính vòng mảnh (mm giấy) — Ø800 ở 1/100.</summary>
        public const double OuterRadius = 4.0;

        /// <summary>Đầu 4 vạch (mm giấy) — R500 ở 1/100; nét trục dừng ở đây.</summary>
        public const double TickRadius = 5.0;

        /// <summary>Cao chữ tên trục (mm giấy) — 350 ở 1/100.</summary>
        public const double TextHeight = 3.5;

        public const double WidthFactor = 0.8;

        public const string TextStyle = "Arial";

        public const string FontFile = "arial.ttf";

        /// <summary>Tiền tố tên block (KHÔNG bắt đầu bằng <see cref="GridAxisObjects.BlockPrefix"/> — tránh nhầm với block trục).</summary>
        public const string BlockPrefix = "TPA_BONG_TRUC_";

        public const string DataType = "tpa.gridbubble";

        public static readonly EnvelopeSerializer<GridBubbleRef> Serializer = new EnvelopeSerializer<GridBubbleRef>(DataType, 1);

        public static bool IsBubble(DataEnvelope? envelope) =>
            envelope != null && string.Equals(envelope.Type, DataType, StringComparison.Ordinal);

        /// <summary>Khoảng từ đầu nét trục tới tâm bóng (đơn vị bản vẽ) = đầu vạch × tỷ lệ.</summary>
        public static double Reach(double scale) => TickRadius * (scale > 0 ? scale : 1);

        /// <summary>4 vạch (toạ độ block 1:1): từ vòng đậm ra <see cref="TickRadius"/> theo +X, +Y, −X, −Y.</summary>
        public static List<Segment2> Ticks()
        {
            var ticks = new List<Segment2>();
            foreach (Vector2 direction in new[] { new Vector2(1, 0), new Vector2(0, 1), new Vector2(-1, 0), new Vector2(0, -1) })
            {
                ticks.Add(new Segment2(direction * InnerRadius, direction * TickRadius));
            }

            return ticks;
        }

        /// <summary>
        /// Góc xoay bóng để một vạch trùng phương trục: phương trục quy về (−45°, 45°] — trục ngang / dọc → 0, chữ luôn gần thẳng đứng.
        /// </summary>
        public static double Rotation(Vector2 axisDirection)
        {
            if (axisDirection.Length < Tolerance.Length)
            {
                return 0;
            }

            double angle = Math.Atan2(axisDirection.Y, axisDirection.X);
            double quarter = Math.PI / 2;
            angle -= Math.Round(angle / quarter) * quarter;
            if (angle <= -Math.PI / 4 + 1e-12)
            {
                angle += quarter;
            }

            return Math.Abs(angle) < 1e-9 ? 0 : angle;
        }

        /// <summary>Tên block: tiền tố + băm kích thước + layer chữ (đổi quy chuẩn / layer → block mới, bản vẽ cũ đổi ở lần vẽ lại).</summary>
        public static string BlockName(string? textLayer)
        {
            string key = string.Join("|", InnerRadius.ToString("R", CultureInfo.InvariantCulture), RingWidth.ToString("R", CultureInfo.InvariantCulture),
                OuterRadius.ToString("R", CultureInfo.InvariantCulture), TickRadius.ToString("R", CultureInfo.InvariantCulture),
                TextHeight.ToString("R", CultureInfo.InvariantCulture), WidthFactor.ToString("R", CultureInfo.InvariantCulture), TextStyle, textLayer ?? string.Empty);
            uint hash = 2166136261; // FNV-1a 32 bit
            foreach (char c in key)
            {
                hash ^= c;
                hash *= 16777619;
            }

            return BlockPrefix + hash.ToString("X8", CultureInfo.InvariantCulture);
        }

        /// <summary>Mã BIM (vân tay) của bóng: mã trục + "#" + thuộc tính bóng (TEN / TEN_2).</summary>
        public static string BimId(string axisBimId, string end) => (axisBimId ?? string.Empty) + "#" + Normalize(end);

        public static bool TryParseBimId(string? bimId, out string axisBimId, out string end)
        {
            axisBimId = end = string.Empty;
            int hash = (bimId ?? string.Empty).LastIndexOf('#');
            if (hash <= 0 || hash >= bimId!.Length - 1)
            {
                return false;
            }

            axisBimId = bimId.Substring(0, hash);
            end = Normalize(bimId.Substring(hash + 1));
            return true;
        }

        public static string Normalize(string? end) =>
            string.Equals(end, GridAxisObjects.EndNameTag, StringComparison.OrdinalIgnoreCase) ? GridAxisObjects.EndNameTag : GridAxisObjects.NameTag;
    }
}
