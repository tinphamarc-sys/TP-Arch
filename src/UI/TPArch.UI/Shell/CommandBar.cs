using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using TPArch.Core.Abstractions;
using TPArch.Core.Palette;
using TPArch.UI.State;

namespace TPArch.UI.Shell
{
    /// <summary>
    /// Trang của tab GHÉP (Vẽ / Triển khai / Thống kê — V2 06/12, spec docs/specs/ui/free-drawing.md mục 3): mỗi nhóm của bảng Core <see cref="CommandPlacements"/>
    /// là MỘT hàng "TÊN NHÓM | icon icon icon" (chữ ít, icon trước — AGENTS.md mục 11), xen với khối module góp (<see cref="PaletteSectionRegistration"/>) theo Order.
    /// Không đoạn mô tả, không gợi ý dài; rê chuột icon = "Tên lệnh · gõ tắt". Nhóm có ▾ (hàng Sửa) / khối module nhớ đóng / mở trên máy (ToolState
    /// <c>palette.group.&lt;mã&gt;.open</c>, AGENTS.md mục 22). Nút chỉ GỬI lệnh TPA_* (quy tắc bất biến 3) — không tự làm gì với bản vẽ.
    /// </summary>
    public sealed class CommandBar : UserControl
    {
        private const string IconPrefix = "Tpa.Icon.";
        private const double CaptionWidth = 66;

        private readonly Action<string> _send;
        private readonly Func<string, string, string> _tip;
        private readonly Dictionary<string, PaletteCommandState> _states;

        /// <param name="tab">Mã tab (<see cref="CommandPlacements.DrawTab"/>…).</param>
        /// <param name="sections">Khối module góp cho tab này.</param>
        /// <param name="send">Gửi lệnh (Host: <c>ICommandSender.Send</c>).</param>
        /// <param name="tip">(lệnh, tên) → chú thích "Tên · gõ tắt" theo bảng Phím tắt đang dùng (gọi lại mỗi lần rê chuột — đổi phím tắt là thấy ngay).</param>
        /// <param name="states">Trạng thái bật / tắt nút do module báo.</param>
        /// <param name="onError">Ghi lỗi tạo khối module (không làm hỏng cả trang).</param>
        public CommandBar(string tab, IEnumerable<PaletteSectionRegistration> sections, Action<string> send, Func<string, string, string> tip,
            IEnumerable<PaletteCommandState> states, Action<string, Exception>? onError = null)
        {
            _send = send ?? throw new ArgumentNullException(nameof(send));
            _tip = tip ?? throw new ArgumentNullException(nameof(tip));
            _states = new Dictionary<string, PaletteCommandState>(StringComparer.OrdinalIgnoreCase);
            foreach (PaletteCommandState state in states ?? Enumerable.Empty<PaletteCommandState>())
            {
                _states[state.Command] = state;
            }

            Resources.MergedDictionaries.Add(new ResourceDictionary { Source = new Uri("pack://application:,,,/TPArch.UI;component/Themes/Dark.xaml") });
            SetResourceReference(BackgroundProperty, "Tpa.Background");

            var stack = new StackPanel { Margin = new Thickness(12, 2, 12, 12) };
            var items = new List<(int Order, Func<UIElement?> Build)>();
            foreach (CommandGroup group in CommandPlacements.GroupsOf(tab))
            {
                CommandGroup captured = group;
                items.Add((group.Order, () => GroupRow(captured)));
            }

            foreach (PaletteSectionRegistration section in (sections ?? Enumerable.Empty<PaletteSectionRegistration>()).Where(s => s.TabId == tab))
            {
                PaletteSectionRegistration captured = section;
                items.Add((section.Order, () =>
                {
                    try
                    {
                        return SectionBlock(captured);
                    }
                    catch (Exception ex)
                    {
                        onError?.Invoke("Không tạo được khối '" + captured.Title + "' của tab " + tab + ".", ex);
                        return null;
                    }
                }));
            }

            bool first = true;
            foreach ((int _, Func<UIElement?> build) in items.OrderBy(i => i.Order))
            {
                UIElement? element = build();
                if (element == null)
                {
                    continue;
                }

                if (!first)
                {
                    stack.Children.Add(Divider());
                }

                stack.Children.Add(element);
                first = false;
            }

            Content = new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                Focusable = false,
                Content = stack,
            };
        }

        private static string OpenKey(string id) => "palette.group." + id + ".open";

        private UIElement GroupRow(CommandGroup group)
        {
            var buttons = new WrapPanel();
            foreach (CommandButton button in CommandPlacements.ButtonsOf(group.Id))
            {
                buttons.Children.Add(IconButton(button));
            }

            var row = new DockPanel { Margin = new Thickness(0, 1, 0, 1) };
            FrameworkElement caption = group.Collapsible ? Toggle(group.Id, group.Title, group.StartOpen, buttons) : Caption(group.Title);
            caption.Width = CaptionWidth;
            caption.VerticalAlignment = VerticalAlignment.Top;
            DockPanel.SetDock(caption, Dock.Left);
            row.Children.Add(caption);
            row.Children.Add(buttons);
            return row;
        }

        private UIElement SectionBlock(PaletteSectionRegistration section)
        {
            object view = section.CreateView();
            var body = view as UIElement ?? new TextBlock { Text = Convert.ToString(view, CultureInfo.CurrentCulture) };
            if (body is FrameworkElement element)
            {
                element.Margin = new Thickness(0, 2, 0, 4);
            }

            var block = new StackPanel();
            FrameworkElement header = section.Title.Length > 0 ? Toggle(section.Id, section.Title, section.StartOpen, body) : new Border();
            header.HorizontalAlignment = HorizontalAlignment.Left;
            block.Children.Add(header);
            block.Children.Add(body);
            return block;
        }

        private static TextBlock Caption(string title)
        {
            var text = new TextBlock
            {
                Text = title.ToUpper(CultureInfo.GetCultureInfo("vi-VN")),
                Margin = new Thickness(2, 8, 4, 0),
                TextTrimming = TextTrimming.CharacterEllipsis,
            };
            text.SetResourceReference(StyleProperty, "Tpa.ColHead");
            return text;
        }

        /// <summary>Tên nhóm bấm được: ▸ đóng / ▾ mở, nhớ trên máy; <paramref name="target"/> ẩn / hiện theo.</summary>
        private static FrameworkElement Toggle(string id, string title, bool startOpen, UIElement target)
        {
            bool open = ToolState.GetFlag(OpenKey(id), startOpen);
            var chevron = new Path { Width = 20, Height = 20, Stretch = Stretch.None, StrokeThickness = 1.5, Margin = new Thickness(-6, 0, -3, 0) };
            chevron.SetResourceReference(Path.DataProperty, "Tpa.Icon.Chevron");
            chevron.SetResourceReference(Shape.StrokeProperty, "Tpa.TextMuted");
            chevron.RenderTransformOrigin = new Point(0.5, 0.5);
            var rotate = new RotateTransform(open ? 90 : 0);
            chevron.RenderTransform = rotate;

            TextBlock caption = Caption(title);
            caption.Margin = new Thickness(0);
            caption.VerticalAlignment = VerticalAlignment.Center;
            var content = new StackPanel { Orientation = Orientation.Horizontal, Background = Brushes.Transparent };
            content.Children.Add(chevron);
            content.Children.Add(caption);

            var host = new Border
            {
                Child = content,
                Cursor = Cursors.Hand,
                Padding = new Thickness(2, 4, 2, 4),
                Background = Brushes.Transparent,
                ToolTip = open ? "Thu gọn" : "Mở",
            };
            target.Visibility = open ? Visibility.Visible : Visibility.Collapsed;
            host.MouseLeftButtonUp += (sender, args) =>
            {
                open = !open;
                target.Visibility = open ? Visibility.Visible : Visibility.Collapsed;
                rotate.Angle = open ? 90 : 0;
                host.ToolTip = open ? "Thu gọn" : "Mở";
                ToolState.SetFlag(OpenKey(id), open);
                args.Handled = true;
            };
            return host;
        }

        private Button IconButton(CommandButton spec)
        {
            var icon = new Path();
            icon.SetResourceReference(StyleProperty, "Tpa.Icon");
            string key = IconPrefix + spec.Icon;
            icon.SetResourceReference(Path.DataProperty, key);

            var button = new Button { Content = icon, ToolTip = spec.Name };
            button.SetResourceReference(StyleProperty, "Tpa.IconButton");
            button.Click += (sender, args) => _send(spec.Command);
            button.ToolTipOpening += (sender, args) => button.ToolTip = Tip(spec);
            ToolTipService.SetShowOnDisabled(button, true); // nút tắt vẫn cho rê chuột đọc lý do (ghi chú trạng thái)

            if (_states.TryGetValue(spec.Command, out PaletteCommandState? state))
            {
                void Apply()
                {
                    bool on;
                    bool active;
                    try
                    {
                        on = state.IsEnabled();
                        active = state.IsActive != null ? state.IsActive() : on;
                    }
                    catch (Exception)
                    {
                        on = true; // trạng thái lỗi → để bấm được, lệnh tự báo
                        active = false;
                    }

                    button.IsEnabled = on;
                    button.Opacity = on ? 1 : 0.4;
                    button.Tag = active; // có việc chờ / đang ở chế độ này → icon màu nhấn (Tpa.IconButton Tag = true)
                }

                Apply();
                state.Subscribe((sender, args) =>
                {
                    if (button.Dispatcher.CheckAccess())
                    {
                        Apply();
                    }
                    else
                    {
                        button.Dispatcher.BeginInvoke(new Action(Apply));
                    }
                });
            }

            return button;
        }

        private string Tip(CommandButton spec)
        {
            string tip;
            try
            {
                tip = _tip(spec.Command, spec.Name);
            }
            catch (Exception)
            {
                tip = spec.Name;
            }

            if (_states.TryGetValue(spec.Command, out PaletteCommandState? state) && state.Note != null)
            {
                try
                {
                    string note = state.Note();
                    if (!string.IsNullOrWhiteSpace(note))
                    {
                        tip += " — " + note;
                    }
                }
                catch (Exception)
                {
                    // ghi chú lỗi: chỉ hiện tên
                }
            }

            return tip;
        }

        private static UIElement Divider()
        {
            var line = new Rectangle { Height = 1, Margin = new Thickness(0, 3, 0, 3) };
            line.SetResourceReference(Shape.FillProperty, "Tpa.Border");
            return line;
        }
    }
}
