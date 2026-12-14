using System;
using System.Collections.Generic;
using System.Linq;

namespace TPArch.Core.Walls
{
    /// <summary>Nguồn một cửa trong bảng Mã cửa (spec docs/specs/walls/door-codes.md câu 2).</summary>
    public enum DoorSource
    {
        /// <summary>Cửa trên tường / cửa kéo ra nằm thẳng ở Model (hoặc không gian giấy).</summary>
        File,

        /// <summary>Cửa trong định nghĩa block (đếm theo số bản chèn).</summary>
        Block,

        /// <summary>Cửa trong một bản chèn xref.</summary>
        Xref,
    }

    /// <summary>Số cửa của một mã theo từng nguồn.</summary>
    public sealed class DoorCodeUsage
    {
        public int File { get; set; }

        public int Block { get; set; }

        public int Xref { get; set; }

        /// <summary>Có cửa trong file / định nghĩa block (kể cả block chưa chèn) — Dọn không được bỏ mã này.</summary>
        public bool Defined { get; set; }

        public int Total => File + Block + Xref;

        /// <summary>Cửa trong file + block (chuyển / xóa theo mã được).</summary>
        public int Own => File + Block;

        public bool InUse => Total > 0 || Defined;

        public void Add(DoorSource source, int count)
        {
            switch (source)
            {
                case DoorSource.File:
                    File += count;
                    Defined = true;
                    break;
                case DoorSource.Block:
                    Block += count;
                    Defined = true;
                    break;
                default:
                    Xref += count;
                    break;
            }
        }
    }

    /// <summary>Một cửa đếm được: cửa (thông số), nguồn, số lần (block: số bản chèn; 0 = định nghĩa chưa chèn).</summary>
    public sealed class DoorCount
    {
        public DoorCount(WallOpening opening, DoorSource source, int count = 1)
        {
            Opening = opening ?? throw new ArgumentNullException(nameof(opening));
            Source = source;
            Count = Math.Max(0, count);
        }

        public WallOpening Opening { get; }

        public DoorSource Source { get; }

        public int Count { get; }
    }

    /// <summary>Mã chỉ có trong xref (file tổng chưa có kiểu): chỉ xem.</summary>
    public sealed class XrefOnlyCode
    {
        public XrefOnlyCode(string code, WallOpening sample)
        {
            Code = code;
            Sample = sample;
        }

        public string Code { get; }

        /// <summary>Một cửa của mã (thông số để hiện).</summary>
        public WallOpening Sample { get; }

        public DoorCodeUsage Usage { get; } = new DoorCodeUsage();
    }

    /// <summary>Kết quả đếm: theo mã kiểu (<see cref="DoorType.Id"/>) + mã chỉ có trong xref.</summary>
    public sealed class DoorCodeTally
    {
        public Dictionary<string, DoorCodeUsage> ByType { get; } = new Dictionary<string, DoorCodeUsage>(StringComparer.Ordinal);

        public List<XrefOnlyCode> XrefOnly { get; } = new List<XrefOnlyCode>();

        public DoorCodeUsage Of(string typeId) => typeId != null && ByType.TryGetValue(typeId, out DoorCodeUsage? usage) ? usage : new DoorCodeUsage();
    }

    /// <summary>Việc làm với một cửa khi Lưu bảng Mã cửa.</summary>
    public enum DoorCodeAction
    {
        Keep,
        Retype,
        Delete,
    }

    /// <summary>
    /// Bảng Mã cửa (người dùng 14/12: "danh sánh quản lí các mã cửa đang được sử dụng … biết cửa nào đang sử dụng với số lượng bao nhiêu, có thể xóa, đổi tên … xóa được cửa đang
    /// không dùng") — đếm theo nguồn, dọn mã không dùng, chuyển / xóa cửa của mã bị xóa. Thuần — test <c>DoorCodeRulesTests</c>.
    /// </summary>
    public static class DoorCodeRules
    {
        /// <summary>Kiểu của cửa: theo mã kiểu, không có thì theo tên mã (không phân biệt hoa thường). null = không kiểu nào.</summary>
        public static DoorType? Match(IReadOnlyList<DoorType> types, WallOpening opening)
        {
            if (types is null || opening is null)
            {
                return null;
            }

            if (DoorTypeRules.Find(types, opening.TypeId) is DoorType linked)
            {
                return linked;
            }

            string code = (opening.Name ?? string.Empty).Trim();
            return code.Length == 0 ? null : types.FirstOrDefault(t => string.Equals(t.Code.Trim(), code, StringComparison.OrdinalIgnoreCase));
        }

        /// <summary>Đếm cửa theo mã, chia nguồn (câu 2). Cửa không khớp kiểu nào: từ xref → mã chỉ có trong xref; trong file (không mã) → bỏ qua.</summary>
        public static DoorCodeTally Tally(IReadOnlyList<DoorType> types, IEnumerable<DoorCount> doors)
        {
            var tally = new DoorCodeTally();
            foreach (DoorType type in types ?? Array.Empty<DoorType>())
            {
                tally.ByType[type.Id] = new DoorCodeUsage();
            }

            foreach (DoorCount door in doors ?? Enumerable.Empty<DoorCount>())
            {
                if (Match(types ?? Array.Empty<DoorType>(), door.Opening) is DoorType type)
                {
                    tally.ByType[type.Id].Add(door.Source, door.Count);
                    continue;
                }

                string code = (door.Opening.Name ?? string.Empty).Trim();
                if (door.Source != DoorSource.Xref || code.Length == 0)
                {
                    continue;
                }

                XrefOnlyCode? only = tally.XrefOnly.FirstOrDefault(x => string.Equals(x.Code, code, StringComparison.OrdinalIgnoreCase));
                if (only is null)
                {
                    tally.XrefOnly.Add(only = new XrefOnlyCode(code, door.Opening));
                }

                only.Usage.Add(DoorSource.Xref, door.Count);
            }

            tally.XrefOnly.Sort((a, b) => string.Compare(a.Code, b.Code, StringComparison.OrdinalIgnoreCase));
            return tally;
        }

        /// <summary>Mã Dọn được bỏ: không cửa nào (kể cả trong định nghĩa block chưa chèn, trong xref). Luôn chừa ít nhất một mã.</summary>
        public static List<string> Unused(IReadOnlyList<DoorType> types, Func<string, DoorCodeUsage> usage)
        {
            if (types is null || usage is null)
            {
                return new List<string>();
            }

            List<string> unused = types.Where(t => !usage(t.Id).InUse).Select(t => t.Id).ToList();
            if (unused.Count >= types.Count && unused.Count > 0)
            {
                unused.RemoveAt(0); // bảng cần ít nhất một kiểu
            }

            return unused;
        }

        /// <summary>
        /// Mã bị xóa → mã cuối cùng cửa của nó chuyển sang (chuyển sang mã bị xóa tiếp thì đi theo chuỗi; tới mã bị xóa "xóa cửa" / vòng lặp → xóa). Giá trị rỗng = xóa cửa.
        /// </summary>
        public static Dictionary<string, string> Resolve(IReadOnlyDictionary<string, string> removals)
        {
            var resolved = new Dictionary<string, string>(StringComparer.Ordinal);
            if (removals is null)
            {
                return resolved;
            }

            foreach (string id in removals.Keys)
            {
                var seen = new HashSet<string>(StringComparer.Ordinal) { id };
                string target = removals[id] ?? string.Empty;
                while (target.Length > 0 && removals.TryGetValue(target, out string? next))
                {
                    if (!seen.Add(target))
                    {
                        target = string.Empty; // vòng lặp: không còn mã đích
                        break;
                    }

                    target = next ?? string.Empty;
                }

                resolved[id] = target;
            }

            return resolved;
        }

        /// <summary>Việc với cửa <paramref name="opening"/> theo các mã bị xóa đã <see cref="Resolve"/>. Cửa Riêng (không mã kiểu) giữ nguyên.</summary>
        public static DoorCodeAction Decide(WallOpening opening, IReadOnlyDictionary<string, string> resolved, out string targetId)
        {
            targetId = string.Empty;
            if (opening is null || resolved is null || string.IsNullOrEmpty(opening.TypeId) || !resolved.TryGetValue(opening.TypeId, out string? target))
            {
                return DoorCodeAction.Keep;
            }

            targetId = target ?? string.Empty;
            return targetId.Length > 0 ? DoorCodeAction.Retype : DoorCodeAction.Delete;
        }
    }
}
