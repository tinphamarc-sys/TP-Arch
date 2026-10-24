using System;
using System.IO;
using System.Runtime.Serialization;
using System.Text;
using TPArch.Core.Persistence;

namespace TPArch.UI.Shell
{
    /// <summary>Trạng thái khung palette theo người dùng (%AppData%\TPArch\ui.json): chế độ sáng / tối, tab đang mở.</summary>
    [DataContract]
    public sealed class ShellPreferences
    {
        /// <summary>"dark" / "light"; rỗng = theo theme AutoCAD (COLORTHEME).</summary>
        [DataMember(Name = "theme", Order = 1)]
        public string Theme { get; set; } = string.Empty;

        [DataMember(Name = "lastTab", Order = 2)]
        public string LastTab { get; set; } = string.Empty;

        public static string FilePath =>
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "TPArch", "ui.json");

        public static ShellPreferences Load()
        {
            try
            {
                if (File.Exists(FilePath))
                {
                    ShellPreferences loaded = JsonCodec.Deserialize<ShellPreferences>(File.ReadAllText(FilePath, Encoding.UTF8));
                    loaded.Theme ??= string.Empty;
                    loaded.LastTab ??= string.Empty;
                    return loaded;
                }
            }
            catch (Exception)
            {
                // File hỏng: dùng mặc định.
            }

            return new ShellPreferences();
        }

        public void Save()
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
                File.WriteAllText(FilePath, JsonCodec.Serialize(this), new UTF8Encoding(false));
            }
            catch (Exception)
            {
                // Không ghi được (quyền / ổ đĩa): bỏ qua, lần sau dùng mặc định.
            }
        }
    }
}
