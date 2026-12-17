using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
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
        /// Ô gõ ngay trên ô vật liệu (Tên / Mã / Mật độ / Góc) hoặc ô layer (Trong suốt) — mở từ menu chuột phải (17/12 lượt 6: ô nhập TRONG menu không nhận phím trong
        /// AutoCAD). Enter = ghi, Esc = thôi; xong trả phím về bản vẽ (quy tắc 20 / 27). Số sai → giữ số cũ + báo.
        /// </summary>
        private void OnTileFieldKeyDown(object sender, KeyEventArgs e)
        {
            if (!(sender is FrameworkElement box) || (e.Key != Key.Enter && e.Key != Key.Escape))
            {
                return;
            }

            e.Handled = true;
            if (e.Key == Key.Enter)
            {
                CommitTileField(box.DataContext);
            }
            else
            {
                CancelTileField(box.DataContext);
            }

            QuickPanelWindow.FocusDrawing();
        }

        /// <summary>Bấm ra ngoài ô gõ (chưa Enter) = ghi, như ô nhập cũ trong menu.</summary>
        private void OnTileFieldLostFocus(object sender, KeyboardFocusChangedEventArgs e)
        {
            if (sender is FrameworkElement box)
            {
                CommitTileField(box.DataContext);
            }
        }

        private static void CommitTileField(object? context)
        {
            bool ok = context switch
            {
                MaterialRowViewModel { IsEditing: true } material => material.CommitEdit(),
                LayerTileViewModel { IsEditingTransparency: true } tile => tile.CommitTransparency(),
                _ => true,
            };
            if (!ok)
            {
                TPArch.UI.Feedback.Toasts.Warning("Số không hợp lệ — giữ số cũ");
            }
        }

        private static void CancelTileField(object? context)
        {
            if (context is MaterialRowViewModel material)
            {
                material.CancelEdit();
            }
            else if (context is LayerTileViewModel tile)
            {
                tile.CancelTransparency();
            }
        }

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
