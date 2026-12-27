using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.Serialization;
using TPArch.Core.Settings;
using TPArch.Core.Walls;

namespace TPArch.Core.Sections
{
    /// <summary>Cấu kiện là CHỖ TRỐNG trên tường (spec docs/specs/ui/draw-any-view.md mục 9).</summary>
    public static class SectionHoleKinds
    {
        /// <summary>Cửa đi, cửa sổ, vách kính, lỗ thủng.</summary>
        public const string Opening = "opening";

        /// <summary>Hốc: lõm vào một mặt tường.</summary>
        public const string Niche = "niche";

        public static bool Is(string? kind) => kind == Opening || kind == Niche;
    }

    /// <summary>
    /// Riêng của cửa, cửa sổ, lỗ thủng, hốc vẽ trên mặt cắt / mặt đứng. Nét bao là hình chữ nhật thường: mặt cắt = bề dày tường hoàn thiện × cao ô, mặt đứng = rộng × cao ô. Thứ hình không nói được
    /// (loại cửa, lanh tô, tường đang bị khoét thế nào) nằm ở đây. Số đo theo hệ trục riêng của ô (<see cref="SectionFrame"/>): 0 = đáy ô.
    /// </summary>
    [DataContract]
    public sealed class SectionHole
    {
        public SectionHole()
        {
            SetDefaults();
        }

        /// <summary>Đáy ô cao hơn chân tường / mặt sàn (mm).</summary>
        [DataMember(Name = "sill", Order = 1)]
        public double Sill { get; set; }

        /// <summary>Kiểu cửa (<see cref="DoorSymbol"/>).</summary>
        [DataMember(Name = "symbol", Order = 2)]
        public string Symbol { get; set; } = null!;

        /// <summary>Cửa: bề dày tường hoàn thiện chỗ đặt. Hốc: sâu từ mặt tường hoàn thiện.</summary>
        [DataMember(Name = "depth", Order = 3)]
        public double Depth { get; set; }

        /// <summary>Cao lanh tô trên (mm); 0 = không làm.</summary>
        [DataMember(Name = "top", Order = 4)]
        public double LintelTop { get; set; }

        /// <summary>Cao đà dưới bậu (mm); 0 = không làm.</summary>
        [DataMember(Name = "under", Order = 5)]
        public double LintelBottom { get; set; }

        /// <summary>Hình đã SCALE bao nhiêu lần so với cỡ thật — khung, cánh cửa to theo.</summary>
        [DataMember(Name = "zoom", Order = 6)]
        public double Zoom { get; set; }

        /// <summary>Nét người dùng đã tự xóa hoặc lấy làm nét riêng (<see cref="SectionBit.Key"/>) — không vẽ lại.</summary>
        [DataMember(Name = "off", Order = 7, EmitDefaultValue = false)]
        public List<string>? Off { get; set; }

        /// <summary>Tường đang bị ô này khoét; null = ô đứng riêng.</summary>
        [DataMember(Name = "bed", Order = 8, EmitDefaultValue = false)]
        public SectionBed? Bed { get; set; }

        /// <summary>Mẫu của thân cửa ở đúng hình này (<see cref="SectionBody"/>); null = hình mặc định. Các cửa cùng kiểu dùng chung một mẫu trong bộ nhớ → không bao giờ sửa tại chỗ.</summary>
        [DataMember(Name = "sample", Order = 9, EmitDefaultValue = false)]
        public DoorSample? Sample { get; set; }

        /// <summary>Mã cửa của mẫu — cửa đã đổi cỡ (không còn khớp kiểu nào) vẫn đặt tên block theo mã đó.</summary>
        [DataMember(Name = "model", Order = 10, EmitDefaultValue = false)]
        public string? SampleCode { get; set; }

        /// <summary>Mặt cắt: người dùng đã tự dời thân cửa — cách mặt tường hoàn thiện phía cửa mở chừng này (mm); null = theo <see cref="SectionPart.Align"/>.</summary>
        [DataMember(Name = "offset", Order = 11, EmitDefaultValue = false)]
        public double? Offset { get; set; }

        public bool IsWindow => Symbol == DoorSymbol.Window || Symbol == DoorSymbol.Glass;

        /// <summary>Lỗ thủng: không khung, không cánh.</summary>
        public bool IsEmpty => Symbol == DoorSymbol.Hole;

        public bool IsOff(string key) => Off != null && Off.Contains(key);

        public void SetOff(string key, bool off)
        {
            if (off && !IsOff(key))
            {
                (Off ??= new List<string>()).Add(key);
            }
            else if (!off && Off != null)
            {
                Off.Remove(key);
                Off = Off.Count > 0 ? Off : null;
            }
        }

        [OnDeserializing]
        private void OnDeserializing(StreamingContext context) => SetDefaults();

        [OnDeserialized]
        private void OnDeserialized(StreamingContext context)
        {
            Symbol ??= string.Empty;
            Zoom = Zoom > 0 ? Zoom : 1;
            LintelTop = Math.Max(0, LintelTop);
            LintelBottom = Math.Max(0, LintelBottom);
            Off?.RemoveAll(string.IsNullOrEmpty);
            Off = Off != null && Off.Count > 0 ? Off : null;
            SampleCode = Sample is null || string.IsNullOrEmpty(SampleCode) ? null : SampleCode;
        }

        private void SetDefaults()
        {
            Symbol = string.Empty;
            Zoom = 1;
        }
    }

    /// <summary>
    /// Tường quanh ô LÚC KHOÉT: đủ để liền lại đúng chỗ đó khi ô dời đi hoặc bị xóa, kể cả khi dữ liệu của ô không còn đọc được (chỉ còn dấu XData).
    /// </summary>
    [DataContract]
    public sealed class SectionBed
    {
        /// <summary>Lõi tường bị khoét từ … (trục X của ô).</summary>
        [DataMember(Name = "c0", Order = 1)]
        public double Core0 { get; set; }

        /// <summary>… tới. Hốc: đáy hốc.</summary>
        [DataMember(Name = "c1", Order = 2)]
        public double Core1 { get; set; }

        /// <summary>Vữa bọc trên đầu cửa, trên bậu (mm) = lớp trát dày nhất của tường.</summary>
        [DataMember(Name = "coat", Order = 3, EmitDefaultValue = false)]
        public double Coat { get; set; }

        /// <summary>Tường còn lại dưới đáy ô (mm), trước khi trừ vữa bọc và đà.</summary>
        [DataMember(Name = "below", Order = 4, EmitDefaultValue = false)]
        public double Below { get; set; }

        /// <summary>Tường còn lại trên đỉnh ô (mm), trước khi trừ vữa bọc và lanh tô.</summary>
        [DataMember(Name = "above", Order = 5, EmitDefaultValue = false)]
        public double Above { get; set; }

        /// <summary>Hốc sâu hết tường: khoét như lỗ thủng.</summary>
        [DataMember(Name = "through", Order = 6, EmitDefaultValue = false)]
        public bool Through { get; set; }

        /// <summary>Ô cùng lanh tô chiếm hết tường (cửa dưới dầm): dữ liệu của tường để dựng lại khi ô bị xóa hoặc thấp đi.</summary>
        [DataMember(Name = "wall", Order = 8, EmitDefaultValue = false)]
        public SectionPart? Wall { get; set; }

        /// <summary>Dải vữa ngắn cạnh lanh tô mà phía trên / dưới không còn lõi tường để mang — ô giữ hộ.</summary>
        [DataMember(Name = "coats", Order = 7, EmitDefaultValue = false)]
        public List<SectionStrip>? Coats { get; set; }
    }

    /// <summary>Một dải vữa đứng trong hệ trục của ô.</summary>
    [DataContract]
    public sealed class SectionStrip
    {
        [DataMember(Name = "x", Order = 1)]
        public double X { get; set; }

        [DataMember(Name = "from", Order = 2)]
        public double From { get; set; }

        [DataMember(Name = "to", Order = 3)]
        public double To { get; set; }

        /// <summary>Bề dày; dương = về phía +X, âm = về phía −X.</summary>
        [DataMember(Name = "t", Order = 4)]
        public double Thickness { get; set; }
    }

    /// <summary>Một nét đi theo cấu kiện: lanh tô, vữa bọc của ô cửa (khi rê còn có nét của thân cửa); khung xương, đèn, ty treo của trần.</summary>
    public sealed class SectionBit
    {
        public SectionBit(string key, List<Geometry.Vector2> points, string role, bool closed = true, string materialId = "")
        {
            Key = key;
            Points = points;
            Role = role;
            Closed = closed;
            MaterialId = materialId;
        }

        /// <summary>Tên nét trong cấu kiện, không đổi qua các lần sửa.</summary>
        public string Key { get; }

        public List<Geometry.Vector2> Points { get; }

        /// <summary>Vai trò layer (<c>DeployLayers</c> / <c>DeployStroke</c>) như hình triển khai.</summary>
        public string Role { get; }

        public bool Closed { get; }

        /// <summary>Vật liệu hatch; rỗng = không hatch.</summary>
        public string MaterialId { get; }

        /// <summary>Chỉ là một mảng hatch, không có nét bao (ty treo trần); null = nét thường.</summary>
        public SectionFill? Fill { get; set; }
    }

    /// <summary>Mẫu của một mảng hatch không theo vật liệu.</summary>
    public sealed class SectionFill
    {
        public SectionFill(string pattern, double angle, double paperSpacing)
        {
            Pattern = pattern;
            Angle = angle;
            PaperSpacing = paperSpacing;
        }

        public string Pattern { get; }

        /// <summary>Xoay thêm (radian).</summary>
        public double Angle { get; }

        /// <summary>Khoảng cách nét khi in (mm giấy).</summary>
        public double PaperSpacing { get; }
    }
}
