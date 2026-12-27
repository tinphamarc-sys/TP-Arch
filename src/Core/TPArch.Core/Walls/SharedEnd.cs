using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.Serialization;

namespace TPArch.Core.Walls
{
    /// <summary>
    /// Đầu tường cắt ở vách chung (26/12, <see cref="WallDuplicates"/>): đoạn đi tiếp từ đầu này trùng khít một tường khác nên đã bỏ khỏi dữ liệu. Nhớ lại đoạn đó để tường này lấy lại khi tường
    /// kia bị xóa / dời đi, hoặc khi chính nó được chép sang chỗ khác (<see cref="WallShares"/>) — phòng không bị hở một mặt.
    /// </summary>
    [DataContract]
    public sealed class SharedEnd
    {
        public SharedEnd()
        {
            SetDefaults();
        }

        public SharedEnd(string id, bool atStart, IEnumerable<WallVertex> path, bool last)
        {
            Id = id;
            End = atStart ? CornerFill.StartEnd : CornerFill.EndEnd;
            Path = path.Select(v => new WallVertex(v.X, v.Y)).ToList(); // hai đầu của một đoạn không dùng chung điểm
            Last = last;
        }

        /// <summary>Mã đoạn đã bỏ: hai đầu tường hai bên một đoạn mang cùng mã.</summary>
        [DataMember(Name = "id", Order = 1)]
        public string Id { get; set; } = null!;

        /// <summary>Đầu tường: "start" / "end".</summary>
        [DataMember(Name = "end", Order = 2)]
        public string End { get; set; } = null!;

        /// <summary>Đoạn đã bỏ (toàn đoạn thẳng), từ đầu này đi tiếp — kể cả hai điểm đầu.</summary>
        [DataMember(Name = "path", Order = 3)]
        public List<WallVertex> Path { get; set; } = null!;

        /// <summary>Đoạn đã bỏ từng là phần cuối của tường: đi hết đoạn là hết tường, không có đầu tường nào ở phía kia.</summary>
        [DataMember(Name = "last", Order = 4, EmitDefaultValue = false)]
        public bool Last { get; set; }

        public bool AtStart => End != CornerFill.EndEnd;

        public SharedEnd Clone() => new SharedEnd(Id, AtStart, Path, Last);

        [OnDeserializing]
        private void OnDeserializing(StreamingContext context) => SetDefaults();

        private void SetDefaults()
        {
            Id = string.Empty;
            End = CornerFill.StartEnd;
            Path = new List<WallVertex>();
            Last = false;
        }
    }
}
