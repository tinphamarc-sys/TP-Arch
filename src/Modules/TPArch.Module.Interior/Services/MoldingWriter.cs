using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using TPArch.Cad.AutoCAD;
using TPArch.Cad.AutoCAD.Interior;
using TPArch.Cad.AutoCAD.Interop;
using TPArch.Core.Geometry;
using TPArch.Core.Interior;
using TPArch.Core.Interop;
using TPArch.Core.Settings;
using Vector2 = TPArch.Core.Geometry.Vector2;

namespace TPArch.Module.Interior.Services
{
    /// <summary>
    /// Ghi chỉ trần lên bản vẽ (spec interior/ceiling-molding.md): polyline thường mang dữ liệu + dấu; mặt bằng thêm nét gân / đầu chỉ / vát góc (dấu <see cref="MoldingEntities.PartApp"/>)
    /// theo Core <see cref="MoldingRules.PlanLines"/>; chỉ nhiều điểm trên mặt cắt thêm biên dạng cắt / thấy + nét thấy (Core <see cref="MoldingRunRules.Build"/>) và cắt nét thấy cạnh
    /// tường phía sau (nhớ để trả lại). Mọi polyline ghi bằng CUNG thật (Core <see cref="MoldingRules.Smooth"/>) — tường cong / biên dạng có bán kính vẽ mịn, không gãy dây cung.
    /// Layer dòng "Phào" của ⚙ Tiêu chuẩn. Gọi trong lệnh (transaction ghi).
    /// </summary>
    internal static class MoldingWriter
    {
        /// <summary>Số nét người dùng đã tự sửa nên không trả lại / không cắt (lệnh đọc rồi báo một dòng, đặt lại 0).</summary>
        public static int KeptLines { get; set; }

        public static ObjectId CreatePlan(Transaction tr, Database db, ProjectSettings settings, ObjectId spaceId, IReadOnlyList<Vector2> edge, bool closed, CeilingMolding molding)
        {
            molding.Kind = MoldingKinds.Plan;
            molding.Run = null;
            return Create(tr, db, settings, spaceId, edge, closed, molding);
        }

        public static ObjectId CreateSection(Transaction tr, Database db, ProjectSettings settings, ObjectId spaceId, IReadOnlyList<Vector2> outline, CeilingMolding molding)
        {
            molding.Kind = MoldingKinds.Section;
            molding.Run = null;
            return Create(tr, db, settings, spaceId, outline, true, molding);
        }

        /// <summary>Chỉ nhiều điểm trên mặt cắt: polyline mang dữ liệu = nét thấy đáy chỉ; biên dạng / nét thấy vẽ theo.</summary>
        public static ObjectId CreateRun(Transaction tr, Database db, ProjectSettings settings, ObjectId spaceId, MoldingRun run, CeilingMolding molding)
        {
            molding.Kind = MoldingKinds.Run;
            molding.Run = run;
            MoldingRunShape shape = MoldingRunRules.Build(molding);
            return Create(tr, db, settings, spaceId, new[] { shape.BottomA, shape.BottomB }, false, molding);
        }

        /// <summary>Khúc len tách ra từ <paramref name="source"/> (thêm cửa giữa khúc): chỉ riêng cùng thông số, giữ layer / màu / nét in người dùng đã đổi trên khúc gốc.</summary>
        public static (ObjectId Id, CeilingMolding Molding) Split(Transaction tr, Database db, ProjectSettings settings, Polyline source, CeilingMolding molding, SkirtingPiece piece)
        {
            CeilingMolding copy = molding.Clone();
            copy.Id = Guid.NewGuid().ToString("N");
            ObjectId id = CreatePlan(tr, db, settings, source.OwnerId, piece.Points, piece.Closed, copy);
            var added = (Polyline)tr.GetObject(id, OpenMode.ForWrite);
            added.SetPropertiesFrom(source);
            added.Elevation = source.Elevation;
            return (id, copy);
        }

        /// <summary>Polyline thường (không dữ liệu) — "Chèn ra bản vẽ" để sửa rồi "Lấy lại hình". Cung của biên dạng giữ là cung.</summary>
        public static ObjectId CreatePlain(Transaction tr, Database db, IReadOnlyList<Vector2> outline)
        {
            var polyline = new Polyline();
            SetSmooth(polyline, outline, true);
            polyline.SetDatabaseDefaults(db);
            return tr.AppendToCurrentSpace(db, polyline);
        }

        /// <summary>
        /// Ghi dữ liệu lên polyline (đã mở ghi) + vẽ lại nét theo. Bản COPY (handle khác dấu) → chỉ riêng (mã mới), KHÔNG xóa nét / KHÔNG trả lại nét đã cắt của bản gốc.
        /// </summary>
        public static void Write(Transaction tr, Database db, Polyline carrier, CeilingMolding molding)
        {
            MoldingMark? old = MoldingEntities.ReadMark(carrier);
            bool copy = old != null && old.Self != 0 && old.Self != carrier.Handle.Value;
            if (copy || string.IsNullOrEmpty(molding.Id))
            {
                molding.Id = Guid.NewGuid().ToString("N");
            }
            else if (old != null)
            {
                EraseParts(tr, db, old.Parts);
                KeptLines += MoldingTrims.Restore(tr, db, old.Trims); // trả nét cũ rồi mới cắt lại theo chỗ / cỡ mới
            }

            var mark = new MoldingMark { Id = molding.Id };
            if (molding.IsRun)
            {
                DrawRunParts(tr, db, carrier, molding, mark);
                if (MoldingRunRules.Cover(molding) is MoldingCover cover)
                {
                    mark.Trims.AddRange(MoldingTrims.Apply(tr, db, carrier.OwnerId, cover));
                }
            }
            else if (molding.IsPlan && !molding.IsFloor)
            {
                DrawParts(tr, db, carrier, molding, mark); // len mặt bằng = MỘT polyline trùng mặt tường, không nét phụ (spec skirting.md câu 3)
            }

            EnvelopeStore.Write(tr, carrier, MoldingStorage.Serializer.Wrap(molding));
            Fingerprints.Stamp(tr, carrier, molding.Id, BimKinds.Molding);
            MoldingEntities.WriteMark(tr, carrier, mark);
        }

        /// <summary>Đặt lại hình polyline theo dữ liệu MỚI (đổi cỡ / biên dạng / đầu chỉ / lật), giữ chỗ tường (mặt bằng) hoặc góc + hướng (mặt cắt), rồi ghi.</summary>
        public static void Reshape(Transaction tr, Database db, Polyline carrier, CeilingMolding before, CeilingMolding after, bool flip)
        {
            if (after.IsRun && before.Run != null)
            {
                // Chỗ hiện tại (người dùng có thể đã dời polyline) → dữ liệu mới; lật = đổi mọi góc gấp (trụ lồi ↔ hốc lõm).
                MoldingRun run = ActualRun(carrier, before) ?? before.Run.Clone();
                if (after.Run != null)
                {
                    run.EndA = after.Run.EndA;
                    run.EndB = after.Run.EndB;
                    run.Faces = after.Run.Faces.ToList();
                }

                if (flip)
                {
                    run.Faces = Enumerable.Range(1, Math.Max(0, run.Stations.Count - 2)).Select(i => -run.FaceAt(i)).ToList();
                }

                after.Run = run;
                MoldingRunShape shape = MoldingRunRules.Build(after);
                SetVertices(carrier, new[] { shape.BottomA, shape.BottomB });
                carrier.Closed = false;
            }
            else if (after.IsPlan && after.IsFloor)
            {
                if (flip)
                {
                    after.WallLeft = !before.WallLeft; // len nằm trên mặt tường: lật chỉ đổi phía phòng (cho mặt cắt), polyline đứng yên
                }
            }
            else if (after.IsPlan)
            {
                List<Vector2> current = MoldingEntities.Points(carrier);
                List<Vector2> wall = MoldingRules.WallPath(current, carrier.Closed, before.WallLeft, before.Width, before.SquareEnds);
                if (flip)
                {
                    after.WallLeft = !before.WallLeft;
                }

                List<Vector2> edge = MoldingRules.EdgeFromWall(wall, carrier.Closed, after.WallLeft, after.Width, after.SquareEnds);
                if (edge.Count >= 2)
                {
                    SetSmooth(carrier, edge, carrier.Closed);
                }
            }
            else
            {
                List<Vector2> current = MoldingEntities.Vertices(carrier);
                (Vector2 Origin, Vector2 AxisX, Vector2 AxisY) frame = SectionFrame(carrier, before)
                    ?? (current.Count > 0 ? current[0] : Vector2.Zero, new Vector2(1, 0), new Vector2(0, after.Away));
                Vector2 axisX = flip ? -frame.AxisX : frame.AxisX;
                SetSmooth(carrier, MoldingRules.Place(MoldingRules.Scaled(after), frame.Origin, axisX, frame.AxisY), true);
            }

            Write(tr, db, carrier, after);
        }

        /// <summary>
        /// Sau lệnh AutoCAD trên polyline chỉ (grip / MOVE / ROTATE / MIRROR / SCALE / COPY): mặt bằng → vẽ lại nét gân theo hình mới; mặt cắt bị SCALE → cỡ trong dữ liệu theo;
        /// chỉ nhiều điểm → dời / kéo dài theo nét đáy, vẽ lại + cắt lại nét thấy phía sau.
        /// </summary>
        public static void Resync(Transaction tr, Database db, Polyline carrier, CeilingMolding molding)
        {
            if (molding.IsRun)
            {
                if (ActualRun(carrier, molding) is MoldingRun run)
                {
                    molding.Run = run;
                    MoldingRunShape shape = MoldingRunRules.Build(molding);
                    List<Vector2> now = MoldingEntities.Vertices(carrier);
                    if (now.Count != 2 || !now[0].IsEqualTo(shape.BottomA, 0.01) || !now[1].IsEqualTo(shape.BottomB, 0.01))
                    {
                        SetVertices(carrier, new[] { shape.BottomA, shape.BottomB }); // xoay / thêm đỉnh → về nét ngang (chỉ chạy theo trần)
                        carrier.Closed = false;
                    }
                }
            }
            else if (!molding.IsPlan && SectionFrame(carrier, molding) is { } frame)
            {
                Vector2 ax = frame.AxisX, ay = frame.AxisY;
                if (Math.Abs(ax.Length - 1) > 1e-3 || Math.Abs(ay.Length - 1) > 1e-3)
                {
                    molding.Width = Math.Round(molding.Width * ax.Length, 1);
                    molding.Height = Math.Round(molding.Height * ay.Length, 1);
                }
            }

            Write(tr, db, carrier, molding);
        }

        /// <summary>Polyline chỉ bị xóa → xóa nét theo nó + trả lại nét thấy đã cắt.</summary>
        public static void Erased(Transaction tr, Database db, DBObject carrier)
        {
            if (MoldingEntities.ReadMark(carrier) is MoldingMark mark && mark.Self == carrier.Handle.Value)
            {
                EraseParts(tr, db, mark.Parts);
                KeptLines += MoldingTrims.Restore(tr, db, mark.Trims);
            }
        }

        /// <summary>Đỉnh thẳng (bulge 0).</summary>
        public static void SetVertices(Polyline polyline, IReadOnlyList<Vector2> points) =>
            SetBulges(polyline, points.Select(p => new BulgePoint(p, 0)).ToList());

        /// <summary>Dãy điểm dày → polyline có CUNG thật (nhận lại cung, Core <see cref="MoldingRules.Smooth"/>).</summary>
        public static void SetSmooth(Polyline polyline, IReadOnlyList<Vector2> points, bool closed)
        {
            List<BulgePoint> smooth = MoldingRules.Smooth(points, closed);
            SetBulges(polyline, smooth.Count >= 2 ? smooth : points.Select(p => new BulgePoint(p, 0)).ToList());
            polyline.Closed = closed;
        }

        private static void SetBulges(Polyline polyline, IReadOnlyList<BulgePoint> points)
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

        /// <summary>
        /// Hệ toạ độ biên dạng mặt cắt đang có: đỉnh đầu, đỉnh thứ hai, đỉnh cuối của polyline (ghi bằng cung — số đỉnh ít hơn biên dạng dày, nhưng ba đỉnh này luôn là đỉnh thật của biên
        /// dạng: góc trần, mép chỉ trên trần, mép chỉ trên tường) ứng với ba đỉnh đó của biên dạng.
        /// </summary>
        private static (Vector2 Origin, Vector2 AxisX, Vector2 AxisY)? SectionFrame(Polyline carrier, CeilingMolding molding)
        {
            List<Vector2> world = MoldingEntities.Vertices(carrier);
            List<Vector2> local = MoldingRules.Scaled(molding);
            if (world.Count < 3 || local.Count < 3)
            {
                return null;
            }

            return MoldingRules.SectionFrame(new[] { world[0], world[1], world[world.Count - 1] }, new[] { local[0], local[1], local[local.Count - 1] });
        }

        /// <summary>Chỉ nhiều điểm theo nét đáy đang có trên bản vẽ (người dùng dời / kéo grip).</summary>
        private static MoldingRun? ActualRun(Polyline carrier, CeilingMolding molding)
        {
            if (molding.Run is null || carrier.NumberOfVertices < 2)
            {
                return null;
            }

            MoldingRunShape expected = MoldingRunRules.Build(molding);
            List<Vector2> now = MoldingEntities.Vertices(carrier);
            return MoldingRunRules.Resync(molding.Run, expected.BottomA, expected.BottomB, now[0], now[now.Count - 1]);
        }

        private static ObjectId Create(Transaction tr, Database db, ProjectSettings settings, ObjectId spaceId, IReadOnlyList<Vector2> points, bool closed, CeilingMolding molding)
        {
            var space = (BlockTableRecord)tr.GetObject(spaceId.IsNull ? db.CurrentSpaceId : spaceId, OpenMode.ForWrite);
            var polyline = new Polyline();
            if (molding.IsRun)
            {
                SetVertices(polyline, points);
                polyline.Closed = false;
            }
            else
            {
                SetSmooth(polyline, points, closed);
            }

            polyline.SetDatabaseDefaults(db);
            polyline.LayerId = SymbolTables.EnsureLayer(tr, db, settings.GetLayer(MoldingTool.Of(molding).LayerId)); // chỉ trần → Phào, len → Len chân tường
            tr.AppendTo(space, polyline);
            polyline.SetByLayer(); // màu / kiểu nét / nét in theo layer — không lấy màu hiện hành CECOLOR (người dùng 22/12)
            if (molding.IsRun)
            {
                polyline.LineWeight = LineWeight.LineWeight009; // nét thấy đáy chỉ — mảnh như nét thấy khác
            }

            Write(tr, db, polyline, molding);
            return polyline.ObjectId;
        }

        private static void DrawParts(Transaction tr, Database db, Polyline carrier, CeilingMolding molding, MoldingMark mark)
        {
            List<Vector2> edge = MoldingEntities.Points(carrier);
            List<double> ribs = MoldingRules.Ribs(MoldingRules.Scaled(molding), molding.Width, molding.OutlineOnly);
            List<MoldingLine> lines = MoldingRules.PlanLines(edge, carrier.Closed, molding.WallLeft, molding.Width, ribs, molding.SquareEnds, back: true);
            if (lines.Count == 0)
            {
                return;
            }

            var space = (BlockTableRecord)tr.GetObject(carrier.OwnerId, OpenMode.ForWrite);
            foreach (MoldingLine line in lines)
            {
                if (line.Points.Count >= 2)
                {
                    AddPart(tr, db, space, carrier, molding, mark, line.Points, line.Closed, line.Rib);
                }
            }
        }

        /// <summary>Chỉ nhiều điểm: biên dạng cắt (kín, nét theo layer) + nét thấy (mảnh) — Core <see cref="MoldingRunRules.Build"/>.</summary>
        private static void DrawRunParts(Transaction tr, Database db, Polyline carrier, CeilingMolding molding, MoldingMark mark)
        {
            MoldingRunShape shape = MoldingRunRules.Build(molding);
            var space = (BlockTableRecord)tr.GetObject(carrier.OwnerId, OpenMode.ForWrite);
            foreach (List<Vector2> cut in shape.Cut.Where(c => c.Count >= 3))
            {
                AddPart(tr, db, space, carrier, molding, mark, cut, true, false);
            }

            foreach (List<Vector2> seen in shape.Seen.Where(s => s.Count >= 2))
            {
                AddPart(tr, db, space, carrier, molding, mark, seen, false, true);
            }
        }

        private static void AddPart(Transaction tr, Database db, BlockTableRecord space, Polyline carrier, CeilingMolding molding, MoldingMark mark, IReadOnlyList<Vector2> points,
            bool closed, bool thin)
        {
            var part = new Polyline();
            SetSmooth(part, points, closed);
            part.SetDatabaseDefaults(db);
            part.LayerId = carrier.LayerId;
            part.Elevation = carrier.Elevation;
            tr.AppendTo(space, part);
            part.SetByLayer(); // theo layer như nét mang dữ liệu
            if (thin)
            {
                part.LineWeight = LineWeight.LineWeight009; // gân / nét thấy mảnh hơn mép chỉ / biên dạng cắt (như ảnh người dùng gửi 20/12)
            }

            MoldingEntities.MarkPart(tr, part, carrier.Handle.Value, molding.Id);
            mark.Parts.Add(part.Handle.Value);
        }

        private static void EraseParts(Transaction tr, Database db, IEnumerable<long> handles)
        {
            foreach (long handle in handles.Distinct())
            {
                if (db.TryGetObjectId(new Handle(handle), out ObjectId id) && !id.IsErased
                    && tr.GetObject(id, OpenMode.ForWrite, false, true) is Entity part && MoldingEntities.PartOwner(part) != 0)
                {
                    part.Erase();
                }
            }
        }
    }
}
