using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using TPArch.UI.Controls;

namespace TPArch.UI.QuickPanel
{
    /// <summary>
    /// Lớp thứ hai của mini panel (V3 06/12, spec docs/specs/ui/free-drawing.md mục 3 "Mini panel hai lớp"): "▸ NÂNG CAO" + các ô ít đổi.
    /// Lớp ngoài của panel = ô hay đổi (kiểu, số đo chính, nút "Áp cho N … khác", Lật / Xóa); mọi thứ đặt TRONG <see cref="PanelMore"/> mặc định đóng,
    /// bấm tên mở, nhớ đóng / mở theo loại panel trên máy (ToolState <c>panel.&lt;Key&gt;.more</c>).
    /// <code>
    /// &lt;qp:PanelMore Key="wall"&gt; &lt;Grid&gt;…các hàng…&lt;/Grid&gt; &lt;/qp:PanelMore&gt;
    /// </code>
    /// Con viết trong XAML được gom vào một khối thân (ẩn / hiện cả khối) — Visibility riêng của từng con (vd. chỉ khi sửa) vẫn giữ nguyên.
    /// </summary>
    public sealed class PanelMore : StackPanel
    {
        private readonly StackPanel _body = new StackPanel();
        private bool _built;
        private FrameworkElement? _header;

        /// <summary>Mã loại panel (wall, door, room…) — khóa nhớ đóng / mở.</summary>
        public string Key { get; set; } = string.Empty;

        /// <summary>Tên khối (mặc định "Nâng cao").</summary>
        public string Title { get; set; } = "Nâng cao";

        /// <summary>Các khối cùng nhóm trong một panel: mỗi lúc chỉ mở MỘT (bảng không dài quá màn hình). Rỗng = độc lập.</summary>
        public string Group { get; set; } = string.Empty;

        public bool IsOpen { get; private set; }

        /// <summary>Vừa mở / gập.</summary>
        public event EventHandler? OpenChanged;

        /// <summary>Mở / gập từ code, nhớ như người dùng bấm.</summary>
        public void SetOpen(bool open)
        {
            if (_header != null)
            {
                Collapse.SetOpen(_header, open);
            }
        }

        /// <summary>Khóa ToolState của một loại panel.</summary>
        public static string StateKey(string key) => "panel." + (key ?? string.Empty) + ".more";

        protected override void OnInitialized(EventArgs e)
        {
            base.OnInitialized(e);
            if (_built)
            {
                return;
            }

            _built = true;
            var children = new List<UIElement>();
            foreach (UIElement child in Children)
            {
                children.Add(child);
            }

            Children.Clear();
            foreach (UIElement child in children)
            {
                _body.Children.Add(child);
            }

            FrameworkElement header = Collapse.Header(StateKey(Key), Title, false,
                open =>
                {
                    _body.Visibility = open ? Visibility.Visible : Visibility.Collapsed;
                    IsOpen = open;
                    if (open && Group.Length > 0 && Parent is Panel siblings)
                    {
                        foreach (UIElement child in siblings.Children)
                        {
                            if (child is PanelMore other && !ReferenceEquals(other, this) && other.Group == Group)
                            {
                                other.SetOpen(false);
                            }
                        }
                    }

                    OpenChanged?.Invoke(this, EventArgs.Empty);
                    if (open && IsLoaded)
                    {
                        KeepOnScreen();
                    }
                });
            _header = header;
            header.Margin = new Thickness(0, 4, 0, 2);
            Children.Add(header);
            Children.Add(_body);
        }

        /// <summary>
        /// Mở "Nâng cao" làm bảng cao thêm: đáy bảng ra ngoài màn hình (người dùng kéo bảng xuống thấp) → đẩy bảng lên VỪA đủ. Ngoài lúc này bảng không tự dời
        /// (AGENTS.md mục 18 — mini panel đứng yên).
        /// </summary>
        private void KeepOnScreen()
        {
            Dispatcher.BeginInvoke(new Action(() =>
            {
                Window? window = Window.GetWindow(this);
                if (window == null || !window.IsVisible)
                {
                    return;
                }

                Rect area = SystemParameters.WorkArea;
                double overflow = window.Top + window.ActualHeight - area.Bottom;
                if (overflow > 0)
                {
                    window.Top = Math.Max(area.Top, window.Top - overflow);
                }
            }), System.Windows.Threading.DispatcherPriority.Loaded);
        }
    }
}
