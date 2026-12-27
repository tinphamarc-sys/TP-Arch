using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;

namespace TPArch.Core.Interior
{
    /// <summary>
    /// Chỉ chạy dọc mặt cắt / mặt đứng bị sửa bằng lệnh AutoCAD: nét đáy mang dữ liệu, các nét khác (biên dạng hai đầu, nét thấy ngang, góc gấp) làm chứng. Xoay, lật, phóng cả hình → chỉ theo
    /// (<see cref="MoldingRunRules.Transform"/>); kéo đầu → dài ra, ngắn lại, nghiêng theo; cắt ngang → đầu mới là đầu cụt; kéo riêng một góc gấp dọc theo chỉ → góc ấy ở chỗ mới.
    /// </summary>
    public static partial class MoldingEditRules
    {
        private static List<MoldingPart> RunPartsOf(CeilingMolding molding) =>
            MoldingRunRules.Build(molding).Lines.Where(l => l.Points.Count >= (l.Closed ? 3 : 2)).Select(l => new MoldingPart(l.Role, MoldingRules.Drawn(l.Points, l.Closed), l.Closed, l.Rib)).ToList();

        private static List<Reading> RunReadings(CeilingMolding molding, IReadOnlyList<BulgePoint> now, string? command)
        {
            MoldingRun run = molding.Run!;
            MoldingRunShape shape = MoldingRunRules.Build(molding);
            Vector2 a0 = shape.BottomA, b0 = shape.BottomB, a = now[0].Point, b = now[now.Count - 1].Point;
            var none = new Dictionary<string, string?>(StringComparer.Ordinal);
            Reading As(MoldingRun next, PlanarMap? map, bool mirrored, double factor, int rank, Dictionary<string, string?> carried)
            {
                CeilingMolding data = molding.Clone();
                data.Run = next;
                data.Width = molding.Width * factor;
                data.Height = molding.Height * factor;
                return new Reading(RunPartsOf(data), map, mirrored, factor, rank, molding.Ends, carried, next);
            }

            var result = new List<Reading>();
            List<PlanarMap> maps = PlanarMap.Candidates(new[] { (a0, a), (b0, b) }, Tolerance);
            foreach (PlanarMap map in maps)
            {
                bool scaled = Math.Abs(map.Factor - 1) > SameFactor;
                int rank = map.Mirrored ? (IsMirror(command) && !scaled ? 2 : 0) : scaled ? (IsScale(command) ? 2 : 0) : 1;
                result.Add(As(MoldingRunRules.Transform(run, map), map, false, map.Factor, rank, none));
            }

            if (a.DistanceTo(b0) <= Tolerance && b.DistanceTo(a0) <= Tolerance)
            {
                int folds = run.Stations.Count - 2; // nét đáy vẫn chỗ đó, chỉ đảo chiều (REVERSE, PEDIT): đọc từ đầu kia lại
                var swap = new Dictionary<string, string?>(StringComparer.Ordinal)
                {
                    [MoldingRoles.CutEnd(true)] = MoldingRoles.CutEnd(false),
                    [MoldingRoles.CutEnd(false)] = MoldingRoles.CutEnd(true),
                    [MoldingRoles.SeenEnd(true)] = MoldingRoles.SeenEnd(false),
                    [MoldingRoles.SeenEnd(false)] = MoldingRoles.SeenEnd(true),
                };
                for (int i = 1; i <= folds; i++)
                {
                    swap[MoldingRoles.Fold(i)] = MoldingRoles.Fold(folds + 1 - i);
                }

                result.Add(As(MoldingRunRules.Reverse(run), new PlanarMap(Vector2.Zero, Vector2.Zero, 0), false, 1, IsMirror(command) || IsRotate(command) ? 0 : 2, swap));
            }

            if (maps.All(m => Math.Abs(m.Factor - 1) > SameFactor))
            {
                // Kéo dài, kéo xiên, cắt. Đầu nào vừa đổi chỗ thì có thể là vừa bị cắt ngang: đầu cụt — đúng hay không do các nét ngang cho biết.
                (MoldingRun next, List<int> kept) = MoldingRunRules.Relay(run, a0, b0, a, b);
                var carried = new Dictionary<string, string?>(StringComparer.Ordinal);
                for (int i = 1; i < run.Stations.Count - 1; i++)
                {
                    int at = kept.IndexOf(i);
                    carried[MoldingRoles.Fold(i)] = at < 0 ? null : MoldingRoles.Fold(at + 1);
                }

                result.Add(As(next, null, false, 1, 1, carried));
                bool movedA = a.DistanceTo(a0) > Tolerance, movedB = b.DistanceTo(b0) > Tolerance;
                foreach ((bool openA, bool openB) in new[] { (true, false), (false, true), (true, true) }.Where(o => (movedA || !o.Item1) && (movedB || !o.Item2)))
                {
                    MoldingRun open = Cropped(molding, run, a, b, openA, openB);
                    result.Add(As(open, null, false, 1, 0, carried));
                }
            }

            return result;
        }

        /// <summary>Chỉ bị cắt ngang: đầu cụt nằm đúng chỗ nét đáy vừa dừng, đầu kia như cũ.</summary>
        private static MoldingRun Cropped(CeilingMolding molding, MoldingRun run, Vector2 a, Vector2 b, bool openA, bool openB)
        {
            CeilingMolding data = molding.Clone();
            data.Run = run.Clone();
            data.Run.EndA = openA ? MoldingEnds.Open : run.EndA;
            data.Run.EndB = openB ? MoldingEnds.Open : run.EndB;
            MoldingRunShape shape = MoldingRunRules.Build(data);
            return MoldingRunRules.Relay(data.Run, shape.BottomA, shape.BottomB, a, b).Run;
        }

        /// <summary>Góc gấp nào người dùng kéo dọc theo chỉ (riêng nó, hoặc cùng một đầu chỉ bằng STRETCH) mà vẫn đúng hình biên dạng → chỗ mới của góc ấy.</summary>
        private static Reading WithFolds(CeilingMolding molding, Reading reading, List<MoldingPart> was, IReadOnlyList<MoldingPartNow> parts, Dictionary<long, string> roles)
        {
            MoldingRun next = reading.Run!.Clone();
            Vector2 along = MoldingRun.Turned(Vector2.UnitX, next.Turn);
            bool changed = false;
            foreach (MoldingPartNow part in parts.Where(p => p.Shape != null))
            {
                if (!roles.TryGetValue(part.Key, out string? before) || !MoldingRoles.IsFold(before) || !(reading.After(before) is string role)
                    || !(reading.Parts.FirstOrDefault(p => p.Role == role) is MoldingPart place) || Same(place, part) || was.Any(w => w.Role == before && Same(w, part)))
                {
                    continue;
                }

                Vector2 shift = part.Shape![0].Point - place.Shape[0].Point;
                double step = shift.Dot(along);
                Vector2 move = along * step;
                int fold = MoldingRoles.OrderOf(role);
                double station = next.Stations[fold] + step;
                if (Math.Abs(shift.Cross(along)) <= Tolerance && Same(place.Shape.Select(p => new BulgePoint(p.Point + move, p.Bulge)).ToList(), part.Shape, false)
                    && (station - next.Stations[fold - 1]) * next.Direction >= MoldingRunRules.MinStep && (next.Stations[fold + 1] - station) * next.Direction >= MoldingRunRules.MinStep)
                {
                    next.Stations[fold] = station;
                    changed = true;
                }
            }

            if (!changed)
            {
                return reading;
            }

            CeilingMolding data = molding.Clone();
            data.Run = next;
            data.Width = molding.Width * reading.Factor;
            data.Height = molding.Height * reading.Factor;
            return reading.With(next, RunPartsOf(data));
        }

        private static bool SameRun(MoldingRun a, MoldingRun b) =>
            Near(a.OriginX, b.OriginX) && Near(a.OriginY, b.OriginY) && Near(a.Turn, b.Turn) && a.Stations.Count == b.Stations.Count && a.Stations.Zip(b.Stations, Near).All(same => same)
            && Enumerable.Range(1, Math.Max(0, a.Stations.Count - 2)).All(i => a.FaceAt(i) == b.FaceAt(i))
            && MoldingEnds.Normalize(a.EndA) == MoldingEnds.Normalize(b.EndA) && MoldingEnds.Normalize(a.EndB) == MoldingEnds.Normalize(b.EndB);

        private static bool Near(double a, double b) => Math.Abs(a - b) <= 1e-6;
    }
}
