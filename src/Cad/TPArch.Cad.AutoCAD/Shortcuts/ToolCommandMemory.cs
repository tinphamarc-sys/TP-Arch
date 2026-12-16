using System;
using System.IO;
using System.Text;
using TPArch.Core.Shortcuts;

namespace TPArch.Cad.AutoCAD.Shortcuts
{
    /// <summary>
    /// Thiết lập riêng của từng lệnh sửa theo nhịp AutoCAD (bán kính FILLET, khoảng vát, khoảng OFFSET, số cột / hàng ARRAY…) — %AppData%\TPArch\commands.json
    /// (Core <see cref="CommandMemory"/>). Lệnh đọc số đã nhớ và dùng luôn; người dùng đổi bằng phím trong lệnh → <see cref="Set"/> ghi file ngay (AGENTS.md mục 21).
    /// </summary>
    public static class ToolCommandMemory
    {
        private static CommandMemory? _current;

        static ToolCommandMemory() => TPArch.Core.Persistence.TpaFolder.Changed += () => _current = null; // đổi thư mục TP Arch → đọc lại

        public static string FilePath =>
            TPArch.Core.Persistence.TpaFolder.SettingsFile("commands.json");

        public static CommandMemory Current
        {
            get
            {
                if (_current is null)
                {
                    try
                    {
                        _current = CommandMemory.Deserialize(File.Exists(FilePath) ? File.ReadAllText(FilePath, Encoding.UTF8) : null);
                    }
                    catch (Exception)
                    {
                        _current = new CommandMemory();
                    }
                }

                return _current;
            }
        }

        public static double Get(string key) => Current.Get(key);

        /// <summary>Nhớ số mới và ghi file (lỗi ghi → chỉ nhớ trong phiên).</summary>
        public static void Set(string key, double value)
        {
            if (!Current.Set(key, value))
            {
                return;
            }

            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
                File.WriteAllText(FilePath, Current.Serialize(), new UTF8Encoding(false));
            }
            catch (Exception)
            {
                // Không ghi được (quyền / ổ đĩa): vẫn dùng số mới trong phiên này.
            }
        }
    }
}
