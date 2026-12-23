using System;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using TPArch.UI.Themes;

namespace TPArch.UI.QuickPanel
{
    /// <summary>
    /// Ô gõ số đặt ĐÈ lên số của dim tạm trên bản vẽ (R2f, như Revit): Enter = áp, Tab = sang dim kế, Esc / bấm ra ngoài = thôi.
    /// Cửa sổ WPF không viền, chủ = cửa sổ AutoCAD; chỉ một ô mở cùng lúc.
    /// Dùng chung mọi module (tường, cửa, hốc, đồ nội thất — chuyển từ module Tường 23/12); mở hộp chờ qua <see cref="ShowModal"/> (lớp AutoCAD gán lúc nạp module).
    /// </summary>
    public static class DimInputBox
    {
        private static Window? _window;
        private static TextBox? _box;
        private static Action<double>? _commit;
        private static Action? _next;
        private static Action? _closed;
        private static bool _closing;

        /// <summary>Mở cửa sổ và chờ tới khi đóng (AutoCAD: <c>Application.ShowModalWindow</c>, không để AutoCAD nhớ chỗ của hộp). Null → <c>ShowDialog</c>.</summary>
        public static Action<Window>? ShowModal { get; set; }

        public static bool IsOpen => _window != null;

        /// <param name="screenX">Tâm ô (pixel màn hình).</param>
        public static void Show(IntPtr owner, double screenX, double screenY, string value, Action<double> commit, Action next, Action closed)
        {
            Close();
            _commit = commit;
            _next = next;
            _closed = closed;

            var box = new TextBox
            {
                Text = value ?? string.Empty,
                MinWidth = 64,
                FontFamily = new FontFamily("Consolas"),
                FontSize = 13,
                Background = Brushes.Transparent,
                Foreground = TpaPalette.Text,
                CaretBrush = TpaPalette.Accent,
                BorderThickness = new Thickness(0),
                Padding = new Thickness(6, 3, 6, 3),
                HorizontalContentAlignment = HorizontalAlignment.Center,
            };
            box.PreviewKeyDown += OnKeyDown;
            var frame = new Border
            {
                Background = TpaPalette.Background,
                BorderBrush = TpaPalette.Accent,
                BorderThickness = new Thickness(1.5),
                CornerRadius = new CornerRadius(4),
                Child = box,
            };
            var window = new Window
            {
                WindowStyle = WindowStyle.None,
                AllowsTransparency = true,
                Background = Brushes.Transparent,
                ResizeMode = ResizeMode.NoResize,
                ShowInTaskbar = false,
                SizeToContent = SizeToContent.WidthAndHeight,
                Left = -10000,
                Top = -10000,
                Content = frame,
                Title = "TP-Arch",
            };
            if (owner != IntPtr.Zero)
            {
                new WindowInteropHelper(window).Owner = owner;
            }

            // Chỉ đóng khi người dùng bấm ra ngoài SAU khi ô đã thật sự nhận focus — lúc vừa hiện, AutoCAD có thể giành lại focus một nhịp làm ô
            // tắt ngay (lỗi 28/10: Tab mở ô rồi ô biến mất).
            bool ready = false;
            DateTime shownAt = DateTime.UtcNow;
            window.Activated += (sender, args) => ready = true;
            window.Deactivated += (sender, args) =>
            {
                if (!ready)
                {
                    return;
                }

                if (DateTime.UtcNow - shownAt < TimeSpan.FromMilliseconds(400))
                {
                    // AutoCAD giành lại focus ngay sau khi ô hiện (phím Tab vừa xử lý xong) → lấy lại focus, không đóng.
                    window.Dispatcher.BeginInvoke(new Action(() =>
                    {
                        if (ReferenceEquals(_window, window))
                        {
                            window.Activate();
                            box.Focus();
                            Keyboard.Focus(box);
                        }
                    }));
                    return;
                }

                Close();
            };
            _window = window;
            _box = box;
            window.Show();
            window.UpdateLayout();
            Matrix fromDevice = PresentationSource.FromVisual(window)?.CompositionTarget?.TransformFromDevice ?? Matrix.Identity;
            Point at = fromDevice.Transform(new Point(screenX, screenY));
            window.Left = at.X - (window.ActualWidth / 2);
            window.Top = at.Y - (window.ActualHeight / 2);
            window.Activate();
            box.Focus();
            Keyboard.Focus(box);
            box.SelectAll();
        }

        /// <summary>
        /// Hỏi một số ngay trên bản vẽ (trong lệnh, chờ tới khi xong): ô đè lên điểm màn hình (pixel) <paramref name="screenX"/>, <paramref name="screenY"/>.
        /// Enter = (giá trị, false); Tab = (null, true) — đổi sang dim kế; Esc / bấm ra ngoài = (null, false).
        /// </summary>
        public static (double? Value, bool Next) Ask(double screenX, double screenY, string value)
        {
            Close();
            double? result = null;
            bool next = false;
            bool closing = false;
            var box = new TextBox
            {
                Text = value ?? string.Empty,
                MinWidth = 64,
                FontFamily = new FontFamily("Consolas"),
                FontSize = 13,
                Background = Brushes.Transparent,
                Foreground = TpaPalette.Text,
                CaretBrush = TpaPalette.Accent,
                BorderThickness = new Thickness(0),
                Padding = new Thickness(6, 3, 6, 3),
                HorizontalContentAlignment = HorizontalAlignment.Center,
            };
            var window = new Window
            {
                WindowStyle = WindowStyle.None,
                AllowsTransparency = true,
                Background = Brushes.Transparent,
                ResizeMode = ResizeMode.NoResize,
                ShowInTaskbar = false,
                SizeToContent = SizeToContent.WidthAndHeight,
                WindowStartupLocation = WindowStartupLocation.Manual,
                Left = screenX / SystemScale(),
                Top = screenY / SystemScale(),
                Title = "TP-Arch",
                Content = new Border
                {
                    Background = TpaPalette.Background,
                    BorderBrush = TpaPalette.Accent,
                    BorderThickness = new Thickness(1.5),
                    CornerRadius = new CornerRadius(4),
                    Child = box,
                },
            };
            void Finish()
            {
                if (!closing)
                {
                    closing = true;
                    window.Close();
                }
            }

            box.PreviewKeyDown += (sender, e) =>
            {
                if (e.Key == Key.Enter)
                {
                    e.Handled = true;
                    string text = box.Text.Trim().Replace(',', '.');
                    if (double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out double parsed) && parsed >= 0)
                    {
                        result = parsed;
                        Finish();
                    }
                    else
                    {
                        box.SelectAll();
                    }
                }
                else if (e.Key == Key.Tab)
                {
                    e.Handled = true;
                    next = true;
                    Finish();
                }
                else if (e.Key == Key.Escape)
                {
                    e.Handled = true;
                    Finish();
                }
            };
            window.Loaded += (sender, e) =>
            {
                CenterOn(window, screenX, screenY);
                box.Focus();
                Keyboard.Focus(box);
                box.SelectAll();
            };

            // AutoCAD có thể dời cửa sổ hộp thoại SAU Loaded → đặt lại khi đã vẽ xong (lỗi 28/10: ô số nhảy lên góc trên trái).
            window.ContentRendered += (sender, e) => CenterOn(window, screenX, screenY);
            bool ready = false;
            window.Activated += (sender, e) => ready = true;
            window.Deactivated += (sender, e) =>
            {
                if (ready)
                {
                    Finish();
                }
            };

            // persistSizeAndPosition = false: KHÔNG để AutoCAD nhớ / khôi phục chỗ của hộp này (mọi "Window" chung một khóa nhớ → lần sau ô bị
            // đặt về chỗ cũ / góc màn hình, đè lên vị trí dim vừa tính).
            if (ShowModal is null)
            {
                window.ShowDialog();
            }
            else
            {
                ShowModal(window);
            }

            QuickPanelWindow.FocusDrawing();
            return (result, next);
        }

        /// <summary>Đặt tâm cửa sổ vào điểm màn hình (pixel) — đổi pixel → DIP theo màn hình của chính cửa sổ.</summary>
        private static void CenterOn(Window window, double screenX, double screenY)
        {
            Matrix fromDevice = PresentationSource.FromVisual(window)?.CompositionTarget?.TransformFromDevice ?? Matrix.Identity;
            Point at = fromDevice.Transform(new Point(screenX, screenY));
            double left = at.X - (window.ActualWidth / 2);
            double top = at.Y - (window.ActualHeight / 2);
            if (Math.Abs(window.Left - left) > 0.5 || Math.Abs(window.Top - top) > 0.5)
            {
                window.Left = left;
                window.Top = top;
            }
        }

        /// <summary>Tỷ lệ DPI hệ thống (pixel / DIP) — để chỗ đặt ban đầu đã gần đúng trước khi cửa sổ có PresentationSource.</summary>
        private static double SystemScale()
        {
            try
            {
                uint dpi = GetDpiForSystem();
                return dpi > 0 ? dpi / 96.0 : 1;
            }
            catch (EntryPointNotFoundException)
            {
                return 1;
            }
        }

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern uint GetDpiForSystem();

        public static void Close()
        {
            if (_window is null || _closing)
            {
                return;
            }

            _closing = true;
            Window window = _window;
            Action? closed = _closed;
            _window = null;
            _box = null;
            _commit = null;
            _next = null;
            _closed = null;
            try
            {
                window.Close();
            }
            catch (InvalidOperationException)
            {
                // Đang đóng.
            }

            _closing = false;
            closed?.Invoke();
        }

        private static void OnKeyDown(object sender, KeyEventArgs e)
        {
            switch (e.Key)
            {
                case Key.Enter:
                    e.Handled = true;
                    string text = (_box?.Text ?? string.Empty).Trim().Replace(',', '.');
                    Action<double>? commit = _commit;
                    if (double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out double value) && value >= 0)
                    {
                        Close();
                        QuickPanelWindow.FocusDrawing();
                        commit?.Invoke(value);
                    }
                    else
                    {
                        _box?.SelectAll();
                    }

                    break;

                case Key.Tab:
                    e.Handled = true;
                    Action? next = _next;
                    Close();
                    next?.Invoke();
                    break;

                case Key.Escape:
                    e.Handled = true;
                    Close();
                    QuickPanelWindow.FocusDrawing();
                    break;
            }
        }
    }
}
