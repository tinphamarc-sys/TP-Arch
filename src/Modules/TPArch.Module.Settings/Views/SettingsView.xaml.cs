using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using TPArch.Module.Settings.ViewModels;
using TPArch.UI.Controls;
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
        /// Bấm số lượng trên đầu khối Layer / Vật liệu → bảng nhỏ "Số ô một hàng" (2 · 3 · 4 · 5, người dùng chốt 18/12) tại con trỏ; bấm một ô = đổi + đóng (c:MenuWindow).
        /// </summary>
        private void OnColumnsClick(object sender, RoutedEventArgs e)
        {
            if (!(sender is FrameworkElement button) || !(DataContext is SettingsViewModel vm) || !(Resources["ColumnsMenu"] is DataTemplate template))
            {
                return;
            }

            e.Handled = true;
            MenuWindow.Show(button, vm.ColumnsChoice(materials: Equals(button.Tag, "Material")), template, Resources, vm);
        }

        /// <summary>
        /// Chuột phải ô layer / vật liệu → menu có ô gõ (c:MenuWindow, 17/12 lượt 7 — người dùng: "nhập trực tiếp trong bảng luôn"; ContextMenu WPF không nhận phím trong AutoCAD).
        /// </summary>
        private void OnTileMenu(object sender, MouseButtonEventArgs e)
        {
            if (!(sender is FrameworkElement tile))
            {
                return;
            }

            string? key = tile.DataContext is MaterialRowViewModel ? "MaterialMenu" : tile.DataContext is LayerTileViewModel ? "LayerMenu" : null;
            if (key is null || !(Resources[key] is DataTemplate template))
            {
                return;
            }

            e.Handled = true;
            MenuWindow.Show(tile, tile.DataContext, template, Resources, DataContext);
        }

        /// <summary>Ô gõ trong menu chuột phải: Enter = ghi, Esc = thôi; cả hai đóng menu và trả phím về bản vẽ (quy tắc 20 / 27).</summary>
        private void OnMenuFieldKeyDown(object sender, KeyEventArgs e)
        {
            if (!(sender is TextBox box) || (e.Key != Key.Enter && e.Key != Key.Escape))
            {
                return;
            }

            e.Handled = true;
            if (e.Key == Key.Enter)
            {
                CommitMenuField(box);
            }
            else
            {
                box.GetBindingExpression(TextBox.TextProperty)?.UpdateTarget(); // trả chữ cũ — lúc đóng menu ô mất focus, ghi lại số cũ = không đổi gì
            }

            MenuWindow.CloseOpen(focusDrawing: true);
        }

        /// <summary>Rời ô (Tab, bấm dòng khác, bấm ra ngoài menu) = ghi.</summary>
        private void OnMenuFieldLostFocus(object sender, KeyboardFocusChangedEventArgs e)
        {
            if (sender is TextBox box)
            {
                CommitMenuField(box);
            }
        }

        /// <summary>Ghi chữ trong ô (Tag = tên ô). Số sai → giữ số cũ + báo; xong hiện lại giá trị đang dùng (vd. "2,5" → "2.5").</summary>
        private static void CommitMenuField(TextBox box)
        {
            string field = box.Tag as string ?? string.Empty;
            bool ok = true;
            switch (box.DataContext)
            {
                case MaterialRowViewModel material:
                    ok = material.ApplyField(field, box.Text);
                    break;
                case LayerTileViewModel tile when field == LayerTileViewModel.FieldTransparency:
                    ok = tile.ApplyTransparency(box.Text);
                    break;
                case LayerTileViewModel tile when field == LayerTileViewModel.FieldLinetypeScale:
                    ok = tile.ApplyLinetypeScale(box.Text);
                    break;
                case LayerTileViewModel tile when field == LayerTileViewModel.FieldName:
                    tile.ApplyName(box.Text);
                    break;
            }

            if (!ok)
            {
                TPArch.UI.Feedback.Toasts.Warning("Số không hợp lệ — giữ số cũ");
            }

            box.GetBindingExpression(TextBox.TextProperty)?.UpdateTarget();
        }


        /// <summary>Ô đổi tên ngay trên ô layer (layer mới thêm): Enter = đổi, Esc = thôi; xong trả phím về bản vẽ.</summary>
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
