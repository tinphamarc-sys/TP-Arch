using System.Windows;
using System.Windows.Controls;

namespace TPArch.UI.Shell
{
    /// <summary>Chọn mẫu hiển thị cho phần tử thanh icon: tab hay tiêu đề chặng.</summary>
    public sealed class RailEntrySelector : DataTemplateSelector
    {
        public DataTemplate? TabTemplate { get; set; }

        public DataTemplate? HeaderTemplate { get; set; }

        public override DataTemplate? SelectTemplate(object item, DependencyObject container) =>
            item is StageHeader ? HeaderTemplate : TabTemplate;
    }
}
