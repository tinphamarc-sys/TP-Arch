using System;
using System.IO;
using System.Runtime.Serialization;
using System.Text;
using TPArch.Core.Persistence;

namespace TPArch.UI.Shell
{
    /// <summary>Trạng thái khung palette theo người dùng (%AppData%\TPArch\ui.json): chế độ sáng / tối, tab đang mở, tầng tự theo khung.</summary>
    [DataContract]
    public sealed class ShellPreferences
    {
        /// <summary>"dark" / "github" / "light" (mã cũ "autocad" = github) (<c>TPArch.Core.Feedback.ThemeIds</c>); rỗng = theo theme AutoCAD (COLORTHEME).</summary>
        [DataMember(Name = "theme", Order = 1)]
        public string Theme { get; set; } = string.Empty;

        [DataMember(Name = "lastTab", Order = 2)]
        public string LastTab { get; set; } = string.Empty;

        /// <summary>Tầng đang vẽ KHÔNG tự theo khung mặt bằng đang xem (mặc định false = tự theo).</summary>
        [DataMember(Name = "manualLevel", Order = 3)]
        public bool ManualLevel { get; set; }

        /// <summary>Chỗ đặt mini panel người dùng kéo tới gần nhất (DIP màn hình) — mọi mini panel hiện ở đây (góp ý 27/10: bảng nhảy lung tung).</summary>
        [DataMember(Name = "panelLeft", Order = 4)]
        public double? PanelLeft { get; set; }

        [DataMember(Name = "panelTop", Order = 5)]
        public double? PanelTop { get; set; }

        /// <summary>
        /// Cỡ khung palette TP-Arch người dùng kéo gần nhất (pixel, người dùng chốt 17/12 "chỉnh kích thước tab của tool thì phải nhớ lại"): khi dock (trái / phải) và khi nổi
        /// nhớ riêng — dock chỉ đổi bề rộng, nổi đổi cả hai chiều. Null = chưa kéo, để AutoCAD tự đặt.
        /// </summary>
        [DataMember(Name = "paletteDockedWidth", Order = 6, EmitDefaultValue = false)]
        public int? PaletteDockedWidth { get; set; }

        [DataMember(Name = "paletteDockedHeight", Order = 7, EmitDefaultValue = false)]
        public int? PaletteDockedHeight { get; set; }

        [DataMember(Name = "paletteWidth", Order = 8, EmitDefaultValue = false)]
        public int? PaletteWidth { get; set; }

        [DataMember(Name = "paletteHeight", Order = 9, EmitDefaultValue = false)]
        public int? PaletteHeight { get; set; }

        /// <summary>Thanh tab dọc hiện tên dưới icon (mặc định chỉ icon, tên ở chú thích rê chuột).</summary>
        [DataMember(Name = "railNames", Order = 10, EmitDefaultValue = false)]
        public bool RailNames { get; set; }

        /// <summary>Bản dùng chung cho khung palette và module (một file, tránh ghi đè lẫn nhau).</summary>
        public static ShellPreferences Current { get; } = Load();

        public static string FilePath =>
            TPArch.Core.Persistence.TpaFolder.SettingsFile("ui.json");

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
