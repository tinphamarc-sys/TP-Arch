using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;

namespace TPArch.Core.Project
{
    /// <summary>Các nét trục cos vừa bị sửa (hoặc vừa chép ra) bằng cùng một phép.</summary>
    public sealed class LevelCluster
    {
        internal LevelCluster(PlanarMap? map, List<int> lines)
        {
            Map = map;
            Lines = lines;
        }

        /// <summary>Phép đã đưa cả cụm từ chỗ cũ tới chỗ mới; null = một nét lẻ (hoặc các nét cùng nằm trên một đường): không biết chắc người dùng xoay, lật hay kéo dài.</summary>
        public PlanarMap? Map { get; }

        /// <summary>Thứ tự các nét của cụm trong danh sách đưa vào.</summary>
        public IReadOnlyList<int> Lines { get; }

        /// <summary>Cụm bị xoay, lật hoặc phóng, không chỉ dời.</summary>
        public bool Reshaped => Map != null && (!Map.IsRigid() || Math.Abs(Angles.Near(Map.Turn, 0)) > LevelFrames.AngleTolerance);
    }

    /// <summary>
    /// Người dùng xoay, lật, phóng cả cụm trục cos bằng lệnh AutoCAD (AGENTS mục 37): chữ cos giữ như đang thấy, còn hướng "lên" và khoảng vẽ của bộ theo đúng phép đó. Nhờ vậy bộ vẫn là một bộ: đổi
    /// tỷ lệ cả bộ, chép thêm tầng, tự đánh tên vẫn đúng. Thuần — test <c>LevelFramesTests</c>.
    /// </summary>
    public static class LevelFrames
    {
        /// <summary>Sai số (mm) khi so một nét với phép chung của cụm.</summary>
        public const double MapTolerance = 0.05;

        internal const double AngleTolerance = 1e-7;

        /// <summary>Chia các nét (hình trước → hình đang có) thành từng cụm cùng một phép. COPY nhiều chỗ một lượt: mỗi chỗ một cụm.</summary>
        public static List<LevelCluster> Clusters(IReadOnlyList<(Segment2 Before, Segment2 Now)> lines)
        {
            var result = new List<LevelCluster>();
            List<int> left = Enumerable.Range(0, lines?.Count ?? 0).ToList();
            while (left.Count > 0)
            {
                PlanarMap? map = null;
                var members = new List<int> { left[0] };
                foreach (PlanarMap candidate in PlanarMap.Candidates(Pairs(lines![left[0]]), MapTolerance))
                {
                    List<int> fits = left.Where(i => candidate.Matches(Pairs(lines[i]), MapTolerance)).ToList();
                    if (map is null || fits.Count > members.Count)
                    {
                        (map, members) = (candidate, fits);
                    }
                }

                result.Add(new LevelCluster(members.Any(i => !InLine(lines![members[0]].Before, lines[i].Before)) ? map : null, members));
                left = left.Except(members).ToList();
            }

            return result;
        }

        /// <summary>Hướng "lên" và khoảng vẽ của trục theo phép <paramref name="map"/> đã áp cho cả cụm. Chỉ dời → không đổi gì, trả false.</summary>
        public static bool Carry(LevelAxis axis, PlanarMap map)
        {
            double turn = Angles.Near(map.Angle(axis.Frame + (Math.PI / 2)) - (Math.PI / 2) - axis.Angle, 0);
            double perCos = axis.PerCos * map.Factor;
            (double oldTurn, double oldPerCos) = (axis.Turn, axis.PerCos);
            axis.Turn = Math.Abs(turn) <= AngleTolerance ? 0 : turn;
            axis.HeightScale = Math.Abs(perCos - 1) <= 1e-6 ? 0 : perCos;
            return Math.Abs(Angles.Near(axis.Turn - oldTurn, 0)) > AngleTolerance || Math.Abs(axis.PerCos - oldPerCos) > 1e-6 * oldPerCos;
        }

        private static (Vector2 From, Vector2 To)[] Pairs((Segment2 Before, Segment2 Now) line) =>
            new[] { (line.Before.Start, line.Now.Start), (line.Before.End, line.Now.End) };

        /// <summary><paramref name="other"/> nằm trên đường thẳng kéo dài của <paramref name="line"/>.</summary>
        private static bool InLine(Segment2 line, Segment2 other)
        {
            Vector2 along = line.Vector.Normalized();
            return Math.Abs((other.Start - line.Start).Cross(along)) <= 1 && Math.Abs((other.End - line.Start).Cross(along)) <= 1;
        }
    }
}
