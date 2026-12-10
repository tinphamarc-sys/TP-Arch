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
using TPArch.Core.Selection;
using TPArch.Core.Walls;
using TPArch.Module.Walls.Services;
using TPArch.Module.Walls.ViewModels;
using TPArch.UI.State;

namespace TPArch.Module.Walls.Commands
{
    /// <summary>
    /// <c>TPA_XREF_DOORS</c> — cửa tool từ cửa của mặt bằng đối tác, cửa là BLOCK lẫn cửa vẽ bằng NÉT RỜI (V7b, spec <c>docs/specs/project/normalize.md</c> mục 3; kế thừa chặng X3
    /// của <c>xref-normalize.md</c>; chạy ở bản vẽ bất kỳ đã có tường tool): bấm block / nét cửa mẫu để HÚT LAYER → quét chọn vùng → mỗi bản chèn block, mỗi cụm nét sát nhau
    /// (Core <see cref="XrefDoorClusters"/>) nằm trên tường tool (Core <see cref="XrefDoors"/>) là một cửa → tool TỰ CHIA NHÓM theo mẫu + bề rộng (Core <see cref="XrefDoorGroups"/>,
    /// thông số lấy từ sổ mẫu NOD <c>TPA_XREF_NORMALIZE</c>) → người dùng duyệt: bấm một cửa = chọn nhóm của nó (viền nét đứt cam quanh từng cửa + nhãn ảo "mã · rộng×cao"),
    /// mini panel Nhóm cửa đổi Loại / Cao / Bậu / Mã, bấm chỗ trống rồi quét = thêm / bớt cửa của nhóm → Enter: cửa nằm dọc trong thân tường → ô cửa khoét trên tường (bề rộng giữ
    /// số lẻ, bản lề / phía mở theo cung cánh); cửa KHÔNG nằm trong tường (khe giữa hai tường, đứng riêng, nằm ngang qua tường) → CỬA TỰ DO = block cửa tool đứng riêng (người dùng
    /// chốt 10/12, Core <see cref="FreeDoors"/>). Mỗi nhóm một kiểu cửa, mẫu mặt bằng = chính hình block / cụm nét → XÓA block / nét gốc đã thành cửa. TƯỜNG KHÔNG BAO GIỜ bị nối /
    /// gộp / xóa (người dùng nghiêm cấm 10/12 — ảnh "mất tường"). Nhóm Bỏ qua: giữ nguyên. Một lệnh = một bước UNDO.
    /// </summary>
    public sealed partial class WallCommands
    {
        private const string DoorLayersKey = "xref.doors.layers";

        /// <summary>Trần số nhãn ảo vẽ một lượt (hình tạm nhẹ — AGENTS mục 33).</summary>
        private const int DoorLabelLimit = 400;

        [CommandMethod(WallCommandNames.FromPartnerDoors)]
        public void FromPartnerDoors()
        {
            Run("dựng cửa từ cửa đối tác", (doc, ed, settings) =>
            {
                Database db = doc.Database;
                List<string> layers = NormalizeLayers.Parse(ToolState.GetString(DoorLayersKey));
                if (!AskDoorLayers(ed, db, layers))
                {
                    return;
                }

                ToolState.SetString(DoorLayersKey, NormalizeLayers.Format(layers));
                if (!(NormalizeScope.Ask(ed) is NormalizeScope scope)) // V7-2: chỉ đối tượng vừa quét chọn + đúng layer đã hút
                {
                    return;
                }

                var warnings = new List<string>();
                List<WallItem> walls = new List<WallItem>();
                List<PartnerDoor> doors = new List<PartnerDoor>();
                XrefNormalizeSettings normalize = new XrefNormalizeSettings();
                List<DoorType> known = new List<DoorType>();
                int oversized = 0;
                db.Run(tr =>
                {
                    normalize = ReadXrefNormalize(tr, db);
                    walls = WallSelection.All(tr, db, warnings);
                    doors = ReadPartnerDoors(tr, db, layers, scope, out oversized);
                    known = DoorTypeStore.Read(tr, db, settings, out _);
                });
                if (doors.Count == 0)
                {
                    ed.WriteMessage("\nTP-Arch: không thấy block / nét cửa nào trong vùng quét trên layer đã hút.");
                    return;
                }

                DoorPlan first = PlanDoors(walls, doors);
                if (first.Placed.Count == 0 && first.Free.Count == 0)
                {
                    ed.WriteMessage($"\nTP-Arch: không nhận được cửa nào ({first.Missed.Count} hình không đủ nét, {first.Duplicate} chỗ đã có cửa).");
                    return;
                }

                List<XrefDoorGroup> groups = XrefDoorGroups.Build(
                    first.Placed.Concat(first.Free).Select(p => new XrefDoorCandidate(p.Door.Index, p.Door.Sample, p.Door.Layer, p.Place.Width,
                        DoorSamples.FromPlanFrame(p.Door.Shapes, p.Place.Frame)?.Depth ?? 0)),
                    normalize.Doors, known);
                ed.WriteMessage($"\nTP-Arch: tìm được {first.Placed.Count + first.Free.Count} cửa ({first.Placed.Count} trên tường, {first.Free.Count} cửa tự do), {groups.Count} nhóm"
                    + (first.Missed.Count(d => !d.Loose) > 0 ? $", {first.Missed.Count(d => !d.Loose)} block không nhận được (đỏ — giữ)" : string.Empty)
                    + (first.Duplicate > 0 ? $", {first.Duplicate} chỗ đã có cửa (bỏ qua)" : string.Empty) + ".");
                if (!ReviewDoorGroups(ed, db, first, groups, known))
                {
                    return;
                }

                // Vẽ: chỉ cửa của nhóm không bỏ qua. Dò lại ô cửa cho đúng tập đó.
                List<PartnerDoor> accepted = doors.Where(d => XrefDoorGroups.Of(groups, d.Index) is XrefDoorGroup g && !g.Skip).ToList();
                DoorPlan plan = PlanDoors(walls, accepted);
                if (plan.Placed.Count == 0 && plan.Free.Count == 0)
                {
                    RememberSkipped(db, normalize, groups, doors);
                    ed.WriteMessage("\nTP-Arch: mọi nhóm đều bỏ qua — không vẽ cửa nào.");
                    return;
                }

                List<Wall> wallData = plan.WallData;
                int createdTypes = 0, loose = 0, seen = 0, free = 0;
                var codes = new SortedSet<string>(StringComparer.OrdinalIgnoreCase);
                WallRenderer renderer = Render(db, settings, r =>
                {
                    Transaction tr = db.TransactionManager.TopTransaction;
                    List<DoorType> types = DoorTypeStore.Read(tr, db, settings, out _);
                    foreach (XrefDoorGroup skipped in groups.Where(g => g.Skip))
                    {
                        foreach (int index in skipped.Members)
                        {
                            XrefDoorGroups.Remember(normalize.Doors, doors[index].Sample, skipped, 0);
                        }
                    }

                    foreach (int index in plan.Placed.Select(p => p.Place.Wall).Distinct())
                    {
                        WallItem item = walls[index];
                        item.Wall = wallData[index];
                        foreach ((PartnerDoor door, XrefDoorPlacement place) in plan.Placed.Where(p => p.Place.Wall == index))
                        {
                            XrefDoorGroup group = XrefDoorGroups.Of(groups, door.Index)!;
                            string? depth = null;
                            DoorSample? sample = group.Kind == XrefDoorKind.Hole ? null : DoorSamples.FromPlanFrame(door.Shapes, place.Frame, out depth);
                            DoorType type = XrefDoorGroups.Resolve(group, groups, types, sample, settings, depth, out bool created);
                            XrefDoorGroups.Remember(normalize.Doors, door.Sample, group, place.Width);
                            createdTypes += created ? 1 : 0;
                            codes.Add(type.Code);
                            WallOpening opening = WallOpening.CreateNew();
                            DoorTypeRules.ApplyTo(type, opening, place.Station);
                            opening.Width = place.Width;
                            opening.Hinge = place.Hinge;
                            opening.Swing = place.Swing;
                            item.Wall.Openings.Add(opening);
                            foreach (ObjectId id in door.Ids)
                            {
                                tr.GetObject(id, OpenMode.ForWrite, false, true).Erase(); // block / nét gốc đã thành cửa tool (xref-normalize câu 2); layer khóa vẫn xóa được
                            }
                        }

                        r.Update((Entity)tr.GetObject(item.Id, OpenMode.ForWrite, false, true), item.Wall);
                    }

                    // Cửa tự do (10/12): block cửa đứng riêng ở đúng chỗ hình gốc, cùng nhóm / kiểu như cửa trên tường; tường không đụng tới.
                    ObjectId model0 = SymbolUtilityServices.GetBlockModelSpaceId(db);
                    var freeFrames = new List<DoorPlanFrame>();
                    foreach ((PartnerDoor door, XrefDoorPlacement place) in plan.Free)
                    {
                        XrefDoorGroup group = XrefDoorGroups.Of(groups, door.Index)!;
                        string? depth = null;
                        DoorSample? sample = group.Kind == XrefDoorKind.Hole ? null : DoorSamples.FromPlanFrame(door.Shapes, place.Frame, out depth);
                        DoorType type = XrefDoorGroups.Resolve(group, groups, types, sample, settings, depth, out bool created);
                        XrefDoorGroups.Remember(normalize.Doors, door.Sample, group, place.Width);
                        createdTypes += created ? 1 : 0;
                        codes.Add(type.Code);
                        (Vector2 at, double angle, string hinge, string swing, double thickness) = FreeDoors.Place(place.Frame);
                        WallOpening opening = WallOpening.CreateNew();
                        DoorTypeRules.ApplyTo(type, opening, 0);
                        opening.Width = place.Width;
                        opening.Hinge = hinge;
                        opening.Swing = swing;
                        if (r.RenderFreeDoor(door.Ids.Count > 0 ? tr.GetObject(door.Ids[0], OpenMode.ForRead).OwnerId : model0, FreeDoor.CreateNew(opening, thickness), null, at, angle).IsNull)
                        {
                            continue; // thông số hỏng: giữ hình gốc (cảnh báo trong renderer)
                        }

                        foreach (ObjectId id in door.Ids)
                        {
                            tr.GetObject(id, OpenMode.ForWrite, false, true).Erase(); // block / nét gốc đã thành cửa tự do
                        }

                        freeFrames.Add(place.Frame);
                        free++;
                    }

                    // Nét rời còn lại trên layer cửa (khung / kính cửa sổ ngoài block), TRONG vùng quét, nằm trọn trong ô cửa vừa đặt → xóa (đã thành cửa tool).
                    var model = (BlockTableRecord)tr.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(db), OpenMode.ForRead);
                    var frames = new List<ObjectId>();
                    var faces = new List<ObjectId>();
                    foreach (ObjectId id in model)
                    {
                        if (id.IsErased || !scope.Contains(id) || !(tr.GetObject(id, OpenMode.ForRead) is Curve curve) || !(curve is Line || curve is Polyline)
                            || !NormalizeLayers.Contains(layers, curve.Layer) || WallSelection.IsToolEntity(tr, curve))
                        {
                            continue;
                        }

                        List<Vector2> points = curve is Line line
                            ? new List<Vector2> { line.StartPoint.ToVector2(), line.EndPoint.ToVector2() }
                            : Enumerable.Range(0, ((Polyline)curve).NumberOfVertices).Select(i => ((Polyline)curve).GetPoint2dAt(i).ToVector2()).ToList();
                        (PartnerDoor Door, XrefDoorPlacement Place)? hit = plan.Placed.Cast<(PartnerDoor, XrefDoorPlacement)?>()
                            .FirstOrDefault(p => XrefDoors.InsideOpening(wallData[p!.Value.Item2.Wall], p.Value.Item2, points));
                        if (!hit.HasValue && freeFrames.Any(f => FreeDoors.InsideFrame(f, points)))
                        {
                            frames.Add(id); // khung / kính rời trong thân cửa tự do (block gốc) → xóa, không để nét trùng block cửa
                            continue;
                        }

                        if (hit.HasValue)
                        {
                            // Nét nằm đúng mặt tường (mặt tường / bệ kẻ qua ô cửa — ảnh 02/12 "chuẩn cửa sổ xong thiếu nét") → giữ, thành nét thấy; còn lại = khung / kính → xóa.
                            (XrefDoors.OnFace(wallData[hit.Value.Place.Wall], points) ? faces : frames).Add(id);
                        }
                    }

                    foreach (ObjectId id in frames)
                    {
                        tr.GetObject(id, OpenMode.ForWrite, false, true).Erase();
                        loose++;
                    }

                    if (faces.Count > 0)
                    {
                        ObjectId seenLayer = SymbolTables.EnsureLayer(tr, db, settings.GetLayer(SeenLineKinds.LayerId(SeenLineKinds.Seen)));
                        foreach (ObjectId id in faces)
                        {
                            var curve = (Entity)tr.GetObject(id, OpenMode.ForWrite, false, true);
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
                UpdateSchedules(db, settings);

                int skippedDoors = groups.Where(g => g.Skip).Sum(g => g.Members.Count);
                int outside = plan.Missed.Count + first.Missed.Count;
                string text = $"đã đặt {plan.Placed.Count + free} cửa ({string.Join(", ", codes)})"
                    + (free > 0 ? $", trong đó {free} cửa tự do (không nằm trong tường — tường giữ nguyên)" : string.Empty)
                    + (createdTypes > 0 ? $", tạo {createdTypes} kiểu cửa mới" : string.Empty)
                    + (loose > 0 ? $", xóa {loose} nét khung cửa rời" : string.Empty)
                    + (seen > 0 ? $", giữ {seen} nét mặt tường qua ô cửa thành nét thấy" : string.Empty)
                    + (skippedDoors > 0 ? $"; bỏ qua {skippedDoors}" : string.Empty)
                    + (outside > 0 ? $"; {outside} block / cụm nét không nhận được — giữ" : string.Empty)
                    + (oversized > 0 ? $"; {oversized} cụm nét quá lớn, không phải cửa — giữ" : string.Empty);
                ed.WriteMessage("\nTP-Arch: " + text + ".");
                TPArch.UI.Feedback.Toasts.Success(char.ToUpper(text[0], CultureInfo.CurrentCulture) + text.Substring(1), "xref.doors");
                PrintWarnings(ed, renderer.Warnings.Concat(warnings).ToList());
            });
        }

        private static XrefNormalizeSettings ReadXrefNormalize(Transaction tr, Database db) =>
            EnvelopeStore.ReadNamed(tr, db, XrefNormalize.Key) is TPArch.Core.Persistence.DataEnvelope envelope
                ? XrefNormalize.Serializer.Unwrap(envelope)
                : new XrefNormalizeSettings();

        /// <summary>Mọi nhóm đều bỏ qua: vẫn nhớ các mẫu "không phải cửa" để lần sau khỏi hỏi lại.</summary>
        private static void RememberSkipped(Database db, XrefNormalizeSettings normalize, List<XrefDoorGroup> groups, List<PartnerDoor> doors)
        {
            foreach (XrefDoorGroup skipped in groups.Where(g => g.Skip))
            {
                foreach (int index in skipped.Members)
                {
                    XrefDoorGroups.Remember(normalize.Doors, doors[index].Sample, skipped, 0);
                }
            }

            db.Run(tr => EnvelopeStore.WriteNamed(tr, db, XrefNormalize.Key, XrefNormalize.Serializer.Wrap(normalize)));
        }

        /// <summary>
        /// Hút layer cửa (V7-2): bấm block cửa hoặc nét cửa rời mẫu, mỗi lần bấm thêm layer của nó; Enter xong (layer nhớ trên máy → lần sau Enter ngay); L = hút lại từ đầu.
        /// Bấm trúng tường tool (cửa sổ nằm trọn trong tường) → lấy block đối tác nhỏ nhất bao chỗ bấm. false = Esc.
        /// </summary>
        private static bool AskDoorLayers(Editor ed, Database db, List<string> layers)
        {
            while (true)
            {
                var options = new PromptEntityOptions($"\nBấm block / nét cửa mẫu để hút layer ({NormalizeLayers.Describe(layers)}), Enter xong") { AllowNone = true };
                options.Keywords.AddKey("Reset", "X", "Xóa layer"); // không dùng L: ở lời nhắc chọn đối tượng AutoCAD hiểu L là Last (thử 07/12)
                PromptEntityResult picked = ed.GetEntity(options);
                if (picked.Status == PromptStatus.Keyword)
                {
                    layers.Clear();
                    continue;
                }

                if (picked.Status == PromptStatus.None)
                {
                    if (layers.Count == 0)
                    {
                        ed.WriteMessage("\nTP-Arch: bấm ít nhất một block cửa hoặc nét cửa mẫu.");
                        continue;
                    }

                    return true;
                }

                if (picked.Status != PromptStatus.OK)
                {
                    return false;
                }

                Vector2 at = picked.PickedPoint.TransformBy(ed.CurrentUserCoordinateSystem).ToVector2();
                (string layer, bool xref) = db.Run(tr =>
                {
                    var entity = (Entity)tr.GetObject(picked.ObjectId, OpenMode.ForRead);
                    if (entity is BlockReference insert && tr.GetObject(insert.BlockTableRecord, OpenMode.ForRead) is BlockTableRecord record && record.IsFromExternalReference)
                    {
                        return (string.Empty, true);
                    }

                    return (WallSelection.IsToolEntity(tr, entity) ? PickedDoorBlock(tr, db, picked.ObjectId, at)?.Layer ?? string.Empty : entity.Layer, false);
                });
                if (xref)
                {
                    ed.WriteMessage("\nTP-Arch: đó là xref — bấm Mở xref (nhóm Chuẩn hóa) rồi làm bước Cửa trong tab xref.");
                    continue;
                }

                if (layer.Length == 0)
                {
                    ed.WriteMessage("\nTP-Arch: chỗ bấm không có cửa của đối tác — bấm vào nét cánh / khuôn cửa.");
                    continue;
                }

                ed.WriteMessage(NormalizeLayers.Add(layers, layer) ? $"\nTP-Arch: hút layer {layer}." : $"\nTP-Arch: layer {layer} đã hút rồi.");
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

        /// <summary>
        /// Duyệt nhóm cửa (V7-3b): hình tạm + mini panel Nhóm cửa. Bấm một cửa → nhóm của nó thành nhóm đang chọn; bấm chỗ trống rồi quét (trái → phải: nằm trọn; phải → trái:
        /// chạm) → cửa trong nhóm ra khỏi nhóm, cửa ngoài nhóm vào nhóm; B = bỏ qua / nhận lại nhóm; Enter / N / nút Nhận = xong (true). Esc = hủy lệnh (false).
        /// </summary>
        private static bool ReviewDoorGroups(Editor ed, Database db, DoorPlan plan, List<XrefDoorGroup> groups, List<DoorType> types)
        {
            Dictionary<int, (PartnerDoor Door, XrefDoorPlacement Place)> places = plan.Placed.Concat(plan.Free).ToDictionary(p => p.Door.Index, p => p);
            XrefDoorGroup current = groups.FirstOrDefault(g => !g.Skip) ?? groups[0];
            DoorGroupPanelHost? panel = null;
            using (var view = new TransientPreview())
            {
                void Redraw() => DrawDoorGroups(view, db, places, plan.Missed, groups, current);

                void Change(DoorGroupPatch patch)
                {
                    // Chạy từ mini panel trong lúc lệnh đứng ở lời nhắc: chỉ đổi dữ liệu nhóm + hình tạm, không ghi bản vẽ; lỗi không được thoát ra AutoCAD.
                    try
                    {
                        string? error = null;
                        if (patch.Kind != null)
                        {
                            XrefDoorGroups.SetKind(groups, current, patch.Kind, types);
                        }

                        if (patch.Height.HasValue)
                        {
                            XrefDoorGroups.SetSize(groups, current, patch.Height.Value, patch.Sill ?? current.Sill, types);
                        }

                        if (patch.Code != null)
                        {
                            current = XrefDoorGroups.SetCode(groups, current, patch.Code, types, out error);
                        }

                        Redraw();
                        panel?.Show(current, error);
                    }
                    catch (System.Exception ex)
                    {
                        WallsRuntime.Logger?.Error("Lỗi khi đổi nhóm cửa trên mini panel.", ex);
                    }
                }

                try
                {
                    panel = new DoorGroupPanelHost(Change, () => KeyHook.SendKeyword("Accept"));
                    Redraw();
                    panel.Show(current);
                    while (true)
                    {
                        var ask = new PromptPointOptions("\nBấm cửa để chọn nhóm, bấm chỗ trống rồi quét để thêm / bớt cửa của nhóm, Enter nhận") { AllowNone = true };
                        ask.Keywords.AddKey("Accept", "N", "Nhận");
                        ask.Keywords.AddKey("Skip", "B", "Bỏ qua nhóm");
                        PromptPointResult picked = ed.GetPoint(ask);
                        if (picked.Status == PromptStatus.None || (picked.Status == PromptStatus.Keyword && picked.StringResult == "Accept"))
                        {
                            return true;
                        }

                        if (picked.Status == PromptStatus.Keyword)
                        {
                            XrefDoorGroups.SetKind(groups, current, current.Skip ? current.Kind : XrefDoorKind.Skip, types);
                            ed.WriteMessage(current.Skip ? "\nTP-Arch: nhóm này bỏ qua — giữ nét gốc." : $"\nTP-Arch: nhận lại nhóm {current.Code}.");
                            Redraw();
                            panel.Show(current);
                            continue;
                        }

                        if (picked.Status != PromptStatus.OK)
                        {
                            return false;
                        }

                        Matrix3d ucs = ed.CurrentUserCoordinateSystem;
                        Vector2 at = picked.Value.TransformBy(ucs).ToVector2();
                        double slack = Math.Max(WallAxisGlow.Pixel() * 4, 1);
                        if (DoorAt(places, at, slack) is int hit && XrefDoorGroups.Of(groups, hit) is XrefDoorGroup chosen)
                        {
                            current = chosen;
                            Redraw();
                            panel.Show(current);
                            continue;
                        }

                        var corner = new PromptCornerOptions("\nGóc đối diện — cửa trong nhóm: bỏ ra, cửa ngoài nhóm: thêm vào", picked.Value);
                        PromptPointResult other = ed.GetCorner(corner);
                        if (other.Status != PromptStatus.OK)
                        {
                            continue; // Esc lúc quét = thôi quét, về lời nhắc chính
                        }

                        List<int> swept = DoorsInWindow(places, picked.Value, other.Value, ucs);
                        if (swept.Count == 0)
                        {
                            continue;
                        }

                        int before = current.Members.Count;
                        XrefDoorGroup? split = XrefDoorGroups.Toggle(groups, current, swept, types);
                        int joined = current.Members.Count - before + (split?.Members.Count ?? 0);
                        ed.WriteMessage("\nTP-Arch: nhóm " + current.Code + ": "
                            + (split != null ? $"bỏ ra {split.Members.Count} cửa (thành nhóm {split.Code})" : string.Empty)
                            + (split != null && joined > 0 ? ", " : string.Empty)
                            + (joined > 0 ? $"thêm {joined} cửa" : string.Empty)
                            + (split is null && joined <= 0 ? "không đổi" : string.Empty) + ".");
                        Redraw();
                        panel.Show(current);
                    }
                }
                finally
                {
                    panel?.Dispose();
                }
            }
        }

        /// <summary>
        /// Hình tạm của bước duyệt: nhóm đang chọn = viền nét đứt cam quanh TỪNG cửa + nhãn cam; nhóm khác = ô cửa nét mảnh xám + nhãn xám (nhóm bỏ qua ghi "Bỏ qua");
        /// block không nằm trên tường = khung đỏ. Nhẹ: nét đứt theo điểm ảnh có trần (<see cref="GlowRules.MaxDashes"/>), nhãn có trần.
        /// </summary>
        private static void DrawDoorGroups(TransientPreview view, Database db, Dictionary<int, (PartnerDoor Door, XrefDoorPlacement Place)> places, List<PartnerDoor> missed,
            List<XrefDoorGroup> groups, XrefDoorGroup current)
        {
            view.Clear();
            double pixel = WallAxisGlow.Pixel();
            double textHeight = pixel > 0 ? pixel * 13 : 150;
            int dashes = 0, labels = 0;
            const short muted = 8;

            // Nhóm đang chọn vẽ trước: trần nét đứt / nhãn không cắt mất nhóm người dùng đang nhìn.
            foreach (XrefDoorGroup group in new[] { current }.Concat(groups.Where(g => !ReferenceEquals(g, current))))
            {
                bool selected = ReferenceEquals(group, current);
                short color = selected ? TransientPreview.TentativeColor : muted;
                foreach (int index in group.Members)
                {
                    if (!places.TryGetValue(index, out (PartnerDoor Door, XrefDoorPlacement Place) item) || !item.Door.Box.HasValue)
                    {
                        continue;
                    }

                    (Vector2 min, Vector2 max) = item.Door.Box.Value;
                    double pad = Math.Max(pixel * 4, 20);
                    List<Vector2> frame = Corners((new Vector2(min.X - pad, min.Y - pad), new Vector2(max.X + pad, max.Y + pad)));
                    if (selected)
                    {
                        List<Segment2> parts = pixel > 0 ? GlowRules.Dash(frame, true, pixel) : new List<Segment2>();
                        if (parts.Count == 0 || dashes + parts.Count > GlowRules.MaxDashes)
                        {
                            view.Add(Loop(frame), color); // quá nhiều cửa: viền liền một nét thay nét đứt
                        }
                        else
                        {
                            dashes += parts.Count;
                            foreach (Segment2 dash in parts)
                            {
                                view.Add(new Line(dash.Start.ToPoint3d(), dash.End.ToPoint3d()), color);
                            }
                        }
                    }
                    else
                    {
                        view.Add(Footprint(item.Place), color);
                    }

                    if (++labels > DoorLabelLimit)
                    {
                        continue;
                    }

                    var text = new MText();
                    text.SetDatabaseDefaults(db); // kiểu chữ hiện hành; màu đặt khi thêm vào hình tạm
                    text.Contents = XrefDoorGroups.Label(group, item.Place.Width);
                    text.TextHeight = textHeight;
                    text.Attachment = AttachmentPoint.BottomCenter;
                    text.Location = new Point3d((min.X + max.X) / 2, max.Y + pad + (textHeight * 0.4), 0);
                    view.Add(text, color);
                }
            }

            foreach (PartnerDoor door in missed.Where(d => !d.Loose && d.Box.HasValue).Take(DoorLabelLimit))
            {
                view.Add(Loop(Corners(door.Box!.Value)), 1);
            }
        }

        /// <summary>Cửa có khung bao (nới <paramref name="slack"/>) chứa điểm bấm — nhiều cửa chồng khung thì lấy cửa nhỏ nhất; không có → null.</summary>
        private static int? DoorAt(Dictionary<int, (PartnerDoor Door, XrefDoorPlacement Place)> places, Vector2 at, double slack)
        {
            int? best = null;
            double bestArea = double.MaxValue;
            foreach (KeyValuePair<int, (PartnerDoor Door, XrefDoorPlacement Place)> item in places)
            {
                if (!(item.Value.Door.Box is (Vector2 min, Vector2 max)))
                {
                    continue;
                }

                double area = (max.X - min.X) * (max.Y - min.Y);
                if (at.X >= min.X - slack && at.X <= max.X + slack && at.Y >= min.Y - slack && at.Y <= max.Y + slack && area < bestArea)
                {
                    best = item.Key;
                    bestArea = area;
                }
            }

            return best;
        }

        /// <summary>Cửa trong khung quét (hai góc theo UCS): kéo trái → phải = khung bao cửa nằm TRỌN trong khung; phải → trái = CHẠM khung (như chọn của AutoCAD).</summary>
        private static List<int> DoorsInWindow(Dictionary<int, (PartnerDoor Door, XrefDoorPlacement Place)> places, Point3d first, Point3d second, Matrix3d ucs)
        {
            bool crossing = second.X < first.X;
            Vector2[] corners =
            {
                first.TransformBy(ucs).ToVector2(), new Point3d(second.X, first.Y, 0).TransformBy(ucs).ToVector2(),
                second.TransformBy(ucs).ToVector2(), new Point3d(first.X, second.Y, 0).TransformBy(ucs).ToVector2(),
            };
            double minX = corners.Min(c => c.X), maxX = corners.Max(c => c.X), minY = corners.Min(c => c.Y), maxY = corners.Max(c => c.Y);
            var result = new List<int>();
            foreach (KeyValuePair<int, (PartnerDoor Door, XrefDoorPlacement Place)> item in places)
            {
                if (!(item.Value.Door.Box is (Vector2 min, Vector2 max)))
                {
                    continue;
                }

                bool inside = min.X >= minX && max.X <= maxX && min.Y >= minY && max.Y <= maxY;
                bool touches = min.X <= maxX && max.X >= minX && min.Y <= maxY && max.Y >= minY;
                if (crossing ? touches : inside)
                {
                    result.Add(item.Key);
                }
            }

            return result;
        }

        /// <summary>Kết quả dò ô cửa cho một tập cửa: bộ tường (không đổi), cửa đặt trên tường, cửa tự do (Place.Wall = −1), hình không nhận được, số chỗ đã có cửa.</summary>
        private sealed class DoorPlan
        {
            public List<Wall> WallData { get; set; } = new List<Wall>();

            public List<(PartnerDoor Door, XrefDoorPlacement Place)> Placed { get; set; } = new List<(PartnerDoor, XrefDoorPlacement)>();

            /// <summary>Cửa tự do (10/12): khung đặt theo khe tường / theo hình; tường không đổi.</summary>
            public List<(PartnerDoor Door, XrefDoorPlacement Place)> Free { get; } = new List<(PartnerDoor, XrefDoorPlacement)>();

            public List<PartnerDoor> Missed { get; } = new List<PartnerDoor>();

            public int Duplicate { get; set; }
        }

        /// <summary>
        /// Dò ô cửa cả lượt (chưa ghi gì, KHÔNG đổi tường — người dùng 10/12): cửa nằm DỌC trong thân tường → ô trên tường (trùng cửa đã có / trùng ô vừa dò trên cùng tường → bỏ, chạy
        /// lại lệnh không đặt chồng; hai mép ô về lưới 1 mm của tường); cửa ở khe / đứng riêng / nằm ngang qua tường / vượt nách tường → cửa tự do; không đủ nét → không nhận.
        /// </summary>
        private static DoorPlan PlanDoors(List<WallItem> walls, List<PartnerDoor> doors)
        {
            var plan = new DoorPlan { WallData = walls.Select(w => w.Wall).ToList() };
            List<Wall> wallData = plan.WallData;
            void Free(PartnerDoor door)
            {
                if (XrefDoors.FreeFrame(wallData, door.Shapes) is DoorPlanFrame frame && frame.Width >= XrefDoors.MinWidth)
                {
                    var (_, _, hinge, swing, _) = FreeDoors.Place(frame);
                    plan.Free.Add((door, new XrefDoorPlacement(-1, 0, frame.Width, hinge, swing, frame)));
                }
                else
                {
                    plan.Missed.Add(door);
                }
            }

            var taken = new Dictionary<int, List<(double Start, double End)>>();
            var placed = new List<(PartnerDoor Door, XrefDoorPlacement Place)>();
            foreach (PartnerDoor door in doors)
            {
                if (!(XrefDoors.Locate(wallData, door.Shapes) is XrefDoorPlacement place) || !XrefDoors.AlongWall(place, door.Shapes))
                {
                    Free(door);
                    continue;
                }

                List<(double Start, double End)> used = taken.TryGetValue(place.Wall, out List<(double, double)>? list) ? list : taken[place.Wall] = new List<(double, double)>();
                if (XrefDoors.Overlaps(wallData[place.Wall], place.Start, place.End) || used.Any(u => u.Start < place.End - 1 && u.End > place.Start + 1))
                {
                    plan.Duplicate++;
                    continue;
                }

                used.Add((place.Start, place.End));
                placed.Add((door, place));
            }

            // Hai mép ô cửa về lưới 1 mm của tường đã chuẩn hóa (người dùng 02/12: dim tạm cửa 382,2 → 382).
            (double gridX, double gridY) = XrefDoors.GridOrigin(wallData);
            placed = placed.Select(p => (p.Door, XrefDoors.RoundToGrid(wallData[p.Place.Wall], p.Place, gridX, gridY))).ToList();
            // Ô cửa vượt nách tường (tường gãy khúc, sát góc) → cửa tự do (không để một ô hỏng chặn cả lệnh, không sửa tường).
            foreach (var (door, _) in placed.Where(p => !XrefDoors.FitsSegment(wallData[p.Place.Wall], p.Place)))
            {
                Free(door);
            }

            plan.Placed = placed.Where(p => XrefDoors.FitsSegment(wallData[p.Place.Wall], p.Place)).ToList();
            return plan;
        }

        /// <summary>
        /// Một ứng viên cửa của đối tác: MỘT bản chèn block, hoặc MỘT cụm nét rời sát nhau. Nét đã ở toạ độ bản vẽ (block động bung theo trạng thái đang hiện); mẫu = tên block
        /// gốc / <see cref="XrefDoorClusters.SampleKey"/>.
        /// </summary>
        private sealed class PartnerDoor
        {
            public PartnerDoor(int index, IReadOnlyList<ObjectId> ids, string sample, string layer, List<DoorSampleShape> shapes, bool loose)
            {
                Index = index;
                Ids = ids;
                Sample = sample;
                Layer = layer;
                Shapes = shapes;
                Loose = loose;
                Box = shapes.Any(s => !s.IsHatch) ? DoorSamples.Bounds(shapes.Where(s => !s.IsHatch)) : ((Vector2, Vector2)?)null;
            }

            /// <summary>Chỉ số trong danh sách ứng viên của lượt này (khóa nhóm).</summary>
            public int Index { get; }

            /// <summary>Đối tượng gốc — xóa khi đã thành cửa tool.</summary>
            public IReadOnlyList<ObjectId> Ids { get; }

            public string Sample { get; }

            public string Layer { get; }

            public List<DoorSampleShape> Shapes { get; }

            /// <summary>Cụm nét rời (không phải block).</summary>
            public bool Loose { get; }

            /// <summary>Khung bao hình cửa (viền, nhãn ảo, bấm chọn).</summary>
            public (Vector2 Min, Vector2 Max)? Box { get; }
        }

        /// <summary>
        /// Ứng viên cửa ở Model trong vùng quét, trên layer đã hút, không phải của tool: mỗi bản chèn block (không phải xref) = một ứng viên; nét rời (line, polyline, arc,
        /// circle…) gom cụm sát nhau (Core <see cref="XrefDoorClusters.Group"/>) = mỗi cụm một ứng viên; cụm quá cỡ cửa → đếm vào <paramref name="oversized"/>, bỏ.
        /// </summary>
        private static List<PartnerDoor> ReadPartnerDoors(Transaction tr, Database db, List<string> layers, NormalizeScope scope, out int oversized)
        {
            oversized = 0;
            var result = new List<PartnerDoor>();
            var looseIds = new List<ObjectId>();
            var looseLayers = new List<string>();
            var looseShapes = new List<IReadOnlyList<DoorSampleShape>>();
            var model = (BlockTableRecord)tr.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(db), OpenMode.ForRead);
            foreach (ObjectId id in model)
            {
                if (!scope.Contains(id) || !(tr.GetObject(id, OpenMode.ForRead) is Entity entity) || !NormalizeLayers.Contains(layers, entity.Layer)
                    || WallSelection.IsToolEntity(tr, entity) || IsToolDoor(tr, entity))
                {
                    continue;
                }

                if (entity is BlockReference reference)
                {
                    if (tr.GetObject(reference.BlockTableRecord, OpenMode.ForRead) is BlockTableRecord record && (record.IsFromExternalReference || record.IsLayout))
                    {
                        continue;
                    }

                    List<DoorSampleShape> shapes = DoorSampleReader.Read(tr, new[] { id });
                    if (shapes.Any(s => !s.IsHatch))
                    {
                        result.Add(new PartnerDoor(result.Count, new[] { id }, Fingerprints.EffectiveName(tr, reference), reference.Layer, shapes, false));
                    }
                }
                else if (entity is Curve)
                {
                    List<DoorSampleShape> shapes = DoorSampleReader.Read(tr, new[] { id });
                    if (shapes.Count > 0)
                    {
                        looseIds.Add(id);
                        looseLayers.Add(entity.Layer);
                        looseShapes.Add(shapes);
                    }
                }
            }

            foreach (List<int> cluster in XrefDoorClusters.Group(looseShapes))
            {
                List<DoorSampleShape> shapes = cluster.SelectMany(i => looseShapes[i]).ToList();
                if (!XrefDoorClusters.DoorSized(shapes))
                {
                    oversized++;
                    continue;
                }

                string layer = looseLayers[cluster[0]];
                result.Add(new PartnerDoor(result.Count, cluster.Select(i => looseIds[i]).ToList(), XrefDoorClusters.SampleKey(layer, shapes), layer, shapes, true));
            }

            return result;
        }

        /// <summary>Block cửa của tool (cửa trên tường hoặc cửa tự do) — không bao giờ là ứng viên cửa đối tác (chạy lại lệnh không chuẩn hóa chồng).</summary>
        private static bool IsToolDoor(Transaction tr, Entity entity)
        {
            if (!(entity is BlockReference) || entity.ExtensionDictionary.IsNull)
            {
                return false;
            }

            TPArch.Core.Persistence.DataEnvelope? envelope = EnvelopeStore.Read(tr, entity);
            return OpeningRefStorage.IsOpeningRef(envelope) || FreeDoorStorage.IsFreeDoor(envelope);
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
