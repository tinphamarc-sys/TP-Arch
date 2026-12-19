using TPArch.Core.Persistence;

namespace TPArch.Core.Settings
{
    /// <summary>Lưu cài đặt trong bản vẽ: khai báo serializer ở MỘT chỗ (rule data-schema).</summary>
    public static class SettingsStorage
    {
        /// <summary>Khóa trong Named Objects Dictionary của bản vẽ (ADR-0005).</summary>
        public const string DictionaryKey = "TPA_SETTINGS";

        public const string DataType = "tpa.settings";

        public const int CurrentVersion = 1;

        public static readonly EnvelopeSerializer<ProjectSettings> Serializer =
            new EnvelopeSerializer<ProjectSettings>(DataType, CurrentVersion);

        /// <summary>Bản sao sâu (qua JSON) — tab Cài đặt sửa trên bản sao này.</summary>
        public static ProjectSettings Clone(ProjectSettings settings) =>
            JsonCodec.Deserialize<ProjectSettings>(JsonCodec.Serialize(settings));

        /// <summary>
        /// Dấu nội dung (JSON) để so bản nháp với bộ đã lưu — tab ⚙ chỉ sáng icon Lưu khi dấu KHÁC (người dùng 19/12: thêm rồi xóa ô thì không còn thay đổi, icon không sáng).
        /// </summary>
        public static string Snapshot(ProjectSettings settings) =>
            JsonCodec.Serialize(settings ?? throw new System.ArgumentNullException(nameof(settings)));
    }
}
