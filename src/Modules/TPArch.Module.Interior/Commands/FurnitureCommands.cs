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
using TPArch.Module.Interior.Services;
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
                List<FurnitureChoice> choices = FurnitureLibrary.Choices(db);
                FurnitureChoice? remembered = InteriorRuntime.CurrentFurniture;
                FurnitureChoice current = choices.FirstOrDefault(c => c.Id == remembered?.Id) ?? choices[0];
                if (remembered != null && current.Id == remembered.Id && current.IsBuiltin && remembered.Width > 0 && remembered.Depth > 0)
                {
                    current.Width = remembered.Width;
                    current.Depth = remembered.Depth;
                }

                var warnings = new List<string>();
                (FurnitureScene scene, double textHeight) = db.Run(tr =>
                    (FurnitureSurroundings.Read(tr, db, levelId).Scene(), FurnitureDimsHost.TextHeight(tr, db, levelId)));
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
                            (choice.Width, choice.Depth) = (item.Width, item.Depth); // cỡ thật của block hiện trên panel (không sửa được)
                        }

                        jig.SetItem(item, block, box, sameItem);
                        InteriorRuntime.CurrentFurniture = current; // nhớ ngay (AGENTS mục 22)
                        return true;
                    }

                    if (!Load(current, false) && !Load(choices[0], false)) // file thư viện đã xóa → món dựng sẵn đầu tiên
                    {
                        PrintWarnings(ed, warnings);
                        return;
                    }

                    FurnitureQuickPanelHost? panel = InteriorRuntime.FurniturePanel;
                    void Resize(double width, double depth)
                    {
                        (current.Width, current.Depth) = (width, depth);
                        Load(current, true);
                    }

                    void Apply(FurnitureQuickPatch patch)
                    {
                        if (patch.ChoiceId != null && choices.FirstOrDefault(c => c.Id == patch.ChoiceId) is FurnitureChoice chosen && !Load(chosen, false))
                        {
                            PrintWarnings(ed, warnings);
                            warnings.Clear();
                        }

                        if (patch.Width.HasValue && patch.Depth.HasValue && current.IsBuiltin)
                        {
                            Resize(patch.Width.Value, patch.Depth.Value);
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
                        Furniture item = Copy(jig.Item);
                        db.Run(tr => FurnitureStore.Create(
                            tr, db, settings, item, jig.BlockId, spot.Pose.Position.ToPoint3d(), spot.Pose.Rotation, ObjectId.Null, spot.Pose.Mirrored));
                        jig.AddPlaced(spot.Pose);
                        InteriorRuntime.TouchFurniture(current.Id);
                        placed++;
                    }

                    using (var keys = new OneTouchKeys())
                    using (panel?.ShowPlace(choices, current, Apply))
                    {
                        keys.Bind(ToolActions.Rotate, jig.Rotate)
                            .Bind(ToolActions.Flip, jig.Flip)
                            .Bind(ToolActions.Distance, () => OneTouchKeys.SendKeyword(FurniturePlaceJig.KeyDistance));
                        for (int i = 0; i < ToolActions.Codes.Count; i++)
                        {
                            int index = i;
                            keys.Bind(ToolActions.Codes[i], () =>
                            {
                                if (panel != null && index < panel.Tiles.Count)
                                {
                                    Apply(new FurnitureQuickPatch { ChoiceId = panel.Tiles[index].Id });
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
                                        jig.Flip();
                                        break;
                                    case FurniturePlaceJig.KeyDistance:
                                        FurnitureSpot? typed = TypeOnDim(ed, jig, keys, width =>
                                        {
                                            bool sideways = jig.Spot?.Sideways == true; // món xoay ngang: bề dọc tường là chiều sâu của món
                                            Resize(sideways ? current.Width : width, sideways ? width : current.Depth);
                                            panel?.RefreshPlace(choices, current);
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
                ObjectId replacementBlock = ObjectId.Null;
                if (patch.ChoiceId != null)
                {
                    FurnitureChoice? choice = FurnitureLibrary.Choices(db).FirstOrDefault(c => c.Id == patch.ChoiceId);
                    if (choice != null)
                    {
                        replacement = Resolve(db, choice, warnings, out replacementBlock);
                    }
                }

                int count = 0;
                FurnitureSurroundings? around = null; // đọc một lần, chỉ khi cần
                db.Run(tr =>
                {
                    foreach (long handle in panel.EditingHandles)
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
                        if (replaced || (patch.Width.HasValue && patch.Depth.HasValue && item.Source == FurnitureSource.Builtin))
                        {
                            // Cạnh đang chạm tường / đồ thì giữ chạm, món nở ra phía kia (spec "Đổi cỡ").
                            around ??= FurnitureSurroundings.Read(tr, db, InteriorRuntime.CurrentLevel().Id);
                            List<bool> touching = before is FurnitureBox old
                                ? Touching(around.Scene(handle), FurnitureSurroundings.Placed(reference, old).Corners)
                                : new List<bool>();
                            if (replaced)
                            {
                                string itemId = item.Id;
                                item = Copy(replacement!);
                                item.Id = itemId;
                                reference.BlockTableRecord = replacementBlock;
                            }
                            else
                            {
                                item.Width = patch.Width!.Value;
                                item.Depth = patch.Depth!.Value;
                                reference.BlockTableRecord = FurnitureLibrary.EnsureBlock(tr, db, item, null);
                            }

                            if (before is FurnitureBox was && FurnitureSurroundings.Box(tr, item, reference.BlockTableRecord) is FurnitureBox now)
                            {
                                Vector2 shift = FurnitureDims.ResizeShift(was, now, touching[3], touching[1], touching[0], touching[2]);
                                Matrix3d m = reference.BlockTransform;
                                reference.TransformBy(Matrix3d.Displacement(new Point3d(shift.X, shift.Y, 0).TransformBy(m) - Point3d.Origin.TransformBy(m)));
                            }
                        }

                        FurnitureStore.Save(tr, reference, item);
                        reference.RecordGraphicsModified(true);
                    }
                });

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
            var item = new Furniture
            {
                Id = Guid.NewGuid().ToString("D"),
                Source = choice.Source,
                Key = choice.Key,
                Name = choice.Name,
                Category = choice.Category,
                Width = choice.Width,
                Depth = choice.Depth,
            };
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

        private static Furniture Copy(Furniture source) => new Furniture
        {
            Id = Guid.NewGuid().ToString("D"),
            Source = source.Source,
            Key = source.Key,
            Name = source.Name,
            Category = source.Category,
            Width = source.Width,
            Depth = source.Depth,
        };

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
