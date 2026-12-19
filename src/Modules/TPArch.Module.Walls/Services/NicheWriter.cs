using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.Runtime;
using TPArch.Cad.AutoCAD;
using TPArch.Cad.AutoCAD.Interop;
using TPArch.Cad.AutoCAD.Walls;
using TPArch.Core.Geometry;
using TPArch.Core.Interop;
using TPArch.Core.Persistence;
using TPArch.Core.Settings;
using TPArch.Core.Walls;
using Polyline = Autodesk.AutoCAD.DatabaseServices.Polyline;

namespace TPArch.Module.Walls.Services
{
    /// <summary>
    /// Ghi HỐC TƯỜNG (spec walls/niche.md, người dùng chốt 18/12 "polyline thường, không phải block"): MỘT polyline kín layer nét thấy (<see cref="NicheEntities"/>) + tác động lên tường
    /// chứa nó, theo chỗ gắn (<see cref="NicheHosts"/>):
    /// <list type="bullet">
    /// <item>tường TP-Arch → tường tự khoét khi vẽ lại (<see cref="WallRenderer"/> gắn hốc lúc tính hình — không đổi dữ liệu tường);</item>
    /// <item>tường nét CAD (Line / Polyline thường, nền đối tác đã chép vào) → cắt nét mặt tường ở miệng hốc, vẽ nét cắt quanh hốc (thuộc tính như nét mặt tường), khoét hatch tường
    /// ("chọn 1, nhưng tool tự trim hatch tường luôn" — 18/12);</item>
    /// <item>nét nằm trong xref / block → vùng che VỪA KHÍT hốc (không lòi ra ngoài mặt tường);</item>
    /// <item>không có tường → chỉ polyline hốc (vẽ trên bản vẽ trống vẫn được — AGENTS mục 34).</item>
    /// </list>
    /// Dời / sửa / xóa hốc → trả nét / hatch như cũ (dấu <see cref="NicheMark"/>) rồi làm lại ở chỗ mới. Mọi thứ trong CÙNG transaction của lệnh → một bước UNDO.
    /// </summary>
    internal static class NicheWriter
    {
        private static readonly RXClass LineClass = RXObject.GetClass(typeof(Line));
        private static readonly RXClass PolylineClass = RXObject.GetClass(typeof(Polyline));
        private static readonly RXClass HatchClass = RXObject.GetClass(typeof(Hatch));
        private static readonly RXClass ReferenceClass = RXObject.GetClass(typeof(BlockReference));
        private static readonly RXClass CurveClass = RXObject.GetClass(typeof(Curve));

        /// <summary>Số đoạn nét tối đa duyệt trong một xref / block khi tìm mặt tường cho hốc.</summary>
        private const int MaxNestedSegments = 200000;

        /// <summary>
        /// Ghi hốc: mới (<paramref name="carrier"/> null — vào <paramref name="spaceId"/>) hoặc vẽ lại polyline hốc có sẵn (giữ handle, layer, màu người dùng đặt). Bỏ tác động cũ,
        /// tìm chỗ gắn ở chỗ mới, làm tác động mới, vẽ lại tường TP-Arch chạm hốc cũ / mới. Polyline là bản COPY (handle khác lúc ghi) → hốc mới (mã mới), không đụng tác động của bản gốc.
        /// Trả polyline hốc.
        /// </summary>
        public static ObjectId Write(Transaction tr, Database db, ProjectSettings settings, Polyline? carrier, WallNiche niche, Vector2 origin, Vector2 dir, ObjectId spaceId,
            ICollection<string> warnings)
        {
            NicheRules.Normalize(niche);
            var areas = new List<IReadOnlyList<Vector2>>();
            bool refreshWalls = false;
            if (carrier != null)
            {
                spaceId = carrier.OwnerId;
                NicheMark? old = NicheEntities.ReadMark(carrier);
                if (old != null && old.Self == carrier.Handle.Value)
                {
                    refreshWalls |= Remove(tr, db, carrier.OwnerId, old);
                    if (old.Loop.Count >= 3)
                    {
                        areas.Add(old.Loop);
                    }
                }
                else if (old != null)
                {
                    niche.Id = WallNiche.CreateNew().Id; // bản COPY / dán: hốc riêng
                }
            }

            var placed = new PlacedNiche(niche, origin, dir);
            List<Vector2> outline = NicheRules.WorldOutline(placed);
            areas.Add(outline);
            var space = (BlockTableRecord)tr.GetObject(spaceId.IsNull ? db.CurrentSpaceId : spaceId, OpenMode.ForRead);
            Polyline polyline;
            if (carrier is null)
            {
                polyline = new Polyline();
                SetVertices(polyline, outline.Select(p => (p, 0.0)).ToList());
                polyline.Closed = true;
                polyline.SetDatabaseDefaults(db);
                polyline.LayerId = SymbolTables.EnsureLayer(tr, db, settings.GetLayer(LayerIds.Seen));
                space.UpgradeOpen();
                tr.AppendTo(space, polyline);
            }
            else
            {
                polyline = (Polyline)tr.GetObject(carrier.ObjectId, OpenMode.ForWrite, false, true);
                if (!NicheRules.SameOutline(NicheEntities.Vertices(polyline), outline, 0.01))
                {
                    SetVertices(polyline, outline.Select(p => (p, 0.0)).ToList());
                }

                polyline.Closed = true;
            }

            var mark = new NicheMark { Id = niche.Id };
            mark.Loop.AddRange(outline);
            mark.Host = Detect(tr, space, placed, out List<Wall> walls);
            niche.Host = mark.Host;
            switch (mark.Host)
            {
                case NicheHosts.Wall:
                    refreshWalls = true;
                    break;
                case NicheHosts.Cad:
                    ApplyCad(tr, db, space, placed, polyline, mark);
                    break;
                case NicheHosts.Mask:
                    ApplyMask(tr, db, space, polyline, outline, mark);
                    break;
            }

            EnvelopeStore.Write(tr, polyline, NicheStorage.Serializer.Wrap(niche));
            Fingerprints.Stamp(tr, polyline, niche.Id, BimKinds.Niche);
            NicheEntities.WriteMark(tr, polyline, mark);
            ToTop(tr, polyline);
            if (refreshWalls)
            {
                new WallColumnRefresher().Refresh(tr, db, space.ObjectId, areas, warnings); // tường TP-Arch chạm hốc cũ / mới vẽ lại (khoét / lấp)
            }

            return polyline.ObjectId;
        }

        /// <summary>
        /// Hốc vẽ trước 19/12 có miệng ở mặt LÕI tường có trát (lệch vào trong đúng bề dày vữa) → ghi lại polyline (cùng handle, layer, màu) + dữ liệu theo <paramref name="placed"/>
        /// (miệng trên mặt hoàn thiện — Core <see cref="NicheRules.ShiftMouth"/>). Gọi trong lệnh (bộ vẽ tường). Không mở được → bỏ qua.
        /// </summary>
        internal static void Realign(Transaction tr, Database db, PlacedNiche placed)
        {
            if (placed.Handle == 0 || !db.TryGetObjectId(new Handle(placed.Handle), out ObjectId id) || id.IsErased
                || !(tr.GetObject(id, OpenMode.ForWrite, false, true) is Polyline polyline))
            {
                return;
            }

            List<Vector2> outline = NicheRules.WorldOutline(placed);
            SetVertices(polyline, outline.Select(p => (p, 0.0)).ToList());
            polyline.Closed = true;
            EnvelopeStore.Write(tr, polyline, NicheStorage.Serializer.Wrap(placed.Niche));
            if (NicheEntities.ReadMark(polyline) is NicheMark mark && mark.Self == polyline.Handle.Value)
            {
                mark.Loop.Clear();
                mark.Loop.AddRange(outline); // hình khớp dấu → bộ theo dõi không coi là người dùng sửa
                NicheEntities.WriteMark(tr, polyline, mark);
            }
        }

        /// <summary>
        /// Polyline hốc bị xóa (ERASE / Ctrl+X) → trả nét / hatch tường CAD như cũ, xóa nét cắt / vùng che, tường TP-Arch lấp lại hốc. Đọc dấu XData của polyline đã xóa.
        /// </summary>
        public static void Erased(Transaction tr, Database db, DBObject erased, ICollection<string> warnings)
        {
            NicheMark? mark = NicheEntities.ReadMark(erased);
            if (mark is null || mark.Self != erased.Handle.Value)
            {
                return; // bản chép chưa từng được tool ghi — không có gì để trả
            }

            if (erased.OwnerId.IsErased)
            {
                return;
            }

            bool walls = Remove(tr, db, erased.OwnerId, mark);
            if (walls && mark.Loop.Count >= 3)
            {
                new WallColumnRefresher().Refresh(tr, db, erased.OwnerId, new List<IReadOnlyList<Vector2>> { mark.Loop }, warnings);
            }
        }

        /// <summary>Hình polyline không còn là hốc (kéo grip thành hình lạ) → bỏ tác động, giữ hình người dùng (không trả về — AGENTS mục 29).</summary>
        public static void Release(Transaction tr, Database db, Polyline carrier, ICollection<string> warnings)
        {
            NicheMark? mark = NicheEntities.ReadMark(carrier);
            var areas = new List<IReadOnlyList<Vector2>>();
            bool walls = false;
            if (mark != null && mark.Self == carrier.Handle.Value)
            {
                walls = Remove(tr, db, carrier.OwnerId, mark);
                areas.Add(mark.Loop);
            }

            var writable = (Polyline)tr.GetObject(carrier.ObjectId, OpenMode.ForWrite, false, true);
            var next = new NicheMark { Id = mark?.Id ?? string.Empty, Host = NicheHosts.None };
            next.Loop.AddRange(NicheEntities.Vertices(writable));
            NicheEntities.WriteMark(tr, writable, next);
            if (walls)
            {
                new WallColumnRefresher().Refresh(tr, db, writable.OwnerId, areas, warnings);
            }
        }

        /// <summary>Hốc cần ghi lại: bản chép, hình khác lần ghi trước (dời / xoay / soi gương / grip).</summary>
        public static bool Changed(Polyline carrier)
        {
            NicheMark? mark = NicheEntities.ReadMark(carrier);
            return mark is null || mark.Self != carrier.Handle.Value || !NicheRules.SameOutline(NicheEntities.Vertices(carrier), mark.Loop, 0.01);
        }

        // ---------- Chỗ gắn ----------

        /// <summary>Tường TP-Arch → nét mặt tường CAD → nét trong xref / block → không có.</summary>
        private static string Detect(Transaction tr, BlockTableRecord space, PlacedNiche placed, out List<Wall> walls)
        {
            walls = WallsIn(tr, space);
            if (NicheRules.OnWall(walls, placed))
            {
                return NicheHosts.Wall;
            }

            var mouth = new Segment2(placed.Origin, placed.End);
            if (FindFace(tr, space, mouth) != null)
            {
                return NicheHosts.Cad;
            }

            return NestedFace(tr, space, mouth) ? NicheHosts.Mask : NicheHosts.None;
        }

        private static List<Wall> WallsIn(Transaction tr, BlockTableRecord space)
        {
            var walls = new List<Wall>();
            var ignored = new List<string>();
            foreach (ObjectId id in space)
            {
                if ((id.ObjectClass.IsDerivedFrom(ReferenceClass) || id.ObjectClass.IsDerivedFrom(CurveClass)) && WallSelection.TryRead(tr, id, ignored) is WallItem item)
                {
                    walls.Add(item.Wall);
                }
            }

            return walls;
        }

        /// <summary>Nét CAD thường (không phải nét tool vẽ) — Line / Polyline thẳng ở mặt tường.</summary>
        private static bool IsUserCurve(Transaction tr, Entity entity)
        {
            if (NicheEntities.IsCarrier(entity) || NicheEntities.IsPart(entity) || WallEntities.RegionLoopTag(entity) != null)
            {
                return false;
            }

            using (ResultBuffer? data = entity.GetXDataForApplication(WallEntities.CarrierApp))
            {
                if (data != null)
                {
                    return false;
                }
            }

            return entity.ExtensionDictionary.IsNull || Fingerprints.Read(tr, entity) is null;
        }

        /// <summary>Nét CAD có một đoạn thẳng chứa trọn đoạn <paramref name="gap"/> (sai số <see cref="NicheRules.CadTolerance"/>); không có → null.</summary>
        private static Curve? FindFace(Transaction tr, BlockTableRecord space, Segment2 gap)
        {
            foreach (ObjectId id in space)
            {
                if (id.IsErased || !(id.ObjectClass.IsDerivedFrom(LineClass) || id.ObjectClass.IsDerivedFrom(PolylineClass)))
                {
                    continue;
                }

                var curve = (Curve)tr.GetObject(id, OpenMode.ForRead);
                if (Segments(curve).Any(s => Covers(s, gap)) && IsUserCurve(tr, curve))
                {
                    return curve;
                }
            }

            return null;
        }

        /// <summary>Đoạn thẳng của Line / Polyline (bỏ cung).</summary>
        internal static IEnumerable<Segment2> Segments(Curve curve)
        {
            if (curve is Line line)
            {
                yield return new Segment2(new Vector2(line.StartPoint.X, line.StartPoint.Y), new Vector2(line.EndPoint.X, line.EndPoint.Y));
                yield break;
            }

            if (curve is Polyline polyline)
            {
                int n = polyline.NumberOfVertices;
                int last = polyline.Closed ? n : n - 1;
                for (int i = 0; i < last; i++)
                {
                    if (Math.Abs(polyline.GetBulgeAt(i)) > 1e-9)
                    {
                        continue;
                    }

                    Point2d a = polyline.GetPoint2dAt(i);
                    Point2d b = polyline.GetPoint2dAt((i + 1) % n);
                    yield return new Segment2(new Vector2(a.X, a.Y), new Vector2(b.X, b.Y));
                }
            }
        }

        private static bool Covers(Segment2 segment, Segment2 gap) =>
            !segment.IsDegenerate && segment.DistanceTo(gap.Start) <= NicheRules.CadTolerance && segment.DistanceTo(gap.End) <= NicheRules.CadTolerance;

        /// <summary>Miệng hốc nằm trên nét trong xref / block (bản chèn có khung bao chứa miệng hốc).</summary>
        private static bool NestedFace(Transaction tr, BlockTableRecord space, Segment2 mouth)
        {
            Vector2 middle = (mouth.Start + mouth.End) / 2;
            foreach (ObjectId id in space)
            {
                if (id.IsErased || !id.ObjectClass.IsDerivedFrom(ReferenceClass))
                {
                    continue;
                }

                var reference = (BlockReference)tr.GetObject(id, OpenMode.ForRead);
                if (!reference.Visible || !Contains(reference, middle))
                {
                    continue;
                }

                int budget = MaxNestedSegments;
                if (NestedSegments(tr, reference.BlockTableRecord, reference.BlockTransform, 0, ref budget).Any(s => Covers(s, mouth)))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>Đoạn thẳng của mọi Line / Polyline trong định nghĩa block (lồng nhau tới 4 cấp), toạ độ bản vẽ.</summary>
        internal static IEnumerable<Segment2> NestedSegments(Transaction tr, ObjectId blockId, Matrix3d transform, int depth, ref int budget)
        {
            var result = new List<Segment2>();
            Collect(tr, blockId, transform, depth, ref budget, result);
            return result;
        }

        private static void Collect(Transaction tr, ObjectId blockId, Matrix3d transform, int depth, ref int budget, List<Segment2> result)
        {
            if (depth > 4 || budget <= 0 || blockId.IsNull || blockId.IsErased)
            {
                return;
            }

            var block = (BlockTableRecord)tr.GetObject(blockId, OpenMode.ForRead);
            foreach (ObjectId id in block)
            {
                if (budget <= 0)
                {
                    return;
                }

                if (id.ObjectClass.IsDerivedFrom(LineClass) || id.ObjectClass.IsDerivedFrom(PolylineClass))
                {
                    var curve = (Curve)tr.GetObject(id, OpenMode.ForRead);
                    foreach (Segment2 s in Segments(curve))
                    {
                        Point3d a = new Point3d(s.Start.X, s.Start.Y, 0).TransformBy(transform);
                        Point3d b = new Point3d(s.End.X, s.End.Y, 0).TransformBy(transform);
                        result.Add(new Segment2(new Vector2(a.X, a.Y), new Vector2(b.X, b.Y)));
                        budget--;
                    }
                }
                else if (id.ObjectClass.IsDerivedFrom(ReferenceClass))
                {
                    var nested = (BlockReference)tr.GetObject(id, OpenMode.ForRead);
                    if (nested.Visible)
                    {
                        Collect(tr, nested.BlockTableRecord, transform * nested.BlockTransform, depth + 1, ref budget, result);
                    }
                }
            }
        }

        private static bool Contains(Entity entity, Vector2 point)
        {
            try
            {
                Extents3d box = entity.GeometricExtents;
                const double pad = 50;
                return point.X >= box.MinPoint.X - pad && point.X <= box.MaxPoint.X + pad && point.Y >= box.MinPoint.Y - pad && point.Y <= box.MaxPoint.Y + pad;
            }
            catch (Autodesk.AutoCAD.Runtime.Exception)
            {
                return false; // không có khung bao (block rỗng, xref chưa nạp)
            }
        }

        // ---------- Tường nét CAD ----------

        private static void ApplyCad(Transaction tr, Database db, BlockTableRecord space, PlacedNiche placed, Polyline carrier, NicheMark mark)
        {
            space.UpgradeOpen();
            Curve? sample = null;

            // Hatch trước (bỏ liên kết với nét mặt tường sắp bị cắt).
            Vector2 probe = (placed.Origin + placed.End) / 2 + (placed.Inward * Math.Max(0.5, Math.Min(5, NicheRules.DepthAt(placed.Niche, placed.Niche.Width / 2) / 2)));
            foreach (ObjectId id in space)
            {
                if (id.IsErased || !id.ObjectClass.IsDerivedFrom(HatchClass))
                {
                    continue;
                }

                var hatch = (Hatch)tr.GetObject(id, OpenMode.ForRead);
                if (!Contains(hatch, probe) || !Inside(hatch, probe) || !IsUserCurveOwner(tr, hatch))
                {
                    continue;
                }

                try
                {
                    hatch.UpgradeOpen();
                    if (hatch.Associative)
                    {
                        hatch.Associative = false;
                    }

                    (Point2dCollection vertices, DoubleCollection bulges) = Loop(mark.Loop);
                    hatch.AppendLoop(HatchLoopTypes.Polyline, vertices, bulges);
                    hatch.EvaluateHatch(true);
                    mark.Hatches.Add(hatch.Handle.Value);
                }
                catch (Autodesk.AutoCAD.Runtime.Exception ex)
                {
                    WallsRuntime.Logger?.Error("Không khoét được hatch tường quanh hốc.", ex);
                }
            }

            foreach (Segment2 gap in NicheRules.CadGaps(placed))
            {
                if (FindFace(tr, space, gap) is Curve face)
                {
                    sample ??= face;
                    if (Break(tr, space, face, gap))
                    {
                        mark.Gaps.Add((gap.Start, gap.End));
                    }
                }
            }

            foreach (List<Vector2> cut in NicheRules.CadCuts(placed).Where(c => c.Count >= 2))
            {
                var line = new Polyline();
                SetVertices(line, cut.Select(p => (p, 0.0)).ToList());
                line.SetDatabaseDefaults(db);
                if (sample != null && !sample.IsErased)
                {
                    line.SetPropertiesFrom(sample); // nét cắt như nét mặt tường (layer, màu, nét, độ dày)
                }
                else
                {
                    line.LayerId = carrier.LayerId;
                }

                AppendAsIs(tr, space, line);
                NicheEntities.MarkPart(tr, line, mark.Id);
                mark.Parts.Add(line.Handle.Value);
            }
        }

        private static bool IsUserCurveOwner(Transaction tr, Entity entity) => entity.ExtensionDictionary.IsNull || Fingerprints.Read(tr, entity) is null;

        /// <summary>Cắt nét mặt tường ở khoảng <paramref name="gap"/>: phần nằm trong khoảng bỏ, phần còn lại thành nét mới cùng thuộc tính; nét gốc xóa.</summary>
        private static bool Break(Transaction tr, BlockTableRecord space, Curve face, Segment2 gap)
        {
            try
            {
                Point3d pa = face.GetClosestPointTo(new Point3d(gap.Start.X, gap.Start.Y, face.StartPoint.Z), false);
                Point3d pb = face.GetClosestPointTo(new Point3d(gap.End.X, gap.End.Y, face.StartPoint.Z), false);
                double ta = face.GetParameterAtPoint(pa);
                double tb = face.GetParameterAtPoint(pb);
                if (ta > tb)
                {
                    (ta, tb) = (tb, ta);
                }

                var parameters = new DoubleCollection();
                bool closed = face.Closed;
                if (closed || ta > face.StartParam + 1e-9)
                {
                    parameters.Add(ta);
                }

                if (closed || tb < face.EndParam - 1e-9)
                {
                    parameters.Add(tb);
                }

                var keep = new List<Curve>();
                if (parameters.Count > 0)
                {
                    using (DBObjectCollection pieces = face.GetSplitCurves(parameters))
                    {
                        foreach (DBObject piece in pieces)
                        {
                            if (piece is Curve curve && !InGap(curve, gap))
                            {
                                keep.Add(curve);
                            }
                            else
                            {
                                piece.Dispose();
                            }
                        }
                    }
                }

                foreach (Curve curve in keep)
                {
                    AppendAsIs(tr, space, curve);
                }

                face.UpgradeOpen();
                face.Erase();
                return true;
            }
            catch (Autodesk.AutoCAD.Runtime.Exception ex)
            {
                WallsRuntime.Logger?.Error("Không cắt được nét mặt tường ở miệng hốc.", ex);
                return false;
            }
        }

        /// <summary>Mảnh nét nằm trong khoảng hở (điểm giữa trên đoạn miệng hốc).</summary>
        private static bool InGap(Curve curve, Segment2 gap)
        {
            Point3d middle = curve.GetPointAtParameter((curve.StartParam + curve.EndParam) / 2);
            var m = new Vector2(middle.X, middle.Y);
            double t = (m - gap.Start).Dot(gap.Direction);
            return gap.DistanceTo(m) <= NicheRules.CadTolerance && t > -NicheRules.CadTolerance && t < gap.Length + NicheRules.CadTolerance;
        }

        private static bool Inside(Hatch hatch, Vector2 point)
        {
            int crossings = 0;
            try
            {
                for (int i = 0; i < hatch.NumberOfLoops; i++)
                {
                    List<Vector2> ring = Ring(hatch.GetLoopAt(i));
                    for (int k = 0; k < ring.Count; k++)
                    {
                        Vector2 a = ring[k];
                        Vector2 b = ring[(k + 1) % ring.Count];
                        if ((a.Y > point.Y) != (b.Y > point.Y) && point.X < a.X + ((point.Y - a.Y) / (b.Y - a.Y) * (b.X - a.X)))
                        {
                            crossings++;
                        }
                    }
                }
            }
            catch (Autodesk.AutoCAD.Runtime.Exception)
            {
                return false;
            }

            return crossings % 2 == 1;
        }

        /// <summary>Vòng hatch thành đa giác (cung chia nhỏ).</summary>
        private static List<Vector2> Ring(HatchLoop loop)
        {
            var ring = new List<Vector2>();
            if (loop.IsPolyline)
            {
                foreach (BulgeVertex vertex in loop.Polyline)
                {
                    ring.Add(new Vector2(vertex.Vertex.X, vertex.Vertex.Y));
                }
            }
            else
            {
                foreach (Curve2d curve in loop.Curves)
                {
                    if (curve is LineSegment2d line)
                    {
                        ring.Add(new Vector2(line.StartPoint.X, line.StartPoint.Y));
                        continue;
                    }

                    Interval interval = curve.GetInterval();
                    for (int k = 0; k < 8; k++)
                    {
                        Point2d p = curve.EvaluatePoint(interval.LowerBound + ((interval.UpperBound - interval.LowerBound) * k / 8));
                        ring.Add(new Vector2(p.X, p.Y));
                    }
                }
            }

            if (ring.Count > 1 && ring[0].DistanceTo(ring[ring.Count - 1]) < 1e-6)
            {
                ring.RemoveAt(ring.Count - 1);
            }

            return ring;
        }

        private static (Point2dCollection Vertices, DoubleCollection Bulges) Loop(IReadOnlyList<Vector2> points)
        {
            var vertices = new Point2dCollection();
            var bulges = new DoubleCollection();
            foreach (Vector2 p in points.Concat(new[] { points[0] }))
            {
                vertices.Add(new Point2d(p.X, p.Y));
                bulges.Add(0);
            }

            return (vertices, bulges);
        }

        // ---------- Nét trong xref / block ----------

        private static void ApplyMask(Transaction tr, Database db, BlockTableRecord space, Polyline carrier, List<Vector2> outline, NicheMark mark)
        {
            try
            {
                var points = new Point2dCollection();
                foreach (Vector2 p in outline.Concat(new[] { outline[0] }))
                {
                    points.Add(new Point2d(p.X, p.Y));
                }

                var wipeout = new Wipeout();
                wipeout.SetDatabaseDefaults(db);
                wipeout.SetFrom(points, Vector3d.ZAxis);
                wipeout.LayerId = carrier.LayerId; // khung vùng che (WIPEOUTFRAME) trùng nét hốc → cùng layer
                space.UpgradeOpen();
                tr.AppendTo(space, wipeout);
                NicheEntities.MarkPart(tr, wipeout, mark.Id);
                mark.Parts.Add(wipeout.Handle.Value);
                ToTop(tr, wipeout);
            }
            catch (Autodesk.AutoCAD.Runtime.Exception ex)
            {
                WallsRuntime.Logger?.Error("Không tạo được vùng che cho hốc trên nét xref.", ex);
            }
        }

        // ---------- Trả lại như cũ ----------

        /// <summary>Bỏ tác động đã làm (dấu <paramref name="mark"/>): xóa nét cắt / vùng che, nối lại nét mặt tường, bỏ vòng khoét hatch. Trả true nếu hốc cũ gắn tường TP-Arch.</summary>
        private static bool Remove(Transaction tr, Database db, ObjectId spaceId, NicheMark mark)
        {
            foreach (long handle in mark.Parts)
            {
                if (Open(tr, db, handle) is Entity part && NicheEntities.IsPart(part))
                {
                    part.UpgradeOpen();
                    part.Erase();
                }
            }

            foreach ((Vector2 a, Vector2 b) in mark.Gaps)
            {
                Heal(tr, spaceId, a, b);
            }

            foreach (long handle in mark.Hatches)
            {
                if (Open(tr, db, handle) is Hatch hatch)
                {
                    RemoveLoop(hatch, mark.Loop);
                }
            }

            return mark.Host == NicheHosts.Wall;
        }

        private static DBObject? Open(Transaction tr, Database db, long handle)
        {
            if (handle == 0 || !db.TryGetObjectId(new Handle(handle), out ObjectId id) || id.IsErased)
            {
                return null;
            }

            try
            {
                return tr.GetObject(id, OpenMode.ForRead, false, true);
            }
            catch (Autodesk.AutoCAD.Runtime.Exception)
            {
                return null;
            }
        }

        private static void RemoveLoop(Hatch hatch, IReadOnlyList<Vector2> loop)
        {
            try
            {
                for (int i = hatch.NumberOfLoops - 1; i >= 0; i--)
                {
                    HatchLoop item = hatch.GetLoopAt(i);
                    if (item.IsPolyline && NicheRules.SameOutline(Ring(item), loop, 0.5))
                    {
                        hatch.UpgradeOpen();
                        hatch.RemoveLoopAt(i);
                        hatch.EvaluateHatch(true);
                        return;
                    }
                }
            }
            catch (Autodesk.AutoCAD.Runtime.Exception ex)
            {
                WallsRuntime.Logger?.Error("Không lấp lại hatch tường chỗ hốc cũ.", ex);
            }
        }

        /// <summary>
        /// Nối lại nét mặt tường ở chỗ hở <paramref name="a"/> → <paramref name="b"/>: mảnh chạm a + mảnh chạm b (thẳng hàng với khoảng hở) thành một nét; một polyline chạm cả hai
        /// đầu (polyline kín bị cắt) → khép lại. Người dùng đã sửa nét ở đó (không còn mảnh nào khớp) → để nguyên.
        /// </summary>
        private static void Heal(Transaction tr, ObjectId spaceId, Vector2 a, Vector2 b)
        {
            Segment2 gap = new Segment2(a, b);
            if (gap.IsDegenerate)
            {
                return;
            }

            Curve? first = null;
            Curve? second = null;
            var space = (BlockTableRecord)tr.GetObject(spaceId, OpenMode.ForRead);
            foreach (ObjectId id in space)
            {
                if (id.IsErased || !(id.ObjectClass.IsDerivedFrom(LineClass) || id.ObjectClass.IsDerivedFrom(PolylineClass)))
                {
                    continue;
                }

                var curve = (Curve)tr.GetObject(id, OpenMode.ForRead);
                if (curve.Closed || !IsUserCurve(tr, curve))
                {
                    continue;
                }

                bool atA = EndAt(curve, a, gap);
                bool atB = EndAt(curve, b, gap);
                if (atA && atB && curve is Polyline ring)
                {
                    ring.UpgradeOpen();
                    ring.Closed = true; // polyline kín bị cắt một chỗ → khép lại
                    Simplify(ring);
                    return;
                }

                if (atA && first is null)
                {
                    first = curve;
                }
                else if (atB && second is null)
                {
                    second = curve;
                }
            }

            if (first is null || second is null)
            {
                return;
            }

            List<(Vector2 Point, double Bulge)>? joined = NicheRules.JoinPieces(Chain(first), Chain(second), a, b);
            if (joined is null)
            {
                return;
            }

            if (first is Line firstLine && second is Line && joined.Count == 2)
            {
                firstLine.UpgradeOpen();
                firstLine.StartPoint = new Point3d(joined[0].Point.X, joined[0].Point.Y, firstLine.StartPoint.Z);
                firstLine.EndPoint = new Point3d(joined[1].Point.X, joined[1].Point.Y, firstLine.StartPoint.Z);
                second.UpgradeOpen();
                second.Erase();
                return;
            }

            Polyline target;
            Curve other;
            if (first is Polyline p1)
            {
                target = p1;
                other = second;
            }
            else if (second is Polyline p2)
            {
                target = p2;
                other = first;
            }
            else
            {
                target = new Polyline();
                target.SetPropertiesFrom(first);
                AppendAsIs(tr, space, target);
                first.UpgradeOpen();
                first.Erase();
                other = second;
            }

            target.UpgradeOpen();
            SetVertices(target, joined);
            other.UpgradeOpen();
            other.Erase();
        }

        /// <summary>Một đầu của nét nằm ở <paramref name="point"/> và nét đi ra theo hướng khoảng hở (thẳng hàng với mặt tường).</summary>
        private static bool EndAt(Curve curve, Vector2 point, Segment2 gap)
        {
            foreach (bool start in new[] { true, false })
            {
                Point3d end = start ? curve.StartPoint : curve.EndPoint;
                if (new Vector2(end.X, end.Y).DistanceTo(point) > NicheRules.CadTolerance)
                {
                    continue;
                }

                Vector3d tangent = curve.GetFirstDerivative(start ? curve.StartParam : curve.EndParam);
                var d = new Vector2(tangent.X, tangent.Y);
                if (d.Length > 1e-9 && Math.Abs(d.Normalized().Cross(gap.Direction)) <= 0.02)
                {
                    return true;
                }
            }

            return false;
        }

        private static List<(Vector2 Point, double Bulge)> Chain(Curve curve)
        {
            if (curve is Line line)
            {
                return new List<(Vector2, double)> { (new Vector2(line.StartPoint.X, line.StartPoint.Y), 0), (new Vector2(line.EndPoint.X, line.EndPoint.Y), 0) };
            }

            var polyline = (Polyline)curve;
            var chain = new List<(Vector2, double)>();
            for (int i = 0; i < polyline.NumberOfVertices; i++)
            {
                Point2d p = polyline.GetPoint2dAt(i);
                chain.Add((new Vector2(p.X, p.Y), polyline.GetBulgeAt(i)));
            }

            return chain;
        }

        /// <summary>Polyline vừa khép: bỏ đỉnh thẳng hàng ở chỗ nối (đỉnh đầu / cuối).</summary>
        private static void Simplify(Polyline ring)
        {
            int n = ring.NumberOfVertices;
            if (n < 4)
            {
                return;
            }

            foreach (int index in new[] { n - 1, 0 })
            {
                int count = ring.NumberOfVertices;
                int i = Math.Min(index, count - 1);
                int prev = (i - 1 + count) % count;
                int next = (i + 1) % count;
                if (Math.Abs(ring.GetBulgeAt(prev)) > 1e-9 || Math.Abs(ring.GetBulgeAt(i)) > 1e-9)
                {
                    continue;
                }

                Point2d p0 = ring.GetPoint2dAt(prev);
                Point2d p1 = ring.GetPoint2dAt(i);
                Point2d p2 = ring.GetPoint2dAt(next);
                var d1 = new Vector2(p1.X - p0.X, p1.Y - p0.Y);
                var d2 = new Vector2(p2.X - p1.X, p2.Y - p1.Y);
                if (d1.Length > 1e-9 && d2.Length > 1e-9 && Math.Abs(d1.Normalized().Cross(d2.Normalized())) <= 1e-6 && d1.Dot(d2) > 0)
                {
                    ring.RemoveVertexAt(i);
                }
            }
        }

        // ---------- Chung ----------

        /// <summary>Thêm nét giữ NGUYÊN thuộc tính của nét người dùng (không áp độ giãn nét theo layer của tool như <c>AppendTo</c>).</summary>
        private static void AppendAsIs(Transaction tr, BlockTableRecord space, Entity entity)
        {
            if (!space.IsWriteEnabled)
            {
                space.UpgradeOpen();
            }

            space.AppendEntity(entity);
            tr.AddNewlyCreatedDBObject(entity, true);
        }

        internal static void SetVertices(Polyline polyline, IReadOnlyList<(Vector2 Point, double Bulge)> points)
        {
            for (int i = 0; i < points.Count; i++)
            {
                var p = new Point2d(points[i].Point.X, points[i].Point.Y);
                if (i < polyline.NumberOfVertices)
                {
                    polyline.SetPointAt(i, p);
                    polyline.SetBulgeAt(i, points[i].Bulge);
                    polyline.SetStartWidthAt(i, 0);
                    polyline.SetEndWidthAt(i, 0);
                }
                else
                {
                    polyline.AddVertexAt(i, p, points[i].Bulge, 0, 0);
                }
            }

            while (polyline.NumberOfVertices > points.Count)
            {
                polyline.RemoveVertexAt(polyline.NumberOfVertices - 1);
            }
        }

        /// <summary>Hốc / vùng che nằm trên nét tường vẽ trước (vùng che phải che nét xref).</summary>
        private static void ToTop(Transaction tr, Entity entity)
        {
            try
            {
                var owner = (BlockTableRecord)tr.GetObject(entity.OwnerId, OpenMode.ForRead);
                var order = (DrawOrderTable)tr.GetObject(owner.DrawOrderTableId, OpenMode.ForWrite);
                order.MoveToTop(new ObjectIdCollection { entity.ObjectId });
            }
            catch (Autodesk.AutoCAD.Runtime.Exception ex)
            {
                WallsRuntime.Logger?.Error("Không đưa hốc lên trên.", ex);
            }
        }
    }
}
