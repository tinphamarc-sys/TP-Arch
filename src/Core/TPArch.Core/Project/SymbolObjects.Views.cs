using System;
using System.Collections.Generic;
using TPArch.Core.Interop;

namespace TPArch.Core.Project
{
    /// <summary>Thuộc tính trên đường cắt / khung vùng trích (ADR-0011, I7b). Khung mặt cắt / trích đoạn dùng TEN_BAN_VE / TY_LE như mặt bằng.</summary>
    public static class ViewSymbolAttributeTags
    {
        /// <summary>Ký hiệu mặt cắt ở đầu đường cắt (hiện).</summary>
        public const string CutName = "TEN_MAT_CAT";

        /// <summary>Ký hiệu mặt cắt ở cuối đường cắt (hiện) — luôn giống đầu.</summary>
        public const string CutNameEnd = "TEN_MAT_CAT_2";

        /// <summary>Ký hiệu trích đoạn trong vòng tròn của khung vùng trích (hiện).</summary>
        public const string CalloutName = "TEN_TRICH_DOAN";
    }

    /// <summary>
    /// Đường cắt, khung mặt cắt, khung vùng trích, khung trích đoạn là block có tên + thuộc tính (ADR-0011, spec interop I7b). Thuần — test
    /// <c>ViewSymbolObjectsTests</c>.
    /// </summary>
    public static partial class SymbolObjects
    {
        public const string SectionCutPrefix = "TPA_DUONG_CAT_";
        public const string SectionPrefix = "TPA_MAT_CAT_";
        public const string CalloutPrefix = "TPA_VUNG_TD_";
        public const string DetailPrefix = "TPA_TRICH_DOAN_";

        /// <summary>Mã BIM của đường cắt — khác mã khung mặt cắt cùng <c>SectionId</c> (bộ so 3 chiều ghép theo mã).</summary>
        public static string CutBimId(string? sectionId) => (sectionId ?? string.Empty) + "/cut";

        /// <summary>Mã BIM của khung vùng trích — khác mã khung trích đoạn cùng <c>DetailId</c>.</summary>
        public static string CalloutBimId(string? detailId) => (detailId ?? string.Empty) + "/callout";

        /// <summary>Sửa ký hiệu ở một / hai đầu đường cắt → tên mặt cắt (khung mặt cắt đổi theo). Hai đầu ghi khác nhau / để trống → lỗi.</summary>
        public static SymbolSyncResult ApplyCutName(SectionCut cut, IReadOnlyList<FieldChange> fields)
        {
            if (cut is null)
            {
                throw new ArgumentNullException(nameof(cut));
            }

            var result = new SymbolSyncResult();
            FieldChange? start = Find(fields, ViewSymbolAttributeTags.CutName);
            FieldChange? end = Find(fields, ViewSymbolAttributeTags.CutNameEnd);
            if (start is null && end is null)
            {
                return result;
            }

            if (start != null && end != null && !string.Equals(start.After.Trim(), end.After.Trim(), StringComparison.Ordinal))
            {
                result.Errors.Add($"Hai đầu đường cắt ghi khác nhau (\"{start.After}\" / \"{end.After}\") — sửa cho giống nhau.");
                return result;
            }

            return Rename((start ?? end)!.After.Trim(), cut.Name, n => cut.Name = n, "Ký hiệu mặt cắt", result);
        }

        /// <summary>Sửa ký hiệu trong vòng tròn khung vùng trích → tên trích đoạn (khung trích đoạn đổi theo).</summary>
        public static SymbolSyncResult ApplyCalloutName(CalloutBoundary callout, IReadOnlyList<FieldChange> fields)
        {
            if (callout is null)
            {
                throw new ArgumentNullException(nameof(callout));
            }

            var result = new SymbolSyncResult();
            return Find(fields, ViewSymbolAttributeTags.CalloutName) is FieldChange name
                ? Rename(name.After.Trim(), callout.Name, n => callout.Name = n, "Ký hiệu trích đoạn", result)
                : result;
        }

        /// <summary>
        /// Sửa tên bản vẽ / tỷ lệ dưới khung mặt cắt / mặt đứng. Tên gõ đúng tên tự đặt ("MẶT CẮT A-A", "MẶT ĐỨNG MĐ1") → bỏ tên riêng. Tên
        /// mặt cắt (ký hiệu) đổi ở đường cắt. <paramref name="automatic"/>: tên tự đặt đang vẽ (mặt đứng theo trục bị cắt —
        /// <see cref="SectionRules.AutomaticTitle"/>); null = không tính trục.
        /// </summary>
        public static SymbolSyncResult ApplySectionTitle(SectionView view, IReadOnlyList<FieldChange> fields, string? automatic = null)
        {
            if (view is null)
            {
                throw new ArgumentNullException(nameof(view));
            }

            string current = view.Title ?? string.Empty;
            automatic = automatic ?? SectionRules.AutomaticTitle(view, null);
            SymbolSyncResult result = ApplyTitle(fields, current, automatic, view.Scale, out string title, out double scale);
            view.Title = title;
            view.Scale = scale;
            return result;
        }

        /// <summary>Sửa tên bản vẽ / tỷ lệ dưới khung trích đoạn (tỷ lệ = tỷ lệ trích đoạn — đổi thì nét chép phóng lại ở lần vẽ lại).</summary>
        public static SymbolSyncResult ApplyDetailTitle(DetailView view, IReadOnlyList<FieldChange> fields)
        {
            if (view is null)
            {
                throw new ArgumentNullException(nameof(view));
            }

            string current = view.Title ?? string.Empty;
            view.Title = string.Empty;
            string automatic = DetailRules.Title(view);
            view.Title = current;
            SymbolSyncResult result = ApplyTitle(fields, current, automatic, view.DetailScale, out string title, out double scale);
            view.Title = title;
            view.DetailScale = scale;
            return result;
        }

        private static SymbolSyncResult Rename(string typed, string? current, Action<string> set, string label, SymbolSyncResult result)
        {
            if (typed.Length == 0)
            {
                result.Errors.Add($"{label} không được để trống.");
                return result;
            }

            result.Changed = !string.Equals(current ?? string.Empty, typed, StringComparison.Ordinal);
            set(typed);
            return result;
        }
    }
}
