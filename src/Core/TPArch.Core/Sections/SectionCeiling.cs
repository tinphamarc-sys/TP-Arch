using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.Serialization;

namespace TPArch.Core.Sections
{
    /// <summary>Trần thạch cao vẽ trên mặt cắt / mặt đứng (spec docs/specs/ui/draw-any-view.md mục 12): loại cấu kiện và bốn hình bấm một lần là có.</summary>
    public static class SectionCeilingKinds
    {
        public const string Ceiling = "ceiling";

        /// <summary>Trần phẳng.</summary>
        public const string Flat = "ceiling:flat";

        /// <summary>Giật cấp: giữa cao, rìa thấp, có gờ hắt.</summary>
        public const string Step = "ceiling:step";

        /// <summary>Khe rèm sát tường.</summary>
        public const string Curtain = "ceiling:curtain";

        /// <summary>Khe đèn LED hắt hai bên.</summary>
        public const string Led = "ceiling:led";

        public static readonly IReadOnlyList<string> Shapes = new[] { Flat, Step, Curtain, Led };

        public static string Name(string? shape) => shape == Step ? "Giật cấp" : shape == Curtain ? "Khe rèm" : shape == Led ? "Khe LED" : "Phẳng";

        /// <summary>Tên đủ nghĩa khi đứng một mình: "Trần giật cấp", "Khe rèm"…</summary>
        public static string Title(string? shape) => shape == Curtain || shape == Led ? Name(shape) : "Trần " + SectionPartNames.InText(Name(shape));
    }

    /// <summary>
    /// Một khoảng trần cùng cao độ, từ trái sang phải. Chỗ đổi cao độ nằm ở ĐẦU PHẢI khoảng này; máng hắt là tấm bên thấp chạy vào dưới bên cao, có gờ đứng ở đầu.
    /// </summary>
    [DataContract]
    public sealed class SectionCeilingSpan
    {
        public SectionCeilingSpan()
        {
        }

        public SectionCeilingSpan(double width, double raise = 0, double cove = 0, double lip = 0)
        {
            Width = width;
            Raise = raise;
            Cove = cove;
            Lip = lip;
        }

        /// <summary>Rộng (mm); 0 = phần còn lại của phòng (chỉ có trong mẫu chưa đặt).</summary>
        [DataMember(Name = "w", Order = 1)]
        public double Width { get; set; }

        /// <summary>Mặt dưới cao hơn chỗ thấp nhất của trần (mm).</summary>
        [DataMember(Name = "up", Order = 2, EmitDefaultValue = false)]
        public double Raise { get; set; }

        /// <summary>Máng hắt ở chỗ đổi cao độ bên phải khoảng này: rộng tính từ tấm đứng (mm); 0 = không có.</summary>
        [DataMember(Name = "cove", Order = 3, EmitDefaultValue = false)]
        public double Cove { get; set; }

        /// <summary>Gờ của máng hắt: cao tính từ mặt trên tấm (mm); 0 = không có gờ.</summary>
        [DataMember(Name = "lip", Order = 4, EmitDefaultValue = false)]
        public double Lip { get; set; }

        public SectionCeilingSpan Clone() => new SectionCeilingSpan(Width, Raise, Cove, Lip);
    }

    /// <summary>Đáy sàn thấy phía trên trần, trong hệ trục riêng của trần (0 = đầu trái, mặt dưới chỗ thấp nhất) — chỗ ty treo bám.</summary>
    [DataContract]
    public sealed class SectionCeilingOver
    {
        public SectionCeilingOver()
        {
        }

        public SectionCeilingOver(double from, double to, double level)
        {
            From = from;
            To = to;
            Level = level;
        }

        [DataMember(Name = "from", Order = 1)]
        public double From { get; set; }

        [DataMember(Name = "to", Order = 2)]
        public double To { get; set; }

        [DataMember(Name = "y", Order = 3)]
        public double Level { get; set; }
    }

    /// <summary>
    /// Riêng của trần vẽ trên mặt cắt / mặt đứng. Nét bao là MỘT polyline kín; các khoảng dưới đây luôn đọc lại từ nét bao (<see cref="SectionCeilings.Read"/>), dữ liệu chỉ giữ thứ hình không nói được.
    /// Bề dày tấm = <see cref="SectionPart.Width"/>, cao trần tính từ sàn tới chỗ thấp nhất = <see cref="SectionPart.Height"/> (0 = không thấy sàn).
    /// </summary>
    [DataContract]
    public sealed class SectionCeiling
    {
        public SectionCeiling()
        {
            SetDefaults();
        }

        [DataMember(Name = "spans", Order = 1)]
        public List<SectionCeilingSpan> Spans { get; set; } = null!;

        /// <summary>Đáy sàn phía trên, trái sang phải, bỏ chỗ có dầm; null = không thấy sàn, không vẽ ty treo.</summary>
        [DataMember(Name = "over", Order = 2, EmitDefaultValue = false)]
        public List<SectionCeilingOver>? Over { get; set; }

        /// <summary>Hình đã SCALE bao nhiêu lần so với cỡ thật — khung xương, đèn LED to theo.</summary>
        [DataMember(Name = "zoom", Order = 3)]
        public double Zoom { get; set; }

        /// <summary>Nét người dùng đã tự xóa, đã tắt hoặc lấy làm nét riêng (<see cref="SectionBit.Key"/>) — không vẽ lại.</summary>
        [DataMember(Name = "off", Order = 4, EmitDefaultValue = false)]
        public List<string>? Off { get; set; }

        public bool IsOff(string key) => SectionOff.Has(Off, key);

        /// <summary>Tắt / bật một nét ("hanger.2") hoặc cả nhóm ("hanger").</summary>
        public void SetOff(string key, bool off) => Off = SectionOff.With(Off, key, off);

        [OnDeserializing]
        private void OnDeserializing(StreamingContext context) => SetDefaults();

        [OnDeserialized]
        private void OnDeserialized(StreamingContext context)
        {
            Spans ??= new List<SectionCeilingSpan>();
            Spans.RemoveAll(s => s is null);
            if (Spans.Count == 0)
            {
                Spans.Add(new SectionCeilingSpan());
            }

            Zoom = Zoom > 0 ? Zoom : 1;
            Over?.RemoveAll(o => o is null || !(o.To > o.From));
            Over = Over != null && Over.Count > 0 ? Over : null;
            Off?.RemoveAll(string.IsNullOrEmpty);
            Off = Off != null && Off.Count > 0 ? Off : null;
        }

        private void SetDefaults()
        {
            Spans = new List<SectionCeilingSpan> { new SectionCeilingSpan() };
            Zoom = 1;
        }
    }

    /// <summary>Danh sách nét đang tắt của trần: tắt cả nhóm ("hanger") hoặc từng nét ("hanger.2").</summary>
    internal static class SectionOff
    {
        public static bool Has(List<string>? off, string key)
        {
            if (off is null)
            {
                return false;
            }

            int dot = key.LastIndexOf('.');
            return off.Contains(key) || (dot > 0 && char.IsDigit(key[key.Length - 1]) && off.Contains(key.Substring(0, dot)));
        }

        /// <summary>Danh sách sau khi tắt / bật; bật cả nhóm thì từng nét của nhóm cũng hiện lại. Hết thứ tắt → null.</summary>
        public static List<string>? With(List<string>? off, string key, bool hide)
        {
            List<string> next = (off ?? new List<string>()).Where(k => k != key && !k.StartsWith(key + ".", StringComparison.Ordinal)).ToList();
            if (hide)
            {
                next.Add(key);
            }

            return next.Count > 0 ? next : null;
        }
    }
}
