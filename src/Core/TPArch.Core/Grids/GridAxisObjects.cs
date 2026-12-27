using System;
using System.Collections.Generic;
using System.Globalization;
using System.Runtime.Serialization;
using System.Text;
using TPArch.Core.Persistence;

namespace TPArch.Core.Grids
{
    /// <summary>Dữ liệu trên block reference của MỘT trục (ADR-0012): thuộc chỗ đặt lưới nào (mã BIM của block neo) + mã trục trong lưới chung.</summary>
    [DataContract]
    public sealed class GridAxisRef
    {
        [DataMember(Name = "grid", Order = 1)]
        public string Grid { get; set; } = string.Empty;

        [DataMember(Name = "axis", Order = 2)]
        public string Axis { get; set; } = string.Empty;

        /// <summary>
        /// Bóng của trục (ADR-0020): thuộc tính bóng (TEN / TEN_2) → handle block reference bóng. Bản vẽ cũ: rỗng (bóng nằm trong block trục). 0 = người dùng đã XÓA bóng này ở chỗ đặt này
        /// (25/12, AGENTS mục 29 / 31) → tool không vẽ lại, chỗ đặt khác vẫn có bóng; bật lại ở mini panel trục.
        /// </summary>
        [DataMember(Name = "bubbles", Order = 3, EmitDefaultValue = false)]
        public Dictionary<string, long> Bubbles { get; set; } = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);

        /// <summary>
        /// Trục là Polyline (người dùng 27/11, spec grid-v2 "Trục = Polyline"): hình nét lúc tool vẽ / lúc nhận sửa tay gần nhất — [x, y, bulge] mỗi đỉnh, toạ độ thật
        /// (<see cref="GridAxisPolyline.Pack"/>). Đồng bộ so hình hiện tại với hình này. Block trục cũ: null. Thêm trường có mặc định → không tăng phiên bản.
        /// </summary>
        [DataMember(Name = "shape", Order = 4, EmitDefaultValue = false)]
        public List<double>? Shape { get; set; }

        /// <summary>Hình <see cref="Shape"/> khép kín (lưới tròn).</summary>
        [DataMember(Name = "closed", Order = 5, EmitDefaultValue = false)]
        public bool Closed { get; set; }

        /// <summary>Nét đang giữ hình người dùng sửa tay (gãy khúc / lệch hướng) — vẽ lại KHÔNG vẽ thẳng lại; lưới lấy theo hai đầu nét.</summary>
        [DataMember(Name = "hand", Order = 6, EmitDefaultValue = false)]
        public bool Hand { get; set; }

        /// <summary>
        /// Hình THẲNG tool tính cho trục ở lần vẽ gần nhất (cùng dạng <see cref="Shape"/>). Nét giữ hình sửa tay đi theo khi lưới dời / xoay do tool (MOVE block nhóm Hệ trục,
        /// bảng lưới…): phép dời từ hình này sang hình mới áp lên nét.
        /// </summary>
        [DataMember(Name = "tool", Order = 8, EmitDefaultValue = false)]
        public List<double>? Tool { get; set; }

        /// <summary>Độ giãn nét đứt tool đặt lần gần nhất, chưa nhân hệ số layer (nét đang giãn khác = người dùng đã đổi ở Properties → giữ); 0 = chưa ghi (bản vẽ cũ).</summary>
        [DataMember(Name = "lts", Order = 9, EmitDefaultValue = false)]
        public double LinetypeScale { get; set; }

        /// <summary>
        /// Handle đường gãy (bóng bị đẩy ra) ở đầu trục rồi cuối trục — Polyline riêng, xóa / vẽ lại cùng trục; <see cref="GridLeaders.Erased"/> = người dùng đã xóa, <see cref="GridLeaders.None"/> = đầu
        /// đó không có. Bản vẽ trước 25/12: chỉ ghi các đường đang có. Không có đầu nào → null.
        /// </summary>
        [DataMember(Name = "leaders", Order = 7, EmitDefaultValue = false)]
        public List<long>? Leaders { get; set; }

        /// <summary>
        /// Nét bị cắt thành nhiều khúc (BREAK, TRIM khoét giữa — <see cref="GridAxisPieces"/>): handle mọi khúc theo thứ tự dọc nét, gồm cả nét này. Khúc nào cũng mang đủ dữ liệu của trục
        /// (khác nhau ở <see cref="Shape"/>) nên xóa khúc nào trục vẫn còn. Nét liền: null.
        /// </summary>
        [DataMember(Name = "pieces", Order = 10, EmitDefaultValue = false)]
        public List<long>? Pieces { get; set; }

        [OnDeserialized]
        private void OnDeserialized(StreamingContext context)
        {
            Grid ??= string.Empty;
            Axis ??= string.Empty;
            Bubbles = Bubbles is null
                ? new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase)
                : new Dictionary<string, long>(Bubbles, StringComparer.OrdinalIgnoreCase);
        }
    }

    /// <summary>
    /// Mỗi trục là một block riêng có thuộc tính (ADR-0012, spec interop "Ghi chú I9"): block <c>TPA_TRUC_&lt;tên&gt;_&lt;băm&gt;</c>, thuộc tính HIỆN
    /// <c>TEN</c> (bóng đầu trục) / <c>TEN_2</c> (bóng cuối trục), envelope <c>tpa.gridaxis</c>, vân tay <c>gridaxis</c> mã <c>&lt;mã lưới&gt;/&lt;mã trục&gt;</c>.
    /// Thuần — test <c>GridAxisObjectsTests</c>.
    /// </summary>
    public static class GridAxisObjects
    {
        public const string BlockPrefix = "TPA_TRUC_";

        public const string NameTag = "TEN";

        public const string EndNameTag = "TEN_2";

        public const string DataType = "tpa.gridaxis";

        public static readonly EnvelopeSerializer<GridAxisRef> Serializer = new EnvelopeSerializer<GridAxisRef>(DataType, 1);

        public static bool IsAxis(DataEnvelope? envelope) =>
            envelope != null && string.Equals(envelope.Type, DataType, StringComparison.Ordinal);

        /// <summary>Mã BIM của một trục trên một chỗ đặt: mã block neo + "/" + mã trục.</summary>
        public static string BimId(string gridBimId, string axisId) => (gridBimId ?? string.Empty) + "/" + (axisId ?? string.Empty);

        public static bool TryParseBimId(string? bimId, out string gridBimId, out string axisId)
        {
            gridBimId = axisId = string.Empty;
            int slash = (bimId ?? string.Empty).LastIndexOf('/');
            if (slash <= 0 || slash >= bimId!.Length - 1)
            {
                return false;
            }

            gridBimId = bimId.Substring(0, slash);
            axisId = bimId.Substring(slash + 1);
            return true;
        }

        /// <summary>Tên block: tiền tố + tên trục (chữ không dấu, ký tự lạ → "_") + "_" + 8 hex băm mã BIM.</summary>
        public static string BlockName(string axisName, string bimId)
        {
            uint hash = 2166136261; // FNV-1a 32 bit
            foreach (char c in bimId ?? string.Empty)
            {
                hash ^= c;
                hash *= 16777619;
            }

            return BlockPrefix + CleanName(axisName) + "_" + hash.ToString("X8", CultureInfo.InvariantCulture);
        }

        /// <summary>Tên trục dùng trong tên block: bỏ dấu tiếng Việt, chữ HOA, chỉ chữ / số (còn lại "_"), tối đa 20 ký tự; trống → "X".</summary>
        public static string CleanName(string? name)
        {
            string decomposed = (name ?? string.Empty).Trim().Replace('đ', 'd').Replace('Đ', 'D').Normalize(NormalizationForm.FormD);
            var builder = new StringBuilder();
            foreach (char c in decomposed)
            {
                if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark)
                {
                    continue;
                }

                char upper = char.ToUpperInvariant(c);
                builder.Append((upper >= 'A' && upper <= 'Z') || (upper >= '0' && upper <= '9') ? upper : '_');
                if (builder.Length >= 20)
                {
                    break;
                }
            }

            return builder.Length == 0 ? "X" : builder.ToString();
        }

        /// <summary>
        /// Tên thuộc tính của từng bóng của trục (cùng thứ tự <see cref="LaidOutAxis.Bubbles"/>): hai bóng → <see cref="NameTag"/> + <see cref="EndNameTag"/>;
        /// một bóng → theo đầu có bóng.
        /// </summary>
        public static List<string> BubbleTags(LaidOutAxis axis)
        {
            if (axis is null)
            {
                throw new ArgumentNullException(nameof(axis));
            }

            var tags = new List<string>();
            if (axis.Bubbles.Count == 2)
            {
                tags.Add(NameTag);
                tags.Add(EndNameTag);
            }
            else if (axis.Bubbles.Count == 1)
            {
                bool atEnd = axis.Bubbles[0].DistanceTo(axis.Curve.End) < axis.Bubbles[0].DistanceTo(axis.Curve.Start);
                tags.Add(atEnd ? EndNameTag : NameTag);
            }

            return tags;
        }

        /// <summary>Bóng đầu ↔ bóng cuối.</summary>
        public static string OtherTag(string tag) => string.Equals(tag, EndNameTag, StringComparison.OrdinalIgnoreCase) ? NameTag : EndNameTag;

        public static string Prompt(string tag) =>
            string.Equals(tag, EndNameTag, StringComparison.OrdinalIgnoreCase) ? "Tên trục (đầu kia)" : "Tên trục";
    }
}
