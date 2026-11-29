using System;
using System.Collections.Generic;
using TPArch.Core.Walls;

namespace TPArch.Core.Abstractions
{
    /// <summary>
    /// Dim ảo kiểu Revit dùng chung (module Tường đăng ký — cùng nét đứt cam, bấm số / Tab mở ô gõ số đè lên số như khi sửa tường): module khác hiện một bộ dim cho đối tượng
    /// CỦA NÓ đang chọn (vd. nét trần trên mặt bằng — spec deploy-components "Sửa nét trần bằng dim ảo"). Gõ số + Enter → <c>commit(chỉ số dim, số)</c> (ngoài lệnh — nơi nhận
    /// tự gửi lệnh để ghi bản vẽ). Bộ dim của tường / cửa thay bộ này khi người dùng chọn tường / cửa.
    /// </summary>
    public interface ITempDimEditor
    {
        /// <summary>Hiện bộ dim (toạ độ WCS, <paramref name="textHeight"/> = cao chữ theo đơn vị bản vẽ) — thay bộ đang hiện.</summary>
        void Show(IReadOnlyList<TempDim> dims, double textHeight, Action<int, double> commit);

        /// <summary>Ẩn bộ dim của module khác (bộ dim tường / cửa thì giữ).</summary>
        void Clear();
    }
}
