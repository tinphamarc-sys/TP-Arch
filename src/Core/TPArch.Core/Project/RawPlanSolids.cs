using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Components;
using TPArch.Core.Geometry;

namespace TPArch.Core.Project
{
    /// <summary>
    /// Khối đứng từ mặt bằng CHƯA chuẩn tool (V6-5, spec docs/specs/ui/free-drawing.md "V6"): nét tường / cột / ô cửa của đối tác (layer đã pick — <see cref="PartnerBaseSettings"/>)
    /// trong một mặt bằng quét → khối tường / cột cho mặt cắt / mặt đứng nhanh. Tường = vùng kín MỎNG giữa hai nét mặt tường (ô cửa khép bằng đoạn bắc cầu
    /// <see cref="PartnerRooms.OpeningGaps"/>); vùng mỏng chứa ô cửa → chỉ phần trên đầu cửa (và dưới bậu cửa sổ). Thuần — test <c>RawPlanSolidsTests</c>.
    /// </summary>
    public static class RawPlanSolids
    {
        /// <summary>Vùng kín coi là tường khi bề dày tương đương (2 × diện tích ÷ chu vi) trong khoảng này (mm).</summary>
        public const double MinThickness = 40;

        public const double MaxThickness = 600;

        /// <summary>
        /// <paramref name="walls"/>: nét mặt tường; <paramref name="columns"/>: đường bao cột; <paramref name="openings"/>: ô cửa (khung block) + bậu / cao (so với sàn; cao ≤ 0 =
        /// bỏ ô). Chỉ lấy hình có tâm trong khung [<paramref name="min"/>, <paramref name="max"/>]. Cao độ: sàn <paramref name="bottom"/> → <paramref name="top"/>.
        /// </summary>
        public static List<SectionSolid> Build(IReadOnlyList<Segment2> walls, IReadOnlyList<IReadOnlyList<Vector2>> columns,
            IReadOnlyList<(PartnerOpening Opening, double Sill, double Head)> openings, Vector2 min, Vector2 max, double bottom, double top)
        {
            var solids = new List<SectionSolid>();
            if (top - bottom < 1)
            {
                return solids;
            }

            bool Inside(Vector2 p) => p.X >= min.X && p.X <= max.X && p.Y >= min.Y && p.Y <= max.Y;
            List<Segment2> lines = (walls ?? Array.Empty<Segment2>()).Where(s => s.Length > 1 && (Inside(s.Start) || Inside(s.End))).ToList();
            List<(PartnerOpening Opening, double Sill, double Head)> holes = (openings ?? Array.Empty<(PartnerOpening, double, double)>())
                .Where(o => o.Opening != null && o.Head > 0 && Inside(Center(o.Opening.Corners))).ToList();
            List<Segment2> bridges = PartnerRooms.OpeningGaps(lines, holes.Select(h => h.Opening).ToList()).Select(g => g.Gap).ToList();
            int index = 0;
            foreach (List<Vector2> face in RegionFinder.Faces(lines.Concat(bridges).ToList()))
            {
                double area = Math.Abs(Polyline2.SignedArea(face));
                double perimeter = Polyline2.Segments(face, true).Sum(s => s.Length);
                double thickness = perimeter > 0 ? 2 * area / perimeter : 0;
                if (thickness < MinThickness || thickness > MaxThickness || !Inside(Center(face)))
                {
                    continue;
                }

                string id = "raw:wall:" + (index++).ToString(System.Globalization.CultureInfo.InvariantCulture);
                (PartnerOpening Opening, double Sill, double Head)? hole = holes
                    .Where(h => RegionFinder.Contains(h.Opening.Grown(1), Center(face)) || h.Opening.Corners.Any(c => RegionFinder.Contains(face, c)))
                    .Cast<(PartnerOpening, double, double)?>()
                    .FirstOrDefault();
                if (hole is null)
                {
                    solids.Add(new SectionSolid(SolidKinds.Wall, face, bottom, top).From(SolidKinds.Wall, id));
                    continue;
                }

                double head = Math.Min(top, bottom + hole.Value.Head);
                if (top - head > 1)
                {
                    solids.Add(new SectionSolid(SolidKinds.Wall, face, head, top).From(SolidKinds.Wall, id + ":top")); // lanh tô / tường trên đầu cửa
                }

                if (hole.Value.Sill > 1)
                {
                    solids.Add(new SectionSolid(SolidKinds.Wall, face, bottom, bottom + hole.Value.Sill).From(SolidKinds.Wall, id + ":sill")); // tường dưới bậu cửa sổ
                }
            }

            int columnIndex = 0;
            foreach (IReadOnlyList<Vector2> column in columns ?? Array.Empty<IReadOnlyList<Vector2>>())
            {
                if (column is null || column.Count < 3 || !Inside(Center(column)))
                {
                    continue;
                }

                solids.Add(new SectionSolid(SolidKinds.Column, column.ToList(), bottom, top)
                    .From(SolidKinds.Column, "raw:col:" + (columnIndex++).ToString(System.Globalization.CultureInfo.InvariantCulture)));
            }

            return solids;
        }

        private static Vector2 Center(IReadOnlyList<Vector2> points) =>
            points is null || points.Count == 0 ? Vector2.Zero : new Vector2(points.Average(p => p.X), points.Average(p => p.Y));
    }
}
