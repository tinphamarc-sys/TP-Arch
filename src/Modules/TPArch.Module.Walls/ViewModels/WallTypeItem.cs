using System.Globalization;
using TPArch.Core.Walls;

namespace TPArch.Module.Walls.ViewModels
{
    /// <summary>Một kiểu tường trên danh sách của tab Tường (chỉ đọc).</summary>
    public sealed class WallTypeItem
    {
        internal WallTypeItem(WallType type)
        {
            Id = type.Id;
            Code = type.Code;
            Description = type.Description;
            Detail = string.Format(CultureInfo.InvariantCulture, "dày {0:0.#}", type.Thickness)
                + (type.Description.Length > 0 ? " · " + type.Description : string.Empty);
        }

        public string Id { get; }

        public string Code { get; }

        public string Description { get; }

        /// <summary>"dày 110 · Tường gạch 110 trát 2 mặt".</summary>
        public string Detail { get; }
    }
}
