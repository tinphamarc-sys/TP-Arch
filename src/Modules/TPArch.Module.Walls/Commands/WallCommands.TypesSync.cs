using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Runtime;
using TPArch.Cad.AutoCAD;
using TPArch.Core.Abstractions;
using TPArch.Core.Persistence;
using TPArch.Core.Walls;
using TPArch.Module.Walls.Services;

namespace TPArch.Module.Walls.Commands
{
    /// <summary>
    /// Bộ dữ liệu chung (spec project-share): file vừa nhận kiểu tường / kiểu cửa của bộ (người dùng bấm icon Đồng bộ) → tường / cửa đang dùng kiểu đó vẽ lại theo kiểu đã lưu — cùng
    /// cách bảng kiểu tường / kiểu cửa áp khi bấm OK. Tường / cửa đã đúng kiểu → không đụng.
    /// </summary>
    public sealed partial class WallCommands
    {
        [CommandMethod(TpaCommandNames.WallTypesSync, CommandFlags.UsePickSet | CommandFlags.Redraw)]
        public void WallTypesSync()
        {
            Run("áp kiểu tường / cửa của bộ dữ liệu dự án", (doc, ed, settings) =>
            {
                Database db = doc.Database;
                var warnings = new List<string>();
                List<DoorType> doorTypes = db.Run(tr => DoorTypeStore.Read(tr, db, settings, out _));
                foreach (DoorType type in doorTypes)
                {
                    DoorBlocks.EnsureFor(db, WallsRuntime.Library, type.Style, warnings); // block cửa tự vẽ phải có trước khi vẽ lại (ngoài giao dịch)
                }

                int walls = 0, doors = 0;
                var renderer = Render(db, settings, r =>
                {
                    Transaction tr = db.TransactionManager.TopTransaction;
                    List<WallType> wallTypes = WallTypeStore.Read(tr, db, settings, out _);
                    List<WallItem> items = WallSelection.All(tr, db, warnings);
                    List<Wall> snapshot = items.Select(i => JsonCodec.Deserialize<Wall>(JsonCodec.Serialize(i.Wall))).ToList();
                    foreach (WallItem item in items)
                    {
                        Wall wall = item.Wall;
                        bool changed = WallTypeRules.Find(wallTypes, wall.TypeId) is WallType type
                            && WallTypeRules.ApplyTo(type, wall, WallExterior.ExteriorSideOnLevel(wall, snapshot));
                        walls += changed ? 1 : 0;
                        foreach (WallOpening opening in wall.Openings.ToList())
                        {
                            if (DoorTypeRules.Find(doorTypes, opening.TypeId) is DoorType doorType && DoorTypeRules.ApplyTo(doorType, opening, ResizedCenter(wall, opening, doorType.Width)))
                            {
                                changed = true;
                                doors++;
                            }
                        }

                        if (!changed)
                        {
                            continue;
                        }

                        IReadOnlyList<string> errors = WallValidator.Validate(wall);
                        if (errors.Count > 0)
                        {
                            warnings.Add($"Tường {wall.Name}: chưa áp được kiểu — {errors[0]}");
                            continue;
                        }

                        r.Update((Entity)tr.GetObject(item.Id, OpenMode.ForWrite, false, true), wall);
                    }
                });

                if (walls + doors > 0)
                {
                    ed.WriteMessage($"\nTP-Arch: vẽ lại {walls} tường, {doors} cửa theo kiểu của bộ dữ liệu dự án.");
                }

                PrintWarnings(ed, warnings.Concat(renderer.Warnings));
                if (walls > 0)
                {
                    AutoJoin(ed, db, settings); // đổi bề dày → chỗ giao tính lại
                }
            });
        }
    }
}
