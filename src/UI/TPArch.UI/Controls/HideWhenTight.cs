using System.Windows;
using System.Windows.Controls;

namespace TPArch.UI.Controls
{
    /// <summary>
    /// Chỗ còn lại hẹp hơn <see cref="Need"/> thì ẩn hẳn nội dung, thay vì cắt còn "..". Dùng cho chip ngữ cảnh cạnh tên tab (đủ chữ đã có ở bảng nhỏ). Chỉ xét chỗ còn lại, không xét chữ dài bao
    /// nhiêu: nội dung đang bị ép hẹp không tự báo khi chữ đổi.
    /// </summary>
    public sealed class HideWhenTight : Decorator
    {
        private bool _hidden;

        public double Need { get; set; } = 84;

        protected override Size MeasureOverride(Size constraint)
        {
            _hidden = constraint.Width < Need;
            return _hidden ? default : base.MeasureOverride(constraint);
        }

        protected override Size ArrangeOverride(Size arrangeSize)
        {
            Child?.Arrange(_hidden ? new Rect(0, 0, 0, 0) : new Rect(arrangeSize));
            return arrangeSize;
        }
    }
}
