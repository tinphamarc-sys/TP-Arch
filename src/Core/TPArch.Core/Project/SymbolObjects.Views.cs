using System;
using System.Collections.Generic;
using System.Linq;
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

        /// <summary>
        /// Sửa ký hiệu ở đầu / cuối đường cắt. Gõ một đầu → đổi tên cả mặt cắt (đầu kia theo). Riêng: để trống một đầu = đầu đó không ghi chữ; thêm / bớt dấu phẩy trên (A – A') hoặc gõ hai đầu khác nhau =
        /// mỗi đầu một chữ. Khung mặt cắt đổi tên theo. Không có chữ nào là sai.
        /// </summary>
        public static SymbolSyncResult ApplyCutName(SectionCut cut, IReadOnlyList<FieldChange> fields)
        {
            if (cut is null)
            {
                throw new ArgumentNullException(nameof(cut));
            }

            var result = new SymbolSyncResult();
            string? start = Find(fields, ViewSymbolAttributeTags.CutName)?.After.Trim();
            string? end = Find(fields, ViewSymbolAttributeTags.CutNameEnd)?.After.Trim();
            if (start is null && end is null)
            {
                return result;
            }

            string oldStart = cut.StartText, oldEnd = cut.EndText;
            if (start is null || end is null)
            {
                string typed = (start ?? end)!, other = start is null ? oldStart : oldEnd;
                bool ownOther = ViewTexts.Own(cut.Texts, start is null ? ViewSymbolAttributeTags.CutName : ViewSymbolAttributeTags.CutNameEnd) != null;
                if (typed.Length > 0 && !IsPrimeOf(typed, other) && !IsPrimeOf(other, typed))
                {
                    other = !ownOther ? typed : PrimeSuffix(other, start is null ? oldEnd : oldStart) is string prime ? typed + prime : other; // A – A' → gõ B: B – B'; đầu kia trống / chữ khác hẳn → để yên
                }

                start ??= other;
                end ??= other;
            }

            string name = start.Length == 0 ? end : end.Length == 0 || !IsPrimeOf(start, end) ? start : end; // A' – A: tên vẫn là A
            if (name.Length > 0)
            {
                cut.Name = name;
            }

            Keep(cut.Texts, ViewSymbolAttributeTags.CutName, start, cut.Name);
            Keep(cut.Texts, ViewSymbolAttributeTags.CutNameEnd, end, cut.Name);
            result.Changed = !string.Equals(oldStart, start, StringComparison.Ordinal) || !string.Equals(oldEnd, end, StringComparison.Ordinal);
            return result;
        }

        /// <summary>Sửa ký hiệu trong vòng tròn khung vùng trích → tên trích đoạn (khung trích đoạn đổi theo). Để trống = không ghi chữ trên mặt bằng, tên trích đoạn giữ nguyên.</summary>
        public static SymbolSyncResult ApplyCalloutName(CalloutBoundary callout, IReadOnlyList<FieldChange> fields)
        {
            if (callout is null)
            {
                throw new ArgumentNullException(nameof(callout));
            }

            var result = new SymbolSyncResult();
            if (!(Find(fields, ViewSymbolAttributeTags.CalloutName) is FieldChange field))
            {
                return result;
            }

            string typed = field.After.Trim(), before = ViewTexts.Own(callout.Texts, ViewSymbolAttributeTags.CalloutName) ?? callout.Name ?? string.Empty;
            if (typed.Length > 0)
            {
                callout.Name = typed;
            }

            Keep(callout.Texts, ViewSymbolAttributeTags.CalloutName, typed, callout.Name);
            result.Changed = !string.Equals(before, typed, StringComparison.Ordinal);
            return result;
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
            var result = new SymbolSyncResult();
            SymbolSyncResult typed = ApplyTitle(Readable(fields, view.Texts, result), current, automatic, view.Scale, out string title, out double scale);
            view.Title = title;
            view.Scale = scale;
            result.Changed |= typed.Changed;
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
            var result = new SymbolSyncResult();
            SymbolSyncResult typed = ApplyTitle(Readable(fields, view.Texts, result), current, automatic, view.DetailScale, out string title, out double scale);
            view.Title = title;
            view.DetailScale = scale;
            result.Changed |= typed.Changed;
            return result;
        }

        /// <summary>
        /// Chữ dưới khung tool đọc được thì để lại cho bước áp; không đọc được (tên trống, tỷ lệ "NTS", "TL 1:50 (A3)") → giữ đúng chữ người dùng gõ, tên / tỷ lệ của hình như cũ.
        /// </summary>
        private static List<FieldChange> Readable(IReadOnlyList<FieldChange>? fields, Dictionary<string, string> own, SymbolSyncResult result)
        {
            var readable = new List<FieldChange>();
            foreach (FieldChange field in fields ?? Array.Empty<FieldChange>())
            {
                string? tag = field == Find(fields, SymbolAttributeTags.Title) ? SymbolAttributeTags.Title : field == Find(fields, SymbolAttributeTags.Scale) ? SymbolAttributeTags.Scale : null;
                if (tag is null)
                {
                    continue;
                }

                string typed = field.After.Trim();
                bool kept = tag == SymbolAttributeTags.Title ? typed.Length == 0 : !TryParseScale(typed, out _);
                result.Changed |= kept ? !string.Equals(ViewTexts.Own(own, tag), typed, StringComparison.Ordinal) : own.Remove(tag);
                if (kept)
                {
                    own[tag] = typed;
                    if (tag == SymbolAttributeTags.Scale && typed.Length > 0)
                    {
                        result.Notes.Add($"giữ chữ \"{typed}\" bạn gõ, cỡ hình như cũ");
                    }
                }
                else
                {
                    readable.Add(field);
                }
            }

            return readable;
        }

        /// <summary>Chữ khác chữ tool sẽ ghi → nhớ là chữ của người dùng; trùng → thôi nhớ.</summary>
        private static void Keep(Dictionary<string, string> own, string tag, string text, string? tool)
        {
            if (string.Equals(text, tool ?? string.Empty, StringComparison.Ordinal))
            {
                own.Remove(tag);
            }
            else
            {
                own[tag] = text;
            }
        }

        /// <summary><paramref name="text"/> = <paramref name="letter"/> + dấu phẩy trên (A' của A).</summary>
        private static bool IsPrimeOf(string text, string letter) => letter.Length > 0 && PrimeSuffix(text, letter) != null;

        private static string? PrimeSuffix(string text, string letter) =>
            letter.Length > 0 && text.Length > letter.Length && text.StartsWith(letter, StringComparison.Ordinal) && text.Substring(letter.Length).All(c => PrimeMarks.IndexOf(c) >= 0)
                ? text.Substring(letter.Length)
                : null;

        private const string PrimeMarks = "'’‘′`\"″";
    }
}
