using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using TPArch.Core.Abstractions;
using TPArch.Core.Palette;
using TPArch.UI.Controls;

namespace TPArch.UI.Shell
{
    /// <summary>
    /// Trang của tab GHÉP (Kiến trúc / Nội thất / Bản vẽ / Ghi chú / Thống kê — V2 06/12, tab mới 24/12, spec docs/specs/ui/picture-tabs.md): mỗi nhóm của bảng Core
    /// <see cref="CommandPlacements"/> xen với khối module góp (<see cref="PaletteSectionRegistration"/>) theo Order. Nút do <see cref="CommandTiles"/> dựng; khối module = tên khối
    /// một dòng + nội dung. Khối KHÔNG TÊN có mã "&lt;mã nhóm&gt;.…" nằm ngay dưới nút của nhóm đó (hàng "vẽ ngay" — <see cref="QuickStrip"/>). Nhóm / khối nhớ đóng / mở trên máy.
    /// </summary>
    public sealed class CommandBar : UserControl
    {
        /// <param name="tab">Mã tab (<see cref="CommandPlacements.DrawTab"/>…).</param>
        /// <param name="sections">Khối module góp cho tab này.</param>
        /// <param name="onError">Ghi lỗi tạo khối module (không làm hỏng cả trang).</param>
        public CommandBar(string tab, IEnumerable<PaletteSectionRegistration>? sections, Action<string, Exception>? onError = null)
        {
            Resources.MergedDictionaries.Add(new ResourceDictionary { Source = new Uri("pack://application:,,,/TPArch.UI;component/Themes/Dark.xaml") });
            SetResourceReference(BackgroundProperty, "Tpa.Background");

            UIElement? Build(PaletteSectionRegistration section)
            {
                try
                {
                    return SectionBlock(section);
                }
                catch (Exception ex)
                {
                    onError?.Invoke("Không tạo được khối '" + (section.Title.Length > 0 ? section.Title : section.Id) + "' của tab " + tab + ".", ex);
                    return null;
                }
            }

            var items = new List<(int Order, Func<UIElement?> Build)>();
            List<PaletteSectionRegistration> own = (sections ?? Enumerable.Empty<PaletteSectionRegistration>()).Where(s => s.TabId == tab).ToList();
            foreach (CommandGroup group in CommandPlacements.GroupsOf(tab))
            {
                CommandGroup captured = group;
                List<PaletteSectionRegistration> below = own.Where(s => s.Title.Length == 0 && s.Id.StartsWith(captured.Id + ".", StringComparison.Ordinal)).OrderBy(s => s.Order).ToList();
                own.RemoveAll(below.Contains);
                items.Add((group.Order, () => CommandTiles.Group(captured, below.Select(Build).OfType<UIElement>().ToList())));
            }

            foreach (PaletteSectionRegistration section in own)
            {
                PaletteSectionRegistration captured = section;
                items.Add((section.Order, () => Build(captured)));
            }

            var stack = new StackPanel { Margin = new Thickness(12, 0, 12, 12) };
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

            if (DrawViews.Tabs.Contains(tab))
            {
                AddViewSwitch(tab);
            }
        }

        /// <summary>Nút gạt Bằng · Cắt · Đứng cạnh tên tab (24/12, spec docs/specs/ui/draw-any-view.md). Đang vẽ mà đổi hình → vẽ tiếp bằng đúng công cụ đó ở hình mới.</summary>
        private void AddViewSwitch(string tab)
        {
            var views = new DrawViewSwitch(view => CommandTiles.Restart(tab));
            TabHeader.SetActions(this, views);
            SizeChanged += (sender, args) => views.IconsOnly = args.NewSize.Width < 300;
        }

        private static UIElement SectionBlock(PaletteSectionRegistration section)
        {
            object view = section.CreateView();
            UIElement body = view as UIElement ?? new TextBlock { Text = Convert.ToString(view, CultureInfo.CurrentCulture) };
            if (body is FrameworkElement element)
            {
                element.Margin = new Thickness(0, 2, 0, 4);
            }

            return section.Title.Length > 0 ? CommandTiles.Section(section.Id, section.Title, section.StartOpen, body, "Tpa.Section.Tiles") : body;
        }
    }
}
