using System;
using System.Collections.Generic;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.Runtime;
using TPArch.Core.Geometry;
using TPArch.Core.Walls;

namespace TPArch.Cad.AutoCAD.Walls
{
    /// <summary>Nguồn của một nét tường CAD: đối tượng trong không gian đang vẽ (Line / đoạn polyline) — Null = nét trong xref (không cắt).</summary>
    public sealed class RawLineSource
    {
        public RawLineSource(ObjectId id, int segment)
        {
            Id = id;
            Segment = segment;
        }

        public ObjectId Id { get; }

        /// <summary>Đoạn của polyline (−1 = Line).</summary>
        public int Segment { get; }
    }

    /// <summary>
    /// Nét CAD có thể là mặt tường trong không gian đang vẽ (spec walls/door-free-place.md phần 2): Line + đoạn THẲNG của polyline (không phải nét tool, layer đang hiện) và nét
    /// trong xref (chỉ để nhận tường — không cắt). Block thường bỏ qua (đồ nội thất dễ ra cặp nét giả). Đọc MỘT lần khi vào lệnh / sau mỗi lần cắt; chỉ đọc.
    /// Dùng chung Đặt cửa (cắt nét) và Đặt đồ nội thất (chỉ áp vào — chuyển từ module Tường 23/12).
    /// </summary>
    public sealed class RawLines
    {
        private const int MaxDepth = 3;

        private static readonly RXClass LineClass = RXObject.GetClass(typeof(Line));
        private static readonly RXClass PolylineClass = RXObject.GetClass(typeof(Polyline));
        private static readonly RXClass ReferenceClass = RXObject.GetClass(typeof(BlockReference));

        private RawLines(List<RawLineSource> sources, List<RawSegment> segments, List<(Vector2, Vector2, double)> doors)
        {
            Sources = sources;
            Index = new RawWallIndex(segments);
            Doors = doors;
        }

        public IReadOnlyList<RawLineSource> Sources { get; }

        public RawWallIndex Index { get; }

        /// <summary>Cửa tự do mặt bằng đang có (tâm, hướng, rộng) — thành ô cửa của tường tạm để không đặt chồng.</summary>
        public IReadOnlyList<(Vector2 Center, Vector2 Direction, double Width)> Doors { get; }

        public static RawLines Empty() => new RawLines(new List<RawLineSource>(), new List<RawSegment>(), new List<(Vector2, Vector2, double)>());

        public static RawLines Collect(Transaction tr, Database db)
        {
            var sources = new List<RawLineSource>();
            var segments = new List<RawSegment>();
            var doors = new List<(Vector2, Vector2, double)>();
            var layers = new Dictionary<ObjectId, (bool Hidden, bool Locked)>();
            var space = (BlockTableRecord)tr.GetObject(db.CurrentSpaceId, OpenMode.ForRead);
            foreach (ObjectId id in space)
            {
                if (id.IsErased)
                {
                    continue;
                }

                if (id.ObjectClass.IsDerivedFrom(ReferenceClass))
                {
                    var reference = (BlockReference)tr.GetObject(id, OpenMode.ForRead);
                    if (FreeDoorEntities.Read(tr, reference) is FreeDoor door)
                    {
                        if (FreeDoors.IsPlan(door))
                        {
                            Vector2 x = new Vector2(Math.Cos(reference.Rotation), Math.Sin(reference.Rotation));
                            doors.Add((new Vector2(reference.Position.X, reference.Position.Y), x, door.Opening.Width));
                        }

                        continue;
                    }

                    if (reference.Visible && !State(tr, reference.LayerId, layers).Hidden
                        && tr.GetObject(reference.BlockTableRecord, OpenMode.ForRead) is BlockTableRecord definition && definition.IsFromExternalReference && definition.IsResolved)
                    {
                        AddXref(tr, definition, reference.BlockTransform, segments, sources, layers, 1);
                    }

                    continue;
                }

                bool line = id.ObjectClass.IsDerivedFrom(LineClass);
                if (!line && !id.ObjectClass.IsDerivedFrom(PolylineClass))
                {
                    continue;
                }

                var entity = (Entity)tr.GetObject(id, OpenMode.ForRead);
                (bool hidden, bool locked) = State(tr, entity.LayerId, layers);
                if (!entity.Visible || hidden || LayerLinetypeScales.HasToolData(entity))
                {
                    continue; // nét tool (tường, chỉ, bộ triển khai…) — không phải tường CAD
                }

                if (entity is Line l)
                {
                    Add(segments, sources, new RawLineSource(id, -1), l.StartPoint, l.EndPoint, !locked);
                }
                else if (entity is Polyline polyline)
                {
                    bool flat = polyline.Normal.IsParallelTo(Vector3d.ZAxis) && polyline.Normal.Z > 0; // OCS = WCS → cắt bằng toạ độ 2D được
                    int count = polyline.Closed ? polyline.NumberOfVertices : polyline.NumberOfVertices - 1;
                    for (int k = 0; k < count; k++)
                    {
                        if (polyline.GetSegmentType(k) == SegmentType.Line)
                        {
                            LineSegment3d s = polyline.GetLineSegmentAt(k);
                            Add(segments, sources, new RawLineSource(id, k), s.StartPoint, s.EndPoint, !locked && flat);
                        }
                    }
                }
            }

            return new RawLines(sources, segments, doors);
        }

        private static void AddXref(Transaction tr, BlockTableRecord definition, Matrix3d transform, List<RawSegment> segments, List<RawLineSource> sources,
            Dictionary<ObjectId, (bool, bool)> layers, int depth)
        {
            foreach (ObjectId id in definition)
            {
                if (id.IsErased)
                {
                    continue;
                }

                if (id.ObjectClass.IsDerivedFrom(ReferenceClass))
                {
                    if (depth < MaxDepth && tr.GetObject(id, OpenMode.ForRead) is BlockReference nested && nested.Visible
                        && tr.GetObject(nested.BlockTableRecord, OpenMode.ForRead) is BlockTableRecord inner && inner.IsFromExternalReference && inner.IsResolved)
                    {
                        AddXref(tr, inner, transform * nested.BlockTransform, segments, sources, layers, depth + 1); // xref lồng xref
                    }

                    continue;
                }

                bool isLine = id.ObjectClass.IsDerivedFrom(LineClass);
                if (!isLine && !id.ObjectClass.IsDerivedFrom(PolylineClass))
                {
                    continue;
                }

                var entity = (Entity)tr.GetObject(id, OpenMode.ForRead);
                if (!entity.Visible || State(tr, entity.LayerId, layers).Item1)
                {
                    continue;
                }

                if (entity is Line line)
                {
                    Add(segments, sources, new RawLineSource(ObjectId.Null, -1), line.StartPoint.TransformBy(transform), line.EndPoint.TransformBy(transform), false);
                }
                else if (entity is Polyline polyline)
                {
                    int count = polyline.Closed ? polyline.NumberOfVertices : polyline.NumberOfVertices - 1;
                    for (int k = 0; k < count; k++)
                    {
                        if (polyline.GetSegmentType(k) == SegmentType.Line)
                        {
                            LineSegment3d s = polyline.GetLineSegmentAt(k);
                            Add(segments, sources, new RawLineSource(ObjectId.Null, k), s.StartPoint.TransformBy(transform), s.EndPoint.TransformBy(transform), false);
                        }
                    }
                }
            }
        }

        private static void Add(List<RawSegment> segments, List<RawLineSource> sources, RawLineSource source, Point3d a, Point3d b, bool cuttable)
        {
            var line = new Segment2(new Vector2(a.X, a.Y), new Vector2(b.X, b.Y));
            if (line.Length < RawWallIndex.MinOverlap)
            {
                return;
            }

            segments.Add(new RawSegment(line, sources.Count, cuttable));
            sources.Add(source);
        }

        private static (bool Hidden, bool Locked) State(Transaction tr, ObjectId layerId, Dictionary<ObjectId, (bool Hidden, bool Locked)> cache)
        {
            if (!cache.TryGetValue(layerId, out (bool Hidden, bool Locked) state))
            {
                state = tr.GetObject(layerId, OpenMode.ForRead) is LayerTableRecord layer ? (layer.IsOff || layer.IsFrozen, layer.IsLocked) : (false, false);
                cache[layerId] = state;
            }

            return state;
        }
    }
}
