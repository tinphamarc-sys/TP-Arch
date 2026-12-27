using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Components;
using TPArch.Core.Geometry;
using TPArch.Core.Project;
using TPArch.Core.Settings;

namespace TPArch.Core.Sections
{
    /// <summary>Phần tường bị khoét quanh ô, tính từ đáy ô.</summary>
    public readonly struct SectionHoleCut
    {
        internal SectionHoleCut(double height, double wrapBelow, double wrapAbove, double lintelBelow, double lintelAbove)
        {
            Height = height;
            WrapBelow = wrapBelow;
            WrapAbove = wrapAbove;
            LintelBelow = lintelBelow;
            LintelAbove = lintelAbove;
        }

        /// <summary>Cao ô (hoàn thiện).</summary>
        public double Height { get; }

        public double WrapBelow { get; }

        public double WrapAbove { get; }

        public double LintelBelow { get; }

        public double LintelAbove { get; }

        /// <summary>Lõi tường hở từ …</summary>
        public double Low => -(WrapBelow + LintelBelow);

        /// <summary>… tới.</summary>
        public double High => Height + WrapAbove + LintelAbove;
    }

    /// <summary>
    /// Nét quanh cửa, cửa sổ, lỗ thủng, hốc trên mặt cắt đúng quy ước hình triển khai (AGENTS.md mục 30): ô là kích thước HOÀN THIỆN, vữa bọc và lanh tô nằm ngoài ô. Khung, kính, cánh là một khối riêng
    /// (<see cref="SectionBody"/>). Thuần — test <c>SectionHolesTests</c>.
    /// </summary>
    public static class SectionHoles
    {
        /// <summary>Thân cửa — một block (<see cref="SectionBody"/>).</summary>
        public const string Body = "body";
        public const string WrapTop = "wrap.top";
        public const string WrapBottom = "wrap.bottom";
        public const string LintelTop = "lintel.top";
        public const string LintelBottom = "lintel.bottom";
        public const string CoatPrefix = "coat.";

        /// <summary>Đuôi tên hatch của một nét (<see cref="LintelTop"/> + đuôi = hatch lanh tô trên).</summary>
        public const string HatchSuffix = ".hatch";

        /// <summary>Tường còn lại mỏng hơn số này (mm) thì coi như ô chạm hết tường.</summary>
        public const double MinRest = 1;

        /// <summary>Khung, cánh vẽ thành từng nét rời trong các bản vẽ thử trước 25/12: gặp thì thay bằng thân cửa.</summary>
        private static readonly string[] LooseFrame = { "frame", "glass", "head", "leaf" };

        /// <summary>Lanh tô, đà dưới, vữa bọc thật sự vẽ được với phần tường còn lại — không đủ chỗ thì bỏ (dầm / sàn làm lanh tô), như hình triển khai.</summary>
        public static SectionHoleCut CutOf(SectionPart part, double height)
        {
            if (part is null)
            {
                throw new ArgumentNullException(nameof(part));
            }

            if (!(part.Hole?.Bed is SectionBed bed))
            {
                return new SectionHoleCut(height, 0, 0, 0, 0);
            }

            bool sill = bed.Below > MinRest;
            double wrapBelow = part.IsNiche || !sill ? 0 : Math.Min(bed.Coat, bed.Below), wrapAbove = part.IsNiche ? 0 : Math.Min(bed.Coat, bed.Above);
            return new SectionHoleCut(
                height, wrapBelow, wrapAbove,
                sill && Fits(part.Hole.LintelBottom, bed.Below - wrapBelow) ? part.Hole.LintelBottom : 0,
                Fits(part.Hole.LintelTop, bed.Above - wrapAbove) ? part.Hole.LintelTop : 0);
        }

        /// <summary>Mọi nét đi theo ô ở đúng chỗ của nó — kể cả nét người dùng đã tắt (<see cref="SectionHole.Off"/>), bên gọi tự bỏ.</summary>
        public static List<SectionBit> Bits(SectionPart part, IReadOnlyList<Vector2> outline)
        {
            if (part is null)
            {
                throw new ArgumentNullException(nameof(part));
            }

            var bits = new List<SectionBit>();
            if (!part.IsHole || !part.IsCut || !(part.Hole is SectionHole hole) || !(SectionFrame.Of(outline) is SectionFrame frame))
            {
                return bits; // mặt đứng: chỉ biên dạng ô
            }

            double x0 = hole.Bed?.Core0 ?? 0, x1 = hole.Bed?.Core1 ?? frame.Width;
            SectionHoleCut cut = CutOf(part, frame.Height);
            void Add(string key, double y0, double y1, string role, string material = "")
            {
                if (y1 - y0 > SectionShapes.Tol && x1 - x0 > SectionShapes.Tol)
                {
                    bits.Add(new SectionBit(key, frame.Rect(x0, x1, y0, y1), role, true, material));
                }
            }

            int count = 0;
            foreach (SectionStrip strip in hole.Bed?.Coats ?? new List<SectionStrip>())
            {
                bits.Add(new SectionBit(CoatPrefix + ++count, frame.Rect(strip.X, strip.X + strip.Thickness, strip.From, strip.To), nameof(DeployStroke.Thin)));
            }

            Add(WrapBottom, -cut.WrapBelow, 0, nameof(DeployStroke.Thin));
            Add(WrapTop, cut.Height, cut.Height + cut.WrapAbove, nameof(DeployStroke.Thin));
            Add(LintelBottom, cut.Low, -cut.WrapBelow, DeployLayers.Beam, ConstructionMaterials.Concrete);
            Add(LintelTop, cut.Height + cut.WrapAbove, cut.High, DeployLayers.Beam, ConstructionMaterials.Concrete);
            return bits;
        }

        /// <summary>Hình rê: mọi nét sẽ vẽ quanh ô, kể cả thân cửa; bỏ thứ người dùng đã tắt.</summary>
        public static List<SectionBit> Sketch(SectionPart part, IReadOnlyList<Vector2> outline)
        {
            List<SectionBit> bits = Bits(part, outline).Where(b => !part.Hole!.IsOff(b.Key)).ToList();
            if (SectionBody.Of(part, outline) is SectionBody body && !part.Hole!.IsOff(Body))
            {
                bits.AddRange(body.Lines().Select(l => new SectionBit(Body, body.Pose.Map(l.Points), DeployLayers.Door, l.Closed)));
            }

            return bits;
        }

        /// <summary>Thứ đáng lẽ có mà không còn trên bản vẽ = người dùng đã xóa hoặc đã lấy làm nét riêng → ghi nhớ, không vẽ lại.</summary>
        /// <param name="alive">Tên các nét còn sống.</param>
        public static void MarkMissing(SectionPart part, IReadOnlyList<Vector2> outline, ICollection<string> alive)
        {
            if (alive is null)
            {
                throw new ArgumentNullException(nameof(alive));
            }

            foreach (SectionBit bit in Bits(part, outline))
            {
                if (!alive.Contains(bit.Key))
                {
                    part.Hole!.SetOff(bit.Key, true);
                }
                else if (bit.MaterialId.Length > 0 && !alive.Contains(bit.Key + HatchSuffix))
                {
                    part.Hole!.SetOff(bit.Key + HatchSuffix, true);
                }
            }

            if (SectionBody.Of(part, outline) != null && !alive.Contains(Body) && !LooseFrame.Any(alive.Contains))
            {
                part.Hole!.SetOff(Body, true);
            }
        }

        /// <summary>Tên này là thứ đi theo ô (thân cửa, lanh tô, vữa bọc, hatch của chúng) — không phải lớp vữa của tường, sàn.</summary>
        public static bool IsBit(string? key) => key != null && (key == Body || LooseFrame.Contains(key)
            || key.StartsWith("wrap.", StringComparison.Ordinal) || key.StartsWith("lintel.", StringComparison.Ordinal) || key.StartsWith(CoatPrefix, StringComparison.Ordinal));

        /// <summary>Đang vẽ thân cửa (khung, cánh, kính hoặc mẫu).</summary>
        public static bool HasBody(SectionHole hole) => hole != null && !hole.IsEmpty && !hole.IsOff(Body);

        /// <summary>Nét của một nhóm được vẽ lại (người dùng vừa bật lại lanh tô, đổi loại cửa…).</summary>
        public static void Show(SectionHole hole, string key)
        {
            if (hole is null)
            {
                throw new ArgumentNullException(nameof(hole));
            }

            hole.SetOff(key, false);
            hole.SetOff(key + HatchSuffix, false);
        }

        /// <summary>SCALE đều cả ô: mọi số đo nhân theo, khung cửa cũng to theo.</summary>
        public static void Rescale(SectionPart part, double factor)
        {
            if (!(part?.Hole is SectionHole hole) || !(factor > 0))
            {
                return;
            }

            part.Width *= factor;
            part.Height *= factor;
            hole.Sill *= factor;
            hole.Depth *= factor;
            hole.LintelTop *= factor;
            hole.LintelBottom *= factor;
            hole.Offset *= factor;
            hole.Zoom *= factor;
            if (hole.Bed is SectionBed bed)
            {
                bed.Core0 *= factor;
                bed.Core1 *= factor;
                bed.Coat *= factor;
                bed.Below *= factor;
                bed.Above *= factor;
                foreach (SectionStrip strip in bed.Coats ?? new List<SectionStrip>())
                {
                    strip.X *= factor;
                    strip.From *= factor;
                    strip.To *= factor;
                    strip.Thickness *= factor;
                }
            }
        }

        /// <summary>Thân cửa chọn được chỗ đứng trong bề dày tường: cửa trên mặt cắt, đang vẽ thân.</summary>
        public static bool CanPlace(SectionPart part) => part != null && part.IsOpening && part.IsCut && part.Hole is SectionHole hole && HasBody(hole);

        /// <summary>Lật thì hình khác đi: miệng hốc trên mặt cắt; cửa có mẫu — hình mặc định hai bên như nhau.</summary>
        public static bool CanFlip(SectionPart part) =>
            part != null && (part.IsNiche ? part.IsCut : part.IsOpening && part.Hole is SectionHole hole && HasBody(hole) && hole.Sample != null);

        /// <summary>Đổi phía: miệng hốc / phía mở cửa sang mặt kia, ô đứng yên.</summary>
        public static List<Vector2> Flip(IReadOnlyList<Vector2> outline)
        {
            if (outline is null)
            {
                throw new ArgumentNullException(nameof(outline));
            }

            // Chữ nhật: đỉnh 0 ↔ 1, 3 ↔ 2. Hình khác: đi ngược vòng từ đỉnh 1 — cạnh đầu vẫn là cạnh đáy.
            int n = outline.Count;
            return Enumerable.Range(0, n).Select(i => outline[(1 - i + n) % n]).ToList();
        }

        /// <summary>Cao lanh tô của một ô mới: trên luôn có, dưới bậu chỉ cửa sổ (như hình triển khai). Ô hẹp hơn mức trong cài đặt thì không làm.</summary>
        /// <param name="width">Rộng ô; 0 = không xét.</param>
        public static (double Top, double Bottom) DefaultLintels(LintelSettings? settings, bool window, double width = 0)
        {
            settings ??= new LintelSettings();
            double height = settings.Enabled && settings.Height > 0 && (width <= 0 || width >= settings.MinOpeningWidth) ? settings.Height : 0;
            return (height, window ? height : 0);
        }

        private static bool Fits(double lintel, double room) => lintel > 0 && lintel <= room + SectionShapes.Tol;
    }
}
