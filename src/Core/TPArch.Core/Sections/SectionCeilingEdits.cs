using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using TPArch.Core.Project;

namespace TPArch.Core.Sections
{
    /// <summary>Bốn hình bấm sẵn, thêm / bỏ từng hình trên trần đang có, gõ số trên bảng nhỏ. Test <c>SectionCeilingEditsTests</c>.</summary>
    public static partial class SectionCeilings
    {
        /// <summary>Mã số "rộng khoảng thứ i" ("span.0"…).</summary>
        public const string SpanPrefix = "span.";

        /// <summary>Mã số "cao chỗ đổi cao thứ j" ("step.0"…).</summary>
        public const string StepPrefix = "step.";

        /// <summary>Mã số "rộng máng hắt" — chung cho mọi máng của trần.</summary>
        public const string CoveKey = "cove";

        /// <summary>Mã số "cao gờ máng hắt".</summary>
        public const string LipKey = "lip";

        /// <summary>Chỗ lõm lên hẹp hơn chừng này là khe (rèm, LED), rộng hơn là giật cấp.</summary>
        private const double MaxSlot = 400;

        /// <summary>Khoảng nhường chỗ cho số vừa gõ còn lại ít nhất chừng này.</summary>
        private const double MinRest = 50;

        /// <summary>Khe sáng giữa đầu gờ và mặt trần cao khi tool tự đặt gờ.</summary>
        private const double LightGap = 30;

        /// <summary>Hình với số thường dùng — cùng số với mặt cắt của "Triển khai phòng". Khoảng rộng 0 = phần còn lại của phòng.</summary>
        public static SectionCeiling Template(string? shape)
        {
            const double Trough = CeilingRules.DefaultCoveWidth, Edge = CeilingRules.DefaultCoveLip;
            var ceiling = new SectionCeiling { Spans = new List<SectionCeilingSpan>() };
            if (shape == SectionCeilingKinds.Step)
            {
                ceiling.Spans.Add(new SectionCeilingSpan(CeilingRules.ZoneOffset, 0, Trough, Edge));
                ceiling.Spans.Add(new SectionCeilingSpan(0, CeilingRules.DefaultRaise, Trough, Edge));
                ceiling.Spans.Add(new SectionCeilingSpan(CeilingRules.ZoneOffset));
            }
            else if (shape == SectionCeilingKinds.Curtain)
            {
                ceiling.Spans.Add(new SectionCeilingSpan(CeilingRules.DefaultCurtainWidth, CeilingRules.DefaultCurtainDepth));
                ceiling.Spans.Add(new SectionCeilingSpan());
            }
            else if (shape == SectionCeilingKinds.Led)
            {
                ceiling.Spans.Add(new SectionCeilingSpan(0, 0, Trough, Edge));
                ceiling.Spans.Add(new SectionCeilingSpan(CeilingRules.DefaultLedWidth, CeilingRules.DefaultLedDepth, Trough, Edge));
                ceiling.Spans.Add(new SectionCeilingSpan());
            }
            else
            {
                ceiling.Spans.Add(new SectionCeilingSpan());
            }

            return ceiling;
        }

        /// <summary>Trần đang có hình này không (<see cref="SectionCeilingKinds.Flat"/> = phẳng hoàn toàn).</summary>
        public static bool Has(SectionCeiling? ceiling, string shape) =>
            ceiling != null && (shape == SectionCeilingKinds.Flat ? ceiling.Spans.Count == 1 : Enumerable.Range(0, ceiling.Spans.Count).Any(i => ShapeAt(ceiling.Spans, i, ceiling.Zoom) == shape));

        /// <summary>Hình chính của trần (giật cấp → khe LED → khe rèm → phẳng).</summary>
        public static string ShapeOf(SectionCeiling? ceiling) =>
            new[] { SectionCeilingKinds.Step, SectionCeilingKinds.Led, SectionCeilingKinds.Curtain }.FirstOrDefault(s => Has(ceiling, s)) ?? SectionCeilingKinds.Flat;

        /// <summary>Riêng khoảng thứ <paramref name="i"/> thuộc hình nào (không cao hơn bên nào → phẳng).</summary>
        public static string ShapeOf(SectionCeiling ceiling, int i) => ShapeAt((ceiling ?? throw new ArgumentNullException(nameof(ceiling))).Spans, i, ceiling.Zoom);

        /// <summary>Trần mới rộng <paramref name="width"/>: cả phòng cùng cao, thêm hình của mẫu ở chỗ con trỏ, chỗ thấp nhất = 0. Phòng quá hẹp → null.</summary>
        /// <param name="x">Con trỏ, tính từ đầu trái trần.</param>
        public static SectionCeiling? Fill(SectionCeiling template, string shape, double thickness, double width, double x) => Fill(template, shape, thickness, width, x, out _);

        /// <param name="main">Khoảng thứ mấy là rìa (giật cấp) / khe của hình vừa thêm.</param>
        internal static SectionCeiling? Fill(SectionCeiling template, string shape, double thickness, double width, double x, out int main)
        {
            main = 0;
            if (template is null)
            {
                throw new ArgumentNullException(nameof(template));
            }

            if (!(width >= MinRest))
            {
                return null;
            }

            var flat = new SectionCeiling { Spans = new List<SectionCeilingSpan> { new SectionCeilingSpan(width) }, Off = template.Off?.ToList() };
            SectionCeiling? result = shape == SectionCeilingKinds.Flat ? flat : With(flat, template, shape, thickness, x, out main);
            if (result != null)
            {
                Settle(result.Spans);
            }

            return result;
        }

        /// <summary>Trần có thêm hình của mẫu ở chỗ con trỏ: giật cấp chia khoảng đang chỉ, khe rèm vào đầu trần gần con trỏ, khe LED ngay con trỏ. Chỗ đó đã có khe, hết chỗ → null.</summary>
        public static SectionCeiling? With(SectionCeiling on, SectionCeiling template, string shape, double thickness, double x) => With(on, template, shape, thickness, x, out _);

        internal static SectionCeiling? With(SectionCeiling on, SectionCeiling template, string shape, double thickness, double x, out int main)
        {
            if (on is null)
            {
                throw new ArgumentNullException(nameof(on));
            }

            if (template is null)
            {
                throw new ArgumentNullException(nameof(template));
            }

            SectionCeiling result = Copy(on);
            int? at = shape == SectionCeilingKinds.Step ? AddStep(result, template, thickness, x)
                : shape == SectionCeilingKinds.Curtain ? AddCurtain(result, template, x)
                : shape == SectionCeilingKinds.Led ? AddLed(result, template, thickness, x) : null;
            main = at ?? 0;
            return at is null ? null : result;
        }

        /// <summary>Trần bỏ hết hình này, chỗ đó hạ xuống bằng khoảng bên cạnh; <see cref="SectionCeilingKinds.Flat"/> → phẳng hoàn toàn, giữ cao của chỗ thấp nhất.</summary>
        public static SectionCeiling Without(SectionCeiling ceiling, string shape)
        {
            SectionCeiling result = Copy(ceiling ?? throw new ArgumentNullException(nameof(ceiling)));
            List<SectionCeilingSpan> spans = result.Spans;
            if (shape == SectionCeilingKinds.Flat)
            {
                result.Spans = new List<SectionCeilingSpan> { new SectionCeilingSpan(spans.Sum(s => s.Width), spans.Min(s => s.Raise)) };
                return result;
            }

            for (int guard = 0; guard < 100; guard++)
            {
                int i = Enumerable.Range(0, spans.Count).Where(k => ShapeAt(spans, k, result.Zoom) == shape).OrderByDescending(k => spans[k].Raise).DefaultIfEmpty(-1).First();
                if (i < 0)
                {
                    break;
                }

                double level = spans[i].Raise;
                spans[i].Raise = new[] { i > 0 ? spans[i - 1].Raise : level, i + 1 < spans.Count ? spans[i + 1].Raise : level }.Where(r => r < level - Tol).Max();
                Merge(spans);
            }

            return result;
        }

        /// <summary>
        /// Gõ số trên bảng nhỏ. Rộng một khoảng: khoảng rộng nhất nhường chỗ, đầu trần đứng yên; 0 = bỏ khoảng đó. Cao chỗ đổi cao: bên cao dời, bên thấp đứng yên; 0 = hết giật cấp. Mẫu: hai rìa đổi cùng nhau.
        /// Không đổi được gì → false.
        /// </summary>
        public static bool Set(SectionCeiling ceiling, double thickness, string key, double value)
        {
            if (ceiling is null)
            {
                throw new ArgumentNullException(nameof(ceiling));
            }

            if (key is null || !(value >= 0))
            {
                return false;
            }

            List<SectionCeilingSpan> spans = ceiling.Spans;
            if (key == CoveKey)
            {
                List<SectionCeilingSpan> all = Coves(spans);
                return SetCoves(ceiling, thickness, value, all.Count > 0 ? all.Max(s => s.Lip) : CeilingRules.DefaultCoveLip * ceiling.Zoom, onlyExisting: all.Count > 0);
            }

            if (key == LipKey)
            {
                List<SectionCeilingSpan> all = Coves(spans);
                all.ForEach(s => s.Lip = value);
                Soften(spans, thickness, typed: true);
                return all.Count > 0;
            }

            if (IndexOf(key, SpanPrefix) is int span && span < spans.Count)
            {
                return SetSpan(ceiling, span, value);
            }

            if (IndexOf(key, StepPrefix) is int step && step + 1 < spans.Count)
            {
                return SetStep(ceiling, thickness, step, value);
            }

            return false;
        }

        /// <summary>Có chỗ đổi cao nào làm được máng hắt không (khe rèm thì không).</summary>
        public static bool CanCove(SectionCeiling? ceiling) => ceiling != null && Enumerable.Range(0, ceiling.Spans.Count - 1).Any(j => TakesCove(ceiling, j));

        public static bool HasCove(SectionCeiling? ceiling) => ceiling != null && Coves(ceiling.Spans).Count > 0;

        /// <summary>Bật (<paramref name="cove"/> &gt; 0) / tắt máng hắt ở mọi chỗ đổi cao, trừ khe rèm. Mép nhìn thấy đứng yên, tấm đứng lùi vào sau.</summary>
        /// <param name="onlyExisting">Chỉ đổi cỡ các máng đang có.</param>
        public static bool SetCoves(SectionCeiling ceiling, double thickness, double cove, double lip, bool onlyExisting = false)
        {
            if (ceiling is null)
            {
                throw new ArgumentNullException(nameof(ceiling));
            }

            List<SectionCeilingSpan> spans = ceiling.Spans;
            bool any = false;
            for (int j = 0; j + 1 < spans.Count; j++)
            {
                if (cove > 0 ? spans[j].Cove > 0 || (!onlyExisting && TakesCove(ceiling, j)) : spans[j].Cove > 0)
                {
                    (spans[j].Cove, spans[j].Lip, any) = (Math.Max(0, cove), cove > 0 ? lip : 0, true);
                }
            }

            Soften(spans, thickness);
            return any;
        }

        /// <summary>Lật trái phải ra hình khác (khe rèm một đầu, rìa hai bên không bằng nhau).</summary>
        public static bool CanMirror(SectionCeiling? ceiling)
        {
            if (ceiling is null || IsTemplate(ceiling))
            {
                return false;
            }

            SectionCeiling turned = Copy(ceiling);
            Mirror(turned);
            bool Near(double a, double b) => Math.Abs(a - b) <= 2 * Tol;
            return ceiling.Spans.Where((s, i) => !Near(s.Width, turned.Spans[i].Width) || !Near(s.Raise, turned.Spans[i].Raise) || !Near(s.Cove, turned.Spans[i].Cove) || !Near(s.Lip, turned.Spans[i].Lip)).Any();
        }

        /// <summary>Lật trái phải.</summary>
        public static void Mirror(SectionCeiling ceiling)
        {
            if (ceiling is null)
            {
                throw new ArgumentNullException(nameof(ceiling));
            }

            List<SectionCeilingSpan> old = ceiling.Spans;
            int n = old.Count;
            double width = old.Sum(s => s.Width);
            ceiling.Spans = Enumerable.Range(0, n).Select(i => new SectionCeilingSpan(old[n - 1 - i].Width, old[n - 1 - i].Raise, i + 1 < n ? old[n - 2 - i].Cove : 0, i + 1 < n ? old[n - 2 - i].Lip : 0)).ToList();
            ceiling.Over = ceiling.Over?.Select(o => new SectionCeilingOver(width - o.To, width - o.From, o.Level)).Reverse().ToList();
        }

        /// <summary>Có giật cấp để đổi giữa cao ↔ giữa thấp.</summary>
        public static bool CanTurn(SectionCeiling? ceiling) => ceiling != null && Turn(Copy(ceiling));

        /// <summary>Trần giật cấp đang có phần giữa thấp hơn rìa.</summary>
        public static bool IsMiddleLow(SectionCeiling? ceiling)
        {
            if (!CanTurn(ceiling))
            {
                return false;
            }

            double[] plain = ceiling!.Spans.Where((_, i) => !IsSlot(ceiling.Spans, i, ceiling.Zoom)).Select(s => s.Raise).ToArray();
            return plain[0] > plain.Min() + Tol;
        }

        /// <summary>Giữa cao ↔ giữa thấp: chỗ cao thành chỗ thấp; khe rèm, khe LED vẫn lõm lên như cũ.</summary>
        public static bool Turn(SectionCeiling ceiling)
        {
            if (ceiling is null)
            {
                throw new ArgumentNullException(nameof(ceiling));
            }

            List<SectionCeilingSpan> spans = ceiling.Spans;
            bool[] slots = Enumerable.Range(0, spans.Count).Select(i => IsSlot(spans, i, ceiling.Zoom)).ToArray();
            double[] old = spans.Select(s => s.Raise).ToArray();
            double[] plain = old.Where((_, i) => !slots[i]).ToArray();
            if (plain.Length == 0 || plain.Max() - plain.Min() <= Tol)
            {
                return false;
            }

            for (int i = 0; i < spans.Count; i++)
            {
                spans[i].Raise = slots[i] ? old[i] : plain.Max() + plain.Min() - old[i];
            }

            for (int i = 0; i < spans.Count; i++)
            {
                if (slots[i])
                {
                    int[] beside = new[] { i - 1, i + 1 }.Where(k => k >= 0 && k < spans.Count).ToArray();
                    spans[i].Raise = beside.Max(k => spans[k].Raise) + old[i] - beside.Max(k => old[k]);
                }
            }

            return true;
        }

        /// <summary>Hạ mọi cao độ cho chỗ thấp nhất về 0. Trả về phần đã hạ.</summary>
        internal static double Settle(List<SectionCeilingSpan> spans)
        {
            double low = spans.Min(s => s.Raise);
            spans.ForEach(s => s.Raise -= low);
            return low;
        }

        internal static SectionCeiling Copy(SectionCeiling ceiling) => new SectionCeiling
        {
            Spans = ceiling.Spans.Select(s => s.Clone()).ToList(),
            Over = ceiling.Over?.Select(o => new SectionCeilingOver(o.From, o.To, o.Level)).ToList(),
            Zoom = ceiling.Zoom,
            Off = ceiling.Off?.ToList(),
        };

        /// <summary>Khoảng thứ i thuộc hình nào; khoảng không cao hơn bên nào → phẳng.</summary>
        private static string ShapeAt(IReadOnlyList<SectionCeilingSpan> spans, int i, double zoom)
        {
            double level = spans[i].Raise, left = i > 0 ? spans[i - 1].Raise : level, right = i + 1 < spans.Count ? spans[i + 1].Raise : level;
            bool overLeft = level > left + Tol, overRight = level > right + Tol;
            if (!overLeft && !overRight)
            {
                return SectionCeilingKinds.Flat;
            }

            if (left > level + Tol || right > level + Tol || !(spans[i].Width > 0) || spans[i].Width > MaxSlot * zoom)
            {
                return SectionCeilingKinds.Step;
            }

            bool cove = (overLeft && spans[i - 1].Cove > 0) || (overRight && spans[i].Cove > 0);
            return !cove && (i == 0 || i == spans.Count - 1) ? SectionCeilingKinds.Curtain : SectionCeilingKinds.Led;
        }

        private static bool IsSlot(IReadOnlyList<SectionCeilingSpan> spans, int i, double zoom) =>
            ShapeAt(spans, i, zoom) is string shape && (shape == SectionCeilingKinds.Curtain || shape == SectionCeilingKinds.Led);

        /// <summary>Chỗ đổi cao thứ j có máng hắt được không: khe rèm thì không.</summary>
        private static bool TakesCove(SectionCeiling ceiling, int j)
        {
            List<SectionCeilingSpan> spans = ceiling.Spans;
            return ShapeAt(spans, spans[j + 1].Raise > spans[j].Raise ? j + 1 : j, ceiling.Zoom) != SectionCeilingKinds.Curtain;
        }

        private static List<SectionCeilingSpan> Coves(List<SectionCeilingSpan> spans) => spans.Take(spans.Count - 1).Where(s => s.Cove > 0).ToList();

        /// <summary>
        /// Chỗ lõm lên vừa thêm chui vừa dưới sàn, dầm phía trên: nông lại cho đủ chỗ tấm và khung xương. Sát quá, không còn là chỗ lõm → giữ đúng số người dùng đã chọn.
        /// </summary>
        /// <param name="was">Trần lúc chưa thêm: chỗ đã cao sẵn thì để yên; null = trần mới.</param>
        /// <param name="most">Mặt dưới tấm lên được tới đâu trong khúc [từ, tới] tính từ đầu trần.</param>
        internal static void KeepBelow(SectionCeiling ceiling, SectionCeiling? was, double thickness, Func<double, double, double> most)
        {
            List<SectionCeilingSpan> spans = ceiling.Spans;
            double edge = 0;
            for (int i = 0; i < spans.Count; i++)
            {
                double from = edge, to = edge += spans[i].Width, level = spans[i].Raise;
                List<double> lower = new[] { i - 1, i + 1 }.Where(k => k >= 0 && k < spans.Count).Select(k => spans[k].Raise).Where(r => r < level - Tol).ToList();
                if (lower.Count == 0 || (was != null && RaiseAt(was, (from + to) / 2) >= level - Tol))
                {
                    continue;
                }

                double low = lower.Max(), fits = low + (Math.Floor((most(from, to) - low) / 10) * 10);
                if (fits < level && fits >= low + (2 * thickness))
                {
                    spans[i].Raise = fits;
                    Soften(spans, thickness, i - 1, i);
                }
            }
        }

        private static double RaiseAt(SectionCeiling ceiling, double x)
        {
            double edge = 0;
            return (ceiling.Spans.FirstOrDefault(s => (edge += s.Width) >= x) ?? ceiling.Spans[ceiling.Spans.Count - 1]).Raise;
        }

        /// <summary>Gờ do tool đặt luôn chừa khe cho ánh sáng.</summary>
        /// <param name="first">Chỗ đổi cao đầu tiên cần xét.</param>
        /// <param name="last">Chỗ đổi cao cuối cùng cần xét.</param>
        /// <param name="typed">Cao gờ người dùng vừa gõ: vẽ được thì giữ đúng số, dù khe sáng hẹp.</param>
        private static void Soften(List<SectionCeilingSpan> spans, double thickness, int first = 0, int last = int.MaxValue, bool typed = false)
        {
            for (int j = Math.Max(0, first); j + 1 < spans.Count && j <= last; j++)
            {
                double room = Math.Abs(spans[j + 1].Raise - spans[j].Raise) - thickness, most = room - LightGap;
                spans[j].Lip = spans[j].Lip <= (typed ? room - Clear : most) ? spans[j].Lip : most >= 5 ? most : 0;
            }
        }

        /// <summary>Thêm giật cấp; trả về chỗ của rìa trái, không thêm được → null.</summary>
        private static int? AddStep(SectionCeiling ceiling, SectionCeiling template, double thickness, double x)
        {
            SectionCeilingSpan rim = template.Spans[0], middle = template.Spans.Count > 1 ? template.Spans[1] : rim;
            double rise = (middle.Raise - rim.Raise) * ceiling.Zoom;
            if (Math.Abs(rise) <= Tol || !(PlainAt(ceiling, x) is int k))
            {
                return null;
            }

            SectionCeilingSpan at = ceiling.Spans[k];
            double wide = rim.Width * ceiling.Zoom;
            double side = new[] { wide, 400 * ceiling.Zoom, 300 * ceiling.Zoom, 200 * ceiling.Zoom }.Where(w => w <= wide).FirstOrDefault(w => at.Width >= 3 * w);
            side = side > 0 ? side : Math.Min(wide, Math.Floor(at.Width / 30) * 10); // phòng hẹp: chia ba
            if (side < MinRest)
            {
                return null;
            }

            double cove = rim.Cove * ceiling.Zoom, lip = rim.Lip * ceiling.Zoom;
            Replace(ceiling, k, new SectionCeilingSpan(side, at.Raise, cove, lip), new SectionCeilingSpan(at.Width - (2 * side), at.Raise + rise, cove, lip), new SectionCeilingSpan(side, at.Raise, at.Cove, at.Lip));
            Soften(ceiling.Spans, thickness, k, k + 1);
            return k;
        }

        /// <summary>Thêm khe rèm vào đầu gần con trỏ; trả về chỗ của khe.</summary>
        private static int? AddCurtain(SectionCeiling ceiling, SectionCeiling template, double x)
        {
            bool left = x < WidthOf(ceiling) / 2;
            int k = left ? 0 : ceiling.Spans.Count - 1;
            if (IsSlot(ceiling.Spans, k, ceiling.Zoom))
            {
                return null; // đầu này đã có khe
            }

            SectionCeilingSpan at = ceiling.Spans[k], slot = template.Spans[0], rest = template.Spans[template.Spans.Count - 1];
            double wide = Math.Min(slot.Width * ceiling.Zoom, at.Width - MinRest), depth = (slot.Raise - rest.Raise) * ceiling.Zoom;
            if (wide < 30 || !(depth > Tol))
            {
                return null;
            }

            if (left)
            {
                Replace(ceiling, k, new SectionCeilingSpan(wide, at.Raise + depth), new SectionCeilingSpan(at.Width - wide, at.Raise, at.Cove, at.Lip));
            }
            else
            {
                Replace(ceiling, k++, new SectionCeilingSpan(at.Width - wide, at.Raise), new SectionCeilingSpan(wide, at.Raise + depth));
            }

            return k;
        }

        /// <summary>Thêm khe LED ngay con trỏ; trả về chỗ của khe.</summary>
        private static int? AddLed(SectionCeiling ceiling, SectionCeiling template, double thickness, double x)
        {
            SectionCeilingSpan side = template.Spans[0], slot = template.Spans.Count > 1 ? template.Spans[1] : side;
            double wide = slot.Width * ceiling.Zoom, rise = (slot.Raise - side.Raise) * ceiling.Zoom;
            if (!(wide > 0) || !(rise > Tol) || !(PlainAt(ceiling, x) is int k))
            {
                return null;
            }

            SectionCeilingSpan at = ceiling.Spans[k];
            double start = ceiling.Spans.Take(k).Sum(s => s.Width), least = MinRest * ceiling.Zoom, from = x - start - (wide / 2);
            from = from < least ? (k == 0 ? 0 : least) : from; // sát tường: một bên hắt, bên kia là mặt tường
            from = from + wide > at.Width - least ? (k == ceiling.Spans.Count - 1 ? at.Width - wide : at.Width - least - wide) : from;
            double rest = at.Width - from - wide;
            if (from < -Tol || rest < -Tol || (from < least && rest < least))
            {
                return null;
            }

            double cove = side.Cove * ceiling.Zoom, lip = side.Lip * ceiling.Zoom;
            var parts = new List<SectionCeilingSpan>();
            if (from > Tol)
            {
                parts.Add(new SectionCeilingSpan(from, at.Raise, cove, lip));
            }

            parts.Add(rest > Tol ? new SectionCeilingSpan(wide, at.Raise + rise, cove, lip) : new SectionCeilingSpan(wide, at.Raise + rise));
            if (rest > Tol)
            {
                parts.Add(new SectionCeilingSpan(rest, at.Raise, at.Cove, at.Lip));
            }

            Replace(ceiling, k, parts.ToArray());
            Soften(ceiling.Spans, thickness, k, k + parts.Count - 2);
            return from > Tol ? k + 1 : k;
        }

        private static void Replace(SectionCeiling ceiling, int k, params SectionCeilingSpan[] with)
        {
            ceiling.Spans.RemoveAt(k);
            ceiling.Spans.InsertRange(k, with);
        }

        /// <summary>Khoảng đang chỉ, bỏ qua khe rèm / khe LED (lấy khoảng thường gần nhất).</summary>
        private static int? PlainAt(SectionCeiling ceiling, double x)
        {
            int? best = null;
            double edge = 0, nearest = double.MaxValue;
            for (int i = 0; i < ceiling.Spans.Count; i++)
            {
                double from = edge, to = edge += ceiling.Spans[i].Width, away = x < from ? from - x : x > to ? x - to : 0;
                if (away < nearest && !IsSlot(ceiling.Spans, i, ceiling.Zoom))
                {
                    (best, nearest) = (i, away);
                }
            }

            return best;
        }

        private static bool SetSpan(SectionCeiling ceiling, int i, double value)
        {
            List<SectionCeilingSpan> spans = ceiling.Spans;
            double was = spans[i].Width, by = value - was;
            if (Math.Abs(by) < 1e-6)
            {
                return false;
            }

            if (IsTemplate(ceiling))
            {
                if (!(was > 0) || !(value >= 1))
                {
                    return false;
                }

                foreach (SectionCeilingSpan twin in spans.Where(s => Math.Abs(s.Width - was) <= Tol).ToList())
                {
                    twin.Width = value;
                }

                return true;
            }

            int Widest(int from, int to) => from >= to ? -1 : Enumerable.Range(from, to - from).OrderByDescending(k => spans[k].Width).First();
            int left = Widest(0, i), right = Widest(i + 1, spans.Count);
            if (left < 0 && right < 0)
            {
                return false;
            }

            double wl = left < 0 ? 0 : spans[left].Width, wr = right < 0 ? 0 : spans[right].Width, least = MinRest * ceiling.Zoom;
            if (left >= 0 && right >= 0 && (was >= Math.Max(wl, wr) || Math.Abs(wl - wr) <= 2 * Tol))
            {
                by = Math.Min(by, 2 * Math.Max(0, Math.Min(wl, wr) - least)); // hai bên nhường đều: giữ tâm
                spans[left].Width -= by / 2;
                spans[right].Width -= by / 2;
            }
            else
            {
                by = Math.Min(by, Math.Max(0, Math.Max(wl, wr) - least));
                spans[wl > wr ? left : right].Width -= by;
            }

            spans[i].Width += by;
            Merge(spans);
            return Math.Abs(by) > 1e-6;
        }

        private static bool SetStep(SectionCeiling ceiling, double thickness, int j, double value)
        {
            List<SectionCeilingSpan> spans = ceiling.Spans;
            bool up = spans[j + 1].Raise > spans[j].Raise;
            double low = Math.Min(spans[j].Raise, spans[j + 1].Raise), by = value - Math.Abs(spans[j + 1].Raise - spans[j].Raise);
            if (Math.Abs(by) < 1e-6 || (IsTemplate(ceiling) && !(value >= 1)))
            {
                return false;
            }

            if (IsTemplate(ceiling))
            {
                spans.Where(s => s.Raise > low + Tol).ToList().ForEach(s => s.Raise += by); // giữa thấp: hai rìa cao cùng một số
            }
            else
            {
                for (int i = up ? j + 1 : j; i >= 0 && i < spans.Count && spans[i].Raise > low + Tol; i += up ? 1 : -1)
                {
                    spans[i].Raise += by; // cả vùng cao đi theo, kể cả cấp lồng bên trong
                }

                Merge(spans); // mẫu còn khoảng rộng 0 = phần còn lại của phòng: không gộp
            }

            Soften(spans, thickness);
            return true;
        }

        private static int? IndexOf(string key, string prefix) =>
            key.StartsWith(prefix, StringComparison.Ordinal) && int.TryParse(key.Substring(prefix.Length), NumberStyles.None, CultureInfo.InvariantCulture, out int index) ? index : (int?)null;
    }
}
