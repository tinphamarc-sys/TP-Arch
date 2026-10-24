using TPArch.Core.Geometry;
using TPArch.Core.Sheets;

namespace TPArch.Module.Sheets.Services
{
    /// <summary>Một khung bản vẽ đang có trên Model (đọc lúc quét).</summary>
    internal sealed class SheetItem
    {
        public SheetItem(long handle, SheetFrame frame, Vector2 min, Vector2 max)
        {
            Handle = handle;
            Frame = frame;
            Min = min;
            Max = max;
        }

        public long Handle { get; }

        public SheetFrame Frame { get; }

        /// <summary>Khung bao (toàn cục) — để zoom.</summary>
        public Vector2 Min { get; }

        public Vector2 Max { get; }

        public bool Contains(Vector2 p) => p.X >= Min.X && p.X <= Max.X && p.Y >= Min.Y && p.Y <= Max.Y;
    }
}
