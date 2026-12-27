using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

namespace TPArch.UI.Behaviors
{
    /// <summary>
    /// Nhớ nhóm nào đang thu gọn / mở trên palette, giữ qua các lần mở AutoCAD.
    /// Dùng: &lt;Expander Style="{StaticResource Tpa.Section}" b:ExpanderMemory.Key="settings.materials" ...&gt;
    /// Lưu tại %LocalAppData%\TP-Arch\ui-state.txt (mỗi dòng "khóa=0|1"). Lỗi đọc / ghi file thì bỏ qua (chỉ mất phần nhớ).
    /// </summary>
    public static class ExpanderMemory
    {
        public static readonly DependencyProperty KeyProperty = DependencyProperty.RegisterAttached(
            "Key",
            typeof(string),
            typeof(ExpanderMemory),
            new PropertyMetadata(null, OnKeyChanged));

        private static readonly string FilePath = TPArch.Core.Persistence.TpaFolder.IsDevHome
            ? Path.Combine(TPArch.Core.Persistence.TpaFolder.LocalFolder, "ui-state.txt")
            : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "TP-Arch", "ui-state.txt");

        private static Dictionary<string, bool>? _state;

        public static string? GetKey(DependencyObject element) => (string?)element.GetValue(KeyProperty);

        public static void SetKey(DependencyObject element, string? value) => element.SetValue(KeyProperty, value);

        private static Dictionary<string, bool> State => _state ??= Load();

        private static void OnKeyChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            if (!(d is Expander expander) || !(e.NewValue is string key) || key.Length == 0)
            {
                return;
            }

            if (State.TryGetValue(key, out bool expanded))
            {
                expander.IsExpanded = expanded;
            }

            expander.Expanded += (sender, args) => Remember(key, true);
            expander.Collapsed += (sender, args) => Remember(key, false);
        }

        private static void Remember(string key, bool expanded)
        {
            if (State.TryGetValue(key, out bool old) && old == expanded)
            {
                return;
            }

            State[key] = expanded;
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
                File.WriteAllLines(FilePath, State.Select(kv => kv.Key + "=" + (kv.Value ? "1" : "0")));
            }
            catch (Exception)
            {
                // Không ghi được (quyền, ổ đầy...): chỉ mất phần nhớ trạng thái.
            }
        }

        private static Dictionary<string, bool> Load()
        {
            var state = new Dictionary<string, bool>(StringComparer.Ordinal);
            try
            {
                if (File.Exists(FilePath))
                {
                    foreach (string line in File.ReadAllLines(FilePath))
                    {
                        int eq = line.LastIndexOf('=');
                        if (eq > 0)
                        {
                            state[line.Substring(0, eq)] = line.Substring(eq + 1).Trim() == "1";
                        }
                    }
                }
            }
            catch (Exception)
            {
                // File hỏng: bắt đầu lại từ trạng thái mặc định (mở hết).
            }

            return state;
        }
    }
}
