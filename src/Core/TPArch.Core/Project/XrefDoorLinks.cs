using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;
using TPArch.Core.Persistence;
using TPArch.Core.Walls;

namespace TPArch.Core.Project
{
    /// <summary>
    /// Nối mã HAI CHIỀU giữa cửa trong xref và cửa kéo ra ở file tổng (người dùng 14/12: "nâng cấp phần đặt cửa có thể lấy cửa từ bất cứ chỗ nào"; hỏi 1 câu → "File tổng, nối mã 2
    /// chiều" — spec walls/door-views.md "Kéo cửa từ mọi nơi"). Cửa kéo ra là cửa tự do của file tổng mang CÙNG mã kiểu (<see cref="DoorType.Id"/>) với cửa xref:
    /// <list type="bullet">
    /// <item>xref → file tổng: sửa cửa xref trên panel ở file tổng đã đổi kiểu của file tổng + cửa cùng kiểu (đường cũ 02/12); file xref sửa riêng rồi kéo lại → kiểu file tổng
    /// theo cửa xref (<see cref="Resolve"/>).</item>
    /// <item>file tổng → xref: kiểu đổi ở file tổng (panel, quét mẫu, BEDIT…) → ghi chờ Đồng bộ cho mọi xref có cửa cùng kiểu (<see cref="RecordTypeChanges"/>), ghi vào file xref
    /// khi bấm Cập nhật xref như mọi sửa cửa xref.</item>
    /// </list>
    /// Thuần — test <c>XrefDoorLinksTests</c>.
    /// </summary>
    public static class XrefDoorLinks
    {
        /// <summary>
        /// Kiểu của file tổng cho cửa xref <paramref name="opening"/> (đã áp sửa đang chờ; mã kiểu như trong xref) — thêm / sửa trong <paramref name="types"/>:
        /// <list type="bullet">
        /// <item>cửa Riêng (không kiểu) → null;</item>
        /// <item>file tổng đã có kiểu cùng mã kiểu → kiểu đó, thông số theo cửa xref nếu khác (<paramref name="changed"/>);</item>
        /// <item>file tổng có kiểu KHÁC cùng tên mã → kiểu đó (không trùng mã trong bảng kiểu; không nối được với xref);</item>
        /// <item>chưa có → chép kiểu từ cửa xref, giữ mã kiểu (<paramref name="changed"/>).</item>
        /// </list>
        /// </summary>
        public static DoorType? Resolve(WallOpening opening, List<DoorType> types, out bool changed)
        {
            changed = false;
            if (opening is null || types is null || string.IsNullOrEmpty(opening.TypeId))
            {
                return null;
            }

            if (DoorTypeRules.Find(types, opening.TypeId) is DoorType linked)
            {
                if (Differs(linked, opening))
                {
                    Pull(linked, opening);
                    changed = true;
                }

                return linked;
            }

            string code = (opening.Name ?? string.Empty).Trim();
            if (code.Length > 0 && types.FirstOrDefault(t => string.Equals(t.Code.Trim(), code, StringComparison.OrdinalIgnoreCase)) is DoorType sameCode)
            {
                return sameCode;
            }

            var copy = new DoorType
            {
                Id = opening.TypeId,
                Code = code.Length > 0 ? code : DoorTypeRules.NextCode(types, "D"),
            };
            Pull(copy, opening);
            types.Add(copy);
            changed = true;
            return copy;
        }

        /// <summary>Thông số kiểu (loại, ký hiệu, rộng, cao, bậu, mẫu 3 mặt) khác cửa <paramref name="opening"/>.</summary>
        public static bool Differs(DoorType type, WallOpening opening)
        {
            if (type is null || opening is null)
            {
                return false;
            }

            return !string.Equals(type.DoorTypeId, opening.DoorTypeId ?? string.Empty, StringComparison.Ordinal)
                || !string.Equals(type.Symbol, opening.Symbol ?? string.Empty, StringComparison.Ordinal)
                || (type.Width > 0 && Math.Abs(type.Width - opening.Width) > Tolerance.Length)
                || Math.Abs(type.Height - opening.Height) > Tolerance.Length
                || Math.Abs(type.SillHeight - opening.SillHeight) > Tolerance.Length
                || !string.Equals(JsonCodec.Serialize(type.Style), JsonCodec.Serialize(opening.Style ?? new OpeningStyle()), StringComparison.Ordinal);
        }

        /// <summary>
        /// Kiểu nào trong <paramref name="after"/> khác bản <paramref name="before"/> (cùng mã kiểu) → ghi chờ Đồng bộ (đủ thông số của kiểu) cho mọi xref có cửa kiểu đó
        /// (<paramref name="xrefs"/>: tên block xref, đường dẫn, các mã kiểu cửa trong xref). Kiểu mới / không xref nào dùng → bỏ qua. Trả số sửa chờ đã ghi.
        /// </summary>
        public static int RecordTypeChanges(
            XrefNormalizeSettings normalize, IEnumerable<(string Name, string Path, ICollection<string> TypeIds)> xrefs, IEnumerable<DoorType>? before, IEnumerable<DoorType>? after)
        {
            if (normalize is null)
            {
                throw new ArgumentNullException(nameof(normalize));
            }

            List<(string Name, string Path, ICollection<string> TypeIds)> list = (xrefs ?? Enumerable.Empty<(string, string, ICollection<string>)>()).ToList();
            List<DoorType> old = (before ?? Enumerable.Empty<DoorType>()).ToList();
            int recorded = 0;
            foreach (DoorType type in after ?? Enumerable.Empty<DoorType>())
            {
                if (type is null || type.Id.Length == 0 || !(DoorTypeRules.Find(old, type.Id) is DoorType previous)
                    || string.Equals(JsonCodec.Serialize(previous), JsonCodec.Serialize(type), StringComparison.Ordinal))
                {
                    continue;
                }

                XrefDoorEdit values = Values(type);
                foreach ((string name, string path, ICollection<string> typeIds) in list.Where(x => x.TypeIds != null && x.TypeIds.Contains(type.Id)))
                {
                    XrefNormalizeEntry entry = XrefNormalize.Ensure(normalize, name, path ?? string.Empty);
                    XrefDoorEdit? shared = entry.DoorEdits.FirstOrDefault(e => e.OpeningId.Length == 0 && e.TypeId == type.Id);
                    if (shared is null)
                    {
                        entry.DoorEdits.Add(shared = new XrefDoorEdit { TypeId = type.Id });
                    }

                    shared.Merge(values);
                    recorded++;
                }
            }

            return recorded;
        }

        /// <summary>Sửa Đồng bộ mang đủ thông số của <paramref name="type"/>.</summary>
        public static XrefDoorEdit Values(DoorType type) => new XrefDoorEdit
        {
            TypeId = (type ?? throw new ArgumentNullException(nameof(type))).Id,
            Code = type.Code,
            DoorTypeId = type.DoorTypeId,
            Symbol = type.Symbol,
            Height = type.Height,
            Sill = type.SillHeight,
            Style = type.Style?.Clone(),
            Width = type.Width > 0 ? type.Width : (double?)null,
        };

        private static void Pull(DoorType type, WallOpening opening)
        {
            type.DoorTypeId = opening.DoorTypeId ?? string.Empty;
            type.Symbol = opening.Symbol ?? string.Empty;
            if (type.Width > 0)
            {
                type.Width = opening.Width; // kiểu "rộng theo cửa" (0) giữ nguyên
            }

            type.Height = opening.Height;
            type.SillHeight = opening.SillHeight;
            type.Style = (opening.Style ?? new OpeningStyle()).Clone();
        }
    }
}
