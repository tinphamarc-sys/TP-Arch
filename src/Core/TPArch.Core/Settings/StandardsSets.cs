using System;
using System.IO;
using System.Runtime.Serialization;
using TPArch.Core.Persistence;

namespace TPArch.Core.Settings
{
    /// <summary>
    /// Bộ tiêu chuẩn lưu thành file trong <c>TP Arch\Tiêu chuẩn\&lt;tên&gt;.json</c> (spec settings/tp-arch-folder.md, ADR-0031): cùng phong bì + schemaVersion như bản ghi
    /// <c>TPA_SETTINGS</c> trong bản vẽ (đọc bộ cũ qua migration của <see cref="SettingsStorage.Serializer"/>). Thuần — đọc / ghi file ở TPArch.Standards.
    /// </summary>
    public static class StandardsSets
    {
        /// <summary>Tên bộ tạo ở lần Lưu đầu (chưa có bộ nào).</summary>
        public const string DefaultName = "Tiêu chuẩn chung";

        public const string Extension = ".json";

        public static string Serialize(ProjectSettings settings)
        {
            DataEnvelope envelope = SettingsStorage.Serializer.Wrap(settings ?? throw new ArgumentNullException(nameof(settings)));
            return JsonCodec.Serialize(new StandardsFile { Type = envelope.Type, SchemaVersion = envelope.SchemaVersion, Payload = envelope.Payload });
        }

        /// <summary>Đọc file bộ tiêu chuẩn; không phải bộ tiêu chuẩn TP-Arch / bản mới hơn tool → <see cref="InvalidDataException"/> (lời báo tiếng Việt).</summary>
        public static ProjectSettings Parse(string json)
        {
            StandardsFile file;
            try
            {
                file = JsonCodec.Deserialize<StandardsFile>(json);
            }
            catch (Exception ex) when (!(ex is InvalidDataException))
            {
                throw new InvalidDataException("File không phải bộ tiêu chuẩn TP-Arch.", ex);
            }

            if (file is null || !string.Equals(file.Type, SettingsStorage.DataType, StringComparison.Ordinal) || string.IsNullOrEmpty(file.Payload))
            {
                throw new InvalidDataException("File không phải bộ tiêu chuẩn TP-Arch.");
            }

            try
            {
                return SettingsStorage.Serializer.Unwrap(new DataEnvelope(file.Type, file.SchemaVersion, file.Payload));
            }
            catch (Exception ex) when (!(ex is InvalidDataException))
            {
                throw new InvalidDataException("Bộ tiêu chuẩn bị hỏng (" + ex.Message + ").", ex); // payload hỏng / migration lỗi
            }
        }

        /// <summary>Dấu nội dung của một bộ (so bộ đã áp lên bản vẽ với bộ chung): độ dài + băm FNV-1a 64 bit của JSON.</summary>
        public static string Stamp(ProjectSettings settings)
        {
            string json = JsonCodec.Serialize(settings ?? throw new ArgumentNullException(nameof(settings)));
            ulong hash = 14695981039346656037UL;
            foreach (char c in json)
            {
                hash ^= c;
                hash *= 1099511628211UL;
            }

            return json.Length.ToString(System.Globalization.CultureInfo.InvariantCulture) + "-" + hash.ToString("x16", System.Globalization.CultureInfo.InvariantCulture);
        }

        /// <summary>Tên bộ từ tên file (bỏ đuôi .json).</summary>
        public static string NameOf(string fileName)
        {
            string name = (fileName ?? string.Empty).Substring((fileName ?? string.Empty).LastIndexOfAny(new[] { (char)92, (char)47 }) + 1);
            return name.EndsWith(Extension, StringComparison.OrdinalIgnoreCase) ? name.Substring(0, name.Length - Extension.Length) : name;
        }

        [DataContract]
        internal sealed class StandardsFile
        {
            [DataMember(Name = "type", Order = 1)]
            public string Type { get; set; } = string.Empty;

            [DataMember(Name = "schemaVersion", Order = 2)]
            public int SchemaVersion { get; set; }

            [DataMember(Name = "payload", Order = 3)]
            public string Payload { get; set; } = string.Empty;
        }
    }
}
