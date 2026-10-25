using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.Serialization;
using TPArch.Core.Persistence;

namespace TPArch.Core.Interop
{
    /// <summary>
    /// Nhật ký thay đổi của đối tác (NOD <see cref="ChangeLogStorage.Key"/>, spec interop "Tab Đối tác"): mỗi lần áp ghi từng mục — file đối
    /// tác, đối tượng, nội dung, kết quả. Xem lại lịch sử ở tab Đối tác.
    /// </summary>
    [DataContract]
    public sealed class ChangeLog
    {
        public ChangeLog()
        {
            Entries = new List<ChangeLogEntry>();
        }

        [DataMember(Name = "entries", Order = 1)]
        public List<ChangeLogEntry> Entries { get; set; }

        /// <summary>Giữ tối đa bao nhiêu mục (mục cũ nhất bị bỏ).</summary>
        public const int MaxEntries = 500;

        /// <summary>Thêm các mục của một lần áp (mới nhất ở cuối), cắt bớt mục cũ quá <see cref="MaxEntries"/>.</summary>
        public void Append(IEnumerable<ChangeLogEntry> entries)
        {
            Entries.AddRange((entries ?? Array.Empty<ChangeLogEntry>()).Where(e => e != null));
            if (Entries.Count > MaxEntries)
            {
                Entries.RemoveRange(0, Entries.Count - MaxEntries);
            }
        }

        /// <summary>Mục từ một thay đổi đã xử lý.</summary>
        public static ChangeLogEntry EntryFor(PartnerChange change, DateTime utc) => new ChangeLogEntry
        {
            At = InteropStorage.Stamp(utc),
            File = FileName(change?.SourceFile),
            BimId = change?.BimId ?? string.Empty,
            Kind = change?.Kind ?? string.Empty,
            Summary = change?.Summary ?? string.Empty,
            Result = change?.ApplyStatus ?? string.Empty,
            Message = change?.ApplyMessage ?? string.Empty,
        };

        /// <summary>Tên file trong đường dẫn (tách cả "\" lẫn "/" — đường dẫn Windows đọc trên mọi máy).</summary>
        public static string FileName(string? path)
        {
            string text = path ?? string.Empty;
            int at = Math.Max(text.LastIndexOf('\\'), text.LastIndexOf('/'));
            return at >= 0 ? text.Substring(at + 1) : text;
        }

        [OnDeserialized]
        private void OnDeserialized(StreamingContext context)
        {
            Entries ??= new List<ChangeLogEntry>();
            Entries.RemoveAll(e => e is null);
        }
    }

    [DataContract]
    public sealed class ChangeLogEntry
    {
        [DataMember(Name = "at", Order = 1)]
        public string At { get; set; } = string.Empty;

        [DataMember(Name = "file", Order = 2)]
        public string File { get; set; } = string.Empty;

        [DataMember(Name = "id", Order = 3)]
        public string BimId { get; set; } = string.Empty;

        [DataMember(Name = "kind", Order = 4)]
        public string Kind { get; set; } = string.Empty;

        [DataMember(Name = "summary", Order = 5)]
        public string Summary { get; set; } = string.Empty;

        /// <summary><see cref="ApplyStatuses"/>.</summary>
        [DataMember(Name = "result", Order = 6)]
        public string Result { get; set; } = string.Empty;

        [DataMember(Name = "message", Order = 7)]
        public string Message { get; set; } = string.Empty;
    }

    public static class ChangeLogStorage
    {
        public const string Key = "TPA_CHANGELOG";

        public const string DataType = "tpa.changelog";

        public static readonly EnvelopeSerializer<ChangeLog> Serializer = new EnvelopeSerializer<ChangeLog>(DataType, 1);

        public static bool IsChangeLog(DataEnvelope? envelope) =>
            envelope != null && string.Equals(envelope.Type, DataType, StringComparison.Ordinal);
    }
}
