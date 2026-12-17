using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using TPArch.Cad.AutoCAD;
using TPArch.Cad.AutoCAD.Interop;
using TPArch.Core.Geometry;
using TPArch.Core.Persistence;
using TPArch.Core.Project;
using TPArch.Core.Settings;
using TPArch.Core.Walls;
using Vector2 = TPArch.Core.Geometry.Vector2;

namespace TPArch.Module.Project.Services
{
    /// <summary>
    /// Bảng cửa dạng hình (spec docs/specs/project/door-board.md): vẽ theo <see cref="DoorBoardRules.Layout"/>, mỗi mục một đối tượng AutoCAD thường (polyline, chữ, dim, block ký hiệu
    /// cửa / cos / mẫu cửa). JSON của bảng nằm trên khung khổ đầu (s0/frame); sổ khung trong NOD. Vẽ lại chỉ mục đổi; mục người dùng sửa tay / xóa thì giữ (AGENTS mục 29, 33).
    /// </summary>
    internal static class DoorBoardService
    {
        /// <summary>Khóa mục mang JSON của bảng.</summary>
        public const string CarrierKey = "s0/frame";

        /// <summary>Kết quả một lần vẽ.</summary>
        internal sealed class RenderResult
        {
            public int Drawn { get; set; }

            public int Kept { get; set; }

            public int Erased { get; set; }

            public List<string> Warnings { get; } = new List<string>();
        }

        // ---------- Sổ khung + dữ liệu ----------

        /// <summary>Khung mang dữ liệu bảng còn sống (theo sổ NOD — không duyệt cả Model).</summary>
        public static List<(Polyline Frame, DoorBoard Board)> Boards(Transaction tr, Database db)
        {
            var result = new List<(Polyline, DoorBoard)>();
            foreach (long handle in Handles(tr, db))
            {
                if (db.TryGetObjectId(new Handle(handle), out ObjectId id) && !id.IsErased && tr.GetObject(id, OpenMode.ForRead) is Polyline frame && Read(tr, frame) is DoorBoard board)
                {
                    result.Add((frame, board));
                }
            }

            return result;
        }

        /// <summary>Bản vẽ có bảng cửa nào không (đọc sổ NOD, không mở khung).</summary>
        public static bool Any(Transaction tr, Database db) => Handles(tr, db).Count > 0;

        public static DoorBoard? Read(Transaction tr, Entity frame)
        {
            if (frame is null || frame.ExtensionDictionary.IsNull)
            {
                return null;
            }

            try
            {
                DataEnvelope? envelope = EnvelopeStore.Read(tr, frame);
                return DoorBoardRules.IsBoard(envelope) ? DoorBoardRules.Boards.Unwrap(envelope!) : null;
            }
            catch (System.Exception)
            {
                return null; // hỏng / bản mới hơn: bỏ qua bảng này
            }
        }

        /// <summary>Đặt sổ khung = <paramref name="handles"/> (bỏ handle đã xóa).</summary>
        public static void SetRegistry(Transaction tr, Database db, IEnumerable<long> handles)
        {
            List<long> alive = handles.Distinct().Where(h => db.TryGetObjectId(new Handle(h), out ObjectId id) && !id.IsErased).ToList();
            var nod = (DBDictionary)tr.GetObject(db.NamedObjectsDictionaryId, OpenMode.ForRead);
            if (alive.SequenceEqual(Handles(tr, db)))
            {
                return; // không đổi → không mở ghi NOD
            }

            nod.UpgradeOpen();
            using (var values = new ResultBuffer(alive.Select(h => new TypedValue((int)DxfCode.Text, h.ToString("X", CultureInfo.InvariantCulture))).ToArray()))
            {
                if (nod.Contains(DoorBoardRules.NodKey))
                {
                    var record = (Xrecord)tr.GetObject(nod.GetAt(DoorBoardRules.NodKey), OpenMode.ForWrite);
                    record.Data = values;
                }
                else
                {
                    var record = new Xrecord { Data = values };
                    nod.SetAt(DoorBoardRules.NodKey, record);
                    tr.AddNewlyCreatedDBObject(record, true);
                }
            }
        }

        public static List<long> Handles(Transaction tr, Database db)
        {
            var nod = (DBDictionary)tr.GetObject(db.NamedObjectsDictionaryId, OpenMode.ForRead);
            var result = new List<long>();
            if (!nod.Contains(DoorBoardRules.NodKey) || !(tr.GetObject(nod.GetAt(DoorBoardRules.NodKey), OpenMode.ForRead) is Xrecord record))
            {
                return result;
            }

            using (ResultBuffer? data = record.Data)
            {
                foreach (TypedValue value in data?.AsArray() ?? Array.Empty<TypedValue>())
                {
                    if (value.Value is string text && long.TryParse(text, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out long handle))
                    {
                        result.Add(handle);
                    }
                }
            }

            return result;
        }

        // ---------- Số liệu ----------

        /// <summary>
        /// Cột của bảng theo cửa đã quét; có cửa không đọc được (xref chưa tải, tường tách / gộp đổi handle, cửa đã xóa) → null: bảng giữ nguyên như đang thấy (không tự bỏ cột — mục
        /// 29), người dùng quét lại khi muốn.
        /// </summary>
        public static List<DoorBoardColumn>? Columns(DoorBoard board, DoorTagService.DoorReader reader)
        {
            var doors = new List<DoorBoardDoor>();
            foreach (DoorBoardEntry entry in board.Doors)
            {
                if (!(reader.BoardDoor(entry.DoorId, entry.WallHandle) is DoorBoardDoor door))
                {
                    return null;
                }

                doors.Add(door);
            }

            return DoorBoardRules.Columns(doors);
        }

        // ---------- Vẽ ----------

        /// <summary>
        /// Vẽ / cập nhật bảng <paramref name="board"/> vào <paramref name="space"/>. Mục còn đúng → giữ (không mở ghi); mục đổi nội dung mà người dùng chưa sửa tay → xóa + vẽ lại; mục người
        /// dùng sửa tay / xóa → giữ như vậy; mục không còn trong bảng (cột bỏ) → xóa nếu chưa sửa tay. Trả khung mang dữ liệu (ghi JSON lên đó) — null nếu người dùng đã xóa khung đầu.
        /// </summary>
        public static Polyline? Render(Transaction tr, Database db, ProjectSettings settings, ProjectModel project, ObjectId spaceId, DoorBoard board,
            IReadOnlyList<DoorBoardColumn> columns, RenderResult result)
        {
            Look look = ReadLook(tr, db);
            List<DoorBoardPart> unshifted = Parts(board, columns, look, board.Origin);
            var sheetOf = new Dictionary<string, int>(StringComparer.Ordinal);
            foreach (DoorBoardPart part in unshifted)
            {
                sheetOf[part.Key] = part.Sheet;
            }

            FollowMove(tr, db, board, sheetOf);
            FollowSheets(tr, db, board, Parts(board, columns, look, board.Origin), sheetOf);
            List<DoorBoardPart> parts = Parts(board, columns, look, board.Origin);
            DoorBoardRules.ApplySheetShifts(parts, board); // khung người dùng dời riêng: mục của khung đó vẽ ở chỗ mới (11/12)
            Dictionary<string, string> contents = Contents(board, columns, look);
            var painter = new Painter(tr, db, settings, project, spaceId, board.Scale, look.Shape, look.Template, result.Warnings);
            var wanted = new HashSet<string>(parts.Select(p => p.Key), StringComparer.Ordinal);

            // Cột bỏ khỏi bảng: xóa mục chưa sửa tay; mục sửa tay để lại (thành nét tự do của người dùng).
            foreach (KeyValuePair<string, DoorBoardItem> stale in board.Items.Where(i => !wanted.Contains(i.Key)).ToList())
            {
                if (Live(tr, db, stale.Value.Handle) is Entity entity && Shape(entity, Vector2.Zero) == stale.Value.Shape)
                {
                    Erase(tr, entity);
                    result.Erased++;
                }

                board.Items.Remove(stale.Key);
            }

            foreach (DoorBoardPart part in parts)
            {
                string content = contents[part.Key];
                Entity? current = null;
                if (board.Items.TryGetValue(part.Key, out DoorBoardItem? item))
                {
                    if (item.Handle != 0 && item.Content == content)
                    {
                        result.Kept++; // không đổi (kể cả mục người dùng đã xóa) → không đụng (mục 33)
                        continue;
                    }

                    if (item.Handle != 0) // Handle 0 = lần trước chưa vẽ được → thử lại
                    {
                        current = Live(tr, db, item.Handle);
                        if (current != null && Shape(current, Vector2.Zero) != item.Shape && UserMove(board, item, current, part.Sheet) is Vector2 moved)
                        {
                            PinUserMove(item, current, moved); // 17/12: người dùng chỉ DỜI mục (sắp xếp lại) → vẽ nội dung mới ở chỗ đã dời
                        }

                        if (current is null || Shape(current, Vector2.Zero) != item.Shape)
                        {
                            item.Content = content; // người dùng xóa / sửa tay → giữ như vậy, không vẽ lại (mục 29); ghi nhận nội dung để lần sau không coi là cũ
                            result.Kept++;
                            continue;
                        }
                    }

                    if (item.Offset != null)
                    {
                        part.Translate(item.OffsetOf()); // mục người dùng đã dời riêng: vẽ lại ở chỗ đó
                    }
                }

                Entity? drawn = null;
                try
                {
                    drawn = painter.Draw(part); // vẽ mới TRƯỚC, được rồi mới xóa cái cũ — vẽ hỏng thì hình cũ còn nguyên
                }
                catch (Autodesk.AutoCAD.Runtime.Exception ex)
                {
                    ProjectRuntime.Logger?.Error("Bảng cửa: không vẽ được " + part.Key, ex);
                    result.Warnings.Add($"Bảng cửa: chưa vẽ được {part.Key} ({ex.ErrorStatus}) — bấm ⟳ để thử lại.");
                }

                if (drawn is null)
                {
                    if (current is null)
                    {
                        board.Items[part.Key] = new DoorBoardItem { Content = content, Offset = item?.Offset }; // chưa vẽ được: nội dung đổi / ⟳ sau sẽ thử lại, không làm bảng "cũ" mãi
                    }
                    else
                    {
                        item!.Content = content; // giữ hình cũ (đã báo)
                    }

                    continue;
                }

                if (current != null)
                {
                    Erase(tr, current);
                }

                var next = new DoorBoardItem { Handle = drawn.Handle.Value, Shape = Shape(drawn, Vector2.Zero), Content = content, Offset = item?.Offset };
                next.Mark(Anchor(drawn));
                board.Items[part.Key] = next;
                result.Drawn++;
            }

            return board.Items.TryGetValue(CarrierKey, out DoorBoardItem? carrier) ? Live(tr, db, carrier.Handle) as Polyline : null;
        }

        /// <summary>Thứ dùng chung của bản vẽ mà hình bảng phụ thuộc: hình ký hiệu cửa (bảng ký hiệu) + mẫu ký hiệu cos chung.</summary>
        internal sealed class Look
        {
            public Look(DoorTagShape shape, string template)
            {
                Shape = shape;
                Template = template;
            }

            public DoorTagShape Shape { get; }

            public string Template { get; }
        }

        public static Look ReadLook(Transaction tr, Database db)
        {
            string template;
            try
            {
                template = LevelAxes.ReadLook(tr, db).Template;
            }
            catch (System.Exception)
            {
                template = new LevelAxisLook().Template; // hỏng / bản mới hơn: mẫu mặc định
            }

            return new Look(DoorTagRules.Shape(DoorTagService.ReadLook(tr, db)), template);
        }

        /// <summary>Dấu nội dung từng mục — tính ở gốc 0 nên dời cả bảng không làm "đổi nội dung" (không vẽ lại cả bảng — mục 33).</summary>
        public static Dictionary<string, string> Contents(DoorBoard board, IReadOnlyList<DoorBoardColumn> columns, Look look) =>
            Parts(board, columns, look, Vector2.Zero).ToDictionary(p => p.Key, p => p.Content, StringComparer.Ordinal);

        /// <summary>Mục cần vẽ (gốc <paramref name="origin"/>); đổi hình ký hiệu cửa / mẫu ký hiệu cos chung → nội dung đổi → vẽ lại.</summary>
        public static List<DoorBoardPart> Parts(DoorBoard board, IReadOnlyList<DoorBoardColumn> columns, Look look, Vector2 origin)
        {
            double radius = Math.Max(look.Shape.CircleRadius, look.Shape.EllipseA);
            List<DoorBoardPart> parts = DoorBoardRules.Layout(columns, board.Scale, origin, board.PerSheet, radius > 0 ? radius : DoorTagRules.Radius, board.Paper);
            foreach (DoorBoardPart part in parts)
            {
                if (part.Kind == DoorBoardPartKinds.Tag)
                {
                    part.View = look.Shape.Key;
                }
                else if (part.Kind == DoorBoardPartKinds.Level)
                {
                    part.View = look.Template;
                }
            }

            return parts;
        }

        /// <summary>Bảng có mục phải vẽ lại / thêm / bỏ không (CHỈ ĐỌC — bộ theo dõi dùng để quyết định gửi lệnh theo sau).</summary>
        public static bool Stale(DoorBoard board, IReadOnlyDictionary<string, string> contents)
        {
            if (contents.Count != board.Items.Count)
            {
                return true;
            }

            foreach (KeyValuePair<string, string> content in contents)
            {
                if (!board.Items.TryGetValue(content.Key, out DoorBoardItem? item) || item.Content != content.Value)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// Người dùng dời NGUYÊN bảng (MOVE cả bảng — mục 29): khung đầu lệch so với gốc mà hình khung không đổi, và đa số mục lệch cùng vectơ → ghim bảng ở chỗ mới (gốc mới, vân tay
        /// các mục theo chỗ mới), vẫn tự theo. Mục lệch khác (sửa riêng) giữ là sửa tay.
        /// </summary>
        private static void FollowMove(Transaction tr, Database db, DoorBoard board, IReadOnlyDictionary<string, int> sheetOf)
        {
            if (!board.Items.TryGetValue(CarrierKey, out DoorBoardItem? carrier) || !(Live(tr, db, carrier.Handle) is Polyline frame) || frame.NumberOfVertices == 0)
            {
                return;
            }

            Point2d corner = frame.GetPoint2dAt(0);
            Vector2 expected = board.Origin + board.ShiftOf(0);
            var shift = new Vector2(corner.X - expected.X, corner.Y - expected.Y);
            if (shift.Length < TPArch.Core.Geometry.Tolerance.Length || Shape(frame, shift) != carrier.Shape)
            {
                return;
            }


            // Mọi khung còn sống phải cùng dời (dời riêng vài khung → FollowSheets, khung không dời đứng yên — 11/12).
            foreach (KeyValuePair<string, DoorBoardItem> other in board.Items.Where(i => i.Key != CarrierKey && i.Key.StartsWith("s", StringComparison.Ordinal)
                && i.Key.EndsWith("/frame", StringComparison.Ordinal)))
            {
                if (Live(tr, db, other.Value.Handle) is Entity sheet && Shape(sheet, shift) != other.Value.Shape)
                {
                    return;
                }
            }

            var moved = new List<(DoorBoardItem Item, Entity Entity)>();
            var left = new List<(DoorBoardItem Item, Entity Entity)>();
            var own = new List<(DoorBoardItem Item, Entity Entity, Vector2 Moved)>();
            int alive = 0;
            foreach (KeyValuePair<string, DoorBoardItem> pair in board.Items)
            {
                DoorBoardItem item = pair.Value;
                if (Live(tr, db, item.Handle) is Entity entity)
                {
                    alive++;
                    if (Shape(entity, shift) == item.Shape)
                    {
                        moved.Add((item, entity));
                    }
                    else if (Shape(entity, Vector2.Zero) == item.Shape)
                    {
                        left.Add((item, entity));
                    }
                    else if (UserMove(board, item, entity, sheetOf.TryGetValue(pair.Key, out int sheet) ? sheet : 0) is Vector2 total)
                    {
                        own.Add((item, entity, total - shift)); // người dùng dời riêng mục này (trước / cùng lúc dời bảng): giữ độ lệch so với bảng
                    }
                }
            }

            if (moved.Count * 2 <= alive)
            {
                return; // chỉ vài nét lệch → người dùng sửa riêng, không phải dời cả bảng
            }

            board.X += shift.X;
            board.Y += shift.Y;
            Pin(tr, moved, left, shift);
            foreach ((DoorBoardItem item, Entity entity, Vector2 delta) in own)
            {
                PinUserMove(item, entity, delta);
            }
        }

        /// <summary>
        /// Ghim mục theo chỗ mới của bảng / khung: mục đã dời cùng → vân tay mới; mục còn ĐÚNG chỗ tool vẽ ở gốc cũ (bản trước vẽ sau khi người dùng đã dời — vd. chữ cấu tạo nằm chỗ
        /// ban đầu, 11/12) → dời theo khung (người dùng chưa đụng tới nó), vân tay mới.
        /// </summary>
        private static void Pin(Transaction tr, List<(DoorBoardItem Item, Entity Entity)> moved, List<(DoorBoardItem Item, Entity Entity)> left, Vector2 shift)
        {
            foreach ((DoorBoardItem item, Entity entity) in moved)
            {
                item.Shape = Shape(entity, Vector2.Zero);
                ShiftMark(item, shift);
            }

            foreach ((DoorBoardItem item, Entity entity) in left)
            {
                var write = (Entity)tr.GetObject(entity.ObjectId, OpenMode.ForWrite, false, true);
                write.TransformBy(Matrix3d.Displacement(new Vector3d(shift.X, shift.Y, 0)));
                item.Shape = Shape(write, Vector2.Zero);
                ShiftMark(item, shift);
            }
        }

        /// <summary>
        /// Người dùng dời RIÊNG một / vài khung của bảng (11/12 — ảnh: dời bảng xong chọn cấu tạo, chữ vẫn vẽ ở chỗ ban đầu): khung lệch chỗ tool đặt mà hình khung không đổi, và đa số
        /// mục của khung lệch cùng vectơ → cộng độ dời riêng của khung đó (<see cref="DoorBoard.AddShift"/>), vân tay mục theo chỗ mới. Khung khác đứng yên (mục 29: dời một hình không
        /// kéo hình khác). <paramref name="parts"/> = mục ở gốc bảng, CHƯA cộng độ dời riêng.
        /// </summary>
        private static void FollowSheets(Transaction tr, Database db, DoorBoard board, List<DoorBoardPart> parts, IReadOnlyDictionary<string, int> sheetOf)
        {
            foreach (DoorBoardPart sheetFrame in parts.Where(p => p.Role == DoorBoardRoles.Sheet && p.Points.Count > 0))
            {
                int sheet = sheetFrame.Sheet;
                if (!board.Items.TryGetValue(sheetFrame.Key, out DoorBoardItem? carrier) || !(Live(tr, db, carrier.Handle) is Polyline frame) || frame.NumberOfVertices == 0)
                {
                    continue;
                }

                Point2d corner = frame.GetPoint2dAt(0);
                Vector2 expected = sheetFrame.Points[0] + board.ShiftOf(sheet);
                var shift = new Vector2(corner.X - expected.X, corner.Y - expected.Y);
                if (shift.Length < TPArch.Core.Geometry.Tolerance.Length || Shape(frame, shift) != carrier.Shape)
                {
                    continue;
                }

                var moved = new List<(DoorBoardItem Item, Entity Entity)>();
                var left = new List<(DoorBoardItem Item, Entity Entity)>();
                var own = new List<(DoorBoardItem Item, Entity Entity, Vector2 Moved)>();
                int alive = 0;
                foreach (DoorBoardPart part in parts.Where(p => p.Sheet == sheet))
                {
                    if (board.Items.TryGetValue(part.Key, out DoorBoardItem? item) && Live(tr, db, item.Handle) is Entity entity)
                    {
                        alive++;
                        if (Shape(entity, shift) == item.Shape)
                        {
                            moved.Add((item, entity));
                        }
                        else if (Shape(entity, Vector2.Zero) == item.Shape)
                        {
                            left.Add((item, entity));
                        }
                        else if (UserMove(board, item, entity, sheetOf.TryGetValue(part.Key, out int at) ? at : sheet) is Vector2 total)
                        {
                            own.Add((item, entity, total - shift));
                        }
                    }
                }

                if (moved.Count * 2 <= alive)
                {
                    continue; // chỉ vài nét lệch → sửa riêng
                }

                board.AddShift(sheet, shift);
                Pin(tr, moved, left, shift);
                foreach ((DoorBoardItem item, Entity entity, Vector2 delta) in own)
                {
                    PinUserMove(item, entity, delta);
                }
            }
        }

        /// <summary>Ghi JSON bảng lên khung (mở ghi kể cả layer khóa).</summary>
        public static void Write(Transaction tr, Polyline frame, DoorBoard board)
        {
            var write = (Polyline)tr.GetObject(frame.ObjectId, OpenMode.ForWrite, false, true);
            EnvelopeStore.Write(tr, write, DoorBoardRules.Boards.Wrap(board));
        }

        /// <summary>
        /// Người dùng chỉ DỜI mục <paramref name="item"/> (MOVE / grip dời — 17/12 "move sắp xếp lại tự do"): mốc hiện tại lệch mốc đã ghi, và lùi đúng độ lệch đó thì hình y như lúc
        /// tool vẽ → trả độ dời; sửa khác (đổi chữ, kéo đỉnh, xoay…) / không đọc được mốc → null (giữ là sửa tay — mục 29). Mốc đã ghi: <see cref="DoorBoardItem.At"/>; bảng cũ chưa ghi
        /// → điểm đầu trong dấu nội dung + gốc bảng + độ dời khung + độ dời riêng (đúng với nét, chữ, dim, ký hiệu; mẫu cửa không đoán được → null).
        /// </summary>
        private static Vector2? UserMove(DoorBoard board, DoorBoardItem item, Entity entity, int sheet)
        {
            if (!(Anchor(entity) is Vector2 now))
            {
                return null;
            }

            Vector2? was = item.At != null
                ? new Vector2(item.At.X, item.At.Y)
                : DoorBoardRules.ContentAnchor(item.Content) is Vector2 drawn ? drawn + board.Origin + board.ShiftOf(sheet) + item.OffsetOf() : (Vector2?)null;
            if (!(was is Vector2 at))
            {
                return null;
            }

            Vector2 moved = now - at;
            return moved.Length >= TPArch.Core.Geometry.Tolerance.Length && Shape(entity, moved) == item.Shape ? moved : (Vector2?)null;
        }

        /// <summary>Ghi nhận mục người dùng dời riêng: độ dời riêng += <paramref name="delta"/>, vân tay + mốc theo chỗ mới (lần sau vẽ lại ở đó).</summary>
        private static void PinUserMove(DoorBoardItem item, Entity entity, Vector2 delta)
        {
            item.AddOffset(delta);
            item.Shape = Shape(entity, Vector2.Zero);
            item.Mark(Anchor(entity));
        }

        /// <summary>Mục dời theo bảng / khung: mốc đã ghi dời theo (bảng cũ chưa ghi mốc → mốc tính từ gốc bảng, tự đúng).</summary>
        private static void ShiftMark(DoorBoardItem item, Vector2 shift)
        {
            if (item.At != null)
            {
                item.Mark(new Vector2(item.At.X + shift.X, item.At.Y + shift.Y));
            }
        }

        /// <summary>Điểm mốc của đối tượng bảng (đi theo MOVE): đỉnh đầu polyline, điểm chèn block, chỗ đặt chữ, gốc gióng đầu dim.</summary>
        private static Vector2? Anchor(Entity entity)
        {
            switch (entity)
            {
                case Polyline polyline when polyline.NumberOfVertices > 0:
                    Point2d first = polyline.GetPoint2dAt(0);
                    return new Vector2(first.X, first.Y);
                case BlockReference reference:
                    return new Vector2(reference.Position.X, reference.Position.Y);
                case MText mtext:
                    return new Vector2(mtext.Location.X, mtext.Location.Y);
                case DBText text:
                    Point3d at = text.HorizontalMode == TextHorizontalMode.TextLeft && text.VerticalMode == TextVerticalMode.TextBase ? text.Position : text.AlignmentPoint;
                    return new Vector2(at.X, at.Y);
                case RotatedDimension dimension:
                    return new Vector2(dimension.XLine1Point.X, dimension.XLine1Point.Y);
                default:
                    return null;
            }
        }

        /// <summary>Đối tượng của mục bảng còn sống; đã xóa → null.</summary>
        private static Entity? Live(Transaction tr, Database db, long handle) =>
            handle != 0 && db.TryGetObjectId(new Handle(handle), out ObjectId id) && !id.IsErased && tr.GetObject(id, OpenMode.ForRead) is Entity entity ? entity : null;

        private static void Erase(Transaction tr, Entity entity)
        {
            var write = (Entity)tr.GetObject(entity.ObjectId, OpenMode.ForWrite, false, true);
            write.Erase();
        }

        /// <summary>
        /// Vân tay hình hiện tại như khi lùi <paramref name="shift"/> (đổi so với lúc vẽ = người dùng sửa tay). MText đọc cả nội dung; dim theo vân tay bộ dim (điểm đường dim AutoCAD tự
        /// trượt dọc đường dim sau lưu / mở lại — pitfalls 08/12) + gốc gióng đầu.
        /// </summary>
        public static string Shape(Entity entity, Vector2 shift)
        {
            switch (entity)
            {
                case MText text:
                    return DeployFingerprint.Of("MText", text.Layer, new[] { text.Location.X - shift.X, text.Location.Y - shift.Y, text.TextHeight, text.Width, text.Rotation }, text.Contents);
                case RotatedDimension dimension:
                    DimItemState state = ViewRenderer.DimState(dimension);
                    return DeployFingerprint.Of("DIM", string.Empty, new[] { state.Anchor.X - shift.X, state.Anchor.Y - shift.Y }, state.Shape);
                default:
                    return DeployRepresentation.Fingerprint(entity, shift);
            }
        }

        /// <summary>Vẽ từng loại mục (dùng chung layer / kiểu dim / block cho cả lần vẽ).</summary>
        private sealed class Painter
        {
            private readonly Transaction _tr;
            private readonly Database _db;
            private readonly ProjectSettings _settings;
            private readonly ObjectId _spaceId;
            private BlockTableRecord? _space;
            private readonly double _scale;
            private readonly DoorTagShape _shape;
            private readonly string _template;
            private readonly List<string> _warnings;
            private readonly ViewRenderer _renderer;
            private readonly Dictionary<string, ObjectId> _layers = new Dictionary<string, ObjectId>(StringComparer.Ordinal);
            private ObjectId _dimStyle;

            public Painter(Transaction tr, Database db, ProjectSettings settings, ProjectModel project, ObjectId spaceId, double scale, DoorTagShape shape, string template,
                List<string> warnings)
            {
                _tr = tr;
                _db = db;
                _settings = settings;
                _spaceId = spaceId;
                _scale = scale;
                _shape = shape;
                _template = template;
                _warnings = warnings;
                _renderer = new ViewRenderer(tr, db, settings, project);
            }

            /// <summary>Không gian vẽ — chỉ mở ghi khi thật sự vẽ (bảng không đổi thì không đụng — mục 33).</summary>
            private BlockTableRecord Space => _space ??= (BlockTableRecord)_tr.GetObject(_spaceId, OpenMode.ForWrite);

            public Entity? Draw(DoorBoardPart part)
            {
                switch (part.Kind)
                {
                    case DoorBoardPartKinds.Polyline:
                        return Polyline(part);
                    case DoorBoardPartKinds.Text:
                        return part.TopLeft ? Paragraph(part) : Text(part);
                    case DoorBoardPartKinds.Dim:
                        return Dim(part);
                    case DoorBoardPartKinds.Tag:
                        return Tag(part);
                    case DoorBoardPartKinds.Level:
                        return Level(part);
                    case DoorBoardPartKinds.Sample:
                        return Sample(part);
                    default:
                        return null;
                }
            }

            private Entity Polyline(DoorBoardPart part)
            {
                var polyline = new Polyline();
                for (int i = 0; i < part.Points.Count; i++)
                {
                    polyline.AddVertexAt(i, new Point2d(part.Points[i].X, part.Points[i].Y), i < part.Bulges.Count ? part.Bulges[i] : 0, 0, 0);
                }

                polyline.Closed = part.Closed;
                Entity added = Add(polyline, Layer(part.Role));
                if (part.Role == DoorBoardRoles.Floor && part.Scale > 0)
                {
                    LayerLinetypeScales.Set(_tr, polyline, Math.Max(1, part.Scale * DoorBoardRules.AxisLinetypeFactor)); // nét trục gạch chấm như trục cao độ mặt cắt (10/12 "chuẩn hóa nét grid")
                }

                return added;
            }

            private Entity Text(DoorBoardPart part)
            {
                var text = new DBText
                {
                    TextString = part.Text,
                    Height = part.Height,
                    HorizontalMode = part.Centered ? TextHorizontalMode.TextCenter : TextHorizontalMode.TextLeft,
                    VerticalMode = TextVerticalMode.TextVerticalMid,
                };
                Add(text, Layer(part.Role));
                text.AlignmentPoint = part.Points[0].ToPoint3d();
                text.AdjustAlignment(_db);
                return text;
            }

            private Entity Paragraph(DoorBoardPart part)
            {
                var text = new MText
                {
                    Contents = part.Text,
                    TextHeight = part.Height,
                    Width = part.Width,
                    Attachment = AttachmentPoint.TopLeft,
                    Location = part.Points[0].ToPoint3d(),
                };
                return Add(text, Layer(part.Role));
            }

            private Entity Dim(DoorBoardPart part)
            {
                if (_dimStyle.IsNull)
                {
                    _dimStyle = DimStyles.Ensure(_tr, _db, _settings.Dim?.Style ?? new DimStyleSpec(), _scale);
                }

                var dimension = new RotatedDimension(part.Rotation, part.Points[0].ToPoint3d(), part.Points[1].ToPoint3d(), part.DimLine.ToPoint3d(), string.Empty, _dimStyle);
                Add(dimension, Layer(part.Role));
                dimension.DimensionStyle = _dimStyle; // SetDatabaseDefaults đặt về kiểu hiện hành
                dimension.Dimtix = true; // số luôn giữa đoạn (mục 30)
                dimension.RecomputeDimensionBlock(true);
                return dimension;
            }

            private Entity? Tag(DoorBoardPart part)
            {
                if (part.Values is null)
                {
                    return null;
                }

                return DoorTagService.InsertPlain(_tr, _db, Space, _shape, part.Points[0].ToPoint3d(), part.Scale, StandardLayer(LayerIds.DoorTag), StandardLayer(LayerIds.Text),
                    part.Values);
            }

            /// <summary>Ký hiệu sàn hoàn thiện = ký hiệu cos chung của bản vẽ (mẫu tam giác / tròn của trục cos — người dùng chốt: "tận dụng kí hiệu cote").</summary>
            private Entity Level(DoorBoardPart part)
            {
                Vector2 at = part.Points[0];
                DeploySymbol symbol = LevelMarkTemplates.Build(_template, at, part.Text, DoorBoardRules.FloorName, true, false, part.Scale);
                ObjectId blockId = TPArch.Cad.AutoCAD.Interop.SymbolBlocks.Ensure(_tr, _db, symbol, Layer(DoorBoardRoles.Text));
                var mark = new BlockReference(at.ToPoint3d(), blockId) { ScaleFactors = new Scale3d(part.Scale) };
                Add(mark, Layer(DoorBoardRoles.Symbol));
                ToolBlocks.SetAttributes(_tr, mark, new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
                {
                    [LevelMarkTemplates.CosTag] = part.Text,
                    [LevelMarkTemplates.NameTag] = DoorBoardRules.FloorName,
                });
                foreach (ObjectId attributeId in mark.AttributeCollection)
                {
                    if (!attributeId.IsErased && _tr.GetObject(attributeId, OpenMode.ForRead) is AttributeReference name && string.Equals(name.Tag, LevelMarkTemplates.NameTag, StringComparison.OrdinalIgnoreCase))
                    {
                        name.UpgradeOpen();
                        name.Height = DoorBoardRules.FloorNameHeight * part.Scale; // chữ sàn theo ảnh người dùng (10/12); block cos chung không đổi
                        name.WidthFactor = DoorBoardRules.FloorNameWidthFactor;
                    }
                }

                return mark;
            }

            /// <summary>Mẫu cửa (spec walls/door-views.md): cùng block <c>&lt;Mã&gt;_CUA_&lt;mã cửa&gt;_MD / _MB</c> với hình triển khai.</summary>
            private Entity? Sample(DoorBoardPart part)
            {
                if (part.Sample is null)
                {
                    return null;
                }

                string code = part.Key.Split('/').Length > 1 ? part.Key.Split('/')[1] : string.Empty;
                DeployDoorBlock door = RoomDeployRules.SampleDoorBlock(code, part.View, part.Sample, part.DoorWidth, part.DoorHeight, part.Points[0], DeploySource.None);
                Entity? entity = _renderer.InsertSampleDoor(Space, door, _scale);
                _warnings.AddRange(_renderer.Warnings);
                _renderer.Warnings.Clear();
                return entity;
            }

            private Entity Add(Entity entity, ObjectId layer)
            {
                entity.SetDatabaseDefaults(_db);
                entity.LayerId = layer;
                _tr.AppendTo(Space, entity);
                entity.SetByLayer();
                return entity;
            }

            private ObjectId Layer(string role)
            {
                if (_layers.TryGetValue(role, out ObjectId id))
                {
                    return id;
                }

                switch (role)
                {
                    case DoorBoardRoles.Sheet:
                        id = StandardLayer(_settings.FindLayer(LayerIds.Sheet) != null ? LayerIds.Sheet : LayerIds.Text); // như khung bản vẽ (SheetRenderer)
                        break;
                    case DoorBoardRoles.Grid:
                        id = StandardLayer(LayerIds.Text); // như bảng thống kê
                        break;
                    case DoorBoardRoles.Floor:
                        id = _renderer.LayerFor(nameof(DeployStroke.Axis)); // nét sàn = nét trục (layer trục ⚙ A_Grid, gạch chấm) — 10/12 "chuẩn hóa nét grid"
                        break;
                    case DoorBoardRoles.Door:
                        id = _renderer.LayerFor(DeployLayers.Door);
                        break;
                    case DoorBoardRoles.Dim:
                        id = _renderer.LayerFor(DeployLayers.Dim);
                        break;
                    case DoorBoardRoles.Symbol:
                        id = _renderer.LayerFor(DeployLayers.Symbol);
                        break;
                    case DoorBoardRoles.Tag:
                        id = StandardLayer(LayerIds.DoorTag);
                        break;
                    default:
                        id = _renderer.LayerFor(DeployLayers.Text);
                        break;
                }

                _layers[role] = id;
                return id;
            }

            private ObjectId StandardLayer(string layerId) => SymbolTables.EnsureLayer(_tr, _db, _settings.GetLayer(layerId));
        }
    }
}
