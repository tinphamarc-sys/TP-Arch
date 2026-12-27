using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.Serialization;
using TPArch.Core.Persistence;

namespace TPArch.Core.Components
{
    /// <summary>Nét biên còn lại của một cột người dùng đã EXPLODE: tool thôi quản cột, nhưng tường + dầm quanh nó vẫn chừa chỗ như trước.</summary>
    [DataContract]
    public sealed class ColumnRemain
    {
        /// <summary>Handle của nét biên (polyline kín / đường tròn).</summary>
        [DataMember(Name = "h", Order = 1)]
        public long Handle { get; set; }

        [DataMember(Name = "levelId", Order = 2)]
        public string LevelId { get; set; } = string.Empty;

        [OnDeserialized]
        private void OnDeserialized(StreamingContext context) => LevelId ??= string.Empty;
    }

    [DataContract]
    public sealed class ColumnRemainSet
    {
        [DataMember(Name = "items", Order = 1)]
        public List<ColumnRemain> Items { get; set; } = new List<ColumnRemain>();

        /// <summary>Sổ sau khi thêm <paramref name="added"/> và bỏ những nét không còn trên bản vẽ (<paramref name="alive"/> trả false).</summary>
        public ColumnRemainSet With(IEnumerable<ColumnRemain> added, Func<long, bool> alive)
        {
            var result = new ColumnRemainSet();
            foreach (ColumnRemain item in Items.Concat(added ?? Enumerable.Empty<ColumnRemain>()))
            {
                if (item.Handle != 0 && alive(item.Handle) && result.Items.All(i => i.Handle != item.Handle))
                {
                    result.Items.Add(item);
                }
            }

            return result;
        }

        [OnDeserialized]
        private void OnDeserialized(StreamingContext context)
        {
            Items ??= new List<ColumnRemain>();
            Items.RemoveAll(i => i is null);
        }
    }

    public static class ColumnRemainStorage
    {
        public const string DataType = "tpa.columnremains";

        public const string Key = "TPA_COLUMNREMAINS";

        public static readonly EnvelopeSerializer<ColumnRemainSet> Serializer = new EnvelopeSerializer<ColumnRemainSet>(DataType, 1);
    }
}
