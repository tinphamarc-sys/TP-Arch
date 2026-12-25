using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.Serialization;
using TPArch.Core.Palette;
using TPArch.Core.Persistence;

namespace TPArch.Core.Sections
{
    /// <summary>
    /// Lựa chọn vẽ của MỘT loại cấu kiện ở MỘT hình (mặt cắt / mặt đứng), nhớ trên máy (AGENTS.md mục 22): gọi lại lệnh là vẽ tiếp như lần trước. Kiểu đang dùng lấy theo bản vẽ — chung với mặt
    /// bằng — nên chọn T220 ở tab là mặt cắt vẽ T220; cỡ gõ tay chỉ giữ khi vẫn đang dùng kiểu lúc gõ.
    /// </summary>
    [DataContract]
    public sealed class SectionSetup
    {
        public SectionSetup()
        {
            SetDefaults();
        }

        [DataMember(Name = "part", Order = 1)]
        public SectionPart Part { get; set; } = null!;

        /// <summary>Kiểu đang dùng của bản vẽ lúc lưu.</summary>
        [DataMember(Name = "of", Order = 2)]
        public string TypeId { get; set; } = null!;

        /// <summary>Tường, cột: cao gõ tay; 0 = tự chạm sàn, dầm phía trên. Trần: cao trần gõ tay; 0 = theo sàn trên.</summary>
        [DataMember(Name = "height", Order = 3)]
        public double FixedHeight { get; set; }

        [DataMember(Name = "hatch", Order = 4)]
        public bool Hatch { get; set; }

        /// <summary>Tường: vẽ kèm lớp trát của kiểu.</summary>
        [DataMember(Name = "coats", Order = 5)]
        public bool Coats { get; set; }

        /// <summary>Số của kiểu lúc lưu (<see cref="SectionType.Stamp"/>); khác bây giờ = kiểu vừa được sửa trong bảng kiểu → theo kiểu mới.</summary>
        [DataMember(Name = "stamp", Order = 6)]
        public string Stamp { get; set; } = null!;

        /// <summary>Cửa: vân mẫu của kiểu lúc lưu; khác bây giờ = người dùng vừa đổi mẫu → chỗ đứng trong tường theo kiểu.</summary>
        [DataMember(Name = "look", Order = 7, EmitDefaultValue = false)]
        public string? Look { get; set; }

        /// <summary>Bản để nhớ trên máy: không kèm nét của mẫu cửa — mẫu luôn lấy theo kiểu của bản vẽ đang mở.</summary>
        public SectionSetup Slim() => new SectionSetup
        {
            Part = Part.Slim(), TypeId = TypeId, FixedHeight = FixedHeight, Hatch = Hatch, Coats = Coats, Stamp = Stamp, Look = SectionBody.Print(Part.Hole?.Sample),
        };

        /// <summary>Lựa chọn để bắt đầu lệnh vẽ: theo lần trước, kiểu theo bản vẽ đang mở.</summary>
        /// <param name="scale">Tỷ lệ bản vẽ — dùng cho lần vẽ đầu tiên.</param>
        public static SectionSetup Start(SectionSetup? saved, string kind, string view, IReadOnlyList<SectionType> types, string currentId, double scale)
        {
            if (types is null)
            {
                throw new ArgumentNullException(nameof(types));
            }

            string shown = DrawViews.Normalize(view) == DrawViews.Elevation ? DrawViews.Elevation : DrawViews.Section;
            SectionType type = SectionType.Find(types, currentId) ?? types.FirstOrDefault() ?? new SectionType(string.Empty, string.Empty, 200, 400, 200);
            bool ceiling = kind == SectionCeilingKinds.Ceiling; // trần: hai hình vẽ như nhau, chung một bộ số
            if (saved?.Part is null || saved.Part.Kind != kind || (saved.Part.View != shown && !ceiling))
            {
                bool cut = shown == DrawViews.Section;
                return new SectionSetup { Part = SectionPartEdits.New(kind, shown, type, scale), TypeId = type.Id, Stamp = type.Stamp, Hatch = cut, Coats = cut };
            }

            SectionSetup setup = JsonCodec.Deserialize<SectionSetup>(JsonCodec.Serialize(saved));
            setup.Part.Id = string.Empty;
            setup.Part.Cover = 0;
            if (setup.Part.Hole is SectionHole hole)
            {
                hole.Bed = null;
                hole.Offset = null;
                hole.Sample = setup.Part.IsOpening ? type.SampleOf(shown) : null;
                hole.SampleCode = hole.Sample is null ? null : type.Code;
                if (setup.Part.IsOpening && setup.Part.IsCut && SectionBody.Print(hole.Sample) != (setup.Look ?? string.Empty))
                {
                    setup.Part.Align = type.Place;
                }
            }

            bool free = setup.Part.TypeId.Length == 0, moved = ceiling || setup.TypeId != type.Id || (setup.Stamp.Length > 0 && setup.Stamp != type.Stamp);
            if (moved || (!free && !ReferenceEquals(SectionType.Match(setup.Part, types), type)))
            {
                setup.Use(type); // kiểu khác, hoặc kiểu vừa được sửa cỡ trong bảng kiểu
            }

            setup.TypeId = type.Id;
            setup.Stamp = type.Stamp;
            return setup;
        }

        /// <summary>Đổi trên bảng nhỏ / phím trong lúc vẽ.</summary>
        /// <param name="mouthLeft">Hình đang rê: phía cửa mở ở mặt trái tường.</param>
        public void Apply(SectionPartPatch patch, IReadOnlyList<SectionType> types, bool mouthLeft = true)
        {
            if (patch is null)
            {
                throw new ArgumentNullException(nameof(patch));
            }

            if (patch.Touch)
            {
                FixedHeight = 0;
            }

            bool upright = Part.IsWall || Part.IsColumn || Part.IsCeiling;
            if (upright && patch.Height is double height)
            {
                FixedHeight = Math.Max(0, height); // cao tường / cột là của lệnh, không phải của kiểu
            }

            Hatch = patch.Hatch ?? (patch.MaterialId is string material ? material.Length > 0 : Hatch);
            Coats = patch.Coats ?? Coats;
            if (SectionType.Find(types, patch.TypeId) is SectionType type)
            {
                Use(type);
                return;
            }

            double kept = Part.Height;
            SectionPartEdits.Apply(Part, patch, types, mouthLeft);
            if (upright)
            {
                Part.Height = kept;
            }

            if (Part.TypeId != TypeId && SectionType.Find(types, Part.TypeId) is SectionType now)
            {
                (TypeId, Stamp) = (now.Id, now.Stamp); // gõ cỡ trùng một kiểu có sẵn = chọn kiểu đó; trát, cao đáy vừa gõ vẫn giữ cho lần vẽ sau
            }
        }

        private void Use(SectionType type)
        {
            SectionPartEdits.Use(Part, type, null);
            SectionPartEdits.Dress(Part, type, Hatch, Coats);
            TypeId = type.Id;
            Stamp = type.Stamp;
        }

        [OnDeserializing]
        private void OnDeserializing(StreamingContext context) => SetDefaults();

        [OnDeserialized]
        private void OnDeserialized(StreamingContext context)
        {
            Part ??= new SectionPart();
            TypeId ??= string.Empty;
            Stamp ??= string.Empty;
            FixedHeight = FixedHeight > 0 ? FixedHeight : 0;
        }

        private void SetDefaults()
        {
            Part = new SectionPart();
            TypeId = string.Empty;
            Stamp = string.Empty;
            Hatch = true;
            Coats = true;
        }
    }
}
