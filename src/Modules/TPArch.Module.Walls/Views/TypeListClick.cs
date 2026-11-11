using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;

namespace TPArch.Module.Walls.Views
{
    /// <summary>
    /// Bấm MỘT LẦN vào dòng kiểu (cả dòng, kể cả mép) → lệnh của ViewModel với kiểu đó (vẽ tường / đặt cửa ngay — người dùng chốt 11/11). Nhấp đúp do
    /// <c>MouseBinding LeftDoubleClick</c> lo (sửa kiểu); bấm vào nút bên trong dòng / chọn bằng phím không chạy lệnh. Chỉ chuyển tiếp — logic ở ViewModel.
    /// </summary>
    internal static class TypeListClick
    {
        public static void Forward(object sender, MouseButtonEventArgs e, ICommand command)
        {
            if (e.ClickCount != 1 || !(sender is ListBox list) || !(e.OriginalSource is DependencyObject source)
                || !(ItemsControl.ContainerFromElement(list, source) is ListBoxItem item))
            {
                return;
            }

            for (DependencyObject? node = source; node != null && !ReferenceEquals(node, item); node = Parent(node))
            {
                if (node is ButtonBase)
                {
                    return; // nút trong dòng làm việc riêng của nó
                }
            }

            if (command.CanExecute(item.DataContext))
            {
                command.Execute(item.DataContext);
            }
        }

        private static DependencyObject? Parent(DependencyObject node) =>
            node is Visual || node is System.Windows.Media.Media3D.Visual3D ? VisualTreeHelper.GetParent(node) : LogicalTreeHelper.GetParent(node);
    }
}
