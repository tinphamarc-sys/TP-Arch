using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;
using TPArch.Core.Palette;
using TPArch.Core.Project;
using TPArch.Core.Settings;

namespace TPArch.Core.Sections
{
    /// <summary>Một thay đổi trên bảng nhỏ của cấu kiện vẽ rời — lúc vẽ và lúc chọn dùng chung. null = không đổi.</summary>
    public sealed class SectionPartPatch
    {
        public string? TypeId { get; set; }

        public double? Width { get; set; }

        /// <summary>Cao dầm (tính từ mặt sàn), cao tường / cột.</summary>
        public double? Height { get; set; }

        /// <summary>Tường, cột: tự chạm sàn dưới – dầm / sàn trên (bỏ cao gõ tay).</summary>
        public bool Touch { get; set; }

        /// <summary>Mặt có lớp phụ vừa gõ số (kèm <see cref="LayerThickness"/>, 0 = bỏ lớp).</summary>
        public string? LayerSide { get; set; }

        public double LayerThickness { get; set; }

        /// <summary>Bật / tắt lớp phụ: tường = trát hai mặt, sàn = hoàn thiện mặt trên.</summary>
        public bool? Coats { get; set; }

        public bool? Hatch { get; set; }

        public string? MaterialId { get; set; }

        public double? Scale { get; set; }

        public int? Align { get; set; }

        /// <summary>Dầm: cắt ngang ↔ nhìn dọc (chỉ lúc vẽ); cột: cạnh b ↔ cạnh h.</summary>
        public bool Turn { get; set; }

        /// <summary>Đổi lớp trát hai mặt cho nhau.</summary>
        public bool Flip { get; set; }

        /// <summary>Nét cắt ↔ nét thấy (<see cref="DrawViews"/>).</summary>
        public string? View { get; set; }

        public bool Delete { get; set; }
    }

    /// <summary>Đổi dữ liệu và hình của cấu kiện vẽ rời theo bảng nhỏ (spec docs/specs/ui/draw-any-view.md). Thuần — test <c>SectionPartEditsTests</c>.</summary>
    public static class SectionPartEdits
    {
        /// <summary>Lớp trát khi bật mà kiểu tường không có (mm).</summary>
        public const double DefaultCoat = 15;

        /// <summary>Lớp hoàn thiện trên sàn khi bật (mm).</summary>
        public const double DefaultFinish = 50;

        /// <summary>Cấu kiện mới để vẽ: mặt cắt có hatch + trát theo kiểu; mặt đứng chỉ nét thấy, dầm nhìn dọc.</summary>
        public static SectionPart New(string kind, string view, SectionType type, double scale)
        {
            var part = new SectionPart
            {
                Kind = kind,
                View = DrawViews.Normalize(view) == DrawViews.Elevation ? DrawViews.Elevation : DrawViews.Section,
                Scale = scale > 0 ? scale : 50,
            };
            part.Along = part.IsBeam && !part.IsCut;
            Size(part, type);
            Dress(part, type, part.IsCut, part.IsCut);
            return part;
        }

        /// <summary>Chọn kiểu khác: cỡ + mã theo kiểu; hatch, trát theo kiểu mới trừ khi người dùng đã tắt ở cấu kiện này.</summary>
        /// <param name="before">Kiểu đang gắn (để biết hatch / trát không có là do tắt hay do kiểu cũ vốn không có).</param>
        public static void Use(SectionPart part, SectionType type, SectionType? before)
        {
            if (part is null)
            {
                throw new ArgumentNullException(nameof(part));
            }

            if (type is null)
            {
                throw new ArgumentNullException(nameof(type));
            }

            bool hatch = part.MaterialId.Length > 0 || (part.IsCut && before != null && before.MaterialId.Length == 0);
            bool coats = part.IsCut && (part.Layers.Count > 0 || before is null || before.LeftCoat + before.RightCoat <= 0);
            Size(part, type);
            Dress(part, type, hatch, coats);
        }

        /// <summary>Đặt hatch và lớp trát theo kiểu. Sàn, dầm, cột: lớp phụ người dùng đã thêm giữ nguyên.</summary>
        public static void Dress(SectionPart part, SectionType type, bool hatch, bool coats)
        {
            if (part is null)
            {
                throw new ArgumentNullException(nameof(part));
            }

            if (type is null)
            {
                throw new ArgumentNullException(nameof(type));
            }

            part.MaterialId = hatch ? type.MaterialId : string.Empty;
            if (part.IsWall)
            {
                part.SetLayer(SectionSides.Left, coats ? type.LeftCoat : 0);
                part.SetLayer(SectionSides.Right, coats ? type.RightCoat : 0);
            }
        }

        /// <summary>Đổi dữ liệu (không đụng hình). Số không hợp lệ bị bỏ qua, không báo lỗi.</summary>
        public static void Apply(SectionPart part, SectionPartPatch patch, IReadOnlyList<SectionType>? types)
        {
            if (part is null)
            {
                throw new ArgumentNullException(nameof(part));
            }

            if (patch is null)
            {
                throw new ArgumentNullException(nameof(patch));
            }

            if (patch.View != null)
            {
                SetView(part, patch.View, types);
            }

            if (SectionType.Find(types, patch.TypeId) is SectionType chosen)
            {
                Use(part, chosen, SectionType.Find(types, part.TypeId));
            }

            if (patch.Turn)
            {
                Turn(part, types);
            }

            if (patch.Width is double width && width >= 1)
            {
                part.Width = width;
                Retype(part, types);
            }

            if (patch.Height is double height && height > part.Cover + 1)
            {
                part.Height = height;
                Retype(part, types);
            }

            if (patch.LayerSide != null)
            {
                part.SetLayer(patch.LayerSide, patch.LayerThickness);
            }

            if (patch.Coats is bool coats)
            {
                part.Layers.Clear();
                if (coats)
                {
                    AddCoats(part, SectionType.Find(types, part.TypeId));
                }
            }

            if (patch.Hatch is bool hatch)
            {
                part.MaterialId = hatch ? MaterialOf(part, SectionType.Find(types, part.TypeId)) : string.Empty;
            }

            part.MaterialId = patch.MaterialId ?? part.MaterialId;
            part.Scale = patch.Scale is double scale && scale > 0 ? scale : part.Scale;
            part.Align = patch.Align is int align ? Math.Sign(align) : part.Align;
            if (patch.Flip)
            {
                double left = part.LayerAt(SectionSides.Left), right = part.LayerAt(SectionSides.Right);
                part.SetLayer(SectionSides.Left, right);
                part.SetLayer(SectionSides.Right, left);
            }
        }

        /// <summary>Gắn lại kiểu khớp cỡ (người dùng vừa gõ số hoặc kéo trên bản vẽ); không khớp kiểu nào → cỡ tự do. Vật liệu, trát giữ nguyên.</summary>
        public static void Retype(SectionPart part, IReadOnlyList<SectionType>? types)
        {
            SectionType? type = SectionType.Match(part, types);
            part.TypeId = type?.Id ?? string.Empty;
            part.Code = type?.Code ?? string.Empty;
        }

        /// <summary>
        /// Hình sau khi đổi trên bảng nhỏ: bề rộng đổi quanh mép / tim đang canh, dầm giữ mặt trên, tường và cột giữ chân; đổi cách canh → hình dời để mép / tim mới nằm đúng chỗ mép / tim cũ. Hình tự do
        /// → null (giữ nguyên hình).
        /// </summary>
        public static List<Vector2>? Outline(SectionPart before, SectionPart after, IReadOnlyList<Vector2> outline)
        {
            if (before is null)
            {
                throw new ArgumentNullException(nameof(before));
            }

            if (after is null)
            {
                throw new ArgumentNullException(nameof(after));
            }

            SectionMeasure measure = SectionShapes.Measure(before.Kind, outline);
            if (measure.IsFree || (before.IsSlab && !measure.IsBand))
            {
                return null;
            }

            if (before.IsSlab)
            {
                bool below = before.Align > 0; // đường bấm là mặt dưới
                List<Vector2>? sized = SectionShapes.ResizeBand(outline, after.Width, below);
                return sized != null && below != after.Align > 0 ? SectionShapes.SwapBand(sized, below) : sized;
            }

            double? width = before.IsRun ? (double?)null : after.Width, height = after.Height - after.Cover;
            List<Vector2>? rect = SectionShapes.ResizeRect(outline, width, height > 0 ? height : null, before.Align, keepTop: before.IsBeam);
            if (rect is null || before.IsRun || before.Align == after.Align)
            {
                return rect;
            }

            Vector2 shift = (rect[1] - rect[0]) * ((before.Align - after.Align) / 2.0);
            return rect.Select(p => p + shift).ToList();
        }

        /// <summary>Vật liệu hatch của kiểu; kiểu không nói → gạch cho tường, bê tông cho sàn / dầm / cột.</summary>
        private static string MaterialOf(SectionPart part, SectionType? type) =>
            type != null && type.MaterialId.Length > 0 ? type.MaterialId : part.IsWall ? ConstructionMaterials.Brick : ConstructionMaterials.Concrete;

        private static void Size(SectionPart part, SectionType type)
        {
            part.TypeId = type.Id;
            part.Code = type.Code;
            part.Width = type.Width;
            if (part.IsBeam)
            {
                part.Height = type.Height;
                part.Cover = part.Cover < part.Height - 1 ? part.Cover : 0;
            }
        }

        /// <summary>Người dùng vừa bật lớp phụ: tường trát như kiểu (kiểu không trát → 15 mm hai mặt), sàn thêm lớp hoàn thiện mặt trên.</summary>
        private static void AddCoats(SectionPart part, SectionType? type)
        {
            if (part.IsSlab)
            {
                part.SetLayer(SectionSides.Top, DefaultFinish);
            }
            else if (part.IsWall)
            {
                bool has = type != null && type.LeftCoat + type.RightCoat > 0;
                part.SetLayer(SectionSides.Left, has ? type!.LeftCoat : DefaultCoat);
                part.SetLayer(SectionSides.Right, has ? type!.RightCoat : DefaultCoat);
            }
        }

        private static void Turn(SectionPart part, IReadOnlyList<SectionType>? types)
        {
            if (part.IsBeam)
            {
                part.Along = !part.Along;
            }
            else if (part.IsColumn && SectionType.Find(types, part.TypeId) is SectionType type && type.Other > 0)
            {
                part.Width = Math.Abs(part.Width - type.Other) <= SectionShapes.Tol ? type.Width : type.Other;
            }
        }

        private static void SetView(SectionPart part, string view, IReadOnlyList<SectionType>? types)
        {
            string next = DrawViews.Normalize(view) == DrawViews.Elevation ? DrawViews.Elevation : DrawViews.Section;
            if (next == part.View)
            {
                return;
            }

            part.View = next;
            SectionType? type = SectionType.Find(types, part.TypeId);
            part.MaterialId = part.IsCut ? MaterialOf(part, type) : string.Empty;
            part.Layers.Clear();
            if (part.IsCut && part.IsWall)
            {
                part.SetLayer(SectionSides.Left, type?.LeftCoat ?? 0);
                part.SetLayer(SectionSides.Right, type?.RightCoat ?? 0);
            }
        }
    }
}
