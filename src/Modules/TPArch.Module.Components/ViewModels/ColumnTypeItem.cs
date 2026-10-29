using TPArch.Core.Components;

namespace TPArch.Module.Components.ViewModels
{
    /// <summary>Một kiểu cột trên danh sách (tab Cấu kiện, mini panel).</summary>
    public sealed class ColumnTypeItem
    {
        internal ColumnTypeItem(ColumnType type, int usage = -1)
        {
            Id = type.Id;
            Code = type.Code;
            Detail = type.SizeText + (type.Description.Length > 0 ? " · " + type.Description : string.Empty);
            Usage = usage;
            Shape = type.Shape;
            SectionA = type.Width;
            SectionB = type.Depth;
            Size = type.SizeText;
            Description = type.Description;
        }

        /// <summary>Hình thu nhỏ (<see cref="Views.SectionSwatch"/>): "rect" / "round" + hai cạnh, mm.</summary>
        public string Shape { get; }

        public double SectionA { get; }

        public double SectionB { get; }

        /// <summary>"220×300" / "D300".</summary>
        public string Size { get; }

        public string Description { get; }

        public string Id { get; }

        public string Code { get; }

        /// <summary>"220×300 · Cột 220×300".</summary>
        public string Detail { get; }

        /// <summary>Số cột đang dùng (-1 = không đếm).</summary>
        public int Usage { get; }

        public string UsageText => Usage < 0 ? string.Empty : Usage == 0 ? "—" : Usage + " cột";
    }
}
