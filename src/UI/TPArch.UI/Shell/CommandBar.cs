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
    /// Trang của tab GHÉP (Vẽ / Bản vẽ / Ghi chú / Thống kê — V2 06/12, kiểu F 28/12, spec docs/specs/ui/icon-tabs.md): mỗi nhóm của bảng Core
    /// <see cref="CommandPlacements"/> xen với khối module góp (<see cref="PaletteSectionRegistration"/>) theo Order. Nút do <see cref="CommandTiles"/> dựng; khối module = tên khối
    /// + công cụ nhỏ (<see cref="SectionTools"/> đặt trên view) một dòng, nội dung dưới; khối toàn nút thì tên ở cột trái như nhóm nút. Nhóm / khối nhớ đóng / mở trên máy.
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
                    onError?.Invoke("Không tạo được khối '" + section.Title + "' của tab " + tab + ".", ex);
                    return null;
                }
            }

            var items = new List<(int Order, Func<UIElement?> Build)>();
            foreach (CommandGroup group in CommandPlacements.GroupsOf(tab))
            {
                items.Add((group.Order, () => CommandTiles.Group(group)));
            }

            foreach (PaletteSectionRegistration section in (sections ?? Enumerable.Empty<PaletteSectionRegistration>()).Where(s => s.TabId == tab))
            {
                items.Add((section.Order, () => Build(section)));
            }

            var stack = new StackPanel { Margin = new Thickness(12, 0, 10, 12) };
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

            var page = new ScrollViewer { Content = stack };
            page.SetResourceReference(StyleProperty, "Tpa.PageScroll");
            Content = page;
        }

        private static UIElement SectionBlock(PaletteSectionRegistration section)
        {
            object view = section.CreateView();
            UIElement body = view as UIElement ?? new TextBlock { Text = Convert.ToString(view, CultureInfo.CurrentCulture) };
            Expander block = CommandTiles.Section(section.Id, section.Title, section.StartOpen, body, section.IsRow ? CommandTiles.RowStyle : "Tpa.Section");
            SectionTools.SetContent(block, SectionTools.GetContent(body));
            return block;
        }
    }
}
