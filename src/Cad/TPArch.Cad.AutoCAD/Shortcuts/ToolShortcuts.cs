using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Autodesk.AutoCAD.DatabaseServices;
using TPArch.Core.Shortcuts;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

namespace TPArch.Cad.AutoCAD.Shortcuts
{
    /// <summary>
    /// Phím tắt người dùng (spec docs/specs/ui/shortcuts.md): đọc / ghi %AppData%\TPArch\shortcuts.json (Core <see cref="ShortcutSet"/>), ghi gõ tắt vào
    /// acad.pgp (khối riêng TP-Arch ở cuối file, phần của AutoCAD giữ nguyên byte) rồi nạp lại (RE-INIT 16). Lệnh vẽ đọc phím trong lệnh qua <see cref="KeyOf"/>.
    /// </summary>
    public static class ToolShortcuts
    {
        private static ShortcutSet? _current;

        static ToolShortcuts() => TPArch.Core.Persistence.TpaFolder.Changed += () => _current = null; // đổi thư mục TP Arch → đọc lại (gõ tắt acad.pgp ghi lại ở lần mở AutoCAD sau)

        public static string FilePath =>
            TPArch.Core.Persistence.TpaFolder.SettingsFile("shortcuts.json");

        /// <summary>Bộ phím tắt đang dùng (đọc file lần đầu; chưa có file → mặc định).</summary>
        public static ShortcutSet Current
        {
            get
            {
                if (_current is null)
                {
                    try
                    {
                        _current = ShortcutRules.Deserialize(File.Exists(FilePath) ? File.ReadAllText(FilePath, Encoding.UTF8) : null);
                    }
                    catch (Exception)
                    {
                        _current = ShortcutRules.Defaults();
                    }
                }

                return _current;
            }
        }

        /// <summary>Phím đổi (bảng Phím tắt vừa lưu).</summary>
        public static event EventHandler? Changed;

        /// <summary>Phím một chạm của thao tác trong lệnh → mã VK (0 = không có).</summary>
        public static int KeyOf(string action) => ShortcutRules.VirtualKey(ShortcutRules.KeyOf(Current, action));

        /// <summary>Tên phím để hiện ("F", "Tab").</summary>
        public static string KeyName(string action) => ShortcutRules.KeyOf(Current, action);

        /// <summary>Lưu bộ mới: file json + acad.pgp. Trả về lời báo lỗi ghi acad.pgp (rỗng = ổn).</summary>
        public static string Save(ShortcutSet set)
        {
            if (set is null)
            {
                throw new ArgumentNullException(nameof(set));
            }

            Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
            File.WriteAllText(FilePath, ShortcutRules.Serialize(set), new UTF8Encoding(false));
            _current = set.Clone();
            string message = ApplyPgp(_current);
            Changed?.Invoke(null, EventArgs.Empty);
            return message;
        }

        /// <summary>
        /// Lúc khởi động: máy chưa có shortcuts.json → tạo bộ mặc định; khối TP-Arch trong acad.pgp khác bộ đang dùng (máy mới, vừa nạp hồ sơ dự án)
        /// → ghi lại. Trả về true nếu vừa ghi acad.pgp.
        /// </summary>
        public static bool SyncOnStartup(out string message)
        {
            message = string.Empty;
            try
            {
                if (!File.Exists(FilePath))
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
                    File.WriteAllText(FilePath, ShortcutRules.Serialize(Current), new UTF8Encoding(false));
                }

                if (TPArch.Core.Persistence.TpaFolder.IsDevHome)
                {
                    return false; // AutoCAD thử dùng chung acad.pgp thật — chỉ đọc
                }

                string? pgp = FindPgp();
                if (pgp is null)
                {
                    message = "không tìm thấy acad.pgp — gõ tắt TP-Arch chưa dùng được.";
                    return false;
                }

                string text = File.ReadAllText(pgp, Latin1);
                if (string.Equals(ShortcutRules.MergePgp(text, Current.Aliases), text, StringComparison.Ordinal))
                {
                    return false;
                }

                message = ApplyPgp(Current);
                return message.Length == 0;
            }
            catch (Exception ex)
            {
                message = ex.Message;
                return false;
            }
        }

        /// <summary>Gõ tắt sẵn có của AutoCAD (acad.pgp ngoài khối TP-Arch) — để cảnh báo trùng.</summary>
        public static IReadOnlyDictionary<string, string> AcadAliases()
        {
            try
            {
                string? pgp = FindPgp();
                return pgp is null ? new Dictionary<string, string>() : ShortcutRules.ParsePgp(File.ReadAllText(pgp, Latin1));
            }
            catch (Exception)
            {
                return new Dictionary<string, string>();
            }
        }

        // Latin-1 ánh xạ 1 byte ↔ 1 ký tự: đọc rồi ghi lại giữ nguyên mọi byte phần của AutoCAD dù file ANSI hay UTF-8.
        private static Encoding Latin1 => Encoding.GetEncoding(28591);

        private static string ApplyPgp(ShortcutSet set)
        {
            if (TPArch.Core.Persistence.TpaFolder.IsDevHome)
            {
                return string.Empty; // AutoCAD thử: không ghi acad.pgp thật
            }

            try
            {
                string? pgp = FindPgp();
                if (pgp is null)
                {
                    return "không tìm thấy acad.pgp.";
                }

                string text = File.ReadAllText(pgp, Latin1);
                string merged = ShortcutRules.MergePgp(text, set.Aliases);
                if (!string.Equals(merged, text, StringComparison.Ordinal))
                {
                    File.WriteAllText(pgp, merged, Latin1);
                }

                AcApp.SetSystemVariable("RE-INIT", 16); // nạp lại acad.pgp
                return string.Empty;
            }
            catch (Exception ex)
            {
                return $"không ghi được acad.pgp ({ex.Message}).";
            }
        }

        private static string? FindPgp()
        {
            try
            {
                string path = HostApplicationServices.Current.FindFile("acad.pgp", HostApplicationServices.WorkingDatabase, FindFileHint.Default);
                return string.IsNullOrEmpty(path) || !File.Exists(path) ? null : path;
            }
            catch (Exception)
            {
                return null;
            }
        }
    }
}
