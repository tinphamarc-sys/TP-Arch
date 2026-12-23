using System;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using TPArch.UI.State;

namespace TPArch.UI.Controls
{
    /// <summary>
    /// Tên nhóm bấm được ▸ đóng / ▾ mở, NHỚ trên máy (ToolState, AGENTS.md mục 22) — MỘT kiểu dùng chung cho hàng Sửa / khối của tab ghép
    /// (<c>TPArch.UI.Shell.CommandBar</c>) và "▸ Nâng cao" của mini panel (<see cref="TPArch.UI.QuickPanel.PanelMore"/>, V3 06/12).
    /// </summary>
    public static class Collapse
    {
        /// <summary>Chữ tên nhóm: hoa, mờ (Tpa.ColHead) — cùng cỡ ở mọi chỗ.</summary>
        public static TextBlock Caption(string title)
        {
            var text = new TextBlock
            {
                Text = (title ?? string.Empty).ToUpper(CultureInfo.GetCultureInfo("vi-VN")),
                Margin = new Thickness(2, 8, 4, 0),
                TextTrimming = TextTrimming.CharacterEllipsis,
            };
            text.SetResourceReference(FrameworkElement.StyleProperty, "Tpa.ColHead");
            return text;
        }

        /// <summary>
        /// Tiêu đề nhóm bấm được — giao diện kiểu C (người dùng duyệt 15/12): "TÊN NHÓM ─────── ▾" (chữ hoa màu chữ — trắng ở theme tối, người dùng 15/12 lượt 6; vạch mảnh, mũi tên bên phải).
        /// <paramref name="apply"/> chạy NGAY với trạng thái đã nhớ (hoặc <paramref name="startOpen"/>) rồi mỗi lần bấm.
        /// </summary>
        /// <param name="stateKey">Khóa ToolState (vd. <c>palette.group.draw.edit.open</c>, <c>panel.wall.more</c>).</param>
        public static FrameworkElement Header(string stateKey, string title, bool startOpen, Action<bool> apply)
        {
            if (apply is null)
            {
                throw new ArgumentNullException(nameof(apply));
            }

            bool open = ToolState.GetFlag(stateKey, startOpen);
            var chevron = new Path { Width = 20, Height = 20, Stretch = Stretch.None, StrokeThickness = 1.5, Margin = new Thickness(2, 0, -4, 0) };
            chevron.SetResourceReference(Path.DataProperty, "Tpa.Icon.Chevron");
            chevron.SetResourceReference(Shape.StrokeProperty, "Tpa.TextMuted");
            chevron.RenderTransformOrigin = new Point(0.5, 0.5);
            var rotate = new RotateTransform(open ? 90 : 0);
            chevron.RenderTransform = rotate;
            DockPanel.SetDock(chevron, Dock.Right);

            TextBlock caption = GroupCaption(title);
            DockPanel.SetDock(caption, Dock.Left);

            var line = new Rectangle { Height = 1, Margin = new Thickness(8, 0, 2, 0), VerticalAlignment = VerticalAlignment.Center };
            line.SetResourceReference(Shape.FillProperty, "Tpa.SurfaceAlt");

            var content = new DockPanel { Background = Brushes.Transparent, LastChildFill = true };
            content.Children.Add(chevron);
            content.Children.Add(caption);
            content.Children.Add(line);

            var host = new Border
            {
                Child = content,
                Cursor = Cursors.Hand,
                Padding = new Thickness(0, 6, 0, 4),
                Background = Brushes.Transparent,
                Focusable = false,
                ToolTip = open ? "Thu gọn" : "Mở",
            };
            apply(open);
            void Set(bool value)
            {
                if (open == value)
                {
                    return;
                }

                open = value;
                rotate.Angle = open ? 90 : 0;
                host.ToolTip = open ? "Thu gọn" : "Mở";
                apply(open);
                ToolState.SetFlag(stateKey, open);
            }

            host.Tag = (Action<bool>)Set; // mở / gập từ code (SetOpen)
            host.MouseLeftButtonUp += (sender, args) =>
            {
                Set(!open);
                args.Handled = true;
            };
            return host;
        }

        /// <summary>Mở / gập một nhóm tạo bằng <see cref="Header"/> từ code (vd. phím T của Thư viện đồ) — như người dùng bấm tên nhóm.</summary>
        public static void SetOpen(FrameworkElement header, bool open) => (header?.Tag as Action<bool>)?.Invoke(open);

        /// <summary>Chữ tên nhóm kiểu C: hoa, đậm, 11 px, màu chữ <c>Tpa.Text</c> (người dùng 15/12 lượt 6: "chuyển màu chữ ở cấp độ này thành trắng" — trước là cam).</summary>
        public static TextBlock GroupCaption(string title)
        {
            var text = new TextBlock
            {
                Text = (title ?? string.Empty).ToUpper(CultureInfo.GetCultureInfo("vi-VN")),
                FontSize = 11,
                FontWeight = FontWeights.SemiBold,
                VerticalAlignment = VerticalAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis,
            };
            text.SetResourceReference(TextBlock.ForegroundProperty, "Tpa.Text");

            return text;
        }
    }
}
