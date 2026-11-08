using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Threading;

namespace TPArch.UI.Behaviors
{
    /// <summary>
    /// Bấm MỘT LẦN vào ô của DataGrid là vào chế độ nhập ngay (mặc định WPF phải bấm 2 lần / bấm đúp),
    /// chữ cũ được bôi đen để gõ đè. Bật sẵn cho mọi bảng dùng style Tpa.DataGrid.
    /// Ô có nút (Hatch, Màu...) và cột chỉ đọc không bị ảnh hưởng.
    /// </summary>
    public static class DataGridBehaviors
    {
        public static readonly DependencyProperty SingleClickEditProperty = DependencyProperty.RegisterAttached(
            "SingleClickEdit",
            typeof(bool),
            typeof(DataGridBehaviors),
            new PropertyMetadata(false, OnSingleClickEditChanged));

        public static bool GetSingleClickEdit(DependencyObject element) => (bool)element.GetValue(SingleClickEditProperty);

        public static void SetSingleClickEdit(DependencyObject element, bool value) => element.SetValue(SingleClickEditProperty, value);

        private static void OnSingleClickEditChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            if (!(d is DataGrid grid))
            {
                return;
            }

            grid.PreviewMouseLeftButtonDown -= OnPreviewMouseLeftButtonDown;
            grid.PreparingCellForEdit -= OnPreparingCellForEdit;
            if ((bool)e.NewValue)
            {
                grid.PreviewMouseLeftButtonDown += OnPreviewMouseLeftButtonDown;
                grid.PreparingCellForEdit += OnPreparingCellForEdit;
            }
        }

        /// <summary>
        /// Ô nhập khi đang sửa (DataGridTextColumn tự tạo TextBox với style riêng → không nhận style Tpa) mặc định NỀN TRẮNG của Windows — lạc tông (AGENTS 15).
        /// Gán màu theme cho mọi ô nhập của bảng Tpa.DataGrid, một chỗ cho mọi bảng.
        /// </summary>
        private static void OnPreparingCellForEdit(object sender, DataGridPreparingCellForEditEventArgs e)
        {
            if (e.EditingElement is TextBox box)
            {
                box.SetResourceReference(Control.BackgroundProperty, "Tpa.Background");
                box.SetResourceReference(Control.ForegroundProperty, "Tpa.Text");
                box.SetResourceReference(TextBoxBase.CaretBrushProperty, "Tpa.Accent");
                box.SetResourceReference(TextBoxBase.SelectionBrushProperty, "Tpa.Accent");
            }
        }

        private static void OnPreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            var grid = (DataGrid)sender;
            var source = e.OriginalSource as DependencyObject;
            DataGridCell? cell = VisualTree.FindAncestor<DataGridCell>(source);
            if (cell is null || cell.IsEditing || cell.IsReadOnly || grid.IsReadOnly)
            {
                return;
            }

            // Bấm vào nút trong ô (chọn hatch, chọn màu) → để nút tự xử lý.
            if (VisualTree.FindAncestor<ButtonBase>(source, cell) != null)
            {
                return;
            }

            if (!cell.IsFocused)
            {
                cell.Focus();
            }

            DataGridRow? row = VisualTree.FindAncestor<DataGridRow>(cell);
            if (row != null && !row.IsSelected)
            {
                row.IsSelected = true;
            }

            grid.CurrentCell = new DataGridCellInfo(cell);
            if (!grid.BeginEdit(e))
            {
                return;
            }

            // Ô nhập được tạo sau BeginEdit → đặt con trỏ + bôi đen chữ cũ ở lượt xử lý kế tiếp.
            cell.Dispatcher.BeginInvoke(DispatcherPriority.Input, new Action(() =>
            {
                TextBox? box = VisualTree.FindDescendant<TextBox>(cell);
                if (box != null)
                {
                    box.Focus();
                    box.SelectAll();
                    return;
                }

                ComboBox? combo = VisualTree.FindDescendant<ComboBox>(cell);
                if (combo != null)
                {
                    combo.Focus();
                    combo.IsDropDownOpen = true;
                }
            }));

            e.Handled = true;
        }
    }
}
