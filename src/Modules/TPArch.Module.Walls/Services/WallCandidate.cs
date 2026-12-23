using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using TPArch.Core.Geometry;
using TPArch.Cad.AutoCAD.Walls;
using TPArch.Core.Walls;

namespace TPArch.Module.Walls.Services
{
    /// <summary>
    /// Một tường có thể đặt cửa khi rê chuột (dữ liệu tính sẵn một lần lúc vào lệnh): khung station, giới hạn nách từng đoạn,
    /// vị trí hai mặt tường, chỗ các tường khác cắt qua (để đo khoảng cách tới nách như Revit).
    /// </summary>
    internal sealed class WallCandidate
    {
        private WallCandidate(ObjectId id, Wall wall)
        {
            Id = id;
            Wall = wall;
            Path = Polyline2.RemoveDuplicates(wall.Points, wall.Closed);
            Frame = new WallPathFrame(Path, wall.Closed);
            Limits = WallGeometry.SegmentLimits(wall);
            LeftFace = wall.LeftFaceOffset;
            RightFace = LeftFace - wall.Thickness;
            WallShape shape = WallGeometry.Compute(wall);
            LeftEdge = shape.LeftEdge;
            RightEdge = shape.RightEdge;
        }

        public ObjectId Id { get; }

        /// <summary>Tường tạm từ cặp nét CAD (spec door-free-place phần 2) — <see cref="Id"/> Null, <see cref="Wall"/> chỉ trong bộ nhớ; đặt cửa = block cửa tự do + cắt nét.</summary>
        public RawWall? Raw { get; private set; }

        /// <summary>Nét nguồn của <see cref="Raw"/> (chỉ số theo <see cref="RawWall.Lines"/>) — để cắt.</summary>
        public IReadOnlyList<RawLineSource> RawSources { get; private set; } = Array.Empty<RawLineSource>();

        /// <summary>Tường tạm cho jig: tường trong bộ nhớ (Core <see cref="RawWalls.ToWall"/>), cửa tự do đang có trên đó thành ô cửa.</summary>
        public static WallCandidate FromRaw(RawWall raw, RawLines lines) =>
            new WallCandidate(ObjectId.Null, RawWalls.ToWall(raw, lines.Doors)) { Raw = raw, RawSources = lines.Sources };

        /// <summary>Cửa ĐỨNG RIÊNG ở chỗ trống (spec door-free-place phần 3): "tường" đúng bằng ô cửa quanh con trỏ, chỉ để vẽ hình tạm; đặt = block cửa tự do.</summary>
        public bool IsStanding { get; private set; }

        public static WallCandidate FromStanding(Vector2 center, double angle, double width, double thickness) =>
            new WallCandidate(ObjectId.Null, StandingDoors.Carrier(center, angle, width, thickness)) { IsStanding = true };

        /// <summary>Dữ liệu tường (được sửa tại chỗ khi đặt thêm cửa).</summary>
        public Wall Wall { get; }

        public List<Vector2> Path { get; }

        public WallPathFrame Frame { get; }

        public IReadOnlyList<(double Lo, double Hi)> Limits { get; }

        /// <summary>Khoảng dời tới mặt trái (dương) / mặt phải (âm).</summary>
        public double LeftFace { get; }

        public double RightFace { get; }

        public IReadOnlyList<Vector2> LeftEdge { get; }

        public IReadOnlyList<Vector2> RightEdge { get; }

        /// <summary>Station những chỗ mặt của tường khác cắt qua tường này.</summary>
        public List<double> Crossings { get; } = new List<double>();

        /// <summary>Khoảng cách từ điểm tới đường vẽ tường.</summary>
        public double DistanceTo(Vector2 point)
        {
            double station = Frame.Project(point, out _);
            return Frame.Locate(station, out int segment, out double t) ? point.DistanceTo(Frame.PointAt(segment, t, 0)) : double.MaxValue;
        }

        /// <summary>Mọi tường TP-Arch trong không gian hiện tại (Model hoặc Layout đang mở) — trừ tường vùng tự do (chưa đặt cửa lên được, ghi plan).</summary>
        public static List<WallCandidate> Collect(Transaction tr, Database db, List<string> warnings)
        {
            var result = new List<WallCandidate>();
            var space = (BlockTableRecord)tr.GetObject(db.CurrentSpaceId, OpenMode.ForRead);
            Autodesk.AutoCAD.Runtime.RXClass referenceClass = Autodesk.AutoCAD.Runtime.RXObject.GetClass(typeof(BlockReference));
            Autodesk.AutoCAD.Runtime.RXClass curveClass = Autodesk.AutoCAD.Runtime.RXObject.GetClass(typeof(Curve));
            foreach (ObjectId id in space)
            {
                if (!id.ObjectClass.IsDerivedFrom(referenceClass) && !id.ObjectClass.IsDerivedFrom(curveClass))
                {
                    continue;
                }

                WallItem? item = WallSelection.TryRead(tr, id, warnings);
                if (item is null || item.Wall.IsFree)
                {
                    continue;
                }

                try
                {
                    result.Add(new WallCandidate(id, item.Wall));
                }
                catch (ArgumentException ex)
                {
                    warnings.Add($"Bỏ qua tường {item.Wall.Name}: {ex.Message}");
                }
                catch (InvalidDataException ex)
                {
                    warnings.Add($"Bỏ qua một tường: {ex.Message}");
                }
            }

            foreach (WallCandidate wall in result)
            {
                foreach (WallCandidate other in result)
                {
                    if (!ReferenceEquals(wall, other))
                    {
                        wall.AddCrossings(other);
                    }
                }
            }

            return result;
        }

        /// <summary>Giao của mép tường <paramref name="other"/> với tim / hai mặt của tường này → station.</summary>
        private void AddCrossings(WallCandidate other)
        {
            List<Segment2> otherEdges = Polyline2.Segments(other.LeftEdge, other.Wall.Closed)
                .Concat(Polyline2.Segments(other.RightEdge, other.Wall.Closed))
                .ToList();

            for (int k = 0; k < Frame.Segments.Count; k++)
            {
                double length = Frame.Segments[k].Length;
                foreach (double offset in new[] { 0.0, LeftFace, RightFace })
                {
                    var line = new Segment2(Frame.PointAt(k, 0, offset), Frame.PointAt(k, length, offset));
                    foreach (Segment2 edge in otherEdges)
                    {
                        if (line.TryIntersectLines(edge, out _, out double tLine, out double tEdge)
                            && tLine > -1e-6 && tLine < 1 + 1e-6 && tEdge > -1e-6 && tEdge < 1 + 1e-6)
                        {
                            Crossings.Add(Frame.SegmentStart(k) + (tLine * length));
                        }
                    }
                }
            }
        }
    }
}
