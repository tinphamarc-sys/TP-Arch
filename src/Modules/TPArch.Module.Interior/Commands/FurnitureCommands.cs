using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.Runtime;
using TPArch.Cad.AutoCAD;
using TPArch.Core.Geometry;
using TPArch.Core.Interior;
using TPArch.Core.Settings;
using TPArch.Module.Interior.Services;

[assembly: CommandClass(typeof(TPArch.Module.Interior.Commands.FurnitureCommands))]

namespace TPArch.Module.Interior.Commands
{
    /// <summary>
    /// Đồ nội thất (R4b, spec docs/specs/interior/furniture.md): đặt đồ áp tường, sửa nhanh, bảng thống kê đồ. Mỗi lệnh một bước UNDO; bảng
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
                (string Id, string Name, double Bottom, double Top) level = InteriorRuntime.CurrentLevel();
                List<Segment2> faces = db.Run(tr => RoomRenderer.FaceLines(tr, db, level.Id).Lines);
                List<FurnitureChoice> choices = FurnitureLibrary.Choices(db);
                FurnitureChoice? remembered = InteriorRuntime.CurrentFurniture;
                FurnitureChoice current = choices.FirstOrDefault(c => c.Id == remembered?.Id) ?? choices[0];
                if (remembered != null && current.Id == remembered.Id && current.IsBuiltin)
                {
                    current.Width = remembered.Width;
                    current.Depth = remembered.Depth;
                }

                var warnings = new List<string>();
                Furniture? template = Resolve(db, current, warnings, out ObjectId blockId);
                if (template is null)
                {
                    PrintWarnings(ed, warnings);
                    return;
                }

                var jig = new FurnitureJig(blockId, template.Depth, faces);
                FurnitureQuickPanelHost? panel = InteriorRuntime.FurniturePanel;
                int placed = 0;
                IDisposable? closer = panel?.ShowPlace(choices, current, jig.SnapToWall, patch =>
                {
                    if (patch.ChoiceId != null && choices.FirstOrDefault(c => c.Id == patch.ChoiceId) is FurnitureChoice chosen)
                    {
                        current = chosen;
                    }

                    if (patch.Width.HasValue && patch.Depth.HasValue && current.IsBuiltin)
                    {
                        current.Width = patch.Width.Value;
                        current.Depth = patch.Depth.Value;
                    }

                    if (patch.ChoiceId != null || patch.Width.HasValue)
                    {
                        if (Resolve(db, current, warnings, out ObjectId newBlock) is Furniture resolved)
                        {
                            template = resolved;
                            jig.SetBlock(newBlock, resolved.Depth);
                        }
                    }

                    if (patch.Rotate90)
                    {
                        jig.FreeRotation += Math.PI / 2;
                    }

                    if (patch.Flip)
                    {
                        jig.Flipped = !jig.Flipped;
                    }

                    if (patch.SnapToWall.HasValue)
                    {
                        jig.SnapToWall = patch.SnapToWall.Value;
                    }

                    panel?.RefreshPlace(choices, current, jig.SnapToWall);
                });
                try
                {
                    while (true)
                    {
                        PromptResult result = ed.Drag(jig);
                        if (result.Status == PromptStatus.Keyword)
                        {
                            if (string.Equals(result.StringResult, FurnitureJig.KeywordRotate, StringComparison.OrdinalIgnoreCase))
                            {
                                jig.FreeRotation += Math.PI / 2;
                            }
                            else
                            {
                                jig.Flipped = !jig.Flipped;
                            }

                            continue;
                        }

                        if (result.Status != PromptStatus.OK)
                        {
                            break;
                        }

                        Furniture item = Copy(template!);
                        Point3d position = jig.Reference.Position;
                        double rotation = jig.Reference.Rotation;
                        ObjectId block = jig.Reference.BlockTableRecord;
                        db.Run(tr => FurnitureStore.Create(tr, db, settings, item, block, position, rotation));
                        placed++;
                    }
                }
                finally
                {
                    closer?.Dispose();
                    jig.Reference.Dispose();
                    InteriorRuntime.CurrentFurniture = current;
                }

                PrintWarnings(ed, warnings);
                if (placed > 0)
                {
                    ed.WriteMessage($"\nTP-Arch: đã đặt {placed} đồ. Bấm chọn đồ → bảng nhỏ để đổi đồ / kích thước / xoay / xóa.");
                }
            });
        }

        [CommandMethod(InteriorCommandNames.FurnitureQuickEdit, CommandFlags.UsePickSet | CommandFlags.Redraw)]
        public void QuickEdit()
        {
            RoomCommands.RunShared("sửa đồ nội thất", (doc, ed, settings) =>
            {
                FurnitureQuickPatch? patch = InteriorRuntime.PendingFurniturePatch;
                InteriorRuntime.PendingFurniturePatch = null;
                FurnitureQuickPanelHost? panel = InteriorRuntime.FurniturePanel;
                IReadOnlyList<long>? forced = InteriorRuntime.TakeForcedHandles(); // cửa sổ 3D (chặng M4): sửa đúng đối tượng theo handle
                if (patch is null || (forced is null && (panel is null || !panel.IsEditing || !ReferenceEquals(panel.Owner, doc))))
                {
                    return;
                }

                IReadOnlyList<long> handles = forced ?? panel!.EditingHandles;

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
                db.Run(tr =>
                {
                    foreach (long handle in handles)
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

                        if (patch.Rotate90)
                        {
                            reference.Rotation += Math.PI / 2;
                        }

                        if (patch.Flip)
                        {
                            double r = reference.Rotation;
                            reference.Position += new Vector3d(-Math.Sin(r), Math.Cos(r), 0) * item.Depth;
                            reference.Rotation = r + Math.PI;
                        }

                        if (replacement != null && !replacementBlock.IsNull)
                        {
                            item = Copy(replacement);
                            reference.BlockTableRecord = replacementBlock;
                        }
                        else if ((patch.Width.HasValue || patch.Depth.HasValue) && item.Source == FurnitureSource.Builtin)
                        {
                            item.Width = patch.Width ?? item.Width; // cửa sổ 3D sửa từng cạnh (M4)
                            item.Depth = patch.Depth ?? item.Depth;
                            reference.BlockTableRecord = FurnitureLibrary.EnsureBlock(tr, db, item, null);
                        }

                        if (patch.Height.HasValue)
                        {
                            item.Height = Math.Max(0, patch.Height.Value);
                        }

                        FurnitureStore.Save(tr, reference, item);
                        reference.RecordGraphicsModified(true);
                    }
                });

                PrintWarnings(ed, warnings);
                if (patch.Delete)
                {
                    panel?.Hide();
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
            foreach (string warning in warnings.Distinct().Take(8))
            {
                ed.WriteMessage("\n  ! " + warning);
            }
        }
    }
}
