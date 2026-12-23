using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.Runtime;
using TPArch.Cad.AutoCAD;
using TPArch.Cad.AutoCAD.Placement;
using TPArch.Cad.AutoCAD.Shortcuts;
using TPArch.Core.Geometry;
using TPArch.Core.Interior;
using TPArch.Core.Settings;
using TPArch.Core.Shortcuts;
using TPArch.Core.Walls;
using TPArch.Module.Interior.Services;
using TPArch.Module.Interior.ViewModels;
using TPArch.UI.QuickPanel;

[assembly: CommandClass(typeof(TPArch.Module.Interior.Commands.FurnitureCommands))]

namespace TPArch.Module.Interior.Commands
{
    /// <summary>
    /// Đồ nội thất (R4b, spec docs/specs/interior/furniture-free-place.md): đặt đồ tự do / áp tường, sửa nhanh, bảng thống kê đồ. Mỗi lệnh một bước UNDO; bảng
    /// thống kê phòng / đồ vẽ lại cuối lệnh.
    /// </summary>
    public sealed class FurnitureCommands
    {
        [CommandMethod(InteriorCommandNames.FurniturePlace)]
        public void PlaceFurniture()
        {
            RoomCommands.RunShared("đặt đồ nội thất", (doc, ed, settings) =>
            {
                InteriorRuntime.Host?.GetService<TPArch.Core.Abstractions.IGroupBlockEditor>()?.OpenWorkingLevel(); // tầng đang vẽ đã đóng block → tự mở để sửa (ADR-0022 B3)
                Database db = doc.Database;
                string levelId = InteriorRuntime.CurrentLevel().Id;
                FurnitureDisk.Refresh(); // file vừa chép vào thư mục thư viện có ngay
                FurnitureLibrary.ForgetPictures();
                List<FurnitureChoice> choices = FurnitureLibrary.Choices(db);
                FurnitureChoice current = Remembered(choices);
                var warnings = new List<string>();
                List<string> libraryRooms = FurnitureLibraryRules.Rooms(choices);
                (FurnitureScene scene, double textHeight, List<(Room Room, string Library)> rooms) = db.Run(tr =>
                    (FurnitureSurroundings.Read(tr, db, levelId).Scene(), FurnitureDimsHost.TextHeight(tr, db, levelId), LibraryRooms(tr, db, libraryRooms)));
                Vector3d x = ed.CurrentUserCoordinateSystem.CoordinateSystem3d.Xaxis;
                using (var jig = new FurniturePlaceJig(scene, textHeight, Math.Atan2(x.Y, x.X)))
                {
                    bool Load(FurnitureChoice choice, bool sameItem)
                    {
                        if (!(Resolve(db, choice, warnings, out ObjectId block) is Furniture item)
                            || !(db.Run(tr => FurnitureSurroundings.Box(tr, item, block)) is FurnitureBox box))
                        {
                            return false;
                        }

                        current = choice;
                        if (!choice.IsBuiltin)
                        {
                            (choice.Width, choice.Depth) = (item.Width, item.Depth); // cỡ thật của block hiện trên panel
                        }

                        jig.SetItem(item, block, box, sameItem, choice.HasModel ? choice.Model : null);
                        InteriorRuntime.CurrentFurniture = current; // nhớ ngay (AGENTS mục 22)
                        return true;
                    }

                    if (!Load(current, false) && !Load(choices[0].Clone(), false)) // file thư viện đã xóa → món dựng sẵn đầu tiên
                    {
                        PrintWarnings(ed, warnings);
                        return;
                    }

                    FurnitureQuickPanelHost? panel = InteriorRuntime.FurniturePanel;
                    FurnitureQueue? queue = null; // đang đặt lần lượt
                    FurnitureView? scan = null;   // từ khóa Lấy mẫu kế tiếp quét lại một mặt thay vì lấy mẫu mới

                    // Số của mẫu, bản riêng: đổi số lúc đặt không đụng thư viện.
                    bool LoadId(string? id)
                    {
                        if (choices.FirstOrDefault(c => c.Id == id) is FurnitureChoice chosen && Load(chosen.Clone(), false))
                        {
                            return true;
                        }

                        PrintWarnings(ed, warnings);
                        warnings.Clear();
                        return false;
                    }

                    // Món tới lượt lên con trỏ; món không nạp được thì bỏ qua; hết danh sách → rê tiếp món cuối.
                    void LoadQueued()
                    {
                        while (queue?.Current != null && !LoadId(queue.Current))
                        {
                            queue.Next();
                        }

                        if (queue != null && queue.Current is null)
                        {
                            queue = null;
                            TPArch.UI.Feedback.Toasts.Success("Đã đặt hết danh sách", "furniture-queue");
                        }

                        panel?.ShowQueue(queue);
                        panel?.RefreshPlace(choices, current);
                    }

                    void Skip()
                    {
                        if (queue != null)
                        {
                            queue.Next();
                            LoadQueued();
                        }
                    }

                    // Thư viện vừa đổi (thêm, xếp lại, hoàn tác): danh sách mới, món trên con trỏ giữ nguyên nếu còn.
                    void ReloadLibrary()
                    {
                        choices = FurnitureLibrary.Choices(db);
                        if (choices.FirstOrDefault(c => c.Id == current.Id) is FurnitureChoice fresh)
                        {
                            (current.Topic, current.Rooms) = (fresh.Topic, fresh.Rooms);
                        }
                        else
                        {
                            LoadId(choices[0].Id);
                        }

                        panel?.RefreshPlace(choices, current);
                    }

                    void Apply(FurnitureQuickPatch patch)
                    {
                        if (patch.Refresh)
                        {
                            ReloadLibrary();
                            return;
                        }

                        if (patch.Sample || patch.ScanFace.HasValue)
                        {
                            scan = patch.ScanFace;
                            OneTouchKeys.SendKeyword(FurniturePlaceJig.KeySample); // rời lượt rê rồi mới hỏi chọn hình
                            return;
                        }

                        if (patch.Queue != null)
                        {
                            queue = new FurnitureQueue(patch.Queue);
                            LoadQueued();
                            return;
                        }

                        if (patch.QueueStep.HasValue && queue != null)
                        {
                            queue.JumpTo(patch.QueueStep.Value);
                            LoadQueued();
                            return;
                        }

                        if (patch.QueueStop)
                        {
                            queue = null;
                            panel?.ShowQueue(null);
                            return;
                        }

                        if (patch.ChoiceId != null)
                        {
                            LoadId(patch.ChoiceId);
                        }

                        if (patch.HasValues || patch.Model != null)
                        {
                            Load(FurnitureQuickViewModel.Applied(current, patch), true);
                        }

                        if (patch.Rotate90)
                        {
                            jig.Rotate();
                        }

                        if (patch.Flip)
                        {
                            jig.Flip();
                        }

                        if (patch.Options)
                        {
                            jig.ReloadOptions();
                        }

                        panel?.RefreshPlace(choices, current);
                    }

                    int placed = 0;
                    void PlaceAt(FurnitureSpot spot)
                    {
                        Furniture item = jig.Item.Copy();
                        db.Run(tr => FurnitureStore.Create(
                            tr, db, settings, item, jig.BlockId, spot.Pose.Position.ToPoint3d(), spot.Pose.Rotation, ObjectId.Null, spot.Pose.Mirrored));
                        jig.AddPlaced(spot.Pose);
                        InteriorRuntime.TouchFurniture(current.Id);
                        placed++;
                        if (queue != null)
                        {
                            queue.Next();
                            LoadQueued();
                        }
                    }

                    // Lấy mẫu từ bản vẽ: lưu ngay vào phòng + loại đang mở, món mới lên con trỏ (hoàn tác được ở panel).
                    void TakeSample()
                    {
                        if (!(FurnitureSampler.Pick(ed, "Bấm một hình / kéo khung 1–3 hình") is List<IReadOnlyList<DoorSampleShape>> parts))
                        {
                            return;
                        }

                        FurnitureModel? model = FurnitureModelRules.Create(FurnitureModelRules.Recognize(FurnitureModelRules.Cluster(parts)));
                        if (model is null)
                        {
                            TPArch.UI.Feedback.Toasts.Warning("Hình không đủ rộng và sâu — kéo khung quanh cả món", "furniture-sample");
                            return;
                        }

                        string room = InteriorRuntime.FurnitureRoom, topic = InteriorRuntime.FurnitureTopic(room);
                        FurnitureChoice? sibling = topic.Length == 0 ? null : FurnitureLibraryRules.In(choices, room, topic).FirstOrDefault(); // số chưa đo được: theo món cùng loại
                        model.Topic = topic.Length > 0 ? topic : FurnitureModelRules.NewTopic;
                        model.Code = FurnitureModelRules.NextCode(choices, model.Topic);
                        model.Name = (topic.Length > 0 ? topic : "Đồ") + " " + model.Code;
                        model.Height = model.Height > 0 ? model.Height : sibling?.Height ?? 0;
                        (model.Elevation, model.Clear, model.Middle) = (sibling?.Elevation ?? 0, sibling?.Clear ?? 0, sibling?.Middle ?? 0);
                        model.Fixed = FurnitureModelRules.GuessFixed(model.Topic, model.Name);
                        string file = FurnitureLibraryRules.NewFile(room, model.Topic, model.Name, FurnitureDisk.Files);
                        if (!FurnitureDisk.Change("Đã thêm " + model.Code + " vào thư viện", null, file, model))
                        {
                            return;
                        }

                        queue = null; // đang đặt lần lượt mà lấy mẫu → đặt món mới trước
                        panel?.ShowQueue(null);
                        choices = FurnitureLibrary.Choices(db);
                        LoadId(FurnitureSource.File + ":" + file);
                        panel?.RefreshPlace(choices, current);
                    }

                    void ScanFace(FurnitureView view)
                    {
                        string face = view == FurnitureView.Plan ? "mặt bằng" : view == FurnitureView.Front ? "mặt đứng" : "mặt bên";
                        if (current.HasModel && FurnitureSampler.Pick(ed, "Bấm / kéo khung hình " + face) is List<IReadOnlyList<DoorSampleShape>> parts)
                        {
                            Apply(new FurnitureQuickPatch { Model = FurnitureModelRules.WithFace(current.Model!, view, parts.SelectMany(p => p)) });
                        }
                    }

                    void Flip()
                    {
                        jig.Flip();
                        panel?.ShowMirrored(InteriorRuntime.FurnitureMirrored);
                    }

                    jig.CursorMoved = point => panel?.CursorRoom(rooms.FirstOrDefault(r => RoomRules.Covers(r.Room, point)).Library);

                    using (var keys = new OneTouchKeys())
                    using (panel?.ShowPlace(choices, current, Apply))
                    {
                        keys.Bind(ToolActions.Rotate, jig.Rotate)
                            .Bind(ToolActions.Flip, Flip)
                            .Bind(ToolActions.Library, () => panel?.ToggleLibrary())
                            .Bind(ToolActions.Skip, Skip)
                            .Bind(ToolActions.Sample, () =>
                            {
                                scan = null;
                                OneTouchKeys.SendKeyword(FurniturePlaceJig.KeySample);
                            })
                            .Bind(ToolActions.Distance, () => OneTouchKeys.SendKeyword(FurniturePlaceJig.KeyDistance));
                        for (int i = 0; i < ToolActions.Codes.Count; i++)
                        {
                            int index = i;
                            keys.Bind(ToolActions.Codes[i], () =>
                            {
                                if (panel?.QuickId(index) is string id)
                                {
                                    Apply(new FurnitureQuickPatch { ChoiceId = id });
                                }
                            });
                        }

                        while (true)
                        {
                            jig.Invalidate();
                            PromptResult result = ed.Drag(jig);
                            if (result.Status == PromptStatus.Keyword)
                            {
                                switch (result.StringResult)
                                {
                                    case FurniturePlaceJig.KeyRotate:
                                        jig.Rotate();
                                        break;
                                    case FurniturePlaceJig.KeyFlip:
                                        Flip();
                                        break;
                                    case FurniturePlaceJig.KeySample:
                                        keys.Paused = true; // đang chọn hình: chữ / số để cho AutoCAD
                                        try
                                        {
                                            if (scan is FurnitureView view)
                                            {
                                                scan = null;
                                                ScanFace(view);
                                            }
                                            else
                                            {
                                                TakeSample();
                                            }
                                        }
                                        finally
                                        {
                                            keys.Paused = false;
                                        }

                                        break;
                                    case FurniturePlaceJig.KeyDistance:
                                        FurnitureSpot? typed = TypeOnDim(ed, jig, keys, width =>
                                        {
                                            bool sideways = jig.Spot?.Sideways == true; // món xoay ngang: bề dọc tường là chiều sâu của món
                                            Apply(sideways ? new FurnitureQuickPatch { Depth = width } : new FurnitureQuickPatch { Width = width });
                                        });
                                        if (typed != null)
                                        {
                                            PlaceAt(typed);
                                        }

                                        break;
                                }

                                continue;
                            }

                            if (result.Status != PromptStatus.OK)
                            {
                                break;
                            }

                            if (jig.Spot != null)
                            {
                                PlaceAt(jig.Spot);
                            }
                        }
                    }

                    PrintWarnings(ed, warnings);
                    if (placed > 0)
                    {
                        ed.WriteMessage($"\nTP-Arch: đã đặt {placed} đồ.");
                    }
                }
            });
        }

        /// <summary>
        /// Tab / K: ô gõ số đè lên dim tạm, vòng trái → rộng → phải (như Đặt cửa). Gõ khoảng cách → trả về đúng chỗ để đặt ngay; gõ rộng → <paramref name="resize"/> rồi rê tiếp (null).
        /// </summary>
        private static FurnitureSpot? TypeOnDim(Editor ed, FurniturePlaceJig jig, OneTouchKeys keys, Action<double> resize)
        {
            List<FurnitureCell> cells = jig.Cells();
            if (jig.Spot is null || cells.Count == 0)
            {
                ed.WriteMessage(jig.Spot is null ? "\nTP-Arch: rê con trỏ vào bản vẽ trước." : "\nTP-Arch: chỗ này không có số để gõ (block giữ cỡ gốc).");
                return null;
            }

            FurnitureSpot reference = jig.Spot;
            double? typed = null;
            int at = 0;
            for (int turn = 0; turn < 12; turn++)
            {
                double value = jig.Value(cells[at]);
                using (TransientPreview frozen = jig.Freeze(cells[at])) // jig đã dừng: giữ hình + dim đứng yên trong lúc gõ
                {
                    ed.UpdateScreen();
                    if (!(jig.DimLabel(cells[at]) is Point3d label) || !(ScreenPoints.Of(ed, label, jig.Cursor) is System.Windows.Point screen))
                    {
                        typed = AskDistance(ed, keys, cells[at] == FurnitureCell.Width ? "Rộng" : "Khoảng cách", value);
                        break;
                    }

                    (double? number, bool next) = DimInputBox.Ask(screen.X, screen.Y, value.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture));
                    if (!next)
                    {
                        typed = number;
                        break;
                    }
                }

                at = (at + 1) % cells.Count;
            }

            if (!typed.HasValue)
            {
                return null;
            }

            if (cells[at] == FurnitureCell.Width)
            {
                if (typed.Value < FurnitureQuickPatch.MinSize)
                {
                    ed.WriteMessage($"\nTP-Arch: rộng tối thiểu {FurnitureQuickPatch.MinSize:0} mm.");
                    return null;
                }

                resize(typed.Value);
                return null;
            }

            double room = reference.Span.Upper - reference.Span.Lower, width = reference.Span.End - reference.Span.Start;
            FurnitureSpot? spot = FurniturePlacement.AtClearance(
                reference, jig.Box, jig.Options, cells[at] == FurnitureCell.Lower ? typed.Value : room - width - typed.Value);
            if (spot is null)
            {
                ed.WriteMessage($"\nTP-Arch: không vừa — khoảng trống chỉ còn {room:0} mm.");
            }

            return spot;
        }

        /// <summary>Không tính được chỗ trên màn hình → hỏi ở dòng lệnh; thả phím một chạm để gõ được chữ số.</summary>
        private static double? AskDistance(Editor ed, OneTouchKeys keys, string what, double current)
        {
            keys.Paused = true;
            try
            {
                PromptDoubleResult result = ed.GetDistance(new PromptDistanceOptions($"\n{what} <{current:0.#}>: ")
                {
                    AllowNegative = false,
                    AllowNone = true,
                    DefaultValue = current,
                    UseDefaultValue = true,
                });
                return result.Status == PromptStatus.OK ? result.Value : (double?)null;
            }
            finally
            {
                keys.Paused = false;
            }
        }

        [CommandMethod(InteriorCommandNames.FurnitureQuickEdit, CommandFlags.UsePickSet | CommandFlags.Redraw)]
        public void QuickEdit()
        {
            RoomCommands.RunShared("sửa đồ nội thất", (doc, ed, settings) =>
            {
                FurnitureQuickPatch? patch = InteriorRuntime.PendingFurniturePatch;
                InteriorRuntime.PendingFurniturePatch = null;
                FurnitureQuickPanelHost? panel = InteriorRuntime.FurniturePanel;
                if (patch is null || panel is null || !panel.IsEditing || !ReferenceEquals(panel.Owner, doc))
                {
                    return;
                }

                Database db = doc.Database;
                var warnings = new List<string>();

                // Đổi sang đồ khác: nạp block trước (nạp file .dwg không chạy trong transaction).
                Furniture? replacement = null;
                FurnitureModel? replacementModel = null;
                ObjectId replacementBlock = ObjectId.Null;
                if (patch.ChoiceId != null)
                {
                    FurnitureChoice? choice = FurnitureLibrary.Choices(db).FirstOrDefault(c => c.Id == patch.ChoiceId);
                    if (choice != null)
                    {
                        replacement = Resolve(db, choice, warnings, out replacementBlock);
                        replacementModel = choice.HasModel ? choice.Model : null;
                    }
                }

                int count = 0;
                (long Handle, string Key, string Label)? edited = null; // món vừa sửa, khóa TRƯỚC khi đổi
                FurnitureSurroundings? around = null; // đọc một lần, chỉ khi cần
                db.Run(tr =>
                {
                    foreach (long handle in patch.Targets ?? panel.EditingHandles)
                    {
                        if (!db.TryGetObjectId(new Handle(handle), out ObjectId id) || id.IsErased)
                        {
                            continue;
                        }

                        var reference = (BlockReference)tr.GetObject(id, OpenMode.ForWrite, false, true);
                        if (!(FurnitureStore.TryRead(tr, reference) is Furniture item))
                        {
                            continue;
                        }

                        count++;
                        edited = (handle, SameKey(item), item.Code.Length > 0 ? item.Code : item.Name);
                        if (patch.Delete)
                        {
                            reference.Erase();
                            continue;
                        }

                        if (patch.Moves)
                        {
                            reference.TransformBy(Matrix3d.Displacement(new Vector3d(patch.MoveX, patch.MoveY, 0)));
                        }

                        FurnitureBox? before = FurnitureSurroundings.Box(tr, item, reference.BlockTableRecord);
                        if ((patch.Rotate90 || patch.Flip) && before is FurnitureBox box)
                        {
                            // Quanh tâm món: xoay 90°, hoặc lật gương trái ↔ phải như MIRROR (chỗ chiếm giữ nguyên).
                            PlacedFurniture shape = FurnitureSurroundings.Placed(reference, box);
                            Point3d center = shape.Center.ToPoint3d();
                            reference.TransformBy(patch.Rotate90
                                ? Matrix3d.Rotation(Math.PI / 2, Vector3d.ZAxis, center)
                                : Matrix3d.Mirroring(new Plane(center, new Vector3d(shape.Axis.X, shape.Axis.Y, 0))));
                        }

                        bool replaced = replacement != null && !replacementBlock.IsNull;
                        FurnitureModel? model = replaced ? replacementModel : patch.HasSize && item.Source == FurnitureSource.File ? FurnitureLibrary.ModelOf(tr, reference.BlockTableRecord) : null;
                        bool resizes = patch.HasSize && ((replaced ? replacement! : item).Source == FurnitureSource.Builtin || model?.Fixed == false);
                        if (replaced || resizes)
                        {
                            // Cạnh đang chạm tường / đồ thì giữ chạm, món nở ra phía kia (spec "Đổi cỡ").
                            around ??= FurnitureSurroundings.Read(tr, db, InteriorRuntime.CurrentLevel().Id);
                            List<bool> touching = before is FurnitureBox old
                                ? Touching(around.Scene(handle), FurnitureSurroundings.Placed(reference, old).Corners)
                                : new List<bool>();
                            if (replaced)
                            {
                                string itemId = item.Id;
                                item = replacement!.Copy();
                                item.Id = itemId;
                                reference.BlockTableRecord = replacementBlock;
                            }

                            if (resizes)
                            {
                                item.Width = patch.Width ?? item.Width;
                                item.Depth = patch.Depth ?? item.Depth;
                                reference.BlockTableRecord = FurnitureLibrary.EnsureBlock(tr, db, item, null, model);
                            }

                            if (before is FurnitureBox was && FurnitureSurroundings.Box(tr, item, reference.BlockTableRecord) is FurnitureBox now)
                            {
                                Vector2 shift = FurnitureDims.ResizeShift(was, now, touching[3], touching[1], touching[0], touching[2]);
                                Matrix3d m = reference.BlockTransform;
                                reference.TransformBy(Matrix3d.Displacement(new Point3d(shift.X, shift.Y, 0).TransformBy(m) - Point3d.Origin.TransformBy(m)));
                            }
                        }

                        item.Height = patch.Height ?? item.Height;
                        item.Elevation = patch.Elevation ?? item.Elevation;
                        item.Clear = patch.Clear ?? item.Clear;
                        item.Middle = patch.Middle ?? item.Middle;
                        FurnitureStore.Save(tr, reference, item);
                        reference.RecordGraphicsModified(true);
                    }
                });

                if (patch.Targets != null)
                {
                    TPArch.UI.Feedback.Toasts.Success($"Đã đổi {count} món", "furniture-spread");
                }
                else if (count == 1 && edited is (long one, string key, string label) && !patch.Delete && (patch.HasValues || replacement != null))
                {
                    // Chỉ đổi món đang chọn; món cùng mã khác → mời bấm nút (không tự lan).
                    var own = new FurnitureQuickPatch { ChoiceId = replacement != null ? patch.ChoiceId : null }.Then(patch);
                    panel.OfferSpread(one, key, label, own, same =>
                        db.Run(tr => FurnitureStore.All(tr, db).Where(f => SameKey(f.Furniture) == same).Select(f => f.Handle).ToList()));
                }

                if (patch.ChoiceId != null && count > 0 && !patch.Delete)
                {
                    InteriorRuntime.TouchFurniture(patch.ChoiceId);
                }

                PrintWarnings(ed, warnings);
                if (patch.Delete)
                {
                    panel.Hide();
                    ed.WriteMessage($"\nTP-Arch: đã xóa {count} đồ.");
                }
            });
        }

        [CommandMethod(InteriorCommandNames.FurnitureSchedule)]
        public void PlaceSchedule()
        {
            RoomCommands.RunShared("đặt bảng thống kê đồ nội thất", (doc, ed, settings) =>
            {
                PromptPointResult result = ed.GetPoint("\nGóc trái trên bảng thống kê đồ nội thất: ");
                if (result.Status != PromptStatus.OK)
                {
                    return;
                }

                Point3d topLeft = result.Value.TransformBy(ed.CurrentUserCoordinateSystem);
                Database db = doc.Database;
                var schedule = new FurnitureSchedule { Scale = settings.DrawingScale > 0 ? settings.DrawingScale : 100 };
                int rows = 0;
                db.Run(tr => FurnitureScheduleRenderer.Create(tr, db, settings, schedule, topLeft, out rows));
                ed.WriteMessage($"\nTP-Arch: đã đặt bảng thống kê đồ nội thất ({rows} dòng) — đặt / sửa / xóa đồ là bảng tự cập nhật.");
            }, updateSchedules: false);
        }

        /// <summary>
        /// Dữ liệu + block cho một lựa chọn (file .dwg: nạp vào bản vẽ — gọi NGOÀI transaction). Block: kích thước = khung bao. Lỗi → null.
        /// </summary>
        private static Furniture? Resolve(Database db, FurnitureChoice choice, List<string> warnings, out ObjectId blockId)
        {
            FurnitureModel? model = choice.Source != FurnitureSource.File ? null : choice.HasModel ? choice.Model : FurnitureDisk.ModelOf(choice.Key);
            if (model != null && !model.Loose)
            {
                if (!choice.HasModel) // lúc lập danh sách chưa kịp đọc file này
                {
                    choice.Model = model;
                    (choice.Width, choice.Depth, choice.Height, choice.Elevation) = (model.Width, model.Depth, model.Height, model.Elevation);
                    (choice.Clear, choice.Middle, choice.Code) = (model.Clear, model.Middle, model.Code);
                }

                if (choice.Width <= 0 || choice.Depth <= 0)
                {
                    (choice.Width, choice.Depth) = (model.Width, model.Depth);
                }

                Furniture own = choice.ToItem();
                blockId = db.Run(tr => FurnitureLibrary.EnsureBlock(tr, db, own, null, model));
                return own;
            }

            Furniture item = choice.ToItem();
            string? blockName = choice.Source == FurnitureSource.File ? FurnitureLibrary.ImportFile(db, choice.Key, warnings)
                : choice.Source == FurnitureSource.Drawing ? choice.Key : null;
            if (choice.Source == FurnitureSource.File && blockName is null)
            {
                blockId = ObjectId.Null;
                return null;
            }

            blockId = db.Run(tr =>
            {
                ObjectId id = FurnitureLibrary.EnsureBlock(tr, db, item, blockName);
                if (!id.IsNull && item.Source != FurnitureSource.Builtin)
                {
                    (double width, double depth) = FurnitureLibrary.Size(tr, id);
                    item.Width = Math.Round(width);
                    item.Depth = Math.Round(depth);
                }

                return id;
            });
            if (blockId.IsNull)
            {
                warnings.Add($"Không có block cho \"{choice.Name}\".");
                return null;
            }

            return item;
        }

        /// <summary>Bốn cạnh (lưng · phải · trước · trái theo toạ độ khối) đang chạm tường / đồ khác.</summary>
        private static List<bool> Touching(FurnitureScene scene, IReadOnlyList<Vector2> corners) =>
            Enumerable.Range(0, 4).Select(side => FurnitureDims.Clearance(scene, corners, side) is double gap && gap <= FurnitureDims.Touching).ToList();

        /// <summary>Món "cùng loạt": cùng mã; chưa có mã → cùng nguồn + khóa.</summary>
        private static string SameKey(Furniture item) => item.Code.Length > 0 ? item.Code : item.Source + ":" + item.Key;

        /// <summary>Món đặt lần trước với số đo lần trước (nhớ trên máy); số chưa từng nhớ → theo mẫu.</summary>
        private static FurnitureChoice Remembered(List<FurnitureChoice> choices)
        {
            FurnitureChoice? last = InteriorRuntime.CurrentFurniture;
            FurnitureChoice current = (choices.FirstOrDefault(c => c.Id == last?.Id) ?? choices[0]).Clone();
            if (last != null && current.Id == last.Id)
            {
                if (current.CanResize && last.Width > 0 && last.Depth > 0)
                {
                    (current.Width, current.Depth) = (last.Width, last.Depth);
                }

                current.Height = last.Height >= 0 ? last.Height : current.Height;
                current.Elevation = last.Elevation >= 0 ? last.Elevation : current.Elevation;
                current.Clear = last.Clear >= 0 ? last.Clear : current.Clear;
                current.Middle = last.Middle >= 0 ? last.Middle : current.Middle;
            }

            return current;
        }

        /// <summary>Phòng trong bản vẽ nhận ra được là phòng nào của thư viện (WC1 → Vệ sinh…). Đọc một lần cho cả lệnh.</summary>
        private static List<(Room Room, string Library)> LibraryRooms(Transaction tr, Database db, List<string> rooms)
        {
            var result = new List<(Room Room, string Library)>();
            foreach (RoomItem item in RoomReader.All(tr, db))
            {
                if (FurnitureLibraryRules.RoomOf(item.Room.Name, rooms) is string library)
                {
                    result.Add((item.Room, library));
                }
            }

            return result;
        }

        private static void PrintWarnings(Editor ed, IEnumerable<string> warnings)
        {
            List<string> list = warnings.Distinct().ToList();
            foreach (string warning in list.Take(8))
            {
                ed.WriteMessage("\n  ! " + warning);
            }

            if (list.Count > 0)
            {
                TPArch.UI.Feedback.Toasts.Warning(list.Count == 1 ? list[0] : list.Count + " cảnh báo — xem dòng lệnh");
            }
        }
    }
}
