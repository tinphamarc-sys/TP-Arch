using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using TPArch.Cad.AutoCAD;
using TPArch.Cad.AutoCAD.Interior;
using TPArch.Cad.AutoCAD.Interop;
using TPArch.Core.Interior;
using TPArch.Core.Interop;
using TPArch.Core.Settings;
using Vector2 = TPArch.Core.Geometry.Vector2;

namespace TPArch.Module.Interior.Services
{
    /// <summary>
    /// Ghi chỉ trần lên bản vẽ (spec interior/ceiling-molding.md): polyline thường mang dữ liệu + dấu; mặt bằng thêm nét gân / đầu chỉ / vát góc (dấu <see cref="MoldingEntities.PartApp"/>)
    /// theo Core <see cref="MoldingRules.PlanLines"/>. Layer dòng "Phào" của ⚙ Tiêu chuẩn (chỉ trần thay phào — người dùng chốt 20/12). Gọi trong lệnh (transaction ghi).
    /// </summary>
    internal static class MoldingWriter
    {
        public static ObjectId CreatePlan(Transaction tr, Database db, ProjectSettings settings, ObjectId spaceId, IReadOnlyList<Vector2> edge, bool closed, CeilingMolding molding)
        {
            molding.Kind = MoldingKinds.Plan;
            return Create(tr, db, settings, spaceId, edge, closed, molding);
        }

        public static ObjectId CreateSection(Transaction tr, Database db, ProjectSettings settings, ObjectId spaceId, IReadOnlyList<Vector2> outline, CeilingMolding molding)
        {
            molding.Kind = MoldingKinds.Section;
            return Create(tr, db, settings, spaceId, outline, true, molding);
        }

        /// <summary>Polyline thường (không dữ liệu) — chuột phải biên dạng → "Chèn ra bản vẽ" để sửa rồi "Lấy lại hình".</summary>
        public static ObjectId CreatePlain(Transaction tr, Database db, IReadOnlyList<Vector2> outline)
        {
            var polyline = new Polyline();
            SetVertices(polyline, outline);
            polyline.Closed = true;
            polyline.SetDatabaseDefaults(db);
            return tr.AppendToCurrentSpace(db, polyline);
        }

        /// <summary>
        /// Ghi dữ liệu lên polyline (đã mở ghi) + vẽ lại nét theo. Bản COPY (handle khác dấu) → chỉ riêng (mã mới), KHÔNG xóa nét của bản gốc.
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
            }

            var mark = new MoldingMark { Id = molding.Id };
            if (molding.IsPlan)
            {
                DrawParts(tr, db, carrier, molding, mark);
            }

            EnvelopeStore.Write(tr, carrier, MoldingStorage.Serializer.Wrap(molding));
            Fingerprints.Stamp(tr, carrier, molding.Id, BimKinds.Molding);
            MoldingEntities.WriteMark(tr, carrier, mark);
        }

        /// <summary>Đặt lại hình polyline theo dữ liệu MỚI (đổi cỡ / biên dạng / đầu chỉ / lật), giữ chỗ tường (mặt bằng) hoặc góc + hướng (mặt cắt), rồi ghi.</summary>
        public static void Reshape(Transaction tr, Database db, Polyline carrier, CeilingMolding before, CeilingMolding after, bool flip)
        {
            List<Vector2> current = MoldingEntities.Vertices(carrier);
            if (after.IsPlan)
            {
                List<Vector2> wall = MoldingRules.WallPath(current, carrier.Closed, before.WallLeft, before.Width, before.SquareEnds);
                if (flip)
                {
                    after.WallLeft = !before.WallLeft;
                }

                List<Vector2> edge = MoldingRules.EdgeFromWall(wall, carrier.Closed, after.WallLeft, after.Width, after.SquareEnds);
                if (edge.Count >= 2)
                {
                    SetVertices(carrier, edge);
                }
            }
            else
            {
                List<Vector2> local = MoldingRules.Scaled(before);
                (Vector2 Origin, Vector2 AxisX, Vector2 AxisY) frame = MoldingRules.SectionFrame(current, local)
                    ?? (current.Count > 0 ? current[0] : Vector2.Zero, new Vector2(1, 0), new Vector2(0, -1));
                Vector2 axisX = flip ? -frame.AxisX : frame.AxisX;
                SetVertices(carrier, MoldingRules.Place(MoldingRules.Scaled(after), frame.Origin, axisX, frame.AxisY));
                carrier.Closed = true;
            }

            Write(tr, db, carrier, after);
        }

        /// <summary>
        /// Sau lệnh AutoCAD trên polyline chỉ (grip / MOVE / ROTATE / MIRROR / SCALE / COPY): mặt bằng → vẽ lại nét gân theo hình mới; mặt cắt bị SCALE → cỡ trong dữ liệu theo.
        /// </summary>
        public static void Resync(Transaction tr, Database db, Polyline carrier, CeilingMolding molding)
        {
            if (!molding.IsPlan && MoldingRules.SectionFrame(MoldingEntities.Vertices(carrier), MoldingRules.Scaled(molding)) is { } frame)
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

        /// <summary>Polyline chỉ bị xóa → xóa nét gân theo nó.</summary>
        public static void Erased(Transaction tr, Database db, DBObject carrier)
        {
            if (MoldingEntities.ReadMark(carrier) is MoldingMark mark && mark.Self == carrier.Handle.Value)
            {
                EraseParts(tr, db, mark.Parts);
            }
        }

        public static void SetVertices(Polyline polyline, IReadOnlyList<Vector2> points)
        {
            int n = points.Count;
            for (int i = 0; i < n; i++)
            {
                var p = new Point2d(points[i].X, points[i].Y);
                if (i < polyline.NumberOfVertices)
                {
                    polyline.SetPointAt(i, p);
                    polyline.SetBulgeAt(i, 0);
                }
                else
                {
                    polyline.AddVertexAt(i, p, 0, 0, 0);
                }
            }

            while (polyline.NumberOfVertices > n && polyline.NumberOfVertices > 2)
            {
                polyline.RemoveVertexAt(polyline.NumberOfVertices - 1);
            }
        }

        private static ObjectId Create(Transaction tr, Database db, ProjectSettings settings, ObjectId spaceId, IReadOnlyList<Vector2> points, bool closed, CeilingMolding molding)
        {
            var space = (BlockTableRecord)tr.GetObject(spaceId.IsNull ? db.CurrentSpaceId : spaceId, OpenMode.ForWrite);
            var polyline = new Polyline();
            SetVertices(polyline, points);
            polyline.Closed = closed;
            polyline.SetDatabaseDefaults(db);
            polyline.LayerId = SymbolTables.EnsureLayer(tr, db, settings.GetLayer(LayerIds.Cornice));
            tr.AppendTo(space, polyline);
            Write(tr, db, polyline, molding);
            return polyline.ObjectId;
        }

        private static void DrawParts(Transaction tr, Database db, Polyline carrier, CeilingMolding molding, MoldingMark mark)
        {
            List<Vector2> edge = MoldingEntities.Vertices(carrier);
            List<double> ribs = MoldingRules.Ribs(MoldingRules.Scaled(molding), molding.Width, molding.OutlineOnly);
            List<MoldingLine> lines = MoldingRules.PlanLines(edge, carrier.Closed, molding.WallLeft, molding.Width, ribs, molding.SquareEnds);
            if (lines.Count == 0)
            {
                return;
            }

            var space = (BlockTableRecord)tr.GetObject(carrier.OwnerId, OpenMode.ForWrite);
            foreach (MoldingLine line in lines)
            {
                if (line.Points.Count < 2)
                {
                    continue;
                }

                var part = new Polyline();
                SetVertices(part, line.Points);
                part.Closed = line.Closed;
                part.SetDatabaseDefaults(db);
                part.LayerId = carrier.LayerId;
                part.Elevation = carrier.Elevation;
                if (line.Rib)
                {
                    part.LineWeight = LineWeight.LineWeight009; // gân mảnh hơn mép chỉ (như ảnh người dùng gửi 20/12)
                }

                tr.AppendTo(space, part);
                MoldingEntities.MarkPart(tr, part, carrier.Handle.Value, molding.Id);
                mark.Parts.Add(part.Handle.Value);
            }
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
