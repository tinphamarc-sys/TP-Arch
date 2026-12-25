using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Threading;
using TPArch.UI.Controls;
using TPArch.UI.Themes;

namespace TPArch.UI.Shell
{
    /// <summary>Một ô của hàng "vẽ ngay" (<see cref="QuickStrip"/>): mã kiểu, chữ ngắn, chú thích rê chuột, hình nhỏ.</summary>
    public sealed class QuickStripItem
    {
        /// <param name="look">Mọi thứ hình phụ thuộc (bề dày, mẫu hatch…) — đổi thì ô dựng lại.</param>
        public QuickStripItem(string id, string label, string tip, string look, Func<FrameworkElement> picture)
        {
            Id = id ?? throw new ArgumentNullException(nameof(id));
            Label = label ?? string.Empty;
            Tip = tip ?? string.Empty;
            Look = look ?? string.Empty;
            Picture = picture ?? throw new ArgumentNullException(nameof(picture));
        }

        public string Id { get; }

        public string Label { get; }

        public string Tip { get; }

        public string Look { get; }

        public Func<FrameworkElement> Picture { get; }

        /// <summary>Ô này đang bật, bất kể kiểu đang dùng là gì — trần có cả giật cấp lẫn khe rèm thì hai ô cùng sáng.</summary>
        public bool IsOn { get; set; }

        internal string Signature => string.Join("|", Id, Label, Tip, Look);
    }

    /// <summary>
    /// Hàng "vẽ ngay" dưới các nút của một nhóm (24/12, spec docs/specs/ui/picture-tabs.md): ô hình nhỏ của những kiểu hay dùng (T110, D1, Giường 1m8…); bấm = chọn kiểu đó rồi vẽ
    /// luôn, đang vẽ thì chỉ đổi kiểu. Một hàng, số ô theo bề ngang palette; thứ tự ô đứng yên. Nạp lúc rảnh, chỉ khi tab đang thấy (AGENTS.md mục 33).
    /// </summary>
    public sealed class QuickStrip : UserControl
    {
        private readonly string _command;
        private readonly Func<(IReadOnlyList<QuickStripItem> Items, string CurrentId)> _load;
        private readonly Action<string> _use;
        private readonly OneRowPanel _row = new OneRowPanel();
        private readonly Dictionary<string, Button> _tiles = new Dictionary<string, Button>(StringComparer.Ordinal);
        private string _signature = string.Empty;
        private bool _dirty = true;
        private bool _scheduled;
        private bool _running;

        /// <param name="command">Lệnh vẽ của nhóm — lệnh xong thì nạp lại (kiểu dùng gần đây đổi).</param>
        /// <param name="load">Đọc các ô + kiểu đang dùng.</param>
        /// <param name="use">Bấm ô (mã kiểu).</param>
        public QuickStrip(string command, Func<(IReadOnlyList<QuickStripItem> Items, string CurrentId)> load, Action<string> use)
        {
            _command = command ?? throw new ArgumentNullException(nameof(command));
            _load = load ?? throw new ArgumentNullException(nameof(load));
            _use = use ?? throw new ArgumentNullException(nameof(use));
            Focusable = false;
            Content = _row;
            IsVisibleChanged += (sender, args) => Schedule();
            TileLight.Changed += OnRunningChanged;
            TpaPalette.Changed += (sender, args) =>
            {
                _signature = string.Empty; // hình nhỏ vẽ bằng màu lúc dựng → đổi giao diện thì dựng lại
                Reload();
            };
        }

        /// <summary>Danh sách kiểu / kiểu đang dùng đổi.</summary>
        public void Reload()
        {
            _dirty = true;
            Schedule();
        }

        private void OnRunningChanged(object? sender, EventArgs e)
        {
            bool running = TileLight.IsRunning(_command);
            if (_running != running)
            {
                _running = running;
                Reload(); // vào lệnh: ô đang dùng đổi; xong lệnh: danh sách dùng gần đây đổi
            }
        }

        private void Schedule()
        {
            if (!_dirty || _scheduled || !IsVisible)
            {
                return;
            }

            _scheduled = true;
            Dispatcher.BeginInvoke(DispatcherPriority.ContextIdle, new Action(() =>
            {
                _scheduled = false;
                _dirty = false;
                Load();
            }));
        }

        private void Load()
        {
            IReadOnlyList<QuickStripItem> items;
            string current;
            try
            {
                (items, current) = _load();
            }
            catch (Exception)
            {
                (items, current) = (Array.Empty<QuickStripItem>(), string.Empty); // đọc kiểu lỗi: bỏ hàng ô, nút lệnh phía trên vẫn dùng được
            }

            string signature = string.Join("\n", items.Select(i => i.Signature));
            if (signature != _signature)
            {
                _signature = signature;
                _tiles.Clear();
                _row.Children.Clear();
                foreach (QuickStripItem item in items)
                {
                    Button tile = Tile(item);
                    _tiles[item.Id] = tile;
                    _row.Children.Add(tile);
                }
            }

            foreach (QuickStripItem item in items)
            {
                _tiles[item.Id].Tag = item.IsOn || string.Equals(item.Id, current, StringComparison.Ordinal);
            }
        }

        private Button Tile(QuickStripItem item)
        {
            FrameworkElement picture = item.Picture();
            picture.Width = 40;
            picture.Height = 22;
            picture.HorizontalAlignment = HorizontalAlignment.Center;
            var label = new TextBlock { Text = item.Label, HorizontalAlignment = HorizontalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis, Margin = new Thickness(0, 3, 0, 0) };
            label.SetResourceReference(TextBlock.FontSizeProperty, "Tpa.Size.Label");
            var content = new StackPanel();
            content.Children.Add(picture);
            content.Children.Add(label);
            var tile = new Button { Content = content, ToolTip = item.Tip };
            AutomationProperties.SetName(tile, item.Label);
            tile.SetResourceReference(StyleProperty, "Tpa.StripTile");
            tile.Click += (sender, args) => _use(item.Id);
            return tile;
        }

        /// <summary>Một hàng cột đều nhau; ô không đủ chỗ thì ẩn (kéo rộng palette là hiện thêm).</summary>
        private sealed class OneRowPanel : Panel
        {
            private const double MinColumn = 50;

            private static int Columns(double width) => double.IsInfinity(width) || double.IsNaN(width) ? 8 : Math.Max(1, (int)Math.Floor(width / MinColumn));

            protected override Size MeasureOverride(Size availableSize)
            {
                int columns = Columns(availableSize.Width);
                double column = double.IsInfinity(availableSize.Width) ? MinColumn : availableSize.Width / columns;
                double height = 0;
                for (int i = 0; i < InternalChildren.Count; i++)
                {
                    InternalChildren[i].Measure(i < columns ? new Size(column, double.PositiveInfinity) : new Size(0, 0));
                    height = i < columns ? Math.Max(height, InternalChildren[i].DesiredSize.Height) : height;
                }

                return new Size(double.IsInfinity(availableSize.Width) ? column * columns : availableSize.Width, height);
            }

            protected override Size ArrangeOverride(Size finalSize)
            {
                int columns = Columns(finalSize.Width);
                double column = finalSize.Width / columns;
                for (int i = 0; i < InternalChildren.Count; i++)
                {
                    InternalChildren[i].Arrange(i < columns ? new Rect(i * column, 0, column, finalSize.Height) : new Rect(0, 0, 0, 0));
                }

                return finalSize;
            }
        }
    }
}
