using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;

namespace TPArch.Cad.AutoCAD.Grids
{
    /// <summary>
    /// Nét, bóng, đường gãy đang có trên bản vẽ mà một trục dùng lại khi vẽ: người dùng dời / chép / lật / dán / OOPS thì ĐÚNG các đối tượng đó là của trục, tool không xóa đi vẽ cái khác
    /// (AGENTS mục 29, 37). Đọc từ dữ liệu trên nét: <see cref="GridAxisReader.PartsOf"/>.
    /// </summary>
    public sealed class GridAxisParts
    {
        public GridAxisParts(ObjectId line)
        {
            Line = line;
        }

        /// <summary>Nét trục; Null = chưa có, tool vẽ nét mới.</summary>
        public ObjectId Line { get; }

        /// <summary>Bóng đầu / cuối (<c>TEN</c> / <c>TEN_2</c> như đang ghi trên nét) → block bóng.</summary>
        public Dictionary<string, ObjectId> Bubbles { get; } = new Dictionary<string, ObjectId>(StringComparer.OrdinalIgnoreCase);

        /// <summary>Bóng người dùng đã xóa: không vẽ lại.</summary>
        public HashSet<string> Hidden { get; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        /// <summary>Đường gãy ở đầu trục nào (<c>TEN</c> / <c>TEN_2</c> như bóng của đầu đó).</summary>
        public Dictionary<string, ObjectId> Leaders { get; } = new Dictionary<string, ObjectId>(StringComparer.OrdinalIgnoreCase);

        /// <summary>Đường gãy người dùng đã xóa: không vẽ lại.</summary>
        public HashSet<string> HiddenLeaders { get; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        /// <summary>Nét bị cắt (BREAK / TRIM khoét giữa): mọi khúc theo thứ tự dọc nét, có cả <see cref="Line"/>; nét liền: trống.</summary>
        public List<ObjectId> Pieces { get; } = new List<ObjectId>();

        /// <summary>Mọi đối tượng còn trên bản vẽ của trục.</summary>
        public IEnumerable<ObjectId> Live() => Bubbles.Values.Concat(Leaders.Values).Concat(Pieces).Append(Line).Where(id => !id.IsNull && !id.IsErased).Distinct();
    }
}
