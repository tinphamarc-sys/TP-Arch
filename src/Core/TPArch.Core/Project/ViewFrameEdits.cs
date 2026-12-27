using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;
using TPArch.Core.Interop;

namespace TPArch.Core.Project
{
    /// <summary>Một lần sửa trên bảng nhỏ "Khung nhìn" (spec docs/specs/project/view-panel.md). null / false = không đụng tới.</summary>
    public sealed class ViewFramePatch
    {
        /// <summary>Chữ ở đầu đường cắt, hoặc ký hiệu trích đoạn. Trống = không ghi chữ.</summary>
        public string? Start { get; set; }

        /// <summary>Chữ ở cuối đường cắt.</summary>
        public string? End { get; set; }

        /// <summary>Dài đường cắt trên bản vẽ (mm): đầu cắt đứng yên, cuối cắt đi.</summary>
        public double? Length { get; set; }

        /// <summary>Rộng vùng trích trên bản vẽ (mm), tâm đứng yên.</summary>
        public double? Width { get; set; }

        public double? Height { get; set; }

        /// <summary>Đổi hướng nhìn sang phía kia.</summary>
        public bool Flip { get; set; }

        /// <summary>Mẫu số tỷ lệ của hình.</summary>
        public double? Scale { get; set; }

        public bool? Solids { get; set; }

        public bool? Axes { get; set; }

        public bool? Levels { get; set; }

        public bool? Dims { get; set; }

        /// <summary>Tên dưới hình; trống = tên tool tự đặt.</summary>
        public string? Title { get; set; }

        /// <summary>Mã mặt bằng đã quét (<see cref="PlanScan.Id"/>) bật / tắt cho hình này theo <see cref="PlanOn"/>.</summary>
        public string? Plan { get; set; }

        public bool PlanOn { get; set; }

        /// <summary>Bỏ mọi chữ gõ riêng, chữ trở lại như tool ghi.</summary>
        public bool ToolTexts { get; set; }

        /// <summary>Bỏ mọi nét sửa tay trong hình, vẽ lại từ đầu.</summary>
        public bool Fresh { get; set; }

        /// <summary>Có gì cho đường cắt / vùng trích không.</summary>
        public bool TouchesSymbol => Start != null || End != null || Length != null || Width != null || Height != null || Flip || ToolTexts;

        /// <summary>Có gì cho riêng khung hình không.</summary>
        public bool TouchesFrame => Scale != null || Solids != null || Axes != null || Levels != null || Dims != null || Title != null || Plan != null || ToolTexts || Fresh;

        /// <summary>
        /// Phần lan được sang hình khác (nút "Áp cho N…") của các lần sửa vừa rồi, lần sau đè lần trước: tỷ lệ, bật tắt lớp. Chữ, kích thước, tên là của riêng từng hình. Không có → null.
        /// </summary>
        public static ViewFramePatch? Shared(IEnumerable<ViewFramePatch> patches)
        {
            var shared = new ViewFramePatch();
            foreach (ViewFramePatch patch in patches)
            {
                shared.Scale = patch.Scale ?? shared.Scale;
                shared.Solids = patch.Solids ?? shared.Solids;
                shared.Axes = patch.Axes ?? shared.Axes;
                shared.Levels = patch.Levels ?? shared.Levels;
                shared.Dims = patch.Dims ?? shared.Dims;
            }

            return shared.TouchesFrame ? shared : null;
        }
    }

    /// <summary>Áp <see cref="ViewFramePatch"/> vào dữ liệu đường cắt, vùng trích, khung hình. Thuần, test <c>ViewFrameEditTests</c>.</summary>
    public static class ViewFrameEdits
    {
        /// <param name="size">Ký hiệu đang phóng bao nhiêu dọc đường cắt: số gõ là mm trên bản vẽ, dữ liệu là mm trong khối.</param>
        /// <returns>Có đổi gì không.</returns>
        public static bool Apply(ViewFramePatch patch, SectionCut cut, double size = 1)
        {
            bool changed = false;
            if (patch.Start != null || patch.End != null)
            {
                changed |= SymbolObjects.ApplyCutName(cut, Typed((ViewSymbolAttributeTags.CutName, patch.Start), (ViewSymbolAttributeTags.CutNameEnd, patch.End))).Changed;
            }

            if (patch.Length is double length && cut.LocalPath.Count == 0 && length >= CutShape.MinLength && size > 0 && Math.Abs(cut.Length - (length / size)) > FrameSlide.Still)
            {
                cut.Length = length / size;
                changed = true;
            }

            if (patch.Flip)
            {
                cut.LookLeft = !cut.LookLeft;
                changed = true;
            }

            return (patch.ToolTexts && Clear(cut.Texts)) | changed;
        }

        /// <param name="size">Vùng trích đang phóng bao nhiêu.</param>
        public static bool Apply(ViewFramePatch patch, CalloutBoundary callout, double size = 1)
        {
            bool changed = patch.Start != null && SymbolObjects.ApplyCalloutName(callout, Typed((ViewSymbolAttributeTags.CalloutName, patch.Start))).Changed;
            bool Take(double? typed, double now, out double value)
            {
                value = typed is double v && v >= CutShape.MinLength && size > 0 ? v / size : now;
                return Math.Abs(value - now) > FrameSlide.Still;
            }

            if (Take(patch.Width, callout.Width, out double width))
            {
                callout.Width = width;
                changed = true;
            }

            if (Take(patch.Height, callout.Height, out double height))
            {
                callout.Height = height;
                changed = true;
            }

            return (patch.ToolTexts && Clear(callout.Texts)) | changed;
        }

        /// <param name="alone">Đường cắt không còn trên bản vẽ: chữ gõ ở hai đầu là tên của chính hình.</param>
        /// <param name="defaultScale">Tỷ lệ trong Cài đặt (gõ đúng tỷ lệ đó = theo Cài đặt).</param>
        /// <param name="automatic">Tên tự đặt đang vẽ (mặt đứng theo trục); null = không tính trục.</param>
        public static bool Apply(ViewFramePatch patch, SectionView view, bool alone, double defaultScale, string? automatic = null)
        {
            bool changed = false;
            if (alone && (patch.Start != null || patch.End != null))
            {
                var cut = new SectionCut { Name = view.Name, Kind = view.Kind };
                if (view.NameEnd.Length > 0)
                {
                    cut.Texts[ViewSymbolAttributeTags.CutNameEnd] = view.NameEnd;
                }

                if (Apply(new ViewFramePatch { Start = patch.Start, End = patch.End }, cut))
                {
                    view.TakeName(cut);
                    changed = true;
                }
            }

            if (patch.Scale is double scale && scale > 0)
            {
                double own = SectionRules.OwnScale(scale, defaultScale);
                changed |= view.Texts.Remove(SymbolAttributeTags.Scale) | Math.Abs(view.Scale - own) > 1e-9;
                view.Scale = own;
            }

            if (patch.Solids is bool solids)
            {
                changed |= view.ShowSolids != solids;
                view.ShowSolids = solids;
            }

            changed |= Hide(patch.Axes, view.HideAxes, v => view.HideAxes = v) | Hide(patch.Levels, view.HideLevels, v => view.HideLevels = v) | Hide(patch.Dims, view.HideDims, v => view.HideDims = v);
            if (patch.Title != null)
            {
                changed |= Retitle(patch.Title, automatic ?? SectionRules.AutomaticTitle(view, null), view.Title, view.Texts, v => view.Title = v);
            }

            if (patch.Plan is string plan && view.PlanIds.Contains(plan) != patch.PlanOn)
            {
                if (patch.PlanOn)
                {
                    view.PlanIds.Add(plan);
                }
                else
                {
                    view.PlanIds.Remove(plan);
                }

                changed = true;
            }

            return patch.Fresh | (patch.ToolTexts && Clear(view.Texts)) | changed;
        }

        /// <param name="alone">Vùng trích không còn trên bản vẽ: ký hiệu, kích thước gõ là của chính hình.</param>
        public static bool Apply(ViewFramePatch patch, DetailView view, bool alone)
        {
            bool changed = false;
            if (alone)
            {
                var callout = new CalloutBoundary { Name = view.Name, Width = view.Width, Height = view.Height };
                if (Apply(new ViewFramePatch { Start = string.IsNullOrWhiteSpace(patch.Start) ? null : patch.Start, Width = patch.Width, Height = patch.Height }, callout))
                {
                    (view.Name, view.Width, view.Height) = (callout.Name, callout.Width, callout.Height);
                    changed = true;
                }
            }

            if (patch.Scale is double scale && scale > 0)
            {
                changed |= view.Texts.Remove(SymbolAttributeTags.Scale) | Math.Abs(view.DetailScale - scale) > 1e-9;
                view.DetailScale = scale;
            }

            changed |= Hide(patch.Axes, view.HideAxes, v => view.HideAxes = v) | Hide(patch.Dims, view.HideDims, v => view.HideDims = v);
            if (patch.Title != null)
            {
                changed |= Retitle(patch.Title, DetailRules.TitlePrefix + view.Name, view.Title, view.Texts, v => view.Title = v);
            }

            return patch.Fresh | (patch.ToolTexts && Clear(view.Texts)) | changed;
        }

        private static List<FieldChange> Typed(params (string Tag, string? Text)[] fields) =>
            fields.Where(f => f.Text != null).Select(f => new FieldChange { Field = ChangeFields.AttributePrefix + f.Tag, After = f.Text! }).ToList();

        private static bool Hide(bool? show, bool hidden, Action<bool> set)
        {
            if (!(show is bool on) || hidden == !on)
            {
                return false;
            }

            set(!on);
            return true;
        }

        /// <summary>Tên trống, hoặc đúng tên tool tự đặt → hình lại mang tên tự đặt.</summary>
        private static bool Retitle(string typed, string automatic, string? current, Dictionary<string, string> own, Action<string> set)
        {
            string title = typed.Trim();
            if (string.Equals(title, automatic, StringComparison.OrdinalIgnoreCase))
            {
                title = string.Empty;
            }

            bool changed = own.Remove(SymbolAttributeTags.Title) | !string.Equals(title, (current ?? string.Empty).Trim(), StringComparison.Ordinal);
            set(title);
            return changed;
        }

        private static bool Clear(Dictionary<string, string> texts)
        {
            bool any = texts.Count > 0;
            texts.Clear();
            return any;
        }
    }
}
