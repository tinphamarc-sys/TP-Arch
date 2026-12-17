using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using TPArch.Module.Settings.ViewModels;
using TPArch.UI.QuickPanel;

namespace TPArch.Module.Settings.Views
{
    /// <summary>
    /// Tab "Tiêu chuẩn". Logic ở <see cref="SettingsViewModel"/> (rule wpf-mvvm); code-behind chỉ lo phím của hai ô tên trong danh sách bộ (Enter / Esc xong → trả phím
    /// về bản vẽ, quy tắc 20 / 27) và bấm ra ngoài ô đổi tên = hủy.
    /// </summary>
    public partial class SettingsView : UserControl
    {
        public SettingsView(SettingsViewModel viewModel)
        {
            InitializeComponent();
            DataContext = viewModel;

            // Vẽ sẵn ảnh xem trước hatch ở luồng nền → bảng "Chọn mẫu hatch" mở ngay khi bấm.
            Loaded += (sender, args) => _ = TPArch.UI.Hatching.HatchPreviewCache.WarmUpAsync();
        }

        /// <summary>
        /// Ô nhập trong dòng menu chuột phải (Trong suốt, Tên, Mã, Mật độ, Góc — 17/12 lượt 4). Menu là cửa sổ con AutoCAD không kích hoạt → ô chữ không nhận phím:
        /// bấm vào ô thì đặt focus Win32 cho cửa sổ menu rồi focus ô (chỉ khi người dùng bấm vào ô — quy tắc 20 / 27).
        /// </summary>
        private void OnMenuFieldMouseDown(object sender, MouseButtonEventArgs e)
        {
            if (sender is TextBox box && PresentationSource.FromVisual(box) is HwndSource source)
            {
                SetFocus(source.Handle);
                if (!box.IsKeyboardFocusWithin)
                {
                    box.Focus();
                    box.SelectAll();
                    e.Handled = true;
                }
            }
        }

        /// <summary>Ô nhập trong menu: Enter = ghi + đóng menu, Esc = bỏ chữ đang gõ + đóng menu; xong trả phím về bản vẽ.</summary>
        private void OnMenuFieldKeyDown(object sender, KeyEventArgs e)
        {
            if (!(sender is TextBox box) || (e.Key != Key.Enter && e.Key != Key.Escape))
            {
                return;
            }

            e.Handled = true;
            BindingExpression? binding = box.GetBindingExpression(TextBox.TextProperty);
            if (e.Key == Key.Enter)
            {
                binding?.UpdateSource();
            }
            else
            {
                binding?.UpdateTarget();
            }

            for (DependencyObject? node = box; node != null; node = VisualTreeHelper.GetParent(node) ?? LogicalTreeHelper.GetParent(node))
            {
                if (node is ContextMenu menu)
                {
                    menu.IsOpen = false;
                    break;
                }
            }

            QuickPanelWindow.FocusDrawing();
        }

        [DllImport("user32.dll")]
        private static extern System.IntPtr SetFocus(System.IntPtr hWnd);

        /// <summary>Ô đổi tên ngay trên ô layer (chuột phải › Đổi tên…, layer mới): Enter = đổi, Esc = thôi; xong trả phím về bản vẽ.</summary>
        private void OnLayerRenameKeyDown(object sender, KeyEventArgs e)
        {
            if (!(sender is FrameworkElement box) || !(box.DataContext is LayerTileViewModel tile) || (e.Key != Key.Enter && e.Key != Key.Escape))
            {
                return;
            }

            e.Handled = true;
            if (e.Key == Key.Enter)
            {
                tile.CommitRename();
            }
            else
            {
                tile.CancelRename();
            }

            QuickPanelWindow.FocusDrawing();
        }

        /// <summary>Bấm ra ngoài ô đổi tên layer (chưa Enter) = thôi, như ô đổi tên bộ chuẩn.</summary>
        private void OnLayerRenameLostFocus(object sender, RoutedEventArgs e)
        {
            if (sender is FrameworkElement box && box.DataContext is LayerTileViewModel tile && tile.IsRenaming)
            {
                tile.CancelRename();
            }
        }

        /// <summary>Ô đổi tên một bộ: Enter = đổi, Esc = thôi.</summary>
        private void OnRenameKeyDown(object sender, KeyEventArgs e)
        {
            if (!(sender is FrameworkElement box) || !(box.DataContext is StandardsSetRow row) || (e.Key != Key.Enter && e.Key != Key.Escape))
            {
                return;
            }

            e.Handled = true;
            (e.Key == Key.Enter ? row.CommitRenameCommand : row.CancelRenameCommand).Execute(null);
            QuickPanelWindow.FocusDrawing();
        }

        /// <summary>Bấm ra ngoài ô đổi tên (chưa Enter) = thôi, như Esc.</summary>
        private void OnRenameLostFocus(object sender, RoutedEventArgs e)
        {
            if (sender is FrameworkElement box && box.DataContext is StandardsSetRow row && row.IsEditing)
            {
                row.CancelRenameCommand.Execute(null);
            }
        }

        /// <summary>Ô "Lưu thành bộ mới": Enter = lưu, Esc = xóa ô; xong trả phím về bản vẽ.</summary>
        private void OnNewNameKeyDown(object sender, KeyEventArgs e)
        {
            if (!(DataContext is SettingsViewModel vm) || (e.Key != Key.Enter && e.Key != Key.Escape))
            {
                return;
            }

            e.Handled = true;
            if (e.Key == Key.Enter)
            {
                if (!vm.Sets.SaveAsCommand.CanExecute(null))
                {
                    return;
                }

                vm.Sets.SaveAsCommand.Execute(null);
            }
            else
            {
                vm.Sets.NewName = string.Empty;
            }

            QuickPanelWindow.FocusDrawing();
        }
    }
}
