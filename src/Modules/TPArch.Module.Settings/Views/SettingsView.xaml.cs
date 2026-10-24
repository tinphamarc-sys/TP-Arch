using System.Windows.Controls;
using TPArch.Module.Settings.ViewModels;

namespace TPArch.Module.Settings.Views
{
    /// <summary>Tab "Cài đặt". Logic ở <see cref="SettingsViewModel"/> (rule wpf-mvvm).</summary>
    public partial class SettingsView : UserControl
    {
        public SettingsView(SettingsViewModel viewModel)
        {
            InitializeComponent();
            DataContext = viewModel;

            // Vẽ sẵn ảnh xem trước hatch ở luồng nền → bảng "Chọn mẫu hatch" mở ngay khi bấm.
            Loaded += (sender, args) => _ = TPArch.UI.Hatching.HatchPreviewCache.WarmUpAsync();
        }
    }
}
