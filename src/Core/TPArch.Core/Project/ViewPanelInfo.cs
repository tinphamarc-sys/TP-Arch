using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Figures;
using TPArch.Core.Geometry;
using TPArch.Core.Interop;

namespace TPArch.Core.Project
{
    /// <summary>Một cặp đang chọn: ký hiệu trên mặt bằng (đường cắt, vùng trích) và hình của nó. Một trong hai có thể không còn trên bản vẽ.</summary>
    public sealed class ViewPick
    {
        public SectionCut? Cut { get; set; }

        public CalloutBoundary? Callout { get; set; }

        /// <summary>Tư thế của ký hiệu trên bản vẽ.</summary>
        public BlockPose At { get; set; } = new BlockPose(Vector2.Zero);

        public SectionView? Section { get; set; }

        public DetailView? Detail { get; set; }

        /// <summary>Tên tool tự đặt cho hình (mặt đứng theo trục bị cắt); trống = không tính trục.</summary>
        public string Automatic { get; set; } = string.Empty;

        public bool IsDetail => Callout != null || Detail != null;

        public bool IsElevation => Section?.IsElevation ?? (Cut != null && SectionKinds.IsElevation(Cut.Kind));

        public bool HasSymbol => Cut != null || Callout != null;

        public bool HasFrame => Section != null || Detail != null;
    }

    /// <summary>Mặt bằng đã quét trong bảng nhỏ: hình này có dùng không.</summary>
    public sealed class ViewPlanChoice
    {
        public ViewPlanChoice(string id, string name, bool on)
        {
            Id = id;
            Name = name;
            On = on;
        }

        public string Id { get; }

        public string Name { get; }

        public bool On { get; }
    }

    /// <summary>
    /// Bảng nhỏ "Khung nhìn" hiện gì cho các hình đang chọn (spec docs/specs/project/view-panel.md). Bấm đường cắt hay bấm hình của nó đều ra một bảng. Thuần, test <c>ViewPanelInfoTests</c>.
    /// </summary>
    public sealed class ViewPanelInfo
    {
        /// <summary>Tỷ lệ bấm sẵn của mặt cắt, mặt đứng.</summary>
        public static IReadOnlyList<double> SectionScales { get; } = new double[] { 20, 25, 50, 100, 200 };

        /// <summary>Tỷ lệ bấm sẵn của trích đoạn.</summary>
        public static IReadOnlyList<double> DetailScales { get; } = new double[] { 5, 10, 20, 25, 50 };

        private ViewPanelInfo()
        {
        }

        public bool IsDetail { get; private set; }

        public bool IsElevation { get; private set; }

        /// <summary>Số hình đang chọn.</summary>
        public int Count { get; private set; }

        /// <summary>"Mặt cắt A-A", "Mặt đứng MĐ1", "Trích đoạn TĐ1", "3 mặt cắt".</summary>
        public string Heading { get; private set; } = string.Empty;

        /// <summary>Gọi ký hiệu trên mặt bằng là gì: "đường cắt", "đường nhìn", "vùng trích".</summary>
        public string SymbolName => IsDetail ? "vùng trích" : IsElevation ? "đường nhìn" : "đường cắt";

        /// <summary>Gọi hình là gì: "mặt cắt", "mặt đứng", "trích đoạn".</summary>
        public string FrameName => IsDetail ? "trích đoạn" : IsElevation ? "mặt đứng" : "mặt cắt";

        /// <summary>Hình có số, chữ gõ được; null khi chọn nhiều.</summary>
        public Figure? Figure { get; private set; }

        /// <summary>Ký hiệu trên mặt bằng còn trên bản vẽ (chọn nhiều: mọi hình đều còn).</summary>
        public bool HasSymbol { get; private set; }

        /// <summary>Hình còn trên bản vẽ.</summary>
        public bool HasFrame { get; private set; }

        /// <summary>Mẫu số tỷ lệ; null = các hình đang chọn khác nhau.</summary>
        public double? Scale { get; private set; }

        /// <summary>Hiện cấu kiện; null = khác nhau.</summary>
        public bool? Solids { get; private set; }

        public bool? Axes { get; private set; }

        public bool? Levels { get; private set; }

        public bool? Dims { get; private set; }

        /// <summary>Tên người dùng tự đặt; trống = tên tool tự đặt.</summary>
        public string Title { get; private set; } = string.Empty;

        /// <summary>Tên tool tự đặt, hiện mờ trong ô tên khi trống.</summary>
        public string Automatic { get; private set; } = string.Empty;

        /// <summary>Có chữ gõ riêng khác chữ của tool.</summary>
        public bool OwnTexts { get; private set; }

        public IReadOnlyList<ViewPlanChoice> Plans { get; private set; } = Array.Empty<ViewPlanChoice>();

        /// <param name="picks">Các cặp đang chọn, mỗi hình một lần.</param>
        /// <param name="defaultScale">Tỷ lệ trong Cài đặt.</param>
        /// <param name="plans">Mặt bằng đã quét của bản vẽ (mã, tên), theo thứ tự tầng.</param>
        /// <returns>null = không có gì, hoặc lẫn mặt cắt với trích đoạn: không mở bảng.</returns>
        public static ViewPanelInfo? Of(IReadOnlyList<ViewPick> picks, double defaultScale, IEnumerable<(string Id, string Name)>? plans = null)
        {
            if (picks is null || picks.Count == 0 || picks.Any(p => p.IsDetail != picks[0].IsDetail || (!p.HasSymbol && !p.HasFrame)))
            {
                return null;
            }

            ViewPick first = picks[0];
            List<ViewPick> drawn = picks.Where(p => p.HasFrame).ToList();
            var info = new ViewPanelInfo
            {
                IsDetail = first.IsDetail,
                IsElevation = picks.All(p => p.IsElevation),
                Count = picks.Count,
                HasSymbol = picks.All(p => p.HasSymbol),
                HasFrame = drawn.Count > 0,
                Scale = Same(drawn.Select(p => p.Detail?.DetailScale ?? SectionRules.ScaleOf(p.Section!, defaultScale))),
                Solids = Same(drawn.Select(p => p.Section?.ShowSolids ?? true)),
                Axes = Same(drawn.Select(p => !(p.Section?.HideAxes ?? p.Detail!.HideAxes))),
                Levels = Same(drawn.Select(p => !(p.Section?.HideLevels ?? false))),
                Dims = Same(drawn.Select(p => !(p.Section?.HideDims ?? p.Detail!.HideDims))),
                OwnTexts = picks.Any(p => new[] { p.Cut?.Texts, p.Callout?.Texts, p.Section?.Texts, p.Detail?.Texts }.Any(t => t?.Count > 0)),
            };
            info.Heading = picks.Count == 1 ? NameOf(first)
                : picks.Count + " " + NameOf(info.IsDetail, picks.Select(p => p.IsElevation).ToList());
            if (picks.Count > 1)
            {
                return info;
            }

            info.Figure = Picture(first);
            info.Title = (first.Section?.Title ?? first.Detail?.Title ?? string.Empty).Trim();
            info.Automatic = first.Automatic.Length > 0 ? first.Automatic
                : first.Section != null ? SectionRules.AutomaticTitle(first.Section, null)
                : first.Detail != null ? DetailRules.TitlePrefix + first.Detail.Name : string.Empty;
            info.Plans = first.Section is SectionView view && plans != null
                ? plans.Select(p => new ViewPlanChoice(p.Id, p.Name, view.PlanIds.Contains(p.Id))).ToList() : info.Plans;
            return info;
        }

        /// <summary>Gọi chung nhiều hình cùng họ: "mặt cắt", "mặt đứng", "mặt cắt, mặt đứng", "trích đoạn".</summary>
        /// <param name="elevations">Từng hình có phải mặt đứng không.</param>
        public static string NameOf(bool detail, IReadOnlyCollection<bool> elevations) =>
            detail ? "trích đoạn" : elevations.Count > 0 && elevations.All(e => e) ? "mặt đứng" : elevations.Any(e => e) ? "mặt cắt, mặt đứng" : "mặt cắt";

        private static string NameOf(ViewPick pick)
        {
            if (pick.IsDetail)
            {
                return "Trích đoạn " + (pick.Callout?.Name ?? pick.Detail?.Name);
            }

            (string start, string end) = Letters(pick);
            string name = start.Length > 0 ? start : end;
            return pick.IsElevation ? "Mặt đứng " + name : $"Mặt cắt {name}-{(end.Length > 0 ? end : name)}";
        }

        private static (string Start, string End) Letters(ViewPick pick) =>
            pick.Cut is SectionCut cut ? (cut.StartText, cut.EndText)
            : pick.Section is SectionView view ? (view.Name, view.NameEnd.Length > 0 ? view.NameEnd : view.Name) : (string.Empty, string.Empty);

        private static Figure Picture(ViewPick pick)
        {
            if (pick.IsDetail)
            {
                return pick.Callout is CalloutBoundary callout
                    ? ViewFigures.Callout(callout.Width * pick.At.ScaleX, callout.Height * pick.At.Y.Length, ViewTexts.Own(callout.Texts, ViewSymbolAttributeTags.CalloutName) ?? callout.Name)
                    : ViewFigures.Callout(pick.Detail!.Width, pick.Detail.Height, pick.Detail.Name);
            }

            (string start, string end) = Letters(pick);
            return pick.Cut is SectionCut cut
                ? ViewFigures.Cut(CutShape.Local(cut).Select(pick.At.Apply).ToList(), cut.LookLeft != pick.At.Mirrored, pick.IsElevation, start, end)
                : ViewFigures.Cut(pick.Section!.PathPoints, pick.Section.LookLeft, pick.IsElevation, start, end, resizable: false);
        }

        private static T? Same<T>(IEnumerable<T> values)
            where T : struct
        {
            T? same = null;
            foreach (T value in values)
            {
                if (same is T seen && !seen.Equals(value))
                {
                    return null;
                }

                same = value;
            }

            return same;
        }
    }
}
