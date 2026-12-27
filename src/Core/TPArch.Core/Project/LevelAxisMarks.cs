using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.Serialization;
using TPArch.Core.Geometry;
using TPArch.Core.Persistence;

namespace TPArch.Core.Project
{
    /// <summary>
    /// Thiết lập CHUNG cho mọi trục cos của bản vẽ (06/12, spec docs/specs/ui/free-drawing.md câu V4-4b): mẫu ký hiệu (cùng mẫu với triển khai — <see cref="LevelMarkTemplates"/>)
    /// + luật bật / tắt ký hiệu theo phía (như bóng trục — <see cref="Grids.GridBubbles"/>). Lưu ở từ điển bản vẽ <see cref="LevelAxisMarks.LookKey"/>.
    /// </summary>
    [DataContract]
    public sealed class LevelAxisLook
    {
        public LevelAxisLook()
        {
            SetDefaults();
        }

        /// <summary><see cref="LevelMarkTemplates.Triangle"/> (mặc định — như mặt cắt triển khai) / <see cref="LevelMarkTemplates.Circle"/>.</summary>
        [DataMember(Name = "template", Order = 1)]
        public string Template { get; set; } = null!;

        /// <summary>Luật theo phía: mọi đầu trục cos có hướng ra ngoài cùng <see cref="LevelAxisSide.Direction"/> bật / tắt ký hiệu theo luật này (trục ký hiệu Riêng không theo).</summary>
        [DataMember(Name = "sides", Order = 2, EmitDefaultValue = false)]
        public List<LevelAxisSide>? Sides { get; set; }

        public LevelAxisLook Clone() => new LevelAxisLook
        {
            Template = Template,
            Sides = Sides?.Select(s => new LevelAxisSide { Direction = s.Direction, Show = s.Show }).ToList(),
        };

        [OnDeserializing]
        private void OnDeserializing(StreamingContext context) => SetDefaults();

        [OnDeserialized]
        private void OnDeserialized(StreamingContext context) => Template = LevelMarkTemplates.Normalize(Template);

        private void SetDefaults() => Template = LevelMarkTemplates.Triangle;
    }

    /// <summary>Một luật phía: hướng ra ngoài của đầu trục (radian, toạ độ thật) → bật / tắt ký hiệu.</summary>
    [DataContract]
    public sealed class LevelAxisSide
    {
        [DataMember(Name = "dir", Order = 1)]
        public double Direction { get; set; }

        [DataMember(Name = "show", Order = 2)]
        public bool Show { get; set; }
    }

    /// <summary>Trạng thái ký hiệu hai đầu của một trục cos (mini panel).</summary>
    public sealed class LevelAxisMarkState
    {
        public bool Start { get; set; }

        public bool End { get; set; }

        public bool Own { get; set; }

        /// <summary>Tên phía theo màn hình (Trái / Phải…) của đầu đầu / đầu cuối.</summary>
        public string StartSide { get; set; } = string.Empty;

        public string EndSide { get; set; } = string.Empty;
    }

    /// <summary>
    /// Ký hiệu cos hai đầu trục cos (thuần — test <c>LevelAxisMarksTests</c>; người dùng chốt 06/12: "mặc định tắt / mở tự động các cote cùng phía, có thêm lựa chọn phụ tắt mở riêng,
    /// giống nguyên tắt mở bóng trục"; trục mới chỉ có ký hiệu ĐẦU TRÁI). Đầu "trái" = hướng ra ngoài ngược trục X của UCS lúc vẽ (<see cref="LevelAxis.Angle"/>).
    /// </summary>
    public static class LevelAxisMarks
    {
        public const string LookType = "tpa.levelaxislook";

        public const int LookVersion = 1;

        /// <summary>Khóa từ điển bản vẽ của thiết lập chung.</summary>
        public const string LookKey = "TPA_LEVEL_AXIS_LOOK";

        /// <summary>Sai số hướng của luật phía (sin góc lệch ≈ 3°) — người dùng kéo đầu lệch nhẹ vẫn cùng phía.</summary>
        public const double SideSine = 0.05;

        public static readonly EnvelopeSerializer<LevelAxisLook> LookSerializer = new EnvelopeSerializer<LevelAxisLook>(LookType, LookVersion);

        /// <summary>Hướng ra ngoài (đơn vị) tại đầu <paramref name="end"/> của nét; nét suy biến → theo góc UCS.</summary>
        public static Vector2 Outward(Segment2 line, bool end, double angle = 0)
        {
            Vector2 d = line.End - line.Start;
            if (d.Length < Tolerance.Length)
            {
                d = Angles.Direction(angle);
            }

            d = d.Normalized();
            return end ? d : d * -1;
        }

        /// <summary>Đầu có hướng ra ngoài <paramref name="outward"/> là đầu trái theo UCS lúc vẽ.</summary>
        public static bool IsLeft(Vector2 outward, double angle) => outward.Dot(Angles.Direction(angle)) < 0;

        /// <summary>Đầu <paramref name="end"/> có ký hiệu cos: Riêng → cờ của trục; luật phía khớp → luật; không thì mặc định = chỉ đầu trái.</summary>
        public static bool Shows(LevelAxis axis, LevelAxisLook? look, Segment2 line, bool end)
        {
            if (axis is null)
            {
                return false;
            }

            if (axis.MarkOwn)
            {
                return end ? axis.ShowEnd : axis.ShowStart;
            }

            Vector2 outward = Outward(line, end, axis.Angle);
            LevelAxisSide? rule = look?.Sides?.FirstOrDefault(s => Same(s.Direction, outward));
            return rule?.Show ?? IsLeft(outward, axis.Angle);
        }

        /// <summary>
        /// Bật / tắt ký hiệu đầu <paramref name="end"/>: trục Riêng → chỉ trục này; còn lại → luật phía trong <paramref name="look"/> (mọi trục cùng phía — thay luật cũ cùng hướng,
        /// không chồng thêm). Trả true nếu đổi luật chung (mọi trục phải vẽ lại ký hiệu).
        /// </summary>
        public static bool SetSide(LevelAxis axis, LevelAxisLook look, Segment2 line, bool end, bool show)
        {
            if (axis.MarkOwn)
            {
                if (end)
                {
                    axis.ShowEnd = show;
                }
                else
                {
                    axis.ShowStart = show;
                }

                return false;
            }

            Vector2 outward = Outward(line, end, axis.Angle);
            look.Sides ??= new List<LevelAxisSide>();
            look.Sides.RemoveAll(s => Same(s.Direction, outward));
            look.Sides.Add(new LevelAxisSide { Direction = outward.Angle, Show = show });
            return true;
        }

        /// <summary>Ký hiệu Riêng (true: giữ đúng hai đầu đang hiện, từ nay bật / tắt chỉ trục này) / theo phía (false).</summary>
        public static void SetOwn(LevelAxis axis, LevelAxisLook? look, Segment2 line, bool own)
        {
            if (own == axis.MarkOwn)
            {
                return;
            }

            if (own)
            {
                axis.ShowStart = Shows(axis, look, line, false);
                axis.ShowEnd = Shows(axis, look, line, true);
                axis.MarkOwn = true;
            }
            else
            {
                axis.MarkOwn = false;
                axis.ShowStart = false;
                axis.ShowEnd = false;
            }
        }

        public static LevelAxisMarkState State(LevelAxis axis, LevelAxisLook? look, Segment2 line) => new LevelAxisMarkState
        {
            Start = Shows(axis, look, line, false),
            End = Shows(axis, look, line, true),
            Own = axis.MarkOwn,
            StartSide = SideLabel(Outward(line, false, axis.Angle), axis.Angle),
            EndSide = SideLabel(Outward(line, true, axis.Angle), axis.Angle),
        };

        /// <summary>Tên phía theo UCS lúc vẽ (nét ngang: Trái / Phải; người dùng xoay dựng đứng: Dưới / Trên).</summary>
        public static string SideLabel(Vector2 outward, double angle)
        {
            Vector2 local = Angles.Direction(outward.Angle - angle);
            return Math.Abs(local.X) >= Math.Abs(local.Y) ? (local.X < 0 ? "Trái" : "Phải") : (local.Y < 0 ? "Dưới" : "Trên");
        }

        /// <summary>
        /// Trục bản cũ (ký hiệu KHCOS ở đầu cuối) chuyển sang ký hiệu dùng chung: chưa có luật cho hai phía của nét → thêm luật giữ đúng chỗ cũ (đầu cuối bật, đầu đầu tắt) —
        /// ⟳ không làm ký hiệu nhảy sang đầu kia. Trả true nếu thêm luật.
        /// </summary>
        public static bool AdoptLegacy(LevelAxis axis, LevelAxisLook look, Segment2 line)
        {
            bool added = false;
            look.Sides ??= new List<LevelAxisSide>();
            foreach (bool end in new[] { false, true })
            {
                Vector2 outward = Outward(line, end, axis.Angle);
                if (!look.Sides.Any(s => Same(s.Direction, outward)))
                {
                    look.Sides.Add(new LevelAxisSide { Direction = outward.Angle, Show = end });
                    added = true;
                }
            }

            return added;
        }

        /// <summary>
        /// Người dùng vừa xoay / lật / kéo nét bằng lệnh AutoCAD (AGENTS mục 37): ký hiệu đang có ở đầu nào thì ở lại đầu đó. Luật phía ở hướng mới cho kết quả khác → trục thành Riêng, giữ đúng các
        /// đầu đang hiện. Trả true nếu vừa thành Riêng.
        /// </summary>
        public static bool Keep(LevelAxis axis, LevelAxisLook? look, Segment2 before, Segment2 now)
        {
            if (axis.MarkOwn || (Shows(axis, look, before, false) == Shows(axis, look, now, false) && Shows(axis, look, before, true) == Shows(axis, look, now, true)))
            {
                return false;
            }

            SetOwn(axis, look, before, true);
            return true;
        }

        /// <summary>Nét vừa quay ngược quá một phần tư vòng (xoay 180°, lật, kéo đầu này qua khỏi đầu kia).</summary>
        public static bool Reversed(Segment2 before, Segment2 now) => before.Vector.Dot(now.Vector) < -1e-6 * before.Length * now.Length;

        /// <summary>Nét vừa xoay bao nhiêu (radian, −π…π); nét suy biến → 0.</summary>
        public static double Turn(Segment2 before, Segment2 now) =>
            before.IsDegenerate || now.IsDegenerate ? 0 : Angles.Near(now.Vector.Angle - before.Vector.Angle, 0);

        /// <summary>
        /// Ký hiệu đang có cỡ <paramref name="size"/> phải nhân với bao nhiêu (1 = để nguyên). Tỷ lệ đổi từ <paramref name="drawn"/> sang <paramref name="wanted"/> → nhân theo, ký hiệu người dùng đã
        /// tự phóng / thu vẫn lớn nhỏ hơn đúng chừng đó.
        /// </summary>
        /// <param name="drawn">Tỷ lệ tool đã dùng lần trước; 0 = không rõ → về đúng tỷ lệ.</param>
        /// <param name="exact">Người dùng vừa chọn tỷ lệ ở panel → đúng cỡ tỷ lệ đó, bỏ phần tự phóng.</param>
        public static double Resize(double size, double drawn, double wanted, bool exact = false)
        {
            if (!(size > 0) || !(wanted > 0))
            {
                return 1;
            }

            double factor = exact || !(drawn > 0) || Math.Abs(size - drawn) <= 1e-6 * drawn ? wanted / size : wanted / drawn;
            return Math.Abs(factor - 1) <= 1e-9 ? 1 : factor;
        }

        /// <summary>Góc ký hiệu mới: theo hướng nét HIỆN TẠI (người dùng ROTATE nét — mục 29), chiều theo trục X của UCS lúc vẽ.</summary>
        public static double Rotation(Segment2 line, LevelAxis axis)
        {
            if (line.IsDegenerate)
            {
                return axis.Angle;
            }

            return line.Vector.Dot(Angles.Direction(axis.Angle)) < 0 ? line.Vector.Angle + Math.PI : line.Vector.Angle;
        }

        /// <summary>
        /// Ký hiệu cos tại đầu <paramref name="end"/> (mũi tại đầu nét, vạch cos chạy RA NGOÀI nét — đầu trái lật sang trái). Dựng tại gốc (block 1:1 mm giấy, chèn Scale =
        /// <paramref name="scale"/>, xoay <see cref="Rotation"/>).
        /// </summary>
        public static DeploySymbol Symbol(LevelAxisLook? look, LevelAxis axis, Segment2 line, bool end, string cos, double scale) =>
            Symbol(look, axis, IsLeft(Outward(line, end, axis.Angle), Rotation(line, axis)), cos, scale);

        /// <summary>Ký hiệu cos có vạch chạy sang trái (<paramref name="left"/>) / sang phải.</summary>
        public static DeploySymbol Symbol(LevelAxisLook? look, LevelAxis axis, bool left, string cos, double scale) =>
            LevelMarkTemplates.Build(axis.TemplateOr(look), Vector2.Zero, cos, axis.Name, !axis.NameHidden, left, scale);

        /// <summary>Thuộc tính COS / TEN của ký hiệu theo trục (chữ cos, tên — ẩn thì rỗng).</summary>
        public static Dictionary<string, string> Values(LevelAxis axis, string cos) => new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            [LevelMarkTemplates.CosTag] = cos ?? string.Empty,
            [LevelMarkTemplates.NameTag] = axis.NameHidden ? string.Empty : axis.Name ?? string.Empty,
        };

        private static bool Same(double angle, Vector2 outward)
        {
            Vector2 d = Angles.Direction(angle);
            Vector2 o = outward.Normalized();
            return d.Dot(o) > 0 && Math.Abs(d.Cross(o)) < SideSine;
        }
    }

    /// <summary>Hai đầu một trục cos (đọc từ bản vẽ) cho luật gióng.</summary>
    public sealed class LevelAxisEnds
    {
        /// <param name="startReach">Ký hiệu cos đầu đầu thò ra ngoài đầu nét bao nhiêu mm (0 = không ký hiệu) — điểm kéo + nét gióng đặt ở mép ngoài ký hiệu (14/12).</param>
        public LevelAxisEnds(string id, Segment2 line, bool startFree, bool endFree, double startReach = 0, double endReach = 0)
        {
            Id = id ?? string.Empty;
            Line = line;
            StartFree = startFree;
            EndFree = endFree;
            StartReach = Math.Max(0, startReach);
            EndReach = Math.Max(0, endReach);
        }

        public double StartReach { get; }

        public double EndReach { get; }

        /// <summary>
        /// Điểm kéo của đầu <paramref name="end"/> (người dùng 14/12: "dời nét đứt cam cũng như điểm kéo của 2 đầu trục ra bằng mép ngoài của kí hiệu"): đầu nét dời ra ngoài theo
        /// hướng nét đúng phần ký hiệu thò ra; đầu không ký hiệu = đầu nét.
        /// </summary>
        public Vector2 Grip(bool end) => Point(end) + (LevelAxisMarks.Outward(Line, end) * (end ? EndReach : StartReach));

        public string Id { get; }

        public Segment2 Line { get; }

        public bool StartFree { get; }

        public bool EndFree { get; }

        public Vector2 Point(bool end) => end ? Line.End : Line.Start;

        public bool IsFree(bool end) => end ? EndFree : StartFree;
    }

    /// <summary>Một đầu trục cos phải dời (kết quả luật gióng).</summary>
    public sealed class LevelAxisEndMove
    {
        public LevelAxisEndMove(string id, bool end, Vector2 point)
        {
            Id = id;
            End = end;
            Point = point;
        }

        public string Id { get; }

        public bool End { get; }

        public Vector2 Point { get; }
    }

    /// <summary>
    /// Gióng đầu trục cos (06/12 — "kéo, gióng trục cote tương tự trục mặt bằng", spec free-drawing câu V4-4b; như <see cref="Grids.GridEndAlignment"/>): các đầu cùng phía của các
    /// nét song song nằm trên cùng một đường vuông góc = thẳng hàng; kéo một đầu ĐANG KHÓA → mọi đầu thẳng hàng đang khóa trượt theo dọc nét của chúng (giữ cos); đầu bỏ khóa kéo riêng.
    /// </summary>
    public static class LevelAxisAlignment
    {
        /// <summary>Sai số song song (sin góc lệch).</summary>
        public const double ParallelSine = 1e-3;

        /// <summary>Nét ngắn nhất sau khi kéo (mm) — kéo quá đầu kia thì không kéo theo trục đó.</summary>
        public const double MinLength = 10;

        /// <summary>Các đầu thẳng hàng với đầu <paramref name="end"/> của trục <paramref name="id"/> (kể cả nó). Đầu bỏ khóa → chỉ nó; đầu bỏ khóa của trục khác không tính.</summary>
        public static List<(string Id, bool End)> Aligned(IReadOnlyList<LevelAxisEnds> axes, string id, bool end)
        {
            var result = new List<(string, bool)>();
            LevelAxisEnds? self = axes?.FirstOrDefault(a => a.Id == id);
            if (self is null)
            {
                return result;
            }

            result.Add((id, end));
            if (self.IsFree(end) || !(Direction(self.Line) is Vector2 d))
            {
                return result;
            }

            Vector2 outward = end ? d : d * -1;
            double s = self.Point(end).Dot(d);
            foreach (LevelAxisEnds other in axes!)
            {
                if (other.Id == id || !(Direction(other.Line) is Vector2 od) || Math.Abs(od.Cross(d)) > ParallelSine)
                {
                    continue;
                }

                foreach (bool e in new[] { false, true })
                {
                    Vector2 o = e ? od : od * -1;
                    if (!other.IsFree(e) && o.Dot(outward) > 0 && Math.Abs(other.Point(e).Dot(d) - s) < Tolerance.Length)
                    {
                        result.Add((other.Id, e));
                    }
                }
            }

            return result;
        }

        /// <summary>
        /// Người dùng kéo đầu <paramref name="end"/> của trục <paramref name="id"/> từ chỗ cũ (trong <paramref name="axes"/>) tới <paramref name="target"/>: các đầu thẳng hàng đang
        /// khóa trượt dọc nét của chúng cùng khoảng (theo hướng nét; trục nào bị kéo quá đầu kia thì bỏ). Trả các đầu KHÁC phải dời (đầu vừa kéo người dùng đã kéo).
        /// </summary>
        public static List<LevelAxisEndMove> Follow(IReadOnlyList<LevelAxisEnds> axes, string id, bool end, Vector2 target)
        {
            var moves = new List<LevelAxisEndMove>();
            LevelAxisEnds? self = axes?.FirstOrDefault(a => a.Id == id);
            if (self is null || !(Direction(self.Line) is Vector2 d))
            {
                return moves;
            }

            double shift = (target - self.Point(end)).Dot(d);
            if (Math.Abs(shift) < Tolerance.Length)
            {
                return moves;
            }

            foreach ((string otherId, bool otherEnd) in Aligned(axes!, id, end))
            {
                if (otherId == id)
                {
                    continue;
                }

                LevelAxisEnds other = axes!.First(a => a.Id == otherId);
                Vector2 moved = other.Point(otherEnd) + (d * shift);
                Vector2 otherOut = (other.Point(otherEnd) - other.Point(!otherEnd)).Normalized();
                if ((moved - other.Point(!otherEnd)).Dot(otherOut) >= MinLength) // không kéo quá đầu kia (nét lật ngược)
                {
                    moves.Add(new LevelAxisEndMove(otherId, otherEnd, moved));
                }
            }

            return moves;
        }

        /// <summary>
        /// Nét đứt gióng qua các đầu thẳng hàng với đầu <paramref name="end"/> (≥ 2 đầu; đầu bỏ khóa → null) — đặt ở điểm kéo của đầu đó (<see cref="LevelAxisEnds.Grip"/>: mép ngoài
        /// ký hiệu, 14/12), dài từ đầu thấp nhất tới đầu cao nhất.
        /// </summary>
        public static Segment2? Guide(IReadOnlyList<LevelAxisEnds> axes, string id, bool end)
        {
            List<(string Id, bool End)> aligned = Aligned(axes, id, end);
            if (aligned.Count < 2)
            {
                return null;
            }

            List<Vector2> points = aligned.Select(a => axes.First(x => x.Id == a.Id).Point(a.End)).ToList();
            LevelAxisEnds self = axes.First(a => a.Id == id);
            Vector2 d = Direction(self.Line)!.Value;
            var n = new Vector2(-d.Y, d.X);
            Vector2 low = points.OrderBy(p => p.Dot(n)).First();
            Vector2 high = points.OrderBy(p => p.Dot(n)).Last();
            Vector2 at = self.Grip(end);
            return new Segment2(at + (n * (low - at).Dot(n)), at + (n * (high - at).Dot(n)));
        }

        /// <summary>Nét gióng của cả hai đầu trục đang chọn.</summary>
        public static List<Segment2> Guides(IReadOnlyList<LevelAxisEnds> axes, string id)
        {
            var result = new List<Segment2>();
            foreach (bool end in new[] { false, true })
            {
                if (Guide(axes, id, end) is Segment2 guide)
                {
                    result.Add(guide);
                }
            }

            return result;
        }

        /// <summary>
        /// Khóa gióng lại đầu <paramref name="end"/> (như <see cref="Grids.GridEndAlignment.SetFree"/>): về hàng gần nhất của các đầu cùng phía ĐANG KHÓA của nét song song khác —
        /// trả chỗ mới của đầu (trượt dọc nét, giữ cos); đã thẳng hàng / không còn hàng nào → null (giữ chỗ).
        /// </summary>
        public static Vector2? Realign(IReadOnlyList<LevelAxisEnds> axes, string id, bool end)
        {
            LevelAxisEnds? self = axes?.FirstOrDefault(a => a.Id == id);
            if (self is null || !(Direction(self.Line) is Vector2 d))
            {
                return null;
            }

            Vector2 outward = end ? d : d * -1;
            Vector2 at = self.Point(end);
            double s = at.Dot(d);
            double? best = null;
            foreach (LevelAxisEnds other in axes!)
            {
                if (other.Id == id || !(Direction(other.Line) is Vector2 od) || Math.Abs(od.Cross(d)) > ParallelSine)
                {
                    continue;
                }

                foreach (bool e in new[] { false, true })
                {
                    Vector2 o = e ? od : od * -1;
                    if (other.IsFree(e) || o.Dot(outward) <= 0)
                    {
                        continue;
                    }

                    double row = other.Point(e).Dot(d);
                    if (best is null || Math.Abs(row - s) < Math.Abs(best.Value - s))
                    {
                        best = row;
                    }
                }
            }

            if (best is null || Math.Abs(best.Value - s) < Tolerance.Length)
            {
                return null;
            }

            Vector2 moved = at + (d * (best.Value - s));
            return (moved - self.Point(!end)).Dot(outward) >= MinLength ? moved : (Vector2?)null;
        }

        private static Vector2? Direction(Segment2 line)
        {
            Vector2 d = line.End - line.Start;
            return d.Length < Tolerance.Length ? (Vector2?)null : d.Normalized();
        }
    }
}
