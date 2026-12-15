using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;

namespace TPArch.UI.Controls
{
    /// <summary>
    /// Nút lệnh kiểu C chỉ SÁNG CAM khi đang được dùng (người dùng 15/12, lượt 2: "toàn bộ nút cam sáng lên … chỉ sáng khi nào nút đó đang được sử dụng / chọn").
    /// Host báo lệnh TPA_* đang chạy (<see cref="SetRunning"/> — sự kiện CommandWillStart / Ended, chỉ ghi tên, không đọc bản vẽ); nút gắn
    /// <c>c:TileLight.Command="TPA_…"</c> (XAML) hoặc <see cref="SetCommand"/> (CommandBar) tự bật <see cref="IsLitProperty"/> khi lệnh của nó đang chạy.
    /// Style <c>Tpa.CommandTile</c> đổi nền + viền cam theo <see cref="IsLitProperty"/>. Không gọi AutoCAD.
    /// </summary>
    public static class TileLight
    {
        public static readonly DependencyProperty CommandProperty = DependencyProperty.RegisterAttached(
            "Command", typeof(string), typeof(TileLight), new PropertyMetadata(null, OnCommandChanged));

        public static readonly DependencyProperty IsLitProperty = DependencyProperty.RegisterAttached(
            "IsLit", typeof(bool), typeof(TileLight), new PropertyMetadata(false));

        private static readonly HashSet<string> Running = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private static readonly List<WeakReference<FrameworkElement>> Tiles = new List<WeakReference<FrameworkElement>>();

        /// <summary>Lệnh đang chạy đổi.</summary>
        public static event EventHandler? Changed;

        public static string? GetCommand(DependencyObject element) => (string?)element.GetValue(CommandProperty);

        public static void SetCommand(DependencyObject element, string? value) => element.SetValue(CommandProperty, value);

        public static bool GetIsLit(DependencyObject element) => (bool)element.GetValue(IsLitProperty);

        public static void SetIsLit(DependencyObject element, bool value) => element.SetValue(IsLitProperty, value);

        /// <summary>Lệnh <paramref name="command"/> đang chạy?</summary>
        public static bool IsRunning(string? command) => !string.IsNullOrWhiteSpace(command) && Running.Contains(Normalize(command!));

        /// <summary>Host báo một lệnh bắt đầu (<paramref name="on"/> = true) / xong, hủy, lỗi (false). Gọi trên luồng giao diện.</summary>
        public static void SetRunning(string? command, bool on)
        {
            if (string.IsNullOrWhiteSpace(command))
            {
                return;
            }

            string name = Normalize(command!);
            bool changed = on ? Running.Add(name) : Running.Remove(name);
            if (changed)
            {
                Refresh();
            }
        }

        /// <summary>Đổi bản vẽ / mọi lệnh đã xong → tắt hết.</summary>
        public static void Clear()
        {
            if (Running.Count > 0)
            {
                Running.Clear();
                Refresh();
            }
        }

        /// <summary>"_TPA_WALL_DRAW" / "tpa_wall_draw" → "TPA_WALL_DRAW".</summary>
        public static string Normalize(string command) => command.Trim().TrimStart('_', '.', '-', '\'').ToUpperInvariant();

        private static void OnCommandChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            if (d is FrameworkElement element)
            {
                if (!Tiles.Any(w => w.TryGetTarget(out FrameworkElement? t) && ReferenceEquals(t, element)))
                {
                    Tiles.Add(new WeakReference<FrameworkElement>(element));
                }

                Update(element);
            }
        }

        private static void Refresh()
        {
            Tiles.RemoveAll(w => !w.TryGetTarget(out _));
            foreach (WeakReference<FrameworkElement> weak in Tiles.ToList())
            {
                if (weak.TryGetTarget(out FrameworkElement? element))
                {
                    if (element.Dispatcher.CheckAccess())
                    {
                        Update(element);
                    }
                    else
                    {
                        element.Dispatcher.BeginInvoke(new Action(() => Update(element)));
                    }
                }
            }

            Changed?.Invoke(null, EventArgs.Empty);
        }

        private static void Update(FrameworkElement element) => SetIsLit(element, IsRunning(GetCommand(element)));
    }
}
