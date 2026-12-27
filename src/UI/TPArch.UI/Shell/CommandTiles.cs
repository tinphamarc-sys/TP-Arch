using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using TPArch.Core.Abstractions;
using TPArch.Core.Palette;
using TPArch.UI.Controls;
using TPArch.UI.State;

namespace TPArch.UI.Shell
{
    /// <summary>
    /// Dựng nhóm nút từ bảng Core <see cref="CommandPlacements"/> — MỘT chỗ cho tab ghép (<see cref="CommandBar"/>) và nhóm nút nhúng trong tab module
    /// (<see cref="CommandGroupHost"/>). Kiểu E (24/12, ADR-0035, spec docs/specs/ui/picture-tabs.md): nút = hình minh hoạ + chữ ngắn (<see cref="PictureButton"/>), nhóm Compact
    /// (hàng Sửa) = chỉ icon. Nút chỉ GỬI lệnh TPA_* (quy tắc bất biến 3); cam chỉ khi rê chuột hoặc lệnh của nút đang chạy (<see cref="TileLight"/>). Rê chuột = "Tên · gõ tắt".
    /// </summary>
    public static class CommandTiles
    {
        private const string IconPrefix = "Tpa.Icon.";
        private static readonly Dictionary<string, PaletteCommandState> States = new Dictionary<string, PaletteCommandState>(StringComparer.OrdinalIgnoreCase);
        private static Action<string> _send = command => { };
        private static Func<string, string, string> _tip = (command, name) => name;

        /// <summary>Host nối một lần, trước khi dựng tab đầu tiên.</summary>
        /// <param name="send">Gửi lệnh (<c>ICommandSender.Send</c>).</param>
        /// <param name="tip">(lệnh, tên) → "Tên · gõ tắt" theo bảng Phím tắt đang dùng (gọi lại mỗi lần rê chuột — đổi phím tắt là thấy ngay).</param>
        /// <param name="states">Trạng thái bật / tắt nút do module báo (ITpaHost.AddCommandState).</param>
        public static void Configure(Action<string> send, Func<string, string, string> tip, IEnumerable<PaletteCommandState>? states)
        {
            _send = send ?? throw new ArgumentNullException(nameof(send));
            _tip = tip ?? throw new ArgumentNullException(nameof(tip));
            States.Clear();
            foreach (PaletteCommandState state in states ?? Enumerable.Empty<PaletteCommandState>())
            {
                States[state.Command] = state;
            }
        }

        /// <summary>Nhóm nút đủ: tên nhóm (bấm = thu / mở, nhớ trên máy) + nút; <paramref name="below"/> = phần module gắn ngay dưới nút (hàng "vẽ ngay"), thu gọn cùng nhóm.</summary>
        public static UIElement Group(CommandGroup group, IEnumerable<UIElement>? below = null)
        {
            Panel panel = group.Compact
                ? new WrapPanel()
                : new TileGrid { MinColumnWidth = 70, MaxColumns = 8, Margin = new Thickness(-3, 0, -3, 0) };
            foreach (CommandButton button in CommandPlacements.ButtonsOf(group.Id))
            {
                panel.Children.Add(group.Compact ? (UIElement)IconTile(button) : PictureTile(button));
            }

            UIElement body = panel;
            List<UIElement> extra = (below ?? Enumerable.Empty<UIElement>()).ToList();
            if (extra.Count > 0)
            {
                var stack = new StackPanel();
                stack.Children.Add(panel);
                extra.ForEach(e => stack.Children.Add(e));
                body = stack;
            }

            return Section(group.Id, group.Title, group.StartOpen, body, "Tpa.Section.Tiles");
        }

        /// <summary>Nhóm / khối thu gọn được (bấm tên), NHỚ đóng / mở trên máy (ToolState <c>palette.group.&lt;mã&gt;.open</c>, AGENTS.md mục 22).</summary>
        public static Expander Section(string id, string title, bool startOpen, UIElement body, string style)
        {
            string key = "palette.group." + id + ".open";
            var expander = new Expander { Header = title, Content = body, IsExpanded = ToolState.GetFlag(key, startOpen), Focusable = false };
            expander.SetResourceReference(FrameworkElement.StyleProperty, style);
            void Remember(object sender, RoutedEventArgs args)
            {
                if (ReferenceEquals(args.OriginalSource, expander))
                {
                    ToolState.SetFlag(key, expander.IsExpanded);
                }
            }

            expander.Expanded += Remember;
            expander.Collapsed += Remember;
            return expander;
        }

        private static Button PictureTile(CommandButton spec)
        {
            var button = new PictureButton { Picture = spec.Picture, Label = spec.Label };
            button.SetResourceReference(FrameworkElement.StyleProperty, "Tpa.PictureTile");
            if (FollowsView(spec))
            {
                void Follow()
                {
                    string view = DrawViewState.Current;
                    button.Picture = DrawViews.Picture(spec, view);
                    button.IsAside = !DrawViews.Supports(spec.Command, view); // chưa vẽ được ở hình này: mờ đi, vẫn bấm được, vẽ trên mặt bằng
                }

                Follow();
                DrawViewState.Changed += (sender, args) => Follow();
            }

            return Wire(button, spec);
        }

        /// <summary>Nút của tab có nút gạt Bằng · Cắt · Đứng.</summary>
        private static bool FollowsView(CommandButton spec) =>
            CommandPlacements.Groups.FirstOrDefault(g => g.Id == spec.Group) is CommandGroup group && DrawViews.Tabs.Contains(group.Tab);

        /// <summary>Đổi hình lúc một công cụ của tab đang vẽ → gửi lại công cụ đó (vẽ tiếp ở hình mới); không có gì đang chạy thì thôi.</summary>
        internal static void Restart(string tab)
        {
            CommandButton? running = CommandPlacements.Groups.Where(g => g.Tab == tab && !g.Compact).SelectMany(g => CommandPlacements.ButtonsOf(g.Id))
                .FirstOrDefault(b => TileLight.IsRunning(b.Command));
            if (running != null)
            {
                _send(running.Command);
            }
        }

        private static Button IconTile(CommandButton spec)
        {
            var icon = new Path { LayoutTransform = new ScaleTransform(0.9, 0.9) };
            icon.SetResourceReference(FrameworkElement.StyleProperty, "Tpa.Icon");
            icon.SetResourceReference(Path.DataProperty, IconPrefix + spec.Icon);
            var button = new Button { Content = icon };
            button.SetResourceReference(FrameworkElement.StyleProperty, "Tpa.CommandTile.Icon");
            return Wire(button, spec);
        }

        /// <summary>Gửi lệnh, sáng khi lệnh đang chạy, chú thích rê chuột, trạng thái module báo.</summary>
        private static Button Wire(Button button, CommandButton spec)
        {
            button.ToolTip = spec.Name;
            TileLight.SetCommand(button, spec.Command);
            button.Click += (sender, args) => _send(spec.Command);
            button.ToolTipOpening += (sender, args) => button.ToolTip = Tip(spec);
            ToolTipService.SetShowOnDisabled(button, true); // nút tắt vẫn cho rê chuột đọc lý do (ghi chú trạng thái)
            if (States.TryGetValue(spec.Command, out PaletteCommandState? state))
            {
                Apply(button, state);
                state.Subscribe((sender, args) =>
                {
                    if (button.Dispatcher.CheckAccess())
                    {
                        Apply(button, state);
                    }
                    else
                    {
                        button.Dispatcher.BeginInvoke(new Action(() => Apply(button, state)));
                    }
                });
            }

            return button;
        }

        private static void Apply(Button button, PaletteCommandState state)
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
            button.Tag = active; // có việc chờ / đang ở chế độ này → nền cam nhạt + hình cam (Tag = true trong style)
        }

        private static string Tip(CommandButton spec)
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

            if (FollowsView(spec) && !DrawViews.Supports(spec.Command, DrawViewState.Current))
            {
                tip += " — vẽ trên mặt bằng";
            }

            if (States.TryGetValue(spec.Command, out PaletteCommandState? state) && state.Note != null)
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
    }

    /// <summary>
    /// Một nhóm nút của bảng Core đặt trong tab module: <c>&lt;shell:CommandGroupHost Group="levels.grid" /&gt;</c> — cùng dáng, cùng phím tắt, cùng trạng thái với tab ghép;
    /// view không tự vẽ nút (AGENTS.md mục 9).
    /// </summary>
    public sealed class CommandGroupHost : ContentControl
    {
        public static readonly DependencyProperty GroupProperty = DependencyProperty.Register(
            nameof(Group), typeof(string), typeof(CommandGroupHost), new PropertyMetadata(null, OnGroupChanged));

        public CommandGroupHost()
        {
            Focusable = false;
            HorizontalContentAlignment = HorizontalAlignment.Stretch;
        }

        /// <summary>Mã nhóm (<see cref="CommandGroup.Id"/>).</summary>
        public string? Group
        {
            get => (string?)GetValue(GroupProperty);
            set => SetValue(GroupProperty, value);
        }

        private static void OnGroupChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            var host = (CommandGroupHost)d;
            CommandGroup? group = CommandPlacements.Groups.FirstOrDefault(g => string.Equals(g.Id, (string?)e.NewValue, StringComparison.Ordinal));
            host.Content = group is null ? null : CommandTiles.Group(group);
        }
    }
}
