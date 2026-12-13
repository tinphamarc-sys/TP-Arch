using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Settings;
using TPArch.Core.Walls;

namespace TPArch.Core.Project
{
    /// <summary>
    /// Mini panel cửa DÙNG CHUNG (người dùng chốt 11/12: "2 minitab này từ giờ giống nhau, sửa hoặc nâng cấp thì tự đồng bộ"): cửa tool vẽ ngay trong file (module Tường) áp
    /// Loại / Rộng / Cao / Bậu / mã và Đồng bộ | Riêng bằng ĐÚNG luật của cửa xref ở file tổng (<see cref="XrefDoorEdits"/>) — chỉ khác chỗ ghi: Đồng bộ = sửa KIỂU cửa trong
    /// bản vẽ (mọi cửa cùng kiểu đổi theo), Riêng = cửa rời kiểu, chỉ cửa này. Thuần.
    /// </summary>
    public static class DoorPanelEdits
    {
        /// <summary>Trường phải đổi theo <paramref name="patch"/> so với cửa đang có (kiểu, rộng, cao, bậu, mã, lanh tô); null = không có gì đổi.</summary>
        public static XrefDoorEdit? Changes(WallOpening opening, DoorType? type, PartnerOpeningPatch patch, List<DoorType> types, ProjectSettings? settings) =>
            opening is null || patch is null || types is null ? null : XrefDoorEdits.Values(opening, type, patch, types, settings);

        /// <summary>Đồng bộ: ghi các đổi vào kiểu cửa (người gọi áp kiểu cho mọi cửa cùng kiểu, như bảng kiểu cửa).</summary>
        public static void ApplyTo(DoorType type, XrefDoorEdit values)
        {
            if (type is null || values is null)
            {
                throw new ArgumentNullException(type is null ? nameof(type) : nameof(values));
            }

            XrefDoorEdits.SetType(type, values);
        }

        /// <summary>Riêng: ghi các đổi vào một cửa (người gọi tính lại tâm khi đổi rộng — giữ khoảng tới nách gần).</summary>
        public static void ApplyTo(WallOpening opening, XrefDoorEdit values)
        {
            if (opening is null || values is null)
            {
                throw new ArgumentNullException(opening is null ? nameof(opening) : nameof(values));
            }

            values.ApplyTo(opening);
        }

        /// <summary>Chuyển sang Riêng: cửa rời kiểu, giữ nguyên số đang có (và mã của kiểu làm mã cửa). false = cửa đã riêng.</summary>
        public static bool Leave(WallOpening opening, IEnumerable<DoorType>? types)
        {
            if (opening is null || opening.TypeId.Length == 0)
            {
                return false;
            }

            if (opening.Name.Trim().Length == 0 && DoorTypeRules.Find(types?.ToList(), opening.TypeId) is DoorType type)
            {
                opening.Name = type.Code;
            }

            opening.TypeId = string.Empty;
            return true;
        }

        /// <summary>Về Đồng bộ: kiểu cùng mã với cửa riêng (người gọi áp kiểu bằng <see cref="DoorTypeRules.ApplyTo"/>); null = cửa đang theo kiểu / chưa có kiểu mã đó.</summary>
        public static DoorType? Rejoin(WallOpening opening, IEnumerable<DoorType>? types)
        {
            if (opening is null || opening.TypeId.Length > 0 || opening.Name.Trim().Length == 0)
            {
                return null;
            }

            return (types ?? Enumerable.Empty<DoorType>()).FirstOrDefault(t => t.Code.Trim().Length > 0 && string.Equals(t.Code.Trim(), opening.Name.Trim(), StringComparison.OrdinalIgnoreCase));
        }
    }
}
