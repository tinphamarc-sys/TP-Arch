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

        /// <summary>Cửa trên mặt cắt: thân sát mặt tường bên trái (−1), giữa tường (0), sát mặt bên phải (+1) — trái phải đúng như đang thấy trên bản vẽ, cửa mở phía nào cũng vậy.</summary>
        public int? WallSide { get; set; }

        /// <summary>Dầm: cắt ngang ↔ nhìn dọc (chỉ lúc vẽ); cột: cạnh b ↔ cạnh h; trần giật cấp: giữa cao ↔ giữa thấp.</summary>
        public bool Turn { get; set; }

        /// <summary>Tường: đổi lớp trát hai mặt cho nhau. Hốc: miệng sang mặt tường kia. Cửa: phía mở sang mặt kia (mặt cắt), lật trái phải (mặt đứng). Trần: lật trái phải.</summary>
        public bool Flip { get; set; }

        /// <summary>Cửa, hốc: đáy ô cao hơn sàn.</summary>
        public double? Sill { get; set; }

        /// <summary>Hốc: sâu từ mặt tường hoàn thiện.</summary>
        public double? Depth { get; set; }

        /// <summary>Cửa, hốc: cao lanh tô trên; 0 = bỏ.</summary>
        public double? LintelTop { get; set; }

        /// <summary>Cửa, hốc: cao đà dưới bậu; 0 = bỏ.</summary>
        public double? LintelBottom { get; set; }

        /// <summary>Cửa: vẽ thân (khung, cánh, kính hoặc mẫu). Trần: khung xương và ty treo.</summary>
        public bool? Frame { get; set; }

        /// <summary>Trần: số vừa gõ trên hình (<see cref="SectionCeilings.SpanPrefix"/>, <see cref="SectionCeilings.StepPrefix"/>, <see cref="SectionCeilings.CoveKey"/>, <see cref="SectionCeilings.LipKey"/>),
        /// kèm <see cref="CeilingValue"/>.</summary>
        public string? CeilingKey { get; set; }

        public double CeilingValue { get; set; }

        /// <summary>Trần: bật / tắt máng hắt.</summary>
        public bool? Cove { get; set; }

        /// <summary>Nét cắt ↔ nét thấy (<see cref="DrawViews"/>).</summary>
        public string? View { get; set; }

        public bool Delete { get; set; }
    }

    /// <summary>Đổi dữ liệu và hình của cấu kiện vẽ rời theo bảng nhỏ (spec docs/specs/ui/draw-any-view.md). Thuần — test <c>SectionPartEditsTests</c>.</summary>
    public static class SectionPartEdits
    {
        /// <summary>Lớp trát khi bật mà kiểu tường không có (mm).</summary>
        public const double DefaultCoat = 15;

        /// <summary>Lanh tô khi bật mà kiểu không có (mm).</summary>
        public const double DefaultLintel = 100;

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
            part.View = part.IsCeiling ? DrawViews.Section : part.View; // trần ở mặt đứng cũng là chỗ đường cắt đi qua
            part.Along = part.IsBeam && !part.IsCut;
            part.Hole = part.IsHole ? new SectionHole() : null;
            part.Ceiling = part.IsCeiling ? new SectionCeiling() : null;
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

            if (part.IsHole)
            {
                UseHole(part, type, before);
                return;
            }

            if (part.IsCeiling)
            {
                Size(part, type);
                return;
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

            part.MaterialId = hatch && !part.IsHole && !part.IsCeiling ? type.MaterialId : string.Empty;
            if (part.IsWall)
            {
                part.SetLayer(SectionSides.Left, coats ? type.LeftCoat : 0);
                part.SetLayer(SectionSides.Right, coats ? type.RightCoat : 0);
            }
        }

        /// <summary>Đổi dữ liệu (không đụng hình). Số không hợp lệ bị bỏ qua, không báo lỗi.</summary>
        /// <param name="mouthLeft">Cửa trên mặt cắt đang mở về mặt trái tường (<see cref="SectionFrame.FacesRight"/>) — cần khi đổi <see cref="SectionPartPatch.WallSide"/>.</param>
        public static void Apply(SectionPart part, SectionPartPatch patch, IReadOnlyList<SectionType>? types, bool mouthLeft = true)
        {
            if (part is null)
            {
                throw new ArgumentNullException(nameof(part));
            }

            if (patch is null)
            {
                throw new ArgumentNullException(nameof(patch));
            }

            if (patch.View != null && !part.IsHole)
            {
                SetView(part, patch.View, types); // ô cửa: bề dày tường và bề rộng cửa là hai hình khác hẳn, không đổi qua lại được
            }

            if (SectionType.Find(types, patch.TypeId) is SectionType chosen)
            {
                if (part.Ceiling is SectionCeiling now && !SectionCeilings.IsTemplate(now))
                {
                    Toggle(part, now, chosen);
                }
                else
                {
                    Use(part, chosen, SectionType.Find(types, part.TypeId));
                }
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

            if (part.IsHole)
            {
                ApplyHole(part, patch, types, mouthLeft);
                return;
            }

            if (part.IsCeiling)
            {
                ApplyCeiling(part, patch, types);
                return;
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
            if (part.IsCeiling)
            {
                part.TypeId = SectionCeilings.IsTemplate(part.Ceiling) ? part.TypeId : SectionCeilings.ShapeOf(part.Ceiling);
                return;
            }

            SectionType? type = SectionType.Match(part, types);
            part.TypeId = type?.Id ?? string.Empty;
            part.Code = type?.Code ?? string.Empty;
        }

        /// <summary>
        /// Hình sau khi đổi trên bảng nhỏ: bề rộng đổi quanh mép / tim đang canh, dầm giữ mặt trên, tường và cột giữ chân; đổi cách canh → hình dời để mép / tim mới nằm đúng chỗ mép / tim cũ. Hình tự do
        /// → null (giữ nguyên hình). Cửa, hốc: cao đổi ở đỉnh, đổi cao đáy thì cả ô dời, hốc giữ miệng.
        /// </summary>
        /// <param name="flip">Hốc: đổi miệng sang phía kia. Cửa: lật.</param>
        public static List<Vector2>? Outline(SectionPart before, SectionPart after, IReadOnlyList<Vector2> outline, bool flip = false)
        {
            if (before is null)
            {
                throw new ArgumentNullException(nameof(before));
            }

            if (after is null)
            {
                throw new ArgumentNullException(nameof(after));
            }

            if (before.IsHole && after.IsHole)
            {
                return HoleOutline(before, after, outline, flip);
            }

            if (before.IsCeiling && after.IsCeiling)
            {
                return CeilingOutline(before, after, outline);
            }

            SectionMeasure measure = SectionShapes.Measure(before.Kind, outline);
            if (measure.IsNotched)
            {
                return SectionShapes.ResizeNotched(outline, before.IsRun ? (double?)null : after.Width, after.Height, before.Align);
            }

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

        /// <summary>Trần: đầu trái, các mặt không đổi đứng yên; gõ cao trần → cả tấm dời theo. Hình tự do → null.</summary>
        private static List<Vector2>? CeilingOutline(SectionPart before, SectionPart after, IReadOnlyList<Vector2> outline)
        {
            if (after.Ceiling is null || SectionCeilings.IsTemplate(after.Ceiling) || SectionCeilings.Read(outline, before.Ceiling?.Zoom ?? 1) is null || !(SectionFrame.Of(outline) is SectionFrame frame))
            {
                return null;
            }

            double lift = before.Height > 0 && after.Height > 0 ? after.Height - before.Height : 0;
            return SectionCeilings.Outline(after.Ceiling, after.Width).Select(p => frame.ToWorld(p + new Vector2(0, lift))).ToList();
        }

        /// <summary>Trần đang có: bấm hình chưa có là thêm vào khoảng rộng nhất (khe rèm: đầu trái trước), bấm hình đang có là bỏ, "Phẳng" là bỏ hết.</summary>
        private static void Toggle(SectionPart part, SectionCeiling now, SectionType chosen)
        {
            string shape = chosen.Id;
            if (shape == SectionCeilingKinds.Flat || SectionCeilings.Has(now, shape))
            {
                part.Ceiling = SectionCeilings.Without(now, shape);
            }
            else if (chosen.Template is SectionCeiling template)
            {
                int widest = Enumerable.Range(0, now.Spans.Count).OrderByDescending(i => now.Spans[i].Width).First();
                double middle = now.Spans.Take(widest).Sum(s => s.Width) + (now.Spans[widest].Width / 2), end = SectionCeilings.WidthOf(now);
                foreach (double x in shape == SectionCeilingKinds.Curtain ? new[] { 0, end } : new[] { middle })
                {
                    if (SectionCeilings.With(now, template, shape, part.Width, x) is SectionCeiling next)
                    {
                        part.Ceiling = next;
                        break;
                    }
                }
            }

            part.TypeId = SectionCeilings.ShapeOf(part.Ceiling);
        }

        private static void ApplyCeiling(SectionPart part, SectionPartPatch patch, IReadOnlyList<SectionType>? types)
        {
            SectionCeiling ceiling = part.Ceiling ??= new SectionCeiling();
            if (patch.CeilingKey != null)
            {
                SectionCeilings.Set(ceiling, part.Width, patch.CeilingKey, patch.CeilingValue);
            }

            if (patch.Cove is bool cove)
            {
                SectionCeiling? usual = SectionType.Find(types, part.TypeId)?.Template;
                SectionCeilingSpan? step = usual?.Spans.FirstOrDefault(s => s.Cove > 0);
                SectionCeilings.SetCoves(ceiling, part.Width, cove ? (step?.Cove ?? CeilingRules.DefaultCoveWidth) * ceiling.Zoom : 0, (step?.Lip ?? CeilingRules.DefaultCoveLip) * ceiling.Zoom);
            }

            if (patch.Frame is bool frame)
            {
                ceiling.SetOff(SectionCeilings.Frame, !frame);
                ceiling.SetOff(SectionCeilings.Hanger, !frame);
            }

            if (patch.Flip)
            {
                SectionCeilings.Mirror(ceiling);
            }

            part.Scale = patch.Scale is double scale && scale > 0 ? scale : part.Scale;
            Retype(part, types);
        }

        private static List<Vector2>? HoleOutline(SectionPart before, SectionPart after, IReadOnlyList<Vector2> outline, bool flip)
        {
            double? width = !before.IsCut ? after.Width : before.IsNiche ? after.Hole!.Depth : (double?)null; // mặt cắt cửa: bề ngang là bề dày tường
            int way = outline.Count > 1 && outline[1].X < outline[0].X - SectionShapes.Tol ? -1 : 1; // cửa mặt đứng đã lật: cạnh đáy đi từ phải sang, "mép trái" vẫn là mép trái trên hình
            int align = before.IsCut ? -1 : before.Align * way;
            flip &= before.IsCut || before.IsOpening;
            if (!(SectionShapes.ResizeRect(outline, width, after.Height, align, keepTop: false) is List<Vector2> rect))
            {
                return flip ? SectionHoles.Flip(outline) : null;
            }

            Vector2 shift = (rect[3] - rect[0]).Normalized() * (after.Hole!.Sill - before.Hole!.Sill);
            if (!before.IsCut)
            {
                shift += (rect[1] - rect[0]) * (way * (before.Align - after.Align) / 2.0);
            }

            rect = rect.Select(p => p + shift).ToList();
            return flip ? SectionHoles.Flip(rect) : rect;
        }

        /// <summary>Cửa đổi kiểu: cỡ, loại, mẫu, lanh tô theo kiểu mới; cao đáy, lanh tô, chỗ đứng trong tường người dùng đã đặt khác kiểu cũ thì giữ (trừ khi đổi cửa đi ↔ cửa sổ).</summary>
        private static void UseHole(SectionPart part, SectionType type, SectionType? before)
        {
            SectionHole hole = part.Hole ??= new SectionHole();
            (bool window, double sill, double top, double bottom, int align) = (hole.IsWindow, hole.Sill, hole.LintelTop, hole.LintelBottom, part.Align);
            Size(part, type);
            if (before is null || window != hole.IsWindow)
            {
                hole.Offset = null;
                return;
            }

            if (part.IsOpening && part.IsCut && align != before.Place)
            {
                part.Align = align;
            }

            double Keep(double now, double was, double next) => Math.Abs(now - was) > SectionShapes.Tol ? now : next;
            hole.Sill = Keep(sill, before.Sill, type.Sill);
            hole.LintelTop = Keep(top, before.LintelTop, type.LintelTop);
            hole.LintelBottom = Keep(bottom, before.LintelBottom, type.LintelBottom);
        }

        private static void ApplyHole(SectionPart part, SectionPartPatch patch, IReadOnlyList<SectionType>? types, bool mouthLeft)
        {
            SectionHole hole = part.Hole ??= new SectionHole();
            hole.Sill = patch.Sill is double sill && sill >= 0 ? sill : hole.Sill;
            if (patch.Depth is double depth && depth >= 1 && part.IsNiche)
            {
                hole.Depth = depth;
                Retype(part, types);
            }

            if (patch.LintelTop is double top && top >= 0)
            {
                hole.LintelTop = top;
                SectionHoles.Show(hole, SectionHoles.LintelTop);
            }

            if (patch.LintelBottom is double bottom && bottom >= 0)
            {
                hole.LintelBottom = bottom;
                SectionHoles.Show(hole, SectionHoles.LintelBottom);
            }

            if (patch.Frame is bool frame)
            {
                hole.SetOff(SectionHoles.Body, !frame);
            }

            part.Scale = patch.Scale is double scale && scale > 0 ? scale : part.Scale;
            if (!part.IsCut)
            {
                part.Align = patch.Align is int align ? Math.Sign(align) : part.Align;
            }
            else if (patch.WallSide is int side && part.IsOpening)
            {
                part.Align = Math.Sign(mouthLeft ? side : -side);
                hole.Offset = null; // chọn lại chỗ canh sẵn thay cho chỗ đã dời tay
            }
        }

        /// <summary>Mẫu của kiểu cửa vừa đổi (người dùng quét mẫu mới, bỏ mẫu): cửa đang gắn kiểu đó nhận mẫu mới, số đo giữ nguyên. Không đổi gì → false.</summary>
        /// <param name="before">Chỗ đứng trong tường theo kiểu lúc trước — cửa chưa ai canh lại thì theo kiểu mới.</param>
        public static bool UseSample(SectionPart part, SectionType type, int before)
        {
            if (part is null)
            {
                throw new ArgumentNullException(nameof(part));
            }

            if (type is null)
            {
                throw new ArgumentNullException(nameof(type));
            }

            if (!part.IsOpening || !(part.Hole is SectionHole hole))
            {
                return false;
            }

            int align = part.IsCut && part.Align == before ? type.Place : part.Align;
            if (align == part.Align && SectionBody.Print(type.SampleOf(part.View)) == SectionBody.Print(hole.Sample))
            {
                return false;
            }

            (hole.Sample, part.Align) = (type.SampleOf(part.View), align);
            hole.SampleCode = hole.Sample is null ? null : type.Code;
            return true;
        }

        /// <summary>Cửa không theo kiểu nào (cỡ gõ tay, kiểu đã xóa) nhận mẫu mới của chính mã đó ở đúng mặt <paramref name="view"/> (<see cref="Walls.DoorViewKind"/>). Không đổi gì → false.</summary>
        public static bool UseSample(SectionPart part, string view, Walls.DoorSample sample)
        {
            if (part is null)
            {
                throw new ArgumentNullException(nameof(part));
            }

            if (!part.IsOpening || !(part.Hole is SectionHole hole) || !SectionBody.Usable(sample, part.IsCut ? Walls.DoorViewKind.Section : Walls.DoorViewKind.Elevation) || sample.View != view
                || SectionBody.Print(sample) == SectionBody.Print(hole.Sample))
            {
                return false;
            }

            hole.Sample = sample;
            return true;
        }

        /// <summary>Vật liệu hatch của kiểu; kiểu không nói → gạch cho tường, bê tông cho sàn / dầm / cột.</summary>
        private static string MaterialOf(SectionPart part, SectionType? type) =>
            type != null && type.MaterialId.Length > 0 ? type.MaterialId : part.IsWall ? ConstructionMaterials.Brick : ConstructionMaterials.Concrete;

        private static void Size(SectionPart part, SectionType type)
        {
            part.TypeId = type.Id;
            part.Code = type.Code;
            part.Width = type.Width;
            if (part.IsCeiling)
            {
                List<string>? off = part.Ceiling?.Off;
                part.Ceiling = SectionCeilings.Copy(type.Template ?? SectionCeilings.Template(type.Id));
                part.Ceiling.Off = off;
            }
            else if (part.IsBeam)
            {
                part.Height = type.Height;
                part.Cover = part.Cover < part.Height - 1 ? part.Cover : 0;
            }
            else if (part.Hole is SectionHole hole)
            {
                part.Height = type.Height;
                hole.Symbol = type.Symbol;
                hole.Depth = part.IsNiche ? type.Depth : hole.Depth;
                hole.Sill = type.Sill;
                hole.LintelTop = type.LintelTop;
                hole.LintelBottom = type.LintelBottom;
                hole.Sample = part.IsOpening ? type.SampleOf(part.View) : null;
                hole.SampleCode = hole.Sample is null ? null : type.Code;
                part.Align = part.IsOpening && part.IsCut ? type.Place : part.Align;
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
            else if (part.Ceiling is SectionCeiling ceiling)
            {
                SectionCeilings.Turn(ceiling);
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
            if (part.IsCeiling)
            {
                return; // chỉ đổi nét đậm ↔ nét thấy
            }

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
