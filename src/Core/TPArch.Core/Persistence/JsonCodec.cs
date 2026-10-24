using System;
using System.IO;
using System.Runtime.Serialization.Json;
using System.Text;

namespace TPArch.Core.Persistence
{
    /// <summary>
    /// Chuyển đối tượng ↔ JSON bằng DataContractJsonSerializer có sẵn trong .NET
    /// (không thêm thư viện ngoài — tránh xung đột DLL trong AutoCAD, xem ADR-0002).
    /// Kiểu dữ liệu cần đánh dấu [DataContract] / [DataMember] để tên trường JSON ổn định.
    /// </summary>
    public static class JsonCodec
    {
        private static readonly DataContractJsonSerializerSettings Settings = new DataContractJsonSerializerSettings
        {
            UseSimpleDictionaryFormat = true,
        };

        public static string Serialize<T>(T value)
        {
            if (value is null)
            {
                throw new ArgumentNullException(nameof(value));
            }

            var serializer = new DataContractJsonSerializer(typeof(T), Settings);
            using (var stream = new MemoryStream())
            {
                serializer.WriteObject(stream, value);
                return Encoding.UTF8.GetString(stream.ToArray());
            }
        }

        public static T Deserialize<T>(string json)
        {
            if (string.IsNullOrWhiteSpace(json))
            {
                throw new ArgumentException("JSON rỗng.", nameof(json));
            }

            var serializer = new DataContractJsonSerializer(typeof(T), Settings);
            using (var stream = new MemoryStream(Encoding.UTF8.GetBytes(json)))
            {
                object? result = serializer.ReadObject(stream);
                if (result is T typed)
                {
                    return typed;
                }

                throw new InvalidDataException($"Không đọc được JSON thành {typeof(T).Name}.");
            }
        }
    }
}
