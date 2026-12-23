using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace TPArch.UI.QuickPanel
{
    /// <summary>
    /// Nút "Áp cho N … khác" dùng chung cho mọi mini panel: tự ẩn khi không có gì để áp. DataContext = <see cref="SpreadOffer"/>:
    /// <code>&lt;qp:SpreadButton DataContext="{Binding Spread}" /&gt;</code>
    /// Đặt cuối lớp ngoài, ngay trước "▸ Nâng cao". Không lấy focus của AutoCAD.
    /// </summary>
    public sealed class SpreadButton : Button
    {
        public SpreadButton()
        {
            SetResourceReference(StyleProperty, "Tpa.Button");
            Focusable = false;
            Margin = new Thickness(0, 6, 0, 0);
            HorizontalAlignment = HorizontalAlignment.Stretch;
            SetBinding(ContentProperty, nameof(SpreadOffer.Label));
            SetBinding(CommandProperty, nameof(SpreadOffer.Command));
            SetBinding(ToolTipProperty, nameof(SpreadOffer.Tip));
            SetBinding(VisibilityProperty, new System.Windows.Data.Binding(nameof(SpreadOffer.HasOffer)) { Converter = new BooleanToVisibilityConverter() });
        }

        protected override void OnMouseEnter(MouseEventArgs e)
        {
            base.OnMouseEnter(e);
            (DataContext as SpreadOffer)?.RaiseHover(true);
        }

        protected override void OnMouseLeave(MouseEventArgs e)
        {
            base.OnMouseLeave(e);
            (DataContext as SpreadOffer)?.RaiseHover(false);
        }
    }
}
