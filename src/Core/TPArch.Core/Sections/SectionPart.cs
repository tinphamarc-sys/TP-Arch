using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.Serialization;
using TPArch.Core.Palette;
using TPArch.Core.Persistence;
using TPArch.Core.Project;
using TPArch.Core.Walls;

namespace TPArch.Core.Sections
{
    /// <summary>Mặt của hình có lớp phụ (vữa, hoàn thiện).</summary>
    public static class SectionSides
    {
        public const string Left = "left";

        public const string Right = "right";

        public const string Top = "top";

        public const string Bottom = "bottom";

        /// <summary>Mặt của một dải theo tên riêng (<see cref="SectionLayer.Key"/>): "right.3" → "right".</summary>
        public static string Of(string key)
        {
            int cut = key?.IndexOf('.') ?? -1;
            return cut > 0 ? key!.Substring(0, cut) : key ?? string.Empty;
        }
    }

    /// <summary>Một lớp phụ áp vào một mặt của cấu kiện (vữa hai bên tường, lớp hoàn thiện trên sàn).</summary>
    [DataContract]
    public sealed class SectionLayer
    {
        public SectionLayer()
        {
            Side = SectionSides.Left;
        }

        public SectionLayer(string side, double thickness)
        {
            Side = side ?? SectionSides.Left;
            Thickness = thickness;
        }

        [DataMember(Name = "side", Order = 1)]
        public string Side { get; set; }

        /// <summary>Bề dày lớp (mm).</summary>
        [DataMember(Name = "t", Order = 2)]
        public double Thickness { get; set; }

        /// <summary>Cạnh của nét bao mà lớp áp vào (1 = cạnh đầu); 0 = cạnh của mặt <see cref="Side"/> trên hình bốn đỉnh. Tường có hốc: một mặt có hai dải, mỗi dải một cạnh.</summary>
        [DataMember(Name = "edge", Order = 3, EmitDefaultValue = false)]
        public int Edge { get; set; }

        /// <summary>Kéo dài quá đầu cạnh (mm, âm = hụt vào): vữa chạy qua lanh tô tới đúng mép ô cửa.</summary>
        [DataMember(Name = "from", Order = 4, EmitDefaultValue = false)]
        public double Start { get; set; }

        /// <summary>Kéo dài quá cuối cạnh (mm, âm = hụt vào).</summary>
        [DataMember(Name = "to", Order = 5, EmitDefaultValue = false)]
        public double End { get; set; }

        /// <summary>Tên riêng của dải trong một cấu kiện.</summary>
        public string Key => Edge > 0 ? Side + "." + Edge : Side;

        [OnDeserialized]
        private void OnDeserialized(StreamingContext context) => Side ??= SectionSides.Left;
    }

    /// <summary>
    /// Cấu kiện VẼ RỜI trên mặt cắt / mặt đứng (spec docs/specs/ui/draw-any-view.md): polyline kín thường của AutoCAD mang dữ liệu này. HÌNH TRÊN BẢN VẼ LÀ NGUỒN CHUẨN: người
    /// dùng kéo, xoay, co giãn thế nào thì số đo đọc lại từ hình (<see cref="SectionShapes.Measure"/>); dữ liệu chỉ giữ thứ hình không nói được (loại, kiểu, vật liệu, lớp
    /// phụ, phần dầm nằm trong sàn).
    /// </summary>
    [DataContract]
    public sealed class SectionPart
    {
        public SectionPart()
        {
            SetDefaults();
        }

        [DataMember(Name = "id", Order = 1)]
        public string Id { get; set; } = null!;

        /// <summary>Loại (<see cref="SolidKinds"/>): tường, cột, dầm, sàn.</summary>
        [DataMember(Name = "kind", Order = 2)]
        public string Kind { get; set; } = null!;

        /// <summary><see cref="DrawViews.Section"/> (cắt: nét đậm, hatch) hoặc <see cref="DrawViews.Elevation"/> (thấy).</summary>
        [DataMember(Name = "view", Order = 3)]
        public string View { get; set; } = null!;

        /// <summary>Kiểu trong bản vẽ; rỗng = cỡ tự do.</summary>
        [DataMember(Name = "type", Order = 4)]
        public string TypeId { get; set; } = null!;

        [DataMember(Name = "code", Order = 5)]
        public string Code { get; set; } = null!;

        /// <summary>Vật liệu (hatch) của bảng ⚙ Tiêu chuẩn; rỗng = không hatch.</summary>
        [DataMember(Name = "material", Order = 6)]
        public string MaterialId { get; set; } = null!;

        /// <summary>Bề rộng b (dầm, cột), bề dày (sàn, tường) — mm.</summary>
        [DataMember(Name = "w", Order = 7)]
        public double Width { get; set; }

        /// <summary>Cao h của dầm tính từ MẶT TRÊN SÀN (gồm <see cref="Cover"/>); cao tường / cột. Sàn: không dùng.</summary>
        [DataMember(Name = "h", Order = 8)]
        public double Height { get; set; }

        /// <summary>Phần cao dầm nằm trong bề dày sàn (sàn vẽ phần đó, dầm vẽ từ đáy sàn).</summary>
        [DataMember(Name = "cover", Order = 9)]
        public double Cover { get; set; }

        /// <summary>
        /// Canh theo điểm bấm: −1 mép trái, 0 tim, +1 mép phải (sàn: 0 mặt trên, +1 mặt dưới). Đổi bề rộng giữ nguyên mép / tim này. Cửa trên mặt cắt: thân cửa đứng đâu trong bề dày tường — −1 sát mặt
        /// phía cửa mở, 0 giữa, +1 sát mặt kia.
        /// </summary>
        [DataMember(Name = "align", Order = 10)]
        public int Align { get; set; }

        /// <summary>Dầm nhìn dọc (bấm hai đầu) thay vì cắt ngang.</summary>
        [DataMember(Name = "along", Order = 11)]
        public bool Along { get; set; }

        [DataMember(Name = "layers", Order = 12)]
        public List<SectionLayer> Layers { get; set; } = null!;

        /// <summary>Tỷ lệ hình (1:n) — mật độ hatch.</summary>
        [DataMember(Name = "scale", Order = 13)]
        public double Scale { get; set; }

        /// <summary>Riêng của cửa, cửa sổ, lỗ thủng, hốc (<see cref="IsHole"/>); loại khác null.</summary>
        [DataMember(Name = "hole", Order = 14, EmitDefaultValue = false)]
        public SectionHole? Hole { get; set; }

        /// <summary>Riêng của trần thạch cao (<see cref="IsCeiling"/>); loại khác null. Trần: <see cref="Width"/> = dày tấm, <see cref="Height"/> = cao trần tính từ sàn tới chỗ thấp nhất (0 = không thấy sàn).</summary>
        [DataMember(Name = "ceiling", Order = 15, EmitDefaultValue = false)]
        public SectionCeiling? Ceiling { get; set; }

        public bool IsCut => View != DrawViews.Elevation;

        public bool IsSlab => Kind == SolidKinds.Slab;

        public bool IsBeam => Kind == SolidKinds.Beam;

        public bool IsColumn => Kind == SolidKinds.Column;

        public bool IsWall => Kind == SolidKinds.Wall;

        /// <summary>Bê tông (sàn, dầm, cột) — vẽ nằm trên tường.</summary>
        public bool IsStructure => IsSlab || IsBeam || IsColumn;

        public bool IsOpening => Kind == SectionHoleKinds.Opening;

        public bool IsNiche => Kind == SectionHoleKinds.Niche;

        /// <summary>Chỗ trống trên tường: cửa đi, cửa sổ, lỗ thủng, hốc.</summary>
        public bool IsHole => IsOpening || IsNiche;

        /// <summary>Trần thạch cao: phẳng, giật cấp, khe rèm, khe LED.</summary>
        public bool IsCeiling => Kind == SectionCeilingKinds.Ceiling;

        /// <summary>Bề ngang của hình là CHIỀU DÀI cấu kiện (dầm nhìn dọc, mảng tường mặt đứng) — bề rộng / dày không nhìn thấy, chỉ nằm trong dữ liệu.</summary>
        public bool IsRun => (IsBeam && Along) || (IsWall && !IsCut);

        /// <summary>Bề dày lớp ở một mặt (0 = không có).</summary>
        public double LayerAt(string side) => Layers.FirstOrDefault(l => l.Side == side)?.Thickness ?? 0;

        /// <summary>Đặt / bỏ (≤ 0) lớp ở một mặt.</summary>
        public void SetLayer(string side, double thickness)
        {
            if (!(thickness > 0))
            {
                Layers.RemoveAll(l => l.Side == side);
                return;
            }

            bool any = false;
            foreach (SectionLayer layer in Layers.Where(l => l.Side == side))
            {
                layer.Thickness = thickness; // dải bị cửa / hốc cắt ngắn vẫn giữ chỗ của nó
                any = true;
            }

            if (!any)
            {
                Layers.Add(new SectionLayer(side, thickness));
            }
        }

        /// <summary>Bản riêng. Mẫu cửa (<see cref="SectionHole.Sample"/>) dùng chung: có thể cả trăm nét, không ai sửa tại chỗ, mà bản riêng cần ở mỗi lần rê chuột.</summary>
        public SectionPart Clone()
        {
            DoorSample? sample = Hole?.Sample;
            if (sample is null)
            {
                return JsonCodec.Deserialize<SectionPart>(JsonCodec.Serialize(this));
            }

            string? code = Hole!.SampleCode;
            Hole.Sample = null;
            try
            {
                SectionPart copy = JsonCodec.Deserialize<SectionPart>(JsonCodec.Serialize(this));
                (copy.Hole!.Sample, copy.Hole.SampleCode) = (sample, code);
                return copy;
            }
            finally
            {
                Hole.Sample = sample;
            }
        }

        /// <summary>Bản riêng không kèm nét của mẫu cửa (chỉ còn cỡ mẫu) — bản sao dữ liệu trong dấu XData.</summary>
        public SectionPart Slim()
        {
            SectionPart copy = Clone();
            if (copy.Hole != null)
            {
                copy.Hole.Sample = SectionBody.Stub(copy.Hole.Sample);
            }

            return copy;
        }

        [OnDeserializing]
        private void OnDeserializing(StreamingContext context) => SetDefaults();

        [OnDeserialized]
        private void OnDeserialized(StreamingContext context)
        {
            Id ??= string.Empty;
            Kind ??= SolidKinds.Wall;
            View = View == DrawViews.Elevation ? DrawViews.Elevation : DrawViews.Section;
            TypeId ??= string.Empty;
            Code ??= string.Empty;
            MaterialId ??= string.Empty;
            Align = Math.Sign(Align);
            Layers ??= new List<SectionLayer>();
            Layers.RemoveAll(l => l is null || !(l.Thickness > 0));
            Hole = IsHole ? Hole ?? new SectionHole() : null;
            Ceiling = IsCeiling ? Ceiling ?? new SectionCeiling() : null;
        }

        private void SetDefaults()
        {
            Id = string.Empty;
            Kind = SolidKinds.Wall;
            View = DrawViews.Section;
            TypeId = string.Empty;
            Code = string.Empty;
            MaterialId = string.Empty;
            Width = 200;
            Height = 0;
            Layers = new List<SectionLayer>();
            Scale = 50;
        }
    }

    /// <summary>Tên hiển thị của cấu kiện vẽ rời.</summary>
    public static class SectionPartNames
    {
        /// <summary>"Dầm", "Sàn", "Hốc tường"…</summary>
        public static string Of(string? kind) =>
            kind == SolidKinds.Slab ? "Sàn" : kind == SolidKinds.Beam ? "Dầm" : kind == SolidKinds.Column ? "Cột"
            : kind == SectionHoleKinds.Opening ? "Cửa" : kind == SectionHoleKinds.Niche ? "Hốc tường" : kind == SectionCeilingKinds.Ceiling ? "Trần" : "Tường";

        /// <summary>Tên theo đúng món: cửa đi, cửa sổ, lỗ thủng tách riêng; trần đang vẽ gọi theo hình sẽ thêm (trần giật cấp, khe rèm…), trần đã có chỉ là "Trần".</summary>
        public static string Of(SectionPart? part) =>
            part?.IsCeiling == true && SectionCeilings.IsTemplate(part.Ceiling) ? SectionCeilingKinds.Title(part.TypeId)
            : part?.IsOpening != true ? Of(part?.Kind) : part.Hole?.IsWindow == true ? "Cửa sổ" : part.Hole?.IsEmpty == true ? "Lỗ thủng" : "Cửa đi";

        /// <summary>Tên đứng giữa câu: "Khe LED" → "khe LED".</summary>
        public static string InText(string name) => string.IsNullOrEmpty(name) ? string.Empty : char.ToLowerInvariant(name[0]) + name.Substring(1);

        /// <summary>"Dầm cắt", "Tường đứng"… — tiêu đề bảng nhỏ.</summary>
        public static string Title(SectionPart part) => Of(part) + (part != null && !part.IsCut ? " · mặt đứng" : " · mặt cắt");
    }

    public static class SectionPartStorage
    {
        public const string DataType = "tpa.sectionpart";

        public static readonly EnvelopeSerializer<SectionPart> Serializer = new EnvelopeSerializer<SectionPart>(DataType, 1);

        public static bool Is(DataEnvelope? envelope) => envelope != null && string.Equals(envelope.Type, DataType, StringComparison.Ordinal);
    }
}
