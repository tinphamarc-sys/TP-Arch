using System;
using System.Collections.Generic;
using System.IO;

namespace TPArch.Core.Persistence
{
    /// <summary>
    /// Đóng gói / mở gói đối tượng có phiên bản schema, kèm chuỗi migration.
    /// Mỗi loại đối tượng (tường, lỗ mở...) tạo một instance với type + phiên bản hiện tại,
    /// rồi đăng ký migration "từ phiên bản N lên N+1" mỗi khi đổi schema.
    /// </summary>
    public sealed class EnvelopeSerializer<T>
    {
        private readonly Dictionary<int, Func<string, string>> _migrations = new Dictionary<int, Func<string, string>>();

        public EnvelopeSerializer(string type, int currentVersion)
        {
            if (string.IsNullOrWhiteSpace(type))
            {
                throw new ArgumentException("Thiếu tên loại dữ liệu.", nameof(type));
            }

            if (currentVersion < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(currentVersion), "Phiên bản schema bắt đầu từ 1.");
            }

            Type = type;
            CurrentVersion = currentVersion;
        }

        public string Type { get; }

        public int CurrentVersion { get; }

        /// <summary>Đăng ký hàm chuyển JSON từ phiên bản <paramref name="fromVersion"/> lên fromVersion + 1.</summary>
        public EnvelopeSerializer<T> AddMigration(int fromVersion, Func<string, string> migrate)
        {
            if (fromVersion < 1 || fromVersion >= CurrentVersion)
            {
                throw new ArgumentOutOfRangeException(nameof(fromVersion));
            }

            _migrations[fromVersion] = migrate ?? throw new ArgumentNullException(nameof(migrate));
            return this;
        }

        public DataEnvelope Wrap(T value) => new DataEnvelope(Type, CurrentVersion, JsonCodec.Serialize(value));

        public T Unwrap(DataEnvelope envelope)
        {
            if (envelope is null)
            {
                throw new ArgumentNullException(nameof(envelope));
            }

            if (!string.Equals(envelope.Type, Type, StringComparison.Ordinal))
            {
                throw new InvalidDataException($"Dữ liệu loại '{envelope.Type}', cần '{Type}'.");
            }

            if (envelope.SchemaVersion > CurrentVersion)
            {
                throw new InvalidDataException(
                    $"Bản vẽ được tạo bởi TP-Arch mới hơn ('{Type}' v{envelope.SchemaVersion}, bản này hỗ trợ tới v{CurrentVersion}). Hãy cập nhật TP-Arch.");
            }

            string json = envelope.Payload;
            for (int version = envelope.SchemaVersion; version < CurrentVersion; version++)
            {
                if (!_migrations.TryGetValue(version, out Func<string, string>? migrate))
                {
                    throw new InvalidDataException($"Thiếu migration '{Type}' từ v{version} lên v{version + 1}.");
                }

                json = migrate(json);
            }

            return JsonCodec.Deserialize<T>(json);
        }
    }
}
