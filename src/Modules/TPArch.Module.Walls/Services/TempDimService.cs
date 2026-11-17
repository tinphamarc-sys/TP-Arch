using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using TPArch.Core.Walls;

namespace TPArch.Module.Walls.Services
{
    /// <summary>Tính dim tạm cho tường / cửa đang chọn từ các tường trong không gian hiện tại (chỉ đọc, R2f).</summary>
    internal static class TempDimService
    {
        /// <summary>Tầng của tường theo handle (cỡ chữ dim tạm theo tỷ lệ tầng — B6c2); không đọc được → null (= tầng đang vẽ).</summary>
        public static string? LevelOf(Transaction tr, Database db, long handle)
        {
            if (handle == 0 || !db.TryGetObjectId(new Handle(handle), out ObjectId id) || id.IsErased)
            {
                return null;
            }

            return WallSelection.TryRead(tr, id, new List<string>())?.Wall.LevelId;
        }

        /// <summary>Dim của tường thẳng (trái, phải). Trống nếu tường gấp khúc / không tìm thấy.</summary>
        public static List<TempDim> ForWall(Transaction tr, Database db, long handle)
        {
            var warnings = new List<string>();
            List<WallCandidate> all = WallCandidate.Collect(tr, db, warnings);
            WallCandidate? selected = all.FirstOrDefault(c => c.Id.Handle.Value == handle);
            return selected is null
                ? new List<TempDim>()
                : TempDimRules.WallDims(selected.Wall, all.Where(c => !ReferenceEquals(c, selected)).Select(c => c.Wall), TempDimDisplay.DefaultTextHeight(selected.Wall.LevelId));
        }

        /// <summary>Dim của cửa (nách đầu, nách cuối) + khoảng trống chứa cửa. Null nếu không tìm thấy.</summary>
        public static DoorDims? ForDoor(Transaction tr, Database db, long wallHandle, string openingId, double textHeight)
        {
            var warnings = new List<string>();
            List<WallCandidate> all = WallCandidate.Collect(tr, db, warnings);
            WallCandidate? home = all.FirstOrDefault(c => c.Id.Handle.Value == wallHandle);
            WallOpening? opening = home?.Wall.Openings.FirstOrDefault(o => o.Id == openingId);
            if (home is null || opening is null
                || !OpeningPlacementSolver.TryGap(
                    home.Frame, home.Limits, home.Wall.Openings.Where(o => o.Id != openingId), home.Crossings, opening.Station,
                    out _, out double lower, out double upper, out _))
            {
                return null;
            }

            double offset = home.LeftFace + (textHeight * 2);
            return new DoorDims(home, opening, lower, upper, TempDimRules.DoorDims(home.Frame, opening, lower, upper, offset));
        }

        /// <summary>Dim cửa + dữ liệu để dời cửa theo số nhập.</summary>
        internal sealed class DoorDims
        {
            public DoorDims(WallCandidate home, WallOpening opening, double lower, double upper, List<TempDim> dims)
            {
                Home = home;
                Opening = opening;
                Lower = lower;
                Upper = upper;
                Dims = dims;
            }

            public WallCandidate Home { get; }

            public WallOpening Opening { get; }

            public double Lower { get; }

            public double Upper { get; }

            public List<TempDim> Dims { get; }
        }
    }
}
