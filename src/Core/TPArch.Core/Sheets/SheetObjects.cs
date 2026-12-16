using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using TPArch.Core.Interop;

namespace TPArch.Core.Sheets
{
    /// <summary>Thuộc tính HIỆN của khung tên (ADR-0011, I7) — chữ giá trị trong ô; nhãn ô ("SỐ HIỆU"…) là chữ cố định trong block.</summary>
    public static class SheetAttributeTags
    {
        public const string Number = "SO_HIEU";
        public const string Scale = "TY_LE";
        public const string Date = "NGAY";
        public const string Company = "THIET_KE";
        public const string Author = "NGUOI_VE";
        public const string Name = "TEN_BAN_VE";
        public const string Owner = "CHU_DAU_TU";
        public const string Address = "DIA_DIEM";
        public const string Project = "CONG_TRINH";
        public const string Lead = "CHU_TRI";
        public const string Checker = "KIEM_TRA";
        public const string Phase = "GIAI_DOAN";

        public static string Prompt(string tag)
        {
            switch (tag)
            {
                case Number: return "Số hiệu bản vẽ (tool tự đánh)";
                case Scale: return "Tỷ lệ (theo khổ giấy của tool)";
                case Date: return "Ngày";
                case Company: return "Đơn vị thiết kế";
                case Author: return "Thiết kế";
                case Lead: return "Chủ trì";
                case Checker: return "Kiểm tra";
                case Phase: return "Giai đoạn";
                case Name: return "Tên bản vẽ";
                case Owner: return "Chủ đầu tư";
                case Address: return "Địa điểm";
                case Project: return "Công trình";
                default: return tag;
            }
        }

        /// <summary>Thông tin dự án (chung mọi khung tên) — sửa ở tab Dự án.</summary>
        public static readonly IReadOnlyList<string> ProjectWide = new[] { Company, Author, Owner, Address, Project, Lead, Checker, Phase };
    }

    /// <summary>Khung bản vẽ là block có tên + thuộc tính (ADR-0011, I7). Thuần — test <c>SheetObjectsTests</c>.</summary>
    public static class SheetObjects
    {
        public const string BlockPrefix = "TPA_KHUNG_";

        /// <summary>
        /// Block khung DÙNG CHUNG theo khổ giấy + hướng, vẽ đúng CỠ GIẤY (mm) — bản chèn có Scale X = Y = Z = tỷ lệ (người dùng chốt 23/11: "khung tên có tỉ lệ theo quy chuẩn
        /// như kí hiệu", như ký hiệu hướng nhìn / bóng trục). Nét + nhãn ô trong block; giá trị là thuộc tính của từng khung. Trước 23/11: <c>TPA_KHUNG_A3N_25</c> (mỗi tỷ lệ một
        /// block cỡ thật, Scale 1) — vẽ lại (⟳) đổi sang block mới.
        /// </summary>
        public static string BlockName(SheetFrame sheet)
        {
            if (sheet is null)
            {
                throw new ArgumentNullException(nameof(sheet));
            }

            string paper = new string((sheet.Paper ?? string.Empty).ToUpperInvariant().Where(char.IsLetterOrDigit).ToArray());
            return BlockPrefix + (paper.Length > 0 ? paper : "A") + (sheet.Landscape ? "N" : "D");
        }

        /// <summary>Block khung cỡ giấy (bản chèn Scale = tỷ lệ) — false = block cỡ thật của bản vẽ trước 23/11 (tên có "_tỷ lệ").</summary>
        public static bool IsPaperBlock(string? name) =>
            name != null && ToolBlockNames.Canonical(name) is string canonical && canonical.StartsWith(BlockPrefix, StringComparison.OrdinalIgnoreCase)
            && canonical.IndexOf('_', BlockPrefix.Length) < 0;

        /// <summary>
        /// Tỷ lệ khung theo Scale X của bản chèn (người dùng sửa Scale trong Properties / lệnh SCALE = đổi tỷ lệ khung): block cỡ giấy → Scale X; block cỡ thật cũ → tỷ lệ cũ × Scale X.
        /// Làm tròn 2 chữ số.
        /// </summary>
        public static double ScaleFromInsert(string? blockName, double frameScale, double insertScaleX)
        {
            double x = Math.Abs(insertScaleX);
            double value = IsPaperBlock(blockName) ? x : (frameScale > 0 ? frameScale : 1) * x;
            return Math.Round(value, 2);
        }

        /// <summary>Giá trị thuộc tính = chữ giá trị các ô có <see cref="SheetText.Key"/> trong hình khung.</summary>
        public static Dictionary<string, string> Values(SheetDrawing drawing) =>
            (drawing?.Texts ?? new List<SheetText>()).Where(t => t.Key.Length > 0)
                .GroupBy(t => t.Key, StringComparer.OrdinalIgnoreCase)
                .ToDictionary(g => g.Key, g => g.First().Text, StringComparer.OrdinalIgnoreCase);

        /// <summary>
        /// Áp sửa thuộc tính khung tên: TEN_BAN_VE → tên, NGAY → ngày. SO_HIEU (tool tự đánh theo thứ tự), TY_LE (theo khổ giấy) và thông tin
        /// dự án (chung mọi khung, sửa ở tab Dự án) → ghi chú, không áp.
        /// </summary>
        public static SheetSyncResult Apply(SheetFrame sheet, IReadOnlyList<FieldChange> fields)
        {
            if (sheet is null)
            {
                throw new ArgumentNullException(nameof(sheet));
            }

            var result = new SheetSyncResult();
            foreach (FieldChange field in fields ?? Array.Empty<FieldChange>())
            {
                if (!field.Field.StartsWith(ChangeFields.AttributePrefix, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                string tag = field.Field.Substring(ChangeFields.AttributePrefix.Length).ToUpperInvariant();
                string value = field.After.Trim();
                switch (tag)
                {
                    case SheetAttributeTags.Name:
                        if (value.Length == 0)
                        {
                            result.Errors.Add("Tên bản vẽ không được để trống.");
                        }
                        else if (!string.Equals(sheet.Name, value, StringComparison.OrdinalIgnoreCase))
                        {
                            sheet.Name = value;
                            result.Changed = true;
                        }

                        break;
                    case SheetAttributeTags.Date:
                        result.Changed |= !string.Equals(sheet.Date, value, StringComparison.Ordinal);
                        sheet.Date = value;
                        break;
                    case SheetAttributeTags.Number:
                        result.Notes.Add($"Bỏ qua số hiệu \"{value}\" (tool tự đánh theo thứ tự — đổi thứ tự bằng tab Bộ bản vẽ).");
                        break;
                    case SheetAttributeTags.Scale:
                        result.Notes.Add("Bỏ qua tỷ lệ (theo khổ giấy của khung — đổi bằng tool).");
                        break;
                    default:
                        if (SheetAttributeTags.ProjectWide.Contains(tag))
                        {
                            result.ProjectEdits[tag] = value;
                            result.Notes.Add($"{SheetAttributeTags.Prompt(tag)} \"{value}\" là thông tin dự án (mọi khung tên) — sửa ở tab Dự án.");
                        }

                        break;
                }
            }

            if (!result.Ok)
            {
                result.Changed = false;
            }

            return result;
        }
    }

    public sealed class SheetSyncResult
    {
        public bool Changed { get; set; }

        public List<string> Errors { get; } = new List<string>();

        public List<string> Notes { get; } = new List<string>();

        /// <summary>Thông tin dự án đối tác sửa trên khung tên (tag → chữ mới) — để báo, không tự áp.</summary>
        public Dictionary<string, string> ProjectEdits { get; } = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        public bool Ok => Errors.Count == 0;
    }
}
