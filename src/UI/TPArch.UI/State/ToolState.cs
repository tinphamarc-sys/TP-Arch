using System;
using System.IO;
using System.Text;
using TPArch.Core.Persistence;

namespace TPArch.UI.State
{
    /// <summary>
    /// Thiết lập người dùng trên máy — %AppData%\TPArch\state.json (nguyên tắc giao diện 22): mọi lựa chọn nhỏ (đường vẽ tường, bước nhảy, cửa lần trước,
    /// kiểu đang chọn, đồ nội thất…) ghi NGAY khi đổi, đọc lại khi mở AutoCAD. Nằm ngoài thư mục cài → cập nhật tool không mất. Ghi = đọc file → gộp khóa vừa
    /// đổi → ghi (hai AutoCAD cùng mở không xóa thiết lập của nhau). Lỗi đọc / ghi chỉ làm mất phần nhớ, không báo lỗi.
    /// </summary>
    public static class ToolState
    {
        private static readonly object Gate = new object();
        private static UserState? _current;

        // Đổi thư mục TP Arch (tab Thiết lập) → đọc lại state.json của thư mục mới ở lần hỏi sau (ADR-0031).
        static ToolState() => TPArch.Core.Persistence.TpaFolder.Changed += () => { lock (Gate) { _current = null; } };

        public static string FilePath =>
            TPArch.Core.Persistence.TpaFolder.SettingsFile("state.json");

        private static UserState Current
        {
            get
            {
                lock (Gate)
                {
                    return _current ??= ReadDisk();
                }
            }
        }

        public static string GetString(string key, string fallback = "") => Current.GetString(key, fallback);

        public static double GetNumber(string key, double fallback) => Current.GetNumber(key, fallback);

        public static bool GetFlag(string key, bool fallback) => Current.GetFlag(key, fallback);

        public static T? GetObject<T>(string key)
            where T : class => Current.GetObject<T>(key);

        public static void SetString(string key, string? value) => Update(s => s.SetString(key, value));

        public static void SetNumber(string key, double value) => Update(s => s.SetNumber(key, value));

        public static void SetFlag(string key, bool value) => Update(s => s.SetFlag(key, value));

        public static void SetObject<T>(string key, T? value)
            where T : class => Update(s => s.SetObject(key, value));

        /// <summary>Xóa mọi khóa bắt đầu bằng <paramref name="prefix"/> (vd. "hints." — hiện lại mọi gợi ý).</summary>
        public static void RemoveWhere(string prefix) => Update(s => s.RemovePrefix(prefix) > 0);

        private static void Update(Func<UserState, bool> change)
        {
            lock (Gate)
            {
                if (!change(Current))
                {
                    return;
                }

                try
                {
                    UserState disk = ReadDisk();
                    change(disk);
                    Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
                    File.WriteAllText(FilePath, disk.Serialize(), new UTF8Encoding(false));
                    _current = disk;
                }
                catch (Exception)
                {
                    // Không ghi được (quyền / ổ đĩa): vẫn dùng giá trị mới trong phiên này.
                }
            }
        }

        private static UserState ReadDisk()
        {
            try
            {
                return UserState.Deserialize(File.Exists(FilePath) ? File.ReadAllText(FilePath, Encoding.UTF8) : null);
            }
            catch (Exception)
            {
                return new UserState();
            }
        }
    }
}
