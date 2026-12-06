using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using TPArch.Core.Geometry;
using TPArch.Core.Interop;

namespace TPArch.Core.Project
{
    /// <summary>Thuộc tính của ký hiệu cos và tên bản vẽ (ADR-0011, I7).</summary>
    public static class SymbolAttributeTags
    {
        /// <summary>Chữ cos (hiện) — trên ký hiệu cos.</summary>
        public const string Level = "COS";

        /// <summary>Tên tầng (ẩn) — trên ký hiệu cos.</summary>
        public const string LevelName = "TEN_TANG";

        /// <summary>Tên bản vẽ (hiện) — dưới khung mặt bằng.</summary>
        public const string Title = "TEN_BAN_VE";

        /// <summary>Tỷ lệ "TL 1:100" (hiện) — dưới tên bản vẽ.</summary>
        public const string Scale = "TY_LE";
    }

    /// <summary>
    /// Ký hiệu cos / tên bản vẽ là block có tên + thuộc tính (ADR-0011, spec interop I7): tên block, áp sửa thuộc tính. Thuần — test
    /// <c>SymbolObjectsTests</c>.
    /// </summary>
    public static partial class SymbolObjects
    {
        /// <summary>Block cos MẪU của tool. Khác hẳn <c>TPA_COS_&lt;tên&gt;</c> (ký hiệu cos tự vẽ trong thư viện cá nhân) — tool chỉ xóa / đổi tên
        /// block có tiền tố này.</summary>
        public const string LevelMarkPrefix = "TPA_KHCOS_";
        public const string PlanTitlePrefix = "TPA_TEN_BV_";

        public static string BlockName(string prefix, string id)
        {
            uint hash = 2166136261; // FNV-1a 32 bit
            foreach (char c in id ?? string.Empty)
            {
                hash ^= c;
                hash *= 16777619;
            }

            return prefix + hash.ToString("X8", CultureInfo.InvariantCulture);
        }

        /// <summary>
        /// Sửa chữ COS: cos đúng bằng một tầng → gắn với tầng đó (lệch 0); không → giữ tầng, lệch = cos gõ − cos tầng. Chữ không đọc được → lỗi.
        /// </summary>
        public static SymbolSyncResult ApplyLevelMark(LevelMark mark, IReadOnlyList<FieldChange> fields, ProjectModel project)
        {
            if (mark is null)
            {
                throw new ArgumentNullException(nameof(mark));
            }

            var result = new SymbolSyncResult();
            FieldChange? cos = Find(fields, SymbolAttributeTags.Level);
            if (Find(fields, SymbolAttributeTags.LevelName) != null)
            {
                result.Notes.Add("Bỏ qua tên tầng (theo khung công trình — sửa ở tab Trục & Cos).");
            }

            if (cos is null)
            {
                return result;
            }

            if (!AttributeValues.TryParseLevel(cos.After, out double elevation))
            {
                result.Errors.Add($"Cos \"{cos.After}\" không đọc được (vd. +3.600).");
                return result;
            }

            List<BuildingLevel> levels = project?.Levels ?? new List<BuildingLevel>();
            BuildingLevel? exact = levels.FirstOrDefault(l => Math.Abs(l.Elevation - elevation) <= Tolerance.Length);
            BuildingLevel? current = levels.FirstOrDefault(l => l.Id == mark.LevelId);
            if (exact != null)
            {
                result.Changed = mark.LevelId != exact.Id || Math.Abs(mark.Offset) > Tolerance.Length;
                mark.LevelId = exact.Id;
                mark.Offset = 0;
            }
            else if (current != null)
            {
                double offset = elevation - current.Elevation;
                result.Changed = Math.Abs(offset - mark.Offset) > Tolerance.Length;
                mark.Offset = offset;
                result.Notes.Add($"Cos {cos.After} không trùng tầng nào — ghi lệch {offset:0} mm so với {current.Name}.");
            }
            else
            {
                // Cos tự do / tầng đã xóa → giữ đúng số người sửa (cos tự do), không từ chối (ADR-0025).
                result.Changed = !string.IsNullOrEmpty(mark.LevelId) || Math.Abs(elevation - mark.Offset) > Tolerance.Length;
                mark.LevelId = string.Empty;
                mark.Offset = elevation;
            }

            return result;
        }

        /// <summary>
        /// Sửa tên bản vẽ / tỷ lệ dưới khung mặt bằng: tên khác tên tự đặt → giữ làm tên riêng (gõ lại đúng tên tự đặt → bỏ tên riêng); tỷ lệ
        /// "TL 1:50" / "1:50" / "50".
        /// </summary>
        public static SymbolSyncResult ApplyPlanTitle(PlanView view, IReadOnlyList<FieldChange> fields, ProjectModel project)
        {
            if (view is null)
            {
                throw new ArgumentNullException(nameof(view));
            }

            var auto = view.Clone();
            auto.Title = string.Empty;
            string automatic = ViewRules.PlanTitle(project ?? new ProjectModel(), auto);
            SymbolSyncResult result = ApplyTitle(fields, view.Title, automatic, view.Scale, out string title, out double scale);
            view.Title = title;
            view.Scale = scale;
            return result;
        }

        /// <summary>
        /// Chung cho tên bản vẽ / tỷ lệ dưới khung (mặt bằng, mặt cắt, trích đoạn): kiểm tra hết rồi trả tên riêng + tỷ lệ mới. Tên gõ đúng tên
        /// tự đặt <paramref name="automatic"/> → bỏ tên riêng.
        /// </summary>
        private static SymbolSyncResult ApplyTitle(IReadOnlyList<FieldChange>? fields, string? currentTitle, string automatic, double currentScale,
            out string title, out double scale)
        {
            var result = new SymbolSyncResult();
            title = currentTitle ?? string.Empty;
            scale = currentScale;
            double? typedScale = null;
            if (Find(fields, SymbolAttributeTags.Scale) is FieldChange scaleField)
            {
                if (TryParseScale(scaleField.After, out double s))
                {
                    typedScale = s;
                }
                else
                {
                    result.Errors.Add($"Tỷ lệ \"{scaleField.After}\" không đọc được (vd. TL 1:100).");
                }
            }

            FieldChange? titleField = Find(fields, SymbolAttributeTags.Title);
            if (titleField != null && titleField.After.Trim().Length == 0)
            {
                result.Errors.Add("Tên bản vẽ không được để trống.");
            }

            if (!result.Ok)
            {
                return result;
            }

            if (titleField != null)
            {
                string typed = titleField.After.Trim();
                string next = string.Equals(typed, automatic, StringComparison.OrdinalIgnoreCase) ? string.Empty : typed;
                result.Changed |= !string.Equals(title, next, StringComparison.Ordinal);
                title = next;
            }

            if (typedScale.HasValue)
            {
                result.Changed |= Math.Abs(scale - typedScale.Value) > 1e-9;
                scale = typedScale.Value;
            }

            return result;
        }

        /// <summary>"TL 1:50", "1:50", "1/50", "50" → 50.</summary>
        public static bool TryParseScale(string? text, out double scale)
        {
            scale = 0;
            string s = (text ?? string.Empty).Trim().ToUpperInvariant().Replace("TL", string.Empty).Replace(" ", string.Empty);
            int colon = s.LastIndexOfAny(new[] { ':', '/' });
            if (colon >= 0)
            {
                if (!double.TryParse(s.Substring(0, colon), NumberStyles.Float, CultureInfo.InvariantCulture, out double left) || Math.Abs(left - 1) > 1e-9)
                {
                    return false;
                }

                s = s.Substring(colon + 1);
            }

            return double.TryParse(s.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out scale) && scale > 0;
        }

        private static FieldChange? Find(IReadOnlyList<FieldChange>? fields, string tag) =>
            (fields ?? Array.Empty<FieldChange>()).FirstOrDefault(f => string.Equals(f.Field, ChangeFields.AttributePrefix + tag, StringComparison.OrdinalIgnoreCase));
    }

    public sealed class SymbolSyncResult
    {
        public bool Changed { get; set; }

        public List<string> Errors { get; } = new List<string>();

        public List<string> Notes { get; } = new List<string>();

        public bool Ok => Errors.Count == 0;
    }
}
