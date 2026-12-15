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
using TPArch.UI.Themes;

namespace TPArch.UI.Shell
{
    /// <summary>
    /// Trang của tab GHÉP (Vẽ / Triển khai / Thống kê — V2 06/12, spec docs/specs/ui/free-drawing.md mục 3): mỗi nhóm của bảng Core <see cref="CommandPlacements"/> là
    /// "TÊN NHÓM ──── ▾" + lưới nút, xen với khối module góp (<see cref="PaletteSectionRegistration"/>) theo Order. Giao diện kiểu C (người dùng duyệt 15/12, spec
    /// docs/specs/ui/design-system.md mục "Nút lệnh trên tab"): nút chữ nhật 3 cột = ô icon tô nhạt màu nhóm + chữ ngắn; nút đầu nhóm nổi bật; nhóm Compact (Sửa) nút
    /// nhỏ 4 cột. Màu nhóm = token theme (<see cref="TpaPalette.Tone"/>). Rê chuột = "Tên lệnh · gõ tắt". Nhóm / khối nhớ đóng / mở trên máy (ToolState
    /// <c>palette.group.&lt;mã&gt;.open</c>, AGENTS.md mục 22). Nút chỉ GỬI lệnh TPA_* (quy tắc bất biến 3) — không tự làm gì với bản vẽ.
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

        private UIElement GroupRow(CommandGroup group)
        {
            // Số cột theo bề ngang palette (hẹp → ít cột để chữ không bị cắt): nút thường ≥ 104 px / tối đa 3, nút nhỏ hàng Sửa ≥ 76 px / tối đa 4.
            var grid = group.Compact
                ? new TileGrid { MinColumnWidth = 76, MaxColumns = 4, Margin = new Thickness(-2.5, 0, -2.5, 2) }
                : new TileGrid { MinColumnWidth = 104, MaxColumns = 3, Margin = new Thickness(-2.5, 0, -2.5, 2) };
            bool lead = !group.Compact;
            foreach (CommandButton button in CommandPlacements.ButtonsOf(group.Id))
            {
                grid.Children.Add(Tile(button, group, lead));
                lead = false;
            }

            var block = new StackPanel();
            block.Children.Add(Toggle(group.Id, group.Title, group.StartOpen, grid, TpaPalette.Tone(group.Tone)));
            block.Children.Add(grid);
            return block;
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
            FrameworkElement header = section.Title.Length > 0 ? Toggle(section.Id, section.Title, section.StartOpen, body, null) : new Border();
            block.Children.Add(header);
            block.Children.Add(body);
            return block;
        }

        /// <summary>Tên nhóm bấm được: ▸ đóng / ▾ mở, nhớ trên máy; <paramref name="target"/> ẩn / hiện theo (kiểu chung <see cref="Collapse"/>).</summary>
        private static FrameworkElement Toggle(string id, string title, bool startOpen, UIElement target, Brush? tone) =>
            Collapse.Header(OpenKey(id), title, startOpen, open => target.Visibility = open ? Visibility.Visible : Visibility.Collapsed, tone);

        /// <summary>
        /// Một nút lệnh kiểu C: [ô icon tô nhạt màu nhóm] Chữ ngắn. Nút đầu nhóm (<paramref name="lead"/>) nền + viền nhạt màu nhóm. Foreground của nút = màu nhóm
        /// (icon nét đọc theo, viền rê chuột trong style Tpa.CommandTile); chữ giữ màu chữ thường.
        /// </summary>
        private Button Tile(CommandButton spec, CommandGroup group, bool lead)
        {
            bool compact = group.Compact;
            double scale = compact ? 0.68 : 0.85;
            var icon = new Path { LayoutTransform = new ScaleTransform(scale, scale) };
            icon.SetResourceReference(StyleProperty, "Tpa.Icon");
            icon.SetResourceReference(Path.DataProperty, IconPrefix + spec.Icon);
            icon.HorizontalAlignment = HorizontalAlignment.Center;
            icon.VerticalAlignment = VerticalAlignment.Center;

            var chip = new Border
            {
                Width = compact ? 19 : 24,
                Height = compact ? 18 : 22,
                CornerRadius = new CornerRadius(5),
                Background = TpaPalette.Tone(group.Tone, TonePart.Soft),
                Child = icon,
                Margin = new Thickness(0, 0, compact ? 5 : 6, 0),
            };

            var label = new TextBlock
            {
                Text = spec.Label,
                FontSize = compact ? 10 : 11.5,
                FontWeight = FontWeights.SemiBold,
                VerticalAlignment = VerticalAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis,
            };
            label.SetResourceReference(TextBlock.ForegroundProperty, "Tpa.Text");

            // DockPanel (không StackPanel ngang): chữ nhận đúng bề rộng còn lại → chữ dài hiện "…" (tên đầy đủ ở chú thích rê chuột).
            DockPanel.SetDock(chip, Dock.Left);
            var content = new DockPanel { LastChildFill = true };
            content.Children.Add(chip);
            content.Children.Add(label);

            var button = new Button
            {
                Content = content,
                ToolTip = spec.Name,
                Height = compact ? 30 : 36,
                Padding = new Thickness(compact ? 4 : 6, 0, 3, 0),
                Foreground = TpaPalette.Tone(group.Tone),
            };
            button.SetResourceReference(StyleProperty, "Tpa.CommandTile");
            if (lead)
            {
                button.Background = TpaPalette.Tone(group.Tone, TonePart.Soft);
                button.BorderBrush = TpaPalette.Tone(group.Tone, TonePart.Line);
            }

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
                    button.Tag = active; // có việc chờ / đang ở chế độ này → viền màu nhấn (Tpa.CommandTile Tag = true)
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
