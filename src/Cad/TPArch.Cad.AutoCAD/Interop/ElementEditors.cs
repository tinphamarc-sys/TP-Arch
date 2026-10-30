using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Bim3d;

namespace TPArch.Cad.AutoCAD.Interop
{
    /// <summary>
    /// Bộ sửa đối tượng cho cửa sổ 3D (chặng M4, ADR-0014): module vẽ loại đối tượng đó chuyển MỘT thay đổi <see cref="BimEdit"/> (đổi kiểu, cao, tên
    /// phòng, hoàn thiện…) thành lệnh sửa nhanh SẴN CÓ của nó (cùng đường với mini panel) — trả về tên lệnh để gửi; null + <paramref name="message"/>
    /// = không hỗ trợ. Dời (MOVE) không qua đây: lệnh 3D dùng MOVE của AutoCAD, đồng bộ sau sửa bằng lệnh AutoCAD của từng module lo phần còn lại.
    /// </summary>
    public interface IElementEditor
    {
        /// <summary>Loại đối tượng (<see cref="BimKinds3d"/>) bộ này sửa.</summary>
        IReadOnlyCollection<string> Kinds { get; }

        /// <summary>Đặt việc sửa đang chờ của module (theo handle) và trả tên lệnh <c>TPA_*</c> để chạy; không gọi AutoCAD ở đây.</summary>
        string? Prepare(BimEdit edit, out string message);
    }

    /// <summary>Danh bạ bộ sửa theo loại (tĩnh, như <see cref="PartnerAppliers"/>) — module đăng ký ở <c>Initialize</c>.</summary>
    public static class ElementEditors
    {
        private static readonly List<IElementEditor> Registered = new List<IElementEditor>();

        public static void Register(IElementEditor editor)
        {
            if (editor is null)
            {
                throw new ArgumentNullException(nameof(editor));
            }

            lock (Registered)
            {
                Registered.RemoveAll(e => e.GetType() == editor.GetType());
                Registered.Add(editor);
            }
        }

        public static IElementEditor? Find(string? kind)
        {
            lock (Registered)
            {
                return Registered.FirstOrDefault(e => e.Kinds.Contains(kind ?? string.Empty, StringComparer.Ordinal));
            }
        }
    }
}
