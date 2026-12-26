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
using TPArch.Core.Walls;

namespace TPArch.Module.Walls.Services
{
    /// <summary>
    /// Cửa đặt trên tường chỉ là nét CAD (spec walls/door-free-place.md phần 2, chốt câu 1 "cắt nét thật"): cắt hở các nét tường đúng ô cửa + vẽ hai má cửa (Line thường, cùng layer /
    /// màu nét tường), NHỚ trong XData của block cửa (<see cref="RawDoorMark"/> — đọc được cả khi block đã xóa, như <c>MoldingTrims</c>). Xóa cửa → nét liền lại; dời / xoay / đổi rộng
    /// → trả nét rồi cắt lại ở chỗ mới; COPY → bản chép tự cắt chỗ của nó. Nét người dùng đã tự sửa → giữ, đếm để báo. Hình học: Core <see cref="RawDoorCuts"/>. Gọi trong lệnh
    /// (transaction ghi) — cùng một bước Ctrl+Z.
    /// </summary>
    internal static class RawDoorCutter
    {
        public const string App = "TPA_CUA_CAT";

        /// <summary>Dấu trên má cửa (handle block cửa) — má không bị nhận nhầm là mặt tường CAD khi rê cửa kế (hai má cửa hẹp song song, cách &lt; 600).</summary>
        public const string JambApp = "TPA_CUA_MA";

        private static readonly RXClass ReferenceClass = RXObject.GetClass(typeof(BlockReference));
        private static readonly RXClass LineClass = RXObject.GetClass(typeof(Line));
        private static readonly RXClass PolylineClass = RXObject.GetClass(typeof(Polyline));

        /// <summary>Dấu cắt của block cửa (kể cả block đã xóa — mở bằng openErased); không có → null.</summary>
        public static RawDoorMark? Read(DBObject? obj)
        {
            if (!(obj is BlockReference))
            {
                return null;
            }

            using (ResultBuffer? data = obj.GetXDataForApplication(App))
            {
                return data is null ? null : RawDoorMark.Decode(data.AsArray().Skip(1).Select(v => v.Value as string ?? string.Empty));
            }
        }

        /// <summary>Ghi dấu (handle, chỗ, góc, rộng hiện tại của bản chèn) lên block cửa (đã mở ghi).</summary>
        public static void Write(Transaction tr, BlockReference reference, RawDoorMark mark, double width)
        {
            SymbolTables.EnsureRegApp(tr, reference.Database, App);
            mark.Self = reference.Handle.Value;
            mark.At = new Vector2(reference.Position.X, reference.Position.Y);
            mark.Angle = reference.Rotation;
            mark.Mirrored = reference.ScaleFactors.X < 0;
            mark.Width = width;
            var values = new List<TypedValue> { new TypedValue((int)DxfCode.ExtendedDataRegAppName, App) };
            values.AddRange(mark.Encode().Select(s => new TypedValue((int)DxfCode.ExtendedDataAsciiString, s)));
            using (var rb = new ResultBuffer(values.ToArray()))
            {
                reference.XData = rb;
            }
        }

        /// <summary>Cửa đã là ô cửa của tường tool: bỏ dấu cửa đứng riêng / cửa trên nét CAD (đã mở ghi).</summary>
        public static void Unmark(BlockReference reference)
        {
            using (ResultBuffer? data = reference.GetXDataForApplication(App))
            {
                if (data is null)
                {
                    return;
                }
            }

            using (var rb = new ResultBuffer(new TypedValue((int)DxfCode.ExtendedDataRegAppName, App)))
            {
                reference.XData = rb; // chỉ còn tên ứng dụng = gỡ
            }
        }

        /// <summary>
        /// Cắt nét tường tạm <paramref name="raw"/> từ station <paramref name="start"/> tới <paramref name="end"/> (tính từ đầu tường tạm) + vẽ má cửa; ghi dấu lên block. Tường tạm không
        /// cắt được (xref / layer khóa) → chỉ ghi dấu rỗng (dời cửa sang nét cắt được thì cắt).
        /// </summary>
        public static RawDoorMark Cut(Transaction tr, Database db, BlockReference reference, RawWall raw, IReadOnlyList<RawLineSource> sources, double start, double end, double width)
        {
            var mark = new RawDoorMark();
            var space = (BlockTableRecord)tr.GetObject(reference.OwnerId, OpenMode.ForRead);
            Entity? style = null;
            double z = 0;
            var pieces = new List<Entity>(); // phần nét vừa tách trong lần cắt này (polyline chữ U: mặt kia nằm ở phần mới)
            if (raw.Cuttable)
            {
                foreach ((int source, double offset, bool cuttable) in raw.Lines.OrderBy(l => l.Source == raw.FaceLeft || l.Source == raw.FaceRight ? 0 : 1))
                {
                    if (!cuttable || source < 0 || source >= sources.Count || sources[source].Id.IsNull || sources[source].Id.IsErased)
                    {
                        continue;
                    }

                    Vector2 a = raw.PointAt(start, offset), b = raw.PointAt(end, offset);
                    var entity = (Entity)tr.GetObject(sources[source].Id, OpenMode.ForWrite, false, true);
                    RawDoorCut? cut = CutOne(tr, space, entity, a, b, pieces);
                    if (cut is null && entity is Polyline)
                    {
                        foreach (Entity piece in pieces.OfType<Polyline>().ToList())
                        {
                            if ((cut = CutOne(tr, space, piece, a, b, pieces)) != null)
                            {
                                entity = piece;
                                break;
                            }
                        }
                    }

                    if (cut != null)
                    {
                        mark.Cuts.Add(cut);
                        if (style is null || source == raw.FaceRight)
                        {
                            style = entity;
                            z = entity is Line line ? line.StartPoint.Z : entity is Polyline polyline ? polyline.Elevation : 0;
                        }
                    }
                }

                if (style != null)
                {
                    (Segment2 j1, Segment2 j2) = RawDoorCuts.Jambs(raw, start, end);
                    foreach (Segment2 j in new[] { j1, j2 })
                    {
                        var jamb = new Line(new Point3d(j.Start.X, j.Start.Y, z), new Point3d(j.End.X, j.End.Y, z));
                        jamb.SetPropertiesFrom(style); // cùng layer / màu / nét như mặt tường
                        Append(tr, space, jamb);
                        SymbolTables.EnsureRegApp(tr, db, JambApp);
                        using (var rb = new ResultBuffer(
                            new TypedValue((int)DxfCode.ExtendedDataRegAppName, JambApp),
                            new TypedValue((int)DxfCode.ExtendedDataAsciiString, reference.Handle.Value.ToString("X", System.Globalization.CultureInfo.InvariantCulture))))
                        {
                            jamb.XData = rb;
                        }

                        mark.Jambs.Add(new RawDoorJamb { Handle = jamb.Handle.Value, P = j.Start, Q = j.End });
                    }
                }
            }

            reference = reference.IsWriteEnabled ? reference : (BlockReference)tr.GetObject(reference.ObjectId, OpenMode.ForWrite, false, true);
            Write(tr, reference, mark, width);
            return mark;
        }

        /// <summary>Trả lại các nét đã cắt (nối theo hình — đầu nét đúng chỗ hở) + xóa má cửa còn đúng chỗ. Trả số nét người dùng đã sửa (giữ nguyên).</summary>
        public static int Restore(Transaction tr, Database db, ObjectId spaceId, RawDoorMark mark)
        {
            int kept = 0;
            List<ObjectId>? scan = null;
            foreach (RawDoorCut cut in Enumerable.Reverse(mark.Cuts))
            {
                Entity? a = EndAt(tr, db, cut.A, cut.GapA, spaceId, ref scan);
                Entity? b = EndAt(tr, db, cut.B, cut.GapB, spaceId, ref scan);
                if (a is null && b is null && Gone(db, cut.A) && Gone(db, cut.B))
                {
                    continue; // nét đã bị xóa hẳn (người dùng, hoặc chuẩn hóa nét thành tường tool) — không có gì để nối
                }

                if (a is null || b is null || !Join(tr, a, b, cut))
                {
                    kept++;
                }
            }

            foreach (RawDoorJamb jamb in mark.Jambs)
            {
                if (!db.TryGetObjectId(new Handle(jamb.Handle), out ObjectId id) || id.IsErased)
                {
                    continue; // người dùng đã xóa má
                }

                if (tr.GetObject(id, OpenMode.ForRead) is Line line && Matches(line, jamb))
                {
                    tr.GetObject(id, OpenMode.ForWrite, false, true).Erase();
                }
                else
                {
                    kept++;
                }
            }

            return kept;
        }

        /// <summary>Có block cửa trên nét CAD nào trong <paramref name="scope"/> vừa bị xóa / dời / xoay / COPY / đổi rộng (cần trả / cắt lại nét)?</summary>
        public static bool NeedsSync(Transaction tr, Database db, ICollection<long>? scope)
        {
            foreach (ObjectId id in Candidates(tr, db, scope))
            {
                var reference = (BlockReference)tr.GetObject(id, OpenMode.ForRead, true);
                if (!(Read(reference) is RawDoorMark mark))
                {
                    continue;
                }

                if (id.IsErased)
                {
                    if (mark.Self == id.Handle.Value && (mark.Cuts.Count > 0 || mark.Jambs.Count > 0) && !EditSync.IsBreakUp(EditSync.LastCommand(db)))
                    {
                        return true;
                    }

                    continue;
                }

                if (mark.Self != id.Handle.Value || Uncut(tr, db, reference, mark) || (FreeDoorEntities.Read(tr, reference) is FreeDoor door && Moved(reference, mark, door)))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// Đồng bộ sau lệnh AutoCAD (<c>TPA_OPENING_SYNC</c>): cửa bị xóa → trả nét; dời / xoay / đổi rộng → trả nét rồi cắt lại ở chỗ mới (không nằm trên cặp nét → đứng riêng, giữ
        /// dấu để lần dời sau vẫn cắt); bản COPY → cắt chỗ của nó. Trả số cửa đã xử lý; <paramref name="kept"/> = số nét người dùng đã sửa nên giữ; <paramref name="moved"/> nhận thêm cửa
        /// dời / chép mà không xoay (đặt lên tường vuông góc thì quay theo tường).
        /// </summary>
        public static int Sync(Transaction tr, Database db, WallRenderer renderer, ICollection<long>? scope, ICollection<ObjectId> moved, out int kept)
        {
            kept = 0;
            int count = 0;
            RawLines? lines = null;
            foreach (ObjectId id in Candidates(tr, db, scope).ToList())
            {
                var reference = (BlockReference)tr.GetObject(id, OpenMode.ForRead, true);
                if (!(Read(reference) is RawDoorMark mark))
                {
                    continue;
                }

                if (id.IsErased)
                {
                    if (mark.Self == id.Handle.Value && (mark.Cuts.Count > 0 || mark.Jambs.Count > 0) && !EditSync.IsBreakUp(EditSync.LastCommand(db))) // EXPLODE cửa: chỗ trống để nguyên
                    {
                        kept += Restore(tr, db, reference.OwnerId, mark);
                        count++;
                    }

                    continue;
                }

                bool uncut = Uncut(tr, db, reference, mark);
                if (!(FreeDoorEntities.Read(tr, reference) is FreeDoor door) || (mark.Self == id.Handle.Value && !uncut && !Moved(reference, mark, door)))
                {
                    continue;
                }

                if (mark.Self == id.Handle.Value && !uncut)
                {
                    kept += Restore(tr, db, reference.OwnerId, mark);
                }

                if (mark.SameAngle(reference.Rotation) && !mark.At.IsEqualTo(new Vector2(reference.Position.X, reference.Position.Y), 0.01))
                {
                    moved.Add(id);
                }

                lines = null; // nét vừa đổi → đọc lại
                Recut(tr, db, renderer, reference, door, ref lines);
                count++;
            }

            return count;
        }

        /// <summary>Sau khi tool vẽ lại / đổi một cửa trên nét CAD (đổi kiểu / rộng ở mini panel, bảng kiểu cửa): rộng khác lúc cắt → trả nét, cắt lại. Trả số nét người dùng đã sửa.</summary>
        public static int Refresh(Transaction tr, Database db, WallRenderer renderer, ObjectId id)
        {
            if (id.IsNull || id.IsErased || !(tr.GetObject(id, OpenMode.ForRead) is BlockReference reference) || !(Read(reference) is RawDoorMark mark)
                || mark.Self != id.Handle.Value || !(FreeDoorEntities.Read(tr, reference) is FreeDoor door) || !Moved(reference, mark, door))
            {
                return 0;
            }

            int kept = Restore(tr, db, reference.OwnerId, mark);
            RawLines? lines = null;
            Recut(tr, db, renderer, reference, door, ref lines);
            return kept;
        }

        /// <summary>
        /// Cửa của tường tool vừa thành cửa đứng riêng (chép ra chỗ trống, chạm cửa khác, kéo ra khỏi tường — <paramref name="pulled"/>): ghi dấu của Đặt cửa; nằm trên cặp nét CAD thì
        /// cắt nét luôn.
        /// </summary>
        public static void Adopt(Transaction tr, Database db, WallRenderer renderer, ObjectId id, bool pulled)
        {
            var reference = (BlockReference)tr.GetObject(id, OpenMode.ForRead);
            if (FreeDoorEntities.Read(tr, reference) is FreeDoor door)
            {
                RawLines? lines = null;
                Recut(tr, db, renderer, reference, door, ref lines, pulled);
            }
        }

        /// <summary>Cửa đứng riêng mà chỗ trống quanh nó đã có sẵn (tường của nó vừa bị EXPLODE thành nét người dùng): chỉ ghi dấu của Đặt cửa, không cắt, không vẽ má.</summary>
        public static void Stand(Transaction tr, ObjectId id)
        {
            var reference = (BlockReference)tr.GetObject(id, OpenMode.ForWrite, false, true);
            if (FreeDoorEntities.Read(tr, reference) is FreeDoor door)
            {
                Write(tr, reference, new RawDoorMark(), door.Opening.Width);
            }
        }

        /// <summary>Block cửa trên nét bị xóa bằng tool (mini panel) → trả nét TRƯỚC khi xóa. Trả số nét người dùng đã sửa.</summary>
        public static int BeforeErase(Transaction tr, Database db, ObjectId id)
        {
            if (id.IsNull || id.IsErased || !(tr.GetObject(id, OpenMode.ForRead) is BlockReference reference) || !(Read(reference) is RawDoorMark mark) || mark.Self != id.Handle.Value)
            {
                return 0;
            }

            return Restore(tr, db, reference.OwnerId, mark);
        }

        private static void Recut(Transaction tr, Database db, WallRenderer renderer, BlockReference reference, FreeDoor door, ref RawLines? lines, bool pulled = false)
        {
            var at = new Vector2(reference.Position.X, reference.Position.Y);
            var x = new Vector2(Math.Cos(reference.Rotation), Math.Sin(reference.Rotation));
            double width = door.Opening.Width;
            RawWall? raw = null;
            if (reference.OwnerId == db.CurrentSpaceId) // nét đọc theo không gian đang vẽ
            {
                lines ??= RawLines.Collect(tr, db);
                raw = lines.Index.Find(at, 1);
            }

            double station = raw is null ? 0 : (at - raw.Start).Dot(raw.Direction);
            if (raw is null || lines is null || Math.Abs(raw.Direction.Cross(x)) > 0.05 || station - (width / 2) < -1 || station + (width / 2) > raw.Length + 1)
            {
                var writable = (BlockReference)tr.GetObject(reference.ObjectId, OpenMode.ForWrite, false, true);
                Write(tr, writable, new RawDoorMark { Pulled = pulled || Read(reference)?.Pulled == true }, width); // đứng riêng — giữ dấu (dời tiếp lên nét thì cắt)
                return;
            }

            if (Math.Abs(raw.Thickness - door.Thickness) > 1)
            {
                door.Thickness = raw.Thickness; // dày khung theo tường mới
                renderer.RenderFreeDoor(reference.OwnerId, door, reference, at, reference.Rotation);
            }

            Cut(tr, db, reference, raw, lines.Sources, station - (width / 2), station + (width / 2), width);
        }

        /// <summary>Cửa vừa được OOPS đưa lại mà nét đã trả lúc xóa → phải cắt lại (nét còn hở = lúc xóa chưa kịp trả, để yên).</summary>
        private static bool Uncut(Transaction tr, Database db, BlockReference reference, RawDoorMark mark)
        {
            if (mark.Cuts.Count == 0 || mark.Self != reference.Handle.Value || !EditSync.WasRestored(db, mark.Self))
            {
                return false;
            }

            List<ObjectId>? scan = null;
            return !mark.Cuts.Any(c => EndAt(tr, db, c.A, c.GapA, reference.OwnerId, ref scan) != null && EndAt(tr, db, c.B, c.GapB, reference.OwnerId, ref scan) != null);
        }

        private static bool Moved(BlockReference reference, RawDoorMark mark, FreeDoor door) =>
            mark.Moved(new Vector2(reference.Position.X, reference.Position.Y), reference.Rotation, door.Opening.Width);

        /// <summary>Block trong phạm vi (null = mọi block của không gian đang vẽ).</summary>
        private static IEnumerable<ObjectId> Candidates(Transaction tr, Database db, ICollection<long>? scope)
        {
            if (scope is null)
            {
                foreach (ObjectId id in (BlockTableRecord)tr.GetObject(db.CurrentSpaceId, OpenMode.ForRead))
                {
                    if (id.ObjectClass.IsDerivedFrom(ReferenceClass))
                    {
                        yield return id;
                    }
                }

                yield break;
            }

            foreach (long handle in scope)
            {
                if (db.TryGetObjectId(new Handle(handle), out ObjectId id) && !id.IsNull && id.ObjectClass.IsDerivedFrom(ReferenceClass))
                {
                    yield return id;
                }
            }
        }

        private static RawDoorCut? CutOne(Transaction tr, BlockTableRecord space, Entity entity, Vector2 a, Vector2 b, List<Entity> pieces)
        {
            if (entity is Line line)
            {
                var segment = new Segment2(new Vector2(line.StartPoint.X, line.StartPoint.Y), new Vector2(line.EndPoint.X, line.EndPoint.Y));
                a = segment.PointAt(segment.ProjectParameter(a));
                b = segment.PointAt(segment.ProjectParameter(b));
                if (!(RawDoorCuts.SplitLine(segment.Start, segment.End, a, b) is { } split))
                {
                    return null;
                }

                var piece = new Line(new Point3d(split.Second.Item1.X, split.Second.Item1.Y, line.EndPoint.Z), line.EndPoint) { Thickness = line.Thickness };
                piece.SetPropertiesFrom(line); // layer / màu / nét / độ giãn như nét gốc
                line.EndPoint = new Point3d(split.First.Item2.X, split.First.Item2.Y, line.EndPoint.Z);
                Append(tr, space, piece);
                pieces.Add(piece);
                return new RawDoorCut { A = line.Handle.Value, B = piece.Handle.Value, GapA = split.First.Item2, GapB = split.Second.Item1 };
            }

            if (!(entity is Polyline polyline) || !polyline.Normal.IsParallelTo(Vector3d.ZAxis) || polyline.Normal.Z < 0)
            {
                return null;
            }

            List<BulgePoint> points = Points(polyline);
            int k = SegmentOf(points, polyline.Closed, a, b);
            if (k < 0)
            {
                return null;
            }

            var seg = new Segment2(points[k].Point, points[(k + 1) % points.Count].Point);
            a = seg.PointAt(seg.ProjectParameter(a));
            b = seg.PointAt(seg.ProjectParameter(b));
            (Vector2 near, Vector2 far) = RawDoorCuts.Order(seg.Start, a, b);
            if (polyline.Closed)
            {
                if (!(RawDoorCuts.OpenClosed(points, k, a, b) is List<BulgePoint> open))
                {
                    return null;
                }

                SetPoints(polyline, open);
                polyline.Closed = false;
                return new RawDoorCut { A = polyline.Handle.Value, B = polyline.Handle.Value, GapA = near, GapB = far };
            }

            if (!(RawDoorCuts.SplitOpen(points, k, a, b) is { } parts))
            {
                return null;
            }

            Polyline rest = polyline.ExtensionDictionary.IsNull
                ? (Polyline)polyline.Clone() // giữ bề rộng, LTGEN…
                : new Polyline { Elevation = polyline.Elevation, Normal = polyline.Normal, Plinegen = polyline.Plinegen }; // có dictionary: không chép (tránh hai chủ)
            if (!polyline.ExtensionDictionary.IsNull)
            {
                rest.SetPropertiesFrom(polyline);
                rest.AddVertexAt(0, Point2d.Origin, 0, 0, 0);
                rest.AddVertexAt(1, new Point2d(1, 0), 0, 0, 0);
            }

            SetPoints(polyline, parts.First);
            SetPoints(rest, parts.Second);
            Append(tr, space, rest);
            pieces.Add(rest);
            return new RawDoorCut { A = polyline.Handle.Value, B = rest.Handle.Value, GapA = near, GapB = far };
        }

        /// <summary>Nối hai bên chỗ hở: hai Line → A chạy tới đầu kia của B, xóa B; hai polyline (khác nhau) → nối, xóa B; một polyline hai đầu ở chỗ hở → khép lại.</summary>
        private static bool Join(Transaction tr, Entity a, Entity b, RawDoorCut cut)
        {
            if (a is Line la && b is Line lb && la.ObjectId != lb.ObjectId)
            {
                if (!(RawDoorCuts.JoinLines(Ends(la), Ends(lb), cut.GapA, cut.GapB) is { } joined))
                {
                    return false;
                }

                Writable(tr, la);
                double z = la.StartPoint.Z;
                la.StartPoint = new Point3d(joined.Start.X, joined.Start.Y, z);
                la.EndPoint = new Point3d(joined.End.X, joined.End.Y, z);
                Writable(tr, lb).Erase();
                return true;
            }

            if (a is Polyline pa && b is Polyline pb)
            {
                if (pa.ObjectId == pb.ObjectId)
                {
                    if (pa.Closed || !(RawDoorCuts.Close(Points(pa), cut.GapA, cut.GapB) is List<BulgePoint> closed))
                    {
                        return false;
                    }

                    Writable(tr, pa);
                    SetPoints(pa, closed);
                    pa.Closed = true;
                    return true;
                }

                if (pa.Closed || pb.Closed || !(RawDoorCuts.JoinOpen(Points(pa), Points(pb), cut.GapA, cut.GapB) is List<BulgePoint> merged))
                {
                    return false;
                }

                Writable(tr, pa);
                SetPoints(pa, merged);
                Writable(tr, pb).Erase();
                return true;
            }

            return false;
        }

        /// <summary>Nét (Line / polyline hở) có một đầu tại <paramref name="point"/>: thử handle đã nhớ trước, không được thì tìm trong không gian (nét đã được nối bởi cửa khác).</summary>
        private static Entity? EndAt(Transaction tr, Database db, long hint, Vector2 point, ObjectId spaceId, ref List<ObjectId>? scan)
        {
            if (db.TryGetObjectId(new Handle(hint), out ObjectId hinted) && !hinted.IsErased && tr.GetObject(hinted, OpenMode.ForRead) is Entity e && HasEnd(e, point))
            {
                return e;
            }

            if (scan is null)
            {
                scan = new List<ObjectId>();
                foreach (ObjectId id in (BlockTableRecord)tr.GetObject(spaceId, OpenMode.ForRead))
                {
                    if (!id.IsErased && (id.ObjectClass.IsDerivedFrom(LineClass) || id.ObjectClass.IsDerivedFrom(PolylineClass)))
                    {
                        scan.Add(id);
                    }
                }
            }

            foreach (ObjectId id in scan)
            {
                if (!id.IsErased && tr.GetObject(id, OpenMode.ForRead) is Entity candidate && !LayerLinetypeScales.HasToolData(candidate) && HasEnd(candidate, point))
                {
                    return candidate;
                }
            }

            return null;
        }

        private static bool Gone(Database db, long handle) => !db.TryGetObjectId(new Handle(handle), out ObjectId id) || id.IsErased;

        private static bool HasEnd(Entity entity, Vector2 point)
        {
            if (entity is Line line)
            {
                (Vector2 s, Vector2 e) = Ends(line);
                return s.IsEqualTo(point, RawDoorCuts.Same) || e.IsEqualTo(point, RawDoorCuts.Same);
            }

            if (entity is Polyline polyline && !polyline.Closed && polyline.NumberOfVertices >= 2)
            {
                Point2d s = polyline.GetPoint2dAt(0), e = polyline.GetPoint2dAt(polyline.NumberOfVertices - 1);
                return new Vector2(s.X, s.Y).IsEqualTo(point, RawDoorCuts.Same) || new Vector2(e.X, e.Y).IsEqualTo(point, RawDoorCuts.Same);
            }

            return false;
        }

        private static bool Matches(Line line, RawDoorJamb jamb)
        {
            (Vector2 s, Vector2 e) = Ends(line);
            return (s.IsEqualTo(jamb.P, RawDoorCuts.Same) && e.IsEqualTo(jamb.Q, RawDoorCuts.Same)) || (s.IsEqualTo(jamb.Q, RawDoorCuts.Same) && e.IsEqualTo(jamb.P, RawDoorCuts.Same));
        }

        /// <summary>Đoạn thẳng chứa cả hai điểm (sai số 1 mm) — chỉ số đoạn; không có → −1.</summary>
        private static int SegmentOf(List<BulgePoint> points, bool closed, Vector2 a, Vector2 b)
        {
            int n = points.Count, count = closed ? n : n - 1;
            for (int k = 0; k < count; k++)
            {
                if (Math.Abs(points[k].Bulge) > 1e-9)
                {
                    continue;
                }

                var seg = new Segment2(points[k].Point, points[(k + 1) % n].Point);
                if (seg.Length > TPArch.Core.Geometry.Tolerance.Length && seg.DistanceTo(a) <= 1 && seg.DistanceTo(b) <= 1)
                {
                    return k;
                }
            }

            return -1;
        }

        private static (Vector2 S, Vector2 E) Ends(Line line) => (new Vector2(line.StartPoint.X, line.StartPoint.Y), new Vector2(line.EndPoint.X, line.EndPoint.Y));

        private static List<BulgePoint> Points(Polyline polyline)
        {
            var result = new List<BulgePoint>(polyline.NumberOfVertices);
            for (int i = 0; i < polyline.NumberOfVertices; i++)
            {
                Point2d p = polyline.GetPoint2dAt(i);
                result.Add(new BulgePoint(new Vector2(p.X, p.Y), polyline.GetBulgeAt(i)));
            }

            return result;
        }

        private static void SetPoints(Polyline polyline, IReadOnlyList<BulgePoint> points)
        {
            int n = points.Count;
            for (int i = 0; i < n; i++)
            {
                var p = new Point2d(points[i].Point.X, points[i].Point.Y);
                if (i < polyline.NumberOfVertices)
                {
                    polyline.SetPointAt(i, p);
                    polyline.SetBulgeAt(i, points[i].Bulge);
                }
                else
                {
                    polyline.AddVertexAt(i, p, points[i].Bulge, 0, 0);
                }
            }

            while (polyline.NumberOfVertices > n && polyline.NumberOfVertices > 2)
            {
                polyline.RemoveVertexAt(polyline.NumberOfVertices - 1);
            }
        }

        private static Entity Writable(Transaction tr, Entity entity) =>
            entity.IsWriteEnabled ? entity : (Entity)tr.GetObject(entity.ObjectId, OpenMode.ForWrite, false, true); // layer khóa vẫn trả được (không mở khóa layer người dùng)

        /// <summary>Thêm nét thường (không đặt lại độ giãn nét theo ⚙ Tiêu chuẩn — nét của người dùng giữ y như nét gốc).</summary>
        private static void Append(Transaction tr, BlockTableRecord space, Entity entity)
        {
            var owner = space.IsWriteEnabled ? space : (BlockTableRecord)tr.GetObject(space.ObjectId, OpenMode.ForWrite);
            owner.AppendEntity(entity);
            tr.AddNewlyCreatedDBObject(entity, true);
        }
    }
}
