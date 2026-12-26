using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Shapes;
using TPArch.Core.Palette;
using TPArch.UI.State;

namespace TPArch.UI.Shell
{
    /// <summary>
    /// Nút gạt [Bằng · Cắt · Đứng] ở đầu tab Kiến trúc (spec docs/specs/ui/draw-any-view.md): chọn hình sẽ vẽ — cùng nút công cụ, hình trên nút đổi theo. Mặt bằng là nền xám bình thường; cam nhạt
    /// chỉ khi đang ở mặt cắt / mặt đứng (người dùng cần biết mình không ở chế độ thường). Palette hẹp thì còn icon.
    /// </summary>
    public sealed class DrawViewSwitch : Border
    {
        private const string IconPrefix = "Tpa.Icon.";

        private readonly Dictionary<string, RadioButton> _segments = new Dictionary<string, RadioButton>(StringComparer.Ordinal);
        private readonly List<TextBlock> _names = new List<TextBlock>();
        private readonly Action<string> _picked;

        /// <param name="picked">Người dùng bấm một hình (đã nhớ) — tab gửi lại lệnh vẽ đang chạy.</param>
        public DrawViewSwitch(Action<string> picked)
        {
            _picked = picked ?? throw new ArgumentNullException(nameof(picked));
            SetResourceReference(StyleProperty, "Tpa.SegmentBar");
            var row = new StackPanel { Orientation = Orientation.Horizontal };
            foreach (string view in DrawViews.All)
            {
                RadioButton segment = Segment(view);
                _segments[view] = segment;
                row.Children.Add(segment);
            }

            Child = row;
            Load();
            DrawViewState.Changed += (sender, args) => Load();
        }

        /// <summary>Chỉ icon (không đủ chỗ cho chữ).</summary>
        public bool IconsOnly
        {
            set => _names.ForEach(n => n.Visibility = value ? Visibility.Collapsed : Visibility.Visible);
        }

        private RadioButton Segment(string view)
        {
            var icon = new Path();
            icon.SetResourceReference(StyleProperty, "Tpa.Icon");
            icon.SetResourceReference(Path.DataProperty, IconPrefix + DrawViews.Icon(view));
            var name = new TextBlock { Text = DrawViews.ShortName(view), Margin = new Thickness(3, 0, 1, 0), VerticalAlignment = VerticalAlignment.Center };
            name.SetResourceReference(TextBlock.FontSizeProperty, "Tpa.Size.Label");
            _names.Add(name);
            var content = new StackPanel { Orientation = Orientation.Horizontal };
            content.Children.Add(icon);
            content.Children.Add(name);
            var segment = new RadioButton { Content = content, Tag = view != DrawViews.Plan, ToolTip = "Vẽ trên " + DrawViews.Name(view).ToLowerInvariant() };
            AutomationProperties.SetName(segment, (string)segment.ToolTip);
            segment.SetResourceReference(StyleProperty, "Tpa.ViewSegment");
            segment.Click += (sender, args) =>
            {
                bool changed = DrawViewState.Current != view;
                DrawViewState.Current = view;
                if (changed)
                {
                    _picked(view);
                }
            };
            return segment;
        }

        private void Load()
        {
            string current = DrawViewState.Current;
            foreach (KeyValuePair<string, RadioButton> segment in _segments.ToList())
            {
                segment.Value.IsChecked = segment.Key == current;
            }
        }
    }
}
