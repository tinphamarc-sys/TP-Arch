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
using TPArch.Core.Palette;
using TPArch.Core.Settings;
using TPArch.Core.Shortcuts;
using TPArch.Core.Walls;
using TPArch.Module.Interior.Services;
using TPArch.Module.Interior.ViewModels;
using TPArch.UI.QuickPanel;
using TPArch.UI.State;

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
                Database db = doc.Database;
                FurnitureDisk.Refresh(); // file vừa chép vào thư mục thư viện có ngay
                FurnitureLibrary.ForgetPictures();
                List<FurnitureChoice> choices = FurnitureLibrary.Choices(db);
                FurnitureChoice current = Remembered(choices);
                var warnings = new List<string>();
                string view = DrawViewState.Current; // hình đang vẽ: nút Bằng · Cắt · Đứng trên tab, từ khóa M / C / D / E, ba ô hình ở đầu bảng nhỏ
                Vector3d x = ed.CurrentUserCoordinateSystem.CoordinateSystem3d.Xaxis;
                using (var jig = new FurniturePlaceJig(ed, Math.Atan2(x.Y, x.X)))
                {
                    // Cảnh quanh chỗ vẽ: mỗi hình đọc MỘT lần, lúc cần tới (AGENTS mục 33).
                    (FurnitureScene Scene, double TextHeight, List<(Room Room, string Library)> Rooms)? plan = null;
                    FurnitureFaceScene? faces = null;
                    void Open()
                    {
                        if (!DrawViews.IsPlan(view))
                        {
                            jig.Use(faces ??= db.Run(tr => FurnitureFaceScene.Read(tr, db, settings)), view);
                            return;
                        }

                        if (plan is null)
                        {
                            InteriorRuntime.Host?.GetService<TPArch.Core.Abstractions.IGroupBlockEditor>()?.OpenWorkingLevel(); // tầng đang vẽ đã đóng block → tự mở để sửa (ADR-0022 B3)
                            string levelId = InteriorRuntime.CurrentLevel().Id;
                            List<string> libraryRooms = FurnitureLibraryRules.Rooms(choices);
                            plan = db.Run(tr => (FurnitureSurroundings.Read(tr, db, levelId).Scene(), FurnitureDimsHost.TextHeight(tr, db, levelId), LibraryRooms(tr, db, libraryRooms)));
                        }

                        jig.Use(plan.Value.Scene, plan.Value.TextHeight);
                    }

                    bool Load(FurnitureChoice choice, bool sameItem)
                    {
                        FurnitureView face = DrawViews.IsPlan(view) ? FurnitureView.Plan : InteriorRuntime.FurnitureFace(view);
                        if (!(Resolve(db, choice, face, warnings, out ObjectId block) is Furniture item)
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

                    Open();
                    if (!Load(current, false) && !Load(choices[0].Clone(), false)) // file thư viện đã xóa → món dựng sẵn đầu tiên
                    {
                        PrintWarnings(ed, warnings);
                        return;
                    }

                    FurnitureQuickPanelHost? panel = InteriorRuntime.FurniturePanel;
                    FurnitureQueue? queue = null; // đang đặt lần lượt
                    FurnitureView? scan = null;   // từ khóa Lấy mẫu kế tiếp quét lại một mặt thay vì lấy mẫu mới
                    FurnitureView? asked = null;  // mặt vừa bấm trên bảng, chờ lượt rê dừng rồi mới sang hình kia

                    void Refresh() => panel?.RefreshPlace(choices, current, jig.Item);

                    // Sang hình khác (M / C / D) hoặc mặt khác của món (R, E, ba ô hình): món trên con trỏ giữ nguyên, nhớ cho lần sau.
                    void Turn(string next, FurnitureView? face)
                    {
                        if (!DrawViews.IsPlan(next))
                        {
                            InteriorRuntime.FurnitureSheet = next;
                            if (face is FurnitureView wanted && wanted != FurnitureView.Plan)
                            {
                                InteriorRuntime.SetFurnitureFace(next, wanted);
                            }
                        }

                        if (next != view)
                        {
                            view = next;
                            DrawViewState.Current = next; // nút Bằng · Cắt · Đứng trên tab theo
                            Open();
                        }

                        Load(current, true);
                        Refresh();
                    }

                    void PickFace(FurnitureView wanted)
                    {
                        string next = wanted == FurnitureView.Plan ? DrawViews.Plan : DrawViews.IsPlan(view) ? InteriorRuntime.FurnitureSheet : view;
                        if (next == view)
                        {
                            Turn(view, wanted);
                            return;
                        }

                        asked = wanted;
                        OneTouchKeys.SendKeyword(DrawViewKeys.Keyword(next)); // rời lượt rê rồi mới mở hình kia
                    }

                    void NextFace(string sheet)
                    {
                        if (jig.HasFaces || DrawViews.IsPlan(view))
                        {
                            Turn(sheet, FurnitureFaceRules.Turned(jig.Item.View));
                        }
                        else
                        {
                            TPArch.UI.Feedback.Toasts.Info("Block này chỉ có một hình", "furniture-face");
                        }
                    }

                    // R: mặt bằng → xoay / quay mặt kế vào tường; mặt cắt, mặt đứng → mặt đứng ↔ mặt bên.
                    void Rotate()
                    {
                        if (DrawViews.IsPlan(view))
                        {
                            jig.Rotate();
                        }
                        else
                        {
                            NextFace(view);
                        }
                    }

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
                        Refresh();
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

                        Refresh();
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

                        if (patch.Face is FurnitureView wanted)
                        {
                            PickFace(wanted);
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
                            Rotate();
                        }

                        if (patch.Flip)
                        {
                            jig.Flip();
                        }

                        if (patch.Options)
                        {
                            jig.ReloadOptions();
                        }

                        Refresh();
                    }

                    int placed = 0;
                    void PlaceAt(FurnitureSpot spot)
                    {
                        if (jig.Has(spot.Pose))
                        {
                            TPArch.UI.Feedback.Toasts.Info("Chỗ này đã có " + current.Label, "furniture-same");
                            return;
                        }

                        Furniture item = jig.Item.Copy();
                        item.Elevation = jig.ElevationAt(spot.Pose);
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

                        FurnitureModel? model = FurnitureModelRules.Create(
                            FurnitureModelRules.Recognize(FurnitureModelRules.Cluster(parts), jig.Item.View), current.Width, current.Depth); // một hình lấy trên mặt đứng = mặt đứng của món; số chưa thấy → như món đang rê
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
                        Refresh();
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

                    jig.CursorMoved = point => panel?.CursorRoom(plan?.Rooms.FirstOrDefault(r => RoomRules.Covers(r.Room, point)).Library);

                    using (var keys = new OneTouchKeys())
                    using (panel?.ShowPlace(choices, current, jig.Item, Apply))
                    {
                        keys.Bind(ToolActions.Rotate, Rotate)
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
                                        Rotate();
                                        break;
                                    case FurniturePlaceJig.KeyFace:
                                        NextFace(DrawViews.IsPlan(view) ? InteriorRuntime.FurnitureSheet : view);
                                        break;
                                    case FurniturePlaceJig.KeyFlip:
                                        Flip();
                                        break;
                                    case FurniturePlaceJig.KeySample:
                                        keys.Paused = true; // đang chọn hình: chữ / số để cho AutoCAD
                                        try
                                        {
                                            if (scan is FurnitureView face)
                                            {
                                                scan = null;
                                                ScanFace(face);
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
                                        FurnitureSpot? typed = TypeOnDim(ed, jig, keys, (cell, value) =>
                                        {
                                            bool sideways = jig.Spot?.Sideways == true; // món xoay ngang, mặt bên: bề đang đo là chiều sâu của món
                                            Apply(cell == FurnitureCell.Elevation ? new FurnitureQuickPatch { Elevation = value }
                                                : sideways ? new FurnitureQuickPatch { Depth = value } : new FurnitureQuickPatch { Width = value });
                                        });
                                        if (typed != null)
                                        {
                                            PlaceAt(typed);
                                        }

                                        break;
                                    default:
                                        if (DrawViewKeys.ViewOf(result.StringResult) is string next)
                                        {
                                            FurnitureView? face = asked;
                                            asked = null;
                                            Turn(next, face);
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
        /// Tab / K: ô gõ số đè lên dim tạm, vòng trái → rộng → phải → cách sàn (như Đặt cửa). Gõ khoảng cách → trả về đúng chỗ để đặt ngay; gõ rộng, cách sàn → <paramref name="change"/> rồi rê tiếp
        /// (null).
        /// </summary>
        private static FurnitureSpot? TypeOnDim(Editor ed, FurniturePlaceJig jig, OneTouchKeys keys, Action<FurnitureCell, double> change)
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
                        typed = AskDistance(ed, keys, cells[at] == FurnitureCell.Width ? "Rộng" : cells[at] == FurnitureCell.Elevation ? "Cách sàn" : "Khoảng cách", value);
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

            if (cells[at] == FurnitureCell.Width && typed.Value < FurnitureQuickPatch.MinSize)
            {
                ed.WriteMessage($"\nTP-Arch: rộng tối thiểu {FurnitureQuickPatch.MinSize:0} mm.");
                return null;
            }

            if (cells[at] == FurnitureCell.Width || cells[at] == FurnitureCell.Elevation)
            {
                change(cells[at], Math.Max(0, typed.Value));
                return null;
            }

            double room = reference.Span.Upper - reference.Span.Lower, width = reference.Span.End - reference.Span.Start;
            FurnitureSpot? spot = jig.AtClearance(reference, cells[at] == FurnitureCell.Lower ? typed.Value : room - width - typed.Value);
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

                IReadOnlyList<long> targets = patch.Targets ?? panel.EditingHandles;

                // Đổi sang đồ khác: nạp block trước (nạp file .dwg không chạy trong transaction). Món trên mặt cắt / mặt đứng giữ mặt đang vẽ → mỗi mặt một block.
                var replacements = new Dictionary<FurnitureView, (Furniture Item, ObjectId Block)>();
                FurnitureModel? replacementModel = null;
                if (patch.ChoiceId != null && FurnitureLibrary.Choices(db).FirstOrDefault(c => c.Id == patch.ChoiceId) is FurnitureChoice choice)
                {
                    foreach (FurnitureView view in db.Run(tr => Views(tr, db, targets)))
                    {
                        if (Resolve(db, choice, view, warnings, out ObjectId block) is Furniture other && !block.IsNull)
                        {
                            replacements[view] = (other, block);
                        }
                    }

                    replacementModel = choice.HasModel ? choice.Model : null;
                }

                int count = 0;
                (long Handle, string Key, string Label)? edited = null; // món vừa sửa, khóa TRƯỚC khi đổi
                FurnitureSurroundings? around = null; // đọc một lần, chỉ khi cần
                FurnitureFaceScene? faces = null;     // như trên, cho món trên mặt cắt / mặt đứng
                db.Run(tr =>
                {
                    foreach (long handle in targets)
                    {
                        if (!db.TryGetObjectId(new Handle(handle), out ObjectId id) || id.IsErased)
                        {
                            continue;
                        }

                        var reference = (BlockReference)tr.GetObject(id, OpenMode.ForWrite, false, true);
                        if (!(FurnitureStore.TryReadAny(tr, reference) is Furniture item))
                        {
                            continue;
                        }

                        bool standing = item.View != FurnitureView.Plan;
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

                        // Phòng quanh hình đang sửa trên mặt cắt / mặt đứng, ở chỗ hiện tại của nó.
                        StandingRoom? RoomNow()
                        {
                            if (!(FurnitureFaceEdit.Corners(tr, reference, item) is IReadOnlyList<Vector2> corners))
                            {
                                return null;
                            }

                            faces ??= FurnitureFaceScene.Read(tr, db, settings, targets.Count == 1 ? corners : null);
                            return faces.RoomOf(corners, handle);
                        }

                        bool turns = standing && (patch.Rotate90 || (patch.Face.HasValue && patch.Face != FurnitureView.Plan && patch.Face != item.View));
                        if (turns)
                        {
                            FurnitureFaceEdit.Turn(tr, db, reference, item, patch.Face ?? FurnitureFaceRules.Turned(item.View), RoomNow());
                        }

                        FurnitureBox? before = FurnitureSurroundings.Box(tr, item, reference.BlockTableRecord);
                        if ((patch.Flip || (patch.Rotate90 && !standing)) && before is FurnitureBox box)
                        {
                            // Quanh tâm món: xoay 90°, hoặc lật gương trái ↔ phải như MIRROR (chỗ chiếm giữ nguyên).
                            PlacedFurniture shape = FurnitureSurroundings.Placed(reference, box);
                            Point3d center = shape.Center.ToPoint3d();
                            reference.TransformBy(patch.Rotate90
                                ? Matrix3d.Rotation(Math.PI / 2, Vector3d.ZAxis, center)
                                : Matrix3d.Mirroring(new Plane(center, new Vector3d(shape.Axis.X, shape.Axis.Y, 0))));
                        }

                        bool replaced = replacements.TryGetValue(item.View, out (Furniture Item, ObjectId Block) replacement);
                        bool higher = standing && patch.Height.HasValue; // mặt đứng, mặt bên: cao là một chiều của hình
                        FurnitureModel? model = replaced ? replacementModel
                            : (patch.HasSize || higher) && item.Source == FurnitureSource.File ? FurnitureLibrary.ModelOf(tr, reference.BlockTableRecord) : null;
                        bool builtin = (replaced ? replacement.Item : item).Source == FurnitureSource.Builtin;
                        bool resizes = patch.HasSize && (builtin || model?.Fixed == false);
                        higher &= builtin || model != null;
                        if (replaced || resizes || higher)
                        {
                            // Cạnh đang chạm tường / đồ (trên mặt cắt: cả sàn, trần) thì giữ chạm, món nở ra phía kia (spec "Đổi cỡ").
                            List<bool> touching = new List<bool>();
                            if (before is FurnitureBox old)
                            {
                                StandingRoom? room = standing ? RoomNow() : null; // đọc cảnh trước, rồi mới hỏi thứ quanh món
                                FurnitureScene scene = standing ? faces?.SceneOf(room, handle) ?? new FurnitureScene(null, null)
                                    : (around ??= FurnitureSurroundings.Read(tr, db, InteriorRuntime.CurrentLevel().Id)).Scene(handle);
                                touching = Touching(scene, FurnitureSurroundings.Placed(reference, old).Corners);
                            }

                            if (replaced)
                            {
                                string itemId = item.Id;
                                item = replacement.Item.Copy();
                                item.Id = itemId;
                                reference.BlockTableRecord = replacement.Block;
                            }

                            if (resizes || higher)
                            {
                                item.Width = resizes ? patch.Width ?? item.Width : item.Width;
                                item.Depth = resizes ? patch.Depth ?? item.Depth : item.Depth;
                                item.Height = higher ? patch.Height ?? item.Height : item.Height;
                                reference.BlockTableRecord = FurnitureLibrary.EnsureBlock(tr, db, item, null, model);
                            }

                            if (before is FurnitureBox was && FurnitureSurroundings.Box(tr, item, reference.BlockTableRecord) is FurnitureBox now)
                            {
                                Vector2 shift = FurnitureDims.ResizeShift(was, now, touching[3], touching[1], touching[0], touching[2]);
                                Matrix3d m = reference.BlockTransform;
                                reference.TransformBy(Matrix3d.Displacement(new Point3d(shift.X, shift.Y, 0).TransformBy(m) - Point3d.Origin.TransformBy(m)));
                            }
                        }

                        if (!standing) // hình đứng: cao đã đổi cùng hình ở trên; block của bạn giữ cỡ gốc
                        {
                            item.Height = patch.Height ?? item.Height;
                            item.Elevation = patch.Elevation ?? item.Elevation;
                        }
                        else if (patch.Elevation.HasValue || patch.Moves || turns || replaced || resizes || higher)
                        {
                            FurnitureFaceEdit.Settle(tr, reference, item, patch.Elevation, RoomNow());
                        }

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
                else if (count == 1 && edited is (long one, string key, string label) && !patch.Delete && (patch.HasValues || replacements.Count > 0))
                {
                    // Chỉ đổi món đang chọn; món cùng mã khác → mời bấm nút (không tự lan).
                    var own = new FurnitureQuickPatch { ChoiceId = replacements.Count > 0 ? patch.ChoiceId : null }.Then(patch);
                    panel.OfferSpread(one, key, label, own, same =>
                        db.Run(tr => FurnitureStore.All(tr, db, faces: true).Where(f => SameKey(f.Furniture) == same).Select(f => f.Handle).ToList()));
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
        /// <param name="view">Mặt sẽ vẽ; block thường chỉ có một hình nên mặt nào ngoài mặt bằng cũng tính là mặt đứng.</param>
        private static Furniture? Resolve(Database db, FurnitureChoice choice, FurnitureView view, List<string> warnings, out ObjectId blockId)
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
                own.View = view;
                blockId = db.Run(tr => FurnitureLibrary.EnsureBlock(tr, db, own, null, model));
                return own;
            }

            Furniture item = choice.ToItem();
            item.View = view == FurnitureView.Side && choice.Source != FurnitureSource.Builtin ? FurnitureView.Front : view;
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
                    (item.Depth, item.Height) = view == FurnitureView.Plan ? (Math.Round(depth), item.Height) : (item.Depth, Math.Round(depth)); // hình đứng: bề cao của block là cao món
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

        /// <summary>Các mặt đang có trong những món này.</summary>
        private static List<FurnitureView> Views(Transaction tr, Database db, IEnumerable<long> handles)
        {
            var result = new List<FurnitureView>();
            foreach (long handle in handles)
            {
                if (db.TryGetObjectId(new Handle(handle), out ObjectId id) && !id.IsErased && FurnitureStore.TryReadAny(tr, tr.GetObject(id, OpenMode.ForRead)) is Furniture item
                    && !result.Contains(item.View))
                {
                    result.Add(item.View);
                }
            }

            return result;
        }

        /// <summary>Bốn cạnh (lưng · phải · trước · trái theo toạ độ khối; mặt đứng, mặt bên: đáy · phải · đỉnh · trái) đang chạm tường / đồ khác.</summary>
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
