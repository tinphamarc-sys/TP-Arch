using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.Runtime;
using TPArch.Cad.AutoCAD;
using TPArch.Cad.AutoCAD.Interop;
using TPArch.Core.Geometry;
using TPArch.Core.Project;
using TPArch.Core.Walls;
using TPArch.Module.Walls.Services;

namespace TPArch.Module.Walls.Commands
{
    /// <summary>
    /// <c>TPA_XREF_DOORS</c> — cửa tool từ BLOCK CỬA của mặt bằng đối tác (spec <c>docs/specs/project/xref-normalize.md</c>, chặng X3; chạy trong tab file xref sau bước Tường, hoặc bản
    /// vẽ bất kỳ đã có tường tool): bấm từng block cửa mẫu (block động → tên block gốc), mẫu mới hỏi MỘT lần loại / cao / bậu → tool tìm mọi bản chèn cùng block nằm trên tường tool
    /// (Core <see cref="XrefDoors"/>) → hình tạm → Vẽ: ô cửa khoét trên tường (đúng chỗ, bề rộng giữ số lẻ, bản lề / phía mở theo cung cánh), kiểu cửa theo mẫu + bề rộng (mã D / S / L
    /// chung dự án — sổ mẫu nhớ trong NOD <c>TPA_XREF_NORMALIZE</c>, tab xref chép từ / về file tổng), mẫu mặt bằng = chính hình block (câu 6) → XÓA block gốc (câu 2). Block không
    /// nằm trên tường / chỗ đã có cửa: giữ, báo. Một lệnh = một bước UNDO.
    /// </summary>
    public sealed partial class WallCommands
    {
        [CommandMethod(WallCommandNames.FromPartnerDoors)]
        public void FromPartnerDoors()
        {
            Run("dựng cửa từ block đối tác", (doc, ed, settings) =>
            {
                Database db = doc.Database;
                XrefNormalizeSettings normalize = db.Run(tr => ReadXrefNormalize(tr, db));
                var blocks = new List<string>();
                if (!AskDoorBlocks(ed, db, normalize, blocks))
                {
                    return;
                }

                if (!(NormalizeScope.Ask(ed) is NormalizeScope scope)) // V7-2: chỉ block vừa quét chọn
                {
                    return;
                }

                var warnings = new List<string>();
                List<WallItem> walls = new List<WallItem>();
                List<PartnerDoor> doors = new List<PartnerDoor>();
                db.Run(tr =>
                {
                    walls = WallSelection.All(tr, db, warnings);
                    doors = ReadPartnerDoors(tr, db, blocks, scope);
                });
                if (doors.Count == 0)
                {
                    ed.WriteMessage("\nTP-Arch: không thấy bản chèn nào của block mẫu trong vùng quét.");
                    return;
                }

                // Dò trước cả lượt (chưa ghi): ô cửa trùng cửa đã có / trùng ô vừa dò trên cùng tường → bỏ (chạy lại lệnh không đặt chồng).
                List<Wall> wallData = walls.Select(w => w.Wall).ToList();

                // Cửa trong khe giữa hai tường thẳng hàng (bước Tường không nối qua) → gộp hai tường trước, rồi mới dò ô cửa trên bộ tường cuối.
                var removedWalls = new HashSet<int>();
                var changedWalls = new HashSet<int>();
                foreach (PartnerDoor door in doors)
                {
                    if (XrefDoors.Locate(wallData, door.Shapes) is null && XrefDoors.BridgeGap(wallData, door.Shapes) is (int kept, int removed, Wall merged))
                    {
                        wallData[kept] = merged;
                        changedWalls.Add(kept);
                        if (removed >= 0)
                        {
                            wallData[removed] = new Wall();
                            removedWalls.Add(removed); // cùng kiểu → gộp; khác bề dày → chỉ kéo tường chứa cửa (Removed = −1)
                        }
                    }
                }

                changedWalls.ExceptWith(removedWalls);
                var taken = new Dictionary<int, List<(double Start, double End)>>();
                var placed = new List<(PartnerDoor Door, XrefDoorPlacement Place)>();
                var missed = new List<PartnerDoor>();
                int duplicate = 0;
                foreach (PartnerDoor door in doors)
                {
                    if (!(XrefDoors.Locate(wallData, door.Shapes) is XrefDoorPlacement place))
                    {
                        missed.Add(door);
                        continue;
                    }

                    List<(double Start, double End)> used = taken.TryGetValue(place.Wall, out List<(double, double)>? list) ? list : taken[place.Wall] = new List<(double, double)>();
                    if (XrefDoors.Overlaps(wallData[place.Wall], place.Start, place.End) || used.Any(u => u.Start < place.End - 1 && u.End > place.Start + 1))
                    {
                        duplicate++;
                        continue;
                    }

                    used.Add((place.Start, place.End));
                    placed.Add((door, place));
                }

                // Hai mép ô cửa về lưới 1 mm của tường đã chuẩn hóa (người dùng 02/12: dim tạm cửa 382,2 → 382).
                (double gridX, double gridY) = XrefDoors.GridOrigin(wallData);
                placed = placed.Select(p => (p.Door, XrefDoors.RoundToGrid(wallData[p.Place.Wall], p.Place, gridX, gridY))).ToList();
                // Ô cửa vượt nách tường (tường gãy khúc, sát góc) → giữ block, báo đỏ — không để một ô hỏng chặn cả lệnh.
                missed.AddRange(placed.Where(p => !XrefDoors.FitsSegment(wallData[p.Place.Wall], p.Place)).Select(p => p.Door));
                placed = placed.Where(p => XrefDoors.FitsSegment(wallData[p.Place.Wall], p.Place)).ToList();

                if (placed.Count == 0)
                {
                    ed.WriteMessage(walls.Count == 0
                        ? "\nTP-Arch: bản vẽ chưa có tường tool — bấm Tường (dựng tường từ nét) trước, rồi Cửa."
                        : $"\nTP-Arch: không bản chèn nào nằm trên tường tool ({missed.Count} ngoài tường, {duplicate} chỗ đã có cửa).");
                    return;
                }

                bool draw;
                using (var preview = new TransientPreview())
                {
                    foreach ((PartnerDoor _, XrefDoorPlacement place) in placed)
                    {
                        preview.Add(Footprint(place), TransientPreview.TentativeColor);
                    }

                    foreach (PartnerDoor door in missed.Where(d => d.Box.HasValue))
                    {
                        preview.Add(Loop(Corners(door.Box!.Value)), 1);
                    }

                    var ask = new PromptKeywordOptions($"\nTìm được {placed.Count} cửa trên tường"
                        + (removedWalls.Count > 0 ? $" (nối {removedWalls.Count} khe tường)" : string.Empty)
                        + (missed.Count > 0 ? $", {missed.Count} block không nằm trên tường (đỏ — giữ)" : string.Empty)
                        + (duplicate > 0 ? $", {duplicate} chỗ đã có cửa (bỏ qua)" : string.Empty)) { AllowNone = true };
                    ask.Keywords.AddKey("Draw", "V", "Vẽ");
                    ask.Keywords.AddKey("Cancel", "H", "Hủy");
                    ask.Keywords.Default = "Draw";
                    PromptResult answer = ed.GetKeywords(ask);
                    draw = (answer.Status == PromptStatus.OK && answer.StringResult == "Draw") || answer.Status == PromptStatus.None;
                }

                if (!draw)
                {
                    return;
                }

                int createdTypes = 0, loose = 0, seen = 0;
                var codes = new SortedSet<string>(StringComparer.OrdinalIgnoreCase);
                WallRenderer renderer = Render(db, settings, r =>
                {
                    Transaction tr = db.TransactionManager.TopTransaction;
                    List<DoorType> types = DoorTypeStore.Read(tr, db, settings, out _);
                    foreach (int removed in removedWalls)
                    {
                        r.Erase((Entity)tr.GetObject(walls[removed].Id, OpenMode.ForWrite, false, true)); // đã gộp vào tường cùng hàng qua khe cửa
                    }

                    foreach (int index in changedWalls.Concat(placed.Select(p => p.Place.Wall)).Distinct())
                    {
                        WallItem item = walls[index];
                        item.Wall = wallData[index];
                        foreach ((PartnerDoor door, XrefDoorPlacement place) in placed.Where(p => p.Place.Wall == index))
                        {
                            XrefDoorMap map = XrefDoors.Find(normalize.Doors, door.Block)!;
                            string? depth = null;
                            DoorSample? plan = map.Kind == XrefDoorKind.Hole ? null : DoorSamples.FromPlanFrame(door.Shapes, place.Frame, out depth);
                            DoorType type = XrefDoors.TypeFor(map, types, place.Width, plan, settings, depth, out bool created);
                            createdTypes += created ? 1 : 0;
                            codes.Add(type.Code);
                            WallOpening opening = WallOpening.CreateNew();
                            DoorTypeRules.ApplyTo(type, opening, place.Station);
                            opening.Width = place.Width;
                            opening.Hinge = place.Hinge;
                            opening.Swing = place.Swing;
                            item.Wall.Openings.Add(opening);
                            tr.GetObject(door.Id, OpenMode.ForWrite).Erase(); // block gốc đã thành cửa tool (câu 2)
                        }

                        r.Update((Entity)tr.GetObject(item.Id, OpenMode.ForWrite, false, true), item.Wall);
                    }

                    // Nét rời trên layer cửa của đối tác (khung / kính cửa sổ ngoài block) nằm trọn trong ô cửa vừa đặt → xóa (đã thành cửa tool).
                    var doorLayers = new HashSet<string>(placed.Select(p => ((Entity)tr.GetObject(p.Door.Id, OpenMode.ForRead, true)).Layer), StringComparer.OrdinalIgnoreCase);
                    var model = (BlockTableRecord)tr.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(db), OpenMode.ForRead);
                    var frames = new List<ObjectId>();
                    var faces = new List<ObjectId>();
                    foreach (ObjectId id in model)
                    {
                        if (!(tr.GetObject(id, OpenMode.ForRead) is Curve curve) || !(curve is Line || curve is Polyline) || !doorLayers.Contains(curve.Layer)
                            || WallSelection.IsToolEntity(tr, curve))
                        {
                            continue;
                        }

                        List<Vector2> points = curve is Line line
                            ? new List<Vector2> { line.StartPoint.ToVector2(), line.EndPoint.ToVector2() }
                            : Enumerable.Range(0, ((Polyline)curve).NumberOfVertices).Select(i => ((Polyline)curve).GetPoint2dAt(i).ToVector2()).ToList();
                        (PartnerDoor Door, XrefDoorPlacement Place)? hit = placed.Cast<(PartnerDoor, XrefDoorPlacement)?>()
                            .FirstOrDefault(p => XrefDoors.InsideOpening(wallData[p!.Value.Item2.Wall], p.Value.Item2, points));
                        if (hit.HasValue)
                        {
                            // Nét nằm đúng mặt tường (mặt tường / bệ kẻ qua ô cửa — ảnh 02/12 "chuẩn cửa sổ xong thiếu nét") → giữ, thành nét thấy; còn lại = khung / kính → xóa.
                            (XrefDoors.OnFace(wallData[hit.Value.Place.Wall], points) ? faces : frames).Add(id);
                        }
                    }

                    foreach (ObjectId id in frames)
                    {
                        tr.GetObject(id, OpenMode.ForWrite).Erase();
                        loose++;
                    }

                    if (faces.Count > 0)
                    {
                        ObjectId seenLayer = SymbolTables.EnsureLayer(tr, db, settings.GetLayer(SeenLineKinds.LayerId(SeenLineKinds.Seen)));
                        foreach (ObjectId id in faces)
                        {
                            var curve = (Entity)tr.GetObject(id, OpenMode.ForWrite);
                            curve.LayerId = seenLayer;
                            curve.SetByLayer();
                            SeenLines.Tag(tr, curve, SeenLineKinds.Seen);
                            TPArch.Cad.AutoCAD.Interop.Fingerprints.Stamp(tr, curve, Guid.NewGuid().ToString("D"), TPArch.Core.Interop.BimKinds.SeenLine);
                            seen++;
                        }
                    }

                    DoorTypeStore.Write(tr, db, types);
                    EnvelopeStore.WriteNamed(tr, db, XrefNormalize.Key, XrefNormalize.Serializer.Wrap(normalize));
                });

                WallsRuntime.DoorTypes?.Refresh();
                if (removedWalls.Count > 0)
                {
                    AutoJoin(ed, db, settings); // tường gộp qua khe → nối góc lại (gồm cập nhật bảng thống kê)
                }
                else
                {
                    UpdateSchedules(db, settings);
                }

                string text = $"đã đặt {placed.Count} cửa ({string.Join(", ", codes)})"
                    + (createdTypes > 0 ? $", tạo {createdTypes} kiểu cửa mới" : string.Empty)
                    + (removedWalls.Count > 0 ? $", nối {removedWalls.Count} khe tường" : string.Empty)
                    + (loose > 0 ? $", xóa {loose} nét khung cửa rời" : string.Empty)
                    + (seen > 0 ? $", giữ {seen} nét mặt tường qua ô cửa thành nét thấy" : string.Empty)
                    + (missed.Count > 0 ? $"; {missed.Count} block không nằm trên tường — giữ" : string.Empty);
                ed.WriteMessage("\nTP-Arch: " + text + ".");
                TPArch.UI.Feedback.Toasts.Success(char.ToUpper(text[0], CultureInfo.CurrentCulture) + text.Substring(1), "xref.doors");
                PrintWarnings(ed, renderer.Warnings.Concat(warnings).ToList());
            });
        }

        private static XrefNormalizeSettings ReadXrefNormalize(Transaction tr, Database db) =>
            EnvelopeStore.ReadNamed(tr, db, XrefNormalize.Key) is TPArch.Core.Persistence.DataEnvelope envelope
                ? XrefNormalize.Serializer.Unwrap(envelope)
                : new XrefNormalizeSettings();

        /// <summary>
        /// Bấm block cửa mẫu tới khi Enter (câu 4): mẫu mới → hỏi loại / cao / bậu một lần (nhớ trong sổ mẫu); bấm lại mẫu đã chọn → hỏi lại (sửa chọn nhầm). Enter khi chưa bấm gì
        /// = mọi mẫu đã nhớ (chuẩn hóa lại một chạm — câu 11). L = bỏ các mẫu vừa bấm. false = Esc.
        /// </summary>
        private static bool AskDoorBlocks(Editor ed, Database db, XrefNormalizeSettings normalize, List<string> blocks)
        {
            while (true)
            {
                List<string> remembered = normalize.Doors.Where(d => d.Kind != XrefDoorKind.Skip).Select(d => d.Block).ToList();
                string known = blocks.Count > 0 ? string.Join(", ", blocks)
                    : remembered.Count > 0 ? $"Enter = {remembered.Count} mẫu đã nhớ" : "chưa có mẫu";
                var options = new PromptEntityOptions($"\nBấm block cửa mẫu ({known}), Enter xong") { AllowNone = true };
                options.Keywords.AddKey("Reset", "L", "Làm lại");
                PromptEntityResult picked = ed.GetEntity(options);
                if (picked.Status == PromptStatus.Keyword)
                {
                    blocks.Clear();
                    continue;
                }

                if (picked.Status == PromptStatus.None)
                {
                    if (blocks.Count == 0)
                    {
                        if (remembered.Count == 0)
                        {
                            ed.WriteMessage("\nTP-Arch: bấm ít nhất một block cửa mẫu.");
                            continue;
                        }

                        blocks.AddRange(remembered);
                    }

                    return true;
                }

                if (picked.Status != PromptStatus.OK)
                {
                    return false;
                }

                Vector2 at = picked.PickedPoint.TransformBy(ed.CurrentUserCoordinateSystem).ToVector2();
                (string name, string layer) = db.Run(tr => PickedDoorBlock(tr, db, picked.ObjectId, at) is BlockReference reference
                    ? (Fingerprints.EffectiveName(tr, reference), reference.Layer)
                    : (string.Empty, string.Empty));
                if (name.Length == 0)
                {
                    ed.WriteMessage("\nTP-Arch: chỗ bấm không có block cửa — bấm vào nét cánh / khuôn của block cửa.");
                    continue;
                }

                XrefDoorMap? map = XrefDoors.Find(normalize.Doors, name);
                bool again = blocks.Any(b => string.Equals(b, name, StringComparison.OrdinalIgnoreCase));
                if (map is null || again || map.Kind == XrefDoorKind.Skip)
                {
                    XrefDoorMap? asked = AskDoorKind(ed, name, layer, map);
                    if (asked is null)
                    {
                        return false;
                    }

                    if (map is null)
                    {
                        normalize.Doors.Add(map = asked);
                    }
                    else if (map.Kind != asked.Kind || Math.Abs(map.Height - asked.Height) > 0.5 || Math.Abs(map.Sill - asked.Sill) > 0.5)
                    {
                        map.Kind = asked.Kind;
                        map.Height = asked.Height;
                        map.Sill = asked.Sill;
                        map.Sizes.Clear(); // đổi loại / cỡ → kiểu mới, mã mới (không đổi nghĩa mã cũ đã thống kê)
                    }
                }

                if (map.Kind == XrefDoorKind.Skip)
                {
                    blocks.RemoveAll(b => string.Equals(b, name, StringComparison.OrdinalIgnoreCase));
                    ed.WriteMessage($"\nTP-Arch: {name} — không phải cửa, bỏ qua.");
                    continue;
                }

                if (!again)
                {
                    blocks.Add(name);
                }

                ed.WriteMessage($"\nTP-Arch: {name} = {KindLabel(map.Kind)}, cao {map.Height:0.#}" + (map.Sill > 0 ? $", bậu {map.Sill:0.#}" : string.Empty) + ".");
            }
        }

        /// <summary>
        /// Block cửa ở chỗ bấm: bấm trúng bản chèn đối tác → nó; trúng thứ khác (cửa sổ nằm trọn trong tường → AutoCAD chọn tường tool vẽ sau, nét / hatch đè) → bản chèn đối tác NHỎ
        /// NHẤT có khung bao chứa điểm bấm. Không có → null.
        /// </summary>
        private static BlockReference? PickedDoorBlock(Transaction tr, Database db, ObjectId picked, Vector2 at)
        {
            bool Partner(BlockReference r) => !WallSelection.IsToolEntity(tr, r)
                && !(tr.GetObject(r.BlockTableRecord, OpenMode.ForRead) is BlockTableRecord record && (record.IsFromExternalReference || record.IsLayout));
            if (tr.GetObject(picked, OpenMode.ForRead) is BlockReference direct && Partner(direct))
            {
                return direct;
            }

            const double slack = 5;
            BlockReference? best = null;
            double bestArea = double.MaxValue;
            var model = (BlockTableRecord)tr.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(db), OpenMode.ForRead);
            foreach (ObjectId id in model)
            {
                if (id.ObjectClass.DxfName != "INSERT" || !(tr.GetObject(id, OpenMode.ForRead) is BlockReference reference) || !Partner(reference))
                {
                    continue;
                }

                Extents3d box;
                try
                {
                    box = reference.GeometricExtents;
                }
                catch (Autodesk.AutoCAD.Runtime.Exception)
                {
                    continue;
                }

                double area = (box.MaxPoint.X - box.MinPoint.X) * (box.MaxPoint.Y - box.MinPoint.Y);
                if (at.X >= box.MinPoint.X - slack && at.X <= box.MaxPoint.X + slack && at.Y >= box.MinPoint.Y - slack && at.Y <= box.MaxPoint.Y + slack && area < bestArea)
                {
                    best = reference;
                    bestArea = area;
                }
            }

            return best;
        }

        private static string KindLabel(string kind) =>
            kind == XrefDoorKind.Window ? "cửa sổ" : kind == XrefDoorKind.Hole ? "ô trống" : kind == XrefDoorKind.Skip ? "bỏ qua" : "cửa đi";

        /// <summary>Loại (đoán theo tên block / layer) → cao → bậu (cửa sổ). null = Esc.</summary>
        private static XrefDoorMap? AskDoorKind(Editor ed, string block, string layer, XrefDoorMap? current)
        {
            string guess = current != null && current.Kind != XrefDoorKind.Skip ? current.Kind : XrefDoorKind.Guess(block, layer);
            var ask = new PromptKeywordOptions($"\nBlock {block} là") { AllowNone = true };
            ask.Keywords.AddKey("Door", "D", "Cửa đi");
            ask.Keywords.AddKey("Window", "S", "Cửa sổ");
            ask.Keywords.AddKey("Hole", "L", "Ô trống");
            ask.Keywords.AddKey("Skip", "B", "Bỏ qua");
            ask.Keywords.Default = guess == XrefDoorKind.Window ? "Window" : guess == XrefDoorKind.Hole ? "Hole" : "Door";
            PromptResult answer = ed.GetKeywords(ask);
            if (answer.Status != PromptStatus.OK && answer.Status != PromptStatus.None)
            {
                return null;
            }

            string key = answer.Status == PromptStatus.None ? ask.Keywords.Default : answer.StringResult;
            string kind = key == "Window" ? XrefDoorKind.Window : key == "Hole" ? XrefDoorKind.Hole : key == "Skip" ? XrefDoorKind.Skip : XrefDoorKind.Door;
            var map = new XrefDoorMap { Block = block, Kind = kind };
            if (kind == XrefDoorKind.Skip)
            {
                return map;
            }

            (double height, double sill) = current != null && current.Kind == kind ? (current.Height, current.Sill) : XrefDoorKind.Defaults(kind);
            if (!(AskLength(ed, "Cao ô cửa (mm)", height, false) is double h))
            {
                return null;
            }

            map.Height = h;
            map.Sill = sill;
            if (kind == XrefDoorKind.Window)
            {
                if (!(AskLength(ed, "Cao bậu (mm)", sill, true) is double s))
                {
                    return null;
                }

                map.Sill = s;
            }

            return map;
        }

        private static double? AskLength(Editor ed, string message, double value, bool allowZero)
        {
            var options = new PromptDoubleOptions("\n" + message)
            {
                AllowNone = true,
                AllowNegative = false,
                AllowZero = allowZero,
                DefaultValue = value,
                UseDefaultValue = true,
            };
            PromptDoubleResult result = ed.GetDouble(options);
            return result.Status == PromptStatus.OK ? result.Value : result.Status == PromptStatus.None ? value : (double?)null;
        }

        /// <summary>Một bản chèn cửa của đối tác: nét (toạ độ bản vẽ, block động đã bung theo trạng thái hiện), khung bao (báo đỏ khi không nằm trên tường).</summary>
        private sealed class PartnerDoor
        {
            public PartnerDoor(ObjectId id, string block, List<DoorSampleShape> shapes, (Vector2 Min, Vector2 Max)? box)
            {
                Id = id;
                Block = block;
                Shapes = shapes;
                Box = box;
            }

            public ObjectId Id { get; }

            public string Block { get; }

            public List<DoorSampleShape> Shapes { get; }

            public (Vector2 Min, Vector2 Max)? Box { get; }
        }

        /// <summary>Bản chèn ở Model (không phải của tool) có tên block (block động → tên gốc) thuộc <paramref name="blocks"/>.</summary>
        private static List<PartnerDoor> ReadPartnerDoors(Transaction tr, Database db, List<string> blocks, NormalizeScope scope)
        {
            var wanted = new HashSet<string>(blocks, StringComparer.OrdinalIgnoreCase);
            var result = new List<PartnerDoor>();
            var model = (BlockTableRecord)tr.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(db), OpenMode.ForRead);
            foreach (ObjectId id in model)
            {
                if (!scope.Contains(id) || !(tr.GetObject(id, OpenMode.ForRead) is BlockReference reference) || WallSelection.IsToolEntity(tr, reference))
                {
                    continue;
                }

                string name = Fingerprints.EffectiveName(tr, reference);
                if (!wanted.Contains(name))
                {
                    continue;
                }

                (Vector2, Vector2)? box = null;
                try
                {
                    Extents3d extents = reference.GeometricExtents;
                    box = (extents.MinPoint.ToVector2(), extents.MaxPoint.ToVector2());
                }
                catch (Autodesk.AutoCAD.Runtime.Exception)
                {
                    // block rỗng — không có khung bao
                }

                result.Add(new PartnerDoor(id, name, DoorSampleReader.Read(tr, new[] { id }), box));
            }

            return result;
        }

        /// <summary>Ô cửa trên tường (hình tạm): khe trên mặt phía mở + lùi một bề dày vào tường.</summary>
        private static Polyline Footprint(XrefDoorPlacement place)
        {
            DoorPlanFrame f = place.Frame;
            double depth = Math.Max(f.Thickness, 50);
            return Loop(new List<Vector2> { f.Origin, f.Map(new Vector2(f.Width, 0)), f.Map(new Vector2(f.Width, -depth)), f.Map(new Vector2(0, -depth)) });
        }

        private static List<Vector2> Corners((Vector2 Min, Vector2 Max) box) =>
            new List<Vector2> { box.Min, new Vector2(box.Max.X, box.Min.Y), box.Max, new Vector2(box.Min.X, box.Max.Y) };
    }
}
