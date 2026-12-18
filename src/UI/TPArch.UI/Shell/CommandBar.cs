using System;
using System.Collections.Generic;
using System.Globalization;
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
    /// Trang của tab GHÉP (Vẽ / Triển khai / Thống kê — V2 06/12, spec docs/specs/ui/free-drawing.md mục 3): mỗi nhóm của bảng Core <see cref="CommandPlacements"/> xen với khối
    /// module góp (<see cref="PaletteSectionRegistration"/>) theo Order. Giao diện kiểu D (người dùng duyệt 18/12, spec docs/specs/ui/design-system.md mục "Nút lệnh trên tab"):
    /// tên nhóm cột trái, nút icon trên / chữ dưới xếp ngang, icon trung tính, cam chỉ khi rê chuột hoặc lệnh đang chạy; nhóm Compact (Sửa) = nút chỉ icon; khối module = tên khối
    /// một dòng riêng. Rê chuột = "Tên lệnh · gõ tắt". Nhóm / khối nhớ đóng / mở trên máy (ToolState <c>palette.group.&lt;mã&gt;.open</c>, AGENTS.md mục 22). Nút chỉ GỬI lệnh
    /// TPA_* (quy tắc bất biến 3) — không tự làm gì với bản vẽ.
    /// </summary>
    public sealed class CommandBar : UserControl
    {
        private const string IconPrefix = "Tpa.Icon.";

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

            var stack = new StackPanel { Margin = new Thickness(12, 0, 12, 12) };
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

            foreach ((int _, Func<UIElement?> build) in items.OrderBy(i => i.Order))
            {
                UIElement? element = build();
                if (element != null)
                {
                    stack.Children.Add(element);
                }
            }

            if (CommandPlacements.TabHints.TryGetValue(tab, out (string Id, string Text) hint))
            {
                stack.Children.Add(new HintBar { HintId = hint.Id, Text = hint.Text, Margin = new Thickness(0, 10, 0, 0) });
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

        /// <summary>Nhóm nút kiểu D: tên nhóm cột trái (Tpa.Section.Row) | nút xếp ngang; nhóm Compact (Sửa) = nút chỉ icon.</summary>
        private UIElement GroupRow(CommandGroup group)
        {
            var wrap = new WrapPanel();
            foreach (CommandButton button in CommandPlacements.ButtonsOf(group.Id))
            {
                wrap.Children.Add(Tile(button, group.Compact));
            }

            // Hàng Sửa kiểu D mặc định MỞ (18/12): khóa nhớ mới để máy đã lưu "đóng" của kiểu C cũng thấy mở một lần (AGENTS.md mục 22 — đổi ý nghĩa = khóa mới).
            string id = group.Compact ? group.Id + ".d" : group.Id;
            return Group(id, group.Title, group.StartOpen, wrap, "Tpa.Section.Row");
        }

        private UIElement SectionBlock(PaletteSectionRegistration section)
        {
            object view = section.CreateView();
            var body = view as UIElement ?? new TextBlock { Text = Convert.ToString(view, CultureInfo.CurrentCulture) };
            if (body is FrameworkElement element)
            {
                element.Margin = new Thickness(0, 2, 0, 4);
            }

            // Khối có danh sách cần cả bề ngang → tên khối một dòng riêng (Tpa.Section), nội dung bên dưới.
            return section.Title.Length > 0 ? Group(section.Id, section.Title, section.StartOpen, body, "Tpa.Section") : body;
        }

        /// <summary>Nhóm / khối thu gọn được (bấm tên), NHỚ đóng / mở trên máy (ToolState <c>palette.group.&lt;mã&gt;.open</c>, AGENTS.md mục 22).</summary>
        private static Expander Group(string id, string title, bool startOpen, UIElement body, string style)
        {
            string key = OpenKey(id);
            var expander = new Expander { Header = title, Content = body, IsExpanded = ToolState.GetFlag(key, startOpen), Focusable = false };
            expander.SetResourceReference(StyleProperty, style);
            expander.Expanded += (sender, args) =>
            {
                if (ReferenceEquals(args.OriginalSource, expander))
                {
                    ToolState.SetFlag(key, true);
                }
            };
            expander.Collapsed += (sender, args) =>
            {
                if (ReferenceEquals(args.OriginalSource, expander))
                {
                    ToolState.SetFlag(key, false);
                }
            };
            return expander;
        }

        /// <summary>
        /// Một nút lệnh kiểu D: icon trung tính trên, chữ ngắn dưới (Tpa.CommandTile); nhóm Compact = chỉ icon (Tpa.CommandTile.Icon). Không nút nào nổi bật sẵn — cam khi rê chuột
        /// hoặc lệnh đang chạy (<see cref="TileLight"/>). Rê chuột = "Tên lệnh · gõ tắt".
        /// </summary>
        private Button Tile(CommandButton spec, bool compact)
        {
            var icon = new Path();
            icon.SetResourceReference(StyleProperty, "Tpa.Icon");
            icon.SetResourceReference(Path.DataProperty, IconPrefix + spec.Icon);
            icon.HorizontalAlignment = HorizontalAlignment.Center;
            icon.VerticalAlignment = VerticalAlignment.Center;
            if (compact)
            {
                icon.LayoutTransform = new ScaleTransform(0.9, 0.9);
            }

            UIElement content = icon;
            if (!compact)
            {
                var label = new TextBlock { Text = spec.Label };
                label.SetResourceReference(StyleProperty, "Tpa.TileText");
                var stack = new StackPanel();
                stack.Children.Add(icon);
                stack.Children.Add(label);
                content = stack;
            }

            var button = new Button { Content = content, ToolTip = spec.Name };
            button.SetResourceReference(StyleProperty, compact ? "Tpa.CommandTile.Icon" : "Tpa.CommandTile");
            TileLight.SetCommand(button, spec.Command); // chỉ sáng cam khi lệnh này đang chạy (người dùng 15/12 lượt 2)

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
                    button.Tag = active; // có việc chờ / đang ở chế độ này → nền cam nhạt + icon cam (Tpa.CommandTile Tag = true)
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

    }
}
