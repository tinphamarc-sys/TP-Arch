using System.Windows.Controls;

namespace TPArch.Plugin.Updates
{
    /// <summary>Nút có bản mới ở đầu khung palette. Không có logic trong code-behind.</summary>
    public partial class UpdateChip : UserControl
    {
        internal UpdateChip(UpdateService service)
        {
            InitializeComponent();
            DataContext = service;
        }
    }
}
