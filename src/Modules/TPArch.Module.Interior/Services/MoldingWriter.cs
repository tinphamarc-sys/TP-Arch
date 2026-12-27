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
using TPArch.UI.Feedback;
using Vector2 = TPArch.Core.Geometry.Vector2;

namespace TPArch.Module.Interior.Services
{
    /// <summary>
    /// Ghi chỉ trần lên bản vẽ (spec interior/ceiling-molding.md): polyline thường mang dữ liệu + dấu; mặt bằng thêm nét gân / đầu chỉ / vát góc (dấu <see cref="MoldingEntities.PartApp"/>)
    /// theo Core <see cref="MoldingRules.PlanLines"/>; chỉ nhiều điểm trên mặt cắt thêm biên dạng cắt / thấy + nét thấy (Core <see cref="MoldingRunRules.Build"/>) và cắt nét thấy cạnh
    /// tường phía sau (nhớ để trả lại). Mọi polyline ghi bằng CUNG thật (Core <see cref="MoldingRules.Smooth"/>) — tường cong / biên dạng có bán kính vẽ mịn, không gãy dây cung.
    /// Nét phụ mặt bằng nắn lại TẠI CHỖ (không xóa vẽ lại): màu, layer, nét in người dùng đổi còn nguyên; nét nào người dùng sửa riêng hoặc xóa thì thôi (Core <see cref="MoldingEditRules"/>).
    /// Layer dòng "Phào" của ⚙ Tiêu chuẩn. Gọi trong lệnh (transaction ghi).
    /// </summary>
    internal static class MoldingWriter
    {
        /// <summary>Số nét người dùng đã tự sửa nên không trả lại / không cắt (lệnh đọc rồi báo một dòng, đặt lại 0).</summary>
        public static int KeptLines { get; set; }

        /// <summary>Nét CAD người dùng đã tự sửa nên chỉ không trả lại / không cắt → một dòng báo (spec ceiling-molding "Chỉ che nét thấy").</summary>
        public static void ReportKept()
        {
            int kept = KeptLines;
            KeptLines = 0;
            if (kept > 0)
            {
                Toasts.Warning($"Giữ {kept} nét bạn đã tự sửa sau chỉ / len", "molding");
            }
        }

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
        /// Người dùng vừa sửa gì trên chỉ / len (đọc theo hình mép và các nét phụ đang có — Core <see cref="MoldingEditRules.Read"/>). <paramref name="stored"/> = số liệu tool ghi
        /// lần cuối; <paramref name="strays"/> = nét mang dấu của chỉ này mà nó chưa liệt kê (chép, tách ra, OOPS); <paramref name="joined"/> = nét của chỉ vừa được nối vào chỉ này.
        /// null = chưa có dấu, hoặc biên dạng đơn trên mặt cắt (một nét, không có nét phụ). Chỉ đọc.
        /// </summary>
        public static MoldingEdit? Look(Transaction tr, Database db, Polyline carrier, CeilingMolding stored, IEnumerable<long>? strays = null, IEnumerable<long>? joined = null)
        {
            if (!HasParts(stored) || !(MoldingEntities.ReadMark(carrier) is MoldingMark mark))
            {
                return null;
            }

            List<BulgePoint> before = PolylineShapes.ParseBulges(mark.Shape);
            if (before.Count < 2)
            {
                return null;
            }

            List<MoldingPartNow> Now(IEnumerable<long>? handles) => PartsNow(tr, db, handles ?? Enumerable.Empty<long>()).ToList();
            return MoldingEditRules.Read(stored, before, mark.Closed, mark.Gone, MoldingEntities.Bulges(carrier), carrier.Closed,
                Now(mark.Self == carrier.Handle.Value ? mark.Parts : null), Now(strays), mark.Rules, EditSync.LastCommand(db), Now(joined));
        }

        /// <summary>Mặt bằng, dải chạy dọc mặt cắt: có nét phụ đi theo nét mang dữ liệu; biên dạng đơn thì không.</summary>
        private static bool HasParts(CeilingMolding molding) => molding.IsPlan || (molding.IsRun && molding.Run != null);

        /// <summary>
        /// Ghi dữ liệu lên polyline (đã mở ghi) + nắn / vẽ các nét theo. Bản COPY (handle khác dấu) → chỉ riêng (mã mới), KHÔNG xóa nét / KHÔNG trả lại nét đã cắt của bản gốc.
        /// </summary>
        /// <param name="edit">Điều người dùng vừa sửa (<see cref="Look"/>), đọc TRƯỚC khi đổi hình mép; null = tự đọc.</param>
        /// <param name="keepId">Bản chép giữ mã của chỉ gốc (chỉ gốc đã mất: cắt rồi dán).</param>
        public static void Write(Transaction tr, Database db, Polyline carrier, CeilingMolding molding, MoldingEdit? edit = null, bool keepId = false)
        {
            MoldingMark? old = MoldingEntities.ReadMark(carrier);
            bool copy = old != null && old.Self != 0 && old.Self != carrier.Handle.Value;
            CeilingMolding? stored = old is null || !HasParts(molding) ? null : MoldingEntities.Read(tr, carrier);
            edit ??= stored is null ? null : Look(tr, db, carrier, stored);
            if ((copy && !keepId) || string.IsNullOrEmpty(molding.Id))
            {
                molding.Id = Guid.NewGuid().ToString("N");
            }

            var mark = new MoldingMark { Id = molding.Id };
            bool still = !copy && edit != null && MoldingRunRules.SameCover(stored, molding);
            if (!copy && old != null)
            {
                if (edit is null)
                {
                    EraseParts(tr, db, old.Parts);
                }

                // Dải đứng yên: che đúng những nét cũ. Dải đổi chỗ, đổi cỡ: nét đi cùng nó thì vẫn bị che, nét đứng yên thì trả lại rồi mới cắt lại theo chỗ mới.
                (List<MoldingTrim> carried, int kept) = still ? MoldingTrims.Renew(tr, db, old.Trims) : MoldingTrims.Follow(tr, db, old.Trims, edit?.Map);
                mark.Trims.AddRange(carried);
                KeptLines += kept;
            }

            if (HasParts(molding))
            {
                DrawParts(tr, db, carrier, molding, stored, edit, mark); // len mặt bằng = MỘT polyline trùng mặt tường, không nét phụ (spec skirting.md câu 3)
            }

            if (!still && MoldingRunRules.Cover(molding) is MoldingCover cover)
            {
                mark.Trims.AddRange(MoldingTrims.Apply(tr, db, carrier.OwnerId, cover, copy && edit?.Map is PlanarMap map ? MoldingTrims.Moved(old!.Trims, map) : null));
            }

            EnvelopeStore.Write(tr, carrier, MoldingStorage.Serializer.Wrap(molding));
            Fingerprints.Stamp(tr, carrier, molding.Id, BimKinds.Molding);
            MoldingEntities.WriteMark(tr, carrier, mark);
        }

        /// <summary>
        /// Chỉ ghi số liệu (phòng, cos…), không đụng tới nét nào: dùng cho cả bản chép CHƯA đồng bộ — nó còn cần dấu cũ để nhận lại các nét chép theo.
        /// </summary>
        public static void WriteData(Transaction tr, Polyline carrier, CeilingMolding molding) => EnvelopeStore.Write(tr, carrier, MoldingStorage.Serializer.Wrap(molding));

        /// <summary>Đặt lại hình polyline theo dữ liệu MỚI (đổi cỡ / biên dạng / đầu chỉ / lật), giữ chỗ tường (mặt bằng) hoặc góc + hướng (mặt cắt), rồi ghi.</summary>
        public static void Reshape(Transaction tr, Database db, Polyline carrier, CeilingMolding before, CeilingMolding after, bool flip)
        {
            MoldingEdit? edit = Look(tr, db, carrier, before);
            if (after.IsRun && before.Run != null)
            {
                // Chỗ hiện tại (người dùng có thể đã dời polyline) → dữ liệu mới; lật = đổi mọi góc gấp (trụ lồi ↔ hốc lõm).
                MoldingRun run = (edit?.Run ?? before.Run).Clone();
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
                List<Vector2> wall = MoldingRules.WallPath(current, carrier.Closed, before.WallLeft, before.Width, before.Ends);
                if (flip)
                {
                    after.WallLeft = !before.WallLeft;
                }

                List<Vector2> edge = MoldingRules.EdgeFromWall(wall, carrier.Closed, after.WallLeft, after.Width, after.Ends);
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

            Write(tr, db, carrier, after, edit);
        }

        /// <summary>
        /// Sau lệnh AutoCAD trên polyline chỉ (grip / MOVE / ROTATE / MIRROR / SCALE / COPY): số liệu theo hình (<paramref name="edit"/>), nét phụ nắn theo; biên dạng đơn bị SCALE → cỡ trong dữ
        /// liệu theo; dải chạy dọc mặt cắt → cắt lại nét thấy phía sau.
        /// </summary>
        public static void Resync(Transaction tr, Database db, Polyline carrier, CeilingMolding molding, MoldingEdit? edit, bool keepId)
        {
            edit?.ApplyTo(molding);
            if (molding.IsRun)
            {
                MoldingRunShape shape = MoldingRunRules.Build(molding);
                List<Vector2> now = MoldingEntities.Vertices(carrier);
                if (now.Count != 2 || !now[0].IsEqualTo(shape.BottomA, 0.01) || !now[1].IsEqualTo(shape.BottomB, 0.01))
                {
                    SetVertices(carrier, new[] { shape.BottomA, shape.BottomB }); // đỉnh thừa giữa nét thẳng; chỉ kéo ngắn hơn cỡ biên dạng
                    carrier.Closed = false;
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

            Write(tr, db, carrier, molding, edit, keepId);
        }

        /// <summary>
        /// Polyline chỉ không còn → xóa nét theo nó + trả lại nét thấy đã cắt. <paramref name="release"/>: người dùng tách nó ra (EXPLODE, đóng block…), không phải xóa → nét theo nó ở lại
        /// đúng chỗ, thành nét thường của người dùng.
        /// </summary>
        public static void Erased(Transaction tr, Database db, DBObject carrier, bool release = false)
        {
            if (!(MoldingEntities.ReadMark(carrier) is MoldingMark mark) || mark.Self != carrier.Handle.Value)
            {
                return;
            }

            if (release)
            {
                Release(tr, db, mark.Parts); // hình ở lại y nguyên, kể cả nét thấy đang bị che
                return;
            }

            EraseParts(tr, db, mark.Parts);
            KeptLines += MoldingTrims.Follow(tr, db, mark.Trims, null).Kept;
        }

        /// <summary>Chỉ không còn đọc được nữa (nét đáy trên mặt cắt bị bẻ gãy): mọi nét ở lại đúng chỗ, thành nét thường của người dùng.</summary>
        public static void LetGo(Transaction tr, Database db, Polyline carrier)
        {
            if (MoldingEntities.ReadMark(carrier) is MoldingMark mark && mark.Self == carrier.Handle.Value)
            {
                Release(tr, db, mark.Parts);
            }

            MoldingEntities.Release(tr, carrier);
        }

        private static void Release(Transaction tr, Database db, IEnumerable<long> parts)
        {
            foreach (long handle in parts)
            {
                if (Part(tr, db, handle) is Polyline part)
                {
                    MoldingEntities.Release(tr, part);
                }
            }
        }

        /// <summary>Lệnh nối vừa nuốt mất mép (<see cref="MoldingEditRules.Chain"/>): đưa mép <paramref name="carrier"/> về theo đường mới, nét phụ theo <paramref name="edit"/>.</summary>
        public static void Rejoin(Transaction tr, Database db, Polyline carrier, CeilingMolding molding, MoldingChain chain, MoldingEdit edit)
        {
            if (carrier.IsErased)
            {
                tr.GetObject(carrier.ObjectId, OpenMode.ForWrite, true, true).Erase(false);
            }

            tr.ForWriting(carrier);
            PolylineShapes.SetBulges(carrier, chain.Edge);
            carrier.Closed = chain.Closed;
            Write(tr, db, carrier, molding, edit);
        }

        /// <summary>OOPS vừa đưa polyline chỉ trở lại: các nét tool đã xóa theo nó cũng trở lại, đúng nét cũ (màu, layer, chỗ người dùng đã sửa).</summary>
        public static void Revive(Transaction tr, Database db, Polyline carrier)
        {
            foreach (long handle in MoldingEntities.ReadMark(carrier)?.Parts ?? new List<long>())
            {
                if (db.TryGetObjectId(new Handle(handle), out ObjectId id) && id.IsErased)
                {
                    tr.GetObject(id, OpenMode.ForWrite, true, true).Erase(false);
                }
            }
        }

        /// <summary>Đỉnh thẳng (bulge 0).</summary>
        public static void SetVertices(Polyline polyline, IReadOnlyList<Vector2> points) => PolylineShapes.SetVertices(polyline, points);

        /// <summary>Dãy điểm dày → polyline có CUNG thật (nhận lại cung, Core <see cref="MoldingRules.Smooth"/>).</summary>
        public static void SetSmooth(Polyline polyline, IReadOnlyList<Vector2> points, bool closed)
        {
            PolylineShapes.SetBulges(polyline, MoldingRules.Drawn(points, closed));
            polyline.Closed = closed;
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

        /// <summary>
        /// Nét phụ của chỉ (<see cref="MoldingEditRules.PartsOf"/>): nét đang có thì nắn tại chỗ, thiếu thì vẽ, vai người dùng đã bỏ thì thôi, nét người dùng sửa riêng thì thả ra.
        /// Đổi biên dạng / gạt "chỉ viền" = bộ gân khác: vẽ đủ lại các gân.
        /// </summary>
        private static void DrawParts(Transaction tr, Database db, Polyline carrier, CeilingMolding molding, CeilingMolding? stored, MoldingEdit? edit, MoldingMark mark)
        {
            bool newRibs = stored != null && !MoldingEditRules.SameRibs(stored, molding);
            foreach (MoldingPart place in MoldingEditRules.PartsOf(molding, MoldingEntities.Bulges(carrier), carrier.Closed))
            {
                if (edit != null && edit.Gone.Contains(place.Role) && !(newRibs && MoldingRoles.IsRib(place.Role)))
                {
                    mark.Gone.Add(place.Role);
                    continue;
                }

                Polyline? line = edit != null && edit.Kept.TryGetValue(place.Role, out long handle) ? Part(tr, db, handle) : null;
                if (line is null)
                {
                    line = AddPart(tr, db, carrier, place.Shape, place.Closed, place.Rib, Alike(tr, db, edit, place.Rib));
                }
                else if (!MoldingEditRules.Same(place, new MoldingPartNow(line.Handle.Value, MoldingEntities.Bulges(line), line.Closed)))
                {
                    tr.ForWriting(line);
                    PolylineShapes.SetBulges(line, place.Shape);
                    line.Closed = place.Closed;
                }

                if (MoldingEntities.PartOwner(line) != carrier.Handle.Value || MoldingEntities.PartMolding(line) != molding.Id)
                {
                    MoldingEntities.MarkPart(tr, tr.ForWriting(line), carrier.Handle.Value, molding.Id);
                }

                mark.Parts.Add(line.Handle.Value);
            }

            if (edit is null)
            {
                return;
            }

            EraseParts(tr, db, edit.Kept.Values.Concat(edit.Extra).Except(mark.Parts));
            foreach (long handle in edit.Own)
            {
                if (Part(tr, db, handle) is Polyline own)
                {
                    MoldingEntities.Release(tr, own);
                }
            }
        }

        /// <summary>Nét cùng loại (mảnh / không mảnh) đang có của chỉ này: nét vẽ thêm theo màu, layer, nét in của nó. Chưa có nét nào → null.</summary>
        private static Polyline? Alike(Transaction tr, Database db, MoldingEdit? edit, bool rib) =>
            edit?.Kept.Where(k => MoldingRoles.IsThin(k.Key) == rib).Select(k => Part(tr, db, k.Value)).FirstOrDefault(l => l != null);

        /// <summary>Nét phụ còn trong bản vẽ và còn mang dấu của chỉ; đã xóa / đã thành nét thường → null.</summary>
        private static Polyline? Part(Transaction tr, Database db, long handle) =>
            db.TryGetObjectId(new Handle(handle), out ObjectId id) && !id.IsErased && tr.GetObject(id, OpenMode.ForRead) is Polyline line && MoldingEntities.PartOwner(line) != 0 ? line : null;

        /// <summary>Hình đang có của các nét phụ; nét đã xóa thì không có hình.</summary>
        public static IEnumerable<MoldingPartNow> PartsNow(Transaction tr, Database db, IEnumerable<long> handles) => handles.Distinct().Select(h => PartNow(tr, db, h));

        private static MoldingPartNow PartNow(Transaction tr, Database db, long handle) =>
            Part(tr, db, handle) is Polyline line ? new MoldingPartNow(handle, MoldingEntities.Bulges(line), line.Closed) : new MoldingPartNow(handle, null, false);

        /// <param name="like">Nét cùng loại của chỉ này: lấy màu, layer, nét in của nó; null = theo layer của mép.</param>
        private static Polyline AddPart(Transaction tr, Database db, Polyline carrier, IReadOnlyList<BulgePoint> shape, bool closed, bool thin, Polyline? like)
        {
            var part = new Polyline();
            PolylineShapes.SetBulges(part, shape);
            part.Closed = closed;
            part.SetDatabaseDefaults(db);
            part.LayerId = carrier.LayerId;
            part.Elevation = carrier.Elevation;
            tr.AppendTo((BlockTableRecord)tr.GetObject(carrier.OwnerId, OpenMode.ForWrite), part);
            part.SetByLayer(); // theo layer như nét mang dữ liệu
            if (thin)
            {
                part.LineWeight = LineWeight.LineWeight009; // gân / nét thấy mảnh hơn mép chỉ / biên dạng cắt (như ảnh người dùng gửi 20/12)
            }

            if (like != null)
            {
                part.SetPropertiesFrom(like);
            }

            return part;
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
